using UnityEngine;

namespace DungeonJam
{
    // Грани кубика d20 (заполняет сборщик модели): для числа n — нормаль грани и «верх» цифры в локальных координатах.
    // По ним бросок кладёт кубик выпавшим числом вверх, цифрой к камере.
    public class DieFaces : MonoBehaviour
    {
        public Vector3[] normals = new Vector3[0];
        public Vector3[] ups = new Vector3[0];

        /// <summary>Поворот, при котором грань с числом смотрит в faceDir, а цифра стоит ровно относительно upHint.</summary>
        public bool TryGetRotation(int number, Vector3 faceDir, Vector3 upHint, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            int i = number - 1;
            if (i < 0 || i >= normals.Length || i >= ups.Length) return false;
            rotation = Quaternion.LookRotation(faceDir, upHint) * Quaternion.Inverse(Quaternion.LookRotation(normals[i], ups[i]));
            return true;
        }
    }
}
