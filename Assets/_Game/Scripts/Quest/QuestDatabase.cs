using UnityEngine;

namespace DungeonJam
{
    // Все задания игры. Порядок = порядок в журнале.
    [CreateAssetMenu(menuName = "Dungeon/Quest Database", fileName = "Quests")]
    public class QuestDatabase : ScriptableObject
    {
        public QuestDefinition[] quests;
    }
}
