using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Итоговые характеристики героя = класс + уровень и очки карты (HeroCard) + бросок кубика стороны (BattleModifiers).
    // Пересчитывается при любом изменении источника (Recalculate). Весь боевой код читает статы отсюда.
    [RequireComponent(typeof(Health))]
    public class PlayerStats : MonoBehaviour
    {
        private static readonly int StatCount = Enum.GetValues(typeof(StatType)).Length;

        private readonly float[] permanent = new float[StatCount]; // руны + дары
        private readonly float[] total = new float[StatCount];
        private readonly Dictionary<PerkDefinition, int> perks = new Dictionary<PerkDefinition, int>();

        public IReadOnlyDictionary<PerkDefinition, int> Perks => perks;
        public event Action Changed;

        // --- Итоговые значения ---
        public AttackStyle AttackStyle { get; private set; }
        public Projectile ProjectilePrefab { get; private set; }
        public DamageElement Element { get; private set; }
        public float Damage { get; private set; }
        public float AttackCooldown { get; private set; }
        public float Range { get; private set; }
        public float Arc { get; private set; }
        public float ProjectileSpeed { get; private set; }
        public float ExplosionRadius { get; private set; }
        public int ExtraProjectiles { get; private set; }
        public int Pierce { get; private set; }
        public float CritChance { get; private set; }
        public float CritMultiplier { get; private set; }
        public float Lifesteal { get; private set; }
        public float BurnDps { get; private set; }
        public float SlowOnHit { get; private set; }
        public float StunOnHit { get; private set; }
        public float Armor { get; private set; }
        public float MaxHealth { get; private set; }
        public float MoveSpeed { get; private set; }
        /// <summary>Темп ходьбы героев-карт относительно moveSpeed класса.</summary>
        public const float BattlePace = 1f / 1.5f;
        public float HealthRegen { get; private set; }
        public float Thorns { get; private set; }
        public float AbilityCooldownMul { get; private set; } = 1f;
        public float GoldFind { get; private set; }

        /// <summary>Временный множитель урона (Песнь барда).</summary>
        public float BuffDamageMul => buffTimer > 0f ? buffMul : 1f;

        private PlayerController pc;
        private Health health;
        private bool secondWindUsed;
        private float buffMul = 1f, buffTimer;

        private void Awake()
        {
            pc = GetComponent<PlayerController>();
            health = GetComponent<Health>();
            health.Damaged += OnDamaged;
        }

        public void AddDamageBuff(float multiplier, float duration)
        {
            buffMul = Mathf.Max(buffMul > 1f && buffTimer > 0f ? buffMul : 1f, multiplier);
            buffTimer = Mathf.Max(buffTimer, duration);
        }

        /// <summary>Первичный расчёт при спавне — с полным здоровьем.</summary>
        public void Init()
        {
            Recalculate();
            health.SetMax(MaxHealth, true);
        }

        public float Get(StatType s) => total[(int)s];

        public void AddPermanent(StatType s, float value)
        {
            permanent[(int)s] += value;
            Recalculate();
        }

        public int Stacks(PerkDefinition p) => p != null && perks.TryGetValue(p, out int n) ? n : 0;

        public void AddPerk(PerkDefinition p)
        {
            if (p == null) return;
            perks[p] = Stacks(p) + 1;
            if (p.useStat) permanent[(int)p.stat] += p.statValue;
            if (p.useStat2) permanent[(int)p.stat2] += p.stat2Value;
            Recalculate();
        }

        public int PerkStacks(PerkEffect e)
        {
            int n = 0;
            foreach (var kv in perks) if (kv.Key.effect == e) n += kv.Value;
            return n;
        }

        public float PerkValue(PerkEffect e)
        {
            float v = 0f;
            foreach (var kv in perks) if (kv.Key.effect == e) v += kv.Key.value * kv.Value;
            return v;
        }

        public void OnNewFloor() => secondWindUsed = false;

        public bool TryUseSecondWind()
        {
            if (secondWindUsed || PerkStacks(PerkEffect.SecondWind) == 0) return false;
            secondWindUsed = true;
            return true;
        }

        public void Recalculate()
        {
            if (pc == null || pc.ClassDef == null) return;
            var cls = pc.ClassDef;
            Array.Copy(permanent, total, StatCount);

            // Оружия нет: атака целиком задаётся классом карты, сила — уровнем и очками карты, бонусом/штрафом кубика стороны.
            var card = pc.Card;
            var mods = BattleModifiers.For(health.team);
            AttackStyle = cls.attackStyle;
            ProjectilePrefab = cls.projectilePrefab;
            Element = DamageElement.Physical;
            ProjectileSpeed = cls.projectileSpeed;
            float cardDamage = card != null ? card.DamageMul : 1f;
            float cardAtkSpeed = card != null ? card.AttackSpeedMul : 1f;
            float cardMove = card != null ? card.MoveMul : 1f;
            float cardHealth = card != null ? card.HealthMul : 1f;

            Damage = cls.attackDamage * cardDamage * (1f + total[(int)StatType.Damage]);
            AttackCooldown = cls.attackCooldown / Mathf.Max(0.2f, cardAtkSpeed * mods.attackSpeedMul + total[(int)StatType.AttackSpeed]);
            float range = cls.attackRange, arc = cls.attackArc, explosion = cls.explosionRadius;
            int pierce = 0;
            Range = range * (1f + total[(int)StatType.RangeBonus]);
            Arc = Mathf.Min(360f, arc + total[(int)StatType.ArcBonus]);
            float explosionBase = explosion + total[(int)StatType.ExplosionFlat];
            ExplosionRadius = explosionBase > 0f ? explosionBase * (1f + total[(int)StatType.ExplosionRadius]) : 0f;
            ExtraProjectiles = Mathf.RoundToInt(total[(int)StatType.ExtraProjectiles]);
            Pierce = pierce + Mathf.RoundToInt(total[(int)StatType.Pierce]);
            CritChance = Mathf.Clamp01(0.05f + total[(int)StatType.CritChance] + mods.critBonus);
            CritMultiplier = 1.75f + total[(int)StatType.CritDamage];
            Lifesteal = total[(int)StatType.Lifesteal];
            BurnDps = total[(int)StatType.BurnDps];
            SlowOnHit = Mathf.Clamp(total[(int)StatType.SlowOnHit], 0f, 0.8f);
            StunOnHit = total[(int)StatType.StunOnHit];

            Armor = Mathf.Clamp(total[(int)StatType.Armor], 0f, 0.7f);
            MaxHealth = cls.maxHealth * cardHealth + total[(int)StatType.MaxHealth];
            // Герои-карты в бою ходят в 1,5 раза медленнее класса; ГГ в мире (без карты) — с прежней скоростью.
            float pace = card != null ? BattlePace : 1f;
            MoveSpeed = cls.moveSpeed * pace * cardMove * mods.moveSpeedMul * (1f + total[(int)StatType.MoveSpeed]);
            HealthRegen = total[(int)StatType.HealthRegen];
            Thorns = total[(int)StatType.Thorns];
            AbilityCooldownMul = Mathf.Max(0.3f, 1f - total[(int)StatType.AbilityCooldown]);
            GoldFind = total[(int)StatType.GoldFind];

            health.SetMax(MaxHealth, false);
            health.ArmorReduction = Armor;
            Changed?.Invoke();
        }

        /// <summary>Строит удар: крит, ярость, стихия оружия.</summary>
        public DamageInfo BuildHit(float baseDamage, DamageElement element = DamageElement.Physical)
        {
            float amount = baseDamage;
            float rage = PerkValue(PerkEffect.Rage);
            if (rage > 0f && health.Normalized < 0.4f) amount *= 1f + rage;
            bool crit = UnityEngine.Random.value < CritChance;
            if (crit) amount *= CritMultiplier;
            return new DamageInfo
            {
                amount = amount,
                isCrit = crit,
                source = gameObject,
                attacker = this,
                element = element != DamageElement.Physical ? element : Element
            };
        }

        /// <summary>Эффекты при попадании по врагу.</summary>
        public void OnHit(Health target, DamageInfo info)
        {
            if (info.isProc || target == null) return;
            if (Lifesteal > 0f) health.Heal(info.amount * Lifesteal, false);

            if (!target.IsDead)
            {
                if (BurnDps > 0f || SlowOnHit > 0f)
                {
                    var se = StatusEffects.Of(target);
                    if (BurnDps > 0f) se.ApplyBurn(BurnDps, 3f, this);
                    if (SlowOnHit > 0f) se.ApplySlow(SlowOnHit, 2f);
                }
                if (StunOnHit > 0f)
                {
                    var ai = target.GetComponent<EnemyAI>();
                    if (ai != null) ai.Stun(StunOnHit);
                }
            }

            int chain = PerkStacks(PerkEffect.ChainLightning);
            if (chain > 0) CombatUtil.ChainLightning(target, info.amount * 0.5f, 2 * chain, this);

            Vector3 p = target.transform.position + Vector3.up;
            if (info.isCrit)
            {
                Juice.HitStop(0.035f);
                Juice.Shake(0.12f, 0.1f);
                Juice.Sparks(p, new Color(1f, 0.85f, 0.3f), 12, 7f);
                // Крит: белая вспышка, крупные искры-кубики и кольцо.
                PixelFx.Burst(p, new Color(3f, 3f, 2.6f), 10, 6.5f, 0.17f, 0.5f);
                PixelFx.Burst(p, new Color(3f, 2.2f, 0.5f), 8, 4f, 0.12f, 0.8f);
                PixelFx.Flash(p, new Color(1f, 0.95f, 0.8f), 7f, 5f, 0.12f);
                VFX.Ring(target.transform.position, 1.3f, new Color(3f, 2.6f, 1.2f), 0.2f);
            }
            else Juice.Sparks(p, new Color(1f, 0.9f, 0.7f), 4, 4f);
        }

        private void OnDamaged(DamageInfo info)
        {
            if (Thorns <= 0f || info.isProc || info.source == null) return;
            var h = info.source.GetComponent<Health>();
            if (h == null || h == health || h.team == health.team || h.IsDead) return;
            h.TakeDamage(new DamageInfo { amount = Thorns, isProc = true, source = gameObject, attacker = this });
        }

        private void Update()
        {
            if (buffTimer > 0f) buffTimer -= Time.deltaTime;
            if (HealthRegen <= 0f || health.IsDead || health.Current >= health.Max) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;
            health.Heal(HealthRegen * Time.deltaTime, false);
        }
    }
}
