using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Торговец: выставляет товары на постаменты. С шансом один из постаментов — снаряжение.
    public class ShopKeeper : MonoBehaviour
    {
        public int itemsForSale = 3;
        public float spacing = 2.4f;
        public float pedestalDistance = 3f;

        public void Setup(DungeonTheme theme, System.Random rng)
        {
            WorldText.Create(transform, new Vector3(0f, 3f, 0f), "ТОРГОВЕЦ", new Color(1f, 0.85f, 0.35f), 1.2f);
            if (theme == null || theme.shopPedestal == null) return;

            var pool = new List<ItemDefinition>();
            if (theme.shopPool != null) foreach (var i in theme.shopPool) if (i != null) pool.Add(i);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            // Снаряжение в магазине: с шансом, редкий или лучше.
            EquipmentInstance gear = null;
            float gearChance = theme.lootSettings != null ? theme.lootSettings.shopEquipmentChance : 0.5f;
            if (rng.NextDouble() < gearChance)
            {
                int floor = GameManager.Instance != null ? GameManager.Instance.LevelIndex : 0;
                gear = Loot.RollEquipment(floor, Rarity.Rare);
            }

            int n = Mathf.Min(itemsForSale, pool.Count + (gear != null ? 1 : 0));
            int itemIndex = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 pos = transform.position + transform.forward * pedestalDistance
                              + transform.right * ((i - (n - 1) * 0.5f) * spacing);
                var go = Instantiate(theme.shopPedestal, pos, transform.rotation, transform.parent);
                var ped = go.GetComponent<ShopPedestal>();
                if (ped == null) continue;
                if (i == n / 2 && gear != null) ped.SetupEquipment(gear);
                else if (itemIndex < pool.Count) ped.Setup(pool[itemIndex++]);
            }
        }
    }
}
