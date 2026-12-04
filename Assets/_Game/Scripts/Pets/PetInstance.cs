using System;
using UnityEngine;

namespace DungeonJam
{
    // Питомец игрока: какой (имя ассета PetDefinition), уровень и опыт. Кривая опыта — как у карты (HeroCard).
    [Serializable]
    public class PetInstance
    {
        [Tooltip("Имя ассета PetDefinition")]
        public string petId;
        public int level = 1;
        public float xp;

        [NonSerialized] private PetDefinition def;

        public PetDefinition Def
        {
            get
            {
                if (def == null && !string.IsNullOrEmpty(petId)) def = GameManager.FindPet(petId);
                return def;
            }
        }

        public string Name => Def != null ? Def.displayName : petId;
        public float XpToNext => 30f + (level - 1) * 25f;
        public float XpNormalized => Mathf.Clamp01(xp / XpToNext);

        public static PetInstance Create(PetDefinition d, int level = 1)
        {
            var p = new PetInstance { petId = d != null ? d.name : "", level = Mathf.Max(1, level) };
            p.def = d;
            return p;
        }

        /// <summary>Начисляет опыт. Возвращает число полученных уровней.</summary>
        public int AddXp(float amount)
        {
            if (amount <= 0f) return 0;
            xp += amount;
            int gained = 0;
            while (xp >= XpToNext)
            {
                xp -= XpToNext;
                level++;
                gained++;
            }
            return gained;
        }

        /// <summary>Опыт, в который превращается дубль питомца (вылупился уже имеющийся).</summary>
        public static float DuplicateXp(PetDefinition d) => d == null ? 0f : d.rarity switch
        {
            Rarity.Legendary => 200f,
            Rarity.Rare or Rarity.Epic => 110f,
            _ => 60f
        };
    }
}
