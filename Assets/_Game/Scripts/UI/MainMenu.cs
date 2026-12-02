using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DungeonJam
{
    // Главное меню (строится кодом): Играть / Выход. Enter или A — сразу в игру.
    public class MainMenu : MonoBehaviour
    {
        public string gameScene = "Dungeon";
        public string title = "ПОДЗЕМЕЛЬЕ";
        public string subtitle = "Расколотый герой · изометрический dungeon-crawler · локальный кооп до 4 игроков";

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

            var t = HUD.Txt("Title", root, title, 130, TextAnchor.MiddleCenter, new Color(1f, 0.6f, 0.25f));
            HUD.Place(t.rectTransform, new Vector2(0.5f, 0.7f), Vector2.zero, new Vector2(1600f, 180f));
            var s = HUD.Txt("Subtitle", root, subtitle, 30, TextAnchor.MiddleCenter, new Color(0.85f, 0.8f, 0.75f));
            HUD.Place(s.rectTransform, new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(1600f, 50f));

            var play = MakeButton(root, "Играть", new Vector2(0f, -40f), Play);
            float y = -140f;
            if (GameManager.PrologueSeen)
            {
                MakeButton(root, "Смотреть пролог", new Vector2(0f, y), PlayPrologue);
                y -= 100f;
            }
            MakeButton(root, "Выход", new Vector2(0f, y), Quit);
            AudioManager.PlayMusic(SoundId.MusicMenu);
            EventSystem.current?.SetSelectedGameObject(play.gameObject);

            var hint = HUD.Txt("Hint", root, "Enter / A — начать", 22, TextAnchor.MiddleCenter, new Color(0.6f, 0.6f, 0.65f));
            HUD.Place(hint.rectTransform, new Vector2(0.5f, 0.12f), Vector2.zero, new Vector2(800f, 40f));
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.enterKey.wasPressedThisFrame) Play();
            foreach (var pad in Gamepad.all)
                if (pad.startButton.wasPressedThisFrame) Play();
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

        private void Play()
        {
            if (loading) return;
            loading = true;
            AudioManager.Play(SoundId.UiConfirm);
            SceneManager.LoadScene(gameScene);
        }

        private void PlayPrologue()
        {
            GameManager.PrologueSeen = false;
            Play();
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
