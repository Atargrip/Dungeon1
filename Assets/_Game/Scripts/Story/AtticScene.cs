using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Чердак отцовского дома (главное меню, пролог и эпилог «Диорамы судьбы»). Стоит в сцене игры в стороне от карты.
    // Модель строит редактор (VoxelModels.Attic); здесь — точки для катсцен, крышки сундука и люка, свеча,
    // погода за окном: солнце с лучом и пылью (меню, эпилог) или дождь с молниями (пролог).
    public class AtticScene : MonoBehaviour
    {
        public static AtticScene Instance { get; private set; }

        public Transform heroSpot;
        public Transform diceSpot;
        public Transform focus;
        public Transform chestLid;
        public Transform chestGlow;
        public Light candleLight;
        public Light windowLight;
        public Transform rainArea;

        [Header("Люк")]
        public Transform hatchLid;
        public Transform hatchBottom;
        public Transform hatchTop;

        [Header("Солнце")]
        [Tooltip("Центр окна; forward — направление луча, scale.x/y — ширина и высота окна")]
        public Transform sunWindow;
        public Transform menuFocus;
        public Renderer glass;
        public Material rayMaterial;
        public Material dustMaterial;

        private static readonly Color SunLight = new Color(1f, 0.83f, 0.58f);
        private static readonly Color StormLight = new Color(0.55f, 0.7f, 1f);
        private static readonly Color SunGlass = new Color(2.2f, 1.6f, 0.75f);
        private static readonly Color StormGlass = new Color(0.35f, 0.5f, 0.95f);

        private float candleBase, windowBase;
        private float nextThunder;
        private ParticleSystem rain, dust;
        private Light sunSpot;
        private readonly List<(Renderer r, float phase, float width)> rays = new List<(Renderer, float, float)>();
        private MaterialPropertyBlock mpb;
        private Coroutine weatherRoutine;

        /// <summary>0 — гроза, 1 — солнце.</summary>
        public float Sun { get; private set; }

        public Vector3 HeroPosition => heroSpot != null ? heroSpot.position : transform.position;
        public Quaternion HeroRotation => heroSpot != null ? heroSpot.rotation : transform.rotation;
        public Vector3 DicePosition => diceSpot != null ? diceSpot.position : transform.position + Vector3.up;
        public Vector3 Focus => focus != null ? focus.position : transform.position;
        public Vector3 MenuFocus => menuFocus != null ? menuFocus.position : Focus;
        public Vector3 HatchBottom => hatchBottom != null ? hatchBottom.position : HeroPosition;
        public Vector3 HatchTop => hatchTop != null ? hatchTop.position : HeroPosition;
        /// <summary>Кадр подъёма из люка: между люком и столом, ближе к люку.</summary>
        public Vector3 HatchFocus => Vector3.Lerp(HatchTop, Focus, 0.3f) + Vector3.up * 0.4f;

        private void Awake()
        {
            Instance = this;
            mpb = new MaterialPropertyBlock();
            if (candleLight != null) candleBase = candleLight.intensity;
            if (windowLight != null) windowBase = windowLight.intensity;
            if (chestGlow != null) chestGlow.gameObject.SetActive(false);
            nextThunder = Time.time + Random.Range(3f, 6f);
            BuildRain();
            BuildSun();
            ApplyWeather(0f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (candleLight != null)
                candleLight.intensity = candleBase * Mathf.Lerp(1f, 0.3f, Sun) * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 6f, 0.3f));
            UpdateRays();
            if (windowLight == null || Sun > 0.05f) return;
            // Редкие вспышки молний за окном.
            if (Time.time >= nextThunder)
            {
                nextThunder = Time.time + Random.Range(5f, 11f);
                StartCoroutine(Lightning());
            }
        }

        // Своя атмосфера чердака поверх атмосферы карты (она пишет туман и фон каждый Update — мы позже, в LateUpdate):
        // вокруг комнаты-среза тёмная пустота, общее солнце приглушено — главный свет даёт окно.
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || (cam.transform.position - transform.position).sqrMagnitude > 90f * 90f) return;
            Color bg = Color.Lerp(new Color(0.035f, 0.04f, 0.06f), new Color(0.075f, 0.05f, 0.035f), Sun);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            RenderSettings.fog = false;
            Color amb = Color.Lerp(new Color(0.2f, 0.23f, 0.32f), new Color(0.36f, 0.29f, 0.22f), Sun);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = amb * 1.2f;
            RenderSettings.ambientEquatorColor = amb;
            RenderSettings.ambientGroundColor = amb * 0.5f;
            var gm = GameManager.Instance;
            var sun = gm != null && gm.mainLight != null ? gm.mainLight : RenderSettings.sun;
            if (sun != null)
            {
                sun.color = Color.Lerp(new Color(0.6f, 0.68f, 0.9f), new Color(1f, 0.86f, 0.68f), Sun);
                sun.intensity = Mathf.Lerp(0.25f, 0.45f, Sun);
            }
        }

        private IEnumerator Lightning()
        {
            for (int i = 0; i < 2; i++)
            {
                windowLight.intensity = windowBase * 6f;
                yield return new WaitForSecondsRealtime(0.06f);
                windowLight.intensity = windowBase;
                yield return new WaitForSecondsRealtime(0.09f);
            }
            if (Camera.main != null && Vector3.Distance(Camera.main.transform.position, transform.position) < 60f)
                AudioManager.PlayAt(SoundId.Thunder, transform.position, 0.35f, 0.9f);
        }

        // ---------------- Погода ----------------
        /// <summary>Сразу солнце (true) или гроза (false).</summary>
        public void SetSunny(bool sunny)
        {
            if (weatherRoutine != null) StopCoroutine(weatherRoutine);
            weatherRoutine = null;
            ApplyWeather(sunny ? 1f : 0f);
            AudioManager.SetBed(sunny ? SoundId.AmbMeadow : SoundId.AmbRain, sunny ? 0.22f : 0.8f, 0.5f);
            if (dust != null)
            {
                if (sunny && !dust.isPlaying) { dust.Simulate(8f, true, true); dust.Play(); }
                else if (!sunny) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        /// <summary>Плавная смена погоды: луч гаснет и набегают тучи (to = 0) или дождь стихает и выходит солнце (to = 1).</summary>
        public IEnumerator ChangeWeather(float to, float duration)
        {
            if (weatherRoutine != null) StopCoroutine(weatherRoutine);
            weatherRoutine = StartCoroutine(WeatherRoutine(to, duration));
            yield return weatherRoutine;
        }

        private IEnumerator WeatherRoutine(float to, float duration)
        {
            float from = Sun;
            AudioManager.SetBed(to > 0.5f ? SoundId.AmbMeadow : SoundId.AmbRain, to > 0.5f ? 0.22f : 0.8f, duration * 0.8f);
            if (to > 0.5f && dust != null && !dust.isPlaying) dust.Play();
            if (to < 0.5f && dust != null) dust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / Mathf.Max(0.05f, duration);
                ApplyWeather(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
            weatherRoutine = null;
        }

        private void ApplyWeather(float sun)
        {
            Sun = Mathf.Clamp01(sun);
            if (windowLight != null)
            {
                windowLight.color = Color.Lerp(StormLight, SunLight, Sun);
                windowBase = Mathf.Lerp(2f, 3.2f, Sun);
                windowLight.intensity = windowBase;
            }
            if (sunSpot != null)
            {
                sunSpot.intensity = 40f * Sun;
                sunSpot.enabled = Sun > 0.01f;
            }
            if (rain != null)
            {
                var em = rain.emission;
                em.rateOverTime = 260f * Mathf.Clamp01(1f - Sun * 1.4f);
            }
            if (glass != null)
            {
                Color c = Color.Lerp(StormGlass, SunGlass, Sun);
                glass.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", c);
                mpb.SetColor("_BaseColor", Color.Lerp(new Color(0.45f, 0.55f, 0.75f), new Color(1f, 0.9f, 0.65f), Sun));
                glass.SetPropertyBlock(mpb);
            }
        }

        // ---------------- Солнечный луч и пыль ----------------
        private void BuildSun()
        {
            if (sunWindow == null) return;
            Vector3 dir = sunWindow.forward;
            float w = sunWindow.lossyScale.x, h = sunWindow.lossyScale.y;
            // Длина луча — до пола (пол чердака на высоте корня).
            float len = Mathf.Max(1f, (sunWindow.position.y - transform.position.y) / Mathf.Max(0.2f, -dir.y));

            var spotGo = new GameObject("SunSpot");
            spotGo.transform.SetParent(transform, false);
            spotGo.transform.SetPositionAndRotation(sunWindow.position + dir * 0.25f, Quaternion.LookRotation(dir));
            sunSpot = spotGo.AddComponent<Light>();
            sunSpot.type = LightType.Spot;
            sunSpot.color = SunLight;
            sunSpot.range = len + 3f;
            sunSpot.spotAngle = 48f;
            sunSpot.innerSpotAngle = 22f;
            sunSpot.shadows = LightShadows.Soft;

            if (rayMaterial != null)
            {
                // Несколько полупрозрачных полос вдоль луча разной ширины — объём света.
                float[] widths = { 1f, 0.7f, 0.45f, 0.85f };
                float[] offsets = { 0f, -0.3f, 0.35f, 0.1f };
                for (int i = 0; i < widths.Length; i++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    q.name = "SunRay";
                    Destroy(q.GetComponent<Collider>());
                    q.transform.SetParent(transform, true);
                    Vector3 side = sunWindow.right * offsets[i] * w * 0.5f + sunWindow.up * offsets[(i + 1) % 4] * h * 0.4f;
                    q.transform.position = sunWindow.position + side + dir * (len * 0.5f);
                    q.transform.localScale = new Vector3(Mathf.Max(w, h) * widths[i], len * 1.1f, 1f);
                    var r = q.GetComponent<MeshRenderer>();
                    r.sharedMaterial = rayMaterial;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    rays.Add((r, i * 1.7f, widths[i]));
                }
            }

            if (dustMaterial != null)
            {
                // Пылинки кружат только внутри луча: коробка вдоль луча, медленный шум, мерцание.
                var go = new GameObject("SunDust");
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(sunWindow.position + dir * (len * 0.5f), Quaternion.LookRotation(dir, sunWindow.up));
                dust = go.AddComponent<ParticleSystem>();
                dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = dust.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 220;
                main.startSpeed = 0f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(2.2f, 1.7f, 0.95f, 0.9f), new Color(1.4f, 1.15f, 0.8f, 0.55f));
                main.gravityModifier = 0.002f;
                var sh = dust.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(w * 0.8f, h * 0.75f, len * 0.95f);
                var em = dust.emission;
                em.rateOverTime = 26f;
                var n = dust.noise;
                n.enabled = true;
                n.strength = 0.12f;
                n.frequency = 0.35f;
                n.scrollSpeed = 0.15f;
                var col = dust.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sz = dust.sizeOverLifetime;
                sz.enabled = true;
                var curve = new AnimationCurve();
                for (int k = 0; k <= 10; k++) curve.AddKey(k / 10f, k % 2 == 0 ? 0.55f : 1f); // мерцание
                sz.size = new ParticleSystem.MinMaxCurve(1f, curve);
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = dustMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private void UpdateRays()
        {
            if (rays.Count == 0 || sunWindow == null) return;
            var cam = Camera.main;
            Vector3 dir = sunWindow.forward;
            float t = Time.time;
            foreach (var (r, phase, width) in rays)
            {
                if (r == null) continue;
                r.enabled = Sun > 0.01f;
                if (!r.enabled) continue;
                // Полоса поворачивается вокруг оси луча к камере.
                if (cam != null)
                {
                    Vector3 nrm = Vector3.ProjectOnPlane(cam.transform.position - r.transform.position, dir);
                    if (nrm.sqrMagnitude > 0.01f) r.transform.rotation = Quaternion.LookRotation(-nrm, -dir);
                }
                float a = (0.2f + 0.05f * Mathf.Sin(t * 0.4f + phase) + 0.015f * Mathf.Sin(t * 1.3f + phase * 2f)) * Sun * (1.2f - width * 0.4f);
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", new Color(1f, 0.82f, 0.5f, Mathf.Max(0f, a)));
                r.SetPropertyBlock(mpb);
            }
        }

        // ---------------- Сундук ----------------
        /// <summary>Крышка откидывается, изнутри льётся тёплый свет.</summary>
        public IEnumerator OpenChest()
        {
            if (chestLid == null) yield break;
            AudioManager.PlayAt(SoundId.ChestOpen, chestLid.position, 0.8f);
            Quaternion from = chestLid.localRotation;
            // Крышка лежит от петли (задняя кромка) вперёд, к −Z: +X-поворот поднимает её передний край вверх и назад.
            Quaternion to = from * Quaternion.Euler(105f, 0f, 0f);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.8f;
                chestLid.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            if (chestGlow != null) chestGlow.gameObject.SetActive(true);
            Vector3 p = chestLid.position + Vector3.up * 0.2f;
            Juice.Sparks(p, new Color(1f, 0.85f, 0.45f), 24, 3f);
            VFX.Burst(p, 0.1f, 0.9f, new Color(3f, 2.2f, 0.8f), 0.4f);
        }

        /// <summary>Сундук закрыт (эпилог начинается заново).</summary>
        public void ResetChest()
        {
            if (chestLid != null) chestLid.localRotation = Quaternion.identity;
            if (chestGlow != null) chestGlow.gameObject.SetActive(false);
        }

        // ---------------- Люк ----------------
        public void ResetHatch()
        {
            if (hatchLid != null) hatchLid.localRotation = Quaternion.identity;
        }

        /// <summary>Крышка люка откидывается на петлях к стене (+X) — проём остаётся виден камере.</summary>
        public IEnumerator OpenHatch()
        {
            if (hatchLid == null) yield break;
            AudioManager.PlayAt(SoundId.ChestOpen, hatchLid.position, 0.6f, 0.75f);
            Quaternion from = Quaternion.identity, to = Quaternion.Euler(0f, 0f, -112f);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.55f;
                float k = Mathf.Clamp01(t);
                // Толчок снизу, затем крышка валится назад и чуть отскакивает.
                float e = k < 0.75f ? Mathf.SmoothStep(0f, 1.04f, k / 0.75f) : Mathf.Lerp(1.04f, 1f, (k - 0.75f) / 0.25f);
                hatchLid.localRotation = Quaternion.SlerpUnclamped(from, to, e);
                yield return null;
            }
            hatchLid.localRotation = to;
            Vector3 p = hatchLid.position;
            PixelFx.Rise(p, new Color(0.75f, 0.68f, 0.58f), 10, 0.6f, 0.5f, 0.035f);
            AudioManager.PlayAt(SoundId.Footstep, p, 0.9f, 0.6f);
            Juice.Shake(0.06f, 0.2f);
        }

        /// <summary>Наследник поднимается по лестнице из люка и выходит на пол чердака.</summary>
        public IEnumerator ClimbOut(PlayerController hero, float duration = 1.6f)
        {
            if (hero == null) yield break;
            var anim = hero.GetComponentInChildren<BlockyAnimator>();
            hero.SetScripted(true);
            Vector3 bottom = HatchBottom, top = HatchTop;
            Vector3 ladderTop = new Vector3(bottom.x, top.y, bottom.z);
            Vector3 face = top - bottom;
            face.y = 0f;
            hero.FaceDirection(face);
            hero.transform.position = bottom;
            if (anim != null) anim.Climb = 1f;

            // По ступенькам: каждая перекладина — рывок вверх и короткая пауза.
            const int rungs = 6;
            int lastRung = -1;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                float p = Mathf.Clamp01(t) * rungs;
                int rung = Mathf.Min(rungs - 1, Mathf.FloorToInt(p));
                float f = p - rung;
                float k = (rung + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(f * 1.4f))) / rungs;
                hero.transform.position = Vector3.Lerp(bottom, ladderTop, k);
                if (rung != lastRung)
                {
                    lastRung = rung;
                    AudioManager.PlayAt(SoundId.Footstep, hero.transform.position, 0.45f, 0.85f + rung * 0.04f);
                }
                yield return null;
            }
            if (anim != null) anim.Climb = 0f;

            // Шаг на пол — с лёгким подскоком.
            t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.45f;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                hero.transform.position = Vector3.Lerp(ladderTop, top, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.18f;
                yield return null;
            }
            AudioManager.PlayAt(SoundId.Footstep, top, 0.7f);
            hero.SetScripted(false);
            hero.Teleport(top);
        }

        /// <summary>Сценарная прогулка Наследника к точке (до stopShort м до неё).</summary>
        public static IEnumerator WalkTo(PlayerController hero, Vector3 target, float speed = 2.6f, float stopShort = 0f)
        {
            if (hero == null) yield break;
            hero.SetScripted(true);
            Vector3 start = hero.transform.position;
            Vector3 flat = target - start;
            flat.y = 0f;
            float dist = Mathf.Max(0f, flat.magnitude - stopShort);
            if (dist > 0.01f)
            {
                Vector3 dir = flat.normalized;
                hero.FaceDirection(dir);
                Vector3 end = start + dir * dist;
                float t = 0f, dur = dist / Mathf.Max(0.1f, speed);
                while (t < 1f)
                {
                    t += Time.deltaTime / dur;
                    hero.transform.position = Vector3.Lerp(start, end, Mathf.Clamp01(t));
                    yield return null;
                }
            }
            hero.SetScripted(false);
            hero.Teleport(hero.transform.position);
        }

        private void BuildRain()
        {
            if (rainArea == null) return;
            var go = new GameObject("Rain");
            go.transform.SetParent(rainArea, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.7f;
            main.startSpeed = 0f;
            main.startSize = 0.04f;
            main.startColor = new Color(0.65f, 0.78f, 1f, 0.55f);
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 260f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(rainArea.localScale.x, 0.1f, rainArea.localScale.z);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1f);
            vel.y = new ParticleSystem.MinMaxCurve(-14f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 2f;
            var gm = GameManager.Instance;
            r.sharedMaterial = gm != null && gm.theme != null && gm.theme.particleMaterial != null
                ? gm.theme.particleMaterial
                : VFX.CreateMaterial(new Color(0.65f, 0.78f, 1f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rain = ps;
            ps.Play();
        }
    }
}
