using System;
using UnityEngine;

namespace DungeonJam
{
    /// <summary>Что нужно сделать на шаге задания.</summary>
    public enum QuestObjective
    {
        [Tooltip("Поговорить с NPC targetId")] TalkTo,
        [Tooltip("Победить тренера targetId (имя ассета TrainerDefinition)")] DefeatTrainer,
        [Tooltip("Обыграть count обычных NPC региона region")] WinsInRegion,
        [Tooltip("Победить стража региона region (ворота открыты)")] RegionCleared,
        [Tooltip("Открыть сундук targetId")] OpenChest,
        [Tooltip("Дойти до региона region")] ReachRegion,
        [Tooltip("Накопить count золота")] HaveGold,
        [Tooltip("Купить count яиц на аукционе")] BuyEggs,
        [Tooltip("Вылупить count питомцев в инкубаторе")] HatchEggs,
        [Tooltip("Сделать действие targetId (обучение): deck, journal, map, pet, aim")] DoAction,
    }

    [Serializable]
    public class QuestStep
    {
        public QuestObjective type;
        [Tooltip("NPC (TalkNPC.npcId / имя ассета тренера) или id сундука")]
        public string targetId;
        public int region;
        [Min(1)] public int count = 1;
        [Tooltip("Текст в трекере. {n} — сколько сделано, {count} — сколько нужно")]
        [TextArea] public string text;
        [Tooltip("Подсказка в трекере второй строкой: какую кнопку нажать (онбординг)")]
        public string hint;
    }

    // Задание: кто выдаёт, что сделать (шаги по порядку), кому сдать и что получить.
    // Сюжет собирается цепочкой заданий через prerequisites; storyFlag — метка для StoryDirector.
    [CreateAssetMenu(menuName = "Dungeon/Quest", fileName = "Quest")]
    public class QuestDefinition : ScriptableObject
    {
        public string title;
        [TextArea(2, 6)] public string description;

        [Header("Кто")]
        [Tooltip("Кто выдаёт задание (TalkNPC.npcId или имя ассета тренера). Пусто — задание выдаётся само")]
        public string giverId;
        [Tooltip("Обучающее: пока не выполнено, трекер показывает его первым")]
        public bool tutorial;
        [Tooltip("Кому сдать. Пусто — задание завершается сразу после последнего шага")]
        public string turnInId;
        [Tooltip("Задание станет доступно после этих")]
        public QuestDefinition[] prerequisites;

        [Header("Реплики выдающего / принимающего")]
        [TextArea] public string[] startLines;
        [TextArea] public string[] progressLines;
        [TextArea] public string[] completeLines;

        [Header("Шаги")]
        public QuestStep[] steps;

        [Header("Награда")]
        public int rewardGold;
        public ItemDefinition rewardItem;
        [Tooltip("Питомец в награду (дубль уходит ему в опыт)")]
        public PetDefinition rewardPet;
        [Tooltip("Метка сюжета, поднимается при сдаче (QuestManager.StoryFlagRaised)")]
        public string storyFlag;

        public string Id => name;
    }
}
