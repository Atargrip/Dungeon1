using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.Diorama.EditorTools.DioramaKit;

namespace DungeonJam.Diorama.EditorTools
{
    /// <summary>
    /// Генерирует 3D-окружение вокруг карты-диорамы (без коллайдеров и лишних GameObject-ов):
    /// океан с каменистыми островками, лесистые холмы за деревней, глубокий туманный каньон с рекой под мостами
    /// и высокий заснеженный горный хребет на горизонте.
    /// </summary>
    public static class DioramaBackdropBuilder
    {
        private const float Cell = DioramaTerrainBaker.CellSize; // 2 м
        private const int Step = 4; // 4×4 м крупные воксельные блоки для фона — быстро и масштабно
        private const float Sx = DioramaMapBuilder.ShiftM; // горы и пещера сдвинуты на восток — задник следом
        private const float EastX = 128f; // восточнее этой линии холмов нет: каньон, пещера и горы

        public static void Build(DioramaCell[,] grid, int w, int d, DioramaModels.Pal p, Transform parent)
        {
            var root = new GameObject("Backdrop").transform;
            root.SetParent(parent, false);

            var solid = new VB();
            var sea = new VB();
            var trees = new VB();

            bool OverlapsPlayable(float wx0, float wz0, float wx1, float wz1)
            {
                int gx0 = Mathf.FloorToInt(wx0 / Cell);
                int gz0 = Mathf.FloorToInt(wz0 / Cell);
                int gx1 = Mathf.CeilToInt(wx1 / Cell) - 1;
                int gz1 = Mathf.CeilToInt(wz1 / Cell) - 1;
                for (int z = gz0; z <= gz1; z++)
                    for (int x = gx0; x <= gx1; x++)
                    {
                        if (x < 0 || z < 0 || x >= w || z >= d) continue;
                        if (grid[x, z].h >= 0) return true;
                    }
                return false;
            }

            // 1. Бескрайнее море на Юго-Западе (x <= 54 м, z <= 48 м, вне клеток карты)
            for (int wz = -96; wz < 48; wz += Step)
                for (int wx = -96; wx < 54; wx += Step)
                {
                    if (OverlapsPlayable(wx, wz, wx + Step, wz + Step)) continue;
                    sea.Quad(new Vector3(wx + Step * 0.5f, -0.35f, wz + Step * 0.5f), 4, Step, Step, p.waterBay, true);
                }

            // 2. Островки-утесы в море (как модули прибрежного биома на 1-м референсе)
            BuildSeaIslet(solid, trees, -18f, -14f, 12f, 10f, 3f, p, 701);
            BuildSeaIslet(solid, trees, 28f, -24f, 14f, 12f, 4f, p, 702);
            BuildSeaIslet(solid, trees, -28f, 22f, 12f, 12f, 4f, p, 703);
            BuildSeaIslet(solid, trees, -42f, -38f, 16f, 14f, 5f, p, 704);
            BuildSeaIslet(solid, trees, 6f, -46f, 12f, 10f, 3f, p, 705);

            // 3. Лесистые холмы за деревней и лугом (Запад и Север: x = -40..128, z = 28..144)
            for (int wz = 28; wz < 144; wz += Step)
                for (int wx = -40; wx < EastX; wx += Step)
                {
                    if (wx >= 0 && wz >= 0 && wz < 100 && OverlapsPlayable(wx, wz, wx + Step, wz + Step)) continue;
                    // За бухтой (z < 24 м) не ставим холмы
                    if (wx < 4 && wz < 24) continue;

                    float distEdge = Mathf.Max(0f, Mathf.Max(-wx, wz - 94f));
                    if (wx > 64 && wz < 84) continue; // не перекрываем каньон и луг

                    int seed = wx * 17 + wz * 31;
                    float n = Mathf.PerlinNoise(wx * 0.035f + 4.1f, wz * 0.035f + 1.7f);
                    float n2 = Mathf.PerlinNoise(wx * 0.08f + 9.2f, wz * 0.08f + 5.3f);
                    float h = 2f + Mathf.FloorToInt((n * 5.5f + n2 * 2.5f) + Mathf.Clamp01(distEdge / 26f) * 4.5f);
                    float bot = -4f;
                    Material top = (n2 > 0.55f) ? p.grassLush : p.grass;

                    EmitHillColumn(solid, wx, wz, Step, bot, h, top, p.dirt, p.stone);

                    // Плотные фоновые деревья
                    if (Hash(wx, wz, 721) < 0.62f)
                    {
                        float jx = (Hash(wx, wz, 722) - 0.5f) * 1.4f;
                        float jz = (Hash(wx, wz, 723) - 0.5f) * 1.4f;
                        bool pine = wz > 88f || Hash(wx, wz, 724) < 0.38f;
                        StampTree(trees, new Vector3(wx + Step * 0.5f + jx, h, wz + Step * 0.5f + jz),
                            pine, false, p, seed);
                    }
                }

            // 4. Глубокая долина-каньон под мостами, пещерой и горами (y = -11..-8)
            for (int wz = -44; wz < 152; wz += Step)
                for (int wx = 54; wx < 184 + Sx; wx += Step)
                {
                    bool river = wx >= 72 + Sx && wx <= 84 + Sx && wz < 84;
                    float yFloor = river ? -10.5f : -9.5f + Mathf.Floor(Mathf.PerlinNoise(wx * 0.05f, wz * 0.05f) * 2.5f);

                    if (river)
                    {
                        solid.Quad(new Vector3(wx + Step * 0.5f, -11.0f, wz + Step * 0.5f), 4, Step, Step, p.stone, true);
                        sea.Quad(new Vector3(wx + Step * 0.5f, -10.2f, wz + Step * 0.5f), 4, Step, Step, p.waterRiver, true);
                    }
                    else
                    {
                        Material fm = wz > 92 ? p.mountainStone : (wx > 88 + Sx && wz < 64) ? p.caveRockMoss : p.grassLush;
                        solid.Box(new Vector3(wx + Step * 0.5f, (yFloor - 14f) * 0.5f, wz + Step * 0.5f),
                            new Vector3(Step, yFloor + 14f, Step), fm, default, true);
                        if (wx > 64 && wz < 68 && !OverlapsPlayable(wx, wz, wx + Step, wz + Step) && Hash(wx, wz, 740) < 0.28f)
                            StampTree(trees, new Vector3(wx + Step * 0.5f, yFloor, wz + Step * 0.5f), true, false, p, wx + wz);
                    }
                }

            // 5. Предгорья южнее пещеры на Юго-Востоке (обрамление без перекрытия обзора пещеры)
            for (int wz = -20; wz < 12; wz += Step)
                for (int wx = 84 + (int)Sx; wx < 156 + (int)Sx + 40; wx += Step)
                {
                    if (wx >= 136 && wx <= 198 && wz >= -8) continue; // не закрываем обзор пещеры с юго-запада!
                    if (OverlapsPlayable(wx, wz, wx + Step, wz + Step)) continue;
                    float distOut = Mathf.Max(0f, 8f - wz) + Mathf.Max(0f, wx - 200f);
                    float n = Mathf.PerlinNoise(wx * 0.04f + 2.3f, wz * 0.04f + 8.1f);
                    float h = -6f + Mathf.Floor(n * 5f + Mathf.Clamp01(distOut / 25f) * 5f);
                    bool snow = wx > 172f;
                    EmitHillColumn(solid, wx, wz, Step, -11f, h, snow ? p.snow : p.grassMeadow, snow ? p.redClay : p.dirt, p.mountainStone);
                    if (Hash(wx, wz, 751) < 0.45f)
                        StampTree(trees, new Vector3(wx + Step * 0.5f, h, wz + Step * 0.5f), true, snow, p, wx * 7 + wz);
                }

            // 6. Могучий заснеженный горный хребет на Севере и Востоке (фон за горами и пещерой)
            for (int wz = 56; wz < 168; wz += Step)
                for (int wx = (int)EastX; wx < 188 + Sx + 20; wx += Step)
                {
                    // Оставляем свободным сам игровой массив + небольшой зазор ущелья вокруг него
                    if (wx >= 74 + Sx && wx <= 128 + Sx && wz >= 56 && wz <= 102) continue;
                    // Не перекрываем вид спереди на пещеру и мост
                    if (wx < 126 + Sx && wz < 84) continue;
                    if (OverlapsPlayable(wx, wz, wx + Step, wz + Step)) continue;

                    float dx = Mathf.Max(0f, wx - (126f + Sx));
                    float dz = Mathf.Max(0f, wz - 100f);
                    float ridgeDist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (ridgeDist < 6f) continue; // узкое ущелье-разлом между картой и дальними хребтами

                    float n = Mathf.PerlinNoise(wx * 0.032f + 1.5f, wz * 0.032f + 6.4f);
                    float nPeak = Mathf.PerlinNoise(wx * 0.06f + 11.2f, wz * 0.06f + 3.9f);
                    float h = 5f + Mathf.Floor(n * 11f + nPeak * 7f + Mathf.Clamp01(ridgeDist / 36f) * 8f);

                    EmitMountainColumn(solid, wx, wz, Step, -10f, h, p);

                    if (h <= 18f && Hash(wx, wz, 771) < 0.35f)
                        StampTree(trees, new Vector3(wx + Step * 0.5f, h, wz + Step * 0.5f), true, true, p, wx * 13 + wz);
                }

            var sr = solid.Spawn("D_Backdrop_Solid", "BackdropTerrain", root);
            if (sr != null) sr.gameObject.isStatic = true;
            var wr = sea.Spawn("D_Backdrop_Sea", "BackdropWater", root, default, ShadowCastingMode.Off);
            if (wr != null) wr.gameObject.isStatic = true;
            var tr = trees.Spawn("D_Backdrop_Trees", "BackdropTrees", root);
            if (tr != null) tr.gameObject.isStatic = true;
        }

        private static void BuildSeaIslet(VB solid, VB trees, float cx, float cz, float w, float d, float maxH, DioramaModels.Pal p, int seed)
        {
            int hw = Mathf.RoundToInt(w * 0.5f), hd = Mathf.RoundToInt(d * 0.5f);
            for (int dz = -hd; dz < hd; dz += 2)
                for (int dx = -hw; dx < hw; dx += 2)
                {
                    float r = Mathf.Sqrt((dx + 1f) * (dx + 1f) / (hw * hw) + (dz + 1f) * (dz + 1f) / (hd * hd));
                    if (r > 1.05f) continue;
                    float h = Mathf.Max(1f, Mathf.Round((1f - r * 0.7f) * maxH));
                    float wx = cx + dx, wz = cz + dz;
                    EmitHillColumn(solid, wx, wz, 2f, -3.5f, h, p.grassLush, p.dirt, p.stone);
                    if (r < 0.55f && Hash(dx, dz, seed) < 0.35f)
                        StampTree(trees, new Vector3(wx + 1f, h, wz + 1f), true, false, p, seed + dx * 3 + dz);
                }
        }

        private static void EmitHillColumn(VB vb, float wx, float wz, float size, float bot, float top, Material cap, Material soil, Material rock)
        {
            if (top <= bot + 0.2f) return;
            float cx = wx + size * 0.5f, cz = wz + size * 0.5f;
            float capH = Mathf.Min(0.45f, top - bot);
            vb.Box(new Vector3(cx, top - capH * 0.5f, cz), new Vector3(size + 0.06f, capH, size + 0.06f), cap, default, true);
            float y = top - capH;
            float soilH = Mathf.Min(1.8f, y - bot);
            if (soilH > 0.1f)
            {
                vb.Box(new Vector3(cx, y - soilH * 0.5f, cz), new Vector3(size, soilH, size), soil, default, true);
                y -= soilH;
            }
            if (y > bot + 0.1f)
                vb.Box(new Vector3(cx, (y + bot) * 0.5f, cz), new Vector3(size, y - bot, size), rock, default, true);
        }

        private static void EmitMountainColumn(VB vb, float wx, float wz, float size, float bot, float top, DioramaModels.Pal p)
        {
            if (top <= bot + 0.2f) return;
            float cx = wx + size * 0.5f, cz = wz + size * 0.5f;
            float snowH = 0.5f;
            vb.Box(new Vector3(cx, top - snowH * 0.5f, cz), new Vector3(size + 0.08f, snowH, size + 0.08f), p.snow, default, true);
            float y = top - snowH;
            float clayH = Mathf.Min(1.4f, y - bot);
            if (clayH > 0.1f)
            {
                vb.Box(new Vector3(cx, y - clayH * 0.5f, cz), new Vector3(size, clayH, size), p.redClay, default, true);
                y -= clayH;
            }
            if (y > bot + 0.1f)
                vb.Box(new Vector3(cx, (y + bot) * 0.5f, cz), new Vector3(size, y - bot, size), p.mountainStone, default, true);
        }

        private static void StampTree(VB vb, Vector3 pos, bool pine, bool snow, DioramaModels.Pal p, int seed)
        {
            if (pine)
            {
                vb.Box(pos + new Vector3(0f, 0.8f, 0f), new Vector3(0.55f, 1.6f, 0.55f), p.bark);
                Material leaf = (seed % 2 == 0) ? p.pine : p.pineDark;
                for (int i = 0; i < 3; i++)
                {
                    float w = 2.6f - i * 0.6f;
                    vb.Box(pos + new Vector3(0f, 1.7f + i * 0.9f, 0f), new Vector3(w, 0.72f, w), leaf, new Vector3(0f, i * 20f, 0f));
                    if (snow)
                        vb.Box(pos + new Vector3(0f, 2.12f + i * 0.9f, 0f), new Vector3(w * 0.88f, 0.16f, w * 0.88f), p.snow, new Vector3(0f, i * 20f, 0f));
                }
                vb.Box(pos + new Vector3(0f, 4.3f, 0f), new Vector3(0.65f, 0.7f, 0.65f), snow ? p.snow : leaf);
            }
            else
            {
                Material leafA = (seed % 2 == 0) ? p.leaves : p.leavesLight;
                Material leafB = (seed % 2 == 0) ? p.leavesLight : p.leaves;
                vb.Box(pos + new Vector3(0f, 1.1f, 0f), new Vector3(0.55f, 2.2f, 0.55f), p.bark)
                  .Box(pos + new Vector3(0f, 2.7f, 0f), new Vector3(2.6f, 1.2f, 2.6f), leafA)
                  .Box(pos + new Vector3(0.2f, 3.5f, -0.1f), new Vector3(1.8f, 0.8f, 1.8f), leafB);
            }
        }
    }
}
