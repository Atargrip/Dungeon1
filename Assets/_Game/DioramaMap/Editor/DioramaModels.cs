using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.Diorama.EditorTools.DioramaKit;

namespace DungeonJam.Diorama.EditorTools
{
    /// <summary>
    /// Палитра и префабы всех воксельных построек и пропсов для карты-диорамы (деревня, причал, маяк, мельница,
    /// рынок, руины, пещера с кристаллами, заснеженные горы). Все ассеты складываются в Assets/_Game/DioramaMap.
    /// </summary>
    public static class DioramaModels
    {
        public class Pal
        {
            public Material grass, grassLush, grassMeadow, path, cobble, cobbleMoss, paving, dirt, dirtBand, stone, bedrock;
            public Material waterBay, waterRiver, waterfall, foam, caveWater, caveWaterfall, snow, mountainStone, redClay, ice;
            public Material caveFloor, caveFloorDamp, caveMoss, caveRock, caveRockWet, caveRockMoss;
            public Material planks, planksDark, bark, birchBark, leaves, leavesLight, pine, pineDark, blossomPink, blossomLight;
            public Material plaster, thatch, roofRed, roofBlue, roofBrown, stoneBrick, stoneBrickMoss, redBrick;
            public Material iron, gold, wheat, pumpkin, wool, blackWool, glassGlow, runeTrim;
            public Material clothRed, clothYellow, clothTeal, clothGreen, clothBlue, clothWhite;
            public Material crystalPurple, crystalCyan, shroomPink, shroomTeal, flameOrange, flameGold;
        }

        public class Kit
        {
            public Pal p;
            public GameObject cottageRed, cottageThatch, cottageBlue;
            public GameObject marketRed, marketYellow, marketTeal, marketGreen;
            public GameObject fountain, bench, well, lamp, fence, crate, barrel, cart, hayBale;
            public GameObject pierDock, rowboat, lighthouse, watermill, waterwheel, forge, sheep;
            public GameObject wheatPatch, pumpkinPatch, gatehouse, ruinedArch, brokenPillar, chest, brazier, bannerRed, bannerBlue;
            public GameObject oakA, oakB, birch, cherryBlossom, pineA, pineB, snowPineA, snowPineB;
            public GameObject bush, rockMeadow, rockSnow, tallGrass, flowerPatch, stump;
            public GameObject cavePortalArch, caveOverhang, crystalPurple, crystalCyan, shroomPink, shroomTeal;
            public GameObject stalagmite, mineSupport, mineRails, caveLamp;
            public GameObject rampart, watchtower, summitShrine, torchPost;
            public GameObject windmill, weathervane, bridgeBarricade;
        }

        public static Pal CreatePalette()
        {
            EnsureDirs();
            var p = new Pal();

            p.grass = MatN("D_Grass", GrassTex("D_Grass", 101, Hex("4e842c"), Hex("639d36"), Hex("79b543"), Hex("f4f1e0"), 0.006f), 0.08f);
            p.grassLush = MatN("D_GrassLush", GrassTex("D_GrassLush", 103, Hex("3c7225"), Hex("518d30"), Hex("68a83e"), Hex("f3d85b"), 0.01f), 0.08f);
            p.grassMeadow = MatN("D_GrassMeadow", GrassTex("D_GrassMeadow", 105, Hex("639932"), Hex("7cb33d"), Hex("9ac94d"), Hex("f25f4c"), 0.02f), 0.08f);
            p.path = MatN("D_Path", SoilTex("D_Path", 107, Hex("7f603c"), Hex("98764c"), Hex("b28f61")), 0.08f);
            p.cobble = MatN("D_Cobble", CobbleTex("D_Cobble", 109, Hex("8a8b82"), Hex("484944")), 0.16f);
            p.cobbleMoss = MatN("D_CobbleMoss", CobbleTex("D_CobbleMoss", 111, Hex("7d8274"), Hex("3f4338"), Hex("4e7e32"), 0.45f), 0.14f);
            p.paving = MatN("D_Paving", CobbleTex("D_Paving", 113, Hex("9c988c"), Hex("545149")), 0.22f);
            p.dirt = MatN("D_Dirt", SoilTex("D_Dirt", 115, Hex("5a3d25"), Hex("704d30"), Hex("855e3c")), 0.06f);
            p.dirtBand = MatN("D_DirtBand", SoilTex("D_DirtBand", 117, Hex("4f5d29"), Hex("654a2c"), Hex("785835")), 0.06f);
            p.stone = MatN("D_Stone", RockTex("D_Stone", 119, 64, Hex("56595b"), Hex("6a6d70"), Hex("808387"), Hex("625b54"), false, false, null, 0f, out _), 0.14f);
            p.bedrock = MatN("D_Bedrock", RockTex("D_Bedrock", 121, 64, Hex("34363a"), Hex("434549"), Hex("52555a"), Hex("403c3a"), false, false, null, 0f, out _), 0.1f);

            p.waterBay = WaterMat("D_WaterBay", Tex("D_WaterBay", 32, (x, y) =>
            {
                bool r = (x * 2 + y) % 13 == 0 && Hash(x, y, 131) < 0.65f;
                return Jitter(r ? Hex("5ec5d6") : Hex("267e96"), Hash(x, y, 132), 0.05f);
            }), new Color(0.03f, 0.14f, 0.2f), 0.85f, 0.88f);

            p.waterRiver = WaterMat("D_WaterRiver", Tex("D_WaterRiver", 32, (x, y) =>
            {
                bool r = (x + y * 2) % 11 == 0 && Hash(x, y, 133) < 0.7f;
                return Jitter(r ? Hex("7fd8e8") : Hex("2f8ea8"), Hash(x, y, 134), 0.05f);
            }), new Color(0.04f, 0.16f, 0.22f), 0.85f, 0.88f);

            p.waterfall = WaterMat("D_Waterfall", Tex("D_Waterfall", 32, (x, y) =>
            {
                bool s = Hash(x / 2, y / 6, 135) < 0.35f;
                return Jitter(s ? Hex("d7f5fc") : Hex("4ca8ca"), Hash(x, y, 136), 0.05f);
            }), new Color(0.1f, 0.25f, 0.34f), 0.82f, 0.9f);

            p.foam = Mat("D_Foam", Tex("D_Foam", 16, (x, y) =>
                Jitter(Hash(x, y, 137) < 0.45f ? Hex("ffffff") : Hex("d8f0f7"), Hash(x, y, 138), 0.04f)), 0.35f, 0f, new Color(0.08f, 0.12f, 0.14f));

            p.caveWater = WaterMat("D_CaveWater", Tex("D_CaveWater", 32, (x, y) =>
            {
                bool r = (x * 2 + y) % 9 == 0 && Hash(x, y, 139) < 0.65f;
                return Jitter(r ? Hex("7cfcf0") : Hex("1d7580"), Hash(x, y, 140), 0.05f);
            }), new Color(0.05f, 0.26f, 0.32f), 0.88f, 0.9f);

            p.caveWaterfall = WaterMat("D_CaveWaterfall", Tex("D_CaveWaterfall", 32, (x, y) =>
            {
                bool s = Hash(x / 2, y / 6, 141) < 0.35f;
                return Jitter(s ? Hex("b6fff6") : Hex("2f9ba4"), Hash(x, y, 142), 0.05f);
            }), new Color(0.1f, 0.55f, 0.62f), 0.85f, 0.9f);

            p.snow = MatN("D_Snow", SoilTex("D_Snow", 145, Hex("d7e4ef"), Hex("ebf2f8"), Hex("ffffff")), 0.28f);
            p.mountainStone = MatN("D_MountainStone", RockTex("D_MountainStone", 147, 64, Hex("5b5e66"), Hex("71747c"), Hex("898d96"), Hex("6a6560"), false, false, null, 0f, out _), 0.16f);
            p.redClay = MatN("D_RedClay", SoilTex("D_RedClay", 149, Hex("633124"), Hex("7a4230"), Hex("94543d")), 0.08f);
            p.ice = Mat("D_Ice", Tex("D_Ice", 16, (x, y) =>
                Jitter(Hash(x / 2, y / 2, 151) < 0.35f ? Hex("ccebf8") : Hex("8ec8e4"), Hash(x, y, 152), 0.05f)), 0.85f, 0f, new Color(0.06f, 0.14f, 0.2f));

            p.caveFloor = MatN("D_CaveFloor", CobbleTex("D_CaveFloor", 155, Hex("30333c"), Hex("1c1e24")), 0.22f);
            p.caveFloorDamp = MatN("D_CaveFloorDamp", CobbleTex("D_CaveFloorDamp", 157, Hex("2a363d"), Hex("172024"), Hex("245952"), 0.25f), 0.48f);
            p.caveMoss = MatN("D_CaveMoss", GrassTex("D_CaveMoss", 159, Hex("1c3a35"), Hex("2c5a4f"), Hex("3f7c66")), 0.18f);

            var caveRockGlow = default(Texture2D);
            var oreCols = new[] { Hex("b66cff"), Hex("5ef5ea") };
            p.caveRock = MatN("D_CaveRock", RockTex("D_CaveRock", 161, 128, Hex("15161c"), Hex("20222b"), Hex("2c2f3a"), Hex("242022"), false, false, oreCols, 0.0045f, out caveRockGlow), 0.15f, 1.2f, new Color(1.1f, 1.1f, 1.1f), caveRockGlow);
            p.caveRockWet = MatN("D_CaveRockWet", RockTex("D_CaveRockWet", 163, 128, Hex("131a20"), Hex("1d2730"), Hex("28343e"), Hex("183236"), true, false, null, 0f, out _), 0.48f, 1.2f);
            p.caveRockMoss = MatN("D_CaveRockMoss", RockTex("D_CaveRockMoss", 165, 128, Hex("181a1f"), Hex("23272e"), Hex("2f333a"), Hex("262e23"), false, true, null, 0f, out _), 0.18f, 1.2f);

            p.planks = MatN("D_Planks", PlanksTex("D_Planks", 171, 64, 8, Hex("8a5d34"), Hex("452b15")), 0.12f);
            p.planksDark = MatN("D_PlanksDark", PlanksTex("D_PlanksDark", 173, 64, 8, Hex("634123"), Hex("321f10")), 0.12f);
            p.bark = MatN("D_Bark", PlanksTex("D_Bark", 175, 32, 6, Hex("563a24"), Hex("2e1e12"), false), 0.08f);
            p.birchBark = Mat("D_BirchBark", Tex("D_BirchBark", 16, (x, y) =>
            {
                bool mark = y % 4 == 1 && Hash(x / 3, y, 177) < 0.35f;
                return Jitter(mark ? Hex("2b2c2a") : Hex("e7e3d6"), Hash(x, y, 178), 0.05f);
            }), 0.1f);
            p.leaves = MatN("D_Leaves", GrassTex("D_Leaves", 181, Hex("274f1e"), Hex("3a7028"), Hex("539134")), 0.1f);
            p.leavesLight = MatN("D_LeavesLight", GrassTex("D_LeavesLight", 183, Hex("3c6f27"), Hex("599535"), Hex("79b546")), 0.1f);
            p.pine = MatN("D_Pine", GrassTex("D_Pine", 185, Hex("183322"), Hex("244a31"), Hex("316140")), 0.1f);
            p.pineDark = MatN("D_PineDark", GrassTex("D_PineDark", 187, Hex("112418"), Hex("193624"), Hex("244a32")), 0.1f);
            p.blossomPink = MatN("D_BlossomPink", GrassTex("D_BlossomPink", 189, Hex("c85c87"), Hex("e37aa4"), Hex("f5a3c3")), 0.12f);
            p.blossomLight = MatN("D_BlossomLight", GrassTex("D_BlossomLight", 191, Hex("e37aa4"), Hex("f5a3c3"), Hex("ffd2e5")), 0.12f);

            p.plaster = MatN("D_Plaster", SoilTex("D_Plaster", 193, Hex("d7cab0"), Hex("e4dac2"), Hex("f0e8d4")), 0.08f);
            p.thatch = MatN("D_Thatch", PlanksTex("D_Thatch", 195, 32, 6, Hex("cfa246"), Hex("8e6b27"), true), 0.06f);
            p.roofRed = MatN("D_RoofRed", CobbleTex("D_RoofRed", 197, Hex("9e3d2b"), Hex("612217")), 0.16f);
            p.roofBlue = MatN("D_RoofBlue", CobbleTex("D_RoofBlue", 199, Hex("3e5a7d"), Hex("223248")), 0.16f);
            p.roofBrown = MatN("D_RoofBrown", CobbleTex("D_RoofBrown", 201, Hex("73442a"), Hex("442516")), 0.14f);
            p.stoneBrick = MatN("D_StoneBrick", CobbleTex("D_StoneBrick", 203, Hex("797d7a"), Hex("3e4240")), 0.16f);
            p.stoneBrickMoss = MatN("D_StoneBrickMoss", CobbleTex("D_StoneBrickMoss", 205, Hex("737a6f"), Hex("394035"), Hex("45762e"), 0.4f), 0.14f);
            p.redBrick = MatN("D_RedBrick", CobbleTex("D_RedBrick", 207, Hex("8a4434"), Hex("4a231b")), 0.12f);

            p.iron = Mat("D_Iron", Tex("D_Iron", 16, (x, y) => Jitter(x == 0 || y == 0 ? Hex("303338") : Hex("4c5159"), Hash(x, y, 211), 0.08f)), 0.45f, 0.6f);
            p.gold = Mat("D_Gold", Tex("D_Gold", 16, (x, y) => Jitter(Hex("d4aa2f"), Hash(x, y, 213), 0.08f)), 0.65f, 0.85f, Hex("241803"));
            p.wheat = Mat("D_Wheat", Tex("D_Wheat", 16, (x, y) => Jitter(y > 10 ? Hex("eccb63") : Hex("c79e3e"), Hash(x, y, 215), 0.08f)), 0.08f);
            p.pumpkin = Mat("D_Pumpkin", Tex("D_Pumpkin", 16, (x, y) => Jitter(x % 4 == 0 ? Hex("b55218") : Hex("e87b23"), Hash(x, y, 217), 0.05f)), 0.18f);
            p.wool = Mat("D_Wool", Tex("D_Wool", 16, (x, y) => Jitter(Hex("ecebe4"), Hash(x, y, 219), 0.06f)), 0.05f);
            p.blackWool = Mat("D_BlackWool", Tex("D_BlackWool", 16, (x, y) => Jitter(Hex("2d2b30"), Hash(x, y, 221), 0.08f)), 0.05f);
            p.glassGlow = Glow("D_GlassGlow", Hex("ffe094"), new Color(1.9f, 1.3f, 0.45f));
            p.runeTrim = Glow("D_RuneTrim", Hex("e3b956"), new Color(1.5f, 1.0f, 0.35f));

            p.clothRed = Mat("D_ClothRed", Tex("D_ClothRed", 16, (x, y) => Jitter(Hex("b52b2b"), Hash(x, y, 225), 0.06f)), 0.08f);
            p.clothYellow = Mat("D_ClothYellow", Tex("D_ClothYellow", 16, (x, y) => Jitter(Hex("e0b22e"), Hash(x, y, 227), 0.06f)), 0.08f);
            p.clothTeal = Mat("D_ClothTeal", Tex("D_ClothTeal", 16, (x, y) => Jitter(Hex("28878a"), Hash(x, y, 229), 0.06f)), 0.08f);
            p.clothGreen = Mat("D_ClothGreen", Tex("D_ClothGreen", 16, (x, y) => Jitter(Hex("398038"), Hash(x, y, 231), 0.06f)), 0.08f);
            p.clothBlue = Mat("D_ClothBlue", Tex("D_ClothBlue", 16, (x, y) => Jitter(Hex("355ea3"), Hash(x, y, 233), 0.06f)), 0.08f);
            p.clothWhite = Mat("D_ClothWhite", Tex("D_ClothWhite", 16, (x, y) => Jitter(Hex("ebe5d5"), Hash(x, y, 235), 0.05f)), 0.08f);

            p.crystalPurple = Glow("D_CrystalPurple", Hex("8f3dff"), new Color(1.1f, 0.28f, 2.0f));
            p.crystalCyan = Glow("D_CrystalCyan", Hex("24d8f2"), new Color(0.18f, 1.15f, 1.75f));
            p.shroomPink = Glow("D_ShroomPink", Hex("eb4fd0"), new Color(1.35f, 0.25f, 1.15f));
            p.shroomTeal = Glow("D_ShroomTeal", Hex("2be6c4"), new Color(0.18f, 1.25f, 1.05f));
            p.flameOrange = Glow("D_FlameOrange", Hex("ffad42"), new Color(4.0f, 1.7f, 0.35f));
            p.flameGold = Glow("D_FlameGold", Hex("ffd66b"), new Color(4.2f, 2.9f, 0.8f));

            return p;
        }

        private static string PartDir => $"{PrefabDir}/Parts";

        private static GameObject SavePart(GameObject go, string id) => SavePrefab(go, $"{PartDir}/{id}.prefab");

        private static void AddBoxCol(GameObject go, Vector3 center, Vector3 size, int layer = 0)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            if (layer != 0) go.layer = layer;
        }

        public static Kit BuildKit(Pal p)
        {
            var k = new Kit { p = p };

            k.cottageRed = Cottage("D_Cottage_Red", 301, p.roofRed, p);
            k.cottageThatch = Cottage("D_Cottage_Thatch", 302, p.thatch, p);
            k.cottageBlue = Cottage("D_Cottage_Blue", 303, p.roofBlue, p);

            k.marketRed = MarketStall("D_Market_Red", p.clothRed, p);
            k.marketYellow = MarketStall("D_Market_Yellow", p.clothYellow, p);
            k.marketTeal = MarketStall("D_Market_Teal", p.clothTeal, p);
            k.marketGreen = MarketStall("D_Market_Green", p.clothGreen, p);

            k.fountain = Fountain("D_Fountain", p);
            k.bench = Bench("D_Bench", p);
            k.well = Well("D_Well", p);
            k.lamp = Lamp("D_Lamp", p);
            k.fence = Fence("D_Fence", p);
            k.crate = Crate("D_Crate", p);
            k.barrel = Barrel("D_Barrel", p);
            k.cart = Cart("D_Cart", p);
            k.hayBale = HayBale("D_HayBale", p);

            k.pierDock = PierDock("D_PierDock", p);
            k.rowboat = Rowboat("D_Rowboat", p);
            k.lighthouse = Lighthouse("D_Lighthouse", p);
            (k.watermill, k.waterwheel) = Watermill("D_Watermill", p);
            k.weathervane = Weathervane("D_Weathervane", p);
            k.windmill = Windmill("D_Windmill", k.weathervane, p);
            k.bridgeBarricade = BridgeBarricade("D_BridgeBarricade", p);
            k.forge = BlacksmithForge("D_Forge", p);
            k.sheep = Sheep("D_Sheep", p);

            k.wheatPatch = WheatPatch("D_WheatPatch", p);
            k.pumpkinPatch = PumpkinPatch("D_PumpkinPatch", p);
            k.gatehouse = Gatehouse("D_Gatehouse", p);
            k.ruinedArch = RuinedArch("D_RuinedArch", p);
            k.brokenPillar = BrokenPillar("D_BrokenPillar", p);
            k.chest = Chest("D_Chest", p);
            k.brazier = Brazier("D_Brazier", p);
            k.bannerRed = Banner("D_Banner_Red", p.clothRed, p);
            k.bannerBlue = Banner("D_Banner_Blue", p.clothBlue, p);

            k.oakA = Tree("D_Oak_A", 311, p.bark, p.leaves, p.leavesLight, false, false, p);
            k.oakB = Tree("D_Oak_B", 312, p.bark, p.leavesLight, p.leaves, false, false, p);
            k.birch = Tree("D_Birch", 313, p.birchBark, p.leavesLight, p.grassMeadow, false, false, p);
            k.cherryBlossom = Tree("D_CherryBlossom", 314, p.bark, p.blossomPink, p.blossomLight, false, false, p);
            k.pineA = Tree("D_Pine_A", 315, p.bark, p.pine, p.pineDark, true, false, p);
            k.pineB = Tree("D_Pine_B", 316, p.bark, p.pineDark, p.pine, true, false, p);
            k.snowPineA = Tree("D_SnowPine_A", 317, p.bark, p.pine, p.snow, true, true, p);
            k.snowPineB = Tree("D_SnowPine_B", 318, p.bark, p.pineDark, p.snow, true, true, p);

            k.bush = Bush("D_Bush", p);
            k.rockMeadow = Rock("D_Rock_Meadow", 321, p.stone, p.grass, p);
            k.rockSnow = Rock("D_Rock_Snow", 322, p.mountainStone, p.snow, p);
            k.tallGrass = TallGrass("D_TallGrass", 323, p);
            k.flowerPatch = FlowerPatch("D_FlowerPatch", 324, p);
            k.stump = Stump("D_Stump", p);

            k.cavePortalArch = CavePortalArch("D_CavePortalArch", p);
            k.caveOverhang = CaveOverhang("D_CaveOverhang", p);
            k.crystalPurple = Crystal("D_Crystal_Purple", 331, p.crystalPurple, new Color(0.76f, 0.38f, 1f), p);
            k.crystalCyan = Crystal("D_Crystal_Cyan", 332, p.crystalCyan, new Color(0.35f, 0.88f, 1f), p);
            k.shroomPink = Shrooms("D_Shrooms_Pink", 333, p.shroomPink, new Color(1f, 0.45f, 0.92f), p);
            k.shroomTeal = Shrooms("D_Shrooms_Teal", 334, p.shroomTeal, new Color(0.32f, 0.95f, 0.88f), p);
            k.stalagmite = Stalagmite("D_Stalagmite", 335, p);
            k.mineSupport = MineSupport("D_MineSupport", p);
            k.mineRails = MineRails("D_MineRails", p);
            k.caveLamp = TorchPost("D_CaveLamp", p.flameOrange, new Color(1f, 0.65f, 0.35f), p);

            k.rampart = Rampart("D_Rampart", p);
            k.watchtower = Watchtower("D_Watchtower", p);
            k.summitShrine = SummitShrine("D_SummitShrine", p);
            k.torchPost = TorchPost("D_TorchPost", p.flameGold, new Color(1f, 0.78f, 0.45f), p);

            return k;
        }

        // ---------------- Постройки деревни и порта ----------------
        private static GameObject Cottage(string id, int seed, Material roof, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            const float hw = 2.4f;
            lo.Box(new Vector3(0f, 0.25f, 0f), new Vector3(hw * 2f + 0.3f, 0.5f, hw * 2f + 0.3f), p.stoneBrick)
              .Box(new Vector3(0f, 1.15f, 0f), new Vector3(hw * 2f, 1.3f, hw * 2f), p.plaster);
            // Дверь и крыльцо на −Z
            lo.Box(new Vector3(0.6f, 1.05f, -hw - 0.03f), new Vector3(0.9f, 1.4f, 0.06f), p.planks)
              .Box(new Vector3(0.95f, 1.05f, -hw - 0.07f), new Vector3(0.08f, 0.08f, 0.04f), p.gold)
              .Box(new Vector3(0.6f, 0.1f, -hw - 0.45f), new Vector3(1.4f, 0.2f, 0.7f), p.cobble);
            // Окна и кашпо
            lo.Box(new Vector3(-1.2f, 1.2f, -hw - 0.03f), new Vector3(0.75f, 0.58f, 0.05f), p.glassGlow)
              .Box(new Vector3(-1.2f, 0.85f, -hw - 0.12f), new Vector3(0.85f, 0.12f, 0.2f), p.planksDark)
              .Box(new Vector3(-1.2f, 0.94f, -hw - 0.14f), new Vector3(0.65f, 0.1f, 0.12f), p.clothRed)
              .Box(new Vector3(hw + 0.03f, 1.2f, 0.4f), new Vector3(0.05f, 0.58f, 0.75f), p.glassGlow)
              .Box(new Vector3(-hw - 0.03f, 1.2f, 0.4f), new Vector3(0.05f, 0.58f, 0.75f), p.glassGlow);
            foreach (float x in new[] { -hw, hw })
                foreach (float z in new[] { -hw, hw })
                    lo.Box(new Vector3(x, 1.15f, z), new Vector3(0.24f, 1.3f, 0.24f), p.planksDark);

            var up = new VB();
            up.Box(new Vector3(0f, 2.4f, 0f), new Vector3(hw * 2f, 1.2f, hw * 2f), p.plaster)
              .Box(new Vector3(0f, 1.78f, 0f), new Vector3(hw * 2f + 0.1f, 0.16f, hw * 2f + 0.1f), p.planksDark)
              .Box(new Vector3(0f, 2.45f, -hw - 0.03f), new Vector3(0.62f, 0.52f, 0.05f), p.glassGlow);
            foreach (float x in new[] { -hw, hw })
                foreach (float z in new[] { -hw, hw })
                    up.Box(new Vector3(x, 2.4f, z), new Vector3(0.24f, 1.2f, 0.24f), p.planksDark);
            up.Box(new Vector3(-1.1f, 2.4f, -hw - 0.03f), new Vector3(0.14f, 1.35f, 0.05f), p.planksDark, new Vector3(0f, 0f, 35f))
              .Box(new Vector3(1.1f, 2.4f, -hw - 0.03f), new Vector3(0.14f, 1.35f, 0.05f), p.planksDark, new Vector3(0f, 0f, -35f));

            for (int i = 0; i < 6; i++)
            {
                float depth = hw * 2f + 0.95f - i * 0.95f;
                if (depth <= 0.25f) break;
                up.Box(new Vector3(0f, 3.12f + i * 0.42f, 0f), new Vector3(hw * 2f + 0.85f, 0.44f, depth), roof, default, false, seed + i);
            }
            up.Box(new Vector3(0f, 5.25f, 0f), new Vector3(hw * 2f + 0.95f, 0.16f, 0.32f), p.planksDark)
              .Box(new Vector3(1.4f, 4.45f, 0.8f), new Vector3(0.65f, 1.8f, 0.65f), p.redBrick)
              .Box(new Vector3(1.4f, 5.4f, 0.8f), new Vector3(0.78f, 0.14f, 0.78f), p.stoneBrick);

            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            AddLight(go.transform, "WindowLight", new Vector3(0f, 1.4f, -hw - 0.9f), new Color(1f, 0.82f, 0.48f), 2.4f, 6.5f);
            AddBoxCol(go, new Vector3(0f, 1.6f, 0f), new Vector3(hw * 2f + 0.3f, 3.2f, hw * 2f + 0.3f));
            return SavePart(go, id);
        }

        private static GameObject MarketStall(string id, Material awning, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.5f, 0f), new Vector3(2.2f, 1.0f, 1.0f), p.planks)
              .Box(new Vector3(0f, 1.04f, -0.05f), new Vector3(2.35f, 0.08f, 1.15f), p.planksDark);
            Material[] goods = { p.clothRed, p.clothYellow, p.wheat, p.clothTeal };
            for (int i = 0; i < 4; i++)
                lo.Box(new Vector3(-0.75f + i * 0.5f, 1.22f, -0.15f), new Vector3(0.28f, 0.24f, 0.28f), goods[i]);
            var up = new VB();
            foreach (float x in new[] { -1.05f, 1.05f })
                up.Box(new Vector3(x, 1.6f, 0.35f), new Vector3(0.14f, 2.2f, 0.14f), p.bark);
            for (int i = 0; i < 6; i++)
                up.Box(new Vector3(-0.95f + i * 0.38f, 2.65f, -0.1f), new Vector3(0.38f, 0.09f, 1.65f),
                    i % 2 == 0 ? awning : p.clothWhite, new Vector3(-14f, 0f, 0f));
            up.Box(new Vector3(1.1f, 2.1f, -0.55f), new Vector3(0.22f, 0.28f, 0.22f), p.flameGold);

            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            AddLight(go.transform, "Lantern", new Vector3(1.1f, 2.1f, -0.7f), new Color(1f, 0.85f, 0.5f), 2.5f, 6f);
            AddBoxCol(go, new Vector3(0f, 0.7f, 0.1f), new Vector3(2.3f, 1.4f, 1.3f));
            return SavePart(go, id);
        }

        private static GameObject Fountain(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.12f, 0f), new Vector3(4.2f, 0.24f, 4.2f), p.cobble)
             .Box(new Vector3(0f, 0.48f, 0f), new Vector3(3.2f, 0.52f, 3.2f), p.stoneBrick)
             .Box(new Vector3(0f, 0.65f, 0f), new Vector3(2.5f, 0.22f, 2.5f), p.waterRiver)
             .Box(new Vector3(0f, 1.15f, 0f), new Vector3(0.75f, 1.2f, 0.75f), p.stoneBrick)
             .Box(new Vector3(0f, 1.8f, 0f), new Vector3(1.35f, 0.2f, 1.35f), p.stoneBrick)
             .Box(new Vector3(0f, 2.1f, 0f), new Vector3(0.45f, 0.45f, 0.45f), p.caveWater)
             .Box(new Vector3(0f, 1.45f, 0f), new Vector3(0.32f, 1.25f, 0.32f), p.foam);
            v.Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.8f, 0f), new Vector3(3.3f, 1.6f, 3.3f));
            return SavePart(go, id);
        }

        private static GameObject Bench(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(-0.6f, 0.25f, 0f), new Vector3(0.14f, 0.5f, 0.45f), p.bark)
                .Box(new Vector3(0.6f, 0.25f, 0f), new Vector3(0.14f, 0.5f, 0.45f), p.bark)
                .Box(new Vector3(0f, 0.52f, 0f), new Vector3(1.5f, 0.1f, 0.5f), p.planks)
                .Box(new Vector3(0f, 0.85f, 0.2f), new Vector3(1.5f, 0.35f, 0.08f), p.planks)
                .Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.9f, 0.55f));
            return SavePart(go, id);
        }

        private static GameObject PierDock(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            // Главный настил (вдоль -Z от берега к воде) + Г-образное ответвление
            v.Box(new Vector3(0f, 0.45f, -2.5f), new Vector3(3.4f, 0.24f, 7.2f), p.planks)
             .Box(new Vector3(2.2f, 0.45f, -4.4f), new Vector3(4.0f, 0.24f, 3.0f), p.planks);
            // Сваи
            float[] px = { -1.4f, 1.4f, -1.4f, 1.4f, 3.9f, 3.9f };
            float[] pz = { 0.4f, 0.4f, -5.6f, -5.6f, -3.1f, -5.6f };
            for (int i = 0; i < px.Length; i++)
                v.Box(new Vector3(px[i], -0.6f, pz[i]), new Vector3(0.3f, 2.8f, 0.3f), p.bark);
            // Перила сзади и тумбы
            v.Box(new Vector3(-1.55f, 1.0f, -2.5f), new Vector3(0.12f, 0.12f, 6.8f), p.planksDark)
             .Box(new Vector3(2.2f, 1.0f, -5.75f), new Vector3(3.8f, 0.12f, 0.12f), p.planksDark);
            // Фонарь на краю причала
            v.Box(new Vector3(3.9f, 2.0f, -3.1f), new Vector3(0.14f, 2.2f, 0.14f), p.iron)
             .Box(new Vector3(3.9f, 2.8f, -2.75f), new Vector3(0.24f, 0.28f, 0.24f), p.flameGold);
            v.Spawn(id, "Mesh", go.transform);
            AddLight(go.transform, "PierLight", new Vector3(3.9f, 2.8f, -2.5f), new Color(1f, 0.8f, 0.45f), 3.2f, 8f, true);
            AddBoxCol(go, new Vector3(0f, 0.4f, -2.5f), new Vector3(3.4f, 0.3f, 7.2f), 8);
            var ext = go.AddComponent<BoxCollider>();
            ext.center = new Vector3(2.2f, 0.4f, -4.4f);
            ext.size = new Vector3(4.0f, 0.3f, 3.0f);
            return SavePart(go, id);
        }

        private static GameObject Rowboat(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.12f, 0f), new Vector3(1.3f, 0.16f, 2.8f), p.planksDark)
                .Box(new Vector3(-0.6f, 0.38f, 0f), new Vector3(0.14f, 0.45f, 2.7f), p.planks)
                .Box(new Vector3(0.6f, 0.38f, 0f), new Vector3(0.14f, 0.45f, 2.7f), p.planks)
                .Box(new Vector3(0f, 0.38f, -1.32f), new Vector3(1.1f, 0.45f, 0.16f), p.planks)
                .Box(new Vector3(0f, 0.38f, 1.32f), new Vector3(1.1f, 0.45f, 0.16f), p.planks)
                .Box(new Vector3(0f, 0.35f, 0f), new Vector3(1.1f, 0.1f, 0.35f), p.planksDark)
                .Spawn(id, "Mesh", go.transform);
            var fx = go.AddComponent<DioramaVisualFx>();
            fx.mode = DioramaVisualFx.Mode.Bob;
            fx.axis = Vector3.up;
            fx.speed = 1.8f;
            fx.amplitude = 0.06f;
            return SavePart(go, id);
        }

        private static GameObject Lighthouse(string id, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.3f, 0f), new Vector3(3.6f, 0.6f, 3.6f), p.stoneBrick)
              .Box(new Vector3(0f, 1.6f, 0f), new Vector3(2.9f, 2.0f, 2.9f), p.stoneBrick)
              .Box(new Vector3(0f, 1.1f, -1.48f), new Vector3(0.9f, 1.4f, 0.08f), p.planksDark);

            var up = new VB();
            up.Box(new Vector3(0f, 3.3f, 0f), new Vector3(2.6f, 1.4f, 2.6f), p.redBrick)
              .Box(new Vector3(0f, 4.7f, 0f), new Vector3(2.4f, 1.4f, 2.4f), p.clothWhite)
              .Box(new Vector3(0f, 6.0f, 0f), new Vector3(2.2f, 1.2f, 2.2f), p.redBrick)
              .Box(new Vector3(0f, 6.75f, 0f), new Vector3(2.7f, 0.3f, 2.7f), p.stoneBrick)
              .Box(new Vector3(0f, 7.55f, 0f), new Vector3(1.65f, 1.3f, 1.65f), p.flameGold)
              .Box(new Vector3(0f, 8.35f, 0f), new Vector3(2.3f, 0.3f, 2.3f), p.iron)
              .Box(new Vector3(0f, 8.8f, 0f), new Vector3(1.4f, 0.6f, 1.4f), p.roofBrown)
              .Box(new Vector3(0f, 9.25f, 0f), new Vector3(0.45f, 0.4f, 0.45f), p.gold);

            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            var l = AddLight(go.transform, "Beacon", new Vector3(0f, 7.6f, 0f), new Color(1f, 0.85f, 0.45f), 7f, 16f);
            var fx = l.gameObject.AddComponent<DioramaVisualFx>();
            fx.mode = DioramaVisualFx.Mode.PulseLight;
            fx.speed = 2.2f;
            fx.amplitude = 0.25f;
            AddBoxCol(go, new Vector3(0f, 2.2f, 0f), new Vector3(3.4f, 4.4f, 3.4f));
            return SavePart(go, id);
        }

        private static (GameObject mill, GameObject wheel) Watermill(string id, Pal p)
        {
            var wheelGo = new GameObject(id + "_Wheel");
            var wv = new VB();
            wv.Box(new Vector3(0f, 0f, 0f), new Vector3(0.45f, 0.45f, 0.9f), p.iron);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * 45f;
                wv.Box(Vector3.zero, new Vector3(0.2f, 3.0f, 0.32f), p.planksDark, new Vector3(0f, 0f, ang));
                Vector3 rim = Quaternion.Euler(0f, 0f, ang) * new Vector3(0f, 1.45f, 0f);
                wv.Box(rim, new Vector3(0.55f, 0.22f, 0.72f), p.planks, new Vector3(0f, 0f, ang));
            }
            wv.Spawn(id + "_Wheel", "Mesh", wheelGo.transform);
            var spin = wheelGo.AddComponent<DioramaVisualFx>();
            spin.mode = DioramaVisualFx.Mode.Spin;
            spin.axis = Vector3.forward;
            spin.speed = 42f;
            var wheelPrefab = SavePart(wheelGo, id + "_Wheel");

            var go = new GameObject(id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.35f, 0f), new Vector3(4.2f, 0.7f, 4.2f), p.stoneBrick)
              .Box(new Vector3(0f, 1.4f, 0f), new Vector3(3.8f, 1.5f, 3.8f), p.planks)
              .Box(new Vector3(-1.92f, 1.2f, 0.3f), new Vector3(0.08f, 1.4f, 0.9f), p.planksDark)
              .Box(new Vector3(0.2f, 1.45f, -1.92f), new Vector3(0.75f, 0.6f, 0.06f), p.glassGlow);
            var up = new VB();
            up.Box(new Vector3(0f, 2.75f, 0f), new Vector3(3.9f, 1.2f, 3.9f), p.plaster);
            for (int i = 0; i < 5; i++)
                up.Box(new Vector3(0f, 3.45f + i * 0.42f, 0f), new Vector3(4.6f, 0.44f, 4.6f - i * 0.9f), p.roofBrown);
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);

            var wheelInst = (GameObject)PrefabUtility.InstantiatePrefab(wheelPrefab, go.transform);
            wheelInst.transform.localPosition = new Vector3(0f, 1.2f, -2.45f);
            AddBoxCol(go, new Vector3(0f, 1.5f, 0f), new Vector3(4.2f, 3.0f, 4.2f));
            return (SavePart(go, id), wheelPrefab);
        }

        /// <summary>Флюгер: столбик с петушком-стрелкой. Стрелка («Vane») медленно поворачивается — её же крутит бой перед погодой.</summary>
        private static GameObject Weathervane(string id, Pal p)
        {
            var vaneGo = new GameObject(id + "_Arrow");
            new VB()
                .Box(new Vector3(0f, 0f, 0f), new Vector3(0.14f, 0.14f, 1.5f), p.iron)
                .Box(new Vector3(0f, 0f, 0.82f), new Vector3(0.08f, 0.34f, 0.34f), p.gold, new Vector3(45f, 0f, 0f))
                .Box(new Vector3(0f, 0.18f, -0.62f), new Vector3(0.06f, 0.5f, 0.42f), p.iron)
                // Петушок: тело, гребешок, хвост
                .Box(new Vector3(0f, 0.32f, 0.12f), new Vector3(0.1f, 0.34f, 0.5f), p.gold)
                .Box(new Vector3(0f, 0.56f, 0.3f), new Vector3(0.1f, 0.2f, 0.18f), p.clothRed)
                .Box(new Vector3(0f, 0.48f, -0.18f), new Vector3(0.1f, 0.42f, 0.16f), p.gold, new Vector3(-25f, 0f, 0f))
                .Spawn(id + "_Arrow", "Mesh", vaneGo.transform);
            var spin = vaneGo.AddComponent<DioramaVisualFx>();
            spin.mode = DioramaVisualFx.Mode.Spin;
            spin.axis = Vector3.up;
            spin.speed = 9f;
            var vanePrefab = SavePart(vaneGo, id + "_Arrow");

            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), p.iron)
                .Box(new Vector3(0f, 1.25f, 0f), new Vector3(0.9f, 0.05f, 0.05f), p.iron)
                .Box(new Vector3(0f, 1.25f, 0f), new Vector3(0.05f, 0.05f, 0.9f), p.iron)
                .Box(new Vector3(0.48f, 1.25f, 0f), new Vector3(0.1f, 0.1f, 0.1f), p.gold)
                .Box(new Vector3(0f, 1.25f, 0.48f), new Vector3(0.1f, 0.1f, 0.1f), p.gold)
                .Spawn(id, "Mesh", go.transform);
            var vane = (GameObject)PrefabUtility.InstantiatePrefab(vanePrefab, go.transform);
            vane.name = "Vane";
            vane.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            return SavePart(go, id);
        }

        /// <summary>Ветряная мельница мельника Гордея: каменное основание, дощатая башня, вращающиеся крылья и флюгер на макушке.</summary>
        private static GameObject Windmill(string id, GameObject weathervane, Pal p)
        {
            var sailsGo = new GameObject(id + "_Sails");
            var sv = new VB();
            sv.Box(Vector3.zero, new Vector3(0.6f, 0.6f, 0.5f), p.planksDark);
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f + 15f;
                Quaternion r = Quaternion.Euler(0f, 0f, ang);
                sv.Box(r * new Vector3(0f, 2.3f, 0f), new Vector3(0.16f, 4.6f, 0.16f), p.bark, new Vector3(0f, 0f, ang));
                sv.Box(r * new Vector3(0.48f, 2.75f, -0.05f), new Vector3(0.8f, 3.4f, 0.06f), p.clothWhite, new Vector3(0f, 0f, ang));
                for (int s = 0; s < 4; s++)
                    sv.Box(r * new Vector3(0.48f, 1.3f + s * 0.95f, -0.1f), new Vector3(0.9f, 0.07f, 0.07f), p.planks, new Vector3(0f, 0f, ang));
            }
            sv.Spawn(id + "_Sails", "Mesh", sailsGo.transform);
            var spin = sailsGo.AddComponent<DioramaVisualFx>();
            spin.mode = DioramaVisualFx.Mode.Spin;
            spin.axis = Vector3.forward;
            spin.speed = 26f;
            var sailsPrefab = SavePart(sailsGo, id + "_Sails");

            var go = new GameObject(id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.4f, 0f), new Vector3(4.4f, 0.8f, 4.4f), p.stoneBrickMoss)
              .Box(new Vector3(0f, 1.8f, 0f), new Vector3(3.6f, 2.0f, 3.6f), p.stoneBrick)
              .Box(new Vector3(0f, 1.35f, -1.84f), new Vector3(1.0f, 1.9f, 0.1f), p.planksDark)
              .Box(new Vector3(-1.84f, 2.1f, 0.4f), new Vector3(0.1f, 0.6f, 0.7f), p.glassGlow)
              // Мешки с мукой у двери
              .Box(new Vector3(1.1f, 0.95f, -2.35f), new Vector3(0.7f, 0.5f, 0.5f), p.wool)
              .Box(new Vector3(1.6f, 0.95f, -2.2f), new Vector3(0.55f, 0.45f, 0.5f), p.wool, new Vector3(0f, 20f, 0f));
            var up = new VB();
            up.Box(new Vector3(0f, 3.9f, 0f), new Vector3(3.2f, 2.2f, 3.2f), p.planks)
              .Box(new Vector3(0f, 5.6f, 0f), new Vector3(2.8f, 1.2f, 2.8f), p.plaster)
              .Box(new Vector3(0f, 5.0f, -1.62f), new Vector3(0.6f, 0.6f, 0.08f), p.glassGlow);
            for (int i = 0; i < 4; i++)
                up.Box(new Vector3(0f, 6.4f + i * 0.38f, 0f), new Vector3(3.2f - i * 0.75f, 0.4f, 3.2f - i * 0.75f), p.roofRed);
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);

            var sails = (GameObject)PrefabUtility.InstantiatePrefab(sailsPrefab, go.transform);
            sails.transform.localPosition = new Vector3(0f, 5.4f, -1.75f);
            if (weathervane != null)
            {
                var vane = (GameObject)PrefabUtility.InstantiatePrefab(weathervane, go.transform);
                vane.transform.localPosition = new Vector3(0f, 7.7f, 0f);
                vane.transform.localScale = Vector3.one * 0.8f;
            }
            AddLight(go.transform, "Window", new Vector3(-2.2f, 2.1f, 0.4f), new Color(1f, 0.82f, 0.48f), 2.2f, 6f);
            AddBoxCol(go, new Vector3(0f, 2.5f, 0f), new Vector3(4.4f, 5.0f, 4.4f));
            return SavePart(go, id);
        }

        /// <summary>Заграждение на мосту (отрезок 2 м): столбы, доски крест-накрест и фонарь. Его поднимает DioramaWorld, когда страж побеждён.</summary>
        private static GameObject BridgeBarricade(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            foreach (float s in new[] { -1f, 1f })
                v.Box(new Vector3(s * 0.92f, 1.15f, 0f), new Vector3(0.22f, 2.3f, 0.22f), p.bark)
                 .Box(new Vector3(s * 0.92f, 2.36f, 0f), new Vector3(0.3f, 0.12f, 0.3f), p.iron);
            for (int i = 0; i < 3; i++)
                v.Box(new Vector3(0f, 0.55f + i * 0.62f, 0.02f), new Vector3(1.9f, 0.24f, 0.1f), i == 1 ? p.planksDark : p.planks);
            v.Box(new Vector3(0f, 1.2f, -0.07f), new Vector3(2.15f, 0.16f, 0.06f), p.planksDark, new Vector3(0f, 0f, 32f))
             .Box(new Vector3(0f, 1.2f, -0.07f), new Vector3(2.15f, 0.16f, 0.06f), p.planksDark, new Vector3(0f, 0f, -32f))
             // Красный флажок и табличка
             .Box(new Vector3(0.92f, 2.75f, 0f), new Vector3(0.05f, 0.7f, 0.05f), p.iron)
             .Box(new Vector3(1.12f, 2.9f, 0f), new Vector3(0.38f, 0.26f, 0.03f), p.clothRed)
             .Box(new Vector3(-0.3f, 1.55f, -0.12f), new Vector3(0.6f, 0.36f, 0.05f), p.plaster);
            v.Spawn(id, "Mesh", go.transform);
            return SavePart(go, id);
        }

        private static GameObject BlacksmithForge(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.1f, 0f), new Vector3(3.4f, 0.2f, 3.0f), p.cobble)
             .Box(new Vector3(0f, 0.9f, 0.75f), new Vector3(1.8f, 1.5f, 1.2f), p.stoneBrick)
             .Box(new Vector3(0f, 2.2f, 0.95f), new Vector3(0.95f, 1.5f, 0.8f), p.stoneBrick)
             .Box(new Vector3(0f, 0.8f, 0.18f), new Vector3(1.0f, 0.65f, 0.22f), p.flameOrange)
             // Наковальня
             .Box(new Vector3(-0.7f, 0.4f, -0.55f), new Vector3(0.55f, 0.5f, 0.55f), p.bark)
             .Box(new Vector3(-0.7f, 0.78f, -0.55f), new Vector3(0.75f, 0.28f, 0.42f), p.iron)
             // Вода для закалки
             .Box(new Vector3(1.05f, 0.4f, -0.5f), new Vector3(0.7f, 0.55f, 0.7f), p.planksDark)
             .Box(new Vector3(1.05f, 0.65f, -0.5f), new Vector3(0.52f, 0.08f, 0.52f), p.waterRiver);
            v.Spawn(id, "Mesh", go.transform);
            AddLight(go.transform, "Hearth", new Vector3(0f, 1.1f, -0.2f), new Color(1f, 0.52f, 0.16f), 4.5f, 8f, true);
            AddBoxCol(go, new Vector3(0f, 1.0f, 0.4f), new Vector3(2.4f, 2.0f, 1.8f));
            return SavePart(go, id);
        }

        private static GameObject Gatehouse(string id, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            // Две башни по сторонам (X = ±3.1), между ними проход 4.4 м!
            foreach (float s in new[] { -1f, 1f })
            {
                lo.Box(new Vector3(s * 3.1f, 1.4f, 0f), new Vector3(1.8f, 2.8f, 1.8f), p.stoneBrick)
                  .Box(new Vector3(s * 3.1f, 0.25f, 0f), new Vector3(2.05f, 0.5f, 2.05f), p.stoneBrickMoss)
                  .Box(new Vector3(s * 2.1f, 1.2f, -0.95f), new Vector3(0.32f, 0.36f, 0.32f), p.flameOrange);
            }
            var up = new VB();
            up.Box(new Vector3(0f, 3.2f, 0f), new Vector3(8.0f, 1.1f, 1.5f), p.stoneBrick)
              .Box(new Vector3(0f, 3.85f, 0f), new Vector3(8.2f, 0.2f, 1.7f), p.paving);
            for (int i = -3; i <= 3; i++)
                up.Box(new Vector3(i * 1.1f, 4.2f, -0.7f), new Vector3(0.55f, 0.5f, 0.3f), p.stoneBrick)
                  .Box(new Vector3(i * 1.1f, 4.2f, 0.7f), new Vector3(0.55f, 0.5f, 0.3f), p.stoneBrick);
            foreach (float s in new[] { -1f, 1f })
            {
                up.Box(new Vector3(s * 3.1f, 4.0f, 0f), new Vector3(2.1f, 1.6f, 2.1f), p.stoneBrick);
                foreach (float x in new[] { -0.75f, 0.75f })
                    foreach (float z in new[] { -0.75f, 0.75f })
                        up.Box(new Vector3(s * 3.1f + x, 5.05f, z), new Vector3(0.48f, 0.55f, 0.48f), p.stoneBrick);
            }
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            foreach (float s in new[] { -1f, 1f })
            {
                AddLight(go.transform, "Torch_" + s, new Vector3(s * 2.1f, 1.5f, -1.2f), new Color(1f, 0.7f, 0.35f), 3.2f, 7f, true);
                var c = go.AddComponent<BoxCollider>();
                c.center = new Vector3(s * 3.1f, 2.0f, 0f);
                c.size = new Vector3(1.9f, 4.0f, 1.9f);
            }
            return SavePart(go, id);
        }

        // ---------------- Мелкие пропсы и ферма ----------------
        private static GameObject Well(string id, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                lo.Box(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.4f, 0.65f), new Vector3(0.6f, 0.8f, 0.28f), p.cobble, new Vector3(0f, a, 0f));
            }
            lo.Box(new Vector3(0f, 0.58f, 0f), new Vector3(1f, 0.06f, 1f), p.waterRiver);
            var up = new VB();
            foreach (float x in new[] { -0.75f, 0.75f }) up.Box(new Vector3(x, 1.3f, 0f), new Vector3(0.14f, 1.6f, 0.14f), p.bark);
            up.Box(new Vector3(0f, 1.65f, 0f), new Vector3(1.5f, 0.1f, 0.1f), p.bark)
              .Box(new Vector3(0f, 2.15f, -0.35f), new Vector3(1.9f, 0.12f, 0.95f), p.roofRed, new Vector3(-28f, 0f, 0f))
              .Box(new Vector3(0f, 2.15f, 0.35f), new Vector3(1.9f, 0.12f, 0.95f), p.roofRed, new Vector3(28f, 0f, 0f));
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.6f, 0f), new Vector3(1.7f, 1.2f, 1.7f));
            return SavePart(go, id);
        }

        private static GameObject Lamp(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.4f, 0.2f, 0.4f), p.cobble)
                .Box(new Vector3(0f, 1.35f, 0f), new Vector3(0.14f, 2.5f, 0.14f), p.iron)
                .Box(new Vector3(0.24f, 2.55f, 0f), new Vector3(0.55f, 0.08f, 0.08f), p.iron)
                .Box(new Vector3(0.46f, 2.25f, 0f), new Vector3(0.24f, 0.32f, 0.24f), p.flameGold)
                .Spawn(id, "Mesh", go.transform);
            AddLight(go.transform, "Light", new Vector3(0.46f, 2.15f, 0f), new Color(1f, 0.8f, 0.45f), 3.4f, 8f, true);
            AddBoxCol(go, new Vector3(0f, 1f, 0f), new Vector3(0.35f, 2f, 0.35f));
            return SavePart(go, id);
        }

        private static GameObject Fence(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            foreach (float x in new[] { -0.9f, 0f, 0.9f })
                v.Box(new Vector3(x, 0.45f, 0f), new Vector3(0.14f, 0.9f, 0.14f), p.bark);
            v.Box(new Vector3(0f, 0.66f, 0f), new Vector3(2f, 0.1f, 0.07f), p.planks)
             .Box(new Vector3(0f, 0.32f, 0f), new Vector3(2f, 0.1f, 0.07f), p.planks);
            v.Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.55f, 0f), new Vector3(2f, 1.1f, 0.25f));
            return SavePart(go, id);
        }

        private static GameObject Crate(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.38f, 0f), new Vector3(0.76f, 0.76f, 0.76f), p.planks)
                .Box(new Vector3(0.1f, 0.92f, 0.05f), new Vector3(0.48f, 0.32f, 0.48f), p.planksDark, new Vector3(0f, 22f, 0f))
                .Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.5f, 0f), new Vector3(0.8f, 1f, 0.8f));
            return SavePart(go, id);
        }

        private static GameObject Barrel(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.9f, 0.62f), p.planksDark)
                .Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.66f, 0.68f, 0.66f), p.planks, new Vector3(0f, 45f, 0f))
                .Box(new Vector3(0f, 0.22f, 0f), new Vector3(0.7f, 0.06f, 0.7f), p.iron)
                .Box(new Vector3(0f, 0.68f, 0f), new Vector3(0.7f, 0.06f, 0.7f), p.iron)
                .Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.45f, 0f), new Vector3(0.7f, 0.9f, 0.7f));
            return SavePart(go, id);
        }

        private static GameObject Cart(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.48f, 0f), new Vector3(1.5f, 0.14f, 2.2f), p.planks)
             .Box(new Vector3(-0.7f, 0.78f, 0f), new Vector3(0.12f, 0.5f, 2.2f), p.planksDark)
             .Box(new Vector3(0.7f, 0.78f, 0f), new Vector3(0.12f, 0.5f, 2.2f), p.planksDark)
             .Box(new Vector3(0f, 0.78f, 1.05f), new Vector3(1.4f, 0.5f, 0.12f), p.planksDark)
             .Box(new Vector3(0f, 0.85f, 0.1f), new Vector3(1.0f, 0.6f, 1.2f), p.wheat)
             .Box(new Vector3(-0.85f, 0.38f, 0.5f), new Vector3(0.16f, 0.76f, 0.76f), p.bark)
             .Box(new Vector3(0.85f, 0.38f, 0.5f), new Vector3(0.16f, 0.76f, 0.76f), p.bark)
             .Box(new Vector3(-0.85f, 0.38f, -0.5f), new Vector3(0.16f, 0.76f, 0.76f), p.bark)
             .Box(new Vector3(0.85f, 0.38f, -0.5f), new Vector3(0.16f, 0.76f, 0.76f), p.bark);
            v.Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 1.2f, 2.3f));
            return SavePart(go, id);
        }

        private static GameObject HayBale(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(-0.35f, 0.32f, 0f), new Vector3(0.75f, 0.64f, 0.75f), p.wheat)
                .Box(new Vector3(0.45f, 0.32f, 0.15f), new Vector3(0.75f, 0.64f, 0.75f), p.thatch)
                .Box(new Vector3(0.05f, 0.92f, 0.05f), new Vector3(0.72f, 0.58f, 0.72f), p.wheat, new Vector3(0f, 12f, 0f))
                .Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.6f, 0f), new Vector3(1.5f, 1.2f, 1.0f));
            return SavePart(go, id);
        }

        private static GameObject WheatPatch(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.06f, 0f), new Vector3(1.85f, 0.12f, 1.85f), p.dirt);
            for (int x = 0; x < 3; x++)
                for (int z = 0; z < 3; z++)
                    v.Box(new Vector3(-0.55f + x * 0.55f, 0.38f, -0.55f + z * 0.55f),
                        new Vector3(0.24f, 0.55f + Hash(x, z, 401) * 0.2f, 0.24f), p.wheat, new Vector3(0f, Hash(x, z, 402) * 35f, 0f));
            v.Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SavePart(go, id);
        }

        private static GameObject PumpkinPatch(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.06f, 0f), new Vector3(1.85f, 0.12f, 1.85f), p.dirt);
            v.Box(new Vector3(-0.42f, 0.32f, -0.35f), new Vector3(0.54f, 0.46f, 0.54f), p.pumpkin)
             .Box(new Vector3(-0.42f, 0.6f, -0.35f), new Vector3(0.12f, 0.14f, 0.12f), p.bark)
             .Box(new Vector3(0.4f, 0.28f, 0.35f), new Vector3(0.46f, 0.4f, 0.46f), p.pumpkin)
             .Box(new Vector3(0.4f, 0.52f, 0.35f), new Vector3(0.1f, 0.12f, 0.1f), p.bark)
             .Box(new Vector3(0.1f, 0.16f, -0.2f), new Vector3(0.65f, 0.1f, 0.24f), p.leaves);
            v.Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SavePart(go, id);
        }

        private static GameObject Sheep(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.52f, 0f), new Vector3(0.62f, 0.54f, 0.85f), p.wool)
             .Box(new Vector3(0f, 0.56f, 0.52f), new Vector3(0.34f, 0.32f, 0.34f), p.blackWool)
             .Box(new Vector3(-0.22f, 0.18f, 0.26f), new Vector3(0.14f, 0.36f, 0.14f), p.blackWool)
             .Box(new Vector3(0.22f, 0.18f, 0.26f), new Vector3(0.14f, 0.36f, 0.14f), p.blackWool)
             .Box(new Vector3(-0.22f, 0.18f, -0.26f), new Vector3(0.14f, 0.36f, 0.14f), p.blackWool)
             .Box(new Vector3(0.22f, 0.18f, -0.26f), new Vector3(0.14f, 0.36f, 0.14f), p.blackWool);
            v.Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.45f, 0f), new Vector3(0.7f, 0.9f, 1.0f));
            return SavePart(go, id);
        }

        private static GameObject RuinedArch(string id, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            foreach (float s in new[] { -1.5f, 1.5f })
                lo.Box(new Vector3(s, 1.1f, 0f), new Vector3(0.8f, 2.2f, 0.8f), p.stoneBrickMoss);
            var up = new VB();
            up.Box(new Vector3(0f, 2.55f, 0f), new Vector3(4.1f, 0.7f, 0.9f), p.stoneBrickMoss)
              .Box(new Vector3(-1.3f, 3.1f, 0f), new Vector3(0.9f, 0.4f, 0.85f), p.stoneBrick);
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            foreach (float s in new[] { -1.5f, 1.5f })
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = new Vector3(s, 1.3f, 0f);
                c.size = new Vector3(0.85f, 2.6f, 0.85f);
            }
            return SavePart(go, id);
        }

        private static GameObject BrokenPillar(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.25f, 0f), new Vector3(1.1f, 0.5f, 1.1f), p.stoneBrickMoss)
                .Box(new Vector3(0f, 0.95f, 0f), new Vector3(0.78f, 0.95f, 0.78f), p.stoneBrickMoss)
                .Box(new Vector3(0.15f, 1.5f, 0.1f), new Vector3(0.48f, 0.25f, 0.48f), p.stoneBrick, new Vector3(0f, 15f, 8f))
                .Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.8f, 0f), new Vector3(1.05f, 1.6f, 1.05f));
            return SavePart(go, id);
        }

        private static GameObject Chest(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.28f, 0f), new Vector3(1.15f, 0.56f, 0.78f), p.planksDark)
                .Box(new Vector3(0f, 0.65f, 0f), new Vector3(1.22f, 0.22f, 0.84f), p.planks)
                .Box(new Vector3(0f, 0.48f, -0.41f), new Vector3(0.22f, 0.28f, 0.06f), p.gold)
                .Box(new Vector3(-0.45f, 0.42f, 0f), new Vector3(0.1f, 0.72f, 0.86f), p.gold)
                .Box(new Vector3(0.45f, 0.42f, 0f), new Vector3(0.1f, 0.72f, 0.86f), p.gold)
                .Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.42f, 0f), new Vector3(1.2f, 0.85f, 0.85f));
            return SavePart(go, id);
        }

        private static GameObject Brazier(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.25f, 0f), new Vector3(0.95f, 0.5f, 0.95f), p.stoneBrick)
                .Box(new Vector3(0f, 0.7f, 0f), new Vector3(0.7f, 0.45f, 0.7f), p.iron)
                .Box(new Vector3(0f, 1.08f, 0f), new Vector3(0.42f, 0.42f, 0.42f), p.flameOrange, new Vector3(0f, 45f, 0f))
                .Spawn(id, "Mesh", go.transform);
            AddLight(go.transform, "Light", new Vector3(0f, 1.45f, 0f), new Color(1f, 0.62f, 0.22f), 4.2f, 8.5f, true);
            AddBoxCol(go, new Vector3(0f, 0.6f, 0f), new Vector3(0.95f, 1.2f, 0.95f));
            return SavePart(go, id);
        }

        private static GameObject Banner(string id, Material cloth, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 1.4f, 0f), new Vector3(0.12f, 2.8f, 0.12f), p.iron)
                .Box(new Vector3(0.32f, 2.72f, 0f), new Vector3(0.75f, 0.08f, 0.08f), p.gold)
                .Box(new Vector3(0.36f, 1.85f, 0f), new Vector3(0.55f, 1.65f, 0.05f), cloth)
                .Box(new Vector3(0.36f, 2.0f, 0f), new Vector3(0.24f, 0.24f, 0.07f), p.gold, new Vector3(0f, 0f, 45f))
                .Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SavePart(go, id);
        }

        // ---------------- Природа ----------------
        private static GameObject Tree(string id, int seed, Material trunk, Material leafA, Material leafB, bool pine, bool snowTop, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            float trunkH = pine ? 1.5f : 2.1f + Hash(1, 1, seed) * 0.5f;
            lo.Box(new Vector3(0f, trunkH * 0.5f, 0f), new Vector3(0.55f, trunkH, 0.55f), trunk)
              .Box(new Vector3(0.28f, 0.16f, 0f), new Vector3(0.36f, 0.32f, 0.32f), trunk)
              .Box(new Vector3(-0.24f, 0.14f, 0.24f), new Vector3(0.32f, 0.28f, 0.36f), trunk);
            var up = new VB();
            if (pine)
            {
                for (int i = 0; i < 4; i++)
                {
                    float w = 2.5f - i * 0.5f;
                    up.Box(new Vector3(0f, 1.55f + i * 0.8f, 0f), new Vector3(w, 0.65f, w), leafA, new Vector3(0f, i * 18f, 0f));
                    if (snowTop)
                        up.Box(new Vector3(0f, 1.92f + i * 0.8f, 0f), new Vector3(w * 0.9f, 0.14f, w * 0.9f), leafB, new Vector3(0f, i * 18f, 0f));
                }
                up.Box(new Vector3(0f, 4.8f, 0f), new Vector3(0.45f, 0.65f, 0.45f), snowTop ? leafB : leafA);
            }
            else
            {
                float top = trunkH;
                up.Box(new Vector3(0f, top + 0.6f, 0f), new Vector3(2.45f, 1.15f, 2.45f), leafA)
                  .Box(new Vector3(0.2f, top + 1.35f, -0.1f), new Vector3(1.75f, 0.7f, 1.75f), leafB)
                  .Box(new Vector3(-0.82f, top + 0.3f, 0.5f), new Vector3(1.05f, 0.78f, 1.05f), leafB)
                  .Box(new Vector3(0.85f, top + 0.18f, -0.55f), new Vector3(0.9f, 0.7f, 0.9f), leafA);
            }
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            AddBoxCol(go, new Vector3(0f, 1.2f, 0f), new Vector3(0.9f, 2.4f, 0.9f));
            return SavePart(go, id);
        }

        private static GameObject Bush(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.28f, 0f), new Vector3(0.9f, 0.56f, 0.85f), p.leaves)
                .Box(new Vector3(0.22f, 0.52f, 0.12f), new Vector3(0.55f, 0.34f, 0.55f), p.leavesLight)
                .Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SavePart(go, id);
        }

        private static GameObject Rock(string id, int seed, Material stone, Material cap, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.35f, 0f), new Vector3(1.3f, 0.7f, 1.1f), stone, new Vector3(0f, Hash(1, 1, seed) * 40f, 0f))
                .Box(new Vector3(0.22f, 0.78f, 0.1f), new Vector3(0.8f, 0.42f, 0.7f), stone, new Vector3(0f, Hash(2, 1, seed) * 40f, 8f))
                .Box(new Vector3(0.12f, 1.02f, 0f), new Vector3(0.68f, 0.08f, 0.58f), cap)
                .Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.55f, 0f), new Vector3(1.35f, 1.1f, 1.2f));
            return SavePart(go, id);
        }

        private static GameObject TallGrass(string id, int seed, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            for (int i = 0; i < 8; i++)
            {
                Vector3 pos = new Vector3((Hash(i, 1, seed) - 0.5f) * 1.5f, 0f, (Hash(i, 2, seed) - 0.5f) * 1.5f);
                float h = 0.24f + Hash(i, 3, seed) * 0.32f;
                v.Box(pos + Vector3.up * h * 0.5f, new Vector3(0.08f, h, 0.08f), p.grassMeadow, new Vector3(0f, Hash(i, 4, seed) * 90f, 0f));
            }
            v.Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SavePart(go, id);
        }

        private static GameObject FlowerPatch(string id, int seed, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            Material[] cols = { p.clothRed, p.clothYellow, p.clothWhite, p.clothTeal };
            for (int i = 0; i < 6; i++)
            {
                Vector3 pos = new Vector3((Hash(i, 1, seed) - 0.5f) * 1.3f, 0.08f, (Hash(i, 2, seed) - 0.5f) * 1.3f);
                v.Box(pos, new Vector3(0.05f, 0.16f, 0.05f), p.leaves)
                 .Box(pos + Vector3.up * 0.1f, new Vector3(0.14f, 0.06f, 0.14f), cols[i % cols.Length], new Vector3(0f, 45f, 0f));
            }
            v.Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SavePart(go, id);
        }

        private static GameObject Stump(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.22f, 0f), new Vector3(0.6f, 0.44f, 0.6f), p.bark)
                .Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.04f, 0.5f), p.planks)
                .Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.25f, 0f), new Vector3(0.68f, 0.5f, 0.68f));
            return SavePart(go, id);
        }

        // ---------------- Пещера и переход ----------------
        /// <summary>Массивная каменная арка входа/выхода пещеры (вдоль Z, проход 3.6 м по X), с тёплым светом внутри.</summary>
        private static GameObject CavePortalArch(string id, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            foreach (float s in new[] { -1f, 1f })
            {
                lo.Box(new Vector3(s * 2.5f, 1.5f, 0f), new Vector3(1.4f, 3.0f, 1.8f), p.stoneBrickMoss)
                  .Box(new Vector3(s * 2.5f, 0.35f, -0.9f), new Vector3(1.6f, 0.7f, 0.8f), p.stoneBrick)
                  .Box(new Vector3(s * 2.0f, 1.8f, -1.0f), new Vector3(0.32f, 0.36f, 0.32f), p.flameOrange);
            }
            var up = new VB();
            up.Box(new Vector3(0f, 3.55f, 0f), new Vector3(6.6f, 1.2f, 2.0f), p.caveRockMoss)
              .Box(new Vector3(0f, 4.4f, 0.1f), new Vector3(5.8f, 0.8f, 1.8f), p.stoneBrickMoss)
              .Box(new Vector3(-1.3f, 2.85f, -0.55f), new Vector3(0.45f, 0.5f, 0.45f), p.caveRock)
              .Box(new Vector3(1.4f, 2.8f, 0.45f), new Vector3(0.45f, 0.55f, 0.45f), p.caveRock);
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            AddLight(go.transform, "PortalGlow", new Vector3(0f, 2.2f, 0.2f), new Color(1f, 0.68f, 0.32f), 5.5f, 11f, true);
            foreach (float s in new[] { -1f, 1f })
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = new Vector3(s * 2.5f, 1.8f, 0f);
                c.size = new Vector3(1.45f, 3.6f, 1.8f);
            }
            return SavePart(go, id);
        }

        /// <summary>Нависающий скальный свод пещеры со сталактитами («Upper» срезается камерой).</summary>
        private static GameObject CaveOverhang(string id, Pal p)
        {
            var go = new GameObject(id);
            var up = new VB();
            up.Box(new Vector3(0f, 4.2f, 0f), new Vector3(4.2f, 1.1f, 3.6f), p.caveRock)
              .Box(new Vector3(-0.7f, 4.9f, 0.3f), new Vector3(2.4f, 0.8f, 2.2f), p.caveRockMoss)
              .Box(new Vector3(1.1f, 3.35f, -0.8f), new Vector3(0.45f, 0.9f, 0.45f), p.caveRockWet)
              .Box(new Vector3(-1.0f, 3.2f, 0.6f), new Vector3(0.38f, 1.1f, 0.38f), p.caveRock);
            up.Spawn(id + "_Up", "Upper", go.transform);
            return SavePart(go, id);
        }

        private static GameObject Crystal(string id, int seed, Material crystalMat, Color lightCol, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.14f, 0f), new Vector3(0.95f, 0.28f, 0.85f), p.caveRock);
            for (int i = 0; i < 5; i++)
            {
                float hgt = 0.6f + Hash(i, 2, seed) * 1.0f;
                Vector3 tilt = new Vector3((Hash(i, 3, seed) - 0.5f) * 48f, Hash(i, 4, seed) * 90f, (Hash(i, 5, seed) - 0.5f) * 48f);
                Vector3 pos = new Vector3((Hash(i, 6, seed) - 0.5f) * 0.65f, hgt * 0.45f, (Hash(i, 7, seed) - 0.5f) * 0.55f);
                v.Box(pos, new Vector3(0.24f, hgt, 0.24f), crystalMat, tilt)
                 .Box(pos + Quaternion.Euler(tilt) * Vector3.up * (hgt * 0.5f + 0.06f), new Vector3(0.14f, 0.16f, 0.14f), crystalMat, tilt + new Vector3(0f, 45f, 0f));
            }
            v.Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            AddLight(go.transform, "Light", new Vector3(0f, 1.2f, 0f), lightCol, 4.2f, 9f);
            AddBoxCol(go, new Vector3(0f, 0.55f, 0f), new Vector3(0.95f, 1.1f, 0.95f));
            return SavePart(go, id);
        }

        private static GameObject Shrooms(string id, int seed, Material capMat, Color lightCol, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            for (int i = 0; i < 5; i++)
            {
                Vector3 pos = new Vector3((Hash(i, 1, seed) - 0.5f) * 1.2f, 0f, (Hash(i, 2, seed) - 0.5f) * 1.2f);
                float hgt = 0.18f + Hash(i, 3, seed) * 0.36f;
                float w = 0.22f + Hash(i, 4, seed) * 0.24f;
                v.Box(pos + Vector3.up * hgt * 0.5f, new Vector3(0.07f, hgt, 0.07f), p.clothWhite)
                 .Box(pos + Vector3.up * (hgt + 0.04f), new Vector3(w, 0.09f, w), capMat, new Vector3(0f, 45f * i, 0f));
            }
            v.Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            AddLight(go.transform, "Light", new Vector3(0f, 0.65f, 0f), lightCol, 1.6f, 4.5f);
            return SavePart(go, id);
        }

        private static GameObject Stalagmite(string id, int seed, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            float y = 0f;
            for (int i = 0; i < 4; i++)
            {
                float w = 0.95f - i * 0.21f, hgt = 0.55f + Hash(i, 1, seed) * 0.45f;
                v.Box(new Vector3((Hash(i, 2, seed) - 0.5f) * 0.14f, y + hgt * 0.5f, (Hash(i, 3, seed) - 0.5f) * 0.14f),
                    new Vector3(w, hgt, w), p.caveRock, new Vector3(0f, Hash(i, 4, seed) * 40f, 0f));
                y += hgt;
            }
            v.Spawn(id, "Mesh", go.transform);
            AddBoxCol(go, new Vector3(0f, y * 0.5f, 0f), new Vector3(0.95f, y, 0.95f));
            return SavePart(go, id);
        }

        private static GameObject MineSupport(string id, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            foreach (float s in new[] { -1.1f, 1.1f })
                lo.Box(new Vector3(s, 1.35f, 0f), new Vector3(0.28f, 2.7f, 0.28f), p.planksDark);
            var up = new VB();
            up.Box(new Vector3(0f, 2.82f, 0f), new Vector3(2.6f, 0.28f, 0.34f), p.planks)
              .Box(new Vector3(0.5f, 2.82f, 0f), new Vector3(0.32f, 0.34f, 0.38f), p.iron)
              .Box(new Vector3(-0.35f, 2.45f, -0.18f), new Vector3(0.2f, 0.26f, 0.2f), p.flameOrange);
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            AddLight(go.transform, "Light", new Vector3(-0.35f, 2.35f, -0.35f), new Color(1f, 0.72f, 0.35f), 2.8f, 6.5f, true);
            foreach (float s in new[] { -1.1f, 1.1f })
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = new Vector3(s, 1.35f, 0f);
                c.size = new Vector3(0.32f, 2.7f, 0.32f);
            }
            return SavePart(go, id);
        }

        private static GameObject MineRails(string id, Pal p)
        {
            var go = new GameObject(id);
            var v = new VB();
            for (int i = 0; i < 4; i++) v.Box(new Vector3(0f, 0.03f, -0.75f + i * 0.5f), new Vector3(1.3f, 0.06f, 0.22f), p.planksDark);
            foreach (float s in new[] { -0.45f, 0.45f }) v.Box(new Vector3(s, 0.09f, 0f), new Vector3(0.08f, 0.08f, 2f), p.iron);
            v.Spawn(id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            return SavePart(go, id);
        }

        // ---------------- Горы ----------------
        private static GameObject Rampart(string id, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 0.6f), p.stoneBrick)
              .Box(new Vector3(0f, 1.05f, 0f), new Vector3(2.04f, 0.1f, 0.66f), p.snow);
            var up = new VB();
            foreach (float x in new[] { -0.65f, 0.65f })
                up.Box(new Vector3(x, 1.35f, 0f), new Vector3(0.55f, 0.6f, 0.6f), p.stoneBrick)
                  .Box(new Vector3(x, 1.69f, 0f), new Vector3(0.6f, 0.08f, 0.64f), p.snow);
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            AddBoxCol(go, new Vector3(0f, 0.8f, 0f), new Vector3(2f, 1.6f, 0.7f));
            return SavePart(go, id);
        }

        private static GameObject Watchtower(string id, Pal p)
        {
            var go = new GameObject(id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.4f, 0f), new Vector3(3.6f, 0.8f, 3.6f), p.mountainStone)
              .Box(new Vector3(0f, 1.8f, 0f), new Vector3(3.1f, 2.2f, 3.1f), p.stoneBrick)
              .Box(new Vector3(0f, 1.2f, -1.58f), new Vector3(0.95f, 1.5f, 0.08f), p.planksDark);
            var up = new VB();
            up.Box(new Vector3(0f, 3.9f, 0f), new Vector3(3.1f, 2.0f, 3.1f), p.stoneBrick)
              .Box(new Vector3(0f, 5.05f, 0f), new Vector3(3.6f, 0.35f, 3.6f), p.stoneBrick)
              .Box(new Vector3(0f, 5.28f, 0f), new Vector3(3.2f, 0.12f, 3.2f), p.planks)
              .Box(new Vector3(0f, 5.45f, 0f), new Vector3(0.65f, 0.35f, 0.65f), p.iron)
              .Box(new Vector3(0f, 5.75f, 0f), new Vector3(0.42f, 0.45f, 0.42f), p.flameGold);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    up.Box(new Vector3(i * 1.4f, 5.55f, j * 1.4f), new Vector3(0.65f, 0.65f, 0.65f), p.stoneBrick)
                      .Box(new Vector3(i * 1.4f, 5.92f, j * 1.4f), new Vector3(0.7f, 0.12f, 0.7f), p.snow);
            lo.Spawn(id + "_Lo", "Lower", go.transform);
            up.Spawn(id + "_Up", "Upper", go.transform);
            AddLight(go.transform, "Beacon", new Vector3(0f, 6.2f, 0f), new Color(1f, 0.8f, 0.45f), 5.5f, 13f, true);
            AddBoxCol(go, new Vector3(0f, 2.2f, 0f), new Vector3(3.6f, 4.4f, 3.6f));
            return SavePart(go, id);
        }

        private static GameObject SummitShrine(string id, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.25f, 0f), new Vector3(3.2f, 0.5f, 3.2f), p.stoneBrick)
                .Box(new Vector3(0f, 0.65f, 0f), new Vector3(2.2f, 0.35f, 2.2f), p.paving)
                .Box(new Vector3(0f, 1.3f, 0f), new Vector3(0.85f, 1.0f, 0.85f), p.stoneBrick)
                .Box(new Vector3(0f, 1.95f, 0f), new Vector3(0.55f, 0.35f, 0.55f), p.runeTrim, new Vector3(0f, 45f, 0f))
                .Box(new Vector3(0f, 2.35f, 0f), new Vector3(0.35f, 0.45f, 0.35f), p.crystalCyan, new Vector3(0f, 45f, 0f))
                .Spawn(id, "Mesh", go.transform);
            AddLight(go.transform, "ShrineLight", new Vector3(0f, 2.6f, 0f), new Color(0.45f, 0.9f, 1f), 5.5f, 13f);
            AddBoxCol(go, new Vector3(0f, 1.0f, 0f), new Vector3(2.2f, 2.0f, 2.2f));
            return SavePart(go, id);
        }

        private static GameObject TorchPost(string id, Material flame, Color lightCol, Pal p)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.75f, 0f), new Vector3(0.22f, 1.5f, 0.22f), p.planksDark)
                .Box(new Vector3(0f, 1.55f, 0f), new Vector3(0.36f, 0.1f, 0.36f), p.iron)
                .Box(new Vector3(0f, 1.75f, 0f), new Vector3(0.24f, 0.3f, 0.24f), flame)
                .Box(new Vector3(0f, 1.95f, 0f), new Vector3(0.36f, 0.08f, 0.36f), p.iron)
                .Spawn(id, "Mesh", go.transform);
            AddLight(go.transform, "Light", new Vector3(0f, 1.85f, 0f), lightCol, 3.2f, 7.5f, true);
            AddBoxCol(go, new Vector3(0f, 1f, 0f), new Vector3(0.35f, 2f, 0.35f));
            return SavePart(go, id);
        }
    }
}
