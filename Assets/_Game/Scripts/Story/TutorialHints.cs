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
        private Text header, body, footer;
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

            var bg = HUD.Img("Hint", cgo.transform, new Color(0.03f, 0.03f, 0.05f, 0.85f));
            panel = bg.gameObject;
            HUD.Place(bg.rectTransform, new Vector2(0f, 0.62f), new Vector2(28f, 0f), new Vector2(600f, 132f), new Vector2(0f, 0.5f));
            accent = HUD.Img("Accent", bg.rectTransform, new Color(1f, 0.75f, 0.3f));
            HUD.Place(accent.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 132f), new Vector2(0f, 0.5f));
            header = HUD.Txt("Header", bg.rectTransform, "", 17, TextAnchor.UpperLeft, new Color(1f, 0.75f, 0.35f));
            HUD.Stretch(header.rectTransform, 22f, 10f, 14f, 100f);
            body = HUD.Txt("Body", bg.rectTransform, "", 25, TextAnchor.UpperLeft, Color.white);
            HUD.Stretch(body.rectTransform, 22f, 36f, 14f, 26f);
            footer = HUD.Txt("Footer", bg.rectTransform, "", 14, TextAnchor.LowerLeft, new Color(0.6f, 0.6f, 0.65f));
            HUD.Stretch(footer.rectTransform, 22f, 100f, 14f, 8f);
            panel.SetActive(false);
        }

        // ---------------- Кнопки под устройство ----------------
        /// <summary>Подпись кнопки: клавиатура, геймпад или обе — смотря кто играет.</summary>
        public static string Keys(string keyboard, string gamepad)
        {
            var gm = GameManager.Instance;
            bool kb = false, pad = false;
            if (gm != null)
            {
                foreach (var p in gm.Players)
                {
                    if (p == null || p.Input == null) continue;
                    if (p.Input is AnyInput any) { if (any.UsingGamepad) pad = true; else kb = true; }
                    else if (p.Input is GamepadInput) pad = true;
                    else kb = true;
                }
            }
            if (!kb && !pad) kb = true;
            if (kb && pad) return $"{keyboard}  |  {gamepad}";
            return kb ? keyboard : gamepad;
        }

        private static string K(string s) => $"<color=#FFD24D><b>{s}</b></color>";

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
                () => $"{K(Keys("WASD", "Левый стик"))} — движение по доске",
                () => $"{K(Keys("Мышь", "Правый стик"))} — прицел\n{K(Keys("ЛКМ", "RT / X"))} — атака",
                () => $"{K(Keys("ПКМ / Q", "RB / Y"))} — умение карты",
                () => $"{K(Keys("Пробел / Shift", "A / LT"))} — рывок\nВо время рывка вы неуязвимы"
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
                        body.text = text[step]();
                    }
                    yield return null;
                }
                body.text = $"<color=#7CFC7C>{StripColor(text[step]())}</color>";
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

        private static string StripColor(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");

        private void Show(string head, string text, string foot, Color color)
        {
            panel.SetActive(true);
            header.text = head;
            body.text = text;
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
                ShowOnce("goal", $"Гуляйте по деревне. Игроки с {K("!")} сами вызовут вас на партию,\nк остальным подойдите и нажмите {K(Keys("E", "X"))}.");
                foreach (var c in gm.Deck)
                    if (c.unspent > 0)
                    {
                        ShowOnce("points", $"У карты есть очки прокачки! {K(Keys("Tab", "Y"))} — колода, там их можно вложить.");
                        break;
                    }
                if (VillageShop.Current == null)
                    foreach (var shop in FindObjectsByType<VillageShop>(FindObjectsSortMode.None))
                        if (gm.Hero != null && (gm.Hero.transform.position - shop.transform.position).sqrMagnitude < 49f)
                            ShowOnce("shop", $"Лавка: зелья и новые карты героев. {K(Keys("E", "X"))} — торговать.");
                return;
            }
            // В бою.
            foreach (var p in gm.Players)
            {
                if (p == null || p.IsDowned || p.Inventory == null) continue;
                for (int i = 0; i < Inventory.SlotCount; i++)
                    if (!p.Inventory.Slots[i].IsEmpty)
                    {
                        ShowOnce("item", $"{K(Keys("F", "LB"))} — выпить зелье из сумки,\n{K(Keys("1–4 / колесо", "D-pad"))} — выбрать слот.");
                        return;
                    }
            }
        }
    }
}
