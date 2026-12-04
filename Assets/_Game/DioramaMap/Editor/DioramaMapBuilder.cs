using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static DungeonJam.Diorama.EditorTools.DioramaKit;

namespace DungeonJam.Diorama.EditorTools
{
    /// <summary>
    /// Генерирует автономный префаб карты-диорамы (Assets/_Game/DioramaMap/Prefabs/MapDiorama.prefab)
    /// и новую сцену просмотра (Assets/_Game/Scenes/MapDiorama.unity) с деревней, причалом, маяком,
    /// мельницей, рынком, руинами, плавным переходом в пещеру с кристаллами и горным снежным массивом.
    /// Не затрагивает World.unity, MainMenu.unity и основной игровой цикл.
    /// </summary>
    public static class DioramaMapBuilder
    {
        public const int Width = 64;
        public const int Depth = 50;
        public const string MapPrefabPath = RootDir + "/Prefabs/MapDiorama.prefab";
        public const string ScenePath = "Assets/_Game/Scenes/MapDiorama.unity";
        public const string VolumePath = RenderDir + "/DioramaVolumeProfile.asset";

        [MenuItem("Tools/Diorama/Build Map Diorama Scene")]
        public static void BuildFromMenu()
        {
            Build();
        }

        public static void Build()
        {
            EnsureDirs();
            var p = DioramaModels.CreatePalette();
            var k = DioramaModels.BuildKit(p);

            var grid = BuildGrid();
            ValidateConnectivity(grid, 13, 15);

            var root = new GameObject("MapDiorama");
            var data = root.AddComponent<DioramaMapData>();

            DioramaTerrainBaker.Bake(grid, Width, Depth, p, root.transform);
            DioramaBackdropBuilder.Build(grid, Width, Depth, p, root.transform);
            PopulatePropsAndMarkers(grid, k, data, root.transform);
            BuildBiomeParticles(data, root.transform);
            SetupBiomeZones(data);

            var prefab = SavePrefab(root, MapPrefabPath);
            var volume = EnsureVolumeProfile();
            BuildScene(prefab, volume);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[DioramaMap] Готово! Префаб: {MapPrefabPath}, Сцена: {ScenePath}");
        }

        // =====================================================================
        // Сетка карты 64 × 50 (128 × 100 м)
        // =====================================================================
        private static DioramaCell[,] BuildGrid()
        {
            var g = new DioramaCell[Width, Depth];
            for (int z = 0; z < Depth; z++)
                for (int x = 0; x < Width; x++)
                    g[x, z] = new DioramaCell { h = -1, baseY = -4, wallTop = 0, stairDir = -1, surface = SurfaceKind.Void };

            void Rect(int x0, int z0, int x1, int z1, int h, SurfaceKind s, BiomeKind b, int baseY = -4)
            {
                for (int z = Mathf.Max(0, z0); z <= Mathf.Min(Depth - 1, z1); z++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(Width - 1, x1); x++)
                        g[x, z] = new DioramaCell { h = h, baseY = baseY, surface = s, biome = b, stairDir = -1 };
            }

            void Cell(int x, int z, int h, SurfaceKind s, BiomeKind b, int baseY = -4, int stairDir = -1, bool bridgeAlongX = true, int wallTop = 0)
            {
                if (x < 0 || z < 0 || x >= Width || z >= Depth) return;
                g[x, z] = new DioramaCell
                {
                    h = h, baseY = baseY, surface = s, biome = b,
                    stairDir = stairDir, bridgeAlongX = bridgeAlongX, wallTop = wallTop
                };
            }

            // ----------------------------------------------------------------
            // 1. Бухта, причал и маяк (Юго-Запад)
            // ----------------------------------------------------------------
            Rect(2, 2, 18, 10, 0, SurfaceKind.WaterBay, BiomeKind.Village);
            // Неровная береговая кромка бухты
            Rect(2, 10, 4, 15, 2, SurfaceKind.GrassLush, BiomeKind.Village);
            Rect(4, 10, 8, 15, 3, SurfaceKind.Grass, BiomeKind.Village); // утёс маяка
            Rect(4, 9, 7, 10, 2, SurfaceKind.Grass, BiomeKind.Village);
            Rect(9, 10, 10, 12, 2, SurfaceKind.Grass, BiomeKind.Village);
            Rect(11, 10, 12, 10, 1, SurfaceKind.Cobble, BiomeKind.Village); // площадка перед причалом
            Rect(13, 10, 19, 11, 2, SurfaceKind.Grass, BiomeKind.Village);
            Rect(16, 8, 19, 10, 1, SurfaceKind.Grass, BiomeKind.Village);

            // Ступени на утёс маяка (h=2 -> h=3, подъём на запад -X)
            Cell(8, 12, 3, SurfaceKind.StairStone, BiomeKind.Village, -4, 3);
            Cell(8, 13, 3, SurfaceKind.StairStone, BiomeKind.Village, -4, 3);
            // Ступени от причала (h=1 -> h=2, подъём на север +Z)
            Cell(11, 11, 2, SurfaceKind.StairStone, BiomeKind.Village, -4, 0);
            Cell(12, 11, 2, SurfaceKind.StairStone, BiomeKind.Village, -4, 0);

            // ----------------------------------------------------------------
            // 2. Деревня «Тихий Ручей» (многоуровневые террасы, рынок, ферма, мельница)
            // ----------------------------------------------------------------
            Rect(5, 12, 22, 29, 2, SurfaceKind.Grass, BiomeKind.Village);
            Rect(3, 16, 4, 23, 2, SurfaceKind.GrassLush, BiomeKind.Village); // лесистая кромка запада деревни
            Rect(8, 13, 10, 15, 2, SurfaceKind.Grass, BiomeKind.Village); // подход к маяку

            // Центральная площадь с фонтаном и дорожки к дому героя / к мосту
            Rect(11, 13, 17, 20, 2, SurfaceKind.Cobble, BiomeKind.Village);
            Rect(8, 18, 10, 19, 2, SurfaceKind.Cobble, BiomeKind.Village);  // крыльцо дома героя -> площадь
            Rect(11, 12, 12, 13, 2, SurfaceKind.Cobble, BiomeKind.Village); // дорога к причалу
            Rect(18, 18, 22, 19, 2, SurfaceKind.Path, BiomeKind.Village);   // дорога к мосту через реку

            // Парк с вишней (терраса h=3 на западе)
            Rect(3, 24, 9, 31, 3, SurfaceKind.GrassLush, BiomeKind.Village);
            Rect(5, 26, 9, 28, 3, SurfaceKind.Cobble, BiomeKind.Village);
            Cell(10, 26, 3, SurfaceKind.StairStone, BiomeKind.Village, -4, 3); // подъём на запад -X
            Cell(10, 27, 3, SurfaceKind.StairStone, BiomeKind.Village, -4, 3);

            // Рыночная площадь (севернее фонтана)
            Rect(14, 21, 21, 28, 2, SurfaceKind.Cobble, BiomeKind.Village);

            // Верхняя терраса деревни (h=3 -> h=4, выровненный подъём)
            Rect(7, 31, 22, 33, 3, SurfaceKind.Grass, BiomeKind.Village);
            Rect(14, 31, 17, 32, 3, SurfaceKind.Cobble, BiomeKind.Village);
            Cell(15, 30, 3, SurfaceKind.StairStone, BiomeKind.Village, -4, 0); // h=2 -> h=3 на север
            Cell(16, 30, 3, SurfaceKind.StairStone, BiomeKind.Village, -4, 0);

            Rect(6, 34, 22, 41, 4, SurfaceKind.Grass, BiomeKind.Village);
            Rect(11, 34, 20, 36, 4, SurfaceKind.Path, BiomeKind.Village);
            Rect(15, 34, 16, 36, 4, SurfaceKind.Cobble, BiomeKind.Village);
            Cell(15, 33, 4, SurfaceKind.StairStone, BiomeKind.Village, -4, 0); // h=3 -> h=4 на север
            Cell(16, 33, 4, SurfaceKind.StairStone, BiomeKind.Village, -4, 0);

            // Лесной задник за деревней (ступенчатые холмы)
            Rect(2, 32, 5, 46, 4, SurfaceKind.GrassLush, BiomeKind.Village);
            Rect(3, 41, 22, 46, 5, SurfaceKind.GrassLush, BiomeKind.Village);
            Rect(5, 44, 20, 47, 6, SurfaceKind.GrassLush, BiomeKind.Village);

            // Река деревни с каскадом водопадов (x=23..25)
            Rect(23, 35, 25, 45, 4, SurfaceKind.WaterRiver, BiomeKind.Village);
            Rect(23, 27, 25, 34, 3, SurfaceKind.WaterRiver, BiomeKind.Village); // водопад z=35 -> 34
            Rect(23, 12, 25, 26, 2, SurfaceKind.WaterRiver, BiomeKind.Village); // водопад z=27 -> 26 у мельницы
            Rect(23, 8, 25, 11, 1, SurfaceKind.WaterRiver, BiomeKind.Village);  // водопад z=12 -> 11
            Rect(19, 4, 25, 7, 0, SurfaceKind.WaterBay, BiomeKind.Village);     // устье в бухту (водопад z=8 -> 7)
            // Берега устья и мыс, отделяющий бухту от глубокого каньона
            Rect(26, 2, 30, 11, 2, SurfaceKind.GrassLush, BiomeKind.Village);
            Rect(26, 8, 28, 12, 2, SurfaceKind.Grass, BiomeKind.Village);
            // Площадка под водяную мельницу (h=2 на западном берегу у каскада z=27)
            Rect(20, 26, 22, 29, 2, SurfaceKind.Cobble, BiomeKind.Village);

            // Деревянный мост через реку деревни (z=18..19, h=2)
            for (int x = 23; x <= 25; x++)
            {
                Cell(x, 18, 2, SurfaceKind.BridgeWood, BiomeKind.Village, -4, -1, true);
                Cell(x, 19, 2, SurfaceKind.BridgeWood, BiomeKind.Village, -4, -1, true);
            }

            // Ферма, загон овец и кузница (восток от реки)
            Rect(26, 12, 31, 24, 2, SurfaceKind.Grass, BiomeKind.Village);
            Rect(26, 18, 29, 23, 2, SurfaceKind.Path, BiomeKind.Village);
            // Верхняя площадка кузницы и дороги к крепостным воротам (h=3)
            Rect(26, 25, 31, 35, 3, SurfaceKind.Grass, BiomeKind.Village);
            Rect(26, 36, 32, 44, 5, SurfaceKind.GrassLush, BiomeKind.Village);
            Rect(27, 25, 30, 29, 3, SurfaceKind.Cobble, BiomeKind.Village);
            Cell(27, 24, 3, SurfaceKind.StairStone, BiomeKind.Village, -4, 0); // подъём с фермы к кузнице и воротам (на +Z)
            Cell(28, 24, 3, SurfaceKind.StairStone, BiomeKind.Village, -4, 0);

            // Крепостные ворота деревни (x=32, z=24..25, проход на восток +X на высоте h=3)
            Rect(31, 22, 32, 27, 3, SurfaceKind.Cobble, BiomeKind.Village);
            Rect(31, 28, 33, 35, 4, SurfaceKind.GrassLush, BiomeKind.Village);

            // ----------------------------------------------------------------
            // 3. Солнечный луг, руины и каньон с водопадами (Центр)
            // ----------------------------------------------------------------
            Rect(33, 19, 35, 31, 3, SurfaceKind.GrassMeadow, BiomeKind.Meadow);
            Rect(33, 24, 34, 25, 3, SurfaceKind.Path, BiomeKind.Meadow);
            Rect(34, 21, 34, 23, 3, SurfaceKind.Path, BiomeKind.Meadow);
            // Южная поляна с руинами и водопадом в каньон
            Rect(32, 10, 36, 18, 3, SurfaceKind.GrassMeadow, BiomeKind.Meadow);
            Rect(33, 14, 34, 18, 3, SurfaceKind.CobbleMoss, BiomeKind.Meadow);
            Rect(35, 11, 36, 13, 3, SurfaceKind.WaterRiver, BiomeKind.Meadow); // водопад со скалы на восток/юг

            // Подъём на предмостовую террасу луга (h=3 -> h=4, на восток +X)
            Rect(36, 18, 36, 25, 4, SurfaceKind.Paving, BiomeKind.Meadow, -6);
            Rect(36, 24, 36, 29, 4, SurfaceKind.GrassMeadow, BiomeKind.Meadow, -6);
            Cell(35, 21, 4, SurfaceKind.StairStone, BiomeKind.Meadow, -4, 1);
            Cell(35, 22, 4, SurfaceKind.StairStone, BiomeKind.Meadow, -4, 1);

            // Каньон-пропасть (x=37..40, глубина baseY=-6) и верхний ручей-водопад над бездной!
            Rect(37, 25, 40, 33, 4, SurfaceKind.GrassMeadow, BiomeKind.Meadow, -6);
            Rect(38, 25, 39, 31, 4, SurfaceKind.WaterRiver, BiomeKind.Meadow, -6); // льётся вниз в каньон на z=24!

            // Широкий каменный рунный мост через каньон (x=37..40, z=21..22, h=4)
            for (int x = 37; x <= 40; x++)
            {
                Cell(x, 21, 4, SurfaceKind.BridgeStone, BiomeKind.Meadow, -6, -1, true);
                Cell(x, 22, 4, SurfaceKind.BridgeStone, BiomeKind.Meadow, -6, -1, true);
            }

            // Площадь перед входом в пещеру (x=41..44, h=4)
            Rect(41, 16, 44, 27, 4, SurfaceKind.GrassMeadow, BiomeKind.Meadow, -6);
            Rect(41, 19, 44, 24, 4, SurfaceKind.Paving, BiomeKind.Meadow, -6);

            // ----------------------------------------------------------------
            // 4. Подземная кристальная пещера (плавный вход с факелами -> светящиеся кристаллы)
            // ----------------------------------------------------------------
            // Входная арка пещеры на x=45, z=21..22 (h=4)
            Rect(45, 20, 45, 23, 4, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);
            // Скальная стена фасада пещеры вокруг входа (плавный переход от мшистых скал к тёмной породе)
            for (int z = 16; z <= 29; z++)
            {
                if (z >= 20 && z <= 23) continue;
                int wt = z < 19 ? 6 + (z - 16) : 9;
                Cell(45, z, 4, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, wt);
            }

            // Лестница спуска внутрь пещеры (x=46, z=21..22: с h=4 запад -> h=3 восток, подъём на -X = 3)
            Cell(46, 21, 4, SurfaceKind.StairStone, BiomeKind.Cave, -6, 3);
            Cell(46, 22, 4, SurfaceKind.StairStone, BiomeKind.Cave, -6, 3);
            // Небольшие выступы вдоль x=46, чтобы стены были цельными
            Cell(46, 20, 4, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 7);
            Cell(46, 23, 4, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 8);

            // Основная камера пещеры (x=47..55, z=14..27, h=3)
            Rect(47, 14, 55, 27, 3, SurfaceKind.CaveFloor, BiomeKind.Cave, -6);
            // Участки мха и сырого пола
            Rect(47, 15, 49, 18, 3, SurfaceKind.CaveMoss, BiomeKind.Cave, -6);
            Rect(48, 23, 49, 26, 3, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);
            Rect(52, 15, 54, 18, 3, SurfaceKind.CaveMoss, BiomeKind.Cave, -6);
            Rect(52, 22, 54, 25, 3, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);

            // Подземное светящееся бирюзовое озеро (h=2) и пещерный водопад, вытекающий из скалы на z=28!
            Rect(50, 14, 51, 27, 2, SurfaceKind.CaveWater, BiomeKind.Cave, -6);

            // Деревянный шахтный мост через подземное озеро (x=50..51, z=20..21, h=3)
            for (int x = 50; x <= 51; x++)
            {
                Cell(x, 20, 3, SurfaceKind.BridgeWood, BiomeKind.Cave, -6, -1, true);
                Cell(x, 21, 3, SurfaceKind.BridgeWood, BiomeKind.Cave, -6, -1, true);
            }

            // Внешняя открытая кромка пещеры на юге (z=13, низкая, чтобы камера всё видела!)
            Rect(46, 13, 55, 13, 2, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);
            // Высокие задние стены пещеры (Восток и Север)
            for (int z = 13; z <= 29; z++)
            {
                Cell(56, z, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 9 + (z % 2));
                Cell(57, z, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 10);
            }
            for (int x = 46; x <= 52; x++)
            {
                Cell(x, 28, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 9);
                Cell(x, 29, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 10);
            }
            // Углублённый источник пещерного водопада прямо в нише северной стены (z=28, h=5 -> z=27, h=2)
            Rect(50, 28, 51, 28, 5, SurfaceKind.CaveWater, BiomeKind.Cave, -6);
            Cell(55, 28, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 8);
            Cell(55, 29, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 8);

            // Подъём к северному выходу из пещеры (x=53..54, z=26..29: h=3 -> 4 -> 5 на север +Z)
            Cell(53, 26, 4, SurfaceKind.StairStone, BiomeKind.Cave, -6, 0);
            Cell(54, 26, 4, SurfaceKind.StairStone, BiomeKind.Cave, -6, 0);
            Rect(53, 27, 54, 27, 4, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);
            Cell(53, 28, 5, SurfaceKind.StairStone, BiomeKind.Cave, -6, 0);
            Cell(54, 28, 5, SurfaceKind.StairStone, BiomeKind.Cave, -6, 0);
            Rect(53, 29, 54, 29, 5, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);

            // ----------------------------------------------------------------
            // 5. Плавный выход из пещеры в горную местность (деревянный мост вдоль обрыва -> снежные скалы)
            // ----------------------------------------------------------------
            // Подвесной деревянный настил через горное ущелье (x=53..54, z=30..33, h=5, проход вдоль Z)
            for (int z = 30; z <= 33; z++)
            {
                Cell(53, z, 5, SurfaceKind.BridgeWood, BiomeKind.Mountain, -6, -1, false);
                Cell(54, z, 5, SurfaceKind.BridgeWood, BiomeKind.Mountain, -6, -1, false);
            }

            // Предгорье: плавный переход камня -> камень со снегом -> чистый снег (h=5)
            Rect(52, 34, 57, 34, 5, SurfaceKind.MountainStone, BiomeKind.Mountain, -6);
            Rect(51, 35, 58, 36, 5, SurfaceKind.SnowStone, BiomeKind.Mountain, -6);
            Rect(52, 37, 56, 37, 5, SurfaceKind.Snow, BiomeKind.Mountain, -6);
            Rect(54, 38, 56, 39, 5, SurfaceKind.Paving, BiomeKind.Mountain, -6);
            Rect(55, 34, 58, 35, 5, SurfaceKind.Snow, BiomeKind.Mountain, -6);

            // Грандиозная горная лестница на запад (x=53..47, z=38..39: h=5 -> 6 -> 7 -> 8)
            Cell(53, 38, 6, SurfaceKind.StairStone, BiomeKind.Mountain, -6, 3);
            Cell(53, 39, 6, SurfaceKind.StairStone, BiomeKind.Mountain, -6, 3);
            Rect(51, 38, 52, 39, 6, SurfaceKind.Paving, BiomeKind.Mountain, -6);

            Cell(50, 38, 7, SurfaceKind.StairStone, BiomeKind.Mountain, -6, 3);
            Cell(50, 39, 7, SurfaceKind.StairStone, BiomeKind.Mountain, -6, 3);
            Rect(48, 38, 49, 39, 7, SurfaceKind.SnowStone, BiomeKind.Mountain, -6);

            Cell(47, 38, 8, SurfaceKind.StairStone, BiomeKind.Mountain, -6, 3);
            Cell(47, 39, 8, SurfaceKind.StairStone, BiomeKind.Mountain, -6, 3);

            // Подпорная снежно-каменная стена под горным плато и ледником
            Rect(43, 38, 46, 41, 8, SurfaceKind.Snow, BiomeKind.Mountain, -6);
            Rect(44, 39, 46, 41, 8, SurfaceKind.Paving, BiomeKind.Mountain, -6);
            Rect(47, 40, 56, 42, 9, SurfaceKind.Snow, BiomeKind.Mountain, -6);

            // Финальный подъём на вершину горы (z=42, h=8 -> h=9 на север +Z)
            Cell(45, 42, 9, SurfaceKind.StairStone, BiomeKind.Mountain, -6, 0);
            Cell(46, 42, 9, SurfaceKind.StairStone, BiomeKind.Mountain, -6, 0);

            // Снежное плато вершины (h=9) и высокие пики на заднике (h=10..12)
            Rect(41, 43, 55, 47, 9, SurfaceKind.Snow, BiomeKind.Mountain, -6);
            Rect(45, 43, 51, 46, 9, SurfaceKind.Paving, BiomeKind.Mountain, -6);
            Rect(40, 41, 42, 47, 9, SurfaceKind.Snow, BiomeKind.Mountain, -6);
            Rect(41, 48, 59, 49, 11, SurfaceKind.Snow, BiomeKind.Mountain, -6);
            Rect(46, 47, 54, 48, 10, SurfaceKind.Snow, BiomeKind.Mountain, -6);
            Rect(55, 45, 61, 49, 12, SurfaceKind.Snow, BiomeKind.Mountain, -6);

            // Горный ледниковый пруд и ледяной водопад в ущелье (x=56..60)
            Rect(56, 40, 60, 44, 9, SurfaceKind.Snow, BiomeKind.Mountain, -6);
            Rect(57, 41, 59, 43, 9, SurfaceKind.Ice, BiomeKind.Mountain, -6);
            Rect(56, 40, 57, 41, 9, SurfaceKind.WaterRiver, BiomeKind.Mountain, -6);
            // Средний каскад водопада у восточного обрыва
            Rect(57, 36, 59, 39, 5, SurfaceKind.WaterRiver, BiomeKind.Mountain, -6);
            Rect(59, 36, 61, 44, 10, SurfaceKind.Snow, BiomeKind.Mountain, -6);

            // Заделать щели между прямоугольниками рельефа (пропасти под мостами остаются).
            DioramaGapFiller.Fill(g, Width, Depth);
            return g;
        }

        // =====================================================================
        // Расстановка построек, деревьев, света, кристаллов и маркеров
        // =====================================================================
        private static void PopulatePropsAndMarkers(DioramaCell[,] grid, DioramaModels.Kit k, DioramaMapData data, Transform root)
        {
            var structures = Group("Structures", root);
            var nature = Group("Nature", root);
            var villageProps = Group("VillageProps", root);
            var caveProps = Group("CaveProps", root);
            var mountainProps = Group("MountainProps", root);
            var markers = Group("Markers", root);

            float Y(int x, int z) => grid[x, z].h;
            GameObject Put(GameObject prefab, Transform parent, float gx, float gz, float y, float yaw = 0f, float scale = 1f)
            {
                if (prefab == null) return null;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.localPosition = new Vector3((gx + 0.5f) * DioramaTerrainBaker.CellSize, y, (gz + 0.5f) * DioramaTerrainBaker.CellSize);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                if (!Mathf.Approximately(scale, 1f)) go.transform.localScale = Vector3.one * scale;
                return go;
            }

            // --- Причал и маяк ---
            Put(k.pierDock, structures, 11.5f, 9.6f, 1f, 0f);
            Put(k.rowboat, structures, 14.5f, 5.2f, -0.25f, 18f);
            Put(k.crate, villageProps, 10.6f, 7.8f, 1.56f, 15f);
            Put(k.barrel, villageProps, 12.2f, 8.6f, 1.56f, 0f);
            Put(k.lighthouse, structures, 5.6f, 12.6f, Y(5, 12), 0f);

            // --- Деревня: площадь, дома, рынок ---
            Put(k.fountain, structures, 14.5f, 16.5f, 2f, 0f);
            Put(k.bench, villageProps, 12.4f, 16.5f, 2f, 90f);
            Put(k.bench, villageProps, 16.6f, 16.5f, 2f, 270f);
            Put(k.bench, villageProps, 14.5f, 14.3f, 2f, 0f);
            Put(k.bench, villageProps, 14.5f, 18.7f, 2f, 180f);
            Put(k.lamp, villageProps, 11.4f, 13.4f, 2f, 0f);
            Put(k.lamp, villageProps, 17.4f, 19.6f, 2f, 180f);
            Put(k.lamp, villageProps, 13.4f, 29.4f, 2f, 0f);
            Put(k.lamp, villageProps, 20.6f, 21.4f, 2f, 90f);

            // Дом героя и ограда
            Put(k.cottageBlue, structures, 8.2f, 22.0f, 2f, 0f);
            Put(k.barrel, villageProps, 6.2f, 20.5f, 2f, 0f);
            Put(k.crate, villageProps, 10.2f, 20.5f, 2f, 20f);
            for (int x = 6; x <= 9; x++) Put(k.fence, villageProps, x, 17.6f, 2f, 0f);
            Put(k.fence, villageProps, 5.6f, 18.5f, 2f, 90f);
            Put(k.fence, villageProps, 5.6f, 19.5f, 2f, 90f);

            // Рынок
            Put(k.marketRed, structures, 15.5f, 27.2f, 2f, 0f);
            Put(k.marketYellow, structures, 18.5f, 27.2f, 2f, 0f);
            Put(k.marketTeal, structures, 20.4f, 24.0f, 2f, 90f);
            Put(k.marketGreen, structures, 16.2f, 21.4f, 2f, 180f);
            Put(k.well, villageProps, 12.8f, 24.0f, 2f, 0f);
            Put(k.cart, villageProps, 19.2f, 21.2f, 2f, -35f);

            // Парк с сакурой
            Put(k.cherryBlossom, nature, 6.5f, 29.2f, 3f, 25f, 1.15f);
            Put(k.oakA, nature, 4.3f, 25.5f, 3f, 90f);
            Put(k.bench, villageProps, 6.5f, 26.2f, 3f, 180f);
            Put(k.flowerPatch, nature, 4.6f, 28.5f, 3f, 0f);
            Put(k.flowerPatch, nature, 8.2f, 29.6f, 3f, 45f);

            // Верхние дома
            Put(k.cottageRed, structures, 10.5f, 37.5f, 4f, 0f);
            Put(k.cottageThatch, structures, 19.5f, 38.0f, 4f, 0f);
            Put(k.hayBale, villageProps, 13.4f, 38.2f, 4f, 15f);
            Put(k.cart, villageProps, 16.8f, 37.8f, 4f, 40f);
            for (int x = 8; x <= 13; x++) Put(k.fence, villageProps, x, 34.2f, 4f, 0f);
            for (int x = 18; x <= 21; x++) Put(k.fence, villageProps, x, 34.2f, 4f, 0f);

            // Мельница (колесо крутится прямо в каскаде реки на z=26.5!)
            Put(k.watermill, structures, 21.6f, 26.8f, 2f, 270f);
            Put(k.crate, villageProps, 20.4f, 25.5f, 2f, 10f);
            Put(k.barrel, villageProps, 21.5f, 25.3f, 2f, 0f);

            // Ферма, овцы и кузница
            for (int x = 27; x <= 29; x++)
                for (int z = 13; z <= 15; z++) Put(k.wheatPatch, villageProps, x, z, 2f, 0f);
            Put(k.pumpkinPatch, villageProps, 30f, 14f, 2f, 0f);
            Put(k.pumpkinPatch, villageProps, 30f, 15f, 2f, 90f);
            Put(k.hayBale, villageProps, 30.2f, 16.8f, 2f, 20f);

            for (int x = 28; x <= 30; x++) { Put(k.fence, villageProps, x, 19.6f, 2f, 0f); Put(k.fence, villageProps, x, 22.4f, 2f, 0f); }
            for (int z = 20; z <= 22; z++) { Put(k.fence, villageProps, 27.5f, z, 2f, 90f); Put(k.fence, villageProps, 30.5f, z, 2f, 90f); }
            Put(k.sheep, villageProps, 28.4f, 20.6f, 2f, 35f);
            Put(k.sheep, villageProps, 29.6f, 21.4f, 2f, 140f);
            Put(k.sheep, villageProps, 28.8f, 21.7f, 2f, -60f);

            Put(k.forge, structures, 28.5f, 28.2f, 3f, 0f);
            Put(k.gatehouse, structures, 32.0f, 24.5f, 3f, 90f);

            // Лесной задник деревни
            for (int x = 3; x <= 21; x += 2)
                for (int z = 42; z <= 46; z += 2)
                {
                    if (grid[x, z].h < 0) continue;
                    var tree = ((x + z) % 3 == 0) ? k.pineA : ((x * 3 + z) % 2 == 0) ? k.oakA : k.birch;
                    Put(tree, nature, x + (Hash(x, z, 11) - 0.5f) * 0.4f, z + (Hash(x, z, 12) - 0.5f) * 0.4f,
                        Y(x, z), Hash(x, z, 13) * 360f, 0.9f + Hash(x, z, 14) * 0.3f);
                }
            for (int z = 33; z <= 43; z += 3)
                for (int x = 27; x <= 31; x += 2)
                    if (grid[x, z].h >= 4) Put((x + z) % 2 == 0 ? k.oakB : k.pineB, nature, x, z, Y(x, z), Hash(x, z, 19) * 360f);
            Put(k.oakA, nature, 3.4f, 14.5f, Y(3, 14), 45f);
            Put(k.oakB, nature, 3.6f, 20.5f, Y(3, 20), 120f);
            Put(k.pineA, nature, 3.4f, 18.0f, Y(3, 18), 20f);
            Put(k.pineB, nature, 28.0f, 5.0f, Y(28, 5), 40f);
            Put(k.oakA, nature, 29.2f, 8.2f, Y(29, 8), 110f);

            // --- Луг, руины и каменный мост через каньон ---
            Put(k.ruinedArch, structures, 33.5f, 15.0f, 3f, 0f);
            Put(k.brokenPillar, nature, 32.4f, 12.8f, 3f, 20f);
            Put(k.brokenPillar, nature, 35.4f, 17.5f, 3f, 110f);
            Put(k.chest, villageProps, 33.5f, 11.4f, 3f, 0f);
            Put(k.oakA, nature, 33.4f, 29.2f, 3f, 30f);
            Put(k.birch, nature, 34.6f, 27.6f, 3f, 150f);
            Put(k.tallGrass, nature, 33.2f, 20.2f, 3f, 0f);
            Put(k.flowerPatch, nature, 34.4f, 19.6f, 3f, 45f);
            Put(k.tallGrass, nature, 38.4f, 29.5f, 4f, 0f);
            Put(k.oakB, nature, 39.4f, 31.8f, 4f, 80f);

            // Жаровни и знамёна на рунном мосту
            Put(k.brazier, structures, 36.2f, 20.1f, 4f, 0f);
            Put(k.brazier, structures, 36.2f, 22.9f, 4f, 0f);
            Put(k.brazier, structures, 40.8f, 20.1f, 4f, 0f);
            Put(k.brazier, structures, 40.8f, 22.9f, 4f, 0f);
            Put(k.bannerRed, structures, 36.6f, 20.1f, 4f, 90f);
            Put(k.bannerBlue, structures, 36.6f, 22.9f, 4f, 90f);
            Put(k.bannerRed, structures, 40.4f, 20.1f, 4f, 270f);
            Put(k.bannerBlue, structures, 40.4f, 22.9f, 4f, 270f);

            // Преддверие пещеры
            Put(k.brazier, caveProps, 43.8f, 19.6f, 4f, 0f);
            Put(k.brazier, caveProps, 43.8f, 23.4f, 4f, 0f);
            Put(k.brokenPillar, nature, 41.6f, 17.5f, 4f, 15f);
            Put(k.oakB, nature, 42.2f, 26.2f, 4f, 40f);
            Put(k.cavePortalArch, caveProps, 45.0f, 21.5f, 4f, 90f);

            // --- Кристальная пещера ---
            Put(k.caveOverhang, caveProps, 47.5f, 21.5f, 3f, 90f);
            Put(k.caveOverhang, caveProps, 53.5f, 27.5f, 4f, 0f);

            Put(k.crystalPurple, caveProps, 47.6f, 15.2f, 3f, 20f, 1.15f);
            Put(k.crystalCyan, caveProps, 48.6f, 25.4f, 3f, 75f, 1.2f);
            Put(k.crystalPurple, caveProps, 53.6f, 15.2f, 3f, 140f, 1.25f);
            Put(k.crystalCyan, caveProps, 54.4f, 23.6f, 3f, 45f, 1.1f);
            Put(k.crystalPurple, caveProps, 52.2f, 26.4f, 3f, 200f, 1.0f);

            Put(k.shroomPink, caveProps, 47.4f, 17.6f, 3f, 10f);
            Put(k.shroomTeal, caveProps, 49.0f, 16.4f, 3f, 65f);
            Put(k.shroomTeal, caveProps, 52.4f, 16.6f, 3f, 120f);
            Put(k.shroomPink, caveProps, 53.8f, 18.2f, 3f, 35f);
            Put(k.shroomTeal, caveProps, 48.2f, 24.0f, 3f, 95f);

            Put(k.stalagmite, caveProps, 47.4f, 26.5f, 3f, 15f);
            Put(k.stalagmite, caveProps, 54.6f, 14.8f, 3f, 70f);
            Put(k.mineSupport, caveProps, 49.0f, 20.5f, 3f, 90f);
            Put(k.mineSupport, caveProps, 52.2f, 20.5f, 3f, 90f);
            for (int x = 48; x <= 52; x++) Put(k.mineRails, caveProps, x, 20.5f, 3f, 90f);
            Put(k.caveLamp, caveProps, 46.8f, 22.8f, 3f, 0f);
            Put(k.caveLamp, caveProps, 52.8f, 25.4f, 3f, 0f);
            Put(k.cavePortalArch, caveProps, 53.5f, 29.2f, 5f, 0f);

            // --- Горная местность ---
            Put(k.torchPost, mountainProps, 52.2f, 34.4f, 5f, 0f);
            Put(k.torchPost, mountainProps, 55.6f, 37.6f, 5f, 0f);
            Put(k.rockSnow, mountainProps, 57.2f, 34.6f, 5f, 35f);
            Put(k.rockSnow, mountainProps, 51.6f, 36.2f, 5f, 110f);

            Put(k.torchPost, mountainProps, 51.5f, 37.6f, 6f, 0f);
            Put(k.torchPost, mountainProps, 48.5f, 37.6f, 7f, 0f);
            Put(k.rampart, mountainProps, 44.0f, 38.0f, 8f, 0f);
            Put(k.rampart, mountainProps, 45.0f, 38.0f, 8f, 0f);
            Put(k.rampart, mountainProps, 46.0f, 38.0f, 8f, 0f);
            Put(k.torchPost, mountainProps, 44.3f, 41.2f, 8f, 0f);

            Put(k.watchtower, mountainProps, 42.5f, 45.5f, 9f, 0f);
            Put(k.summitShrine, mountainProps, 50.5f, 45.2f, 9f, 0f);
            Put(k.chest, mountainProps, 52.5f, 45.6f, 9f, 215f);
            Put(k.brazier, mountainProps, 48.5f, 44.2f, 9f, 0f);
            Put(k.brazier, mountainProps, 52.5f, 44.2f, 9f, 0f);

            for (int x = 47; x <= 54; x++)
                Put(k.rampart, mountainProps, x, 42.2f, 9f, 0f);

            // Снежные ели на вершинах гор
            int[][] pineCoords =
            {
                new[] { 40, 42 }, new[] { 40, 45 }, new[] { 42, 48 }, new[] { 44, 48 },
                new[] { 47, 48 }, new[] { 50, 48 }, new[] { 53, 48 }, new[] { 56, 47 },
                new[] { 58, 46 }, new[] { 60, 42 }, new[] { 60, 39 }, new[] { 55, 44 },
                new[] { 52, 41 }, new[] { 49, 41 }
            };
            foreach (var pc in pineCoords)
            {
                int px = pc[0], pz = pc[1];
                if (grid[px, pz].h < 0) continue;
                Put((px + pz) % 2 == 0 ? k.snowPineA : k.snowPineB, mountainProps, px, pz, Y(px, pz), Hash(px, pz, 77) * 360f);
            }

            // --- Маркеры для будущей игровой привязки ---
            Transform Mk(string name, float gx, float gz, float y, float yaw = 0f)
            {
                var go = new GameObject(name);
                go.transform.SetParent(markers, false);
                go.transform.localPosition = new Vector3((gx + 0.5f) * DioramaTerrainBaker.CellSize, y, (gz + 0.5f) * DioramaTerrainBaker.CellSize);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                return go.transform;
            }

            data.heroStart = Mk("HeroStart", 11.5f, 15.5f, 2f, 45f);
            data.shopSpot = Mk("ShopSpot", 17.5f, 24.5f, 2f, 180f);
            data.trainerSpots.Add(Mk("Trainer_0_VillageSquare", 14.5f, 12.8f, 2f, 0f));
            data.trainerSpots.Add(Mk("Trainer_1_Lighthouse", 6.5f, 10.6f, 3f, 90f));
            data.trainerSpots.Add(Mk("Trainer_2_Farm", 27.5f, 17.5f, 2f, 270f));
            data.trainerSpots.Add(Mk("Trainer_3_GateBoss", 30.2f, 24.5f, 3f, 270f));
            data.trainerSpots.Add(Mk("Trainer_4_MeadowRuins", 33.8f, 17.5f, 3f, 0f));
            data.trainerSpots.Add(Mk("Trainer_5_CaveCrystal", 48.5f, 21.5f, 3f, 270f));
            data.trainerSpots.Add(Mk("Trainer_6_CaveExit", 53.5f, 23.5f, 3f, 180f));
            data.trainerSpots.Add(Mk("Trainer_7_MountainPass", 53.5f, 35.8f, 5f, 180f));
            data.trainerSpots.Add(Mk("Trainer_8_MountainSummit", 48.5f, 45.2f, 9f, 180f));
        }

        // =====================================================================
        // Частицы атмосферы (пыльца, споры пещеры, снег в горах)
        // =====================================================================
        private static void BuildBiomeParticles(DioramaMapData data, Transform root)
        {
            var fxRoot = new GameObject("AtmosphereParticles").transform;
            fxRoot.SetParent(root, false);

            var pixel = TexAlpha("D_FxPixel", 4, 4, (x, y) => Color.white, true);
            var mist = TexAlpha("D_FxMist", 64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
                float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d);
                return new Color(1f, 1f, 1f, a);
            }, false);

            Material MakeFxMat(string name, Texture2D tex, bool add)
            {
                string path = $"{MatDir}/{name}.mat";
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                else if (m.shader != shader) m.shader = shader;
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", add ? 2f : 0f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(m);
                return m;
            }

            var matAdd = MakeFxMat("D_FxAdd", pixel, true);
            var matAlpha = MakeFxMat("D_FxAlpha", pixel, false);
            var matMist = MakeFxMat("D_FxMist", mist, false);

            ParticleSystem SpawnFx(string name, Vector3 pos, Vector3 boxSize, Material mat, int maxP, float rate,
                float life, float minSz, float maxSz, Color col, float grav, float velY, float noise)
            {
                var go = new GameObject(name);
                go.transform.SetParent(fxRoot, false);
                go.transform.localPosition = pos;
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.maxParticles = maxP;
                main.startLifetime = life;
                main.startSize = new ParticleSystem.MinMaxCurve(minSz, maxSz);
                main.startColor = col;
                main.startSpeed = 0f;
                main.gravityModifier = grav;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.prewarm = true;
                var em = ps.emission;
                em.rateOverTime = rate;
                var sh = ps.shape;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = boxSize;
                if (Mathf.Abs(velY) > 0.001f)
                {
                    var vel = ps.velocityOverLifetime;
                    vel.enabled = true;
                    vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                    vel.y = new ParticleSystem.MinMaxCurve(velY * 0.8f, velY * 1.2f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                }
                if (noise > 0.001f)
                {
                    var n = ps.noise;
                    n.enabled = true;
                    n.strength = noise;
                    n.frequency = 0.4f;
                }
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = mat;
                return ps;
            }

            // Пыльца в деревне и на лугу
            SpawnFx("VillagePollen", new Vector3(38f, 4.5f, 44f), new Vector3(44f, 4f, 44f), matAdd, 120, 14f,
                8f, 0.08f, 0.16f, new Color(2.2f, 1.9f, 0.9f, 0.8f), 0f, 0.08f, 0.35f);
            // Светящиеся споры и туман в пещере
            SpawnFx("CaveSpores", new Vector3(102f, 4.8f, 42f), new Vector3(18f, 3.5f, 24f), matAdd, 110, 16f,
                7f, 0.09f, 0.19f, new Color(0.8f, 2.5f, 2.8f, 0.85f), 0f, 0.18f, 0.3f);
            SpawnFx("CaveMist", new Vector3(101f, 3.4f, 41f), new Vector3(16f, 1.2f, 20f), matMist, 30, 2.5f,
                14f, 4f, 7f, new Color(0.25f, 0.7f, 0.78f, 0.16f), 0f, 0.04f, 0.1f);
            // Туман в каньоне под водопадами
            SpawnFx("ChasmMist", new Vector3(77f, -2.5f, 38f), new Vector3(10f, 2f, 34f), matMist, 36, 3f,
                14f, 5f, 9f, new Color(0.75f, 0.88f, 0.96f, 0.22f), 0f, 0.12f, 0.12f);
            // Снегопад в горах
            SpawnFx("MountainSnow", new Vector3(102f, 15f, 84f), new Vector3(38f, 5f, 32f), matAlpha, 260, 42f,
                7f, 0.09f, 0.18f, new Color(0.95f, 0.98f, 1f, 0.9f), 0.05f, -1.6f, 0.45f);
        }

        // =====================================================================
        // Зоны биомов для плавного перехода света и тумана
        // =====================================================================
        private static void SetupBiomeZones(DioramaMapData data)
        {
            data.zones.Clear();
            // 0: Деревня и бухта
            data.zones.Add(new DioramaMapData.BiomeZone
            {
                id = "village",
                displayName = "Деревня Тихий Ручей",
                center = new Vector3(34f, 3f, 44f),
                halfExtents = new Vector3(28f, 10f, 32f),
                previewSpawn = new Vector3(33f, 2f, 33f),
                blendMargin = 10f,
                ambientColor = new Color(0.56f, 0.54f, 0.47f),
                fogColor = new Color(0.58f, 0.74f, 0.87f),
                fogStart = 68f,
                fogEnd = 210f,
                sunColor = new Color(1f, 0.93f, 0.8f),
                sunIntensity = 1.3f,
                sunEuler = new Vector3(48f, -35f, 0f),
                shadowStrength = 0.8f
            });
            // 1: Луг и мост с водопадами
            data.zones.Add(new DioramaMapData.BiomeZone
            {
                id = "meadow",
                displayName = "Изумрудные руины",
                center = new Vector3(76f, 4f, 44f),
                halfExtents = new Vector3(12f, 10f, 24f),
                previewSpawn = new Vector3(73f, 4f, 43f),
                blendMargin = 8f,
                ambientColor = new Color(0.58f, 0.56f, 0.44f),
                fogColor = new Color(0.72f, 0.78f, 0.74f),
                fogStart = 62f,
                fogEnd = 195f,
                sunColor = new Color(1f, 0.9f, 0.7f),
                sunIntensity = 1.4f,
                sunEuler = new Vector3(44f, -42f, 0f),
                shadowStrength = 0.85f
            });
            // 2: Подземная пещера (плавно гасит солнце, уводит туман в глубокий бирюзово-тёмный)
            data.zones.Add(new DioramaMapData.BiomeZone
            {
                id = "cave",
                displayName = "Кристальная пещера",
                center = new Vector3(102f, 3f, 42f),
                halfExtents = new Vector3(10f, 8f, 14f),
                previewSpawn = new Vector3(97f, 3f, 43f),
                blendMargin = 7f,
                ambientColor = new Color(0.18f, 0.25f, 0.30f),
                fogColor = new Color(0.05f, 0.09f, 0.13f),
                fogStart = 28f,
                fogEnd = 92f,
                sunColor = new Color(0.45f, 0.62f, 0.88f),
                sunIntensity = 0.35f,
                sunEuler = new Vector3(66f, -20f, 0f),
                shadowStrength = 0.45f
            });
            // 3: Снежная горная местность
            data.zones.Add(new DioramaMapData.BiomeZone
            {
                id = "mountain",
                displayName = "Заснеженный хребет",
                center = new Vector3(102f, 9f, 82f),
                halfExtents = new Vector3(22f, 12f, 16f),
                previewSpawn = new Vector3(105f, 5f, 71f),
                blendMargin = 8f,
                ambientColor = new Color(0.56f, 0.63f, 0.74f),
                fogColor = new Color(0.74f, 0.82f, 0.90f),
                fogStart = 48f,
                fogEnd = 180f,
                sunColor = new Color(0.92f, 0.95f, 1f),
                sunIntensity = 1.15f,
                sunEuler = new Vector3(38f, -55f, 0f),
                shadowStrength = 0.68f
            });
        }

        // =====================================================================
        // Проверка связности проходимых путей от старта до всех ключевых точек
        // =====================================================================
        private static void ValidateConnectivity(DioramaCell[,] g, int startX, int startZ)
        {
            DioramaTerrainBaker.ResolveStairs(g, Width, Depth);
            var visited = new bool[Width, Depth];
            var q = new Queue<Vector2Int>();
            q.Enqueue(new Vector2Int(startX, startZ));
            visited[startX, startZ] = true;

            int[] dx = { 0, 1, 0, -1 };
            int[] dz = { 1, 0, -1, 0 };

            bool CanStep(int x0, int z0, int x1, int z1)
            {
                if (x1 < 0 || z1 < 0 || x1 >= Width || z1 >= Depth) return false;
                var a = g[x0, z0];
                var b = g[x1, z1];
                if (!DioramaTerrainBaker.IsWalkable(b)) return false;
                if (a.h == b.h) return true;
                // Подъём или спуск по лестнице (1 м)
                if (DioramaTerrainBaker.IsStair(b.surface) && (b.h == a.h + 1 || b.h == a.h)) return true;
                if (DioramaTerrainBaker.IsStair(a.surface) && (a.h - 1 == b.h || a.h == b.h)) return true;
                return false;
            }

            int count = 0;
            while (q.Count > 0)
            {
                var cur = q.Dequeue();
                count++;
                for (int i = 0; i < 4; i++)
                {
                    int nx = cur.x + dx[i], nz = cur.y + dz[i];
                    if (nx < 0 || nz < 0 || nx >= Width || nz >= Depth || visited[nx, nz]) continue;
                    if (!CanStep(cur.x, cur.y, nx, nz)) continue;
                    visited[nx, nz] = true;
                    q.Enqueue(new Vector2Int(nx, nz));
                }
            }

            var landmarks = new (string name, int x, int z)[]
            {
                ("Причал", 11, 10), ("Маяк", 6, 12), ("Рынок", 17, 23), ("Парк сакуры", 7, 27),
                ("Верхняя деревня", 15, 36), ("Ферма", 27, 17), ("Кузница", 28, 26), ("Ворота", 32, 24),
                ("Руины луга", 34, 16), ("Рунный мост", 38, 21), ("Вход пещеры", 45, 21),
                ("Шахтный мост пещеры", 50, 20), ("Выход пещеры", 53, 29), ("Мост в горы", 53, 32),
                ("Горная лестница", 50, 38), ("Вершина гор", 49, 45)
            };
            var missing = new List<string>();
            foreach (var l in landmarks)
                if (!visited[l.x, l.z]) missing.Add($"{l.name} ({l.x},{l.z})");

            if (missing.Count > 0)
                Debug.LogError($"[DioramaMap] Недоступны точки: {string.Join(", ", missing)}");
            else
                Debug.Log($"[DioramaMap] Проверка связности: пройдено {count} клеток, все 16 точек доступны!");
        }

        // =====================================================================
        // Сцена и профиль объёма (изолированно от основной игры)
        // =====================================================================
        private static VolumeProfile EnsureVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.75f);
            bloom.scatter.Override(0.65f);

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.Neutral);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.12f);
            color.contrast.Override(10f);
            color.saturation.Override(12f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.5f);

            foreach (var c in profile.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void BuildScene(GameObject mapPrefab, VolumeProfile profile)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Камера
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.58f, 0.74f, 0.87f);
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 360f;
            camGo.AddComponent<AudioListener>();
            var uac = cam.GetUniversalAdditionalCameraData();
            uac.renderPostProcessing = true;
            uac.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            // Солнце
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.8f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun;

            // Пост-обработка
            var volGo = new GameObject("Global Volume (Diorama)");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;

            // Атмосфера карты: туман для объёма, блики, солнечные лучи (MapAtmosphereFx).
            var atmoFxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/World/MapAtmosphereFx.prefab");
            if (atmoFxPrefab != null) PrefabUtility.InstantiatePrefab(atmoFxPrefab);

            // Префаб карты
            var mapInst = (GameObject)PrefabUtility.InstantiatePrefab(mapPrefab);
            var mapData = mapInst.GetComponent<DioramaMapData>();

            // Временный персонаж-проводник для просмотра карты (удалите при подключении GameManager)
            var explorerGo = new GameObject("PreviewExplorer");
            var cc = explorerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.35f;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.name = "Visual";
            body.transform.SetParent(explorerGo.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.65f, 0.85f, 0.65f);
            var explorer = explorerGo.AddComponent<DioramaPreviewExplorer>();
            explorer.mapData = mapData;
            explorer.followCamera = cam;
            if (mapData != null && mapData.heroStart != null)
            {
                explorerGo.transform.position = mapData.heroStart.position + Vector3.up * 0.1f;
                var rot = Quaternion.Euler(explorer.pitch, explorer.yaw, 0f);
                cam.transform.SetPositionAndRotation(explorerGo.transform.position + Vector3.up * 1.2f - rot * Vector3.forward * explorer.distance, rot);
            }

            // Директор атмосферы (плавные переходы) и срез крыш/сводов пещеры
            var dirGo = new GameObject("DioramaDirector");
            var atmo = dirGo.AddComponent<DioramaAtmosphereDirector>();
            atmo.mapData = mapData;
            atmo.sun = sun;
            atmo.target = explorerGo.transform;
            var cut = dirGo.AddComponent<DioramaCutaway>();
            cut.mapData = mapData;
            cut.target = explorerGo.transform;

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
