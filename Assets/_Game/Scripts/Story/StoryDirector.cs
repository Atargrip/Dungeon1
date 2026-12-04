using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // Сюжет «Наследие отца»: вступление в доме ГГ (письмо отца, коробка с игрой, две первые карты),
    // обучение в первой партии, финал после победы над хозяином Шепчущего леса. Плюс музыка по состоянию игры.
    public class StoryDirector : MonoBehaviour
    {
        public static StoryDirector Instance { get; private set; }

        [Header("Вступление")]
        [TextArea] public string introCaption = "Деревня Тихий Ручей.\nПрошёл год с тех пор, как отец ушёл в Шепчущий лес.";
        public DialogueDefinition introDialogue;
        [Tooltip("Реплики после получения карт (подсказка, куда идти)")]
        public DialogueDefinition introAfterCards;

        [Header("Финал")]
        public DialogueDefinition finaleDialogue;
        [TextArea] public string finaleCaption = "Наследие отца — в надёжных руках.\nСпасибо за игру!";

        private const string FinaleFlag = "__finale";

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

        // ---------------- Вступление ----------------
        private IEnumerator Intro()
        {
            introRunning = true;
            yield return null; // дать GameManager построить мир и ГГ
            ui.SetFade(Color.black, 1f);
            gm.BeginCutscene();
            if (!string.IsNullOrEmpty(introCaption)) yield return ui.Caption(introCaption, 3.2f);
            yield return ui.FadeTo(Color.black, 0f, 1.2f);
            gm.EndCutscene();
            if (introDialogue != null) yield return ui.PlayRoutine(introDialogue);

            // Коробка открывается — две карты отца.
            if (gm.Hero != null)
            {
                Vector3 p = gm.Hero.transform.position + Vector3.up * 2.2f;
                VFX.Burst(p, 0.2f, 1.6f, new Color(3f, 2.4f, 0.8f), 0.4f);
                Juice.Sparks(p, new Color(1f, 0.85f, 0.4f), 26, 6f);
                AudioManager.Play(SoundId.LevelUp);
            }
            var names = new System.Text.StringBuilder();
            foreach (var c in gm.Deck)
            {
                if (names.Length > 0) names.Append(" и ");
                names.Append(c.Name);
            }
            gm.ShowMessage($"Получены карты: {names}");
            yield return new WaitForSeconds(1.6f);
            if (introAfterCards != null) yield return ui.PlayRoutine(introAfterCards);

            gm.IntroDone = true;
            gm.Save();
            introRunning = false;
        }

        // ---------------- Финал ----------------
        private IEnumerator Finale()
        {
            finaleRunning = true;
            yield return new WaitForSeconds(0.8f);
            if (finaleDialogue != null) yield return ui.PlayRoutine(finaleDialogue);
            gm.BeginCutscene();
            AudioManager.Play(SoundId.Victory);
            yield return ui.FadeTo(Color.black, 0.85f, 1f);
            if (!string.IsNullOrEmpty(finaleCaption)) yield return ui.Caption(finaleCaption, 3.5f);
            yield return ui.FadeTo(Color.black, 0f, 1f);
            gm.EndCutscene();
            gm.Defeated.Add(FinaleFlag);
            gm.Save();
            gm.ShowMessage("Мир открыт: можно переигрывать и собирать колоду дальше.");
        }

        public bool IntroRunning => introRunning;
    }
}
