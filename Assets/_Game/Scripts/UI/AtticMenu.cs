using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DungeonJam
{
    // Главное меню — первый кадр пролога: солнечный чердак, пункты слева в тени, выделенный пункт «в луче»
    // с крутящимся голубым D20. После выбора пункты уезжают влево, из люка поднимается Наследник (StoryDirector).
    public class AtticMenu : MonoBehaviour
    {
        public const string GameTitle = "ДИОРАМА\nСУДЬБЫ";

        // Палитра меню.
        private static readonly Color SunGold = Hex(0xF2C46B);
        private static readonly Color Parchment = Hex(0xE9DCC0);
        private static readonly Color Dusty = Hex(0x8A7C69);
        private static readonly Color RafterShadow = Hex(0x24170F);
        private static readonly Color DiceBlue = Hex(0x7FA8D6);

        private const float Left = 140f, ItemH = 64f, SelectShift = 18f;
        private float spacing = 74f;

        private class Item
        {
            public RectTransform rt;
            public Text label, value;
            public Image[] bar;
            public Action confirm;
            public Action<int> horizontal;
            public Func<string> valueText;
            public Func<float> barValue;
            public bool enabled = true;
            public float sel, slide, alpha;
        }

        private enum Panel { Main, Settings, ConfirmNew }

        private GameManager gm;
        private Canvas canvas;
        private CanvasGroup all, titleGroup;
        private RectTransform listRoot, cursor;
        private Image cursorOuter, cursorInner, vignette;
        private Text hint, header;
        private readonly List<Item> items = new List<Item>();
        private int index;
        private Panel panel;
        private bool busy, gone;
        private float cursorY;

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        private void Start()
        {
            gm = GameManager.Instance;
            if (gm == null || gm.AtticStart != GameManager.AtticStartMode.Menu) { gone = true; gameObject.SetActive(false); return; }
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            Build();
            ShowPanel(Panel.Main, false);
            StartCoroutine(Intro());
        }

        // ---------------- Построение ----------------
        private void Build()
        {
            var cgo = new GameObject("AtticMenu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            all = cgo.GetComponent<CanvasGroup>();
            var root = cgo.transform;

            // Тень стропил слева: мягкий градиент без плашки — пункты читаются, комната справа в свету.
            vignette = HUD.Img("Shade", root, Color.white);
            vignette.sprite = GradientSprite();
            vignette.rectTransform.anchorMin = Vector2.zero;
            vignette.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            vignette.rectTransform.offsetMin = vignette.rectTransform.offsetMax = Vector2.zero;

            // Название — две строки пиксельным шрифтом, тёплая тень.
            var tgo = new GameObject("Title", typeof(RectTransform), typeof(CanvasGroup));
            tgo.transform.SetParent(root, false);
            titleGroup = tgo.GetComponent<CanvasGroup>();
            var trt = (RectTransform)tgo.transform;
            HUD.Place(trt, new Vector2(0f, 1f), new Vector2(Left, -150f), new Vector2(900f, 200f), new Vector2(0f, 1f));
            var title = HUD.Txt("Text", trt, GameTitle, 64, TextAnchor.UpperLeft, Parchment);
            GameFont.MakeTitle(title, 64);
            title.lineSpacing = 1.25f;
            HUD.Stretch(title.rectTransform, 0f, 0f, 0f, 0f);
            Destroy(title.GetComponent<Outline>());
            var sh = title.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(RafterShadow.r, RafterShadow.g, RafterShadow.b, 0.9f);
            sh.effectDistance = new Vector2(4f, -4f);
            var glow = title.gameObject.AddComponent<Shadow>();
            glow.effectColor = new Color(SunGold.r, SunGold.g, SunGold.b, 0.35f);
            glow.effectDistance = new Vector2(-2f, 2f);

            header = HUD.Txt("Header", root, "", 30, TextAnchor.LowerLeft, Dusty);
            HUD.Place(header.rectTransform, new Vector2(0f, 1f), new Vector2(Left + 50f, -440f), new Vector2(900f, 60f), new Vector2(0f, 0f));

            var lgo = new GameObject("List", typeof(RectTransform));
            lgo.transform.SetParent(root, false);
            listRoot = (RectTransform)lgo.transform;
            HUD.Place(listRoot, new Vector2(0f, 1f), new Vector2(Left, -470f), new Vector2(900f, 500f), new Vector2(0f, 1f));

            // Курсор — голубой D20: два вложенных ромба, «крутится» сжатием по горизонтали.
            var cgo2 = new GameObject("Dice", typeof(RectTransform));
            cgo2.transform.SetParent(listRoot, false);
            cursor = (RectTransform)cgo2.transform;
            HUD.Place(cursor, new Vector2(0f, 1f), new Vector2(14f, -ItemH * 0.5f), new Vector2(26f, 26f));
            cursorOuter = HUD.Img("Outer", cursor, DiceBlue);
            HUD.Stretch(cursorOuter.rectTransform, 0f, 0f, 0f, 0f);
            cursorOuter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            cursorInner = HUD.Img("Inner", cursor, new Color(0.86f, 0.93f, 1f));
            HUD.Stretch(cursorInner.rectTransform, 8f, 8f, 8f, 8f);
            cursorInner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            hint = HUD.Txt("Hint", root, "", 24, TextAnchor.LowerLeft, Dusty);
            HUD.Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(Left, 60f), new Vector2(900f, 40f), new Vector2(0f, 0f));
        }

        private static Sprite GradientSprite()
        {
            const int w = 128;
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int x = 0; x < w; x++)
            {
                float u = x / (w - 1f);
                float a = 0.82f * Mathf.Pow(1f - u, 1.6f);
                tex.SetPixel(x, 0, new Color(RafterShadow.r, RafterShadow.g, RafterShadow.b, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f));
        }

        // ---------------- Панели ----------------
        private void ShowPanel(Panel p, bool animate)
        {
            panel = p;
            spacing = p == Panel.Settings ? 62f : 74f;
            foreach (var it in items) if (it.rt != null) Destroy(it.rt.gameObject);
            items.Clear();
            switch (p)
            {
                case Panel.Main:
                    header.text = "";
                    bool hasSave = !gm.IsNewGame;
                    var cont = AddItem("Продолжить", Continue);
                    cont.enabled = hasSave;
                    AddItem("Новая игра", NewGame);
                    AddItem("Настройки", () => Switch(Panel.Settings));
                    AddItem("Выйти", Quit);
                    index = hasSave ? 0 : 1;
                    break;
                case Panel.Settings:
                    header.text = "Настройки";
                    AddSlider("Общая громкость", () => GameSettings.Master, v => GameSettings.Master = v);
                    AddSlider("Музыка", () => GameSettings.Music, v => GameSettings.Music = v);
                    AddSlider("Звуки", () => GameSettings.Sfx, v => { GameSettings.Sfx = v; AudioManager.Play(SoundId.Coin, 0.6f); });
                    AddOption("Полный экран", () => GameSettings.Fullscreen ? "вкл" : "выкл", _ => GameSettings.SetFullscreen(!GameSettings.Fullscreen));
                    AddOption("Разрешение", () => { var r = GameSettings.CurrentResolution; return $"{r.x} × {r.y}"; }, CycleResolution);
                    AddOption("Тряска экрана", () => GameSettings.ScreenShake ? "вкл" : "выкл", _ => GameSettings.SetShake(!GameSettings.ScreenShake));
                    AddItem("Назад", Back);
                    index = 0;
                    break;
                case Panel.ConfirmNew:
                    header.text = "Начать заново? Сохранение будет стёрто.";
                    AddItem("Отмена", Back);
                    AddItem("Да, начать заново", StartNew);
                    index = 0;
                    break;
            }
            cursorY = ItemY(index);
            for (int i = 0; i < items.Count; i++)
            {
                items[i].slide = animate ? 1f : 0f;
                items[i].alpha = animate ? 0f : 1f;
                items[i].sel = i == index ? 1f : 0f;
            }
            if (animate) StartCoroutine(SlideIn());
            UpdateHint();
        }

        private float ItemY(int i) => -i * spacing;

        private Item AddItem(string text, Action confirm)
        {
            int i = items.Count;
            var bg = HUD.Img(text, listRoot, new Color(0f, 0f, 0f, 0f));
            bg.raycastTarget = true;
            HUD.Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(50f, ItemY(i)), new Vector2(760f, ItemH), new Vector2(0f, 1f));
            var label = HUD.Txt("Label", bg.rectTransform, text, 40, TextAnchor.MiddleLeft, Parchment);
            HUD.Stretch(label.rectTransform, 0f, 0f, 0f, 0f);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var it = new Item { rt = bg.rectTransform, label = label, confirm = confirm };
            var hover = bg.gameObject.AddComponent<AtticMenuPointer>();
            hover.enter = () => { if (!busy && it.enabled) Select(items.IndexOf(it)); };
            hover.click = (right) =>
            {
                if (busy || !it.enabled) return;
                Select(items.IndexOf(it));
                if (it.horizontal != null) it.horizontal(right ? -1 : 1);
                else it.confirm?.Invoke();
            };
            items.Add(it);
            return it;
        }

        private void AddSlider(string text, Func<float> get, Action<float> set)
        {
            var it = AddItem(text, null);
            it.label.rectTransform.offsetMax = new Vector2(-420f, 0f);
            it.barValue = get;
            it.bar = new Image[10];
            for (int i = 0; i < it.bar.Length; i++)
            {
                var seg = HUD.Img("Seg" + i, it.rt, Parchment);
                HUD.Place(seg.rectTransform, new Vector2(0f, 0.5f), new Vector2(380f + i * 26f, 0f), new Vector2(18f, 26f), new Vector2(0f, 0.5f));
                it.bar[i] = seg;
            }
            it.horizontal = d =>
            {
                set(Mathf.Round(Mathf.Clamp01(get() + d * 0.1f) * 10f) / 10f);
                AudioManager.Play(SoundId.UiMove);
            };
            it.confirm = () => it.horizontal(1);
        }

        private void AddOption(string text, Func<string> value, Action<int> change)
        {
            var it = AddItem(text, null);
            it.label.rectTransform.offsetMax = new Vector2(-420f, 0f);
            it.valueText = value;
            it.value = HUD.Txt("Value", it.rt, value(), 40, TextAnchor.MiddleLeft, Parchment);
            HUD.Place(it.value.rectTransform, new Vector2(0f, 0.5f), new Vector2(380f, 0f), new Vector2(380f, ItemH), new Vector2(0f, 0.5f));
            it.horizontal = d => { change(d); AudioManager.Play(SoundId.UiMove); };
            it.confirm = () => it.horizontal(1);
        }

        private static void CycleResolution(int d)
        {
            var list = GameSettings.Resolutions();
            var cur = GameSettings.CurrentResolution;
            int i = Array.IndexOf(list, cur);
            if (i < 0) i = list.Length - 1;
            i = (i + d + list.Length) % list.Length;
            GameSettings.SetResolution(list[i]);
        }

        private void UpdateHint()
        {
            bool pad = gm.HeroInput != null && gm.HeroInput.UsingGamepad;
            string ok = pad ? "A" : "Enter", back = pad ? "B" : "Esc";
            hint.text = panel == Panel.Settings
                ? $"{ok} — изменить      ← → — настроить      {back} — назад"
                : panel == Panel.Main ? $"{ok} — выбрать" : $"{ok} — выбрать      {back} — назад";
        }

        // ---------------- Ввод ----------------
        private bool lastPad;

        private void Update()
        {
            if (gone || gm == null) return;
            float dt = Time.unscaledDeltaTime;
            var inp = gm.HeroInput;
            if (inp != null && inp.UsingGamepad != lastPad) { lastPad = inp.UsingGamepad; UpdateHint(); }

            if (!busy && inp != null && gm.State == GameState.Menu)
            {
                int v = inp.MenuVertical;
                if (v != 0) Move(v);
                int h = inp.MenuHorizontal;
                var cur = index >= 0 && index < items.Count ? items[index] : null;
                if (h != 0 && cur != null && cur.horizontal != null) cur.horizontal(h);
                if (inp.ConfirmPressed && cur != null && cur.enabled) cur.confirm?.Invoke();
                else if (inp.BackPressed && panel != Panel.Main) Back();
            }
            Animate(dt);
        }

        private void Move(int dir)
        {
            int n = items.Count;
            for (int step = 1; step <= n; step++)
            {
                int i = ((index + dir * step) % n + n) % n;
                if (!items[i].enabled) continue;
                Select(i);
                return;
            }
        }

        private void Select(int i)
        {
            if (i == index || i < 0) return;
            index = i;
            AudioManager.Play(SoundId.UiMove, 0.7f);
        }

        // ---------------- Анимация ----------------
        private void Animate(float dt)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                it.sel = Mathf.MoveTowards(it.sel, i == index ? 1f : 0f, dt / 0.15f);
                float s = EaseOut(it.sel);
                float x = 50f + SelectShift * s - it.slide * 520f;
                it.rt.anchoredPosition = new Vector2(x, ItemY(i));
                it.rt.localScale = Vector3.one * (1f + 0.1f * s);
                Color c = !it.enabled ? new Color(Dusty.r, Dusty.g, Dusty.b, 0.7f) : Color.Lerp(Parchment, SunGold, s);
                c.a *= it.alpha;
                it.label.color = c;
                if (it.value != null)
                {
                    it.value.text = i == index ? $"<  {it.valueText()}  >" : it.valueText();
                    it.value.color = c;
                }
                if (it.bar != null)
                {
                    float v = it.barValue();
                    for (int k = 0; k < it.bar.Length; k++)
                    {
                        bool on = k < Mathf.RoundToInt(v * 10f);
                        Color bc = on ? c : new Color(c.r, c.g, c.b, c.a * 0.22f);
                        it.bar[k].color = bc;
                    }
                }
            }
            // Курсор-кость: плывёт к выбранному пункту и крутится.
            if (index >= 0 && index < items.Count)
            {
                cursorY = Mathf.Lerp(cursorY, ItemY(index), 1f - Mathf.Exp(-18f * dt));
                var it = items[index];
                float t = Time.unscaledTime;
                cursor.anchoredPosition = new Vector2(14f + SelectShift * EaseOut(it.sel) - it.slide * 520f, cursorY - ItemH * 0.5f);
                float spin = Mathf.Cos(t * 2.4f);
                cursor.localScale = new Vector3(Mathf.Lerp(0.25f, 1f, Mathf.Abs(spin)), 1f, 1f) * (1f + 0.06f * Mathf.Sin(t * 5f));
                var inner = Color.Lerp(new Color(0.55f, 0.72f, 0.95f), new Color(0.9f, 0.96f, 1f), (spin + 1f) * 0.5f);
                inner.a = it.alpha;
                cursorInner.color = inner;
                var outer = DiceBlue;
                outer.a = it.alpha;
                cursorOuter.color = outer;
            }
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
        private static float EaseIn(float t) => t * t * t;

        private IEnumerator Intro()
        {
            // Меню проявляется из темноты вместе с чердаком.
            busy = true;
            all.alpha = 0f;
            if (DialogueUI.Instance != null) DialogueUI.Instance.SetFade(Color.black, 1f);
            yield return null;
            if (DialogueUI.Instance != null) StartCoroutine(DialogueUI.Instance.FadeTo(Color.black, 0f, 1.4f));
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.1f)
            {
                all.alpha = Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            all.alpha = 1f;
            busy = false;
        }

        private IEnumerator SlideIn()
        {
            busy = true;
            for (int i = 0; i < items.Count; i++) StartCoroutine(SlideItem(items[i], i * 0.04f, 0.3f, true));
            yield return new WaitForSecondsRealtime(items.Count * 0.04f + 0.3f);
            busy = false;
        }

        private IEnumerator SlideOut(float stagger, float duration)
        {
            for (int i = 0; i < items.Count; i++) StartCoroutine(SlideItem(items[i], i * stagger, duration, false));
            yield return new WaitForSecondsRealtime(items.Count * stagger + duration);
        }

        private static IEnumerator SlideItem(Item it, float delay, float duration, bool inward)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duration)
            {
                float k = Mathf.Clamp01(t);
                it.slide = inward ? 1f - EaseOut(k) : EaseIn(k);
                it.alpha = inward ? EaseOut(k) : 1f - k * k;
                yield return null;
            }
            it.slide = inward ? 0f : 1f;
            it.alpha = inward ? 1f : 0f;
        }

        private void Switch(Panel p)
        {
            if (busy) return;
            AudioManager.Play(SoundId.UiConfirm, 0.8f);
            StartCoroutine(SwitchRoutine(p));
        }

        private IEnumerator SwitchRoutine(Panel p)
        {
            busy = true;
            yield return SlideOut(0.03f, 0.22f);
            if (panel == Panel.Settings) GameSettings.Save();
            ShowPanel(p, true);
        }

        private void Back()
        {
            if (busy) return;
            AudioManager.Play(SoundId.UiBack, 0.8f);
            StartCoroutine(SwitchRoutine(Panel.Main));
        }

        // ---------------- Действия ----------------
        private void Continue() => Leave(() => gm.ContinueFromMenu());

        private void NewGame()
        {
            if (!gm.IsNewGame) { Switch(Panel.ConfirmNew); return; }
            Leave(() => gm.StartNewGameFromMenu());
        }

        private void StartNew() => Leave(() => gm.StartNewGameFromMenu());

        private void Leave(Action then)
        {
            if (busy) return;
            AudioManager.Play(SoundId.UiConfirm);
            StartCoroutine(LeaveRoutine(then));
        }

        /// <summary>Пункты по очереди уезжают влево, название и тень тают — и сцена продолжается без загрузки.</summary>
        private IEnumerator LeaveRoutine(Action then)
        {
            busy = true;
            StartCoroutine(SlideOut(0.06f, 0.45f));
            float t = 0f;
            Color v0 = vignette.color;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.6f;
                float k = Mathf.Clamp01(t);
                titleGroup.alpha = 1f - k;
                header.color = new Color(Dusty.r, Dusty.g, Dusty.b, 1f - k);
                hint.color = new Color(Dusty.r, Dusty.g, Dusty.b, 1f - k);
                vignette.color = new Color(v0.r, v0.g, v0.b, v0.a * (1f - k));
                yield return null;
            }
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, items.Count * 0.06f + 0.45f - 0.6f));
            gone = true;
            canvas.enabled = false;
            then?.Invoke();
        }

        private void Quit()
        {
            if (busy) return;
            AudioManager.Play(SoundId.UiBack);
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    /// <summary>Мышь над пунктом меню: наведение выбирает, ЛКМ — подтверждает (ПКМ — уменьшить значение).</summary>
    public class AtticMenuPointer : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public Action enter;
        public Action<bool> click;

        public void OnPointerEnter(PointerEventData e) => enter?.Invoke();
        public void OnPointerClick(PointerEventData e) => click?.Invoke(e.button == PointerEventData.InputButton.Right);
    }
}
