using UnityEngine;

namespace DungeonJam
{
    public enum PerkEffect
    {
        StatBonus,        // просто прибавка к stat/stat2
        SecondWind,       // раз за этаж встать после падения
        DashStrike,       // рывок наносит урон (value = множитель урона)
        Shockwave,        // каждый 3-й удар ближнего боя — волна (value = множитель урона)
        Rage,             // +value урона при HP < 40%
        ChainLightning    // попадание бьёт молнией соседей (value = доля урона)
    }

    // Дар, который игрок выбирает после прохождения этажа (1 из 3).
    [CreateAssetMenu(menuName = "Dungeon/Perk", fileName = "Perk")]
    public class PerkDefinition : ScriptableObject
    {
        public string displayName = "Дар";
        public string shortName = "?";
        [TextArea] public string description;
        [Tooltip("Пусто — доступен любому классу")] public ClassDefinition requiredClass;
        [Min(1)] public int maxStacks = 1;
        public Color color = Color.white;

        public PerkEffect effect = PerkEffect.StatBonus;
        public float value;
        [Header("Прибавки к характеристикам (для StatBonus или дополнительно)")]
        public bool useStat = true;
        public StatType stat;
        public float statValue;
        public bool useStat2;
        public StatType stat2;
        public float stat2Value;
    }
}
