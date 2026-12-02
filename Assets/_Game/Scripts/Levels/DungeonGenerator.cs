using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonJam
{
    public enum RoomType { Start, Normal, Chest, Shop, Exit }

    // Процедурная генерация: комнаты на сетке слотов (случайное блуждание = дерево + петли),
    // L-образные коридоры, стены вокруг пола, факелы, колонны. NavMesh запекается в рантайме.
    public class DungeonGenerator : MonoBehaviour
    {
        public class Room
        {
            public Vector2Int slot;
            public RectInt rect;
            public RoomType type = RoomType.Normal;
            public int depth;
            /// <summary>Насколько комната далеко по пути к выходу: 0 — старт, 1 — выход. Используется для нарастания сложности.</summary>
            public float progress;
            public readonly List<Room> links = new List<Room>();
            public Vector2Int CenterCell => new Vector2Int(rect.x + rect.width / 2, rect.y + rect.height / 2);
            public Vector3 Center;
            /// <summary>Самый дальний от старта угол комнаты (для портала выхода).</summary>
            public Vector3 FarCorner;
        }

        public DungeonTheme theme;
        [Tooltip("Размер слота под одну комнату, в клетках")] public int slotSize = 14;
        public int corridorWidth = 3;
        [Range(0f, 1f)] public float extraLoopChance = 0.25f;
        [Tooltip("Объединять геометрию для производительности (для своих моделей включите Read/Write в импорте)")]
        public bool staticBatching = true;

        public Transform Root { get; private set; }
        public readonly List<Room> Rooms = new List<Room>();
        public Room StartRoom { get; private set; }
        public Room ExitRoom { get; private set; }

        private readonly List<(Room a, Room b)> edges = new List<(Room, Room)>();
        private Room plannedExit;
        private bool[,] floor;
        private int width, height;
        private NavMeshSurface surface;

        private float Tile => theme != null ? theme.tileSize : 2f;

        public void Generate(LevelDefinition level, int seed)
        {
            Clear();
            var rng = new System.Random(seed);
            Root = new GameObject("Dungeon_" + level.displayName).transform;
            Root.SetParent(transform, false);

            PlaceRooms(level, rng);
            CarveFloor(rng);
            AssignRoomTypes(level, rng);
            BuildGeometry(level, rng);
            if (staticBatching) CombineStatic();
            BuildNavMesh();
        }

        // Статический батчинг всего, кроме «Upper»-частей стен и колонн: их материалы и прозрачность меняет срез стен.
        private void CombineStatic()
        {
            var list = new List<GameObject>();
            foreach (var mf in Root.GetComponentsInChildren<MeshFilter>())
            {
                bool upper = false;
                for (var t = mf.transform; t != null && t != Root; t = t.parent)
                    if (t.name == "Upper") { upper = true; break; }
                if (!upper) list.Add(mf.gameObject);
            }
            StaticBatchingUtility.Combine(list.ToArray(), Root.gameObject);
        }

        public void Clear()
        {
            WallCutaway.Clear();
            if (surface != null) surface.RemoveData();
            surface = null;
            if (Root != null)
            {
                Root.gameObject.SetActive(false);
                Destroy(Root.gameObject);
            }
            Root = null;
            Rooms.Clear();
            edges.Clear();
            StartRoom = ExitRoom = plannedExit = null;
        }

        public Vector3 CellToWorld(int x, int y) => new Vector3(x * Tile, 0f, y * Tile);

        public Vector3 RandomPointInRoom(Room room, System.Random rng, int margin = 1)
        {
            int x0 = room.rect.xMin + margin, x1 = Mathf.Max(x0 + 1, room.rect.xMax - margin);
            int y0 = room.rect.yMin + margin, y1 = Mathf.Max(y0 + 1, room.rect.yMax - margin);
            return CellToWorld(rng.Next(x0, x1), rng.Next(y0, y1));
        }

        // ---------- 1. Комнаты ----------
        private static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        private void PlaceRooms(LevelDefinition level, System.Random rng)
        {
            var bySlot = new Dictionary<Vector2Int, Room>();
            var first = new Room { slot = Vector2Int.zero };
            Rooms.Add(first);
            bySlot[first.slot] = first;

            bool grid = level.layoutGrid.x > 0 && level.layoutGrid.y > 0;
            int cols = grid ? Mathf.Max(2, level.layoutGrid.x) : int.MaxValue;
            int rows = grid ? Mathf.Max(1, level.layoutGrid.y) : int.MaxValue;
            bool InGrid(Vector2Int s) => !grid || (s.x >= 0 && s.y >= 0 && s.x < cols && s.y < rows);

            if (grid)
            {
                // Главный путь: от угла (0,0) до самого дальнего угла сетки, без возвратов.
                var exitSlot = new Vector2Int(cols - 1, rows - 1);
                var cur = first;
                while (cur.slot != exitSlot)
                {
                    int leftX = exitSlot.x - cur.slot.x, leftY = exitSlot.y - cur.slot.y;
                    bool goRight = leftY == 0 || (leftX > 0 && rng.NextDouble() < (double)leftX / (leftX + leftY));
                    var r = new Room { slot = cur.slot + (goRight ? Vector2Int.right : Vector2Int.up) };
                    Rooms.Add(r);
                    bySlot[r.slot] = r;
                    Link(cur, r);
                    cur = r;
                }
                plannedExit = cur;
            }

            // Ответвления (в режиме сетки — не от комнаты выхода, чтобы она оставалась тупиком в дальнем углу).
            int target = Mathf.Max(Rooms.Count, Mathf.Max(2, level.roomCount));
            if (grid) target = Mathf.Min(target, cols * rows);
            int guard = 0;
            while (Rooms.Count < target && guard++ < 20000)
            {
                var from = Rooms[rng.Next(Rooms.Count)];
                if (from == plannedExit) continue;
                var slot = from.slot + Dirs[rng.Next(4)];
                if (!InGrid(slot) || bySlot.ContainsKey(slot)) continue;
                var r = new Room { slot = slot };
                Rooms.Add(r);
                bySlot[slot] = r;
                Link(from, r);
            }

            // Дополнительные проходы — петли, чтобы уровень не был чистым деревом.
            foreach (var r in Rooms)
            {
                if (r == plannedExit) continue;
                foreach (var d in new[] { Vector2Int.right, Vector2Int.up })
                {
                    if (bySlot.TryGetValue(r.slot + d, out var n) && n != plannedExit && !r.links.Contains(n) && rng.NextDouble() < extraLoopChance)
                        Link(r, n);
                }
            }

            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var r in Rooms)
            {
                minX = Mathf.Min(minX, r.slot.x); maxX = Mathf.Max(maxX, r.slot.x);
                minY = Mathf.Min(minY, r.slot.y); maxY = Mathf.Max(maxY, r.slot.y);
            }
            width = (maxX - minX + 1) * slotSize + 2;
            height = (maxY - minY + 1) * slotSize + 2;

            foreach (var r in Rooms)
            {
                bool big = r == plannedExit; // комната выхода (часто с боссом) — максимального размера
                int w = Mathf.Clamp(big ? level.roomSizeMax.x : rng.Next(level.roomSizeMin.x, level.roomSizeMax.x + 1), 4, slotSize - 2);
                int h = Mathf.Clamp(big ? level.roomSizeMax.y : rng.Next(level.roomSizeMin.y, level.roomSizeMax.y + 1), 4, slotSize - 2);
                int ox = 1 + (r.slot.x - minX) * slotSize;
                int oy = 1 + (r.slot.y - minY) * slotSize;
                int px = rng.Next(1, slotSize - w), py = rng.Next(1, slotSize - h);
                if (plannedExit != null && r == first) { px = 1; py = 1; }                                  // старт прижат к ближнему углу
                if (r == plannedExit) { px = slotSize - w - 1; py = slotSize - h - 1; }                    // выход — к дальнему
                r.rect = new RectInt(ox + px, oy + py, w, h);
            }
        }

        private void Link(Room a, Room b)
        {
            a.links.Add(b);
            b.links.Add(a);
            edges.Add((a, b));
        }

        // ---------- 2. Пол ----------
        private void CarveFloor(System.Random rng)
        {
            floor = new bool[width, height];
            foreach (var r in Rooms)
                for (int x = r.rect.xMin; x < r.rect.xMax; x++)
                    for (int y = r.rect.yMin; y < r.rect.yMax; y++)
                        SetFloor(x, y);

            foreach (var (a, b) in edges)
            {
                Vector2Int ca = a.CenterCell, cb = b.CenterCell;
                Vector2Int corner = rng.Next(2) == 0 ? new Vector2Int(cb.x, ca.y) : new Vector2Int(ca.x, cb.y);
                CarveLine(ca, corner);
                CarveLine(corner, cb);
            }
        }

        private void CarveLine(Vector2Int a, Vector2Int b)
        {
            int half = corridorWidth / 2;
            for (int x = Mathf.Min(a.x, b.x) - half; x <= Mathf.Max(a.x, b.x) + half; x++)
                for (int y = Mathf.Min(a.y, b.y) - half; y <= Mathf.Max(a.y, b.y) + half; y++)
                    SetFloor(x, y);
        }

        private void SetFloor(int x, int y)
        {
            if (x >= 1 && y >= 1 && x < width - 1 && y < height - 1) floor[x, y] = true;
        }

        private bool IsFloor(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && floor[x, y];

        // ---------- 3. Типы комнат ----------
        private void AssignRoomTypes(LevelDefinition level, System.Random rng)
        {
            StartRoom = Rooms[0];
            StartRoom.type = RoomType.Start;

            // BFS: глубина каждой комнаты. Выход — запланированный дальний угол сетки или самая дальняя комната.
            foreach (var r in Rooms) r.depth = -1;
            var queue = new Queue<Room>();
            StartRoom.depth = 0;
            queue.Enqueue(StartRoom);
            ExitRoom = StartRoom;
            while (queue.Count > 0)
            {
                var r = queue.Dequeue();
                if (r.depth > ExitRoom.depth) ExitRoom = r;
                foreach (var n in r.links)
                {
                    if (n.depth >= 0) continue;
                    n.depth = r.depth + 1;
                    queue.Enqueue(n);
                }
            }
            if (plannedExit != null) ExitRoom = plannedExit;
            ExitRoom.type = RoomType.Exit;
            float exitDepth = Mathf.Max(1, ExitRoom.depth);
            foreach (var r in Rooms) r.progress = r == ExitRoom ? 1f : Mathf.Clamp01(r.depth / exitDepth);

            var candidates = new List<Room>();
            foreach (var r in Rooms) if (r.type == RoomType.Normal) candidates.Add(r);
            Shuffle(candidates, rng);
            if (candidates.Count > 0 && rng.NextDouble() < level.shopChance)
            {
                // Магазин — во второй половине пути, чтобы было на что потратить золото.
                int idx = candidates.FindIndex(c => c.progress >= 0.4f && c.progress <= 0.85f);
                if (idx < 0) idx = 0;
                candidates[idx].type = RoomType.Shop;
                candidates.RemoveAt(idx);
            }
            // На больших этажах сундуков больше: одна попытка на каждые ~8 комнат.
            int chestRolls = 1 + Rooms.Count / 8;
            for (int i = 0; i < chestRolls && candidates.Count > 0; i++)
            {
                if (rng.NextDouble() >= level.chestChance) continue;
                candidates[0].type = RoomType.Chest;
                candidates.RemoveAt(0);
            }

            foreach (var r in Rooms)
            {
                r.Center = CellToWorld(r.CenterCell.x, r.CenterCell.y);
                int m = Mathf.Min(3, Mathf.Max(1, Mathf.Min(r.rect.width, r.rect.height) / 2 - 1));
                r.FarCorner = CellToWorld(r.rect.xMax - 1 - m, r.rect.yMax - 1 - m);
            }
        }

        // ---------- 4. Геометрия ----------
        private static GameObject[] Pick(GameObject[] primary, params GameObject[] fallback)
        {
            if (primary != null && primary.Length > 0) return primary;
            var list = new List<GameObject>();
            if (fallback != null) foreach (var f in fallback) if (f != null) list.Add(f);
            return list.ToArray();
        }

        /// <summary>Вариант из набора: первый — примерно в половине случаев, остальные поровну.</summary>
        private static GameObject Variant(GameObject[] set, System.Random rng)
        {
            if (set == null || set.Length == 0) return null;
            var go = set[rng.NextDouble() < 0.5 ? 0 : rng.Next(set.Length)];
            return go != null ? go : set[0];
        }

        // Направление взгляда камеры в клетках сетки (для среза стен и выбора видимых граней).
        private static Vector2Int CameraForwardCells()
        {
            float yaw = IsoCameraRig.Instance != null ? IsoCameraRig.Instance.yaw : 45f;
            Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return new Vector2Int(Mathf.Abs(f.x) < 0.2f ? 0 : (int)Mathf.Sign(f.x), Mathf.Abs(f.z) < 0.2f ? 0 : (int)Mathf.Sign(f.z));
        }

        private void BuildGeometry(LevelDefinition level, System.Random rng)
        {
            var floorParent = Child("Floor");
            var wallParent = Child("Walls");
            var propParent = Child("Props");
            var placedOnWalls = new List<Vector3>();
            var st = level.style;

            var floors = Pick(st != null ? st.floorTiles : null, theme.floorTiles);
            var walls = Pick(st != null ? st.wallTiles : null, theme.wallTile);
            var pillars = Pick(st != null ? st.pillars : null, theme.pillar);
            var torches = Pick(st != null ? st.torches : null, theme.torch);
            var wallDecor = st != null ? st.wallDecor : null;
            Vector2Int camFwd = CameraForwardCells();

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    Vector3 pos = CellToWorld(x, y);
                    if (floor[x, y])
                    {
                        var tile = Variant(floors, rng);
                        if (tile != null) Instantiate(tile, pos, Quaternion.Euler(0f, rng.Next(4) * 90f, 0f), floorParent);
                        continue;
                    }
                    if (!HasFloorNeighbour(x, y)) continue;
                    var wallPrefab = Variant(walls, rng);
                    if (wallPrefab != null)
                    {
                        var wall = Instantiate(wallPrefab, pos, Quaternion.Euler(0f, rng.Next(4) * 90f, 0f), wallParent);
                        // Стена закрывает пол за собой (дальше от камеры) — кандидат на срез.
                        if (IsFloor(x + camFwd.x, y) || IsFloor(x, y + camFwd.y) || IsFloor(x + camFwd.x, y + camFwd.y))
                            RegisterOccluder(wall, pos);
                    }
                    TryPlaceOnWall(level, rng, x, y, propParent, placedOnWalls, camFwd, torches, wallDecor, st != null ? st.wallDecorChance : 0f);
                }
            }

            // Колонны в больших обычных комнатах.
            if (pillars.Length > 0)
            {
                foreach (var r in Rooms)
                {
                    if (r.type != RoomType.Normal || r.rect.width < 8 || r.rect.height < 8 || rng.NextDouble() > level.pillarChance) continue;
                    int ix = r.rect.xMin + 2, ax = r.rect.xMax - 3, iy = r.rect.yMin + 2, ay = r.rect.yMax - 3;
                    var prefab = Variant(pillars, rng);
                    foreach (var c in new[] { new Vector2Int(ix, iy), new Vector2Int(ax, iy), new Vector2Int(ix, ay), new Vector2Int(ax, ay) })
                    {
                        Vector3 pos = CellToWorld(c.x, c.y);
                        var pillar = Instantiate(prefab, pos, Quaternion.identity, propParent);
                        RegisterOccluder(pillar, pos);
                    }
                }
            }

            if (st != null)
            {
                PlaceRoomProps(st, rng, propParent);
                PlaceExitDecor(st, propParent);
            }
        }

        private static void RegisterOccluder(GameObject go, Vector3 pos)
        {
            var upper = go.transform.Find("Upper");
            if (upper == null) return;
            WallCutaway.Register(pos, upper.GetComponentsInChildren<Renderer>());
        }

        // Факелы и настенный декор — только на гранях, которые видны камере (обращены к ней).
        private void TryPlaceOnWall(LevelDefinition level, System.Random rng, int x, int y, Transform parent, List<Vector3> placed,
            Vector2Int camFwd, GameObject[] torches, GameObject[] wallDecor, float decorChance)
        {
            bool torch = torches != null && torches.Length > 0 && rng.NextDouble() < level.torchChance;
            bool decor = !torch && wallDecor != null && wallDecor.Length > 0 && rng.NextDouble() < decorChance;
            if (!torch && !decor) return;

            foreach (var d in Dirs)
            {
                if (!IsFloor(x + d.x, y + d.y)) continue;
                if (d.x * camFwd.x + d.y * camFwd.y > 0) continue; // грань смотрит от камеры — её не видно
                Vector3 dir = new Vector3(d.x, 0f, d.y);
                Vector3 pos = CellToWorld(x, y) + dir * (Tile * 0.5f);
                float minDist = torch ? 6f : 4f;
                foreach (var p in placed) if ((p - pos).sqrMagnitude < minDist * minDist) return;
                placed.Add(pos);
                var prefab = Variant(torch ? torches : wallDecor, rng);
                if (prefab == null) return;
                var go = Instantiate(prefab, pos, Quaternion.LookRotation(dir), parent);
                if (torch)
                {
                    foreach (var l in go.GetComponentsInChildren<Light>())
                    {
                        l.color = level.torchColor;
                        l.intensity = level.torchIntensity;
                    }
                }
                return;
            }
        }

        // Декор комнат: мелочь без коллайдеров — где угодно, препятствия — у стен и не у проходов.
        private void PlaceRoomProps(LevelStyle st, System.Random rng, Transform parent)
        {
            var used = new HashSet<Vector2Int>();
            foreach (var r in Rooms)
            {
                // Центр комнаты занят спавном (сундук, торговец, портал) — его не трогаем.
                var c = r.CenterCell;
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) used.Add(new Vector2Int(c.x + dx, c.y + dy));
            }

            foreach (var r in Rooms)
            {
                int area = r.rect.width * r.rect.height;
                if (st.floorDecor != null && st.floorDecor.Length > 0)
                {
                    int n = Mathf.RoundToInt(area / 16f * st.decorDensity * (0.6f + (float)rng.NextDouble() * 0.8f));
                    for (int i = 0; i < n; i++)
                    {
                        var cell = new Vector2Int(rng.Next(r.rect.xMin, r.rect.xMax), rng.Next(r.rect.yMin, r.rect.yMax));
                        if (used.Contains(cell)) continue;
                        used.Add(cell);
                        Vector3 jitter = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * Tile * 0.5f;
                        Instantiate(Variant(st.floorDecor, rng), CellToWorld(cell.x, cell.y) + jitter,
                            Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), parent);
                    }
                }

                if (st.floorObstacles == null || st.floorObstacles.Length == 0) continue;
                if (r.type == RoomType.Exit || r.type == RoomType.Shop || r.type == RoomType.Start) continue;
                int m = Mathf.RoundToInt(area / 36f * st.obstacleDensity * (0.5f + (float)rng.NextDouble()));
                for (int i = 0; i < m; i++)
                {
                    // Клетка у края комнаты.
                    int side = rng.Next(4);
                    int x = side == 0 ? r.rect.xMin : side == 1 ? r.rect.xMax - 1 : rng.Next(r.rect.xMin + 1, r.rect.xMax - 1);
                    int y = side == 2 ? r.rect.yMin : side == 3 ? r.rect.yMax - 1 : rng.Next(r.rect.yMin + 1, r.rect.yMax - 1);
                    var cell = new Vector2Int(x, y);
                    if (used.Contains(cell) || NearDoorway(r, x, y)) continue;
                    used.Add(cell);
                    Vector3 outward = new Vector3(side == 0 ? -1f : side == 1 ? 1f : 0f, 0f, side == 2 ? -1f : side == 3 ? 1f : 0f);
                    Instantiate(Variant(st.floorObstacles, rng), CellToWorld(x, y) + outward * (Tile * 0.15f),
                        Quaternion.Euler(0f, rng.Next(4) * 90f + ((float)rng.NextDouble() - 0.5f) * 20f, 0f), parent);
                }
            }
        }

        // Рядом (2 клетки) есть пол за пределами комнаты — значит, тут вход коридора.
        private bool NearDoorway(Room r, int x, int y)
        {
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    int cx = x + dx, cy = y + dy;
                    if (r.rect.Contains(new Vector2Int(cx, cy))) continue;
                    if (IsFloor(cx, cy)) return true;
                }
            return false;
        }

        // Трон и т.п. — в самом углу комнаты выхода, за порталом, лицом к комнате.
        private void PlaceExitDecor(LevelStyle st, Transform parent)
        {
            if (st.exitDecor == null || ExitRoom == null) return;
            var rect = ExitRoom.rect;
            if (rect.width < 8 || rect.height < 8) return;
            Vector3 pos = CellToWorld(rect.xMax - 2, rect.yMax - 2) - new Vector3(0.5f, 0f, 0.5f);
            Instantiate(st.exitDecor, pos, Quaternion.LookRotation(new Vector3(-1f, 0f, -1f)), parent);
        }

        private bool HasFloorNeighbour(int x, int y)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if ((dx != 0 || dy != 0) && IsFloor(x + dx, y + dy)) return true;
            return false;
        }

        private Transform Child(string childName)
        {
            var t = new GameObject(childName).transform;
            t.SetParent(Root, false);
            return t;
        }

        private void BuildNavMesh()
        {
            surface = Root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        private static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
