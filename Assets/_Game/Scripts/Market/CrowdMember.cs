using UnityEngine;

namespace DungeonJam
{
    // Житель в толпе у аукциона: переминается, поворачивается к сцене, подпрыгивает, когда делает ставку или радуется.
    public class CrowdMember : MonoBehaviour
    {
        public Transform model;
        public Transform lookAt;
        private float phase, hop, hopHeight;
        private Vector3 modelRest;

        public static CrowdMember Spawn(GameObject prefab, Transform anchor, Transform lookAt, Transform parent)
        {
            var go = new GameObject("Crowd_" + (prefab != null ? prefab.name : "Villager"));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            var c = go.AddComponent<CrowdMember>();
            c.lookAt = lookAt;
            if (prefab != null)
            {
                c.model = Instantiate(prefab, go.transform, false).transform;
                foreach (var col in c.model.GetComponentsInChildren<Collider>()) Destroy(col);
                c.modelRest = c.model.localPosition;
            }
            c.phase = Random.value * 10f;
            return c;
        }

        /// <summary>Подпрыгнуть (ставка, восторг).</summary>
        public void Hop(float height = 0.35f)
        {
            hop = 1f;
            hopHeight = height;
        }

        public void Say(string text, Color color) =>
            DamageNumbers.Spawn(transform.position + Vector3.up * 2.6f, text, color, 0.85f);

        private void Update()
        {
            phase += Time.unscaledDeltaTime;
            if (lookAt != null)
            {
                Vector3 to = CombatUtil.Flat(lookAt.position - transform.position);
                if (to.sqrMagnitude > 0.01f)
                {
                    var want = Quaternion.LookRotation(to) * Quaternion.Euler(0f, Mathf.Sin(phase * 0.37f) * 14f, 0f);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 90f * Time.unscaledDeltaTime);
                }
            }
            if (model == null) return;
            hop = Mathf.MoveTowards(hop, 0f, Time.unscaledDeltaTime * 2.6f);
            float jump = Mathf.Sin(hop * Mathf.PI) * hopHeight;
            float sway = Mathf.Sin(phase * 1.7f) * 0.02f;
            model.localPosition = modelRest + new Vector3(0f, jump + Mathf.Abs(sway), 0f);
            model.localRotation = Quaternion.Euler(0f, 0f, sway * 120f);
        }
    }
}
