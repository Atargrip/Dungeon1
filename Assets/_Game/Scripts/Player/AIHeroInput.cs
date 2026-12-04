using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace DungeonJam
{
    // «Виртуальный игрок» для героя-карты: управляет PlayerController так же, как человек,
    // но решения принимает сам. Используется для героев NPC и для второго героя игрока без контроллера.
    // Ближний бой — догнать и рубить; стрелок/маг — держать дистанцию, стрейфить, отходить от наседающих.
    public class AIHeroInput : PlayerInputSource
    {
        /// <summary>0..1: точность прицела и реакция (у сильных NPC выше).</summary>
        public float skill = 0.6f;

        private PlayerController self;
        private Health target;
        private readonly NavMeshPath path = new NavMeshPath();
        private Vector3 moveDir, aimDir = Vector3.forward;
        private bool attack, abilityFrame, dodgeFrame;
        private float thinkTimer, pathTimer, strafeTimer, strafeSign = 1f, abilityDelay, dodgeTimer, aimError;
        private int tickedFrame = -1;
        private Vector3 pathPoint;
        private bool hasPathPoint;

        public AIHeroInput(float skill = 0.6f)
        {
            this.skill = Mathf.Clamp01(skill);
            strafeSign = Random.value < 0.5f ? -1f : 1f;
        }

        public void Bind(PlayerController pc) => self = pc;

        public Health Target => target;

        public override InputDevice Device => null;
        public override string DisplayName => "ИИ";
        public override bool CameraRelative => false;
        public override bool IsHuman => false;

        public override Vector2 Move { get { Tick(); return new Vector2(moveDir.x, moveDir.z); } }

        public override bool TryGetAim(Vector3 origin, out Vector3 dir)
        {
            Tick();
            dir = aimDir;
            return target != null;
        }

        public override bool AttackHeld { get { Tick(); return attack; } }
        public override bool AbilityPressed { get { Tick(); return abilityFrame; } }
        public override bool DodgePressed { get { Tick(); return dodgeFrame; } }
        public override bool InteractPressed => false;
        public override bool InteractHeld => false;
        public override bool UseItemPressed => false;
        public override int SlotDelta => 0;
        public override bool ConfirmPressed => false;
        public override bool BackPressed => false;
        public override int MenuHorizontal => 0;

        // Решение принимается один раз за кадр, сколько бы раз ни читали ввод.
        private void Tick()
        {
            if (tickedFrame == Time.frameCount) return;
            tickedFrame = Time.frameCount;
            abilityFrame = false;
            dodgeFrame = false;
            attack = false;
            moveDir = Vector3.zero;
            if (self == null || self.IsDowned || self.Stats == null) return;

            float dt = Time.deltaTime;
            thinkTimer -= dt;
            pathTimer -= dt;
            strafeTimer -= dt;
            dodgeTimer -= dt;

            Vector3 pos = self.transform.position;
            if (thinkTimer <= 0f || target == null || target.IsDead)
            {
                thinkTimer = Mathf.Lerp(0.6f, 0.25f, skill);
                target = CombatUtil.NearestHostile(pos, self.Health.team, 80f);
                aimError = (Random.value * 2f - 1f) * Mathf.Lerp(16f, 2f, skill);
            }
            if (target == null) return;

            Vector3 to = CombatUtil.Flat(target.transform.position - pos);
            float dist = to.magnitude;
            Vector3 dirTo = dist > 0.01f ? to / dist : self.Facing;
            // Погода: в темноте пещеры дальние цели видны плохо, в дождь сбивается прицел, в ясный день — точнее.
            float err = aimError * ArenaWeather.AimErrorMul * (dist > ArenaWeather.SightRange ? 2.5f : 1f);
            aimDir = Quaternion.Euler(0f, err, 0f) * dirTo;

            var stats = self.Stats;
            bool melee = stats.AttackStyle == AttackStyle.MeleeArc;
            bool los = HasLineOfSight(pos, target);

            if (melee)
            {
                float reach = Mathf.Max(1.2f, stats.Range * 0.8f);
                if (dist > reach) moveDir = PathDirection(pos, target.transform.position);
                else
                {
                    // В упоре — лёгкое кружение, чтобы не стоять столбом.
                    if (strafeTimer <= 0f) { strafeTimer = Random.Range(0.8f, 1.6f); strafeSign = -strafeSign; }
                    moveDir = Vector3.Cross(Vector3.up, dirTo) * strafeSign * 0.35f;
                }
                attack = dist <= stats.Range * 1.05f;
            }
            else
            {
                float preferred = Mathf.Lerp(6f, 8f, skill);
                if (dist > preferred + 2.5f || !los) moveDir = PathDirection(pos, target.transform.position);
                else if (dist < preferred * 0.55f) moveDir = Retreat(pos, -dirTo);
                else
                {
                    if (strafeTimer <= 0f) { strafeTimer = Random.Range(1.2f, 2.4f); strafeSign = -strafeSign; }
                    moveDir = Vector3.Cross(Vector3.up, dirTo) * strafeSign * 0.6f;
                }
                attack = los && dist < preferred + 5f;
            }

            UpdateAbility(dist, melee);

            // Уклонение: мало здоровья и враг вплотную.
            if (dodgeTimer <= 0f && self.Health.Normalized < 0.35f && dist < 2.6f && Random.value < skill * 0.6f)
            {
                dodgeFrame = true;
                moveDir = Retreat(pos, -dirTo);
                dodgeTimer = Random.Range(2.5f, 4f);
            }
            else if (dodgeTimer <= 0f) dodgeTimer = 0.5f;

            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();
        }

        private void UpdateAbility(float dist, bool melee)
        {
            var combat = self.Combat;
            var cls = self.ClassDef;
            if (combat == null || cls == null || combat.AbilityReady < 1f)
            {
                abilityDelay = Random.Range(0.2f, Mathf.Lerp(2.5f, 0.6f, skill));
                return;
            }
            abilityDelay -= Time.deltaTime;
            if (abilityDelay > 0f) return;

            bool use;
            switch (cls.abilityStyle)
            {
                case AbilityStyle.DashStrike:
                case AbilityStyle.ShadowStep: use = dist < 7f; break;
                case AbilityStyle.FireRing:
                case AbilityStyle.Roots:
                case AbilityStyle.HolyShield: use = dist < cls.abilityRadius + 0.5f; break;
                case AbilityStyle.HealAlly: use = AllyNeedsHeal(); break;
                case AbilityStyle.Song: use = dist < 12f; break;
                default: use = dist < (melee ? 4f : 11f); break;
            }
            if (!use) return;
            abilityFrame = true;
            abilityDelay = Random.Range(0.2f, Mathf.Lerp(2.5f, 0.6f, skill));
        }

        private bool AllyNeedsHeal()
        {
            foreach (var h in Health.All)
                if (h != null && !h.IsDead && h.team == self.Health.team && h.Targetable && h.Normalized < 0.6f) return true;
            return false;
        }

        // Направление к цели по NavMesh (обходит колонны и бортики арены).
        private Vector3 PathDirection(Vector3 from, Vector3 to)
        {
            if (pathTimer <= 0f)
            {
                pathTimer = 0.3f;
                hasPathPoint = false;
                if (NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(to, out var b, 3f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.corners.Length > 1)
                {
                    pathPoint = path.corners[1];
                    hasPathPoint = true;
                }
            }
            Vector3 goal = hasPathPoint ? pathPoint : to;
            if (hasPathPoint && CombatUtil.Flat(goal - from).sqrMagnitude < 0.36f) pathTimer = 0f;
            Vector3 d = CombatUtil.Flat(goal - from);
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.zero;
        }

        private static Vector3 Retreat(Vector3 from, Vector3 away)
        {
            Vector3 probe = from + away * 3f;
            if (NavMesh.SamplePosition(probe, out var hit, 1.5f, NavMesh.AllAreas))
            {
                Vector3 d = CombatUtil.Flat(hit.position - from);
                if (d.sqrMagnitude > 0.25f) return d.normalized;
            }
            // Упёрлись в край — уходим вбок.
            return Vector3.Cross(Vector3.up, away).normalized;
        }

        private static bool HasLineOfSight(Vector3 from, Health target)
        {
            Vector3 a = from + Vector3.up;
            Vector3 b = target.transform.position + Vector3.up;
            if (Physics.Raycast(a, b - a, out var hit, Vector3.Distance(a, b), ArenaLayout.CombatMask, QueryTriggerInteraction.Ignore))
            {
                var h = hit.collider.GetComponentInParent<Health>();
                return h != null; // попали в бойца (любого) — линия огня свободна от стен
            }
            return true;
        }
    }
}
