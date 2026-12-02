using UnityEngine;

namespace DungeonJam
{
    // Визуальный набор этажа: тайлы, колонны, источники света и декор. Задаётся в LevelDefinition.style.
    // Пустые массивы берутся из DungeonTheme. В каждом массиве первый элемент — самый частый вариант.
    [CreateAssetMenu(menuName = "Dungeon/Level Style", fileName = "LevelStyle")]
    public class LevelStyle : ScriptableObject
    {
        [Header("Тайлы")]
        public GameObject[] floorTiles;
        [Tooltip("Стены: у префаба дочерние Lower и Upper — Upper прячется, когда стена закрывает игрока от камеры")]
        public GameObject[] wallTiles;
        public GameObject[] pillars;
        [Tooltip("Источники света на стенах (локальная +Z смотрит в комнату). Цвет света берётся из LevelDefinition.torchColor")]
        public GameObject[] torches;

        [Header("Декор")]
        [Tooltip("Без коллайдеров: кости, обломки, лужи, мох — ставятся где угодно в комнате")]
        public GameObject[] floorDecor;
        [Tooltip("С коллайдерами: бочки, ящики, деревья — только у стен комнат, не у проходов")]
        public GameObject[] floorObstacles;
        [Tooltip("На стене лицом в комнату (+Z): цепи, решётки, знамёна, лианы")]
        public GameObject[] wallDecor;
        [Tooltip("Ставится за порталом в дальнем углу комнаты выхода, лицом к комнате (трон)")]
        public GameObject exitDecor;

        [Range(0f, 3f)] public float decorDensity = 1f;
        [Range(0f, 3f)] public float obstacleDensity = 1f;
        [Range(0f, 0.5f)] public float wallDecorChance = 0.12f;
    }
}
