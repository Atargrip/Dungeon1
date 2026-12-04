using UnityEngine;
using UnityEngine.AI;

namespace DungeonJam
{
    // Питомец в бою: оживляет блочную модель (лапы, голова, хвост, крылья) и включает особенность вида.
    // Сам бой ведёт EnemyAI на стороне игрока (Team.Player).
    [RequireComponent(typeof(EnemyAI))]
    public class PetBuddy : MonoBehaviour
    {
        public PetDefinition Def { get; private set; }
        public PetInstance Pet { get; private set; }
        public EnemyAI AI { get; private set; }
        public Health Health { get; private set; }

        private NavMeshAgent agent;
        private Transform head, tail, wingL, wingR, body;
        private readonly Transform[] legs = new Transform[4];
        private Quaternion headRest, tailRest, wingLRest, wingRRest;
        private readonly Quaternion[] legRest = new Quaternion[4];
        private Vector3 bodyRest;
        private float phase, lastHitTime = -10f, regenTick;

        public static PetBuddy Attach(EnemyAI ai, PetDefinition def, PetInstance pet)
        {
            var b = ai.gameObject.AddComponent<PetBuddy>();
            b.Def = def;
            b.Pet = pet;
            b.AI = ai;
            b.Health = ai.Health;
            b.agent = ai.GetComponent<NavMeshAgent>();
            b.Bind();
            if (def.trait == PetTrait.ThickHide) b.Health.DamageTakenMultiplier = 0.7f;
            b.Health.AggroDistanceMul = 2.2f;
            b.Health.Damaged += _ => b.lastHitTime = Time.time;
            ai.DealtDamage += b.OnDealt;
            float h = b.ModelHeight();
            WorldText.Create(ai.transform, new Vector3(0f, h + 0.55f, 0f),
                $"{def.displayName} · ур. {pet.level}", Color.Lerp(def.color, Color.white, 0.35f), 0.55f);
            return b;
        }

        private void Bind()
        {
            var root = AI.visual != null ? AI.visual : transform;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Head": head = t; break;
                    case "Tail": tail = t; break;
                    case "WingL": wingL = t; break;
                    case "WingR": wingR = t; break;
                    case "Body": body = t; break;
                    case "LegFL": legs[0] = t; break;
                    case "LegFR": legs[1] = t; break;
                    case "LegBL": legs[2] = t; break;
                    case "LegBR": legs[3] = t; break;
                }
            }
            if (head) headRest = head.localRotation;
            if (tail) tailRest = tail.localRotation;
            if (wingL) wingLRest = wingL.localRotation;
            if (wingR) wingRRest = wingR.localRotation;
            if (body) bodyRest = body.localPosition;
            for (int i = 0; i < 4; i++) if (legs[i]) legRest[i] = legs[i].localRotation;
            phase = Random.value * 10f;
        }

        private float ModelHeight()
        {
            float top = 1f;
            var root = AI.visual != null ? AI.visual : transform;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) top = Mathf.Max(top, r.bounds.max.y - transform.position.y);
            return top;
        }

        private void OnDealt(Health target, DamageInfo info)
        {
            if (target == null || target.IsDead) return;
            switch (Def.trait)
            {
                case PetTrait.Charge:
                    if (Random.value < 0.3f)
                    {
                        var e = target.GetComponent<EnemyAI>();
                        if (e != null) e.Stun(1f);
                        else StatusEffects.Of(target).ApplySlow(0.45f, 1.5f);
                        DamageNumbers.Spawn(target.transform.position + Vector3.up * 2.2f, "ТАРАН!", new Color(1f, 0.8f, 0.4f), 0.8f);
                    }
                    break;
                case PetTrait.FireBreath:
                    StatusEffects.Of(target).ApplyBurn(info.amount * 0.3f, 3f, null);
                    break;
            }
        }

        private void Update()
        {
            if (AI == null || AI.IsDead) return;
            // Особенности, зависящие от обстановки.
            switch (Def.trait)
            {
                case PetTrait.Pack:
                    AI.BonusDamageMul = HeroNear(6f) ? 1.35f : 1f;
                    break;
                case PetTrait.Predator:
                    var t = AI.Target;
                    AI.BonusDamageMul = t != null && !t.IsDead && t.Normalized < 0.4f ? 1.6f : 1f;
                    break;
                case PetTrait.Loyal:
                    var gm = GameManager.Instance;
                    if (gm != null && gm.State == GameState.Playing && Time.time - lastHitTime > 3f && Health.Normalized < 1f)
                    {
                        regenTick -= Time.deltaTime;
                        if (regenTick <= 0f)
                        {
                            regenTick = 1f;
                            Health.Heal(Health.Max * 0.04f, false);
                        }
                    }
                    break;
            }
        }

        private bool HeroNear(float r)
        {
            var gm = GameManager.Instance;
            if (gm == null) return false;
            foreach (var p in gm.Players)
                if (p != null && !p.IsDowned && (p.transform.position - transform.position).sqrMagnitude < r * r) return true;
            return false;
        }

        private void LateUpdate()
        {
            if (AI == null) return;
            float speed = agent != null && agent.enabled ? agent.velocity.magnitude : 0f;
            float move = Mathf.Clamp01(speed / Mathf.Max(0.5f, Def.moveSpeed * 0.6f));
            phase += Time.deltaTime * Mathf.Lerp(2f, 11f, move);
            float s = Mathf.Sin(phase);
            for (int i = 0; i < 4; i++)
            {
                if (!legs[i]) continue;
                float sign = (i == 0 || i == 3) ? 1f : -1f; // диагональная походка
                legs[i].localRotation = legRest[i] * Quaternion.Euler(sign * s * 32f * move, 0f, 0f);
            }
            if (body) body.localPosition = bodyRest + Vector3.up * (Mathf.Abs(s) * 0.05f * move + Mathf.Sin(phase * 0.4f) * 0.01f);
            if (head) head.localRotation = headRest * Quaternion.Euler(Mathf.Sin(phase * 0.5f) * 4f + s * 5f * move, Mathf.Sin(phase * 0.23f) * 8f * (1f - move), 0f);
            if (tail) tail.localRotation = tailRest * Quaternion.Euler(0f, Mathf.Sin(phase * 1.7f) * 25f, 0f);
            float flap = Mathf.Sin(phase * 0.9f) * Mathf.Lerp(12f, 35f, move);
            if (wingL) wingL.localRotation = wingLRest * Quaternion.Euler(0f, 0f, flap);
            if (wingR) wingR.localRotation = wingRRest * Quaternion.Euler(0f, 0f, -flap);
        }
    }
}
