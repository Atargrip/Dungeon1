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

        public static void Slash(Vector3 pos, Vector3 dir, float range, Color hdrColor)
        {
            var go = Burst(pos + dir * range * 0.55f, range * 0.25f, range * 0.55f, hdrColor, 0.12f, PrimitiveType.Cylinder, 0.01f);
            go.transform.rotation = Quaternion.LookRotation(dir);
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
