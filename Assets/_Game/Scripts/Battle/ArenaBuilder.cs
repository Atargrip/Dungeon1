using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

namespace DungeonJam
{
    // Арена-«доска» настольной игры: клетчатое поле в рамке из стен на огромном столе.
    // Строится в стороне от мира (мир не выгружается), со своим NavMesh. Тайлы и свет — из LevelDefinition арены.
    public class Arena
    {
        public Transform root;
        public Vector3 center;
        public readonly List<Vector3> playerSpawns = new List<Vector3>();
        public readonly List<Vector3> enemySpawns = new List<Vector3>();
        public readonly List<Vector3> mobSpawns = new List<Vector3>();
        public NavMeshSurface surface;
        /// <summary>Разметка арены-префаба (null — процедурная доска).</summary>
        public ArenaLayout layout;
        public Bounds? cameraBounds;
        public float killY = float.NegativeInfinity;

        public void Destroy()
        {
            WallCutaway.RemoveUnder(root);
            if (surface != null) surface.RemoveData();
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            root = null;
        }
    }

    public static class ArenaBuilder
    {
        public static readonly Vector3 Origin = new Vector3(2000f, 0f, 0f);

        /// <param name="size">Сторона поля в клетках (без рамки).</param>
        public static Arena Build(LevelDefinition def, DungeonTheme theme, int seed, int size = 12)
        {
            if (def != null && def.arenaPrefab != null && def.arenaPrefab.GetComponent<ArenaLayout>() != null)
                return BuildFromPrefab(def.arenaPrefab);
            var rng = new System.Random(seed);
            var arena = new Arena();
            float tile = theme != null ? theme.tileSize : 2f;
            var root = new GameObject("Arena").transform;
            root.position = Origin;
            arena.root = root;
            var st = def != null ? def.style : null;

            var floors = Pick(st != null ? st.floorTiles : null, theme.floorTiles);
            var walls = Pick(st != null ? st.wallTiles : null, theme.wallTile);
            var pillars = Pick(st != null ? st.pillars : null, theme.pillar);
            var torches = Pick(st != null ? st.torches : null, theme.torch);
            var floorParent = Child(root, "Floor");
            var wallParent = Child(root, "Walls");
            var propParent = Child(root, "Props");

            Vector3 Cell(int x, int y) => Origin + new Vector3(x * tile, 0f, y * tile);
            arena.center = Cell(size, size) * 0.5f + Origin * 0.5f - new Vector3(tile * 0.5f, 0f, tile * 0.5f);

            // Клетчатое поле: два вида плиток в шахматном порядке — как на игровой доске.
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    var prefab = floors.Length > 1 ? floors[(x + y) % 2] : floors.Length > 0 ? floors[0] : null;
                    if (prefab != null) Object.Instantiate(prefab, Cell(x, y), Quaternion.identity, floorParent);
                }

            // Рамка. Ближние к камере стены (x = -1 или y = -1) — кандидаты на срез.
            int torchEvery = 4;
            for (int i = -1; i <= size; i++)
            {
                foreach (var c in new[] { new Vector2Int(i, -1), new Vector2Int(i, size), new Vector2Int(-1, i), new Vector2Int(size, i) })
                {
                    if (c.x == -1 && c.y == -1 && i != -1) continue;
                    var prefab = Variant(walls, rng);
                    if (prefab == null) continue;
                    var w = Object.Instantiate(prefab, Cell(c.x, c.y), Quaternion.Euler(0f, rng.Next(4) * 90f, 0f), wallParent);
                    if (c.x == -1 || c.y == -1) RegisterOccluder(w, Cell(c.x, c.y));
                }
            }
            // Факелы на дальних стенах (их грани смотрят на камеру).
            if (torches.Length > 0)
                for (int i = 1; i < size - 1; i += torchEvery)
                {
                    PlaceTorch(def, Variant(torches, rng), Cell(i, size) - new Vector3(0f, 0f, tile * 0.5f), Vector3.back, propParent);
                    PlaceTorch(def, Variant(torches, rng), Cell(size, i) - new Vector3(tile * 0.5f, 0f, 0f), Vector3.left, propParent);
                }

            // Укрытия: симметрично относительно диагонали, чтобы обе стороны были в равных условиях.
            if (pillars.Length > 0)
            {
                int layout = rng.Next(3);
                var cells = new List<Vector2Int>();
                int m = size / 2;
                if (layout == 0) { cells.Add(new Vector2Int(m - 3, m + 2)); cells.Add(new Vector2Int(m + 2, m - 3)); }
                else if (layout == 1) { cells.Add(new Vector2Int(m - 1, m - 1)); cells.Add(new Vector2Int(m, m)); }
                else
                {
                    cells.Add(new Vector2Int(3, size - 4)); cells.Add(new Vector2Int(size - 4, 3));
                    cells.Add(new Vector2Int(m - 1, m)); cells.Add(new Vector2Int(m, m - 1));
                }
                var prefab = Variant(pillars, rng);
                foreach (var c in cells)
                {
                    var p = Object.Instantiate(prefab, Cell(c.x, c.y), Quaternion.identity, propParent);
                    RegisterOccluder(p, Cell(c.x, c.y));
                }
            }

            // Мелкий декор без коллайдеров (трава, мох, кости) — по краям поля.
            if (st != null && st.floorDecor != null && st.floorDecor.Length > 0)
            {
                int n = Mathf.RoundToInt(size * 0.8f * st.decorDensity);
                for (int i = 0; i < n; i++)
                {
                    bool edgeX = rng.Next(2) == 0;
                    int a = rng.Next(size), b = rng.Next(2) == 0 ? rng.Next(0, 2) : rng.Next(size - 2, size);
                    var cell = edgeX ? new Vector2Int(a, b) : new Vector2Int(b, a);
                    Vector3 jitter = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * tile * 0.5f;
                    Object.Instantiate(Variant(st.floorDecor, rng), Cell(cell.x, cell.y) + jitter,
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), propParent);
                }
            }

            // Стол под доской.
            if (theme != null && theme.arenaTable != null)
                Object.Instantiate(theme.arenaTable, arena.center + Vector3.down * 0.02f, Quaternion.identity, root);

            // Точки появления: игрок — у ближнего угла (к камере), противник — у дальнего.
            Vector3 near = Cell(2, 2), far = Cell(size - 3, size - 3);
            Vector3 side = new Vector3(1f, 0f, -1f).normalized * tile * 1.2f;
            arena.playerSpawns.Add(near - side);
            arena.playerSpawns.Add(near + side);
            for (int i = 0; i < 4; i++)
            {
                float k = i - 1.5f;
                arena.enemySpawns.Add(far + side * k);
            }
            for (int i = 0; i < 8; i++)
            {
                float k = (i % 4) - 1.5f;
                arena.mobSpawns.Add(far - new Vector3(1f, 0f, 1f).normalized * tile * (1.5f + i / 4) + side * k * 0.9f);
            }

            StaticBatchingUtility.Combine(floorParent.gameObject);
            arena.surface = root.gameObject.AddComponent<NavMeshSurface>();
            arena.surface.collectObjects = CollectObjects.Children;
            arena.surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            arena.surface.BuildNavMesh();
            return arena;
        }

        /// <summary>Арена, собранная руками: префаб ставится в Origin, точки — из ArenaSpawn, NavMesh печётся заново.</summary>
        private static Arena BuildFromPrefab(GameObject prefab)
        {
            var go = Object.Instantiate(prefab, Origin, Quaternion.identity);
            go.name = "Arena_" + prefab.name;
            var layout = go.GetComponent<ArenaLayout>();
            var arena = new Arena { root = go.transform, layout = layout };
            arena.center = layout.WorldCenter;
            arena.cameraBounds = layout.WorldCameraBounds;
            arena.killY = go.transform.position.y + layout.killY;
            arena.playerSpawns.AddRange(layout.Spawns(ArenaSpawnKind.Player));
            arena.enemySpawns.AddRange(layout.Spawns(ArenaSpawnKind.Enemy));
            arena.mobSpawns.AddRange(layout.Spawns(ArenaSpawnKind.Mob));
            // Без точек — запасные у центра, чтобы бой не сломался из-за правок.
            if (arena.playerSpawns.Count == 0) arena.playerSpawns.Add(arena.center + Vector3.left * 6f);
            if (arena.enemySpawns.Count == 0) arena.enemySpawns.Add(arena.center + Vector3.right * 6f);
            if (arena.mobSpawns.Count == 0) arena.mobSpawns.AddRange(arena.enemySpawns);
            layout.RegisterOccluders();

            arena.surface = go.AddComponent<NavMeshSurface>();
            arena.surface.collectObjects = CollectObjects.Children;
            arena.surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            arena.surface.BuildNavMesh();
            return arena;
        }

        private static void PlaceTorch(LevelDefinition def, GameObject prefab, Vector3 pos, Vector3 facing, Transform parent)
        {
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, pos, Quaternion.LookRotation(facing), parent);
            if (def == null) return;
            foreach (var l in go.GetComponentsInChildren<Light>())
            {
                l.color = def.torchColor;
                l.intensity = def.torchIntensity;
            }
        }

        private static void RegisterOccluder(GameObject go, Vector3 pos)
        {
            var upper = go.transform.Find("Upper");
            if (upper != null) WallCutaway.Register(pos, upper.GetComponentsInChildren<Renderer>());
        }

        private static Transform Child(Transform root, string n)
        {
            var t = new GameObject(n).transform;
            t.SetParent(root, false);
            t.localPosition = Vector3.zero;
            return t;
        }

        private static GameObject[] Pick(GameObject[] preferred, params GameObject[] fallback)
        {
            if (preferred != null && preferred.Length > 0) return preferred;
            var list = new List<GameObject>();
            if (fallback != null) foreach (var f in fallback) if (f != null) list.Add(f);
            return list.ToArray();
        }

        private static GameObject Variant(GameObject[] arr, System.Random rng)
        {
            if (arr == null || arr.Length == 0) return null;
            if (arr.Length == 1 || rng.NextDouble() < 0.5) return arr[0];
            return arr[rng.Next(arr.Length)];
        }
    }
}
