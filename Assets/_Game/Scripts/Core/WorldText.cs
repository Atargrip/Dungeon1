using UnityEngine;

namespace DungeonJam
{
    // Шрифты игры (оба — SIL OFL 1.1, лицензии лежат рядом в Resources/Fonts):
    // Handjet — весь текст, Press Start 2P — крупные заголовки.
    public static class GameFont
    {
        private static Font font, title;
        public static Font Get() => font != null ? font : (font = Load("Fonts/Handjet"));
        public static Font Title() => title != null ? title : (title = Load("Fonts/PressStart2P"));

        /// <summary>Handjet узкий и с низкой строчной: мелкий текст увеличиваем сильнее, крупный — чуть-чуть.</summary>
        public static int Size(int designed) => Mathf.RoundToInt(designed * 1.12f + 3f);
        public const float WorldScale = 0.9f; // Press Start 2P шире и крупнее Handjet

        /// <summary>
        /// Подбирает размер шрифта, при котором весь текст full помещается по высоте в рамку t
        /// (от maxSize вниз до minSize). Вызывать до посимвольной печати, чтобы размер не прыгал.
        /// </summary>
        public static void Fit(UnityEngine.UI.Text t, string full, int maxSize, int minSize)
        {
            var size = t.rectTransform.rect.size;
            if (size.x <= 1f || size.y <= 1f || string.IsNullOrEmpty(full)) { t.fontSize = maxSize; return; }
            var gen = new TextGenerator();
            for (int s = maxSize; s >= minSize; s--)
            {
                t.fontSize = s;
                var settings = t.GetGenerationSettings(new Vector2(size.x, 100000f));
                float h = gen.GetPreferredHeight(full, settings) / Mathf.Max(0.01f, t.pixelsPerUnit);
                if (h <= size.y) return;
            }
            t.fontSize = minSize;
        }

        public static void MakeTitle(UnityEngine.UI.Text t, int size)
        {
            t.font = Title();
            t.fontSize = size;
        }

        private static Font Load(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }

    // Текст в мире (подписи магазина, сундуков, цифры урона).
    public static class WorldText
    {
        public static TextMesh Create(Transform parent, Vector3 localPos, string text, Color color, float size = 1f)
        {
            var go = new GameObject("Label");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = GameFont.Title(); // жирный пиксельный: тонкий Handjet в мире не читается
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 0.07f * size * GameFont.WorldScale;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = tm.font.material;
            mr.sortingOrder = 1;
            go.AddComponent<Billboard>();

            // Тёмная тень под текстом: без неё подписи теряются на траве.
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(go.transform, false);
            var stm = sh.AddComponent<TextMesh>();
            stm.font = tm.font;
            stm.fontSize = tm.fontSize;
            stm.anchor = tm.anchor;
            stm.alignment = tm.alignment;
            stm.color = new Color(0f, 0f, 0f, 0.85f);
            var smr = sh.GetComponent<MeshRenderer>();
            smr.sharedMaterial = tm.font.material;
            smr.sortingOrder = 0;
            go.AddComponent<TextShadow>().Init(tm, stm);
            return tm;
        }
    }

    // Держит тень в такт с текстом (текст подписи меняют на лету). Цветовые теги убираем — тень чёрная.
    public class TextShadow : MonoBehaviour
    {
        private static readonly System.Text.RegularExpressions.Regex ColorTag =
            new System.Text.RegularExpressions.Regex("</?color[^>]*>");
        private TextMesh src, dst;
        private string last;

        public void Init(TextMesh source, TextMesh shadow) { src = source; dst = shadow; Sync(); }

        private void LateUpdate() => Sync();

        private void Sync()
        {
            if (src == null || dst == null) return;
            dst.characterSize = src.characterSize;
            dst.gameObject.SetActive(src.gameObject.activeInHierarchy && src.GetComponent<MeshRenderer>().enabled);
            dst.transform.localPosition = new Vector3(1f, -1f, 0f) * src.characterSize * 0.9f; // ~1 пиксель шрифта
            float a = src.color.a * 0.85f;
            if (!Mathf.Approximately(dst.color.a, a)) dst.color = new Color(0f, 0f, 0f, a);
            if (last == src.text) return;
            last = src.text;
            dst.text = last == null ? null : ColorTag.Replace(last, "");
        }
    }

    public static class DamageNumbers
    {
        public static void Spawn(Vector3 pos, float amount, Color color) =>
            Spawn(pos, Mathf.Max(1, Mathf.RoundToInt(amount)).ToString(), color);

        public static void Spawn(Vector3 pos, string text, Color color, float size = 1f)
        {
            var tm = WorldText.Create(null, pos + Random.insideUnitSphere * 0.3f, text, color, size);
            tm.gameObject.name = "FloatingText";
            tm.gameObject.AddComponent<FloatingText>();
        }
    }

    public class Billboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }
    }

    public class FloatingText : MonoBehaviour
    {
        public float lifetime = 0.9f;
        public float riseSpeed = 1.6f;
        private TextMesh tm;
        private Color baseColor;
        private float t;

        private void Awake()
        {
            tm = GetComponent<TextMesh>();
            baseColor = tm.color;
        }

        private void Update()
        {
            t += Time.deltaTime;
            transform.position += Vector3.up * riseSpeed * Time.deltaTime;
            var c = baseColor;
            c.a = Mathf.Clamp01(1f - t / lifetime) * baseColor.a;
            tm.color = c;
            if (t >= lifetime) Destroy(gameObject);
        }
    }
}
