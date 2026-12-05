using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // Онбординг: пошаговое обучение в первой партии и одноразовые подсказки «по ситуации» в мире и в бою.
    // Кнопки подбираются под устройства игроков (клавиатура / геймпад / оба).
    public class TutorialHints : MonoBehaviour
    {
        public static TutorialHints Instance { get; private set; }

        // Показанные подсказки помнятся всю сессию — после «Заново» не повторяются.
        private static readonly HashSet<string> Seen = new HashSet<string>();

        private GameObject panel;
        private Text header, footer;
        private PromptText body;
        private Image accent;
        private Coroutine tutorialRoutine;
        private readonly Queue<string> queue = new Queue<string>();
        private float hintTimer, pollTimer;
        private bool tutorialActive;

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Build()
        {
            var cgo = new GameObject("Tutorial Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var bg = UIStyle.Panel("Hint", cgo.transform, FrameKind.Bronze, 2f);
            panel = bg.gameObject;
            HUD.Place(bg.rectTransform, new Vector2(0f, 0.62f), new Vector2(28f, 0f), new Vector2(620f, 140f), new Vector2(0f, 0.5f));
            accent = HUD.Img("Accent", bg.rectTransform, new Color(1f, 0.75f, 0.3f));
            HUD.Place(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(9f, 0f), new Vector2(4f, 110f), new Vector2(0f, 0.5f));
            header = HUD.Txt("Header", bg.rectTransform, "", 17, TextAnchor.UpperLeft, new Color(1f, 0.75f, 0.35f));
            HUD.Stretch(header.rectTransform, 22f, 10f, 14f, 100f);
            body = PromptText.Create(bg.rectTransform, 25, Color.white, TextAnchor.UpperLeft);
            HUD.Place(body.Rect, new Vector2(0f, 1f), new Vector2(22f, -36f), new Vector2(10f, 10f), new Vector2(0f, 1f));
            footer = HUD.Txt("Footer", bg.rectTransform, "", 17, TextAnchor.LowerLeft, new Color(0.82f, 0.8f, 0.85f));
            HUD.Stretch(footer.rectTransform, 22f, 100f, 14f, 8f);
            panel.SetActive(false);
        }

        private static string K(string s) => $"<color=#FFD24D>{s}</color>";

        // ---------------- Обучение в первой партии ----------------
        /// <summary>Пошаговое обучение управлению героем на доске (первая партия).</summary>
        public void StartBattleTutorial(PlayerController hero)
        {
            StopBattleTutorial();
            if (hero == null || Seen.Contains("battle-tutorial")) return;
            Seen.Add("battle-tutorial");
            tutorialActive = true;
            tutorialRoutine = StartCoroutine(BattleTutorial(hero));
        }

        public void StopBattleTutorial()
        {
            tutorialActive = false;
            if (tutorialRoutine != null) StopCoroutine(tutorialRoutine);
            tutorialRoutine = null;
            panel.SetActive(false);
        }

        private IEnumerator BattleTutorial(PlayerController hero)
        {
            Vector3 start = hero.transform.position;
            bool moved = false, ability = false, dashed = false;
            float attackHeld = 0f;

            System.Func<bool>[] done =
            {
                () => moved,
                () => attackHeld > 0.8f,
                () => ability,
                () => dashed
            };
            System.Func<string>[] text =
            {
                () => "{move} движение по доске",
                () => "{aim} прицел\n{attack} атака",
                () => "{ability} умение карты",
                () => "{dodge} рывок\nВо время рывка вы неуязвимы"
            };

            for (int step = 0; step < done.Length; step++)
            {
                Show($"ОБУЧЕНИЕ  {step + 1} / {done.Length}", text[step](), "второй герой воюет сам (ИИ) или со второго контроллера", new Color(1f, 0.75f, 0.3f));
                while (!done[step]())
                {
                    var gm = GameManager.Instance;
                    if (hero == null || gm == null || gm.State == GameState.BattleEnd || gm.State == GameState.Overworld) { StopBattleTutorial(); yield break; }
                    if (gm.State == GameState.Playing)
                    {
                        if ((hero.transform.position - start).sqrMagnitude > 9f) moved = true;
                        if (hero.Combat != null && hero.Combat.AbilityReady < 0.98f) ability = true;
                        if (hero.IsDashing) dashed = true;
                        if (hero.Input != null && hero.Input.AttackHeld) attackHeld += Time.deltaTime;
                        body.Set(text[step]());
                    }
                    yield return null;
                }
                body.Set("<color=#7CFC7C>Готово!</color>");
                accent.color = new Color(0.45f, 1f, 0.5f);
                AudioManager.Play(SoundId.TutorialTick);
                yield return new WaitForSeconds(0.7f);
            }
            Show("ЦЕЛЬ", "Побейте все карты соперника.\nВыбывшая карта переворачивается — после партии она снова цела.", "", new Color(1f, 0.4f, 0.3f));
            yield return new WaitForSeconds(5f);
            panel.SetActive(false);
            tutorialActive = false;
            tutorialRoutine = null;
        }

        private void Show(string head, string text, string foot, Color color)
        {
            panel.SetActive(true);
            header.text = head;
            body.Set(text);
            footer.text = foot;
            accent.color = color;
        }

        // ---------------- Подсказки по ситуации ----------------
        /// <summary>Показать подсказку один раз за сессию.</summary>
        public void ShowOnce(string key, string text)
        {
            if (Seen.Contains(key)) return;
            Seen.Add(key);
            queue.Enqueue(text);
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || tutorialActive) return;
            bool canShow = gm.State == GameState.Overworld || gm.State == GameState.Playing;

            if (hintTimer > 0f)
            {
                hintTimer -= Time.unscaledDeltaTime;
                if (hintTimer <= 0f || !canShow) { panel.SetActive(false); hintTimer = 0f; }
            }
            else if (queue.Count > 0 && canShow)
            {
                Show("ПОДСКАЗКА", queue.Dequeue(), "", new Color(0.45f, 0.75f, 1f));
                hintTimer = 6.5f;
                AudioManager.Play(SoundId.TutorialTick, 0.6f);
            }

            if (!canShow) return;
            pollTimer -= Time.deltaTime;
            if (pollTimer > 0f) return;
            pollTimer = 0.4f;
            Poll(gm);
        }

        private void Poll(GameManager gm)
        {
            if (gm.State == GameState.Overworld)
            {
                if (!gm.IntroDone) return;
                ShowOnce("goal", $"Гуляйте по деревне. Игроки с {K("!")} сами вызовут вас на партию,\nк остальным подойдите и нажмите {{interact}}.");
                foreach (var c in gm.Deck)
                    if (c.unspent > 0)
                    {
                        ShowOnce("points", $"У карты есть очки прокачки! {{deck}} колода, там их можно вложить.");
                        break;
                    }
                if (VillageShop.Current == null)
                    foreach (var shop in FindObjectsByType<VillageShop>(FindObjectsSortMode.None))
                        if (gm.Hero != null && (gm.Hero.transform.position - shop.transform.position).sqrMagnitude < 49f)
                            ShowOnce("shop", "Лавка: зелья и новые карты героев. {interact} торговать.");
                return;
            }
            // В бою.
            foreach (var p in gm.Players)
            {
                if (p == null || p.IsDowned || p.Inventory == null) continue;
                for (int i = 0; i < Inventory.SlotCount; i++)
                    if (!p.Inventory.Slots[i].IsEmpty)
                    {
                        ShowOnce("item", "{item} сразу применить предмет из сумки:\nкаждому слоту своя кнопка.");
                        return;
                    }
            }
        }
    }
}
