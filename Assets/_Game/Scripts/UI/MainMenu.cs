using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DungeonJam
{
    // Главное меню (строится кодом): Продолжить (если есть сохранение) / Новая игра / Выход.
    public class MainMenu : MonoBehaviour
    {
        public string gameScene = "Game";
        public string title = GameTitle;
        public const string GameTitle = "ДИОРАМА СУДЬБЫ";
        public const string GameSubtitle = "Брось кость судьбы и освободи отца · деревня, луг, Пещера Эха и Вершина Вечного Мороза · второй игрок в бою — на втором контроллере";
        public string subtitle = GameSubtitle;

        private void Start()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            var cgo = new GameObject("Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            cgo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = cgo.transform;

            var bg = HUD.Img("Background", root, new Color(0.02f, 0.015f, 0.03f, 0.6f));
            HUD.Stretch(bg.rectTransform, 0f, 0f, 0f, 0f);

            // Название из сценария: старые значения в сцене меню не перебивают его.
            title = GameTitle;
            subtitle = GameSubtitle;
            var t = HUD.Txt("Title", root, title, 84, TextAnchor.MiddleCenter, new Color(1f, 0.6f, 0.25f));
            GameFont.MakeTitle(t, 84);
            HUD.Place(t.rectTransform, new Vector2(0.5f, 0.7f), Vector2.zero, new Vector2(1600f, 180f));
            var s = HUD.Txt("Subtitle", root, subtitle, 30, TextAnchor.MiddleCenter, new Color(0.85f, 0.8f, 0.75f));
            HUD.Place(s.rectTransform, new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(1600f, 50f));

            float y = -40f;
            Button first = null;
            if (SaveSystem.Exists)
            {
                first = MakeButton(root, "Продолжить", new Vector2(0f, y), Continue);
                y -= 100f;
            }
            var fresh = MakeButton(root, "Новая игра", new Vector2(0f, y), NewGame);
            first ??= fresh;
            y -= 100f;
            MakeButton(root, "Выход", new Vector2(0f, y), Quit);
            var play = first;
            AudioManager.PlayMusic(SoundId.MusicMenu);
            EventSystem.current?.SetSelectedGameObject(play.gameObject);

            var hint = HUD.Txt("Hint", root, "Enter / A — выбрать", 22, TextAnchor.MiddleCenter, new Color(0.6f, 0.6f, 0.65f));
            HUD.Place(hint.rectTransform, new Vector2(0.5f, 0.12f), Vector2.zero, new Vector2(800f, 40f));
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.enterKey.wasPressedThisFrame && EventSystem.current?.currentSelectedGameObject == null) DefaultAction();
            foreach (var pad in Gamepad.all)
                if (pad.startButton.wasPressedThisFrame) DefaultAction();
        }

        private static Button MakeButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var img = HUD.Img(label, parent, new Color(0.12f, 0.08f, 0.06f, 0.95f));
            img.raycastTarget = true;
            HUD.Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(380f, 80f));
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.6f, 1.2f, 0.8f);
            colors.selectedColor = new Color(1.6f, 1.2f, 0.8f);
            colors.pressedColor = new Color(0.8f, 0.6f, 0.4f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
            var txt = HUD.Txt("Text", img.rectTransform, label, 36, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.6f));
            HUD.Stretch(txt.rectTransform, 0f, 0f, 0f, 0f);
            return btn;
        }

        private bool loading;

        private void DefaultAction()
        {
            if (SaveSystem.Exists) Continue();
            else NewGame();
        }

        private void Continue()
        {
            GameManager.ContinueRequested = true;
            Load();
        }

        private void NewGame()
        {
            SaveSystem.Delete();
            GameManager.ContinueRequested = false;
            Load();
        }

        private void Load()
        {
            if (loading) return;
            loading = true;
            AudioManager.Play(SoundId.UiConfirm);
            SceneManager.LoadScene(gameScene);
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
