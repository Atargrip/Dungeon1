using UnityEngine;

namespace DungeonJam
{
    // Данные карты мира для мини-карты: размер мира, регион каждой клетки (для тумана), центры и названия регионов,
    // неподвижные места интереса. Пишет WorldMapBaker при сборке сцены; рисунок — Resources/UI/WorldMap.png.
    public class WorldMapData : ScriptableObject
    {
        public const string ResourcePath = "UI/WorldMapData";
        public const string TexturePath = "UI/WorldMap";

        public float cellSize = 2f;
        public int cellsX, cellsZ;
        [Tooltip("Регион клетки (0 — деревня … 3 — горы), x + z * cellsX")]
        public byte[] regions;
        public Vector2[] regionCenters;
        public string[] regionNames;
        public Vector2 windmill;

        public Vector2 WorldSize => new Vector2(cellsX * cellSize, cellsZ * cellSize);
        public int RegionCount => regionCenters != null ? regionCenters.Length : 0;

        public int RegionOfCell(int x, int z) =>
            regions == null || x < 0 || z < 0 || x >= cellsX || z >= cellsZ ? -1 : regions[x + z * cellsX];

        private static WorldMapData cached;
        public static WorldMapData Load() => cached != null ? cached : (cached = Resources.Load<WorldMapData>(ResourcePath));
    }
}
