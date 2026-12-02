using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Спавн золота, предметов и снаряжения.
    public static class Loot
    {
        /// <summary>Награда за врага. goldMultiplier — элита/«Жадность». minEquipment задаёт гарантированный дроп снаряжения.</summary>
        public static void DropFromEnemy(EnemyDefinition def, Vector3 pos, float goldMultiplier = 1f, bool elite = false)
        {
            if (def == null) return;
            SpawnGold(pos, Mathf.RoundToInt(Random.Range(def.goldMin, def.goldMax + 1) * goldMultiplier));
            if (def.lootTable != null)
            {
                var item = def.lootTable.Roll();
                if (item != null) SpawnItem(pos, item);
            }

            int floor = GameManager.Instance != null ? GameManager.Instance.LevelIndex : 0;
            if (def.isBoss) SpawnEquipment(pos, RollEquipment(floor, Rarity.Epic));
            else if (elite) SpawnEquipment(pos, RollEquipment(floor, Rarity.Rare));
            else if (Random.value < def.equipmentDropChance) SpawnEquipment(pos, RollEquipment(floor, Rarity.Common));
        }

        public static void SpawnGold(Vector3 pos, int amount)
        {
            var gm = GameManager.Instance;
            if (amount <= 0 || gm == null || gm.theme == null || gm.theme.goldPickup == null) return;
            int coins = Mathf.Clamp(amount, 1, 10);
            int per = amount / coins, rest = amount % coins;
            for (int i = 0; i < coins; i++)
            {
                var p = Object.Instantiate(gm.theme.goldPickup, pos + Vector3.up * 0.8f, Quaternion.identity);
                p.gold = per + (i < rest ? 1 : 0);
                p.Toss(Random.insideUnitCircle * 3f);
            }
        }

        public static Pickup SpawnItem(Vector3 pos, ItemDefinition item)
        {
            var gm = GameManager.Instance;
            if (item == null || gm == null || gm.theme == null || gm.theme.itemPickup == null) return null;
            var p = Object.Instantiate(gm.theme.itemPickup, pos + Vector3.up * 0.8f, Quaternion.identity);
            p.SetItem(item);
            p.Toss(Random.insideUnitCircle * 1.2f);
            return p;
        }

        /// <summary>Случайный предмет снаряжения. Оружие чаще подбирается под классы игроков в группе.</summary>
        public static EquipmentInstance RollEquipment(int floor, Rarity minimum)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.theme == null) return null;
            var theme = gm.theme;
            var settings = theme.lootSettings;
            float weaponShare = settings != null ? settings.weaponShare : 0.6f;
            float classBias = settings != null ? settings.classBias : 0.7f;

            EquipmentDefinition def = null;
            bool hasArmor = theme.armors != null && theme.armors.Length > 0;
            if (theme.weapons != null && theme.weapons.Length > 0 && (!hasArmor || Random.value < weaponShare))
            {
                var candidates = new List<EquipmentDefinition>();
                if (gm.Players.Count > 0 && Random.value < classBias)
                {
                    var cls = gm.Players[Random.Range(0, gm.Players.Count)].ClassDef;
                    foreach (var w in theme.weapons) if (w != null && cls != null && w.family == cls.weaponFamily) candidates.Add(w);
                }
                if (candidates.Count == 0) foreach (var w in theme.weapons) if (w != null) candidates.Add(w);
                if (candidates.Count > 0) def = candidates[Random.Range(0, candidates.Count)];
            }
            if (def == null && hasArmor) def = theme.armors[Random.Range(0, theme.armors.Length)];
            if (def == null) return null;

            var rarity = settings != null ? settings.RollRarity(floor, minimum) : minimum;
            return EquipmentInstance.Create(def, rarity, floor, settings);
        }

        public static EquipmentPickup SpawnEquipment(Vector3 pos, EquipmentInstance item, float toss = 1.5f)
        {
            var gm = GameManager.Instance;
            if (item == null || gm == null || gm.theme == null || gm.theme.equipmentPickup == null) return null;
            var p = Object.Instantiate(gm.theme.equipmentPickup, pos + Vector3.up * 0.8f, Quaternion.identity);
            p.Setup(item);
            p.Toss(Random.insideUnitCircle * toss);
            if (item.rarity == Rarity.Legendary) gm.ShowMessage($"<color=#{RarityInfo.Hex(Rarity.Legendary)}>Легендарный предмет: {item.Name}!</color>");
            return p;
        }
    }
}
