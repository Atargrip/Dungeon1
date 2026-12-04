using System.Collections.Generic;
using DungeonJam.Diorama;
using UnityEngine;

namespace DungeonJam
{
    // Ветер на карте-диораме: кроны деревьев, кусты, трава и цветы покачиваются.
    // Префабы карты не меняются — при старте находим на карте экземпляры по имени и качаем их дочерние части:
    // у деревьев «Upper» (крона, шарнир — низ кроны), у растений «Mesh» (шарнир — земля).
    // Качание = своё лёгкое колебание + порывы: шум, бегущий по карте по направлению ветра.
    // Сила зависит от биома (в пещере ветра нет, в горах сильнее). Обновляются только объекты рядом с ГГ.
    public class WorldWind : MonoBehaviour
    {
        [Tooltip("Карта с зонами биомов. Пусто — ищется в сцене")]
        public DioramaMapData map;
        [Tooltip("Куда дует ветер (XZ)")]
        public Vector3 direction = new Vector3(1f, 0f, 0.35f);
        [Tooltip("Скорость, с которой порыв бежит по карте, м/с")]
        public float gustSpeed = 7f;
        [Tooltip("Размер порыва: меньше — шире волна")]
        public float gustScale = 0.06f;
        [Tooltip("Общая сила качания")]
        public float strength = 1f;
        [Tooltip("Сила по зонам карты: 0 деревня, 1 луг, 2 пещера, 3 горы")]
        public float[] zoneStrength = { 1f, 1.1f, 0f, 1.6f };
        [Tooltip("Качаются только объекты в этом радиусе от ГГ")]
        public float radius = 45f;

        private class Swayer
        {
            public Transform t;
            public Vector3 restPos, pivot, axis, sideAxis;
            public Quaternion rest;
            public float amp, freq, phase, zoneK, along;
            public Vector3 world;
            public bool active;
        }

        private struct Kind
        {
            public string prefix, child;
            public float amp, freq;
            public bool pivotAtBottom;
            public Kind(string prefix, string child, float amp, float freq, bool pivotAtBottom)
            {
                this.prefix = prefix;
                this.child = child;
                this.amp = amp;
                this.freq = freq;
                this.pivotAtBottom = pivotAtBottom;
            }
        }

        private static readonly Kind[] Kinds =
        {
            new Kind("D_Oak", "Upper", 2.2f, 0.55f, true),
            new Kind("D_Birch", "Upper", 2.8f, 0.7f, true),
            new Kind("D_CherryBlossom", "Upper", 2.4f, 0.6f, true),
            new Kind("D_SnowPine", "Upper", 1.6f, 0.5f, true),
            new Kind("D_Pine", "Upper", 1.8f, 0.5f, true),
            new Kind("D_Bush", "Mesh", 3.5f, 0.9f, false),
            new Kind("D_TallGrass", "Mesh", 9f, 1.3f, false),
            new Kind("D_FlowerPatch", "Mesh", 7f, 1.2f, false),
        };

        private readonly List<Swayer> all = new List<Swayer>();
        private readonly List<Swayer> near = new List<Swayer>();
        private float nextGather;

        public int Count => all.Count;
        public int ActiveCount => near.Count;

        private void Start()
        {
            if (map == null) map = FindFirstObjectByType<DioramaMapData>();
            if (map == null) { enabled = false; return; }
            var weights = new float[Mathf.Max(1, map.zones != null ? map.zones.Count : 1)];
            Vector3 wind = direction;
            wind.y = 0f;
            wind = wind.sqrMagnitude > 0.001f ? wind.normalized : Vector3.right;
            Vector3 axis = Vector3.Cross(Vector3.up, wind); // наклон «по ветру»
            foreach (var t in map.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("D_")) continue;
                int k = KindOf(t.name);
                if (k < 0) continue;
                var part = t.Find(Kinds[k].child);
                if (part == null) continue;
                float zoneK = 1f;
                if (map.zones != null && map.zones.Count > 0)
                {
                    map.EvaluateWeights(t.position, weights);
                    zoneK = 0f;
                    for (int i = 0; i < weights.Length; i++)
                        zoneK += weights[i] * (zoneStrength != null && zoneStrength.Length > 0 ? zoneStrength[Mathf.Min(i, zoneStrength.Length - 1)] : 1f);
                }
                if (zoneK < 0.02f) continue;
                Vector3 pivot = Vector3.zero;
                if (Kinds[k].pivotAtBottom)
                {
                    var mf = part.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) pivot = new Vector3(0f, mf.sharedMesh.bounds.min.y, 0f);
                }
                var parent = part.parent;
                float h = Hash(t.position);
                all.Add(new Swayer
                {
                    t = part,
                    restPos = part.localPosition,
                    rest = part.localRotation,
                    pivot = part.localPosition + part.localRotation * pivot,
                    axis = parent.InverseTransformDirection(axis).normalized,
                    sideAxis = parent.InverseTransformDirection(wind).normalized,
                    amp = Kinds[k].amp * (0.8f + 0.4f * h),
                    freq = Kinds[k].freq * (0.85f + 0.3f * Hash(t.position * 1.7f)),
                    phase = h * 6.283f,
                    zoneK = zoneK,
                    along = Vector3.Dot(t.position, wind),
                    world = t.position
                });
            }
            Debug.Log($"[WorldWind] Качается объектов: {all.Count}");
        }

        private static int KindOf(string n)
        {
            for (int i = 0; i < Kinds.Length; i++) if (n.StartsWith(Kinds[i].prefix)) return i;
            return -1;
        }

        private static float Hash(Vector3 p)
        {
            float v = Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        private Vector3 Focus()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.Hero != null && gm.Hero.gameObject.activeInHierarchy) return gm.Hero.transform.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position + cam.transform.forward * 25f : transform.position;
        }

        private void Gather()
        {
            Vector3 f = Focus();
            float r2 = radius * radius;
            foreach (var s in near) s.active = false;
            near.Clear();
            foreach (var s in all)
            {
                float dx = s.world.x - f.x, dz = s.world.z - f.z;
                if (dx * dx + dz * dz > r2)
                {
                    if (s.t != null && (s.t.localRotation != s.rest)) Restore(s);
                    continue;
                }
                s.active = true;
                near.Add(s);
            }
        }

        private void Update()
        {
            if (Time.time >= nextGather)
            {
                nextGather = Time.time + 0.5f;
                Gather();
            }
            float time = Time.time;
            float travel = time * gustSpeed;
            foreach (var s in near)
            {
                if (s.t == null) continue;
                // Порыв: шум по координате вдоль ветра, сдвигающийся со временем, — волна бежит по траве и кронам.
                float gust = Mathf.PerlinNoise((s.along - travel) * gustScale, s.world.z * 0.02f + s.world.x * 0.013f);
                gust = Mathf.Clamp01(gust * 1.3f - 0.15f);
                float a = s.amp * s.zoneK * strength;
                float lean = a * gust * 0.9f;
                float wave = Mathf.Sin(time * s.freq * 6.283f + s.phase) * a * (0.35f + gust * 0.65f);
                float side = Mathf.Sin(time * s.freq * 4.1f + s.phase * 1.7f) * a * 0.25f;
                var q = Quaternion.AngleAxis(-(lean + wave), s.axis) * Quaternion.AngleAxis(side, s.sideAxis);
                s.t.localRotation = q * s.rest;
                s.t.localPosition = s.pivot + q * (s.restPos - s.pivot);
            }
        }

        private static void Restore(Swayer s)
        {
            if (s.t == null) return;
            s.t.localRotation = s.rest;
            s.t.localPosition = s.restPos;
        }

        private void OnDisable()
        {
            foreach (var s in all) Restore(s);
            near.Clear();
            nextGather = 0f;
        }
    }
}
