using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.EditorTools.VoxelKit;

namespace DungeonJam.EditorTools
{
    // Блоки-конструктор для арен-диорам «Наследия отца»: столбики земли со слоями почвы и камня,
    // лестницы с пандусом, вода, мосты, стены пещеры, кристаллы, снежные ели, зубцы, водопады, стол отца.
    // Сетка 2 м, шаг высоты 1 м. Низ каждой диорамы — на столешнице (y = Base).
    // Блоки пересоздаются при каждой сборке (GUID сохраняется) — собранные из них арены обновляются сами.
    public static partial class VoxelModels
    {
        public const float ArenaBase = -3f;
        public const int GroundLayer = 8;
        public const int IgnoreRaycastLayer = 2;

        public class APal
        {
            public Material path, bedrock, caveFloor, caveMoss, caveRock, caveWater, snow, mountainStone, redClay, ice,
                waterfall, waterfallCave, foam, wallpaper, floorBoards, boxLid, felt, leather;
            public Material caveRockWet, caveRockMoss, caveFloorDamp;
            /// <summary>Варианты камня стен пещеры (основной с редкой рудой, мокрый, замшелый).</summary>
            public Material[] caveRocks;
        }

        private static int Mod(int v, int m) => ((v % m) + m) % m;

        public enum RockKind { Plain, Wet, Mossy }

        /// <summary>
        /// Скальная порода 128 px (8 м до повтора): изогнутые пласты, трещины, крупные пятна оттенка, редкая руда.
        /// glow — карта свечения руды (null, если руды нет).
        /// </summary>
        private static TexPair RockTex(string name, int seed, int size, Color dark, Color mid, Color light, Color accent,
            RockKind kind, Color[] specks, float oreChance, out Texture2D glow)
        {
            var ore = new Color[size * size];
            bool anyOre = false;
            var pair = TexH(name, size, (x, y) =>
            {
                int q = x & ~1, r = y & ~1; // «пиксель» 2×2 — крупный, как у остальных блоков
                float warp = TileFbm(q, r, size, 2, 2, seed + 5);
                float band = (r + warp * 20f) / 8f;
                int layer = Mod(Mathf.FloorToInt(band), size / 8);
                float inBand = band - Mathf.Floor(band);
                float layerTint = 0.82f + 0.32f * Hash(layer, 0, seed + 3);
                float baseN = TileFbm(q, r, size, 8, 3, seed);
                float crackN = TileFbm(q, r, size, 4, 3, seed + 11);
                bool crack = Mathf.Abs(crackN - 0.5f) < 0.022f;
                bool groove = inBand < 0.12f && Hash(q / 4, layer, seed + 13) < 0.7f;

                Color c = baseN < 0.4f ? dark : baseN > 0.6f ? light : mid;
                c *= layerTint;
                float big = TileFbm(x, y, size, 2, 2, seed + 21);
                c = Color.Lerp(c, accent, Mathf.Clamp01((big - 0.45f) * 1.4f));
                float h = 0.45f + (baseN - 0.5f) * 0.9f;

                if (kind == RockKind.Mossy)
                {
                    float m = TileFbm(q, r, size, 4, 3, seed + 41);
                    if (m > 0.56f)
                    {
                        c = Color.Lerp(Hex("24493f"), Hex("3f7558"), Hash(q, r, seed + 42));
                        h += 0.18f;
                    }
                }
                if (kind == RockKind.Wet)
                {
                    // Вертикальные потёки влаги.
                    float drip = TileNoise(q / 2f, r / 16f, size / 2, seed + 51);
                    if (Hash(q / 2, 0, seed + 52) < 0.22f && drip > 0.45f) c = Color.Lerp(c, Hex("123236"), 0.55f);
                }
                if (groove) { c *= 0.72f; h -= 0.28f; }
                if (crack) { c = dark * 0.45f; h = 0.02f; }

                int i = y * size + x;
                if (!crack && specks != null && baseN > 0.52f && Hash(q / 2, r / 2, seed + 7) < oreChance)
                {
                    ore[i] = specks[(int)(Hash(q / 2, r / 2, seed + 9) * specks.Length) % specks.Length];
                    c = ore[i];
                    h += 0.3f;
                    anyOre = true;
                }
                else ore[i] = Color.black;
                return (Jitter(c, Hash(x, y, seed + 1), 0.05f), h);
            }, 2.5f);
            glow = anyOre ? Tex(name + "Glow", size, (x, y) => ore[y * size + x]) : null;
            return pair;
        }

        /// <summary>Каменный пол пещеры: неровные плиты разного размера с гравием в щелях, сырые пятна, камешки.</summary>
        private static TexPair CaveFloorTex(string name, int seed, int size, Color dark, Color mid, Color light, bool damp)
        {
            // Текстура — 4×4 «плитки» по 2 м (32 px): верх клетки показывает ровно одну, у каждой свой набор плит.
            return TexH(name, size, (x, y) =>
            {
                int tx = x / 32, ty = y / 32, lx = x % 32, ly = y % 32;
                int tile = ty * 8 + tx;
                int pts = 3 + (int)(Hash(tile, 0, seed + 20) * 3f);
                float d1 = float.MaxValue, d2 = float.MaxValue;
                int id = 0;
                for (int k = 0; k < pts; k++)
                {
                    var pnt = new Vector2(3f + 26f * Hash(tile, k, seed + 21), 3f + 26f * Hash(tile, k, seed + 22));
                    float d = Vector2.Distance(new Vector2(lx + 0.5f, ly + 0.5f), pnt);
                    if (d < d1) { d2 = d1; d1 = d; id = tile * 8 + k; }
                    else if (d < d2) d2 = d;
                }
                float border = Mathf.Min(Mathf.Min(lx + 0.5f, 31.5f - lx), Mathf.Min(ly + 0.5f, 31.5f - ly));
                float edge = Mathf.Min(d2 - d1, border * 2f);
                float tone = 0.8f + 0.35f * Hash(id, 0, seed + 2);
                float n = TileFbm(x & ~1, y & ~1, size, 8, 2, seed + 3);
                float wet = TileFbm(x, y, size, 2, 3, seed + 4);
                Color c;
                float h;
                if (edge < 2.2f)
                {
                    // Щель: гравий, иногда мох.
                    bool pebble = Hash(x, y, seed + 5) < 0.18f;
                    bool moss = TileFbm(x, y, size, 4, 2, seed + 6) > 0.6f;
                    c = moss ? Hex("23443b") : pebble ? light * 0.8f : dark * 0.6f;
                    h = pebble ? 0.25f : 0.05f;
                }
                else
                {
                    c = (n < 0.42f ? dark : n > 0.6f ? light : mid) * tone;
                    // Скос к краю плиты — рельеф по нормалям.
                    h = 0.55f + Mathf.Clamp01((edge - 2.2f) / 5f) * 0.35f + (n - 0.5f) * 0.2f;
                    if (Hash(x / 2, y / 2, seed + 8) < 0.012f) { c = light * 1.1f; h += 0.2f; }
                }
                float wetK = damp ? 0.55f : 0.68f;
                if (wet > wetK) c = Color.Lerp(c, Hex("15262b"), Mathf.Clamp01((wet - wetK) * 4f) * 0.6f);
                return (Jitter(c, Hash(x, y, seed + 1), 0.05f), h);
            }, 2.5f);
        }

        /// <summary>Мох: кочки с просветами камня и светлыми побегами.</summary>
        private static TexPair MossTex(string name, int seed, int size)
        {
            return TexH(name, size, (x, y) =>
            {
                int q = x & ~1, r = y & ~1;
                float clump = TileFbm(q, r, size, 6, 3, seed);
                // У края 2-метровой клетки мох редеет — стык соседних клеток не бросается в глаза.
                int bx = x % 32, by = y % 32;
                float border = Mathf.Min(Mathf.Min(bx, 31 - bx), Mathf.Min(by, 31 - by));
                if (border < 3f) clump -= (3f - border) * 0.07f;
                float big = TileFbm(x, y, size, 2, 2, seed + 2);
                if (clump < 0.36f) return (Jitter(Hex("2a2b31"), Hash(x, y, seed + 1), 0.06f), 0.1f);
                Color c = Color.Lerp(Hex("1d3531"), Hex("3a6b58"), clump);
                c = Color.Lerp(c, Hex("2f5a37"), Mathf.Clamp01(big - 0.5f) * 1.2f);
                float h = 0.4f + clump * 0.5f;
                if (Hash(x, y, seed + 3) < 0.04f) { c = Hex("6fae80"); h += 0.25f; }
                return (Jitter(c, Hash(x, y, seed + 1), 0.06f), h);
            }, 2.5f);
        }

        /// <summary>
        /// Доски size×size: plank — ширина доски в пикселях, у каждого ряда свои стыки (длина 1/4, 1/2 или вся текстура),
        /// волокна, сучки, выгоревшие пятна. alongX — доски вдоль u, иначе вдоль v.
        /// </summary>
        private static TexPair PlanksTex(string name, int seed, int size, int plank, Color wood, Color gap, bool alongX, float wear)
        {
            return TexH(name, size, (px, py) =>
            {
                int x = alongX ? px : py, y = alongX ? py : px;
                int row = y / plank, ly = y % plank;
                int len = size >> (int)(Hash(row, 1, seed) * 3f); // size, size/2, size/4
                int along = Mod(x + (int)(Hash(row, 0, seed) * size), size);
                int seg = along / len, inSeg = along % len;
                if (ly == 0) return (Jitter(gap, Hash(px, py, seed + 1), 0.08f), 0f);
                if (inSeg == 0) return (Jitter(gap * 1.3f, Hash(px, py, seed + 1), 0.08f), 0.12f);

                float tone = 0.8f + 0.38f * Hash(row * 7 + seg, 2, seed);
                Color c = wood * tone;
                float h = 0.72f;
                // Волокна — волнистые продольные линии.
                int wave = Mathf.FloorToInt(TileNoise(x * 6f / size, row + seg * 0.37f, 6, seed + 3) * 3f);
                if (Mod(ly + wave, 3) == 0 && Hash(x / 5, row, seed + 4) < 0.75f) { c *= 0.82f; h = 0.6f; }
                // Сучок.
                if (Hash(row, seg + 11, seed + 5) < 0.35f)
                {
                    float kx = len * (0.2f + 0.6f * Hash(row, seg, seed + 6));
                    float dk = Mathf.Abs(inSeg - kx) * 0.6f + Mathf.Abs(ly - plank * 0.5f);
                    if (dk < 1.2f) { c = gap * 1.6f; h = 0.45f; }
                    else if (dk < 2.4f) { c *= 0.75f; h = 0.62f; }
                }
                // Выгоревшие и потёртые места.
                float big = TileFbm(px, py, size, 3, 3, seed + 7);
                c *= 1f + (big - 0.5f) * wear;
                return (Jitter(c, Hash(px, py, seed + 1), 0.05f), h);
            }, 2.5f);
        }

        /// <summary>Сукно под диорамой: ворс, вытертые и потемневшие места (256 px — 16 м до повтора).</summary>
        private static TexPair FeltTex(string name, int seed, int size, Color baseColor)
        {
            return TexH(name, size, (x, y) =>
            {
                float big = TileFbm(x, y, size, 3, 3, seed);
                float fiber = Hash(x, y, seed + 1);
                float streak = TileNoise(x / 2f, y / 9f, size / 2, seed + 2);
                Color c = baseColor * (0.9f + (big - 0.5f) * 0.35f + (streak - 0.5f) * 0.12f);
                return (Jitter(c, fiber, 0.06f), 0.5f + (fiber - 0.5f) * 0.25f + (streak - 0.5f) * 0.2f);
            }, 1.5f);
        }

        /// <summary>Кожа переплёта: мелкая зернистость и потёртости.</summary>
        private static TexPair LeatherTex(string name, int seed, int size, Color baseColor)
        {
            return TexH(name, size, (x, y) =>
            {
                float grain = TileFbm(x, y, size, 16, 2, seed);
                float pore = Hash(x, y, seed + 2);
                float wear = TileFbm(x, y, size, 2, 3, seed + 3);
                Color c = baseColor * (0.85f + grain * 0.3f) * (pore < 0.12f ? 0.8f : 1f);
                c = Color.Lerp(c, baseColor * 1.4f, Mathf.Clamp01(wear - 0.6f) * 1.5f);
                return (Jitter(c, Hash(x, y, seed + 1), 0.03f), 0.4f + grain * 0.4f - (pore < 0.12f ? 0.15f : 0f));
            }, 1.5f);
        }

        /// <summary>Обои: полосы, ромбики со сдвигом через ряд, швы полотен, выцветшие пятна.</summary>
        private static TexPair WallpaperTex(string name, int seed, int size)
        {
            return TexH(name, size, (x, y) =>
            {
                int row = y / 32;
                int xx = x + (row % 2) * 8;
                int cx = Mod(xx, 16), cy = y % 32;
                float dx = cx - 7.5f, dy = cy - 15.5f;
                bool stripe = cx < 2;
                float lz = Mathf.Abs(dx) / 3.2f + Mathf.Abs(dy) / 6f;
                bool motif = lz < 1f;
                bool ring = !motif && lz < 1.35f && (x + y) % 2 == 0;
                bool seam = x % 32 == 31;
                Color c = stripe ? Hex("3d2a24") : Hex("54392f");
                float h = 0.5f;
                if (motif) { c = lz < 0.45f ? Hex("b89458") : Hex("8e6c3e"); h = 0.75f; }
                else if (ring) { c = Hex("6b4a36"); h = 0.6f; }
                if (seam) { c *= 0.85f; h = 0.75f; }
                float stain = TileFbm(x, y, size, 3, 3, seed + 2);
                c *= 1f - Mathf.Clamp01(stain - 0.58f) * 1.2f;
                c = Color.Lerp(c, Hex("6a5446"), Mathf.Clamp01(0.4f - stain) * 0.8f); // выцветание
                return (Jitter(c, Hash(x, y, seed + 1), 0.04f), h);
            }, 2f);
        }

        public static APal A;

        private static string ArenaBlockDir(string biome) => $"{PrefabDir}/Arena/Blocks/{biome}";

        /// <summary>Камень с редкими вкраплениями (руды); emissive — светящиеся вкрапления в отдельной карте.</summary>
        private static Texture2D Ore(string name, int seed, Color dark, Color mid, Color light, Color[] specks, float chance, bool emissionOnly = false)
        {
            return Tex(name, 16, (x, y) =>
            {
                float s = Hash(x / 2, y / 2, seed + 7);
                if (s < chance) return specks[(int)(Hash(x / 2, y / 2, seed + 9) * specks.Length) % specks.Length];
                if (emissionOnly) return Color.black;
                float h = Hash(x / 2, y / 2, seed);
                Color c = h < 0.25f ? dark : h > 0.8f ? light : mid;
                return Jitter(c, Hash(x, y, seed + 1), 0.07f);
            });
        }

        public static APal CreateArenaPalette()
        {
            var a = new APal();
            a.path = Mat("V_ArenaPath", Noise3("ArenaPath", 16, 401, Hex("6b5233"), Hex("82663f"), Hex("a08257"), 2), 0.08f);
            // Коренная порода (низ всех диорам): серые пласты, руды совсем немного.
            a.bedrock = MatN("V_Bedrock", RockTex("Bedrock", 403, 64, Hex("4a4c4a"), Hex("5c5e5b"), Hex("6f716d"), Hex("5a5048"),
                RockKind.Plain, new[] { Hex("c0607a"), Hex("5fb8c0"), Hex("d8c860") }, 0.006f, out _), 0.12f);
            // Пещера: текстуры 128 px — рисунок повторяется раз в 8 м, а не каждый метр; рельеф — картой нормалей.
            a.caveFloor = MatN("V_CaveFloor", CaveFloorTex("CaveFloor", 405, 128, Hex("26272d"), Hex("33343b"), Hex("454650"), false), 0.25f);
            a.caveFloorDamp = MatN("V_CaveFloorDamp", CaveFloorTex("CaveFloorDamp", 406, 128, Hex("222a2d"), Hex("2d363a"), Hex("3d494c"), true), 0.45f);
            a.caveMoss = MatN("V_CaveMoss", MossTex("CaveMoss", 407, 64), 0.2f);
            var rockSpecks = new[] { Hex("b66cff"), Hex("5ff0e6") };
            var rock = RockTex("CaveRock", 409, 128, Hex("17171c"), Hex("22222a"), Hex("30303a"), Hex("2a2420"), RockKind.Plain, rockSpecks, 0.004f, out var rockGlow);
            a.caveRock = MatN("V_CaveRock", rock, 0.15f, 1f, new Color(0.9f, 0.9f, 0.9f), rockGlow);
            a.caveRockWet = MatN("V_CaveRockWet", RockTex("CaveRockWet", 433, 128, Hex("141a1e"), Hex("1c242a"), Hex("283238"), Hex("17302f"),
                RockKind.Wet, null, 0f, out _), 0.45f);
            a.caveRockMoss = MatN("V_CaveRockMoss", RockTex("CaveRockMoss", 435, 128, Hex("19191d"), Hex("24242a"), Hex("323138"), Hex("26261f"),
                RockKind.Mossy, null, 0f, out _), 0.18f);
            a.caveRocks = new[] { a.caveRock, a.caveRockWet, a.caveRockMoss };
            a.caveWater = Mat("V_CaveWater", Tex("CaveWater", 16, (x, y) =>
            {
                bool ripple = (x * 2 + y) % 9 == 0 && Hash(x, y, 411) < 0.7f;
                return Jitter(ripple ? Hex("6ff0e0") : Hex("1c6a72"), Hash(x, y, 412), 0.06f);
            }), 0.85f, 0f, new Color(0.02f, 0.16f, 0.19f));
            a.snow = Mat("V_Snow", Noise3("Snow", 16, 413, Hex("cfdbe6"), Hex("e4edf5"), Hex("f8fbff"), 2), 0.3f);
            a.mountainStone = Mat("V_MountainStone", Ore("MountainStone", 415, Hex("5f6066"), Hex("74757b"), Hex("8a8b91"),
                new[] { Hex("9a9ba2"), Hex("4c4d52") }, 0.06f), 0.15f);
            a.redClay = Mat("V_RedClay", Noise3("RedClay", 16, 417, Hex("5e2f22"), Hex("74402c"), Hex("8c5238"), 2), 0.1f);
            a.ice = Mat("V_Ice", Noise3("Ice", 16, 419, Hex("8fc4df"), Hex("a8d6ec"), Hex("cdeaf7"), 3), 0.85f, 0f, new Color(0.05f, 0.12f, 0.18f));
            a.waterfall = Mat("V_Waterfall", Tex("Waterfall", 16, (x, y) =>
            {
                bool streak = Hash(x, y / 4, 421) < 0.3f;
                return Jitter(streak ? Hex("cfeefa") : Hex("4f9cc0"), Hash(x, y, 422), 0.06f);
            }), 0.8f, 0f, new Color(0.08f, 0.22f, 0.3f));
            a.waterfallCave = Mat("V_WaterfallCave", Tex("WaterfallCave", 16, (x, y) =>
            {
                bool streak = Hash(x, y / 4, 423) < 0.3f;
                return Jitter(streak ? Hex("a8fff2") : Hex("2b8f96"), Hash(x, y, 424), 0.06f);
            }), 0.8f, 0f, new Color(0.1f, 0.7f, 0.75f));
            a.foam = Mat("V_Foam", Noise3("Foam", 16, 425, Hex("cfe6ee"), Hex("e6f4f8"), Hex("ffffff"), 1), 0.4f);
            // Комната: крупные текстуры (8–16 м до повтора) с рельефом швов, волокон и узора.
            a.wallpaper = MatN("V_Wallpaper", WallpaperTex("Wallpaper", 427, 128), 0.05f, 0.8f);
            a.felt = MatN("V_Felt", FeltTex("Felt", 437, 256, Hex("1f4a2c")), 0.05f, 0.6f);
            a.leather = MatN("V_BookLeather", LeatherTex("BookLeather", 439, 64, Hex("2b2240")), 0.35f);
            a.floorBoards = MatN("V_FloorBoards", PlanksTex("FloorBoards", 429, 256, 6, Hex("4a2f1b"), Hex("1c120b"), false, 0.5f), 0.3f);
            a.boxLid = Mat("V_BoxLid", Tex("BoxLid", 16, (x, y) =>
            {
                bool border = x == 0 || y == 0 || x == 15 || y == 15 || x == 2 || y == 2 || x == 13 || y == 13;
                bool emblem = Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f) < 4f;
                return border ? Hex("c9a227") : emblem ? Hex("e8d9a8") : Hex("5a1c1c");
            }), 0.3f, 0f, null, null, null, 1f);
            A = a;
            return a;
        }

        private static GameObject SaveBlock(GameObject go, string biome, string id) => SavePrefab(go, $"{ArenaBlockDir(biome)}/{id}.prefab");

        private static void SetLayer(GameObject go, int layer) => go.layer = layer;

        // ---------------------------------------------------------------- земля
        public class GroundLook
        {
            public Material top, topAlt, band, soil, stone;
            public float bandDepth = 0.35f, soilDepth = 1.8f;
            public bool snowCap;
        }

        /// <summary>Столбик земли 2×2 м от столешницы (y = −3) до высоты h: верх, полоса под ним, почва, камень, «коренная порода».</summary>
        public static GameObject GroundColumn(string biome, string id, int h, GroundLook look, int seed)
        {
            var go = new GameObject(id);
            var v = new VB();
            const float cap = 0.3f;
            float top = h;
            v.Box(new Vector3(0f, top - cap * 0.5f, 0f), new Vector3(look.snowCap ? 2.04f : 2f, cap, look.snowCap ? 2.04f : 2f), look.top, default, false, seed, !look.snowCap);
            float y = top - cap;
            if (look.band != null && look.bandDepth > 0f && y - look.bandDepth > ArenaBase)
            {
                v.Box(new Vector3(0f, y - look.bandDepth * 0.5f, 0f), new Vector3(2f, look.bandDepth, 2f), look.band, default, false, seed + 1);
                y -= look.bandDepth;
            }
            float soilBottom = Mathf.Max(ArenaBase + 0.4f, Mathf.Min(y, Mathf.Max(-1f, y - look.soilDepth)));
            if (look.soil != null && y - soilBottom > 0.01f)
            {
                v.Box(new Vector3(0f, (y + soilBottom) * 0.5f, 0f), new Vector3(2f, y - soilBottom, 2f), look.soil, default, false, seed + 2);
                y = soilBottom;
            }
            if (y - ArenaBase > 0.4f)
            {
                v.Box(new Vector3(0f, (y + ArenaBase + 0.4f) * 0.5f, 0f), new Vector3(2f, y - ArenaBase - 0.4f, 2f), look.stone, default, false, seed + 3);
                y = ArenaBase + 0.4f;
            }
            v.Box(new Vector3(0f, (y + ArenaBase) * 0.5f, 0f), new Vector3(2f, y - ArenaBase, 2f), A.bedrock, default, false, seed + 4);
            // Снежные «подтёки» по краям шапки.
            if (look.snowCap)
                for (int i = 0; i < 4; i++)
                {
                    var dir = Quaternion.Euler(0f, i * 90f, 0f);
                    float off = (Hash(i, 1, seed) - 0.5f) * 1.2f;
                    float len = 0.2f + Hash(i, 2, seed) * 0.35f;
                    v.Box(dir * new Vector3(off, top - cap - len * 0.5f, 1.02f), new Vector3(0.4f, len, 0.06f), look.top, new Vector3(0f, i * 90f, 0f));
                }
            v.Spawn($"Arena_{biome}_{id}", "Mesh", go.transform);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, (top + ArenaBase) * 0.5f, 0f);
            col.size = new Vector3(2f, top - ArenaBase, 2f);
            SetLayer(go, GroundLayer);
            return SaveBlock(go, biome, id);
        }

        /// <summary>Лестница: подъём с h−1 до h в сторону локального +Z. Ступени — для глаз, наклонный пандус — для ходьбы.</summary>
        public static GameObject Stairs(string biome, string id, int h, Material step, Material side, GroundLook baseLook, int seed)
        {
            var go = new GameObject(id);
            var v = new VB();
            float low = h - 1;
            // Основание (как столбик земли высотой h−1, без верхней шапки).
            v.Box(new Vector3(0f, (low - 0.05f + ArenaBase) * 0.5f, 0f), new Vector3(2f, low - 0.05f - ArenaBase, 2f), baseLook.stone, default, false, seed);
            v.Box(new Vector3(0f, low - 0.025f, 0f), new Vector3(2f, 0.05f, 2f), step, default, false, seed + 1);
            for (int i = 0; i < 4; i++)
            {
                float hgt = 0.25f * (i + 1);
                v.Box(new Vector3(0f, low + hgt * 0.5f, -1f + 0.25f + i * 0.5f), new Vector3(1.7f, hgt, 0.5f), step, default, false, seed + 2 + i);
            }
            // Бортики по бокам лестницы.
            foreach (float s in new[] { -0.93f, 0.93f })
                for (int i = 0; i < 4; i++)
                    v.Box(new Vector3(s, low + 0.25f * (i + 1) * 0.5f + 0.06f, -1f + 0.25f + i * 0.5f), new Vector3(0.16f, 0.25f * (i + 1) + 0.12f, 0.5f), side, default, false, seed + 8 + i);
            v.Spawn($"Arena_{biome}_{id}", "Mesh", go.transform);

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, (low + ArenaBase) * 0.5f, 0f);
            col.size = new Vector3(2f, low - ArenaBase, 2f);
            var ramp = new GameObject("Ramp");
            ramp.transform.SetParent(go.transform, false);
            var rot = Quaternion.Euler(-26.565f, 0f, 0f);
            ramp.transform.localRotation = rot;
            ramp.transform.localPosition = new Vector3(0f, low + 0.5f, 0f) - rot * Vector3.up * 0.1f;
            var rc = ramp.AddComponent<BoxCollider>();
            rc.size = new Vector3(1.9f, 0.2f, 2.3f);
            SetLayer(go, GroundLayer);
            SetLayer(ramp, GroundLayer);
            return SaveBlock(go, biome, id);
        }

        /// <summary>Вода в клетке на уровне h (гладь на h−0.4) с невидимым барьером — вброд не пройти.</summary>
        public static GameObject WaterCell(string biome, string id, int h, Material water, GroundLook bed, int seed)
        {
            var go = new GameObject(id);
            var v = new VB();
            float bedTop = h - 0.9f;
            v.Box(new Vector3(0f, (bedTop + ArenaBase) * 0.5f, 0f), new Vector3(2f, bedTop - ArenaBase, 2f), bed.stone, default, false, seed)
             .Box(new Vector3(0f, bedTop - 0.1f, 0f), new Vector3(2f, 0.2f, 2f), bed.soil ?? bed.stone, default, false, seed + 1)
             .Box(new Vector3(0f, h - 0.4f, 0f), new Vector3(2f, 0.08f, 2f), water, default, false, seed + 2);
            v.Spawn($"Arena_{biome}_{id}", "Mesh", go.transform, default, ShadowCastingMode.Off);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, (bedTop + ArenaBase) * 0.5f, 0f);
            col.size = new Vector3(2f, bedTop - ArenaBase, 2f);
            SetLayer(go, GroundLayer);
            var block = new GameObject("Blocker");
            block.transform.SetParent(go.transform, false);
            var bc = block.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, h + 0.3f, 0f);
            bc.size = new Vector3(2f, 1.6f, 2f);
            NotWalkable(block);
            SetLayer(block, IgnoreRaycastLayer);
            return SaveBlock(go, biome, id);
        }

        /// <summary>Мост вдоль локального Z на высоте h. overWater — с водой под настилом, иначе — над пропастью (сваи до стола).</summary>
        public static GameObject BridgeCell(string biome, string id, int h, bool overWater, Material water, GroundLook bed, int seed)
        {
            var go = new GameObject(id);
            var v = new VB();
            if (overWater)
            {
                float bedTop = h - 0.9f;
                v.Box(new Vector3(0f, (bedTop + ArenaBase) * 0.5f, 0f), new Vector3(2f, bedTop - ArenaBase, 2f), bed.stone, default, false, seed)
                 .Box(new Vector3(0f, h - 0.4f, 0f), new Vector3(2f, 0.08f, 2f), water, default, false, seed + 1);
            }
            for (int i = 0; i < 5; i++)
                v.Box(new Vector3(0f, h - 0.05f, -0.8f + i * 0.4f), new Vector3(1.8f, 0.1f, 0.36f), P.planks, new Vector3(0f, (Hash(i, 1, seed) - 0.5f) * 4f, 0f));
            v.Box(new Vector3(-0.7f, h - 0.16f, 0f), new Vector3(0.14f, 0.14f, 2f), P.bark).Box(new Vector3(0.7f, h - 0.16f, 0f), new Vector3(0.14f, 0.14f, 2f), P.bark);
            float postBottom = overWater ? h - 0.9f : ArenaBase;
            foreach (float s in new[] { -0.92f, 0.92f })
            {
                v.Box(new Vector3(s, h + 0.75f, 0f), new Vector3(0.1f, 0.08f, 2f), P.planks);
                foreach (float z in new[] { -0.9f, 0.9f })
                    v.Box(new Vector3(s, (h + 0.9f + postBottom) * 0.5f, z), new Vector3(0.14f, h + 0.9f - postBottom, 0.14f), P.bark);
            }
            v.Spawn($"Arena_{biome}_{id}", "Mesh", go.transform);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, h - 0.1f, 0f);
            col.size = new Vector3(2f, 0.2f, 2f);
            SetLayer(go, GroundLayer);
            var rails = new GameObject("Rails");
            rails.transform.SetParent(go.transform, false);
            foreach (float s in new[] { -1f, 1f })
            {
                var rc = rails.AddComponent<BoxCollider>();
                rc.center = new Vector3(s * 0.95f, h + 0.6f, 0f);
                rc.size = new Vector3(0.15f, 1.2f, 2f);
            }
            NotWalkable(rails);
            SetLayer(rails, IgnoreRaycastLayer);
            return SaveBlock(go, biome, id);
        }

        /// <summary>Стена пещеры у пола высоты h: нижняя часть (до h+1.4) и верх «Upper» (срезается камерой).</summary>
        /// <param name="rock">Порода блока (варианты A.caveRocks); выступы — другой породой для контраста.</param>
        public static GameObject CaveWall(string id, int h, int seed, Material rock = null, Material ledge = null)
        {
            rock = rock != null ? rock : A.caveRock;
            ledge = ledge != null ? ledge : rock;
            var go = new GameObject(id);
            var lo = new VB();
            float split = h + 1.4f;
            lo.Box(new Vector3(0f, (split + ArenaBase) * 0.5f, 0f), new Vector3(2f, split - ArenaBase, 2f), rock, default, false, seed);
            // Выступы и сколы по граням у пола — стена не плоская.
            for (int i = 0; i < 4; i++)
            {
                var dir = Quaternion.Euler(0f, i * 90f, 0f);
                int n = 1 + (int)(Hash(i, 20, seed) * 2.5f);
                for (int k = 0; k < n; k++)
                {
                    float w = 0.4f + Hash(i * 5 + k, 21, seed) * 0.7f, hh = 0.3f + Hash(i * 5 + k, 22, seed) * 0.9f;
                    float d = 0.08f + Hash(i * 5 + k, 23, seed) * 0.12f; // насколько выступает за грань
                    float off = (Hash(i * 5 + k, 24, seed) - 0.5f) * (2f - w);
                    float yy = h + 0.05f + hh * 0.5f + Hash(i * 5 + k, 25, seed) * 0.6f;
                    lo.Box(dir * new Vector3(off, 0f, 1f) + Vector3.up * yy, new Vector3(w, hh, d * 2f), k == 0 ? ledge : rock,
                        new Vector3(0f, i * 90f, 0f), false, seed + 30 + i * 5 + k);
                }
            }
            var up = new VB();
            float top = h + 3.4f + Hash(1, 1, seed) * 0.8f;
            up.Box(new Vector3(0f, (top + split) * 0.5f, 0f), new Vector3(2f, top - split, 2f), rock, default, false, seed + 1);
            for (int i = 0; i < 3; i++)
            {
                float sx = 0.5f + Hash(i, 2, seed) * 0.8f, sz = 0.5f + Hash(i, 3, seed) * 0.8f, sy = 0.3f + Hash(i, 4, seed) * 0.9f;
                up.Box(new Vector3((Hash(i, 5, seed) - 0.5f) * (2f - sx), top + sy * 0.5f, (Hash(i, 6, seed) - 0.5f) * (2f - sz)), new Vector3(sx, sy, sz), i == 0 ? ledge : rock, default, false, seed + 10 + i);
            }
            lo.Spawn($"Arena_Cave_{id}_Lower", "Lower", go.transform);
            up.Spawn($"Arena_Cave_{id}_Upper", "Upper", go.transform);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, (top + ArenaBase) * 0.5f, 0f);
            col.size = new Vector3(2f, top - ArenaBase, 2f);
            NotWalkable(go);
            return SaveBlock(go, "Cave", id);
        }

        /// <summary>Невидимая стенка по краю диорамы (2 м вдоль X): никто не падает со стола. Снаряды пролетают.</summary>
        public static GameObject Barrier(string id)
        {
            var go = new GameObject(id);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2.5f, 0f);
            col.size = new Vector3(2f, 5f, 0.3f);
            go.AddComponent<ArenaBarrier>();
            NotWalkable(go);
            SetLayer(go, IgnoreRaycastLayer);
            return SaveBlock(go, "Common", id);
        }

        /// <summary>Водопад с края клетки воды (в сторону локального +Z) до столешницы, с пеной внизу.</summary>
        public static GameObject Waterfall(string biome, string id, int h, Material fall, int seed)
        {
            var go = new GameObject(id);
            var v = new VB();
            float topY = h - 0.38f;
            v.Box(new Vector3(0f, topY, 0.95f), new Vector3(1.5f, 0.12f, 0.3f), fall, default, false, seed);
            v.Box(new Vector3(0f, (topY + ArenaBase) * 0.5f, 1.12f), new Vector3(1.4f, topY - ArenaBase, 0.12f), fall, default, false, seed + 1);
            v.Box(new Vector3(0.3f, (topY + ArenaBase) * 0.5f - 0.3f, 1.2f), new Vector3(0.5f, topY - ArenaBase - 0.6f, 0.06f), A.foam, default, false, seed + 2);
            for (int i = 0; i < 6; i++)
                v.Box(new Vector3((Hash(i, 1, seed) - 0.5f) * 2.4f, ArenaBase + 0.1f, 1.4f + Hash(i, 2, seed) * 1.2f), new Vector3(0.4f + Hash(i, 3, seed) * 0.5f, 0.2f, 0.4f + Hash(i, 4, seed) * 0.4f), A.foam, new Vector3(0f, Hash(i, 5, seed) * 90f, 0f));
            v.Spawn($"Arena_{biome}_{id}", "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SaveBlock(go, biome, id);
        }

        // ---------------------------------------------------------------- пещера
        /// <summary>Друза кристаллов с подсветкой.</summary>
        public static GameObject CrystalCluster(string id, int seed, Material crystal, Color light)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.9f, 0.24f, 0.8f), A.caveRock, new Vector3(0f, Hash(0, 1, seed) * 45f, 0f));
            for (int i = 0; i < 5; i++)
            {
                float hgt = 0.5f + Hash(i, 2, seed) * 0.9f;
                Vector3 tilt = new Vector3((Hash(i, 3, seed) - 0.5f) * 50f, Hash(i, 4, seed) * 90f, (Hash(i, 5, seed) - 0.5f) * 50f);
                Vector3 p = new Vector3((Hash(i, 6, seed) - 0.5f) * 0.6f, hgt * 0.45f, (Hash(i, 7, seed) - 0.5f) * 0.5f);
                v.Box(p, new Vector3(0.22f, hgt, 0.22f), crystal, tilt)
                 .Box(p + Quaternion.Euler(tilt) * Vector3.up * (hgt * 0.5f + 0.06f), new Vector3(0.12f, 0.14f, 0.12f), crystal, tilt + new Vector3(0f, 45f, 0f));
            }
            v.Spawn("Arena_Cave_" + id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            AddLight(go.transform, "Light", new Vector3(0f, 1.2f, 0f), light, 3f, 7f);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, 0f);
            col.size = new Vector3(0.9f, 1f, 0.9f);
            NotWalkable(go);
            return SaveBlock(go, "Cave", id);
        }

        /// <summary>Светящиеся грибы (без коллайдера).</summary>
        public static GameObject GlowShrooms(string id, int seed, Material cap, Color light)
        {
            var go = new GameObject(id);
            var v = new VB();
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = new Vector3((Hash(i, 1, seed) - 0.5f) * 1.2f, 0f, (Hash(i, 2, seed) - 0.5f) * 1.2f);
                float hgt = 0.15f + Hash(i, 3, seed) * 0.35f;
                float w = 0.18f + Hash(i, 4, seed) * 0.22f;
                v.Box(p + Vector3.up * hgt * 0.5f, new Vector3(0.06f, hgt, 0.06f), P.bone)
                 .Box(p + Vector3.up * (hgt + 0.04f), new Vector3(w, 0.08f, w), cap, new Vector3(0f, 45f * i, 0f));
            }
            v.Spawn("Arena_Cave_" + id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            AddLight(go.transform, "Light", new Vector3(0f, 0.6f, 0f), light, 1.2f, 4f);
            return SaveBlock(go, "Cave", id);
        }

        public static GameObject Stalagmite(string id, int seed)
        {
            var go = new GameObject(id);
            var v = new VB();
            float y = 0f;
            for (int i = 0; i < 4; i++)
            {
                float w = 0.9f - i * 0.2f, hgt = 0.5f + Hash(i, 1, seed) * 0.4f;
                v.Box(new Vector3((Hash(i, 2, seed) - 0.5f) * 0.15f, y + hgt * 0.5f, (Hash(i, 3, seed) - 0.5f) * 0.15f), new Vector3(w, hgt, w), A.caveRock, new Vector3(0f, Hash(i, 4, seed) * 40f, 0f));
                y += hgt;
            }
            v.Spawn("Arena_Cave_" + id, "Mesh", go.transform);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, y * 0.5f, 0f);
            col.size = new Vector3(0.9f, y, 0.9f);
            NotWalkable(go);
            return SaveBlock(go, "Cave", id);
        }

        /// <summary>Крепь шахты поперёк прохода (стойки по X, балка — «Upper»).</summary>
        public static GameObject MineSupport(string id, Material lampGlow)
        {
            var go = new GameObject(id);
            var lo = new VB();
            foreach (float s in new[] { -0.85f, 0.85f }) lo.Box(new Vector3(s, 1.25f, 0f), new Vector3(0.26f, 2.5f, 0.26f), P.planks);
            var up = new VB();
            up.Box(new Vector3(0f, 2.62f, 0f), new Vector3(2.1f, 0.26f, 0.3f), P.planks)
              .Box(new Vector3(0.55f, 2.62f, 0f), new Vector3(0.3f, 0.32f, 0.34f), P.iron)
              .Box(new Vector3(-0.3f, 2.3f, -0.16f), new Vector3(0.18f, 0.24f, 0.18f), P.iron)
              .Box(new Vector3(-0.3f, 2.3f, -0.16f), new Vector3(0.12f, 0.16f, 0.2f), lampGlow);
            lo.Spawn("Arena_Cave_" + id + "_Lower", "Lower", go.transform);
            up.Spawn("Arena_Cave_" + id + "_Upper", "Upper", go.transform);
            AddLight(go.transform, "Light", new Vector3(-0.3f, 2.2f, -0.4f), new Color(1f, 0.7f, 0.35f), 2.5f, 6f).gameObject.AddComponent<TorchFlicker>();
            foreach (float s in new[] { -0.85f, 0.85f })
            {
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(s, 1.25f, 0f);
                col.size = new Vector3(0.3f, 2.5f, 0.3f);
            }
            NotWalkable(go);
            return SaveBlock(go, "Cave", id);
        }

        public static GameObject Rails(string id)
        {
            var go = new GameObject(id);
            var v = new VB();
            for (int i = 0; i < 4; i++) v.Box(new Vector3(0f, 0.03f, -0.75f + i * 0.5f), new Vector3(1.3f, 0.06f, 0.22f), P.planks);
            foreach (float s in new[] { -0.45f, 0.45f }) v.Box(new Vector3(s, 0.09f, 0f), new Vector3(0.08f, 0.08f, 2f), P.iron);
            v.Spawn("Arena_Cave_" + id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SaveBlock(go, "Cave", id);
        }

        // ---------------------------------------------------------------- горы
        /// <summary>Зубчатая стенка-укрытие 2 м вдоль X: низ — укрытие от стрел, зубцы — «Upper».</summary>
        public static GameObject Rampart(string id, int seed)
        {
            var go = new GameObject(id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 0.6f), P.stoneBrick, default, false, seed)
              .Box(new Vector3(0f, 1.04f, 0f), new Vector3(2.04f, 0.1f, 0.66f), A.snow);
            var up = new VB();
            foreach (float x in new[] { -0.65f, 0.65f })
                up.Box(new Vector3(x, 1.35f, 0f), new Vector3(0.55f, 0.6f, 0.6f), P.stoneBrick, default, false, seed + 3)
                  .Box(new Vector3(x, 1.69f, 0f), new Vector3(0.6f, 0.08f, 0.64f), A.snow);
            lo.Spawn("Arena_Mountain_" + id + "_Lower", "Lower", go.transform);
            up.Spawn("Arena_Mountain_" + id + "_Upper", "Upper", go.transform);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.8f, 0f);
            col.size = new Vector3(2f, 1.6f, 0.7f);
            NotWalkable(go);
            return SaveBlock(go, "Mountain", id);
        }

        /// <summary>Столбик с фонарём (как на мостах в референсах).</summary>
        public static GameObject TorchPost(string biome, string id, Material flame, Color light)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.75f, 0f), new Vector3(0.22f, 1.5f, 0.22f), P.planks)
                .Box(new Vector3(0f, 1.55f, 0f), new Vector3(0.36f, 0.1f, 0.36f), P.iron)
                .Box(new Vector3(0f, 1.75f, 0f), new Vector3(0.24f, 0.3f, 0.24f), flame)
                .Box(new Vector3(0f, 1.95f, 0f), new Vector3(0.36f, 0.08f, 0.36f), P.iron)
                .Spawn($"Arena_{biome}_{id}", "Mesh", go.transform);
            AddLight(go.transform, "Light", new Vector3(0f, 1.8f, 0f), light, 3f, 7f).gameObject.AddComponent<TorchFlicker>();
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1f, 0f);
            col.size = new Vector3(0.3f, 2f, 0.3f);
            NotWalkable(go);
            return SaveBlock(go, biome, id);
        }

        // ---------------------------------------------------------------- стол отца и комната
        /// <summary>Фон диорамы: стол (верх на локальном y = 0), коробка игры, книги, свеча, гигантские кубики и карты, комната в полумраке.</summary>
        public static GameObject ArenaBackdrop(string id, GameObject dice, GameObject card)
        {
            var go = new GameObject(id);
            var v = new VB();
            const float hx = 42f, hz = 32f;
            v.Box(new Vector3(0f, -0.4f, 0f), new Vector3(hx * 2f, 0.8f, hz * 2f), W.tableWood)
             .Box(new Vector3(0f, -0.95f, 0f), new Vector3(hx * 2f - 1f, 0.3f, hz * 2f - 1f), W.tableWood);
            foreach (float x in new[] { -hx + 2f, hx - 2f })
                foreach (float z in new[] { -hz + 2f, hz - 2f })
                    v.Box(new Vector3(x, -8f, z), new Vector3(2.4f, 14f, 2.4f), W.tableWood);
            // Сукно под диорамой.
            v.Box(new Vector3(0f, 0.02f, 0f), new Vector3(56f, 0.04f, 40f), A.felt)
             .Box(new Vector3(0f, 0.05f, 0f), new Vector3(54f, 0.02f, 38f), P.gold)
             .Box(new Vector3(0f, 0.06f, 0f), new Vector3(53f, 0.02f, 37f), A.felt);
            // Коробка от игры отца (за дальним краем).
            v.Box(new Vector3(30f, 1.2f, 22f), new Vector3(16f, 2.4f, 11f), A.boxLid, new Vector3(0f, -18f, 0f), true)
             .Box(new Vector3(-31f, 3f, 21f), new Vector3(13f, 1.2f, 9f), A.leather, new Vector3(0f, 12f, 0f))
             .Box(new Vector3(-31f, 1.8f, 21f), new Vector3(12.6f, 1.2f, 8.6f), W.ivory, new Vector3(0f, 8f, 0f))
             .Box(new Vector3(-31f, 0.6f, 21f), new Vector3(13.4f, 1.2f, 9.4f), P.clothRed, new Vector3(0f, 3f, 0f));
            // Подсвечник (сама свеча — отдельными объектами ниже: она тает).
            v.Box(new Vector3(36f, 0.15f, -24f), new Vector3(3f, 0.3f, 3f), P.gold);
            // Комната: пол, две дальние стены с окном.
            v.Box(new Vector3(0f, -15.2f, 0f), new Vector3(220f, 0.4f, 220f), A.floorBoards)
             .Box(new Vector3(80f, 10f, 0f), new Vector3(1f, 50f, 220f), A.wallpaper)
             .Box(new Vector3(0f, 10f, 80f), new Vector3(220f, 50f, 1f), A.wallpaper)
             .Box(new Vector3(79.4f, 14f, 10f), new Vector3(0.4f, 16f, 22f), W.glass)
             .Box(new Vector3(79.2f, 14f, 10f), new Vector3(0.4f, 16.6f, 1f), W.tableWood)
             .Box(new Vector3(79.2f, 14f, 10f), new Vector3(0.4f, 1f, 22.6f), W.tableWood);
            v.Spawn("Arena_Common_" + id, "Mesh", go.transform);
            // Свеча: воск с опорой у основания (тает по scale.y), пламя и свет TableLife держит на верхушке.
            var candle = new GameObject("Candle").transform;
            candle.SetParent(go.transform, false);
            candle.localPosition = new Vector3(36f, 0.3f, -24f);
            var wax = new VB();
            wax.Box(new Vector3(0f, 2.35f, 0f), new Vector3(1.6f, 4.7f, 1.6f), P.clothWhite)
               .Box(new Vector3(0.75f, 3.6f, 0.3f), new Vector3(0.3f, 1.4f, 0.3f), P.clothWhite)
               .Box(new Vector3(-0.4f, 4.1f, -0.75f), new Vector3(0.3f, 0.8f, 0.3f), P.clothWhite);
            var waxR = wax.Spawn("Arena_Common_CandleWax", "Wax", candle);
            var fl = new VB();
            fl.Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.9f, 0.5f), P.flameGold)
              .Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.12f, 0.3f, 0.12f), P.bark);
            var flameR = fl.Spawn("Arena_Common_CandleFlame", "Flame", candle, new Vector3(0f, 4.7f, 0f), ShadowCastingMode.Off);
            var candleLight = AddLight(candle, "Light", new Vector3(0f, 7.2f, 0f), new Color(1f, 0.72f, 0.4f), 8f, 30f);
            candleLight.gameObject.AddComponent<TorchFlicker>();
            var life = go.AddComponent<TableLife>();
            life.wax = waxR != null ? waxR.transform : null;
            life.flame = flameR != null ? flameR.transform : null;
            life.candleLight = candleLight;
            life.waxHeight = 4.7f;
            life.trophyOrigin = new Vector3(-36f, 0.05f, -23f);
            // Гигантские кубики и карты рядом с доской.
            void Place(GameObject prefab, Vector3 pos, Vector3 euler, float scale)
            {
                if (prefab == null) return;
                var o = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, go.transform);
                o.transform.localPosition = pos;
                o.transform.localEulerAngles = euler;
                o.transform.localScale = Vector3.one * scale;
            }
            Place(dice, new Vector3(33f, 2.2f, -6f), new Vector3(15f, 30f, 10f), 5f);
            Place(dice, new Vector3(-33f, 2.2f, -18f), new Vector3(40f, 75f, 0f), 5f);
            Place(card, new Vector3(-34f, 0.15f, 2f), new Vector3(-90f, 20f, 0f), 6f);
            Place(card, new Vector3(-32f, 0.25f, 6f), new Vector3(-90f, -15f, 0f), 6f);
            Place(card, new Vector3(34f, 0.15f, 10f), new Vector3(-90f, 60f, 0f), 6f);
            return SavePrefab(go, $"{PrefabDir}/Arena/{id}.prefab");
        }
    }
}
