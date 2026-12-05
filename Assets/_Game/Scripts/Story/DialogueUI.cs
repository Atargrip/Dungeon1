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
        private Text speakerText, bodyText;
        private PromptText nextHint, skipText;
        private Image accent, skipFill;
        private RectTransform portraitBox, barkPortraitBox;
        private Image portraitBg, barkPortraitBg;
        private RawImage portraitImg, barkPortraitImg;
        private GameObject barkPanel;
        private Text barkText;
        private Image barkAccent;
        private const float PanelW = 1300f, PanelH = 214f, PortraitW = 236f;
        private Image fader;
        private Text caption;
        private GameObject letter;
        private Image letterDim, letterPaper;
        private Text letterTitle, letterBody, letterSign;
        private PromptText letterHint;
        private int bodyMax, barkMax, letterMax; // заданные размеры шрифта — Fit уменьшает от них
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

            // Окно диалога: рамка в стиле карт, слева живой портрет говорящего (голова выглядывает над рамкой).
            var bg = UIStyle.Panel("DialoguePanel", root, FrameKind.Bronze);
            panel = bg.gameObject;
            HUD.Place(bg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(PanelW, PanelH), new Vector2(0.5f, 0f));
            portraitBox = UIStyle.Panel("PortraitBox", bg.rectTransform, FrameKind.Gold, 2f).rectTransform;
            HUD.Place(portraitBox, new Vector2(0f, 0f), new Vector2(22f, 20f), new Vector2(PortraitW - 30f, PanelH - 40f), new Vector2(0f, 0f));
            portraitBg = HUD.Img("PortraitBg", portraitBox, Color.white);
            portraitBg.sprite = UIStyle.FadeSprite();
            HUD.Stretch(portraitBg.rectTransform, 8f, 8f, 8f, 8f);
            portraitImg = NewRaw("Portrait", portraitBox);
            HUD.Place(portraitImg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(PortraitW + 14f, PortraitW + 14f), new Vector2(0.5f, 0f));
            speakerText = HUD.Txt("Speaker", bg.rectTransform, "", 32, TextAnchor.UpperLeft, Color.white);
            GameFont.MakeTitle(speakerText, 32);
            HUD.Stretch(speakerText.rectTransform, 40f, 22f, 40f, PanelH - 66f);
            accent = HUD.Img("Accent", speakerText.rectTransform, Color.white);
            HUD.Place(accent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, -4f), new Vector2(260f, 2f), new Vector2(0f, 0f));
            accent.sprite = UIStyle.FadeSprite();
            bodyText = HUD.Txt("Body", bg.rectTransform, "", 31, TextAnchor.UpperLeft, UIStyle.TextColor);
            HUD.Stretch(bodyText.rectTransform, 40f, 72f, 44f, 42f);
            nextHint = PromptText.Create(bg.rectTransform, 20, UIStyle.KeyColor, TextAnchor.LowerRight);
            HUD.Place(nextHint.Rect, new Vector2(1f, 0f), new Vector2(-30f, 12f), new Vector2(10f, 10f), new Vector2(1f, 0f));
            nextHint.Set("{confirm} »");
            skipText = PromptText.Create(bg.rectTransform, 18, new Color(0.82f, 0.8f, 0.76f), TextAnchor.LowerLeft);
            HUD.Place(skipText.Rect, new Vector2(0f, 0f), new Vector2(40f, 12f), new Vector2(10f, 10f), new Vector2(0f, 0f));
            skipText.Set("удерживайте {back} — пропустить");
            skipFill = HUD.Img("SkipFill", bg.rectTransform, new Color(1f, 0.85f, 0.4f, 0.8f));
            HUD.Place(skipFill.rectTransform, new Vector2(0f, 0f), new Vector2(10f, 10f), new Vector2(0f, 3f), new Vector2(0f, 0f));
            panel.SetActive(false);

            // Короткие реплики сверху
            var bp = UIStyle.Panel("BarkPanel", root, FrameKind.Bronze, 2f);
            barkPanel = bp.gameObject;
            HUD.Place(bp.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(1120f, 88f), new Vector2(0.5f, 1f));
            barkPortraitBox = UIStyle.Panel("PortraitBox", bp.rectTransform, FrameKind.Gold, 2f).rectTransform;
            HUD.Place(barkPortraitBox, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(68f, 68f), new Vector2(0f, 0.5f));
            barkPortraitBg = HUD.Img("PortraitBg", barkPortraitBox, Color.white);
            barkPortraitBg.sprite = UIStyle.FadeSprite();
            HUD.Stretch(barkPortraitBg.rectTransform, 6f, 6f, 6f, 6f);
            barkPortraitImg = NewRaw("Portrait", barkPortraitBox);
            HUD.Stretch(barkPortraitImg.rectTransform, 4f, 4f, 4f, 4f);
            barkAccent = HUD.Img("Accent", bp.rectTransform, Color.clear);
            barkText = HUD.Txt("Text", bp.rectTransform, "", 25, TextAnchor.MiddleLeft, Color.white);
            HUD.Stretch(barkText.rectTransform, 26f, 8f, 24f, 8f);
            barkPanel.SetActive(false);
            bodyMax = bodyText.fontSize;
            barkMax = barkText.fontSize;

            BuildLetter();

            // Затемнение и подпись
            fader = HUD.Img("Fader", root, new Color(0f, 0f, 0f, 0f));
            HUD.Stretch(fader.rectTransform, 0f, 0f, 0f, 0f);
            caption = HUD.Txt("Caption", root, "", 46, TextAnchor.MiddleCenter, new Color(0.9f, 0.85f, 0.75f, 0f));
            HUD.Place(caption.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 200f));
        }

        private static RawImage NewRaw(string name, Transform parent)
        {
            var r = HUD.NewRect(name, parent).gameObject.AddComponent<RawImage>();
            r.raycastTarget = false;
            return r;
        }

        /// <summary>Портрет говорящего: живая модель, если она известна. Возвращает слот (или null — окно без портрета).</summary>
        private PortraitSlot ShowPortrait(DialogueDefinition.Line line, string speaker, Color color, bool bark)
        {
            var prefab = line != null && line.portrait != null ? line.portrait : SpeakerPortraits.Find(speaker);
            var slot = PortraitStage.Get(prefab);
            var box = bark ? barkPortraitBox : portraitBox;
            box.gameObject.SetActive(slot != null);
            if (slot != null)
            {
                slot.Touch();
                (bark ? barkPortraitImg : portraitImg).texture = slot.Texture;
                (bark ? barkPortraitBg : portraitBg).color = Color.Lerp(new Color(0.12f, 0.1f, 0.09f), color, 0.35f);
            }
            float left = slot != null ? (bark ? 96f : PortraitW + 22f) : (bark ? 26f : 40f);
            if (bark)
            {
                var r = barkText.rectTransform;
                r.offsetMin = new Vector2(left, r.offsetMin.y);
            }
            else
            {
                foreach (var t in new[] { speakerText.rectTransform, bodyText.rectTransform })
                    t.offsetMin = new Vector2(left, t.offsetMin.y);
                skipText.Rect.anchoredPosition = new Vector2(left, skipText.Rect.anchoredPosition.y);
            }
            return slot;
        }

        // Письмо на пергаменте (Resources/UI/Parchment): затемнение, лист по центру, текст тёмными чернилами.
        private void BuildLetter()
        {
            letterDim = HUD.Img("LetterDim", root, new Color(0.03f, 0.02f, 0.01f, 0f));
            HUD.Stretch(letterDim.rectTransform, 0f, 0f, 0f, 0f);
            letter = letterDim.gameObject;
            letterPaper = HUD.Img("Paper", letterDim.rectTransform, Color.white);
            letterPaper.sprite = Resources.Load<Sprite>("UI/Parchment");
            letterPaper.preserveAspect = true;
            HUD.Place(letterPaper.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 28f), new Vector2(880f, 880f));
            var ink = new Color(0.27f, 0.15f, 0.07f);
            var paper = letterPaper.rectTransform;
            // Поля листа: рамка ~11%, печать занимает правый нижний угол (~30% × 27%).
            letterTitle = HUD.Txt("Title", paper, "", 26, TextAnchor.UpperLeft, ink);
            GameFont.MakeTitle(letterTitle, 26);
            HUD.Stretch(letterTitle.rectTransform, 122f, 115f, 122f, 715f);
            letterBody = HUD.Txt("Body", paper, "", 30, TextAnchor.UpperLeft, ink);
            letterBody.lineSpacing = 1f;
            HUD.Stretch(letterBody.rectTransform, 122f, 172f, 122f, 250f);
            letterSign = HUD.Txt("Sign", paper, "", 32, TextAnchor.MiddleRight, new Color(0.42f, 0.1f, 0.06f));
            HUD.Stretch(letterSign.rectTransform, 122f, 665f, 290f, 165f);
            // Чернила на пергаменте — без чёрной обводки HUD: на мелком кегле она сливает буквы в жирное пятно.
            foreach (var t in new[] { letterTitle, letterBody, letterSign })
            {
                var o = t.GetComponent<Outline>();
                if (o != null) Destroy(o);
            }
            letterHint = PromptText.Create(letterDim.rectTransform, 24, new Color(1f, 0.85f, 0.5f), TextAnchor.LowerCenter);
            HUD.Place(letterHint.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(10f, 10f), new Vector2(0.5f, 0f));
            letter.SetActive(false);
            letterMax = letterBody.fontSize;
        }

        /// <summary>Письмо на весь экран: лист разворачивается, текст «пишется», A / Enter — дописать и сложить.</summary>
        public IEnumerator ShowLetter(string title, string body, string signature)
        {
            while (IsModalActive) yield return null;
            IsModalActive = true;
            var gm = GameManager.Instance;
            if (gm != null) gm.BeginCutscene();
            AudioManager.Duck(true);
            letter.SetActive(true);
            letterTitle.text = title;
            letterBody.text = "";
            GameFont.Fit(letterBody, body, letterMax, 16);
            letterSign.text = "";
            letterHint.Set("");
            letterHint.Alpha = 1f;
            var paper = letterPaper.rectTransform;
            AudioManager.Play(SoundId.UiMove, 0.8f, 0.55f);

            // Разворачивается: из маленького и наклонённого — в ровный лист.
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.5f);
                letterDim.color = new Color(0.03f, 0.02f, 0.01f, 0.86f * k);
                paper.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, k);
                paper.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-8f, 0f, k));
                letterPaper.color = new Color(1f, 1f, 1f, k);
                yield return null;
            }
            paper.localScale = Vector3.one;
            paper.localRotation = Quaternion.identity;
            letterPaper.color = Color.white;

            skipHeld = 0f;
            bool skipped = false;
            float guard = Time.unscaledTime + 0.3f;
            float shown = 0f;
            int lastBlip = 0;
            body = body ?? "";
            letterHint.Set("{confirm} дописать      удерживайте {back} — пропустить");
            while (shown < body.Length)
            {
                if (UpdateSkip()) { skipped = true; break; }
                shown += Time.unscaledDeltaTime * charsPerSecond * 1.2f;
                if (Time.unscaledTime > guard && AdvancePressed()) shown = body.Length;
                int n = Mathf.Min(body.Length, Mathf.FloorToInt(shown));
                letterBody.text = body.Substring(0, n);
                if (n - lastBlip >= 3 && n < body.Length && !char.IsWhiteSpace(body[n - 1]))
                {
                    lastBlip = n;
                    AudioManager.Play(SoundId.TypeBlip, 0.4f, 0.7f);
                }
                yield return null;
            }
            letterBody.text = body;
            if (!skipped)
            {
                // Подпись проступает чернилами.
                for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
                {
                    letterSign.text = signature;
                    var c = letterSign.color;
                    c.a = t / 0.6f;
                    letterSign.color = c;
                    yield return null;
                }
                var sc = letterSign.color;
                sc.a = 1f;
                letterSign.color = sc;
                guard = Mathf.Max(guard, Time.unscaledTime + 0.25f);
                while (true)
                {
                    if (UpdateSkip()) break;
                    letterHint.Set("{confirm} сложить письмо");
                    letterHint.Alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f);
                    if (Time.unscaledTime > guard && AdvancePressed()) break;
                    yield return null;
                }
            }
            letterHint.Set("");
            AudioManager.Play(SoundId.UiMove, 0.8f, 0.45f);
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                float k = 1f - t / 0.35f;
                letterDim.color = new Color(0.03f, 0.02f, 0.01f, 0.86f * k);
                paper.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, k);
                letterPaper.color = new Color(1f, 1f, 1f, k);
                SetAlpha(letterTitle, k); SetAlpha(letterBody, k); SetAlpha(letterSign, k);
                yield return null;
            }
            letter.SetActive(false);
            SetAlpha(letterTitle, 1f); SetAlpha(letterBody, 1f); SetAlpha(letterSign, 1f);
            skipFill.rectTransform.sizeDelta = new Vector2(0f, 3f);
            AudioManager.Duck(false);
            if (gm != null) gm.EndCutscene();
            IsModalActive = false;
        }

        private static void SetAlpha(Text t, float a)
        {
            var c = t.color;
            c.a = a;
            t.color = c;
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
                GameFont.Fit(bodyText, full, bodyMax, 16);
                speakerText.color = line.color;
                LineShown?.Invoke(line.speaker);
                accent.color = line.color;
                var face = ShowPortrait(line, line.speaker, line.color, false);
                nextHint.gameObject.SetActive(false);
                float shown = 0f;
                int lastBlip = 0;
                while (shown < full.Length)
                {
                    if (face != null) { face.Touch(); face.Talk = 1f; }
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
                nextHint.gameObject.SetActive(true);
                guard = Mathf.Max(guard, Time.unscaledTime + 0.15f);
                while (true)
                {
                    if (face != null) { face.Touch(); face.Talk = 0f; }
                    if (UpdateSkip()) { skipped = true; break; }
                    nextHint.Alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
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
            skipFill.rectTransform.sizeDelta = new Vector2((PanelW - 20f) * Mathf.Clamp01(skipHeld / skipHoldTime), 3f);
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
                var face = ShowPortrait(null, b.speaker, b.color, true);
                LineShown?.Invoke(b.speaker);
                string head = $"<color=#{ColorUtility.ToHtmlStringRGB(b.color)}>{b.speaker}:</color>  ";
                GameFont.Fit(barkText, head + b.text, barkMax, 14);
                float shown = 0f;
                int lastBlip = 0;
                while (shown < b.text.Length)
                {
                    if (face != null) { face.Touch(); face.Talk = 1f; }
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
                    if (face != null) { face.Touch(); face.Talk = 0f; }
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
