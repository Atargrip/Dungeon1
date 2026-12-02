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

        private Vector3 velocity;
        private Vector3 basePosition;
        private float currentDistance;
        private float shakeAmplitude, shakeTime, shakeDuration;

        /// <summary>Тряска камеры: амплитуда в метрах, затухает за duration.</summary>
        public void Shake(float amplitude, float duration)
        {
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
            if (!TryGetFocus(out var center, out float spread)) return;
            float target = distance + Mathf.Min(spread * extraDistancePerUnit, maxExtraDistance);
            currentDistance = Mathf.Lerp(currentDistance, target, 1f - Mathf.Exp(-3f * Time.deltaTime));
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desired = center + lookOffset - rot * Vector3.forward * currentDistance;
            basePosition = Vector3.SmoothDamp(basePosition, desired, ref velocity, smoothTime);
            transform.SetPositionAndRotation(basePosition + ShakeOffset(), rot);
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
            foreach (var p in gm.Players)
            {
                if (p == null || (anyAlive && p.IsDowned)) continue;
                spread = Mathf.Max(spread, Vector3.Distance(CombatUtil.Flat(p.transform.position), CombatUtil.Flat(center)));
            }
            return true;
        }
    }
}
