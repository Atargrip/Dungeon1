using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // Иконки кнопок для подсказок: геймпад (Xbox) — круглые цветные кнопки, плашки LB/RT, крестовина;
    // клавиатура — светлая рамка с буквой, мышь — силуэт с подсвеченной кнопкой.
    // Показываем только устройство, которым сейчас играют (gm.HeroInput — последнее активное).
    public static class InputGlyphs
    {
        public static bool Pad
        {
            get
            {
                var gm = GameManager.Instance;
                return gm != null && gm.HeroInput != null && gm.HeroInput.UsingGamepad;
            }
        }

        // Действие -> (клавиатура, геймпад); несколько иконок через пробел, пусто — на этом устройстве нет.
        private static readonly Dictionary<string, (string kb, string pad)> Actions = new Dictionary<string, (string, string)>
        {
            { "move", ("W A S D", "L") },
            { "aim", ("mouse", "R") },
            { "attack", ("mouse-l", "RT") },
            { "ability", ("mouse-r Q", "RB") },
            { "dodge", ("Пробел", "A") },
            { "interact", ("E", "B") },
            { "confirm", ("Enter", "A") },
            { "back", ("Esc", "B") },
            { "deck", ("Tab", "Y") },
            { "journal", ("J", "Select") },
            { "map", ("M", "R3") },
            { "item", ("1–4", "dpad") },
            { "pet", ("F", "LB") },
            { "lr", ("key-l key-r", "dpad-lr") },
            { "ud", ("key-u key-d", "dpad-ud") },
            { "tabs", ("Q E", "LB RB") },
            { "tabl", ("Q", "LB") },
            { "tabr", ("E", "RB") },
            { "pause", ("Esc", "Start") },
            { "roll", ("Tab", "Y") },
            { "pick", ("1–3", "") },
        };

        /// <summary>Иконки действия для текущего устройства (или сам токен, если это имя кнопки).</summary>
        public static string[] Keys(string action, bool pad)
        {
            if (!Actions.TryGetValue(action, out var k)) return new[] { action };
            string s = pad ? k.pad : k.kb;
            return string.IsNullOrEmpty(s) ? new string[0] : s.Split(' ');
        }

        public static readonly Color FaceA = new Color(0.38f, 0.82f, 0.3f);
        public static readonly Color FaceB = new Color(0.95f, 0.25f, 0.22f);
        public static readonly Color FaceX = new Color(0.3f, 0.6f, 1f);
        public static readonly Color FaceY = new Color(1f, 0.82f, 0.2f);
        private static readonly Color Fill = new Color(0.07f, 0.06f, 0.06f, 0.95f);
        private static readonly Color Rim = new Color(0.92f, 0.9f, 0.86f);
        private static readonly Color Hi = new Color(1f, 0.82f, 0.35f);

        private static Sprite disc, ring, round, roundRim, dpad, mouse, arrow, lines, squares;
        internal static Sprite RoundSprite { get { Init(); return round; } }
        internal static Sprite DiscSprite { get { Init(); return disc; } }

        public static bool IsAction(string name) => Actions.ContainsKey(name);

        /// <summary>Одна иконка высотой h. Ширина зависит от кнопки. keyboard — буквы A/B/X/Y/L/R это клавиши, а не кнопки геймпада.</summary>
        public static RectTransform Glyph(Transform parent, string key, float h, bool keyboard = false)
        {
            Init();
            var rt = HUD.NewRect("Glyph_" + key, parent);
            float w = h;
            switch (keyboard && key.Length == 1 ? "" : key)
            {
                case "A": Face(rt, "A", FaceA, h); break;
                case "B": Face(rt, "B", FaceB, h); break;
                case "X": Face(rt, "X", FaceX, h); break;
                case "Y": Face(rt, "Y", FaceY, h); break;
                case "L": case "R": case "R3": case "L3":
                    Layer(rt, disc, Fill);
                    Layer(rt, ring, Rim, 0.1f * h);
                    Letter(rt, key, Rim, h * (key.Length > 1 ? 0.3f : 0.42f));
                    break;
                case "LB": case "RB": case "LT": case "RT":
                    w = h * 1.5f;
                    Plate(rt, key, Rim, h);
                    break;
                case "Select": Layer(rt, disc, Fill); Layer(rt, ring, Rim); Icon(rt, squares, Rim, 0.55f); break;
                case "Start": Layer(rt, disc, Fill); Layer(rt, ring, Rim); Icon(rt, lines, Rim, 0.55f); break;
                case "dpad": case "dpad-lr": case "dpad-ud": case "dpad-u": case "dpad-r": case "dpad-d": case "dpad-l":
                    DpadGlyph(rt, key, h);
                    break;
                case "mouse": case "mouse-l": case "mouse-r":
                    MouseGlyph(rt, key, h);
                    w = h * 0.8f;
                    break;
                case "key-l": case "key-r": case "key-u": case "key-d":
                    Plate(rt, "", Rim, h, true);
                    var a = Icon(rt, arrow, Rim, 0.5f);
                    a.localRotation = Quaternion.Euler(0f, 0f, key == "key-u" ? 0f : key == "key-r" ? -90f : key == "key-d" ? 180f : 90f);
                    break;
                default:
                    // Клавиша: ширина по тексту.
                    w = Mathf.Max(h, h * 0.42f * key.Length * 0.95f + h * 0.55f);
                    Plate(rt, key, Color.white, h, true);
                    break;
            }
            rt.sizeDelta = new Vector2(w, h);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = w;
            le.preferredHeight = le.minHeight = h;
            return rt;
        }

        // ---------------- части ----------------
        private static void Face(RectTransform rt, string letter, Color c, float h)
        {
            Layer(rt, disc, Fill);
            Layer(rt, ring, c);
            Letter(rt, letter, c, h * 0.42f);
        }

        private static void Plate(RectTransform rt, string text, Color c, float h, bool key = false)
        {
            var f = Layer(rt, round, Fill);
            f.type = Image.Type.Sliced;
            var r = Layer(rt, roundRim, key ? Color.white : Rim);
            r.type = Image.Type.Sliced;
            if (text.Length > 0) Letter(rt, text, c, h * (text.Length > 2 ? 0.32f : 0.44f));
        }

        private static Image Layer(RectTransform rt, Sprite s, Color c, float inset = 0f)
        {
            var img = HUD.Img("L", rt, c);
            img.sprite = s;
            HUD.Stretch(img.rectTransform, inset, inset, inset, inset);
            return img;
        }

        private static RectTransform Icon(RectTransform rt, Sprite s, Color c, float scale)
        {
            var img = HUD.Img("I", rt, c);
            img.sprite = s;
            img.preserveAspect = true;
            var r = img.rectTransform;
            r.anchorMin = new Vector2(0.5f - scale * 0.5f, 0.5f - scale * 0.5f);
            r.anchorMax = new Vector2(0.5f + scale * 0.5f, 0.5f + scale * 0.5f);
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        private static void Letter(RectTransform rt, string text, Color c, float size)
        {
            var t = HUD.Txt("T", rt, text, 10, TextAnchor.MiddleCenter, c);
            GameFont.MakeTitle(t, Mathf.Max(8, Mathf.RoundToInt(size)));
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            HUD.Stretch(t.rectTransform, 0f, 0f, 0f, 0f);
            t.rectTransform.anchoredPosition = new Vector2(size * 0.06f, 0f);
        }

        private static void DpadGlyph(RectTransform rt, string key, float h)
        {
            Layer(rt, disc, Fill);
            Icon(rt, dpad, Rim, 0.78f);
            // Подсветка нужных лучей креста.
            void Arm(float x, float y)
            {
                var a = HUD.Img("Arm", rt, Hi);
                var r = a.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f + x * 0.27f, 0.5f + y * 0.27f);
                r.sizeDelta = new Vector2(h * 0.18f, h * 0.18f);
                r.anchoredPosition = Vector2.zero;
            }
            if (key == "dpad-lr" || key == "dpad-l") Arm(-1f, 0f);
            if (key == "dpad-lr" || key == "dpad-r") Arm(1f, 0f);
            if (key == "dpad-ud" || key == "dpad-u") Arm(0f, 1f);
            if (key == "dpad-ud" || key == "dpad-d") Arm(0f, -1f);
        }

        private static void MouseGlyph(RectTransform rt, string key, float h)
        {
            var body = Icon(rt, mouse, Rim, 1f);
            if (key == "mouse") return;
            var b = HUD.Img("Btn", body, Hi).rectTransform;
            bool left = key == "mouse-l";
            b.anchorMin = new Vector2(left ? 0.22f : 0.52f, 0.6f);
            b.anchorMax = new Vector2(left ? 0.48f : 0.78f, 0.86f);
            b.offsetMin = b.offsetMax = Vector2.zero;
        }

        // ---------------- спрайты ----------------
        private static void Init()
        {
            if (disc != null) return;
            disc = WorldMapUI.Disc(64, 0f, 1f);
            ring = WorldMapUI.Disc(64, 0.8f, 1f);
            round = RoundRect(false);
            roundRim = RoundRect(true);
            dpad = WorldMapUI.Pix(
                "...###...",
                "...###...",
                "...###...",
                "#########",
                "#########",
                "#########",
                "...###...",
                "...###...",
                "...###...");
            mouse = WorldMapUI.Pix(
                "..#####..",
                ".###.###.",
                "####.####",
                "####.####",
                "#########",
                "#########",
                "#########",
                "#########",
                ".#######.",
                "..#####..");
            arrow = WorldMapUI.Pix(
                "...#...",
                "..###..",
                ".#####.",
                "#######",
                "..###..",
                "..###..");
            lines = WorldMapUI.Pix(
                "#######",
                ".......",
                "#######",
                ".......",
                "#######");
            squares = WorldMapUI.Pix(
                "####...",
                "#..#...",
                "#.####.",
                "###..#.",
                "..#..#.",
                "..####.");
        }

        /// <summary>Скруглённый прямоугольник 9-slice: заливка или только обвод.</summary>
        private static Sprite RoundRect(bool rimOnly)
        {
            const int s = 32, r = 10;
            const float stroke = 2.5f;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                // Расстояние до края скруглённого прямоугольника (отрицательное — внутри).
                float qx = Mathf.Abs(x + 0.5f - s * 0.5f) - (s * 0.5f - r);
                float qy = Mathf.Abs(y + 0.5f - s * 0.5f) - (s * 0.5f - r);
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                float a = Mathf.Clamp01(0.5f - d);
                if (rimOnly) a *= Mathf.Clamp01(d + stroke + 0.5f);
                px[x + y * s] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
        }
    }
}
