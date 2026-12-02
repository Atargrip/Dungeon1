using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Сюжет «Расколотый герой»: пролог с обучением → Раскол (замедление, вспышка, люк) → лобби осколков →
    // реплики на этажах → мини-боссы в вашем шмоте → босс → финал. Плюс музыка по состоянию игры.
    public class StoryDirector : MonoBehaviour
    {
        public static StoryDirector Instance { get; private set; }

        [Header("Пролог")]
        public DialogueDefinition prologueIntro;
        public DialogueDefinition prologueBossSighted;
        public DialogueDefinition prologueBossHalf;
        public DialogueDefinition prologueShatter;
        [Tooltip("Доля HP босса, на которой случается Раскол")]
        [Range(0.05f, 0.5f)] public float shatterThreshold = 0.12f;
        [Tooltip("Если игрок долго бьёт босса — Раскол наступает принудительно, сек")]
        public float prologueTimeout = 50f;
        public string[] lostItemsText = { "Клинок Легенды — расколот!", "Доспех Легенды — потерян!", "Сила Легенды — рассеяна!" };
        [TextArea] public string fallCaption = "Где-то на самом дне подземелья...";

        [Header("Забег")]
        public DialogueDefinition floor1Intro;
        public DialogueDefinition floor2Intro;
        public DialogueDefinition floor3Intro;
        public DialogueDefinition bossEncounter;
        public DialogueDefinition victory;
        [Tooltip("{enemy} — кто несёт, {item} — что")]
        public DialogueDefinition relicSpotted;
        [Tooltip("{item} — что вернули")]
        public DialogueDefinition relicRecovered;
        [TextArea] public string[] defeatTaunts = { "Вниз! В яму! Снова!", "Мусор — в мусорку.", "Приходите ещё. Хотя нет, не приходите." };

        public string DefeatTaunt { get; private set; } = "";

        private GameManager gm;
        private DialogueUI ui;
        private TutorialHints tutorial;
        private bool prologueStarted, bossEncountered, bossActive;
        private int introShownFor = -1;
        private readonly HashSet<EquipmentDefinition> recovered = new HashSet<EquipmentDefinition>();

        private void Awake() => Instance = this;

        private void Start()
        {
            gm = GameManager.Instance;
            ui = DialogueUI.Instance;
            tutorial = TutorialHints.Instance;
            if (gm == null || ui == null) { enabled = false; return; }
            gm.StateChanged += OnStateChanged;
            gm.EnemyKilled += OnEnemyKilled;
            EnemyAI.RelicSpotted += OnRelicSpotted;
            Equipment.AnyEquipped += OnEquipped;
            AudioManager.SetAmbient(true);
            OnStateChanged();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            EnemyAI.RelicSpotted -= OnRelicSpotted;
            Equipment.AnyEquipped -= OnEquipped;
            if (gm == null) return;
            gm.StateChanged -= OnStateChanged;
            gm.EnemyKilled -= OnEnemyKilled;
            if (Time.timeScale < 1f) Time.timeScale = 1f;
            AudioManager.SetSlowMo(false);
        }

        // ---------------- Состояния и музыка ----------------
        private void OnStateChanged()
        {
            UpdateMusic();
            switch (gm.State)
            {
                case GameState.Playing:
                    if (gm.InPrologue)
                    {
                        if (!prologueStarted)
                        {
                            prologueStarted = true;
                            StartCoroutine(PrologueRoutine());
                        }
                    }
                    else if (introShownFor != gm.LevelIndex)
                    {
                        introShownFor = gm.LevelIndex;
                        StartCoroutine(FloorIntro(gm.LevelIndex));
                    }
                    break;
                case GameState.GameOver:
                    DefeatTaunt = defeatTaunts != null && defeatTaunts.Length > 0 ? defeatTaunts[Random.Range(0, defeatTaunts.Length)] : "";
                    AudioManager.Play(SoundId.Defeat);
                    break;
                case GameState.Victory:
                    AudioManager.Play(SoundId.Victory);
                    break;
            }
        }

        private void UpdateMusic()
        {
            switch (gm.State)
            {
                case GameState.Lobby:
                    AudioManager.PlayMusic(SoundId.MusicMenu);
                    break;
                case GameState.GameOver:
                case GameState.Victory:
                    AudioManager.PlayMusic(null, 0.8f);
                    break;
                default:
                    AudioManager.PlayMusic(gm.InPrologue ? SoundId.MusicPrologue : bossActive ? SoundId.MusicBoss : SoundId.MusicExplore);
                    break;
            }
        }

        private void Update()
        {
            if (gm == null || gm.InPrologue) return;
            bool active = false;
            EnemyAI boss = null;
            foreach (var e in EnemyAI.All)
            {
                if (e == null || e.IsDead || e.definition == null || !e.definition.isBoss || !e.IsAggro) continue;
                active = true;
                boss = e;
                break;
            }
            if (active != bossActive)
            {
                bossActive = active;
                UpdateMusic();
            }
            if (boss != null && !bossEncountered && gm.State == GameState.Playing)
            {
                bossEncountered = true;
                AudioManager.PlayAt(SoundId.BossRoar, boss.transform.position);
                Juice.Shake(0.4f, 0.4f);
                ui.Play(bossEncounter);
            }
        }

        private IEnumerator FloorIntro(int floor)
        {
            while (SoulFall.Running) yield return null;
            yield return new WaitForSecondsRealtime(0.9f);
            var def = floor == 0 ? floor1Intro : floor == 1 ? floor2Intro : floor3Intro;
            if (def != null && gm.State == GameState.Playing) ui.Play(def);
        }

        // ---------------- Пролог ----------------
        private IEnumerator PrologueRoutine()
        {
            var hero = gm.Players.Count > 0 ? gm.Players[0] : null;
            if (hero == null) yield break;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return ui.PlayRoutine(prologueIntro);
            if (tutorial != null) tutorial.StartPrologue(hero);

            EnemyAI boss = null;
            bool sighted = false, half = false, skip = false;
            float engagedAt = 0f, skipTimer = 0f;
            while (true)
            {
                if (boss == null)
                {
                    boss = FindBoss();
                    if (boss != null) boss.Health.DeathFloor = boss.Health.Max * Mathf.Max(0.02f, shatterThreshold * 0.5f);
                }

                skipTimer = DialogueUI.SkipHeld() && !ui.IsModalActive ? skipTimer + Time.unscaledDeltaTime : 0f;
                if (skipTimer > 1f) { skip = true; break; }

                if (hero.Health.Normalized < 0.5f) hero.Health.Heal(hero.Health.Max * 0.5f, false);

                if (boss != null)
                {
                    if (!sighted && boss.IsAggro)
                    {
                        sighted = true;
                        engagedAt = Time.time;
                        AudioManager.PlayAt(SoundId.BossRoar, boss.transform.position);
                        ui.Play(prologueBossSighted);
                    }
                    if (!half && boss.Health.Normalized <= 0.55f)
                    {
                        half = true;
                        ui.Play(prologueBossHalf);
                    }
                    if (boss.Health.Normalized <= shatterThreshold) break;
                    if (sighted && Time.time - engagedAt > prologueTimeout) break;
                }
                yield return null;
            }

            if (tutorial != null) tutorial.StopPrologue();
            if (skip || boss == null) yield return SkipPrologue();
            else yield return ShatterRoutine(hero, boss);
        }

        private static EnemyAI FindBoss()
        {
            foreach (var e in EnemyAI.All)
                if (e != null && e.definition != null && e.definition.isBoss && !e.IsDead) return e;
            return null;
        }

        private IEnumerator SkipPrologue()
        {
            yield return ui.FadeTo(Color.black, 1f, 0.5f);
            Time.timeScale = 1f;
            gm.EndPrologue();
            yield return ui.FadeTo(Color.black, 0f, 0.6f);
        }

        private IEnumerator ShatterRoutine(PlayerController hero, EnemyAI boss)
        {
            boss.Health.Invulnerable = true;
            hero.InputLocked = true;
            hero.Health.Invulnerable = true;
            AudioManager.PlayAt(SoundId.BossRoar, boss.transform.position);
            Juice.Shake(0.5f, 0.5f);

            // Время замедляется.
            AudioManager.SetSlowMo(true);
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                Time.timeScale = Mathf.Lerp(1f, 0.15f, t / 0.5f);
                yield return null;
            }
            Time.timeScale = 0.15f;

            yield return ui.PlayRoutine(prologueShatter);
            Time.timeScale = 0.15f; // на случай, если хит-стоп вернул 1

            // РАСКОЛ
            Vector3 pos = hero.transform.position;
            AudioManager.Play(SoundId.Shatter);
            ui.SetFade(Color.white, 0.95f);
            StartCoroutine(ui.FadeTo(Color.white, 0f, 1f));
            Juice.Shake(0.8f, 0.9f);
            VFX.Ring(pos, 7f, new Color(4f, 3f, 1f), 0.5f);
            if (hero.visual != null) hero.visual.gameObject.SetActive(false);
            if (hero.ringRenderer != null) hero.ringRenderer.enabled = false;
            foreach (var l in hero.GetComponentsInChildren<Light>()) l.enabled = false;
            StartCoroutine(ShardsRoutine(pos));
            for (int i = 0; i < lostItemsText.Length; i++)
                DamageNumbers.Spawn(pos + Vector3.up * (3f + i * 0.8f), lostItemsText[i], new Color(1f, 0.75f, 0.3f), 1.3f);
            yield return new WaitForSecondsRealtime(1.3f);

            // Люк в полу
            AudioManager.Play(SoundId.Fall);
            VFX.Burst(pos + Vector3.up * 0.04f, 0.3f, 3.5f, Color.black, 0.25f, PrimitiveType.Cylinder, 0.01f);
            yield return new WaitForSecondsRealtime(1.2f);

            yield return ui.FadeTo(Color.black, 1f, 0.8f);
            Time.timeScale = 1f;
            AudioManager.SetSlowMo(false);
            gm.EndPrologue();
            yield return ui.Caption(fallCaption, 1.4f);
            yield return ui.FadeTo(Color.black, 0f, 1f);
        }

        /// <summary>Три осколка героя (цвета классов) разлетаются и падают в люк.</summary>
        private IEnumerator ShardsRoutine(Vector3 center)
        {
            var colors = new List<Color>();
            if (gm.classes != null) foreach (var c in gm.classes) if (c != null) colors.Add(c.color);
            if (colors.Count == 0) colors.AddRange(new[] { Color.red, Color.green, Color.blue });

            var shards = new List<Transform>();
            foreach (var c in colors)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.name = "HeroShard";
                go.transform.position = center + Vector3.up * 1.2f;
                go.transform.localScale = Vector3.one * 0.55f;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = VFX.CreateMaterial(c * 4f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(go.transform, false);
                light.type = LightType.Point;
                light.color = c;
                light.intensity = 5f;
                light.range = 5f;
                shards.Add(go.transform);
            }

            const float fly = 1f, drop = 1.3f;
            for (float t = 0f; t < fly + drop; t += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < shards.Count; i++)
                {
                    float a = (i / (float)shards.Count) * Mathf.PI * 2f + t * 2.5f;
                    Vector3 p;
                    if (t < fly)
                    {
                        float k = Mathf.SmoothStep(0f, 1f, t / fly);
                        p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (3f * k) + Vector3.up * (1.2f + 1.6f * k);
                    }
                    else
                    {
                        float k = (t - fly) / drop;
                        p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (3f * (1f - k)) + Vector3.up * Mathf.Lerp(2.8f, -4f, k * k);
                    }
                    shards[i].position = p;
                }
                yield return null;
            }
            foreach (var s in shards) if (s != null) Destroy(s.gameObject);
        }

        // ---------------- Забег ----------------
        private void OnEnemyKilled(EnemyAI e)
        {
            if (gm.InPrologue || e == null || e.definition == null || !e.definition.isBoss) return;
            StartCoroutine(VictoryRoutine());
        }

        private IEnumerator VictoryRoutine()
        {
            yield return new WaitForSecondsRealtime(1.4f);
            yield return ui.PlayRoutine(victory);
            gm.ShowMessage("Парадная дверь открыта — на поверхность!");
        }

        private void OnRelicSpotted(EnemyAI e)
        {
            if (gm.InPrologue || e == null || e.RelicItem == null) return;
            string enemy = e.definition != null ? e.definition.displayName.ToLowerInvariant() : "монстр";
            string item = e.RelicItem.displayName;
            ui.Play(relicSpotted, s => s.Replace("{enemy}", enemy).Replace("{item}", item));
        }

        private void OnEquipped(PlayerController p, EquipmentInstance item)
        {
            if (gm.InPrologue || item == null || item.def == null || recovered.Contains(item.def) || !IsRelic(item.def)) return;
            recovered.Add(item.def);
            string name = item.def.displayName;
            ui.Play(relicRecovered, s => s.Replace("{item}", name));
        }

        private bool IsRelic(EquipmentDefinition def)
        {
            if (gm.levels == null) return false;
            foreach (var l in gm.levels)
                if (l != null && l.relicPool != null)
                    foreach (var r in l.relicPool)
                        if (r == def) return true;
            return false;
        }
    }
}
