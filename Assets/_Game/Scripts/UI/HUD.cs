using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // HUD строится кодом (uGUI): золото сверху, карточки игроков снизу, лобби, сообщения, экран конца игры.
    public class HUD : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.03f, 0.03f, 0.05f, 0.75f);
        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.25f);

        private class PlayerCard
        {
            public PlayerController player;
            public RectTransform rect, hpFill, abilityFill, xpFill;
            public Image abilityImage;
            public Text hpText, passives, levelText, gearNames;
            public Image[] gearBorder = new Image[2];
            public Text[] gearLabel = new Text[2];
            public Image[] slotBg = new Image[Inventory.SlotCount];
            public Image[] slotIcon = new Image[Inventory.SlotCount];
            public Text[] slotLabel = new Text[Inventory.SlotCount];
            public Text[] slotCount = new Text[Inventory.SlotCount];
        }

        private GameManager gm;
        private Transform root;
        private Text goldText, goldDeltaText, levelText, enemiesText, messageText;
        private RectTransform goldCoin;
        private float goldPunch, goldDeltaTimer, messageTimer;
        private int pendingDelta;

        private GameObject lobbyPanel;
        private Text lobbyStatus, lobbyCompanions;
        private readonly List<Image> lobbyCardBg = new List<Image>();
        private readonly List<Text> lobbyCardText = new List<Text>();

        private class PerkCardUI
        {
            public Image bg;
            public Text status;
        }

        private GameObject perkPanel;
        private readonly List<GameObject> perkColumnObjects = new List<GameObject>();
        private readonly List<List<PerkCardUI>> perkCards = new List<List<PerkCardUI>>();

        private GameObject endPanel;
        private Text endTitle, endBody;
        private readonly List<PlayerCard> cards = new List<PlayerCard>();
        private readonly StringBuilder sb = new StringBuilder();

        private void Start()
        {
            gm = GameManager.Instance;
            BuildCanvas();
            if (gm != null)
            {
                gm.GoldChanged += OnGoldChanged;
                gm.Message += ShowMessage;
                gm.LevelStarted += RefreshLevel;
                goldText.text = gm.Gold.ToString();
            }
            RefreshLevel();
        }

        private void OnDestroy()
        {
            if (gm == null) return;
            gm.GoldChanged -= OnGoldChanged;
            gm.Message -= ShowMessage;
            gm.LevelStarted -= RefreshLevel;
        }

        // ---------------- Построение ----------------
        private void BuildCanvas()
        {
            var cgo = new GameObject("HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root = cgo.transform;

            // Шкала золота — сверху по центру.
            var goldPanel = Img("GoldPanel", root, PanelColor).rectTransform;
            Place(goldPanel, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(300f, 76f));
            Img("GoldStripe", goldPanel, GoldColor * 0.8f).rectTransform.Also(r => { r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(1f, 0f); r.pivot = new Vector2(0.5f, 0f); r.sizeDelta = new Vector2(0f, 4f); r.anchoredPosition = Vector2.zero; });
            goldCoin = Img("Coin", goldPanel, GoldColor).rectTransform;
            goldCoin.anchorMin = goldCoin.anchorMax = new Vector2(0f, 0.5f);
            goldCoin.anchoredPosition = new Vector2(46f, 2f);
            goldCoin.sizeDelta = new Vector2(34f, 34f);
            goldCoin.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var inner = Img("CoinInner", goldCoin, new Color(0.75f, 0.5f, 0.1f)).rectTransform;
            inner.sizeDelta = new Vector2(14f, 14f);
            var goldLabel = Txt("GoldLabel", goldPanel, "ЗОЛОТО", 14, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.5f, 0.7f));
            Stretch(goldLabel.rectTransform, 90f, 6f, 10f, 6f);
            goldText = Txt("Gold", goldPanel, "0", 42, TextAnchor.MiddleLeft, GoldColor);
            Stretch(goldText.rectTransform, 90f, 4f, 10f, 0f);
            goldDeltaText = Txt("GoldDelta", root, "", 30, TextAnchor.MiddleCenter, GoldColor);
            Place(goldDeltaText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(300f, 40f));

            // Уровень и враги — слева сверху.
            levelText = Txt("Level", root, "", 28, TextAnchor.UpperLeft, new Color(0.9f, 0.85f, 0.75f));
            Place(levelText.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -22f), new Vector2(700f, 40f), new Vector2(0f, 1f));
            enemiesText = Txt("Enemies", root, "", 22, TextAnchor.UpperLeft, new Color(0.8f, 0.6f, 0.55f));
            Place(enemiesText.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -60f), new Vector2(700f, 30f), new Vector2(0f, 1f));

            // Сообщения по центру.
            messageText = Txt("Message", root, "", 50, TextAnchor.MiddleCenter, Color.white);
            Place(messageText.rectTransform, new Vector2(0.5f, 0.7f), Vector2.zero, new Vector2(1600f, 160f));

            BuildLobby();
            BuildPerkPanel();
            BuildEndPanel();
        }

        private void BuildLobby()
        {
            lobbyPanel = Img("Lobby", root, new Color(0f, 0f, 0f, 0.55f)).gameObject;
            var lp = (RectTransform)lobbyPanel.transform;
            Stretch(lp, 0f, 0f, 0f, 0f);

            var title = Txt("Title", lp, "ВЫБЕРИТЕ ОСКОЛОК", 92, TextAnchor.MiddleCenter, new Color(1f, 0.6f, 0.25f));
            Place(title.rectTransform, new Vector2(0.5f, 0.86f), Vector2.zero, new Vector2(1600f, 120f));
            var lore = Txt("Lore", lp, "<i>Раскол разбил Легенду на осколки. Каждый осколок — отдельный игрок.</i>", 26,
                TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.55f));
            Place(lore.rectTransform, new Vector2(0.5f, 0.785f), Vector2.zero, new Vector2(1700f, 40f));
            var sub = Txt("Sub", lp, "Нажмите  Enter / Пробел  (клавиатура)  или  A  (геймпад), чтобы присоединиться.  До 4 игроков.", 26,
                TextAnchor.MiddleCenter, new Color(0.9f, 0.9f, 0.9f));
            Place(sub.rectTransform, new Vector2(0.5f, 0.735f), Vector2.zero, new Vector2(1700f, 40f));

            for (int i = 0; i < 4; i++)
            {
                var bg = Img("Slot" + i, lp, PanelColor);
                Place(bg.rectTransform, new Vector2(0.5f, 0.47f), new Vector2((i - 1.5f) * 410f, 0f), new Vector2(390f, 330f));
                var t = Txt("Text", bg.rectTransform, "", 24, TextAnchor.MiddleCenter, Color.white);
                Stretch(t.rectTransform, 16f, 16f, 16f, 16f);
                lobbyCardBg.Add(bg);
                lobbyCardText.Add(t);
            }

            lobbyCompanions = Txt("Companions", lp, "", 24, TextAnchor.MiddleCenter, new Color(0.8f, 0.9f, 1f));
            Place(lobbyCompanions.rectTransform, new Vector2(0.5f, 0.265f), Vector2.zero, new Vector2(1600f, 40f));
            lobbyStatus = Txt("Status", lp, "", 34, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f));
            Place(lobbyStatus.rectTransform, new Vector2(0.5f, 0.2f), Vector2.zero, new Vector2(1400f, 50f));

            var help = Txt("Help", lp,
                "Влево / вправо — выбор осколка (класса)  ·  Enter / A — готов  ·  Esc / B — отмена\n" +
                "<color=#888890>Управление как в прологе: WASD / стик — движение · мышь / правый стик — прицел · ЛКМ / RT — атака · ПКМ / RB — умение · Пробел / A — рывок · E / B — взаимодействие</color>",
                19, TextAnchor.MiddleCenter, new Color(0.75f, 0.75f, 0.8f));
            Place(help.rectTransform, new Vector2(0.5f, 0.08f), Vector2.zero, new Vector2(1800f, 80f));
        }

        private void BuildEndPanel()
        {
            endPanel = Img("End", root, new Color(0f, 0f, 0f, 0.7f)).gameObject;
            Stretch((RectTransform)endPanel.transform, 0f, 0f, 0f, 0f);
            endTitle = Txt("Title", endPanel.transform, "", 100, TextAnchor.MiddleCenter, Color.white);
            Place(endTitle.rectTransform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1600f, 140f));
            endBody = Txt("Body", endPanel.transform, "", 32, TextAnchor.MiddleCenter, new Color(0.9f, 0.9f, 0.9f));
            Place(endBody.rectTransform, new Vector2(0.5f, 0.43f), Vector2.zero, new Vector2(1600f, 160f));
            endPanel.SetActive(false);
        }

        private PlayerCard CreateCard(PlayerController p)
        {
            const float W = 460f, H = 182f;
            var c = new PlayerCard { player = p };
            var bg = Img("Card" + p.PlayerIndex, root, PanelColor);
            c.rect = bg.rectTransform;
            Place(c.rect, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(W, H), new Vector2(0.5f, 0f));

            var stripe = Img("Stripe", c.rect, p.IndexColor).rectTransform;
            stripe.anchorMin = new Vector2(0f, 1f);
            stripe.anchorMax = new Vector2(1f, 1f);
            stripe.pivot = new Vector2(0.5f, 1f);
            stripe.sizeDelta = new Vector2(0f, 5f);
            stripe.anchoredPosition = Vector2.zero;

            var title = Txt("Title", c.rect, $"P{p.PlayerIndex + 1} · {p.ClassDef.displayName}  <size=15><color=#aaaaaa>({p.Input.DisplayName})</color></size>",
                22, TextAnchor.UpperLeft, p.IndexColor);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(14f, -10f), new Vector2(330f, 28f), new Vector2(0f, 1f));
            c.levelText = Txt("Level", c.rect, "", 20, TextAnchor.UpperRight, new Color(0.8f, 0.65f, 1f));
            Place(c.levelText.rectTransform, new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(110f, 28f), new Vector2(1f, 1f));

            // HP
            var hpBg = Img("HpBg", c.rect, new Color(0.18f, 0.03f, 0.03f, 1f)).rectTransform;
            Place(hpBg, new Vector2(0f, 1f), new Vector2(14f, -40f), new Vector2(W - 28f, 20f), new Vector2(0f, 1f));
            c.hpFill = Img("HpFill", hpBg, new Color(0.85f, 0.15f, 0.15f)).rectTransform;
            Stretch(c.hpFill, 0f, 0f, 0f, 0f);
            c.hpText = Txt("HpText", hpBg, "", 16, TextAnchor.MiddleCenter, Color.white);
            Stretch(c.hpText.rectTransform, 0f, 0f, 0f, 0f);

            // Опыт
            var xpBg = Img("XpBg", c.rect, new Color(0.1f, 0.05f, 0.15f, 1f)).rectTransform;
            Place(xpBg, new Vector2(0f, 1f), new Vector2(14f, -62f), new Vector2(W - 28f, 5f), new Vector2(0f, 1f));
            c.xpFill = Img("XpFill", xpBg, new Color(0.65f, 0.45f, 1f)).rectTransform;
            Stretch(c.xpFill, 0f, 0f, 0f, 0f);

            // Умение
            var abBg = Img("AbilityBg", c.rect, new Color(0.05f, 0.05f, 0.12f, 1f)).rectTransform;
            Place(abBg, new Vector2(0f, 1f), new Vector2(14f, -70f), new Vector2(W - 28f, 6f), new Vector2(0f, 1f));
            c.abilityImage = Img("AbilityFill", abBg, new Color(0.4f, 0.7f, 1f));
            c.abilityFill = c.abilityImage.rectTransform;
            Stretch(c.abilityFill, 0f, 0f, 0f, 0f);

            // Названия снаряжения и ключевые статы
            c.gearNames = Txt("GearNames", c.rect, "", 13, TextAnchor.UpperLeft, Color.white);
            Place(c.gearNames.rectTransform, new Vector2(0f, 1f), new Vector2(14f, -80f), new Vector2(W - 28f, 36f), new Vector2(0f, 1f));

            // Слоты снаряжения: оружие, броня
            string[] gearCaption = { "ОРУЖИЕ", "БРОНЯ" };
            for (int i = 0; i < 2; i++)
            {
                var border = Img("Gear" + i, c.rect, new Color(0.3f, 0.3f, 0.3f));
                Place(border.rectTransform, new Vector2(0f, 0f), new Vector2(12f + i * 56f, 10f), new Vector2(52f, 52f), new Vector2(0f, 0f));
                var inner = Img("Inner", border.rectTransform, new Color(0.08f, 0.08f, 0.11f, 1f));
                Stretch(inner.rectTransform, 3f, 3f, 3f, 3f);
                var cap = Txt("Caption", border.rectTransform, gearCaption[i], 8, TextAnchor.UpperCenter, new Color(0.6f, 0.6f, 0.6f));
                Stretch(cap.rectTransform, 2f, 3f, 2f, 2f);
                var lbl = Txt("Name", border.rectTransform, "", 12, TextAnchor.MiddleCenter, Color.white);
                Stretch(lbl.rectTransform, 2f, 10f, 2f, 2f);
                c.gearBorder[i] = border;
                c.gearLabel[i] = lbl;
            }
            var d1 = Img("Divider1", c.rect, new Color(1f, 1f, 1f, 0.15f));
            Place(d1.rectTransform, new Vector2(0f, 0f), new Vector2(125f, 10f), new Vector2(2f, 52f), new Vector2(0f, 0f));

            // Расходники
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                var s = Img("Slot" + i, c.rect, new Color(0.12f, 0.12f, 0.16f, 0.9f));
                Place(s.rectTransform, new Vector2(0f, 0f), new Vector2(132f + i * 56f, 10f), new Vector2(52f, 52f), new Vector2(0f, 0f));
                c.slotBg[i] = s;
                var icon = Img("Icon", s.rectTransform, Color.clear);
                icon.rectTransform.sizeDelta = new Vector2(40f, 40f);
                c.slotIcon[i] = icon;
                c.slotLabel[i] = Txt("Label", s.rectTransform, "", 13, TextAnchor.MiddleCenter, new Color(0.05f, 0.05f, 0.05f));
                Stretch(c.slotLabel[i].rectTransform, 0f, 0f, 0f, 0f);
                c.slotCount[i] = Txt("Count", s.rectTransform, "", 15, TextAnchor.LowerRight, Color.white);
                Stretch(c.slotCount[i].rectTransform, 2f, 1f, 3f, 1f);
                var key = Txt("Key", s.rectTransform, (i + 1).ToString(), 11, TextAnchor.UpperLeft, new Color(0.7f, 0.7f, 0.7f));
                Stretch(key.rectTransform, 3f, 1f, 2f, 1f);
            }
            var d2 = Img("Divider2", c.rect, new Color(1f, 1f, 1f, 0.15f));
            Place(d2.rectTransform, new Vector2(0f, 0f), new Vector2(357f, 10f), new Vector2(2f, 52f), new Vector2(0f, 0f));

            // Руны и дары
            var hdr = Txt("BoostHeader", c.rect, "УСИЛЕНИЯ", 11, TextAnchor.UpperLeft, new Color(0.75f, 0.65f, 0.95f));
            Place(hdr.rectTransform, new Vector2(0f, 0f), new Vector2(364f, 48f), new Vector2(90f, 14f), new Vector2(0f, 0f));
            c.passives = Txt("Passives", c.rect, "", 11, TextAnchor.UpperLeft, new Color(0.95f, 0.85f, 0.6f));
            c.passives.verticalOverflow = VerticalWrapMode.Truncate;
            Place(c.passives.rectTransform, new Vector2(0f, 0f), new Vector2(364f, 6f), new Vector2(92f, 42f), new Vector2(0f, 0f));
            return c;
        }

        // ---------------- Обновление ----------------
        private void Update()
        {
            if (gm == null || root == null) return;
            float dt = Time.deltaTime;

            UpdateLobby();
            UpdatePerkPanel();
            UpdateEndPanel();

            // Анимация золота.
            goldPunch = Mathf.MoveTowards(goldPunch, 0f, dt * 4f);
            goldText.rectTransform.localScale = Vector3.one * (1f + 0.25f * goldPunch);
            goldCoin.localRotation = Quaternion.Euler(0f, 0f, 45f + goldPunch * 90f);
            if (goldDeltaTimer > 0f)
            {
                goldDeltaTimer -= dt;
                var c = goldDeltaText.color;
                c.a = Mathf.Clamp01(goldDeltaTimer * 2f);
                goldDeltaText.color = c;
            }

            if (messageTimer > 0f)
            {
                messageTimer -= dt;
                var c = messageText.color;
                c.a = Mathf.Clamp01(messageTimer);
                messageText.color = c;
            }

            bool inGame = (gm.State == GameState.Playing || gm.State == GameState.Transition || gm.State == GameState.PerkSelect ||
                           gm.State == GameState.Cutscene) && !gm.InPrologue;
            enemiesText.text = inGame ? $"Врагов осталось: {gm.EnemiesAlive}" + (gm.ExitPortal != null && gm.ExitPortal.IsOpen ? "  ·  портал открыт" : "") : "";

            // Карточки следуют за списком игроков (после пролога герой исчезает, приходят осколки).
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                if (i < gm.Players.Count && cards[i].player == gm.Players[i]) continue;
                if (cards[i].rect != null) Destroy(cards[i].rect.gameObject);
                cards.RemoveAt(i);
            }
            while (cards.Count < gm.Players.Count) cards.Add(CreateCard(gm.Players[cards.Count]));
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].rect.anchoredPosition = new Vector2((i - (cards.Count - 1) * 0.5f) * 470f, 14f);
                UpdateCard(cards[i]);
            }
        }

        private void UpdateCard(PlayerCard c)
        {
            var p = c.player;
            if (p == null) { c.rect.gameObject.SetActive(false); return; }

            c.hpFill.anchorMax = new Vector2(p.Health.Normalized, 1f);
            if (p.Progression != null)
            {
                c.xpFill.anchorMax = new Vector2(p.Progression.XpNormalized, 1f);
                c.levelText.text = $"Ур. {p.Progression.Level}";
            }
            if (p.IsDowned)
            {
                c.hpText.text = "ПОВЕРЖЕН — союзник: удерживать E / B";
                c.abilityFill.anchorMax = new Vector2(p.ReviveProgress, 1f);
                c.abilityImage.color = new Color(0.4f, 1f, 0.5f);
            }
            else
            {
                string armor = p.Stats != null && p.Stats.Armor > 0.005f ? $"   <color=#9EC5FF>броня {p.Stats.Armor * 100f:0}%</color>" : "";
                c.hpText.text = $"{Mathf.CeilToInt(p.Health.Current)} / {Mathf.CeilToInt(p.Health.Max)}{armor}";
                float ready = p.Combat != null ? p.Combat.AbilityReady : 1f;
                c.abilityFill.anchorMax = new Vector2(ready, 1f);
                c.abilityImage.color = ready >= 1f ? new Color(0.5f, 0.85f, 1f) : new Color(0.25f, 0.35f, 0.6f);
            }

            // Снаряжение
            var eq = p.Equipment;
            sb.Clear();
            for (int i = 0; i < 2; i++)
            {
                var item = eq != null ? eq.Get(i == 0 ? EquipmentSlot.Weapon : EquipmentSlot.Armor) : null;
                c.gearBorder[i].color = item != null ? item.Color : new Color(0.25f, 0.25f, 0.25f);
                c.gearLabel[i].text = item != null ? item.def.shortName : "—";
                c.gearLabel[i].color = item != null ? item.Color : new Color(0.5f, 0.5f, 0.5f);
                if (item != null)
                {
                    if (sb.Length > 0) sb.Append("  ·  ");
                    sb.Append("<color=#").Append(RarityInfo.Hex(item.rarity)).Append('>').Append(item.Name).Append("</color>");
                }
            }
            if (p.Stats != null)
                sb.Append($"\n<color=#aaaaaa>урон {p.Stats.Damage:0} · крит {p.Stats.CritChance * 100f:0}%</color>");
            c.gearNames.text = sb.ToString();

            // Расходники
            var inv = p.Inventory;
            if (inv == null) return;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                var s = inv.Slots[i];
                c.slotBg[i].color = i == inv.Selected ? new Color(0.95f, 0.75f, 0.3f, 0.95f) : new Color(0.12f, 0.12f, 0.16f, 0.9f);
                c.slotIcon[i].color = s.IsEmpty ? Color.clear : s.item.color;
                c.slotLabel[i].text = s.IsEmpty ? "" : s.item.shortName;
                c.slotCount[i].text = s.IsEmpty || s.count <= 1 ? "" : "x" + s.count;
            }

            // Руны + дары
            sb.Clear();
            var counted = new Dictionary<ItemDefinition, int>();
            foreach (var it in inv.Passives) counted[it] = counted.TryGetValue(it, out var n) ? n + 1 : 1;
            int col = 0;
            foreach (var kv in counted) AppendBoost(kv.Key.shortName, kv.Key.color, kv.Value, ref col);
            if (p.Stats != null) foreach (var kv in p.Stats.Perks) AppendBoost(kv.Key.shortName, kv.Key.color, kv.Value, ref col);
            if (col == 0) sb.Append("<color=#666666>нет</color>");
            c.passives.text = sb.ToString();
        }

        private void AppendBoost(string name, Color color, int count, ref int col)
        {
            sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(color)).Append('>').Append(name);
            if (count > 1) sb.Append("×").Append(count);
            sb.Append("</color>");
            sb.Append(++col % 2 == 0 ? "\n" : " ");
        }

        // ---------------- Выбор дара ----------------
        private void BuildPerkPanel()
        {
            perkPanel = Img("PerkSelect", root, new Color(0f, 0f, 0f, 0.7f)).gameObject;
            Stretch((RectTransform)perkPanel.transform, 0f, 0f, 0f, 0f);
            var title = Txt("Title", perkPanel.transform, "ВЫБЕРИТЕ ДАР", 72, TextAnchor.MiddleCenter, new Color(1f, 0.75f, 0.35f));
            Place(title.rectTransform, new Vector2(0.5f, 0.93f), Vector2.zero, new Vector2(1400f, 90f));
            var hint = Txt("Hint", perkPanel.transform, "Влево/вправо или D-pad — выбор  ·  Enter / A — взять  ·  1–3 — быстрый выбор", 24,
                TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f));
            Place(hint.rectTransform, new Vector2(0.5f, 0.865f), Vector2.zero, new Vector2(1600f, 36f));
            perkPanel.SetActive(false);
        }

        private void RebuildPerkColumns()
        {
            foreach (var go in perkColumnObjects) Destroy(go);
            perkColumnObjects.Clear();
            perkCards.Clear();
            int n = gm.PerkOffers.Count;
            for (int i = 0; i < n; i++)
            {
                var o = gm.PerkOffers[i];
                float x = (i - (n - 1) * 0.5f) * 450f;
                var header = Txt("Player" + i, perkPanel.transform,
                    $"ИГРОК {o.player.PlayerIndex + 1} · {o.player.ClassDef.displayName}", 28, TextAnchor.MiddleCenter, o.player.IndexColor);
                Place(header.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, 262f), new Vector2(420f, 40f));
                perkColumnObjects.Add(header.gameObject);

                var cardsForOffer = new List<PerkCardUI>();
                for (int j = 0; j < o.options.Count; j++)
                {
                    var perk = o.options[j];
                    var bg = Img("Perk", perkPanel.transform, PanelColor);
                    Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, 160f - j * 146f), new Vector2(420f, 136f));
                    var accent = Img("Accent", bg.rectTransform, perk.color);
                    Place(accent.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 136f), new Vector2(0f, 0.5f));
                    int stacks = o.player.Stats != null ? o.player.Stats.Stacks(perk) : 0;
                    string cls = perk.requiredClass != null ? perk.requiredClass.displayName : "Общий";
                    var name = Txt("Name", bg.rectTransform, $"{j + 1}.  {perk.displayName}", 26, TextAnchor.UpperLeft, perk.color);
                    Stretch(name.rectTransform, 22f, 12f, 12f, 90f);
                    var desc = Txt("Desc", bg.rectTransform, perk.description, 19, TextAnchor.UpperLeft, new Color(0.9f, 0.9f, 0.9f));
                    Stretch(desc.rectTransform, 22f, 50f, 12f, 28f);
                    var foot = Txt("Foot", bg.rectTransform, $"{cls}   ·   {stacks}/{perk.maxStacks}", 15, TextAnchor.LowerLeft, new Color(0.6f, 0.6f, 0.65f));
                    Stretch(foot.rectTransform, 22f, 100f, 12f, 10f);
                    perkColumnObjects.Add(bg.gameObject);
                    cardsForOffer.Add(new PerkCardUI { bg = bg });
                }
                var status = Txt("Status" + i, perkPanel.transform, "", 26, TextAnchor.MiddleCenter, new Color(0.5f, 1f, 0.6f));
                Place(status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, 160f - o.options.Count * 146f + 46f), new Vector2(420f, 40f));
                perkColumnObjects.Add(status.gameObject);
                cardsForOffer.Add(new PerkCardUI { status = status });
                perkCards.Add(cardsForOffer);
            }
        }

        private void UpdatePerkPanel()
        {
            bool show = gm.State == GameState.PerkSelect;
            if (perkPanel.activeSelf != show)
            {
                perkPanel.SetActive(show);
                if (show) RebuildPerkColumns();
            }
            if (!show) return;
            for (int i = 0; i < perkCards.Count && i < gm.PerkOffers.Count; i++)
            {
                var o = gm.PerkOffers[i];
                var list = perkCards[i];
                for (int j = 0; j < o.options.Count; j++)
                {
                    bool sel = j == o.selected;
                    Color pc = o.player.IndexColor;
                    list[j].bg.color = o.confirmed
                        ? (sel ? new Color(pc.r * 0.45f, pc.g * 0.45f, pc.b * 0.45f, 0.95f) : new Color(0.02f, 0.02f, 0.03f, 0.5f))
                        : (sel ? new Color(pc.r * 0.35f, pc.g * 0.35f, pc.b * 0.35f, 0.95f) : PanelColor);
                    list[j].bg.rectTransform.localScale = Vector3.one * (sel && !o.confirmed ? 1.04f : 1f);
                }
                list[list.Count - 1].status.text = o.confirmed ? "ВЫБРАНО" : "";
            }
        }

        private void UpdateLobby()
        {
            bool show = gm.State == GameState.Lobby;
            if (lobbyPanel.activeSelf != show) lobbyPanel.SetActive(show);
            if (!show) return;

            for (int i = 0; i < lobbyCardText.Count; i++)
            {
                if (i < gm.Lobby.Count)
                {
                    var s = gm.Lobby[i];
                    var cls = gm.classes[s.classIndex];
                    string ready = s.ready ? "<color=#7CFC7C><b>ГОТОВ</b></color>" : "<color=#bbbbbb>Enter / A — готов</color>";
                    lobbyCardText[i].text =
                        $"<color=#{ColorUtility.ToHtmlStringRGB(GameManager.PlayerColors[i])}><b>ИГРОК {i + 1}</b></color>  <size=18>({s.input.DisplayName})</size>\n\n" +
                        $"<size=36><b>‹  {cls.displayName}  ›</b></size>\n\n<size=19>{cls.description}</size>\n\n" +
                        $"<size=17>Умение: {cls.abilityName}</size>\n\n{ready}";
                    var bc = cls.color * 0.35f;
                    bc.a = 0.9f;
                    lobbyCardBg[i].color = bc;
                }
                else
                {
                    lobbyCardText[i].text = "<color=#777777>Свободно\n\nEnter / Пробел\nили A на геймпаде</color>";
                    lobbyCardBg[i].color = new Color(0.03f, 0.03f, 0.05f, 0.5f);
                }
            }

            lobbyCompanions.text = "Невыбранные осколки идут рядом призраками.  Помощь в бою: " +
                (gm.CompanionsHelp ? "<color=#7CFC7C><b>ВКЛ</b></color>" : "<color=#ff7a6a><b>ВЫКЛ</b></color>") +
                "  <color=#9aa0aa>— Tab / Y</color>";
            lobbyStatus.text = gm.LobbyCountdown > 0f ? $"Начало через {Mathf.CeilToInt(gm.LobbyCountdown)}..."
                : gm.Lobby.Count == 0 ? "Ожидание игроков..."
                : "Все игроки должны подтвердить готовность";
        }

        private void UpdateEndPanel()
        {
            bool over = gm.State == GameState.GameOver || gm.State == GameState.Victory;
            if (endPanel.activeSelf != over) endPanel.SetActive(over);
            if (!over) return;
            bool win = gm.State == GameState.Victory;
            endTitle.text = win ? "ПОБЕДА!" : "ВСЕ ОСКОЛКИ ПАЛИ";
            endTitle.color = win ? new Color(1f, 0.8f, 0.3f) : new Color(0.9f, 0.25f, 0.2f);
            var story = StoryDirector.Instance;
            string flavor = win
                ? "<color=#FFD98C><i>Осколки выходят через парадную дверь — вместе.</i></color>"
                : story != null && !string.IsNullOrEmpty(story.DefeatTaunt)
                    ? $"<color=#FF8070><i>Повелитель: «{story.DefeatTaunt}»</i></color>"
                    : "";
            endBody.text = $"{flavor}\n\nДостигнутый этаж: {gm.LevelIndex + 1} / {gm.levels.Length}   ·   Собрано золота: {gm.TotalGoldCollected}\n\n" +
                           "<color=#bbbbbb>Enter / A — заново      Esc / B — в главное меню</color>";
        }

        private void OnGoldChanged(int total, int delta)
        {
            goldText.text = total.ToString();
            if (delta == 0) return;
            if (delta > 0)
            {
                goldPunch = 1f;
                pendingDelta = (goldDeltaTimer > 0f && pendingDelta > 0 ? pendingDelta : 0) + delta;
                goldDeltaText.text = "+" + pendingDelta;
                goldDeltaText.color = GoldColor;
            }
            else
            {
                pendingDelta = 0;
                goldDeltaText.text = delta.ToString();
                goldDeltaText.color = new Color(1f, 0.4f, 0.35f);
            }
            goldDeltaTimer = 1.2f;
        }

        private void ShowMessage(string text)
        {
            messageText.text = text;
            messageTimer = 3f;
            messageText.color = Color.white;
        }

        private void RefreshLevel()
        {
            if (gm == null || levelText == null || gm.ActiveLevel == null) return;
            levelText.text = gm.InPrologue
                ? $"Пролог  ·  {gm.ActiveLevel.displayName}"
                : $"Глубина {gm.levels.Length - gm.LevelIndex}  ·  {gm.CurrentLevel.displayName}";
        }

        // ---------------- Помощники uGUI ----------------
        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image Img(string name, Transform parent, Color color)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Txt(string name, Transform parent, string text, int size, TextAnchor anchor, Color color)
        {
            var t = NewRect(name, parent).gameObject.AddComponent<Text>();
            t.font = GameFont.Get();
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.8f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }

    internal static class RectExtensions
    {
        public static RectTransform Also(this RectTransform rt, System.Action<RectTransform> action)
        {
            action(rt);
            return rt;
        }
    }
}
