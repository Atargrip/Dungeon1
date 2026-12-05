using UnityEngine;
using static DungeonJam.EditorTools.VoxelKit;

namespace DungeonJam.EditorTools
{
    // Персонажи «Наследия отца»: жители деревни (NPC-игроки), ГГ-наследник и новые герои карт:
    // Плут, Жрица, Некромант, Друид, Бард. Оригинальные блочные модели на общем скелете NewRig.
    public static partial class VoxelModels
    {
        public enum Hat { None, Straw, Hood, Cap, Kerchief, Feather }

        public class Look
        {
            public Material skin, hair, shirt, pants, boots, accent;
            public Hat hat = Hat.None;
            public bool beard, apron, skirt, staff, backpack, bigBeard, mask;
            public float scale = 1f;
        }

        /// <summary>Житель: рубаха, штаны, обувь; варианты причёски, бороды, шляпы, фартука, юбки, посоха, рюкзака.</summary>
        public static GameObject Villager(string id, Look l)
        {
            var r = NewRig(id, l.scale);
            l.skin ??= P.skin;
            l.boots ??= P.leatherDark;
            l.accent ??= P.leather;
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.2f, 0.55f, 0.2f), l.pants)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.22f, 0.16f, 0.28f), l.boots));

            Part(r.torso, $"{id}_Torso", v =>
            {
                v.Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.54f, 0.72f, 0.32f), l.shirt)
                 .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.56f, 0.07f, 0.34f), l.accent)
                 .Box(new Vector3(0.12f, 0.05f, 0.175f), new Vector3(0.08f, 0.08f, 0.02f), P.iron)
                 .Box(new Vector3(0f, 0.68f, 0.165f), new Vector3(0.22f, 0.06f, 0.01f), l.skin);
                if (l.apron) v.Box(new Vector3(0f, 0.05f, 0.172f), new Vector3(0.4f, 0.62f, 0.02f), P.clothWhite);
                if (l.skirt) v.Box(new Vector3(0f, -0.22f, 0f), new Vector3(0.62f, 0.46f, 0.4f), l.shirt);
                if (l.backpack)
                {
                    // Коробка с настольной игрой отца за спиной.
                    v.Box(new Vector3(0f, 0.38f, -0.3f), new Vector3(0.52f, 0.6f, 0.26f), W.tableWood)
                     .Box(new Vector3(0f, 0.38f, -0.44f), new Vector3(0.34f, 0.42f, 0.02f), W.cardBack)
                     .Box(new Vector3(0f, 0.72f, -0.3f), new Vector3(0.56f, 0.06f, 0.3f), P.gold)
                     .Box(new Vector3(-0.2f, 0.4f, 0.0f), new Vector3(0.06f, 0.75f, 0.36f), P.leatherDark)
                     .Box(new Vector3(0.2f, 0.4f, 0.0f), new Vector3(0.06f, 0.75f, 0.36f), P.leatherDark);
                }
            });

            Part(r.head, $"{id}_Head", v =>
            {
                v.Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.44f, 0.44f, 0.44f), l.skin)
                 .Box(new Vector3(-0.1f, 0.27f, 0.222f), new Vector3(0.07f, 0.07f, 0.01f), P.shadow)
                 .Box(new Vector3(0.1f, 0.27f, 0.222f), new Vector3(0.07f, 0.07f, 0.01f), P.shadow)
                 .Box(new Vector3(0f, 0.18f, 0.232f), new Vector3(0.08f, 0.1f, 0.04f), l.skin)
                 .Box(new Vector3(0f, 0.48f, -0.02f), new Vector3(0.48f, 0.08f, 0.5f), l.hair)
                 .Box(new Vector3(0f, 0.3f, -0.21f), new Vector3(0.48f, 0.36f, 0.08f), l.hair)
                 .Box(new Vector3(-0.23f, 0.33f, -0.04f), new Vector3(0.04f, 0.24f, 0.36f), l.hair)
                 .Box(new Vector3(0.23f, 0.33f, -0.04f), new Vector3(0.04f, 0.24f, 0.36f), l.hair);
                if (l.beard) v.Box(new Vector3(0f, 0.07f, 0.22f), new Vector3(0.38f, l.bigBeard ? 0.3f : 0.16f, 0.06f), l.hair)
                               .Box(new Vector3(0f, 0.18f, 0.24f), new Vector3(0.22f, 0.05f, 0.03f), l.hair);
                if (l.mask)
                    v.Box(new Vector3(0f, 0.27f, 0.228f), new Vector3(0.47f, 0.15f, 0.03f), P.clothDark)
                     .Box(new Vector3(-0.1f, 0.27f, 0.246f), new Vector3(0.08f, 0.04f, 0.01f), P.glowGold)
                     .Box(new Vector3(0.1f, 0.27f, 0.246f), new Vector3(0.08f, 0.04f, 0.01f), P.glowGold);
                switch (l.hat)
                {
                    case Hat.Straw:
                        v.Box(new Vector3(0f, 0.53f, 0f), new Vector3(0.86f, 0.05f, 0.86f), W.wheat)
                         .Box(new Vector3(0f, 0.64f, 0f), new Vector3(0.46f, 0.2f, 0.46f), W.wheat)
                         .Box(new Vector3(0f, 0.57f, 0f), new Vector3(0.48f, 0.05f, 0.48f), P.clothRed);
                        break;
                    case Hat.Hood:
                        // Передняя грань на 0.02 позади лица (0.22): иначе капюшон и кожа в одной плоскости — мерцают.
                        v.Box(new Vector3(0f, 0.32f, -0.04f), new Vector3(0.52f, 0.5f, 0.48f), l.accent)
                         .Box(new Vector3(0f, 0.6f, -0.1f), new Vector3(0.38f, 0.14f, 0.38f), l.accent);
                        break;
                    case Hat.Cap:
                        v.Box(new Vector3(0f, 0.54f, -0.02f), new Vector3(0.5f, 0.12f, 0.5f), l.accent)
                         .Box(new Vector3(0f, 0.5f, 0.28f), new Vector3(0.4f, 0.04f, 0.16f), l.accent);
                        break;
                    case Hat.Kerchief:
                        v.Box(new Vector3(0f, 0.5f, -0.04f), new Vector3(0.52f, 0.12f, 0.52f), l.accent)
                         .Box(new Vector3(0f, 0.3f, -0.26f), new Vector3(0.3f, 0.3f, 0.06f), l.accent);
                        break;
                    case Hat.Feather:
                        v.Box(new Vector3(0f, 0.53f, 0f), new Vector3(0.72f, 0.05f, 0.62f), l.accent)
                         .Box(new Vector3(0f, 0.63f, 0f), new Vector3(0.46f, 0.18f, 0.44f), l.accent)
                         .Box(new Vector3(0.22f, 0.78f, -0.1f), new Vector3(0.05f, 0.42f, 0.1f), P.clothRed, new Vector3(-25f, 0f, -20f));
                        break;
                }
            });

            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.22f, 0f), new Vector3(0.21f, 0.48f, 0.23f), l.shirt)
                    .Box(new Vector3(0f, -0.53f, 0f), new Vector3(0.14f, 0.12f, 0.14f), l.skin));
            if (l.staff)
                Part(r.handL, $"{id}_Staff", v => v
                    .Box(new Vector3(0f, 0.25f, 0.12f), new Vector3(0.07f, 1.9f, 0.07f), P.bark)
                    .Box(new Vector3(0f, 1.25f, 0.12f), new Vector3(0.16f, 0.16f, 0.16f), P.bark, new Vector3(0f, 45f, 0f)));
            var root = Finish(r, l.staff ? BlockyAnimator.Style.Cast : BlockyAnimator.Style.Melee);
            return root;
        }

        // ---------------------------------------------------------------- новые герои
        /// <summary>Плут: тёмный капюшон и маска, кожаная куртка, шарф, кинжалы на поясе.</summary>
        public static GameObject Rogue(string id)
        {
            var r = NewRig(id, 0.97f);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.28f, 0f), new Vector3(0.2f, 0.52f, 0.2f), P.clothDark)
                    .Box(new Vector3(0f, -0.66f, 0.02f), new Vector3(0.23f, 0.3f, 0.28f), P.leatherDark)
                    .Box(new Vector3(0f, -0.5f, 0.12f), new Vector3(0.18f, 0.06f, 0.06f), P.iron));
            Part(r.torso, $"{id}_Torso", v => v
                .Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.52f, 0.72f, 0.3f), P.leatherDark)
                .Box(new Vector3(-0.08f, 0.38f, 0.155f), new Vector3(0.24f, 0.6f, 0.02f), P.clothDark)
                .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.55f, 0.07f, 0.33f), P.leather)
                .Box(new Vector3(-0.22f, -0.05f, 0.17f), new Vector3(0.06f, 0.3f, 0.06f), P.steel, new Vector3(0f, 0f, 15f))
                .Box(new Vector3(0.22f, -0.05f, 0.17f), new Vector3(0.06f, 0.3f, 0.06f), P.steel, new Vector3(0f, 0f, -15f))
                .Box(new Vector3(0f, 0.66f, 0.02f), new Vector3(0.5f, 0.14f, 0.38f), W.clothTeal)
                .Box(new Vector3(0.18f, 0.45f, 0.17f), new Vector3(0.12f, 0.4f, 0.02f), W.clothTeal));
            Part(r.head, $"{id}_Head", v => v
                .Box(new Vector3(0f, 0.27f, 0f), new Vector3(0.5f, 0.5f, 0.5f), P.clothDark)
                .Box(new Vector3(0f, 0.27f, 0.24f), new Vector3(0.36f, 0.22f, 0.03f), P.shadow)
                .Box(new Vector3(-0.08f, 0.3f, 0.258f), new Vector3(0.07f, 0.03f, 0.01f), P.glowTeal)
                .Box(new Vector3(0.08f, 0.3f, 0.258f), new Vector3(0.07f, 0.03f, 0.01f), P.glowTeal)
                .Box(new Vector3(0f, 0.18f, 0.258f), new Vector3(0.38f, 0.12f, 0.02f), W.clothTeal)
                .Box(new Vector3(0f, 0.55f, -0.08f), new Vector3(0.3f, 0.14f, 0.34f), P.clothDark, new Vector3(-20f, 0f, 0f)));
            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.2f, 0f), new Vector3(0.2f, 0.44f, 0.2f), P.leatherDark)
                    .Box(new Vector3(0f, -0.46f, 0f), new Vector3(0.22f, 0.18f, 0.22f), P.clothDark)
                    .Box(new Vector3(0f, -0.57f, 0f), new Vector3(0.14f, 0.1f, 0.14f), P.skin));
            Cape(r, id, P.clothDark, 0.5f, 0.9f);
            return Finish(r, BlockyAnimator.Style.Melee);
        }

        /// <summary>Жрица: белое одеяние с золотой каймой, голубой пояс, золотой венец и солнечный знак.</summary>
        public static GameObject Cleric(string id)
        {
            var r = NewRig(id);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.2f, 0.55f, 0.2f), P.clothWhite)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.22f, 0.16f, 0.28f), P.leather));
            Part(r.torso, $"{id}_Torso", v => v
                .Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.54f, 0.72f, 0.32f), P.clothWhite)
                .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.64f, 0.62f, 0.42f), P.clothWhite)
                .Box(new Vector3(0f, -0.6f, 0f), new Vector3(0.66f, 0.06f, 0.44f), P.gold)
                .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.58f, 0.09f, 0.36f), W.clothBlue)
                .Box(new Vector3(0f, -0.25f, 0.205f), new Vector3(0.14f, 0.5f, 0.02f), W.clothBlue)
                .Box(new Vector3(0f, 0.42f, 0.165f), new Vector3(0.18f, 0.18f, 0.02f), P.glowGold, new Vector3(0f, 0f, 45f))
                .Box(new Vector3(0f, 0.7f, 0f), new Vector3(0.58f, 0.1f, 0.36f), P.gold));
            Part(r.head, $"{id}_Head", v => v
                .Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.44f, 0.44f, 0.44f), P.skin)
                .Box(new Vector3(-0.1f, 0.27f, 0.222f), new Vector3(0.07f, 0.06f, 0.01f), P.shadow)
                .Box(new Vector3(0.1f, 0.27f, 0.222f), new Vector3(0.07f, 0.06f, 0.01f), P.shadow)
                .Box(new Vector3(0f, 0.42f, -0.04f), new Vector3(0.5f, 0.16f, 0.5f), W.wheat)
                .Box(new Vector3(0f, 0.2f, -0.24f), new Vector3(0.48f, 0.55f, 0.08f), W.wheat)
                .Box(new Vector3(0f, 0.47f, 0f), new Vector3(0.52f, 0.06f, 0.52f), P.gold)
                .Box(new Vector3(0f, 0.53f, 0.25f), new Vector3(0.1f, 0.1f, 0.03f), P.glowGold, new Vector3(0f, 0f, 45f)));
            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.22f, 0f), new Vector3(0.25f, 0.5f, 0.27f), P.clothWhite)
                    .Box(new Vector3(0f, -0.45f, 0f), new Vector3(0.27f, 0.05f, 0.29f), P.gold)
                    .Box(new Vector3(0f, -0.55f, 0f), new Vector3(0.14f, 0.12f, 0.14f), P.skin));
            Cape(r, id, W.clothBlue, 0.52f, 1.15f);
            return Finish(r, BlockyAnimator.Style.Melee);
        }

        /// <summary>Некромант: чёрно-фиолетовая мантия, костяная маска с фиолетовым огнём, костяные наплечники.</summary>
        public static GameObject Necromancer(string id)
        {
            var r = NewRig(id, 1.02f);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.2f, 0.55f, 0.2f), P.clothBoss)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.22f, 0.16f, 0.28f), P.leatherDark));
            Part(r.torso, $"{id}_Torso", v =>
            {
                v.Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.54f, 0.72f, 0.32f), P.clothBoss)
                 .Box(new Vector3(0f, -0.32f, 0f), new Vector3(0.64f, 0.66f, 0.42f), P.clothBoss)
                 .Box(new Vector3(0f, -0.64f, 0f), new Vector3(0.66f, 0.05f, 0.44f), P.clothPurple)
                 .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.58f, 0.07f, 0.36f), P.leatherDark);
                for (int i = 0; i < 5; i++) v.Box(new Vector3(0f, 0.55f - i * 0.13f, 0.17f), new Vector3(0.12f, 0.08f, 0.04f), P.bone);
                foreach (float s in new[] { -1f, 1f })
                    v.Box(new Vector3(s * 0.33f, 0.68f, 0f), new Vector3(0.26f, 0.12f, 0.36f), P.bone)
                     .Box(new Vector3(s * 0.38f, 0.78f, 0f), new Vector3(0.08f, 0.16f, 0.08f), P.bone, new Vector3(0f, 0f, -s * 20f));
            });
            Part(r.head, $"{id}_Head", v => v
                .Box(new Vector3(0f, 0.27f, -0.02f), new Vector3(0.54f, 0.54f, 0.54f), P.clothBoss)
                .Box(new Vector3(0f, 0.25f, 0.24f), new Vector3(0.36f, 0.36f, 0.04f), P.bone)
                .Box(new Vector3(-0.08f, 0.29f, 0.265f), new Vector3(0.08f, 0.07f, 0.01f), P.glowPurple)
                .Box(new Vector3(0.08f, 0.29f, 0.265f), new Vector3(0.08f, 0.07f, 0.01f), P.glowPurple)
                .Box(new Vector3(0f, 0.13f, 0.265f), new Vector3(0.2f, 0.04f, 0.01f), P.shadow)
                .Box(new Vector3(0f, 0.6f, -0.12f), new Vector3(0.3f, 0.2f, 0.3f), P.clothBoss, new Vector3(-25f, 0f, 0f)));
            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.22f, 0f), new Vector3(0.25f, 0.5f, 0.27f), P.clothBoss)
                    .Box(new Vector3(0f, -0.46f, 0f), new Vector3(0.27f, 0.06f, 0.29f), P.clothPurple)
                    .Box(new Vector3(0f, -0.55f, 0f), new Vector3(0.13f, 0.12f, 0.13f), P.bone));
            Cape(r, id, P.clothPurple, 0.56f, 1.25f);
            return Finish(r, BlockyAnimator.Style.Cast);
        }

        /// <summary>Друид: зелёно-коричневая мантия, плащ из листьев, капюшон с оленьими рогами, борода.</summary>
        public static GameObject Druid(string id)
        {
            var r = NewRig(id);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.2f, 0.55f, 0.2f), W.clothBrown)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.22f, 0.16f, 0.28f), P.bark));
            Part(r.torso, $"{id}_Torso", v =>
            {
                v.Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.54f, 0.72f, 0.32f), P.clothGreenDark)
                 .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.62f, 0.6f, 0.42f), W.clothBrown)
                 .Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.58f, 0.08f, 0.36f), P.bark);
                for (int i = 0; i < 6; i++)
                    v.Box(new Vector3(-0.22f + i * 0.09f, 0.62f + (i % 2) * 0.05f, 0.1f), new Vector3(0.14f, 0.14f, 0.3f), i % 2 == 0 ? P.leaves : P.leavesLight, new Vector3(0f, 0f, i * 15f));
                v.Box(new Vector3(0.12f, 0.3f, 0.17f), new Vector3(0.1f, 0.1f, 0.03f), P.glowGreen);
            });
            Part(r.head, $"{id}_Head", v =>
            {
                v.Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.44f, 0.44f, 0.44f), P.skin)
                 .Box(new Vector3(-0.1f, 0.29f, 0.222f), new Vector3(0.07f, 0.05f, 0.01f), P.glowGreen)
                 .Box(new Vector3(0.1f, 0.29f, 0.222f), new Vector3(0.07f, 0.05f, 0.01f), P.glowGreen)
                 .Box(new Vector3(0f, 0.07f, 0.22f), new Vector3(0.38f, 0.26f, 0.06f), P.clothWhite)
                 .Box(new Vector3(0f, 0.36f, -0.02f), new Vector3(0.5f, 0.32f, 0.5f), P.clothGreenDark)
                 .Box(new Vector3(0f, 0.36f, 0.22f), new Vector3(0.38f, 0.12f, 0.08f), P.clothGreenDark);
                foreach (float s in new[] { -1f, 1f })
                    v.Box(new Vector3(s * 0.22f, 0.62f, -0.02f), new Vector3(0.07f, 0.3f, 0.07f), P.bark, new Vector3(0f, 0f, -s * 25f))
                     .Box(new Vector3(s * 0.34f, 0.82f, -0.02f), new Vector3(0.06f, 0.24f, 0.06f), P.bark, new Vector3(0f, 0f, -s * 45f))
                     .Box(new Vector3(s * 0.22f, 0.86f, -0.02f), new Vector3(0.05f, 0.2f, 0.05f), P.bark, new Vector3(0f, 0f, s * 10f));
            });
            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.22f, 0f), new Vector3(0.24f, 0.5f, 0.26f), P.clothGreenDark)
                    .Box(new Vector3(0f, -0.45f, 0f), new Vector3(0.26f, 0.06f, 0.28f), P.leaves)
                    .Box(new Vector3(0f, -0.55f, 0f), new Vector3(0.14f, 0.12f, 0.14f), P.skin));
            Cape(r, id, P.leaves, 0.58f, 1.2f);
            return Finish(r, BlockyAnimator.Style.Cast);
        }

        /// <summary>Бард: яркий камзол в полоску, шляпа с пером, лютня за спиной.</summary>
        public static GameObject Bard(string id)
        {
            var r = NewRig(id);
            foreach (var (leg, n) in new[] { (r.legL, "L"), (r.legR, "R") })
                Part(leg, $"{id}_Leg{n}", v => v
                    .Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.2f, 0.55f, 0.2f), n == "L" ? P.clothRed : W.clothYellow)
                    .Box(new Vector3(0f, -0.72f, 0.03f), new Vector3(0.22f, 0.16f, 0.3f), P.leather));
            Part(r.torso, $"{id}_Torso", v =>
            {
                for (int i = 0; i < 4; i++)
                    v.Box(new Vector3(-0.2f + i * 0.135f, 0.36f, 0f), new Vector3(0.135f, 0.72f, 0.32f), i % 2 == 0 ? P.clothRed : W.clothYellow);
                v.Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.56f, 0.08f, 0.34f), P.leatherDark)
                 .Box(new Vector3(0f, 0.05f, 0.175f), new Vector3(0.1f, 0.08f, 0.02f), P.gold)
                 .Box(new Vector3(0f, 0.66f, 0.02f), new Vector3(0.46f, 0.1f, 0.34f), P.clothWhite)
                 // Лютня.
                 .Box(new Vector3(0.05f, 0.25f, -0.26f), new Vector3(0.42f, 0.5f, 0.14f), P.planks, new Vector3(0f, 0f, 25f))
                 .Box(new Vector3(0.05f, 0.25f, -0.335f), new Vector3(0.12f, 0.12f, 0.01f), P.shadow, new Vector3(0f, 0f, 25f))
                 .Box(new Vector3(-0.2f, 0.75f, -0.26f), new Vector3(0.08f, 0.6f, 0.06f), P.leatherDark, new Vector3(0f, 0f, 25f))
                 .Box(new Vector3(-0.33f, 1.03f, -0.26f), new Vector3(0.12f, 0.14f, 0.08f), P.planks, new Vector3(0f, 0f, 25f));
            });
            Part(r.head, $"{id}_Head", v => v
                .Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.44f, 0.44f, 0.44f), P.skin)
                .Box(new Vector3(-0.1f, 0.27f, 0.222f), new Vector3(0.07f, 0.07f, 0.01f), P.shadow)
                .Box(new Vector3(0.1f, 0.27f, 0.222f), new Vector3(0.07f, 0.07f, 0.01f), P.shadow)
                .Box(new Vector3(0f, 0.15f, 0.226f), new Vector3(0.16f, 0.04f, 0.02f), P.leatherDark)
                .Box(new Vector3(0f, 0.35f, -0.2f), new Vector3(0.48f, 0.3f, 0.1f), P.leather)
                .Box(new Vector3(0f, 0.52f, 0f), new Vector3(0.74f, 0.05f, 0.6f), P.clothRed)
                .Box(new Vector3(0f, 0.62f, -0.02f), new Vector3(0.46f, 0.18f, 0.44f), P.clothRed)
                .Box(new Vector3(0.24f, 0.8f, -0.12f), new Vector3(0.05f, 0.46f, 0.1f), W.clothYellow, new Vector3(-30f, 0f, -22f))
                .Box(new Vector3(0.3f, 1.0f, -0.24f), new Vector3(0.04f, 0.2f, 0.08f), P.clothWhite, new Vector3(-45f, 0f, -22f)));
            foreach (var (arm, n) in new[] { (r.armL, "L"), (r.armR, "R") })
                Part(arm, $"{id}_Arm{n}", v => v
                    .Box(new Vector3(0f, -0.2f, 0f), new Vector3(0.22f, 0.44f, 0.24f), n == "L" ? W.clothYellow : P.clothRed)
                    .Box(new Vector3(0f, -0.45f, 0f), new Vector3(0.26f, 0.1f, 0.28f), P.clothWhite)
                    .Box(new Vector3(0f, -0.55f, 0f), new Vector3(0.14f, 0.12f, 0.14f), P.skin));
            return Finish(r, BlockyAnimator.Style.Cast);
        }

        // ---------------------------------------------------------------- оружие новых героев
        public static void Dagger(Transform t) => Part(t, "W_Dagger", v => v
            .Box(new Vector3(0f, 0f, -0.06f), new Vector3(0.06f, 0.06f, 0.16f), P.leatherDark)
            .Box(new Vector3(0f, 0f, 0.04f), new Vector3(0.22f, 0.05f, 0.05f), P.iron)
            .Box(new Vector3(0f, 0f, 0.3f), new Vector3(0.1f, 0.04f, 0.48f), P.steel)
            .Box(new Vector3(0f, 0f, 0.56f), new Vector3(0.05f, 0.04f, 0.06f), P.steel));

        public static void Mace(Transform t) => Part(t, "W_Mace", v => v
            .Box(new Vector3(0f, 0f, 0.3f), new Vector3(0.07f, 0.07f, 0.8f), P.planks)
            .Box(new Vector3(0f, 0f, 0.75f), new Vector3(0.26f, 0.26f, 0.26f), P.gold, new Vector3(0f, 0f, 45f))
            .Box(new Vector3(0f, 0f, 0.75f), new Vector3(0.3f, 0.12f, 0.12f), P.gold)
            .Box(new Vector3(0f, 0f, 0.75f), new Vector3(0.12f, 0.3f, 0.12f), P.gold)
            .Box(new Vector3(0f, 0f, -0.1f), new Vector3(0.09f, 0.09f, 0.06f), P.gold));

        public static void Lute(Transform t) => Part(t, "W_Lute", v => v
            .Box(new Vector3(0f, 0f, 0.1f), new Vector3(0.08f, 0.06f, 0.5f), P.leatherDark)
            .Box(new Vector3(0f, 0f, 0.5f), new Vector3(0.36f, 0.12f, 0.42f), P.planks)
            .Box(new Vector3(0f, 0.065f, 0.48f), new Vector3(0.1f, 0.01f, 0.1f), P.shadow)
            .Box(new Vector3(0f, 0.07f, 0.3f), new Vector3(0.02f, 0.01f, 0.6f), P.clothWhite));
    }
}
