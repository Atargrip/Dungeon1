using UnityEngine;

namespace DungeonJam
{
    public enum AttackStyle { MeleeArc, Projectile, ExplosiveProjectile }
    public enum AbilityStyle { DashStrike, ArrowFan, FireRing, ShadowStep, HealAlly, RaiseDead, HolyShield, Roots, Song }
    /// <summary>Редкость карты героя: стартовая (от отца), из магазина, легендарная (с боссов).</summary>
    public enum CardRarity { Starter, Shop, Legendary }

    // Класс персонажа. Создайте новый ассет (Create > Dungeon > Class) и добавьте в GameManager.classes.
    [CreateAssetMenu(menuName = "Dungeon/Class", fileName = "Class")]
    public class ClassDefinition : ScriptableObject
    {
        public string displayName = "Герой";
        [TextArea] public string description;
        public Color color = Color.white;
        [Tooltip("Необязательно: модель вместо капсулы-плейсхолдера")]
        public GameObject modelPrefab;

        [Header("Карта")]
        public CardRarity rarity = CardRarity.Starter;
        [Tooltip("Цена в магазине (для карт редкости Shop)")]
        public int price = 120;
        [Tooltip("Портрет на карте (рендерит билдер)")]
        public Sprite portrait;
        [Tooltip("Полная иллюстрация героя на постаменте (Art/Heroes)")]
        public Sprite fullArt;
        [Tooltip("Короткая фраза о концепте героя на карте")]
        public string tagline;

        [Header("Снаряжение")]
        [Tooltip("Какое оружие может носить класс")]
        public WeaponFamily weaponFamily = WeaponFamily.Melee;
        [Tooltip("Оружие на старте (обычной редкости)")]
        public EquipmentDefinition startingWeapon;

        [Header("Характеристики")]
        public float maxHealth = 100f;
        public float moveSpeed = 6f;

        [Header("Основная атака")]
        public AttackStyle attackStyle = AttackStyle.MeleeArc;
        public float attackDamage = 20f;
        public float attackCooldown = 0.5f;
        public float attackRange = 2.2f;
        [Range(10f, 360f)] public float attackArc = 120f;
        public Projectile projectilePrefab;
        public float projectileSpeed = 18f;
        public float explosionRadius = 0f;

        [Header("Умение")]
        public AbilityStyle abilityStyle = AbilityStyle.DashStrike;
        public string abilityName = "Умение";
        public float abilityCooldown = 6f;
        public float abilityDamageMultiplier = 2f;
        public float abilityRadius = 4f;
        [ColorUsage(true, true)] public Color abilityColor = new Color(3f, 1.2f, 0.4f);
        [Tooltip("Длительность эффекта умения (щит, песнь, корни, призванные), сек")]
        public float abilityDuration = 3f;
        [Tooltip("Сила эффекта: доля лечения / бонус песни / замедление корней")]
        public float abilityPower = 0.3f;
        [Tooltip("Кого призывает умение «Подъём мёртвых»")]
        public EnemyDefinition summon;
        public int summonCount = 2;
        [TextArea] public string abilityDescription;
    }
}
