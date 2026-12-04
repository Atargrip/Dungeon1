using System;
using UnityEngine;

namespace DungeonJam
{
    public enum DialogueMode
    {
        Modal,      // окно внизу, игра на паузе (State = Cutscene), продолжить — Enter / A
        ModalLive,  // окно внизу, ждёт Enter / A, но игра идёт (например, в замедлении)
        Bark        // короткая реплика сверху, исчезает сама, игру не останавливает
    }

    // Диалог: последовательность реплик. Создайте Create > Dungeon > Dialogue или правьте ассеты в Data/Dialogue.
    // В тексте можно использовать {enemy} и {item} — StoryDirector подставит значения.
    [CreateAssetMenu(menuName = "Dungeon/Dialogue", fileName = "Dialogue")]
    public class DialogueDefinition : ScriptableObject
    {
        [Serializable]
        public class Line
        {
            public string speaker = "???";
            public Color color = Color.white;
            [Tooltip("Высота «голоса» (бормотание при печати)")]
            [Range(0.4f, 2f)] public float voicePitch = 1f;
            [TextArea(2, 4)] public string text;
            [Tooltip("Необязательно: модель для живого портрета (иначе ищется по имени говорящего)")]
            public GameObject portrait;
        }

        public DialogueMode mode = DialogueMode.Modal;
        [Tooltip("Для Bark: сколько секунд показывать каждую реплику")]
        public float barkSeconds = 3.2f;
        public Line[] lines;
    }
}
