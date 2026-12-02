using UnityEngine;

namespace DungeonJam
{
    public enum ItemKind { Consumable, Passive }
    public enum ItemEffect { Heal, SpeedBoost, Shield, Bomb, DamageUp, MaxHealthUp, AttackSpeedUp }

    // Предмет: расходник (в слот инвентаря) или пассивное усиление (применяется сразу).
    [CreateAssetMenu(menuName = "Dungeon/Item", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        public string displayName = "Предмет";
        [Tooltip("Короткая подпись для HUD")] public string shortName = "?";
        [TextArea] public string description;
        public Color color = Color.white;
        public ItemKind kind = ItemKind.Consumable;
        public ItemEffect effect = ItemEffect.Heal;
        [Tooltip("Лечение / множитель скорости / доля блока урона / урон бомбы / бонус")]
        public float value = 50f;
        public float duration = 5f;
        public int price = 25;
        [Min(1)] public int maxStack = 3;
    }
}
