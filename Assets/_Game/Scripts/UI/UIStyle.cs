using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    public enum FrameKind { Bronze, Gold, Rare, Legend, Steel, Plain, Blood }
    public enum UIIcon { Sword, Boot, Heart, Coin, Star, Die, Shield, Scroll }

    // Единый «настольный» стиль интерфейса: тёмная панель с двойной металлической рамкой и заклёпками по углам,
    // мягкое свечение выбранного, пиксельные иконки. Всё рисуется в Texture2D при первом обращении —
    // внешних картинок нет. Рамки — 9-slice спрайты с Point-фильтром (крупный пиксель).
    public static class UIStyle
    {
        public static readonly Color TitleColor = new Color(1f, 0.8f, 0.42f);
        public static readonly Color TextColor = new Color(0.95f, 0.92f, 0.85f);
        public static readonly Color DimText = new Color(0.72f, 0.7f, 0.66f);
        public static readonly Color AbilityColor = new Color(0.55f, 0.75f, 1f);
        public static readonly Color GoodColor = new Color(0.45f, 0.95f, 0.45f);
        public static readonly Color KeyColor = new Color(1f, 0.85f, 0.5f);

        private const int FrameSize = 24, FrameBorder = 9;
        private static readonly Dictionary<FrameKind, Sprite> frames = new Dictionary<FrameKind, Sprite>();
        private static readonly Dictionary<UIIcon, Sprite> icons = new Dictionary<UIIcon, Sprite>();
        private static Sprite glow, strip, bar, fade;

        // ---------------- Палитра металла ----------------
        private struct Metal { public Color hi, mid, lo, fill; }

        private static Metal MetalOf(FrameKind k)
        {
            switch (k)
            {
                case FrameKind.Gold: return M(new Color(1f, 0.9f, 0.55f), new Color(0.86f, 0.64f, 0.22f), new Color(0.5f, 0.33f, 0.1f), new Color(0.11f, 0.085f, 0.06f, 0.96f));
                case FrameKind.Legend: return M(new Color(1f, 0.85f, 0.5f), new Color(0.95f, 0.55f, 0.18f), new Color(0.55f, 0.25f, 0.06f), new Color(0.12f, 0.07f, 0.04f, 0.96f));
                case FrameKind.Rare: return M(new Color(0.98f, 0.7f, 0.95f), new Color(0.72f, 0.42f, 0.75f), new Color(0.38f, 0.2f, 0.42f), new Color(0.1f, 0.07f, 0.1f, 0.96f));
                case FrameKind.Steel: return M(new Color(0.85f, 0.88f, 0.92f), new Color(0.55f, 0.58f, 0.64f), new Color(0.28f, 0.3f, 0.35f), new Color(0.07f, 0.075f, 0.09f, 0.94f));
                case FrameKind.Blood: return M(new Color(1f, 0.6f, 0.5f), new Color(0.72f, 0.25f, 0.2f), new Color(0.38f, 0.1f, 0.08f), new Color(0.1f, 0.05f, 0.05f, 0.95f));
                case FrameKind.Plain: return M(new Color(0.42f, 0.36f, 0.28f), new Color(0.3f, 0.26f, 0.2f), new Color(0.16f, 0.13f, 0.1f), new Color(0.06f, 0.055f, 0.05f, 0.9f));
                default: return M(new Color(0.88f, 0.72f, 0.48f), new Color(0.62f, 0.47f, 0.28f), new Color(0.33f, 0.23f, 0.13f), new Color(0.085f, 0.07f, 0.06f, 0.95f));
            }
        }

        private static Metal M(Color hi, Color mid, Color lo, Color fill) => new Metal { hi = hi, mid = mid, lo = lo, fill = fill };

        // ---------------- Рамка ----------------
        public static Sprite FrameSprite(FrameKind kind)
        {
            if (frames.TryGetValue(kind, out var s) && s != null) return s;
            var m = MetalOf(kind);
            int n = FrameSize;
            var tex = NewTex(n, n);
            var px = new Color[n * n];
            var outline = new Color(0.02f, 0.015f, 0.01f, 1f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, n - 1 - y)); // расстояние до края
                Color c;
                if (d == 0) c = outline;
                else if (d <= 2)
                {
                    // Основной обод: свет сверху-слева, тень снизу-справа.
                    bool lit = (y >= n - 1 - d && x > d) || (x == d && y > d);
                    bool dark = (y == d && x > d) || (x == n - 1 - d && y < n - 1 - d);
                    c = d == 1 ? (lit ? m.hi : dark ? m.lo : m.mid) : (dark ? m.lo : m.mid);
                }
                else if (d == 3) c = outline;
                else if (d == 4) c = Color.Lerp(m.mid, m.fill, 0.35f);
                else
                {
                    // Заливка с лёгким виньетированием к краю.
                    c = m.fill;
                    if (d == 5) c = Color.Lerp(m.fill, Color.black, 0.35f);
                }
                px[y * n + x] = c;
            }
            // Заклёпки в углах (6×6 квадрат поверх обода).
            for (int cy = 0; cy < 2; cy++)
            for (int cx = 0; cx < 2; cx++)
            {
                int ox = cx == 0 ? 0 : n - 6, oy = cy == 0 ? 0 : n - 6;
                for (int y = 0; y < 6; y++)
                for (int x = 0; x < 6; x++)
                {
                    bool edge = x == 0 || y == 0 || x == 5 || y == 5;
                    Color c = edge ? outline : (y >= 3 && x <= 2) ? m.hi : (y <= 1 || x >= 4) ? m.lo : m.mid;
                    if (x == 2 && y == 3) c = Color.Lerp(m.hi, Color.white, 0.6f);
                    px[(oy + y) * n + ox + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(FrameBorder, FrameBorder, FrameBorder, FrameBorder));
            s.name = "Frame_" + kind;
            frames[kind] = s;
            return s;
        }

        /// <summary>Панель в рамке. scale — сколько UI-пикселей на пиксель рамки (3 — окна, 2 — мелочь).</summary>
        public static Image Panel(string name, Transform parent, FrameKind kind, float scale = 3f)
        {
            var img = HUD.Img(name, parent, Color.white);
            SetFrame(img, kind, scale);
            return img;
        }

        public static void SetFrame(Image img, FrameKind kind, float scale = 3f)
        {
            if (img == null) return;
            img.sprite = FrameSprite(kind);
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            img.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.5f, scale);
            img.color = Color.white;
        }

        // ---------------- Свечение выбранного ----------------
        public static Sprite GlowSprite()
        {
            if (glow != null) return glow;
            const int n = 64, b = 28;
            var tex = NewTex(n, n);
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // Расстояние до внутреннего прямоугольника (кольцо — центр прозрачный).
                float dx = Mathf.Max(0f, Mathf.Max(b - x, x - (n - 1 - b)));
                float dy = Mathf.Max(0f, Mathf.Max(b - y, y - (n - 1 - b)));
                float d = Mathf.Sqrt(dx * dx + dy * dy) / b;
                float a = dx == 0f && dy == 0f ? 0f : Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            glow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            glow.name = "Glow";
            return glow;
        }

        /// <summary>Свечение вокруг target (дочерний объект, растянут на spread за края). Видимость — через SetActive.</summary>
        public static Image Glow(RectTransform target, Color color, float spread = 26f)
        {
            var img = HUD.Img("Glow", target, color);
            img.sprite = GlowSprite();
            img.type = Image.Type.Sliced;
            img.fillCenter = false;
            img.pixelsPerUnitMultiplier = 28f / Mathf.Max(1f, spread);
            HUD.Stretch(img.rectTransform, -spread, -spread, -spread, -spread);
            img.transform.SetAsFirstSibling();
            return img;
        }

        // ---------------- Полосы ----------------
        /// <summary>Горизонтальная полоса, тающая вправо (подложка под заголовок региона).</summary>
        public static Image FadeStrip(string name, Transform parent, Color color)
        {
            if (strip == null)
            {
                var tex = NewTex(64, 1);
                tex.filterMode = FilterMode.Bilinear;
                for (int x = 0; x < 64; x++) tex.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.Clamp01(1.25f - x / 52f)));
                tex.Apply(false, true);
                strip = Sprite.Create(tex, new Rect(0, 0, 64, 1), new Vector2(0f, 0.5f), 100f);
                strip.name = "FadeStrip";
            }
            var img = HUD.Img(name, parent, color);
            img.sprite = strip;
            return img;
        }

        /// <summary>Полоса со световым бликом сверху (HP, опыт) — спрайт для заливки.</summary>
        public static Sprite BarSprite()
        {
            if (bar != null) return bar;
            var tex = NewTex(4, 8);
            for (int y = 0; y < 8; y++)
            {
                float k = y >= 6 ? 1.35f : y <= 1 ? 0.65f : 1f;
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(k, k, k, 1f));
            }
            tex.Apply(false, true);
            bar = Sprite.Create(tex, new Rect(0, 0, 4, 8), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(1, 3, 1, 3));
            bar.name = "Bar";
            return bar;
        }

        public static void MakeBar(Image fill)
        {
            fill.sprite = BarSprite();
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 0.5f;
        }

        /// <summary>Вертикальный градиент (низ темнее) — подложка арта карты.</summary>
        public static Sprite FadeSprite()
        {
            if (fade != null) return fade;
            var tex = NewTex(1, 32);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < 32; y++) { float k = Mathf.Lerp(0.45f, 1.1f, y / 31f); tex.SetPixel(0, y, new Color(k, k, k, 1f)); }
            tex.Apply(false, true);
            fade = Sprite.Create(tex, new Rect(0, 0, 1, 32), new Vector2(0.5f, 0.5f), 100f);
            fade.name = "Fade";
            return fade;
        }

        // ---------------- Редкость ----------------
        public static FrameKind RarityFrame(CardRarity r) => r switch
        {
            CardRarity.Legendary => FrameKind.Legend,
            CardRarity.Shop => FrameKind.Rare,
            _ => FrameKind.Bronze
        };

        public static Color RarityColor(CardRarity r) => r switch
        {
            CardRarity.Legendary => new Color(1f, 0.72f, 0.3f),
            CardRarity.Shop => new Color(0.95f, 0.55f, 0.9f),
            _ => new Color(0.85f, 0.72f, 0.5f)
        };

        public static string RarityLabel(CardRarity r) => r switch
        {
            CardRarity.Legendary => "★ легендарная",
            CardRarity.Shop => "★ редкая",
            _ => "★ наследство"
        };

        /// <summary>Подсказка клавиши в квадратных скобках: Key("Enter") + " / " + Key("A").</summary>
        public static string Key(string k) => $"<color=#E8C77A>[{k}]</color>";

        // ---------------- Иконки ----------------
        // '.' — пусто, '#' — контур, 'x' — основной, 'o' — блик, 's' — тень, 'h' — рукоять/второй цвет.
        private static readonly string[] SwordMask =
        {
            "..........###",
            ".........#oo#",
            "........#oxs#",
            ".......#oxs#.",
            "......#oxs#..",
            ".#...#oxs#...",
            "#h#.#oxs#....",
            ".#h#oxs#.....",
            "..#hxs#......",
            "..#shh#......",
            ".#hh##h#.....",
            "#hh#..#h#....",
            "###....#.....",
        };
        private static readonly string[] BootMask =
        {
            "....######...",
            "...#oxxxxs#..",
            "...#oxxxxs#..",
            "...#oxxxxs#..",
            "...#oxxxxs#..",
            "...#oxxxxs##.",
            "...#oxxxxxss#",
            "..#oxxxxxxxs#",
            ".#oxxxxxxxxs#",
            "#hhhhhhhhhhh#",
            "#############",
            "o.o..........",
            ".o.o.........",
        };
        private static readonly string[] HeartMask =
        {
            ".............",
            "..###...###..",
            ".#oox#.#xxx#.",
            "#ooxxx#xxxxs#",
            "#oxxxxxxxxxs#",
            "#xxxxxxxxxxs#",
            ".#xxxxxxxxs#.",
            "..#xxxxxxs#..",
            "...#xxxxs#...",
            "....#xxs#....",
            ".....#s#.....",
            "......#......",
            ".............",
        };
        private static readonly string[] CoinMask =
        {
            "......#......",
            ".....#o#.....",
            "....#oox#....",
            "...#ooxxx#...",
            "..#oox#xxs#..",
            ".#oox#h#xss#.",
            "#ooxx#h#xsss#",
            ".#xxx#h#sss#.",
            "..#xxs#sss#..",
            "...#xssss#...",
            "....#xss#....",
            ".....#s#.....",
            "......#......",
        };
        private static readonly string[] StarMask =
        {
            "......#......",
            ".....#o#.....",
            ".....#o#.....",
            "....#oxs#....",
            "#####oxs#####",
            "#oooxxxxxsss#",
            ".#ooxxxxxss#.",
            "..#oxxxxxs#..",
            "..#xxxxxxs#..",
            ".#xxxs#sxxs#.",
            ".#xs##.##ss#.",
            "#s##.....##s#",
            "##.........##",
        };
        private static readonly string[] DieMask =
        {
            "#############",
            "#ooooooooooo#",
            "#o##xxxxx##s#",
            "#o##xxxxx##s#",
            "#oxxxxxxxxxs#",
            "#oxxxx##xxxs#",
            "#oxxxx##xxxs#",
            "#oxxxxxxxxxs#",
            "#o##xxxxx##s#",
            "#o##xxxxx##s#",
            "#sssssssssss#",
            "#############",
            ".............",
        };
        private static readonly string[] ShieldMask =
        {
            "#############",
            "#oooooxxxxxs#",
            "#ooh#ooxxxss#",
            "#oxh#oxxxxss#",
            "#hhhhhhhhhhs#",
            "#oxh#xxxxxss#",
            "#oxh#xxxxxss#",
            ".#xh#xxxxss#.",
            ".#xh#xxxxss#.",
            "..#h#xxxss#..",
            "...#xxxss#...",
            "....#xss#....",
            ".....###.....",
        };
        private static readonly string[] ScrollMask =
        {
            ".###########.",
            "#ohooooooooh#",
            "#ohxxxxxxxxh#",
            ".#hx#####xh#.",
            ".#hxxxxxxxh#.",
            ".#hx####xxh#.",
            ".#hxxxxxxxh#.",
            ".#hx#####xh#.",
            ".#hxxxxxxxh#.",
            ".#hx###xxxh#.",
            "#ohxxxxxxxxh#",
            "#ohsssssssshs",
            ".###########.",
        };

        public static Sprite IconSprite(UIIcon id)
        {
            if (icons.TryGetValue(id, out var s) && s != null) return s;
            string[] mask;
            Color main, h;
            switch (id)
            {
                case UIIcon.Sword: mask = SwordMask; main = new Color(0.78f, 0.82f, 0.88f); h = new Color(0.62f, 0.38f, 0.18f); break;
                case UIIcon.Boot: mask = BootMask; main = new Color(0.98f, 0.82f, 0.4f); h = new Color(0.55f, 0.32f, 0.15f); break;
                case UIIcon.Heart: mask = HeartMask; main = new Color(0.9f, 0.2f, 0.22f); h = main; break;
                case UIIcon.Coin: mask = CoinMask; main = new Color(1f, 0.78f, 0.22f); h = new Color(0.65f, 0.42f, 0.08f); break;
                case UIIcon.Star: mask = StarMask; main = new Color(1f, 0.82f, 0.3f); h = main; break;
                case UIIcon.Die: mask = DieMask; main = new Color(0.94f, 0.9f, 0.82f); h = main; break;
                case UIIcon.Shield: mask = ShieldMask; main = new Color(0.4f, 0.55f, 0.9f); h = new Color(0.95f, 0.8f, 0.35f); break;
                default: mask = ScrollMask; main = new Color(0.93f, 0.85f, 0.66f); h = new Color(0.6f, 0.4f, 0.2f); break;
            }
            int n = 13;
            var tex = NewTex(n, n);
            var outline = new Color(0.05f, 0.03f, 0.02f, 1f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                char c = y < mask.Length && x < mask[y].Length ? mask[y][x] : '.';
                Color col = c switch
                {
                    '#' => outline,
                    'x' => main,
                    'o' => Color.Lerp(main, Color.white, 0.55f),
                    's' => Color.Lerp(main, Color.black, 0.4f),
                    'h' => h,
                    _ => Color.clear
                };
                tex.SetPixel(x, n - 1 - y, col);
            }
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            s.name = "Icon_" + id;
            icons[id] = s;
            return s;
        }

        public static Image Icon(string name, Transform parent, UIIcon id, float size)
        {
            var img = HUD.Img(name, parent, Color.white);
            img.sprite = IconSprite(id);
            img.preserveAspect = true;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        private static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.hideFlags = HideFlags.DontSave;
            return t;
        }
    }
}
