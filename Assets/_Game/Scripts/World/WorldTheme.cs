using System;
using UnityEngine;

namespace DungeonJam
{
    // Набор префабов мира для OverworldBuilder: земля/деревья/декор по регионам и общие объекты деревни.
    [CreateAssetMenu(menuName = "Dungeon/World Theme", fileName = "WorldTheme")]
    public class WorldTheme : ScriptableObject
    {
        [Serializable]
        public class Region
        {
            public string name;
            [Tooltip("Плитки земли (2×2 м), выбираются случайно")]
            public GameObject[] ground;
            [Tooltip("Высокая трава / цветы (символ ',')")]
            public GameObject[] tallGrass;
            [Tooltip("Деревья (символ '#'). Дочерний «Upper» — крона, срезается камерой")]
            public GameObject[] trees;
            [Tooltip("Камни (символ 'r')")]
            public GameObject[] rocks;
            [Tooltip("Мелкий декор без коллайдеров на траве")]
            public GameObject[] decor;
            [Range(0f, 1f)] public float decorChance = 0.08f;
        }

        public float tileSize = 2f;
        [Tooltip("0 — деревня, 1 — луг, 2 — лес")]
        public Region[] regions;

        [Header("Общее")]
        public GameObject path;
        [Tooltip("Вода (с невидимым коллайдером-барьером)")]
        public GameObject water;
        [Tooltip("Мост над водой (сам содержит воду под настилом)")]
        public GameObject bridge;
        [Tooltip("Дома 3×3 клетки, дверь на юг (−Z). Дочерний «Upper» — крыша, срезается камерой")]
        public GameObject[] houses;
        public GameObject fence;
        public GameObject well;
        public GameObject lamp;
        [Tooltip("Прилавок торговца (символ 'S')")]
        public GameObject stall;
        public GameObject merchantModel;
        [Tooltip("Сегмент ворот региона (символы K, L)")]
        public GameObject gate;
        [Tooltip("Модель NPC по умолчанию, если у тренера не задана своя")]
        public GameObject villagerModel;
    }
}
