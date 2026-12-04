using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Арена-диорама, собранная руками (префаб из блоков). Корень префаба: этот компонент + дочерние ArenaSpawn.
    // Всё с дочерним «Upper» (стены пещеры, кроны, зубцы) автоматически срезается камерой.
    // NavMesh печётся при каждом бое — любые правки карты сразу работают.
    public class ArenaLayout : MonoBehaviour
    {
        /// <summary>Слой коллайдеров земли: снаряды и проверки видимости его не замечают (рельеф не «ест» стрелы).</summary>
        public const int GroundLayer = 8;
        public const int GroundMask = 1 << GroundLayer;
        /// <summary>Маска для снарядов и линии видимости: без земли и невидимых стен (Ignore Raycast).</summary>
        public const int CombatMask = ~(GroundMask | (1 << 2));

        [Tooltip("Камера не выводит фокус за эти границы (локально, относительно корня)")]
        public Bounds cameraBounds = new Bounds(new Vector3(20f, 0f, 12f), new Vector3(40f, 10f, 24f));
        [Tooltip("Где бросаются кубики d20 (если пусто — центр границ)")]
        public Transform diceSpot;
        [Tooltip("Герой ниже этой высоты (локально) возвращается на свою точку появления")]
        public float killY = -6f;

        public Vector3 WorldCenter => diceSpot != null ? diceSpot.position : transform.TransformPoint(cameraBounds.center);

        public Bounds WorldCameraBounds
        {
            get
            {
                var b = cameraBounds;
                b.center = transform.TransformPoint(b.center);
                return b;
            }
        }

        public List<Vector3> Spawns(ArenaSpawnKind kind)
        {
            var list = new List<ArenaSpawn>();
            foreach (var s in GetComponentsInChildren<ArenaSpawn>(true)) if (s.kind == kind) list.Add(s);
            list.Sort((a, b) => a.index.CompareTo(b.index));
            var pts = new List<Vector3>();
            foreach (var s in list) pts.Add(s.transform.position);
            return pts;
        }

        /// <summary>Регистрирует все «Upper»-части как срезаемые камерой.</summary>
        public void RegisterOccluders()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Upper") continue;
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) WallCutaway.Register(t.parent != null ? t.parent.position : t.position, rs);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.8f);
            Gizmos.DrawWireCube(transform.TransformPoint(cameraBounds.center), cameraBounds.size);
        }
    }
}
