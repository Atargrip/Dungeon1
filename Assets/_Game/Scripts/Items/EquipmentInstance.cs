using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DungeonJam
{
    [Serializable]
    public struct Affix
    {
        public StatType stat;
        public float value;
        public string suffix;
    }

    // Конкретный предмет: база + редкость + случайные бонусы + уровень этажа (усиливает базовые статы).
    [Serializable]
    public class EquipmentInstance
    {
        public EquipmentDefinition def;
        public Rarity rarity;
        public int itemLevel;
        public List<Affix> affixes = new List<Affix>();

        public bool IsWeapon => def.slot == EquipmentSlot.Weapon;
        public float StatMul => RarityInfo.StatMultiplier(rarity);
        public float LevelMul => 1f + 0.15f * itemLevel;
        public float Damage => def.damage * StatMul * LevelMul;
        public float Dps => Damage / Mathf.Max(0.05f, def.cooldown);
        public float ArmorValue => Mathf.Clamp(def.armor * (1f + (StatMul - 1f) * 0.6f) + 0.02f * itemLevel * (def.armor > 0 ? 1f : 0f), 0f, 0.6f);
        public float BonusHealth => def.bonusHealth * StatMul * LevelMul;
        public int Price => Mathf.RoundToInt(def.basePrice * RarityInfo.PriceMultiplier(rarity) * LevelMul);
        public Color Color => RarityInfo.Color(rarity);
        public string Name => affixes.Count > 0 && !string.IsNullOrEmpty(affixes[0].suffix) ? $"{def.displayName} {affixes[0].suffix}" : def.displayName;

        public static EquipmentInstance Create(EquipmentDefinition def, Rarity rarity, int itemLevel, LootSettings settings)
        {
            var inst = new EquipmentInstance { def = def, rarity = rarity, itemLevel = Mathf.Max(0, itemLevel) };
            if (settings == null) return inst;
            var pool = new List<LootSettings.AffixRange>();
            foreach (var a in settings.affixes)
                if (def.slot == EquipmentSlot.Weapon ? a.weapon : a.armor) pool.Add(a);
            int n = Mathf.Min(RarityInfo.AffixCount(rarity), pool.Count);
            for (int i = 0; i < n; i++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                var a = pool[idx];
                pool.RemoveAt(idx);
                float v = UnityEngine.Random.Range(a.min, a.max) * (1f + 0.2f * (int)rarity);
                inst.affixes.Add(new Affix { stat = a.stat, value = v, suffix = a.suffix });
            }
            return inst;
        }

        public string StatsLine()
        {
            if (IsWeapon)
            {
                var sb = new StringBuilder($"Урон {Damage:0} · {def.cooldown:0.##} с");
                if (def.explosionRadius > 0f) sb.Append($" · взрыв {def.explosionRadius:0.#}");
                if (def.pierce > 0) sb.Append(" · пронзание");
                if (def.stun > 0f) sb.Append(" · оглушение");
                if (def.burnDps > 0f) sb.Append(" · поджог");
                if (def.slow > 0f) sb.Append(" · замедление");
                return sb.ToString();
            }
            var s = $"Броня {ArmorValue * 100f:0}%";
            if (BonusHealth > 0f) s += $" · +{BonusHealth:0} HP";
            if (!Mathf.Approximately(def.moveSpeedMultiplier, 1f)) s += $" · скорость {(def.moveSpeedMultiplier - 1f) * 100f:+0;-0}%";
            return s;
        }

        public string AffixLines()
        {
            if (affixes.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (var a in affixes) sb.Append('\n').Append(StatText.Format(a.stat, a.value));
            return sb.ToString();
        }

        /// <summary>Сравнение с тем, что надето сейчас (зелёный — лучше, красный — хуже).</summary>
        public string CompareTo(EquipmentInstance current)
        {
            if (current == null) return "<color=#7CFC7C>Слот пуст</color>";
            if (IsWeapon)
            {
                float d = Dps - current.Dps;
                return Colored($"Урон/с {Sign(d)}{Mathf.Abs(d):0.#}", d);
            }
            float da = (ArmorValue - current.ArmorValue) * 100f;
            float dh = BonusHealth - current.BonusHealth;
            return Colored($"Броня {Sign(da)}{Mathf.Abs(da):0}%", da) + "  " + Colored($"HP {Sign(dh)}{Mathf.Abs(dh):0}", dh);
        }

        private static string Sign(float v) => v >= 0f ? "+" : "−";
        private static string Colored(string s, float v) =>
            Mathf.Abs(v) < 0.05f ? $"<color=#bbbbbb>{s}</color>" : v > 0f ? $"<color=#7CFC7C>{s}</color>" : $"<color=#FF7766>{s}</color>";
    }
}
