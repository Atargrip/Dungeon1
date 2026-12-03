using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Призыв на доску: светящаяся карта цвета класса падает сверху, кружась, на место героя.
    // Пока карта летит, герой невидим и не действует; при ударе о доску — вспышка, искры, герой появляется.
    public static class CardSummon
    {
        public static bool Running { get; private set; }

        public const float Height = 12f;
        public const float FallTime = 0.8f;
        public const float Stagger = 0.18f;

        private class Card
        {
            public PlayerController hero;
            public Transform tr;
            public Vector3 target;
            public float start;
            public bool landed;
            public float spin;
        }

        public static IEnumerator Routine(List<PlayerController> heroes, System.Action onDone = null)
        {
            Running = true;
            var cards = new List<Card>();
            for (int i = 0; i < heroes.Count; i++)
            {
                var p = heroes[i];
                if (p == null) continue;
                SetVisible(p, false);
                p.InputLocked = true;
                Color c = p.ClassDef != null ? p.ClassDef.color : Color.white;
                cards.Add(new Card
                {
                    hero = p, tr = CreateCard(c), target = p.transform.position, start = 0.15f + i * Stagger,
                    spin = (i % 2 == 0 ? 1f : -1f) * Random.Range(540f, 900f)
                });
            }
            AudioManager.Play(SoundId.Fall, 0.6f);

            float t = 0f;
            while (true)
            {
                t += Time.unscaledDeltaTime;
                bool all = true;
                foreach (var s in cards)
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
                    // Падает с ускорением, вращается и «ложится» плашмя к концу.
                    float h = Height * (1f - k * k) + 0.15f;
                    float a = k * Mathf.PI * 2f + s.start * 5f;
                    Vector3 swirl = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.2f * (1f - k);
                    s.tr.position = s.target + swirl + Vector3.up * h;
                    s.tr.rotation = Quaternion.Euler(Mathf.Lerp(0f, 90f, k * k), s.spin * (1f - k), 0f);
                }
                if (all) break;
                yield return null;
            }

            onDone?.Invoke();
            yield return new WaitForSecondsRealtime(0.25f);
            Running = false;
        }

        private static void Land(Card s)
        {
            s.landed = true;
            Vector3 pos = s.target;
            Color c = s.hero != null && s.hero.ClassDef != null ? s.hero.ClassDef.color : Color.white;
            if (s.tr != null) Object.Destroy(s.tr.gameObject, 0.05f);
            if (s.hero == null) return;
            pos = s.hero.transform.position;
            SetVisible(s.hero, true);
            s.hero.InputLocked = false;
            VFX.Ring(pos + Vector3.up * 0.05f, 2.8f, c * 3.5f, 0.45f);
            VFX.Burst(pos + Vector3.up * 1f, 0.2f, 1.4f, c * 4f, 0.25f);
            Juice.Sparks(pos + Vector3.up * 0.6f, c, 18, 7f);
            Juice.Shake(0.15f, 0.15f);
            AudioManager.PlayAt(SoundId.Revive, pos, 0.7f);
        }

        public static void SetVisible(PlayerController p, bool visible)
        {
            if (p.visual != null) p.visual.gameObject.SetActive(visible);
            if (p.ringRenderer != null) p.ringRenderer.enabled = visible;
        }

        private static Transform CreateCard(Color c)
        {
            var gm = GameManager.Instance;
            var prefab = gm != null && gm.theme != null ? gm.theme.cardModel : null;
            GameObject go;
            if (prefab != null)
            {
                go = Object.Instantiate(prefab);
                var face = go.transform.Find("Face");
                if (face != null)
                    foreach (var r in face.GetComponentsInChildren<Renderer>()) r.material = VFX.CreateMaterial(c * 2.5f);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(1.1f, 1.6f, 0.06f);
                go.GetComponent<MeshRenderer>().sharedMaterial = VFX.CreateMaterial(c * 2.5f);
            }
            go.name = "SummonCard";
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var col in go.GetComponentsInChildren<Collider>()) Object.Destroy(col);

            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = c;
            light.intensity = 5f;
            light.range = 5f;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.3f;
            trail.startWidth = 0.6f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.1f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.sharedMaterial = VFX.CreateMaterial(c * 2f);
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = grad;
            return go.transform;
        }
    }
}
