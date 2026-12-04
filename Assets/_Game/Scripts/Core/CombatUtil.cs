using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Общие функции боя: урон по области/сектору, эффекты при попадании, цепная молния, поиск игрока.
    public static class CombatUtil
    {
        private static readonly Collider[] Buffer = new Collider[128];
        private static readonly HashSet<Health> HitSet = new HashSet<Health>();

        /// <summary>Урон всем врагам attackerTeam в радиусе (опционально — только в секторе arcDegrees вокруг forward).
        /// Если задан attacker (игрок) — крит и эффекты при попадании берутся из его PlayerStats.</summary>
        public static int AreaDamage(Vector3 center, float radius, float damage, Team attackerTeam, GameObject source,
            Vector3 forward = default, float arcDegrees = 360f, float stun = 0f, float knockback = 0f,
            PlayerStats attacker = null, DamageElement element = DamageElement.Physical, bool isProc = false)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Collide);
            HitSet.Clear();
            var targets = new List<Health>();
            for (int i = 0; i < count; i++)
            {
                var h = Buffer[i].GetComponentInParent<Health>();
                if (h == null || h.IsDead || h.team == attackerTeam || !HitSet.Add(h)) continue;
                Vector3 to = h.transform.position - center;
                to.y = 0f;
                if (arcDegrees < 360f && to.sqrMagnitude > 0.25f && Vector3.Angle(forward, to) > arcDegrees * 0.5f) continue;
                targets.Add(h);
            }

            int hits = 0;
            foreach (var h in targets)
            {
                if (h == null || h.IsDead) continue;
                var info = attacker != null
                    ? attacker.BuildHit(damage, element)
                    : new DamageInfo { amount = damage, source = source, element = element };
                info.isProc |= isProc;
                if (!h.TakeDamage(info)) continue;
                hits++;
                ApplyHitEffects(info, h);

                var ai = h.GetComponent<EnemyAI>();
                if (ai != null)
                {
                    Vector3 to = CombatUtil.Flat(h.transform.position - center);
                    if (stun > 0f) ai.Stun(stun);
                    if (knockback > 0f && to.sqrMagnitude > 0.0001f) ai.Knockback(to.normalized * knockback);
                }
            }
            return hits;
        }

        /// <summary>Эффекты «при попадании»: у игрока — из PlayerStats (вампиризм, поджог...), у врага — элитные аффиксы.</summary>
        public static void ApplyHitEffects(DamageInfo info, Health target)
        {
            if (info.attacker != null)
            {
                info.attacker.OnHit(target, info);
                return;
            }
            if (info.source == null) return;
            var ai = info.source.GetComponent<EnemyAI>();
            if (ai != null) ai.OnDealtDamage(target, info);
        }

        /// <summary>Молния перескакивает с цели на ближайших врагов.</summary>
        public static void ChainLightning(Health from, float damage, int jumps, PlayerStats attacker)
        {
            var visited = new HashSet<Health> { from };
            Health current = from;
            for (int j = 0; j < jumps; j++)
            {
                int count = Physics.OverlapSphereNonAlloc(current.transform.position, 6f, Buffer, ~0, QueryTriggerInteraction.Collide);
                Health best = null;
                float bestSq = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    var h = Buffer[i].GetComponentInParent<Health>();
                    // Молния прыгает только по союзникам первой цели (т.е. по врагам атакующего).
                    if (h == null || h.IsDead || h.team != from.team || visited.Contains(h)) continue;
                    float sq = (h.transform.position - current.transform.position).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; best = h; }
                }
                if (best == null) return;
                visited.Add(best);
                VFX.Beam(current.transform.position + Vector3.up, best.transform.position + Vector3.up, new Color(1.2f, 2f, 4f), 0.15f);
                best.TakeDamage(new DamageInfo
                {
                    amount = damage, isProc = true, attacker = attacker,
                    source = attacker != null ? attacker.gameObject : null, element = DamageElement.Lightning
                });
                current = best;
            }
        }

        /// <summary>Ближайший живой боец чужой команды (герой или моб) — цель для ИИ любой стороны.</summary>
        public static Health NearestHostile(Vector3 pos, Team myTeam, float maxDistance = 1000f)
        {
            Health best = null;
            float bestSq = maxDistance * maxDistance;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h.team == myTeam || !h.Targetable) continue;
                Vector3 d = h.transform.position - pos;
                d.y = 0f;
                float sq = d.sqrMagnitude * h.AggroDistanceMul * h.AggroDistanceMul;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>Живые бойцы команды team (для проверки конца боя и лечения союзников).</summary>
        public static int CountAlive(Team team)
        {
            int n = 0;
            foreach (var h in Health.All) if (h != null && !h.IsDead && h.team == team && h.Targetable) n++;
            return n;
        }

        public static PlayerController NearestAlivePlayer(Vector3 pos, float maxDistance = 1000f)
        {
            var gm = GameManager.Instance;
            if (gm == null) return null;
            PlayerController best = null;
            float bestSq = maxDistance * maxDistance;
            foreach (var p in gm.Players)
            {
                if (p == null || p.IsDowned) continue;
                Vector3 d = p.transform.position - pos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = p;
                }
            }
            return best;
        }

        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
