using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.EditorTools.VoxelKit;

namespace DungeonJam.EditorTools
{
    // Аукцион и инкубатор на площади деревни + яйца трёх редкостей. Оригинальные блочные модели.
    // Помост: начало координат — передний край по центру, сцена уходит в -Z, толпа стоит в +Z.
    // Якоря для рантайма: «Lectern» (аукционист), «LotSpot» (яйцо-лот), «Crowd0..5» (толпа), у инкубатора «Slot0..2».
    public static partial class VoxelModels
    {
        private class MPal
        {
            public Material plank, plankDark, post, clothRed, clothGold, clothBlue, straw, brass, lamp,
                eggCream, eggSpeck, eggBlue, eggSpot, eggGold, eggVein;
        }

        private static MPal mpal;

        private static MPal MarketPalette()
        {
            if (mpal != null && mpal.plank != null) return mpal;
            Material N(string n, int seed, string a, string b, string c, float s = 0.1f) => Mat(n, Noise3(n, 16, seed, Hex(a), Hex(b), Hex(c), 2), s);
            Material F(string n, string hex, float s = 0.3f) => Mat(n, null, s, 0f, null, null, Hex(hex));
            mpal = new MPal
            {
                plank = N("M_Plank", 901, "7a5634", "8c6440", "9c724b"),
                plankDark = N("M_PlankDark", 903, "4a3220", "57402a", "634a31"),
                post = N("M_Post", 905, "3e2b1b", "4a3422", "553c28"),
                clothRed = N("M_ClothRed", 907, "8e2420", "a52c26", "b8352d", 0.05f),
                clothGold = N("M_ClothGold", 909, "c4952e", "d6a83a", "e3b94b", 0.05f),
                clothBlue = N("M_ClothBlue", 911, "2a4f86", "325c99", "3c69aa", 0.05f),
                straw = N("M_Straw", 913, "c8a54d", "d9b85c", "e6c86e", 0.02f),
                brass = Mat("M_Brass", null, 0.7f, 0.6f, null, null, Hex("b8893a")),
                lamp = Mat("M_Lamp", null, 0.5f, 0f, new Color(3f, 1.6f, 0.5f), null, Hex("ffcf7a")),
                eggCream = N("M_EggCream", 915, "e6dcc4", "efe6d1", "f7f0e0", 0.25f),
                eggSpeck = F("M_EggSpeck", "8a6a4a"),
                eggBlue = N("M_EggBlue", 917, "4f86c9", "5c95d8", "6ba5e6", 0.35f),
                eggSpot = F("M_EggSpot", "e8f3ff", 0.4f),
                eggGold = Mat("M_EggGold", Noise3("M_EggGold", 16, 919, Hex("d29a24"), Hex("e3ad33"), Hex("f0c24a"), 2), 0.6f, 0.4f, new Color(0.5f, 0.3f, 0.05f)),
                eggVein = Mat("M_EggVein", null, 0.5f, 0f, new Color(3.5f, 0.9f, 0.2f), null, Hex("ff6a2a")),
            };
            return mpal;
        }

        private static Transform Anchor(Transform parent, string name, Vector3 pos, float yaw = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        /// <summary>Яйцо ~0.5 м из слоёв: шире к середине, острее к верху.</summary>
        public static GameObject Egg(string id, Rarity rarity)
        {
            var c = MarketPalette();
            Material shell = rarity == Rarity.Legendary ? c.eggGold : rarity == Rarity.Common ? c.eggCream : c.eggBlue;
            Material dot = rarity == Rarity.Legendary ? c.eggVein : rarity == Rarity.Common ? c.eggSpeck : c.eggSpot;
            var go = new GameObject(id);
            var v = new VB();
            float[] widths = { 0.22f, 0.32f, 0.36f, 0.34f, 0.28f, 0.18f };
            float y = 0f, h = 0.085f;
            foreach (var w in widths)
            {
                v.Box(new Vector3(0f, y + h * 0.5f, 0f), new Vector3(w, h, w), shell);
                y += h;
            }
            // Крапинки / пятна / огненные прожилки на гранях.
            var rng = new System.Random(id.GetHashCode());
            int count = rarity == Rarity.Legendary ? 10 : 8;
            for (int i = 0; i < count; i++)
            {
                int layer = 1 + rng.Next(4);
                float w = widths[layer] * 0.5f + 0.005f;
                float yy = layer * h + h * 0.5f;
                float off = (float)(rng.NextDouble() - 0.5) * widths[layer] * 0.6f;
                Vector3 size = rarity == Rarity.Legendary ? new Vector3(0.02f, h * 1.6f, 0.03f) : new Vector3(0.05f, 0.04f, 0.05f);
                switch (rng.Next(4))
                {
                    case 0: v.Box(new Vector3(w, yy, off), new Vector3(0.01f, size.y, size.z), dot); break;
                    case 1: v.Box(new Vector3(-w, yy, off), new Vector3(0.01f, size.y, size.z), dot); break;
                    case 2: v.Box(new Vector3(off, yy, w), new Vector3(size.z, size.y, 0.01f), dot); break;
                    default: v.Box(new Vector3(off, yy, -w), new Vector3(size.z, size.y, 0.01f), dot); break;
                }
            }
            v.Spawn($"Obj_{id}", "Shell", go.transform, default, ShadowCastingMode.On);
            if (rarity == Rarity.Legendary) AddLight(go.transform, "Glow", new Vector3(0f, 0.3f, 0f), new Color(1f, 0.55f, 0.2f), 1.6f, 1.6f);
            if (rarity == Rarity.Rare) AddLight(go.transform, "Glow", new Vector3(0f, 0.3f, 0f), new Color(0.4f, 0.65f, 1f), 1f, 1.2f);
            return SavePrefab(go, $"{PrefabDir}/World/Eggs/{id}.prefab");
        }

        /// <summary>Помост аукциона: настил со ступенями, кафедра, постамент лота, арка с флажками, лавки для толпы.</summary>
        public static GameObject AuctionStage(string id)
        {
            var c = MarketPalette();
            var go = new GameObject(id);
            const float W = 5f, D = 3f, H = 0.5f;
            var v = new VB()
                .Box(new Vector3(0f, H * 0.5f, -D * 0.5f), new Vector3(W, H, D), c.plank)
                .Box(new Vector3(0f, H + 0.02f, -D * 0.5f), new Vector3(W + 0.1f, 0.04f, D + 0.1f), c.plankDark)
                .Box(new Vector3(0f, 0.12f, 0.25f), new Vector3(1.6f, 0.24f, 0.5f), c.plank)                      // ступень
                // Кафедра аукциониста.
                .Box(new Vector3(1.3f, H + 0.5f, -1.4f), new Vector3(0.8f, 1f, 0.5f), c.plankDark)
                .Box(new Vector3(1.3f, H + 1.03f, -1.35f), new Vector3(0.95f, 0.07f, 0.62f), c.plank)
                .Box(new Vector3(1.3f, H + 0.6f, -1.14f), new Vector3(0.6f, 0.5f, 0.02f), c.clothRed)
                .Box(new Vector3(1.55f, H + 1.1f, -1.25f), new Vector3(0.1f, 0.08f, 0.24f), c.brass)            // молоток
                .Box(new Vector3(1.55f, H + 1.1f, -1.42f), new Vector3(0.04f, 0.04f, 0.22f), c.post)
                // Постамент лота с бархатом.
                .Box(new Vector3(-0.7f, H + 0.45f, -1.2f), new Vector3(0.5f, 0.9f, 0.5f), c.plankDark)
                .Box(new Vector3(-0.7f, H + 0.93f, -1.2f), new Vector3(0.66f, 0.06f, 0.66f), c.clothRed)
                .Box(new Vector3(-0.7f, H + 0.98f, -1.2f), new Vector3(0.4f, 0.04f, 0.4f), c.clothGold);
            // Арка с флажками.
            foreach (float x in new[] { -W * 0.5f + 0.15f, W * 0.5f - 0.15f })
                v.Box(new Vector3(x, H + 1.5f, -D + 0.2f), new Vector3(0.18f, 3f, 0.18f), c.post);
            v.Box(new Vector3(0f, H + 3f, -D + 0.2f), new Vector3(W, 0.18f, 0.18f), c.post)
             .Box(new Vector3(0f, H + 2.55f, -D + 0.22f), new Vector3(3.4f, 0.7f, 0.06f), c.clothBlue)
             .Box(new Vector3(0f, H + 2.55f, -D + 0.18f), new Vector3(3.6f, 0.08f, 0.06f), c.clothGold);
            for (int i = 0; i < 9; i++)
            {
                float x = -W * 0.5f + 0.4f + i * (W - 0.8f) / 8f;
                v.Box(new Vector3(x, H + 2.82f, -D + 0.2f), new Vector3(0.22f, 0.26f, 0.03f), i % 2 == 0 ? c.clothRed : c.clothGold, new Vector3(0f, 0f, 45f));
            }
            // Лавки толпы.
            v.Box(new Vector3(-1.4f, 0.22f, 4.6f), new Vector3(1.6f, 0.08f, 0.36f), c.plank)
             .Box(new Vector3(-2f, 0.1f, 4.6f), new Vector3(0.1f, 0.2f, 0.3f), c.post)
             .Box(new Vector3(-0.8f, 0.1f, 4.6f), new Vector3(0.1f, 0.2f, 0.3f), c.post);
            v.Spawn($"Obj_{id}", "Stage", go.transform, default, ShadowCastingMode.On);

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, H * 0.5f, -D * 0.5f);
            col.size = new Vector3(W, H, D);

            AddLight(go.transform, "StageLight", new Vector3(0f, H + 2.4f, -1f), new Color(1f, 0.8f, 0.5f), 1.4f, 5f);
            Anchor(go.transform, "Lectern", new Vector3(1.3f, H, -1.95f));
            Anchor(go.transform, "LotSpot", new Vector3(-0.7f, H + 1f, -1.2f));
            Vector3[] crowd =
            {
                new Vector3(-1.6f, 0f, 2.2f), new Vector3(0.1f, 0f, 2.6f), new Vector3(1.7f, 0f, 2.1f),
                new Vector3(-2.4f, 0f, 3.6f), new Vector3(0.9f, 0f, 3.8f), new Vector3(2.6f, 0f, 3.4f),
            };
            for (int i = 0; i < crowd.Length; i++) Anchor(go.transform, "Crowd" + i, crowd[i], 180f);
            return SavePrefab(go, $"{PrefabDir}/World/{id}.prefab");
        }

        /// <summary>Инкубатор: ящик с соломой, три гнезда под стеклянным колпаком, тёплая лампа.</summary>
        public static GameObject Incubator(string id)
        {
            var c = MarketPalette();
            var go = new GameObject(id);
            var v = new VB()
                .Box(new Vector3(0f, 0.3f, 0f), new Vector3(2f, 0.6f, 1f), c.plankDark)
                .Box(new Vector3(0f, 0.62f, 0f), new Vector3(1.9f, 0.06f, 0.9f), c.straw)
                .Box(new Vector3(0f, 0.35f, 0.505f), new Vector3(1.7f, 0.12f, 0.02f), c.brass);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.62f + i * 0.62f;
                v.Box(new Vector3(x, 0.67f, 0f), new Vector3(0.48f, 0.06f, 0.48f), c.straw)
                 .Box(new Vector3(x, 0.72f, 0.2f), new Vector3(0.48f, 0.06f, 0.08f), c.straw)
                 .Box(new Vector3(x, 0.72f, -0.2f), new Vector3(0.48f, 0.06f, 0.08f), c.straw);
            }
            // Каркас колпака и крыша.
            foreach (var (x, z) in new[] { (-0.95f, -0.45f), (0.95f, -0.45f), (-0.95f, 0.45f), (0.95f, 0.45f) })
                v.Box(new Vector3(x, 1.05f, z), new Vector3(0.06f, 0.9f, 0.06f), c.brass);
            // Открытый верх (яйца видно сверху): рама, перекладина и лампа на ней.
            v.Box(new Vector3(0f, 1.52f, -0.45f), new Vector3(1.96f, 0.06f, 0.06f), c.brass)
             .Box(new Vector3(0f, 1.52f, 0.45f), new Vector3(1.96f, 0.06f, 0.06f), c.brass)
             .Box(new Vector3(-0.95f, 1.52f, 0f), new Vector3(0.06f, 0.06f, 0.96f), c.brass)
             .Box(new Vector3(0.95f, 1.52f, 0f), new Vector3(0.06f, 0.06f, 0.96f), c.brass)
             .Box(new Vector3(0f, 1.52f, 0f), new Vector3(1.96f, 0.05f, 0.05f), c.brass)
             .Box(new Vector3(0f, 1.42f, 0f), new Vector3(0.2f, 0.12f, 0.2f), c.lamp);
            v.Spawn($"Obj_{id}", "Body", go.transform, default, ShadowCastingMode.On);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.8f, 0f);
            col.size = new Vector3(2.1f, 1.6f, 1.1f);
            AddLight(go.transform, "Warm", new Vector3(0f, 1.2f, 0f), new Color(1f, 0.6f, 0.25f), 1.6f, 3f);
            for (int i = 0; i < 3; i++) Anchor(go.transform, "Slot" + i, new Vector3(-0.62f + i * 0.62f, 0.7f, 0f));
            return SavePrefab(go, $"{PrefabDir}/World/{id}.prefab");
        }
    }
}
