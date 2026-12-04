using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // Основная атака и умение героя-карты. Сторона (команда) берётся из Health — один и тот же код
    // работает и для героев игрока, и для героев NPC.
    public class PlayerCombat : MonoBehaviour
    {
        [Tooltip("Снаряд ударной волны (дар Воина). Если пусто — берётся из темы.")]
        public Projectile shockwavePrefab;

        /// <summary>0..1, 1 = умение готово.</summary>
        public float AbilityReady => def == null || abilityCooldownTotal <= 0f ? 1f : 1f - Mathf.Clamp01(abilityTimer / abilityCooldownTotal);
        public float MoveSlowFactor => attackSlowTimer > 0f ? 0.55f : 1f;

        private PlayerController pc;
        private PlayerStats stats;
        private ClassDefinition def;
        private float attackTimer, abilityTimer, abilityCooldownTotal, attackSlowTimer;
        private int swingCount;

        private Vector3 Origin => transform.position + Vector3.up;
        private Team MyTeam => pc != null ? pc.Team : Team.Player;
        private float Dmg => stats.Damage * stats.BuffDamageMul;

        public void Init(PlayerController owner, ClassDefinition definition)
        {
            pc = owner;
            def = definition;
            stats = GetComponent<PlayerStats>();
            // Первое умение — не сразу: у всех героев небольшая задержка в начале боя.
            abilityCooldownTotal = def.abilityCooldown;
            abilityTimer = def.abilityCooldown * 0.4f;
            if (owner.Input != null && owner.Input.IsHuman && GetComponent<AimIndicator>() == null) gameObject.AddComponent<AimIndicator>();
        }

        // Довод прицела на геймпаде: враг в конусе ±AssistAngle и в пределах AssistRange — выстрел летит в него.
        public const float AssistAngle = 8f;
        public const float AssistRange = 20f;

        /// <summary>Куда полетит выстрел: взгляд героя, на геймпаде — с лёгким доводом на ближайшего к линии врага.</summary>
        public Vector3 AimDirection(out Health assisted)
        {
            assisted = null;
            Vector3 f = pc != null ? pc.Facing : transform.forward;
            if (pc == null || pc.Input == null || !pc.Input.IsHuman || !pc.Input.UsingGamepad) return f;
            float bestAngle = AssistAngle;
            Vector3 best = f;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || !h.Targetable || h.team == MyTeam) continue;
                Vector3 d = h.transform.position - transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < 0.5f || dist > AssistRange) continue;
                float a = Vector3.Angle(f, d);
                if (a < bestAngle)
                {
                    bestAngle = a;
                    best = d / dist;
                    assisted = h;
                }
            }
            return best;
        }

        private void Update()
        {
            if (pc == null || def == null || pc.Input == null || stats == null) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing || pc.IsDowned || pc.InputLocked) return;

            float dt = Time.deltaTime;
            attackTimer -= dt;
            abilityTimer -= dt;
            attackSlowTimer -= dt;

            if (pc.Input.AttackHeld && attackTimer <= 0f && !pc.IsDashing)
            {
                Attack();
                attackTimer = stats.AttackCooldown;
                attackSlowTimer = 0.15f;
            }

            if (pc.Input.AbilityPressed && abilityTimer <= 0f)
            {
                if (Ability())
                {
                    if (pc.Anim != null) pc.Anim.Attack(AbilityAnim(), 0.45f);
                    abilityCooldownTotal = def.abilityCooldown * stats.AbilityCooldownMul;
                    abilityTimer = abilityCooldownTotal;
                }
            }
        }

        private BlockyAnimator.Style AnimStyle()
        {
            switch (stats.AttackStyle)
            {
                case AttackStyle.MeleeArc: return BlockyAnimator.Style.Melee;
                case AttackStyle.Projectile: return def.weaponFamily == WeaponFamily.Bow ? BlockyAnimator.Style.Bow : BlockyAnimator.Style.Cast;
                default: return BlockyAnimator.Style.Cast;
            }
        }

        private BlockyAnimator.Style AbilityAnim()
        {
            switch (def.abilityStyle)
            {
                case AbilityStyle.FireRing:
                case AbilityStyle.Roots:
                case AbilityStyle.HolyShield: return BlockyAnimator.Style.Slam;
                case AbilityStyle.HealAlly:
                case AbilityStyle.RaiseDead:
                case AbilityStyle.Song: return BlockyAnimator.Style.Cast;
                default: return AnimStyle();
            }
        }

        private void Attack()
        {
            Vector3 f = pc.Facing;
            if (pc.Anim != null) pc.Anim.Attack(AnimStyle(), Mathf.Clamp(stats.AttackCooldown * 0.8f, 0.18f, 0.4f));
            switch (stats.AttackStyle)
            {
                case AttackStyle.MeleeArc:
                    CombatUtil.AreaDamage(transform.position, stats.Range, Dmg, MyTeam, gameObject, f, stats.Arc,
                        0f, 0.6f, stats);
                    VFX.Slash(transform.position + Vector3.up * 0.9f, f, stats.Range, def.abilityColor * 0.6f, stats.Arc);
                    AudioManager.PlayAt(SoundId.Swing, transform.position, pc.Input.IsHuman ? 1f : 0.7f);
                    swingCount++;
                    if (stats.PerkStacks(PerkEffect.Shockwave) > 0 && swingCount % 3 == 0) FireShockwave(f);
                    break;
                default:
                    f = AimDirection(out _);
                    if (pc.Input.IsHuman) QuestManager.NotifyAction("aim");
                    FireVolley(f, 1f);
                    AudioManager.PlayAt(stats.AttackStyle == AttackStyle.ExplosiveProjectile ? SoundId.Fireball : SoundId.Shoot,
                        transform.position, pc.Input.IsHuman ? 1f : 0.7f);
                    break;
            }
        }

        /// <summary>Залп с учётом доп. снарядов (веером).</summary>
        private void FireVolley(Vector3 dir, float damageMul, int extra = 0)
        {
            int n = 1 + stats.ExtraProjectiles + extra;
            float spread = Mathf.Min(14f * (n - 1), 70f);
            for (int i = 0; i < n; i++)
            {
                float a = n == 1 ? 0f : Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(n - 1));
                Fire(Quaternion.Euler(0f, a, 0f) * dir, damageMul);
            }
        }

        private void Fire(Vector3 dir, float damageMul)
        {
            var prefab = stats.ProjectilePrefab;
            if (prefab == null) return;
            var p = Instantiate(prefab, Origin + dir * 0.6f, Quaternion.LookRotation(dir));
            p.Launch(dir, stats.ProjectileSpeed, Dmg * damageMul, MyTeam, gameObject,
                stats.ExplosionRadius, 3f, stats, stats.Pierce);
            // Магические стрелы Лучника 10+ и кристальный резонанс пещеры (+1 отскок Лучнику, Магу и Барду).
            int bounces = (HasMagicArrows ? MagicArrowRicochets : 0)
                          + (ArenaWeather.Resonance && ArenaWeather.ResonatesWith(def) ? 1 : 0);
            if (bounces > 0)
                p.EnableRicochet(bounces, HasMagicArrows ? MagicArrowColor : ResonanceColor, 9f, HasMagicArrows);
        }

        // Лучник с 10-го уровня карты стреляет магическими стрелами, которые рикошетят к ближайшему врагу.
        public const int MagicArrowLevel = 10;
        public const int MagicArrowRicochets = 2;
        private static readonly Color MagicArrowColor = new Color(0.5f, 1.4f, 2.6f);
        private static readonly Color ResonanceColor = new Color(1.8f, 0.9f, 2.8f);
        private bool HasMagicArrows => def != null && def.weaponFamily == WeaponFamily.Bow
            && pc != null && pc.Card != null && pc.Card.level >= MagicArrowLevel;

        private void FireShockwave(Vector3 dir)
        {
            var prefab = shockwavePrefab;
            var gm = GameManager.Instance;
            if (prefab == null && gm != null && gm.theme != null) prefab = gm.theme.shockwaveProjectile;
            if (prefab == null) return;
            var p = Instantiate(prefab, transform.position + Vector3.up * 0.6f + dir, Quaternion.LookRotation(dir));
            p.Launch(dir, 16f, Dmg * stats.PerkValue(PerkEffect.Shockwave), MyTeam, gameObject, 0f, 0.7f, stats, 99);
        }

        /// <returns>false — умение не сработало (нечего лечить и т.п.), перезарядка не тратится.</returns>
        private bool Ability()
        {
            Vector3 f = pc.Facing;
            float dmg = Dmg * def.abilityDamageMultiplier;
            switch (def.abilityStyle)
            {
                case AbilityStyle.DashStrike:
                    AudioManager.PlayAt(SoundId.AbilityWarrior, transform.position);
                    pc.Dash(f, 22f, 0.22f);
                    PixelFx.Cone(transform.position + Vector3.up * 0.5f, -f, 30f, def.abilityColor * 1.5f, 12, 4f, 0.12f);
                    StartCoroutine(DelayedSlam(0.22f, dmg, def.abilityRadius, 1.5f));
                    return true;
                case AbilityStyle.ArrowFan:
                    AudioManager.PlayAt(SoundId.AbilityArcher, transform.position);
                    FireVolley(AimDirection(out _), def.abilityDamageMultiplier, 4);
                    PixelFx.Cone(Origin + pc.Facing * 0.6f, pc.Facing, 35f, def.abilityColor * 1.5f, 10, 5f, 0.08f);
                    return true;
                case AbilityStyle.FireRing:
                    AudioManager.PlayAt(SoundId.AbilityMage, transform.position);
                    CombatUtil.AreaDamage(transform.position, def.abilityRadius, dmg, MyTeam, gameObject, default, 360f,
                        0.5f, 2.5f, stats, DamageElement.Fire);
                    VFX.Ring(transform.position, def.abilityRadius, def.abilityColor, 0.45f);
                    // Огонь по краю кольца и угольки вверх.
                    PixelFx.RingBurst(transform.position, def.abilityRadius * 0.85f, new Color(3.2f, 1.2f, 0.2f), 40, 2.5f, 1.5f, 0.17f);
                    PixelFx.RingBurst(transform.position, def.abilityRadius * 0.5f, new Color(3f, 2.4f, 0.6f), 20, 1.8f, 3f, 0.11f);
                    PixelFx.Rise(transform.position, new Color(3f, 1.4f, 0.3f), 20, def.abilityRadius * 0.8f, 2f, 0.08f);
                    PixelFx.Flash(transform.position + Vector3.up, new Color(1f, 0.5f, 0.15f), 8f, def.abilityRadius * 2.5f, 0.3f);
                    Juice.Shake(0.2f, 0.15f);
                    return true;
                case AbilityStyle.ShadowStep: return ShadowStep(dmg);
                case AbilityStyle.HealAlly: return HealAlly(dmg);
                case AbilityStyle.RaiseDead: return RaiseDead();
                case AbilityStyle.HolyShield: return HolyShield(dmg);
                case AbilityStyle.Roots: return Roots(dmg);
                case AbilityStyle.Song: return Song();
            }
            return false;
        }

        // Плут: исчезает и появляется за спиной ближайшего врага, двойной удар в спину.
        private bool ShadowStep(float dmg)
        {
            var target = CombatUtil.NearestHostile(transform.position, MyTeam, 8f);
            if (target == null) return false;
            Vector3 from = transform.position;
            Vector3 back = target.transform.forward;
            var tpc = target.GetComponent<PlayerController>();
            if (tpc != null) back = tpc.Facing;
            Vector3 to = target.transform.position - CombatUtil.Flat(back).normalized * 1.3f;
            if (UnityEngine.AI.NavMesh.SamplePosition(to, out var hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) to = hit.position;
            VFX.Burst(from + Vector3.up, 0.3f, 1.4f, def.abilityColor, 0.25f);
            PixelFx.Smoke(from + Vector3.up * 0.6f, 8, 0.3f, new Color(0.15f, 0.1f, 0.2f));
            pc.Teleport(to + Vector3.up * 0.05f);
            PixelFx.Burst(to + Vector3.up, def.abilityColor * 1.5f, 10, 3f, 0.1f);
            Vector3 dir = CombatUtil.Flat(target.transform.position - to).normalized;
            AudioManager.PlayAt(SoundId.Dash, to);
            StartCoroutine(DoubleStab(dir, dmg));
            return true;
        }

        private IEnumerator DoubleStab(Vector3 dir, float dmg)
        {
            for (int i = 0; i < 2; i++)
            {
                if (pc.IsDowned) yield break;
                if (pc.Anim != null) pc.Anim.Attack(BlockyAnimator.Style.Melee, 0.15f);
                CombatUtil.AreaDamage(transform.position, stats.Range + 0.4f, dmg * 0.5f, MyTeam, gameObject, dir, 120f, 0f, 0.4f, stats);
                VFX.Slash(transform.position + Vector3.up * 0.9f, dir, stats.Range, def.abilityColor);
                AudioManager.PlayAt(SoundId.Swing, transform.position, 0.8f, 1.3f);
                yield return new WaitForSeconds(0.15f);
            }
        }

        // Жрица: лечит самого раненого союзника и бьёт врагов вокруг себя светом.
        private bool HealAlly(float dmg)
        {
            Health best = null;
            float bestN = 0.95f;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h.team != MyTeam || !h.Targetable || h.GetComponent<PlayerController>() == null) continue;
                if (h.Normalized < bestN) { bestN = h.Normalized; best = h; }
            }
            if (best == null) return false;
            best.Heal(best.Max * def.abilityPower);
            VFX.Beam(Origin + Vector3.up * 0.5f, best.transform.position + Vector3.up, def.abilityColor, 0.3f);
            VFX.Ring(best.transform.position, 1.8f, new Color(0.6f, 3f, 0.8f), 0.4f);
            PixelFx.Pluses(best.transform.position + Vector3.up * 0.8f, new Color(0.6f, 3f, 0.9f), 6);
            PixelFx.Rise(best.transform.position, new Color(1.5f, 3f, 1.5f), 12, 0.7f, 1.5f, 0.07f);
            CombatUtil.AreaDamage(transform.position, def.abilityRadius, dmg, MyTeam, gameObject, default, 360f, 0.3f, 1f, stats);
            VFX.Ring(transform.position, def.abilityRadius, def.abilityColor, 0.35f);
            AudioManager.PlayAt(SoundId.Revive, transform.position);
            return true;
        }

        // Некромант: поднимает скелетов, которые сражаются за его сторону и рассыпаются через abilityDuration.
        private bool RaiseDead()
        {
            var gm = GameManager.Instance;
            if (def.summon == null || gm == null) return false;
            for (int i = 0; i < Mathf.Max(1, def.summonCount); i++)
            {
                Vector3 pos = transform.position + Quaternion.Euler(0f, i * 360f / def.summonCount + 30f, 0f) * pc.Facing * 2f;
                var e = gm.SpawnEnemy(def.summon, pos, null, false, 0f, MyTeam);
                if (e == null) continue;
                e.SetLifetime(def.abilityDuration);
                e.ScaleStats(0.5f * stats.Damage / Mathf.Max(1f, def.attackDamage), 0.6f);
                VFX.Ring(e.transform.position, 1.4f, def.abilityColor, 0.4f);
                PixelFx.Chunks(e.transform.position, new[] { new Color(0.85f, 0.82f, 0.72f), new Color(0.35f, 0.28f, 0.22f) }, 12, 3f, 0.12f, 0.3f);
                PixelFx.Smoke(e.transform.position + Vector3.up * 0.3f, 6, 0.3f, new Color(0.3f, 0.15f, 0.4f));
            }
            AudioManager.PlayAt(SoundId.BossRoar, transform.position, 0.5f, 1.4f);
            return true;
        }

        // Паладин: святой щит на себя и ближайшего союзника, отталкивает врагов.
        private bool HolyShield(float dmg)
        {
            pc.Health.Shield(def.abilityDuration);
            Health ally = null;
            float best = 100f;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h == pc.Health || h.team != MyTeam || !h.Targetable) continue;
                float d = (h.transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; ally = h; }
            }
            if (ally != null)
            {
                ally.Shield(def.abilityDuration);
                VFX.Ring(ally.transform.position, 1.6f, def.abilityColor, def.abilityDuration * 0.5f);
            }
            CombatUtil.AreaDamage(transform.position, def.abilityRadius, dmg, MyTeam, gameObject, default, 360f, 0.6f, 4f, stats);
            VFX.Ring(transform.position, def.abilityRadius, def.abilityColor, 0.45f);
            VFX.Burst(transform.position + Vector3.up, 0.4f, 2f, def.abilityColor, 0.3f);
            // Купол: золотые искры по полусфере и кольцо наружу.
            for (int i = 0; i < 36; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y);
                PixelFx.Emit(PixelFx.Kind.Float, transform.position + d * 1.6f, d * 0.4f, new Color(3f, 2.5f, 0.9f), 0.1f, 0.8f);
            }
            PixelFx.RingBurst(transform.position, 1f, new Color(3f, 2.5f, 1f), 24, 0.6f, def.abilityRadius * 1.5f, 0.12f);
            AudioManager.PlayAt(SoundId.AbilityWarrior, transform.position, 0.9f, 1.3f);
            return true;
        }

        // Друид: корни в точке прицела — замедляют и жалят всех врагов в круге несколько секунд.
        private bool Roots(float dmg)
        {
            var target = CombatUtil.NearestHostile(transform.position, MyTeam, 12f);
            Vector3 center = target != null ? target.transform.position : transform.position + pc.Facing * 4f;
            StartCoroutine(RootsRoutine(CombatUtil.Flat(center), dmg));
            AudioManager.PlayAt(SoundId.AbilityMage, transform.position, 0.8f, 0.7f);
            return true;
        }

        private IEnumerator RootsRoutine(Vector3 center, float dmg)
        {
            int ticks = Mathf.Max(1, Mathf.RoundToInt(def.abilityDuration / 0.5f));
            for (int i = 0; i < ticks; i++)
            {
                VFX.Ring(center, def.abilityRadius, def.abilityColor, 0.45f);
                // Лозы: зелёные и коричневые кубики пробиваются из земли.
                for (int k = 0; k < 12; k++)
                {
                    var o = Random.insideUnitCircle * def.abilityRadius;
                    var p = center + new Vector3(o.x, 0.1f, o.y);
                    var col = Random.value < 0.6f ? new Color(0.3f, 0.6f, 0.2f) : new Color(0.4f, 0.27f, 0.15f);
                    for (int j = 0; j < 3; j++)
                        PixelFx.Emit(PixelFx.Kind.Solid, p + Vector3.up * j * 0.18f, Vector3.up * Random.Range(2f, 3.5f), col, 0.16f, 0.45f);
                }
                foreach (var h in Health.All.ToArray())
                {
                    if (h == null || h.IsDead || h.team == MyTeam || !h.Targetable) continue;
                    if (CombatUtil.Flat(h.transform.position - center).sqrMagnitude > def.abilityRadius * def.abilityRadius) continue;
                    StatusEffects.Of(h).ApplySlow(def.abilityPower, 0.7f);
                }
                CombatUtil.AreaDamage(center, def.abilityRadius, dmg / ticks, MyTeam, gameObject, default, 360f, 0f, 0f, stats, DamageElement.Physical, true);
                yield return new WaitForSeconds(0.5f);
            }
        }

        // Бард: песнь ускоряет и усиливает всех союзных героев на abilityDuration.
        private bool Song()
        {
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h.team != MyTeam) continue;
                var ally = h.GetComponent<PlayerController>();
                if (ally == null || (ally.transform.position - transform.position).sqrMagnitude > 14f * 14f) continue;
                ally.AddSpeedBuff(1f + def.abilityPower, def.abilityDuration);
                if (ally.Stats != null) ally.Stats.AddDamageBuff(1f + def.abilityPower, def.abilityDuration);
                VFX.Ring(ally.transform.position, 1.5f, def.abilityColor, 0.5f);
                DamageNumbers.Spawn(ally.transform.position + Vector3.up * 2.6f, "ПЕСНЬ", new Color(1f, 0.8f, 1f), 0.9f);
            }
            PixelFx.Notes(transform.position + Vector3.up * 0.5f, 12, 1.2f);
            AudioManager.PlayAt(SoundId.Perk, transform.position);
            return true;
        }

        /// <summary>Дар «Удар рывком»: урон вокруг в конце рывка.</summary>
        public void OnDodge(float duration)
        {
            if (stats == null) return;
            float mul = stats.PerkValue(PerkEffect.DashStrike);
            if (mul > 0f) StartCoroutine(DelayedSlam(duration, Dmg * mul, 2.4f, 0f));
        }

        private IEnumerator DelayedSlam(float delay, float dmg, float radius, float stun)
        {
            yield return new WaitForSeconds(delay);
            if (pc.IsDowned) yield break;
            CombatUtil.AreaDamage(transform.position, radius, dmg, MyTeam, gameObject, default, 360f, stun, 1.5f, stats);
            VFX.Ring(transform.position, radius, def.abilityColor, 0.35f);
            PixelFx.RingBurst(transform.position, radius * 0.6f, new Color(0.55f, 0.5f, 0.45f), 20, 2f, 3f, 0.15f, PixelFx.Kind.Solid);
            Juice.Shake(0.18f, 0.12f);
        }
    }
}
