using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonJam
{
    // Базовый ИИ врага на NavMeshAgent. Состояния: Idle → Chase → Windup (замах) → Recover; Stunned; Dead.
    // Элиты: аффикс (быстрый/бронированный/вампир/взрывной/пылающий), ×2.5 HP, аура, гарантированное снаряжение.
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class EnemyAI : MonoBehaviour
    {
        public enum State { Idle, Chase, Windup, Recover, Stunned, Dead }

        public static readonly List<EnemyAI> All = new List<EnemyAI>();
        /// <summary>Носитель реликвии впервые заметил игроков (для реплики «он надел мой доспех!»).</summary>
        public static event System.Action<EnemyAI> RelicSpotted;

        public EnemyDefinition definition;
        public Renderer bodyRenderer;
        public Transform visual;

        public State CurrentState { get; private set; }
        public bool IsDead => CurrentState == State.Dead;
        public Health Health => health;
        public EliteAffix Elite { get; private set; }
        public bool IsElite => Elite != EliteAffix.None;
        public bool IsAggro => aggro && target != null;
        /// <summary>Легендарная вещь героя, которую «носит» этот враг (выпадает при смерти).</summary>
        public EquipmentDefinition RelicItem { get; private set; }
        public float XpReward => (definition == null ? 0f : definition.xp >= 0f ? definition.xp : Mathf.Max(3f, definition.maxHealth / 6f)) * (IsElite ? 3f : 1f);

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private NavMeshAgent agent;
        private Health health;
        private StatusEffects status;
        private Health target;
        private Team team = Team.Enemy;
        private float lifetime = -1f;
        private Material bodyMat;
        private Renderer[] visualRenderers;
        private MaterialPropertyBlock telegraphBlock;
        private bool telegraphShown;
        private BlockyAnimator anim;
        private float damageMultiplier = 1f, stateTimer, attackCooldownTimer, retargetTimer, stunTimer;
        private float baseSpeed, eliteSpeedMul = 1f, telegraphK, hitPunch;
        private bool aggro, isSetup;
        private int wavesSpawned;
        private bool relicAnnounced;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            health.team = team;
            if (bodyRenderer != null && visual == null) bodyMat = bodyRenderer.material;
            if (visual != null)
            {
                visualRenderers = visual.GetComponentsInChildren<Renderer>(true);
                anim = visual.GetComponentInChildren<BlockyAnimator>(true);
            }
            telegraphBlock = new MaterialPropertyBlock();
            health.Died += OnDied;
            health.Damaged += _ =>
            {
                aggro = true;
                hitPunch = 1f;
                if (target == null) target = CombatUtil.NearestHostile(transform.position, team);
            };
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Start()
        {
            if (!isSetup && definition != null) Setup(definition, 1f, 1f);
        }

        public Team Team => team;
        /// <summary>Временный множитель урона (особенности питомцев: стая, хищник).</summary>
        public float BonusDamageMul { get; set; } = 1f;
        /// <summary>Цель, за которой гонится ИИ (для питомца — чтобы особенности знали, кого бьют).</summary>
        public Health Target => target;
        /// <summary>Попадание этого бойца (питомцы вешают свои особенности).</summary>
        public event System.Action<Health, DamageInfo> DealtDamage;

        public void Setup(EnemyDefinition def, float healthMultiplier, float dmgMultiplier, Team side = Team.Enemy)
        {
            isSetup = true;
            team = side;
            health.team = side;
            definition = def;
            damageMultiplier = dmgMultiplier;
            health.SetMax(def.maxHealth * healthMultiplier, true);
            baseSpeed = def.moveSpeed;
            agent.speed = baseSpeed;
            agent.acceleration = 30f;
            agent.angularSpeed = 720f;
            agent.stoppingDistance = def.ranged ? 0.5f : def.attackRange * 0.75f;
            attackCooldownTimer = Random.Range(0.3f, def.attackCooldown);
            SetState(State.Idle);
        }

        /// <summary>Сразу в бой: на арене мобы не ждут, пока к ним подойдут.</summary>
        public void ForceAggro()
        {
            aggro = true;
            target = CombatUtil.NearestHostile(transform.position, team);
        }

        /// <summary>Призванный (скелет некроманта): рассыпается через seconds.</summary>
        public void SetLifetime(float seconds) => lifetime = seconds;

        /// <summary>Подстройка силы призванного под уровень хозяина.</summary>
        public void ScaleStats(float damageMul, float healthMul)
        {
            damageMultiplier *= Mathf.Max(0.1f, damageMul);
            health.SetMax(health.Max * Mathf.Max(0.1f, healthMul), true);
        }

        /// <summary>Делает врага элитным.</summary>
        public void MakeElite(EliteAffix affix)
        {
            if (affix == EliteAffix.None || IsElite || definition == null || definition.isBoss) return;
            Elite = affix;
            health.SetMax(health.Max * 2.5f, true);
            transform.localScale *= 1.3f;
            Color c = EliteInfo.Color(affix);

            var aura = new GameObject("EliteAura").AddComponent<Light>();
            aura.transform.SetParent(transform, false);
            aura.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            aura.type = LightType.Point;
            aura.color = c;
            aura.intensity = 4f;
            aura.range = 4.5f;

            WorldText.Create(transform, new Vector3(0f, 2.9f, 0f), $"{EliteInfo.Prefix(affix)} {definition.displayName}", c, 0.7f);

            switch (affix)
            {
                case EliteAffix.Swift: eliteSpeedMul = 1.5f; break;
                case EliteAffix.Armored: health.DamageTakenMultiplier = 0.5f; break;
            }
        }

        /// <summary>Мини-босс «в вашем шмоте»: ×3 HP, крупнее, золотая аура, роняет легендарную вещь.</summary>
        public void MakeRelicBearer(EquipmentDefinition relic)
        {
            if (relic == null || RelicItem != null || definition == null || definition.isBoss) return;
            RelicItem = relic;
            health.SetMax(health.Max * 3f, true);
            transform.localScale *= 1.35f;
            Color c = RarityInfo.Color(Rarity.Legendary);

            var aura = new GameObject("RelicAura").AddComponent<Light>();
            aura.transform.SetParent(transform, false);
            aura.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            aura.type = LightType.Point;
            aura.color = c;
            aura.intensity = 6f;
            aura.range = 5.5f;

            WorldText.Create(transform, new Vector3(0f, 3.1f, 0f), $"{definition.displayName}\nв ТВОЁМ: {relic.displayName}", c, 0.7f);
        }

        public void Stun(float duration)
        {
            if (IsDead) return;
            if (definition != null && definition.isBoss) duration *= 0.3f;
            stunTimer = Mathf.Max(stunTimer, duration);
            SetState(State.Stunned);
        }

        public void Knockback(Vector3 offset)
        {
            if (IsDead || !agent.enabled || !agent.isOnNavMesh) return;
            if (definition != null && definition.isBoss) offset *= 0.15f;
            agent.Move(offset);
        }

        /// <summary>Враг попал по цели — элитные эффекты.</summary>
        public void OnDealtDamage(Health target, DamageInfo info)
        {
            DealtDamage?.Invoke(target, info);
            if (Elite == EliteAffix.Vampiric) health.Heal(info.amount * 0.6f, false);
            if (Elite == EliteAffix.Burning && !target.IsDead)
                StatusEffects.Of(target).ApplyBurn(definition.damage * damageMultiplier * 0.3f, 3f, null);
        }

        private void Update()
        {
            if (IsDead || definition == null || !agent.enabled || !agent.isOnNavMesh) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing)
            {
                agent.isStopped = true;
                return;
            }

            float dt = Time.deltaTime;
            attackCooldownTimer -= dt;
            if (lifetime > 0f)
            {
                lifetime -= dt;
                if (lifetime <= 0f)
                {
                    health.TakeDamage(new DamageInfo { amount = health.Max * 10f, isProc = true });
                    return;
                }
            }
            if (RelicItem != null && !relicAnnounced && aggro && target != null)
            {
                relicAnnounced = true;
                RelicSpotted?.Invoke(this);
            }
            if (status == null) status = GetComponent<StatusEffects>();
            var mods = BattleModifiers.For(team);
            agent.speed = baseSpeed * eliteSpeedMul * mods.moveSpeedMul * (status != null ? status.SpeedMultiplier : 1f);

            if (CurrentState == State.Stunned)
            {
                stunTimer -= dt;
                if (stunTimer <= 0f) SetState(State.Chase);
                return;
            }

            retargetTimer -= dt;
            if (retargetTimer <= 0f)
            {
                retargetTimer = 0.4f;
                Retarget();
            }

            if (target == null || target.IsDead || !target.Targetable)
            {
                target = null;
                if (CurrentState != State.Idle) SetState(State.Idle);
            }

            switch (CurrentState)
            {
                case State.Idle:
                    agent.isStopped = true;
                    if (target != null) SetState(State.Chase);
                    break;
                case State.Chase:
                    UpdateChase();
                    break;
                case State.Windup:
                    agent.isStopped = true;
                    FaceTarget(dt);
                    stateTimer -= dt;
                    telegraphK = 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.01f, definition.telegraphTime));
                    SetTelegraphColor(telegraphK);
                    if (anim != null) anim.SetWindup(telegraphK);
                    if (stateTimer <= 0f)
                    {
                        if (anim != null) anim.Attack(0.3f);
                        PerformAttack();
                        SetState(State.Recover);
                        stateTimer = 0.35f;
                    }
                    break;
                case State.Recover:
                    stateTimer -= dt;
                    if (stateTimer <= 0f) SetState(State.Chase);
                    break;
            }

            if (definition.isBoss) UpdateBoss();
        }

        private void LateUpdate()
        {
            if (IsDead || visual == null) return;
            hitPunch = Mathf.MoveTowards(hitPunch, 0f, Time.deltaTime * 8f);
            float t = 1f + 0.12f * telegraphK;
            float p = 0.18f * hitPunch;
            visual.localScale = new Vector3(t * (1f + p), t * (1f - p), t * (1f + p));
        }

        private void Retarget()
        {
            float range = (aggro ? definition.aggroRange * 2.5f : definition.aggroRange) * ArenaWeather.AggroMul;
            var p = CombatUtil.NearestHostile(transform.position, team, range);
            if (p != null)
            {
                target = p;
                aggro = true;
            }
            else if (target != null && Vector3.Distance(target.transform.position, transform.position) > range)
            {
                target = null;
            }
        }

        private void UpdateChase()
        {
            Vector3 tp = target.transform.position;
            float dist = Vector3.Distance(CombatUtil.Flat(transform.position), CombatUtil.Flat(tp));
            agent.isStopped = false;

            if (definition.ranged)
            {
                bool los = HasLineOfSight(target);
                if (dist > definition.preferredDistance || !los) MoveTo(tp);
                else if (dist < definition.preferredDistance * 0.5f)
                {
                    Vector3 away = transform.position + CombatUtil.Flat(transform.position - tp).normalized * 3f;
                    if (NavMesh.SamplePosition(away, out var hit, 2f, NavMesh.AllAreas)) MoveTo(hit.position);
                }
                else
                {
                    agent.ResetPath();
                    FaceTarget(Time.deltaTime);
                }

                if (los && dist <= definition.preferredDistance * 1.4f && attackCooldownTimer <= 0f) StartWindup();
            }
            else
            {
                MoveTo(tp);
                if (dist <= definition.attackRange * transform.localScale.x && attackCooldownTimer <= 0f) StartWindup();
            }
        }

        private void MoveTo(Vector3 pos)
        {
            if (!agent.hasPath || (agent.destination - pos).sqrMagnitude > 0.25f) agent.SetDestination(pos);
        }

        private void StartWindup()
        {
            SetState(State.Windup);
            stateTimer = definition.telegraphTime;
            agent.ResetPath();
        }

        private void PerformAttack()
        {
            attackCooldownTimer = definition.attackCooldown / Mathf.Max(0.2f, BattleModifiers.For(team).attackSpeedMul);
            float dmg = definition.damage * damageMultiplier * BonusDamageMul * (IsElite ? 1.3f : 1f);
            Vector3 fwd = transform.forward;

            if (definition.ranged && definition.projectilePrefab != null)
            {
                Vector3 dir = target != null ? CombatUtil.Flat(target.transform.position - transform.position).normalized : fwd;
                if (dir.sqrMagnitude < 0.01f) dir = fwd;
                var p = Instantiate(definition.projectilePrefab, transform.position + Vector3.up + dir * 0.7f, Quaternion.LookRotation(dir));
                p.Launch(dir, definition.projectileSpeed, dmg, team, gameObject);
                AudioManager.PlayAt(SoundId.Shoot, transform.position, 0.6f, 0.75f);
            }
            else
            {
                float range = (definition.attackRange + 0.4f) * transform.localScale.x;
                CombatUtil.AreaDamage(transform.position, range, dmg, team, gameObject, fwd, definition.attackArc);
                AudioManager.PlayAt(definition.isBoss ? SoundId.AbilityWarrior : SoundId.Swing, transform.position, 0.6f, definition.isBoss ? 0.7f : 0.8f);
                if (definition.attackArc >= 360f)
                {
                    VFX.Ring(transform.position, range, new Color(3f, 0.4f, 0.2f), 0.35f);
                    Juice.Shake(0.3f, 0.2f);
                }
                else VFX.Slash(transform.position + Vector3.up * 0.9f, fwd, definition.attackRange,
                    team == Team.Player ? new Color(0.5f, 1.6f, 2.6f) : new Color(2.5f, 0.3f, 0.2f));
            }
        }

        // Босс призывает волны миньонов на 66% и 33% здоровья.
        private void UpdateBoss()
        {
            if (definition.minions == null || definition.minions.Length == 0 || wavesSpawned >= 2) return;
            float threshold = 1f - (wavesSpawned + 1) * 0.34f;
            if (health.Normalized > threshold) return;
            wavesSpawned++;
            var gm = GameManager.Instance;
            for (int i = 0; i < definition.minionsPerWave; i++)
            {
                var def = definition.minions[Random.Range(0, definition.minions.Length)];
                Vector3 pos = transform.position + Quaternion.Euler(0f, i * 360f / definition.minionsPerWave, 0f) * Vector3.forward * 4f;
                var e = gm.SpawnEnemy(def, pos, null, false, 0f, team);
                if (e != null) e.ForceAggro();
            }
            DamageNumbers.Spawn(transform.position + Vector3.up * 4f, "ПРИЗЫВ!", new Color(1f, 0.4f, 1f), 1.5f);
            AudioManager.PlayAt(SoundId.BossRoar, transform.position, 0.8f);
            Juice.Shake(0.35f, 0.3f);
        }

        private bool HasLineOfSight(Health p)
        {
            Vector3 from = transform.position + Vector3.up;
            Vector3 to = p.transform.position + Vector3.up;
            if (Physics.Raycast(from, to - from, out var hit, Vector3.Distance(from, to), ArenaLayout.CombatMask, QueryTriggerInteraction.Ignore))
                return hit.collider.transform.IsChildOf(p.transform);
            return true;
        }

        private void FaceTarget(float dt)
        {
            if (target == null) return;
            Vector3 d = CombatUtil.Flat(target.transform.position - transform.position);
            if (d.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 720f * dt);
        }

        private void SetState(State s)
        {
            CurrentState = s;
            if (s != State.Windup)
            {
                telegraphK = 0f;
                SetTelegraphColor(0f);
                if (anim != null) anim.SetWindup(0f);
            }
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = s != State.Chase;
        }

        // Свечение замаха: на всех частях модели через MaterialPropertyBlock (материалы общие, не копируются).
        private void SetTelegraphColor(float k)
        {
            if (bodyMat != null) bodyMat.SetColor(EmissionId, new Color(2.5f, 0.35f, 0.1f) * k);
            if (visualRenderers == null || telegraphBlock == null) return;
            if (k <= 0.001f)
            {
                if (!telegraphShown) return;
                telegraphShown = false;
                foreach (var r in visualRenderers) if (r) r.SetPropertyBlock(null);
                return;
            }
            telegraphShown = true;
            telegraphBlock.SetColor(EmissionId, (team == Team.Player ? new Color(0.4f, 1.2f, 2.5f) : new Color(2.5f, 0.35f, 0.1f)) * (k * 0.6f));
            foreach (var r in visualRenderers) if (r) r.SetPropertyBlock(telegraphBlock);
        }

        private void OnDied()
        {
            SetState(State.Dead);
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            agent.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

            var killer = health.LastAttacker;
            float goldMul = (1f + (killer != null ? killer.GoldFind : 0f)) * (IsElite ? 3f : 1f);
            // Призванные (лимит жизни) и мобы стороны игрока ничего не роняют.
            if (team == Team.Enemy && lifetime < 0f)
                Loot.DropFromEnemy(definition, transform.position, goldMul, IsElite || RelicItem != null);
            AudioManager.PlayAt(definition.isBoss ? SoundId.Explosion : SoundId.EnemyDie, transform.position);
            if (definition.isBoss) AudioManager.PlayAt(SoundId.BossRoar, transform.position, 1f, 0.8f);
            Juice.Sparks(transform.position + Vector3.up, IsElite ? EliteInfo.Color(Elite) : new Color(0.9f, 0.85f, 0.75f), IsElite ? 30 : 12, 7f);
            if (IsElite || definition.isBoss) Juice.HitStop(0.07f);
            // Модель разлетается на воксели её цветов.
            var palette = PixelFx.PaletteOf(visual != null ? visual.gameObject : gameObject);
            int chunks = definition.isBoss ? 60 : IsElite ? 36 : 22;
            PixelFx.Chunks(transform.position + Vector3.up * 0.8f, palette, chunks, definition.isBoss ? 7f : 5f, definition.isBoss ? 0.26f : 0.18f);
            PixelFx.Smoke(transform.position + Vector3.up * 0.4f, 5, 0.3f, new Color(0.55f, 0.52f, 0.5f));
            if (Elite == EliteAffix.Explosive) DelayedExplosion.Spawn(transform.position, definition.damage * damageMultiplier * 2f, 3.5f);
            if (BattleManager.Instance != null) BattleManager.Instance.OnMobKilled(this);
            StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            float t = 0f;
            Transform v = visual != null ? visual : transform;
            Vector3 start = v.localScale;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.4f;
                v.localScale = Vector3.Lerp(start, new Vector3(start.x * 1.3f, 0.05f, start.z * 1.3f), t);
                yield return null;
            }
            Destroy(gameObject);
        }
    }

    // Взрыв «Взрывной» элиты: телеграф 1 с, затем урон по героям игрока.
    public class DelayedExplosion : MonoBehaviour
    {
        private float damage, radius, timer = 1f;
        private float pulse;

        public static void Spawn(Vector3 pos, float damage, float radius)
        {
            var go = new GameObject("EliteExplosion");
            go.transform.position = pos;
            var e = go.AddComponent<DelayedExplosion>();
            e.damage = damage;
            e.radius = radius;
            DamageNumbers.Spawn(pos + Vector3.up * 2f, "!!!", new Color(1f, 0.5f, 0.1f), 1.5f);
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            pulse -= Time.deltaTime;
            if (pulse <= 0f)
            {
                pulse = 0.25f;
                VFX.Ring(transform.position, radius, new Color(3f, 1f, 0.1f), 0.2f);
            }
            if (timer > 0f) return;
            CombatUtil.AreaDamage(transform.position, radius, damage, Team.Enemy, gameObject);
            VFX.Burst(transform.position + Vector3.up, 0.5f, radius, new Color(5f, 1.8f, 0.3f), 0.4f);
            Juice.Sparks(transform.position + Vector3.up, new Color(1f, 0.6f, 0.1f), 30, 9f);
            Juice.Shake(0.4f, 0.25f);
            Destroy(gameObject);
        }
    }
}
