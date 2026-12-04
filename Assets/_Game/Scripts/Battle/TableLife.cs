using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Жизнь на столе отца вокруг диорамы: свеча тает (чем дальше прошли по маршруту — тем она короче),
    // вокруг пламени кружит моль, а у края стола копятся трофеи за побеждённых тренеров.
    public class TableLife : MonoBehaviour
    {
        public Transform wax, flame;
        public Light candleLight;
        [Tooltip("Высота воска при scale.y = 1")] public float waxHeight = 4.7f;
        [Tooltip("Насколько свеча короче за каждого побеждённого (доля)")] public float burnPerVictory = 0.06f;
        [Tooltip("Сколько воска сгорает за минуту боя (доля)")] public float burnPerMinute = 0.02f;
        [Range(0.1f, 1f)] public float minWax = 0.3f;
        [Tooltip("Точка на столе, от которой выкладываются трофеи")] public Vector3 trophyOrigin = new Vector3(-36f, 0.05f, -23f);

        private float melt;
        private Vector3 lightOffset;
        private Transform moth, wingL, wingR;
        private float mothPhase, dive;
        private Material mat;

        private static readonly Color Gold = new Color(1f, 0.78f, 0.25f), Silver = new Color(0.8f, 0.82f, 0.88f);
        private static readonly Color[] ChipColors =
        {
            new Color(0.85f, 0.2f, 0.2f), new Color(0.2f, 0.45f, 0.85f), new Color(0.25f, 0.7f, 0.35f),
            new Color(0.95f, 0.8f, 0.2f), new Color(0.6f, 0.3f, 0.8f), new Color(0.95f, 0.95f, 0.9f)
        };

        private void Start()
        {
            if (!Application.isPlaying) return;
            var gm = GameManager.Instance;
            int won = gm != null ? gm.Defeated.Count : 0;
            melt = Mathf.Clamp(1f - won * burnPerVictory, minWax, 1f);
            if (candleLight != null && flame != null) lightOffset = candleLight.transform.localPosition - flame.localPosition;

            var r = wax != null ? wax.GetComponent<Renderer>() : null;
            mat = r != null ? r.sharedMaterial : null;
            if (mat == null) return;
            BuildMoth();
            BuildTrophies(won);
            ApplyCandle();
        }

        private void Update()
        {
            if (mat == null) return;
            melt = Mathf.Max(minWax, melt - burnPerMinute / 60f * Time.deltaTime);
            ApplyCandle();
            UpdateMoth();
        }

        private void ApplyCandle()
        {
            if (wax == null) return;
            var s = wax.localScale;
            wax.localScale = new Vector3(s.x, melt, s.z);
            if (flame == null) return;
            // Пламя чуть пляшет на верхушке воска.
            float t = Time.time;

            flame.localPosition = new Vector3(Mathf.Sin(t * 2.3f) * 0.04f, waxHeight * melt, Mathf.Cos(t * 1.7f) * 0.04f);
            flame.localScale = new Vector3(1f, 0.9f + Mathf.PerlinNoise(t * 4f, 3.1f) * 0.25f, 1f);
            if (candleLight != null) candleLight.transform.localPosition = flame.localPosition + lightOffset;
        }

        // ---------------------------------------------------------------- моль
        private void BuildMoth()
        {
            moth = new GameObject("Moth").transform;
            moth.SetParent(flame != null ? flame.parent : transform, false);
            mothPhase = Random.value * 50f;
            var body = new Color(0.55f, 0.48f, 0.4f);
            Cube(moth, "Body", Vector3.zero, new Vector3(0.12f, 0.12f, 0.45f), body);
            wingL = Hinge(moth, "WingL", -1f, body * 1.15f);
            wingR = Hinge(moth, "WingR", 1f, body * 1.15f);
        }

        private Transform Hinge(Transform parent, string name, float side, Color c)
        {
            var h = new GameObject(name).transform;
            h.SetParent(parent, false);
            Cube(h, "Wing", new Vector3(side * 0.28f, 0f, 0f), new Vector3(0.5f, 0.02f, 0.38f), c);
            return h;
        }

        private void UpdateMoth()
        {
            if (moth == null) return;
            float t = Time.time + mothPhase;
            float top = waxHeight * melt + 0.6f;
            // Петли вокруг пламени; иногда ныряет к огню и отскакивает.
            dive = Mathf.MoveTowards(dive, Mathf.PerlinNoise(t * 0.25f, 7.7f) > 0.68f ? 1f : 0f, Time.deltaTime * 0.8f);
            float radius = Mathf.Lerp(2.2f, 0.5f, dive) + Mathf.Sin(t * 0.9f) * 0.4f;
            float a = t * Mathf.Lerp(1.6f, 3.2f, dive);
            var pos = new Vector3(Mathf.Cos(a) * radius, top + 1.2f + Mathf.Sin(t * 2.1f) * 0.6f - dive * 0.8f, Mathf.Sin(a * 1.13f) * radius);
            var prev = moth.localPosition;
            moth.localPosition = pos;
            var d = pos - prev;
            if (d.sqrMagnitude > 1e-6f) moth.localRotation = Quaternion.Slerp(moth.localRotation, Quaternion.LookRotation(d), Time.deltaTime * 8f);
            float flap = Mathf.Sin(t * 28f) * 55f;
            wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
            wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
        }

        // ---------------------------------------------------------------- трофеи
        private void BuildTrophies(int won)
        {
            if (won <= 0) return;
            var root = new GameObject("Trophies").transform;
            root.SetParent(transform, false);
            root.localPosition = trophyOrigin;
            // По стопке фишек за каждую победу — в ряд вдоль ближнего края стола.
            int stacks = Mathf.Min(won, 10);
            for (int i = 0; i < stacks; i++)
            {
                var stack = new GameObject($"Chips_{i}").transform;
                stack.SetParent(root, false);
                stack.localPosition = new Vector3((i % 5) * 1.6f, 0f, (i / 5) * -1.7f);
                stack.localRotation = Quaternion.Euler(0f, i * 23f, 0f);
                var c = ChipColors[i % ChipColors.Length];
                int chips = 2 + (i * 7 + 3) % 4;
                for (int k = 0; k < chips; k++)
                    Cube(stack, "Chip", new Vector3((k % 2) * 0.05f, 0.1f + k * 0.2f, 0f), new Vector3(1.1f, 0.18f, 1.1f), k % 2 == 0 ? c : c * 0.8f);
            }
            // Вехи: кубок после трёх побед, корона после шести.
            if (won >= 3)
            {
                var cup = new GameObject("Cup").transform;
                cup.SetParent(root, false);
                cup.localPosition = new Vector3(-2.4f, 0f, 0.6f);
                Cube(cup, "Base", new Vector3(0f, 0.15f, 0f), new Vector3(1.4f, 0.3f, 1.4f), Silver);
                Cube(cup, "Stem", new Vector3(0f, 0.8f, 0f), new Vector3(0.35f, 1f, 0.35f), Gold);
                Cube(cup, "Bowl", new Vector3(0f, 1.7f, 0f), new Vector3(1.3f, 0.9f, 1.3f), Gold);
                Cube(cup, "Rim", new Vector3(0f, 2.2f, 0f), new Vector3(1.5f, 0.12f, 1.5f), Gold * 1.15f);
            }
            if (won >= 6)
            {
                var crown = new GameObject("Crown").transform;
                crown.SetParent(root, false);
                crown.localPosition = new Vector3(-2.4f, 0f, -2.2f);
                crown.localRotation = Quaternion.Euler(0f, 20f, 0f);
                Cube(crown, "Band", new Vector3(0f, 0.3f, 0f), new Vector3(1.6f, 0.6f, 1.6f), Gold);
                for (int k = 0; k < 4; k++)
                {
                    float x = k % 2 == 0 ? -0.7f : 0.7f, z = k < 2 ? -0.7f : 0.7f;
                    Cube(crown, "Spike", new Vector3(x, 0.85f, z), new Vector3(0.3f, 0.5f, 0.3f), Gold);
                }
                Cube(crown, "Gem", new Vector3(0f, 0.35f, -0.82f), new Vector3(0.3f, 0.3f, 0.06f), new Color(0.85f, 0.15f, 0.25f));
            }
        }

        private void Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Color color)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Cube);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos;
            q.transform.localScale = scale;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = scale.y < 0.05f ? ShadowCastingMode.Off : ShadowCastingMode.On;
            var b = new MaterialPropertyBlock();
            b.SetColor("_BaseColor", color);
            r.SetPropertyBlock(b);
        }
    }
}
