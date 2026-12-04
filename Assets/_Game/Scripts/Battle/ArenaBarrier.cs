using UnityEngine;

namespace DungeonJam
{
    /// <summary>Невидимая стенка по краю арены-диорамы. В редакторе видна как полупрозрачная рамка.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ArenaBarrier : MonoBehaviour
    {
        private void OnDrawGizmos()
        {
            var col = GetComponent<BoxCollider>();
            if (col == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.12f);
            Gizmos.DrawCube(col.center, col.size);
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.5f);
            Gizmos.DrawWireCube(col.center, col.size);
        }
    }
}
