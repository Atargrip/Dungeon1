using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // Подсказка с иконками кнопок: «{interact} говорить  {deck} колода». Токены {действие} заменяются иконками
    // текущего устройства (InputGlyphs), строки через \n. Перестраивается при смене текста или устройства.
    public class PromptText : MonoBehaviour
    {
        private static readonly Regex Token = new Regex(@"\{([^{}]+)\}");

        private string text = "", built;
        private bool builtPad;
        private int fontSize;
        private Color color;
        private TextAnchor anchor;
        private float glyphH;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Прозрачность всей подсказки (для мигания).</summary>
        public float Alpha
        {
            set
            {
                var g = GetComponent<CanvasGroup>();
                if (g == null) g = gameObject.AddComponent<CanvasGroup>();
                g.alpha = value;
            }
        }

        /// <summary>Подсказка в parent; размер подгоняется по содержимому вокруг pivot (по anchor).</summary>
        public static PromptText Create(Transform parent, int fontSize, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var rt = HUD.NewRect("Prompt", parent);
            var p = rt.gameObject.AddComponent<PromptText>();
            p.fontSize = fontSize;
            p.color = color;
            p.anchor = anchor;
            p.glyphH = Mathf.Round(GameFont.Size(fontSize) * 1.3f);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childAlignment = anchor;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = v.childForceExpandHeight = false;
            v.spacing = 4f;
            var fit = rt.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return p;
        }

        public string Value
        {
            get => text;
            set => Set(value);
        }

        public void Set(string value)
        {
            text = value ?? "";
            if (built != text || builtPad != InputGlyphs.Pad) Rebuild();
        }

        private void LateUpdate()
        {
            if (builtPad != InputGlyphs.Pad) Rebuild();
        }

        private void Rebuild()
        {
            built = text;
            builtPad = InputGlyphs.Pad;
            for (int i = transform.childCount - 1; i >= 0; i--) { var c = transform.GetChild(i).gameObject; c.SetActive(false); Destroy(c); }
            if (text.Length == 0) return;
            foreach (var line in text.Split('\n'))
            {
                var row = HUD.NewRect("Row", transform);
                var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.childAlignment = anchor;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = h.childForceExpandHeight = false;
                h.spacing = 7f;
                int at = 0;
                foreach (Match m in Token.Matches(line))
                {
                    Segment(row, line.Substring(at, m.Index - at));
                    string token = m.Groups[1].Value;
                    bool kb = !builtPad && InputGlyphs.IsAction(token);
                    foreach (var k in InputGlyphs.Keys(token, builtPad)) InputGlyphs.Glyph(row, k, glyphH, kb);
                    at = m.Index + m.Length;
                }
                Segment(row, line.Substring(at));
                if (row.childCount == 0) Segment(row, " ");
            }
        }

        private void Segment(RectTransform row, string s)
        {
            if (s.Length == 0) return;
            if (s.Trim().Length == 0 && row.childCount == 0) return;
            var t = HUD.Txt("Text", row, s, fontSize, TextAnchor.MiddleLeft, color);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
    }
}
