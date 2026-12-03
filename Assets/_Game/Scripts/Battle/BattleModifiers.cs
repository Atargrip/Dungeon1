using System;
using UnityEngine;

namespace DungeonJam
{
    // Модификаторы стороны на один бой — результат броска d20 перед боем.
    // Урон и промах применяются в Health.TakeDamage (для любого источника урона стороны),
    // скорость атаки/движения и крит — в PlayerStats и EnemyAI.
    [Serializable]
    public class BattleModifiers
    {
        public int roll = 10;
        public string label = "Обычный бросок";
        [Range(0f, 1f)] public float missChance;
        public float damageMul = 1f;
        [Tooltip("Множитель скорости атаки: <1 — атакует медленнее")]
        public float attackSpeedMul = 1f;
        public float moveSpeedMul = 1f;
        public float critBonus;

        public static readonly BattleModifiers Neutral = new BattleModifiers();

        private static readonly BattleModifiers[] Sides = { Neutral, Neutral };

        /// <summary>Модификаторы стороны в текущем бою (вне боя — нейтральные).</summary>
        public static BattleModifiers For(Team team) => Sides[(int)team] ?? Neutral;

        public static void Set(Team team, BattleModifiers mods) => Sides[(int)team] = mods ?? Neutral;

        public static void Reset()
        {
            Sides[0] = Neutral;
            Sides[1] = Neutral;
        }

        public BattleModifiers Clone() => (BattleModifiers)MemberwiseClone();

        /// <summary>Короткое описание эффекта для баннера и карточек.</summary>
        public string Describe()
        {
            var parts = new System.Collections.Generic.List<string>();
            if (missChance > 0f) parts.Add($"промахи {Mathf.RoundToInt(missChance * 100f)}%");
            if (!Mathf.Approximately(attackSpeedMul, 1f)) parts.Add($"скорость атаки {Signed(attackSpeedMul - 1f)}");
            if (!Mathf.Approximately(damageMul, 1f)) parts.Add($"урон {Signed(damageMul - 1f)}");
            if (!Mathf.Approximately(moveSpeedMul, 1f)) parts.Add($"бег {Signed(moveSpeedMul - 1f)}");
            if (critBonus > 0f) parts.Add($"крит +{Mathf.RoundToInt(critBonus * 100f)}%");
            return parts.Count == 0 ? "без эффекта" : string.Join(", ", parts);
        }

        private static string Signed(float v) => (v >= 0f ? "+" : "") + Mathf.RoundToInt(v * 100f) + "%";
    }

    // Таблица исходов d20: каждая строка покрывает диапазон [min..max].
    [Serializable]
    public class DiceOutcome
    {
        public int min = 1, max = 1;
        public BattleModifiers mods = new BattleModifiers();
    }

    public static class DiceTable
    {
        /// <summary>Таблица по умолчанию: 1 — промахи, 2–5 — медленная атака, 10 — средне, 20 — всё лучшее.</summary>
        public static DiceOutcome[] Default() => new[]
        {
            Row(1, 1, "Провал!", miss: 0.35f),
            Row(2, 5, "Неуклюжий бросок", atkSpeed: 0.75f),
            Row(6, 9, "Слабый бросок", dmg: 0.9f),
            Row(10, 14, "Обычный бросок"),
            Row(15, 19, "Удачный бросок", dmg: 1.15f),
            Row(20, 20, "КРИТИЧЕСКИЙ УСПЕХ!", dmg: 1.25f, atkSpeed: 1.15f, move: 1.15f, crit: 0.15f),
        };

        private static DiceOutcome Row(int min, int max, string label, float miss = 0f, float dmg = 1f, float atkSpeed = 1f,
            float move = 1f, float crit = 0f) => new DiceOutcome
        {
            min = min, max = max,
            mods = new BattleModifiers
            {
                label = label, missChance = miss, damageMul = dmg, attackSpeedMul = atkSpeed, moveSpeedMul = move, critBonus = crit
            }
        };

        public static BattleModifiers Resolve(DiceOutcome[] table, int roll)
        {
            if (table != null)
                foreach (var o in table)
                    if (o != null && roll >= o.min && roll <= o.max)
                    {
                        var m = o.mods.Clone();
                        m.roll = roll;
                        return m;
                    }
            return new BattleModifiers { roll = roll };
        }
    }
}
