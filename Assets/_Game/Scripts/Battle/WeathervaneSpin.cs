using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // Флюгер на арене: перед боем стрелка раскручивается и останавливается, указывая на выпавшую погоду.
    // Модель — D_Weathervane карты-диорамы (дочерний «Vane» сам медленно крутится через DioramaVisualFx — его отключаем).
    public class WeathervaneSpin : MonoBehaviour
    {
        private Transform vane;

        public static WeathervaneSpin Spawn(GameObject prefab, Vector3 pos, float yaw, float scale, Transform parent)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f), parent);
            go.name = "ArenaWeathervane";
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            // Подсветка: в тёмной пещере и в бурю флюгер должно быть видно.
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = new Vector3(0.6f, 1.6f, -0.6f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.8f, 0.45f);
            glow.intensity = 3f;
            glow.range = 5f;
            var s = go.AddComponent<WeathervaneSpin>();
            s.vane = go.transform.Find("Vane");
            if (s.vane != null)
                foreach (var b in s.vane.GetComponentsInChildren<MonoBehaviour>())
                    if (b != null && b.GetType().Name == "DioramaVisualFx") b.enabled = false;
            return s;
        }

        /// <summary>Стрелка крутится, замедляется и встаёт на угол targetYaw (мировой).</summary>
        public IEnumerator SpinTo(float targetYaw, float duration)
        {
            if (vane == null) yield break;
            float start = vane.eulerAngles.y;
            float turns = 360f * Random.Range(3, 5);
            float delta = Mathf.DeltaAngle(start, targetYaw) + turns;
            float t = 0f;
            float creak = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / Mathf.Max(0.1f, duration);
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f); // быстро и с затуханием
                vane.rotation = Quaternion.Euler(0f, start + delta * k, 0f);
                creak -= Time.unscaledDeltaTime;
                if (creak <= 0f && t < 0.85f)
                {
                    creak = Mathf.Lerp(0.08f, 0.35f, t);
                    AudioManager.PlayAt(SoundId.UiMove, vane.position, 0.35f, Mathf.Lerp(1.4f, 0.8f, t));
                }
                yield return null;
            }
            AudioManager.PlayAt(SoundId.UiConfirm, vane.position, 0.6f, 0.8f);
            Juice.Sparks(vane.position, new Color(1f, 0.85f, 0.4f), 12, 3f);
        }
    }
}
