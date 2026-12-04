using UnityEngine;

namespace DungeonJam
{
    // Простые эффекты из примитивов с HDR-цветом (дают Bloom). Замените на ParticleSystem при желании.
    public static class VFX
    {
        private static Material fallback;

        public static Material CreateMaterial(Color hdrColor)
        {
            var gm = GameManager.Instance;
            Material template = gm != null && gm.theme != null ? gm.theme.vfxMaterial : null;
            if (template == null)
            {
                if (fallback == null) fallback = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                template = fallback;
            }
            var m = new Material(template);
            m.SetColor("_BaseColor", hdrColor);
            return m;
        }

        /// <summary>Расширяющаяся и гаснущая сфера/диск.</summary>
        public static GameObject Burst(Vector3 pos, float startRadius, float endRadius, Color hdrColor, float duration,
            PrimitiveType shape = PrimitiveType.Sphere, float heightScale = 1f)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = "VFX";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = pos;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = CreateMaterial(hdrColor);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<TimedVFX>().Init(startRadius * 2f, endRadius * 2f, heightScale, hdrColor, duration);
            return go;
        }

        public static void Ring(Vector3 pos, float radius, Color hdrColor, float duration = 0.35f)
        {
            Burst(pos + Vector3.up * 0.08f, radius * 0.3f, radius, hdrColor, duration, PrimitiveType.Cylinder, 0.01f);
        }

        /// <summary>Тонкий светящийся луч между двумя точками (молния).</summary>
        public static void Beam(Vector3 from, Vector3 to, Color hdrColor, float duration)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "VFX_Beam";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            Vector3 d = to - from;
            if (d.sqrMagnitude < 0.0001f) d = Vector3.forward * 0.01f;
            go.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(d));
            go.transform.localScale = new Vector3(0.09f, 0.09f, d.magnitude);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = CreateMaterial(hdrColor);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<FadeAndDie>().Init(hdrColor, duration);
        }

        /// <summary>Удар ближнего боя: светящийся «месяц» по дуге удара (стрелка разворачивается и истончается).</summary>
        public static void Slash(Vector3 pos, Vector3 dir, float range, Color hdrColor, float arcDeg = 120f)
        {
            dir = CombatUtil.Flat(dir);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            var go = new GameObject("VFX_Slash");
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir.normalized));
            go.AddComponent<SlashArc>().Init(range, Mathf.Clamp(arcDeg, 40f, 300f), hdrColor * 1.6f, 0.16f);
            PixelFx.Cone(pos + dir.normalized * range * 0.7f, dir, 40f, hdrColor * 1.5f, 5, 3.5f, 0.07f, PixelFx.Kind.Glow, 0.25f);
        }

        /// <summary>Тёмная подпалина на земле: медленно сжимается.</summary>
        public static void Scorch(Vector3 pos, float radius, float duration)
        {
            Burst(pos, radius, radius * 0.2f, new Color(0.16f, 0.11f, 0.07f), duration, PrimitiveType.Cylinder, 0.004f);
        }
    }

    // Дуга удара: меш-полумесяц, раскрывается за первые 35% времени, потом истончается до нуля.
    public class SlashArc : MonoBehaviour
    {
        private const int Segs = 16;
        private Mesh mesh;
        private Material mat;
        private float range, arc, duration, t;
        private readonly Vector3[] v = new Vector3[(Segs + 1) * 2];

        public void Init(float r, float arcDeg, Color hdr, float d)
        {
            range = r;
            arc = arcDeg;
            duration = d;
            mesh = new Mesh { name = "Slash" };
            var tris = new int[Segs * 12];
            for (int i = 0; i < Segs; i++)
            {
                int a = i * 2, k = i * 12;
                tris[k] = a; tris[k + 1] = a + 2; tris[k + 2] = a + 1;
                tris[k + 3] = a + 1; tris[k + 4] = a + 2; tris[k + 5] = a + 3;
                tris[k + 6] = a; tris[k + 7] = a + 1; tris[k + 8] = a + 2;
                tris[k + 9] = a + 1; tris[k + 10] = a + 3; tris[k + 11] = a + 2;
            }
            Fill(0f);
            mesh.triangles = tris;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mat = VFX.CreateMaterial(hdr);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Fill(float k)
        {
            float reveal = Mathf.Clamp01(k / 0.35f);
            float thin = 1f - Mathf.Clamp01((k - 0.35f) / 0.65f);
            float from = -arc * 0.5f, to = from + arc * reveal;
            for (int i = 0; i <= Segs; i++)
            {
                float u = i / (float)Segs;
                float a = Mathf.Lerp(from, to, u) * Mathf.Deg2Rad;
                // Толще к «голове» удара, острые кончики.
                float w = Mathf.Sin(u * Mathf.PI) * (0.25f + 0.75f * u) * range * 0.32f * thin;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v[i * 2] = d * (range - w) + Vector3.up * 0.02f * u;
                v[i * 2 + 1] = d * range + Vector3.up * 0.02f * u;
            }
            mesh.vertices = v;
            mesh.RecalculateBounds();
        }

        private void Update()
        {
            t += Time.deltaTime / duration;
            Fill(Mathf.Clamp01(t));
            if (t >= 1f) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
            if (mesh != null) Destroy(mesh);
        }
    }

    // Гаснет по цвету без изменения размера, затем удаляется.
    public class FadeAndDie : MonoBehaviour
    {
        private Material mat;
        private Color color;
        private float duration, t;

        public void Init(Color c, float d)
        {
            color = c;
            duration = Mathf.Max(0.01f, d);
            mat = GetComponent<MeshRenderer>().sharedMaterial;
        }

        private void Update()
        {
            t += Time.deltaTime / duration;
            if (mat != null) mat.SetColor("_BaseColor", Color.Lerp(color, Color.black, t));
            if (t >= 1f) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    public class TimedVFX : MonoBehaviour
    {
        private float startSize, endSize, heightScale, duration, t;
        private Color color;
        private Material mat;

        public void Init(float startSize, float endSize, float heightScale, Color color, float duration)
        {
            this.startSize = startSize;
            this.endSize = endSize;
            this.heightScale = heightScale;
            this.color = color;
            this.duration = Mathf.Max(0.01f, duration);
            mat = GetComponent<MeshRenderer>().sharedMaterial;
            Apply(0f);
        }

        private void Update()
        {
            t += Time.deltaTime / duration;
            Apply(t);
            if (t >= 1f) Destroy(gameObject);
        }

        private void Apply(float k)
        {
            float s = Mathf.Lerp(startSize, endSize, 1f - (1f - k) * (1f - k));
            transform.localScale = new Vector3(s, s * heightScale, s);
            if (mat != null) mat.SetColor("_BaseColor", Color.Lerp(color, Color.black, k));
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }
}
