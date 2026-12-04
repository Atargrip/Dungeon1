using UnityEngine;

namespace DungeonJam
{
    // Набор префабов для генератора и спавна. Замените примитивы своими моделями — код менять не нужно.
    [CreateAssetMenu(menuName = "Dungeon/Theme", fileName = "DungeonTheme")]
    public class DungeonTheme : ScriptableObject
    {
        [Header("Тайлы (размер клетки = tileSize)")]
        public float tileSize = 2f;
        public GameObject[] floorTiles;
        public GameObject wallTile;
        public GameObject pillar;
        public GameObject torch;

        [Header("Объекты уровня")]
        public PlayerController playerPrefab;
        public GameObject portal;
        public GameObject shopKeeper;
        public GameObject shopPedestal;
        public GameObject chest;
        public Pickup goldPickup;
        public Pickup itemPickup;

        [Header("Лут")]
        public ItemDefinition[] shopPool;
        public LootTable chestLoot;

        [Header("Снаряжение и дары")]
        public LootSettings lootSettings;
        public EquipmentDefinition[] weapons;
        public EquipmentDefinition[] armors;
        public PerkDefinition[] perks;
        public EquipmentPickup equipmentPickup;
        public Projectile shockwaveProjectile;

        [Header("Эффекты")]
        public Material vfxMaterial;
        [Tooltip("Материал частиц (URP Particles/Unlit, HDR-цвет для Bloom)")]
        public Material particleMaterial;
        [Tooltip("Прозрачный светящийся материал (URP Lit, Transparent): призыв карт, призраки")]
        public Material ghostMaterial;

        [Header("Настолка")]
        [Tooltip("Стол под доской арены (центр — в центре поля)")]
        public GameObject arenaTable;
        [Tooltip("Кубик d20 (бросается перед боем)")]
        public GameObject dice;
        [Tooltip("Флюгер на арене: бросок погоды перед боем")]
        public GameObject weathervane;
        [Tooltip("Карта героя в 3D (падает на доску при призыве). Дочерний объект Face красится в цвет класса")]
        public GameObject cardModel;
        [Tooltip("Модель ГГ в мире")]
        public GameObject heroModel;
    }
}
