using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam.Diorama
{
    /// <summary>
    /// Данные отдельной карты-диорамы: точки спавна, зоны биомов для плавной смены атмосферы и список срезаемых крыш/сводов.
    /// Не зависит от GameManager — можно использовать как с ним, так и в автономной сцене просмотра.
    /// </summary>
    public class DioramaMapData : MonoBehaviour
    {
        [Serializable]
        public class BiomeZone
        {
            public string id;
            public string displayName;
            public Vector3 center;
            public Vector3 halfExtents;
            public Vector3 previewSpawn;
            public float blendMargin = 8f;

            [Header("Атмосфера")]
            public Color ambientColor = new Color(0.56f, 0.54f, 0.46f);
            public Color fogColor = new Color(0.58f, 0.72f, 0.84f);
            public float fogStart = 55f;
            public float fogEnd = 155f;
            public Color sunColor = new Color(1f, 0.92f, 0.78f);
            public float sunIntensity = 1.3f;
            public Vector3 sunEuler = new Vector3(48f, -35f, 0f);
            public float shadowStrength = 0.8f;
        }

        [Header("Точки интереса (для будущей привязки к игре)")]
        public Transform heroStart;
        public Transform shopSpot;
        public List<Transform> trainerSpots = new List<Transform>();
        public List<Transform> chestSpots = new List<Transform>();

        [Header("Биомы для плавного перехода атмосферы")]
        public List<BiomeZone> zones = new List<BiomeZone>();

        /// <summary>Вычисляет нормированный вес каждого биома в точке worldPos (плавный переход на границах).</summary>
        public void EvaluateWeights(Vector3 worldPos, float[] weights)
        {
            if (zones == null || zones.Count == 0 || weights == null) return;
            Vector3 localPos = transform.InverseTransformPoint(worldPos);
            float total = 0f;
            for (int i = 0; i < zones.Count && i < weights.Length; i++)
            {
                var z = zones[i];
                Vector3 d = localPos - z.center;
                float dx = Mathf.Max(0f, Mathf.Abs(d.x) - z.halfExtents.x);
                float dy = Mathf.Max(0f, Mathf.Abs(d.y) - z.halfExtents.y);
                float dz = Mathf.Max(0f, Mathf.Abs(d.z) - z.halfExtents.z);
                float dist = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                float margin = Mathf.Max(0.5f, z.blendMargin);
                float w = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(dist / margin));
                // Небольшой запас, чтобы вне всех зон выбиралась ближайшая.
                w = Mathf.Max(w, 0.0001f / (1f + dist * dist));
                weights[i] = w;
                total += w;
            }
            if (total <= 0f) return;
            for (int i = 0; i < zones.Count && i < weights.Length; i++) weights[i] /= total;
        }

        /// <summary>Находит все объекты «Upper» внутри префаба для систем среза стен/крыш.</summary>
        public List<(Vector3 pos, Renderer[] renderers)> CollectCutawayOccluders()
        {
            var result = new List<(Vector3, Renderer[])>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Upper") continue;
                var renderers = t.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                Vector3 pos = t.parent != null ? t.parent.position : t.position;
                result.Add((pos, renderers));
            }
            return result;
        }
    }
}
