using UnityEngine;
using UnityEngine.Rendering;
using static DungeonJam.EditorTools.VoxelKit;

namespace DungeonJam.EditorTools
{
    // Чердак отцовского дома для пролога и эпилога. Комната-срез: пол и две дальние стены (+X и +Z),
    // ближние стороны открыты — изометрическая камера смотрит с -X/-Z. Центр пола — начало координат.
    public static partial class VoxelModels
    {
        public const string AtticPrefabPath = PrefabDir + "/World/W_Attic.prefab";

        public static GameObject Attic()
        {
            if (P == null || P.planks == null) CreatePalette();
            if (W == null || W.tableWood == null) CreateWorldPalette();
            var root = new GameObject("W_Attic");
            var t = root.transform;
            const float half = 4.5f, wallH = 3.4f;

            // --- Комната: пол, дальние стены, стропила.
            // Пол — четыре доски вокруг проёма люка.
            var room = new VB();
            foreach (var (c, sz) in FloorAroundHatch(half)) room.Box(c, sz, P.planks);
            room
                .Box(new Vector3(half + 0.1f, wallH * 0.5f, 0f), new Vector3(0.2f, wallH, half * 2f + 0.4f), P.planks)
                .Box(new Vector3(0f, wallH * 0.5f, half + 0.1f), new Vector3(half * 2f + 0.4f, wallH, 0.2f), P.planks)
                // Брусья по низу стен и углу.
                .Box(new Vector3(half, 0.1f, 0f), new Vector3(0.24f, 0.2f, half * 2f), P.bark)
                .Box(new Vector3(0f, 0.1f, half), new Vector3(half * 2f, 0.2f, 0.24f), P.bark)
                .Box(new Vector3(half, wallH * 0.5f, half), new Vector3(0.36f, wallH, 0.36f), P.bark)
                .Box(new Vector3(half, wallH, 0f), new Vector3(0.3f, 0.3f, half * 2f), P.bark)
                .Box(new Vector3(0f, wallH, half), new Vector3(half * 2f, 0.3f, 0.3f), P.bark);
            // Скаты крыши — стропила над дальними стенами.
            for (int i = 0; i < 4; i++)
            {
                float x = -half + 1.2f + i * 2.4f;
                room.Box(new Vector3(x, wallH + 0.7f, half - 1.1f), new Vector3(0.22f, 0.22f, 2.8f), P.bark, new Vector3(-30f, 180f, 0f));
                room.Box(new Vector3(half - 1.1f, wallH + 0.7f, x), new Vector3(2.8f, 0.22f, 0.22f), P.bark, new Vector3(0f, 180f, 30f));
            }
            // Окно в стене +X: рама, переплёт, стекло с синим отсветом грозы.
            room.Box(new Vector3(half - 0.06f, 1.2f, -1.2f), new Vector3(0.16f, 0.12f, 1.7f), W.tableWood)
                .Box(new Vector3(half - 0.06f, 2.6f, -1.2f), new Vector3(0.16f, 0.12f, 1.7f), W.tableWood)
                .Box(new Vector3(half - 0.06f, 1.9f, -2.0f), new Vector3(0.16f, 1.5f, 0.12f), W.tableWood)
                .Box(new Vector3(half - 0.06f, 1.9f, -0.4f), new Vector3(0.16f, 1.5f, 0.12f), W.tableWood)
                .Box(new Vector3(half - 0.08f, 1.9f, -1.2f), new Vector3(0.1f, 1.3f, 0.06f), W.tableWood)
                .Box(new Vector3(half - 0.08f, 1.9f, -1.2f), new Vector3(0.1f, 0.06f, 1.5f), W.tableWood);
            // Старый ковёр.
            room.Box(new Vector3(-0.6f, 0.01f, 0.2f), new Vector3(3.6f, 0.02f, 2.6f), P.clothRed)
                .Box(new Vector3(-0.6f, 0.015f, 0.2f), new Vector3(3.2f, 0.02f, 2.2f), P.clothMerchant != null ? P.clothMerchant : P.clothPurple);
            // Ящики и бочонок у стен.
            room.Box(new Vector3(3.6f, 0.45f, 3.4f), new Vector3(0.9f, 0.9f, 0.9f), P.planks)
                .Box(new Vector3(3.7f, 1.2f, 3.5f), new Vector3(0.6f, 0.6f, 0.6f), P.planks, new Vector3(0f, 15f, 0f))
                .Box(new Vector3(2.6f, 0.35f, 3.7f), new Vector3(0.7f, 0.7f, 0.6f), P.planks)
                .Box(new Vector3(3.7f, 0.5f, 1.6f), new Vector3(0.7f, 1f, 0.7f), P.bark)
                .Box(new Vector3(3.7f, 0.3f, 1.6f), new Vector3(0.76f, 0.08f, 0.76f), P.iron)
                .Box(new Vector3(3.7f, 0.75f, 1.6f), new Vector3(0.76f, 0.08f, 0.76f), P.iron)
                // Книги и свёрнутая карта на полке.
                .Box(new Vector3(-2.2f, 1.6f, half - 0.15f), new Vector3(2.2f, 0.08f, 0.3f), P.planks)
                .Box(new Vector3(-2.9f, 1.8f, half - 0.15f), new Vector3(0.14f, 0.34f, 0.24f), P.bookCover)
                .Box(new Vector3(-2.7f, 1.78f, half - 0.15f), new Vector3(0.14f, 0.3f, 0.24f), P.clothRed)
                .Box(new Vector3(-2.5f, 1.8f, half - 0.15f), new Vector3(0.14f, 0.34f, 0.24f), P.clothGreenDark)
                .Box(new Vector3(-1.7f, 1.72f, half - 0.15f), new Vector3(0.6f, 0.16f, 0.16f), W.ivory);
            room.Spawn("Obj_Attic_Room", "Room", t, default, ShadowCastingMode.On);
            // Стекло — отдельным мешем: AtticScene красит его тёплым (солнце) или синим (гроза), тени не отбрасывает.
            var glassR = new VB().Box(new Vector3(half - 0.02f, 1.9f, -1.2f), new Vector3(0.08f, 1.3f, 1.5f), W.glass)
                .Spawn("Obj_Attic_Glass", "Glass", t, default, ShadowCastingMode.Off);

            // --- Стол с отцовской диорамой (на ней катится кубик).
            Vector3 tc = new Vector3(0.6f, 0f, 1.2f);
            var table = new VB()
                .Box(tc + new Vector3(0f, 0.85f, 0f), new Vector3(3.4f, 0.12f, 2.2f), W.tableWood)
                .Box(tc + new Vector3(-1.5f, 0.4f, -0.9f), new Vector3(0.16f, 0.8f, 0.16f), W.tableWood)
                .Box(tc + new Vector3(1.5f, 0.4f, -0.9f), new Vector3(0.16f, 0.8f, 0.16f), W.tableWood)
                .Box(tc + new Vector3(-1.5f, 0.4f, 0.9f), new Vector3(0.16f, 0.8f, 0.16f), W.tableWood)
                .Box(tc + new Vector3(1.5f, 0.4f, 0.9f), new Vector3(0.16f, 0.8f, 0.16f), W.tableWood)
                // Доска диорамы с бортиком.
                .Box(tc + new Vector3(0f, 0.95f, 0f), new Vector3(2.9f, 0.08f, 1.8f), P.planks)
                .Box(tc + new Vector3(0f, 1.04f, -0.92f), new Vector3(3.0f, 0.12f, 0.08f), P.bark)
                .Box(tc + new Vector3(0f, 1.04f, 0.92f), new Vector3(3.0f, 0.12f, 0.08f), P.bark)
                .Box(tc + new Vector3(-1.48f, 1.04f, 0f), new Vector3(0.08f, 0.12f, 1.8f), P.bark)
                .Box(tc + new Vector3(1.48f, 1.04f, 0f), new Vector3(0.08f, 0.12f, 1.8f), P.bark)
                // Четыре региона: деревня, луг, пещера, вершина.
                .Box(tc + new Vector3(-1.05f, 1.01f, -0.4f), new Vector3(0.7f, 0.06f, 0.9f), W.dirtGrass)
                .Box(tc + new Vector3(-1.2f, 1.1f, -0.6f), new Vector3(0.16f, 0.14f, 0.16f), W.plaster)
                .Box(tc + new Vector3(-1.2f, 1.2f, -0.6f), new Vector3(0.2f, 0.06f, 0.2f), W.roofRed)
                .Box(tc + new Vector3(-0.9f, 1.1f, -0.25f), new Vector3(0.14f, 0.12f, 0.14f), W.plaster)
                .Box(tc + new Vector3(-0.9f, 1.19f, -0.25f), new Vector3(0.18f, 0.06f, 0.18f), W.roofBlue)
                .Box(tc + new Vector3(-0.3f, 1.01f, -0.4f), new Vector3(0.8f, 0.06f, 0.9f), W.meadowLight)
                .Box(tc + new Vector3(-0.3f, 1.06f, -0.6f), new Vector3(0.5f, 0.04f, 0.2f), W.wheat)
                .Box(tc + new Vector3(-0.15f, 1.18f, -0.2f), new Vector3(0.1f, 0.3f, 0.1f), W.plaster)
                .Box(tc + new Vector3(-0.1f, 1.3f, -0.2f), new Vector3(0.02f, 0.3f, 0.04f), W.ivory, new Vector3(0f, 0f, 35f))
                .Box(tc + new Vector3(0.55f, 1.05f, -0.35f), new Vector3(0.8f, 0.14f, 1.0f), P.darkBrick)
                .Box(tc + new Vector3(0.45f, 1.18f, -0.5f), new Vector3(0.08f, 0.14f, 0.08f), P.crystal, new Vector3(0f, 0f, 15f))
                .Box(tc + new Vector3(0.7f, 1.16f, -0.2f), new Vector3(0.06f, 0.1f, 0.06f), P.crystal, new Vector3(0f, 0f, -20f))
                .Box(tc + new Vector3(1.15f, 1.1f, 0.25f), new Vector3(0.5f, 0.24f, 0.6f), W.stoneLight)
                .Box(tc + new Vector3(1.15f, 1.28f, 0.25f), new Vector3(0.3f, 0.14f, 0.36f), W.stoneLight)
                .Box(tc + new Vector3(1.15f, 1.39f, 0.25f), new Vector3(0.16f, 0.08f, 0.18f), W.ivory)
                // Письмо отца и свеча.
                .Box(tc + new Vector3(-1.25f, 0.92f, 0.75f), new Vector3(0.36f, 0.01f, 0.26f), W.ivory, new Vector3(0f, 20f, 0f))
                .Box(tc + new Vector3(1.4f, 0.98f, 0.8f), new Vector3(0.22f, 0.04f, 0.22f), P.iron)
                .Box(tc + new Vector3(1.4f, 1.12f, 0.8f), new Vector3(0.08f, 0.26f, 0.08f), W.ivory)
                .Box(tc + new Vector3(1.4f, 1.3f, 0.8f), new Vector3(0.05f, 0.1f, 0.05f), P.flameOrange);
            var tableR = table.Spawn("Obj_Attic_Table", "Table", t, default, ShadowCastingMode.On);
            // Коллайдеры: кубик катится по доске и упирается в бортики.
            var top = tableR.gameObject.AddComponent<BoxCollider>();
            top.center = tc + new Vector3(0f, 0.95f, 0f);
            top.size = new Vector3(2.9f, 0.1f, 1.8f);
            AddWall(tableR.gameObject, tc + new Vector3(0f, 1.3f, -0.92f), new Vector3(3.0f, 0.6f, 0.1f));
            AddWall(tableR.gameObject, tc + new Vector3(0f, 1.3f, 0.92f), new Vector3(3.0f, 0.6f, 0.1f));
            AddWall(tableR.gameObject, tc + new Vector3(-1.48f, 1.3f, 0f), new Vector3(0.1f, 0.6f, 1.8f));
            AddWall(tableR.gameObject, tc + new Vector3(1.48f, 1.3f, 0f), new Vector3(0.1f, 0.6f, 1.8f));

            // Пол и стены — коллайдеры для Наследника.
            var floor = t.Find("Room").gameObject;
            foreach (var (c, sz) in FloorAroundHatch(half)) AddWall(floor, c, sz);
            AddWall(floor, new Vector3(half + 0.1f, wallH * 0.5f, 0f), new Vector3(0.2f, wallH, half * 2f));
            AddWall(floor, new Vector3(0f, wallH * 0.5f, half + 0.1f), new Vector3(half * 2f, wallH, 0.2f));
            AddWall(floor, new Vector3(-half - 0.1f, 1f, 0f), new Vector3(0.2f, 2f, half * 2f));
            AddWall(floor, new Vector3(0f, 1f, -half - 0.1f), new Vector3(half * 2f, 2f, 0.2f));

            // --- Сундук отца: корпус и откидная крышка (шарнир — задняя верхняя кромка).
            Vector3 cc = new Vector3(-2.3f, 0f, 2.9f);
            new VB()
                .Box(cc + new Vector3(0f, 0.3f, 0f), new Vector3(1.3f, 0.6f, 0.8f), P.planks)
                .Box(cc + new Vector3(0f, 0.3f, 0f), new Vector3(1.34f, 0.1f, 0.84f), P.iron)
                .Box(cc + new Vector3(-0.5f, 0.3f, 0f), new Vector3(0.08f, 0.62f, 0.84f), P.iron)
                .Box(cc + new Vector3(0.5f, 0.3f, 0f), new Vector3(0.08f, 0.62f, 0.84f), P.iron)
                .Box(cc + new Vector3(0f, 0.58f, 0f), new Vector3(1.2f, 0.04f, 0.7f), P.shadow)
                .Spawn("Obj_Attic_Chest", "Chest", t, default, ShadowCastingMode.On);
            var lid = new GameObject("ChestLid").transform;
            lid.SetParent(t, false);
            lid.localPosition = cc + new Vector3(0f, 0.6f, 0.4f);
            new VB()
                .Box(new Vector3(0f, 0.11f, -0.4f), new Vector3(1.34f, 0.22f, 0.84f), P.planks)
                .Box(new Vector3(0f, 0.11f, -0.4f), new Vector3(1.38f, 0.06f, 0.88f), P.iron)
                .Box(new Vector3(0f, 0.08f, -0.83f), new Vector3(0.16f, 0.16f, 0.04f), P.gold)
                .Spawn("Obj_Attic_ChestLid", "Mesh", lid, default, ShadowCastingMode.On);
            var glow = new GameObject("ChestGlow").transform;
            glow.SetParent(t, false);
            glow.localPosition = cc + new Vector3(0f, 0.7f, 0f);
            new VB().Box(new Vector3(0f, -0.1f, 0f), new Vector3(1.1f, 0.04f, 0.6f), P.glowGold)
                .Spawn("Obj_Attic_ChestGlow", "Mesh", glow, default, ShadowCastingMode.Off);
            var chestLight = new GameObject("Light").AddComponent<Light>();
            chestLight.transform.SetParent(glow, false);
            chestLight.transform.localPosition = Vector3.up * 0.4f;
            chestLight.type = LightType.Point;
            chestLight.color = new Color(1f, 0.8f, 0.45f);
            chestLight.intensity = 3f;
            chestLight.range = 4f;

            // --- Люк в полу: шахта вниз, лестница, откидная крышка (петли у края +X — крышка встаёт за проёмом
            // и не заслоняет его от камеры). Из люка поднимается Наследник после главного меню.
            Vector3 hc = HatchCenter;
            float hh = HatchSize * 0.5f, depth = 2.6f;
            var shaft = new VB()
                // Дальние стенки шахты (их видно сквозь проём) — тёмные, ближние — доски снаружи.
                .Box(hc + new Vector3(hh + 0.06f, -depth * 0.5f - 0.1f, 0f), new Vector3(0.12f, depth, HatchSize + 0.24f), P.shadow)
                .Box(hc + new Vector3(0f, -depth * 0.5f - 0.1f, hh + 0.06f), new Vector3(HatchSize + 0.24f, depth, 0.12f), P.shadow)
                .Box(hc + new Vector3(-hh - 0.06f, -depth * 0.5f - 0.1f, 0f), new Vector3(0.12f, depth, HatchSize + 0.24f), P.planks)
                .Box(hc + new Vector3(0f, -depth * 0.5f - 0.1f, -hh - 0.06f), new Vector3(HatchSize + 0.24f, depth, 0.12f), P.planks)
                .Box(hc + new Vector3(0f, -depth - 0.12f, 0f), new Vector3(HatchSize + 0.24f, 0.08f, HatchSize + 0.24f), P.shadow)
                // Окантовка проёма.
                .Box(hc + new Vector3(hh + 0.05f, 0.02f, 0f), new Vector3(0.1f, 0.05f, HatchSize + 0.2f), P.bark)
                .Box(hc + new Vector3(-hh - 0.05f, 0.02f, 0f), new Vector3(0.1f, 0.05f, HatchSize + 0.2f), P.bark)
                .Box(hc + new Vector3(0f, 0.02f, hh + 0.05f), new Vector3(HatchSize, 0.05f, 0.1f), P.bark)
                .Box(hc + new Vector3(0f, 0.02f, -hh - 0.05f), new Vector3(HatchSize, 0.05f, 0.1f), P.bark);
            // Лестница у дальней (+Z) стенки: тетивы выступают над полом — за них берётся рука.
            float lz = hc.z + hh - 0.1f;
            for (int side = -1; side <= 1; side += 2)
                shaft.Box(new Vector3(hc.x + side * 0.4f, -depth * 0.5f + 0.15f, lz), new Vector3(0.09f, depth + 0.5f, 0.09f), P.bark);
            for (float y = -depth + 0.25f; y < 0f; y += 0.34f)
                shaft.Box(new Vector3(hc.x, y, lz), new Vector3(0.78f, 0.06f, 0.07f), P.planks);
            shaft.Spawn("Obj_Attic_Hatch", "Hatch", t, default, ShadowCastingMode.On);
            var hatchLid = new GameObject("HatchLid").transform;
            hatchLid.SetParent(t, false);
            hatchLid.localPosition = hc + new Vector3(hh, 0.03f, 0f);
            new VB()
                .Box(new Vector3(-hh, 0.03f, 0f), new Vector3(HatchSize - 0.04f, 0.06f, HatchSize - 0.04f), P.planks)
                .Box(new Vector3(-hh, 0.07f, -hh * 0.5f), new Vector3(HatchSize - 0.1f, 0.03f, 0.1f), P.bark)
                .Box(new Vector3(-hh, 0.07f, hh * 0.5f), new Vector3(HatchSize - 0.1f, 0.03f, 0.1f), P.bark)
                .Box(new Vector3(-HatchSize + 0.18f, 0.1f, 0f), new Vector3(0.06f, 0.06f, 0.22f), P.iron)
                .Spawn("Obj_Attic_HatchLid", "Mesh", hatchLid, default, ShadowCastingMode.On);

            // --- Свет: свеча, отсвет окна, тусклый общий.
            var candle = new GameObject("CandleLight").AddComponent<Light>();
            candle.transform.SetParent(t, false);
            candle.transform.localPosition = tc + new Vector3(1.4f, 1.6f, 0.8f);
            candle.type = LightType.Point;
            candle.color = new Color(1f, 0.72f, 0.4f);
            candle.intensity = 4f;
            candle.range = 7f;
            candle.shadows = LightShadows.Soft;
            var win = new GameObject("WindowLight").AddComponent<Light>();
            win.transform.SetParent(t, false);
            win.transform.localPosition = new Vector3(half - 0.8f, 2f, -1.2f);
            win.type = LightType.Point;
            win.color = new Color(0.55f, 0.7f, 1f);
            win.intensity = 2f;
            win.range = 6f;

            // --- Точки для катсцен.
            Transform Marker(string n, Vector3 p, float yaw)
            {
                var m = new GameObject(n).transform;
                m.SetParent(t, false);
                m.localPosition = p;
                m.localRotation = Quaternion.Euler(0f, yaw, 0f);
                return m;
            }
            var heroSpot = Marker("HeroSpot", new Vector3(-1.6f, 0.05f, 0.9f), 45f);
            var diceSpot = Marker("DiceSpot", tc + new Vector3(0f, 1.1f, 0f), 0f);
            var focus = Marker("Focus", new Vector3(-0.4f, 0.6f, 1.4f), 0f);
            var rain = Marker("RainArea", new Vector3(half + 2.5f, wallH + 3f, 0f), 0f);
            rain.localScale = new Vector3(3f, 1f, half * 2f);
            // Люк: низ шахты (там ждёт Наследник) и точка на полу, куда он выходит.
            var hatchBottom = Marker("HatchBottom", HatchCenter + new Vector3(0f, -2.15f, 0.05f), 0f);
            var hatchTop = Marker("HatchTop", HatchCenter + new Vector3(0f, 0.05f, HatchSize * 0.5f + 0.55f), 0f);
            // Солнечный луч: из центра окна, вглубь комнаты и вниз; размеры окна — в масштабе маркера.
            var sun = Marker("SunWindow", new Vector3(half - 0.15f, 1.9f, -1.2f), 0f);
            sun.localRotation = Quaternion.LookRotation(new Vector3(-1f, -0.78f, -0.22f).normalized, Vector3.up);
            sun.localScale = new Vector3(1.5f, 1.3f, 1f);
            // Кадр главного меню: комната правее центра, левая треть экрана — в тени под пункты.
            var menuFocus = Marker("MenuFocus", new Vector3(-3.4f, 0.9f, 0.2f), 0f);

            var scene = root.AddComponent<AtticScene>();
            scene.heroSpot = heroSpot;
            scene.diceSpot = diceSpot;
            scene.focus = focus;
            scene.chestLid = lid;
            scene.chestGlow = glow;
            scene.candleLight = candle;
            scene.windowLight = win;
            scene.rainArea = rain;
            scene.hatchLid = hatchLid;
            scene.hatchBottom = hatchBottom;
            scene.hatchTop = hatchTop;
            scene.sunWindow = sun;
            scene.menuFocus = menuFocus;
            scene.glass = glassR.GetComponent<Renderer>();
            scene.rayMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/FX_Ray.mat");
            scene.dustMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/FX_PixelAdd.mat");
            return SavePrefab(root, AtticPrefabPath);
        }

        // Люк — у ближнего края (виден изометрической камере), слева от ковра.
        private static readonly Vector3 HatchCenter = new Vector3(-1.7f, 0f, -2.7f);
        private const float HatchSize = 1.2f;

        /// <summary>Пол без проёма люка: центр и размер четырёх досок.</summary>
        private static (Vector3, Vector3)[] FloorAroundHatch(float half)
        {
            float x0 = HatchCenter.x - HatchSize * 0.5f, x1 = HatchCenter.x + HatchSize * 0.5f;
            float z0 = HatchCenter.z - HatchSize * 0.5f, z1 = HatchCenter.z + HatchSize * 0.5f;
            (Vector3, Vector3) Slab(float ax, float bx, float az, float bz) =>
                (new Vector3((ax + bx) * 0.5f, -0.1f, (az + bz) * 0.5f), new Vector3(bx - ax, 0.2f, bz - az));
            return new[]
            {
                Slab(-half, x0, -half, half),
                Slab(x1, half, -half, half),
                Slab(x0, x1, -half, z0),
                Slab(x0, x1, z1, half)
            };
        }

        private static void AddWall(GameObject go, Vector3 center, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
        }
    }
}
