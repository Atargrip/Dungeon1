using System;
using System.Collections;
using System.Collections.Generic;
using DungeonJam.Diorama;
using UnityEngine;

namespace DungeonJam
{
    // Игровой мир на карте-диораме: тренеры, стражи проходов и ворота между локациями, лавка, сундуки.
    // Сама карта (рельеф, дома, свет по биомам) — префаб MapDiorama; здесь только игровая логика поверх него.
    // Регион = зона биома карты с наибольшим весом: 0 — деревня, 1 — луг, 2 — пещера, 3 — горы.
    public class DioramaWorld : WorldProvider
    {
        [Serializable]
        public class Placement
        {
            public TrainerDefinition trainer;
            public Vector3 position;
            public float yaw;
        }

        [Serializable]
        public class GateSpec
        {
            [Tooltip("Ворота открываются, когда побеждён страж этого региона")]
            public int region;
            public Vector3 center;
            [Tooltip("Поворот ворот: 0 — поперёк оси Z (проход вдоль Z), 90 — поперёк оси X")]
            public float yaw;
            [Min(1)] public int segments = 2;
            [Tooltip("Рунный барьер (иначе — железная решётка)")]
            public bool rune = true;
            [Tooltip("Деревянное заграждение на мосту (важнее флага rune)")]
            public bool wooden;
            public string openMessage = "Путь открыт!";
        }

        [Serializable]
        public class ChestSpec
        {
            public string id;
            public Vector3 position;
            public float yaw;
            public int gold = 30;
            public ItemDefinition item;
        }

        [Serializable]
        public class CritterSpec
        {
            public CritterKind kind;
            [Tooltip("Центр стайки/стада; для летающих — центр круга полёта (высота абсолютная)")]
            public Vector3 center;
            [Min(1)] public int count = 3;
            public float radius = 5f;
        }

        [Serializable]
        public class TalkSpec
        {
            public string id;
            public string displayName;
            public string title;
            public Color color = Color.white;
            public float pitch = 1f;
            public GameObject model;
            public Vector3 position;
            public float yaw;
            [TextArea] public string[] idleLines;
        }

        private class Gate
        {
            public GateSpec spec;
            public GameObject root;
            public bool open;
        }

        [Header("Карта")]
        public DioramaMapData map;
        public DioramaAtmosphereDirector director;
        public DioramaCutaway cutaway;
        public MapAtmosphereFx fx;
        public WorldWind wind;
        [Tooltip("Опускать NPC, ворота и сундуки на землю карты лучом сверху")]
        public bool snapToGround = true;

        [Header("Модели")]
        public GameObject villagerModel;
        public GameObject stallPrefab;
        public GameObject merchantModel;
        public GameObject portcullisPrefab;
        public GameObject runeBarrierPrefab;
        public GameObject woodenGatePrefab;
        public GameObject chestPrefab;

        [Header("Живность (модели)")]
        public GameObject chickenPrefab;
        public GameObject rabbitPrefab;
        public GameObject goatPrefab;
        public GameObject birdPrefab;
        public GameObject gullPrefab;
        public GameObject batPrefab;

        [Header("Расстановка")]
        public Vector3 shopPosition;
        public float shopYaw;
        public List<Placement> trainers = new List<Placement>();
        public List<GateSpec> gates = new List<GateSpec>();
        public List<ChestSpec> chests = new List<ChestSpec>();
        public List<CritterSpec> critters = new List<CritterSpec>();
        public List<TalkSpec> talkers = new List<TalkSpec>();

        public override bool HandlesAtmosphere => director != null;

        /// <summary>Версия раскладки карты: позиция ГГ из сохранения со старой раскладкой не восстанавливается.</summary>
        public const int MapLayoutVersion = 2;
        public override int LayoutVersion => MapLayoutVersion;

        public override Vector3 HeroStart
        {
            get
            {
                if (map != null && map.heroStart != null) return Ground(map.heroStart.position);
                return Ground(transform.position);
            }
        }

        private readonly List<Gate> builtGates = new List<Gate>();

        /// <summary>Ворота для карты мира: центр, открыты ли, в какой регион ведут.</summary>
        public void GetGates(List<(Vector3 center, bool open, int region)> into)
        {
            into.Clear();
            foreach (var g in builtGates)
                if (g != null && g.spec != null) into.Add((g.root != null ? g.root.transform.position : g.spec.center, g.open, g.spec.region));
        }
        private float[] weights;
        private float gateHintTimer;
        private bool built;
        private Transform root, critterRoot;
        private readonly List<Critter> mapAnimals = new List<Critter>();
        private int bedRegion = -2;
        private float dripTimer = 3f;
        private bool overworldActive = true;

        public override void Build()
        {
            if (built) return;
            built = true;
            if (map == null) map = FindFirstObjectByType<DioramaMapData>();
            Physics.SyncTransforms();
            root = new GameObject("GameWorld").transform;
            var npcP = Child("NPC");
            var propsP = Child("Props");
            var gm = GameManager.Instance;

            if (stallPrefab != null || merchantModel != null)
                VillageShop.Spawn(stallPrefab, merchantModel, Ground(shopPosition), shopYaw, 1.1f, propsP);

            foreach (var t in trainers)
            {
                if (t == null || t.trainer == null) continue;
                var go = new GameObject("Trainer_" + t.trainer.name);
                go.transform.SetParent(npcP, false);
                go.transform.SetPositionAndRotation(Ground(t.position), Quaternion.Euler(0f, t.yaw, 0f));
                go.AddComponent<TrainerNPC>().Setup(t.trainer, villagerModel);
            }

            foreach (var t in talkers)
            {
                if (t == null || string.IsNullOrEmpty(t.id)) continue;
                var go = new GameObject("Npc_" + t.id);
                go.transform.SetParent(npcP, false);
                go.transform.SetPositionAndRotation(Ground(t.position), Quaternion.Euler(0f, t.yaw, 0f));
                go.AddComponent<TalkNPC>().Setup(t.id, t.displayName, t.title, t.color, t.pitch, t.idleLines, t.model != null ? t.model : villagerModel);
            }

            foreach (var g in gates) if (g != null) builtGates.Add(BuildGate(g, propsP));
            foreach (var c in chests) if (c != null) BuildChest(c, propsP);
            int animals = SpawnCritters();
            RestyleMapParticles();
            Debug.Log($"[DioramaWorld] Тренеров: {trainers.Count}, жителей: {talkers.Count}, ворот: {builtGates.Count}, сундуков: {chests.Count}, животных: {animals}");
        }

        // ---------------- Живность ----------------
        private GameObject CritterPrefab(CritterKind k)
        {
            switch (k)
            {
                case CritterKind.Chicken: return chickenPrefab;
                case CritterKind.Rabbit: return rabbitPrefab;
                case CritterKind.Goat: return goatPrefab;
                case CritterKind.Bird: return birdPrefab;
                case CritterKind.Gull: return gullPrefab;
                case CritterKind.Bat: return batPrefab;
                default: return null;
            }
        }

        private int SpawnCritters()
        {
            int n = 0;
            critterRoot = Child("Critters");
            var rnd = new System.Random(4242);
            float R() => (float)rnd.NextDouble();
            foreach (var spec in critters)
            {
                var prefab = spec != null ? CritterPrefab(spec.kind) : null;
                if (prefab == null) continue;
                bool flyer = spec.kind == CritterKind.Gull || spec.kind == CritterKind.Bat;
                for (int i = 0; i < spec.count; i++)
                {
                    float a = R() * Mathf.PI * 2f, d = Mathf.Sqrt(R()) * spec.radius * (flyer ? 1f : 0.6f);
                    Vector3 p = spec.center + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    if (!flyer) p = Ground(p);
                    var go = Instantiate(prefab, p, Quaternion.Euler(0f, R() * 360f, 0f), critterRoot);
                    go.name = $"{spec.kind}_{i}";
                    // У летающих «дом» — центр круга, у ходячих — центр стада (бродят вокруг).
                    Vector3 home = flyer ? spec.center : Ground(spec.center);
                    float radius = flyer ? spec.radius * (0.7f + 0.5f * R()) : spec.radius;
                    Critter.Attach(go, spec.kind, home, radius);
                    n++;
                }
            }
            // Овцы карты (модели Antigravity) — оживляем на месте, сам префаб карты не меняется.
            // Стадо держится середины своего загона: дом — центр всех овец, радиус небольшой.
            if (map != null)
            {
                var sheep = new List<Transform>();
                foreach (var t in map.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("D_Sheep")) sheep.Add(t);
                Vector3 c = Vector3.zero;
                foreach (var t in sheep) c += t.position;
                if (sheep.Count > 0) c /= sheep.Count;
                foreach (var t in sheep)
                {
                    mapAnimals.Add(Critter.Attach(t.gameObject, CritterKind.Sheep, c, 2.2f));
                    n++;
                }
            }
            return n;
        }

        // ---------------- Частицы карты ----------------
        /// <summary>
        /// У карты пыльца деревни и споры пещеры — одинаковые белые квадратики (яркий HDR-цвет выгорает в белый),
        /// поэтому деревня и пещера выглядели одинаково. Перекрашиваем копии в сцене (префаб карты не меняется):
        /// пыльца — мелкая, тёплая, плывёт по ветру; споры — голубые и сиреневые, мерцают и медленно поднимаются.
        /// </summary>
        private void RestyleMapParticles()
        {
            if (map == null) return;
            foreach (var ps in map.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.name == "VillagePollen")
                {
                    var m = ps.main;
                    m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.88f, 0.45f, 0.6f), new Color(1f, 0.95f, 0.7f, 0.45f));
                    m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
                    m.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
                    var e = ps.emission;
                    e.rateOverTime = 9f;
                    var v = ps.velocityOverLifetime;
                    v.enabled = true;
                    v.space = ParticleSystemSimulationSpace.World;
                    v.x = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
                    v.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.08f);
                    v.z = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
                    Twinkle(ps, false);
                }
                else if (ps.name == "CaveSpores")
                {
                    var m = ps.main;
                    m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 1.3f, 1.5f, 0.9f), new Color(1.1f, 0.45f, 1.5f, 0.9f));
                    m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
                    m.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
                    var e = ps.emission;
                    e.rateOverTime = 11f;
                    var v = ps.velocityOverLifetime;
                    v.enabled = true;
                    v.space = ParticleSystemSimulationSpace.World;
                    v.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                    v.y = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
                    v.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                    Twinkle(ps, true);
                }
            }
        }

        private static void Twinkle(ParticleSystem ps, bool pulse)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (!pulse) return;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            var curve = new AnimationCurve();
            for (int i = 0; i <= 8; i++) curve.AddKey(i / 8f, i % 2 == 0 ? 0.6f : 1f);
            sz.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        // ---------------- Звук локации ----------------
        private void UpdateAmbience(GameManager gm)
        {
            if (!overworldActive) return;
            if (gm.InAttic) { bedRegion = -2; return; } // на чердаке звук ведёт AtticScene (солнце / дождь)
            int r = gm.Region;
            if (r != bedRegion)
            {
                bedRegion = r;
                switch (r)
                {
                    case 0: AudioManager.SetBed(SoundId.AmbMeadow, 0.5f); break;
                    case 1: AudioManager.SetBed(SoundId.AmbMeadow, 0.9f); break;
                    case 2: AudioManager.SetBed(SoundId.AmbCave, 0.9f); break;
                    case 3: AudioManager.SetBed(SoundId.AmbWind, 0.45f); break;
                    default: AudioManager.SetBed(null); break;
                }
            }
            // Капли в пещере — то тут, то там вокруг ГГ.
            if (r == 2 && gm.Hero != null)
            {
                dripTimer -= Time.deltaTime;
                if (dripTimer <= 0f)
                {
                    dripTimer = UnityEngine.Random.Range(1.5f, 5f);
                    Vector2 c = UnityEngine.Random.insideUnitCircle * 9f;
                    AudioManager.PlayAtDistance(SoundId.Drip, gm.Hero.transform.position + new Vector3(c.x, 2f, c.y),
                        UnityEngine.Random.Range(0.5f, 1f), UnityEngine.Random.Range(0.85f, 1.2f), 14f);
                }
            }
        }

        // ---------------- Регионы ----------------
        public override int RegionAt(Vector3 pos)
        {
            if (map == null || map.zones == null || map.zones.Count == 0) return 0;
            if (weights == null || weights.Length != map.zones.Count) weights = new float[map.zones.Count];
            map.EvaluateWeights(pos, weights);
            int best = 0;
            for (int i = 1; i < weights.Length; i++) if (weights[i] > weights[best]) best = i;
            return best;
        }

        // ---------------- ГГ и бой ----------------
        public override void OnHeroSpawned(PlayerController hero)
        {
            if (hero == null) return;
            if (director != null)
            {
                if (director.mapData == null) director.mapData = map;
                director.target = hero.transform;
                director.SnapNow();
            }
            if (cutaway != null) cutaway.target = hero.transform;
        }

        public override void SetOverworldActive(bool active)
        {
            // На время боя (арена далеко за картой) атмосфера карты не должна перебивать свет и туман арены.
            if (director != null)
            {
                director.enabled = active;
                if (active) director.SnapNow();
            }
            if (cutaway != null) cutaway.enabled = active;
            if (fx != null) fx.gameObject.SetActive(active);
            if (wind != null) wind.enabled = active;
            if (critterRoot != null) critterRoot.gameObject.SetActive(active);
            foreach (var c in mapAnimals) if (c != null) c.enabled = active;
            overworldActive = active;
            // Фон локации глушится на время боя (у арены своя погода); после боя вернётся по региону.
            bedRegion = -2;
            if (!active) AudioManager.SetBed(null, 1f, 1f);
        }

        // ---------------- Ворота ----------------
        private Gate BuildGate(GateSpec spec, Transform parent)
        {
            var g = new Gate { spec = spec };
            var prefab = spec.wooden ? woodenGatePrefab : spec.rune ? runeBarrierPrefab : portcullisPrefab;
            g.root = new GameObject($"Gate_Region{spec.region}");
            g.root.transform.SetParent(parent, false);
            var rot = Quaternion.Euler(0f, spec.yaw, 0f);
            g.root.transform.SetPositionAndRotation(Ground(spec.center), rot);
            int n = Mathf.Max(1, spec.segments);
            for (int i = 0; i < n; i++)
            {
                Vector3 local = new Vector3((i - (n - 1) * 0.5f) * 2f, 0f, 0f);
                GameObject part;
                if (prefab != null) part = Instantiate(prefab, g.root.transform);
                else
                {
                    part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    part.transform.SetParent(g.root.transform, false);
                    part.transform.localScale = new Vector3(2f, 2.6f, 0.4f);
                    local.y = 1.3f;
                }
                part.transform.localPosition = local;
                part.transform.localRotation = Quaternion.identity;
            }
            // Невидимый запас по краям: ворота чуть шире прохода, чтобы их нельзя было обойти по кромке.
            var block = g.root.AddComponent<BoxCollider>();
            block.center = new Vector3(0f, 1.5f, 0f);
            block.size = new Vector3(n * 2f + 1.6f, 3f, 0.6f);
            return g;
        }

        public override void RefreshGates(GameManager gm)
        {
            if (gm == null) return;
            foreach (var g in builtGates)
            {
                bool open = gm.IsRegionCleared(g.spec.region);
                if (open == g.open && g.root.activeSelf == !open) continue;
                bool animate = open && !g.open && Time.timeSinceLevelLoad > 1f;
                g.open = open;
                if (animate) StartCoroutine(OpenGate(g, gm));
                else g.root.SetActive(!open);
            }
        }

        private IEnumerator OpenGate(Gate g, GameManager gm)
        {
            Vector3 c = g.root.transform.position + Vector3.up * 1.2f;
            VFX.Burst(c, 0.5f, 4f, g.spec.rune ? new Color(1.2f, 2.2f, 3f) : new Color(3f, 2.4f, 0.8f), 0.5f);
            Juice.Sparks(c, g.spec.rune ? new Color(0.5f, 0.85f, 1f) : new Color(1f, 0.85f, 0.4f), 30, 8f);
            AudioManager.PlayAt(SoundId.PortalOpen, c, 0.9f);
            if (!string.IsNullOrEmpty(g.spec.openMessage)) gm.ShowMessage(g.spec.openMessage);
            foreach (var col in g.root.GetComponentsInChildren<Collider>()) col.enabled = false;

            // Решётка и заграждение моста поднимаются, рунный барьер гаснет и опадает.
            Vector3 from = g.root.transform.position;
            Vector3 scale = g.root.transform.localScale;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 1.4f;
                float k = Mathf.SmoothStep(0f, 1f, t);
                if (g.spec.rune) g.root.transform.localScale = new Vector3(scale.x, scale.y * (1f - k), scale.z);
                else g.root.transform.position = from + Vector3.up * 3.2f * k;
                yield return null;
            }
            g.root.SetActive(false);
            g.root.transform.position = from;
            g.root.transform.localScale = scale;
            foreach (var col in g.root.GetComponentsInChildren<Collider>(true)) col.enabled = true;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.Hero != null && gm.Hero.gameObject.activeInHierarchy && gm.Region >= 0) UpdateAmbience(gm);
            if (gm == null || gm.State != GameState.Overworld || gm.Hero == null || !gm.Hero.gameObject.activeInHierarchy) return;
            gateHintTimer -= Time.deltaTime;
            if (gateHintTimer > 0f) return;
            foreach (var g in builtGates)
            {
                if (g.open) continue;
                float reach = Mathf.Max(3f, g.spec.segments + 2f);
                if (CombatUtil.Flat(gm.Hero.transform.position - g.root.transform.position).sqrMagnitude > reach * reach) continue;
                gateHintTimer = 4f;
                gm.ShowMessage(GateHint(gm, g.spec.region));
                break;
            }
        }

        private static string GateHint(GameManager gm, int region)
        {
            TrainerDefinition boss = null;
            if (gm.trainers != null)
                foreach (var t in gm.trainers)
                    if (t != null && t.isRegionBoss && t.region == region) boss = t;
            if (boss == null) return "Проход закрыт.";
            int left = Mathf.Max(0, boss.requiredWins - gm.WinsInRegion(region));
            return left > 0
                ? $"Проход охраняет {boss.displayName}. Сначала обыграй ещё {TrainerNPC.Rivals(left)} в этих краях."
                : $"Проход охраняет {boss.displayName}. Обыграй его — и путь откроется.";
        }

        // ---------------- Сундуки ----------------
        private void BuildChest(ChestSpec spec, Transform parent)
        {
            Vector3 pos = Ground(spec.position);
            HideMapChest(pos);
            var rot = Quaternion.Euler(0f, spec.yaw, 0f);
            GameObject go;
            Transform lid = null;
            if (chestPrefab != null)
            {
                go = Instantiate(chestPrefab, pos, rot, parent);
                // Префаб сундука подземелья: берём модель и крышку, логику — свою.
                var dungeonChest = go.GetComponent<Chest>();
                if (dungeonChest != null)
                {
                    lid = dungeonChest.lid;
                    Destroy(dungeonChest);
                }
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(pos + Vector3.up * 0.4f, rot);
                go.transform.localScale = new Vector3(1.2f, 0.8f, 0.8f);
            }
            go.name = "Chest_" + spec.id;
            var chest = go.AddComponent<WorldChest>();
            chest.id = spec.id;
            chest.gold = spec.gold;
            chest.item = spec.item;
            chest.lid = lid;
        }

        /// <summary>На карте уже может стоять декоративный сундук — прячем его, чтобы не было двух.</summary>
        private void HideMapChest(Vector3 pos)
        {
            if (map == null) return;
            foreach (var t in map.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf("chest", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (CombatUtil.Flat(t.position - pos).sqrMagnitude > 2.5f * 2.5f) continue;
                t.gameObject.SetActive(false);
            }
        }

        // ---------------- Утилиты ----------------
        /// <summary>Точка на земле карты под p (ближайшая по высоте к p.y, крыши и кроны не считаются).</summary>
        public Vector3 Ground(Vector3 p)
        {
            if (!snapToGround) return p;
            Vector3 from = p + Vector3.up * 6f;
            var hits = Physics.RaycastAll(from, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 result = p;
            foreach (var h in hits)
            {
                if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
                if (h.collider.GetComponentInParent<TrainerNPC>() != null) continue;
                if (h.collider.GetComponentInParent<TalkNPC>() != null) continue;
                if (h.collider.GetComponentInParent<Critter>() != null) continue;
                float d = Mathf.Abs(h.point.y - p.y);
                if (d < best && d < 3.5f)
                {
                    best = d;
                    result = h.point;
                }
            }
            return result;
        }

        private Transform Child(string n)
        {
            var t = new GameObject(n).transform;
            t.SetParent(root, false);
            return t;
        }
    }
}
