using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Бросок d20 по-честному: кубик с Rigidbody бросают на доску, он катится и останавливается сам.
    // Результат — грань, которая смотрит вверх. Если кубик застрял на ребре или улетел — берём запасное число
    // и аккуратно кладём кубик им вверх (так бросок никогда не ломает бой).
    public static class DiceRoll
    {
        private const float Timeout = 4.5f;

        /// <param name="force">Кубик катится по-настоящему, но ложится числом fallback (сюжетные броски).</param>
        public static IEnumerator Roll(Vector3 landAt, Vector3 throwDir, int fallback, Color tint, System.Action<int> onSettled, bool force = false)
        {
            var gm = GameManager.Instance;
            var prefab = gm != null && gm.theme != null ? gm.theme.dice : null;
            // Бросок: из-за края поля, с силой к точке приземления и сильным вращением.
            throwDir = CombatUtil.Flat(throwDir).normalized;
            if (throwDir.sqrMagnitude < 0.01f) throwDir = Vector3.forward;
            Vector3 start = landAt - throwDir * 3.5f + Vector3.up * 3.5f;
            var startRot = Random.rotationUniform;
            // Создаём сразу в точке броска: иначе Rigidbody с интерполяцией кадр держит позу (0,0,0) — кубик «телепортируется».
            GameObject die;
            if (prefab != null) die = Object.Instantiate(prefab, start, startRot);
            else
            {
                die = GameObject.CreatePrimitive(PrimitiveType.Cube);
                die.transform.SetPositionAndRotation(start, startRot);
                die.transform.localScale = Vector3.one * 0.9f;
                die.GetComponent<MeshRenderer>().sharedMaterial = VFX.CreateMaterial(tint * 1.5f);
            }
            foreach (var c in die.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var r in die.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            die.name = "D20";

            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(die.transform, false);
            glow.type = LightType.Point;
            glow.color = tint;
            glow.intensity = 2.5f;
            glow.range = 4f;

            // Физика: выпуклый коллайдер по сетке кубика.
            var mf = die.GetComponentInChildren<MeshFilter>();
            var faces = die.GetComponent<DieFaces>();
            Collider col;
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                col = mc;
            }
            else col = die.AddComponent<SphereCollider>();
            col.material = new PhysicsMaterial("Dice") { bounciness = 0.35f, dynamicFriction = 0.45f, staticFriction = 0.6f,
                bounceCombine = PhysicsMaterialCombine.Maximum };
            var rb = die.AddComponent<Rigidbody>();
            rb.mass = 0.3f;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 0.6f;
            rb.maxAngularVelocity = 60f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            die.AddComponent<DiceClack>();

            rb.position = start;
            rb.rotation = startRot;
            rb.linearVelocity = throwDir * Random.Range(4.5f, 6f) + Vector3.down * 1.5f;
            rb.angularVelocity = Random.onUnitSphere * Random.Range(18f, 28f);
            // Бросок: вспышка у руки, свист и светящийся след в полёте.
            PixelFx.Burst(start, tint * 2.5f, 10, 3f, 0.1f, 0.3f);
            AudioManager.PlayAt(SoundId.Dash, start, 0.45f, 1.5f);
            var trail = die.AddComponent<TrailRenderer>();
            trail.time = 0.25f;
            trail.startWidth = 0.35f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.08f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.sharedMaterial = VFX.CreateMaterial(tint * 2.2f);

            // Ждём, пока кубик успокоится.
            float t = 0f, still = 0f;
            bool lost = false;
            while (t < Timeout)
            {
                t += Time.deltaTime;
                if (die.transform.position.y < landAt.y - 4f) { lost = true; break; }
                bool calm = rb.linearVelocity.sqrMagnitude < 0.004f && rb.angularVelocity.sqrMagnitude < 0.01f;
                still = calm ? still + Time.deltaTime : 0f;
                if (still > 0.3f) break;
                yield return null;
            }

            int result = fallback;
            bool honest = false;
            if (!force && !lost && faces != null && t < Timeout)
            {
                int top = TopFace(die.transform, faces, out float dot);
                // Кубик лёг гранью (а не завис на ребре стены) — число честное.
                if (top > 0 && dot > 0.9f) { result = top; honest = true; }
            }
            rb.isKinematic = true;
            col.enabled = false;

            if (!honest)
            {
                // Запасной вариант: кладём кубик запасным числом вверх у точки приземления.
                Vector3 pos = lost ? landAt + Vector3.up * 0.5f : die.transform.position;
                Quaternion settle = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                var cam = Camera.main;
                if (faces != null)
                    faces.TryGetRotation(result, Vector3.up, cam != null ? CombatUtil.Flat(cam.transform.up).normalized : Vector3.forward, out settle);
                Vector3 p0 = die.transform.position;
                Quaternion r0 = die.transform.rotation;
                float s = 0f;
                while (s < 1f)
                {
                    s += Time.unscaledDeltaTime / 0.25f;
                    die.transform.SetPositionAndRotation(Vector3.Lerp(p0, pos, s), Quaternion.Slerp(r0, settle, s));
                    yield return null;
                }
            }

            Vector3 at = die.transform.position;
            Color numColor = result == 20 ? new Color(1f, 0.85f, 0.2f) : result == 1 ? new Color(1f, 0.3f, 0.25f) : Color.white;
            var label = WorldText.Create(null, at + Vector3.up * 1.3f, result.ToString(), numColor, 2.2f);
            label.gameObject.AddComponent<PunchScale>().Init(result >= 15 || result == 1 ? 2.2f : 1.6f, 0.45f);
            if (trail != null) trail.emitting = false;
            VFX.Ring(at, 2f, tint * 3f, 0.5f);
            TierFx(result, at);
            if (result == 20) yield return Critical(die, glow, at);
            else if (result == 1) yield return Fumble(die, glow, at);
            AudioManager.PlayAt(result >= 15 ? SoundId.LevelUp : result <= 5 ? SoundId.PlayerDown : SoundId.UiConfirm, at, 0.8f);
            onSettled?.Invoke(result);

            yield return new WaitForSecondsRealtime(2.2f);
            float f = 0f;
            Vector3 baseScale = die.transform.localScale;
            while (f < 1f)
            {
                f += Time.unscaledDeltaTime / 0.3f;
                die.transform.localScale = baseScale * (1f - f);
                yield return null;
            }
            if (trail != null && trail.sharedMaterial != null) Object.Destroy(trail.sharedMaterial);
            Object.Destroy(die);
            if (label != null) Object.Destroy(label.gameObject);
        }

        /// <summary>Эффект по силе броска: 2–9 — серый дымок, 10–14 — голубое кольцо, 15–19 — золотые искры, 20 — лучи.</summary>
        private static void TierFx(int r, Vector3 at)
        {
            if (r == 1) { PixelFx.Chunks(at + Vector3.up * 0.3f, new[] { new Color(0.35f, 0.33f, 0.34f), new Color(0.6f, 0.2f, 0.18f) }, 14, 3f, 0.1f, 0.2f); return; }
            if (r <= 9)
            {
                PixelFx.Smoke(at + Vector3.up * 0.2f, 6, 0.22f, new Color(0.5f, 0.5f, 0.52f), 0.3f);
                return;
            }
            if (r <= 14)
            {
                var blue = new Color(0.6f, 1.6f, 3f);
                PixelFx.RingBurst(at, 0.9f, blue, 18, 1.5f, 2.5f, 0.1f);
                return;
            }
            var gold = new Color(3f, 2.3f, 0.5f);
            PixelFx.Burst(at + Vector3.up * 0.4f, gold, r == 20 ? 40 : 22, r == 20 ? 7f : 5f, 0.12f, 1.3f);
            PixelFx.Rise(at, gold, r == 20 ? 30 : 14, 1.2f, 2.5f, 0.08f);
            PixelFx.Flash(at + Vector3.up, new Color(1f, 0.8f, 0.3f), r == 20 ? 10f : 5f, 6f, 0.3f);
            if (r == 20)
            {
                // Лучи славы: 8 светящихся лучей веером вверх и конфетти.
                for (int i = 0; i < 8; i++)
                {
                    var d = Quaternion.Euler(0f, i * 45f, 0f) * new Vector3(0f, 1.6f, 0.9f);
                    VFX.Beam(at + Vector3.up * 0.3f, at + Vector3.up * 0.3f + d * 3f, new Color(4f, 3.2f, 1f), 0.9f);
                }
                PixelFx.Confetti(at + Vector3.up * 0.3f, 60, 7f);
            }
        }

        /// <summary>Номер грани, смотрящей вверх, и насколько ровно (косинус угла с вертикалью).</summary>
        public static int TopFace(Transform die, DieFaces faces, out float dot)
        {
            int best = 0;
            dot = -2f;
            for (int i = 0; i < faces.normals.Length; i++)
            {
                float d = Vector3.Dot(die.TransformDirection(faces.normals[i]).normalized, Vector3.up);
                if (d > dot) { dot = d; best = i + 1; }
            }
            return best;
        }

        // 20: золотая вспышка, фонтан искр, кольца.
        private static IEnumerator Critical(GameObject die, Light glow, Vector3 at)
        {
            var gold = new Color(1f, 0.8f, 0.25f);
            glow.color = gold;
            VFX.Burst(at + Vector3.up * 0.5f, 0.3f, 3f, new Color(4f, 3f, 0.6f), 0.5f);
            VFX.Ring(at, 3.5f, new Color(4f, 3f, 0.5f), 0.7f);
            Juice.Shake(0.3f, 0.25f);
            AudioManager.PlayAt(SoundId.Coin, at, 0.9f, 1.2f);
            float t = 0f;
            float next = 0f;
            while (t < 1.2f)
            {
                t += Time.unscaledDeltaTime;
                glow.intensity = 2.5f + Mathf.Max(0f, 14f * (1f - t / 0.5f));
                glow.range = 4f + 4f * Mathf.Max(0f, 1f - t);
                if (t >= next)
                {
                    next = t + 0.12f;
                    Juice.Sparks(at + Vector3.up * 0.4f, new Color(3f, 2.3f, 0.5f), 14, 7f);
                }
                yield return null;
            }
            VFX.Ring(at, 2.5f, new Color(3f, 2.4f, 0.5f), 0.5f);
        }

        // 1: кубик трескается, глохнет свет, валит тёмный дым и красные искры.
        private static IEnumerator Fumble(GameObject die, Light glow, Vector3 at)
        {
            Juice.Shake(0.2f, 0.2f);
            AudioManager.PlayAt(SoundId.Hit, at, 0.9f, 0.6f);
            // Трещина: ломаная из тонких тёмных брусков поверх кубика.
            var crackMat = VFX.CreateMaterial(new Color(0.02f, 0.01f, 0.01f));
            Vector3 p = at + Vector3.up * 0.42f;
            Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            p -= dir * 0.3f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = Quaternion.Euler(0f, (i % 2 == 0 ? 35f : -35f) + Random.Range(-10f, 10f), 0f) * dir;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(seg.GetComponent<Collider>());
                seg.GetComponent<MeshRenderer>().sharedMaterial = crackMat;
                seg.transform.position = p + d * 0.09f;
                seg.transform.rotation = Quaternion.LookRotation(d);
                seg.transform.localScale = new Vector3(0.035f, 0.05f, 0.2f);
                seg.transform.SetParent(die.transform, true);
                p += d * 0.18f;
            }
            Smoke(at + Vector3.up * 0.3f);
            Juice.Sparks(at + Vector3.up * 0.4f, new Color(2.5f, 0.2f, 0.1f), 18, 4f);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime;
                glow.color = Color.Lerp(glow.color, new Color(0.8f, 0.1f, 0.05f), t);
                glow.intensity = Mathf.Lerp(2.5f, 0.6f, t) * (Random.value > 0.2f ? 1f : 0.3f);
                yield return null;
            }
        }

        private static void Smoke(Vector3 pos)
        {
            var go = new GameObject("VFX_DiceSmoke");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startColor = new Color(0.08f, 0.06f, 0.07f, 0.75f);
            main.gravityModifier = -0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission;
            em.rateOverTime = 30f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.3f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.8f));
            var colOver = ps.colorOverLifetime;
            colOver.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colOver.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mist = ArenaWeather.Active != null ? ArenaWeather.Active.mist : null;
            if (mist != null) r.sharedMaterial = mist;
            else r.sharedMaterial = VFX.CreateMaterial(new Color(0.1f, 0.08f, 0.08f));
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }
    }

    // «Прыжок» числа: появляется крупным и пружинит к обычному размеру.
    public class PunchScale : MonoBehaviour
    {
        private Vector3 baseScale;
        private float from, duration, t;

        public void Init(float startMul, float d)
        {
            baseScale = transform.localScale;
            from = startMul;
            duration = d;
            transform.localScale = baseScale * from;
        }

        private void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / duration);
            // Пружина: перелёт ниже 1 и возврат.
            float k = 1f + (from - 1f) * Mathf.Exp(-6f * t) * Mathf.Cos(t * 14f);
            transform.localScale = baseScale * k;
        }
    }

    // Стук кубика о доску: громкость по силе удара, не чаще раза в 0.06 с.
    public class DiceClack : MonoBehaviour
    {
        private float last;

        private void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude;
            if (v < 0.6f || Time.time - last < 0.06f) return;
            last = Time.time;
            AudioManager.PlayAt(SoundId.DiceHit, transform.position, Mathf.Clamp01(v / 6f), Random.Range(0.9f, 1.15f));
            if (v > 2.5f) Juice.Sparks(c.GetContact(0).point, new Color(1.5f, 1.4f, 1.2f), 3, 2f);
        }
    }
}
