using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DungeonJam
{
    // Диалоги (окно внизу с печатью по буквам и «бормотанием»), короткие реплики сверху,
    // затемнение/вспышка экрана и крупные подписи для катсцен. Строится кодом, как HUD.
    public class DialogueUI : MonoBehaviour
    {
        public static DialogueUI Instance { get; private set; }

        public float charsPerSecond = 42f;
        public float skipHoldTime = 0.7f;

        public bool IsModalActive { get; private set; }

        private struct Bark
        {
            public string speaker, text;
            public Color color;
            public float pitch, seconds;
        }

        private Transform root;
        private GameObject panel;
        private Text speakerText, bodyText, nextHint, skipText;
        private Image accent, skipFill;
        private GameObject barkPanel;
        private Text barkText;
        private Image barkAccent;
        private Image fader;
        private Text caption;
        private readonly Queue<Bark> barks = new Queue<Bark>();
        private bool barkRunning;
        private float skipHeld;

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------- Построение ----------------
        private void Build()
        {
            var cgo = new GameObject("Dialogue Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root = cgo.transform;

            // Окно диалога
            var bg = HUD.Img("DialoguePanel", root, new Color(0.02f, 0.02f, 0.035f, 0.92f));
            panel = bg.gameObject;
            HUD.Place(bg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 215f), new Vector2(1240f, 178f), new Vector2(0.5f, 0f));
            accent = HUD.Img("Accent", bg.rectTransform, Color.white);
            HUD.Place(accent.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, 178f), new Vector2(0f, 0.5f));
            var top = HUD.Img("TopLine", bg.rectTransform, new Color(1f, 1f, 1f, 0.08f));
            HUD.Place(top.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1240f, 2f), new Vector2(0.5f, 1f));
            speakerText = HUD.Txt("Speaker", bg.rectTransform, "", 28, TextAnchor.UpperLeft, Color.white);
            HUD.Stretch(speakerText.rectTransform, 34f, 14f, 30f, 130f);
            bodyText = HUD.Txt("Body", bg.rectTransform, "", 32, TextAnchor.UpperLeft, new Color(0.95f, 0.93f, 0.88f));
            HUD.Stretch(bodyText.rectTransform, 34f, 56f, 40f, 26f);
            nextHint = HUD.Txt("Next", bg.rectTransform, "Enter / A  »", 18, TextAnchor.LowerRight, new Color(1f, 0.85f, 0.5f));
            HUD.Stretch(nextHint.rectTransform, 30f, 30f, 22f, 10f);
            skipText = HUD.Txt("Skip", bg.rectTransform, "удерживайте Esc / B — пропустить", 15, TextAnchor.LowerLeft, new Color(0.6f, 0.6f, 0.65f));
            HUD.Stretch(skipText.rectTransform, 34f, 30f, 30f, 10f);
            skipFill = HUD.Img("SkipFill", bg.rectTransform, new Color(1f, 0.85f, 0.4f, 0.8f));
            HUD.Place(skipFill.rectTransform, new Vector2(0f, 0f), Vector2.zero, new Vector2(0f, 3f), new Vector2(0f, 0f));
            panel.SetActive(false);

            // Короткие реплики сверху
            var bp = HUD.Img("BarkPanel", root, new Color(0.02f, 0.02f, 0.035f, 0.82f));
            barkPanel = bp.gameObject;
            HUD.Place(bp.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1100f, 74f), new Vector2(0.5f, 1f));
            barkAccent = HUD.Img("Accent", bp.rectTransform, Color.white);
            HUD.Place(barkAccent.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 74f), new Vector2(0f, 0.5f));
            barkText = HUD.Txt("Text", bp.rectTransform, "", 25, TextAnchor.MiddleLeft, Color.white);
            HUD.Stretch(barkText.rectTransform, 26f, 6f, 20f, 6f);
            barkPanel.SetActive(false);

            // Затемнение и подпись
            fader = HUD.Img("Fader", root, new Color(0f, 0f, 0f, 0f));
            HUD.Stretch(fader.rectTransform, 0f, 0f, 0f, 0f);
            caption = HUD.Txt("Caption", root, "", 46, TextAnchor.MiddleCenter, new Color(0.9f, 0.85f, 0.75f, 0f));
            HUD.Place(caption.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 200f));
        }

        // ---------------- Диалоги ----------------
        /// <summary>Запуск диалога. format подставляет {enemy}/{item}. Для Bark возвращается сразу.</summary>
        /// <summary>Реплика появилась на экране (имя говорящего) — призраки-компаньоны подсвечиваются.</summary>
        public static event Action<string> LineShown;

        public Coroutine Play(DialogueDefinition def, Func<string, string> format = null) => StartCoroutine(PlayRoutine(def, format));

        /// <summary>Быстрый модальный диалог одного говорящего (реплики NPC без отдельного ассета).</summary>
        public IEnumerator Say(string speaker, Color color, string[] lines, float pitch = 1f, Func<string, string> format = null)
        {
            if (lines == null || lines.Length == 0) yield break;
            var def = ScriptableObject.CreateInstance<DialogueDefinition>();
            def.mode = DialogueMode.Modal;
            def.lines = new DialogueDefinition.Line[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                def.lines[i] = new DialogueDefinition.Line { speaker = speaker, color = color, voicePitch = pitch, text = lines[i] };
            yield return PlayRoutine(def, format);
            Destroy(def);
        }

        public IEnumerator PlayRoutine(DialogueDefinition def, Func<string, string> format = null)
        {
            if (def == null || def.lines == null || def.lines.Length == 0) yield break;
            if (def.mode == DialogueMode.Bark)
            {
                foreach (var l in def.lines) ShowBark(l.speaker, l.color, Format(l.text, format), l.voicePitch, def.barkSeconds);
                yield break;
            }

            while (IsModalActive) yield return null;
            IsModalActive = true;
            var gm = GameManager.Instance;
            bool freeze = def.mode == DialogueMode.Modal && gm != null;
            if (freeze) gm.BeginCutscene();
            AudioManager.Duck(true);
            panel.SetActive(true);
            skipHeld = 0f;
            bool skipped = false;
            float guard = Time.unscaledTime + 0.3f;

            foreach (var line in def.lines)
            {
                string full = Format(line.text, format) ?? "";
                speakerText.text = line.speaker;
                speakerText.color = line.color;
                LineShown?.Invoke(line.speaker);
                accent.color = line.color;
                nextHint.enabled = false;
                float shown = 0f;
                int lastBlip = 0;
                while (shown < full.Length)
                {
                    if (UpdateSkip()) { skipped = true; break; }
                    shown += Time.unscaledDeltaTime * charsPerSecond;
                    if (Time.unscaledTime > guard && AdvancePressed()) shown = full.Length;
                    int n = Mathf.Min(full.Length, Mathf.FloorToInt(shown));
                    bodyText.text = full.Substring(0, n);
                    if (n - lastBlip >= 2 && n < full.Length && !char.IsWhiteSpace(full[n - 1]))
                    {
                        lastBlip = n;
                        AudioManager.Play(SoundId.TypeBlip, 0.8f, line.voicePitch);
                    }
                    yield return null;
                }
                if (skipped) break;
                bodyText.text = full;
                nextHint.enabled = true;
                guard = Mathf.Max(guard, Time.unscaledTime + 0.15f);
                while (true)
                {
                    if (UpdateSkip()) { skipped = true; break; }
                    nextHint.color = new Color(1f, 0.85f, 0.5f, 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f));
                    if (Time.unscaledTime > guard && AdvancePressed()) break;
                    yield return null;
                }
                if (skipped) break;
                AudioManager.Play(SoundId.UiMove, 0.6f);
                guard = Time.unscaledTime + 0.12f;
            }

            panel.SetActive(false);
            skipFill.rectTransform.sizeDelta = new Vector2(0f, 3f);
            AudioManager.Duck(false);
            if (freeze && gm != null) gm.EndCutscene();
            IsModalActive = false;
        }

        private static string Format(string text, Func<string, string> format) => format != null ? format(text) : text;

        private static bool AdvancePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)) return true;
            var ms = Mouse.current;
            if (ms != null && ms.leftButton.wasPressedThisFrame) return true;
            foreach (var pad in Gamepad.all)
                if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) return true;
            return false;
        }

        public static bool SkipHeld()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.isPressed) return true;
            foreach (var pad in Gamepad.all)
                if (pad.buttonEast.isPressed || pad.selectButton.isPressed) return true;
            return false;
        }

        private bool UpdateSkip()
        {
            skipHeld = SkipHeld() ? skipHeld + Time.unscaledDeltaTime : 0f;
            skipFill.rectTransform.sizeDelta = new Vector2(1240f * Mathf.Clamp01(skipHeld / skipHoldTime), 3f);
            return skipHeld >= skipHoldTime;
        }

        // ---------------- Короткие реплики ----------------
        public void ShowBark(string speaker, Color color, string text, float pitch = 1f, float seconds = 3.2f)
        {
            if (string.IsNullOrEmpty(text)) return;
            barks.Enqueue(new Bark { speaker = speaker, color = color, text = text, pitch = pitch, seconds = seconds });
            if (!barkRunning) StartCoroutine(BarkRoutine());
        }

        private IEnumerator BarkRoutine()
        {
            barkRunning = true;
            while (barks.Count > 0)
            {
                var b = barks.Dequeue();
                barkPanel.SetActive(true);
                barkAccent.color = b.color;
                LineShown?.Invoke(b.speaker);
                string head = $"<color=#{ColorUtility.ToHtmlStringRGB(b.color)}><b>{b.speaker}:</b></color>  ";
                float shown = 0f;
                int lastBlip = 0;
                while (shown < b.text.Length)
                {
                    shown += Time.unscaledDeltaTime * charsPerSecond * 1.4f;
                    int n = Mathf.Min(b.text.Length, Mathf.FloorToInt(shown));
                    barkText.text = head + b.text.Substring(0, n);
                    if (n - lastBlip >= 3 && n < b.text.Length && !char.IsWhiteSpace(b.text[n - 1]))
                    {
                        lastBlip = n;
                        AudioManager.Play(SoundId.TypeBlip, 0.45f, b.pitch);
                    }
                    yield return null;
                }
                barkText.text = head + b.text;
                float t = 0f;
                while (t < b.seconds)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            barkPanel.SetActive(false);
            barkRunning = false;
        }

        // ---------------- Экран ----------------
        public void SetFade(Color color, float alpha)
        {
            color.a = alpha;
            fader.color = color;
        }

        public IEnumerator FadeTo(Color color, float alpha, float duration)
        {
            float start = fader.color.a;
            Color baseColor = color;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                baseColor.a = Mathf.Lerp(start, alpha, Mathf.Clamp01(t / Mathf.Max(0.01f, duration)));
                fader.color = baseColor;
                yield return null;
            }
            baseColor.a = alpha;
            fader.color = baseColor;
        }

        public IEnumerator Caption(string text, float hold, float fade = 0.6f)
        {
            caption.text = text;
            Color c = caption.color;
            for (float t = 0f; t < fade; t += Time.unscaledDeltaTime) { c.a = t / fade; caption.color = c; yield return null; }
            c.a = 1f;
            caption.color = c;
            for (float t = 0f; t < hold; t += Time.unscaledDeltaTime) yield return null;
            for (float t = 0f; t < fade; t += Time.unscaledDeltaTime) { c.a = 1f - t / fade; caption.color = c; yield return null; }
            c.a = 0f;
            caption.color = c;
        }
    }
}
