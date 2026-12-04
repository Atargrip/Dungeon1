using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DungeonJam
{
    [Serializable]
    public class SaveData
    {
        [Serializable]
        public class BagSlot
        {
            public string item;
            public int count;
        }

        public int version = 1;
        public int gold;
        public bool introDone;
        public List<HeroCard> deck = new List<HeroCard>();
        public List<PetInstance> pets = new List<PetInstance>();
        [Tooltip("Питомец, выбранный для боя (petId)")]
        public string activePet;
        public List<EggInstance> eggs = new List<EggInstance>();
        [Tooltip("Лот на аукционе уже ушёл (новый — после победы)")]
        public bool auctionNoLot;
        public int auctionLot;
        public int auctionCooldown;
        public int eggsBought;
        public int eggsHatched;
        public List<BagSlot> bag = new List<BagSlot>();
        public List<string> defeated = new List<string>();
        public List<string> openedChests = new List<string>();
        public List<QuestSave> quests = new List<QuestSave>();
        public List<string> storyFlags = new List<string>();
        [Tooltip("Сцена, на которой сделано сохранение (позиция ГГ действительна только там)")]
        public string scene;
        public bool hasPosition;
        public Vector3 position;
        [Tooltip("Версия раскладки карты, на которой сохранена позиция ГГ")]
        public int mapLayout;
        /// <summary>Открытые на карте мира регионы, битовая маска (деревня открыта всегда).</summary>
        public int revealedRegions;
    }

    // Сохранение в JSON (persistentDataPath/save.json): колода, золото, зелья, побеждённые NPC, позиция ГГ.
    public static class SaveSystem
    {
        public static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

        public static bool Exists => File.Exists(FilePath);

        public static void Write(SaveData data)
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] Не удалось сохранить: " + e.Message);
            }
        }

        public static SaveData Load()
        {
            try
            {
                if (!Exists) return null;
                return JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] Сохранение повреждено: " + e.Message);
                return null;
            }
        }

        public static void Delete()
        {
            try { if (Exists) File.Delete(FilePath); }
            catch (Exception e) { Debug.LogWarning("[Save] " + e.Message); }
        }
    }
}
