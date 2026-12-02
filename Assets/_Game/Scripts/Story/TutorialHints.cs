using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // Онбординг: пошаговое обучение в прологе и одноразовые подсказки «по ситуации» в забеге.
    // Кнопки подбираются под устройства игроков (клавиатура / геймпад / оба).
    public class TutorialHints : MonoBehaviour
    {
        public static TutorialHints Instance { get; private set; }

        // Показанные подсказки помнятся всю сессию — после «Заново» не повторяются.
        private static readonly HashSet<string> Seen = new HashSet<string>();

        private GameObject panel;
        private Text header, body, footer;
        private Image accent;
        private Coroutine prologueRoutine;
        private readonly Queue<string> queue = new Queue<string>();
        private float hintTimer, pollTimer;
        private bool prologueActive;
        private int kills;

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.EnemyKilled += OnEnemyKilled;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (GameManager.Instance != null) GameManager.Instance.EnemyKilled -= OnEnemyKilled;
        }

        private void OnEnemyKilled(EnemyAI e) => kills++;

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

        // ---------------- Обучение в прологе ----------------
        public void StartPrologue(PlayerController hero)
        {
            StopPrologue();
            prologueActive = true;
            prologueRoutine = StartCoroutine(PrologueRoutine(hero));
        }

        public void StopPrologue()
        {
            prologueActive = false;
            if (prologueRoutine != null) StopCoroutine(prologueRoutine);
            prologueRoutine = null;
            panel.SetActive(false);
        }

        private IEnumerator PrologueRoutine(PlayerController hero)
        {
            Vector3 start = hero.transform.position;
            bool moved = false, ability = false, dashed = false;
            int killsAtStart = kills;
            float attackHeld = 0f;

            System.Func<bool>[] done =
            {
                () => moved,
                () => kills > killsAtStart || attackHeld > 1.2f,
                () => ability,
                () => dashed
            };
            System.Func<string>[] text =
            {
                () => $"{K(Keys("WASD", "Левый стик"))} — движение",
                () => $"{K(Keys("Мышь", "Правый стик"))} — прицел\n{K(Keys("ЛКМ", "RT / X"))} — атака. Сразите скелета",
                () => $"{K(Keys("ПКМ / Q", "RB / Y"))} — умение",
                () => $"{K(Keys("Пробел / Shift", "A / LT"))} — рывок\nВо время рывка вы неуязвимы"
            };

            for (int step = 0; step < done.Length; step++)
            {
                Show($"ОБУЧЕНИЕ  {step + 1} / {done.Length}", text[step](), "удерживайте Esc / B — пропустить пролог", new Color(1f, 0.75f, 0.3f));
                while (!done[step]())
                {
                    var gm = GameManager.Instance;
                    if (gm != null && gm.State == GameState.Playing && hero != null)
                    {
                        if ((hero.transform.position - start).sqrMagnitude > 16f) moved = true;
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
            Show("ЦЕЛЬ", "Повелитель склепа ждёт в тронном зале.\nПокажите ему, кто здесь легенда.", "удерживайте Esc / B — пропустить пролог", new Color(1f, 0.4f, 0.3f));
            prologueRoutine = null;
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
            if (gm == null || prologueActive || gm.InPrologue) return;

            if (hintTimer > 0f)
            {
                hintTimer -= Time.unscaledDeltaTime;
                if (hintTimer <= 0f) panel.SetActive(false);
            }
            else if (queue.Count > 0 && gm.State == GameState.Playing)
            {
                Show("ПОДСКАЗКА", queue.Dequeue(), "", new Color(0.45f, 0.75f, 1f));
                hintTimer = 6.5f;
                AudioManager.Play(SoundId.TutorialTick, 0.6f);
            }

            if (gm.State != GameState.Playing) return;
            pollTimer -= Time.deltaTime;
            if (pollTimer > 0f) return;
            pollTimer = 0.3f;
            Poll(gm);
        }

        private void Poll(GameManager gm)
        {
            ShowOnce("goal", "Поднимайтесь наверх: зачистите этаж и найдите портал.\nЗолото и опыт — общие на всю команду.");
            foreach (var p in gm.Players)
            {
                if (p == null) continue;
                if (p.IsDowned && gm.Players.Count > 1)
                    ShowOnce("revive", $"Союзник повержен! Встаньте рядом и удерживайте {K(Keys("E", "B"))}, чтобы поднять.");
                if (p.IsDowned) continue;

                if (EquipmentPickup.Nearest(p, 3.5f) != null)
                    ShowOnce("equip", $"Снаряжение: {K(Keys("E", "B"))} — надеть.\nНад предметом видно сравнение с текущим.");

                var inv = p.Inventory;
                if (inv != null)
                    for (int i = 0; i < Inventory.SlotCount; i++)
                        if (!inv.Slots[i].IsEmpty)
                        {
                            ShowOnce("item", $"{K(Keys("F", "LB"))} — использовать предмет,\n{K(Keys("1–4 / колесо", "D-pad"))} — выбрать слот.");
                            break;
                        }
            }
            if (gm.ExitPortal != null && gm.ExitPortal.IsOpen)
                ShowOnce("portal", "Портал открыт — встаньте в него, чтобы подняться на этаж выше.");
            foreach (var shop in FindObjectsByType<ShopKeeper>(FindObjectsSortMode.None))
            {
                if (!gm.TryGetPlayersCenter(null, out var c) || (c - shop.transform.position).sqrMagnitude > 64f) continue;
                ShowOnce("shop", $"Лавка: подойдите к товару и нажмите {K(Keys("E", "B"))}.\nЗолото у команды общее.");
            }
        }
    }
}
