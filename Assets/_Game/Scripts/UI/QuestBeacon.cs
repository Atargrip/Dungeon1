using UnityEngine;

namespace DungeonJam
{
    // Маяк задания в мире: над целью парит светящийся ромб со столбом света, у ног героя — стрелка к цели.
    // Цель берётся из мини-карты (WorldMapUI.QuestTarget): шаг задания или ближайший, кто даёт новое.
    public class QuestBeacon : MonoBehaviour
    {
        private static readonly Color QuestColor = new Color(0.45f, 0.85f, 1f);
        private static readonly Color OfferColor = new Color(1f, 0.82f, 0.25f);
        private const float HideNear = 5f;

        private Transform beacon, gem, arrow;
        private Material beamMat, gemMat, arrowMat;

        private void Start()
        {
            var sprite = Shader.Find("Sprites/Default");
            beacon = new GameObject("QuestBeacon").transform;
            var beam = Part(PrimitiveType.Cylinder, beacon, beamMat = new Material(sprite) { renderQueue = 3100 });
            beam.localScale = new Vector3(0.35f, 7f, 0.35f);
            beam.localPosition = Vector3.up * 7f;
            gem = Part(PrimitiveType.Cube, beacon, gemMat = VFX.CreateMaterial(Color.white));
            gem.localScale = new Vector3(0.55f, 0.9f, 0.55f);

            arrow = new GameObject("QuestArrow").transform;
            arrow.localScale = Vector3.one * 1.8f;
            var tip = Part(PrimitiveType.Cube, arrow, arrowMat = VFX.CreateMaterial(Color.white));
            tip.localScale = new Vector3(0.35f, 0.08f, 0.35f);
            tip.localRotation = Quaternion.Euler(0f, 45f, 0f);
            var tail = Part(PrimitiveType.Cube, arrow, arrowMat);
            tail.localScale = new Vector3(0.14f, 0.06f, 0.45f);
            tail.localPosition = new Vector3(0f, 0f, -0.3f);
            beacon.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
        }

        private static Transform Part(PrimitiveType type, Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private void LateUpdate()
        {
            if (beacon == null) return;
            var gm = GameManager.Instance;
            var map = WorldMapUI.Instance;
            var hero = gm != null ? gm.Hero : null;
            Vector3? target = map != null && map.MiniVisible && gm.State == GameState.Overworld ? map.QuestTarget : null;
            Vector3 to = target.HasValue && hero != null ? target.Value - hero.transform.position : Vector3.zero;
            to.y = 0f;
            bool far = target.HasValue && hero != null && to.magnitude > HideNear;

            beacon.gameObject.SetActive(target.HasValue);
            arrow.gameObject.SetActive(far);
            if (!target.HasValue) return;

            Color c = map.TargetIsOffer ? OfferColor : QuestColor;
            float t = Time.time;
            beacon.position = target.Value;
            gem.localPosition = Vector3.up * (3.6f + Mathf.Sin(t * 2.5f) * 0.25f);
            gem.localRotation = Quaternion.Euler(0f, t * 90f, 45f);
            gemMat.SetColor("_BaseColor", c * (2f + Mathf.Sin(t * 5f) * 0.5f));
            beamMat.color = new Color(c.r, c.g, c.b, 0.18f + Mathf.Sin(t * 3f) * 0.05f);

            if (far)
            {
                Vector3 dir = to.normalized;
                arrow.position = hero.transform.position + dir * (1.4f + Mathf.Sin(t * 4f) * 0.12f) + Vector3.up * 0.25f;
                arrow.rotation = Quaternion.LookRotation(dir, Vector3.up);
                arrowMat.SetColor("_BaseColor", c * 1.8f);
            }
        }

        private void OnDestroy()
        {
            if (beacon != null) Destroy(beacon.gameObject);
            if (arrow != null) Destroy(arrow.gameObject);
        }
    }
}
