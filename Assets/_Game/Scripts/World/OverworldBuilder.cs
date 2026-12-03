using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Строит мир (деревня, луг, лес) из текстовой карты при старте сцены. 1 символ = 1 клетка (tileSize м).
    // Север — верх текста (+Z). Легенда:
    //   #  дерево        .  трава        ,  цветы/высокая трава   =  дорога     ~  вода     B  мост
    //   H  дом 3×3 (левый верхний угол), h — занято домом            F  забор      r  камень
    //   w  колодец       *  фонарь       S  торговец              @  старт ГГ
    //   0–9  NPC-тренер (индекс в GameManager.trainers)
    //   K  ворота на луг (нужен босс деревни)    L  ворота в лес (нужен босс луга)
    public class OverworldBuilder : MonoBehaviour
    {
        public WorldTheme theme;
        public TextAsset map;
        public int seed = 1234;
        [Tooltip("Колец деревьев за краем карты (чтобы не было видно пустоты)")]
        public int outerRings = 2;

        public Vector3 HeroStart { get; private set; }
        public bool Built { get; private set; }

        private class Gate
        {
            public char letter;
            public int requiredRegion;
            public readonly List<GameObject> parts = new List<GameObject>();
            public Vector3 center;
            public bool open;
        }

        private readonly List<Gate> gates = new List<Gate>();
        private string[] rows;
        private int width, height;
        private int kRow = -1, lRow = -1;
        private float tile = 2f;
        private float gateHintTimer;
        private Transform root;

        public float Tile => tile;

        private Vector3 Cell(int col, int row) => new Vector3(col * tile, 0f, (height - 1 - row) * tile);

        private char At(int col, int row)
        {
            if (row < 0 || row >= height || col < 0 || col >= width) return '#';
            string r = rows[row];
            return col < r.Length ? r[col] : '#';
        }

        private static bool Walkable(char c) => ".,=B@KL0123456789".IndexOf(c) >= 0;

        /// <summary>Регион клетки по строке: всё южнее ворот K — деревня, между K и L — луг, севернее L — лес.</summary>
        private int RegionOfRow(int row)
        {
            if (kRow >= 0 && row >= kRow) return 0;
            if (lRow >= 0 && row >= lRow) return 1;
            return kRow < 0 && lRow < 0 ? 0 : 2;
        }

        public int RegionAt(Vector3 pos)
        {
            if (rows == null) return 0;
            int row = height - 1 - Mathf.RoundToInt(pos.z / tile);
            return RegionOfRow(Mathf.Clamp(row, 0, height - 1));
        }

        public void Build()
        {
            if (Built) return;
            if (theme == null || map == null)
            {
                Debug.LogError("[World] Не заданы WorldTheme или карта мира.");
                return;
            }
            float t0 = Time.realtimeSinceStartup;
            tile = theme.tileSize;
            rows = map.text.Replace("\r", "").Split('\n');
            var list = new List<string>();
            foreach (var r in rows) if (r.Length > 0) list.Add(r);
            rows = list.ToArray();
            height = rows.Length;
            width = 0;
            foreach (var r in rows) width = Mathf.Max(width, r.Length);
            for (int y = 0; y < height; y++)
            {
                if (rows[y].IndexOf('K') >= 0) kRow = y;
                if (rows[y].IndexOf('L') >= 0) lRow = y;
            }

            var rng = new System.Random(seed);
            root = new GameObject("World").transform;
            var groundP = Child("Ground");
            var natureP = Child("Nature");
            var townP = Child("Town");
            var decorP = Child("Decor");
            var npcP = Child("NPC");
            var gm = GameManager.Instance;

            for (int y = -outerRings; y < height + outerRings; y++)
                for (int x = -outerRings; x < width + outerRings; x++)
                {
                    char c = At(x, y);
                    int region = RegionOfRow(Mathf.Clamp(y, 0, height - 1));
                    var reg = RegionDef(region);
                    Vector3 p = Cell(x, y);

                    // Земля.
                    if (c == '~') Spawn(theme.water, p, 0f, groundP);
                    else if (c == 'B') Spawn(theme.bridge, p, IsWater(x - 1, y) || IsWater(x + 1, y) ? 0f : 90f, groundP);
                    else if (c == '=' || c == 'K' || c == 'L' || c == '@' || c == 'S') Spawn(theme.path != null ? theme.path : Pick(reg?.ground, rng), p, 0f, groundP);
                    else Spawn(Pick(reg?.ground, rng), p, rng.Next(4) * 90f, groundP);

                    switch (c)
                    {
                        case '#':
                        {
                            var prefab = Pick(reg?.trees, rng);
                            if (prefab == null) break;
                            Vector3 jitter = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * tile * 0.3f;
                            var tree = Spawn(prefab, p + jitter, rng.Next(4) * 90f, natureP);
                            tree.transform.localScale = Vector3.one * (0.9f + (float)rng.NextDouble() * 0.3f);
                            if (NearWalkable(x, y)) RegisterOccluder(tree, p);
                            break;
                        }
                        case ',':
                            Spawn(Pick(reg?.tallGrass, rng), p, rng.Next(4) * 90f, decorP);
                            break;
                        case 'r':
                            Spawn(Pick(reg?.rocks, rng), p, rng.Next(4) * 90f, natureP);
                            break;
                        case 'H':
                        {
                            var prefab = Pick(theme.houses, rng);
                            if (prefab == null) break;
                            Vector3 center = Cell(x + 1, y + 1);
                            var house = Spawn(prefab, center, 0f, townP);
                            RegisterOccluder(house, center);
                            break;
                        }
                        case 'F':
                        {
                            bool alongX = At(x - 1, y) == 'F' || At(x + 1, y) == 'F';
                            Spawn(theme.fence, p, alongX ? 0f : 90f, townP);
                            break;
                        }
                        case 'w':
                            RegisterOccluder(Spawn(theme.well, p, 0f, townP), p);
                            break;
                        case '*':
                            Spawn(theme.lamp, p, 0f, townP);
                            break;
                        case 'S':
                            BuildShop(p, townP);
                            break;
                        case '@':
                            HeroStart = p;
                            break;
                        case 'K':
                        case 'L':
                            AddGate(c, p, townP);
                            break;
                        case '.':
                            if (reg != null && reg.decor != null && reg.decor.Length > 0 && rng.NextDouble() < reg.decorChance)
                            {
                                Vector3 j = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * tile * 0.6f;
                                Spawn(Pick(reg.decor, rng), p + j, (float)rng.NextDouble() * 360f, decorP);
                            }
                            break;
                        default:
                            if (c >= '0' && c <= '9') SpawnTrainer(c - '0', p, npcP, gm);
                            break;
                    }
                }

            foreach (var g in gates) g.center /= Mathf.Max(1, g.parts.Count);
            StaticBatchingUtility.Combine(groundP.gameObject);
            StaticBatchingUtility.Combine(decorP.gameObject);
            Built = true;
            Debug.Log($"[World] Мир {width}×{height} построен за {(Time.realtimeSinceStartup - t0) * 1000f:0} мс");
        }

        private bool IsWater(int x, int y) => At(x, y) == '~';

        private bool NearWalkable(int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (Walkable(At(x + dx, y + dy)) || "HhFwS*r".IndexOf(At(x + dx, y + dy)) >= 0) return true;
            return false;
        }

        private WorldTheme.Region RegionDef(int region)
        {
            if (theme.regions == null || theme.regions.Length == 0) return null;
            return theme.regions[Mathf.Clamp(region, 0, theme.regions.Length - 1)];
        }

        private void BuildShop(Vector3 p, Transform parent)
        {
            var stall = Spawn(theme.stall, p, 0f, parent);
            if (stall == null)
            {
                stall = new GameObject("Shop");
                stall.transform.SetParent(parent, false);
                stall.transform.position = p;
            }
            if (theme.merchantModel != null)
                Instantiate(theme.merchantModel, p + new Vector3(0f, 0f, tile * 0.55f), Quaternion.Euler(0f, 180f, 0f), stall.transform);
            stall.AddComponent<VillageShop>();
        }

        private void SpawnTrainer(int index, Vector3 p, Transform parent, GameManager gm)
        {
            if (gm == null || gm.trainers == null || index >= gm.trainers.Length || gm.trainers[index] == null) return;
            var go = new GameObject("Trainer_" + gm.trainers[index].name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, 180f, 0f));
            go.AddComponent<TrainerNPC>().Setup(gm.trainers[index], theme.villagerModel);
        }

        private void AddGate(char letter, Vector3 p, Transform parent)
        {
            Gate g = null;
            foreach (var x in gates) if (x.letter == letter) g = x;
            if (g == null)
            {
                g = new Gate { letter = letter, requiredRegion = letter == 'K' ? 0 : 1 };
                gates.Add(g);
            }
            var part = Spawn(theme.gate, p, 0f, parent);
            if (part == null)
            {
                part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.transform.SetParent(parent, false);
                part.transform.position = p + Vector3.up;
                part.transform.localScale = new Vector3(tile, 2f, 0.4f);
            }
            g.parts.Add(part);
            g.center += p;
        }

        /// <summary>Открыть ворота регионов, чьи боссы побеждены.</summary>
        public void RefreshGates(GameManager gm)
        {
            if (gm == null) return;
            foreach (var g in gates)
            {
                bool open = gm.IsRegionCleared(g.requiredRegion);
                if (open == g.open && g.parts.Count > 0 && g.parts[0].activeSelf == !open) continue;
                bool animate = open && !g.open && Built && Time.timeSinceLevelLoad > 1f;
                g.open = open;
                foreach (var part in g.parts) if (part != null) part.SetActive(!open);
                if (animate)
                {
                    VFX.Burst(g.center + Vector3.up, 0.5f, 4f, new Color(3f, 2.4f, 0.8f), 0.5f);
                    Juice.Sparks(g.center + Vector3.up, new Color(1f, 0.85f, 0.4f), 30, 8f);
                    AudioManager.PlayAt(SoundId.PortalOpen, g.center, 0.9f);
                    gm.ShowMessage(g.letter == 'K' ? "Ворота на луг открыты!" : "Путь в лес открыт!");
                }
            }
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Overworld || gm.Hero == null) return;
            gateHintTimer -= Time.deltaTime;
            if (gateHintTimer > 0f) return;
            foreach (var g in gates)
            {
                if (g.open) continue;
                if (CombatUtil.Flat(gm.Hero.transform.position - g.center).sqrMagnitude > 3.2f * 3.2f) continue;
                gateHintTimer = 4f;
                string boss = BossName(gm, g.requiredRegion);
                gm.ShowMessage(g.letter == 'K'
                    ? $"Ворота заперты. Староста откроет их, если победишь {boss}."
                    : $"Лесной сторож не пустит, пока не победишь {boss}.");
                break;
            }
        }

        private static string BossName(GameManager gm, int region)
        {
            if (gm.trainers != null)
                foreach (var t in gm.trainers)
                    if (t != null && t.isRegionBoss && t.region == region) return t.displayName;
            return "главного игрока региона";
        }

        private static void RegisterOccluder(GameObject go, Vector3 pos)
        {
            if (go == null) return;
            var upper = go.transform.Find("Upper");
            if (upper != null) WallCutaway.Register(pos, upper.GetComponentsInChildren<Renderer>());
        }

        private GameObject Spawn(GameObject prefab, Vector3 pos, float yaw, Transform parent)
        {
            if (prefab == null) return null;
            return Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f), parent);
        }

        private static GameObject Pick(GameObject[] arr, System.Random rng)
        {
            if (arr == null || arr.Length == 0) return null;
            return arr[rng.Next(arr.Length)];
        }

        private Transform Child(string n)
        {
            var t = new GameObject(n).transform;
            t.SetParent(root, false);
            return t;
        }
    }
}
