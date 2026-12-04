using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.EditorTools.VoxelKit;

namespace DungeonJam.EditorTools
{
    // Живность карты: курица, кролик, коза, птичка, чайка, летучая мышь. Оригинальные блочные модели.
    // Лицом по +Z. Подвижные части — отдельные объекты с шарниром: «Head» (кивает/клюёт), «WingL»/«WingR» (машут).
    // Остальное — «Body». Логика движения — Critter (runtime).
    public static partial class VoxelModels
    {
        private class CPal
        {
            public Material white, cream, red, orange, yellow, brown, brownLight, grey, greyDark, black, pink, beige, horn, batWing;
        }

        private static CPal cpal;

        private static CPal CritterPalette()
        {
            if (cpal != null && cpal.white != null) return cpal;
            var c = new CPal();
            c.white = Mat("C_Feather", Noise3("C_Feather", 16, 701, Hex("d9d6cc"), Hex("ece9e0"), Hex("fbfaf4"), 2), 0.1f);
            c.cream = Mat("C_Cream", Noise3("C_Cream", 16, 703, Hex("cbb995"), Hex("dccaa5"), Hex("eadbb9"), 2), 0.1f);
            c.red = Mat("C_Comb", null, 0.25f, 0f, null, null, Hex("c8322a"));
            c.orange = Mat("C_Beak", null, 0.3f, 0f, null, null, Hex("e8962e"));
            c.yellow = Mat("C_BeakYellow", null, 0.3f, 0f, null, null, Hex("f0c63a"));
            c.brown = Mat("C_Fur", Noise3("C_Fur", 16, 705, Hex("5e4632"), Hex("765a40"), Hex("8f7253"), 2), 0.08f);
            c.brownLight = Mat("C_FurLight", Noise3("C_FurLight", 16, 707, Hex("8a7158"), Hex("a3896c"), Hex("bba183"), 2), 0.08f);
            c.grey = Mat("C_GreyFeather", Noise3("C_GreyFeather", 16, 709, Hex("8b9199"), Hex("a2a8b0"), Hex("b8bdc4"), 2), 0.12f);
            c.greyDark = Mat("C_GreyDark", Noise3("C_GreyDark", 16, 711, Hex("3a3d42"), Hex("4a4e54"), Hex("5a5f66"), 2), 0.1f);
            c.black = Mat("C_Black", null, 0.4f, 0f, null, null, Hex("15130f"));
            c.pink = Mat("C_Pink", null, 0.3f, 0f, null, null, Hex("e59aa4"));
            c.beige = Mat("C_GoatFur", Noise3("C_GoatFur", 16, 713, Hex("b8a585"), Hex("cdbb9b"), Hex("ded0b3"), 2), 0.08f);
            c.horn = Mat("C_Horn", Noise3("C_Horn", 16, 715, Hex("4c443a"), Hex("625849"), Hex("7a6e5c"), 1), 0.3f);
            c.batWing = Mat("C_BatWing", Noise3("C_BatWing", 16, 717, Hex("1c1820"), Hex("26212b"), Hex("332c39"), 2), 0.15f);
            cpal = c;
            return c;
        }

        private static string CritterDir => $"{PrefabDir}/World/Critters";

        private static GameObject SaveCritter(GameObject go, string id) => SavePrefab(go, $"{CritterDir}/{id}.prefab");

        /// <summary>Курица ~0.5 м.</summary>
        public static GameObject Chicken(string id)
        {
            var c = CritterPalette();
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.3f, -0.02f), new Vector3(0.3f, 0.28f, 0.4f), c.white)
                .Box(new Vector3(0f, 0.42f, -0.22f), new Vector3(0.2f, 0.22f, 0.1f), c.white, new Vector3(-20f, 0f, 0f))
                .Box(new Vector3(-0.16f, 0.32f, -0.02f), new Vector3(0.04f, 0.18f, 0.26f), c.cream)
                .Box(new Vector3(0.16f, 0.32f, -0.02f), new Vector3(0.04f, 0.18f, 0.26f), c.cream)
                .Box(new Vector3(-0.07f, 0.09f, 0f), new Vector3(0.04f, 0.18f, 0.04f), c.orange)
                .Box(new Vector3(0.07f, 0.09f, 0f), new Vector3(0.04f, 0.18f, 0.04f), c.orange)
                .Box(new Vector3(-0.07f, 0.01f, 0.04f), new Vector3(0.08f, 0.02f, 0.1f), c.orange)
                .Box(new Vector3(0.07f, 0.01f, 0.04f), new Vector3(0.08f, 0.02f, 0.1f), c.orange)
                .Spawn("Obj_" + id + "_Body", "Body", go.transform, default, ShadowCastingMode.On);
            new VB()
                .Box(new Vector3(0f, 0.08f, 0.05f), new Vector3(0.16f, 0.18f, 0.16f), c.white)
                .Box(new Vector3(0f, 0.2f, 0.05f), new Vector3(0.04f, 0.08f, 0.13f), c.red)
                .Box(new Vector3(0f, 0.08f, 0.16f), new Vector3(0.06f, 0.05f, 0.08f), c.orange)
                .Box(new Vector3(0f, 0.0f, 0.13f), new Vector3(0.04f, 0.06f, 0.04f), c.red)
                .Box(new Vector3(-0.081f, 0.1f, 0.09f), new Vector3(0.01f, 0.03f, 0.03f), c.black)
                .Box(new Vector3(0.081f, 0.1f, 0.09f), new Vector3(0.01f, 0.03f, 0.03f), c.black)
                .Spawn("Obj_" + id + "_Head", "Head", go.transform, new Vector3(0f, 0.42f, 0.14f));
            return SaveCritter(go, id);
        }

        /// <summary>Кролик ~0.45 м с ушами.</summary>
        public static GameObject Rabbit(string id)
        {
            var c = CritterPalette();
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.17f, -0.04f), new Vector3(0.24f, 0.22f, 0.36f), c.brownLight)
                .Box(new Vector3(0f, 0.2f, -0.12f), new Vector3(0.28f, 0.22f, 0.18f), c.brownLight)
                .Box(new Vector3(0f, 0.24f, -0.24f), new Vector3(0.1f, 0.1f, 0.08f), c.white)
                .Box(new Vector3(-0.1f, 0.05f, -0.1f), new Vector3(0.07f, 0.1f, 0.2f), c.brown)
                .Box(new Vector3(0.1f, 0.05f, -0.1f), new Vector3(0.07f, 0.1f, 0.2f), c.brown)
                .Box(new Vector3(-0.06f, 0.06f, 0.1f), new Vector3(0.05f, 0.12f, 0.05f), c.brown)
                .Box(new Vector3(0.06f, 0.06f, 0.1f), new Vector3(0.05f, 0.12f, 0.05f), c.brown)
                .Spawn("Obj_" + id + "_Body", "Body", go.transform);
            new VB()
                .Box(new Vector3(0f, 0.04f, 0.06f), new Vector3(0.18f, 0.17f, 0.18f), c.brownLight)
                .Box(new Vector3(-0.05f, 0.22f, 0.0f), new Vector3(0.05f, 0.22f, 0.06f), c.brownLight, new Vector3(-12f, 0f, -6f))
                .Box(new Vector3(0.05f, 0.22f, 0.0f), new Vector3(0.05f, 0.22f, 0.06f), c.brownLight, new Vector3(-12f, 0f, 6f))
                .Box(new Vector3(-0.05f, 0.22f, 0.032f), new Vector3(0.03f, 0.16f, 0.01f), c.pink, new Vector3(-12f, 0f, -6f))
                .Box(new Vector3(0.05f, 0.22f, 0.032f), new Vector3(0.03f, 0.16f, 0.01f), c.pink, new Vector3(-12f, 0f, 6f))
                .Box(new Vector3(0f, 0.03f, 0.155f), new Vector3(0.05f, 0.04f, 0.02f), c.pink)
                .Box(new Vector3(-0.091f, 0.07f, 0.1f), new Vector3(0.01f, 0.035f, 0.035f), c.black)
                .Box(new Vector3(0.091f, 0.07f, 0.1f), new Vector3(0.01f, 0.035f, 0.035f), c.black)
                .Spawn("Obj_" + id + "_Head", "Head", go.transform, new Vector3(0f, 0.27f, 0.14f));
            return SaveCritter(go, id);
        }

        /// <summary>Горная коза ~1 м с рогами и бородкой.</summary>
        public static GameObject Goat(string id)
        {
            var c = CritterPalette();
            var go = new GameObject(id);
            var b = new VB()
                .Box(new Vector3(0f, 0.62f, -0.05f), new Vector3(0.48f, 0.46f, 0.85f), c.beige)
                .Box(new Vector3(0f, 0.86f, -0.05f), new Vector3(0.36f, 0.06f, 0.7f), c.brownLight)
                .Box(new Vector3(0f, 0.78f, -0.5f), new Vector3(0.12f, 0.16f, 0.08f), c.beige, new Vector3(-35f, 0f, 0f));
            foreach (float x in new[] { -0.15f, 0.15f })
            foreach (float z in new[] { -0.33f, 0.25f })
            {
                b.Box(new Vector3(x, 0.22f, z), new Vector3(0.12f, 0.42f, 0.12f), c.beige)
                 .Box(new Vector3(x, 0.04f, z), new Vector3(0.13f, 0.08f, 0.13f), c.greyDark);
            }
            b.Spawn("Obj_" + id + "_Body", "Body", go.transform);
            new VB()
                .Box(new Vector3(0f, -0.02f, 0.02f), new Vector3(0.22f, 0.28f, 0.2f), c.beige)
                .Box(new Vector3(0f, 0.06f, 0.18f), new Vector3(0.22f, 0.22f, 0.3f), c.beige)
                .Box(new Vector3(0f, 0.02f, 0.34f), new Vector3(0.16f, 0.14f, 0.06f), c.greyDark)
                .Box(new Vector3(0f, -0.13f, 0.28f), new Vector3(0.08f, 0.16f, 0.07f), c.white)
                .Box(new Vector3(-0.07f, 0.25f, 0.06f), new Vector3(0.06f, 0.24f, 0.06f), c.horn, new Vector3(-35f, 0f, -8f))
                .Box(new Vector3(0.07f, 0.25f, 0.06f), new Vector3(0.06f, 0.24f, 0.06f), c.horn, new Vector3(-35f, 0f, 8f))
                .Box(new Vector3(-0.15f, 0.14f, 0.1f), new Vector3(0.12f, 0.05f, 0.07f), c.beige, new Vector3(0f, 0f, -20f))
                .Box(new Vector3(0.15f, 0.14f, 0.1f), new Vector3(0.12f, 0.05f, 0.07f), c.beige, new Vector3(0f, 0f, 20f))
                .Box(new Vector3(-0.111f, 0.1f, 0.22f), new Vector3(0.01f, 0.04f, 0.05f), c.black)
                .Box(new Vector3(0.111f, 0.1f, 0.22f), new Vector3(0.01f, 0.04f, 0.05f), c.black)
                .Spawn("Obj_" + id + "_Head", "Head", go.transform, new Vector3(0f, 0.86f, 0.38f));
            return SaveCritter(go, id);
        }

        /// <summary>Маленькая луговая птичка ~0.3 м: бурая спинка, светлая грудка.</summary>
        public static GameObject Bird(string id)
        {
            var c = CritterPalette();
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.13f, 0.12f, 0.22f), c.brown)
                .Box(new Vector3(0f, 0.08f, 0.04f), new Vector3(0.11f, 0.08f, 0.14f), c.cream)
                .Box(new Vector3(0f, 0.13f, -0.15f), new Vector3(0.08f, 0.025f, 0.12f), c.brown, new Vector3(-15f, 0f, 0f))
                .Box(new Vector3(0f, 0.19f, 0.1f), new Vector3(0.1f, 0.1f, 0.1f), c.brown)
                .Box(new Vector3(0f, 0.18f, 0.17f), new Vector3(0.03f, 0.03f, 0.05f), c.yellow)
                .Box(new Vector3(-0.051f, 0.2f, 0.12f), new Vector3(0.01f, 0.02f, 0.02f), c.black)
                .Box(new Vector3(0.051f, 0.2f, 0.12f), new Vector3(0.01f, 0.02f, 0.02f), c.black)
                .Box(new Vector3(-0.03f, 0.02f, 0f), new Vector3(0.015f, 0.05f, 0.015f), c.orange)
                .Box(new Vector3(0.03f, 0.02f, 0f), new Vector3(0.015f, 0.05f, 0.015f), c.orange)
                .Spawn("Obj_" + id + "_Body", "Body", go.transform);
            Wing(go, id, "WingL", -1f, new Vector3(-0.06f, 0.13f, 0f), new Vector3(0.18f, 0.02f, 0.13f), c.brown, c.brownLight);
            Wing(go, id, "WingR", 1f, new Vector3(0.06f, 0.13f, 0f), new Vector3(0.18f, 0.02f, 0.13f), c.brown, c.brownLight);
            return SaveCritter(go, id);
        }

        /// <summary>Чайка: белое тело, серые крылья с тёмными кончиками, жёлтый клюв. Размах ~1.3 м.</summary>
        public static GameObject Gull(string id)
        {
            var c = CritterPalette();
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0f, 0f), new Vector3(0.2f, 0.18f, 0.5f), c.white)
                .Box(new Vector3(0f, 0.06f, 0.3f), new Vector3(0.15f, 0.15f, 0.16f), c.white)
                .Box(new Vector3(0f, 0.04f, 0.42f), new Vector3(0.04f, 0.04f, 0.1f), c.yellow)
                .Box(new Vector3(0f, 0.02f, -0.3f), new Vector3(0.16f, 0.03f, 0.14f), c.grey)
                .Box(new Vector3(-0.076f, 0.09f, 0.33f), new Vector3(0.01f, 0.025f, 0.025f), c.black)
                .Box(new Vector3(0.076f, 0.09f, 0.33f), new Vector3(0.01f, 0.025f, 0.025f), c.black)
                .Spawn("Obj_" + id + "_Body", "Body", go.transform);
            Wing(go, id, "WingL", -1f, new Vector3(-0.09f, 0.04f, 0.02f), new Vector3(0.6f, 0.03f, 0.22f), c.grey, c.greyDark);
            Wing(go, id, "WingR", 1f, new Vector3(0.09f, 0.04f, 0.02f), new Vector3(0.6f, 0.03f, 0.22f), c.grey, c.greyDark);
            return SaveCritter(go, id);
        }

        /// <summary>Летучая мышь: тёмное тельце с ушками, перепончатые крылья.</summary>
        public static GameObject Bat(string id)
        {
            var c = CritterPalette();
            var go = new GameObject(id);
            new VB()
                .Box(new Vector3(0f, 0f, 0f), new Vector3(0.12f, 0.12f, 0.2f), c.greyDark)
                .Box(new Vector3(0f, 0.03f, 0.12f), new Vector3(0.1f, 0.09f, 0.08f), c.greyDark)
                .Box(new Vector3(-0.03f, 0.1f, 0.12f), new Vector3(0.03f, 0.07f, 0.02f), c.batWing)
                .Box(new Vector3(0.03f, 0.1f, 0.12f), new Vector3(0.03f, 0.07f, 0.02f), c.batWing)
                .Spawn("Obj_" + id + "_Body", "Body", go.transform, default, ShadowCastingMode.Off);
            Wing(go, id, "WingL", -1f, new Vector3(-0.05f, 0.02f, 0f), new Vector3(0.34f, 0.015f, 0.2f), c.batWing, c.greyDark, true);
            Wing(go, id, "WingR", 1f, new Vector3(0.05f, 0.02f, 0f), new Vector3(0.34f, 0.015f, 0.2f), c.batWing, c.greyDark, true);
            return SaveCritter(go, id);
        }

        /// <summary>Крыло: шарнир у плеча, плоскость наружу по X, кончик — другим материалом.</summary>
        private static void Wing(GameObject go, string id, string name, float side, Vector3 shoulder, Vector3 size, Material mat, Material tip, bool noShadow = false)
        {
            float inner = size.x * 0.7f, outer = size.x - inner;
            new VB()
                .Box(new Vector3(side * inner * 0.5f, 0f, 0f), new Vector3(inner, size.y, size.z), mat)
                .Box(new Vector3(side * (inner + outer * 0.5f), 0f, -size.z * 0.1f), new Vector3(outer, size.y, size.z * 0.75f), tip)
                .Spawn("Obj_" + id + "_" + name, name, go.transform, shoulder, noShadow ? ShadowCastingMode.Off : ShadowCastingMode.On);
        }

        /// <summary>Все модели живности (пересоздаются при каждой сборке сцены — это быстро).</summary>
        public static GameObject[] BuildCritters()
        {
            cpal = null;
            return new[]
            {
                Chicken("C_Chicken"),
                Rabbit("C_Rabbit"),
                Goat("C_Goat"),
                Bird("C_Bird"),
                Gull("C_Gull"),
                Bat("C_Bat"),
            };
        }
    }
}
