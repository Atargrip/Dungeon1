using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // Основная атака (по оружию из PlayerStats) и умение класса. Дары: доп. снаряды, ударная волна, удар рывком.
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

        public void Init(PlayerController owner, ClassDefinition definition)
        {
            pc = owner;
            def = definition;
            stats = GetComponent<PlayerStats>();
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
                Ability();
                if (pc.Anim != null) pc.Anim.Attack(def.abilityStyle == AbilityStyle.FireRing ? BlockyAnimator.Style.Slam : AnimStyle(), 0.45f);
                abilityCooldownTotal = def.abilityCooldown * stats.AbilityCooldownMul;
                abilityTimer = abilityCooldownTotal;
            }
        }

        private BlockyAnimator.Style AnimStyle()
        {
            var w = pc.Equipment != null ? pc.Equipment.Weapon : null;
            if (w != null && w.def != null)
                return w.def.family == WeaponFamily.Bow ? BlockyAnimator.Style.Bow
                    : w.def.family == WeaponFamily.Staff ? BlockyAnimator.Style.Cast : BlockyAnimator.Style.Melee;
            return stats.AttackStyle == AttackStyle.MeleeArc ? BlockyAnimator.Style.Melee : BlockyAnimator.Style.Cast;
        }

        private void Attack()
        {
            Vector3 f = pc.Facing;
            if (pc.Anim != null) pc.Anim.Attack(AnimStyle(), Mathf.Clamp(stats.AttackCooldown * 0.8f, 0.18f, 0.4f));
            switch (stats.AttackStyle)
            {
                case AttackStyle.MeleeArc:
                    CombatUtil.AreaDamage(transform.position, stats.Range, stats.Damage, Team.Player, gameObject, f, stats.Arc,
                        0f, 0.6f, stats);
                    VFX.Slash(transform.position + Vector3.up * 0.9f, f, stats.Range, def.abilityColor * 0.6f);
                    AudioManager.PlayAt(SoundId.Swing, transform.position);
                    swingCount++;
                    if (stats.PerkStacks(PerkEffect.Shockwave) > 0 && swingCount % 3 == 0) FireShockwave(f);
                    break;
                default:
                    FireVolley(f, 1f);
                    AudioManager.PlayAt(stats.AttackStyle == AttackStyle.ExplosiveProjectile ? SoundId.Fireball : SoundId.Shoot, transform.position);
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
            p.Launch(dir, stats.ProjectileSpeed, stats.Damage * damageMul, Team.Player, gameObject,
                stats.ExplosionRadius, 3f, stats, stats.Pierce);
        }

        private void FireShockwave(Vector3 dir)
        {
            var prefab = shockwavePrefab;
            var gm = GameManager.Instance;
            if (prefab == null && gm != null && gm.theme != null) prefab = gm.theme.shockwaveProjectile;
            if (prefab == null) return;
            var p = Instantiate(prefab, transform.position + Vector3.up * 0.6f + dir, Quaternion.LookRotation(dir));
            p.Launch(dir, 16f, stats.Damage * stats.PerkValue(PerkEffect.Shockwave), Team.Player, gameObject, 0f, 0.7f, stats, 99);
        }

        private void Ability()
        {
            Vector3 f = pc.Facing;
            float dmg = stats.Damage * def.abilityDamageMultiplier;
            var sound = def.abilityStyle == AbilityStyle.DashStrike ? SoundId.AbilityWarrior
                : def.abilityStyle == AbilityStyle.ArrowFan ? SoundId.AbilityArcher : SoundId.AbilityMage;
            AudioManager.PlayAt(sound, transform.position);
            switch (def.abilityStyle)
            {
                case AbilityStyle.DashStrike:
                    pc.Dash(f, 22f, 0.22f);
                    StartCoroutine(DelayedSlam(0.22f, dmg, def.abilityRadius, 1.5f));
                    break;
                case AbilityStyle.ArrowFan:
                    FireVolley(f, def.abilityDamageMultiplier, 4);
                    break;
                case AbilityStyle.FireRing:
                    CombatUtil.AreaDamage(transform.position, def.abilityRadius, dmg, Team.Player, gameObject, default, 360f,
                        0.5f, 2.5f, stats, DamageElement.Fire);
                    VFX.Ring(transform.position, def.abilityRadius, def.abilityColor, 0.45f);
                    Juice.Shake(0.2f, 0.15f);
                    break;
            }
        }

        /// <summary>Дар «Удар рывком»: урон вокруг в конце рывка.</summary>
        public void OnDodge(float duration)
        {
            if (stats == null) return;
            float mul = stats.PerkValue(PerkEffect.DashStrike);
            if (mul > 0f) StartCoroutine(DelayedSlam(duration, stats.Damage * mul, 2.4f, 0f));
        }

        private IEnumerator DelayedSlam(float delay, float dmg, float radius, float stun)
        {
            yield return new WaitForSeconds(delay);
            if (pc.IsDowned) yield break;
            CombatUtil.AreaDamage(transform.position, radius, dmg, Team.Player, gameObject, default, 360f, stun, 1.5f, stats);
            VFX.Ring(transform.position, radius, def.abilityColor, 0.35f);
            Juice.Shake(0.18f, 0.12f);
        }
    }
}
