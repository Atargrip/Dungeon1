using UnityEngine;

namespace DungeonJam
{
    /// <summary>Особенность питомца (работает в PetBuddy).</summary>
    public enum PetTrait
    {
        None,
        /// <summary>Собака: восстанавливает здоровье, если её какое-то время не бьют.</summary>
        Loyal,
        /// <summary>Волк: сильнее рядом с героем игрока.</summary>
        Pack,
        /// <summary>Кабан: удар может оглушить моба.</summary>
        Charge,
        /// <summary>Тигр: больше урона по раненым целям.</summary>
        Predator,
        /// <summary>Медведь: получает меньше урона.</summary>
        ThickHide,
        /// <summary>Дракон: огненные шары поджигают цель.</summary>
        FireBreath
    }

    // Питомец: выходит в бой отдельным бойцом на стороне игрока (свой ИИ — EnemyAI с Team.Player).
    // Слабее героя-карты и может быть бит. Растёт уровнями, как карта (PetInstance).
    [CreateAssetMenu(menuName = "Dungeon/Pet", fileName = "Pet")]
    public class PetDefinition : ScriptableObject
    {
        public string displayName = "Питомец";
        public Rarity rarity = Rarity.Common;
        [Tooltip("Префаб бойца (EnemyAI + NavMeshAgent + Health), модель в дочернем Visual")]
        public EnemyAI prefab;
        [TextArea] public string traitText;
        public PetTrait trait;
        public Color color = Color.white;

        [Header("Характеристики на 1 уровне")]
        public float maxHealth = 60f;
        public float damage = 6f;
        public float moveSpeed = 5f;
        public float attackRange = 1.6f;
        [Range(10f, 360f)] public float attackArc = 120f;
        public float attackCooldown = 1.1f;
        public float telegraphTime = 0.25f;

        [Header("Дальний бой (дракон)")]
        public bool ranged;
        public Projectile projectilePrefab;
        public float projectileSpeed = 13f;
        public float preferredDistance = 6f;

        public const float HealthPerLevel = 0.08f;
        public const float DamagePerLevel = 0.07f;

        public static string RarityName(Rarity r) => r switch
        {
            Rarity.Rare => "редкий",
            Rarity.Epic => "эпический",
            Rarity.Legendary => "легендарный",
            _ => "обычный"
        };

        /// <summary>Временное описание бойца для EnemyAI с учётом уровня питомца (не ассет).</summary>
        public EnemyDefinition BuildFighter(int level)
        {
            var d = CreateInstance<EnemyDefinition>();
            d.name = name + "_Fighter";
            d.hideFlags = HideFlags.DontSave;
            int l = Mathf.Max(1, level) - 1;
            d.displayName = displayName;
            d.prefab = prefab;
            d.maxHealth = maxHealth * (1f + HealthPerLevel * l);
            d.damage = damage * (1f + DamagePerLevel * l);
            d.moveSpeed = moveSpeed;
            d.aggroRange = 40f;
            d.attackRange = attackRange;
            d.attackArc = attackArc;
            d.attackCooldown = attackCooldown;
            d.telegraphTime = telegraphTime;
            d.ranged = ranged;
            d.projectilePrefab = projectilePrefab;
            d.projectileSpeed = projectileSpeed;
            d.preferredDistance = preferredDistance;
            d.goldMin = d.goldMax = 0;
            d.xp = 0f;
            d.equipmentDropChance = 0f;
            return d;
        }
    }
}
