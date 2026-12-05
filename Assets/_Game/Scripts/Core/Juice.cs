using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // «Сочность» боя: хит-стоп (замирание), тряска камеры, искры частиц.
    public class Juice : MonoBehaviour
    {
        private static Juice instance;
        private static float lastHitStop = -10f;
        private static Material fallbackParticleMat;

        private static Juice Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("[Juice]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Juice>();
                return instance;
            }
        }

        /// <summary>Короткое замирание времени на мощном попадании. Не чаще, чем раз в 0.15 с.</summary>
        public static void HitStop(float duration)
        {
            if (!Application.isPlaying || Time.unscaledTime - lastHitStop < 0.15f || Time.timeScale < 0.99f) return;
            lastHitStop = Time.unscaledTime;
            Instance.StartCoroutine(Instance.HitStopRoutine(duration));
        }

        private IEnumerator HitStopRoutine(float duration)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(duration);
            if (Time.timeScale > 0f) Time.timeScale = 1f; // 0 — пауза, её не сбрасываем
        }

        public static void Shake(float amplitude, float duration)
        {
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.Shake(amplitude, duration);
        }

        /// <summary>Вспышка искр. Цвет умножается на HDR-цвет материала частиц → Bloom.</summary>
        public static void Sparks(Vector3 pos, Color color, int count, float speed = 6f)
        {
            var go = new GameObject("VFX_Sparks");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = color;
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(1, count);
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        private static Material ParticleMaterial()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.theme != null && gm.theme.particleMaterial != null) return gm.theme.particleMaterial;
            if (fallbackParticleMat == null)
            {
                fallbackParticleMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                fallbackParticleMat.SetColor("_BaseColor", new Color(2.5f, 2.5f, 2.5f));
            }
            return fallbackParticleMat;
        }
    }
}
