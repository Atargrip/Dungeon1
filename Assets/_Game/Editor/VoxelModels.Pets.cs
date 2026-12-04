using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.EditorTools.VoxelKit;

namespace DungeonJam.EditorTools
{
    // Питомцы: собака, волк, кабан, тигр, медведь, дракон. Оригинальные блочные модели, лицом по +Z.
    // Подвижные части с шарнирами (их оживляет PetBuddy): «Body», «Head», «Tail», «LegFL/FR/BL/BR» (шарнир у бедра),
    // у дракона ещё «WingL»/«WingR». Модель возвращается объектом сцены — билдер кладёт её в префаб бойца.
    public static partial class VoxelModels
    {
        private class PetPal
        {
            public Material dog, dogLight, dogDark, wolf, wolfLight, wolfDark, boar, boarDark, boarSnout, tusk,
                tiger, tigerStripe, tigerWhite, bear, bearMuzzle, dragon, dragonBelly, dragonWing, dragonHorn,
                nose, eye, eyeFire, tongue, claw;
        }

        private static PetPal petPal;

        private static PetPal PetPalette()
        {
            if (petPal != null && petPal.dog != null) return petPal;
            Material Fur(string n, int seed, string a, string b, string c) => Mat(n, Noise3(n, 16, seed, Hex(a), Hex(b), Hex(c), 2), 0.08f);
            Material Flat(string n, string hex, float smooth = 0.3f) => Mat(n, null, smooth, 0f, null, null, Hex(hex));
            var p = new PetPal
            {
                dog = Fur("Pet_DogFur", 801, "9a6a3c", "b07d4a", "c38f58"),
                dogLight = Fur("Pet_DogLight", 803, "d8c3a0", "e6d4b4", "f1e3c8"),
                dogDark = Fur("Pet_DogDark", 805, "5a3b22", "6b472a", "7c5533"),
                wolf = Fur("Pet_WolfFur", 807, "6c7178", "7f858c", "959ba2"),
                wolfLight = Fur("Pet_WolfLight", 809, "b9bcc0", "cdd0d3", "dfe1e3"),
                wolfDark = Fur("Pet_WolfDark", 811, "3b3e43", "474b50", "54595e"),
                boar = Fur("Pet_BoarFur", 813, "4e3a2c", "5c4534", "6b513e"),
                boarDark = Fur("Pet_BoarBristle", 815, "2a201a", "33281f", "3d3026"),
                boarSnout = Flat("Pet_BoarSnout", "c98d86"),
                tusk = Flat("Pet_Tusk", "efe6cf", 0.5f),
                tiger = Fur("Pet_TigerFur", 817, "d9761f", "e88a2c", "f29b3d"),
                tigerStripe = Flat("Pet_TigerStripe", "1c140e", 0.15f),
                tigerWhite = Fur("Pet_TigerWhite", 819, "e9e4d8", "f2eee4", "fbf8f0"),
                bear = Fur("Pet_BearFur", 821, "4a3020", "573a27", "66452f"),
                bearMuzzle = Fur("Pet_BearMuzzle", 823, "8b6a4c", "9c7a5a", "ad8a69"),
                dragon = Mat("Pet_DragonScale", Noise3("Pet_DragonScale", 16, 825, Hex("8e1f1a"), Hex("a8291f"), Hex("c23827"), 2), 0.35f),
                dragonBelly = Mat("Pet_DragonBelly", Noise3("Pet_DragonBelly", 16, 827, Hex("d8a33a"), Hex("e6b54a"), Hex("f0c65e"), 2), 0.3f),
                dragonWing = Mat("Pet_DragonWing", Noise3("Pet_DragonWing", 16, 829, Hex("5c1414"), Hex("6e1a18"), Hex("80221d"), 2), 0.2f),
                dragonHorn = Flat("Pet_DragonHorn", "e8dcc0", 0.45f),
                nose = Flat("Pet_Nose", "15110e", 0.6f),
                eye = Flat("Pet_Eye", "0f0d0b", 0.7f),
                eyeFire = Mat("Pet_EyeFire", null, 0.5f, 0f, new Color(3f, 1.6f, 0.2f), null, Hex("ffcf4a")),
                tongue = Flat("Pet_Tongue", "d8606a"),
                claw = Flat("Pet_Claw", "2a2622", 0.4f),
            };
            petPal = p;
            return p;
        }

        /// <summary>Общий каркас четвероногого: туловище, четыре лапы на шарнирах, голова и хвост — через колбэки.</summary>
        private static GameObject Quadruped(string id, float bodyW, float bodyH, float bodyL, float legH, float legW,
            Material fur, Material belly, Material legMat, Material paw,
            System.Func<VB, VB> extraBody, System.Func<VB, VB> head, Vector3 headPivot, System.Func<VB, VB> tail, Vector3 tailPivot)
        {
            var go = new GameObject(id);
            float bodyY = legH + bodyH * 0.5f;
            var bv = new VB()
                .Box(new Vector3(0f, bodyY, 0f), new Vector3(bodyW, bodyH, bodyL), fur)
                .Box(new Vector3(0f, legH + bodyH * 0.08f, 0f), new Vector3(bodyW * 0.82f, bodyH * 0.18f, bodyL * 0.78f), belly);
            if (extraBody != null) bv = extraBody(bv);
            bv.Spawn($"Obj_{id}_Body", "Body", go.transform, default, ShadowCastingMode.On);
            float lx = bodyW * 0.5f - legW * 0.5f, lz = bodyL * 0.5f - legW * 0.75f;
            foreach (var (n, x, z) in new[] { ("LegFL", -lx, lz), ("LegFR", lx, lz), ("LegBL", -lx, -lz), ("LegBR", lx, -lz) })
                new VB()
                    .Box(new Vector3(0f, -legH * 0.5f + 0.03f, 0f), new Vector3(legW, legH + 0.06f, legW), legMat)
                    .Box(new Vector3(0f, -legH + 0.035f, 0.02f), new Vector3(legW * 1.12f, 0.07f, legW * 1.3f), paw)
                    .Spawn($"Obj_{id}_{n}", n, go.transform, new Vector3(x, legH, z));
            head(new VB()).Spawn($"Obj_{id}_Head", "Head", go.transform, headPivot);
            if (tail != null) tail(new VB()).Spawn($"Obj_{id}_Tail", "Tail", go.transform, tailPivot);
            return go;
        }

        /// <summary>Собака ~0.65 м в холке: висячие уши, светлая морда, хвост бубликом.</summary>
        public static GameObject PetDog(string id)
        {
            var c = PetPalette();
            const float legH = 0.3f, bodyH = 0.3f, bodyL = 0.62f;
            return Quadruped(id, 0.32f, bodyH, bodyL, legH, 0.1f, c.dog, c.dogLight, c.dog, c.dogLight,
                v => v.Box(new Vector3(0f, legH + bodyH * 0.55f, bodyL * 0.42f), new Vector3(0.3f, 0.24f, 0.12f), c.dogLight),
                v => v
                    .Box(new Vector3(0f, 0.08f, 0.08f), new Vector3(0.28f, 0.26f, 0.26f), c.dog)
                    .Box(new Vector3(0f, 0.01f, 0.26f), new Vector3(0.16f, 0.13f, 0.16f), c.dogLight)
                    .Box(new Vector3(0f, 0.06f, 0.345f), new Vector3(0.08f, 0.06f, 0.04f), c.nose)
                    .Box(new Vector3(0f, -0.06f, 0.3f), new Vector3(0.06f, 0.02f, 0.08f), c.tongue)
                    .Box(new Vector3(-0.155f, 0.06f, 0.05f), new Vector3(0.05f, 0.2f, 0.12f), c.dogDark, new Vector3(0f, 0f, 12f))
                    .Box(new Vector3(0.155f, 0.06f, 0.05f), new Vector3(0.05f, 0.2f, 0.12f), c.dogDark, new Vector3(0f, 0f, -12f))
                    .Box(new Vector3(-0.07f, 0.13f, 0.215f), new Vector3(0.05f, 0.05f, 0.02f), c.eye)
                    .Box(new Vector3(0.07f, 0.13f, 0.215f), new Vector3(0.05f, 0.05f, 0.02f), c.eye),
                new Vector3(0f, legH + bodyH * 0.85f, bodyL * 0.5f),
                v => v
                    .Box(new Vector3(0f, 0.08f, -0.06f), new Vector3(0.07f, 0.07f, 0.18f), c.dog, new Vector3(-45f, 0f, 0f))
                    .Box(new Vector3(0f, 0.17f, -0.1f), new Vector3(0.08f, 0.08f, 0.08f), c.dogLight),
                new Vector3(0f, legH + bodyH * 0.8f, -bodyL * 0.5f));
        }

        /// <summary>Волк ~0.8 м: серый, острые уши торчком, длинная морда, пушистый хвост и грива.</summary>
        public static GameObject PetWolf(string id)
        {
            var c = PetPalette();
            const float legH = 0.38f, bodyH = 0.34f, bodyL = 0.78f;
            return Quadruped(id, 0.34f, bodyH, bodyL, legH, 0.11f, c.wolf, c.wolfLight, c.wolf, c.wolfDark,
                v => v
                    .Box(new Vector3(0f, legH + bodyH * 0.6f, bodyL * 0.3f), new Vector3(0.4f, 0.4f, 0.26f), c.wolf)
                    .Box(new Vector3(0f, legH + bodyH * 0.95f, -bodyL * 0.05f), new Vector3(0.18f, 0.06f, 0.5f), c.wolfDark),
                v => v
                    .Box(new Vector3(0f, 0.08f, 0.08f), new Vector3(0.28f, 0.26f, 0.26f), c.wolf)
                    .Box(new Vector3(0f, 0.0f, 0.3f), new Vector3(0.15f, 0.12f, 0.24f), c.wolfLight)
                    .Box(new Vector3(0f, 0.05f, 0.42f), new Vector3(0.07f, 0.06f, 0.04f), c.nose)
                    .Box(new Vector3(-0.09f, 0.26f, 0.04f), new Vector3(0.08f, 0.14f, 0.06f), c.wolfDark, new Vector3(0f, 0f, 10f))
                    .Box(new Vector3(0.09f, 0.26f, 0.04f), new Vector3(0.08f, 0.14f, 0.06f), c.wolfDark, new Vector3(0f, 0f, -10f))
                    .Box(new Vector3(-0.07f, 0.13f, 0.215f), new Vector3(0.06f, 0.035f, 0.02f), c.eyeFire)
                    .Box(new Vector3(0.07f, 0.13f, 0.215f), new Vector3(0.06f, 0.035f, 0.02f), c.eyeFire),
                new Vector3(0f, legH + bodyH * 0.9f, bodyL * 0.5f + 0.06f),
                v => v
                    .Box(new Vector3(0f, -0.02f, -0.16f), new Vector3(0.13f, 0.13f, 0.34f), c.wolf, new Vector3(25f, 0f, 0f))
                    .Box(new Vector3(0f, -0.12f, -0.3f), new Vector3(0.1f, 0.1f, 0.1f), c.wolfLight, new Vector3(25f, 0f, 0f)),
                new Vector3(0f, legH + bodyH * 0.85f, -bodyL * 0.5f));
        }

        /// <summary>Кабан ~0.75 м: массивный, на коротких ногах, щетина по хребту, клыки и пятачок.</summary>
        public static GameObject PetBoar(string id)
        {
            var c = PetPalette();
            const float legH = 0.26f, bodyH = 0.46f, bodyL = 0.82f;
            return Quadruped(id, 0.46f, bodyH, bodyL, legH, 0.13f, c.boar, c.boar, c.boarDark, c.claw,
                v => v
                    .Box(new Vector3(0f, legH + bodyH * 0.6f, bodyL * 0.22f), new Vector3(0.5f, 0.52f, 0.36f), c.boar)
                    .Box(new Vector3(0f, legH + bodyH + 0.07f, bodyL * 0.12f), new Vector3(0.1f, 0.12f, 0.6f), c.boarDark)
                    .Box(new Vector3(0f, legH + bodyH + 0.04f, -bodyL * 0.25f), new Vector3(0.08f, 0.08f, 0.3f), c.boarDark),
                v => v
                    .Box(new Vector3(0f, 0.0f, 0.1f), new Vector3(0.34f, 0.32f, 0.26f), c.boar)
                    .Box(new Vector3(0f, -0.06f, 0.27f), new Vector3(0.18f, 0.16f, 0.12f), c.boar)
                    .Box(new Vector3(0f, -0.06f, 0.34f), new Vector3(0.16f, 0.12f, 0.03f), c.boarSnout)
                    .Box(new Vector3(-0.11f, -0.05f, 0.31f), new Vector3(0.035f, 0.12f, 0.035f), c.tusk, new Vector3(-20f, 0f, 15f))
                    .Box(new Vector3(0.11f, -0.05f, 0.31f), new Vector3(0.035f, 0.12f, 0.035f), c.tusk, new Vector3(-20f, 0f, -15f))
                    .Box(new Vector3(-0.13f, 0.17f, 0.02f), new Vector3(0.08f, 0.1f, 0.05f), c.boarDark, new Vector3(0f, 0f, 25f))
                    .Box(new Vector3(0.13f, 0.17f, 0.02f), new Vector3(0.08f, 0.1f, 0.05f), c.boarDark, new Vector3(0f, 0f, -25f))
                    .Box(new Vector3(-0.09f, 0.07f, 0.235f), new Vector3(0.04f, 0.04f, 0.02f), c.eyeFire)
                    .Box(new Vector3(0.09f, 0.07f, 0.235f), new Vector3(0.04f, 0.04f, 0.02f), c.eyeFire),
                new Vector3(0f, legH + bodyH * 0.55f, bodyL * 0.5f),
                v => v.Box(new Vector3(0f, -0.06f, -0.04f), new Vector3(0.04f, 0.14f, 0.04f), c.boarDark, new Vector3(-20f, 0f, 0f)),
                new Vector3(0f, legH + bodyH * 0.8f, -bodyL * 0.5f));
        }

        /// <summary>Тигр ~0.9 м: рыжий в чёрную полоску, белая грудь, круглые уши, длинный хвост.</summary>
        public static GameObject PetTiger(string id)
        {
            var c = PetPalette();
            const float legH = 0.38f, bodyH = 0.38f, bodyL = 0.95f;
            return Quadruped(id, 0.4f, bodyH, bodyL, legH, 0.13f, c.tiger, c.tigerWhite, c.tiger, c.tigerWhite,
                v =>
                {
                    float top = legH + bodyH;
                    for (int i = 0; i < 5; i++)
                    {
                        float z = -bodyL * 0.38f + i * bodyL * 0.19f;
                        v = v.Box(new Vector3(0f, top + 0.005f, z), new Vector3(0.3f, 0.02f, 0.05f), c.tigerStripe)
                             .Box(new Vector3(-0.201f, top - 0.12f, z), new Vector3(0.01f, 0.2f, 0.045f), c.tigerStripe, new Vector3(-15f, 0f, 0f))
                             .Box(new Vector3(0.201f, top - 0.12f, z), new Vector3(0.01f, 0.2f, 0.045f), c.tigerStripe, new Vector3(-15f, 0f, 0f));
                    }
                    return v.Box(new Vector3(0f, legH + bodyH * 0.45f, bodyL * 0.46f), new Vector3(0.3f, 0.26f, 0.06f), c.tigerWhite);
                },
                v => v
                    .Box(new Vector3(0f, 0.06f, 0.1f), new Vector3(0.34f, 0.3f, 0.28f), c.tiger)
                    .Box(new Vector3(0f, -0.03f, 0.28f), new Vector3(0.2f, 0.14f, 0.1f), c.tigerWhite)
                    .Box(new Vector3(0f, 0.02f, 0.335f), new Vector3(0.07f, 0.05f, 0.02f), c.nose)
                    .Box(new Vector3(-0.13f, 0.24f, 0.06f), new Vector3(0.09f, 0.08f, 0.05f), c.tiger)
                    .Box(new Vector3(0.13f, 0.24f, 0.06f), new Vector3(0.09f, 0.08f, 0.05f), c.tiger)
                    .Box(new Vector3(0f, 0.215f, 0.12f), new Vector3(0.04f, 0.02f, 0.18f), c.tigerStripe)
                    .Box(new Vector3(-0.171f, 0.07f, 0.1f), new Vector3(0.01f, 0.03f, 0.14f), c.tigerStripe)
                    .Box(new Vector3(0.171f, 0.07f, 0.1f), new Vector3(0.01f, 0.03f, 0.14f), c.tigerStripe)
                    .Box(new Vector3(-0.08f, 0.11f, 0.245f), new Vector3(0.06f, 0.04f, 0.02f), c.eyeFire)
                    .Box(new Vector3(0.08f, 0.11f, 0.245f), new Vector3(0.06f, 0.04f, 0.02f), c.eyeFire),
                new Vector3(0f, legH + bodyH * 0.85f, bodyL * 0.5f),
                v => v
                    .Box(new Vector3(0f, 0.05f, -0.24f), new Vector3(0.07f, 0.07f, 0.5f), c.tiger, new Vector3(-20f, 0f, 0f))
                    .Box(new Vector3(0f, 0.08f, -0.18f), new Vector3(0.075f, 0.075f, 0.04f), c.tigerStripe, new Vector3(-20f, 0f, 0f))
                    .Box(new Vector3(0f, 0.13f, -0.33f), new Vector3(0.075f, 0.075f, 0.04f), c.tigerStripe, new Vector3(-20f, 0f, 0f))
                    .Box(new Vector3(0f, 0.18f, -0.47f), new Vector3(0.08f, 0.08f, 0.06f), c.tigerStripe, new Vector3(-20f, 0f, 0f)),
                new Vector3(0f, legH + bodyH * 0.85f, -bodyL * 0.5f));
        }

        /// <summary>Медведь ~1.1 м: огромный и косматый, круглые уши, светлая морда, короткий хвост.</summary>
        public static GameObject PetBear(string id)
        {
            var c = PetPalette();
            const float legH = 0.4f, bodyH = 0.6f, bodyL = 1.05f;
            return Quadruped(id, 0.62f, bodyH, bodyL, legH, 0.2f, c.bear, c.bearMuzzle, c.bear, c.claw,
                v => v
                    .Box(new Vector3(0f, legH + bodyH * 0.75f, bodyL * 0.15f), new Vector3(0.66f, 0.5f, 0.5f), c.bear)
                    .Box(new Vector3(0f, legH + bodyH + 0.06f, bodyL * 0.12f), new Vector3(0.48f, 0.14f, 0.38f), c.bear),
                v => v
                    .Box(new Vector3(0f, 0.04f, 0.12f), new Vector3(0.42f, 0.38f, 0.34f), c.bear)
                    .Box(new Vector3(0f, -0.04f, 0.34f), new Vector3(0.22f, 0.18f, 0.14f), c.bearMuzzle)
                    .Box(new Vector3(0f, 0.02f, 0.415f), new Vector3(0.1f, 0.07f, 0.03f), c.nose)
                    .Box(new Vector3(-0.17f, 0.26f, 0.06f), new Vector3(0.12f, 0.12f, 0.07f), c.bear)
                    .Box(new Vector3(0.17f, 0.26f, 0.06f), new Vector3(0.12f, 0.12f, 0.07f), c.bear)
                    .Box(new Vector3(-0.17f, 0.26f, 0.1f), new Vector3(0.06f, 0.06f, 0.01f), c.bearMuzzle)
                    .Box(new Vector3(0.17f, 0.26f, 0.1f), new Vector3(0.06f, 0.06f, 0.01f), c.bearMuzzle)
                    .Box(new Vector3(-0.1f, 0.12f, 0.295f), new Vector3(0.05f, 0.05f, 0.02f), c.eye)
                    .Box(new Vector3(0.1f, 0.12f, 0.295f), new Vector3(0.05f, 0.05f, 0.02f), c.eye),
                new Vector3(0f, legH + bodyH * 0.8f, bodyL * 0.5f),
                v => v.Box(new Vector3(0f, 0f, -0.04f), new Vector3(0.12f, 0.12f, 0.1f), c.bear),
                new Vector3(0f, legH + bodyH * 0.75f, -bodyL * 0.5f));
        }

        /// <summary>Дракон ~1.4 м: красная чешуя, золотое брюхо, рога, шипы на хребте, кожистые крылья, горящие глаза.</summary>
        public static GameObject PetDragon(string id)
        {
            var c = PetPalette();
            const float legH = 0.4f, bodyH = 0.5f, bodyL = 1.0f;
            var go = Quadruped(id, 0.5f, bodyH, bodyL, legH, 0.16f, c.dragon, c.dragonBelly, c.dragon, c.dragonHorn,
                v =>
                {
                    for (int i = 0; i < 4; i++)
                        v = v.Box(new Vector3(0f, legH + bodyH + 0.07f, bodyL * 0.3f - i * 0.22f), new Vector3(0.05f, 0.14f, 0.1f), c.dragonHorn, new Vector3(-20f, 0f, 0f));
                    // Шея.
                    return v.Box(new Vector3(0f, legH + bodyH * 1.0f, bodyL * 0.52f), new Vector3(0.26f, 0.42f, 0.24f), c.dragon, new Vector3(30f, 0f, 0f))
                            .Box(new Vector3(0f, legH + bodyH * 0.85f, bodyL * 0.6f), new Vector3(0.18f, 0.3f, 0.06f), c.dragonBelly, new Vector3(30f, 0f, 0f));
                },
                v => v
                    .Box(new Vector3(0f, 0.06f, 0.1f), new Vector3(0.3f, 0.26f, 0.3f), c.dragon)
                    .Box(new Vector3(0f, 0.0f, 0.32f), new Vector3(0.22f, 0.14f, 0.2f), c.dragon)
                    .Box(new Vector3(0f, -0.07f, 0.3f), new Vector3(0.18f, 0.04f, 0.18f), c.dragonBelly)
                    .Box(new Vector3(-0.06f, 0.07f, 0.42f), new Vector3(0.03f, 0.03f, 0.02f), c.nose)
                    .Box(new Vector3(0.06f, 0.07f, 0.42f), new Vector3(0.03f, 0.03f, 0.02f), c.nose)
                    .Box(new Vector3(-0.1f, 0.27f, -0.02f), new Vector3(0.05f, 0.05f, 0.24f), c.dragonHorn, new Vector3(-30f, -10f, 0f))
                    .Box(new Vector3(0.1f, 0.27f, -0.02f), new Vector3(0.05f, 0.05f, 0.24f), c.dragonHorn, new Vector3(-30f, 10f, 0f))
                    .Box(new Vector3(-0.09f, 0.13f, 0.255f), new Vector3(0.06f, 0.04f, 0.02f), c.eyeFire)
                    .Box(new Vector3(0.09f, 0.13f, 0.255f), new Vector3(0.06f, 0.04f, 0.02f), c.eyeFire),
                new Vector3(0f, legH + bodyH * 1.45f, bodyL * 0.68f),
                v => v
                    .Box(new Vector3(0f, -0.04f, -0.22f), new Vector3(0.2f, 0.18f, 0.46f), c.dragon, new Vector3(12f, 0f, 0f))
                    .Box(new Vector3(0f, -0.14f, -0.6f), new Vector3(0.12f, 0.12f, 0.4f), c.dragon, new Vector3(12f, 0f, 0f))
                    .Box(new Vector3(0f, -0.2f, -0.86f), new Vector3(0.18f, 0.04f, 0.16f), c.dragonHorn, new Vector3(12f, 45f, 0f))
                    .Box(new Vector3(0f, 0.08f, -0.3f), new Vector3(0.04f, 0.1f, 0.08f), c.dragonHorn, new Vector3(-10f, 0f, 0f)),
                new Vector3(0f, legH + bodyH * 0.7f, -bodyL * 0.5f));
            // Крылья: шарнир у плеча, перепонка вбок.
            float wy = legH + bodyH + 0.02f, wz = bodyL * 0.18f;
            foreach (var (n, sx) in new[] { ("WingL", -1f), ("WingR", 1f) })
                new VB()
                    .Box(new Vector3(sx * 0.32f, 0.12f, 0f), new Vector3(0.62f, 0.06f, 0.06f), c.dragonHorn, new Vector3(0f, 0f, sx * 20f))
                    .Box(new Vector3(sx * 0.3f, 0.04f, -0.2f), new Vector3(0.56f, 0.025f, 0.4f), c.dragonWing, new Vector3(0f, 0f, sx * 20f))
                    .Box(new Vector3(sx * 0.6f, 0.2f, -0.12f), new Vector3(0.05f, 0.05f, 0.28f), c.dragonHorn, new Vector3(0f, 0f, sx * 20f))
                    .Spawn($"Obj_{id}_{n}", n, go.transform, new Vector3(sx * 0.22f, wy, wz));
            return go;
        }
    }
}
