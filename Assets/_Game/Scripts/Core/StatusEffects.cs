using UnityEngine;

namespace DungeonJam
{
    // Статусы на цели: поджог (урон каждые 0.5 с) и замедление. Добавляется автоматически при первом эффекте.
    [RequireComponent(typeof(Health))]
    public class StatusEffects : MonoBehaviour
    {
        private const float TickInterval = 0.5f;

        private Health health;
        private float burnDps, burnTime, burnTick;
        private PlayerStats burnSource;
        private float slowAmount, slowTime;

        public bool IsBurning => burnTime > 0f;
        public bool IsSlowed => slowTime > 0f;
        public float SpeedMultiplier => slowTime > 0f ? 1f - slowAmount : 1f;

        public static StatusEffects Of(Health h)
        {
            if (h == null) return null;
            var s = h.GetComponent<StatusEffects>();
            return s != null ? s : h.gameObject.AddComponent<StatusEffects>();
        }

        private void Awake() => health = GetComponent<Health>();

        public void ApplyBurn(float dps, float duration, PlayerStats source)
        {
            if (dps <= 0f || health.IsDead) return;
            burnDps = Mathf.Max(burnDps, dps);
            burnTime = Mathf.Max(burnTime, duration);
            burnSource = source;
        }

        public void ApplySlow(float amount, float duration)
        {
            if (amount <= 0f || health.IsDead) return;
            slowAmount = Mathf.Clamp(Mathf.Max(slowAmount, amount), 0f, 0.8f);
            slowTime = Mathf.Max(slowTime, duration);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (health.IsDead)
            {
                burnTime = slowTime = 0f;
                return;
            }

            if (slowTime > 0f)
            {
                slowTime -= dt;
                if (slowTime <= 0f) slowAmount = 0f;
            }

            if (burnTime <= 0f) return;
            burnTime -= dt;
            burnTick -= dt;
            if (burnTick > 0f) return;
            burnTick = TickInterval;
            Juice.Sparks(transform.position + Vector3.up * 1.2f, new Color(1f, 0.5f, 0.1f), 4, 3f);
            health.TakeDamage(new DamageInfo
            {
                amount = burnDps * TickInterval,
                isProc = true,
                attacker = burnSource,
                source = burnSource != null ? burnSource.gameObject : null,
                element = DamageElement.Fire
            });
            if (burnTime <= 0f) burnDps = 0f;
        }
    }
}
