using UnityEngine;

namespace DungeonJam
{
    // Изометрическая камера: фиксированный угол, следит за центром всех игроков и отдаляется при разбросе.
    [RequireComponent(typeof(Camera))]
    public class IsoCameraRig : MonoBehaviour
    {
        public static IsoCameraRig Instance { get; private set; }

        [Range(20f, 89f)] public float pitch = 52f;
        public float yaw = 45f;
        public float distance = 22f;
        public float extraDistancePerUnit = 0.9f;
        public float maxExtraDistance = 14f;
        public float smoothTime = 0.2f;
        public Vector3 lookOffset = new Vector3(0f, 1f, 0f);

        [Header("Срез стен")]
        [Tooltip("Верх стен и колонн между камерой и игроками становится полупрозрачным")]
        public bool cutawayEnabled = true;
        [Tooltip("Прозрачность срезанной стены: 0 — полностью исчезает, 1 — не меняется")]
        [Range(0f, 1f)] public float cutawayMinAlpha = 0.25f;
        [Tooltip("За сколько секунд стена становится полупрозрачной (и обратно)")]
        [Range(0.02f, 1f)] public float cutawayFadeTime = 0.15f;
        [Tooltip("Насколько далеко перед игроком (к камере) срезаются стены, м")]
        public float cutawayDepth = 9f;
        [Tooltip("Ширина зоны среза в стороны от игрока, м")]
        public float cutawayHalfWidth = 4.5f;

        [Header("Бой на большой арене")]
        [Tooltip("Насколько фокус тянется к ближайшему врагу (0 — только герои игрока)")]
        [Range(0f, 0.6f)] public float enemyPull = 0.3f;
        [Tooltip("Враг дальше этого не тянет камеру, м")]
        public float enemyPullRange = 16f;

        private Bounds? battleBounds;
        private Vector3 velocity;
        private Vector3 basePosition;
        private float currentDistance;
        private float shakeAmplitude, shakeTime, shakeDuration;
        private bool cinematic;
        private Vector3? focusOverride;
        private float zoom = 1f, zoomTarget = 1f;

        /// <summary>Кадр на точке (кубики и т.п.): zoom &lt; 1 — ближе. null — обычный режим.</summary>
        public void SetFocusOverride(Vector3? focus, float zoomFactor = 1f)
        {
            focusOverride = focus;
            zoomTarget = focus.HasValue ? zoomFactor : 1f;
        }

        /// <summary>Облёт арены перед боем: камера кружит от дальнего низкого ракурса к обычному.</summary>
        public System.Collections.IEnumerator Flyover(Vector3 center, float radius, float duration)
        {
            cinematic = true;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / Mathf.Max(0.1f, duration);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                float y = yaw - 160f * (1f - k);
                float p = Mathf.Lerp(24f, pitch, k);
                float d = Mathf.Lerp(Mathf.Max(distance * 1.4f, radius * 1.6f), distance, k);
                var rot = Quaternion.Euler(p, y, 0f);
                Vector3 look = center + lookOffset + Vector3.up * (1f - k) * 2f;
                transform.SetPositionAndRotation(look - rot * Vector3.forward * d, rot);
                yield return null;
            }
            cinematic = false;
            Snap();
        }

        /// <summary>Тряска камеры: амплитуда в метрах, затухает за duration.</summary>
        public void Shake(float amplitude, float duration)
        {
            if (!GameSettings.ScreenShake) return;
            float remaining = shakeTime > 0f ? shakeAmplitude * Mathf.Clamp01(shakeTime / shakeDuration) : 0f;
            if (remaining >= amplitude) return; // текущая тряска сильнее — не перебиваем
            shakeAmplitude = amplitude;
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeTime = shakeDuration;
        }

        private Vector3 ShakeOffset()
        {
            if (shakeTime <= 0f) return Vector3.zero;
            shakeTime -= Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(shakeTime / shakeDuration);
            return Random.insideUnitSphere * shakeAmplitude * k * k;
        }

        /// <summary>Переводит ввод стика/WASD в направление в мире относительно камеры.</summary>
        public static Vector3 ToWorld(Vector2 input)
        {
            float y = Instance != null ? Instance.yaw : 45f;
            return Quaternion.Euler(0f, y, 0f) * new Vector3(input.x, 0f, input.y);
        }

        private void Awake()
        {
            Instance = this;
            currentDistance = distance;
            basePosition = transform.position;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            if (cinematic) return;
            if (!TryGetFocus(out var center, out float spread)) return;
            zoom = Mathf.MoveTowards(zoom, zoomTarget, Time.unscaledDeltaTime * 1.2f);
            float target = (distance + Mathf.Min(spread * extraDistancePerUnit, maxExtraDistance)) * zoom;
            currentDistance = Mathf.Lerp(currentDistance, target, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desired = center + lookOffset - rot * Vector3.forward * currentDistance;
            basePosition = Vector3.SmoothDamp(basePosition, desired, ref velocity, smoothTime);
            transform.SetPositionAndRotation(basePosition + ShakeOffset(), rot);
        }

        /// <summary>Границы арены: фокус камеры не выходит за них (null — без ограничений, мир).</summary>
        public void SetBattleBounds(Bounds? bounds) => battleBounds = bounds;

        private Vector3 ApplyBattleFocus(Vector3 center)
        {
            if (battleBounds == null) return center;
            // Подтягиваем кадр к ближайшему врагу, чтобы бой был виден целиком.
            var foe = CombatUtil.NearestHostile(center, Team.Player, enemyPullRange);
            if (foe != null) center = Vector3.Lerp(center, foe.transform.position, enemyPull);
            var b = battleBounds.Value;
            return new Vector3(Mathf.Clamp(center.x, b.min.x, b.max.x), center.y, Mathf.Clamp(center.z, b.min.z, b.max.z));
        }

        public void Snap()
        {
            if (!TryGetFocus(out var center, out float spread)) return;
            currentDistance = distance + Mathf.Min(spread * extraDistancePerUnit, maxExtraDistance);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            basePosition = center + lookOffset - rot * Vector3.forward * currentDistance;
            transform.SetPositionAndRotation(basePosition, rot);
            velocity = Vector3.zero;
        }

        private bool TryGetFocus(out Vector3 center, out float spread)
        {
            center = Vector3.zero;
            spread = 0f;
            if (focusOverride.HasValue) { center = focusOverride.Value; return true; }
            var gm = GameManager.Instance;
            if (gm == null) return false;

            int count = 0;
            bool anyAlive = false;
            foreach (var p in gm.Players) if (p != null && !p.IsDowned) { anyAlive = true; break; }
            foreach (var p in gm.Players)
            {
                if (p == null || (anyAlive && p.IsDowned)) continue;
                center += p.transform.position;
                count++;
            }

            if (count == 0)
            {
                center = gm.FallbackFocus;
                return true;
            }

            center /= count;
            center = ApplyBattleFocus(center);
            foreach (var p in gm.Players)
            {
                if (p == null || (anyAlive && p.IsDowned)) continue;
                spread = Mathf.Max(spread, Vector3.Distance(CombatUtil.Flat(p.transform.position), CombatUtil.Flat(center)));
            }
            return true;
        }
    }
}
