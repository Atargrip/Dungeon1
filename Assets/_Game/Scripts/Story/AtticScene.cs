using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // Чердак отцовского дома (пролог и эпилог «Диорамы судьбы»). Стоит в сцене игры в стороне от карты.
    // Модель строит редактор (VoxelModels.Attic); здесь — точки для катсцен, крышка сундука, свеча, дождь за окном и молнии.
    public class AtticScene : MonoBehaviour
    {
        public static AtticScene Instance { get; private set; }

        public Transform heroSpot;
        public Transform diceSpot;
        public Transform focus;
        public Transform chestLid;
        public Transform chestGlow;
        public Light candleLight;
        public Light windowLight;
        public Transform rainArea;

        private float candleBase, windowBase;
        private float nextThunder;

        public Vector3 HeroPosition => heroSpot != null ? heroSpot.position : transform.position;
        public Quaternion HeroRotation => heroSpot != null ? heroSpot.rotation : transform.rotation;
        public Vector3 DicePosition => diceSpot != null ? diceSpot.position : transform.position + Vector3.up;
        public Vector3 Focus => focus != null ? focus.position : transform.position;

        private void Awake()
        {
            Instance = this;
            if (candleLight != null) candleBase = candleLight.intensity;
            if (windowLight != null) windowBase = windowLight.intensity;
            if (chestGlow != null) chestGlow.gameObject.SetActive(false);
            nextThunder = Time.time + Random.Range(3f, 6f);
            BuildRain();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (candleLight != null)
                candleLight.intensity = candleBase * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 6f, 0.3f));
            if (windowLight == null) return;
            // Редкие вспышки молний за окном.
            if (Time.time >= nextThunder)
            {
                nextThunder = Time.time + Random.Range(5f, 11f);
                StartCoroutine(Lightning());
            }
        }

        private IEnumerator Lightning()
        {
            for (int i = 0; i < 2; i++)
            {
                windowLight.intensity = windowBase * 6f;
                yield return new WaitForSecondsRealtime(0.06f);
                windowLight.intensity = windowBase;
                yield return new WaitForSecondsRealtime(0.09f);
            }
            if (Camera.main != null && Vector3.Distance(Camera.main.transform.position, transform.position) < 60f)
                AudioManager.PlayAt(SoundId.Explosion, transform.position, 0.15f, 0.4f);
        }

        /// <summary>Крышка откидывается, изнутри льётся тёплый свет.</summary>
        public IEnumerator OpenChest()
        {
            if (chestLid == null) yield break;
            AudioManager.PlayAt(SoundId.ChestOpen, chestLid.position, 0.8f);
            Quaternion from = chestLid.localRotation;
            Quaternion to = from * Quaternion.Euler(-105f, 0f, 0f);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.8f;
                chestLid.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            if (chestGlow != null) chestGlow.gameObject.SetActive(true);
            Vector3 p = chestLid.position + Vector3.up * 0.2f;
            Juice.Sparks(p, new Color(1f, 0.85f, 0.45f), 24, 3f);
            VFX.Burst(p, 0.1f, 0.9f, new Color(3f, 2.2f, 0.8f), 0.4f);
        }

        /// <summary>Сундук закрыт (эпилог начинается заново).</summary>
        public void ResetChest()
        {
            if (chestLid != null) chestLid.localRotation = Quaternion.identity;
            if (chestGlow != null) chestGlow.gameObject.SetActive(false);
        }

        private void BuildRain()
        {
            if (rainArea == null) return;
            var go = new GameObject("Rain");
            go.transform.SetParent(rainArea, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.7f;
            main.startSpeed = 0f;
            main.startSize = 0.04f;
            main.startColor = new Color(0.65f, 0.78f, 1f, 0.55f);
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 260f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(rainArea.localScale.x, 0.1f, rainArea.localScale.z);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1f);
            vel.y = new ParticleSystem.MinMaxCurve(-14f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 2f;
            var gm = GameManager.Instance;
            r.sharedMaterial = gm != null && gm.theme != null && gm.theme.particleMaterial != null
                ? gm.theme.particleMaterial
                : VFX.CreateMaterial(new Color(0.65f, 0.78f, 1f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }
    }
}
