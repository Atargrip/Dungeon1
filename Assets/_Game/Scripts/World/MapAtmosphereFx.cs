using System.Collections.Generic;
using DungeonJam.Diorama;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Объём воздуха на основной карте: лёгкий стелющийся туман, блики у земли и наклонные солнечные лучи.
    // Ничего не настраивает в свете сам — читает RenderSettings (солнце, туман), которые выставляет
    // атмосфера карты (например DioramaAtmosphereDirector), и подстраивает цвет и силу эффектов:
    // где солнце слабое (пещера, ночь) — лучи и блики гаснут, туман берёт цвет тумана биома.
    // Эффекты живут в коробке вокруг точки, на которую смотрит камера, и едут вместе с ней.
    // На карте-диораме у каждого биома свой профиль: у Antigravity в деревне уже летает пыльца, в пещере —
    // споры и пещерный туман, в горах — снег, поэтому наши пылинки/лучи там приглушены или выключены.
    public class MapAtmosphereFx : MonoBehaviour
    {
        [System.Serializable]
        public class ZoneProfile
        {
            public string name;
            [Range(0f, 1f)] public float mist = 1f;
            [Range(0f, 1f)] public float glints = 1f;
            [Range(0f, 1f)] public float rays = 1f;
            [Range(0f, 1f)] public float motes = 1f;
            [Tooltip("Оттенок тумана поверх цвета тумана биома")] public Color mistTint = Color.white;

            public ZoneProfile(string name, float mist, float glints, float rays, float motes, Color tint)
            {
                this.name = name;
                this.mist = mist;
                this.glints = glints;
                this.rays = rays;
                this.motes = motes;
                mistTint = tint;
            }
        }

        [Header("Биомы карты-диорамы")]
        [Tooltip("Карта с зонами биомов. Пусто — ищется в сцене; нет карты — эффекты везде одинаковые")]
        public DioramaMapData map;
        [Tooltip("Профиль по индексу зоны карты: 0 деревня, 1 луг, 2 пещера, 3 горы")]
        public ZoneProfile[] profiles =
        {
            new ZoneProfile("Деревня", 0.6f, 1f, 1f, 0f, Color.white),
            new ZoneProfile("Луг", 1f, 1f, 1f, 1f, Color.white),
            new ZoneProfile("Пещера", 0f, 0f, 0f, 0f, Color.white),
            new ZoneProfile("Горы", 0.5f, 0.6f, 0.4f, 0f, new Color(0.85f, 0.92f, 1.05f)),
        };
        [Tooltip("За сколько секунд эффекты перетекают при смене биома")] public float blendTime = 1.5f;

        [Header("Материалы (FX_* из Rendering/Materials/Voxel)")]
        public Material mist;
        public Material glint;
        public Material ray;
        [Tooltip("Пиксель со сложением — пыльца в лучах")] public Material pixelAdd;

        [Header("Где")]
        [Tooltip("За кем следовать. Пусто — точка на земле в центре экрана главной камеры")]
        public Transform target;
        [Tooltip("Высота земли для поиска точки под камерой, если нет коллайдеров")] public float groundHeight;
        [Tooltip("Размер области эффектов вокруг цели (X, Z)")] public Vector2 area = new Vector2(40f, 32f);

        [Header("Туман")]
        public bool mistOn = true;
        [Range(0f, 3f)] public float mistDensity = 1.5f;
        [Range(0f, 1f)] public float mistOpacity = 0.3f;
        public Vector2 mistSize = new Vector2(7f, 14f);
        public Vector2 mistHeight = new Vector2(0.5f, 5f);
        public Vector3 wind = new Vector3(0.35f, 0f, 0.12f);

        [Header("Блики")]
        public bool glintsOn = true;
        [Range(0f, 3f)] public float glintDensity = 2.2f;

        [Header("Солнечные лучи")]
        public bool raysOn = true;
        [Range(0, 24)] public int rayCount = 9;
        [Range(0f, 2f)] public float rayStrength = 0.6f;
        public Vector2 rayLength = new Vector2(26f, 40f);
        public Vector2 rayWidth = new Vector2(1.8f, 4.5f);
        public Vector2 rayLife = new Vector2(7f, 13f);
        [Tooltip("Пыльца, медленно плывущая в лучах")] public bool motes = true;

        [Tooltip("Ниже этой силы солнца лучи и блики гаснут полностью")] public float minSun = 0.45f;

        private ParticleSystem mistPs, glintPs, motePs;
        private readonly List<Ray> rays = new List<Ray>();
        private MaterialPropertyBlock mpb;
        private Vector3 focus;
        private float sunK, nextTint, nextZone;
        private Color sunColor = Color.white;
        // Текущие (сглаженные) и целевые множители биома.
        private float mistK = 1f, glintK = 1f, rayK = 1f, moteK = 1f;
        private float mistGoal = 1f, glintGoal = 1f, rayGoal = 1f, moteGoal = 1f;
        private Color tintK = Color.white, tintGoal = Color.white;
        private float[] weights;
        private Color mistBase = Color.white, glintBase = Color.white, moteBase = Color.white;
        private MaterialPropertyBlock fadeBlock;

        /// <summary>Текущие множители биома (туман, блики, лучи, пылинки) — для отладки.</summary>
        public Vector4 ZoneFactors => new Vector4(mistK, glintK, rayK, moteK);

        private class Ray
        {
            public MeshRenderer r;
            public Vector3 ground;
            public float age, life, width, length, peak;
        }

        private void Start()
        {
            mpb = new MaterialPropertyBlock();
            fadeBlock = new MaterialPropertyBlock();
            if (map == null) map = FindFirstObjectByType<DioramaMapData>();
            focus = FindFocus();
            ReadZone();
            mistK = mistGoal; glintK = glintGoal; rayK = rayGoal; moteK = moteGoal; tintK = tintGoal;
            ReadSun();
            if (mistOn && mist != null) mistPs = BuildMist();
            if (glintsOn && glint != null) glintPs = BuildGlints();
            if (raysOn && ray != null)
            {
                for (int i = 0; i < rayCount; i++)
                {
                    var rr = NewRay();
                    Respawn(rr);
                    rr.age = Random.value * rr.life; // не все лучи рождаются разом
                }
                if (motes && pixelAdd != null) motePs = BuildMotes();
            }
            if (mist != null) mistBase = BaseColor(mist);
            if (glint != null) glintBase = BaseColor(glint);
            if (pixelAdd != null) moteBase = BaseColor(pixelAdd);
            Tint();
            Fade();
            MoveVolumes();
            Prewarm(mistPs, 12f);
            Prewarm(glintPs, 2f);
            Prewarm(motePs, 8f);
        }

        private void LateUpdate()
        {
            focus = Vector3.Lerp(focus, FindFocus(), 1f - Mathf.Exp(-3f * Time.deltaTime));
            if (Time.time >= nextZone)
            {
                nextZone = Time.time + 0.25f;
                ReadZone();
            }
            float step = Time.deltaTime / Mathf.Max(0.05f, blendTime);
            mistK = Mathf.MoveTowards(mistK, mistGoal, step);
            glintK = Mathf.MoveTowards(glintK, glintGoal, step);
            rayK = Mathf.MoveTowards(rayK, rayGoal, step);
            moteK = Mathf.MoveTowards(moteK, moteGoal, step);
            tintK = Color.Lerp(tintK, tintGoal, step * 2f);
            if (Time.time >= nextTint)
            {
                nextTint = Time.time + 0.25f;
                ReadSun();
                Tint();
            }
            Fade();
            MoveVolumes();
            UpdateRays();
        }

        // ---------------------------------------------------------------- биом
        /// <summary>Смесь профилей по весам зон карты в точке, куда смотрит камера.</summary>
        private void ReadZone()
        {
            if (map == null || map.zones == null || map.zones.Count == 0 || profiles == null || profiles.Length == 0) return;
            if (weights == null || weights.Length != map.zones.Count) weights = new float[map.zones.Count];
            map.EvaluateWeights(focus, weights);
            float m = 0f, g = 0f, r = 0f, o = 0f, sum = 0f;
            Color tint = Color.black;
            for (int i = 0; i < weights.Length; i++)
            {
                var p = profiles[Mathf.Min(i, profiles.Length - 1)];
                float w = weights[i];
                m += p.mist * w; g += p.glints * w; r += p.rays * w; o += p.motes * w;
                tint += p.mistTint * w;
                sum += w;
            }
            if (sum <= 0f) return;
            mistGoal = m / sum; glintGoal = g / sum; rayGoal = r / sum; moteGoal = o / sum;
            tintGoal = tint / sum;
        }

        private static Color BaseColor(Material m) => m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;

        /// <summary>Гасит уже летящие частицы сразу (а не через их время жизни) — альфа материала через блок свойств.</summary>
        private void Fade()
        {
            FadeRenderer(mistPs, mistBase, mistK);
            FadeRenderer(glintPs, glintBase, Mathf.Min(1f, glintK * 1.5f));
            FadeRenderer(motePs, moteBase, Mathf.Min(1f, moteK * 1.5f));
        }

        private void FadeRenderer(ParticleSystem ps, Color baseColor, float k)
        {
            if (ps == null) return;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            bool on = k > 0.01f;
            if (r.enabled != on) r.enabled = on;
            if (!on) return;
            fadeBlock.SetColor("_BaseColor", new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * k));
            r.SetPropertyBlock(fadeBlock);
        }

        // ---------------------------------------------------------------- где и какой свет
        private Vector3 FindFocus()
        {
            if (target != null) return target.position;
            var cam = Camera.main;
            if (cam == null) return transform.position;
            var r = new UnityEngine.Ray(cam.transform.position, cam.transform.forward);
            if (Physics.Raycast(r, out var hit, 500f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            var plane = new Plane(Vector3.up, new Vector3(0f, groundHeight, 0f));
            return plane.Raycast(r, out float d) ? r.GetPoint(d) : cam.transform.position + cam.transform.forward * 30f;
        }

        private Vector3 SunDir
        {
            get
            {
                var sun = RenderSettings.sun;
                var d = sun != null ? sun.transform.forward : new Vector3(-0.4f, -0.8f, 0.45f);
                if (d.y > -0.15f) d.y = -0.15f; // луч всегда хоть немного падает сверху
                return d.normalized;
            }
        }

        private void ReadSun()
        {
            var sun = RenderSettings.sun;
            float intensity = sun != null && sun.isActiveAndEnabled ? sun.intensity : 0f;
            sunColor = sun != null ? sun.color : Color.white;
            float elevation = Mathf.Clamp01(-SunDir.y * 1.4f);
            sunK = Mathf.Clamp01((intensity - minSun) / Mathf.Max(0.05f, 1.3f - minSun)) * Mathf.Lerp(0.5f, 1f, elevation);
        }

        private Color MistColor()
        {
            var fog = RenderSettings.fog ? RenderSettings.fogColor : new Color(0.75f, 0.8f, 0.85f);
            // Чуть светлее тумана и с оттенком солнца — дымка «светится» на свету.
            var c = Color.Lerp(fog, Color.white, 0.35f);
            c = Color.Lerp(c, c * sunColor, 0.3f * sunK);
            c *= tintK;
            c.a = mistOpacity;
            return c;
        }

        private void Tint()
        {
            if (mistPs != null)
            {
                var m = mistPs.main;
                m.startColor = MistColor();
                var e = mistPs.emission;
                e.rateOverTime = 9f * mistDensity * AreaK * mistGoal;
            }
            if (glintPs != null)
            {
                var e = glintPs.emission;
                e.rateOverTime = 14f * glintDensity * sunK * AreaK * glintGoal;
                var m = glintPs.main;
                m.startColor = (Color.Lerp(Color.white, sunColor, 0.5f) * 3.6f).WithAlpha(1f);
            }
            if (motePs != null)
            {
                var e = motePs.emission;
                e.rateOverTime = 10f * sunK * AreaK * moteGoal;
                var m = motePs.main;
                m.startColor = (sunColor * 2f).WithAlpha(0.8f);
            }
        }

        private float AreaK => area.x * area.y / (80f * 60f);

        private void MoveVolumes()
        {
            Place(mistPs, mistHeight.x + (mistHeight.y - mistHeight.x) * 0.5f, mistHeight.y - mistHeight.x);
            Place(glintPs, 0.4f, 1.6f);
            Place(motePs, 4f, 7f);
        }

        private void Place(ParticleSystem ps, float y, float h)
        {
            if (ps == null) return;
            ps.transform.position = new Vector3(focus.x, focus.y + y, focus.z);
            var sh = ps.shape;
            sh.scale = new Vector3(area.x, h, area.y);
        }

        // ---------------------------------------------------------------- туман
        private ParticleSystem BuildMist()
        {
            var ps = System("Fx_GroundMist", mist, 260);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
            m.startSize = new ParticleSystem.MinMaxCurve(mistSize.x, mistSize.y);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = MistColor();
            var e = ps.emission;
            e.rateOverTime = 9f * mistDensity * AreaK;
            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(wind.x * 0.6f, wind.x * 1.4f);
            v.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.05f);
            v.z = new ParticleSystem.MinMaxCurve(wind.z * 0.6f, wind.z * 1.4f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.25f));
            FadeInOut(ps, 0.25f, 0.7f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 2f;
            ps.Play();
            return ps;
        }

        // ---------------------------------------------------------------- блики
        private ParticleSystem BuildGlints()
        {
            var ps = System("Fx_Glints", glint, 120);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.95f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 0.5f);
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            var pulse = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f));
            sz.size = new ParticleSystem.MinMaxCurve(1f, pulse);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            ps.Play();
            return ps;
        }

        private ParticleSystem BuildMotes()
        {
            var ps = System("Fx_Motes", pixelAdd, 160);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(7f, 12f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            var n = ps.noise;
            n.enabled = true;
            n.strength = 0.3f;
            n.frequency = 0.25f;
            n.scrollSpeed = 0.1f;
            FadeInOut(ps, 0.2f, 0.8f);
            ps.Play();
            return ps;
        }

        // ---------------------------------------------------------------- лучи
        private Ray NewRay()
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Fx_SunRay";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = ray;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var rr = new Ray { r = r };
            rays.Add(rr);
            return rr;
        }

        private void Respawn(Ray rr)
        {
            rr.age = 0f;
            rr.life = Random.Range(rayLife.x, rayLife.y);
            rr.width = Random.Range(rayWidth.x, rayWidth.y);
            rr.length = Random.Range(rayLength.x, rayLength.y);
            rr.peak = Random.Range(0.55f, 1f);
            // Чуть дальше от центра кадра — чтобы лучи не перекрывали героя.
            var off = new Vector2(Random.Range(-0.35f, 0.35f) * area.x, Random.Range(-0.35f, 0.35f) * area.y);
            rr.ground = new Vector3(focus.x + off.x, focus.y, focus.z + off.y);
        }

        private void UpdateRays()
        {
            if (rays.Count == 0) return;
            var cam = Camera.main;
            var dir = SunDir;
            Vector3 up = -dir;
            var tint = Color.Lerp(Color.white, sunColor, 0.6f);
            float hx = area.x * 0.6f, hz = area.y * 0.6f;
            foreach (var rr in rays)
            {
                rr.age += Time.deltaTime;
                // Луч ушёл далеко от камеры или догорел — рождается заново рядом.
                if (rr.age >= rr.life || Mathf.Abs(rr.ground.x - focus.x) > hx || Mathf.Abs(rr.ground.z - focus.z) > hz) Respawn(rr);
                float t = rr.age / rr.life;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Min(t / 0.3f, (1f - t) / 0.3f)) * rr.peak * rayStrength * sunK * rayK;
                bool on = a > 0.003f;
                if (rr.r.enabled != on) rr.r.enabled = on;
                if (!on) continue;
                var tr = rr.r.transform;
                tr.position = rr.ground + up * (rr.length * 0.5f);
                // Полоса повёрнута вдоль луча и развёрнута к камере вокруг своей оси.
                Vector3 view = cam != null ? tr.position - cam.transform.position : Vector3.forward;
                Vector3 fwd = Vector3.ProjectOnPlane(view, up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.Cross(up, Vector3.right);
                tr.rotation = Quaternion.LookRotation(fwd, up);
                tr.localScale = new Vector3(rr.width, rr.length, 1f);
                mpb.SetColor("_BaseColor", (tint * a).WithAlpha(a));
                rr.r.SetPropertyBlock(mpb);
            }
        }

        // ---------------------------------------------------------------- частицы
        private ParticleSystem System(string name, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startSpeed = 0f;
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static void FadeInOut(ParticleSystem ps, float inT, float outT)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inT), new GradientAlphaKey(1f, outT), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        private static void Prewarm(ParticleSystem ps, float seconds)
        {
            if (ps == null) return;
            ps.Simulate(seconds, true, true);
            ps.Play();
        }
    }

    internal static class ColorExt
    {
        public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
