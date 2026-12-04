using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam.Diorama.EditorTools
{
    /// <summary>
    /// Заделывает дыры в сетке диорамы, оставшиеся между прямоугольниками рельефа:
    /// 1) пустые клетки, полностью окружённые землёй (не связаны с краем карты по пустоте);
    /// 2) узкие щели до 3 клеток, зажатые землёй с двух сторон по X или по Z.
    /// Пропасти рядом с мостами не трогаются — под мостом пустота нужна.
    /// Клетка получает высоту, покрытие и биом самого низкого сухого соседа — так терраса просто продолжается.
    /// </summary>
    public static class DioramaGapFiller
    {
        private static readonly Vector2Int[] Dirs = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

        public static int Fill(DioramaCell[,] g, int w, int d)
        {
            int total = 0;
            for (int pass = 0; pass < 4; pass++)
            {
                int n = FillOnce(g, w, d);
                total += n;
                if (n == 0) break;
            }
            if (total > 0) Debug.Log($"[DioramaMap] Заделано дыр в рельефе: {total} клеток.");
            return total;
        }

        private static int FillOnce(DioramaCell[,] g, int w, int d)
        {
            bool In(int x, int z) => x >= 0 && z >= 0 && x < w && z < d;
            bool Void(int x, int z) => !In(x, z) || g[x, z].h < 0 || g[x, z].surface == SurfaceKind.Void;
            bool Solid(int x, int z) => !Void(x, z);
            bool Bridge(int x, int z) => In(x, z) && DioramaTerrainBaker.IsBridge(g[x, z].surface);
            bool NearBridge(int x, int z)
            {
                for (int dx = -2; dx <= 2; dx++)
                    for (int dz = -2; dz <= 2; dz++)
                        if (Bridge(x + dx, z + dz)) return true;
                return false;
            }

            var holes = new HashSet<Vector2Int>();

            // 1) Замкнутые пустоты: всё, до чего нельзя дойти по пустоте от края карты.
            var outside = new bool[w, d];
            var q = new Queue<Vector2Int>();
            for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, d - 1); }
            for (int z = 0; z < d; z++) { Seed(0, z); Seed(w - 1, z); }
            void Seed(int x, int z)
            {
                if (!Void(x, z) || outside[x, z]) return;
                outside[x, z] = true;
                q.Enqueue(new Vector2Int(x, z));
            }
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var dir in Dirs)
                {
                    int nx = c.x + dir.x, nz = c.y + dir.y;
                    if (In(nx, nz)) Seed(nx, nz);
                }
            }
            for (int z = 0; z < d; z++)
                for (int x = 0; x < w; x++)
                    if (Void(x, z) && !outside[x, z] && !NearBridge(x, z)) holes.Add(new Vector2Int(x, z));

            // 2) Узкие щели между террасами.
            for (int z = 0; z < d; z++)
                for (int x = 0; x < w; x++)
                {
                    if (!Void(x, z) || NearBridge(x, z)) continue;
                    foreach (var ax in new[] { new Vector2Int(1, 0), new Vector2Int(0, 1) })
                    {
                        int a = 0, b = 0;
                        for (int r = 1; r <= 2 && a == 0; r++) if (Solid(x - ax.x * r, z - ax.y * r)) a = r;
                        for (int r = 1; r <= 2 && b == 0; r++) if (Solid(x + ax.x * r, z + ax.y * r)) b = r;
                        if (a > 0 && b > 0) { holes.Add(new Vector2Int(x, z)); break; }
                    }
                }

            // 3) Края карты, которые не закроет задник: DioramaBackdropBuilder пропускает блоки 4×4 м (2×2 клетки),
            //    задевающие землю, — пустая клетка в таком блоке остаётся дырой. Каньон и ущелье (дно -6) не трогаем.
            var edge = new HashSet<Vector2Int>();
            for (int z = 0; z < d; z++)
                for (int x = 0; x < w; x++)
                {
                    if (!Void(x, z) || holes.Contains(new Vector2Int(x, z)) || NearBridge(x, z)) continue;
                    int bx = x & ~1, bz = z & ~1;
                    bool blockHasGround = Solid(bx, bz) || Solid(bx + 1, bz) || Solid(bx, bz + 1) || Solid(bx + 1, bz + 1);
                    if (!blockHasGround || !BackdropCovers(bx * 2, bz * 2)) continue;
                    bool deep = false;
                    foreach (var dir in Dirs)
                    {
                        int nx = x + dir.x, nz = z + dir.y;
                        if (Solid(nx, nz) && g[nx, nz].baseY <= -6) deep = true;
                    }
                    if (deep) continue;
                    var c = new Vector2Int(x, z);
                    holes.Add(c);
                    edge.Add(c);
                }

            // Заполняем от краёв дыры внутрь: сначала клетки с наибольшим числом твёрдых соседей.
            int filled = 0;
            while (holes.Count > 0)
            {
                Vector2Int best = default;
                int bestN = -1;
                foreach (var hcell in holes)
                {
                    int n = 0;
                    foreach (var dir in Dirs) if (Solid(hcell.x + dir.x, hcell.y + dir.y)) n++;
                    if (n > bestN) { bestN = n; best = hcell; }
                }
                if (bestN <= 0) break; // остатки без твёрдых соседей — не трогаем
                holes.Remove(best);
                if (TryDonor(g, w, d, best.x, best.y, edge.Contains(best), out var donor))
                {
                    g[best.x, best.y] = donor;
                    filled++;
                }
            }
            return filled;
        }

        /// <summary>Сухой сосед с наименьшей высотой; вода/стена/лестница/мост — только как запасной вариант.</summary>
        private static bool TryDonor(DioramaCell[,] g, int w, int d, int x, int z, bool waterOk, out DioramaCell cell)
        {
            cell = default;
            int bestScore = int.MaxValue;
            bool found = false;
            foreach (var dir in Dirs)
            {
                int nx = x + dir.x, nz = z + dir.y;
                if (nx < 0 || nz < 0 || nx >= w || nz >= d) continue;
                var n = g[nx, nz];
                if (n.h < 0 || n.surface == SurfaceKind.Void) continue;
                var s = n.surface;
                bool water = DioramaTerrainBaker.IsWater(s);
                bool keepWater = water && waterOk; // у края карты вода просто продолжается (бухта, море)
                bool odd = (water && !keepWater) || DioramaTerrainBaker.IsStair(s) || DioramaTerrainBaker.IsBridge(s) || s == SurfaceKind.CaveWall;
                int h = water && !keepWater ? n.h + 1 : n.h; // берег воды — на шаг выше воды
                int score = h + (odd ? 100 : 0);
                if (score >= bestScore) continue;
                bestScore = score;
                found = true;
                cell = new DioramaCell
                {
                    h = h,
                    baseY = n.baseY,
                    biome = n.biome,
                    surface = odd ? DefaultGround(n.biome) : s,
                    stairDir = -1
                };
            }
            return found;
        }

        /// <summary>
        /// Положил бы задник (DioramaBackdropBuilder) сюда море или холмы, если бы блок не задевал карту.
        /// Те же области, что в задника: море на юго-западе, лесистые холмы на западе и севере.
        /// Каньон и восточные горы задник строит отдельно — их не трогаем.
        /// </summary>
        private static bool BackdropCovers(int wx, int wz)
        {
            bool sea = wx < 54 && wz < 48;
            bool hills = wz >= 28 && wz < 144 && wx >= -40 && wx < 128 && !(wx < 4 && wz < 24) && !(wx > 64 && wz < 84);
            return sea || hills;
        }

        private static SurfaceKind DefaultGround(BiomeKind b) => b switch
        {
            BiomeKind.Cave => SurfaceKind.CaveFloor,
            BiomeKind.Mountain => SurfaceKind.MountainStone,
            BiomeKind.Meadow => SurfaceKind.GrassMeadow,
            _ => SurfaceKind.Grass
        };
    }
}
