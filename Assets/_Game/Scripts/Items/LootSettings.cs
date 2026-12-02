using System;
using UnityEngine;

namespace DungeonJam
{
    // Настройки выпадения снаряжения: веса редкостей, «удача» по этажам, шансы, диапазоны бонусов.
    [CreateAssetMenu(menuName = "Dungeon/Loot Settings", fileName = "LootSettings")]
    public class LootSettings : ScriptableObject
    {
        [Serializable]
        public struct AffixRange
        {
            public StatType stat;
            public float min;
            public float max;
            public bool weapon;
            public bool armor;
            [Tooltip("Окончание названия: «Топор вампира»")] public string suffix;
        }

        [Header("Редкость")]
        [Tooltip("Веса: Обычный, Редкий, Эпический, Легендарный")]
        public float[] rarityWeights = { 60f, 28f, 10f, 2f };
        [Tooltip("Каждый этаж умножает веса не-обычных редкостей на (1 + luck × этаж)")]
        public float luckPerFloor = 0.4f;

        [Header("Шансы")]
        [Range(0f, 1f)] public float enemyEquipmentChance = 0.06f;
        [Range(0f, 1f)] public float shopEquipmentChance = 0.5f;
        [Tooltip("Доля дропа оружия под классы игроков в группе")]
        [Range(0f, 1f)] public float classBias = 0.7f;
        [Range(0f, 1f)] public float weaponShare = 0.6f;

        [Header("Случайные бонусы")]
        public AffixRange[] affixes =
        {
            new AffixRange { stat = StatType.Damage, min = 0.08f, max = 0.18f, weapon = true, suffix = "силы" },
            new AffixRange { stat = StatType.AttackSpeed, min = 0.08f, max = 0.18f, weapon = true, suffix = "скорости" },
            new AffixRange { stat = StatType.CritChance, min = 0.04f, max = 0.09f, weapon = true, suffix = "точности" },
            new AffixRange { stat = StatType.CritDamage, min = 0.2f, max = 0.45f, weapon = true, suffix = "казни" },
            new AffixRange { stat = StatType.Lifesteal, min = 0.03f, max = 0.06f, weapon = true, suffix = "вампира" },
            new AffixRange { stat = StatType.BurnDps, min = 4f, max = 9f, weapon = true, suffix = "пламени" },
            new AffixRange { stat = StatType.SlowOnHit, min = 0.15f, max = 0.3f, weapon = true, suffix = "холода" },
            new AffixRange { stat = StatType.MaxHealth, min = 15f, max = 30f, armor = true, suffix = "здоровья" },
            new AffixRange { stat = StatType.Armor, min = 0.04f, max = 0.08f, armor = true, suffix = "стойкости" },
            new AffixRange { stat = StatType.MoveSpeed, min = 0.05f, max = 0.1f, armor = true, suffix = "ветра" },
            new AffixRange { stat = StatType.Thorns, min = 5f, max = 12f, armor = true, suffix = "шипов" },
            new AffixRange { stat = StatType.HealthRegen, min = 1f, max = 2.5f, armor = true, suffix = "жизни" },
            new AffixRange { stat = StatType.AbilityCooldown, min = 0.08f, max = 0.15f, weapon = true, armor = true, suffix = "мудрости" },
            new AffixRange { stat = StatType.GoldFind, min = 0.15f, max = 0.3f, weapon = true, armor = true, suffix = "удачи" },
        };

        public Rarity RollRarity(int floor, Rarity minimum)
        {
            float total = 0f;
            var w = new float[4];
            for (int i = 0; i < 4; i++)
            {
                float baseW = rarityWeights != null && i < rarityWeights.Length ? rarityWeights[i] : 0f;
                if (i > 0) baseW *= 1f + luckPerFloor * floor;
                if (i < (int)minimum) baseW = 0f;
                w[i] = baseW;
                total += baseW;
            }
            if (total <= 0f) return minimum;
            float r = UnityEngine.Random.value * total;
            for (int i = 0; i < 4; i++)
            {
                r -= w[i];
                if (r <= 0f) return (Rarity)i;
            }
            return Rarity.Legendary;
        }
    }
}
