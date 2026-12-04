using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // Сюжет «Диорама судьбы»: пролог на чердаке (сундук, письмо отца, бросок D20, перенос в диораму),
    // обучение в первой партии, эпилог после победы над Незнакомцем в маске. Плюс музыка по состоянию игры.
    public class StoryDirector : MonoBehaviour
    {
        public static StoryDirector Instance { get; private set; }

        [Header("Вступление")]
        [TextArea] public string introCaption = "Дождливый вечер.\nЧердак старого дома. Пыльный сундук отца.";
        [Tooltip("Письмо отца из сундука — экран на пергаменте")]
        public string letterTitle = "Сын мой!";
        [TextArea(6, 14)] public string letterBody;
        public string letterSignature = "— Твой отец";
        [Tooltip("Ответ Наследника после письма")]
        public DialogueDefinition introDialogue;
        [Tooltip("Реплики после получения карт (подсказка, куда идти)")]
        public DialogueDefinition introAfterCards;

        [Header("Финал")]
        public DialogueDefinition finaleDialogue;
        [TextArea] public string finaleCaption = "Проклятие снято. Диорама судьбы — твоя.\nСпасибо за игру!";
        [Tooltip("Тренер-ассет отца (маска рассыпается в финале)")]
        public string fatherTrainer = "T9_Stranger";
        [TextArea] public string epilogueCaption = "Чердак. Дождь стихает.";
        public DialogueDefinition epilogueDialogue;

        public const string FinaleFlag = "__finale";

        private GameManager gm;
        private DialogueUI ui;
        private bool introRunning, finaleRunning;
        private bool battleTutorialStarted;

        private void Awake() => Instance = this;

        private void Start()
        {
            gm = GameManager.Instance;
            ui = DialogueUI.Instance;
            if (gm == null || ui == null) { enabled = false; return; }
            gm.StateChanged += OnStateChanged;
            AudioManager.SetAmbient(true);
            if (!gm.IntroDone) StartCoroutine(Intro());
            OnStateChanged();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (gm != null) gm.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged()
        {
            UpdateMusic();
            var battle = BattleManager.Instance;
            if (gm.State == GameState.Playing && battle != null && battle.InBattle && !battleTutorialStarted)
            {
                // Обучение управлению — в самой первой партии.
                battleTutorialStarted = true;
                if (gm.Defeated.Count == 0 && TutorialHints.Instance != null)
                    foreach (var p in gm.Players)
                        if (p != null && p.Input != null && p.Input.IsHuman) { TutorialHints.Instance.StartBattleTutorial(p); break; }
            }
            if (gm.State == GameState.Overworld && !finaleRunning && !gm.Defeated.Contains(FinaleFlag) && gm.IsRegionCleared(gm.FinalRegion))
                StartCoroutine(Finale());
        }

        private void UpdateMusic()
        {
            var battle = BattleManager.Instance;
            switch (gm.State)
            {
                case GameState.BattleSetup:
                case GameState.BattleIntro:
                case GameState.Playing:
                    AudioManager.PlayMusic(battle != null && battle.Trainer != null && battle.Trainer.isRegionBoss ? SoundId.MusicBoss : SoundId.MusicPrologue);
                    break;
                case GameState.BattleEnd:
                case GameState.LevelUp:
                case GameState.CardReward:
                    AudioManager.PlayMusic(null, 0.8f);
                    break;
                case GameState.Transition:
                case GameState.Cutscene:
                    break;
                default:
                    AudioManager.PlayMusic(SoundId.MusicExplore);
                    break;
            }
        }

        // ---------------- Пролог: чердак → бросок D20 → деревня ----------------
        private IEnumerator Intro()
        {
            introRunning = true;
            yield return null; // дать GameManager построить мир и ГГ
            ui.SetFade(Color.black, 1f);
            gm.BeginCutscene();
            var attic = AtticScene.Instance;
            var cam = IsoCameraRig.Instance;
            var hero = gm.Hero;
            if (hero != null) hero.InputLocked = true;

            if (attic != null && hero != null)
            {
                attic.ResetChest();
                gm.SetHeroActive(true, attic.HeroPosition);
                hero.transform.rotation = attic.HeroRotation;
                if (cam != null) { cam.SetFocusOverride(attic.Focus, 0.5f); cam.Snap(); }
            }
            AudioManager.SetAmbient(false);
            if (!string.IsNullOrEmpty(introCaption)) yield return ui.Caption(introCaption, 3.2f);
            yield return ui.FadeTo(Color.black, 0f, 1.2f);

            if (attic != null)
            {
                yield return attic.OpenChest();
                yield return new WaitForSeconds(0.5f);
            }
            gm.EndCutscene();
            if (!string.IsNullOrEmpty(letterBody)) yield return ui.ShowLetter(letterTitle, letterBody, letterSignature);
            if (introDialogue != null) yield return ui.PlayRoutine(introDialogue);
            gm.BeginCutscene();

            // Наследник бросает кость судьбы на отцовскую диораму.
            if (attic != null && hero != null)
            {
                Vector3 dir = attic.DicePosition - hero.transform.position;
                yield return DiceRoll.Roll(attic.DicePosition, dir, Random.Range(2, 20), new Color(0.4f, 0.7f, 1f), null);
            }

            // Синяя вспышка — и Наследник у ворот живой деревни.
            AudioManager.Play(SoundId.PortalEnter);
            if (attic != null) VFX.Burst(attic.DicePosition, 0.3f, 6f, new Color(1.2f, 2.4f, 5f), 0.6f);
            yield return ui.FadeTo(new Color(0.55f, 0.8f, 1f), 1f, 0.45f);
            if (hero != null && gm.world != null) gm.SetHeroActive(true, gm.world.HeroStart);
            if (cam != null) { cam.SetFocusOverride(null); cam.Snap(); }
            AudioManager.SetAmbient(true);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return ui.FadeTo(new Color(0.55f, 0.8f, 1f), 0f, 1.1f);
            gm.EndCutscene();
            if (hero != null) hero.InputLocked = false;

            // Карты Воина и Лучника светятся в руках.
            if (gm.Hero != null)
            {
                Vector3 p = gm.Hero.transform.position + Vector3.up * 2.2f;
                VFX.Burst(p, 0.2f, 1.6f, new Color(3f, 2.4f, 0.8f), 0.4f);
                Juice.Sparks(p, new Color(1f, 0.85f, 0.4f), 26, 6f);
                AudioManager.Play(SoundId.LevelUp);
            }
            if (introAfterCards != null) yield return ui.PlayRoutine(introAfterCards);
            var names = new System.Text.StringBuilder();
            foreach (var c in gm.Deck)
            {
                if (names.Length > 0) names.Append(" и ");
                names.Append(c.Name);
            }
            gm.ShowMessage($"Получены карты: {names}");

            gm.IntroDone = true;
            gm.Save();
            introRunning = false;
        }

        // ---------------- Эпилог: маска → золотая волна → чердак, «20» → легендарная карта ----------------
        private IEnumerator Finale()
        {
            finaleRunning = true;
            yield return new WaitForSeconds(0.8f);
            while (TrainerNPC.Busy) yield return null; // страж договорил и вернулся на место
            var cam = IsoCameraRig.Instance;
            var hero = gm.Hero;

            // Маска рассыпается ледяной пылью.
            var father = string.IsNullOrEmpty(fatherTrainer) ? null : TrainerNPC.Find(fatherTrainer);
            gm.BeginCutscene();
            if (father != null)
            {
                Vector3 head = father.transform.position + Vector3.up * 1.7f;
                if (cam != null) cam.SetFocusOverride(father.transform.position, 0.55f);
                yield return new WaitForSecondsRealtime(0.8f);
                AudioManager.PlayAt(SoundId.Shatter, head, 0.9f, 1.2f);
                VFX.Burst(head, 0.1f, 1.4f, new Color(1.6f, 2.4f, 3.2f), 0.45f);
                for (int i = 0; i < 3; i++)
                {
                    Juice.Sparks(head, new Color(0.8f, 0.95f, 1.2f), 30, 3.5f);
                    if (i == 0) father.Reveal();
                    yield return new WaitForSecondsRealtime(0.25f);
                }
                yield return new WaitForSecondsRealtime(0.6f);
            }
            gm.EndCutscene();
            if (finaleDialogue != null) yield return ui.PlayRoutine(finaleDialogue);

            // Золотая волна: свет проходит по четырём регионам диорамы.
            gm.BeginCutscene();
            AudioManager.Play(SoundId.Victory);
            Vector3 origin = father != null ? father.transform.position : hero != null ? hero.transform.position : Vector3.zero;
            if (cam != null) cam.SetFocusOverride(origin, 2.6f);
            var gold = new Color(4f, 3f, 0.9f);
            VFX.Burst(origin + Vector3.up, 0.5f, 8f, gold, 0.8f);
            VFX.Ring(origin, 60f, gold, 2.2f);
            VFX.Ring(origin, 160f, gold * 0.8f, 3.2f);
            var dio = gm.world as DioramaWorld;
            if (dio != null && dio.map != null)
            {
                var zones = dio.map.zones;
                for (int i = zones.Count - 1; i >= 0; i--)
                {
                    Vector3 c = dio.map.transform.TransformPoint(zones[i].center);
                    VFX.Burst(c, 1f, 14f, gold * 0.7f, 1.2f, PrimitiveType.Cylinder, 0.02f);
                    Juice.Sparks(c + Vector3.up * 2f, new Color(1f, 0.85f, 0.4f), 40, 8f);
                    yield return new WaitForSecondsRealtime(0.55f);
                }
            }
            yield return new WaitForSecondsRealtime(1f);

            // Чердак: кубик сам ложится на «20».
            Vector3 summit = hero != null ? hero.transform.position : origin;
            yield return ui.FadeTo(Color.black, 1f, 1f);
            var attic = AtticScene.Instance;
            if (attic != null && hero != null)
            {
                gm.SetHeroActive(true, attic.HeroPosition);
                hero.transform.rotation = attic.HeroRotation;
                if (cam != null) { cam.SetFocusOverride(attic.Focus, 0.5f); cam.Snap(); }
                AudioManager.SetAmbient(false);
                if (!string.IsNullOrEmpty(epilogueCaption)) yield return ui.Caption(epilogueCaption, 2.6f);
                yield return ui.FadeTo(Color.black, 0f, 1f);
                Vector3 dir = attic.DicePosition - hero.transform.position;
                yield return DiceRoll.Roll(attic.DicePosition, dir, 20, new Color(1f, 0.8f, 0.3f), null, true);
                gm.EndCutscene();
                if (epilogueDialogue != null) yield return ui.PlayRoutine(epilogueDialogue);
            }
            else gm.EndCutscene();

            // Одна из четырёх легендарных карт на выбор.
            var battle = BattleManager.Instance;
            if (battle != null && gm.classes != null)
            {
                var legends = new System.Collections.Generic.List<ClassDefinition>();
                foreach (var c in gm.classes) if (c != null && c.rarity == CardRarity.Legendary) legends.Add(c);
                yield return battle.OfferCards(legends, "ЛЕГЕНДАРНАЯ КАРТА — ВЫБЕРИТЕ ОДНУ");
            }

            // Назад в диораму: свободная игра.
            gm.BeginCutscene();
            yield return ui.FadeTo(Color.black, 1f, 0.8f);
            if (hero != null) gm.SetHeroActive(true, summit);
            if (cam != null) { cam.SetFocusOverride(null); cam.Snap(); }
            AudioManager.SetAmbient(true);
            if (!string.IsNullOrEmpty(finaleCaption)) yield return ui.Caption(finaleCaption, 3.5f);
            yield return ui.FadeTo(Color.black, 0f, 1f);
            gm.EndCutscene();
            gm.Defeated.Add(FinaleFlag);
            gm.Save();
            gm.ShowMessage("Свободная игра: отец ждёт на вершине — можно сыграть реванш.");
            finaleRunning = false;
        }

        public bool IntroRunning => introRunning;
    }
}
