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
        private int ricochetLeft;
        private float ricochetRange = 9f;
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
            AddTrail();
        }

        // След снаряда цветом попадания; у огненного шара — ещё шлейф угольков и дыма (см. Update).
        private float emberTimer;

        private void AddTrail()
        {
            if (GetComponentInChildren<TrailRenderer>() != null) return;
            var trail = gameObject.AddComponent<TrailRenderer>();
            bool fire = explosionRadius > 0f;
            trail.time = fire ? 0.22f : 0.12f;
            trail.startWidth = fire ? 0.32f : 0.1f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.1f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.sharedMaterial = VFX.CreateMaterial(impactColor * (fire ? 1.4f : 1f));
        }

        private void OnDestroy()
        {
            var trail = GetComponent<TrailRenderer>();
            if (trail != null && trail.sharedMaterial != null) Destroy(trail.sharedMaterial);
        }

        /// <summary>Над рельефом арены (слой Ground) снаряд держится на высоте ~1 м: летит по ярусам и лестницам.</summary>
        /// <summary>Магический снаряд: после попадания отскакивает к ближайшему ещё не задетому врагу.</summary>
        public void EnableRicochet(int count, Color magicColor, float range = 9f, bool recolor = true)
        {
            ricochetLeft = Mathf.Max(0, count);
            ricochetRange = range;
            impactColor = magicColor;
            if (!recolor) return;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                r.material = VFX.CreateMaterial(magicColor);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var trail = GetComponentInChildren<TrailRenderer>();
            if (trail == null)
            {
                trail = gameObject.AddComponent<TrailRenderer>();
                trail.time = 0.18f;
                trail.startWidth = 0.16f;
                trail.endWidth = 0f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            trail.sharedMaterial = VFX.CreateMaterial(magicColor);
            trail.startColor = magicColor;
            trail.endColor = new Color(magicColor.r, magicColor.g, magicColor.b, 0f);
        }

        /// <summary>Ищет ближайшего живого врага в радиусе рикошета, которого снаряд ещё не задевал.</summary>
        private Health FindRicochetTarget(Vector3 from)
        {
            Health best = null;
            float bestSq = ricochetRange * ricochetRange;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h.team == team || !h.Targetable || alreadyHit.Contains(h)) continue;
                if (owner != null && h.transform.IsChildOf(owner.transform)) continue;
                Vector3 d = h.transform.position - from;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = h; }
            }
            return best;
        }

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
                if (bestHealth != null && ricochetLeft > 0 && explosionRadius <= 0f)
                {
                    // Рикошет: урон, затем разворот к следующей цели (каждый отскок слабее).
                    alreadyHit.Add(bestHealth);
                    HitTarget(point, bestHealth);
                    var next = FindRicochetTarget(point);
                    if (next == null) { Destroy(gameObject); return; }
                    ricochetLeft--;
                    damage *= 0.75f;
                    life = Mathf.Max(life, 1.2f);
                    Vector3 to = next.transform.position - point;
                    to.y = 0f;
                    dir = to.sqrMagnitude > 0.0001f ? to.normalized : dir;
                    transform.SetPositionAndRotation(point, Quaternion.LookRotation(dir));
                    VFX.Ring(point, 0.7f, impactColor, 0.25f);
                    return;
                }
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

            if (explosionRadius > 0f)
            {
                emberTimer -= Time.deltaTime;
                if (emberTimer <= 0f)
                {
                    emberTimer = 0.035f;
                    PixelFx.Emit(PixelFx.Kind.Float, transform.position + Random.insideUnitSphere * 0.15f, Random.insideUnitSphere * 0.6f,
                        Color.Lerp(new Color(3f, 1.2f, 0.2f), new Color(3f, 2.4f, 0.6f), Random.value), Random.Range(0.08f, 0.15f), 0.35f);
                    if (Random.value < 0.4f)
                        PixelFx.Emit(PixelFx.Kind.Smoke, transform.position - dir * 0.3f, Vector3.up * 0.5f,
                            new Color(0.42f, 0.38f, 0.36f), Random.Range(0.12f, 0.2f), 0.5f);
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
                ExplosionFx(point, explosionRadius);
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
            // Щепки / искры назад от попадания, по цели — больше.
            PixelFx.Cone(point, -dir, 55f, impactColor, target != null ? 8 : 5, 4.5f, 0.09f);
            if (target != null) PixelFx.Flash(point, impactColor, 3f, 3.5f, 0.1f);
        }

        /// <summary>Взрыв Мага: огненные кубики, кольцо, дым, вспышка и подпалина на земле.</summary>
        public static void ExplosionFx(Vector3 point, float r)
        {
            var fire = new Color(3.2f, 1.3f, 0.25f);
            PixelFx.Burst(point, fire, 22 + Mathf.RoundToInt(r * 4f), 3f + r * 1.6f, 0.18f, 1f);
            PixelFx.Burst(point, new Color(3f, 2.5f, 0.8f), 10, 2f + r, 0.12f, 1.2f);
            PixelFx.RingBurst(new Vector3(point.x, point.y - 0.8f, point.z), r * 0.8f, fire, 18, 1.2f, 3f, 0.14f);
            PixelFx.Smoke(point + Vector3.up * 0.3f, 5 + Mathf.RoundToInt(r * 1.5f), 0.28f, null, r * 0.5f);
            PixelFx.Flash(point, new Color(1f, 0.6f, 0.25f), 9f, r * 3.5f, 0.2f);
            VFX.Scorch(new Vector3(point.x, point.y - 0.95f, point.z), r * 0.45f, 2f);
        }
    }
}
