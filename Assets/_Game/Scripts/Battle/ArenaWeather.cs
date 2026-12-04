using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    public enum ArenaWeatherKind
    {
        None,
        /// <summary>Тёплое солнце, лучи, пыльца, блики, бабочки. В бою: снаряды точнее.</summary>
        Sunny,
        /// <summary>Пещера: туман у пола, пыль, капли, летучие мыши. В бою: враги замечают позже, прицел сбивается.</summary>
        CaveDust,
        /// <summary>Горы: туман, снегопад, порывы ветра, снег с елей. В бою: ветер сносит снаряды.</summary>
        Snowstorm,
        /// <summary>Закат: оранжевое низкое солнце, длинные тени, светлячки.</summary>
        Sunset,
        /// <summary>Дождь: серое небо, струи, брызги, гром с молнией. В бою: прицел сбивается.</summary>
        Rain,
        /// <summary>Пещера: кристаллы звенят и светятся. В бою: снаряды Лучника, Мага и Барда рикошетят к ближайшему врагу.</summary>
        CrystalResonance,
        /// <summary>Пещера: сквозняк гонит пыль, факелы гаснут. В бою: снаряды сносит вбок.</summary>
        UndergroundDraft
    }

    // Погода и атмосфера арены. Висит на корне префаба арены рядом с ArenaLayout.
    // Всё (частицы, звук, живность, следы) создаётся кодом при старте боя; в префабе — только настройки и материалы.
    // Туман и солнце настраиваются поверх LevelDefinition арены; после боя мир сам возвращает свою атмосферу.
    [RequireComponent(typeof(ArenaLayout))]
    public class ArenaWeather : MonoBehaviour
    {
        public ArenaWeatherKind kind;
        [Tooltip("Иногда вместо основной погоды выпадает одна из этих (закат, дождь...)")]
        public ArenaWeatherKind[] alternatives = new ArenaWeatherKind[0];
        [Range(0f, 1f)] public float alternativeChance = 0.4f;
        [Tooltip("Погода по броску Флюгера: от худшей к лучшей. 1–7 — первая, 8–13 — средняя, 14–20 — последняя")]
        public ArenaWeatherKind[] luckOrder = new ArenaWeatherKind[0];
        [Tooltip("Погода меняет правила боя (точность, видимость, ветер)")]
        public bool affectsCombat = true;

        [Header("Материалы (создаются сборщиком арен)")]
        [Tooltip("Пиксель, обычное смешивание — снег, пыль, следы")] public Material pixelAlpha;
        [Tooltip("Пиксель, сложение — пыльца, светлячки")] public Material pixelAdd;
        [Tooltip("Звёздочка-блик, сложение")] public Material glint;
        [Tooltip("Мягкое облачко — туман, дым")] public Material mist;
        [Tooltip("Вертикальный градиент — солнечные лучи, порывы ветра")] public Material ray;

        [Header("Свет и туман основной погоды (поверх атмосферы уровня)")]
        public bool overrideFog = true;
        public Color fogColor = new Color(0.7f, 0.76f, 0.85f);
        public float fogStart = 28f, fogEnd = 80f;
        public bool overrideSun = true;
        public Color sunColor = Color.white;
        public float sunIntensity = 1.2f;
        public Vector3 sunEuler = new Vector3(50f, -30f, 0f);
        [Range(0f, 1f)] public float shadowStrength = 0.8f;

        [Header("Ветер (Snowstorm, Rain)")]
        public Vector3 windDirection = new Vector3(1f, 0f, 0.25f);
        public float windSpeed = 4f;
        [Tooltip("Средний промежуток между порывами, с")] public float gustInterval = 5f;

        // ------------------------------------------------------------------ влияние на бой
        /// <summary>Погода текущего боя (null — вне боя или без погоды).</summary>
        public static ArenaWeather Active { get; private set; }

        private static bool Rules => Active != null && Active.affectsCombat;

        /// <summary>Снос снарядов ветром, м/с (мир).</summary>
        public static Vector3 ProjectileDrift => Rules && (Active.Current == ArenaWeatherKind.Snowstorm || Active.Current == ArenaWeatherKind.UndergroundDraft)
            ? Active.Wind * Active.windSpeed * (0.6f + Active.gust * 1.6f) * 0.3f : Vector3.zero;

        /// <summary>Кристальный резонанс: снаряды Лучника, Мага и Барда отскакивают к ближайшему врагу.</summary>
        public static bool Resonance => Rules && Active.Current == ArenaWeatherKind.CrystalResonance;

        /// <summary>Классы, чьи снаряды рикошетят в резонансе (имена ассетов ClassDefinition).</summary>
        public static bool ResonatesWith(ClassDefinition c) => c != null && (c.name == "Archer" || c.name == "Mage" || c.name == "Bard");

        /// <summary>
        /// Следующий бой ждёт броска Флюгера: арена не строит погоду сама, её запускает <see cref="Begin"/>.
        /// Ставит BattleManager перед сборкой арены.
        /// </summary>
        public static bool WaitForVane;

        /// <summary>Множитель разброса прицела ИИ.</summary>
        public static float AimErrorMul
        {
            get
            {
                if (!Rules) return 1f;
                switch (Active.Current)
                {
                    case ArenaWeatherKind.Sunny: return 0.7f;
                    case ArenaWeatherKind.CaveDust: return 1.6f;
                    case ArenaWeatherKind.Rain: return 1.35f;
                    default: return 1f;
                }
            }
        }

        /// <summary>Дальше этого ИИ-герои целятся «вслепую» (сильный разброс), м.</summary>
        public static float SightRange => Rules && Active.Current == ArenaWeatherKind.CaveDust ? 14f : 999f;

        /// <summary>Множитель дальности, на которой мобы замечают героев.</summary>
        public static float AggroMul => Rules && Active.Current == ArenaWeatherKind.CaveDust ? 0.6f : 1f;

        /// <summary>Множитель радиуса снарядов (ясный день — легче попасть).</summary>
        public static float ProjectileRadiusMul => Rules && Active.Current == ArenaWeatherKind.Sunny ? 1.3f : 1f;

        /// <summary>Описание погоды для баннера перед боем (пусто — не показывать).</summary>
        public static string Description
        {
            get
            {
                if (Active == null) return "";
                bool rules = Active.affectsCombat;
                switch (Active.Current)
                {
                    case ArenaWeatherKind.Sunny: return rules ? "Ясный день: снаряды точнее" : "Ясный день";
                    case ArenaWeatherKind.CaveDust: return rules ? "Темнота: враги замечают позже, прицел сбивается" : "Темнота пещеры";
                    case ArenaWeatherKind.Snowstorm: return rules ? "Метель: ветер сносит снаряды" : "Метель";
                    case ArenaWeatherKind.Rain: return rules ? "Дождь: прицел сбивается" : "Дождь";
                    case ArenaWeatherKind.Sunset: return "Закат";
                    case ArenaWeatherKind.CrystalResonance: return rules ? "Кристальный резонанс: снаряды Лучника, Мага и Барда рикошетят" : "Кристальный резонанс";
                    case ArenaWeatherKind.UndergroundDraft: return rules ? "Подземный сквозняк: снаряды сносит, факелы гаснут" : "Подземный сквозняк";
                    default: return "";
                }
            }
        }

        /// <summary>Погода, выпавшая в этом бою (основная или одна из альтернатив).</summary>
        public ArenaWeatherKind Current { get; private set; }

        // ------------------------------------------------------------------
        private Light sun;
        private Quaternion sunRot0;
        private float sunShadow0, sunIntensityNow;
        private bool sunSaved;
        private Bounds area; // мировые границы поля
        private float floorY;
        private readonly List<ParticleSystem> windDriven = new List<ParticleSystem>();
        private readonly List<(Transform t, Quaternion rest, float phase, float stiff)> swaying = new List<(Transform, Quaternion, float, float)>();
        private readonly List<(Renderer r, float phase)> rays = new List<(Renderer, float)>();
        private ParticleSystem streaks, drift, snow, rain, puffs, splashes, pineSnow;
        private float gust, gustTarget, nextGust, nextPineSnow, nextDrip, nextThunder, lightning;
        private Color rayColor = new Color(1f, 0.86f, 0.55f);
        private MaterialPropertyBlock mpb;
        private Vector3 rayDir = Vector3.down;
        private AudioSource bed;
        private AudioLowPassFilter bedFilter;
        private float bedVolume, bedFade;

        private Vector3 Wind => windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : Vector3.right;

        private bool begun, waiting;
        private readonly List<(Light l, float baseIntensity, float phase)> torches = new List<(Light, float, float)>();

        private void Awake()
        {
            Current = kind;
            waiting = WaitForVane && Application.isPlaying;
            if (!waiting && alternatives != null && alternatives.Length > 0 && Random.value < alternativeChance)
                Current = alternatives[Random.Range(0, alternatives.Length)];
            if (Application.isPlaying) Active = this;
        }

        /// <summary>Погоды по удаче (от худшей к лучшей); пусто — основная и альтернативы.</summary>
        public ArenaWeatherKind[] LuckOrder
        {
            get
            {
                if (luckOrder != null && luckOrder.Length > 0) return luckOrder;
                var list = new List<ArenaWeatherKind>();
                if (alternatives != null) list.AddRange(alternatives);
                list.Insert(list.Count / 2, kind);
                return list.ToArray();
            }
        }

        /// <summary>Погода по броску Флюгера: 1–7 — худшая, 8–13 — средняя, 14–20 — лучшая.</summary>
        public ArenaWeatherKind ForRoll(int roll)
        {
            var order = LuckOrder;
            if (order.Length == 0) return kind;
            int i;
            if (order.Length == 3) i = roll <= 7 ? 0 : roll <= 13 ? 1 : 2;
            else i = Mathf.Clamp((Mathf.Clamp(roll, 1, 20) - 1) * order.Length / 20, 0, order.Length - 1);
            return order[i];
        }

        /// <summary>Запустить погоду, выпавшую на Флюгере.</summary>
        public void Begin(ArenaWeatherKind weather)
        {
            if (begun) return;
            Current = weather;
            waiting = false;
            BeginInternal();
        }

        private void Start()
        {
            if (waiting) return; // ждём броска Флюгера
            BeginInternal();
        }

        private void BeginInternal()
        {
            if (begun) return;
            begun = true;
            var layout = GetComponent<ArenaLayout>();
            area = layout.WorldCameraBounds;
            area.Expand(new Vector3(10f, 0f, 8f));
            floorY = area.min.y + 1f;
            mpb = new MaterialPropertyBlock();

            ApplyLightAndFog();
            switch (Current)
            {
                case ArenaWeatherKind.Sunny: BuildSunny(false); break;
                case ArenaWeatherKind.Sunset: BuildSunny(true); break;
                case ArenaWeatherKind.CaveDust: BuildCave(); break;
                case ArenaWeatherKind.Snowstorm: BuildSnow(); break;
                case ArenaWeatherKind.Rain: BuildRain(); break;
                case ArenaWeatherKind.CrystalResonance: BuildCave(); BuildResonance(); break;
                case ArenaWeatherKind.UndergroundDraft: BuildCave(); BuildDraft(); break;
            }
            if (Current != ArenaWeatherKind.None && Application.isPlaying)
            {
                BuildSteps();
                StartBed();
            }
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            // Цвет и яркость солнца мир вернёт сам (RefreshRegionAtmosphere), а поворот и тени — наши.
            if (sunSaved && sun != null)
            {
                sun.transform.rotation = sunRot0;
                sun.shadowStrength = sunShadow0;
            }
        }

        // ================================================================== свет и туман
        private void ApplyLightAndFog()
        {
            if (Current == ArenaWeatherKind.None) return;
            Color fc = fogColor, sc = sunColor;
            float fs = fogStart, fe = fogEnd, si = sunIntensity, sh = shadowStrength;
            Vector3 se = sunEuler;
            bool fog = overrideFog, sunOn = overrideSun;
            Color? ambient = null;
            if (Current != kind)
            {
                // Альтернативная погода — свои значения.
                fog = sunOn = true;
                switch (Current)
                {
                    case ArenaWeatherKind.Sunset:
                        fc = new Color(0.78f, 0.5f, 0.38f); fs = 40f; fe = 120f;
                        sc = new Color(1f, 0.55f, 0.3f); si = 1.4f; se = new Vector3(14f, -70f, 0f); sh = 0.9f;
                        ambient = new Color(0.5f, 0.36f, 0.34f);
                        rayColor = new Color(1f, 0.6f, 0.35f);
                        break;
                    case ArenaWeatherKind.Rain:
                        fc = new Color(0.42f, 0.47f, 0.52f); fs = 24f; fe = 80f;
                        sc = new Color(0.62f, 0.68f, 0.78f); si = 0.55f; se = new Vector3(62f, -30f, 0f); sh = 0.35f;
                        ambient = new Color(0.36f, 0.4f, 0.45f);
                        break;
                    case ArenaWeatherKind.CrystalResonance:
                        fc = new Color(0.08f, 0.05f, 0.14f);
                        sc = new Color(0.7f, 0.55f, 1f); si = 0.6f;
                        ambient = new Color(0.3f, 0.24f, 0.46f);
                        break;
                    case ArenaWeatherKind.UndergroundDraft:
                        fc = new Color(0.03f, 0.04f, 0.045f); fs = 22f; fe = 80f;
                        si = 0.3f; sh = 0.7f;
                        break;
                    case ArenaWeatherKind.Sunny:
                        fog = false;
                        sc = new Color(1f, 0.92f, 0.75f); si = 1.6f; se = new Vector3(45f, -35f, 0f); sh = 0.85f;
                        break;
                }
            }
            else if (Current == ArenaWeatherKind.Sunset) rayColor = new Color(1f, 0.6f, 0.35f);
            if (fog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = fc;
                RenderSettings.fogStartDistance = fs;
                RenderSettings.fogEndDistance = fe;
                var cam = Camera.main;
                if (cam != null) cam.backgroundColor = fc;
            }
            if (ambient.HasValue)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = ambient.Value * 1.35f;
                RenderSettings.ambientEquatorColor = ambient.Value;
                RenderSettings.ambientGroundColor = ambient.Value * 0.45f;
            }
            if (!sunOn) return;
            var gm = GameManager.Instance;
            sun = gm != null ? gm.mainLight : RenderSettings.sun;
            if (sun == null) return;
            sunRot0 = sun.transform.rotation;
            sunShadow0 = sun.shadowStrength;
            sunSaved = true;
            sun.transform.rotation = Quaternion.Euler(se);
            sun.color = sc;
            sun.intensity = sunIntensityNow = si;
            sun.shadowStrength = sh;
            rayDir = Quaternion.Euler(se) * Vector3.forward;
        }

        // ================================================================== пресеты
        private void BuildSunny(bool sunset)
        {
            if (rayDir == Vector3.down) rayDir = Quaternion.Euler(sunEuler) * Vector3.forward;
            // Пыльца: тёплые точки медленно плавают в воздухе.
            var pollen = System("Pollen", pixelAdd, 160);
            Box(pollen, new Vector3(area.center.x, floorY + 2.5f, area.center.z), new Vector3(area.size.x, 4f, area.size.z));
            Main(pollen, 7f, 12f, 0.08f, 0.16f, sunset ? new Color(2.4f, 1.2f, 0.5f, 0.8f) : new Color(2.2f, 1.8f, 0.8f, 0.9f));
            Rate(pollen, sunset ? 8f : 18f);
            Noise(pollen, 0.35f, 0.25f);
            FadeInOut(pollen);
            Prewarm(pollen, 10f);

            if (!sunset)
            {
                // Блики: короткие звёздочки на траве, камнях и воде.
                var glints = System("Glints", glint, 80);
                Box(glints, new Vector3(area.center.x, floorY + 0.4f, area.center.z), new Vector3(area.size.x, 2f, area.size.z));
                Main(glints, 0.35f, 0.7f, 0.45f, 0.9f, new Color(4f, 3.6f, 2.4f, 1f));
                Rate(glints, 18f);
                Pulse(glints);
                var rot = glints.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
                glints.Play();
                if (Application.isPlaying) for (int i = 0; i < 7; i++) Butterfly(i);
            }
            else
            {
                // Светлячки: мерцают у земли.
                var flies = System("Fireflies", pixelAdd, 90);
                Box(flies, new Vector3(area.center.x, floorY + 1f, area.center.z), new Vector3(area.size.x, 2f, area.size.z));
                Main(flies, 3f, 6f, 0.09f, 0.14f, new Color(2.6f, 3.2f, 0.8f, 1f));
                Rate(flies, 14f);
                Noise(flies, 0.6f, 0.4f);
                var sz = flies.sizeOverLifetime;
                sz.enabled = true;
                var curve = new AnimationCurve();
                for (int k = 0; k <= 8; k++) curve.AddKey(k / 8f, k % 2 == 0 ? 0.15f : 1f);
                sz.size = new ParticleSystem.MinMaxCurve(1f, curve);
                Prewarm(flies, 6f);
            }

            // Солнечные лучи: полупрозрачные наклонные полосы вдоль света, медленно «дышат».
            var rng = new System.Random(7);
            for (int i = 0; i < 7; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "SunRay";
                DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(transform, true);
                float w = 2.5f + (float)rng.NextDouble() * 4f, len = 26f + (float)rng.NextDouble() * 10f;
                Vector3 ground = new Vector3(Mathf.Lerp(area.min.x, area.max.x, (float)rng.NextDouble()), floorY,
                    Mathf.Lerp(area.min.z, area.max.z, (float)rng.NextDouble()));
                q.transform.position = ground - rayDir * (len * 0.5f);
                q.transform.localScale = new Vector3(w, len, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = ray;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                rays.Add((r, (float)rng.NextDouble() * 10f));
            }
            AddSway("Oak", 0.8f, 1.2f);
            AddSway("Birch", 1f, 1.6f);
            AddSway("Grass", 2.5f, 3f);
            AddSway("Flowers", 2.5f, 3f);
        }

        private void BuildCave()
        {
            // Туман у пола: крупные редкие облачка, почти прозрачные.
            var fog = System("GroundMist", mist, 60);
            Box(fog, new Vector3(area.center.x, floorY + 0.6f, area.center.z), new Vector3(area.size.x, 1.2f, area.size.z));
            Main(fog, 14f, 22f, 5f, 9f, new Color(0.45f, 0.7f, 0.72f, 0.18f));
            Rate(fog, 3f);
            Noise(fog, 0.15f, 0.08f);
            FadeInOut(fog);
            var vel = fog.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var rot = fog.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            Prewarm(fog, 20f);

            // Пыль: мелкие частички медленно оседают и кружат.
            var dust = System("Dust", pixelAlpha, 260);
            Box(dust, new Vector3(area.center.x, floorY + 3f, area.center.z), new Vector3(area.size.x, 5f, area.size.z));
            Main(dust, 9f, 15f, 0.05f, 0.1f, new Color(0.8f, 0.77f, 0.7f, 0.7f));
            Rate(dust, 22f);
            Noise(dust, 0.25f, 0.3f);
            FadeInOut(dust);
            var dm = dust.main;
            dm.gravityModifier = 0.005f;
            Prewarm(dust, 12f);

            // Редкие светящиеся споры у кристаллов и грибов.
            var spores = System("Spores", pixelAdd, 60);
            Box(spores, new Vector3(area.center.x, floorY + 1.5f, area.center.z), new Vector3(area.size.x, 3f, area.size.z));
            Main(spores, 6f, 10f, 0.04f, 0.08f, new Color(0.6f, 2f, 2.2f, 0.8f));
            Rate(spores, 5f);
            Noise(spores, 0.4f, 0.3f);
            FadeInOut(spores);
            Prewarm(spores, 8f);

            // Капли с потолка: тонкие блестящие струйки.
            var drips = System("Drips", pixelAdd, 40);
            Box(drips, new Vector3(area.center.x, floorY + 7f, area.center.z), new Vector3(area.size.x, 0.5f, area.size.z));
            Main(drips, 1.1f, 1.3f, 0.05f, 0.07f, new Color(0.6f, 1.4f, 1.6f, 0.8f));
            Rate(drips, 4f);
            var dmn = drips.main;
            dmn.gravityModifier = 0.6f;
            var dr = drips.GetComponent<ParticleSystemRenderer>();
            dr.renderMode = ParticleSystemRenderMode.Stretch;
            dr.velocityScale = 0.06f;
            dr.lengthScale = 2f;
            drips.Play();

            if (Application.isPlaying) for (int i = 0; i < 4; i++) Bat(i);
            nextDrip = Time.time + 1f;
        }

        /// <summary>Резонанс: кристаллы мерцают, в воздухе — сиреневые искры и блики.</summary>
        private void BuildResonance()
        {
            var motes = System("ResonanceMotes", pixelAdd, 160);
            Box(motes, new Vector3(area.center.x, floorY + 2f, area.center.z), new Vector3(area.size.x, 4f, area.size.z));
            Main(motes, 4f, 7f, 0.05f, 0.11f, new Color(1.6f, 0.9f, 2.6f, 0.9f));
            Rate(motes, 26f);
            Noise(motes, 0.5f, 0.5f);
            FadeInOut(motes);
            Prewarm(motes, 6f);
            if (glint != null)
            {
                var sparkle = System("ResonanceGlints", glint, 50);
                Box(sparkle, new Vector3(area.center.x, floorY + 1.2f, area.center.z), new Vector3(area.size.x, 2.4f, area.size.z));
                Main(sparkle, 0.6f, 1.2f, 0.25f, 0.5f, new Color(1.4f, 1f, 2.4f, 1f));
                Rate(sparkle, 10f);
                FadeInOut(sparkle);
                sparkle.Play();
            }
            CollectTorches(1.15f);
        }

        /// <summary>Сквозняк: пыль летит по ветру, факелы гаснут и вспыхивают.</summary>
        private void BuildDraft()
        {
            var gusts = System("DraftDust", pixelAlpha, 300);
            Box(gusts, new Vector3(area.center.x, floorY + 1.5f, area.center.z), new Vector3(area.size.x, 3f, area.size.z));
            Main(gusts, 3f, 5f, 0.04f, 0.09f, new Color(0.75f, 0.72f, 0.65f, 0.6f));
            Rate(gusts, 50f);
            FadeInOut(gusts);
            windDriven.Add(gusts);
            Prewarm(gusts, 5f);
            if (windSpeed < 3f) windSpeed = 3f;
            CollectTorches(0.35f);
        }

        /// <summary>Огни арены (факелы, кристаллы): сквозняк их гасит, резонанс разжигает.</summary>
        private void CollectTorches(float mul)
        {
            torchMul = mul;
            foreach (var l in GetComponentsInChildren<Light>(true))
            {
                if (l == null || l.type == LightType.Directional) continue;
                torches.Add((l, l.intensity, Random.value * 10f));
            }
        }

        private float torchMul = 1f;

        private void UpdateTorches()
        {
            if (torches.Count == 0) return;
            float t = Time.time;
            bool draft = Current == ArenaWeatherKind.UndergroundDraft;
            foreach (var (l, b, ph) in torches)
            {
                if (l == null) continue;
                float k = draft
                    ? torchMul * (0.4f + 1.2f * Mathf.PerlinNoise(t * 3f, ph)) * (0.3f + gust)
                    : torchMul * (0.85f + 0.3f * Mathf.Sin(t * 2.5f + ph));
                l.intensity = b * Mathf.Max(0.05f, k);
            }
        }

        private void BuildSnow()
        {
            Vector3 wind = Wind;
            var big = new Vector3(area.size.x + 20f, 1f, area.size.z + 16f);

            // Снегопад: квадратные «пиксельные» снежинки, сносит ветром.
            snow = System("Snowfall", pixelAlpha, 4000);
            Box(snow, new Vector3(area.center.x, floorY + 16f, area.center.z) - wind * 8f, big);
            Main(snow, 6f, 8f, 0.06f, 0.14f, new Color(1f, 1f, 1f, 0.9f));
            Rate(snow, 380f);
            var sm = snow.main;
            sm.gravityModifier = 0.12f;
            Noise(snow, 0.6f, 0.5f);
            windDriven.Add(snow);

            // Позёмка: снег, несущийся низко над землёй.
            drift = System("Drift", pixelAlpha, 900);
            Box(drift, new Vector3(area.center.x, floorY + 0.4f, area.center.z) - wind * 12f, new Vector3(area.size.x, 0.8f, area.size.z));
            Main(drift, 1.5f, 3f, 0.04f, 0.09f, new Color(0.95f, 0.97f, 1f, 0.7f));
            Rate(drift, 0f);
            Noise(drift, 1.2f, 0.8f);
            FadeInOut(drift);
            windDriven.Add(drift);

            // Порывы: длинные тонкие полосы ветра.
            streaks = System("WindStreaks", ray, 120);
            Box(streaks, new Vector3(area.center.x, floorY + 3f, area.center.z) - wind * 14f, new Vector3(area.size.x, 6f, area.size.z));
            Main(streaks, 0.8f, 1.4f, 0.06f, 0.1f, new Color(1f, 1f, 1f, 0.22f));
            Rate(streaks, 0f);
            FadeInOut(streaks);
            var pr = streaks.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.25f;
            pr.lengthScale = 6f;
            windDriven.Add(streaks);

            // Туман облачками, тоже уносится ветром.
            var fog = System("Mist", mist, 50);
            Box(fog, new Vector3(area.center.x, floorY + 1.5f, area.center.z) - wind * 10f, new Vector3(area.size.x, 3f, area.size.z));
            Main(fog, 10f, 16f, 6f, 11f, new Color(0.88f, 0.92f, 0.98f, 0.14f));
            Rate(fog, 3f);
            FadeInOut(fog);
            windDriven.Add(fog);

            // Снег, срывающийся с еловых лап (выбрасывается вручную в порывы).
            pineSnow = System("PineSnow", pixelAlpha, 400);
            Main(pineSnow, 1.5f, 2.5f, 0.06f, 0.12f, new Color(1f, 1f, 1f, 0.95f));
            Rate(pineSnow, 0f);
            var psm = pineSnow.main;
            psm.gravityModifier = 0.35f;
            FadeInOut(pineSnow);
            pineSnow.Play();

            // Ветер задаём до «прогрева», чтобы с первого кадра снег уже летел, а не висел.
            ApplyWind();
            foreach (var ps in windDriven) Prewarm(ps, ps == snow ? 8f : ps == fog ? 16f : 2f);
            AddSway("Pine", 1.4f, 1f);
            nextGust = Time.time + 1.5f;
            nextPineSnow = Time.time + 2f;
        }

        private void BuildRain()
        {
            Vector3 wind = Wind;
            // Струи дождя: вытянутые капли, падают быстро и чуть косо.
            rain = System("Rain", pixelAlpha, 3000);
            Box(rain, new Vector3(area.center.x, floorY + 14f, area.center.z) - wind * 3f, new Vector3(area.size.x + 10f, 1f, area.size.z + 8f));
            Main(rain, 0.9f, 1.1f, 0.03f, 0.05f, new Color(0.75f, 0.82f, 0.92f, 0.55f));
            Rate(rain, 900f);
            var rv = rain.velocityOverLifetime;
            rv.enabled = true;
            rv.space = ParticleSystemSimulationSpace.World;
            rv.x = new ParticleSystem.MinMaxCurve(wind.x * 2f, wind.x * 3f);
            rv.y = new ParticleSystem.MinMaxCurve(-15f, -13f);
            rv.z = new ParticleSystem.MinMaxCurve(wind.z * 2f, wind.z * 3f);
            var rr = rain.GetComponent<ParticleSystemRenderer>();
            rr.renderMode = ParticleSystemRenderMode.Stretch;
            rr.velocityScale = 0.05f;
            rr.lengthScale = 1f;
            Prewarm(rain, 2f);

            // Брызги на земле: короткие колечки по всему полю.
            var rings = System("RainRings", pixelAlpha, 300);
            Box(rings, new Vector3(area.center.x, floorY + 0.2f, area.center.z), new Vector3(area.size.x, 0.1f, area.size.z));
            Main(rings, 0.25f, 0.35f, 0.15f, 0.3f, new Color(0.85f, 0.9f, 1f, 0.5f));
            Rate(rings, 120f);
            Pulse(rings);
            rings.Play();

            // Низкие клочья тумана.
            var fog = System("RainMist", mist, 40);
            Box(fog, new Vector3(area.center.x, floorY + 2f, area.center.z), new Vector3(area.size.x, 3f, area.size.z));
            Main(fog, 12f, 18f, 7f, 12f, new Color(0.6f, 0.65f, 0.7f, 0.12f));
            Rate(fog, 2.5f);
            Noise(fog, 0.2f, 0.1f);
            FadeInOut(fog);
            Prewarm(fog, 16f);

            AddSway("Oak", 0.9f, 1.2f);
            AddSway("Birch", 1f, 1.6f);
            AddSway("Pine", 1.2f, 1f);
            nextThunder = Time.time + Random.Range(8f, 16f);
        }

        // ================================================================== каждый кадр
        private void Update()
        {
            if (!begun) return;
            UpdateTorches();
            float t = Time.time;
            var cam = Camera.main;
            foreach (var (r, phase) in rays)
            {
                if (r == null) continue;
                // Полоса поворачивается вокруг своей оси к камере — луч не исчезает, когда смотришь вдоль него.
                if (cam != null)
                {
                    Vector3 n = Vector3.ProjectOnPlane(cam.transform.position - r.transform.position, rayDir);
                    if (n.sqrMagnitude > 0.01f) r.transform.rotation = Quaternion.LookRotation(-n, -rayDir);
                }
                float a = 0.16f + 0.06f * Mathf.Sin(t * 0.35f + phase) + 0.025f * Mathf.Sin(t * 1.1f + phase * 2f);
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", new Color(rayColor.r, rayColor.g, rayColor.b, Mathf.Max(0f, a)));
                r.SetPropertyBlock(mpb);
            }

            if (Current == ArenaWeatherKind.UndergroundDraft)
            {
                // Сквозняк: те же порывы, без снега с елей.
                if (t >= nextGust)
                {
                    gustTarget = gustTarget > 0.5f ? Random.Range(0f, 0.25f) : Random.Range(0.7f, 1f);
                    nextGust = t + gustInterval * (gustTarget > 0.5f ? Random.Range(0.3f, 0.6f) : Random.Range(0.6f, 1.4f));
                }
                gust = Mathf.MoveTowards(gust, gustTarget, Time.deltaTime * (gustTarget > gust ? 0.9f : 0.4f));
                ApplyWind();
            }
            if (Current == ArenaWeatherKind.Snowstorm)
            {
                // Порывы: сила ветра то нарастает, то стихает.
                if (t >= nextGust)
                {
                    gustTarget = gustTarget > 0.5f ? Random.Range(0f, 0.25f) : Random.Range(0.7f, 1f);
                    nextGust = t + gustInterval * (gustTarget > 0.5f ? Random.Range(0.3f, 0.6f) : Random.Range(0.6f, 1.4f));
                }
                gust = Mathf.MoveTowards(gust, gustTarget, Time.deltaTime * (gustTarget > gust ? 0.9f : 0.4f));
                ApplyWind();
                if (t >= nextPineSnow && swaying.Count > 0)
                {
                    nextPineSnow = t + Random.Range(1.5f, 4f) * (1.2f - gust);
                    ShakeSnowOffPine();
                }
            }
            else if (Current == ArenaWeatherKind.Rain)
            {
                gust = 0.3f + 0.2f * Mathf.Sin(t * 0.3f);
                if (t >= nextThunder && Application.isPlaying)
                {
                    nextThunder = t + Random.Range(14f, 30f);
                    lightning = 1f;
                    StartCoroutine(DelayedThunder(Random.Range(0.4f, 1.6f)));
                }
                if (sun != null && sunSaved)
                {
                    lightning = Mathf.MoveTowards(lightning, 0f, Time.deltaTime * 4f);
                    float flicker = lightning > 0.01f ? (Mathf.Sin(t * 60f) > 0f ? 1f : 0.4f) : 0f;
                    sun.intensity = sunIntensityNow + lightning * flicker * 3.5f;
                }
            }
            else if (Current == ArenaWeatherKind.CaveDust && t >= nextDrip && Application.isPlaying)
            {
                nextDrip = t + Random.Range(1.5f, 5f);
                var p = new Vector3(Random.Range(area.min.x, area.max.x), floorY, Random.Range(area.min.z, area.max.z));
                AudioManager.PlayAt(SoundId.Drip, p, Random.Range(0.4f, 0.9f), Random.Range(0.85f, 1.2f));
            }

            if (swaying.Count > 0)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, Wind);
                float strength = Current == ArenaWeatherKind.Snowstorm ? 0.6f + gust * 2.2f : Current == ArenaWeatherKind.Rain ? 0.9f : 0.5f;
                float lean = Current == ArenaWeatherKind.Snowstorm ? gust * 2.5f : 0f;
                foreach (var (tr, rest, phase, stiff) in swaying)
                {
                    if (tr == null) continue;
                    float a = (lean + Mathf.Sin(t * 1.7f * stiff + phase) * strength + Mathf.Sin(t * 3.1f * stiff + phase * 1.7f) * strength * 0.3f) / stiff;
                    tr.rotation = Quaternion.AngleAxis(-a, axis) * rest;
                }
            }

            UpdateBed();
            UpdateSteps();
        }

        private System.Collections.IEnumerator DelayedThunder(float delay)
        {
            yield return new WaitForSeconds(delay);
            AudioManager.Play(SoundId.Thunder, Random.Range(0.6f, 1f), Random.Range(0.85f, 1.1f));
            Juice.Shake(0.06f, 0.6f);
        }

        private void ApplyWind()
        {
            float speed = windSpeed * (0.6f + gust * 1.6f);
            Vector3 w = Wind * speed;
            foreach (var ps in windDriven)
            {
                if (ps == null) continue;
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                float k = ps == streaks ? 3.5f : ps == drift ? 1.8f : 1f;
                // У всех трёх осей один режим кривой (две константы) — иначе Unity ругается.
                vel.x = new ParticleSystem.MinMaxCurve(w.x * k * 0.8f, w.x * k * 1.2f);
                vel.y = new ParticleSystem.MinMaxCurve(ps == snow ? -2.6f : -0.05f, ps == snow ? -1.6f : 0.15f);
                vel.z = new ParticleSystem.MinMaxCurve(w.z * k * 0.8f, w.z * k * 1.2f);
            }
            if (streaks != null) { var e = streaks.emission; e.rateOverTime = Mathf.Lerp(0f, 26f, gust); }
            if (drift != null) { var e = drift.emission; e.rateOverTime = Mathf.Lerp(40f, 280f, gust); }
        }

        private void ShakeSnowOffPine()
        {
            var tr = swaying[Random.Range(0, swaying.Count)].t;
            if (tr == null || pineSnow == null) return;
            var rs = tr.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            Vector3 w = Wind * windSpeed * (0.4f + gust);
            for (int i = 0; i < 40; i++)
            {
                ep.position = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.center.y, b.max.y), Random.Range(b.min.z, b.max.z));
                ep.velocity = w * Random.Range(0.4f, 1f) + Vector3.down * Random.Range(0f, 1f);
                pineSnow.Emit(ep, 1);
            }
        }

        // ================================================================== звук
        private void StartBed()
        {
            SoundId id;
            switch (Current)
            {
                case ArenaWeatherKind.Sunny:
                case ArenaWeatherKind.Sunset: id = SoundId.AmbMeadow; break;
                case ArenaWeatherKind.CaveDust:
                case ArenaWeatherKind.CrystalResonance:
                case ArenaWeatherKind.UndergroundDraft: id = SoundId.AmbCave; break;
                case ArenaWeatherKind.Snowstorm: id = SoundId.AmbWind; break;
                case ArenaWeatherKind.Rain: id = SoundId.AmbRain; break;
                default: return;
            }
            var clip = AudioManager.Clip(id, out bedVolume);
            if (clip == null) return;
            bed = gameObject.AddComponent<AudioSource>();
            bed.clip = clip;
            bed.loop = true;
            bed.spatialBlend = 0f;
            bed.playOnAwake = false;
            bed.volume = 0f;
            bed.time = Random.Range(0f, clip.length * 0.9f);
            if (id == SoundId.AmbWind)
            {
                // Порыв «открывает» фильтр: в затишье ветер глухой, на пике — светлее, но без шипения.
                bedFilter = gameObject.AddComponent<AudioLowPassFilter>();
                bedFilter.cutoffFrequency = 900f;
                bedFilter.lowpassResonanceQ = 1f;
            }
            bed.Play();
        }

        private void UpdateBed()
        {
            if (bed == null) return;
            bedFade = Mathf.MoveTowards(bedFade, 1f, Time.unscaledDeltaTime / 1.5f);
            float v = bedVolume * AudioManager.MasterVolume * AudioManager.SfxVolume * bedFade;
            if (Current == ArenaWeatherKind.Snowstorm)
            {
                v *= 0.5f * (0.45f + gust * 0.55f);
                bed.pitch = 0.95f + gust * 0.1f;
                if (bedFilter != null) bedFilter.cutoffFrequency = Mathf.Lerp(700f, 2200f, gust);
            }
            if (Current == ArenaWeatherKind.Sunset) v *= 0.6f;
            bed.volume = v;
        }

        // ================================================================== шаги: следы, пыль, брызги
        private class Walker
        {
            public Vector3 last;
            public bool left;
        }

        private readonly Dictionary<Transform, Walker> walkers = new Dictionary<Transform, Walker>();
        private readonly List<Transform> actorBuffer = new List<Transform>();
        private readonly List<(Transform t, float born)> prints = new List<(Transform, float)>();
        private int printIndex;
        private const int MaxPrints = 120;
        private const float PrintLife = 10f;

        private void BuildSteps()
        {
            puffs = System("StepPuffs", mist, 200);
            Main(puffs, 0.6f, 1f, 0.35f, 0.6f, Color.white);
            Rate(puffs, 0f);
            FadeInOut(puffs);
            var pm = puffs.main;
            pm.gravityModifier = -0.02f;
            puffs.Play();

            splashes = System("StepSplashes", pixelAlpha, 300);
            Main(splashes, 0.3f, 0.5f, 0.05f, 0.09f, new Color(0.8f, 0.88f, 1f, 0.8f));
            Rate(splashes, 0f);
            var sm = splashes.main;
            sm.gravityModifier = 1.5f;
            splashes.Play();
        }

        private void UpdateSteps()
        {
            if (puffs == null) return;
            actorBuffer.Clear();
            var gm = GameManager.Instance;
            if (gm != null) foreach (var p in gm.Players) if (p != null && !p.IsDowned) actorBuffer.Add(p.transform);
            int playerCount = actorBuffer.Count;
            var bm = BattleManager.Instance;
            if (bm != null) foreach (var p in bm.EnemyHeroes) if (p != null && !p.IsDowned) actorBuffer.Add(p.transform);
            foreach (var e in EnemyAI.All) if (e != null && !e.IsDead) actorBuffer.Add(e.transform);

            for (int i = 0; i < actorBuffer.Count; i++)
            {
                var a = actorBuffer[i];
                if (!walkers.TryGetValue(a, out var w)) { walkers[a] = new Walker { last = a.position }; continue; }
                Vector3 d = a.position - w.last;
                d.y = 0f;
                if (d.sqrMagnitude > 9f) { w.last = a.position; continue; } // телепорт/рывок — не шаг
                if (d.sqrMagnitude < 0.75f * 0.75f) continue;
                w.last = a.position;
                w.left = !w.left;
                Step(a.position, d.normalized, w.left, i < playerCount);
            }

            // Следы бледнеют и исчезают.
            for (int i = 0; i < prints.Count; i++)
            {
                var (t, born) = prints[i];
                if (t == null || !t.gameObject.activeSelf) continue;
                float age = Time.time - born;
                if (age > PrintLife) { t.gameObject.SetActive(false); continue; }
                var r = t.GetComponent<MeshRenderer>();
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.75f, 0.55f * (1f - age / PrintLife)));
                r.SetPropertyBlock(mpb);
            }
        }

        private void Step(Vector3 pos, Vector3 dir, bool left, bool audible)
        {
            if (!Physics.Raycast(pos + Vector3.up * 1f, Vector3.down, out var hit, 3f, ArenaLayout.GroundMask, QueryTriggerInteraction.Ignore)) return;
            string surface = hit.collider.name;
            Vector3 p = hit.point;
            switch (Current)
            {
                case ArenaWeatherKind.Snowstorm:
                    if (surface.Contains("Snow"))
                    {
                        Footprint(p, hit.normal, dir, left);
                        Puff(p, new Color(0.95f, 0.97f, 1f, 0.35f), 2);
                        if (audible) AudioManager.PlayAt(SoundId.FootSnow, p, 0.7f);
                    }
                    else if (audible) AudioManager.PlayAt(SoundId.Footstep, p, 0.6f);
                    break;
                case ArenaWeatherKind.Rain:
                    var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
                    for (int i = 0; i < 6; i++)
                    {
                        ep.position = p + Vector3.up * 0.05f;
                        ep.velocity = new Vector3(Random.Range(-1f, 1f), Random.Range(1.5f, 2.8f), Random.Range(-1f, 1f));
                        splashes.Emit(ep, 1);
                    }
                    if (audible) AudioManager.PlayAt(SoundId.Splash, p, 0.45f, Random.Range(0.9f, 1.2f));
                    break;
                case ArenaWeatherKind.CaveDust:
                case ArenaWeatherKind.CrystalResonance:
                case ArenaWeatherKind.UndergroundDraft:
                    Puff(p, new Color(0.55f, 0.55f, 0.5f, 0.3f), 2);
                    if (audible) AudioManager.PlayAt(SoundId.Footstep, p, 0.6f, 0.9f);
                    break;
                default:
                    if (surface.Contains("Path") || surface.Contains("Dirt") || surface.Contains("Cobble")) Puff(p, new Color(0.75f, 0.62f, 0.45f, 0.35f), 2);
                    if (audible) AudioManager.PlayAt(SoundId.Footstep, p, 0.4f, 1.1f);
                    break;
            }
        }

        private void Puff(Vector3 p, Color c, int count)
        {
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false, startColor = c };
            for (int i = 0; i < count; i++)
            {
                ep.position = p + new Vector3(Random.Range(-0.2f, 0.2f), 0.15f, Random.Range(-0.2f, 0.2f));
                ep.velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.1f, 0.4f), Random.Range(-0.3f, 0.3f));
                puffs.Emit(ep, 1);
            }
        }

        private void Footprint(Vector3 p, Vector3 normal, Vector3 dir, bool left)
        {
            Transform t;
            if (prints.Count < MaxPrints)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Footprint";
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(transform, true);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = pixelAlpha;
                r.shadowCastingMode = ShadowCastingMode.Off;
                t = q.transform;
                prints.Add((t, Time.time));
            }
            else
            {
                t = prints[printIndex].t;
                prints[printIndex] = (t, Time.time);
                printIndex = (printIndex + 1) % MaxPrints;
            }
            t.gameObject.SetActive(true);
            Vector3 side = Vector3.Cross(Vector3.up, dir) * (left ? -0.13f : 0.13f);
            t.position = p + side + normal * 0.015f;
            t.rotation = Quaternion.LookRotation(-normal, dir);
            t.localScale = new Vector3(0.16f, 0.28f, 1f);
        }

        // ================================================================== живность
        private void Butterfly(int i)
        {
            Color[] colors = { new Color(1f, 0.6f, 0.15f), new Color(0.95f, 0.95f, 0.9f), new Color(0.35f, 0.6f, 1f), new Color(1f, 0.9f, 0.25f) };
            var home = new Vector3(Random.Range(area.min.x + 6f, area.max.x - 6f), floorY + 1f, Random.Range(area.min.z + 5f, area.max.z - 5f));
            ArenaCritter.Create(transform, ArenaCritter.Mode.Butterfly, pixelAlpha, colors[i % colors.Length], home, 4f, 0.22f);
        }

        private void Bat(int i)
        {
            var home = new Vector3(area.center.x + Random.Range(-6f, 6f), floorY + 6f, area.center.z + Random.Range(-4f, 4f));
            ArenaCritter.Create(transform, ArenaCritter.Mode.Bat, pixelAlpha, new Color(0.08f, 0.07f, 0.1f), home,
                Mathf.Min(area.extents.x, area.extents.z) * 0.7f, 0.45f);
        }

        // ================================================================== помощники
        private void AddSway(string nameContains, float stiffness, float phaseScale)
        {
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                if (tr.parent == null || tr.parent.name != "Props" || !tr.name.Contains(nameContains)) continue;
                swaying.Add((tr, tr.rotation, (tr.position.x * 0.37f + tr.position.z * 0.21f) * phaseScale, stiffness));
            }
        }

        private ParticleSystem System(string name, Material mat, int max)
        {
            var go = new GameObject("Weather_" + name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startSpeed = 0f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var sh = ps.shape;
            sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 10f;
            return ps;
        }

        private static void Prewarm(ParticleSystem ps, float seconds)
        {
            ps.Simulate(seconds, true, true);
            ps.Play();
        }

        private static void Box(ParticleSystem ps, Vector3 worldCenter, Vector3 size)
        {
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.position = ps.transform.InverseTransformPoint(worldCenter);
            sh.scale = size;
        }

        private static void Main(ParticleSystem ps, float lifeMin, float lifeMax, float sizeMin, float sizeMax, Color color)
        {
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            m.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            m.startColor = color;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        }

        private static void Rate(ParticleSystem ps, float rate)
        {
            var e = ps.emission;
            e.enabled = true;
            e.rateOverTime = rate;
        }

        private static void Noise(ParticleSystem ps, float strength, float frequency)
        {
            var n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.scrollSpeed = 0.2f;
            n.quality = ParticleSystemNoiseQuality.Medium;
        }

        /// <summary>Размер 0 → 1 → 0: вспышка (блики, колечки дождя).</summary>
        private static void Pulse(ParticleSystem ps)
        {
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));
        }

        private static void FadeInOut(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }
    }
}
