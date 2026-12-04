using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DungeonJam.Diorama.EditorTools
{
    /// <summary>
    /// Рисунок карты мира «на пергаменте» из сетки диорамы: суша, вода, дороги, мосты, пещера, снег,
    /// чернильные контуры обрывов и берегов, шум бумаги. Плюс WorldMapData (регионы клеток для тумана).
    /// </summary>
    public static class WorldMapBaker
    {
        public const int PixelsPerCell = 6;
        private const string Dir = "Assets/_Game/Resources/UI";
        private static readonly string[] Names = { "Тихий Ручей", "Зелёный луг", "Пещера Эха", "Вершина Вечного Мороза" };

        private static readonly Color Paper = new Color(0.91f, 0.85f, 0.70f);
        private static readonly Color Ink = new Color(0.30f, 0.20f, 0.12f);

        [MenuItem("Tools/Dungeon/Bake World Map")]
        public static void Bake()
        {
            var g = DioramaMapBuilder.GridForWorldMap();
            int w = DioramaMapBuilder.Width, d = DioramaMapBuilder.Depth;
            if (!AssetDatabase.IsValidFolder(Dir)) Directory.CreateDirectory(Dir);

            var tex = new Texture2D(w * PixelsPerCell, d * PixelsPerCell, TextureFormat.RGBA32, false);
            var px = new Color[tex.width * tex.height];
            for (int z = 0; z < d; z++)
            for (int x = 0; x < w; x++)
            {
                var c = g[x, z];
                Color baseCol = CellColor(c);
                for (int py = 0; py < PixelsPerCell; py++)
                for (int pxx = 0; pxx < PixelsPerCell; pxx++)
                {
                    int ix = x * PixelsPerCell + pxx, iy = z * PixelsPerCell + py;
                    Color col = baseCol;
                    // Чернильный контур: край суши у обрыва (сосед ниже на 1+ или пустота) и у берега.
                    if (c.h >= 0 && !DioramaTerrainBaker.IsWater(c.surface))
                    {
                        if (pxx == 0 && Edge(g, c, x - 1, z, w, d)) col = Ink;
                        if (pxx == PixelsPerCell - 1 && Edge(g, c, x + 1, z, w, d)) col = Ink;
                        if (py == 0 && Edge(g, c, x, z - 1, w, d)) col = Ink;
                        if (py == PixelsPerCell - 1 && Edge(g, c, x, z + 1, w, d)) col = Ink;
                    }
                    // Рябь на воде, штрихи на скалах и снегу.
                    if (DioramaTerrainBaker.IsWater(c.surface) && (ix + iy * 3) % 11 == 0) col = Color.Lerp(col, Color.white, 0.25f);
                    if (c.surface == SurfaceKind.CaveWall && (ix + iy) % 4 == 0) col = Color.Lerp(col, Ink, 0.45f);
                    if ((c.surface == SurfaceKind.MountainStone || c.surface == SurfaceKind.SnowStone) && (ix - iy) % 5 == 0) col = Color.Lerp(col, Ink, 0.25f);
                    // Шум бумаги блоками 2×2.
                    float n = Hash(ix / 2, iy / 2) * 0.08f - 0.04f;
                    col = new Color(col.r + n, col.g + n, col.b + n * 0.8f, 1f);
                    px[ix + iy * tex.width] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(Dir + "/WorldMap.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(Dir + "/WorldMap.png", ImportAssetOptions.ForceUpdate);

            // Регион каждой клетки: у суши — биом, у пустоты — ближайшая суша (туман закрывает и берега).
            var reg = new byte[w * d];
            var queue = new Queue<Vector2Int>();
            var seen = new bool[w, d];
            for (int z = 0; z < d; z++)
            for (int x = 0; x < w; x++)
                if (g[x, z].h >= 0) { reg[x + z * w] = (byte)g[x, z].biome; seen[x, z] = true; queue.Enqueue(new Vector2Int(x, z)); }
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var dd in dirs)
                {
                    var q = p + dd;
                    if (q.x < 0 || q.y < 0 || q.x >= w || q.y >= d || seen[q.x, q.y]) continue;
                    seen[q.x, q.y] = true;
                    reg[q.x + q.y * w] = reg[p.x + p.y * w];
                    queue.Enqueue(q);
                }
            }
            var sum = new Vector2[4];
            var cnt = new int[4];
            float cs = DioramaTerrainBaker.CellSize;
            for (int z = 0; z < d; z++)
            for (int x = 0; x < w; x++)
                if (g[x, z].h >= 0)
                {
                    int r = (int)g[x, z].biome;
                    sum[r] += new Vector2((x + 0.5f) * cs, (z + 0.5f) * cs);
                    cnt[r]++;
                }
            var centers = new Vector2[4];
            for (int i = 0; i < 4; i++) centers[i] = cnt[i] > 0 ? sum[i] / cnt[i] : Vector2.zero;

            string path = Dir + "/WorldMapData.asset";
            var data = AssetDatabase.LoadAssetAtPath<WorldMapData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<WorldMapData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.cellSize = cs;
            data.cellsX = w;
            data.cellsZ = d;
            data.regions = reg;
            data.regionCenters = centers;
            data.regionNames = (string[])Names.Clone();
            data.windmill = new Vector2((55 + 0.5f) * cs, (29 + 0.5f) * cs);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("[WorldMap] Карта мира запечена: " + Dir);
        }

        private static bool Edge(DioramaCell[,] g, DioramaCell c, int x, int z, int w, int d)
        {
            if (x < 0 || z < 0 || x >= w || z >= d) return true;
            var n = g[x, z];
            if (n.h < 0 || DioramaTerrainBaker.IsWater(n.surface)) return true;
            return n.h < c.h - 0 && !IsStair(c.surface) && !IsStair(n.surface) && c.h - n.h >= 1;
        }

        private static bool IsStair(SurfaceKind s) => s == SurfaceKind.StairStone || s == SurfaceKind.StairWood || DioramaTerrainBaker.IsBridge(s);

        private static Color CellColor(DioramaCell c)
        {
            if (c.h < 0) return Paper;
            Color col;
            switch (c.surface)
            {
                case SurfaceKind.WaterBay: col = new Color(0.52f, 0.66f, 0.70f); break;
                case SurfaceKind.WaterRiver: col = new Color(0.56f, 0.70f, 0.72f); break;
                case SurfaceKind.CaveWater: col = new Color(0.40f, 0.55f, 0.62f); break;
                case SurfaceKind.Grass: col = new Color(0.64f, 0.70f, 0.44f); break;
                case SurfaceKind.GrassLush: col = new Color(0.56f, 0.66f, 0.40f); break;
                case SurfaceKind.GrassMeadow: col = new Color(0.70f, 0.73f, 0.46f); break;
                case SurfaceKind.Path: col = new Color(0.82f, 0.71f, 0.50f); break;
                case SurfaceKind.Cobble:
                case SurfaceKind.CobbleMoss:
                case SurfaceKind.Paving:
                case SurfaceKind.StairStone: col = new Color(0.76f, 0.70f, 0.58f); break;
                case SurfaceKind.StairWood:
                case SurfaceKind.BridgeWood: col = new Color(0.58f, 0.40f, 0.24f); break;
                case SurfaceKind.BridgeStone: col = new Color(0.62f, 0.58f, 0.52f); break;
                case SurfaceKind.CaveFloor:
                case SurfaceKind.CaveFloorDamp: col = new Color(0.55f, 0.50f, 0.45f); break;
                case SurfaceKind.CaveMoss: col = new Color(0.47f, 0.52f, 0.42f); break;
                case SurfaceKind.CaveWall: col = new Color(0.36f, 0.31f, 0.28f); break;
                case SurfaceKind.Snow: col = new Color(0.96f, 0.95f, 0.91f); break;
                case SurfaceKind.SnowStone: col = new Color(0.80f, 0.79f, 0.76f); break;
                case SurfaceKind.MountainStone: col = new Color(0.64f, 0.61f, 0.56f); break;
                case SurfaceKind.Ice: col = new Color(0.74f, 0.86f, 0.90f); break;
                default: col = Paper; break;
            }
            // Высота: выше — светлее, ниже — темнее (как отмывка на старых картах).
            float k = Mathf.Clamp(0.86f + c.h * 0.035f, 0.8f, 1.08f);
            col = new Color(col.r * k, col.g * k, col.b * k);
            // Чуть тянем к цвету бумаги — выцветшие чернила.
            return Color.Lerp(col, Paper, 0.18f);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }
    }
}
