using UnityEngine;

namespace DungeonJam
{
    // Настройки одного уровня подземелья (генерация, враги, атмосфера).
    [CreateAssetMenu(menuName = "Dungeon/Level", fileName = "Level")]
    public class LevelDefinition : ScriptableObject
    {
        public string displayName = "Подземелье";

        [Header("Генерация")]
        [Min(2)] public int roomCount = 6;
        [Tooltip("Сетка слотов под комнаты (колонки × ряды). Старт — в углу (0,0), выход — в самом дальнем углу. 0 = старая случайная раскладка")]
        public Vector2Int layoutGrid = Vector2Int.zero;
        public Vector2Int roomSizeMin = new Vector2Int(6, 6);
        public Vector2Int roomSizeMax = new Vector2Int(10, 10);
        [Range(0f, 1f)] public float shopChance = 0.4f;
        [Range(0f, 1f)] public float chestChance = 0.5f;
        [Range(0f, 1f)] public float pillarChance = 0.5f;

        [Header("Враги")]
        public EnemyDefinition[] enemyPool;
        public int enemyBudgetPerRoom = 3;
        [Tooltip("Если задан — появляется в комнате выхода, портал откроется после победы")]
        public EnemyDefinition boss;
        public float enemyHealthMultiplier = 1f;
        public float enemyDamageMultiplier = 1f;
        [Tooltip("Портал откроется только когда все враги убиты")]
        public bool requireClearToExit;
        [Tooltip("Шанс, что враг появится элитным. -1 = авто (6% + 4% за этаж, плюс прибавка к концу этажа)")]
        public float eliteChance = -1f;

        [Header("Нарастание сложности по ходу этажа (0 — у старта, 1 — у выхода)")]
        [Tooltip("Множитель числа врагов в комнатах у старта и у выхода")]
        public Vector2 budgetScaleRange = new Vector2(0.6f, 1.5f);
        [Tooltip("Прибавка к HP врагов к концу этажа (0.3 = +30%). Подбирайте так, чтобы конец этажа ≈ начало следующего")]
        public float progressHealthBonus = 0.3f;
        public float progressDamageBonus = 0.2f;
        [Tooltip("Прибавка к шансу элиты к концу этажа")]
        public float progressEliteBonus = 0.06f;
        [Tooltip("Максимальная «стоимость» врага у старта; к выходу растёт на +4 (дорогие враги — дальше от старта)")]
        public int startMaxEnemyCost = 1;

        [Header("Сюжет: «монстры носят ваш шмот»")]
        [Tooltip("Легендарные вещи героя. Один враг на этаже носит одну из них (оружие — под класс кого-то из игроков) и роняет её")]
        public EquipmentDefinition[] relicPool;

        [Header("Внешний вид")]
        [Tooltip("Набор тайлов и декора этажа. Пусто — тайлы из DungeonTheme без декора")]
        public LevelStyle style;
        [Tooltip("Арена боя — префаб с ArenaLayout (Assets/_Game/Arenas). Пусто — старая процедурная доска")]
        public GameObject arenaPrefab;

        [Header("Атмосфера")]
        public Color ambientColor = new Color(0.22f, 0.22f, 0.3f);
        public Color fogColor = new Color(0.03f, 0.03f, 0.05f);
        [Tooltip("Туман должен начинаться дальше камеры (~25-35 м), иначе игрок окажется в темноте")]
        public float fogStart = 38f;
        public float fogEnd = 85f;
        public Color moonColor = new Color(0.55f, 0.65f, 0.95f);
        public float moonIntensity = 0.55f;
        public Color torchColor = new Color(1f, 0.55f, 0.25f);
        public float torchIntensity = 6f;
        [Range(0f, 1f)] public float torchChance = 0.14f;
    }
}
