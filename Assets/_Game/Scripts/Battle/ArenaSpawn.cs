using UnityEngine;

namespace DungeonJam
{
    public enum ArenaSpawnKind { Player, Enemy, Mob }

    /// <summary>Точка появления на арене. Двигайте в Prefab Mode; index — порядок (герой 1, герой 2...).</summary>
    public class ArenaSpawn : MonoBehaviour
    {
        public ArenaSpawnKind kind = ArenaSpawnKind.Player;
        public int index;

        private void OnDrawGizmos()
        {
            Gizmos.color = kind == ArenaSpawnKind.Player ? new Color(0.35f, 0.75f, 1f) : kind == ArenaSpawnKind.Enemy ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.4f, 1f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.5f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 2f);
        }
    }
}
