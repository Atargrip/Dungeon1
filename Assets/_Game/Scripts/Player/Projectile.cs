using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Снаряд без Rigidbody: летит прямо, проверяет попадание SphereCast'ом. Поддерживает пронзание и взрыв.
    public class Projectile : MonoBehaviour
    {
        public static readonly List<Projectile> All = new List<Projectile>();

        public float radius = 0.25f;
        [ColorUsage(true, true)] public Color impactColor = new Color(2f, 1.2f, 0.4f);

        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private readonly HashSet<Health> alreadyHit = new HashSet<Health>();
        private Vector3 dir;
        private float speed, damage, explosionRadius, life;
        private int pierceLeft;
        private Team team;
        private GameObject owner;
        private PlayerStats attacker;
        private bool launched;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void Launch(Vector3 direction, float spd, float dmg, Team t, GameObject src, float explosion = 0f,
            float lifetime = 3f, PlayerStats attackerStats = null, int pierce = 0)
        {
            direction.y = 0f;
            dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            speed = spd;
            damage = dmg;
            team = t;
            owner = src;
            explosionRadius = explosion;
            life = lifetime;
            attacker = attackerStats;
            pierceLeft = pierce;
            launched = true;
            radius *= ArenaWeather.ProjectileRadiusMul; // ясный день — легче попасть
            transform.rotation = Quaternion.LookRotation(dir);
        }

        /// <summary>Над рельефом арены (слой Ground) снаряд держится на высоте ~1 м: летит по ярусам и лестницам.</summary>
        private void FollowGround(float step)
        {
            Vector3 p = transform.position;
            if (!Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var hit, 6f, ArenaLayout.GroundMask, QueryTriggerInteraction.Ignore)) return;
            p.y = Mathf.MoveTowards(p.y, hit.point.y + 1f, Mathf.Max(step, 0.05f));
            transform.position = p;
        }

        private void Update()
        {
            if (!launched) return;
            float step = speed * Time.deltaTime;
            int n = Physics.SphereCastNonAlloc(transform.position, radius, dir, Hits, step, ArenaLayout.CombatMask, QueryTriggerInteraction.Ignore);

            float best = float.MaxValue;
            int bestIndex = -1;
            Health bestHealth = null;
            for (int i = 0; i < n; i++)
            {
                var col = Hits[i].collider;
                if (owner != null && col.transform.IsChildOf(owner.transform)) continue;
                var h = col.GetComponentInParent<Health>();
                if (h != null && (h.team == team || h.IsDead || alreadyHit.Contains(h))) continue;
                if (Hits[i].distance < best)
                {
                    best = Hits[i].distance;
                    bestIndex = i;
                    bestHealth = h;
                }
            }

            if (bestIndex >= 0)
            {
                Vector3 point = transform.position + dir * best;
                if (bestHealth != null && pierceLeft > 0)
                {
                    // Пронзание: урон и летим дальше.
                    alreadyHit.Add(bestHealth);
                    pierceLeft--;
                    HitTarget(point, bestHealth);
                }
                else
                {
                    HitTarget(point, bestHealth);
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position += dir * step + ArenaWeather.ProjectileDrift * Time.deltaTime; // метель сносит снаряд
            FollowGround(step);
            life -= Time.deltaTime;
            if (life <= 0f)
            {
                if (explosionRadius > 0f) HitTarget(transform.position, null);
                Destroy(gameObject);
            }
        }

        private void HitTarget(Vector3 point, Health target)
        {
            if (explosionRadius > 0f)
            {
                CombatUtil.AreaDamage(point, explosionRadius, damage, team, owner, default, 360f, 0f, 1f, attacker);
                VFX.Burst(point, 0.3f, explosionRadius, impactColor, 0.35f);
                AudioManager.PlayAt(SoundId.Explosion, point, Mathf.Clamp(0.4f + explosionRadius * 0.12f, 0.4f, 1f));
                Juice.Shake(0.1f + explosionRadius * 0.03f, 0.12f);
                return;
            }
            if (target != null)
            {
                var info = attacker != null ? attacker.BuildHit(damage) : DamageInfo.Simple(damage, owner);
                if (target.TakeDamage(info)) CombatUtil.ApplyHitEffects(info, target);
            }
            VFX.Burst(point, 0.1f, 0.45f, impactColor, 0.15f);
        }
    }
}
