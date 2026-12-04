using UnityEngine;

namespace DungeonJam
{
    // Пиксельные частицы-кубики: четыре постоянные ParticleSystem на сцену (светящиеся / парящие / твёрдые обломки / дым),
    // эффекты только вызывают Emit — новых объектов на каждый удар не создаётся.
    // Glow и Float — HDR-материал частиц (светятся через Bloom), Solid и Smoke — обычный цвет (обломки, дым, конфетти).
    public static class PixelFx
    {
        public enum Kind { Glow, Float, Solid, Smoke }

        private static ParticleSystem[] systems;
        private static GameObject root;
        private static Material solidMat;

        private static ParticleSystem Sys(Kind k)
        {
            if (root == null || systems == null) Build();
            return systems[(int)k];
        }

        private static void Build()
        {
            root = new GameObject("[PixelFx]");
            systems = new ParticleSystem[4];
            var gm = GameManager.Instance;
            Material src = gm != null && gm.theme != null ? gm.theme.particleMaterial : null;
            if (src == null) src = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            // Свой белый материал: яркость (HDR) задаёт цвет кубика, а не материал (иначе всё пересвечено в белое).
            if (solidMat == null)
            {
                solidMat = new Material(src) { name = "PixelFx" };
                solidMat.SetColor("_BaseColor", Color.white);
            }
            var glow = solidMat;
            systems[(int)Kind.Glow] = Make("Glow", glow, 1.6f, 0f);
            systems[(int)Kind.Float] = Make("Float", glow, -0.25f, 1.8f);
            systems[(int)Kind.Solid] = Make("Solid", solidMat, 2.2f, 0.3f);
            systems[(int)Kind.Smoke] = Make("Smoke", solidMat, -0.12f, 2.2f);
        }

        private static ParticleSystem Make(string name, Material mat, float gravity, float drag)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; // система всегда «играет» (иначе через duration останавливается и выпущенные кубики не рисуются)
            main.duration = 10f;
            main.playOnAwake = false;
            main.maxParticles = 3000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startRotation3D = true;
            main.scalingMode = ParticleSystemScalingMode.Local;
            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.65f, 0.9f), new Keyframe(1f, 0f)));
            if (drag > 0f)
            {
                var lv = ps.limitVelocityOverLifetime;
                lv.enabled = true;
                lv.limit = 100f;
                lv.drag = drag;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>Один кубик.</summary>
        public static void Emit(Kind k, Vector3 pos, Vector3 vel, Color c, float size, float life)
        {
            if (!Application.isPlaying) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startColor = c,
                startSize = size,
                startLifetime = life,
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                angularVelocity3D = Random.insideUnitSphere * 400f,
                applyShapeToPosition = false
            };
            var ps = Sys(k);
            if (!ps.isPlaying) ps.Play();
            ps.Emit(ep, 1);
        }

        /// <summary>Разлёт кубиков во все стороны (с подбросом вверх).</summary>
        public static void Burst(Vector3 pos, Color c, int n, float speed, float size = 0.13f, float up = 0.6f,
            Kind k = Kind.Glow, float life = 0.55f, float spread = 0.15f)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y) * 0.6f + up * 0.4f;
                Emit(k, pos + Random.insideUnitSphere * spread, d.normalized * speed * Random.Range(0.45f, 1f),
                    Vary(c, 0.15f), size * Random.Range(0.6f, 1.3f), life * Random.Range(0.6f, 1.2f));
            }
        }

        /// <summary>Разлёт конусом по направлению (щепки от попадания, искры удара).</summary>
        public static void Cone(Vector3 pos, Vector3 dir, float angle, Color c, int n, float speed, float size = 0.11f,
            Kind k = Kind.Glow, float life = 0.45f)
        {
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.up;
            dir.Normalize();
            for (int i = 0; i < n; i++)
            {
                var d = Quaternion.AngleAxis(Random.Range(-angle, angle), Random.onUnitSphere) * dir;
                Emit(k, pos, (d + Vector3.up * 0.3f).normalized * speed * Random.Range(0.5f, 1f), Vary(c, 0.15f),
                    size * Random.Range(0.6f, 1.3f), life * Random.Range(0.7f, 1.2f));
            }
        }

        /// <summary>Поднимающиеся кубики в круге (угольки, искорки, пыльца).</summary>
        public static void Rise(Vector3 pos, Color c, int n, float radius, float speed = 1.6f, float size = 0.1f,
            Kind k = Kind.Float, float life = 1.1f)
        {
            for (int i = 0; i < n; i++)
            {
                var o = Random.insideUnitCircle * radius;
                Emit(k, pos + new Vector3(o.x, Random.Range(0f, 0.4f), o.y),
                    new Vector3(Random.Range(-0.3f, 0.3f), speed * Random.Range(0.6f, 1.2f), Random.Range(-0.3f, 0.3f)),
                    Vary(c, 0.2f), size * Random.Range(0.6f, 1.3f), life * Random.Range(0.7f, 1.3f));
            }
        }

        /// <summary>Кубики по окружности, разлетаются наружу и вверх (огненное кольцо, ударная волна).</summary>
        public static void RingBurst(Vector3 center, float radius, Color c, int n, float up = 2f, float outward = 2f,
            float size = 0.16f, Kind k = Kind.Glow, float life = 0.6f)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value * 0.6f) / n * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Emit(k, center + d * radius + Vector3.up * 0.15f, d * outward * Random.Range(0.5f, 1f) + Vector3.up * up * Random.Range(0.5f, 1.2f),
                    Vary(c, 0.2f), size * Random.Range(0.7f, 1.3f), life * Random.Range(0.7f, 1.2f));
            }
        }

        /// <summary>Тёмный дым кубиками.</summary>
        public static void Smoke(Vector3 pos, int n, float size = 0.35f, Color? color = null, float radius = 0.4f)
        {
            Color c = color ?? new Color(0.4f, 0.38f, 0.37f);
            for (int i = 0; i < n; i++)
                Emit(Kind.Smoke, pos + Random.insideUnitSphere * radius,
                    new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.6f, 1.8f), Random.Range(-0.8f, 0.8f)),
                    Vary(c, 0.08f), size * Random.Range(0.6f, 1.4f), Random.Range(0.8f, 1.5f));
        }

        /// <summary>Воксельные обломки (смерть врага, разбитый кубик): твёрдые, падают и подскакивают.</summary>
        public static void Chunks(Vector3 pos, Color[] palette, int n, float speed, float size = 0.18f, float spread = 0.5f)
        {
            if (palette == null || palette.Length == 0) palette = new[] { new Color(0.6f, 0.55f, 0.5f) };
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y) + 0.4f;
                Emit(Kind.Solid, pos + Random.insideUnitSphere * spread, d.normalized * speed * Random.Range(0.4f, 1f),
                    Vary(palette[Random.Range(0, palette.Length)], 0.08f), size * Random.Range(0.6f, 1.4f), Random.Range(0.8f, 1.4f));
            }
        }

        private static readonly Color[] ConfettiColors =
        {
            new Color(1f, 0.82f, 0.25f), new Color(1f, 0.95f, 0.6f), new Color(0.95f, 0.45f, 0.3f),
            new Color(0.5f, 0.85f, 1f), new Color(0.6f, 1f, 0.55f), new Color(1f, 0.6f, 0.9f)
        };

        /// <summary>Праздничное конфетти: золото и цветные кубики фонтаном.</summary>
        public static void Confetti(Vector3 pos, int n = 50, float power = 6f)
        {
            for (int i = 0; i < n; i++)
            {
                var o = Random.insideUnitCircle * 0.6f;
                var v = new Vector3(o.x * 3f, Random.Range(0.7f, 1f) * power, o.y * 3f);
                bool gold = i % 2 == 0;
                Emit(gold ? Kind.Glow : Kind.Solid, pos + new Vector3(o.x, 0f, o.y) * 0.4f, v,
                    gold ? new Color(2.4f, 1.7f, 0.4f) : ConfettiColors[Random.Range(0, ConfettiColors.Length)],
                    Random.Range(0.07f, 0.15f), Random.Range(1.2f, 1.9f));
            }
        }

        /// <summary>Зелёные «плюсики» лечения: каждый — 5 кубиков, летят вверх вместе.</summary>
        public static void Pluses(Vector3 pos, Color c, int n, float radius = 0.6f)
        {
            var cam = Camera.main;
            Vector3 right = cam != null ? CombatUtil.Flat(cam.transform.right).normalized : Vector3.right;
            float s = 0.11f;
            for (int i = 0; i < n; i++)
            {
                var o = Random.insideUnitCircle * radius;
                Vector3 p = pos + new Vector3(o.x, Random.Range(0f, 0.6f), o.y);
                var v = new Vector3(0f, Random.Range(1.2f, 1.9f), 0f);
                float life = Random.Range(0.9f, 1.3f);
                Emit(Kind.Float, p, v, c, s, life);
                Emit(Kind.Float, p + right * s, v, c, s, life);
                Emit(Kind.Float, p - right * s, v, c, s, life);
                Emit(Kind.Float, p + Vector3.up * s, v, c, s, life);
                Emit(Kind.Float, p - Vector3.up * s, v, c, s, life);
            }
        }

        /// <summary>Ноты: головка + штиль из кубиков, разлетаются вверх.</summary>
        public static void Notes(Vector3 pos, int n, float radius = 1f)
        {
            var cam = Camera.main;
            Vector3 right = cam != null ? CombatUtil.Flat(cam.transform.right).normalized : Vector3.right;
            for (int i = 0; i < n; i++)
            {
                var o = Random.insideUnitCircle.normalized * radius;
                Vector3 p = pos + new Vector3(o.x, Random.Range(0.2f, 0.8f), o.y);
                var v = new Vector3(o.x * 0.8f, Random.Range(1.1f, 1.8f), o.y * 0.8f);
                var c = ConfettiColors[Random.Range(0, ConfettiColors.Length)] * 2f;
                float life = Random.Range(1f, 1.4f), s = 0.09f;
                Emit(Kind.Float, p, v, c, s * 1.6f, life);                          // головка
                Emit(Kind.Float, p + right * s + Vector3.up * s * 1.5f, v, c, s, life); // штиль
                Emit(Kind.Float, p + right * s + Vector3.up * s * 2.6f, v, c, s, life);
                Emit(Kind.Float, p + right * s * 2f + Vector3.up * s * 3f, v, c, s, life); // флажок
            }
        }

        /// <summary>Короткая вспышка света (точечный источник гаснет за duration).</summary>
        public static void Flash(Vector3 pos, Color c, float intensity = 6f, float range = 6f, float duration = 0.15f)
        {
            if (!Application.isPlaying) return;
            var go = new GameObject("VFX_Flash");
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            go.AddComponent<LightFade>().Init(intensity, duration);
        }

        /// <summary>Цвета модели для обломков (до 4 основных цветов материалов).</summary>
        public static Color[] PaletteOf(GameObject go)
        {
            var list = new System.Collections.Generic.List<Color>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.color : Color.gray;
                    // У воксельных моделей цвет — в текстуре, а тинт белый: берём средний цвет текстуры.
                    var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    if (tex != null) c *= TexColor(tex);
                    if (c.maxColorComponent > 1.2f) continue; // светящиеся детали — пропускаем
                    c.a = 1f;
                    if (!list.Contains(c)) list.Add(c);
                    if (list.Count >= 4) return list.ToArray();
                }
            }
            return list.ToArray();
        }

        private static readonly System.Collections.Generic.Dictionary<Texture, Color> texColors = new System.Collections.Generic.Dictionary<Texture, Color>();

        /// <summary>Примерный цвет текстуры (работает и с нечитаемыми: уменьшаем на GPU до 2×2).</summary>
        private static Color TexColor(Texture tex)
        {
            if (texColors.TryGetValue(tex, out var c)) return c;
            var rt = RenderTexture.GetTemporary(2, 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, 2, 2), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels();
            Object.Destroy(t);
            c = Color.black;
            foreach (var p in px) c += p;
            c /= px.Length;
            c.a = 1f;
            texColors[tex] = c;
            return c;
        }

        private static Color Vary(Color c, float amount)
        {
            float k = 1f + Random.Range(-amount, amount);
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }
    }

    public class LightFade : MonoBehaviour
    {
        private Light l;
        private float start, duration, t;

        public void Init(float intensity, float d)
        {
            l = GetComponent<Light>();
            start = intensity;
            duration = Mathf.Max(0.02f, d);
        }

        private void Update()
        {
            t += Time.unscaledDeltaTime / duration;
            if (l != null) l.intensity = start * (1f - t) * (1f - t);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
