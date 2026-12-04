using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam.Diorama
{
    /// <summary>
    /// Плавно меняет свет, туман, фон неба и эмбиент при перемещении между деревней, лугом, пещерой и горами.
    /// Работает с любым Transform-целью (PreviewExplorer, игрок, или фокус основной камеры).
    /// </summary>
    public class DioramaAtmosphereDirector : MonoBehaviour
    {
        public DioramaMapData mapData;
        public Light sun;
        public Transform target;
        public float smoothSpeed = 4f;

        private float[] weights;
        private Color curAmbient, curFog, curSunColor;
        private float curFogStart, curFogEnd, curSunIntensity, curShadowStrength;
        private Vector3 curSunEuler;
        private bool initialized;

        public string CurrentBiomeName { get; private set; } = "";

        private void Start()
        {
            if (mapData == null) mapData = FindFirstObjectByType<DioramaMapData>();
            if (sun == null) sun = RenderSettings.sun;
            if (target == null)
            {
                var preview = FindFirstObjectByType<DioramaPreviewExplorer>();
                if (preview != null) target = preview.transform;
                else if (Camera.main != null) target = Camera.main.transform;
            }
            if (mapData != null && mapData.zones.Count > 0)
            {
                weights = new float[mapData.zones.Count];
                SnapNow();
            }
        }

        public void SnapNow()
        {
            if (mapData == null || mapData.zones.Count == 0 || target == null) return;
            weights ??= new float[mapData.zones.Count];
            SampleBlended(out curAmbient, out curFog, out curFogStart, out curFogEnd,
                out curSunColor, out curSunIntensity, out curSunEuler, out curShadowStrength);
            Apply();
            initialized = true;
        }

        private void Update()
        {
            if (mapData == null || mapData.zones.Count == 0) return;
            if (target == null)
            {
                var preview = FindFirstObjectByType<DioramaPreviewExplorer>();
                if (preview != null) target = preview.transform;
                else if (Camera.main != null) target = Camera.main.transform;
                if (target == null) return;
            }
            if (!initialized) { SnapNow(); return; }

            SampleBlended(out var amb, out var fog, out float fs, out float fe,
                out var sc, out float si, out var se, out float sh);

            float k = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
            curAmbient = Color.Lerp(curAmbient, amb, k);
            curFog = Color.Lerp(curFog, fog, k);
            curFogStart = Mathf.Lerp(curFogStart, fs, k);
            curFogEnd = Mathf.Lerp(curFogEnd, fe, k);
            curSunColor = Color.Lerp(curSunColor, sc, k);
            curSunIntensity = Mathf.Lerp(curSunIntensity, si, k);
            curSunEuler = new Vector3(
                Mathf.LerpAngle(curSunEuler.x, se.x, k),
                Mathf.LerpAngle(curSunEuler.y, se.y, k),
                Mathf.LerpAngle(curSunEuler.z, se.z, k));
            curShadowStrength = Mathf.Lerp(curShadowStrength, sh, k);
            Apply();
        }

        private void SampleBlended(out Color amb, out Color fog, out float fs, out float fe,
            out Color sc, out float si, out Vector3 se, out float sh)
        {
            mapData.EvaluateWeights(target.position, weights);
            amb = Color.black;
            fog = Color.black;
            fs = fe = 0f;
            sc = Color.black;
            si = sh = 0f;
            Vector2 sunDirX = Vector2.zero, sunDirY = Vector2.zero;
            int bestIdx = 0;
            float bestW = -1f;

            for (int i = 0; i < mapData.zones.Count; i++)
            {
                float w = weights[i];
                var z = mapData.zones[i];
                if (w > bestW) { bestW = w; bestIdx = i; }
                amb += z.ambientColor * w;
                fog += z.fogColor * w;
                fs += z.fogStart * w;
                fe += z.fogEnd * w;
                sc += z.sunColor * w;
                si += z.sunIntensity * w;
                sh += z.shadowStrength * w;
                sunDirX += new Vector2(Mathf.Cos(z.sunEuler.x * Mathf.Deg2Rad), Mathf.Sin(z.sunEuler.x * Mathf.Deg2Rad)) * w;
                sunDirY += new Vector2(Mathf.Cos(z.sunEuler.y * Mathf.Deg2Rad), Mathf.Sin(z.sunEuler.y * Mathf.Deg2Rad)) * w;
            }
            CurrentBiomeName = mapData.zones[bestIdx].displayName;
            se = new Vector3(
                Mathf.Atan2(sunDirX.y, sunDirX.x) * Mathf.Rad2Deg,
                Mathf.Atan2(sunDirY.y, sunDirY.x) * Mathf.Rad2Deg,
                0f);
        }

        private void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = curAmbient * 1.35f;
            RenderSettings.ambientEquatorColor = curAmbient;
            RenderSettings.ambientGroundColor = curAmbient * 0.48f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = curFog;
            RenderSettings.fogStartDistance = curFogStart;
            RenderSettings.fogEndDistance = curFogEnd;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = curFog;
            }
            if (sun != null)
            {
                sun.color = curSunColor;
                sun.intensity = curSunIntensity;
                sun.shadowStrength = curShadowStrength;
                sun.transform.rotation = Quaternion.Euler(curSunEuler);
            }
        }
    }
}
