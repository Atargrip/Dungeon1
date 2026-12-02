using UnityEngine;

namespace DungeonJam
{
    public enum EliteAffix { None, Swift, Armored, Vampiric, Explosive, Burning }

    public static class EliteInfo
    {
        public static readonly EliteAffix[] All =
            { EliteAffix.Swift, EliteAffix.Armored, EliteAffix.Vampiric, EliteAffix.Explosive, EliteAffix.Burning };

        public static string Prefix(EliteAffix a) => a switch
        {
            EliteAffix.Swift => "Быстрый",
            EliteAffix.Armored => "Бронированный",
            EliteAffix.Vampiric => "Вампир",
            EliteAffix.Explosive => "Взрывной",
            EliteAffix.Burning => "Пылающий",
            _ => ""
        };

        public static Color Color(EliteAffix a) => a switch
        {
            EliteAffix.Swift => new Color(0.4f, 1f, 0.9f),
            EliteAffix.Armored => new Color(0.5f, 0.65f, 1f),
            EliteAffix.Vampiric => new Color(1f, 0.2f, 0.35f),
            EliteAffix.Explosive => new Color(1f, 0.6f, 0.1f),
            EliteAffix.Burning => new Color(1f, 0.35f, 0.1f),
            _ => UnityEngine.Color.white
        };
    }
}
