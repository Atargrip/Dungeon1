using UnityEngine;

namespace DungeonJam
{
    public enum DamageElement { Physical, Fire, Lightning }

    // Описание одного удара: кто, сколько, крит ли. isProc = вторичный урон (поджог, молния, шипы) —
    // он не запускает эффекты «при попадании» повторно.
    public struct DamageInfo
    {
        public float amount;
        public bool isCrit;
        public bool isProc;
        public GameObject source;
        public PlayerStats attacker;
        public DamageElement element;
        /// <summary>Промах (неудачный бросок кубика стороны): урона нет, всплывает «ПРОМАХ».</summary>
        public bool isMiss;

        public static DamageInfo Simple(float amount, GameObject source) =>
            new DamageInfo { amount = amount, source = source };
    }
}
