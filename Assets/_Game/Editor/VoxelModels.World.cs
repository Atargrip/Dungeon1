using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.EditorTools.VoxelKit;

namespace DungeonJam.EditorTools
{
    // Мир «Наследия отца»: земля трёх регионов, деревья, дома, заборы, колодец, фонари, мост, вода, ворота,
    // а также настольные предметы — доска-рамка, стол, кубик d20 и карта героя. Всё — оригинальные блочные модели.
    public static partial class VoxelModels
    {
        public class WPal
        {
            public Material dirt, dirtGrass, meadow, meadowLight, forestFloor, forestMoss, thatch, plaster, roofRed, roofBlue,
                flowerRed, flowerYellow, flowerWhite, flowerBlue, wheat, stoneLight, ivory, tableWood, pine, pineDark,
                clothBlue, clothYellow, clothBrown, clothTeal, glass, cardBack, cardFace, waterDeep;
        }

        public static WPal W;

        public static WPal CreateWorldPalette()
        {
            var w = new WPal();
            w.dirt = Mat("V_Dirt", Noise3("Dirt", 16, 301, Hex("5a4128"), Hex("6e5032"), Hex("86643f"), 2), 0.08f);
            w.dirtGrass = Mat("V_DirtGrass", Tex("DirtGrass", 16, (x, y) =>
            {
                float n = Hash(x / 2, y / 2, 303);
                Color c = n < 0.4f ? Hex("6e5032") : n < 0.75f ? Hex("4f7a2e") : Hex("5f8f36");
                return Jitter(c, Hash(x, y, 304), 0.08f);
            }), 0.08f);
            w.meadow = Mat("V_Meadow", Noise3("Meadow", 16, 305, Hex("5f8f2f"), Hex("78a83a"), Hex("98c24e"), 2), 0.1f);
            w.meadowLight = Mat("V_MeadowLight", Noise3("MeadowLight", 16, 307, Hex("7aa83d"), Hex("98c24e"), Hex("b7d462"), 2), 0.1f);
            w.forestFloor = Mat("V_ForestFloor", Noise3("ForestFloor", 16, 309, Hex("2b3a1e"), Hex("3a4b24"), Hex("4f5f2c"), 2), 0.1f);
            w.forestMoss = Mat("V_ForestMoss", Noise3("ForestMoss", 16, 311, Hex("26421f"), Hex("335a28"), Hex("467a33"), 2), 0.12f);
            w.thatch = Mat("V_Thatch", Tex("Thatch", 16, (x, y) =>
            {
                bool line = y % 4 == 0;
                return Jitter(line ? Hex("8a6a2c") : Hex("c79b45") * (0.85f + 0.3f * Hash(x / 2, y, 313)), Hash(x, y, 314), 0.07f);
            }), 0.05f);
            w.plaster = Mat("V_Plaster", Noise3("Plaster", 16, 315, Hex("cfc2a4"), Hex("ddd2b6"), Hex("e9e0c8"), 3), 0.1f);
            w.roofRed = Mat("V_RoofRed", Tex("RoofRed", 16, (x, y) =>
            {
                bool seam = y % 4 == 3 || (x + (y / 4) * 2) % 4 == 0;
                return Jitter(seam ? Hex("5e2219") : Hex("9a3b2a"), Hash(x, y, 317), 0.07f);
            }), 0.15f);
            w.roofBlue = Mat("V_RoofBlue", Tex("RoofBlue", 16, (x, y) =>
            {
                bool seam = y % 4 == 3 || (x + (y / 4) * 2) % 4 == 0;
                return Jitter(seam ? Hex("1f2c40") : Hex("3c5678"), Hash(x, y, 319), 0.07f);
            }), 0.15f);
            w.flowerRed = Glow("V_FlowerRed", Hex("e0413a"), new Color(0.25f, 0.02f, 0.02f));
            w.flowerYellow = Glow("V_FlowerYellow", Hex("f2cf3a"), new Color(0.25f, 0.2f, 0.02f));
            w.flowerWhite = Glow("V_FlowerWhite", Hex("f1efe6"), new Color(0.15f, 0.15f, 0.15f));
            w.flowerBlue = Glow("V_FlowerBlue", Hex("5f8cf0"), new Color(0.04f, 0.08f, 0.3f));
            w.wheat = Mat("V_Wheat", Noise3("Wheat", 16, 321, Hex("b38a33"), Hex("d2a94a"), Hex("e8c766"), 1), 0.05f);
            w.stoneLight = Mat("V_StoneLight", Noise3("StoneLight", 16, 323, Hex("7d7f7a"), Hex("969891"), Hex("b0b2aa"), 2), 0.15f);
            w.ivory = Mat("V_Ivory", Noise3("Ivory", 16, 325, Hex("e2d9c0"), Hex("efe7d1"), Hex("faf4e2"), 2), 0.55f);
            // Стол отца огромный (84 м под диорамой) — текстура 256 px, рисунок повторяется раз в 16 м.
            w.tableWood = MatN("V_TableWood", PlanksTex("TableWood", 327, 256, 8, Hex("6a4326"), Hex("2a1a0f"), true, 0.45f), 0.35f);
            w.pine = Mat("V_Pine", Noise3("Pine", 16, 331, Hex("1a3324"), Hex("244a31"), Hex("316340"), 2), 0.1f);
            w.pineDark = Mat("V_PineDark", Noise3("PineDark", 16, 333, Hex("12261a"), Hex("1a3324"), Hex("244a31"), 2), 0.1f);
            w.clothBlue = Mat("V_ClothBlue", Cloth("ClothBlue", Hex("2f4f8a"), Hex("213866"), 335), 0.08f);
            w.clothYellow = Mat("V_ClothYellow", Cloth("ClothYellow", Hex("c9a227"), Hex("9a7a16"), 337), 0.08f);
            w.clothBrown = Mat("V_ClothBrown", Cloth("ClothBrown", Hex("6b4a2e"), Hex("4d341f"), 339), 0.08f);
            w.clothTeal = Mat("V_ClothTeal", Cloth("ClothTeal", Hex("23605e"), Hex("184442"), 341), 0.08f);
            w.glass = Glow("V_WindowGlow", Hex("ffd98a"), new Color(1.6f, 1.1f, 0.4f));
            w.cardBack = Mat("V_CardBack", Tex("CardBack", 16, (x, y) =>
            {
                bool border = x == 0 || y == 0 || x == 15 || y == 15;
                bool diamond = Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f) < 5f;
                return border ? Hex("c9a227") : diamond ? Hex("7a1f1f") : Hex("3d1a1a");
            }), 0.3f, 0f, null, null, null, 1f);
            w.cardFace = Mat("V_CardFace", null, 0.3f, 0f, new Color(1.2f, 1.2f, 1.2f), null, Hex("f4ecd8"));
            w.waterDeep = Mat("V_WaterDeep", Tex("WaterDeep", 16, (x, y) =>
            {
                bool ripple = (x * 2 + y) % 11 == 0 && Hash(x, y, 343) < 0.6f;
                return Jitter(ripple ? Hex("4e8ea0") : Hex("27606e"), Hash(x, y, 344), 0.06f);
            }), 0.75f, 0f, Hex("03101a"));
            W = w;
            return w;
        }

        private static string WorldDir => $"{PrefabDir}/World";

        private static GameObject WorldPrefab(GameObject go, string id) => SavePrefab(go, $"{WorldDir}/{id}.prefab");

        private static void Collide(GameObject go, Vector3 center, Vector3 size, bool notWalkable = true)
        {
            var col = go.AddComponent<BoxCollider>();
            col.center = center;
            col.size = size;
            if (notWalkable) NotWalkable(go);
        }

        // ---------------------------------------------------------------- земля
        /// <summary>Вода с невидимым барьером (через реку можно пройти только по мосту).</summary>
        public static GameObject Water(string id)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, -0.45f, 0f), new Vector3(2f, 0.1f, 2f), W.dirt)
                .Box(new Vector3(0f, -0.16f, 0f), new Vector3(2f, 0.04f, 2f), W.waterDeep)
                .Spawn("World_" + id, "Mesh", go.transform, default, ShadowCastingMode.Off);
            Collide(go, new Vector3(0f, 0.6f, 0f), new Vector3(2f, 1.6f, 2f));
            return WorldPrefab(go, id);
        }

        /// <summary>Мост (настил вдоль Z), под ним вода.</summary>
        public static GameObject Bridge(string id)
        {
            var go = new GameObject(id);
            var v = new VB();
            v.Box(new Vector3(0f, -0.45f, 0f), new Vector3(2f, 0.1f, 2f), W.dirt)
             .Box(new Vector3(0f, -0.16f, 0f), new Vector3(2f, 0.04f, 2f), W.waterDeep);
            for (int i = 0; i < 5; i++)
                v.Box(new Vector3(0f, -0.02f, -0.8f + i * 0.4f), new Vector3(1.7f, 0.08f, 0.36f), P.planks, new Vector3(0f, (Hash(i, 1, 351) - 0.5f) * 4f, 0f));
            foreach (float s in new[] { -0.9f, 0.9f })
            {
                v.Box(new Vector3(s, 0.4f, 0f), new Vector3(0.1f, 0.08f, 2f), P.planks);
                foreach (float z in new[] { -0.85f, 0f, 0.85f }) v.Box(new Vector3(s, 0.2f, z), new Vector3(0.12f, 0.5f, 0.12f), P.bark);
            }
            v.Spawn("World_" + id, "Mesh", go.transform);
            Collide(go, new Vector3(0f, -0.1f, 0f), new Vector3(2f, 0.2f, 2f), false);
            foreach (float s in new[] { -1f, 1f })
            {
                var rail = go.AddComponent<BoxCollider>();
                rail.center = new Vector3(s * 0.95f, 0.6f, 0f);
                rail.size = new Vector3(0.15f, 1.2f, 2f);
            }
            return WorldPrefab(go, id);
        }

        // ---------------------------------------------------------------- природа
        /// <summary>Дерево: «Lower» — ствол, «Upper» — крона (срезается камерой). pine — ель ярусами.</summary>
        public static GameObject WorldTree(string id, int seed, Material leaves, Material leavesLight, bool pine)
        {
            var go = new GameObject(id);
            var lo = new VB();
            float trunkH = pine ? 1.6f : 2.2f + Hash(1, 1, seed) * 0.6f;
            lo.Box(new Vector3(0f, trunkH * 0.5f, 0f), new Vector3(0.55f, trunkH, 0.55f), P.bark)
              .Box(new Vector3(0.3f, 0.18f, 0f), new Vector3(0.4f, 0.36f, 0.34f), P.bark)
              .Box(new Vector3(-0.25f, 0.14f, 0.25f), new Vector3(0.34f, 0.28f, 0.4f), P.bark);
            var up = new VB();
            if (pine)
            {
                for (int i = 0; i < 4; i++)
                {
                    float w = 2.6f - i * 0.55f;
                    up.Box(new Vector3(0f, 1.6f + i * 0.85f, 0f), new Vector3(w, 0.7f, w), i % 2 == 0 ? leaves : leavesLight, new Vector3(0f, i * 20f + Hash(i, 2, seed) * 10f, 0f));
                }
                up.Box(new Vector3(0f, 5.0f, 0f), new Vector3(0.4f, 0.6f, 0.4f), leavesLight);
            }
            else
            {
                float top = trunkH;
                up.Box(new Vector3(0f, top + 0.6f, 0f), new Vector3(2.5f, 1.1f, 2.5f), leaves)
                  .Box(new Vector3(0.2f + (Hash(2, 2, seed) - 0.5f) * 0.4f, top + 1.35f, -0.1f), new Vector3(1.8f, 0.7f, 1.8f), leavesLight)
                  .Box(new Vector3(-0.85f, top + 0.3f, 0.55f), new Vector3(1.1f, 0.8f, 1.1f), leavesLight)
                  .Box(new Vector3(0.9f, top + 0.15f, -0.6f), new Vector3(0.9f, 0.7f, 0.9f), leaves);
                if (Hash(3, 3, seed) < 0.4f)
                    for (int i = 0; i < 4; i++)
                        up.Box(new Vector3((Hash(i, 4, seed) - 0.5f) * 2.2f, top + 0.2f + Hash(i, 5, seed) * 1.0f, 1.27f), new Vector3(0.16f, 0.16f, 0.06f),
                            i % 2 == 0 ? W.flowerRed : W.flowerWhite);
            }
            lo.Spawn("World_" + id + "_Lower", "Lower", go.transform);
            up.Spawn("World_" + id + "_Upper", "Upper", go.transform);
            Collide(go, new Vector3(0f, 1.2f, 0f), new Vector3(1.1f, 2.4f, 1.1f));
            return WorldPrefab(go, id);
        }

        public static GameObject Rock(string id, int seed, Material stone, Material moss) => Prop(id, v =>
        {
            v.Box(new Vector3(0f, 0.35f, 0f), new Vector3(1.3f, 0.7f, 1.1f), stone, new Vector3(0f, Hash(1, 1, seed) * 40f, 0f))
             .Box(new Vector3(0.25f, 0.8f, 0.1f), new Vector3(0.8f, 0.4f, 0.7f), stone, new Vector3(0f, Hash(2, 1, seed) * 40f, 8f))
             .Box(new Vector3(-0.5f, 0.2f, 0.4f), new Vector3(0.5f, 0.4f, 0.5f), stone, new Vector3(0f, 30f, 0f));
            if (moss != null) v.Box(new Vector3(0.1f, 1.02f, 0f), new Vector3(0.7f, 0.06f, 0.6f), moss);
        }, true, new Vector3(0f, 0.55f, 0f), new Vector3(1.4f, 1.1f, 1.3f));

        /// <summary>Высокая трава с цветами (без коллайдера).</summary>
        public static GameObject TallGrass(string id, int seed, Material grass, Material flowerA, Material flowerB) => Prop(id, v =>
        {
            for (int i = 0; i < 9; i++)
            {
                Vector3 p = new Vector3((Hash(i, 1, seed) - 0.5f) * 1.6f, 0f, (Hash(i, 2, seed) - 0.5f) * 1.6f);
                float h = 0.25f + Hash(i, 3, seed) * 0.35f;
                v.Box(p + Vector3.up * h * 0.5f, new Vector3(0.07f, h, 0.07f), grass, new Vector3(0f, Hash(i, 4, seed) * 90f, (Hash(i, 5, seed) - 0.5f) * 20f));
                if (flowerA != null && Hash(i, 6, seed) < 0.45f)
                    v.Box(p + Vector3.up * (h + 0.05f), new Vector3(0.14f, 0.1f, 0.14f), Hash(i, 7, seed) < 0.5f ? flowerA : flowerB, new Vector3(0f, 45f, 0f));
            }
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject FlowerPatch(string id, int seed, Material a, Material b) => Prop(id, v =>
        {
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = new Vector3((Hash(i, 1, seed) - 0.5f) * 1.2f, 0.08f, (Hash(i, 2, seed) - 0.5f) * 1.2f);
                v.Box(p, new Vector3(0.04f, 0.16f, 0.04f), P.leaves)
                 .Box(p + Vector3.up * 0.1f, new Vector3(0.13f, 0.06f, 0.13f), i % 2 == 0 ? a : b, new Vector3(0f, 45f, 0f));
            }
        }, false, default, default, ShadowCastingMode.Off);

        public static GameObject Stump(string id) => Prop(id, v => v
            .Box(new Vector3(0f, 0.22f, 0f), new Vector3(0.6f, 0.44f, 0.6f), P.bark)
            .Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.03f, 0.5f), P.planks)
            .Box(new Vector3(0.35f, 0.08f, 0.1f), new Vector3(0.3f, 0.16f, 0.2f), P.bark),
            true, new Vector3(0f, 0.25f, 0f), new Vector3(0.7f, 0.5f, 0.7f));

        // ---------------------------------------------------------------- деревня
        /// <summary>Дом 3×3 клетки (6×6 м): каменный цоколь, фахверк, дверь на юг (−Z), окна, крыша-«лесенка». Upper — верх и крыша.</summary>
        public static GameObject House(string id, int seed, Material roof, Material walls)
        {
            var go = new GameObject(id);
            var lo = new VB();
            const float hw = 2.5f;
            lo.Box(new Vector3(0f, 0.2f, 0f), new Vector3(hw * 2f + 0.2f, 0.4f, hw * 2f + 0.2f), P.cobble)
              .Box(new Vector3(0f, 1.0f, 0f), new Vector3(hw * 2f, 1.2f, hw * 2f), walls);
            // Дверь и крыльцо.
            lo.Box(new Vector3(0.6f, 0.95f, -hw - 0.02f), new Vector3(0.9f, 1.5f, 0.06f), P.planks)
              .Box(new Vector3(0.95f, 0.95f, -hw - 0.06f), new Vector3(0.08f, 0.08f, 0.04f), P.gold)
              .Box(new Vector3(0.6f, 0.08f, -hw - 0.4f), new Vector3(1.3f, 0.16f, 0.7f), P.cobble);
            // Окна нижнего яруса.
            lo.Box(new Vector3(-1.3f, 1.1f, -hw - 0.02f), new Vector3(0.7f, 0.55f, 0.05f), W.glass)
              .Box(new Vector3(-1.3f, 1.1f, -hw - 0.05f), new Vector3(0.06f, 0.6f, 0.03f), P.planks)
              .Box(new Vector3(-1.3f, 0.8f, -hw - 0.12f), new Vector3(0.8f, 0.1f, 0.2f), P.planks)
              .Box(new Vector3(-1.3f, 0.88f, -hw - 0.15f), new Vector3(0.6f, 0.08f, 0.12f), W.flowerRed);
            lo.Box(new Vector3(hw + 0.02f, 1.1f, 0.5f), new Vector3(0.05f, 0.55f, 0.7f), W.glass);
            // Брёвна каркаса.
            foreach (float x in new[] { -hw, hw })
                foreach (float z in new[] { -hw, hw })
                    lo.Box(new Vector3(x, 1.0f, z), new Vector3(0.22f, 1.2f, 0.22f), P.planks);

            var up = new VB();
            up.Box(new Vector3(0f, 2.3f, 0f), new Vector3(hw * 2f, 1.4f, hw * 2f), walls)
              .Box(new Vector3(0f, 1.62f, 0f), new Vector3(hw * 2f + 0.06f, 0.14f, hw * 2f + 0.06f), P.planks);
            foreach (float x in new[] { -hw, hw })
                foreach (float z in new[] { -hw, hw })
                    up.Box(new Vector3(x, 2.3f, z), new Vector3(0.22f, 1.4f, 0.22f), P.planks);
            // Диагонали фахверка на фасаде.
            up.Box(new Vector3(-1.2f, 2.3f, -hw - 0.03f), new Vector3(0.14f, 1.5f, 0.04f), P.planks, new Vector3(0f, 0f, 35f))
              .Box(new Vector3(1.2f, 2.3f, -hw - 0.03f), new Vector3(0.14f, 1.5f, 0.04f), P.planks, new Vector3(0f, 0f, -35f))
              .Box(new Vector3(0f, 2.35f, -hw - 0.03f), new Vector3(0.6f, 0.5f, 0.04f), W.glass);
            // Крыша: двускатная лесенкой вдоль X.
            for (int i = 0; i < 6; i++)
            {
                float depth = hw * 2f + 0.9f - i * 1.0f;
                if (depth <= 0.2f) break;
                up.Box(new Vector3(0f, 3.1f + i * 0.42f, 0f), new Vector3(hw * 2f + 0.8f, 0.44f, depth), roof, default, false, seed + i);
            }
            up.Box(new Vector3(0f, 3.1f + 5 * 0.42f + 0.05f, 0f), new Vector3(hw * 2f + 0.9f, 0.14f, 0.3f), P.planks);
            // Труба.
            up.Box(new Vector3(1.5f, 4.4f, 0.8f), new Vector3(0.6f, 1.6f, 0.6f), P.redBrick)
              .Box(new Vector3(1.5f, 5.25f, 0.8f), new Vector3(0.7f, 0.12f, 0.7f), P.blocks);
            lo.Spawn("World_" + id + "_Lower", "Lower", go.transform);
            up.Spawn("World_" + id + "_Upper", "Upper", go.transform);
            Collide(go, new Vector3(0f, 1.6f, 0f), new Vector3(hw * 2f + 0.2f, 3.2f, hw * 2f + 0.2f));
            return WorldPrefab(go, id);
        }

        /// <summary>Пролёт забора 2 м вдоль X.</summary>
        public static GameObject Fence(string id)
        {
            var go = new GameObject(id);
            var v = new VB();
            foreach (float x in new[] { -0.9f, 0f, 0.9f })
                v.Box(new Vector3(x, 0.45f, 0f), new Vector3(0.14f, 0.9f, 0.14f), P.bark)
                 .Box(new Vector3(x, 0.93f, 0f), new Vector3(0.1f, 0.08f, 0.1f), P.bark, new Vector3(0f, 45f, 0f));
            v.Box(new Vector3(0f, 0.65f, 0f), new Vector3(2f, 0.1f, 0.07f), P.planks)
             .Box(new Vector3(0f, 0.3f, 0f), new Vector3(2f, 0.1f, 0.07f), P.planks);
            v.Spawn("World_" + id, "Mesh", go.transform);
            Collide(go, new Vector3(0f, 0.6f, 0f), new Vector3(2f, 1.2f, 0.3f));
            return WorldPrefab(go, id);
        }

        public static GameObject Well(string id)
        {
            var go = new GameObject(id);
            var lo = new VB();
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                lo.Box(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.4f, 0.65f), new Vector3(0.6f, 0.8f, 0.28f), P.cobble, new Vector3(0f, a, 0f));
            }
            lo.Box(new Vector3(0f, 0.6f, 0f), new Vector3(1f, 0.05f, 1f), W.waterDeep);
            var up = new VB();
            foreach (float x in new[] { -0.75f, 0.75f }) up.Box(new Vector3(x, 1.3f, 0f), new Vector3(0.14f, 1.6f, 0.14f), P.bark);
            up.Box(new Vector3(0f, 1.6f, 0f), new Vector3(1.5f, 0.1f, 0.1f), P.bark)
              .Box(new Vector3(0f, 1.25f, 0f), new Vector3(0.22f, 0.25f, 0.22f), P.planks)
              .Box(new Vector3(0f, 2.15f, -0.35f), new Vector3(1.9f, 0.1f, 0.9f), W.roofRed, new Vector3(-28f, 0f, 0f))
              .Box(new Vector3(0f, 2.15f, 0.35f), new Vector3(1.9f, 0.1f, 0.9f), W.roofRed, new Vector3(28f, 0f, 0f));
            lo.Spawn("World_" + id + "_Lower", "Lower", go.transform);
            up.Spawn("World_" + id + "_Upper", "Upper", go.transform);
            Collide(go, new Vector3(0f, 0.6f, 0f), new Vector3(1.7f, 1.2f, 1.7f));
            return WorldPrefab(go, id);
        }

        public static GameObject Lamp(string id, Material flame, Color light)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.4f, 0.2f, 0.4f), P.cobble)
                .Box(new Vector3(0f, 1.4f, 0f), new Vector3(0.14f, 2.6f, 0.14f), P.iron)
                .Box(new Vector3(0.25f, 2.65f, 0f), new Vector3(0.6f, 0.07f, 0.07f), P.iron)
                .Box(new Vector3(0.5f, 2.35f, 0f), new Vector3(0.28f, 0.05f, 0.28f), P.iron)
                .Box(new Vector3(0.5f, 2.15f, 0f), new Vector3(0.22f, 0.32f, 0.22f), P.iron)
                .Box(new Vector3(0.5f, 2.15f, 0f), new Vector3(0.25f, 0.24f, 0.15f), flame)
                .Box(new Vector3(0.5f, 2.15f, 0f), new Vector3(0.15f, 0.24f, 0.25f), flame)
                .Spawn("World_" + id, "Mesh", go.transform);
            var l = AddLight(go.transform, "Light", new Vector3(0.5f, 2.1f, 0f), light, 3.5f, 8f);
            l.gameObject.AddComponent<TorchFlicker>();
            Collide(go, new Vector3(0f, 1f, 0f), new Vector3(0.4f, 2f, 0.4f));
            return WorldPrefab(go, id);
        }

        /// <summary>Прилавок торговца с навесом (Upper) и товаром.</summary>
        public static GameObject Stall(string id)
        {
            var go = new GameObject(id);
            var lo = new VB();
            lo.Box(new Vector3(0f, 0.5f, 0f), new Vector3(1.9f, 1f, 0.8f), P.planks)
              .Box(new Vector3(0f, 1.04f, -0.05f), new Vector3(2f, 0.08f, 0.95f), P.planks);
            Material[] goods = { W.flowerRed, P.glowTeal, W.flowerYellow, P.glowPurple };
            for (int i = 0; i < 4; i++)
                lo.Box(new Vector3(-0.7f + i * 0.46f, 1.2f, -0.15f), new Vector3(0.16f, 0.24f, 0.16f), goods[i])
                  .Box(new Vector3(-0.7f + i * 0.46f, 1.36f, -0.15f), new Vector3(0.08f, 0.08f, 0.08f), P.planks);
            var up = new VB();
            foreach (float x in new[] { -0.95f, 0.95f }) up.Box(new Vector3(x, 1.6f, 0.3f), new Vector3(0.12f, 2.2f, 0.12f), P.bark);
            for (int i = 0; i < 5; i++)
                up.Box(new Vector3(-0.8f + i * 0.4f, 2.6f, -0.1f), new Vector3(0.4f, 0.08f, 1.4f), i % 2 == 0 ? P.clothRed : W.plaster, new Vector3(-12f, 0f, 0f));
            lo.Spawn("World_" + id + "_Lower", "Lower", go.transform);
            up.Spawn("World_" + id + "_Upper", "Upper", go.transform);
            AddLight(go.transform, "Light", new Vector3(0f, 2.2f, -0.6f), new Color(1f, 0.85f, 0.55f), 2.5f, 6f);
            Collide(go, new Vector3(0f, 0.6f, 0.2f), new Vector3(2f, 1.2f, 1.3f));
            return WorldPrefab(go, id);
        }

        /// <summary>Сегмент ворот региона (2 м, вдоль X): створки с перекладиной и замком.</summary>
        public static GameObject Gate(string id)
        {
            var go = new GameObject(id);
            var v = new VB();
            for (int i = 0; i < 5; i++)
                v.Box(new Vector3(-0.8f + i * 0.4f, 1.2f, 0f), new Vector3(0.32f, 2.4f + (i % 2) * 0.2f, 0.16f), P.planks)
                 .Box(new Vector3(-0.8f + i * 0.4f, 2.5f + (i % 2) * 0.1f, 0f), new Vector3(0.22f, 0.22f, 0.14f), P.planks, new Vector3(0f, 0f, 45f));
            v.Box(new Vector3(0f, 0.6f, -0.1f), new Vector3(2f, 0.16f, 0.08f), P.iron)
             .Box(new Vector3(0f, 1.8f, -0.1f), new Vector3(2f, 0.16f, 0.08f), P.iron)
             .Box(new Vector3(0f, 1.2f, -0.14f), new Vector3(0.24f, 0.3f, 0.08f), P.gold);
            v.Spawn("World_" + id, "Mesh", go.transform);
            Collide(go, new Vector3(0f, 1.3f, 0f), new Vector3(2f, 2.6f, 0.4f));
            return WorldPrefab(go, id);
        }

        /// <summary>Опущенная железная решётка арки (2 м вдоль X, 3.2 м в высоту) — ворота из деревни.</summary>
        public static GameObject Portcullis(string id)
        {
            var go = new GameObject(id);
            var v = new VB();
            for (int i = 0; i < 6; i++)
            {
                float x = -0.85f + i * 0.34f;
                v.Box(new Vector3(x, 1.65f, 0f), new Vector3(0.1f, 3.1f, 0.1f), P.iron)
                 .Box(new Vector3(x, 0.06f, 0f), new Vector3(0.16f, 0.12f, 0.16f), P.steel);
            }
            for (int j = 0; j < 4; j++)
                v.Box(new Vector3(0f, 0.55f + j * 0.8f, 0f), new Vector3(2f, 0.1f, 0.14f), P.iron);
            v.Box(new Vector3(0f, 1.75f, -0.1f), new Vector3(0.3f, 0.36f, 0.06f), P.gold);
            v.Spawn("World_" + id, "Mesh", go.transform);
            Collide(go, new Vector3(0f, 1.6f, 0f), new Vector3(2f, 3.2f, 0.4f));
            return WorldPrefab(go, id);
        }

        /// <summary>Рунный барьер (2 м вдоль X): каменные столбики, светящиеся струны и руны — закрывает мост/настил.</summary>
        public static GameObject RuneBarrier(string id)
        {
            var go = new GameObject(id);
            var v = new VB();
            foreach (float x in new[] { -0.9f, 0.9f })
                v.Box(new Vector3(x, 0.9f, 0f), new Vector3(0.3f, 1.8f, 0.3f), P.ruinStone)
                 .Box(new Vector3(x, 1.86f, 0f), new Vector3(0.36f, 0.12f, 0.36f), P.runeTrimTeal)
                 .Box(new Vector3(x, 1.2f, -0.16f), new Vector3(0.14f, 0.3f, 0.04f), P.glowCyan);
            for (int j = 0; j < 4; j++)
                v.Box(new Vector3(0f, 0.35f + j * 0.42f, 0f), new Vector3(1.5f, 0.05f, 0.05f), P.glowCyan);
            for (int k = 0; k < 3; k++)
                v.Box(new Vector3(-0.45f + k * 0.45f, 0.98f, 0f), new Vector3(0.16f, 0.16f, 0.05f), P.glowCyan, new Vector3(0f, 0f, 45f));
            v.Spawn("World_" + id, "Mesh", go.transform);
            AddLight(go.transform, "Light", new Vector3(0f, 1.1f, -0.4f), new Color(0.45f, 0.85f, 1f), 1.6f, 4.5f);
            Collide(go, new Vector3(0f, 1.2f, 0f), new Vector3(2f, 2.4f, 0.4f));
            return WorldPrefab(go, id);
        }

        // ---------------------------------------------------------------- настолка
        /// <summary>Невысокий бортик доски (вместо высоких стен подземелья): видно поле, герои не выходят за край.</summary>
        public static GameObject BoardRim(string set, string id, int seed, Material main, Material trim)
        {
            var go = new GameObject("Rim_" + id);
            var v = new VB();
            v.Box(new Vector3(0f, 0.35f, 0f), new Vector3(2f, 0.7f, 2f), main, default, false, seed)
             .Box(new Vector3(0f, 0.74f, 0f), new Vector3(2.06f, 0.1f, 2.06f), trim, default, false, seed + 1);
            if (Hash(1, 1, seed) < 0.5f)
                v.Box(new Vector3((Hash(2, 1, seed) - 0.5f) * 1.2f, 0.86f, (Hash(3, 1, seed) - 0.5f) * 1.2f), new Vector3(0.3f, 0.16f, 0.3f), trim, new Vector3(0f, 45f, 0f));
            v.Spawn($"Tile_{set}_Rim_{id}", "Lower", go.transform);
            Collide(go, new Vector3(0f, 1.5f, 0f), new Vector3(2f, 3f, 2f));
            return SavePrefab(go, $"{TileDir(set)}/Rim_{id}.prefab");
        }

        /// <summary>Огромный стол, на котором лежит доска.</summary>
        public static GameObject GameTable(string id)
        {
            var go = new GameObject(id);
            var v = new VB();
            const float half = 17f;
            v.Box(new Vector3(0f, -0.45f, 0f), new Vector3(half * 2f, 0.5f, half * 2f), W.tableWood)
             .Box(new Vector3(0f, -0.25f, 0f), new Vector3(27.5f, 0.06f, 27.5f), P.clothGreenDark)
             .Box(new Vector3(0f, -0.21f, 0f), new Vector3(26.6f, 0.04f, 26.6f), P.gold);
            foreach (float x in new[] { -half + 1.2f, half - 1.2f })
                foreach (float z in new[] { -half + 1.2f, half - 1.2f })
                    v.Box(new Vector3(x, -6f, z), new Vector3(1.6f, 11f, 1.6f), W.tableWood);
            // Свеча и стопка карт у края стола.
            v.Box(new Vector3(-14.5f, 0.4f, 14.5f), new Vector3(0.5f, 1.2f, 0.5f), P.clothWhite)
             .Box(new Vector3(-14.5f, 1.15f, 14.5f), new Vector3(0.2f, 0.3f, 0.2f), P.flameGold)
             .Box(new Vector3(14f, -0.12f, -14f), new Vector3(1.4f, 0.3f, 2f), W.cardBack, new Vector3(0f, 12f, 0f));
            v.Spawn("World_" + id, "Mesh", go.transform, new Vector3(0f, 0f, 0f));
            AddLight(go.transform, "Candle", new Vector3(-14.5f, 1.8f, 14.5f), new Color(1f, 0.75f, 0.4f), 4f, 12f);
            return WorldPrefab(go, id);
        }

        // Пиксельный шрифт 3×5 для цифр на гранях (сверху вниз).
        private static readonly string[] Digits3x5 =
        {
            "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
            "111100111001111", "111100111101111", "111001010010010", "111101111101111", "111101111001111"
        };

        /// <summary>
        /// Кубик d20: икосаэдр (20 треугольных граней) цвета слоновой кости с выдавленными цифрами 1–20 и тёмной кромкой.
        /// Противоположные грани в сумме дают 21, как у настоящего кубика. DieFaces хранит грани для броска.
        /// </summary>
        public static GameObject Dice(string id)
        {
            var go = new GameObject(id);
            const float radius = 0.5f;
            float phi = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var vtx = new System.Collections.Generic.List<Vector3>();
            foreach (float a in new[] { -1f, 1f })
                foreach (float b in new[] { -phi, phi })
                {
                    vtx.Add(new Vector3(0f, a, b));
                    vtx.Add(new Vector3(a, b, 0f));
                    vtx.Add(new Vector3(b, 0f, a));
                }
            // Грани — тройки вершин, попарно соединённых рёбрами длины 2.
            var faces = new System.Collections.Generic.List<int[]>();
            for (int i = 0; i < 12; i++)
                for (int j = i + 1; j < 12; j++)
                    for (int k = j + 1; k < 12; k++)
                        if (Mathf.Abs((vtx[i] - vtx[j]).magnitude - 2f) < 0.01f && Mathf.Abs((vtx[j] - vtx[k]).magnitude - 2f) < 0.01f &&
                            Mathf.Abs((vtx[i] - vtx[k]).magnitude - 2f) < 0.01f)
                        {
                            Vector3 a = vtx[i], b = vtx[j], c = vtx[k];
                            faces.Add(Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) > 0f ? new[] { i, j, k } : new[] { i, k, j });
                        }

            // Числа: противоположные грани — n и 21−n.
            var number = new int[faces.Count];
            int next = 1;
            Vector3 Center(int f) => (vtx[faces[f][0]] + vtx[faces[f][1]] + vtx[faces[f][2]]) / 3f;
            for (int f = 0; f < faces.Count; f++)
            {
                if (number[f] != 0) continue;
                number[f] = next;
                for (int g = 0; g < faces.Count; g++)
                    if (g != f && (Center(g) + Center(f)).sqrMagnitude < 0.01f) number[g] = 21 - next;
                next++;
            }

            // Атлас 5×4 клетки по 64 px: в каждой треугольник грани с цифрой; высота — для карты нормалей.
            const int cell = 64, cols = 5, rows = 4;
            Vector2 tA = new Vector2(0.5f, 0.93f), tB = new Vector2(0.05f, 0.1f), tC = new Vector2(0.95f, 0.1f);
            const int scale = 3;
            float Bary(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                // Расстояние (в долях клетки) от p до ближайшей стороны треугольника; < 0 — снаружи.
                float D(Vector2 u, Vector2 v) { Vector2 e = v - u; Vector2 n = new Vector2(-e.y, e.x).normalized; return Vector2.Dot(p - u, n); }
                return Mathf.Min(D(a, b), Mathf.Min(D(b, c), D(c, a))) * (Vector2.Dot(new Vector2(-(b - a).y, (b - a).x), c - a) > 0f ? 1f : -1f);
            }
            int size = cell * cols;
            Color ivory = Hex("efe6cf"), edge = Hex("b8a77f"), ink = Hex("5a1a14");
            var atlasPx = new Color[size * cell * rows];
            var atlasH = new float[size * cell * rows];
            int texW = size, texH = cell * rows;
            for (int y = 0; y < texH; y++)
                for (int x = 0; x < texW; x++)
                {
                    int cx = x / cell, cy = y / cell, n = cy * cols + cx + 1;
                    var p = new Vector2((x % cell + 0.5f) / cell, (y % cell + 0.5f) / cell);
                    float d = Bary(p, tA, tB, tC) * cell;
                    Color c = ivory * (0.94f + 0.08f * Hash(x / 2, y / 2, 951));
                    float h = 0.7f;
                    if (d < 3f) { c = Color.Lerp(edge, c, Mathf.Clamp01(d / 3f)); h = 0.4f + 0.1f * d; } // скруглённая кромка
                    // Цифры по центру треугольника.
                    string s = n.ToString();
                    int w = s.Length * 3 * scale + (s.Length - 1) * scale;
                    int ox = cell / 2 - w / 2, oy = 18; // низ цифр (px от низа клетки)
                    int lx = x % cell - ox, ly = y % cell - oy;
                    for (int ch = 0; ch < s.Length; ch++)
                    {
                        int gx = lx - ch * 4 * scale;
                        if (gx < 0 || gx >= 3 * scale || ly < 0 || ly >= 5 * scale) continue;
                        if (Digits3x5[s[ch] - '0'][(4 - ly / scale) * 3 + gx / scale] == '1') { c = n == 20 ? Hex("b8860b") : n == 1 ? Hex("8c1c1c") : ink; h = 0.15f; }
                    }
                    // Точка под 6 и 9 — чтобы не путать.
                    if ((n == 6 || n == 9) && ly >= -2 * scale && ly < -scale && lx >= w / 2 - scale / 2 - 1 && lx < w / 2 + scale / 2 + 1) { c = ink; h = 0.15f; }
                    atlasPx[y * texW + x] = c;
                    atlasH[y * texW + x] = h;
                }
            var mat = MatN("V_DiceD20", TexFromArrays("DiceD20", texW, texH, atlasPx, atlasH, 4f), 0.55f, 1f, null, null, 1f);

            // Меш: у каждой грани свои 3 вершины (плоские нормали), UV — в клетку своего числа.
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            var faceN = new Vector3[20];
            var faceUp = new Vector3[20];
            float rk = radius / Mathf.Sqrt(1f + phi * phi);
            for (int f = 0; f < faces.Count; f++)
            {
                int n = number[f];
                Vector2 o = new Vector2(((n - 1) % cols) * cell, ((n - 1) / cols) * cell);
                Vector2 Uv(Vector2 t) => new Vector2((o.x + t.x * cell) / texW, (o.y + t.y * cell) / texH);
                Vector3 a = vtx[faces[f][0]] * rk, b = vtx[faces[f][1]] * rk, c = vtx[faces[f][2]] * rk;
                int s0 = verts.Count;
                // Вершина a — «верх» цифры. Лицевая грань обходится по часовой стрелке (если смотреть снаружи),
                // в атласе по часовой — верх → правый низ → левый низ, так цифра не зеркалится.
                verts.Add(a); verts.Add(b); verts.Add(c);
                Vector3 nrm = Vector3.Cross(b - a, c - a).normalized;
                uvs.Add(Uv(tA)); uvs.Add(Uv(tC)); uvs.Add(Uv(tB));
                tris.Add(s0); tris.Add(s0 + 1); tris.Add(s0 + 2);
                faceN[n - 1] = nrm;
                faceUp[n - 1] = (a - (a + b + c) / 3f).normalized;
            }
            var mesh = new Mesh { name = "Obj_" + id };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var child = new GameObject("Mesh");
            child.transform.SetParent(go.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, "Obj_" + id);
            child.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var df = go.AddComponent<DieFaces>();
            df.normals = faceN;
            df.ups = faceUp;
            return WorldPrefab(go, id);
        }

        /// <summary>Карта героя (стоя в плоскости XY): рубашка и лицевая сторона «Face» (подкрашивается цветом класса).</summary>
        public static GameObject CardModel(string id)
        {
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0f, 0.012f), new Vector3(1.1f, 1.6f, 0.024f), W.cardBack, default, true)
                .Box(new Vector3(0f, 0f, 0f), new Vector3(1.16f, 1.66f, 0.02f), P.gold)
                .Spawn("Obj_" + id + "_Back", "Back", go.transform);
            new VB()
                .Box(new Vector3(0f, 0f, -0.014f), new Vector3(1.0f, 1.5f, 0.01f), W.cardFace)
                .Spawn("Obj_" + id + "_Face", "Face", go.transform);
            return WorldPrefab(go, id);
        }
    }
}
