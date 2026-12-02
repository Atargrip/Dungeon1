using UnityEngine;

namespace DungeonJam
{
    public static class GameFont
    {
        private static Font font;
        public static Font Get() => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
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
            tm.font = GameFont.Get();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 0.07f * size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            go.AddComponent<Billboard>();
            return tm;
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
