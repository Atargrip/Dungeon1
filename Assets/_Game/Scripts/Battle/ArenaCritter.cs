using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Мелкая живность арены: бабочки над лугом, летучие мыши под сводом пещеры.
    // Тело — тонкий брусок, крылья — два квада, машущих вокруг оси тела. Летает по плавной кривой вокруг «дома».
    public class ArenaCritter : MonoBehaviour
    {
        public enum Mode { Butterfly, Bat }

        private Mode mode;
        private Transform wingL, wingR;
        private Vector3 home;
        private float radius, phase, speed, flapRate, scare;
        private Vector3 velocity;

        public static ArenaCritter Create(Transform parent, Mode mode, Material mat, Color color, Vector3 home, float radius, float size)
        {
            var go = new GameObject(mode == Mode.Bat ? "Critter_Bat" : "Critter_Butterfly");
            go.transform.SetParent(parent, false);
            go.transform.position = home;
            var c = go.AddComponent<ArenaCritter>();
            c.mode = mode;
            c.home = home;
            c.radius = radius;
            c.phase = Random.value * 100f;
            c.speed = mode == Mode.Bat ? Random.Range(0.35f, 0.5f) : Random.Range(0.18f, 0.3f);
            c.flapRate = mode == Mode.Bat ? Random.Range(9f, 12f) : Random.Range(11f, 15f);

            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            var bodyColor = mode == Mode.Bat ? color : new Color(0.15f, 0.12f, 0.1f);
            Part(go.transform, "Body", mat, bodyColor, Vector3.zero, new Vector3(size * 0.15f, size * 0.15f, size * 0.7f), Quaternion.identity);
            c.wingL = Wing(go.transform, "WingL", mat, block, size, -1f, mode);
            c.wingR = Wing(go.transform, "WingR", mat, block, size, 1f, mode);
            return c;
        }

        private static Transform Part(Transform parent, string name, Material mat, Color color, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Cube);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = rot;
            q.transform.localScale = scale;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var b = new MaterialPropertyBlock();
            b.SetColor("_BaseColor", color);
            r.SetPropertyBlock(b);
            return q.transform;
        }

        private static Transform Wing(Transform parent, string name, Material mat, MaterialPropertyBlock block, float size, float side, Mode mode)
        {
            // Шарнир на оси тела; сам квад смещён наружу, чтобы махать от плеча.
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(pivot, false);
            float w = mode == Mode.Bat ? size * 1.1f : size * 0.8f;
            float h = mode == Mode.Bat ? size * 0.45f : size * 0.9f;
            q.transform.localPosition = new Vector3(side * w * 0.5f, 0f, 0f);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(w, h, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.SetPropertyBlock(block);
            return pivot;
        }

        private void Update()
        {
            float t = Time.time * speed + phase;
            // Плавная «восьмёрка» из двух синусов с разными частотами + вертикальная волна.
            Vector3 target = home + new Vector3(Mathf.Sin(t) * radius, 0f, Mathf.Sin(t * 1.7f + 1.3f) * radius * 0.6f);
            target.y += mode == Mode.Bat ? Mathf.Sin(t * 2.3f) * 1.2f : Mathf.Abs(Mathf.Sin(t * 3.1f)) * 0.8f;

            // Бабочки разлетаются от героев.
            if (mode == Mode.Butterfly)
            {
                var gm = GameManager.Instance;
                scare = Mathf.MoveTowards(scare, 0f, Time.deltaTime * 0.5f);
                if (gm != null)
                    foreach (var p in gm.Players)
                    {
                        if (p == null) continue;
                        Vector3 d = transform.position - p.transform.position;
                        d.y = 0f;
                        if (d.sqrMagnitude < 4f) { scare = 1f; home += d.normalized * Time.deltaTime * 3f; }
                    }
                target.y += scare * 1.5f;
            }

            Vector3 to = target - transform.position;
            float maxSpeed = mode == Mode.Bat ? 7f : 2.5f + scare * 3f;
            velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(to * 2f, maxSpeed), Time.deltaTime * (mode == Mode.Bat ? 3f : 2f));
            // Бабочки порхают рывками.
            if (mode == Mode.Butterfly) velocity.y += Mathf.Sin(Time.time * 9f + phase) * 0.06f;
            transform.position += velocity * Time.deltaTime;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), Time.deltaTime * 6f);

            float flap = Mathf.Sin(Time.time * flapRate * Mathf.PI * 2f * (mode == Mode.Butterfly ? 0.35f : 0.5f) + phase);
            float angle = mode == Mode.Bat ? flap * 50f : (flap * 0.5f + 0.5f) * 75f;
            wingL.localRotation = Quaternion.Euler(0f, 0f, angle);
            wingR.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }
}
