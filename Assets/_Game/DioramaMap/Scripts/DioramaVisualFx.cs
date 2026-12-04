using UnityEngine;

namespace DungeonJam.Diorama
{
    /// <summary>Простое вращение/покачивание/мерцание декоративных деталей диорамы (колесо мельницы, лодка, маяк).</summary>
    public class DioramaVisualFx : MonoBehaviour
    {
        public enum Mode { Spin, Bob, PulseLight }

        public Mode mode = Mode.Spin;
        public Vector3 axis = Vector3.right;
        public float speed = 45f;
        public float amplitude = 0.08f;

        private Vector3 baseLocalPos;
        private Light targetLight;
        private float baseIntensity;
        private float phase;

        private void Awake()
        {
            baseLocalPos = transform.localPosition;
            targetLight = GetComponent<Light>();
            if (targetLight != null) baseIntensity = targetLight.intensity;
            phase = (transform.position.x * 0.37f + transform.position.z * 0.71f) % 6.283f;
        }

        private void Update()
        {
            float t = Time.time + phase;
            switch (mode)
            {
                case Mode.Spin:
                    transform.Rotate(axis, speed * Time.deltaTime, Space.Self);
                    break;
                case Mode.Bob:
                    transform.localPosition = baseLocalPos + axis.normalized * (Mathf.Sin(t * speed) * amplitude);
                    break;
                case Mode.PulseLight:
                    if (targetLight != null)
                        targetLight.intensity = baseIntensity * (1f + Mathf.Sin(t * speed) * amplitude);
                    break;
            }
        }
    }
}
