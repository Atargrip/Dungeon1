using System;
using UnityEngine;

namespace DungeonJam
{
    public enum Team { Player, Enemy }

    // Здоровье для игроков и врагов: урон (с бронёй и критами), лечение, смерть, вспышка при попадании.
    public class Health : MonoBehaviour
    {
        [SerializeField] private float maxHealth = 100f;
        public Team team = Team.Enemy;
        [Tooltip("Неуязвимость после получения урона, сек")]
        public float invulnerableAfterHit = 0f;

        public float Max => maxHealth;
        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public float Normalized => maxHealth > 0f ? Current / maxHealth : 0f;
        /// <summary>Множитель входящего урона (щит, бронированная элита).</summary>
        public float DamageTakenMultiplier { get; set; } = 1f;
        /// <summary>Доля снижения урона от брони (0..0.7), задаётся PlayerStats.</summary>
        public float ArmorReduction { get; set; }
        public bool Invulnerable { get; set; }
        /// <summary>Может ли ИИ выбрать бойца целью (ГГ в мире — нет).</summary>
        public bool Targetable { get; set; } = true;
        /// <summary>Во сколько раз «дальше» эта цель кажется ИИ противника (питомец: ИИ бьёт его, только если он заметно ближе героя).</summary>
        public float AggroDistanceMul { get; set; } = 1f;
        /// <summary>Ниже этого значения HP не опускается и смерть не наступает (босс пролога). 0 — выкл.</summary>
        public float DeathFloor { get; set; }
        /// <summary>Последний игрок, нанёсший урон (для награды за убийство).</summary>
        public PlayerStats LastAttacker { get; private set; }

        public event Action<DamageInfo> Damaged;
        public event Action Died;
        public event Action Changed;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MeshRenderer[] renderers;
        private MaterialPropertyBlock block;
        private float flashTimer;
        private float invulnTimer;

        /// <summary>Все живые и мёртвые бойцы на сцене (герои обеих сторон, мобы) — для поиска целей ИИ.</summary>
        public static readonly System.Collections.Generic.List<Health> All = new System.Collections.Generic.List<Health>();

        private void Awake()
        {
            Current = maxHealth;
            block = new MaterialPropertyBlock();
            CacheRenderers();
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void CacheRenderers() => renderers = GetComponentsInChildren<MeshRenderer>(true);

        private float shieldTimer;
        public bool Shielded => shieldTimer > 0f;

        /// <summary>Святой щит: весь урон блокируется seconds секунд.</summary>
        public void Shield(float seconds) => shieldTimer = Mathf.Max(shieldTimer, seconds);

        private void Update()
        {
            if (invulnTimer > 0f) invulnTimer -= Time.deltaTime;
            if (shieldTimer > 0f) shieldTimer -= Time.deltaTime;
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                    foreach (var r in renderers) if (r) r.SetPropertyBlock(null);
            }
        }

        /// <summary>Меняет максимум. refill=false: прирост максимума добавляется и к текущему HP.</summary>
        public void SetMax(float value, bool refill)
        {
            float old = maxHealth;
            maxHealth = Mathf.Max(1f, value);
            if (refill) Current = maxHealth;
            else Current = Mathf.Clamp(Current + Mathf.Max(0f, maxHealth - old), 0f, maxHealth);
            Changed?.Invoke();
        }

        public void AddMax(float amount) => SetMax(maxHealth + amount, false);

        public bool TakeDamage(float amount, GameObject source = null) => TakeDamage(DamageInfo.Simple(amount, source));

        public bool TakeDamage(DamageInfo info)
        {
            if (IsDead || Invulnerable || invulnTimer > 0f) return false;
            if (shieldTimer > 0f)
            {
                if (!info.isProc) DamageNumbers.Spawn(transform.position + Vector3.up * 2.3f, "БЛОК", new Color(1f, 0.9f, 0.5f), 0.8f);
                return false;
            }
            if (!info.isProc)
            {
                // Бросок кубика атакующей стороны: шанс промаха и множитель урона.
                var mods = BattleModifiers.For(team == Team.Player ? Team.Enemy : Team.Player);
                if (mods.missChance > 0f && UnityEngine.Random.value < mods.missChance) info.isMiss = true;
                info.amount *= mods.damageMul;
            }
            if (info.isMiss)
            {
                DamageNumbers.Spawn(transform.position + Vector3.up * 2.3f, "ПРОМАХ", new Color(0.7f, 0.7f, 0.75f), 0.8f);
                return false;
            }
            if (info.amount <= 0f) return false;
            float amount = info.amount * DamageTakenMultiplier * (1f - Mathf.Clamp(ArmorReduction, 0f, 0.7f));
            info.amount = amount;
            Current = Mathf.Max(DeathFloor, Current - amount);
            if (!info.isProc) invulnTimer = invulnerableAfterHit;
            if (info.attacker != null) LastAttacker = info.attacker;
            if (!info.isProc)
            {
                Flash();
                var sound = team == Team.Player ? SoundId.PlayerHurt : info.isCrit ? SoundId.Crit : SoundId.Hit;
                AudioManager.PlayAt(sound, transform.position);
            }
            SpawnNumber(info);
            Damaged?.Invoke(info);
            Changed?.Invoke();
            if (Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
            return true;
        }

        private void SpawnNumber(in DamageInfo info)
        {
            Vector3 pos = transform.position + Vector3.up * 2.3f;
            int value = Mathf.Max(1, Mathf.RoundToInt(info.amount));
            if (team == Team.Player)
                DamageNumbers.Spawn(pos, value.ToString(), new Color(1f, 0.35f, 0.3f));
            else if (info.isCrit)
                DamageNumbers.Spawn(pos, value + "!", new Color(1f, 0.85f, 0.2f), 1.6f);
            else if (info.element == DamageElement.Fire)
                DamageNumbers.Spawn(pos, value.ToString(), new Color(1f, 0.55f, 0.2f), info.isProc ? 0.7f : 1f);
            else if (info.element == DamageElement.Lightning)
                DamageNumbers.Spawn(pos, value.ToString(), new Color(0.6f, 0.85f, 1f), info.isProc ? 0.8f : 1f);
            else
                DamageNumbers.Spawn(pos, value.ToString(), Color.white, info.isProc ? 0.75f : 1f);
        }

        public void Heal(float amount, bool showNumber = true)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Min(maxHealth, Current + amount);
            if (showNumber)
                DamageNumbers.Spawn(transform.position + Vector3.up * 2.3f, "+" + Mathf.RoundToInt(amount), new Color(0.4f, 1f, 0.4f));
            Changed?.Invoke();
        }

        /// <summary>Полное восстановление после боя (карта снова свежая).</summary>
        public void ResetFull()
        {
            IsDead = false;
            Current = maxHealth;
            shieldTimer = 0f;
            invulnTimer = 0f;
            Changed?.Invoke();
        }

        public void Revive(float fraction)
        {
            IsDead = false;
            Current = Mathf.Max(1f, maxHealth * fraction);
            invulnTimer = 1.5f;
            Changed?.Invoke();
        }

        private void Flash()
        {
            if (renderers == null) return;
            block.SetColor(BaseColorId, Color.white);
            block.SetColor(EmissionId, new Color(0.9f, 0.9f, 0.9f)); // заметно и на текстурных материалах
            foreach (var r in renderers) if (r) r.SetPropertyBlock(block);
            flashTimer = 0.08f;
        }
    }
}
