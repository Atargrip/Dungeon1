using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DungeonJam
{
    // Пауза по Esc / Start на карте и в бою: время стоит, «Продолжить / Настройки / Выйти из игры».
    public class PauseMenu : MonoBehaviour
    {
        private static readonly Color Gold = new Color(1f, 0.8f, 0.42f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("Pause Menu");
            DontDestroyOnLoad(go);
            go.AddComponent<PauseMenu>();
        }

        private GameObject root;
        private Image[] rowBg;
        private Text[] rowText;
        private Action[] actions;
        private int index, openedFrame;
        private GameState resume, prevState;

        private void Build()
        {
            SettingsScreen.EnsureEventSystem();
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            root = HUD.NewRect("Root", transform).gameObject;
            HUD.Stretch((RectTransform)root.transform, 0f, 0f, 0f, 0f);
            var dim = HUD.Img("Dim", root.transform, new Color(0.02f, 0.015f, 0.01f, 0.6f));
            dim.raycastTarget = true;
            HUD.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);
            var panel = UIStyle.Panel("Panel", root.transform, FrameKind.Gold, 3f).rectTransform;
            HUD.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 470f));
            var title = HUD.Txt("Title", panel, "ПАУЗА", 30, TextAnchor.UpperCenter, Gold);
            GameFont.MakeTitle(title, 28);
            HUD.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(500f, 44f), new Vector2(0.5f, 1f));

            string[] names = { "Продолжить", "Настройки", "Выйти из игры" };
            actions = new Action[] { Resume, OpenSettings, Quit };
            rowBg = new Image[names.Length];
            rowText = new Text[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var bg = HUD.Img(names[i], panel, new Color(1f, 0.8f, 0.4f, 0f));
                bg.raycastTarget = true;
                HUD.Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f - i * 82f), new Vector2(500f, 68f), new Vector2(0.5f, 1f));
                var t = HUD.Txt("Label", bg.rectTransform, names[i], 40, TextAnchor.MiddleCenter, UIStyle.TextColor);
                HUD.Stretch(t.rectTransform, 0f, 0f, 0f, 0f);
                int k = i;
                var ptr = bg.gameObject.AddComponent<AtticMenuPointer>();
                ptr.enter = () => index = k;
                ptr.click = _ => { index = k; actions[k](); };
                rowBg[i] = bg;
                rowText[i] = t;
            }
            var foot = PromptText.Create(panel, 24, new Color(0.88f, 0.85f, 0.78f), TextAnchor.LowerCenter);
            HUD.Place(foot.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(10f, 10f), new Vector2(0.5f, 0f));
            foot.Set("{ud} выбор      {confirm} выбрать      {pause} продолжить");
        }

        private static bool PausePressed()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
            foreach (var p in Gamepad.all) if (p.startButton.wasPressedThisFrame) return true;
            return false;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var st = gm.State;
            if (st != GameState.Pause)
            {
                // Состояние держится с прошлого кадра: Esc, закрывший карту или журнал, не открывает паузу.
                bool allowed = st == prevState && (st == GameState.Overworld || st == GameState.Playing)
                               && !SettingsScreen.Busy && (DialogueUI.Instance == null || !DialogueUI.Instance.IsModalActive);
                if (allowed && PausePressed()) Open(gm);
                prevState = st;
                return;
            }
            prevState = st;
            if (SettingsScreen.Busy || Time.frameCount == openedFrame) return;
            var inp = gm.HeroInput;
            if (PausePressed() || (inp != null && inp.BackPressed)) { Resume(); return; }
            if (inp != null)
            {
                int v = inp.MenuVertical;
                if (v != 0)
                {
                    index = (index + v + actions.Length) % actions.Length;
                    AudioManager.Play(SoundId.UiMove, 0.7f);
                }
                if (inp.ConfirmPressed) { actions[index](); return; }
            }
            for (int i = 0; i < rowBg.Length; i++)
            {
                rowBg[i].color = new Color(1f, 0.8f, 0.4f, i == index ? 0.14f : 0f);
                rowText[i].color = i == index ? Gold : UIStyle.TextColor;
            }
        }

        private void Open(GameManager gm)
        {
            if (root == null) Build();
            resume = gm.State;
            gm.SetState(GameState.Pause);
            Time.timeScale = 0f;
            index = 0;
            openedFrame = Time.frameCount;
            root.SetActive(true);
            AudioManager.Play(SoundId.UiConfirm, 0.8f);
        }

        private void Resume()
        {
            var gm = GameManager.Instance;
            root.SetActive(false);
            Time.timeScale = 1f;
            if (gm != null && gm.State == GameState.Pause) gm.SetState(resume);
            AudioManager.Play(SoundId.UiBack, 0.8f);
        }

        private void OpenSettings()
        {
            root.SetActive(false);
            SettingsScreen.Open(() => root.SetActive(true));
        }

        private void Quit()
        {
            GameSettings.Save();
            // В бою не сохраняем: загрузка вернёт на карту к прошлому сохранению.
            var gm = GameManager.Instance;
            if (gm != null && resume == GameState.Overworld) gm.Save();
#if UNITY_EDITOR
            Time.timeScale = 1f;
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
