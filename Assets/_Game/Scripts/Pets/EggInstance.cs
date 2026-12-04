using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Яйцо в инкубаторе: какой редкости и сколько побед ещё зреть. Покупается на аукционе (AuctionHouse).
    [Serializable]
    public class EggInstance
    {
        public Rarity rarity;
        public int winsLeft;
        public int winsTotal;

        public bool Ready => winsLeft <= 0;

        public static EggInstance Create(Rarity r)
        {
            int w = EggInfo.Wins(r);
            return new EggInstance { rarity = r, winsLeft = w, winsTotal = w };
        }
    }

    /// <summary>Таблица яиц: цена на торгах, срок созревания, ускорение золотом, кто вылупится.</summary>
    public static class EggInfo
    {
        public const int IncubatorSlots = 3;

        public static string Name(Rarity r) => r switch
        {
            Rarity.Legendary => "Легендарное яйцо",
            Rarity.Rare or Rarity.Epic => "Редкое яйцо",
            _ => "Обычное яйцо"
        };

        public static Color Color(Rarity r) => RarityInfo.Color(r == Rarity.Epic ? Rarity.Rare : r);

        /// <summary>Сколько побед яйцо зреет в инкубаторе.</summary>
        public static int Wins(Rarity r) => r switch { Rarity.Legendary => 5, Rarity.Rare or Rarity.Epic => 3, _ => 2 };

        /// <summary>Цена «минус одна победа» золотом.</summary>
        public static int SpeedCost(Rarity r) => r switch { Rarity.Legendary => 90, Rarity.Rare or Rarity.Epic => 45, _ => 20 };

        public static int StartPrice(Rarity r) => r switch { Rarity.Legendary => 180, Rarity.Rare or Rarity.Epic => 70, _ => 25 };

        public static int BidStep(Rarity r) => r switch { Rarity.Legendary => 20, Rarity.Rare or Rarity.Epic => 10, _ => 5 };

        /// <summary>Питомцы, которые могут вылупиться из яйца этой редкости.</summary>
        public static List<PetDefinition> Pool(GameManager gm, Rarity r)
        {
            var list = new List<PetDefinition>();
            if (gm == null || gm.pets == null) return list;
            Rarity want = r == Rarity.Epic ? Rarity.Rare : r;
            foreach (var p in gm.pets) if (p != null && p.rarity == want) list.Add(p);
            return list;
        }

        public static string PoolText(GameManager gm, Rarity r)
        {
            var pool = Pool(gm, r);
            var names = new List<string>();
            foreach (var p in pool) names.Add(p.displayName);
            return string.Join(", ", names);
        }
    }
}
