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
        public const int Width = 97;
        public const int Depth = 50;
        /// <summary>
        /// На сколько клеток горы сдвинуты на восток относительно первой версии карты (луг стал шире).
        /// Используется и задником (DioramaBackdropBuilder), и заделкой щелей (DioramaGapFiller).
        /// </summary>
        public const int Shift = 25;
        public const float ShiftM = Shift * DioramaTerrainBaker.CellSize;
        /// <summary>Версия раскладки карты. Сохранения со старой раскладкой не восстанавливают позицию ГГ.</summary>
        public const int LayoutVersion = 2;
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
            ValidateGates(grid, 13, 15);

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
        // Сетка карты 97 × 50 (194 × 100 м)
        // =====================================================================
        /// <summary>Сетка карты для рисунка мини-карты (WorldMapBaker).</summary>
        public static DioramaCell[,] GridForWorldMap() => BuildGrid();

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
            // 3. Река между деревней и лугом и деревянный мост (закрыт, пока не побеждён Староста Борис)
            // ----------------------------------------------------------------
            Rect(33, 0, 35, 47, 2, SurfaceKind.WaterRiver, BiomeKind.Meadow);
            for (int x = 33; x <= 35; x++)
            {
                Cell(x, 24, 3, SurfaceKind.BridgeWood, BiomeKind.Meadow, -4, -1, true);
                Cell(x, 25, 3, SurfaceKind.BridgeWood, BiomeKind.Meadow, -4, -1, true);
            }

            // ----------------------------------------------------------------
            // 4. Зелёный луг (x=36..61): руины, пруд, поля, роща и холм с ветряной мельницей
            // ----------------------------------------------------------------
            Rect(36, 2, 61, 29, 3, SurfaceKind.GrassMeadow, BiomeKind.Meadow);
            Rect(36, 30, 59, 46, 3, SurfaceKind.GrassMeadow, BiomeKind.Meadow); // к северу каньон шире — горы далеко
            // Дорога: от моста на восток, к руинам на юг, к мельнице на север
            Rect(36, 24, 46, 25, 3, SurfaceKind.Path, BiomeKind.Meadow);
            Rect(45, 21, 46, 25, 3, SurfaceKind.Path, BiomeKind.Meadow);
            Rect(46, 21, 56, 22, 3, SurfaceKind.Path, BiomeKind.Meadow);
            Rect(41, 13, 42, 23, 3, SurfaceKind.Path, BiomeKind.Meadow);
            Rect(50, 23, 51, 26, 3, SurfaceKind.Path, BiomeKind.Meadow);
            // Южная поляна с руинами
            Rect(38, 5, 46, 12, 3, SurfaceKind.GrassLush, BiomeKind.Meadow);
            Rect(40, 7, 42, 12, 3, SurfaceKind.CobbleMoss, BiomeKind.Meadow);
            // Пруд травницы и ручей, срывающийся с южного края диорамы
            Rect(48, 6, 52, 10, 2, SurfaceKind.WaterRiver, BiomeKind.Meadow);
            Rect(50, 2, 51, 5, 2, SurfaceKind.WaterRiver, BiomeKind.Meadow);
            // Северная роща и пшеничные поля
            Rect(37, 36, 46, 46, 3, SurfaceKind.GrassLush, BiomeKind.Meadow);
            Rect(39, 42, 42, 45, 4, SurfaceKind.GrassLush, BiomeKind.Meadow); // лесистый пригорок (без подъёма)
            Rect(44, 31, 50, 37, 3, SurfaceKind.Path, BiomeKind.Meadow);       // пашня под пшеницей
            // Холм ветряной мельницы (h=4) и терраса у рунного моста (h=4, у каньона дно -6)
            Rect(52, 25, 57, 32, 4, SurfaceKind.GrassMeadow, BiomeKind.Meadow, -6);
            Rect(54, 27, 56, 30, 4, SurfaceKind.Paving, BiomeKind.Meadow, -6);
            Rect(58, 14, 61, 29, 4, SurfaceKind.GrassMeadow, BiomeKind.Meadow, -6);
            Rect(58, 19, 61, 24, 4, SurfaceKind.Paving, BiomeKind.Meadow, -6);
            Cell(57, 21, 4, SurfaceKind.StairStone, BiomeKind.Meadow, -6, 1); // дорога → терраса (на восток)
            Cell(57, 22, 4, SurfaceKind.StairStone, BiomeKind.Meadow, -6, 1);
            Cell(50, 27, 4, SurfaceKind.StairStone, BiomeKind.Meadow, -6, 0); // дорога → холм мельницы (на север)
            Cell(51, 27, 4, SurfaceKind.StairStone, BiomeKind.Meadow, -6, 0);
            Rect(50, 28, 51, 30, 4, SurfaceKind.Path, BiomeKind.Meadow, -6);

            // Широкий каменный рунный мост через каньон (x=62..65, z=21..22, h=4) — проход к Пещере Эха
            for (int x = 62; x <= 65; x++)
            {
                Cell(x, 21, 4, SurfaceKind.BridgeStone, BiomeKind.Meadow, -6, -1, true);
                Cell(x, 22, 4, SurfaceKind.BridgeStone, BiomeKind.Meadow, -6, -1, true);
            }
            // Площадь перед входом в пещеру (x=66..69, h=4)
            Rect(66, 16, 69, 27, 4, SurfaceKind.GrassMeadow, BiomeKind.Meadow, -6);
            Rect(66, 19, 69, 24, 4, SurfaceKind.Paving, BiomeKind.Meadow, -6);

            // ----------------------------------------------------------------
            // 5. Пещера Эха (x=70..96): зал у входа, кристальное озеро с двумя мостами, дальний кристальный зал
            // ----------------------------------------------------------------
            Rect(70, 20, 70, 23, 4, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6); // входная арка
            for (int z = 8; z <= 29; z++)
            {
                if (z >= 20 && z <= 23) continue;
                int wt = z < 16 ? 6 : z < 19 ? 6 + (z - 16) : 9;
                Cell(70, z, 4, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, wt);
            }
            Rect(71, 8, 94, 27, 3, SurfaceKind.CaveFloor, BiomeKind.Cave, -6);
            Cell(71, 21, 4, SurfaceKind.StairStone, BiomeKind.Cave, -6, 3);
            Cell(71, 22, 4, SurfaceKind.StairStone, BiomeKind.Cave, -6, 3);
            Cell(71, 20, 4, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 7);
            Cell(71, 23, 4, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 8);
            // Мох и сырые участки
            Rect(72, 9, 74, 12, 3, SurfaceKind.CaveMoss, BiomeKind.Cave, -6);
            Rect(73, 24, 76, 26, 3, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);
            Rect(79, 9, 80, 13, 3, SurfaceKind.CaveMoss, BiomeKind.Cave, -6);
            Rect(85, 9, 87, 14, 3, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);
            Rect(90, 22, 93, 26, 3, SurfaceKind.CaveMoss, BiomeKind.Cave, -6);
            Rect(89, 9, 92, 12, 3, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);
            // Внутренние каменные гряды (невысокие, чтобы не заслонять обзор) с проходами-развилками
            for (int z = 8; z <= 27; z++)
            {
                bool gateA = (z >= 10 && z <= 12) || (z >= 21 && z <= 23);
                bool gateB = (z >= 10 && z <= 12) || (z >= 18 && z <= 20);
                if (!gateA) Cell(78, z, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 5 + (z % 3 == 0 ? 1 : 0));
                if (!gateB) Cell(88, z, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 5 + (z % 3 == 1 ? 1 : 0));
            }
            // Подземное светящееся озеро (h=2) с шахтным и кристальным мостами
            Rect(82, 8, 84, 27, 2, SurfaceKind.CaveWater, BiomeKind.Cave, -6);
            for (int x = 82; x <= 84; x++)
            {
                Cell(x, 14, 3, SurfaceKind.BridgeWood, BiomeKind.Cave, -6, -1, true);
                Cell(x, 15, 3, SurfaceKind.BridgeWood, BiomeKind.Cave, -6, -1, true);
                Cell(x, 23, 3, SurfaceKind.BridgeStone, BiomeKind.Cave, -6, -1, true);
                Cell(x, 24, 3, SurfaceKind.BridgeStone, BiomeKind.Cave, -6, -1, true);
            }
            // Низкая южная кромка (камера заглядывает внутрь, но выйти нельзя)
            for (int x = 70; x <= 96; x++) Cell(x, 7, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 4);
            // Высокие задние стены (Восток и Север)
            for (int z = 7; z <= 29; z++)
            {
                Cell(95, z, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 9 + (z % 2));
                Cell(96, z, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 10);
            }
            for (int x = 71; x <= 94; x++)
            {
                if (x == 86 || x == 87) continue;
                Cell(x, 28, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 9);
                Cell(x, 29, 3, SurfaceKind.CaveWall, BiomeKind.Cave, -6, -1, true, 10);
            }
            // Источник пещерного водопада в нише северной стены над озером
            Rect(82, 28, 84, 28, 5, SurfaceKind.CaveWater, BiomeKind.Cave, -6);
            // Подъём к северному выходу (x=86..87: h=3 -> 4 -> 5 на север)
            Cell(86, 26, 4, SurfaceKind.StairStone, BiomeKind.Cave, -6, 0);
            Cell(87, 26, 4, SurfaceKind.StairStone, BiomeKind.Cave, -6, 0);
            Rect(86, 27, 87, 27, 4, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);
            Cell(86, 28, 5, SurfaceKind.StairStone, BiomeKind.Cave, -6, 0);
            Cell(87, 28, 5, SurfaceKind.StairStone, BiomeKind.Cave, -6, 0);
            Rect(86, 29, 87, 29, 5, SurfaceKind.CaveFloorDamp, BiomeKind.Cave, -6);

            // ----------------------------------------------------------------
            // 6. Выход из пещеры в горы: деревянный настил над ущельем -> предгорье
            // ----------------------------------------------------------------
            for (int z = 30; z <= 33; z++)
            {
                Cell(86, z, 5, SurfaceKind.BridgeWood, BiomeKind.Mountain, -6, -1, false);
                Cell(87, z, 5, SurfaceKind.BridgeWood, BiomeKind.Mountain, -6, -1, false);
            }
            Rect(83, 34, 87, 35, 5, SurfaceKind.MountainStone, BiomeKind.Mountain, -6);

            // ----------------------------------------------------------------
            // 7. Вершина Вечного Мороза (бывший горный массив, сдвинут на Shift клеток на восток)
            // ----------------------------------------------------------------
            void RectE(int x0, int z0, int x1, int z1, int h, SurfaceKind s) => Rect(x0 + Shift, z0, x1 + Shift, z1, h, s, BiomeKind.Mountain, -6);
            void StairE(int x, int z, int h, int dir) => Cell(x + Shift, z, h, SurfaceKind.StairStone, BiomeKind.Mountain, -6, dir);

            // Предгорье: камень -> камень со снегом -> снег (h=5)
            RectE(52, 34, 57, 34, 5, SurfaceKind.MountainStone);
            RectE(51, 35, 58, 36, 5, SurfaceKind.SnowStone);
            RectE(52, 37, 56, 37, 5, SurfaceKind.Snow);
            RectE(54, 38, 56, 39, 5, SurfaceKind.Paving);
            RectE(55, 34, 58, 35, 5, SurfaceKind.Snow);

            // Горная лестница на запад (h=5 -> 6 -> 7 -> 8)
            StairE(53, 38, 6, 3); StairE(53, 39, 6, 3);
            RectE(51, 38, 52, 39, 6, SurfaceKind.Paving);
            StairE(50, 38, 7, 3); StairE(50, 39, 7, 3);
            RectE(48, 38, 49, 39, 7, SurfaceKind.SnowStone);
            StairE(47, 38, 8, 3); StairE(47, 39, 8, 3);

            // Подпорная стена под плато и ледником
            RectE(43, 38, 46, 41, 8, SurfaceKind.Snow);
            RectE(44, 39, 46, 41, 8, SurfaceKind.Paving);
            RectE(47, 40, 56, 42, 9, SurfaceKind.Snow);

            // Финальный подъём на вершину (h=8 -> 9 на север)
            StairE(45, 42, 9, 0); StairE(46, 42, 9, 0);

            // Снежное плато вершины (h=9) и пики на заднике (h=10..12)
            RectE(41, 43, 55, 47, 9, SurfaceKind.Snow);
            RectE(45, 43, 51, 46, 9, SurfaceKind.Paving);
            RectE(40, 41, 42, 47, 9, SurfaceKind.Snow);
            RectE(41, 48, 59, 49, 11, SurfaceKind.Snow);
            RectE(46, 47, 54, 48, 10, SurfaceKind.Snow);
            RectE(55, 45, 61, 49, 12, SurfaceKind.Snow);

            // Ледниковый пруд и ледяной водопад в ущелье
            RectE(56, 40, 60, 44, 9, SurfaceKind.Snow);
            RectE(57, 41, 59, 43, 9, SurfaceKind.Ice);
            RectE(56, 40, 57, 41, 9, SurfaceKind.WaterRiver);
            RectE(57, 36, 59, 39, 5, SurfaceKind.WaterRiver);
            RectE(59, 36, 61, 44, 10, SurfaceKind.Snow);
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

            // --- Мост через реку на луг ---
            Put(k.lamp, villageProps, 32.6f, 22.9f, 3f, 90f);
            Put(k.lamp, villageProps, 36.4f, 26.1f, 3f, 270f);
            Put(k.bannerRed, structures, 36.3f, 22.9f, 3f, 270f);

            // --- Зелёный луг: руины на юге ---
            Put(k.ruinedArch, structures, 41.0f, 10.0f, 3f, 0f);
            Put(k.brokenPillar, nature, 39.4f, 7.8f, 3f, 20f);
            Put(k.brokenPillar, nature, 43.4f, 11.5f, 3f, 110f);
            Put(k.brokenPillar, nature, 38.6f, 11.6f, 3f, 250f);
            Put(k.chest, villageProps, 40.5f, 6.4f, 3f, 0f);
            Put(k.rockMeadow, nature, 45.2f, 6.2f, 3f, 40f);
            Put(k.stump, nature, 37.2f, 9.4f, 3f, 0f);

            // Пруд травницы
            Put(k.bush, nature, 47.4f, 11.4f, 3f, 0f);
            Put(k.bush, nature, 53.4f, 7.2f, 3f, 70f);
            Put(k.tallGrass, nature, 47.2f, 6.6f, 3f, 0f);
            Put(k.tallGrass, nature, 53.2f, 10.6f, 3f, 30f);
            Put(k.flowerPatch, nature, 46.8f, 9.0f, 3f, 0f);
            Put(k.birch, nature, 54.6f, 12.4f, 3f, 140f);
            Put(k.oakA, nature, 55.8f, 5.4f, 3f, 200f);

            // Вдоль дороги
            Put(k.oakB, nature, 38.2f, 28.4f, 3f, 30f);
            Put(k.birch, nature, 43.4f, 27.6f, 3f, 150f);
            Put(k.flowerPatch, nature, 39.4f, 21.4f, 3f, 45f);
            Put(k.flowerPatch, nature, 48.6f, 19.2f, 3f, 120f);
            Put(k.tallGrass, nature, 37.4f, 18.8f, 3f, 0f);
            Put(k.tallGrass, nature, 52.8f, 18.4f, 3f, 60f);
            Put(k.rockMeadow, nature, 47.8f, 15.6f, 3f, 10f);
            Put(k.oakA, nature, 53.2f, 15.2f, 3f, 80f);
            Put(k.bush, nature, 57.2f, 18.2f, 3f, 0f);
            Put(k.cart, villageProps, 47.6f, 23.6f, 3f, -20f);
            Put(k.hayBale, villageProps, 49.0f, 24.4f, 3f, 15f);

            // Пшеничные поля и пугало-флюгер
            for (int x = 44; x <= 50; x += 1)
                for (int z = 31; z <= 37; z += 1)
                    if ((x + z) % 4 != 0) Put(k.wheatPatch, villageProps, x, z, 3f, 0f);
            for (int x = 44; x <= 50; x++) Put(k.fence, villageProps, x, 30.3f, 3f, 0f);
            Put(k.weathervane, villageProps, 47.0f, 34.0f, 3f, 0f, 1.3f);
            Put(k.hayBale, villageProps, 51.4f, 35.6f, 3f, 40f);
            Put(k.hayBale, villageProps, 51.2f, 33.2f, 3f, 10f);

            // Холм с ветряной мельницей Гордея
            Put(k.windmill, structures, 55.0f, 29.0f, 4f, 270f);
            Put(k.crate, villageProps, 53.0f, 27.4f, 4f, 15f);
            Put(k.barrel, villageProps, 53.4f, 30.6f, 4f, 0f);
            Put(k.fence, villageProps, 52.0f, 25.4f, 4f, 0f);
            Put(k.fence, villageProps, 53.0f, 25.4f, 4f, 0f);
            Put(k.flowerPatch, nature, 56.6f, 31.6f, 4f, 0f);

            // Северная роща охотника
            for (int x = 37; x <= 46; x += 2)
                for (int z = 37; z <= 46; z += 2)
                {
                    if (grid[x, z].h < 0 || ((x * 7 + z * 3) % 5 == 0)) continue;
                    var tree = ((x + z) % 3 == 0) ? k.pineA : ((x * 3 + z) % 2 == 0) ? k.oakA : k.birch;
                    Put(tree, nature, x + (Hash(x, z, 41) - 0.5f) * 0.6f, z + (Hash(x, z, 42) - 0.5f) * 0.6f,
                        Y(x, z), Hash(x, z, 43) * 360f, 0.85f + Hash(x, z, 44) * 0.35f);
                }
            Put(k.stump, nature, 47.4f, 40.2f, 3f, 0f);
            Put(k.rockMeadow, nature, 48.6f, 43.4f, 3f, 70f);
            for (int x = 50; x <= 58; x += 3)
                for (int z = 38; z <= 45; z += 3)
                    Put((x + z) % 2 == 0 ? k.tallGrass : k.flowerPatch, nature, x + Hash(x, z, 51), z + Hash(x, z, 52), 3f, Hash(x, z, 53) * 360f);
            Put(k.oakB, nature, 55.4f, 41.6f, 3f, 120f);
            Put(k.birch, nature, 58.2f, 36.4f, 3f, 20f);

            // Жаровни и знамёна на рунном мосту
            Put(k.brazier, structures, 61.2f, 20.1f, 4f, 0f);
            Put(k.brazier, structures, 61.2f, 22.9f, 4f, 0f);
            Put(k.brazier, structures, 65.8f, 20.1f, 4f, 0f);
            Put(k.brazier, structures, 65.8f, 22.9f, 4f, 0f);
            Put(k.bannerRed, structures, 61.6f, 20.1f, 4f, 90f);
            Put(k.bannerBlue, structures, 61.6f, 22.9f, 4f, 90f);
            Put(k.bannerRed, structures, 65.4f, 20.1f, 4f, 270f);
            Put(k.bannerBlue, structures, 65.4f, 22.9f, 4f, 270f);
            Put(k.rockMeadow, nature, 59.4f, 15.2f, 4f, 30f);
            Put(k.tallGrass, nature, 60.4f, 27.4f, 4f, 0f);

            // Преддверие пещеры
            Put(k.brazier, caveProps, 68.8f, 19.6f, 4f, 0f);
            Put(k.brazier, caveProps, 68.8f, 23.4f, 4f, 0f);
            Put(k.brokenPillar, nature, 66.6f, 17.5f, 4f, 15f);
            Put(k.oakB, nature, 67.2f, 26.2f, 4f, 40f);
            Put(k.cavePortalArch, caveProps, 70.0f, 21.5f, 4f, 90f);

            // --- Пещера Эха ---
            Put(k.caveOverhang, caveProps, 72.5f, 21.5f, 3f, 90f);
            Put(k.caveOverhang, caveProps, 86.5f, 27.5f, 4f, 0f);
            Put(k.caveOverhang, caveProps, 83.0f, 19.0f, 3f, 0f);

            // Зал у входа
            Put(k.crystalPurple, caveProps, 72.6f, 9.4f, 3f, 20f, 1.15f);
            Put(k.crystalCyan, caveProps, 73.6f, 26.4f, 3f, 75f, 1.2f);
            Put(k.shroomPink, caveProps, 72.4f, 13.6f, 3f, 10f);
            Put(k.shroomTeal, caveProps, 74.0f, 11.4f, 3f, 65f);
            Put(k.stalagmite, caveProps, 76.6f, 15.6f, 3f, 15f);
            Put(k.stalagmite, caveProps, 75.8f, 8.8f, 3f, 70f);
            Put(k.caveLamp, caveProps, 71.8f, 23.8f, 3f, 0f);
            Put(k.caveLamp, caveProps, 76.4f, 19.4f, 3f, 0f);

            // Зал кристального озера: шахтный мост и кристальный мост стража Радима
            Put(k.crystalPurple, caveProps, 79.4f, 25.6f, 3f, 140f, 1.25f);
            Put(k.crystalCyan, caveProps, 80.6f, 8.8f, 3f, 45f, 1.1f);
            Put(k.crystalCyan, caveProps, 85.6f, 21.6f, 3f, 200f, 1.3f);
            Put(k.crystalPurple, caveProps, 81.4f, 22.2f, 3f, 300f, 0.9f);
            Put(k.crystalCyan, caveProps, 81.4f, 25.0f, 3f, 120f, 1.0f);
            Put(k.crystalPurple, caveProps, 85.4f, 25.2f, 3f, 20f, 1.0f);
            Put(k.shroomTeal, caveProps, 86.6f, 10.4f, 3f, 120f);
            Put(k.shroomPink, caveProps, 79.6f, 17.8f, 3f, 35f);
            Put(k.mineSupport, caveProps, 81.0f, 14.5f, 3f, 90f);
            Put(k.mineSupport, caveProps, 85.2f, 14.5f, 3f, 90f);
            for (int x = 80; x <= 86; x++) Put(k.mineRails, caveProps, x, 14.5f, 3f, 90f);
            Put(k.crate, caveProps, 80.0f, 12.4f, 3f, 25f);
            Put(k.barrel, caveProps, 79.6f, 13.2f, 3f, 0f);
            Put(k.caveLamp, caveProps, 85.8f, 16.6f, 3f, 0f);
            Put(k.caveLamp, caveProps, 87.4f, 25.2f, 3f, 0f);
            Put(k.cavePortalArch, caveProps, 86.5f, 29.2f, 5f, 0f);

            // Дальний кристальный сад ведуньи
            Put(k.crystalPurple, caveProps, 90.4f, 25.4f, 3f, 15f, 1.4f);
            Put(k.crystalCyan, caveProps, 93.6f, 23.2f, 3f, 80f, 1.35f);
            Put(k.crystalPurple, caveProps, 93.4f, 14.6f, 3f, 160f, 1.2f);
            Put(k.crystalCyan, caveProps, 89.6f, 15.8f, 3f, 230f, 1.1f);
            Put(k.crystalCyan, caveProps, 92.0f, 8.8f, 3f, 300f, 1.25f);
            Put(k.shroomPink, caveProps, 90.6f, 21.2f, 3f, 0f);
            Put(k.shroomTeal, caveProps, 93.2f, 19.0f, 3f, 90f);
            Put(k.stalagmite, caveProps, 94.0f, 11.0f, 3f, 40f);
            Put(k.caveLamp, caveProps, 89.4f, 11.6f, 3f, 0f);

            // --- Горная местность (сдвинута на Shift клеток) ---
            void PutE(GameObject prefab, float gx, float gz, float y, float yaw = 0f) => Put(prefab, mountainProps, gx + Shift, gz, y, yaw);
            Put(k.torchPost, mountainProps, 85.0f, 34.4f, 5f, 0f);
            PutE(k.torchPost, 52.2f, 34.4f, 5f);
            PutE(k.torchPost, 55.6f, 37.6f, 5f);
            PutE(k.rockSnow, 57.2f, 34.6f, 5f, 35f);
            PutE(k.rockSnow, 51.6f, 36.2f, 5f, 110f);

            PutE(k.torchPost, 51.5f, 37.6f, 6f);
            PutE(k.torchPost, 48.5f, 37.6f, 7f);
            PutE(k.rampart, 44.0f, 38.0f, 8f);
            PutE(k.rampart, 45.0f, 38.0f, 8f);
            PutE(k.rampart, 46.0f, 38.0f, 8f);
            PutE(k.torchPost, 44.3f, 41.2f, 8f);

            PutE(k.watchtower, 42.5f, 45.5f, 9f);
            PutE(k.summitShrine, 50.5f, 45.2f, 9f);
            PutE(k.chest, 52.5f, 45.6f, 9f, 215f);
            PutE(k.brazier, 48.5f, 44.2f, 9f);
            PutE(k.brazier, 52.5f, 44.2f, 9f);
            PutE(k.weathervane, 44.0f, 46.6f, 9f);

            for (int x = 47; x <= 54; x++)
                PutE(k.rampart, x, 42.2f, 9f);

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
                int px = pc[0] + Shift, pz = pc[1];
                if (grid[px, pz].h < 0) continue;
                Put((px + pz) % 2 == 0 ? k.snowPineA : k.snowPineB, mountainProps, px, pz, Y(px, pz), Hash(px, pz, 77) * 360f);
            }

            // --- Густая трава на зелёных клетках деревни и луга (детерминированно, мимо построек и деревьев) ---
            var blockers = new List<Bounds>();
            foreach (var grp in new[] { structures, villageProps, nature })
                foreach (var r in grp.GetComponentsInChildren<Renderer>())
                {
                    var bb = r.bounds;
                    bb.Expand(new Vector3(0.8f, 0f, 0.8f));
                    blockers.Add(bb);
                }
            static bool IsGreen(SurfaceKind s) => s == SurfaceKind.Grass || s == SurfaceKind.GrassLush || s == SurfaceKind.GrassMeadow;
            bool Blocked(Vector3 wp)
            {
                foreach (var bb in blockers)
                    if (wp.x > bb.min.x && wp.x < bb.max.x && wp.z > bb.min.z && wp.z < bb.max.z) return true;
                return false;
            }
            for (int z = 0; z < Depth; z++)
                for (int x = 0; x < Width; x++)
                {
                    var c = grid[x, z];
                    bool meadow = c.surface == SurfaceKind.GrassMeadow;
                    if (c.h < 0 || !IsGreen(c.surface)) continue;
                    // Куст шире клетки: ставим только если вокруг тоже трава той же высоты — иначе листья лезут на воду, тропы и мосты.
                    bool inner = true;
                    for (int dz = -1; dz <= 1 && inner; dz++)
                        for (int dx = -1; dx <= 1 && inner; dx++)
                        {
                            int nx = x + dx, nz = z + dz;
                            inner = nx >= 0 && nz >= 0 && nx < Width && nz < Depth && grid[nx, nz].h == c.h && IsGreen(grid[nx, nz].surface);
                        }
                    if (!inner) continue;
                    for (int i = 0; i < 2; i++)
                    {
                        int hx = x * 4 + i;
                        if (Hash(hx, z, 91) > (meadow ? 0.75f : 0.55f)) continue;
                        var prefab = Hash(hx, z, 94) < (meadow ? 0.3f : 0.15f) ? k.flowerPatch : k.tallGrass;
                        var go = Put(prefab, nature, x + (Hash(hx, z, 92) - 0.5f) * 0.8f, z + (Hash(hx, z, 93) - 0.5f) * 0.8f,
                            Y(x, z), Hash(hx, z, 95) * 360f, 1.4f + Hash(hx, z, 96) * 0.8f); // крупнее: с изометрической камеры мелкие кустики не видны
                        if (go == null) continue;
                        if (Blocked(go.transform.position)) Object.DestroyImmediate(go);
                        else go.isStatic = true;
                    }
                }

            // --- Маркеры для игровой привязки ---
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
            data.trainerSpots.Add(Mk("Trainer_4_MeadowRuins", 41.5f, 13.5f, 3f, 0f));
            data.trainerSpots.Add(Mk("Trainer_5_Windmill", 59.0f, 21.5f, 4f, 270f));
            data.trainerSpots.Add(Mk("Trainer_6_CaveBridge", 85.5f, 24.5f, 3f, 270f));
            data.trainerSpots.Add(Mk("Trainer_7_MountainPass", 53.5f + Shift, 35.8f, 5f, 180f));
            data.trainerSpots.Add(Mk("Trainer_8_MountainSummit", 48.5f + Shift, 45.2f, 9f, 180f));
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
            SpawnFx("VillagePollen", new Vector3(64f, 4.5f, 48f), new Vector3(118f, 4f, 90f), matAdd, 260, 34f,
                8f, 0.08f, 0.16f, new Color(2.2f, 1.9f, 0.9f, 0.8f), 0f, 0.08f, 0.35f);
            // Светящиеся споры и туман в пещере
            SpawnFx("CaveSpores", new Vector3(167f, 4.8f, 36f), new Vector3(48f, 3.5f, 38f), matAdd, 260, 38f,
                7f, 0.09f, 0.19f, new Color(0.8f, 2.5f, 2.8f, 0.85f), 0f, 0.18f, 0.3f);
            SpawnFx("CaveMist", new Vector3(167f, 3.4f, 36f), new Vector3(44f, 1.2f, 36f), matMist, 70, 6f,
                14f, 4f, 7f, new Color(0.25f, 0.7f, 0.78f, 0.16f), 0f, 0.04f, 0.1f);
            // Туман в каньоне под водопадами
            SpawnFx("ChasmMist", new Vector3(127f, -2.5f, 46f), new Vector3(8f, 2f, 80f), matMist, 60, 5f,
                14f, 5f, 9f, new Color(0.75f, 0.88f, 0.96f, 0.22f), 0f, 0.12f, 0.12f);
            // Снегопад в горах
            SpawnFx("MountainSnow", new Vector3(102f + ShiftM, 15f, 84f), new Vector3(38f, 5f, 32f), matAlpha, 260, 42f,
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
                displayName = "Зелёный луг",
                center = new Vector3(96f, 4f, 48f),
                halfExtents = new Vector3(30f, 10f, 48f),
                previewSpawn = new Vector3(80f, 4f, 50f),
                blendMargin = 6f,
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
                displayName = "Пещера Эха",
                center = new Vector3(167f, 3f, 37f),
                halfExtents = new Vector3(27f, 8f, 23f),
                previewSpawn = new Vector3(146f, 3f, 43f),
                blendMargin = 6f,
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
                displayName = "Вершина Вечного Мороза",
                center = new Vector3(153f, 9f, 81f),
                halfExtents = new Vector3(23f, 12f, 19f),
                previewSpawn = new Vector3(105f + ShiftM, 5f, 71f),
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
                ("Мост через реку", 34, 24), ("Руины луга", 41, 10), ("Холм мельницы", 54, 29), ("Роща", 44, 40),
                ("Рунный мост", 63, 21), ("Вход пещеры", 70, 21), ("Шахтный мост пещеры", 83, 14),
                ("Кристальный мост", 83, 23), ("Кристальный сад", 91, 20), ("Выход пещеры", 86, 29),
                ("Мост в горы", 86, 32), ("Горная лестница", 50 + Shift, 38), ("Вершина гор", 49 + Shift, 45)
            };
            var missing = new List<string>();
            foreach (var l in landmarks)
                if (!visited[l.x, l.z]) missing.Add($"{l.name} ({l.x},{l.z})");

            if (missing.Count > 0)
                Debug.LogError($"[DioramaMap] Недоступны точки: {string.Join(", ", missing)}");
            else
                Debug.Log($"[DioramaMap] Проверка связности: пройдено {count} клеток, все {landmarks.Length} точек доступны!");
        }

        // =====================================================================
        // Ворота стражей нельзя обойти: закрываем одни ворота и ищем путь за них
        // (по лестницам, ровной земле и спрыгивая на 1 м — так ходит ГГ).
        // =====================================================================
        private static readonly (string name, int x0, int z0, int x1, int z1, int bx, int bz)[] GateCells =
        {
            ("мост Старосты Бориса", 33, 24, 35, 25, 41, 10),
            ("рунный мост Мельника Гордея", 62, 21, 65, 22, 75, 15),
            ("настил Стража Радима", 86, 30, 87, 33, 80, 35),
        };

        private static void ValidateGates(DioramaCell[,] g, int startX, int startZ)
        {
            int[] dx = { 0, 1, 0, -1 };
            int[] dz = { 1, 0, -1, 0 };
            bool CanMove(DioramaCell a, DioramaCell b)
            {
                if (!DioramaTerrainBaker.IsWalkable(b)) return false;
                if (a.h == b.h || a.h - b.h == 1) return true; // спрыгнуть на 1 м можно (барьеры — от 2 м)
                if (DioramaTerrainBaker.IsStair(b.surface) && b.h == a.h + 1) return true;
                return false;
            }
            bool ok = true;
            foreach (var gate in GateCells)
            {
                var seen = new bool[Width, Depth];
                for (int z = gate.z0; z <= gate.z1; z++)
                    for (int x = gate.x0; x <= gate.x1; x++) seen[x, z] = true; // закрытые ворота
                var q = new Queue<Vector2Int>();
                q.Enqueue(new Vector2Int(startX, startZ));
                seen[startX, startZ] = true;
                while (q.Count > 0)
                {
                    var c = q.Dequeue();
                    for (int i = 0; i < 4; i++)
                    {
                        int nx = c.x + dx[i], nz = c.y + dz[i];
                        if (nx < 0 || nz < 0 || nx >= Width || nz >= Depth || seen[nx, nz]) continue;
                        if (!CanMove(g[c.x, c.y], g[nx, nz])) continue;
                        seen[nx, nz] = true;
                        q.Enqueue(new Vector2Int(nx, nz));
                    }
                }
                if (seen[gate.bx, gate.bz])
                {
                    ok = false;
                    Debug.LogError($"[DioramaMap] Ворота «{gate.name}» можно обойти: клетка ({gate.bx},{gate.bz}) достижима при закрытых воротах.");
                }
            }
            if (ok) Debug.Log("[DioramaMap] Проверка ворот: обойти стражей нельзя.");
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
