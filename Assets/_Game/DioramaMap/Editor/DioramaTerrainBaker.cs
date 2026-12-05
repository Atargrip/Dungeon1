using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.Diorama.EditorTools.DioramaKit;

namespace DungeonJam.Diorama.EditorTools
{
    public enum BiomeKind { Village, Meadow, Cave, Mountain }

    public enum SurfaceKind
    {
        Void,
        Grass,
        GrassLush,
        GrassMeadow,
        Path,
        Cobble,
        CobbleMoss,
        Paving,
        WaterBay,
        WaterRiver,
        CaveWater,
        CaveFloor,
        CaveFloorDamp,
        CaveMoss,
        CaveWall,
        Snow,
        SnowStone,
        MountainStone,
        Ice,
        StairStone,
        StairWood,
        BridgeWood,
        BridgeStone
    }

    public struct DioramaCell
    {
        public int h;             // -1 = пустота (обрыв)
        public int baseY;         // дно диорамы (обычно -4 или -6 у каньона)
        public int wallTop;       // для CaveWall — верх скалы
        public BiomeKind biome;
        public SurfaceKind surface;
        public int stairDir;      // -1 авто, иначе 0=+Z, 1=+X, 2=-Z, 3=-X
        public bool bridgeAlongX; // true = перила по +-Z, проход по X
    }

    /// <summary>
    /// Запекает сетку клеток диорамы в чанковые 3D-меши (16×16 клеток), скрывает внутренние стыки,
    /// добавляет нависающие кромки травы/снега, сосульки, водопады и склеенные коллайдеры земли.
    /// </summary>
    public static class DioramaTerrainBaker
    {
        public const float CellSize = 2f;
        public const int ChunkSize = 16;
        public const int GroundLayer = 8;
        public const int IgnoreRaycastLayer = 2;

        private static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(0, 1),   // 0: +Z (face 1)
            new Vector2Int(1, 0),   // 1: +X (face 2)
            new Vector2Int(0, -1),  // 2: -Z (face 0)
            new Vector2Int(-1, 0),  // 3: -X (face 3)
        };
        private static readonly int[] DirToFace = { 1, 2, 0, 3 };
        private static readonly float[] DirToYaw = { 0f, 90f, 180f, 270f };

        public static bool IsWater(SurfaceKind s) => s == SurfaceKind.WaterBay || s == SurfaceKind.WaterRiver || s == SurfaceKind.CaveWater;
        public static bool IsBridge(SurfaceKind s) => s == SurfaceKind.BridgeWood || s == SurfaceKind.BridgeStone;
        public static bool IsStair(SurfaceKind s) => s == SurfaceKind.StairStone || s == SurfaceKind.StairWood;
        public static bool IsWalkable(DioramaCell c) => c.h >= 0 && !IsWater(c.surface) && c.surface != SurfaceKind.CaveWall;

        public static Vector3 CellCenter(int x, int z, float y) => new Vector3((x + 0.5f) * CellSize, y, (z + 0.5f) * CellSize);

        /// <summary>Автоопределение направления лестниц (куда идёт подъём вверх) и проверка проходимости.</summary>
        public static void ResolveStairs(DioramaCell[,] grid, int w, int d)
        {
            DioramaCell At(int x, int z) => x < 0 || z < 0 || x >= w || z >= d ? new DioramaCell { h = -1 } : grid[x, z];
            for (int z = 0; z < d; z++)
                for (int x = 0; x < w; x++)
                {
                    var c = grid[x, z];
                    if (!IsStair(c.surface)) continue;
                    if (c.stairDir >= 0) continue;
                    int bestDir = 0;
                    for (int dir = 0; dir < 4; dir++)
                    {
                        var low = At(x - Dirs[dir].x, z - Dirs[dir].y);
                        var high = At(x + Dirs[dir].x, z + Dirs[dir].y);
                        if (low.h == c.h - 1 && !IsWater(low.surface) && high.h >= c.h && high.surface != SurfaceKind.CaveWall)
                        {
                            bestDir = dir;
                            break;
                        }
                        if (low.h == c.h - 1 && !IsWater(low.surface)) bestDir = dir;
                    }
                    c.stairDir = bestDir;
                    grid[x, z] = c;
                }
        }

        public static void Bake(DioramaCell[,] grid, int w, int d, DioramaModels.Pal p, Transform parent)
        {
            ResolveStairs(grid, w, d);
            var terrainRoot = new GameObject("TerrainChunks").transform;
            terrainRoot.SetParent(parent, false);
            var colliderRoot = new GameObject("TerrainColliders").transform;
            colliderRoot.SetParent(parent, false);
            var barrierRoot = new GameObject("CliffBarriers").transform;
            barrierRoot.SetParent(parent, false);

            for (int cz = 0; cz < d; cz += ChunkSize)
                for (int cx = 0; cx < w; cx += ChunkSize)
                    BakeChunk(grid, w, d, cx, cz, p, terrainRoot, colliderRoot, barrierRoot);
        }

        private static void BakeChunk(DioramaCell[,] grid, int w, int d, int x0, int z0, DioramaModels.Pal p,
            Transform terrainRoot, Transform colliderRoot, Transform barrierRoot)
        {
            int x1 = Mathf.Min(w, x0 + ChunkSize), z1 = Mathf.Min(d, z0 + ChunkSize);
            var solid = new VB();
            var water = new VB();

            DioramaCell At(int x, int z) => x < 0 || z < 0 || x >= w || z >= d ? new DioramaCell { h = -1, baseY = -4 } : grid[x, z];

            for (int z = z0; z < z1; z++)
                for (int x = x0; x < x1; x++)
                {
                    var c = grid[x, z];
                    if (c.h < 0 || c.surface == SurfaceKind.Void) continue;
                    Vector3 center = CellCenter(x, z, 0f);
                    int seed = x * 73 + z * 197;

                    if (IsWater(c.surface))
                    {
                        EmitWater(c, x, z, grid, w, d, p, solid, water, seed);
                        AddWaterBlocker(c, center, barrierRoot);
                        continue;
                    }

                    if (IsBridge(c.surface))
                    {
                        EmitBridge(c, x, z, grid, w, d, p, solid, water, seed);
                        for (int dir = 0; dir < 4; dir++)
                        {
                            var n = At(x + Dirs[dir].x, z + Dirs[dir].y);
                            if (n.h < 0 || IsWater(n.surface) || c.h - n.h >= 2)
                                AddBarrier(center, c.h, Dirs[dir], barrierRoot);
                        }
                        continue;
                    }

                    if (IsStair(c.surface))
                    {
                        EmitStair(c, x, z, grid, w, d, p, solid, colliderRoot, seed);
                        continue;
                    }

                    if (c.surface == SurfaceKind.CaveWall)
                    {
                        EmitCaveWall(c, x, z, grid, w, d, p, solid, colliderRoot, seed);
                        continue;
                    }

                    // Обычная колонка земли/снега/камня/пещеры
                    Material topMat = TopMat(c.surface, p);
                    solid.Quad(new Vector3(center.x, c.h, center.z), 4, CellSize, CellSize, topMat, true);
                    if (c.surface == SurfaceKind.SnowStone)
                    {
                        for (int sp = 0; sp < 2; sp++)
                            if (Hash(seed, sp, 881) < 0.72f)
                            {
                                float sx = 0.65f + Hash(seed, sp + 3, 882) * 0.7f;
                                float sz = 0.65f + Hash(seed, sp + 6, 883) * 0.7f;
                                float ox = (Hash(seed, sp + 9, 884) - 0.5f) * (CellSize - sx);
                                float oz = (Hash(seed, sp + 12, 885) - 0.5f) * (CellSize - sz);
                                solid.Box(new Vector3(center.x + ox, c.h + 0.03f, center.z + oz),
                                    new Vector3(sx, 0.06f, sz), p.snow, default, true);
                            }
                    }

                    for (int dir = 0; dir < 4; dir++)
                    {
                        int nx = x + Dirs[dir].x, nz = z + Dirs[dir].y;
                        var n = At(nx, nz);
                        float neighborTop = SideOccludeHeight(n, c.baseY);
                        if (c.h > neighborTop + 0.01f)
                            EmitCliffSide(solid, c, center, DirToFace[dir], Dirs[dir], neighborTop, p, seed + dir * 13);

                        // Невидимый барьер у края обрыва / перепада >= 2 м
                        if (n.h < 0 || (c.h - n.h >= 2 && !IsBridge(n.surface)))
                            AddBarrier(center, c.h, Dirs[dir], barrierRoot);
                    }
                }

            string chunkTag = $"{x0 / ChunkSize}_{z0 / ChunkSize}";
            if (!solid.IsEmpty)
            {
                var r = solid.Spawn($"D_Terrain_{chunkTag}", $"Chunk_{chunkTag}", terrainRoot);
                if (r != null) r.gameObject.isStatic = true;
            }
            if (!water.IsEmpty)
            {
                var wr = water.Spawn($"D_Water_{chunkTag}", $"Water_{chunkTag}", terrainRoot, default, ShadowCastingMode.Off);
                if (wr != null) wr.gameObject.isStatic = true;
            }

            BakeMergedGroundColliders(grid, x0, z0, x1, z1, colliderRoot);
        }

        private static float SideOccludeHeight(DioramaCell n, int fallbackBase)
        {
            if (n.h < 0 || n.surface == SurfaceKind.Void) return fallbackBase;
            if (IsWater(n.surface)) return n.h - 0.9f;
            if (IsBridge(n.surface)) return fallbackBase;
            if (IsStair(n.surface)) return n.h - 1f;
            if (n.surface == SurfaceKind.CaveWall) return n.wallTop > n.h ? n.wallTop : n.h + 4;
            return n.h;
        }

        private static void EmitCliffSide(VB vb, DioramaCell c, Vector3 center, int faceIdx, Vector2Int dir,
            float bottomY, DioramaModels.Pal p, int seed)
        {
            float top = c.h;
            float baseY = Mathf.Max(c.baseY, bottomY);
            if (top <= baseY + 0.01f) return;

            bool isGrass = c.surface == SurfaceKind.Grass || c.surface == SurfaceKind.GrassLush || c.surface == SurfaceKind.GrassMeadow;
            bool isSnow = c.surface == SurfaceKind.Snow || c.surface == SurfaceKind.SnowStone;
            bool isCave = c.biome == BiomeKind.Cave;
            bool isMountain = c.biome == BiomeKind.Mountain;

            Material capMat = TopMat(c.surface, p);
            Material bandMat = isGrass ? p.dirtBand : isSnow ? p.redClay : null;
            Material soilMat = isCave ? p.caveRock : isMountain ? p.redClay : p.dirt;
            Material stoneMat = isCave ? p.caveRockWet : isMountain ? p.mountainStone : p.stone;

            Vector3 outOff = new Vector3(dir.x, 0f, dir.y) * (CellSize * 0.5f);
            float y = top;

            // Верхняя шапка + слегка нависающий карниз для травы/снега (как на референсах!)
            float capH = Mathf.Min(0.32f, y - baseY);
            AddSideSegment(vb, center + outOff, faceIdx, CellSize, y - capH, y, capMat);
            if ((isGrass || isSnow) && capH >= 0.2f)
            {
                Vector3 lipCenter = center + outOff * 1.03f + Vector3.up * (y - 0.14f);
                Vector3 lipSize = dir.x != 0 ? new Vector3(0.08f, 0.28f, CellSize + 0.04f) : new Vector3(CellSize + 0.04f, 0.28f, 0.08f);
                vb.Box(lipCenter, lipSize, capMat, default, true);

                // Небольшие свисающие «подтёки» травы или снега + сосульки в горах!
                if (Hash(seed, 1, 901) < 0.55f)
                {
                    float offU = (Hash(seed, 2, 902) - 0.5f) * 1.1f;
                    float dripLen = 0.22f + Hash(seed, 3, 903) * 0.34f;
                    Vector3 perp = dir.x != 0 ? Vector3.forward : Vector3.right;
                    Vector3 dripPos = center + outOff * 1.04f + perp * offU + Vector3.up * (y - 0.28f - dripLen * 0.5f);
                    Vector3 dripSz = dir.x != 0 ? new Vector3(0.07f, dripLen, 0.42f) : new Vector3(0.42f, dripLen, 0.07f);
                    vb.Box(dripPos, dripSz, capMat, default, true);
                }
                if (isSnow && c.h >= 5 && bottomY <= c.h - 3 && Hash(seed, 4, 904) < 0.45f)
                {
                    float offU = (Hash(seed, 5, 905) - 0.5f) * 1.0f;
                    float iceLen = 0.45f + Hash(seed, 6, 906) * 0.55f;
                    Vector3 perp = dir.x != 0 ? Vector3.forward : Vector3.right;
                    Vector3 icePos = center + outOff * 1.05f + perp * offU + Vector3.up * (y - 0.32f - iceLen * 0.5f);
                    Vector3 iceSz = dir.x != 0 ? new Vector3(0.09f, iceLen, 0.18f) : new Vector3(0.18f, iceLen, 0.09f);
                    vb.Box(icePos, iceSz, p.ice, default, true);
                }
            }
            y -= capH;

            if (bandMat != null && y > baseY + 0.01f)
            {
                float bandH = Mathf.Min(isSnow ? 0.65f : 0.35f, y - baseY);
                AddSideSegment(vb, center + outOff, faceIdx, CellSize, y - bandH, y, bandMat);
                y -= bandH;
            }
            if (y > baseY + 0.01f)
            {
                float soilDepth = isMountain ? 0.7f : isCave ? 0.4f : 1.5f;
                float soilBottom = Mathf.Max(baseY, y - soilDepth);
                if (baseY <= c.baseY + 0.6f) soilBottom = Mathf.Max(c.baseY + 0.6f, soilBottom);
                if (y - soilBottom > 0.01f)
                {
                    AddSideSegment(vb, center + outOff, faceIdx, CellSize, soilBottom, y, soilMat);
                    y = soilBottom;
                }
            }
            float bedrockTop = c.baseY + 0.55f;
            if (y > Mathf.Max(baseY, bedrockTop) + 0.01f)
            {
                float stBottom = Mathf.Max(baseY, bedrockTop);
                AddSideSegment(vb, center + outOff, faceIdx, CellSize, stBottom, y, stoneMat);
                y = stBottom;
            }
            if (y > baseY + 0.01f)
                AddSideSegment(vb, center + outOff, faceIdx, CellSize, baseY, y, p.bedrock);
        }

        private static void AddSideSegment(VB vb, Vector3 edgeCenter, int faceIdx, float width, float y0, float y1, Material mat)
        {
            if (y1 - y0 <= 0.005f) return;
            vb.Quad(new Vector3(edgeCenter.x, (y0 + y1) * 0.5f, edgeCenter.z), faceIdx, width, y1 - y0, mat, true);
        }

        private static void EmitWater(DioramaCell c, int x, int z, DioramaCell[,] grid, int w, int d,
            DioramaModels.Pal p, VB solid, VB water, int seed)
        {
            Vector3 center = CellCenter(x, z, 0f);
            float bedTop = c.h - 0.85f;
            Material bedMat = c.surface == SurfaceKind.CaveWater ? p.caveFloorDamp : p.stone;
            Material waterMat = c.surface == SurfaceKind.CaveWater ? p.caveWater
                : c.surface == SurfaceKind.WaterBay ? p.waterBay : p.waterRiver;
            Material fallMat = c.surface == SurfaceKind.CaveWater ? p.caveWaterfall : p.waterfall;

            solid.Quad(new Vector3(center.x, bedTop, center.z), 4, CellSize, CellSize, bedMat, true);
            water.Quad(new Vector3(center.x, c.h - 0.35f, center.z), 4, CellSize, CellSize, waterMat, true);

            DioramaCell At(int ax, int az) => ax < 0 || az < 0 || ax >= w || az >= d ? new DioramaCell { h = -1, baseY = c.baseY } : grid[ax, az];
            for (int dir = 0; dir < 4; dir++)
            {
                var n = At(x + Dirs[dir].x, z + Dirs[dir].y);
                float nBed = SideOccludeHeight(n, c.baseY);
                if (bedTop > nBed + 0.01f)
                {
                    Vector3 edge = center + new Vector3(Dirs[dir].x, 0f, Dirs[dir].y) * (CellSize * 0.5f);
                    AddSideSegment(solid, edge, DirToFace[dir], CellSize, Mathf.Max(c.baseY, nBed), bedTop, p.stone);
                }

                // Водопад при перепаде речной или пещерной воды в пустоту / к более низкому уровню (морская бухта по краям карты не водопадит).
                bool canWaterfall = c.surface == SurfaceKind.WaterRiver || c.surface == SurfaceKind.CaveWater;
                bool dropToVoid = n.h < 0 || n.surface == SurfaceKind.Void;
                bool dropToLowerWater = IsWater(n.surface) && n.h < c.h;
                bool dropToLowerGround = !dropToVoid && !IsWater(n.surface) && n.h <= c.h - 1 && !IsBridge(n.surface);
                if (!canWaterfall && dropToVoid)
                {
                    // Аккуратный срез морской воды на границе диорамы без водопада
                    Vector3 edge = center + new Vector3(Dirs[dir].x, 0f, Dirs[dir].y) * (CellSize * 0.5f);
                    AddSideSegment(water, edge, DirToFace[dir], CellSize, bedTop, c.h - 0.35f, waterMat);
                }
                else if (canWaterfall && (dropToVoid || dropToLowerWater || dropToLowerGround))
                {
                    float topY = c.h - 0.35f;
                    float botY = dropToVoid ? c.baseY : dropToLowerWater ? n.h - 0.35f : n.h;
                    if (topY - botY > 0.3f)
                    {
                        Vector3 edge = center + new Vector3(Dirs[dir].x, 0f, Dirs[dir].y) * (CellSize * 0.54f);
                        AddSideSegment(water, edge, DirToFace[dir], CellSize, botY, topY, fallMat);
                        // Пена внизу водопада
                        Vector3 splash = center + new Vector3(Dirs[dir].x, 0f, Dirs[dir].y) * (CellSize * 0.68f);
                        solid.Box(new Vector3(splash.x, botY + 0.08f, splash.z),
                            Dirs[dir].x != 0 ? new Vector3(0.48f, 0.16f, CellSize * 0.92f) : new Vector3(CellSize * 0.92f, 0.16f, 0.48f),
                            p.foam, default, false, seed + dir);
                    }
                }
            }
        }

        private static void EmitBridge(DioramaCell c, int x, int z, DioramaCell[,] grid, int w, int d,
            DioramaModels.Pal p, VB solid, VB water, int seed)
        {
            Vector3 center = CellCenter(x, z, 0f);
            bool stone = c.surface == SurfaceKind.BridgeStone;
            bool overWater = c.biome != BiomeKind.Meadow && c.biome != BiomeKind.Mountain; // над рекой или озером пещеры
            if (c.biome == BiomeKind.Cave) overWater = true;

            DioramaCell At(int ax, int az) => ax < 0 || az < 0 || ax >= w || az >= d ? new DioramaCell { h = -1 } : grid[ax, az];
            // Проверяем соседей вдоль реки/пропасти, чтобы точно знать есть ли под мостом вода
            int perpA = c.bridgeAlongX ? 0 : 1;
            int perpB = c.bridgeAlongX ? 2 : 3;
            bool waterBeside = IsWater(At(x + Dirs[perpA].x, z + Dirs[perpA].y).surface) ||
                               IsWater(At(x + Dirs[perpB].x, z + Dirs[perpB].y).surface);
            overWater = waterBeside;

            float yaw = c.bridgeAlongX ? 90f : 0f;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            // Сосед с той же стороны, куда B() ставит бортик (q поворачивает локальный X): иначе у моста в 2 клетки бортики сходятся к середине.
            DioramaCell SideCell(int side)
            {
                Vector3 wd = q * new Vector3(side, 0f, 0f);
                return At(x + Mathf.RoundToInt(wd.x), z + Mathf.RoundToInt(wd.z));
            }
            void B(Vector3 lp, Vector3 sz, Material m, float extraYaw = 0f) =>
                solid.Box(center + q * lp, sz, m, new Vector3(0f, yaw + extraYaw, 0f), false, seed);

            if (overWater)
            {
                Material waterMat = c.biome == BiomeKind.Cave ? p.caveWater : p.waterRiver;
                Material bedMat = c.biome == BiomeKind.Cave ? p.caveFloorDamp : p.stone;
                float bedTop = c.h - 0.85f;
                solid.Quad(new Vector3(center.x, bedTop, center.z), 4, CellSize, CellSize, bedMat, true);
                water.Quad(new Vector3(center.x, c.h - 0.35f, center.z), 4, CellSize, CellSize, waterMat, true);
            }

            if (stone)
            {
                // Каменный рунный мост (как на 2-м и 4-м референсах)
                solid.Box(new Vector3(center.x, c.h - 0.25f, center.z), new Vector3(CellSize, 0.5f, CellSize), p.paving, default, true);
                // Руническая золотая полоса и бортики на краях по сторонам прохода
                for (int side = -1; side <= 1; side += 2)
                {
                    var nSide = SideCell(side);
                    bool outerEdge = !IsBridge(nSide.surface);
                    if (outerEdge)
                    {
                        B(new Vector3(side * 0.88f, c.h + 0.14f, 0f), new Vector3(0.24f, 0.28f, CellSize), p.stoneBrick);
                        B(new Vector3(side * 0.65f, c.h + 0.015f, 0f), new Vector3(0.08f, 0.03f, CellSize), p.runeTrim);
                        B(new Vector3(side * 0.88f, c.h - 0.8f, 0f), new Vector3(0.24f, 0.7f, 1.5f), p.stoneBrickMoss);
                    }
                }
            }
            else
            {
                // Деревянный дощатый мост (не поворачиваем sz дважды!)
                for (int i = 0; i < 5; i++)
                {
                    float zOff = -0.8f + i * 0.4f;
                    B(new Vector3(0f, c.h - 0.06f, zOff), new Vector3(1.94f, 0.12f, 0.36f), p.planks, (Hash(i, x + z, 511) - 0.5f) * 3f);
                }
                foreach (float s in new[] { -0.7f, 0.7f })
                    B(new Vector3(s, c.h - 0.18f, 0f), new Vector3(0.16f, 0.14f, CellSize), p.bark);

                float postBottom = overWater ? c.h - 0.85f : Mathf.Max(c.baseY, c.h - 4.0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    var nSide = SideCell(side);
                    if (IsBridge(nSide.surface)) continue;
                    B(new Vector3(side * 0.92f, c.h + 0.72f, 0f), new Vector3(0.12f, 0.1f, CellSize), p.planksDark);
                    foreach (float end in new[] { -0.85f, 0.85f })
                    {
                        float hPost = c.h + 0.85f - postBottom;
                        B(new Vector3(side * 0.92f, (c.h + 0.85f + postBottom) * 0.5f, end), new Vector3(0.14f, hPost, 0.14f), p.bark);
                    }
                }
            }
        }

        private static void EmitStair(DioramaCell c, int x, int z, DioramaCell[,] grid, int w, int d,
            DioramaModels.Pal p, VB solid, Transform colliderRoot, int seed)
        {
            Vector3 center = CellCenter(x, z, 0f);
            float yaw = DirToYaw[Mathf.Clamp(c.stairDir, 0, 3)];
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float low = c.h - 1f;
            bool wood = c.surface == SurfaceKind.StairWood;
            Material stepMat = wood ? p.planks : (c.biome == BiomeKind.Cave ? p.caveFloor : p.paving);
            Material sideMat = wood ? p.bark : (c.biome == BiomeKind.Cave ? p.caveRock : p.stoneBrick);

            // Основание под лестницей (h - 1): естественные породы биома ниже верхней кромки
            DioramaCell At(int ax, int az) => ax < 0 || az < 0 || ax >= w || az >= d ? new DioramaCell { h = -1, baseY = c.baseY } : grid[ax, az];
            Material lowerMat = c.biome == BiomeKind.Mountain ? p.mountainStone : c.biome == BiomeKind.Cave ? p.caveRock : p.stone;
            for (int dir = 0; dir < 4; dir++)
            {
                var n = At(x + Dirs[dir].x, z + Dirs[dir].y);
                float nTop = SideOccludeHeight(n, c.baseY);
                if (low > nTop + 0.01f)
                {
                    float b = Mathf.Max(c.baseY, nTop);
                    Vector3 edge = center + new Vector3(Dirs[dir].x, 0f, Dirs[dir].y) * (CellSize * 0.5f);
                    float rimTop = Mathf.Max(b, low - 0.8f);
                    AddSideSegment(solid, edge, DirToFace[dir], CellSize, rimTop, low, sideMat);
                    if (rimTop > b + 0.01f)
                    {
                        float bed = Mathf.Max(b, c.baseY + 0.55f);
                        AddSideSegment(solid, edge, DirToFace[dir], CellSize, bed, rimTop, lowerMat);
                        if (bed > b + 0.01f) AddSideSegment(solid, edge, DirToFace[dir], CellSize, b, bed, p.bedrock);
                    }
                }
            }
            solid.Quad(new Vector3(center.x, low, center.z), 4, CellSize, CellSize, stepMat, true);

            // 4 ступени подъёма
            for (int i = 0; i < 4; i++)
            {
                float sh = 0.25f * (i + 1);
                Vector3 lp = new Vector3(0f, low + sh * 0.5f, -0.75f + i * 0.5f);
                solid.Box(center + q * lp, new Vector3(1.8f, sh, 0.5f), stepMat, new Vector3(0f, yaw, 0f), false, seed + i);
            }
            // Бортики по бокам только если сбоку не такая же соседняя лестница
            int leftDir = (c.stairDir + 3) % 4;
            int rightDir = (c.stairDir + 1) % 4;
            bool curbL = !IsStair(At(x + Dirs[leftDir].x, z + Dirs[leftDir].y).surface);
            bool curbR = !IsStair(At(x + Dirs[rightDir].x, z + Dirs[rightDir].y).surface);
            for (int side = -1; side <= 1; side += 2)
            {
                if (side < 0 && !curbL) continue;
                if (side > 0 && !curbR) continue;
                for (int i = 0; i < 4; i++)
                {
                    float sh = 0.25f * (i + 1) + 0.14f;
                    Vector3 lp = new Vector3(side * 0.92f, low + sh * 0.5f, -0.75f + i * 0.5f);
                    solid.Box(center + q * lp, new Vector3(0.16f, sh, 0.5f), sideMat, new Vector3(0f, yaw, 0f), false, seed + 20 + i);
                }
            }

            // Коллайдер основания + наклонный пандус для плавной ходьбы CharacterController
            var baseColGo = new GameObject($"StairBase_{x}_{z}");
            baseColGo.transform.SetParent(colliderRoot, false);
            baseColGo.transform.localPosition = new Vector3(center.x, (low + c.baseY) * 0.5f, center.z);
            baseColGo.layer = GroundLayer;
            var bc = baseColGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(CellSize, Mathf.Max(0.5f, low - c.baseY), CellSize);

            var rampGo = new GameObject($"StairRamp_{x}_{z}");
            rampGo.transform.SetParent(colliderRoot, false);
            var rampRot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-26.565f, 0f, 0f);
            rampGo.transform.localRotation = rampRot;
            rampGo.transform.localPosition = new Vector3(center.x, low + 0.5f, center.z) - rampRot * Vector3.up * 0.1f;
            rampGo.layer = GroundLayer;
            var rc = rampGo.AddComponent<BoxCollider>();
            rc.size = new Vector3(CellSize, 0.2f, 2.32f);
        }

        private static void EmitCaveWall(DioramaCell c, int x, int z, DioramaCell[,] grid, int w, int d,
            DioramaModels.Pal p, VB solid, Transform colliderRoot, int seed)
        {
            Vector3 center = CellCenter(x, z, 0f);
            float top = c.wallTop > c.h ? c.wallTop : c.h + 4f;
            Material[] mats = { p.caveRock, p.caveRockWet, p.caveRockMoss };
            Material rock = mats[(int)(Hash(x, z, 601) * mats.Length) % mats.Length];

            DioramaCell At(int ax, int az) => ax < 0 || az < 0 || ax >= w || az >= d ? new DioramaCell { h = -1, baseY = c.baseY } : grid[ax, az];
            solid.Quad(new Vector3(center.x, top, center.z), 4, CellSize, CellSize, rock, true);

            for (int dir = 0; dir < 4; dir++)
            {
                var n = At(x + Dirs[dir].x, z + Dirs[dir].y);
                float nTop = SideOccludeHeight(n, c.baseY);
                if (top > nTop + 0.01f)
                {
                    Vector3 edge = center + new Vector3(Dirs[dir].x, 0f, Dirs[dir].y) * (CellSize * 0.5f);
                    AddSideSegment(solid, edge, DirToFace[dir], CellSize, Mathf.Max(c.baseY, nTop), top, rock);
                }
            }
            // Неровные каменные уступы на верхушке пещерной скалы
            for (int i = 0; i < 2; i++)
            {
                float sx = 0.7f + Hash(seed, i * 3 + 1, 611) * 0.9f;
                float sz = 0.7f + Hash(seed, i * 3 + 2, 612) * 0.9f;
                float sy = 0.4f + Hash(seed, i * 3 + 3, 613) * 0.9f;
                Vector3 off = new Vector3((Hash(seed, i + 10, 614) - 0.5f) * (2f - sx), top + sy * 0.5f, (Hash(seed, i + 20, 615) - 0.5f) * (2f - sz));
                solid.Box(center + off, new Vector3(sx, sy, sz), i == 0 ? rock : p.caveRockMoss, default, true);
            }

            var colGo = new GameObject($"CaveWallCol_{x}_{z}");
            colGo.transform.SetParent(colliderRoot, false);
            colGo.transform.localPosition = new Vector3(center.x, (top + c.baseY) * 0.5f, center.z);
            var col = colGo.AddComponent<BoxCollider>();
            col.size = new Vector3(CellSize, top - c.baseY, CellSize);
        }

        /// <summary>Склеивает смежные проходимые клетки одинаковой высоты в прямоугольные BoxCollider-ы.</summary>
        private static void BakeMergedGroundColliders(DioramaCell[,] grid, int x0, int z0, int x1, int z1, Transform colliderRoot)
        {
            int cw = x1 - x0, cd = z1 - z0;
            var used = new bool[cw, cd];
            for (int lz = 0; lz < cd; lz++)
                for (int lx = 0; lx < cw; lx++)
                {
                    if (used[lx, lz]) continue;
                    var c = grid[x0 + lx, z0 + lz];
                    if (!IsWalkable(c) || IsStair(c.surface)) continue;

                    int rw = 1;
                    while (lx + rw < cw && !used[lx + rw, lz])
                    {
                        var n = grid[x0 + lx + rw, z0 + lz];
                        if (!IsWalkable(n) || IsStair(n.surface) || n.h != c.h || n.baseY != c.baseY) break;
                        rw++;
                    }
                    int rd = 1;
                    while (lz + rd < cd)
                    {
                        bool rowOk = true;
                        for (int k = 0; k < rw; k++)
                        {
                            if (used[lx + k, lz + rd]) { rowOk = false; break; }
                            var n = grid[x0 + lx + k, z0 + lz + rd];
                            if (!IsWalkable(n) || IsStair(n.surface) || n.h != c.h || n.baseY != c.baseY) { rowOk = false; break; }
                        }
                        if (!rowOk) break;
                        rd++;
                    }
                    for (int dz = 0; dz < rd; dz++)
                        for (int dx = 0; dx < rw; dx++) used[lx + dx, lz + dz] = true;

                    float minX = (x0 + lx) * CellSize;
                    float minZ = (z0 + lz) * CellSize;
                    float sizeX = rw * CellSize;
                    float sizeZ = rd * CellSize;
                    float topY = IsBridge(c.surface) ? c.h : c.h;
                    float botY = IsBridge(c.surface) ? c.h - 0.35f : c.baseY;

                    var go = new GameObject($"Ground_{x0 + lx}_{z0 + lz}");
                    go.transform.SetParent(colliderRoot, false);
                    go.transform.localPosition = new Vector3(minX + sizeX * 0.5f, (topY + botY) * 0.5f, minZ + sizeZ * 0.5f);
                    go.layer = GroundLayer;
                    var box = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(sizeX, topY - botY, sizeZ);
                }
        }

        private static void AddWaterBlocker(DioramaCell c, Vector3 center, Transform barrierRoot)
        {
            var go = new GameObject("WaterBlock");
            go.transform.SetParent(barrierRoot, false);
            go.transform.localPosition = new Vector3(center.x, c.h + 0.5f, center.z);
            go.layer = IgnoreRaycastLayer;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(CellSize, 2.0f, CellSize);
        }

        private static void AddBarrier(Vector3 center, int h, Vector2Int dir, Transform barrierRoot)
        {
            var go = new GameObject("CliffBarrier");
            go.transform.SetParent(barrierRoot, false);
            go.transform.localPosition = new Vector3(center.x + dir.x, h + 1.1f, center.z + dir.y);
            go.layer = IgnoreRaycastLayer;
            var box = go.AddComponent<BoxCollider>();
            box.size = dir.x != 0 ? new Vector3(0.25f, 2.4f, CellSize) : new Vector3(CellSize, 2.4f, 0.25f);
        }

        private static Material TopMat(SurfaceKind s, DioramaModels.Pal p) => s switch
        {
            SurfaceKind.Grass => p.grass,
            SurfaceKind.GrassLush => p.grassLush,
            SurfaceKind.GrassMeadow => p.grassMeadow,
            SurfaceKind.Path => p.path,
            SurfaceKind.Cobble => p.cobble,
            SurfaceKind.CobbleMoss => p.cobbleMoss,
            SurfaceKind.Paving => p.paving,
            SurfaceKind.CaveFloor => p.caveFloor,
            SurfaceKind.CaveFloorDamp => p.caveFloorDamp,
            SurfaceKind.CaveMoss => p.caveMoss,
            SurfaceKind.Snow => p.snow,
            SurfaceKind.SnowStone => p.mountainStone,
            SurfaceKind.MountainStone => p.mountainStone,
            SurfaceKind.Ice => p.ice,
            _ => p.grass
        };
    }
}
