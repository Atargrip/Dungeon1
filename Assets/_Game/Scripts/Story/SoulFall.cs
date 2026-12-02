using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Начало забега: души выбранных осколков (цвет класса) падают сверху на места игроков.
    // Пока душа летит, игрок невидим и не управляется; при ударе о пол — вспышка, искры, игрок появляется.
    public static class SoulFall
    {
        public static bool Running { get; private set; }

        public const float Height = 14f;
        public const float FallTime = 0.85f;
        public const float Stagger = 0.2f;

        private class Soul
        {
            public PlayerController player;
            public Transform tr;
            public Vector3 target;
            public float start;
            public bool landed;
        }

        public static IEnumerator Routine(List<PlayerController> players, System.Action onDone)
        {
            Running = true;
            var souls = new List<Soul>();
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null) continue;
                SetVisible(p, false);
                p.InputLocked = true;
                Color c = p.ClassDef != null ? p.ClassDef.color : Color.white;
                souls.Add(new Soul { player = p, tr = CreateSoul(c), target = p.transform.position, start = 0.25f + i * Stagger });
            }
            AudioManager.Play(SoundId.Fall, 0.7f);

            float t = 0f;
            while (true)
            {
                t += Time.unscaledDeltaTime;
                bool all = true;
                foreach (var s in souls)
                {
                    if (s.landed) continue;
                    all = false;
                    float k = (t - s.start) / FallTime;
                    if (k < 0f)
                    {
                        s.tr.position = s.target + Vector3.up * (Height + 2f);
                        continue;
                    }
                    if (k >= 1f)
                    {
                        Land(s);
                        continue;
                    }
                    // Ускорение к полу + сужающаяся спираль.
                    float h = Height * (1f - k * k) + 0.6f;
                    float a = k * Mathf.PI * 3f + s.start * 7f;
                    Vector3 spiral = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.4f * (1f - k);
                    s.tr.position = s.target + spiral + Vector3.up * h;
                    s.tr.localScale = Vector3.one * Mathf.Lerp(0.4f, 0.65f, k);
                }
                if (all) break;
                yield return null;
            }

            onDone?.Invoke();
            yield return new WaitForSecondsRealtime(0.3f);
            Running = false;
        }

        private static void Land(Soul s)
        {
            s.landed = true;
            Vector3 pos = s.target;
            Color c = s.player != null && s.player.ClassDef != null ? s.player.ClassDef.color : Color.white;
            if (s.tr != null) Object.Destroy(s.tr.gameObject, 0.05f);
            if (s.player == null) return;
            if (s.player.ringRenderer != null) pos = s.player.transform.position;
            SetVisible(s.player, true);
            s.player.InputLocked = false;
            VFX.Ring(pos + Vector3.up * 0.05f, 3.2f, c * 3.5f, 0.45f);
            VFX.Burst(pos + Vector3.up * 1f, 0.2f, 1.6f, c * 4f, 0.25f);
            Juice.Sparks(pos + Vector3.up * 0.6f, c, 22, 8f);
            Juice.Shake(0.25f, 0.2f);
            AudioManager.PlayAt(SoundId.Revive, pos);
        }

        private static void SetVisible(PlayerController p, bool visible)
        {
            if (p.visual != null) p.visual.gameObject.SetActive(visible);
            if (p.ringRenderer != null) p.ringRenderer.enabled = visible;
        }

        private static Transform CreateSoul(Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "FallingSoul";
            go.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
            go.transform.localScale = Vector3.one * 0.4f;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = VFX.CreateMaterial(c * 4f);
            r.shadowCastingMode = ShadowCastingMode.Off;

            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = c;
            light.intensity = 6f;
            light.range = 6f;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            trail.startWidth = 0.5f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.1f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.sharedMaterial = VFX.CreateMaterial(c * 2.5f);
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = grad;
            return go.transform;
        }
    }
}
