using System;
using UnityEngine;

namespace DungeonJam
{
    // Таблица выпадения предметов с весами.
    [CreateAssetMenu(menuName = "Dungeon/Loot Table", fileName = "LootTable")]
    public class LootTable : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public ItemDefinition item;
            [Min(0f)] public float weight;
        }

        [Range(0f, 1f)] public float dropChance = 0.2f;
        public Entry[] entries = Array.Empty<Entry>();

        public ItemDefinition Roll()
        {
            if (entries == null || entries.Length == 0 || UnityEngine.Random.value > dropChance) return null;
            float total = 0f;
            foreach (var e in entries) if (e.item != null) total += e.weight;
            if (total <= 0f) return null;
            float r = UnityEngine.Random.value * total;
            foreach (var e in entries)
            {
                if (e.item == null) continue;
                r -= e.weight;
                if (r <= 0f) return e.item;
            }
            return entries[entries.Length - 1].item;
        }
    }
}
