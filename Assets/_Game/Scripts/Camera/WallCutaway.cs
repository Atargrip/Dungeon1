using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Срез стен: верхняя часть стен и колонн, стоящих между камерой и игроком, становится невидимой
    // (ShadowsOnly — тень остаётся). Генератор регистрирует «Upper»-рендереры после постройки уровня.
    public class WallCutaway : MonoBehaviour
    {
        private class Occluder
        {
            public Vector3 pos;
            public Renderer[] renderers;
            public bool hidden;
        }

        [Tooltip("Насколько далеко перед игроком (к камере) прячутся стены, м")]
        public float depth = 9f;
        [Tooltip("Ширина зоны среза в стороны, м")]
        public float halfWidth = 4.5f;
        public float interval = 0.1f;

        private static WallCutaway instance;
        private readonly List<Occluder> occluders = new List<Occluder>();
        private readonly List<Vector3> focus = new List<Vector3>();
        private float timer;

        public static void Register(Vector3 position, Renderer[] renderers)
        {
            if (renderers == null || renderers.Length == 0) return;
            Ensure().occluders.Add(new Occluder { pos = position, renderers = renderers });
        }

        public static void Clear()
        {
            if (instance != null) instance.occluders.Clear();
        }

        private static WallCutaway Ensure()
        {
            if (instance != null) return instance;
            instance = new GameObject("WallCutaway").AddComponent<WallCutaway>();
            return instance;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = interval;

            focus.Clear();
            var gm = GameManager.Instance;
            if (gm != null)
                foreach (var p in gm.Players)
                    if (p != null) focus.Add(p.transform.position);

            float yaw = IsoCameraRig.Instance != null ? IsoCameraRig.Instance.yaw : 45f;
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            for (int i = occluders.Count - 1; i >= 0; i--)
            {
                var o = occluders[i];
                bool hide = false;
                foreach (var f in focus)
                {
                    Vector3 d = o.pos - f;
                    d.y = 0f;
                    float along = Vector3.Dot(d, fwd); // < 0 — ближе к камере, чем игрок
                    if (along > 0.6f || along < -depth) continue;
                    if (Mathf.Abs(Vector3.Dot(d, right)) > halfWidth + Mathf.Max(0f, -along) * 0.15f) continue;
                    hide = true;
                    break;
                }
                if (hide == o.hidden) continue;
                o.hidden = hide;
                var mode = hide ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                foreach (var r in o.renderers)
                    if (r != null) r.shadowCastingMode = mode;
            }
        }
    }
}
