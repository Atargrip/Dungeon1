using UnityEngine;

namespace DungeonJam
{
    public enum EquipmentSlot { Weapon, Armor }
    public enum WeaponFamily { Melee, Bow, Staff }

    // База предмета снаряжения (оружие или броня). Конкретный выпавший экземпляр — EquipmentInstance
    // (редкость + случайные бонусы + уровень этажа).
    [CreateAssetMenu(menuName = "Dungeon/Equipment", fileName = "Equipment")]
    public class EquipmentDefinition : ScriptableObject
    {
        public string displayName = "Предмет";
        [Tooltip("Короткое имя для HUD")] public string shortName = "?";
        public EquipmentSlot slot = EquipmentSlot.Weapon;
        [Tooltip("Модель в руке/на земле (необязательно)")] public GameObject visualPrefab;
        public int basePrice = 40;

        [Header("Оружие")]
        [Tooltip("Какой класс может носить: Melee — Воин, Bow — Лучник, Staff — Маг")]
        public WeaponFamily family = WeaponFamily.Melee;
        public AttackStyle attackStyle = AttackStyle.MeleeArc;
        public float damage = 20f;
        public float cooldown = 0.5f;
        public float range = 2.2f;
        [Range(10f, 360f)] public float arc = 120f;
        public Projectile projectilePrefab;
        public float projectileSpeed = 18f;
        public float explosionRadius;
        public int pierce;
        public float stun;
        public float critBonus;
        public DamageElement element = DamageElement.Physical;
        public float burnDps;
        [Range(0f, 0.8f)] public float slow;

        [Header("Броня")]
        [Range(0f, 0.7f)] public float armor;
        public float bonusHealth;
        public float moveSpeedMultiplier = 1f;

        public static string FamilyOwner(WeaponFamily f) => f switch
        {
            WeaponFamily.Bow => "Лучник",
            WeaponFamily.Staff => "Маг",
            _ => "Воин"
        };
    }
}
