using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DungeonJam
{
    // Настройки поверх всего: вкладки «Управление | Игра | Звуки». Открываются из меню на чердаке и из паузы.
    // На «Управлении» — схема геймпада или клавиатуры, смотря чем сейчас играют. Работает при timeScale = 0.
    public class SettingsScreen : MonoBehaviour
    {
        private static SettingsScreen instance;
        private static int closedFrame = -1;

        /// <summary>Открыты или закрылись в этом кадре — чужое меню не должно поймать то же нажатие.</summary>
        public static bool Busy => (instance != null && instance.gameObject.activeSelf) || closedFrame == Time.frameCount;

        private static readonly string[] TabNames = { "Управление", "Игра", "Звуки" };
        private static readonly Color Gold = new Color(1f, 0.8f, 0.42f);
        private static readonly Color Dim = new Color(0.62f, 0.58f, 0.52f);

        private class Row
        {
            public RectTransform rt;
            public Image bg;
            public Text label, value;
            public Image[] bar;
            public Func<string> valueText;
            public Func<float> barValue;
            public Action<int> change;
        }

        private RectTransform content;
        private Text[] tabs;
        private PromptText foot;
        private readonly List<Row> rows = new List<Row>();
        private int tab, index, openedFrame;
        private bool builtPad;
        private Action onClosed;

        public static void Open(Action onClosed)
        {
            if (instance == null)
            {
                var go = new GameObject("Settings Screen");
                instance = go.AddComponent<SettingsScreen>();
                instance.Build();
            }
            instance.onClosed = onClosed;
            instance.openedFrame = Time.frameCount;
            instance.gameObject.SetActive(true);
            instance.ShowTab(0);
            AudioManager.Play(SoundId.UiConfirm, 0.8f);
        }

        internal static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        // ---------------- Построение ----------------
        private void Build()
        {
            EnsureEventSystem();
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            var dim = HUD.Img("Dim", transform, new Color(0.02f, 0.015f, 0.01f, 0.78f));
            dim.raycastTarget = true;
            HUD.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);

            var panel = UIStyle.Panel("Panel", transform, FrameKind.Gold, 3f).rectTransform;
            HUD.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1320f, 820f));

            var title = HUD.Txt("Title", panel, "НАСТРОЙКИ", 30, TextAnchor.UpperCenter, Gold);
            GameFont.MakeTitle(title, 26);
            HUD.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(800f, 40f), new Vector2(0.5f, 1f));

            // Вкладки: иконки Q/E (LB/RB) по бокам.
            var bar = HUD.NewRect("Tabs", panel);
            HUD.Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(10f, 10f), new Vector2(0.5f, 1f));
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 46f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var fit = bar.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            PromptText.Create(bar, 26, Color.white).Set("{tabl}");
            tabs = new Text[TabNames.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                var t = HUD.Txt("Tab" + i, bar, TabNames[i], 34, TextAnchor.MiddleCenter, Dim);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.raycastTarget = true;
                int k = i;
                t.gameObject.AddComponent<AtticMenuPointer>().click = _ => { if (k != tab) { AudioManager.Play(SoundId.UiMove); ShowTab(k); } };
                tabs[i] = t;
            }
            PromptText.Create(bar, 26, Color.white).Set("{tabr}");

            var line = HUD.Img("Line", panel, new Color(Gold.r, Gold.g, Gold.b, 0.35f));
            HUD.Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(1180f, 2f), new Vector2(0.5f, 1f));

            content = HUD.NewRect("Content", panel);
            HUD.Stretch(content, 60f, 166f, 60f, 90f);

            foot = PromptText.Create(panel, 24, new Color(0.88f, 0.85f, 0.78f), TextAnchor.LowerCenter);
            HUD.Place(foot.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(10f, 10f), new Vector2(0.5f, 0f));
        }

        private void ShowTab(int t)
        {
            tab = t;
            index = 0;
            rows.Clear();
            for (int i = content.childCount - 1; i >= 0; i--) { var c = content.GetChild(i).gameObject; c.SetActive(false); Destroy(c); }
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].color = i == t ? Gold : Dim;
                tabs[i].text = i == t ? $"<size={GameFont.Size(38)}>{TabNames[i]}</size>" : TabNames[i];
            }
            switch (t)
            {
                case 0:
                    builtPad = InputGlyphs.Pad;
                    if (builtPad) BuildPadScheme(); else BuildKeyboardScheme();
                    foot.Set("{tabs} вкладки      {back} назад");
                    return;
                case 1:
                    AddOption("Полный экран", () => GameSettings.Fullscreen ? "вкл" : "выкл", _ => GameSettings.SetFullscreen(!GameSettings.Fullscreen));
                    AddOption("Разрешение", () => { var r = GameSettings.CurrentResolution; return $"{r.x} × {r.y}"; }, CycleResolution);
                    AddOption("Тряска экрана", () => GameSettings.ScreenShake ? "вкл" : "выкл", _ => GameSettings.SetShake(!GameSettings.ScreenShake));
                    break;
                case 2:
                    AddSlider("Общая громкость", () => GameSettings.Master, v => GameSettings.Master = v);
                    AddSlider("Музыка", () => GameSettings.Music, v => GameSettings.Music = v);
                    AddSlider("Звуки", () => GameSettings.Sfx, v => { GameSettings.Sfx = v; AudioManager.Play(SoundId.Coin, 0.6f); });
                    break;
            }
            foot.Set("{tabs} вкладки      {ud} выбор      {lr} изменить      {back} назад");
        }

        // ---------------- Строки «Игра» и «Звуки» ----------------
        private Row AddRow(string text)
        {
            int i = rows.Count;
            var bg = HUD.Img(text, content, new Color(1f, 0.8f, 0.4f, 0f));
            bg.raycastTarget = true;
            HUD.Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f - i * 84f), new Vector2(980f, 70f), new Vector2(0.5f, 1f));
            var label = HUD.Txt("Label", bg.rectTransform, text, 36, TextAnchor.MiddleLeft, UIStyle.TextColor);
            HUD.Stretch(label.rectTransform, 30f, 0f, 500f, 0f);
            var row = new Row { rt = bg.rectTransform, bg = bg, label = label };
            var ptr = bg.gameObject.AddComponent<AtticMenuPointer>();
            ptr.enter = () => index = rows.IndexOf(row);
            ptr.click = right => { index = rows.IndexOf(row); Change(row, right ? -1 : 1); };
            rows.Add(row);
            return row;
        }

        private void AddSlider(string text, Func<float> get, Action<float> set)
        {
            var row = AddRow(text);
            row.barValue = get;
            row.bar = new Image[10];
            for (int i = 0; i < row.bar.Length; i++)
            {
                var seg = HUD.Img("Seg" + i, row.rt, UIStyle.TextColor);
                HUD.Place(seg.rectTransform, new Vector2(0f, 0.5f), new Vector2(520f + i * 40f, 0f), new Vector2(28f, 34f), new Vector2(0f, 0.5f));
                row.bar[i] = seg;
            }
            row.change = d => set(Mathf.Round(Mathf.Clamp01(get() + d * 0.1f) * 10f) / 10f);
        }

        private void AddOption(string text, Func<string> value, Action<int> change)
        {
            var row = AddRow(text);
            row.valueText = value;
            row.value = HUD.Txt("Value", row.rt, "", 36, TextAnchor.MiddleCenter, UIStyle.TextColor);
            HUD.Place(row.value.rectTransform, new Vector2(0f, 0.5f), new Vector2(500f, 0f), new Vector2(440f, 70f), new Vector2(0f, 0.5f));
            row.change = change;
        }

        private static void Change(Row row, int d)
        {
            row.change(d);
            AudioManager.Play(SoundId.UiMove);
        }

        private static void CycleResolution(int d)
        {
            var list = GameSettings.Resolutions();
            int i = Array.IndexOf(list, GameSettings.CurrentResolution);
            if (i < 0) i = list.Length - 1;
            GameSettings.SetResolution(list[(i + d + list.Length) % list.Length]);
        }

        // ---------------- Схемы управления ----------------
        private PromptText Legend(Vector2 anchor, Vector2 pos, TextAnchor align, string text)
        {
            var p = PromptText.Create(content, 24, UIStyle.TextColor, align);
            HUD.Place(p.Rect, anchor, pos, new Vector2(10f, 10f), anchor);
            p.GetComponent<VerticalLayoutGroup>().spacing = 8f;
            p.Set(text);
            return p;
        }

        private RectTransform Glyph(RectTransform parent, string key, float h, float x, float y)
        {
            var g = InputGlyphs.Glyph(parent, key, h);
            HUD.Place(g, new Vector2(0.5f, 0.5f), new Vector2(x, y), g.sizeDelta);
            return g;
        }

        // Геймпад: силуэт по центру, слева и справа подписи кнопок.
        private void BuildPadScheme()
        {
            var pad = HUD.NewRect("Pad", content);
            HUD.Place(pad, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(480f, 360f));
            // Корпус: обвод светлым, потом заливка тем же набором фигур чуть меньше.
            void Body(Color c, float grow)
            {
                var round = InputGlyphs.RoundSprite;
                var mid = HUD.Img("Body", pad, c);
                mid.sprite = round;
                mid.type = Image.Type.Sliced;
                HUD.Place(mid.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(380f + grow, 190f + grow));
                foreach (float sx in new[] { -1f, 1f })
                {
                    var grip = HUD.Img("Grip", pad, c);
                    grip.sprite = InputGlyphs.DiscSprite;
                    HUD.Place(grip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(sx * 140f, -40f), new Vector2(190f + grow, 210f + grow));
                }
            }
            Body(new Color(0.85f, 0.8f, 0.7f), 8f);
            Body(new Color(0.13f, 0.12f, 0.13f), 0f);
            Glyph(pad, "LT", 34f, -140f, 168f);
            Glyph(pad, "RT", 34f, 140f, 168f);
            Glyph(pad, "LB", 34f, -140f, 128f);
            Glyph(pad, "RB", 34f, 140f, 128f);
            Glyph(pad, "L", 62f, -130f, 50f);
            Glyph(pad, "dpad", 62f, -70f, -40f);
            Glyph(pad, "R", 62f, 70f, -40f);
            Glyph(pad, "Select", 32f, -42f, 60f);
            Glyph(pad, "Start", 32f, 42f, 60f);
            Glyph(pad, "Y", 40f, 130f, 92f);
            Glyph(pad, "X", 40f, 88f, 50f);
            Glyph(pad, "B", 40f, 172f, 50f);
            Glyph(pad, "A", 40f, 130f, 8f);

            Legend(new Vector2(0f, 0.5f), new Vector2(0f, 0f), TextAnchor.MiddleLeft,
                "{RT} атака\n{LB} питомец\n{L} движение\n{dpad} предметы сумки\n{Select} задания\n{R3} карта");
            Legend(new Vector2(1f, 0.5f), new Vector2(0f, 0f), TextAnchor.MiddleRight,
                "умение {RB}\nрывок, выбрать {A}\nговорить, назад {B}\nколода, кости {Y}\nприцел {R}\nпауза {Start}");
        }

        // Клавиатура: мини-клавиатура (нужные клавиши ярче) и мышь слева, подписи справа.
        private void BuildKeyboardScheme()
        {
            var kb = HUD.NewRect("Keyboard", content);
            HUD.Place(kb, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(10f, 10f), new Vector2(0f, 0.5f));
            var v = kb.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8f;
            v.childAlignment = TextAnchor.MiddleLeft;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = v.childForceExpandHeight = false;
            var fit = kb.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var used = new HashSet<string> { "Esc", "1", "2", "3", "4", "Tab", "Q", "W", "E", "A", "S", "D", "F", "J", "M", "Enter", "Пробел" };
            string[] rowsKeys =
            {
                "Esc 1 2 3 4 5 6 7 8 9 0",
                "Tab Q W E R T Y U I O P",
                "Shift A S D F G H J K L Enter",
                "Ctrl Z X C V B N M",
                "Пробел",
            };
            for (int r = 0; r < rowsKeys.Length; r++)
            {
                var row = HUD.NewRect("Row", kb);
                var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 7f;
                h.padding = new RectOffset(r * 18, 0, 0, 0);
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = h.childForceExpandHeight = false;
                foreach (var key in rowsKeys[r].Split(' '))
                {
                    var g = InputGlyphs.Glyph(row, key, 46f, true);
                    if (key == "Пробел") g.GetComponent<LayoutElement>().preferredWidth = 300f;
                    if (!used.Contains(key)) g.gameObject.AddComponent<CanvasGroup>().alpha = 0.25f;
                }
            }
            var mouse = InputGlyphs.Glyph(content, "mouse", 100f);
            HUD.Place(mouse, new Vector2(0f, 0.5f), new Vector2(470f, -165f), mouse.sizeDelta, new Vector2(0f, 0.5f));

            Legend(new Vector2(1f, 0.5f), new Vector2(0f, 0f), TextAnchor.MiddleLeft,
                "{move} движение\n{aim} прицел\n{attack} атака\n{ability} умение\n{dodge} рывок\n{interact} говорить\n" +
                "{Tab} колода\n{1–4} предметы сумки\n{F} питомец\n{J} задания   {M} карта\n{Esc} пауза, назад");
        }

        // ---------------- Ввод ----------------
        private void Update()
        {
            var gm = GameManager.Instance;
            var inp = gm != null ? gm.HeroInput : null;
            if (tab == 0 && builtPad != InputGlyphs.Pad) ShowTab(0);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                bool sel = i == index;
                row.bg.color = new Color(1f, 0.8f, 0.4f, sel ? 0.14f : 0f);
                var c = sel ? Gold : UIStyle.TextColor;
                row.label.color = c;
                if (row.value != null)
                {
                    row.value.text = sel ? $"<  {row.valueText()}  >" : row.valueText();
                    row.value.color = c;
                }
                if (row.bar != null)
                {
                    int on = Mathf.RoundToInt(row.barValue() * 10f);
                    for (int k = 0; k < row.bar.Length; k++) row.bar[k].color = k < on ? c : new Color(c.r, c.g, c.b, 0.2f);
                }
            }
            if (inp == null || Time.frameCount == openedFrame) return;

            int tabDir = 0;
            var key = Keyboard.current;
            if (key != null) tabDir += (key.eKey.wasPressedThisFrame ? 1 : 0) - (key.qKey.wasPressedThisFrame ? 1 : 0);
            foreach (var p in Gamepad.all) tabDir += (p.rightShoulder.wasPressedThisFrame ? 1 : 0) - (p.leftShoulder.wasPressedThisFrame ? 1 : 0);
            if (tabDir != 0)
            {
                AudioManager.Play(SoundId.UiMove);
                ShowTab((tab + (tabDir > 0 ? 1 : -1) + TabNames.Length) % TabNames.Length);
                return;
            }
            if (inp.BackPressed) { Close(); return; }
            if (rows.Count == 0) return;
            int v = inp.MenuVertical;
            if (v != 0)
            {
                index = (index + v + rows.Count) % rows.Count;
                AudioManager.Play(SoundId.UiMove, 0.7f);
            }
            int hz = inp.MenuHorizontal;
            if (hz != 0) Change(rows[index], hz);
            else if (inp.ConfirmPressed) Change(rows[index], 1);
        }

        private void Close()
        {
            GameSettings.Save();
            AudioManager.Play(SoundId.UiBack, 0.8f);
            closedFrame = Time.frameCount;
            gameObject.SetActive(false);
            var cb = onClosed;
            onClosed = null;
            cb?.Invoke();
        }
    }
}
