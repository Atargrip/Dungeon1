using UnityEngine;

namespace DungeonJam
{
    public enum Rarity { Common, Rare, Epic, Legendary }

    // Таблица редкостей: цвет, множитель статов, количество случайных бонусов, множитель цены.
    public static class RarityInfo
    {
        public static Color Color(Rarity r) => r switch
        {
            Rarity.Rare => new Color(0.35f, 0.65f, 1f),
            Rarity.Epic => new Color(0.78f, 0.4f, 1f),
            Rarity.Legendary => new Color(1f, 0.6f, 0.15f),
            _ => new Color(0.85f, 0.85f, 0.85f)
        };

        public static float StatMultiplier(Rarity r) => r switch
        {
            Rarity.Rare => 1.15f,
            Rarity.Epic => 1.3f,
            Rarity.Legendary => 1.5f,
            _ => 1f
        };

        public static int AffixCount(Rarity r) => (int)r;

        public static float PriceMultiplier(Rarity r) => r switch
        {
            Rarity.Rare => 1.8f,
            Rarity.Epic => 3f,
            Rarity.Legendary => 5f,
            _ => 1f
        };

        public static string Label(Rarity r) => r switch
        {
            Rarity.Rare => "РЕДКИЙ",
            Rarity.Epic => "ЭПИЧЕСКИЙ",
            Rarity.Legendary => "ЛЕГЕНДАРНЫЙ",
            _ => "ОБЫЧНЫЙ"
        };

        public static string Hex(Rarity r) => ColorUtility.ToHtmlStringRGB(Color(r));
    }
}
