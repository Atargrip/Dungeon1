using System;
using UnityEngine;

namespace DungeonJam
{
    // NPC-игрок в настолку: его колода (до 4 героев + мобы), реплики, награда.
    // Создайте Create > Dungeon > Trainer и поставьте TrainerNPC с этим ассетом на карту мира.
    [CreateAssetMenu(menuName = "Dungeon/Trainer", fileName = "Trainer")]
    public class TrainerDefinition : ScriptableObject
    {
        [Serializable]
        public class HeroSpec
        {
            public ClassDefinition hero;
            [Min(1)] public int level = 1;
            [Tooltip("Очки прокачки. Если все 0 — распределяются автоматически (level-1 очков)")]
            public int dmg, spd, hp;
        }

        [Serializable]
        public class MobSpec
        {
            public EnemyDefinition enemy;
            [Min(1)] public int count = 1;
            public bool elite;
            public float healthMul = 1f;
            public float damageMul = 1f;
        }

        public string displayName = "Игрок";
        [Tooltip("Подпись над головой: «Пастух», «Староста»...")]
        public string title;
        public Color color = new Color(0.9f, 0.8f, 0.6f);
        [Tooltip("Модель NPC в мире (жители, или модель героя)")]
        public GameObject modelPrefab;
        [Range(0.4f, 2f)] public float voicePitch = 1f;
        [Tooltip("0 — деревня, 1 — луг, 2 — лес/пещера, 3 — горы")]
        public int region;
        [Tooltip("Вызывает только после победы над этими NPC")]
        public TrainerDefinition[] requires;
        [Tooltip("Страж прохода: примет вызов, когда обыграно столько обычных NPC его региона")]
        [Min(0)] public int requiredWins;
        [Tooltip("Страж примет вызов, только когда это сюжетное задание взято")]
        public QuestDefinition storyQuest;
        [Tooltip("…и выполнено хотя бы одно из этих побочных заданий региона")]
        public QuestDefinition[] sideQuestsAny;

        [Header("Колода")]
        public HeroSpec[] heroes;
        public MobSpec[] mobs;
        [Range(0f, 1f)] [Tooltip("Мастерство ИИ: точность, реакция, уклонения")]
        public float aiSkill = 0.5f;

        [Header("Арена")]
        [Tooltip("Стиль и атмосфера доски (тайлы, свет, туман)")]
        public LevelDefinition arena;

        [Header("Награда")]
        public int rewardGold = 30;
        public float rewardXp = 40f;
        [Tooltip("Региональный босс: после победы — выбор одной редкой карты, и открывается проход дальше")]
        public bool isRegionBoss;
        public ClassDefinition[] bossChoices;
        [Tooltip("Побеждённый NPC соглашается сыграть ещё раз")]
        public bool rematch = true;
        [Range(0f, 1f)] [Tooltip("Доля золота и опыта за повторную победу")]
        public float rematchRewardMul = 0.5f;

        [Header("Вызов")]
        [Tooltip("Замечает ГГ и окликает «Сыграем?». Бой всё равно начинает только игрок (E / B)")]
        public bool challengeOnSight = true;
        public float sightRange = 6f;

        [Header("Реплики")]
        [Tooltip("Сюжетный разговор перед первым боем (с репликами Наследника). Пусто — только challengeLines")]
        public DialogueDefinition challengeDialogue;
        [TextArea] public string[] challengeLines;
        [Tooltip("ГГ проиграл: «иди тренируйся»")]
        [TextArea] public string[] playerLostLines;
        [Tooltip("ГГ победил")]
        [TextArea] public string[] playerWonLines;
        [Tooltip("Повторный разговор после победы")]
        [TextArea] public string[] afterLines;

        /// <summary>Карты героев NPC для боя (очки распределяются детерминированно).</summary>
        [Header("Раскрытие (после сюжетной метки)")]
        [Tooltip("Метка в GameManager.Defeated, после которой NPC меняет облик и реплики (например, «__finale»)")]
        public string revealFlag;
        public GameObject revealedModel;
        public string revealedName;
        public string revealedTitle;
        [TextArea] public string[] revealedChallengeLines;
        [TextArea] public string[] revealedWonLines;
        [TextArea] public string[] revealedLostLines;
        [TextArea] public string[] revealedAfterLines;

        public HeroCard[] BuildCards()
        {
            if (heroes == null) return new HeroCard[0];
            var list = new System.Collections.Generic.List<HeroCard>();
            var rng = new System.Random(name.GetHashCode());
            foreach (var h in heroes)
            {
                if (h == null || h.hero == null) continue;
                var card = HeroCard.Create(h.hero, h.level, h.dmg, h.spd, h.hp);
                if (h.dmg + h.spd + h.hp == 0)
                {
                    card.unspent = h.level - 1;
                    card.AutoSpend(rng);
                }
                list.Add(card);
                if (list.Count >= 4) break;
            }
            return list.ToArray();
        }

        public int DifficultyLevel
        {
            get
            {
                int max = 1;
                if (heroes != null) foreach (var h in heroes) if (h != null) max = Mathf.Max(max, h.level);
                return max;
            }
        }
    }
}
