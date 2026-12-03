using System;
using UnityEngine;

namespace DungeonJam
{
    public enum CardStat { Damage, Speed, Health }

    // Карта героя из настольной игры отца: класс + уровень + распределённые очки прокачки.
    // Хранится в колоде игрока (сохраняется в JSON) и у NPC (задаётся в TrainerDefinition).
    [Serializable]
    public class HeroCard
    {
        public const float DamagePerPoint = 0.10f;
        public const float SpeedPerPoint = 0.05f;
        public const float AttackSpeedPerPoint = 0.06f;
        public const float HealthPerPoint = 0.12f;
        public const float DamagePerLevel = 0.04f;
        public const float HealthPerLevel = 0.05f;

        [Tooltip("Имя ассета ClassDefinition")]
        public string classId;
        public int level = 1;
        public float xp;
        [Tooltip("Нераспределённые очки (выбор после боя)")]
        public int unspent;
        public int dmgPts, spdPts, hpPts;

        [NonSerialized] private ClassDefinition cls;

        public ClassDefinition Class
        {
            get
            {
                if (cls == null && !string.IsNullOrEmpty(classId)) cls = GameManager.FindClass(classId);
                return cls;
            }
        }

        public string Name => Class != null ? Class.displayName : classId;
        public float XpToNext => 30f + (level - 1) * 25f;
        public float XpNormalized => Mathf.Clamp01(xp / XpToNext);

        public static HeroCard Create(ClassDefinition c, int level = 1, int dmg = 0, int spd = 0, int hp = 0)
        {
            var card = new HeroCard { classId = c != null ? c.name : "", level = Mathf.Max(1, level), dmgPts = dmg, spdPts = spd, hpPts = hp };
            card.cls = c;
            return card;
        }

        /// <summary>Начисляет опыт. Возвращает число полученных уровней (каждый даёт очко прокачки).</summary>
        public int AddXp(float amount)
        {
            if (amount <= 0f) return 0;
            xp += amount;
            int gained = 0;
            while (xp >= XpToNext)
            {
                xp -= XpToNext;
                level++;
                unspent++;
                gained++;
            }
            return gained;
        }

        public bool Spend(CardStat stat)
        {
            if (unspent <= 0) return false;
            unspent--;
            switch (stat)
            {
                case CardStat.Damage: dmgPts++; break;
                case CardStat.Speed: spdPts++; break;
                default: hpPts++; break;
            }
            return true;
        }

        // --- Итоговые множители (используются PlayerStats и подсказками UI) ---
        public float DamageMul => 1f + DamagePerLevel * (level - 1) + DamagePerPoint * dmgPts;
        public float HealthMul => 1f + HealthPerLevel * (level - 1) + HealthPerPoint * hpPts;
        public float MoveMul => 1f + SpeedPerPoint * spdPts;
        public float AttackSpeedMul => 1f + AttackSpeedPerPoint * spdPts;

        public float MaxHealth => Class != null ? Class.maxHealth * HealthMul : 100f;
        public float Damage => Class != null ? Class.attackDamage * DamageMul : 10f;

        /// <summary>Распределить очки автоматически (для карт NPC): по склонности класса.</summary>
        public void AutoSpend(System.Random rng)
        {
            while (unspent > 0)
            {
                int r = rng.Next(10);
                var c = Class;
                bool melee = c != null && c.attackStyle == AttackStyle.MeleeArc;
                Spend(r < 4 ? CardStat.Damage : r < (melee ? 8 : 7) ? CardStat.Health : CardStat.Speed);
            }
        }

        public HeroCard Clone() => (HeroCard)MemberwiseClone();
    }
}
