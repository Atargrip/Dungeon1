using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Призрак осколка, которого никто не выбрал: полупрозрачная светящаяся копия класса летит рядом с игроками,
    // вспыхивает, когда его осколок говорит в диалоге, и (если включено в лобби) помогает в бою.
    // Неуязвим, без коллайдеров — враги его не видят.
    public class SoulCompanion : MonoBehaviour
    {
        public ClassDefinition cls;
        public int slot;

        [Header("Призрак")]
        [Range(0f, 1f)] public float baseAlpha = 0.42f;
        [Range(0f, 1f)] public float speakAlpha = 0.8f;
        public float hoverHeight = 0.35f;
        public float followDistance = 2.6f;
        public float teleportDistance = 15f;

        [Header("Помощь в бою (GameManager.CompanionsHelp)")]
        [Tooltip("Доля урона основной атаки класса")]
        public float damageFactor = 0.35f;
        [Tooltip("Прибавка урона за каждый этаж (враги тоже крепчают)")]
        public float damagePerFloor = 0.3f;
        public float assistRange = 9f;
        [Tooltip("0 = по классу: ближний бой 1.6 с, стрелы 1.2 с, магия 2.2 с")]
        public float assistInterval;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private Transform model;
        private BlockyAnimator anim;
        private Material ghost;
        private Light glow;
        private TextMesh nameTag;
        private Vector3 velocity;
        private float alpha, speakTimer, cooldown, bob;
        private Vector3 lookDir = Vector3.forward;

        public static SoulCompanion Spawn(ClassDefinition cls, int slot, Vector3 pos, Material ghostTemplate)
        {
            var go = new GameObject("Soul_" + cls.displayName);
            go.transform.position = pos + Vector3.up * 3f;
            var c = go.AddComponent<SoulCompanion>();
            c.cls = cls;
            c.slot = slot;
            c.Build(ghostTemplate);
            return c;
        }

        private void Build(Material template)
        {
            if (assistInterval <= 0f)
                assistInterval = cls.attackStyle == AttackStyle.MeleeArc ? 1.6f : cls.attackStyle == AttackStyle.Projectile ? 1.2f : 2.2f;
            cooldown = 1.5f + slot * 0.4f;
            bob = slot * 1.7f;

            if (template != null) ghost = new Material(template);
            else
            {
                ghost = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                WallCutaway.MakeTransparent(ghost);
                ghost.EnableKeyword("_EMISSION");
            }
            ghost.name = "Ghost_" + cls.displayName;

            if (cls.modelPrefab != null)
            {
                model = Instantiate(cls.modelPrefab, transform, false).transform;
                model.localScale = Vector3.one * 0.85f;
                anim = model.GetComponent<BlockyAnimator>();
                var weapon = cls.startingWeapon != null ? cls.startingWeapon.visualPrefab : null;
                var hand = FindDeep(model, "HandR");
                if (weapon != null && hand != null) Instantiate(weapon, hand, false);
            }
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = ghost;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (var l in GetComponentsInChildren<Light>(true)) l.enabled = false;

            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            glow.type = LightType.Point;
            glow.color = cls.color;
            glow.range = 4.5f;
            glow.shadows = LightShadows.None;

            nameTag = WorldText.Create(transform, new Vector3(0f, 2.7f, 0f), string.IsNullOrEmpty(cls.soulSpeaker) ? cls.displayName : cls.soulSpeaker,
                cls.color, 0.8f);
            nameTag.gameObject.SetActive(false);

            DialogueUI.LineShown += OnLine;
            ApplyLook();
        }

        private void OnDestroy()
        {
            DialogueUI.LineShown -= OnLine;
            if (ghost != null) Destroy(ghost);
        }

        private void OnLine(string speaker)
        {
            if (!string.IsNullOrEmpty(cls.soulSpeaker) && speaker == cls.soulSpeaker) speakTimer = 3.2f;
        }

        private static Transform FindDeep(Transform root, string boneName)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == boneName) return t;
            return null;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            float dt = Time.deltaTime, udt = Time.unscaledDeltaTime;
            speakTimer -= udt;
            bob += udt * 2f;

            // Следуем за центром живых игроков: сбоку-сзади (ближе к камере), каждый на своей стороне.
            if (gm.TryGetPlayersCenter(null, out var center) && dt > 0f)
            {
                float yaw = IsoCameraRig.Instance != null ? IsoCameraRig.Instance.yaw : 45f;
                float side = slot % 2 == 0 ? -60f : 60f;
                Vector3 offset = Quaternion.Euler(0f, yaw + 180f + side, 0f) * Vector3.forward * (followDistance + (slot / 2) * 1.2f);
                Vector3 target = center + offset;
                Vector3 flat = CombatUtil.Flat(transform.position - target);
                if (flat.magnitude > teleportDistance)
                {
                    transform.position = target + Vector3.up * hoverHeight;
                    velocity = Vector3.zero;
                    VFX.Ring(target, 1.6f, cls.color * 2.5f, 0.35f);
                }
                Vector3 pos = Vector3.SmoothDamp(transform.position, target, ref velocity, 0.35f, 10f, dt);
                pos.y = hoverHeight + Mathf.Sin(bob) * 0.12f;
                transform.position = pos;
                Vector3 v = CombatUtil.Flat(velocity);
                if (v.sqrMagnitude > 0.2f) lookDir = v.normalized;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), 1f - Mathf.Exp(-8f * dt));
            }

            // Помощь в бою.
            if (gm.CompanionsHelp && gm.State == GameState.Playing && !SoulFall.Running && dt > 0f)
            {
                cooldown -= dt;
                if (cooldown <= 0f)
                {
                    var e = FindTarget(center);
                    if (e != null)
                    {
                        Attack(e, gm.LevelIndex);
                        cooldown = assistInterval;
                    }
                    else cooldown = 0.25f;
                }
            }

            alpha = Mathf.MoveTowards(alpha, speakTimer > 0f ? speakAlpha : baseAlpha, udt * 2.5f);
            ApplyLook();
            bool speaking = speakTimer > 0f;
            if (nameTag.gameObject.activeSelf != speaking) nameTag.gameObject.SetActive(speaking);
        }

        private void ApplyLook()
        {
            Color c = cls.color;
            float pulse = speakTimer > 0f ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f) : 0f;
            ghost.SetColor(BaseColorId, new Color(Mathf.Lerp(c.r, 1f, 0.35f), Mathf.Lerp(c.g, 1f, 0.35f), Mathf.Lerp(c.b, 1f, 0.35f), alpha));
            ghost.SetColor(EmissionId, c * (0.7f + pulse * 1.6f + (speakTimer > 0f ? 0.8f : 0f)));
            glow.intensity = 1.2f + pulse * 2f;
        }

        private EnemyAI FindTarget(Vector3 playersCenter)
        {
            EnemyAI best = null;
            float bestD = assistRange * assistRange;
            foreach (var e in EnemyAI.All)
            {
                if (e == null || e.IsDead || !e.isActiveAndEnabled) continue;
                Vector3 d = CombatUtil.Flat(e.transform.position - transform.position);
                if (d.sqrMagnitude > bestD) continue;
                if (CombatUtil.Flat(e.transform.position - playersCenter).sqrMagnitude > 14f * 14f) continue; // не уходим далеко от игроков
                bestD = d.sqrMagnitude;
                best = e;
            }
            return best;
        }

        private void Attack(EnemyAI e, int floor)
        {
            Vector3 dir = CombatUtil.Flat(e.transform.position - transform.position);
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();
            lookDir = dir;
            transform.rotation = Quaternion.LookRotation(dir);
            float dmg = cls.attackDamage * damageFactor * (1f + damagePerFloor * floor);

            switch (cls.attackStyle)
            {
                case AttackStyle.MeleeArc:
                {
                    // Рывок к цели призрачным шагом.
                    Vector3 from = transform.position;
                    float dist = CombatUtil.Flat(e.transform.position - from).magnitude;
                    if (dist > cls.attackRange * 0.8f)
                    {
                        VFX.Ring(CombatUtil.Flat(from), 1f, cls.color * 2f, 0.25f);
                        Vector3 to = e.transform.position - dir * Mathf.Min(cls.attackRange * 0.6f, 1.4f);
                        transform.position = new Vector3(to.x, transform.position.y, to.z);
                        velocity = Vector3.zero;
                    }
                    if (anim != null) anim.Attack(BlockyAnimator.Style.Melee, 0.3f);
                    Vector3 ground = CombatUtil.Flat(transform.position);
                    CombatUtil.AreaDamage(ground, cls.attackRange, dmg, Team.Player, gameObject, dir, cls.attackArc, 0f, 0.4f);
                    VFX.Slash(ground + Vector3.up * 0.9f, dir, cls.attackRange, cls.color * 2f);
                    AudioManager.PlayAt(SoundId.Swing, ground, 0.7f);
                    break;
                }
                default:
                {
                    var prefab = cls.projectilePrefab;
                    if (prefab == null) return;
                    bool magic = cls.attackStyle == AttackStyle.ExplosiveProjectile;
                    if (anim != null) anim.Attack(magic ? BlockyAnimator.Style.Cast : BlockyAnimator.Style.Bow, 0.35f);
                    Vector3 origin = CombatUtil.Flat(transform.position) + Vector3.up * 1.1f + dir * 0.6f;
                    var p = Instantiate(prefab, origin, Quaternion.LookRotation(dir));
                    p.Launch(dir, cls.projectileSpeed, dmg, Team.Player, gameObject, cls.explosionRadius * 0.6f, 3f);
                    AudioManager.PlayAt(magic ? SoundId.Fireball : SoundId.Shoot, origin, 0.7f);
                    break;
                }
            }
        }
    }
}
