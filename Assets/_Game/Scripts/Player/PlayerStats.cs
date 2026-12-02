using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Итоговые характеристики игрока = класс + оружие + броня + руны + дары + уровень.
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
        public float HealthRegen { get; private set; }
        public float Thorns { get; private set; }
        public float AbilityCooldownMul { get; private set; } = 1f;
        public float GoldFind { get; private set; }

        private PlayerController pc;
        private Health health;
        private Equipment equipment;
        private PlayerProgression progression;
        private bool secondWindUsed;

        private void Awake()
        {
            pc = GetComponent<PlayerController>();
            health = GetComponent<Health>();
            equipment = GetComponent<Equipment>();
            progression = GetComponent<PlayerProgression>();
            health.Damaged += OnDamaged;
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

            var weapon = equipment != null ? equipment.Weapon : null;
            var armor = equipment != null ? equipment.Armor : null;
            if (weapon != null) foreach (var a in weapon.affixes) total[(int)a.stat] += a.value;
            if (armor != null) foreach (var a in armor.affixes) total[(int)a.stat] += a.value;
            int level = progression != null ? progression.Level : 1;

            float weaponDamage, cooldown, range, arc, explosion;
            int pierce;
            if (weapon != null)
            {
                var d = weapon.def;
                AttackStyle = d.attackStyle;
                ProjectilePrefab = d.projectilePrefab != null ? d.projectilePrefab : cls.projectilePrefab;
                Element = d.element;
                weaponDamage = weapon.Damage;
                cooldown = d.cooldown;
                range = d.range;
                arc = d.arc;
                ProjectileSpeed = d.projectileSpeed;
                explosion = d.explosionRadius;
                pierce = d.pierce;
                total[(int)StatType.StunOnHit] += d.stun;
                total[(int)StatType.CritChance] += d.critBonus;
                total[(int)StatType.BurnDps] += d.burnDps * weapon.StatMul * weapon.LevelMul;
                total[(int)StatType.SlowOnHit] += d.slow;
            }
            else
            {
                AttackStyle = cls.attackStyle;
                ProjectilePrefab = cls.projectilePrefab;
                Element = DamageElement.Physical;
                weaponDamage = cls.attackDamage;
                cooldown = cls.attackCooldown;
                range = cls.attackRange;
                arc = cls.attackArc;
                ProjectileSpeed = cls.projectileSpeed;
                explosion = cls.explosionRadius;
                pierce = 0;
            }

            Damage = weaponDamage * (1f + total[(int)StatType.Damage] + 0.08f * (level - 1));
            AttackCooldown = cooldown / Mathf.Max(0.2f, 1f + total[(int)StatType.AttackSpeed]);
            Range = range * (1f + total[(int)StatType.RangeBonus]);
            Arc = Mathf.Min(360f, arc + total[(int)StatType.ArcBonus]);
            float explosionBase = explosion + total[(int)StatType.ExplosionFlat];
            ExplosionRadius = explosionBase > 0f ? explosionBase * (1f + total[(int)StatType.ExplosionRadius]) : 0f;
            ExtraProjectiles = Mathf.RoundToInt(total[(int)StatType.ExtraProjectiles]);
            Pierce = pierce + Mathf.RoundToInt(total[(int)StatType.Pierce]);
            CritChance = Mathf.Clamp01(0.05f + total[(int)StatType.CritChance]);
            CritMultiplier = 1.75f + total[(int)StatType.CritDamage];
            Lifesteal = total[(int)StatType.Lifesteal];
            BurnDps = total[(int)StatType.BurnDps];
            SlowOnHit = Mathf.Clamp(total[(int)StatType.SlowOnHit], 0f, 0.8f);
            StunOnHit = total[(int)StatType.StunOnHit];

            Armor = Mathf.Clamp((armor != null ? armor.ArmorValue : 0f) + total[(int)StatType.Armor], 0f, 0.7f);
            MaxHealth = cls.maxHealth + (armor != null ? armor.BonusHealth : 0f) + total[(int)StatType.MaxHealth] + 10f * (level - 1);
            MoveSpeed = cls.moveSpeed * (armor != null ? armor.def.moveSpeedMultiplier : 1f) * (1f + total[(int)StatType.MoveSpeed]);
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
            if (HealthRegen <= 0f || health.IsDead || health.Current >= health.Max) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;
            health.Heal(HealthRegen * Time.deltaTime, false);
        }
    }
}
