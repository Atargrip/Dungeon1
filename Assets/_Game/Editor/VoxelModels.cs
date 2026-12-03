using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.EditorTools.VoxelKit;
using Object = UnityEngine.Object;

namespace DungeonJam.EditorTools
{
    // Блочные модели игры: палитра пиксельных материалов, герои, враги, оружие, тайлы, декор и объекты уровня.
    // Оригинальный дизайн по референсам пользователя; всё строится кодом из коробок (VoxelKit).
    public static partial class VoxelModels
    {
        public const string PrefabDir = "Assets/_Game/Prefabs";

        // =====================================================================
        // Палитра
        // =====================================================================
        public class Pal
        {
            public Material stoneBrick, stoneBrickMoss, darkBrick, darkBrickMoss, redBrick, ruinStone, ruinStoneMoss, blocks;
            public Material floorPit, floorPitMoss, floorPitCrack, floorPitWet, floorThrone, floorThroneMoss, floorThroneCrack;
            public Material cobble, cobbleMoss, grass, water, moss, wallTop;
            public Material planks, bark, leaves, leavesLight;
            public Material iron, rust, steel, gold, bone, horn;
            public Material clothRed, clothPurple, clothGreen, clothGreenDark, clothDark, clothWhite, clothBoss, clothMerchant;
            public Material leather, leatherDark, skin, shadow;
            public Material runeTrim, runeTrimTeal, runeFloor, lionShield, bookCover;
            public Material glowTeal, glowOrange, glowGold, glowRed, glowPurple, glowWhite, glowCyan, glowGreen, crystal;
            public Material flameTeal, flameOrange, flameGold;
            public Material ghost;
        }

        public static Pal P;

        public static Pal CreatePalette()
        {
            EnsureDirs();
            var p = new Pal();

            Color mossA = Hex("3f6b2a"), mossB = Hex("5b8c34");
            // --- стены
            p.stoneBrick = Mat("V_StoneBrick", Bricks("StoneBrick", Hex("646b64"), Hex("2a2f2b"), 3), 0.12f);
            p.stoneBrickMoss = Mat("V_StoneBrickMoss", Bricks("StoneBrickMoss", Hex("5f675f"), Hex("272c28"), 5, 0.45f, mossA, mossB), 0.12f);
            p.darkBrick = Mat("V_DarkBrick", Bricks("DarkBrick", Hex("4b515d"), Hex("1b1e25"), 7), 0.15f);
            p.darkBrickMoss = Mat("V_DarkBrickMoss", Bricks("DarkBrickMoss", Hex("4a5058"), Hex("1b1e24"), 9, 0.3f, Hex("2f5a3a"), Hex("3f7348")), 0.15f);
            p.redBrick = Mat("V_RedBrick", Bricks("RedBrick", Hex("7d3d2f"), Hex("2b1a16"), 11, 0f, default, default, 4, 8), 0.12f);
            p.ruinStone = Mat("V_RuinStone", Bricks("RuinStone", Hex("67735d"), Hex("2b3327"), 13, 0.2f, mossA, mossB), 0.1f);
            p.ruinStoneMoss = Mat("V_RuinStoneMoss", Bricks("RuinStoneMoss", Hex("627058"), Hex("29311f"), 15, 0.65f, mossA, mossB, 8, 16, 0.5f), 0.1f);
            p.blocks = Mat("V_Blocks", Bricks("Blocks", Hex("5a606b"), Hex("20232a"), 17, 0f, default, default, 16, 16), 0.2f);

            // --- полы
            Color pitStone = Hex("5c625e"), pitGrout = Hex("1d2120");
            p.floorPit = Mat("V_FloorPit", Flags("FloorPit", pitStone, pitGrout, 21), 0.35f);
            p.floorPitMoss = Mat("V_FloorPitMoss", Flags("FloorPitMoss", pitStone, pitGrout, 23, 0.55f, mossA), 0.3f);
            p.floorPitCrack = Mat("V_FloorPitCrack", Flags("FloorPitCrack", pitStone, pitGrout, 25, 0.1f, mossA, 2), 0.35f);
            p.floorPitWet = Mat("V_FloorPitWet", Flags("FloorPitWet", Hex("48545a"), pitGrout, 27, 0.15f, mossA, 0, 1f), 0.72f);
            Color thrStone = Hex("4c515b"), thrGrout = Hex("181a1f");
            p.floorThrone = Mat("V_FloorThrone", Flags("FloorThrone", thrStone, thrGrout, 31, 0f, default, 0, 0.4f), 0.55f);
            p.floorThroneMoss = Mat("V_FloorThroneMoss", Flags("FloorThroneMoss", thrStone, thrGrout, 33, 0.45f, Hex("2f5a3a"), 0, 0.4f), 0.5f);
            p.floorThroneCrack = Mat("V_FloorThroneCrack", Flags("FloorThroneCrack", thrStone, thrGrout, 35, 0.1f, Hex("2f5a3a"), 3, 0.4f), 0.55f);
            p.cobble = Mat("V_Cobble", Bricks("Cobble", Hex("6c7062"), Hex("2c3027"), 41, 0.12f, mossA, mossB, 6, 8), 0.2f);
            p.cobbleMoss = Mat("V_CobbleMoss", Bricks("CobbleMoss", Hex("666b5c"), Hex("283024"), 43, 0.55f, mossA, mossB, 6, 8), 0.15f);
            p.grass = Mat("V_Grass", Noise3("Grass", 16, 45, Hex("3d6b28"), Hex("5a8f36"), Hex("7fb04a")), 0.1f);
            p.moss = Mat("V_Moss", Noise3("Moss", 16, 47, Hex("2f5524"), Hex("3f6b2a"), Hex("5b8c34")), 0.15f);
            p.water = Mat("V_Water", Tex("Water", 16, (x, y) =>
            {
                bool ripple = (x + y * 3) % 9 == 0 && Hash(x, y, 51) < 0.7f;
                return Jitter(ripple ? Hex("2c5f69") : Hex("17363d"), Hash(x, y, 52), 0.06f);
            }), 0.62f, 0f, Hex("020a0c"));
            p.wallTop = Mat("V_WallTop", Noise3("WallTop", 16, 49, Hex("16181b"), Hex("1f2226"), Hex("2a2e33"), 2), 0.05f);

            // --- дерево, листва
            p.planks = Mat("V_Planks", Tex("Planks", 16, (x, y) =>
            {
                int plank = x / 4;
                if (x % 4 == 0) return Jitter(Hex("3e2a1a"), Hash(x, y, 61), 0.1f);
                if ((y == 2 || y == 13) && x % 4 == 2) return Hex("8a8f96");
                float tone = 0.85f + 0.3f * Hash(plank, 0, 62);
                bool grain = Hash(plank, y / 3, 63) < 0.25f && x % 4 == 1 + (y / 3) % 3;
                return Jitter(Hex("7a5532") * (grain ? 0.75f : tone), Hash(x, y, 64), 0.07f);
            }), 0.1f);
            p.bark = Mat("V_Bark", Tex("Bark", 16, (x, y) =>
            {
                bool line = x % 3 == 0 && Hash(x, y / 2, 71) < 0.6f;
                return Jitter(line ? Hex("2f2116") : Hex("4f3826") * (0.85f + 0.3f * Hash(x / 2, y / 5, 72)), Hash(x, y, 73), 0.08f);
            }), 0.08f);
            p.leaves = Mat("V_Leaves", Noise3("Leaves", 16, 81, Hex("1d3a17"), Hex("2f5d26"), Hex("4c8a35"), 2), 0.12f);
            p.leavesLight = Mat("V_LeavesLight", Noise3("LeavesLight", 16, 83, Hex("2f5d26"), Hex("4c8a35"), Hex("79b04c"), 2), 0.12f);

            // --- металлы, кость
            p.iron = Mat("V_Iron", Tex("Iron", 16, (x, y) =>
            {
                bool rivet = (x == 2 || x == 13) && (y == 2 || y == 13);
                bool edge = x == 0 || y == 0 || x == 15 || y == 15;
                return Jitter(rivet ? Hex("9aa0a8") : edge ? Hex("33363b") : Hex("4b4f55"), Hash(x, y, 91), 0.1f);
            }), 0.45f, 0.55f);
            p.rust = Mat("V_Rust", Tex("Rust", 16, (x, y) =>
                Jitter(Hash(x, y, 93) < 0.18f ? Hex("a5642f") : Hex("6e4a35"), Hash(x, y, 94), 0.12f)), 0.2f, 0.3f);
            p.steel = Mat("V_Steel", Tex("Steel", 16, (x, y) =>
            {
                int lx = x % 8, ly = y % 8;
                Color c = ly == 7 ? Hex("c7d0da") : lx == 0 ? Hex("b4bfcc") : ly == 0 ? Hex("5c6673") : lx == 7 ? Hex("6f7987") : Hex("8d98a6");
                return Jitter(c, Hash(x, y, 95), 0.05f);
            }), 0.6f, 0.65f);
            p.gold = Mat("V_Gold", Tex("Gold", 16, (x, y) =>
            {
                Color c = y % 8 == 0 ? Hex("8a6a12") : Hash(x, y, 97) > 0.86f ? Hex("f2d36b") : Hex("c9a227");
                return Jitter(c, Hash(x, y, 98), 0.06f);
            }), 0.65f, 0.85f, Hex("2a1e04"));
            p.bone = Mat("V_Bone", Tex("Bone", 16, (x, y) =>
                Jitter(Hash(x, y, 101) < 0.08f ? Hex("a9a28c") : Hex("d8d2bd"), Hash(x, y, 102), 0.06f)), 0.15f);
            p.horn = Mat("V_Horn", Tex("Horn", 16, (x, y) =>
                Jitter(y % 4 == 0 ? Hex("b9a985") : Hex("e3d8b8"), Hash(x, y, 103), 0.05f)), 0.3f);

            // --- ткани и кожа
            p.clothRed = Mat("V_ClothRed", Cloth("ClothRed", Hex("9b1f1f"), Hex("6e1414"), 111), 0.08f);
            p.clothPurple = Mat("V_ClothPurple", Cloth("ClothPurple", Hex("5b2a86"), Hex("3d1a5c"), 113), 0.08f);
            p.clothGreen = Mat("V_ClothGreen", Cloth("ClothGreen", Hex("2f6b2f"), Hex("224f22"), 115), 0.08f);
            p.clothGreenDark = Mat("V_ClothGreenDark", Cloth("ClothGreenDark", Hex("244f24"), Hex("183818"), 117), 0.08f);
            p.clothDark = Mat("V_ClothDark", Cloth("ClothDark", Hex("2b2a30"), Hex("1a191e"), 119), 0.08f);
            p.clothWhite = Mat("V_ClothWhite", Cloth("ClothWhite", Hex("ddd6c4"), Hex("b5ad98"), 121), 0.08f);
            p.clothBoss = Mat("V_ClothBoss", Cloth("ClothBoss", Hex("2c2338"), Hex("1b1524"), 123), 0.08f);
            p.clothMerchant = Mat("V_ClothMerchant", Cloth("ClothMerchant", Hex("7a4a22"), Hex("553214"), 125), 0.08f);
            p.leather = Mat("V_Leather", Tex("Leather", 16, (x, y) =>
                Jitter(y % 8 == 1 && x % 3 == 0 ? Hex("9b6a42") : Hex("6b4426"), Hash(x, y, 131), 0.1f)), 0.15f);
            p.leatherDark = Mat("V_LeatherDark", Tex("LeatherDark", 16, (x, y) =>
                Jitter(y % 8 == 1 && x % 3 == 0 ? Hex("6b4426") : Hex("452b17"), Hash(x, y, 133), 0.1f)), 0.15f);
            p.skin = Mat("V_Skin", Tex("Skin", 16, (x, y) => Jitter(Hex("c99a72"), Hash(x, y, 135), 0.04f)), 0.1f);
            p.shadow = Mat("V_Shadow", Tex("Shadow", 16, (x, y) => Jitter(Hex("141018"), Hash(x, y, 137), 0.15f)), 0.05f);

            // --- руны и эмблемы
            var rune = RuneBand("RuneTrim", Hex("3d1a5c"), Hex("c9a6ff"));
            p.runeTrim = Mat("V_RuneTrim", rune.albedo, 0.1f, 0f, new Color(1.2f, 0.7f, 2.6f), rune.emission);
            var runeT = RuneBand("RuneTrimTeal", Hex("1b2a30"), Hex("8ff3ff"));
            p.runeTrimTeal = Mat("V_RuneTrimTeal", runeT.albedo, 0.1f, 0f, new Color(0.4f, 2.2f, 2.6f), runeT.emission);
            var runeF = RuneCircle("RuneFloor");
            p.runeFloor = Mat("V_RuneFloor", runeF.albedo, 0.3f, 0f, new Color(1.6f, 0.6f, 3.2f), runeF.emission, null, 1f);
            p.lionShield = Mat("V_LionShield", LionSprite(), 0.45f, 0.35f, null, null, null, 1f);
            p.bookCover = Mat("V_BookCover", BookSprite(), 0.15f, 0f, null, null, null, 1f);

            // --- свечение
            p.glowTeal = Glow("V_GlowTeal", Hex("6ff0ff"), new Color(0.5f, 3.2f, 3.6f));
            p.glowOrange = Glow("V_GlowOrange", Hex("ffb347"), new Color(4f, 1.7f, 0.35f));
            p.glowGold = Glow("V_GlowGold", Hex("ffd56b"), new Color(4f, 2.8f, 0.8f));
            p.glowRed = Glow("V_GlowRed", Hex("ff4a2a"), new Color(4f, 0.4f, 0.15f));
            p.glowPurple = Glow("V_GlowPurple", Hex("c48bff"), new Color(2.2f, 0.9f, 4f));
            p.glowWhite = Glow("V_GlowWhite", Hex("fff6d8"), new Color(3.5f, 3.2f, 2.4f));
            p.glowCyan = Glow("V_GlowCyan", Hex("bdf6ff"), new Color(1.6f, 3.4f, 4f));
            p.glowGreen = Glow("V_GlowGreen", Hex("b5ff7a"), new Color(1.2f, 3.2f, 0.6f));
            p.crystal = Mat("V_Crystal", null, 0.9f, 0f, new Color(0.7f, 2.2f, 3.6f), null, Hex("7fd8ff"));
            p.flameTeal = Glow("V_FlameTeal", Hex("8ff3ff"), new Color(0.8f, 4.5f, 5f));
            p.flameOrange = Glow("V_FlameOrange", Hex("ffb347"), new Color(6f, 2.4f, 0.5f));
            p.flameGold = Glow("V_FlameGold", Hex("ffe08a"), new Color(5.5f, 3.6f, 1f));
            // Призраки-компаньоны: прозрачный светящийся Lit (цвет и прозрачность задаёт SoulCompanion).
            p.ghost = Mat("V_Ghost", null, 0.6f, 0f, new Color(0.8f, 0.8f, 0.8f), null, new Color(1f, 1f, 1f, 0.45f));
            WallCutaway.MakeTransparent(p.ghost);
            EditorUtility.SetDirty(p.ghost);

            P = p;
            AssetDatabase.SaveAssets();
            return p;
        }

        // ---------------------------------------------------------------- генераторы текстур
        private static Texture2D Bricks(string name, Color b, Color mortar, int seed, float moss = 0f, Color mossA = default,
            Color mossB = default, int bh = 8, int bw = 16, float mossTop = 0f, int size = 32)
        {
            return Tex(name, size, (x, y) =>
            {
                float fy = (float)y / size;
                float mossP = moss * Mathf.Max(0f, 1.25f - fy * 1.4f) + mossTop * fy * fy;
                if (mossP > 0f && Hash(x >> 1, y >> 1, seed + 7) < mossP)
                    return Jitter(Hash(x, y, seed + 9) < 0.5f ? mossA : mossB, Hash(x, y, seed + 3), 0.1f);
                int row = y / bh, off = (row & 1) * (bw / 2);
                int lx = (x + off) % bw, ly = y % bh, col = (x + off) / bw;
                if (ly == 0 || lx == 0) return Jitter(mortar, Hash(x, y, seed), 0.15f);
                float tone = 0.8f + 0.34f * Hash(col, row, seed);
                if (ly == bh - 1) tone *= 1.12f; else if (ly == 1) tone *= 0.88f;
                if (lx == 1) tone *= 1.06f; else if (lx == bw - 1) tone *= 0.93f;
                return Jitter(b * tone, Hash(x, y, seed + 1), 0.08f);
            });
        }

        private static Texture2D Flags(string name, Color b, Color grout, int seed, float moss = 0f, Color mossC = default,
            int cracks = 0, float wet = 0f, int cell = 16, int size = 32)
        {
            var crack = new bool[size, size];
            var r = new System.Random(seed);
            for (int c = 0; c < cracks; c++)
            {
                int cx = r.Next(size), cy = r.Next(size), len = size / 2 + r.Next(size / 2);
                for (int i = 0; i < len; i++)
                {
                    crack[cx, cy] = true;
                    cx = (cx + r.Next(-1, 2) + size) % size;
                    cy = (cy + 1) % size;
                }
            }
            return Tex(name, size, (x, y) =>
            {
                int lx = x % cell, ly = y % cell;
                int edge = Mathf.Min(Mathf.Min(lx, ly), Mathf.Min(cell - 1 - lx, cell - 1 - ly));
                if (moss > 0f && edge <= 2 && Hash(x >> 1, y >> 1, seed + 5) < moss)
                    return Jitter(Hash(x, y, seed + 8) < 0.5f ? mossC : mossC * 1.3f, Hash(x, y, seed + 6), 0.12f);
                if (lx == 0 || ly == 0) return Jitter(grout, Hash(x, y, seed), 0.15f);
                float tone = 0.84f + 0.28f * Hash(x / cell, y / cell, seed);
                if (lx == 1 || ly == cell - 1) tone *= 1.1f; else if (lx == cell - 1 || ly == 1) tone *= 0.87f;
                Color c = Jitter(b * tone, Hash(x, y, seed + 2), 0.07f);
                if (crack[x, y]) c = grout * 1.15f;
                if (wet > 0f)
                {
                    c = Color.Lerp(c, new Color(0.17f, 0.25f, 0.3f), wet * 0.3f);
                    if (Hash(x, y, seed + 11) > 0.985f) c *= 1.7f;
                }
                return c;
            });
        }

        private static Texture2D Noise3(string name, int size, int seed, Color dark, Color mid, Color light, int cluster = 1)
        {
            return Tex(name, size, (x, y) =>
            {
                float h = Hash(x / cluster, y / cluster, seed);
                Color c = h < 0.2f ? dark : h > 0.8f ? light : mid;
                return Jitter(c, Hash(x, y, seed + 1), 0.07f);
            });
        }

        private static Texture2D Cloth(string name, Color b, Color dark, int seed)
        {
            return Tex(name, 16, (x, y) =>
            {
                if (y % 8 == 0 && x % 2 == 0) return Jitter(dark, Hash(x, y, seed), 0.08f);
                float tone = y % 2 == 0 ? 0.95f : 1.03f;
                return Jitter(Hash(x, y, seed + 1) < 0.05f ? dark : b * tone, Hash(x, y, seed + 2), 0.06f);
            });
        }

        private struct EmissiveTex { public Texture2D albedo, emission; }

        private static readonly string[] Glyphs =
        {
            ".X.XX..X.X..XX..",
            ".XX.X.XXX..X..X.",
            ".X..X..X.X.XXX..",
            "XXX.X.XX..X..X.X",
            ".X.XX..X.XX.XX..",
        };

        private static EmissiveTex RuneBand(string name, Color baseC, Color glyph)
        {
            bool G(int x, int y) => y >= 5 && y < 10 && Glyphs[9 - y][x % 16] == 'X';
            return new EmissiveTex
            {
                albedo = Tex(name, 16, (x, y) => G(x, y) ? glyph : Jitter(y == 4 || y == 11 ? baseC * 1.6f : baseC, Hash(x, y, 141), 0.08f)),
                emission = Tex(name + "_E", 16, (x, y) => G(x, y) ? Color.white : y == 4 || y == 11 ? new Color(0.25f, 0.25f, 0.25f) : Color.black)
            };
        }

        // Рунный круг 32×32 (на площадку портала растягивается целиком).
        private static EmissiveTex RuneCircle(string name)
        {
            bool G(int x, int y)
            {
                float dx = x - 15.5f, dy = y - 15.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (Mathf.Abs(d - 14f) < 0.7f || Mathf.Abs(d - 8.5f) < 0.6f) return true;
                if (d > 9.5f && d < 13f) return Hash(x / 2, y / 2, 151) < 0.32f && Hash(x, y, 152) < 0.8f;
                if (d < 4.5f) return Mathf.Abs(dx) < 0.8f || Mathf.Abs(dy) < 0.8f || Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(dy)) < 0.6f;
                return false;
            }
            return new EmissiveTex
            {
                albedo = Tex(name, 32, (x, y) => G(x, y) ? Hex("d3a8ff") : Jitter((x % 16 == 0 || y % 16 == 0) ? Hex("17141c") : Hex("2b2633"), Hash(x, y, 153), 0.1f)),
                emission = Tex(name + "_E", 32, (x, y) => G(x, y) ? Color.white : Color.black)
            };
        }

        private static Texture2D LionSprite()
        {
            string[] rows =
            {
                "SSSSSSSSSSSSSSSS",
                "SNNNNNNNNNNNNNNS",
                "SNNNGGGGNNNNNNNS",
                "SNNGGGGGGNNNNNNS",
                "SNGGGDGGGGNNNNNS",
                "SNGGGGGGGGGNNNNS",
                "SNNGGRRGGGGGNNNS",
                "SNNNGGNGGGGGGNNS",
                "SNNNNNNNGGGGGGNS",
                "SNNNNNNGGGGGGGNS",
                "SNNNNNNGGNGGNGGS",
                "SNNNNNNGGNGGNNGS",
                "SNNNNNNNNNNNNNGS",
                "SNNNNNNNNNNNNNNS",
                "SNNNNNNNNNNNNNNS",
                "SSSSSSSSSSSSSSSS",
            };
            var pal = new Dictionary<char, Color>
            {
                { 'S', Hex("a8b2bf") }, { 'N', Hex("1f2a44") }, { 'G', Hex("e0b53a") }, { 'D', Hex("3b2a08") }, { 'R', Hex("b0361f") }
            };
            return Sprite("LionShield", rows, pal, Hex("1f2a44"), 161);
        }

        private static Texture2D BookSprite()
        {
            string[] rows =
            {
                "GGGGGGGGGGGGGGGG",
                "GBBBBBBBBBBBBBBG",
                "GBBBBBBBBBBBBBBG",
                "GBBBBBCCCCBBBBBG",
                "GBBBBCBBBBCBBBBG",
                "GBBBCBBCCBBCBBBG",
                "GBBBCBCBBCBCBBBG",
                "GBBBCBCBBCBCBBBG",
                "GBBBCBBCCBBCBBBG",
                "GBBBBCBBBBCBBBBG",
                "GBBBBBCCCCBBBBBG",
                "GBBBBBBBBBBBBBBG",
                "GBBBBBBBBBBBBBBG",
                "GBBBBBBBBBBBBBBG",
                "GBBBBBBBBBBBBBBG",
                "GGGGGGGGGGGGGGGG",
            };
            var pal = new Dictionary<char, Color> { { 'G', Hex("c9a227") }, { 'B', Hex("5a3420") }, { 'C', Hex("7fd8ff") } };
            return Sprite("BookCover", rows, pal, Hex("5a3420"), 163);
        }

        // =====================================================================
        // Скелет персонажа (кости для BlockyAnimator)
        // =====================================================================
        public class Rig
        {
            public GameObject root;
            public Transform model, hips, torso, head, armL, armR, handL, handR, legL, legR, cape;
        }

        private static Transform Bone(string n, Transform parent, Vector3 pos, Vector3 euler = default)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            return t;
        }

        public static Rig NewRig(string name, float scale = 1f, float hipY = 0.8f, float torsoH = 0.7f, float shoulderX = 0.39f,
            float armLen = 0.6f, float legX = 0.13f, Vector3? headPos = null)
        {
            var r = new Rig { root = new GameObject(name) };
            r.model = Bone("Model", r.root.transform, Vector3.zero);
            r.model.localScale = Vector3.one * scale;
            r.hips = Bone("Hips", r.model, new Vector3(0f, hipY, 0f));
            r.torso = Bone("Torso", r.hips, Vector3.zero);
            r.head = Bone("Head", r.torso, headPos ?? new Vector3(0f, torsoH, 0f));
            r.armL = Bone("ArmL", r.torso, new Vector3(-shoulderX, torsoH - 0.08f, 0f));
            r.armR = Bone("ArmR", r.torso, new Vector3(shoulderX, torsoH - 0.08f, 0f));
            r.handL = Bone("HandL", r.armL, new Vector3(0f, -armLen, 0.03f), new Vector3(-25f, 0f, 0f));
            r.handR = Bone("HandR", r.armR, new Vector3(0f, -armLen, 0.03f), new Vector3(-25f, 0f, 0f));
            r.legL = Bone("LegL", r.hips, new Vector3(-legX, 0f, 0f));
            r.legR = Bone("LegR", r.hips, new Vector3(legX, 0f, 0f));
            return r;
        }

        private static MeshRenderer Part(Transform bone, string asset, Action<VB> build)
        {
            var vb = new VB();
            build(vb);
            return vb.Spawn(asset, "Mesh", bone);
        }

        private static GameObject Finish(Rig r, BlockyAnimator.Style style)
        {
            var a = r.root.AddComponent<BlockyAnimator>();
            a.style = style;
            return r.root;
        }

        private static void Cape(Rig r, string id, Material m, float width = 0.54f, float length = 1.2f, float topY = 0.62f)
        {
            r.cape = Bone("Cape", r.torso, new Vector3(0f, topY, -0.18f));
            Part(r.cape, id + "_Cape", v =>
            {
                v.Box(new Vector3(0f, -length * 0.5f, -0.02f), new Vector3(width, length, 0.04f), m);
                // Рваный край.
                for (int i = 0; i < 4; i++)
                {
                    float x = -width * 0.5f + width * (i + 0.5f) / 4f;
                    float l = 0.08f + 0.1f * Hash(i, 3, id.Length);
                    v.Box(new Vector3(x, -length - l * 0.5f, -0.02f), new Vector3(width / 4f - 0.02f, l, 0.04f), m);
                }
            });
        }

        // =====================================================================
        // Герои
        // =====================================================================
        /// <summary>Рыцарь (Воин и Легенда): шлем с рогами и светящейся щелью, наплечники, табард, плащ, щит со львом.</summary>
        public static GameObject Knight(string id, Material armor, Material trim, Material cloth, Material capeMat, Material eyes, bool horns, bool shield)
        {
            var r = NewRig(id);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.15f, 0f), new Vector3(0.22f, 0.3f, 0.22f), P.clothDark)
                    .Box(new Vector3(0f, -0.48f, 0f), new Vector3(0.24f, 0.36f, 0.25f), armor)
                    .Box(new Vector3(0f, -0.33f, 0.09f), new Vector3(0.2f, 0.1f, 0.12f), armor)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.26f, 0.16f, 0.32f), P.iron));

            Part(r.torso, $"{id}_Torso", v => v
                .Box(new Vector3(0f, 0.47f, 0f), new Vector3(0.58f, 0.42f, 0.34f), armor)
                .Box(new Vector3(0f, 0.17f, 0f), new Vector3(0.52f, 0.26f, 0.3f), P.iron)
                .Box(new Vector3(0f, 0.04f, 0f), new Vector3(0.6f, 0.08f, 0.36f), P.leather)
                .Box(new Vector3(0f, 0.04f, 0.185f), new Vector3(0.1f, 0.08f, 0.02f), trim)
                .Box(new Vector3(0f, 0.08f, 0.185f), new Vector3(0.3f, 0.62f, 0.025f), cloth)
                .Box(new Vector3(0f, -0.22f, 0.19f), new Vector3(0.3f, 0.04f, 0.03f), trim)
                .Box(new Vector3(0f, 0.08f, -0.185f), new Vector3(0.3f, 0.62f, 0.025f), cloth)
                .Box(new Vector3(0f, 0.66f, 0.02f), new Vector3(0.42f, 0.08f, 0.32f), trim));

            Part(r.head, $"{id}_Head", v =>
            {
                v.Box(new Vector3(0f, 0.27f, 0f), new Vector3(0.5f, 0.5f, 0.5f), armor)
                 .Box(new Vector3(0f, 0.27f, 0.252f), new Vector3(0.42f, 0.08f, 0.01f), P.shadow)
                 .Box(new Vector3(-0.1f, 0.27f, 0.258f), new Vector3(0.08f, 0.04f, 0.01f), eyes)
                 .Box(new Vector3(0.1f, 0.27f, 0.258f), new Vector3(0.08f, 0.04f, 0.01f), eyes)
                 .Box(new Vector3(0f, 0.53f, 0f), new Vector3(0.08f, 0.06f, 0.52f), trim)
                 .Box(new Vector3(0f, 0.12f, 0.255f), new Vector3(0.06f, 0.2f, 0.02f), armor);
                if (!horns) return;
                foreach (float s in new[] { -1f, 1f })
                {
                    v.Box(new Vector3(s * 0.29f, 0.4f, 0f), new Vector3(0.12f, 0.1f, 0.12f), P.horn)
                     .Box(new Vector3(s * 0.35f, 0.52f, 0f), new Vector3(0.09f, 0.16f, 0.09f), P.horn, new Vector3(0f, 0f, -s * 20f))
                     .Box(new Vector3(s * 0.4f, 0.66f, 0f), new Vector3(0.06f, 0.13f, 0.06f), P.horn, new Vector3(0f, 0f, -s * 32f));
                }
            });

            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
            {
                bool left = n == "L";
                Part(arm, $"{id}_Arm{n}", v =>
                {
                    v.Box(new Vector3(0f, 0.03f, 0f), new Vector3(0.34f, 0.2f, 0.36f), armor)
                     .Box(new Vector3(0f, -0.08f, 0f), new Vector3(0.35f, 0.03f, 0.37f), trim)
                     .Box(new Vector3(0f, -0.25f, 0f), new Vector3(0.2f, 0.3f, 0.2f), P.iron)
                     .Box(new Vector3(0f, -0.5f, 0f), new Vector3(0.24f, 0.28f, 0.24f), armor);
                    if (left && shield)
                        v.Box(new Vector3(-0.03f, -0.42f, 0.17f), new Vector3(0.54f, 0.66f, 0.06f), P.steel)
                         .Box(new Vector3(-0.03f, -0.42f, 0.205f), new Vector3(0.5f, 0.62f, 0.012f), P.lionShield, default, true);
                });
            }
            Cape(r, id, capeMat);
            return Finish(r, BlockyAnimator.Style.Melee);
        }

        /// <summary>Маг: мантия с рунной каймой, остроконечная шляпа, тёмное лицо со светящимися глазами, книга.</summary>
        public static GameObject Mage(string id)
        {
            var r = NewRig(id);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.2f, 0.55f, 0.2f), P.clothDark)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.22f, 0.16f, 0.28f), P.leatherDark));

            Part(r.torso, $"{id}_Torso", v => v
                .Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.54f, 0.72f, 0.32f), P.clothPurple)
                .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.62f, 0.6f, 0.4f), P.clothPurple)
                .Box(new Vector3(0f, -0.58f, 0f), new Vector3(0.64f, 0.06f, 0.42f), P.runeTrim)
                .Box(new Vector3(0f, 0.04f, 0.205f), new Vector3(0.1f, 1.22f, 0.02f), P.runeTrim)
                .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.56f, 0.07f, 0.36f), P.leatherDark)
                .Box(new Vector3(0f, 0.05f, 0.185f), new Vector3(0.1f, 0.08f, 0.02f), P.gold)
                .Box(new Vector3(-0.32f, -0.08f, 0.06f), new Vector3(0.07f, 0.24f, 0.2f), P.bookCover, default, true)
                .Box(new Vector3(0f, 0.7f, 0f), new Vector3(0.6f, 0.14f, 0.38f), P.clothPurple)
                .Box(new Vector3(0f, 0.7f, 0.195f), new Vector3(0.08f, 0.08f, 0.02f), P.gold));

            Part(r.head, $"{id}_Head", v => v
                .Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.46f, 0.46f, 0.46f), P.shadow)
                .Box(new Vector3(-0.1f, 0.24f, 0.232f), new Vector3(0.09f, 0.05f, 0.01f), P.glowCyan)
                .Box(new Vector3(0.1f, 0.24f, 0.232f), new Vector3(0.09f, 0.05f, 0.01f), P.glowCyan)
                .Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.8f, 0.07f, 0.8f), P.clothPurple)
                .Box(new Vector3(0f, 0.565f, 0f), new Vector3(0.52f, 0.07f, 0.52f), P.gold)
                .Box(new Vector3(0f, 0.565f, 0.262f), new Vector3(0.12f, 0.09f, 0.02f), P.gold)
                .Box(new Vector3(0f, 0.68f, 0f), new Vector3(0.5f, 0.18f, 0.5f), P.clothPurple)
                .Box(new Vector3(0.03f, 0.85f, -0.02f), new Vector3(0.38f, 0.18f, 0.38f), P.clothPurple)
                .Box(new Vector3(0.08f, 1.0f, -0.06f), new Vector3(0.26f, 0.16f, 0.26f), P.clothPurple, new Vector3(0f, 0f, -8f))
                .Box(new Vector3(0.17f, 1.1f, -0.12f), new Vector3(0.16f, 0.14f, 0.16f), P.clothPurple, new Vector3(0f, 0f, -30f)));

            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.22f, 0f), new Vector3(0.25f, 0.52f, 0.27f), P.clothPurple)
                    .Box(new Vector3(0f, -0.46f, 0f), new Vector3(0.27f, 0.06f, 0.29f), P.runeTrim)
                    .Box(new Vector3(0f, -0.55f, 0f), new Vector3(0.15f, 0.12f, 0.15f), P.shadow));
            Cape(r, id, P.clothDark, 0.56f, 1.25f);
            return Finish(r, BlockyAnimator.Style.Cast);
        }

        /// <summary>Лучник: зелёный капюшон и маска, кожаный жилет, колчан, наплечник, плащ.</summary>
        public static GameObject Archer(string id)
        {
            var r = NewRig(id);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.27f, 0f), new Vector3(0.22f, 0.5f, 0.22f), P.leatherDark)
                    .Box(new Vector3(0f, -0.64f, 0.02f), new Vector3(0.25f, 0.32f, 0.3f), P.leather)
                    .Box(new Vector3(0f, -0.49f, 0.02f), new Vector3(0.27f, 0.06f, 0.32f), P.leatherDark));

            Part(r.torso, $"{id}_Torso", v =>
            {
                v.Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.54f, 0.72f, 0.3f), P.clothGreen)
                 .Box(new Vector3(0f, 0.42f, 0.155f), new Vector3(0.4f, 0.44f, 0.02f), P.leather)
                 .Box(new Vector3(0f, -0.1f, 0f), new Vector3(0.58f, 0.24f, 0.34f), P.clothGreen)
                 .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.57f, 0.07f, 0.35f), P.leatherDark)
                 .Box(new Vector3(-0.2f, 0f, 0.18f), new Vector3(0.12f, 0.13f, 0.07f), P.leather)
                 .Box(new Vector3(0.2f, 0f, 0.18f), new Vector3(0.12f, 0.13f, 0.07f), P.leather)
                 .Box(new Vector3(0f, 0.38f, 0.172f), new Vector3(0.07f, 0.85f, 0.015f), P.leatherDark, new Vector3(0f, 0f, 38f))
                 .Box(new Vector3(0.13f, 0.42f, -0.22f), new Vector3(0.18f, 0.58f, 0.16f), P.leather, new Vector3(0f, 0f, -18f))
                 .Box(new Vector3(0f, 0.68f, 0f), new Vector3(0.58f, 0.1f, 0.36f), P.clothGreenDark);
                for (int i = 0; i < 4; i++)
                {
                    float x = 0.17f + i * 0.035f - 0.05f, y = 0.78f + (i % 2) * 0.03f;
                    v.Box(new Vector3(x + 0.06f, y, -0.22f + (i - 1.5f) * 0.03f), new Vector3(0.03f, 0.16f, 0.03f), P.planks, new Vector3(0f, 0f, -18f))
                     .Box(new Vector3(x + 0.09f, y + 0.1f, -0.22f + (i - 1.5f) * 0.03f), new Vector3(0.06f, 0.08f, 0.02f), i % 2 == 0 ? P.clothWhite : P.clothRed, new Vector3(0f, 0f, -18f));
                }
            });

            Part(r.head, $"{id}_Head", v => v
                .Box(new Vector3(0f, 0.27f, 0f), new Vector3(0.52f, 0.52f, 0.52f), P.clothGreen)
                .Box(new Vector3(0f, 0.28f, 0.25f), new Vector3(0.34f, 0.2f, 0.03f), P.skin)
                .Box(new Vector3(-0.08f, 0.3f, 0.267f), new Vector3(0.06f, 0.04f, 0.01f), P.shadow)
                .Box(new Vector3(0.08f, 0.3f, 0.267f), new Vector3(0.06f, 0.04f, 0.01f), P.shadow)
                .Box(new Vector3(0f, 0.37f, 0.262f), new Vector3(0.36f, 0.04f, 0.01f), P.clothGreenDark)
                .Box(new Vector3(0f, 0.18f, 0.262f), new Vector3(0.38f, 0.13f, 0.02f), P.clothGreenDark)
                .Box(new Vector3(0f, 0.44f, -0.26f), new Vector3(0.28f, 0.18f, 0.18f), P.clothGreen, new Vector3(-25f, 0f, 0f)));

            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
            {
                bool right = n == "R";
                Part(arm, $"{id}_Arm{n}", v =>
                {
                    v.Box(new Vector3(0f, -0.2f, 0f), new Vector3(0.2f, 0.42f, 0.2f), P.clothGreen)
                     .Box(new Vector3(0f, -0.47f, 0f), new Vector3(0.22f, 0.22f, 0.22f), P.leather)
                     .Box(new Vector3(0f, -0.58f, 0f), new Vector3(0.15f, 0.1f, 0.15f), P.skin);
                    if (right) v.Box(new Vector3(0f, 0.04f, 0f), new Vector3(0.28f, 0.14f, 0.3f), P.steel);
                });
            }
            Cape(r, id, P.clothGreenDark, 0.56f, 1.15f);
            return Finish(r, BlockyAnimator.Style.Bow);
        }

        /// <summary>Торговец: мантия, большая шляпа, рюкзак, фонарь в руке.</summary>
        public static GameObject Merchant(string id)
        {
            var r = NewRig(id);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.22f, 0.55f, 0.22f), P.clothDark)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.24f, 0.16f, 0.3f), P.leatherDark));
            Part(r.torso, $"{id}_Torso", v => v
                .Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.58f, 0.72f, 0.36f), P.clothMerchant)
                .Box(new Vector3(0f, -0.25f, 0f), new Vector3(0.64f, 0.5f, 0.42f), P.clothMerchant)
                .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.6f, 0.08f, 0.4f), P.leatherDark)
                .Box(new Vector3(0.18f, -0.02f, 0.2f), new Vector3(0.16f, 0.16f, 0.08f), P.gold)
                .Box(new Vector3(0f, 0.4f, -0.34f), new Vector3(0.6f, 0.7f, 0.36f), P.leather)
                .Box(new Vector3(0f, 0.8f, -0.34f), new Vector3(0.66f, 0.12f, 0.4f), P.planks)
                .Box(new Vector3(-0.2f, 0.88f, -0.32f), new Vector3(0.14f, 0.14f, 0.14f), P.clothRed));
            Part(r.head, $"{id}_Head", v => v
                .Box(new Vector3(0f, 0.25f, 0f), new Vector3(0.46f, 0.46f, 0.46f), P.skin)
                .Box(new Vector3(0f, 0.18f, 0.24f), new Vector3(0.1f, 0.12f, 0.08f), P.skin)
                .Box(new Vector3(-0.1f, 0.3f, 0.232f), new Vector3(0.07f, 0.06f, 0.01f), P.shadow)
                .Box(new Vector3(0.1f, 0.3f, 0.232f), new Vector3(0.07f, 0.06f, 0.01f), P.shadow)
                .Box(new Vector3(0f, 0.08f, 0.23f), new Vector3(0.34f, 0.12f, 0.04f), P.clothWhite)
                .Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.9f, 0.07f, 0.9f), P.clothPurple)
                .Box(new Vector3(0f, 0.62f, 0f), new Vector3(0.5f, 0.2f, 0.5f), P.clothPurple)
                .Box(new Vector3(0f, 0.56f, 0f), new Vector3(0.52f, 0.06f, 0.52f), P.gold));
            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.22f, 0f), new Vector3(0.24f, 0.5f, 0.26f), P.clothMerchant)
                    .Box(new Vector3(0f, -0.55f, 0f), new Vector3(0.15f, 0.14f, 0.15f), P.skin));
            // Фонарь в левой руке.
            Part(r.handL, $"{id}_Lantern", v => v
                .Box(new Vector3(0f, -0.1f, 0.1f), new Vector3(0.03f, 0.2f, 0.03f), P.iron)
                .Box(new Vector3(0f, -0.32f, 0.1f), new Vector3(0.24f, 0.28f, 0.24f), P.iron)
                .Box(new Vector3(0f, -0.32f, 0.1f), new Vector3(0.26f, 0.2f, 0.16f), P.glowGold)
                .Box(new Vector3(0f, -0.32f, 0.1f), new Vector3(0.16f, 0.2f, 0.26f), P.glowGold));
            AddLight(r.handL, "LanternLight", new Vector3(0f, -0.3f, 0.3f), new Color(1f, 0.8f, 0.45f), 3f, 8f);
            var root = Finish(r, BlockyAnimator.Style.Cast);
            r.armL.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            return root;
        }

        // =====================================================================
        // Враги
        // =====================================================================
        /// <summary>Скелет: кости, тёмные глазницы с красным огнём. Лучник — в рваном капюшоне и с луком.</summary>
        public static GameObject Skeleton(string id, bool archer, float scale)
        {
            var r = NewRig(id, scale);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.38f, 0f), new Vector3(0.1f, 0.72f, 0.1f), P.bone)
                    .Box(new Vector3(0f, -0.36f, 0f), new Vector3(0.13f, 0.08f, 0.13f), P.bone)
                    .Box(new Vector3(0f, -0.76f, 0.05f), new Vector3(0.13f, 0.06f, 0.22f), P.bone));

            Part(r.torso, $"{id}_Torso", v =>
            {
                v.Box(new Vector3(0f, 0.33f, -0.06f), new Vector3(0.1f, 0.7f, 0.1f), P.bone)
                 .Box(new Vector3(0f, 0.03f, 0f), new Vector3(0.38f, 0.12f, 0.2f), P.bone)
                 .Box(new Vector3(0f, 0.68f, -0.02f), new Vector3(0.7f, 0.07f, 0.12f), P.bone);
                float[] ys = { 0.58f, 0.47f, 0.36f, 0.25f };
                float[] ws = { 0.46f, 0.48f, 0.44f, 0.36f };
                for (int i = 0; i < 4; i++)
                {
                    float w = ws[i], y = ys[i];
                    v.Box(new Vector3(-w * 0.27f, y, 0.11f), new Vector3(w * 0.42f, 0.05f, 0.04f), P.bone)
                     .Box(new Vector3(w * 0.27f, y, 0.11f), new Vector3(w * 0.42f, 0.05f, 0.04f), P.bone)
                     .Box(new Vector3(-w * 0.5f, y, 0.01f), new Vector3(0.04f, 0.05f, 0.24f), P.bone)
                     .Box(new Vector3(w * 0.5f, y, 0.01f), new Vector3(0.04f, 0.05f, 0.24f), P.bone);
                }
                if (archer)
                    v.Box(new Vector3(0f, 0.25f, -0.15f), new Vector3(0.52f, 0.85f, 0.04f), P.clothBoss)
                     .Box(new Vector3(0f, 0.68f, 0f), new Vector3(0.6f, 0.12f, 0.32f), P.clothBoss);
            });

            Part(r.head, $"{id}_Head", v =>
            {
                v.Box(new Vector3(0f, 0.25f, 0.02f), new Vector3(0.44f, 0.4f, 0.44f), P.bone)
                 .Box(new Vector3(0f, 0.03f, 0.05f), new Vector3(0.34f, 0.08f, 0.34f), P.bone)
                 .Box(new Vector3(-0.1f, 0.27f, 0.242f), new Vector3(0.11f, 0.09f, 0.01f), P.shadow)
                 .Box(new Vector3(0.1f, 0.27f, 0.242f), new Vector3(0.11f, 0.09f, 0.01f), P.shadow)
                 .Box(new Vector3(-0.1f, 0.27f, 0.247f), new Vector3(0.045f, 0.04f, 0.01f), P.glowRed)
                 .Box(new Vector3(0.1f, 0.27f, 0.247f), new Vector3(0.045f, 0.04f, 0.01f), P.glowRed)
                 .Box(new Vector3(0f, 0.17f, 0.243f), new Vector3(0.05f, 0.05f, 0.01f), P.shadow)
                 .Box(new Vector3(0f, 0.09f, 0.222f), new Vector3(0.24f, 0.03f, 0.01f), P.shadow);
                if (!archer) return;
                v.Box(new Vector3(0f, 0.49f, 0f), new Vector3(0.52f, 0.08f, 0.52f), P.clothBoss)
                 .Box(new Vector3(0f, 0.28f, -0.24f), new Vector3(0.52f, 0.46f, 0.06f), P.clothBoss)
                 .Box(new Vector3(-0.255f, 0.28f, 0f), new Vector3(0.04f, 0.46f, 0.52f), P.clothBoss)
                 .Box(new Vector3(0.255f, 0.28f, 0f), new Vector3(0.04f, 0.46f, 0.52f), P.clothBoss);
            });

            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.09f, 0.6f, 0.09f), P.bone)
                    .Box(new Vector3(0f, -0.6f, 0f), new Vector3(0.11f, 0.08f, 0.11f), P.bone));

            if (archer) Part(r.handR, $"{id}_Bow", v => BowBoxes(v, 0.55f, P.bark, P.bone));
            else Part(r.handR, $"{id}_Sword", v => v
                .Box(new Vector3(0f, 0f, -0.04f), new Vector3(0.05f, 0.05f, 0.16f), P.leatherDark)
                .Box(new Vector3(0f, 0f, 0.06f), new Vector3(0.22f, 0.05f, 0.05f), P.rust)
                .Box(new Vector3(0f, 0f, 0.42f), new Vector3(0.07f, 0.04f, 0.66f), P.rust));
            return Finish(r, archer ? BlockyAnimator.Style.Bow : BlockyAnimator.Style.Melee);
        }

        /// <summary>Голем: мшистые каменные блоки, светящиеся бирюзой трещины, огромные кулаки.</summary>
        public static GameObject Golem(string id, float scale)
        {
            var r = NewRig(id, scale, 0.66f, 1.0f, 0.85f, 1.05f, 0.3f, new Vector3(0f, 0.92f, 0.2f));
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.32f, 0f), new Vector3(0.42f, 0.64f, 0.46f), P.ruinStoneMoss)
                    .Box(new Vector3(0f, -0.6f, 0.06f), new Vector3(0.48f, 0.14f, 0.56f), P.stoneBrick));
            Part(r.torso, $"{id}_Torso", v => v
                .Box(new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 0.95f, 0.8f), P.ruinStoneMoss)
                .Box(new Vector3(0f, 1.0f, 0f), new Vector3(1.22f, 0.08f, 0.82f), P.moss)
                .Box(new Vector3(-0.66f, 0.88f, 0f), new Vector3(0.5f, 0.44f, 0.6f), P.stoneBrick)
                .Box(new Vector3(0.66f, 0.88f, 0f), new Vector3(0.5f, 0.44f, 0.6f), P.stoneBrick)
                .Box(new Vector3(0f, 0.02f, 0f), new Vector3(1.0f, 0.2f, 0.7f), P.stoneBrick)
                .Box(new Vector3(0f, 0.55f, 0.405f), new Vector3(0.08f, 0.5f, 0.01f), P.glowTeal)
                .Box(new Vector3(-0.2f, 0.4f, 0.405f), new Vector3(0.32f, 0.06f, 0.01f), P.glowTeal)
                .Box(new Vector3(0.2f, 0.7f, 0.405f), new Vector3(0.26f, 0.06f, 0.01f), P.glowTeal));
            Part(r.head, $"{id}_Head", v => v
                .Box(new Vector3(0f, 0.15f, 0.08f), new Vector3(0.56f, 0.46f, 0.5f), P.stoneBrick)
                .Box(new Vector3(0f, 0.32f, 0.3f), new Vector3(0.58f, 0.08f, 0.1f), P.moss)
                .Box(new Vector3(-0.13f, 0.18f, 0.335f), new Vector3(0.12f, 0.06f, 0.01f), P.glowTeal)
                .Box(new Vector3(0.13f, 0.18f, 0.335f), new Vector3(0.12f, 0.06f, 0.01f), P.glowTeal));
            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.42f, 0.6f, 0.42f), P.stoneBrick)
                    .Box(new Vector3(0f, -0.85f, 0.02f), new Vector3(0.54f, 0.5f, 0.54f), P.ruinStoneMoss)
                    .Box(new Vector3(0f, -0.5f, 0.215f), new Vector3(0.06f, 0.2f, 0.01f), P.glowTeal));
            return Finish(r, BlockyAnimator.Style.Slam);
        }

        /// <summary>Повелитель склепа: король-нежить в короне, тёмная мантия с бирюзовой каймой, огромный клинок.</summary>
        public static GameObject CryptLord(string id, float scale)
        {
            var r = NewRig(id, scale, 0.8f, 0.72f, 0.42f);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.35f, 0f), new Vector3(0.24f, 0.62f, 0.24f), P.clothDark)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.28f, 0.16f, 0.34f), P.iron));
            Part(r.torso, $"{id}_Torso", v =>
            {
                v.Box(new Vector3(0f, 0.37f, 0f), new Vector3(0.62f, 0.74f, 0.38f), P.clothBoss)
                 .Box(new Vector3(0f, -0.33f, 0f), new Vector3(0.74f, 0.66f, 0.46f), P.clothBoss)
                 .Box(new Vector3(0f, -0.66f, 0f), new Vector3(0.76f, 0.06f, 0.48f), P.runeTrimTeal)
                 .Box(new Vector3(0f, 0.02f, 0.235f), new Vector3(0.12f, 1.2f, 0.02f), P.runeTrimTeal)
                 .Box(new Vector3(0f, 0.04f, 0f), new Vector3(0.66f, 0.09f, 0.42f), P.iron)
                 .Box(new Vector3(0f, 0.04f, 0.215f), new Vector3(0.16f, 0.14f, 0.03f), P.gold);
                for (int i = 0; i < 3; i++)
                    v.Box(new Vector3(0f, 0.36f + i * 0.1f, 0.2f), new Vector3(0.34f - i * 0.04f, 0.035f, 0.02f), P.bone);
                foreach (float s in new[] { -1f, 1f })
                    v.Box(new Vector3(s * 0.44f, 0.68f, 0f), new Vector3(0.38f, 0.22f, 0.46f), P.iron)
                     .Box(new Vector3(s * 0.52f, 0.84f, 0.1f), new Vector3(0.08f, 0.2f, 0.08f), P.iron)
                     .Box(new Vector3(s * 0.52f, 0.84f, -0.1f), new Vector3(0.08f, 0.2f, 0.08f), P.iron);
            });
            Part(r.head, $"{id}_Head", v =>
            {
                v.Box(new Vector3(0f, 0.25f, 0.02f), new Vector3(0.46f, 0.42f, 0.46f), P.bone)
                 .Box(new Vector3(0f, 0.03f, 0.05f), new Vector3(0.36f, 0.09f, 0.36f), P.bone)
                 .Box(new Vector3(-0.1f, 0.26f, 0.252f), new Vector3(0.12f, 0.1f, 0.01f), P.shadow)
                 .Box(new Vector3(0.1f, 0.26f, 0.252f), new Vector3(0.12f, 0.1f, 0.01f), P.shadow)
                 .Box(new Vector3(-0.1f, 0.26f, 0.258f), new Vector3(0.06f, 0.05f, 0.01f), P.glowTeal)
                 .Box(new Vector3(0.1f, 0.26f, 0.258f), new Vector3(0.06f, 0.05f, 0.01f), P.glowTeal)
                 .Box(new Vector3(0f, 0.5f, 0.02f), new Vector3(0.52f, 0.09f, 0.52f), P.gold)
                 .Box(new Vector3(0f, 0.51f, 0.282f), new Vector3(0.09f, 0.07f, 0.01f), P.glowTeal);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    float x = Mathf.Clamp(Mathf.Cos(a) * 0.36f, -0.22f, 0.22f), z = Mathf.Clamp(Mathf.Sin(a) * 0.36f, -0.22f, 0.22f) + 0.02f;
                    v.Box(new Vector3(x, 0.6f + (i % 2) * 0.04f, z), new Vector3(0.08f, 0.12f + (i % 2) * 0.08f, 0.08f), P.gold);
                }
            });
            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.25f, 0f), new Vector3(0.28f, 0.52f, 0.3f), P.clothBoss)
                    .Box(new Vector3(0f, -0.49f, 0f), new Vector3(0.3f, 0.06f, 0.32f), P.runeTrimTeal)
                    .Box(new Vector3(0f, -0.58f, 0f), new Vector3(0.12f, 0.12f, 0.12f), P.bone));
            Part(r.handR, $"{id}_Blade", v => v
                .Box(new Vector3(0f, 0f, -0.1f), new Vector3(0.08f, 0.08f, 0.3f), P.leatherDark)
                .Box(new Vector3(0f, 0f, 0.08f), new Vector3(0.5f, 0.1f, 0.1f), P.iron)
                .Box(new Vector3(0f, 0f, 0.78f), new Vector3(0.16f, 0.06f, 1.2f), P.iron)
                .Box(new Vector3(0f, 0f, 0.78f), new Vector3(0.05f, 0.075f, 1.1f), P.glowTeal));
            Cape(r, id, P.clothBoss, 0.7f, 1.35f, 0.66f);
            return Finish(r, BlockyAnimator.Style.Slam);
        }

        // =====================================================================
        // Оружие и броня (+Z — вдоль оружия, хват в нуле)
        // =====================================================================
        public static void Sword(Transform t, Material blade = null) => Part(t, "W_Sword", v => v
            .Box(new Vector3(0f, 0f, -0.08f), new Vector3(0.06f, 0.06f, 0.22f), P.leather)
            .Box(new Vector3(0f, 0f, -0.21f), new Vector3(0.09f, 0.09f, 0.06f), P.gold)
            .Box(new Vector3(0f, 0f, 0.05f), new Vector3(0.38f, 0.07f, 0.07f), P.iron)
            .Box(new Vector3(0f, 0f, 0.62f), new Vector3(0.13f, 0.05f, 1.05f), blade ?? P.steel)
            .Box(new Vector3(0f, 0f, 0.6f), new Vector3(0.03f, 0.06f, 0.9f), P.iron)
            .Box(new Vector3(0f, 0f, 1.17f), new Vector3(0.07f, 0.05f, 0.08f), blade ?? P.steel));

        public static void Axe(Transform t) => Part(t, "W_Axe", v => v
            .Box(new Vector3(0f, 0f, 0.35f), new Vector3(0.07f, 0.07f, 0.95f), P.planks)
            .Box(new Vector3(0f, 0.12f, 0.75f), new Vector3(0.05f, 0.3f, 0.2f), P.steel)
            .Box(new Vector3(0f, 0.14f, 0.86f), new Vector3(0.06f, 0.38f, 0.06f), P.steel)
            .Box(new Vector3(0f, -0.06f, 0.75f), new Vector3(0.05f, 0.08f, 0.12f), P.iron)
            .Box(new Vector3(0f, 0f, 0.62f), new Vector3(0.09f, 0.09f, 0.05f), P.iron));

        public static void Hammer(Transform t) => Part(t, "W_Hammer", v => v
            .Box(new Vector3(0f, 0f, 0.4f), new Vector3(0.07f, 0.07f, 1.0f), P.planks)
            .Box(new Vector3(0f, 0f, 0.92f), new Vector3(0.34f, 0.3f, 0.26f), P.iron)
            .Box(new Vector3(0f, 0f, 0.92f), new Vector3(0.36f, 0.32f, 0.06f), P.steel)
            .Box(new Vector3(0f, 0f, -0.12f), new Vector3(0.09f, 0.09f, 0.06f), P.iron));

        public static void Bow(Transform t, float limb, string id) => Part(t, id, v => BowBoxes(v, limb, P.planks, P.clothWhite));

        private static void BowBoxes(VB v, float limb, Material wood, Material str)
        {
            const int seg = 4;
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < seg; i++)
                {
                    float t = (i + 0.5f) / seg;
                    float y = s * t * limb;
                    float z = 0.12f - t * t * 0.18f;
                    v.Box(new Vector3(0f, y, z), new Vector3(0.05f, limb / seg + 0.03f, 0.06f), wood);
                }
            v.Box(new Vector3(0f, 0f, 0.12f), new Vector3(0.07f, 0.16f, 0.08f), P.leather)
             .Box(new Vector3(0f, 0f, -0.07f), new Vector3(0.012f, limb * 2f, 0.012f), str);
        }

        public static void Crossbow(Transform t) => Part(t, "W_Crossbow", v => v
            .Box(new Vector3(0f, 0f, 0.3f), new Vector3(0.08f, 0.08f, 0.7f), P.planks)
            .Box(new Vector3(0f, 0f, 0.58f), new Vector3(0.72f, 0.05f, 0.06f), P.iron)
            .Box(new Vector3(0f, 0.03f, 0.45f), new Vector3(0.66f, 0.012f, 0.012f), P.clothWhite)
            .Box(new Vector3(0f, 0.06f, 0.42f), new Vector3(0.03f, 0.03f, 0.42f), P.iron));

        public static void Staff(Transform t, string id, float length, Material orb, Color light)
        {
            Part(t, id, v => v
                .Box(new Vector3(0f, (length - 0.35f) * 0.5f, 0.08f), new Vector3(0.07f, length + 0.35f, 0.07f), P.bark)
                .Box(new Vector3(-0.07f, length + 0.05f, 0.08f), new Vector3(0.04f, 0.16f, 0.04f), P.bark, new Vector3(0f, 0f, 18f))
                .Box(new Vector3(0.07f, length + 0.05f, 0.08f), new Vector3(0.04f, 0.16f, 0.04f), P.bark, new Vector3(0f, 0f, -18f))
                .Box(new Vector3(0f, length + 0.2f, 0.08f), new Vector3(0.14f, 0.26f, 0.14f), orb, new Vector3(0f, 45f, 0f))
                .Box(new Vector3(0f, length + 0.2f, 0.08f), new Vector3(0.1f, 0.34f, 0.1f), orb, new Vector3(0f, 45f, 0f)));
            AddLight(t, "OrbLight", new Vector3(0f, length + 0.2f, 0.08f), light, 1.5f, 2.5f);
        }

        public static void Armor(Transform t, string id, Material m, bool heavy)
        {
            Part(t, id, v =>
            {
                v.Box(Vector3.zero, new Vector3(0.6f, 0.55f, 0.3f), m)
                 .Box(new Vector3(0f, -0.25f, 0f), new Vector3(0.62f, 0.08f, 0.32f), P.leatherDark);
                if (heavy)
                    v.Box(new Vector3(-0.38f, 0.22f, 0f), new Vector3(0.3f, 0.18f, 0.34f), m)
                     .Box(new Vector3(0.38f, 0.22f, 0f), new Vector3(0.3f, 0.18f, 0.34f), m);
            });
        }

        // =====================================================================
        // Тайлы
        // =====================================================================
        private static string TileDir(string set) => $"{PrefabDir}/Tiles/{set}";

        private static void NotWalkable(GameObject go)
        {
            var mod = go.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = 1;
        }

        /// <summary>Пол 2×2 м из четырёх плит разной высоты (не выше 0) с тёмными швами.</summary>
        public static GameObject Floor(string set, string id, int seed, Material[] slabs, Material water = null, float waterChance = 0f,
            Material tuft = null, float tuftChance = 0f)
        {
            var go = new GameObject("Floor_" + id);
            var v = new VB();
            v.Box(new Vector3(0f, -0.18f, 0f), new Vector3(2f, 0.04f, 2f), P.shadow);
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                {
                    float h = -0.05f * Hash(i, j, seed);
                    var m = slabs[(int)(Hash(i, j, seed + 1) * slabs.Length) % slabs.Length];
                    if (water != null && Hash(i, j, seed + 2) < waterChance) { m = water; h = -0.07f; }
                    float top = h, bottom = -0.17f;
                    v.Box(new Vector3(i - 0.5f, (top + bottom) * 0.5f, j - 0.5f), new Vector3(0.97f, top - bottom, 0.97f), m, default, false, seed * 7 + i * 2 + j);
                    if (tuft != null && m != water && Hash(i, j, seed + 3) < tuftChance)
                        v.Box(new Vector3(i - 0.5f + (Hash(i, j, seed + 4) - 0.5f) * 0.5f, top + 0.03f, j - 0.5f + (Hash(i, j, seed + 5) - 0.5f) * 0.5f),
                            new Vector3(0.3f, 0.06f, 0.24f), tuft);
                }
            v.Spawn($"Tile_{set}_Floor_{id}", "Mesh", go.transform);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.1f, 0f);
            col.size = new Vector3(2f, 0.2f, 2f);
            return SavePrefab(go, $"{TileDir(set)}/Floor_{id}.prefab");
        }

        private static readonly Vector3[] FaceN = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

        // Коробка на грани блока шириной 2 м: along — сдвиг вдоль грани, y — высота центра.
        private static void FaceBox(VB v, int face, float along, float y, Vector3 size, Material m, float half = 1f)
        {
            Vector3 n = FaceN[face];
            Vector3 t = new Vector3(Mathf.Abs(n.z), 0f, Mathf.Abs(n.x));
            Vector3 s = Mathf.Abs(n.x) > 0f ? new Vector3(size.z, size.y, size.x) : size;
            v.Box(n * (half + size.z * 0.5f) + t * along + Vector3.up * y, s, m);
        }

        /// <summary>Стена 2×2×4 м: Lower (0–1.5 м) и Upper (срезаемая часть) + карниз, выступы, мох, лианы.</summary>
        public static GameObject Wall(string set, string id, int seed, Material main, Material band = null, Material cap = null,
            Material moss = null, Material vines = null)
        {
            cap = cap != null ? cap : main;
            var go = new GameObject("Wall_" + id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.75f, 0f), new Vector3(2f, 1.5f, 2f), main, default, false, seed);
            lo.Box(new Vector3(0f, 0.12f, 0f), new Vector3(2.06f, 0.24f, 2.06f), cap, default, false, seed + 1);
            if (moss != null)
                for (int f = 0; f < 4; f++)
                    for (int k = 0; k < 3; k++)
                        if (Hash(f, k, seed + 3) < 0.6f)
                            FaceBox(lo, f, (Hash(f, k, seed + 4) - 0.5f) * 1.6f, 0.26f + Hash(f, k, seed + 5) * 0.2f,
                                new Vector3(0.3f + Hash(k, f, seed) * 0.3f, 0.14f + Hash(k, f, seed + 1) * 0.2f, 0.05f), moss, 1.03f);

            var up = new VB();
            up.Box(new Vector3(0f, 2.75f, 0f), new Vector3(2f, 2.5f, 2f), main, default, false, seed + 2);
            if (band != null) up.Box(new Vector3(0f, 2.5f, 0f), new Vector3(2.02f, 1.1f, 2.02f), band, default, false, seed + 6);
            up.Box(new Vector3(0f, 4.07f, 0f), new Vector3(2.14f, 0.14f, 2.14f), cap, default, false, seed + 7);
            // Тёмный верх: сверху стены читаются как стены, а не как пол.
            up.Box(new Vector3(0f, 4.15f, 0f), new Vector3(2f, 0.02f, 2f), P.wallTop, default, false, seed + 8);
            for (int k = 0; k < 6; k++)
            {
                int f = (int)(Hash(k, 1, seed) * 4f) % 4;
                FaceBox(up, f, (Hash(k, 2, seed) - 0.5f) * 1.5f, 1.7f + Hash(k, 3, seed) * 2.1f, new Vector3(0.5f, 0.25f, 0.06f), Hash(k, 4, seed) < 0.5f ? cap : main);
            }
            if (vines != null)
                for (int f = 0; f < 4; f++)
                    for (int k = 0; k < 3; k++)
                    {
                        if (Hash(f, k, seed + 9) > 0.7f) continue;
                        float len = 0.6f + Hash(f, k, seed + 10) * 2.2f;
                        float along = (Hash(f, k, seed + 11) - 0.5f) * 1.7f;
                        FaceBox(up, f, along, 4.0f - len * 0.5f, new Vector3(0.2f, len, 0.06f), vines, 1.02f);
                        FaceBox(up, f, along + 0.1f, 4.0f - len + 0.1f, new Vector3(0.28f, 0.22f, 0.1f), vines, 1.02f);
                    }
            lo.Spawn($"Tile_{set}_Wall_{id}_Lower", "Lower", go.transform);
            up.Spawn($"Tile_{set}_Wall_{id}_Upper", "Upper", go.transform);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2f, 0f);
            col.size = new Vector3(2f, 4f, 2f);
            NotWalkable(go);
            return SavePrefab(go, $"{TileDir(set)}/Wall_{id}.prefab");
        }

        /// <summary>Массивная квадратная колонна с базой и капителью; вариант с фонарём на цепи.</summary>
        public static GameObject Pillar(string set, string id, int seed, Material main, Material trim, Material moss, Material flame, Color lightColor, bool lantern)
        {
            var go = new GameObject("Pillar_" + id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.2f, 0f), new Vector3(1.7f, 0.4f, 1.7f), trim, default, false, seed)
              .Box(new Vector3(0f, 0.95f, 0f), new Vector3(1.3f, 1.1f, 1.3f), main, default, false, seed + 1);
            if (moss != null)
                lo.Box(new Vector3(0f, 0.43f, 0f), new Vector3(1.36f, 0.08f, 1.36f), moss)
                  .Box(new Vector3(0.66f, 0.6f, 0.2f), new Vector3(0.06f, 0.3f, 0.5f), moss);
            var up = new VB();
            up.Box(new Vector3(0f, 2.75f, 0f), new Vector3(1.3f, 2.5f, 1.3f), main, default, false, seed + 2)
              .Box(new Vector3(0f, 2.2f, 0f), new Vector3(1.38f, 0.16f, 1.38f), trim)
              .Box(new Vector3(0f, 3.85f, 0f), new Vector3(1.6f, 0.3f, 1.6f), trim)
              .Box(new Vector3(0f, 4.05f, 0f), new Vector3(1.4f, 0.12f, 1.4f), main);
            if (lantern)
            {
                up.Box(new Vector3(0.9f, 3.7f, 0f), new Vector3(0.5f, 0.06f, 0.06f), P.iron);
                for (int i = 0; i < 5; i++)
                    up.Box(new Vector3(1.1f, 3.6f - i * 0.16f, 0f), new Vector3(0.04f, 0.12f, 0.04f), P.iron, new Vector3(0f, i % 2 == 0 ? 0f : 45f, 0f));
                up.Box(new Vector3(1.1f, 2.65f, 0f), new Vector3(0.3f, 0.05f, 0.3f), P.iron)
                  .Box(new Vector3(1.1f, 2.4f, 0f), new Vector3(0.24f, 0.4f, 0.24f), P.iron)
                  .Box(new Vector3(1.1f, 2.4f, 0f), new Vector3(0.27f, 0.28f, 0.16f), flame)
                  .Box(new Vector3(1.1f, 2.4f, 0f), new Vector3(0.16f, 0.28f, 0.27f), flame)
                  .Box(new Vector3(1.1f, 2.17f, 0f), new Vector3(0.3f, 0.05f, 0.3f), P.iron);
            }
            lo.Spawn($"Tile_{set}_Pillar_{id}_Lower", "Lower", go.transform);
            up.Spawn($"Tile_{set}_Pillar_{id}_Upper", "Upper", go.transform);
            if (lantern)
            {
                var l = AddLight(go.transform, "Light", new Vector3(1.3f, 2.4f, 0f), lightColor, 4f, 9f);
                l.gameObject.AddComponent<TorchFlicker>();
            }
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2f, 0f);
            col.size = new Vector3(1.3f, 4f, 1.3f);
            NotWalkable(go);
            return SavePrefab(go, $"{TileDir(set)}/Pillar_{id}.prefab");
        }

        // ---------------------------------------------------------------- свет (локальная +Z — в комнату, ноль — грань стены)
        public static GameObject WallTorch(string set, Material flame, Color light)
        {
            var go = new GameObject("Torch");
            new VB()
                .Box(new Vector3(0f, 1.95f, 0.05f), new Vector3(0.16f, 0.24f, 0.1f), P.iron)
                .Box(new Vector3(0f, 2.0f, 0.16f), new Vector3(0.06f, 0.06f, 0.2f), P.iron)
                .Box(new Vector3(0f, 2.12f, 0.24f), new Vector3(0.1f, 0.36f, 0.1f), P.bark, new Vector3(18f, 0f, 0f))
                .Box(new Vector3(0f, 2.36f, 0.3f), new Vector3(0.16f, 0.18f, 0.16f), flame)
                .Box(new Vector3(0f, 2.48f, 0.31f), new Vector3(0.09f, 0.12f, 0.09f), flame)
                .Spawn($"Light_{set}_Torch", "Mesh", go.transform, default, ShadowCastingMode.Off);
            var l = AddLight(go.transform, "Light", new Vector3(0f, 2.4f, 0.8f), light, 6f, 11f);
            l.gameObject.AddComponent<TorchFlicker>();
            return SavePrefab(go, $"{TileDir(set)}/Torch.prefab");
        }

        public static GameObject Brazier(string set, Material flame, Color light)
        {
            var go = new GameObject("Brazier");
            new VB()
                .Box(new Vector3(0f, 0.05f, 0.7f), new Vector3(0.5f, 0.1f, 0.5f), P.iron)
                .Box(new Vector3(0f, 0.45f, 0.7f), new Vector3(0.14f, 0.8f, 0.14f), P.iron)
                .Box(new Vector3(0f, 0.9f, 0.7f), new Vector3(0.6f, 0.16f, 0.6f), P.iron)
                .Box(new Vector3(0f, 1.0f, 0.7f), new Vector3(0.5f, 0.08f, 0.5f), P.shadow)
                .Box(new Vector3(0f, 1.15f, 0.7f), new Vector3(0.36f, 0.26f, 0.36f), flame)
                .Box(new Vector3(0.06f, 1.36f, 0.66f), new Vector3(0.2f, 0.22f, 0.2f), flame)
                .Box(new Vector3(-0.04f, 1.52f, 0.72f), new Vector3(0.1f, 0.14f, 0.1f), flame)
                .Spawn($"Light_{set}_Brazier", "Mesh", go.transform);
            var l = AddLight(go.transform, "Light", new Vector3(0f, 1.7f, 0.9f), light, 6f, 11f);
            l.gameObject.AddComponent<TorchFlicker>();
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.6f, 0.7f);
            col.size = new Vector3(0.6f, 1.2f, 0.6f);
            NotWalkable(go);
            return SavePrefab(go, $"{TileDir(set)}/Brazier.prefab");
        }

        public static GameObject HangingLantern(string set, Material flame, Color light)
        {
            var go = new GameObject("Lantern");
            var v = new VB();
            v.Box(new Vector3(0f, 3.75f, 0.2f), new Vector3(0.08f, 0.08f, 0.4f), P.iron);
            for (int i = 0; i < 6; i++)
                v.Box(new Vector3(0f, 3.62f - i * 0.15f, 0.4f), new Vector3(0.04f, 0.12f, 0.04f), P.iron, new Vector3(0f, i % 2 == 0 ? 0f : 45f, 0f));
            v.Box(new Vector3(0f, 2.68f, 0.4f), new Vector3(0.32f, 0.05f, 0.32f), P.iron)
             .Box(new Vector3(0f, 2.43f, 0.4f), new Vector3(0.26f, 0.42f, 0.26f), P.iron)
             .Box(new Vector3(0f, 2.43f, 0.4f), new Vector3(0.29f, 0.3f, 0.17f), flame)
             .Box(new Vector3(0f, 2.43f, 0.4f), new Vector3(0.17f, 0.3f, 0.29f), flame)
             .Box(new Vector3(0f, 2.19f, 0.4f), new Vector3(0.32f, 0.05f, 0.32f), P.iron)
             .Spawn($"Light_{set}_Lantern", "Mesh", go.transform, default, ShadowCastingMode.Off);
            var l = AddLight(go.transform, "Light", new Vector3(0f, 2.4f, 0.8f), light, 5f, 10f);
            l.gameObject.AddComponent<TorchFlicker>();
            return SavePrefab(go, $"{TileDir(set)}/Lantern.prefab");
        }

        // =====================================================================
        // Декор
        // =====================================================================
        private static string PropDir => $"{PrefabDir}/Props";

        private static GameObject Prop(string id, Action<VB> build, bool obstacle = false, Vector3 colCenter = default, Vector3 colSize = default,
            ShadowCastingMode shadows = ShadowCastingMode.On)
        {
            var go = new GameObject(id);
            var v = new VB();
            build(v);
            v.Spawn("Prop_" + id, "Mesh", go.transform, default, shadows);
            if (obstacle)
            {
                var col = go.AddComponent<BoxCollider>();
                col.center = colCenter;
                col.size = colSize;
                NotWalkable(go);
            }
            return SavePrefab(go, $"{PropDir}/{id}.prefab");
        }

        public static GameObject BonePile(string id, int seed) => Prop(id, v =>
        {
            for (int i = 0; i < 7; i++)
            {
                float a = Hash(i, 0, seed) * 360f;
                Vector3 p = new Vector3((Hash(i, 1, seed) - 0.5f) * 1.1f, 0.04f + Hash(i, 2, seed) * 0.05f, (Hash(i, 3, seed) - 0.5f) * 1.1f);
                v.Box(p, new Vector3(0.38f + Hash(i, 4, seed) * 0.2f, 0.06f, 0.07f), P.bone, new Vector3(Hash(i, 5, seed) * 20f, a, 0f));
                v.Box(p + Quaternion.Euler(0f, a, 0f) * new Vector3(0.22f, 0f, 0f), new Vector3(0.09f, 0.09f, 0.11f), P.bone, new Vector3(0f, a, 0f));
            }
            if (Hash(9, 9, seed) < 0.7f)
                v.Box(new Vector3(0.15f, 0.13f, -0.1f), new Vector3(0.26f, 0.24f, 0.26f), P.bone, new Vector3(0f, Hash(8, 8, seed) * 90f, 12f))
                 .Box(new Vector3(0.15f, 0.15f, 0.035f), new Vector3(0.16f, 0.06f, 0.02f), P.shadow, new Vector3(0f, Hash(8, 8, seed) * 90f, 12f));
        });

        public static GameObject Rubble(string id, int seed, Material stone) => Prop(id, v =>
        {
            for (int i = 0; i < 7; i++)
            {
                float s = 0.14f + Hash(i, 0, seed) * 0.32f;
                v.Box(new Vector3((Hash(i, 1, seed) - 0.5f) * 1.3f, s * 0.4f, (Hash(i, 2, seed) - 0.5f) * 1.3f),
                    new Vector3(s, s * 0.8f, s * 1.1f), stone, new Vector3(Hash(i, 3, seed) * 15f, Hash(i, 4, seed) * 90f, Hash(i, 5, seed) * 15f));
            }
        });

        public static GameObject Puddle(string id, int seed) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 0.006f, 0f), new Vector3(1.3f, 0.012f, 0.9f), P.water)
             .Box(new Vector3(0.4f * (Hash(1, 1, seed) - 0.5f), 0.006f, 0.45f), new Vector3(0.8f, 0.012f, 0.5f), P.water)
             .Box(new Vector3(-0.5f, 0.006f, -0.2f * Hash(2, 1, seed)), new Vector3(0.5f, 0.012f, 0.6f), P.water);
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject MossPatch(string id, int seed, Material moss) => Prop(id, v =>
        {
            for (int i = 0; i < 5; i++)
                v.Box(new Vector3((Hash(i, 1, seed) - 0.5f) * 1.2f, 0.015f + i * 0.002f, (Hash(i, 2, seed) - 0.5f) * 1.2f),
                    new Vector3(0.3f + Hash(i, 3, seed) * 0.5f, 0.03f, 0.3f + Hash(i, 4, seed) * 0.5f), moss);
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject Mushrooms(string id, int seed) => Prop(id, v =>
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3((Hash(i, 1, seed) - 0.5f) * 0.8f, 0f, (Hash(i, 2, seed) - 0.5f) * 0.8f);
                float h = 0.12f + Hash(i, 3, seed) * 0.2f;
                v.Box(p + Vector3.up * h * 0.5f, new Vector3(0.05f, h, 0.05f), P.clothWhite)
                 .Box(p + Vector3.up * (h + 0.03f), new Vector3(0.18f, 0.06f, 0.18f), P.glowPurple);
            }
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject Candles(string id, int seed) => Prop(id, v =>
        {
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = new Vector3((Hash(i, 1, seed) - 0.5f) * 0.6f, 0f, (Hash(i, 2, seed) - 0.5f) * 0.6f);
                float h = 0.1f + Hash(i, 3, seed) * 0.22f;
                v.Box(p + Vector3.up * h * 0.5f, new Vector3(0.07f, h, 0.07f), P.clothWhite)
                 .Box(p + Vector3.up * (h + 0.04f), new Vector3(0.04f, 0.06f, 0.04f), P.flameGold);
            }
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject Roots(string id, int seed) => Prop(id, v =>
        {
            for (int i = 0; i < 4; i++)
            {
                float a = Hash(i, 0, seed) * 360f;
                var q = Quaternion.Euler(0f, a, 0f);
                for (int k = 0; k < 3; k++)
                    v.Box(q * new Vector3(0f, 0.06f - k * 0.015f, 0.2f + k * 0.35f), new Vector3(0.14f - k * 0.03f, 0.1f, 0.4f), P.bark, new Vector3(0f, a + k * 12f, 0f));
            }
            v.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.4f, 0.24f, 0.4f), P.bark);
        });

        public static GameObject Bush(string id, int seed) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 0.25f, 0f), new Vector3(0.8f, 0.5f, 0.7f), P.leaves)
             .Box(new Vector3(0.2f, 0.5f, 0.1f), new Vector3(0.5f, 0.3f, 0.5f), P.leavesLight)
             .Box(new Vector3(-0.3f, 0.2f, -0.2f), new Vector3(0.4f, 0.36f, 0.4f), P.leavesLight);
        });

        public static GameObject Crate(string id) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 0.42f, 0f), new Vector3(0.84f, 0.84f, 0.84f), P.planks);
            foreach (float s in new[] { -1f, 1f })
            {
                v.Box(new Vector3(s * 0.4f, 0.42f, 0.4f), new Vector3(0.08f, 0.86f, 0.08f), P.leatherDark)
                 .Box(new Vector3(s * 0.4f, 0.42f, -0.4f), new Vector3(0.08f, 0.86f, 0.08f), P.leatherDark)
                 .Box(new Vector3(0f, 0.42f + s * 0.4f, 0.4f), new Vector3(0.86f, 0.08f, 0.08f), P.leatherDark)
                 .Box(new Vector3(0f, 0.42f + s * 0.4f, -0.4f), new Vector3(0.86f, 0.08f, 0.08f), P.leatherDark);
            }
            v.Box(new Vector3(0.1f, 1.0f, 0.05f), new Vector3(0.5f, 0.32f, 0.5f), P.planks, new Vector3(0f, 25f, 0f));
        }, true, new Vector3(0f, 0.5f, 0f), new Vector3(0.9f, 1f, 0.9f));

        public static GameObject Barrel(string id) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 0.48f, 0f), new Vector3(0.66f, 0.96f, 0.66f), P.planks)
             .Box(new Vector3(0f, 0.48f, 0f), new Vector3(0.66f, 0.96f, 0.66f), P.planks, new Vector3(0f, 45f, 0f))
             .Box(new Vector3(0f, 0.48f, 0f), new Vector3(0.74f, 0.7f, 0.74f), P.planks, new Vector3(0f, 22.5f, 0f));
            foreach (float y in new[] { 0.18f, 0.78f })
                v.Box(new Vector3(0f, y, 0f), new Vector3(0.76f, 0.06f, 0.76f), P.iron)
                 .Box(new Vector3(0f, y, 0f), new Vector3(0.76f, 0.06f, 0.76f), P.iron, new Vector3(0f, 45f, 0f));
            v.Box(new Vector3(0f, 0.965f, 0f), new Vector3(0.6f, 0.02f, 0.6f), P.leatherDark);
        }, true, new Vector3(0f, 0.5f, 0f), new Vector3(0.8f, 1f, 0.8f));

        public static GameObject BrokenPillar(string id, Material main, Material trim) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 0.2f, 0f), new Vector3(1.5f, 0.4f, 1.5f), trim)
             .Box(new Vector3(0f, 0.8f, 0f), new Vector3(1.1f, 0.9f, 1.1f), main)
             .Box(new Vector3(0.2f, 1.35f, 0.1f), new Vector3(0.7f, 0.3f, 0.6f), main, new Vector3(0f, 0f, 10f))
             .Box(new Vector3(-0.9f, 0.3f, 0.6f), new Vector3(1.0f, 0.55f, 0.55f), main, new Vector3(0f, 35f, 8f))
             .Box(new Vector3(0.9f, 0.12f, -0.6f), new Vector3(0.3f, 0.24f, 0.3f), main, new Vector3(0f, 20f, 0f));
        }, true, new Vector3(0f, 0.7f, 0f), new Vector3(1.4f, 1.4f, 1.4f));

        public static GameObject Tree(string id, int seed) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 1.4f, 0f), new Vector3(0.7f, 2.8f, 0.7f), P.bark)
             .Box(new Vector3(0.35f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 0.4f), P.bark)
             .Box(new Vector3(-0.3f, 0.2f, 0.3f), new Vector3(0.4f, 0.4f, 0.5f), P.bark)
             .Box(new Vector3(0f, 0.15f, -0.4f), new Vector3(0.35f, 0.3f, 0.5f), P.bark)
             .Box(new Vector3(0.5f, 2.3f, 0f), new Vector3(0.7f, 0.2f, 0.2f), P.bark, new Vector3(0f, 0f, 25f))
             .Box(new Vector3(0f, 3.05f, 0f), new Vector3(2.4f, 0.8f, 2.4f), P.leaves)
             .Box(new Vector3(0.3f, 3.55f, -0.2f), new Vector3(1.6f, 0.5f, 1.6f), P.leavesLight)
             .Box(new Vector3(-0.8f, 2.75f, 0.6f), new Vector3(1.0f, 0.6f, 1.0f), P.leavesLight)
             .Box(new Vector3(1.0f, 2.5f, -0.5f), new Vector3(0.5f, 0.9f, 0.4f), P.leaves);
        }, true, new Vector3(0f, 1.2f, 0f), new Vector3(0.9f, 2.4f, 0.9f));

        public static GameObject RuneSlab(string id) => Prop(id, v => v
            .Box(new Vector3(0f, 0.015f, 0f), new Vector3(1.8f, 0.03f, 1.8f), P.runeFloor, default, true), false, default, default, ShadowCastingMode.Off);

        // --- настенный (локальная +Z — от стены в комнату)
        public static GameObject Chains(string id) => Prop(id, v =>
        {
            foreach (float x in new[] { -0.35f, 0.35f })
            {
                v.Box(new Vector3(x, 3.5f, 0.06f), new Vector3(0.12f, 0.12f, 0.12f), P.iron);
                for (int i = 0; i < 9; i++)
                    v.Box(new Vector3(x, 3.35f - i * 0.15f, 0.08f), new Vector3(0.05f, 0.13f, 0.05f), P.iron, new Vector3(0f, i % 2 == 0 ? 0f : 90f, 0f));
                v.Box(new Vector3(x, 1.95f, 0.1f), new Vector3(0.18f, 0.12f, 0.1f), P.rust);
            }
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject IronBars(string id) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 1.2f, 0.02f), new Vector3(1.4f, 2.3f, 0.04f), P.shadow)
             .Box(new Vector3(0f, 2.38f, 0.1f), new Vector3(1.5f, 0.12f, 0.12f), P.iron)
             .Box(new Vector3(0f, 0.08f, 0.1f), new Vector3(1.5f, 0.12f, 0.12f), P.iron)
             .Box(new Vector3(0f, 1.3f, 0.1f), new Vector3(1.4f, 0.06f, 0.06f), P.iron);
            for (int i = 0; i < 6; i++)
                v.Box(new Vector3(-0.6f + i * 0.24f, 1.22f, 0.1f), new Vector3(0.06f, 2.3f, 0.06f), P.iron);
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject Banner(string id, Material cloth) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 3.55f, 0.08f), new Vector3(1.2f, 0.08f, 0.08f), P.iron)
             .Box(new Vector3(0f, 2.65f, 0.06f), new Vector3(0.9f, 1.8f, 0.03f), cloth)
             .Box(new Vector3(0f, 3.4f, 0.08f), new Vector3(0.9f, 0.06f, 0.01f), P.gold)
             .Box(new Vector3(0f, 2.75f, 0.08f), new Vector3(0.36f, 0.36f, 0.01f), P.gold, new Vector3(0f, 0f, 45f))
             .Box(new Vector3(0f, 2.75f, 0.085f), new Vector3(0.16f, 0.16f, 0.01f), cloth, new Vector3(0f, 0f, 45f))
             .Box(new Vector3(-0.3f, 1.65f, 0.06f), new Vector3(0.3f, 0.2f, 0.03f), cloth)
             .Box(new Vector3(0.3f, 1.65f, 0.06f), new Vector3(0.3f, 0.2f, 0.03f), cloth);
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject WallVines(string id, int seed) => Prop(id, v =>
        {
            for (int i = 0; i < 5; i++)
            {
                float x = -0.8f + i * 0.4f + (Hash(i, 0, seed) - 0.5f) * 0.2f;
                float len = 1.2f + Hash(i, 1, seed) * 2.4f;
                v.Box(new Vector3(x, 4f - len * 0.5f, 0.04f), new Vector3(0.18f, len, 0.06f), i % 2 == 0 ? P.leaves : P.leavesLight)
                 .Box(new Vector3(x + 0.08f, 4f - len + 0.12f, 0.06f), new Vector3(0.3f, 0.24f, 0.1f), P.leavesLight);
            }
        }, false, default, default, ShadowCastingMode.Off);

        // =====================================================================
        // Объекты уровня
        // =====================================================================
        /// <summary>Трон на трёхступенчатом помосте с жаровнями (смотрит в +Z).</summary>
        public static GameObject Throne(string id, Material stone, Material trim, Material glow, Material cloth, Color light)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.12f, -0.2f), new Vector3(3.6f, 0.24f, 3.2f), stone)
             .Box(new Vector3(0f, 0.36f, -0.45f), new Vector3(3.0f, 0.24f, 2.7f), stone)
             .Box(new Vector3(0f, 0.6f, -0.7f), new Vector3(2.4f, 0.24f, 2.2f), stone)
             .Box(new Vector3(0f, 0.25f, 1.41f), new Vector3(1.2f, 0.02f, 0.02f), trim)
             .Box(new Vector3(0f, 0.95f, -0.7f), new Vector3(1.0f, 0.46f, 0.8f), stone)
             .Box(new Vector3(0f, 1.2f, -0.65f), new Vector3(0.84f, 0.06f, 0.66f), cloth)
             .Box(new Vector3(0f, 2.0f, -1.05f), new Vector3(1.1f, 2.0f, 0.26f), stone)
             .Box(new Vector3(0f, 2.0f, -0.915f), new Vector3(0.6f, 1.5f, 0.02f), cloth)
             .Box(new Vector3(-0.5f, 1.35f, -0.65f), new Vector3(0.18f, 0.3f, 0.8f), stone)
             .Box(new Vector3(0.5f, 1.35f, -0.65f), new Vector3(0.18f, 0.3f, 0.8f), stone)
             .Box(new Vector3(-0.5f, 1.52f, -0.65f), new Vector3(0.2f, 0.05f, 0.84f), trim)
             .Box(new Vector3(0.5f, 1.52f, -0.65f), new Vector3(0.2f, 0.05f, 0.84f), trim)
             .Box(new Vector3(0f, 3.05f, -1.05f), new Vector3(1.3f, 0.12f, 0.3f), trim)
             .Box(new Vector3(-0.55f, 3.2f, -1.05f), new Vector3(0.12f, 0.3f, 0.12f), trim)
             .Box(new Vector3(0.55f, 3.2f, -1.05f), new Vector3(0.12f, 0.3f, 0.12f), trim)
             .Box(new Vector3(0f, 3.32f, -1.05f), new Vector3(0.22f, 0.3f, 0.22f), glow, new Vector3(0f, 45f, 0f));
            foreach (float s in new[] { -1f, 1f })
                v.Box(new Vector3(s * 1.35f, 0.95f, 0.2f), new Vector3(0.16f, 0.7f, 0.16f), P.iron)
                 .Box(new Vector3(s * 1.35f, 1.35f, 0.2f), new Vector3(0.5f, 0.14f, 0.5f), P.iron)
                 .Box(new Vector3(s * 1.35f, 1.55f, 0.2f), new Vector3(0.3f, 0.3f, 0.3f), glow)
                 .Box(new Vector3(s * 1.35f + 0.04f, 1.78f, 0.17f), new Vector3(0.16f, 0.2f, 0.16f), glow);
            v.Spawn("Prop_" + id, "Mesh", go.transform);
            foreach (float s in new[] { -1f, 1f })
            {
                var l = AddLight(go.transform, "Light", new Vector3(s * 1.35f, 2.2f, 0.6f), light, 5f, 9f);
                l.gameObject.AddComponent<TorchFlicker>();
            }
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.2f, -0.4f);
            col.size = new Vector3(3.4f, 2.4f, 2.8f);
            NotWalkable(go);
            return SavePrefab(go, $"{PropDir}/{id}.prefab");
        }

        /// <summary>Арка портала с рунами; возвращает рунный круг (вращается в Portal) для discRenderer.</summary>
        public static Renderer PortalParts(Transform t)
        {
            var arch = new VB();
            foreach (float s in new[] { -1f, 1f })
            {
                arch.Box(new Vector3(s * 1.75f, 0.2f, 0f), new Vector3(0.8f, 0.4f, 0.8f), P.blocks)
                    .Box(new Vector3(s * 1.75f, 1.75f, 0f), new Vector3(0.55f, 2.7f, 0.55f), P.blocks)
                    .Box(new Vector3(s * 1.75f, 1.75f, 0.28f), new Vector3(0.08f, 2.1f, 0.01f), P.glowPurple)
                    .Box(new Vector3(s * 1.75f, 1.75f, -0.28f), new Vector3(0.08f, 2.1f, 0.01f), P.glowPurple)
                    .Box(new Vector3(s * 1.75f, 3.2f, 0f), new Vector3(0.7f, 0.2f, 0.7f), P.blocks);
            }
            arch.Box(new Vector3(0f, 3.45f, 0f), new Vector3(4.3f, 0.45f, 0.7f), P.blocks)
                .Box(new Vector3(0f, 3.45f, 0.36f), new Vector3(0.4f, 0.3f, 0.02f), P.glowPurple)
                .Box(new Vector3(0f, 3.45f, -0.36f), new Vector3(0.4f, 0.3f, 0.02f), P.glowPurple)
                .Box(new Vector3(0f, 0.02f, 0f), new Vector3(4.2f, 0.04f, 1.2f), P.blocks)
                .Spawn("Obj_PortalArch", "Arch", t);
            return new VB().Box(new Vector3(0f, 0.045f, 0f), new Vector3(3.2f, 0.03f, 3.2f), P.runeFloor, default, true)
                .Spawn("Obj_PortalRunes", "Runes", t, default, ShadowCastingMode.Off);
        }

        /// <summary>Сундук: доски, железные полосы, золотой замок. Возвращает шарнир крышки.</summary>
        public static Transform ChestParts(Transform t)
        {
            new VB()
                .Box(new Vector3(0f, 0.3f, 0f), new Vector3(1.2f, 0.6f, 0.8f), P.planks)
                .Box(new Vector3(-0.45f, 0.3f, 0f), new Vector3(0.08f, 0.62f, 0.82f), P.iron)
                .Box(new Vector3(0.45f, 0.3f, 0f), new Vector3(0.08f, 0.62f, 0.82f), P.iron)
                .Box(new Vector3(0f, 0.04f, 0f), new Vector3(1.22f, 0.08f, 0.82f), P.iron)
                .Box(new Vector3(0f, 0.48f, 0.41f), new Vector3(0.18f, 0.2f, 0.04f), P.gold)
                .Box(new Vector3(0f, 0.45f, 0.43f), new Vector3(0.05f, 0.08f, 0.01f), P.shadow)
                .Spawn("Obj_ChestBase", "Base", t);
            var pivot = new GameObject("LidPivot").transform;
            pivot.SetParent(t, false);
            pivot.localPosition = new Vector3(0f, 0.6f, -0.4f);
            new VB()
                .Box(new Vector3(0f, 0.13f, 0.4f), new Vector3(1.24f, 0.26f, 0.84f), P.planks)
                .Box(new Vector3(-0.45f, 0.13f, 0.4f), new Vector3(0.08f, 0.28f, 0.86f), P.iron)
                .Box(new Vector3(0.45f, 0.13f, 0.4f), new Vector3(0.08f, 0.28f, 0.86f), P.iron)
                .Box(new Vector3(0f, 0.27f, 0.4f), new Vector3(0.6f, 0.03f, 0.5f), P.gold)
                .Spawn("Obj_ChestLid", "Lid", pivot);
            return pivot;
        }

        public static Renderer CoinParts(Transform t) => new VB()
            .Box(Vector3.zero, new Vector3(0.36f, 0.36f, 0.07f), P.gold)
            .Box(Vector3.zero, new Vector3(0.2f, 0.2f, 0.09f), P.gold, new Vector3(0f, 0f, 45f))
            .Spawn("Obj_Coin", "Coin", t, default, ShadowCastingMode.Off);

        public static void PedestalParts(Transform t) => new VB()
            .Box(new Vector3(0f, 0.08f, 0f), new Vector3(1.0f, 0.16f, 1.0f), P.blocks)
            .Box(new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 0.8f, 0.7f), P.blocks)
            .Box(new Vector3(0f, 0.97f, 0f), new Vector3(0.9f, 0.08f, 0.9f), P.blocks)
            .Box(new Vector3(0f, 1.02f, 0f), new Vector3(0.6f, 0.03f, 0.6f), P.clothRed)
            .Box(new Vector3(0f, 0.95f, 0.455f), new Vector3(0.5f, 0.03f, 0.01f), P.gold)
            .Spawn("Obj_Pedestal", "Mesh", t);
    }
}
