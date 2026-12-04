using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static DungeonJam.EditorTools.VoxelKit;
using Object = UnityEngine.Object;

namespace DungeonJam.EditorTools
{
    // Арены-диорамы для боёв: луг с тропой, пещера, горный склон.
    // Блоки (Prefabs/Arena/Blocks) пересоздаются при каждой сборке, а сами арены (Assets/_Game/Arenas/*.prefab)
    // собираются из вложенных экземпляров блоков ОДИН раз — дальше их правят руками в Prefab Mode.
    // Пересобрать заново (с потерей правок): Tools/Dungeon/Rebuild Arena Prefabs.
    public static class ArenaPrefabBuilder
    {
        public const string ArenaDir = "Assets/_Game/Arenas";
        public const string MeadowPath = ArenaDir + "/Arena_Meadow.prefab";
        public const string CavePath = ArenaDir + "/Arena_Cave.prefab";
        public const string MountainPath = ArenaDir + "/Arena_Mountain.prefab";
        public const string VillagePath = ArenaDir + "/Arena_Village.prefab";

        public struct Result
        {
            public GameObject meadow, cave, mountain, village;
        }

        private class Kit
        {
            public string biome;
            public readonly Dictionary<char, VoxelModels.GroundLook> looks = new Dictionary<char, VoxelModels.GroundLook>();
            public readonly Dictionary<string, GameObject> ground = new Dictionary<string, GameObject>();
            public readonly GameObject[] stairs = new GameObject[10], water = new GameObject[10], bridge = new GameObject[10],
                gapBridge = new GameObject[10], falls = new GameObject[10];
            public readonly GameObject[][] walls = new GameObject[10][];
            /// <summary>Сколько вариантов каждого столбика земли (разный сдвиг рисунка, верх, порода по бокам).</summary>
            public int groundVariants = 1;
            public Material[] topVariants, stoneVariants;
            public readonly Dictionary<char, GameObject[]> props = new Dictionary<char, GameObject[]>();
            public char defaultType;
        }

        private struct Cell
        {
            public int h;       // -1 — пусто
            public char type;
            public string objs;
            public bool Void => h < 0;
        }

        [MenuItem("Tools/Dungeon/Rebuild Arena Prefabs (overwrite)")]
        public static void RebuildFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Арены",
                    "Пересобрать Arena_Meadow / Arena_Cave / Arena_Mountain с нуля?\nВсе ручные правки этих префабов будут потеряны.",
                    "Пересобрать", "Отмена")) return;
            VoxelModels.CreatePalette();
            VoxelModels.CreateWorldPalette();
            Build(true);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Dungeon/Rebuild Cave Arena (overwrite)")]
        public static void RebuildCaveFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Арены", "Пересобрать Arena_Cave с нуля?\nРучные правки этого префаба будут потеряны.",
                    "Пересобрать", "Отмена")) return;
            VoxelModels.CreatePalette();
            VoxelModels.CreateWorldPalette();
            Build(false, true);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Пересоздаёт блоки; арены — только если их ещё нет (или overwrite).</summary>
        public static Result Build(bool overwrite, bool overwriteCave = false)
        {
            EnsureLayer(VoxelModels.GroundLayer, "Ground");
            Ensure(ArenaDir);
            var A = VoxelModels.CreateArenaPalette();
            var P = VoxelModels.P;
            var W = VoxelModels.W;

            var barrier = VoxelModels.Barrier("A_Barrier");
            var backdrop = VoxelModels.ArenaBackdrop("ArenaBackdrop_Room", Load("Assets/_Game/Prefabs/World/W_Dice.prefab"),
                Load("Assets/_Game/Prefabs/World/W_Card.prefab"));

            // ---------------- Луг
            var meadow = new Kit { biome = "Meadow", defaultType = 'g' };
            meadow.looks['g'] = new VoxelModels.GroundLook { top = W.meadow, topAlt = W.meadowLight, band = W.dirtGrass, soil = W.dirt, stone = W.stoneLight };
            meadow.looks['p'] = new VoxelModels.GroundLook { top = A.path, band = W.dirt, soil = W.dirt, stone = W.stoneLight };
            meadow.looks['c'] = new VoxelModels.GroundLook { top = P.cobble, band = null, soil = W.dirt, stone = W.stoneLight };
            BuildTerrain(meadow, W.waterDeep, P.cobble, W.stoneLight, A.waterfall);
            meadow.props['T'] = new[] { Load("Assets/_Game/Prefabs/World/W_Oak_A.prefab"), Load("Assets/_Game/Prefabs/World/W_Oak_B.prefab"), Load("Assets/_Game/Prefabs/World/W_Birch.prefab") };
            meadow.props['t'] = new[] { Load("Assets/_Game/Prefabs/Props/Ruins_Bush.prefab") };
            meadow.props['R'] = new[] { Load("Assets/_Game/Prefabs/Props/W_RockM.prefab"), Load("Assets/_Game/Prefabs/Props/W_RockV.prefab") };
            meadow.props['G'] = new[]
            {
                Load("Assets/_Game/Prefabs/Props/W_GrassM_A.prefab"), Load("Assets/_Game/Prefabs/Props/W_GrassM_B.prefab"),
                Load("Assets/_Game/Prefabs/Props/W_FlowersM_A.prefab"), Load("Assets/_Game/Prefabs/Props/W_FlowersM_B.prefab")
            };
            meadow.props['L'] = new[] { VoxelModels.TorchPost("Meadow", "A_TorchPost", P.flameOrange, new Color(1f, 0.7f, 0.4f)) };
            meadow.props['F'] = new[] { Load("Assets/_Game/Prefabs/World/W_Fence.prefab") };
            meadow.props['K'] = new[] { Load("Assets/_Game/Prefabs/Props/BV_Crate.prefab") };
            meadow.props['B'] = new[] { Load("Assets/_Game/Prefabs/Props/BV_Barrel.prefab") };

            // ---------------- Пещера
            var cave = new Kit { biome = "Cave", defaultType = 'c', groundVariants = 3, topVariants = new[] { A.caveFloorDamp }, stoneVariants = A.caveRocks };
            cave.looks['c'] = new VoxelModels.GroundLook { top = A.caveFloor, topAlt = A.caveMoss, band = null, soil = A.bedrock, stone = A.caveRock, soilDepth = 1.2f };
            cave.looks['m'] = new VoxelModels.GroundLook { top = A.caveMoss, band = A.caveFloor, bandDepth = 0.2f, soil = A.bedrock, stone = A.caveRock, soilDepth = 1.2f };
            BuildTerrain(cave, A.caveWater, A.caveFloor, A.caveRock, A.waterfallCave);
            // Три варианта стены на каждую высоту: основная порода с редкой рудой, мокрая, замшелая.
            var rocks = A.caveRocks;
            for (int h = 0; h <= 5; h++)
                cave.walls[h] = new[]
                {
                    VoxelModels.CaveWall($"A_CaveWall_H{h}", h, 500 + h * 13, rocks[0], rocks[2]),
                    VoxelModels.CaveWall($"A_CaveWall_H{h}_Wet", h, 570 + h * 13, rocks[1], rocks[0]),
                    VoxelModels.CaveWall($"A_CaveWall_H{h}_Moss", h, 640 + h * 13, rocks[2], rocks[1])
                };
            cave.props['C'] = new[]
            {
                VoxelModels.CrystalCluster("A_Crystal_Purple", 511, P.glowPurple, new Color(0.75f, 0.4f, 1f)),
                VoxelModels.CrystalCluster("A_Crystal_Teal", 512, P.crystal, new Color(0.35f, 0.85f, 1f))
            };
            cave.props['M'] = new[]
            {
                VoxelModels.GlowShrooms("A_Shrooms_Teal", 521, P.glowTeal, new Color(0.3f, 0.95f, 1f)),
                VoxelModels.GlowShrooms("A_Shrooms_Pink", 522, P.glowPurple, new Color(1f, 0.45f, 0.95f))
            };
            cave.props['R'] = new[] { VoxelModels.Stalagmite("A_Stalagmite_A", 531), VoxelModels.Stalagmite("A_Stalagmite_B", 532) };
            cave.props['X'] = new[] { VoxelModels.MineSupport("A_MineSupport", P.flameOrange) };
            cave.props['r'] = new[] { VoxelModels.Rails("A_Rails") };
            cave.props['L'] = new[] { VoxelModels.TorchPost("Cave", "A_MineLamp", P.flameOrange, new Color(1f, 0.65f, 0.35f)) };
            cave.props['K'] = meadow.props['K'];
            cave.props['B'] = meadow.props['B'];

            // ---------------- Горный склон
            var mountain = new Kit { biome = "Mountain", defaultType = 'n' };
            mountain.looks['n'] = new VoxelModels.GroundLook { top = A.snow, band = A.redClay, bandDepth = 0.6f, soil = A.mountainStone, stone = A.mountainStone, snowCap = true };
            mountain.looks['k'] = new VoxelModels.GroundLook { top = P.cobble, band = A.redClay, bandDepth = 0.6f, soil = A.mountainStone, stone = A.mountainStone };
            mountain.looks['i'] = new VoxelModels.GroundLook { top = A.ice, band = A.redClay, bandDepth = 0.6f, soil = A.mountainStone, stone = A.mountainStone };
            BuildTerrain(mountain, W.waterDeep, P.planks, P.bark, A.waterfall);
            mountain.props['N'] = new[]
            {
                VoxelModels.WorldTree("A_SnowPine_A", 541, W.pine, A.snow, true),
                VoxelModels.WorldTree("A_SnowPine_B", 542, W.pineDark, A.snow, true)
            };
            mountain.props['R'] = new[] { VoxelModels.Rock("A_SnowRock", 551, A.mountainStone, A.snow) };
            mountain.props['Z'] = new[] { VoxelModels.Rampart("A_Rampart", 561) };
            mountain.props['L'] = new[] { VoxelModels.TorchPost("Mountain", "A_TorchPost", P.flameGold, new Color(1f, 0.8f, 0.5f)) };
            mountain.props['K'] = meadow.props['K'];
            mountain.props['B'] = meadow.props['B'];

            // ---------------- Деревня: земля луга, свои постройки.
            var village = CloneTerrain(meadow, "Village");
            village.props['H'] = new[]
            {
                Load("Assets/_Game/Prefabs/World/W_House_A.prefab"), Load("Assets/_Game/Prefabs/World/W_House_B.prefab"),
                Load("Assets/_Game/Prefabs/World/W_House_C.prefab")
            };
            village.props['O'] = new[] { Load("Assets/_Game/Prefabs/World/W_Well.prefab") };
            village.props['S'] = new[] { Load("Assets/_Game/Prefabs/World/W_Stall.prefab") };
            village.props['L'] = new[] { Load("Assets/_Game/Prefabs/World/W_Lamp.prefab") };
            village.props['F'] = meadow.props['F'];
            village.props['K'] = meadow.props['K'];
            village.props['B'] = meadow.props['B'];
            village.props['T'] = meadow.props['T'];
            village.props['t'] = meadow.props['t'];
            village.props['G'] = meadow.props['G'];
            village.props['R'] = meadow.props['R'];

            var r = new Result
            {
                meadow = Assemble(meadow, "Arena_Meadow", MeadowMap, MeadowPath, backdrop, barrier, overwrite),
                cave = Assemble(cave, "Arena_Cave", CaveMap, CavePath, backdrop, barrier, overwrite || overwriteCave),
                mountain = Assemble(mountain, "Arena_Mountain", MountainMap, MountainPath, backdrop, barrier, overwrite),
                village = Assemble(village, "Arena_Village", VillageMap, VillagePath, backdrop, barrier, overwrite)
            };
            SetupWeather();
            return r;
        }

        // ---------------------------------------------------------------- погода
        private struct FxMats
        {
            public Material pixelAlpha, pixelAdd, glint, mist, ray;
        }

        private static FxMats CreateFxMaterials()
        {
            var pixel = TexAlpha("FX_Pixel", 4, 4, (x, y) => Color.white, true);
            var glint = TexAlpha("FX_Glint", 16, 16, (x, y) =>
            {
                int dx = Mathf.Abs(x * 2 - 15), dy = Mathf.Abs(y * 2 - 15); // 1,3,5...: расстояние от центра в полупикселях
                float a = 0f;
                if (dx <= 1 || dy <= 1) a = Mathf.Clamp01(1f - Mathf.Max(dx, dy) / 15f) * 1.2f; // лучи креста
                if (dx <= 3 && dy <= 3) a = 1f;                                                   // ядро
                else if (Mathf.Abs(dx - dy) <= 1 && dx <= 7) a = Mathf.Max(a, 0.45f);             // короткие диагонали
                return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }, true);
            var mist = TexAlpha("FX_Mist", 64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
                float n = TileFbm(x, y, 64, 4, 3, 901);
                float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d);
                return new Color(1f, 1f, 1f, Mathf.Clamp01(a * (0.55f + n * 0.9f)));
            }, false);
            var ray = TexAlpha("FX_Ray", 32, 64, (x, y) =>
            {
                float u = (x + 0.5f) / 32f, v = (y + 0.5f) / 64f;
                float a = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2f) * Mathf.Pow(Mathf.Sin(v * Mathf.PI), 1.5f);
                return new Color(1f, 1f, 1f, a);
            }, false);
            return new FxMats
            {
                pixelAlpha = FxMat("FX_PixelAlpha", pixel, false),
                pixelAdd = FxMat("FX_PixelAdd", pixel, true),
                glint = FxMat("FX_Glint", glint, true),
                mist = FxMat("FX_Mist", mist, false),
                ray = FxMat("FX_Ray", ray, true)
            };
        }

        /// <summary>
        /// Добавляет ArenaWeather в префабы арен, не пересобирая их (ручные правки целы).
        /// Настройки пресета пишутся только при первом добавлении — дальше их можно крутить в инспекторе.
        /// </summary>
        /// <summary>Обновить настройки погоды в префабах арен, не пересобирая сами арены.</summary>
        [MenuItem("Tools/Dungeon/Update Arena Weather")]
        public static void UpdateWeatherSettings() => SetupWeather();

        private static void SetupWeather()
        {
            var fx = CreateFxMaterials();
            EnsureWeather(MeadowPath, fx, w =>
            {
                w.kind = ArenaWeatherKind.Sunny;
                w.overrideFog = false; // тёплая дымка луга — из атмосферы уровня
                w.sunColor = new Color(1f, 0.9f, 0.72f);
                w.sunIntensity = 1.7f;
                w.sunEuler = new Vector3(42f, -40f, 0f);
                w.shadowStrength = 0.85f;
            }, new[] { ArenaWeatherKind.Sunset, ArenaWeatherKind.Rain }, 0.35f,
               new[] { ArenaWeatherKind.Rain, ArenaWeatherKind.Sunset, ArenaWeatherKind.Sunny });
            EnsureWeather(VillagePath, fx, w =>
            {
                w.kind = ArenaWeatherKind.Rain;
                w.overrideFog = true;
                w.overrideSun = true;
                w.fogColor = new Color(0.42f, 0.47f, 0.52f);
                w.fogStart = 24f;
                w.fogEnd = 80f;
                w.sunColor = new Color(0.62f, 0.68f, 0.78f);
                w.sunIntensity = 0.55f;
                w.sunEuler = new Vector3(62f, -30f, 0f);
                w.shadowStrength = 0.35f;
                w.windDirection = new Vector3(0.6f, 0f, -0.2f);
            }, new[] { ArenaWeatherKind.Sunny, ArenaWeatherKind.Sunset }, 0.6f,
               new[] { ArenaWeatherKind.Rain, ArenaWeatherKind.Sunset, ArenaWeatherKind.Sunny });
            EnsureWeather(CavePath, fx, w =>
            {
                w.kind = ArenaWeatherKind.CaveDust;
                w.fogColor = new Color(0.025f, 0.045f, 0.05f);
                w.fogStart = 30f;
                w.fogEnd = 95f;
                w.sunColor = new Color(0.5f, 0.6f, 0.85f);
                w.sunIntensity = 0.4f;
                w.sunEuler = new Vector3(65f, -20f, 0f);
                w.shadowStrength = 0.6f;
            }, null, 0.4f,
               // Темнота — худшая, сквозняк — обычная, кристальный резонанс — лучшая (рикошеты стрелков).
               new[] { ArenaWeatherKind.CaveDust, ArenaWeatherKind.UndergroundDraft, ArenaWeatherKind.CrystalResonance });
            EnsureWeather(MountainPath, fx, w =>
            {
                w.kind = ArenaWeatherKind.Snowstorm;
                w.fogColor = new Color(0.74f, 0.8f, 0.88f);
                w.fogStart = 26f;
                w.fogEnd = 78f;
                w.sunColor = new Color(0.85f, 0.9f, 1f);
                w.sunIntensity = 1f;
                w.sunEuler = new Vector3(38f, -60f, 0f);
                w.shadowStrength = 0.55f;
                w.windDirection = new Vector3(1f, 0f, 0.3f);
                w.windSpeed = 4.5f;
            }, null, 0.4f, new[] { ArenaWeatherKind.Snowstorm }); // на вершине Флюгер всегда указывает на бурю
        }

        private static void EnsureWeather(string path, FxMats fx, System.Action<ArenaWeather> preset,
            ArenaWeatherKind[] alternatives = null, float alternativeChance = 0.4f, ArenaWeatherKind[] luckOrder = null)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var w = root.GetComponent<ArenaWeather>();
                if (w == null)
                {
                    w = root.AddComponent<ArenaWeather>();
                    preset(w);
                }
                // Альтернативы дописываются и в уже настроенные арены — но только пока список пуст.
                if (alternatives != null && (w.alternatives == null || w.alternatives.Length == 0))
                {
                    w.alternatives = alternatives;
                    w.alternativeChance = alternativeChance;
                }
                // Порядок погод для броска Флюгера — по сценарию, переписывается при каждой сборке.
                if (luckOrder != null) w.luckOrder = luckOrder;
                w.pixelAlpha = fx.pixelAlpha;
                w.pixelAdd = fx.pixelAdd;
                w.glint = fx.glint;
                w.mist = fx.mist;
                w.ray = fx.ray;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static GameObject Load(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) Debug.LogWarning("[Arena] Нет префаба " + path);
            return go;
        }

        /// <summary>Полная палитра блоков биома: земля всех типов 0..8 м, лестницы, вода, мосты, водопады.</summary>
        private static void BuildTerrain(Kit kit, Material water, Material step, Material stepSide, Material fall)
        {
            var baseLook = kit.looks[kit.defaultType];
            foreach (var kv in kit.looks)
                for (int v = 0; v < kit.groundVariants; v++)
                {
                    // Вариант v: свой сдвиг рисунка, иногда другой верх и другая порода по бокам.
                    var look = Copy(kv.Value, kv.Value.top);
                    if (v > 0 && kv.Key == kit.defaultType && kit.topVariants != null && v % 2 == 1) look.top = kit.topVariants[(v / 2) % kit.topVariants.Length];
                    if (kit.stoneVariants != null) look.stone = kit.stoneVariants[v % kit.stoneVariants.Length];
                    string vs = v == 0 ? "" : $"v{v}", vn = v == 0 ? "" : $"_V{v}";
                    for (int h = 0; h <= 8; h++)
                    {
                        kit.ground[$"{kv.Key}{h}{vs}"] = VoxelModels.GroundColumn(kit.biome, $"A_{kit.biome}_{TypeName(kv.Key)}_H{h}{vn}", h, look, 600 + h * 17 + kv.Key + v * 101);
                        if (kv.Value.topAlt == null) continue;
                        // Вариант с другим оттенком верха — поле не выглядит одной плиткой.
                        var alt = Copy(look, kv.Value.topAlt);
                        kit.ground[$"{kv.Key}{h}b{vs}"] = VoxelModels.GroundColumn(kit.biome, $"A_{kit.biome}_{TypeName(kv.Key)}B_H{h}{vn}", h, alt, 650 + h * 17 + kv.Key + v * 101);
                    }
                }
            for (int h = 1; h <= 8; h++) kit.stairs[h] = VoxelModels.Stairs(kit.biome, $"A_{kit.biome}_Stairs_H{h}", h, step, stepSide, baseLook, 700 + h * 7);
            for (int h = 0; h <= 5; h++)
            {
                kit.water[h] = VoxelModels.WaterCell(kit.biome, $"A_{kit.biome}_Water_H{h}", h, water, baseLook, 800 + h * 5);
                kit.bridge[h] = VoxelModels.BridgeCell(kit.biome, $"A_{kit.biome}_Bridge_H{h}", h, true, water, baseLook, 820 + h * 5);
                kit.falls[h] = VoxelModels.Waterfall(kit.biome, $"A_{kit.biome}_Waterfall_H{h}", h, fall, 840 + h * 5);
            }
            for (int h = 1; h <= 8; h++) kit.gapBridge[h] = VoxelModels.BridgeCell(kit.biome, $"A_{kit.biome}_GapBridge_H{h}", h, false, water, baseLook, 860 + h * 5);
        }

        /// <summary>Новый кит с теми же блоками земли (без пересоздания ассетов), но со своими пропсами.</summary>
        private static Kit CloneTerrain(Kit src, string biome)
        {
            var k = new Kit { biome = biome, defaultType = src.defaultType, groundVariants = src.groundVariants, topVariants = src.topVariants, stoneVariants = src.stoneVariants };
            foreach (var kv in src.looks) k.looks[kv.Key] = kv.Value;
            foreach (var kv in src.ground) k.ground[kv.Key] = kv.Value;
            System.Array.Copy(src.stairs, k.stairs, src.stairs.Length);
            System.Array.Copy(src.water, k.water, src.water.Length);
            System.Array.Copy(src.bridge, k.bridge, src.bridge.Length);
            System.Array.Copy(src.gapBridge, k.gapBridge, src.gapBridge.Length);
            System.Array.Copy(src.falls, k.falls, src.falls.Length);
            System.Array.Copy(src.walls, k.walls, src.walls.Length);
            return k;
        }

        private static VoxelModels.GroundLook Copy(VoxelModels.GroundLook l, Material top) => new VoxelModels.GroundLook
        {
            top = top, topAlt = l.topAlt, band = l.band, bandDepth = l.bandDepth, soil = l.soil, stone = l.stone, soilDepth = l.soilDepth, snowCap = l.snowCap
        };

        private static string TypeName(char t) => t switch
        {
            'g' => "Grass", 'p' => "Path", 'c' => "Floor", 'm' => "Moss", 'n' => "Snow", 'k' => "Paving", 'i' => "Ice", _ => t.ToString()
        };

        // =====================================================================
        // Сборка арены из карты
        // Клетка — «<высота><тип><объекты>», «.» — пусто. Первая строка — дальний край (+Z), слева — −X.
        // Типы: g/p/c/m/n/k/i — земля, s — лестница (поднимается от соседа на 1 ниже), w — вода, b — мост над водой,
        //       B — мост над пропастью, W — стена пещеры.
        // Объекты: P — игрок, E — противник, m — моб, D — кубики, T/t/R/G/N/C/M — природа, L — фонарь,
        //          H — дом 3×3 (клетка — центр), O — колодец, S — прилавок (H и S повёрнуты фасадом к центру поля),
        //          F/Z/X — забор/зубцы/крепь вдоль X (f/z/x — вдоль Z), r — рельсы, K/B — ящик/бочка, W — водопад наружу.
        // =====================================================================
        private static GameObject Assemble(Kit kit, string name, string[] rows, string path, GameObject backdrop, GameObject barrier, bool overwrite)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !overwrite) return existing;

            var grid = Parse(rows, name, out int width, out int depth);
            var root = new GameObject(name);
            var layout = root.AddComponent<ArenaLayout>();
            var terrain = Group(root.transform, "Terrain");
            var props = Group(root.transform, "Props");
            var barriers = Group(root.transform, "Barriers");
            var spawns = Group(root.transform, "Spawns");

            Vector3 C(int x, int z, float y) => new Vector3(x * 2f + 1f, y, z * 2f + 1f);
            Cell At(int x, int z) => x < 0 || z < 0 || x >= width || z >= depth ? new Cell { h = -1 } : grid[x, z];
            var dirs = new[] { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };
            float Yaw(Vector2Int d) => d.x == 1 ? 90f : d.x == -1 ? 270f : d.y == -1 ? 180f : 0f;
            int spawnIndex = 0;
            Vector3 min = new Vector3(float.MaxValue, 0f, float.MaxValue), max = new Vector3(float.MinValue, 0f, float.MinValue);

            for (int z = 0; z < depth; z++)
                for (int x = 0; x < width; x++)
                {
                    var c = grid[x, z];
                    if (c.Void) continue;
                    int h = Mathf.Clamp(c.h, 0, 8);
                    GameObject block;
                    float yaw = 0f;
                    float standY = h;
                    switch (c.type)
                    {
                        case 's':
                            block = kit.stairs[Mathf.Max(1, h)];
                            standY = h - 0.5f;
                            foreach (var d in dirs)
                            {
                                var n = At(x + d.x, z + d.y);
                                if (!n.Void && n.h == h - 1 && n.type != 's') { yaw = Yaw(-d); break; }
                            }
                            break;
                        case 'w': block = kit.water[Mathf.Min(h, 5)]; break;
                        case 'b':
                        case 'B':
                        {
                            var l = At(x - 1, z);
                            bool alongX = !l.Void && l.type != 'w' && l.type != 'W';
                            block = c.type == 'b' ? kit.bridge[Mathf.Min(h, 5)] : kit.gapBridge[Mathf.Max(1, h)];
                            yaw = alongX ? 90f : 0f;
                            break;
                        }
                        case 'W':
                        {
                            var vars = kit.walls[Mathf.Min(h, 5)];
                            block = vars[Mathf.Min(vars.Length - 1, (int)(Hash(x, z, 57) * vars.Length))];
                            yaw = (int)(Hash(x, z, 58) * 4f) * 90f;
                            break;
                        }
                        default:
                        {
                            block = null;
                            int gv = Mathf.Min(kit.groundVariants - 1, (int)(Hash(x, z, 56) * kit.groundVariants));
                            string vs = gv == 0 ? "" : $"v{gv}";
                            if (Hash(x, z, 55) < 0.3f) kit.ground.TryGetValue($"{c.type}{h}b{vs}", out block);
                            if (block == null) kit.ground.TryGetValue($"{c.type}{h}{vs}", out block);
                            if (block == null) kit.ground.TryGetValue($"{c.type}{h}", out block);
                            if (block == null) kit.ground.TryGetValue($"{kit.defaultType}{h}", out block);
                            yaw = (int)(Hash(x, z, 77) * 4f) * 90f;
                            break;
                        }
                    }
                    Inst(block, terrain, C(x, z, 0f), yaw, $"{block?.name}_{x}_{z}");

                    bool walkable = c.type != 'w' && c.type != 'W';
                    if (walkable)
                    {
                        min = Vector3.Min(min, C(x, z, 0f));
                        max = Vector3.Max(max, C(x, z, 0f));
                        // Невидимые стенки по краю диорамы.
                        foreach (var d in dirs)
                        {
                            if (!At(x + d.x, z + d.y).Void) continue;
                            var b = Inst(barrier, barriers, C(x, z, standY) + new Vector3(d.x, 0f, d.y), d.x != 0 ? 90f : 0f, $"Barrier_{x}_{z}");
                            if (b != null) b.transform.localPosition = C(x, z, h) + new Vector3(d.x, 0f, d.y);
                        }
                    }

                    foreach (char o in c.objs)
                    {
                        Vector3 pos = C(x, z, standY);
                        switch (o)
                        {
                            case 'P': Marker(spawns, "Player", ArenaSpawnKind.Player, pos, ref spawnIndex); break;
                            case 'E': Marker(spawns, "Enemy", ArenaSpawnKind.Enemy, pos, ref spawnIndex); break;
                            case 'm': Marker(spawns, "Mob", ArenaSpawnKind.Mob, pos, ref spawnIndex); break;
                            case 'D':
                            {
                                var t = new GameObject("DiceSpot").transform;
                                t.SetParent(root.transform, false);
                                t.localPosition = pos;
                                layout.diceSpot = t;
                                break;
                            }
                            case 'W':
                                foreach (var d in dirs)
                                    if (At(x + d.x, z + d.y).Void) { Inst(kit.falls[Mathf.Min(h, 5)], props, C(x, z, 0f), Yaw(d), $"Waterfall_{x}_{z}"); break; }
                                break;
                            case 'F': case 'Z': case 'X': Prop(kit, o, props, pos, 0f, x, z); break;
                            case 'f': case 'z': case 'x': Prop(kit, char.ToUpperInvariant(o), props, pos, 90f, x, z); break;
                            case 'r': Prop(kit, 'r', props, pos, 90f, x, z); break;
                            case 'H':
                            case 'S':
                            {
                                // Дом 3×3 (клетка — его центр) и прилавок: фасад (−Z при yaw 0) смотрит на площадь.
                                // Глубина поля меньше ширины, поэтому ось Z в приоритете.
                                float dx = (width - 1) * 0.5f - x, dz = (depth - 1) * 0.5f - z;
                                float face = Mathf.Abs(dz) * 2f >= Mathf.Abs(dx)
                                    ? (dz < 0f ? 0f : 180f)
                                    : (dx > 0f ? 270f : 90f);
                                Prop(kit, o, props, pos, face, x, z);
                                break;
                            }
                            default:
                            {
                                Vector3 jitter = new Vector3(Hash(x, z, 91) - 0.5f, 0f, Hash(x, z, 92) - 0.5f) * 0.6f;
                                Prop(kit, o, props, pos + jitter, Hash(x, z, 93) * 360f, x, z);
                                break;
                            }
                        }
                    }
                }

            // Границы камеры: игровое поле без крайних клеток.
            if (min.x <= max.x)
            {
                var b = new Bounds();
                b.SetMinMax(new Vector3(min.x + 3f, -2f, min.z + 2f), new Vector3(max.x - 3f, 10f, max.z - 2f));
                layout.cameraBounds = b;
            }
            layout.killY = VoxelModels.ArenaBase - 1.5f;
            var center = new Vector3(width, 0f, depth); // центр поля (клетка 2 м)
            var bd = Inst(backdrop, root.transform, new Vector3(center.x, VoxelModels.ArenaBase, center.z), 0f, "Backdrop_Room");

            Ensure(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Debug.Log($"[Arena] Собрана {path}: {width}×{depth} клеток, точек появления {spawnIndex}.");
            return prefab;
        }

        private static Cell[,] Parse(string[] rows, string name, out int width, out int depth)
        {
            depth = rows.Length;
            width = 0;
            var tokens = new string[depth][];
            for (int i = 0; i < depth; i++)
            {
                tokens[i] = rows[i].Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                width = Mathf.Max(width, tokens[i].Length);
            }
            var grid = new Cell[width, depth];
            for (int i = 0; i < depth; i++)
            {
                int z = depth - 1 - i;
                if (tokens[i].Length != width) Debug.LogWarning($"[Arena] {name}: строка {i} — {tokens[i].Length} клеток вместо {width}, дополнена пустотой.");
                for (int x = 0; x < width; x++)
                {
                    string t = x < tokens[i].Length ? tokens[i][x] : ".";
                    if (t == "." || t.Length < 2 || !char.IsDigit(t[0])) { grid[x, z] = new Cell { h = -1, objs = "" }; continue; }
                    grid[x, z] = new Cell { h = t[0] - '0', type = t[1], objs = t.Substring(2) };
                }
            }
            return grid;
        }

        private static Transform Group(Transform root, string n)
        {
            var t = new GameObject(n).transform;
            t.SetParent(root, false);
            return t;
        }

        private static GameObject Inst(GameObject prefab, Transform parent, Vector3 localPos, float yaw, string name)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.name = name;
            return go;
        }

        private static void Prop(Kit kit, char key, Transform parent, Vector3 pos, float yaw, int x, int z)
        {
            if (!kit.props.TryGetValue(key, out var list) || list == null || list.Length == 0) return;
            var prefab = list[(int)(Hash(x, z, 95) * list.Length) % list.Length];
            Inst(prefab, parent, pos, yaw, $"{prefab?.name}_{x}_{z}");
        }

        private static void Marker(Transform parent, string label, ArenaSpawnKind kind, Vector3 pos, ref int counter)
        {
            int idx = 0;
            foreach (Transform t in parent) if (t.GetComponent<ArenaSpawn>()?.kind == kind) idx++;
            var go = new GameObject($"Spawn_{label}_{idx + 1}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var s = go.AddComponent<ArenaSpawn>();
            s.kind = kind;
            s.index = idx;
            counter++;
        }

        /// <summary>Именованный слой в ProjectSettings/TagManager (нужен для снарядов и линий видимости).</summary>
        public static void EnsureLayer(int index, string name)
        {
            var tm = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tm == null || tm.Length == 0) return;
            var so = new SerializedObject(tm[0]);
            var layers = so.FindProperty("layers");
            var p = layers.GetArrayElementAtIndex(index);
            if (p.stringValue == name) return;
            if (!string.IsNullOrEmpty(p.stringValue)) Debug.LogWarning($"[Arena] Слой {index} «{p.stringValue}» переименован в «{name}».");
            p.stringValue = name;
            so.ApplyModifiedProperties();
        }

        // =====================================================================
        // Карты (22 × 14 клеток = 44 × 28 м)
        // =====================================================================
        private static readonly string[] MeadowMap =
        {
            ".   .   3gT 3g  4gT 4g  4g  4gT 4g  4g  4g  4gT 4g  4g  3gT 3g  3g  4gT 4g  .   .   .",
            ".   3gT 3g  3g  3g  3gT 3g  3g  3g  3g  3gt 3g  3g  3g  3gT 3g  3g  3g  3g  3gT .   .",
            "2gT 2g  2g  2gG 2g  2g  2g  2gL 2c  2c  2c  2c  2gL 2g  2g  2gG 2g  2g  2g  2g  2gT .",
            "2gt 2g  2gG 2g  2g  2g  2g  2g  2c  2c  2c  2c  2g  2g  2gR 2g  2g  2gG 2g  2g  2g  2gt",
            ".   2g  2g  2gR 2gF 2gF 2s  2g  2cK 2c  2c  2cB 2g  2s  2gF 2gF 2g  2g  2gR 2g  2g  .",
            "1gT 1g  1g  1g  1gG 1g  1p  1g  1g  1g  1w  1w  1g  1p  1g  1g  1gG 1gT 1g  1g  1gt .",
            ".   1g  1gG 1g  1g  1g  1p  1g  1gt 1g  1w  1g  1g  1p  1gm 1g  2g  2g  2gT 2g  2g  .",
            "1g  1c  1cP 1c  1p  1p  1p  1p  1p  1p  1b  1p  1p  1p  1p  1gL 2g  2gE 2g  2gL 2g  .",
            "1gt 1c  1c  1cK 1g  1gG 1g  1gD 1g  1g  1w  1g  1gR 1g  1gm 1p  2s  2gE 2g  2gE 2gT .",
            ".   1cP 1c  1c  1g  1g  1g  1g  1gG 1g  1w  1g  1g  1g  1g  1g  2g  2gE 2g  2g  2g  .",
            ".   1gt 1g  1g  1g  1gL 1g  1g  1g  1g  1w  1g  1g  1gm 1g  1g  2gT 2g  2g  2gL 2g  .",
            ".   .   1g  1gG 1g  1g  1g  1gR 1g  1g  1w  1g  1g  1g  1gG 1g  1g  1g  1gt 1g  .   .",
            ".   .   .   1g  1g  1gt 1g  1g  1g  1g  1w  1g  1g  1gG 1g  1g  1g  1g  1g  .   .   .",
            ".   .   .   .   1g  1g  1g  1g  1g  1g  1wW 1g  1g  1g  1g  1g  .   .   .   .   .   .",
        };

        private static readonly string[] CaveMap =
        {
            "3W  3W  3W  3W  3W  3W  4W  4W  4W  4W  4W  4W  4W  4W  4W  4W  4W  3W  3W  3W  3W  3W",
            "2W  2cC 2c  2cM 2c  2cC 3W  1c  1c  1cM 1c  1c  1cC 1c  1c  3W  2cC 2c  2cM 2c  2cC 3W",
            "2W  2c  2c  2c  2cM 2c  3W  1cX 1c  1c  1m  1m  1c  1c  1cX 3W  2c  2cM 2c  2c  2c  3W",
            "2W  2cM 2s  2c  2c  2c  2W  1c  1c  1m  1c  1c  1m  1c  1c  2W  2c  2c  2c  2s  2cM 3W",
            "2W  1c  1c  1c  1cx 1c  1c  1c  1m  1w  1w  1w  1w  1m  1c  1c  1cx 1c  1c  1c  1cM 3W",
            "2W  1c  1cM 1c  1c  1c  1cR 1c  1m  1w  1w  1w  1w  1m  1c  1cR 1c  1c  1c  1cM 1c  3W",
            "2W  1cP 1c  1c  1c  1c  1c  1cM 1c  1w  1w  1w  1w  1c  1cM 1c  1c  1c  1cE 1c  1c  3W",
            "2W  1c  1cP 1c  1cD 1c  1cr 1cr 1cr 1b  1b  1b  1b  1cr 1cr 1cr 1cm 1c  1c  1cE 1c  3W",
            "2W  1c  1c  1c  1c  1c  1cx 1c  1m  1w  1w  1w  1w  1m  1c  1cx 1c  1c  1cE 1c  1c  3W",
            "2W  1cM 1c  1c  1c  1cR 1c  1cm 1m  1w  1w  1w  1w  1m  1cm 1c  1cR 1c  1c  1cE 1cM 3W",
            "1W  1c  1c  1cK 1c  1c  1c  1s  0c  0c  0cC 0m  0c  0c  1s  1c  1c  1cB 1cm 1c  1c  2W",
            "1W  1c  1cM 1c  1c  1c  1cR 1c  0c  0m  0cM 0c  0cM 0c  1c  1c  1cM 1c  1c  1c  1c  2W",
            "1W  1W  1c  1c  1cL 1c  1c  1c  0cC 0c  0c  0c  0c  0cC 1c  1c  1c  1cL 1c  1c  2W  2W",
            "0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  0W  1W  1W",
        };

        // Деревня: задний ряд домов на террасе (высота 2) с двумя лестницами вниз, площадь с колодцем (высота 1),
        // по бокам ещё два дома фасадом внутрь, внизу — уходящая дорога.
        private static readonly string[] VillageMap =
        {
            ".   2gT 2g  2g  2gG 2g  2gT 2g  2g  2g  2g  2g  2gT 2g  2g  2gG 2g  2g  2g  2gT 2g  .",
            "2gT 2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2g  2gT .",
            "2gt 2g  2g  2g  2gH 2g  2g  2gL 2g  2g  2gH 2g  2g  2g  2gL 2g  2g  2gH 2g  2g  2g  2gt",
            "2g  2gG 2g  2g  2g  2g  2g  2g  2gB 2g  2g  2g  2g  2gK 2g  2g  2g  2g  2g  2g  2gG 2g",
            ".   2gF 2gF 2c  2c  2c  2c  2s  2c  2c  2c  2c  2c  2c  2s  2c  2c  2c  2c  2gF 2gF .",
            "1gT 1g  1g  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1g  1g  1gt",
            "1g  1gG 1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1g  1g",
            "1gt 1g  1c  1cP 1c  1c  1c  1c  1c  1c  1cO 1c  1c  1c  1c  1c  1c  1cE 1c  1c  1g  1gT",
            "1g  1g  1c  1c  1cP 1c  1cD 1c  1c  1c  1c  1c  1c  1cm 1c  1c  1c  1c  1cE 1c  1g  1g",
            "1gT 1g  1c  1cK 1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1cE 1c  1cB 1g  1gt",
            "1g  1g  1g  1g  1c  1c  1cS 1c  1c  1cL 1c  1c  1cL 1c  1c  1cS 1c  1cm 1g  1g  1g  1g",
            "1g  1gH 1g  1g  1gG 1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1c  1gG 1g  1g  1gH 1g",
            "1g  1g  1g  1g  1g  1gt 1g  1g  1p  1p  1p  1p  1p  1g  1g  1gt 1g  1g  1g  1g  1g  1g",
            ".   .   .   1gT 1g  1g  1gG 1g  1p  1p  1p  1p  1p  1g  1g  1gG 1g  1g  1gT .   .   .",
        };

        private static readonly string[] MountainMap =
        {
            ".   .   6nN 7n  7nN 8n  8n  7n  7nN 8n  8n  8nN 8n  7n  8n  8nN 8n  8n  7n  7nN .   .",
            ".   5nN 5n  5n  6n  6nN 6n  6n  6n  6nN 7n  7n  7n  7nN 7n  7n  7n  7nN 7n  7n  6nN .",
            "3nN 3n  3nR 3n  3n  3nN 3n  4n  4nN 4n  4n  4n  4n  4nR 5n  5nN 5n  5n  6n  6nN 6n  6n",
            "1nN 1n  1n  1nR 1k  1n  1n  2n  2nZ 2nZ 2n  2nN .   2n  2n  3nN 3n  3n  4n  4nN 4n  4n",
            "1n  1n  1nL 1k  1k  1n  1nN 2s  2n  2n  2n  2nR .   2n  2n  3s  3n  3nL 4n  4nN 4n  4n",
            "1n  1nR 1n  1k  1n  1n  1n  2n  2n  2nL 2n  2n  .   2n  2n  3n  3n  3n  4s  4nE 4n  4nN",
            "1n  1k  1kP 1k  1n  1n  1n  2n  2nZ 2n  2n  2n  .   2n  2n  3n  3nZ 3n  4n  4nE 4n  4n",
            "1nN 1k  1k  1k  1k  1k  1k  2s  2k  2kD 2k  2kL 2B  2kL 2k  3s  3k  3k  4s  4kE 4k  4nL",
            "1n  1kP 1k  1k  1n  1nR 1n  2n  2n  2nm 2n  2nZ .   2nm 2n  3n  3nm 3n  4n  4nE 4n  4n",
            "1n  1n  1n  1nL 1n  1n  1n  2n  2nN 2n  2n  2n  .   2n  2nR 3n  3n  3nm 4nZ 4n  4nN 4n",
            ".   1n  1nR 1n  1n  1n  1n  2s  2n  2nm 2n  2n  .   2nm 2n  3n  3n  3n  4n  4nL 4n  .",
            ".   1nN 1n  1n  1i  1i  1n  2n  2n  2n  2nR 2nN .   2n  2n  3nN 3n  3n  4nN 4n  .   .",
            ".   .   1n  1n  1i  1i  1n  2nN 2n  2n  2n  2n  .   2nN 2n  3n  3nR 3n  4n  .   .   .",
            ".   .   .   1nN 1n  1n  1n  2n  2n  2nN 2n  .   .   .   2n  3n  3n  3nN .   .   .   .",
        };
    }
}
