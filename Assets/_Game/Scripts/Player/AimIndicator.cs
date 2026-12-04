using UnityEngine;

namespace DungeonJam
{
    // Прицел героя-стрелка (люди, дальняя атака): бегущий пунктир по земле до стены или цели,
    // кольцо на враге, в которого полетит выстрел, у Мага — круг взрыва в точке попадания.
    // Направление — то же, что у выстрела (PlayerCombat.AimDirection, с доводом на геймпаде).
    // Без ввода прицела (стик / мышь) рисуется бледнее. Один меш, обновляется каждый кадр.
    [RequireComponent(typeof(PlayerCombat))]
    public class AimIndicator : MonoBehaviour
    {
        private const float MaxLine = 15f;
        private const float MaxReach = 30f;
        private const float Dash = 0.42f, Gap = 0.34f, Width = 0.12f;

        private PlayerController pc;
        private PlayerCombat combat;
        private PlayerStats stats;
        private Mesh mesh;
        private MeshRenderer mr;
        private Transform meshTf;
        private readonly System.Collections.Generic.List<Vector3> verts = new System.Collections.Generic.List<Vector3>();
        private readonly System.Collections.Generic.List<Color> cols = new System.Collections.Generic.List<Color>();
        private readonly System.Collections.Generic.List<int> tris = new System.Collections.Generic.List<int>();
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static Material mat;
        private float alpha;

        private void Start()
        {
            pc = GetComponent<PlayerController>();
            combat = GetComponent<PlayerCombat>();
            stats = GetComponent<PlayerStats>();
            var go = new GameObject("Aim Indicator");
            meshTf = go.transform; // в мировых координатах, не крутится вместе с героем
            mesh = new Mesh { name = "Aim" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            if (mat == null) mat = new Material(Shader.Find("Sprites/Default")) { renderQueue = 3100 };
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (meshTf != null) Destroy(meshTf.gameObject);
        }

        private void OnDisable()
        {
            if (mr != null) mr.enabled = false;
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            bool show = pc != null && stats != null && pc.Input != null && pc.Input.IsHuman && !pc.IsDowned
                        && stats.AttackStyle != AttackStyle.MeleeArc && gm != null
                        && (gm.State == GameState.Playing || gm.State == GameState.BattleIntro);
            mr.enabled = show;
            if (!show) return;

            bool aiming = pc.Input.TryGetAim(transform.position, out _);
            alpha = Mathf.MoveTowards(alpha, aiming || pc.Input.AttackHeld ? 0.9f : 0.38f, Time.deltaTime * 3f);

            Vector3 dir = combat.AimDirection(out _);
            Vector3 origin = transform.position + Vector3.up;
            float ground = transform.position.y + 0.07f;

            // Куда долетит: первая стена или враг (как у снаряда: сфера по CombatMask).
            float reach = MaxReach;
            Health target = null;
            int n = Physics.SphereCastNonAlloc(origin, 0.3f, dir, Hits, MaxReach, ArenaLayout.CombatMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = Hits[i].collider;
                if (col.transform.IsChildOf(transform)) continue;
                var h = col.GetComponentInParent<Health>();
                if (h != null && (h.team == pc.Team || h.IsDead || !h.Targetable)) continue;
                if (Hits[i].distance >= reach) continue;
                reach = Mathf.Max(0.5f, Hits[i].distance);
                target = h;
            }

            Color baseCol = stats.AttackStyle == AttackStyle.ExplosiveProjectile ? new Color(1f, 0.55f, 0.2f) : new Color(1f, 0.93f, 0.65f);
            verts.Clear();
            cols.Clear();
            tris.Clear();

            // Пунктир: черточки бегут от героя к цели, к концу бледнеют.
            float len = Mathf.Min(reach, MaxLine);
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized * (Width * 0.5f);
            float period = Dash + Gap;
            float offset = (Time.time * 3.5f) % period;
            for (float s = 0.7f + offset - period; s < len; s += period)
            {
                float a = Mathf.Max(0.7f, s), b = Mathf.Min(len, s + Dash);
                if (b <= a) continue;
                float fade = 1f - Mathf.Clamp01((a - len * 0.6f) / (len * 0.5f + 0.01f)) * 0.7f;
                Quad(P(dir, a, ground) - side, P(dir, a, ground) + side, P(dir, b, ground) + side, P(dir, b, ground) - side,
                     new Color(baseCol.r, baseCol.g, baseCol.b, alpha * fade));
            }

            Vector3 end = transform.position + dir * reach;
            if (target != null)
            {
                Vector3 tp = target.transform.position;
                float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.08f;
                Ring(new Vector3(tp.x, ground, tp.z), 0.85f * pulse, 0.11f, new Color(1f, 0.32f, 0.22f, Mathf.Max(alpha, 0.6f)), 28, 0f);
                end = tp;
            }
            if (stats.AttackStyle == AttackStyle.ExplosiveProjectile && stats.ExplosionRadius > 0f && (target != null || reach < MaxReach))
            {
                // Круг взрыва — пунктирный, медленно вращается.
                Ring(new Vector3(end.x, ground + 0.01f, end.z), stats.ExplosionRadius, 0.08f,
                     new Color(1f, 0.5f, 0.15f, alpha * 0.85f), 36, Time.time * 20f, true);
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        private Vector3 P(Vector3 dir, float d, float y)
        {
            var p = transform.position + dir * d;
            p.y = y;
            return p;
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            cols.Add(col); cols.Add(col); cols.Add(col); cols.Add(col);
            // Обе стороны — порядок вершин зависит от направления.
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
        }

        private void Ring(Vector3 c, float r, float w, Color col, int segs, float rotDeg, bool dashed = false)
        {
            for (int k = 0; k < segs; k++)
            {
                if (dashed && (k & 1) == 1) continue;
                float a0 = (rotDeg + k * 360f / segs) * Mathf.Deg2Rad, a1 = (rotDeg + (k + 1) * 360f / segs) * Mathf.Deg2Rad;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Quad(c + d0 * (r - w), c + d0 * (r + w), c + d1 * (r + w), c + d1 * (r - w), col);
            }
        }
    }
}
