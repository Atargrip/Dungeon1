using UnityEngine;

namespace DungeonJam
{
    // Мерцание света факела.
    [RequireComponent(typeof(Light))]
    public class TorchFlicker : MonoBehaviour
    {
        [Range(0f, 1f)] public float variation = 0.3f;
        public float speed = 7f;

        private Light lightSource;
        private float baseIntensity, seed;

        private void Start()
        {
            lightSource = GetComponent<Light>();
            baseIntensity = lightSource.intensity;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed);
            lightSource.intensity = baseIntensity * (1f + (n - 0.5f) * 2f * variation);
        }
    }
}
