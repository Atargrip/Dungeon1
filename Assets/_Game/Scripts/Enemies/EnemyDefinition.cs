using UnityEngine;

namespace DungeonJam
{
    // Тип врага. Добавьте в LevelDefinition.enemyPool, чтобы он появлялся на уровне.
    [CreateAssetMenu(menuName = "Dungeon/Enemy", fileName = "Enemy")]
    public class EnemyDefinition : ScriptableObject
    {
        public string displayName = "Враг";
        public EnemyAI prefab;

        [Header("Характеристики")]
        public float maxHealth = 40f;
        public float moveSpeed = 3.5f;
        public float aggroRange = 11f;

        [Header("Атака")]
        public float damage = 10f;
        public float attackRange = 1.8f;
        [Range(10f, 360f)] public float attackArc = 110f;
        public float attackCooldown = 1.3f;
        [Tooltip("Время замаха (враг светится) — даёт игроку увернуться")]
        public float telegraphTime = 0.4f;

        [Header("Дальний бой")]
        public bool ranged;
        public Projectile projectilePrefab;
        public float projectileSpeed = 12f;
        public float preferredDistance = 8f;

        [Header("Награда")]
        public int goldMin = 1;
        public int goldMax = 4;
        [Tooltip("Зелья: роняют только сильные мобы (strong, элита, босс)")]
        public LootTable lootTable;
        [Tooltip("Сильный моб (голем и т.п.): может уронить зелье")]
        public bool strong;
        [Tooltip("Опыт за убийство. -1 = авто (макс. здоровье / 6)")]
        public float xp = -1f;
        [Tooltip("Шанс выронить снаряжение (элиты и боссы роняют всегда)")]
        [Range(0f, 1f)] public float equipmentDropChance = 0.06f;
        [Tooltip("Стоимость в бюджете спавна комнаты")]
        public int spawnCost = 1;

        [Header("Босс")]
        public bool isBoss;
        public EnemyDefinition[] minions;
        public int minionsPerWave = 4;
    }
}
