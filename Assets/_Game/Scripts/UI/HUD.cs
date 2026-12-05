using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // HUD «настолки» (uGUI, строится кодом). Всё показано картами героев: портрет, уровень, HP, урон, опыт.
    // Мир: золото, регион, сумка зелий, подсказки. Бой: карты игрока снизу, карты NPC сверху справа, баннер кубиков.
    // Меню: подготовка к бою, повышение уровня, редкая карта босса, колода, лавка.
    public class HUD : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.03f, 0.03f, 0.05f, 0.75f);
        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.25f);
        private static readonly Color Parchment = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color CursorColor = new Color(1f, 0.8f, 0.3f);

        // ---------------- Виджет карты ----------------
        private class CardView
        {
            public RectTransform rect;
            public Image frame, inner, art, shade, artBg, glow;
            public RawImage artRaw;
            public Text title, level, initial, stats, foot, hpText, badge;
            public RectTransform hpFill, xpFill, abFill;
            public Image abImage;
            public FrameKind kind = (FrameKind)(-1);
            public float flip;           // 0 — лицом, 1 — перевёрнута (карта бита)
        }

        private GameManager gm;
        private BattleManager battle;
        private Transform root;
        private Text goldText, goldDeltaText, regionText, messageText, bannerText, mobsText;
        private RectTransform goldCoin;
        private Image regionStripImg;
        private float goldPunch, goldDeltaTimer, messageTimer;
        private RectTransform messagePanel;
        private CanvasGroup messageGroup;
        private int pendingDelta;
        private readonly StringBuilder sb = new StringBuilder();

        // Сумка зелий.
        private RectTransform bagRect;
        private readonly Image[] slotBg = new Image[Inventory.SlotCount];
        private readonly RectTransform[] keyPlate = new RectTransform[Inventory.SlotCount];
        private int bagGlyphPad = -1;
        private CanvasGroup bagGroup;
        private Text bagCenter;
        private readonly Image[] slotIcon = new Image[Inventory.SlotCount];
        private readonly Text[] slotLabel = new Text[Inventory.SlotCount];
        private readonly Text[] slotCount = new Text[Inventory.SlotCount];

        // Бой.
        private readonly List<CardView> playerCards = new List<CardView>();
        private readonly List<PlayerController> playerCardOwners = new List<PlayerController>();
        private readonly List<CardView> enemyCards = new List<CardView>();
        private readonly List<PlayerController> enemyCardOwners = new List<PlayerController>();
        private RectTransform playerRow, enemyRow;

        // Меню.
        private GameObject setupPanel, levelPanel, rewardPanel, deckPanel, shopPanel;
        private RectTransform setupDeckRow, setupFoeRow, deckGrid, rewardRow, shopList;
        private Text setupPet, petName, petLevel;
        private RectTransform petPanel, petHpFill, petXpFill;
        private Text setupTitle, setupControllers, setupFoeInfo, levelTitle, shopHint;
        private PromptText levelInfo, deckInfo, shopGold, hintPrompt;
        private readonly List<CardView> setupCards = new List<CardView>();
        private readonly List<CardView> setupFoes = new List<CardView>();
        private readonly List<CardView> deckCards = new List<CardView>();
        private readonly List<CardView> rewardCards = new List<CardView>();
        private CardView levelCard;
        private readonly Image[] levelOptBg = new Image[3];
        private readonly Text[] levelOptText = new Text[3];
        private readonly Image[] levelOptGlow = new Image[3];
        private readonly FrameKind[] levelOptKind = { (FrameKind)(-1), (FrameKind)(-1), (FrameKind)(-1) };
        private readonly FrameKind[] shopRowKind = new FrameKind[64];
        private readonly FrameKind[] slotKind = new FrameKind[Inventory.SlotCount];
        private PromptText setupHint, rewardHint;
        private readonly List<Image> shopRows = new List<Image>();
        private readonly List<Text> shopRowText = new List<Text>();
        private TrainerDefinition setupBuiltFor;
        private int deckBuiltCount = -1, rewardBuiltCount = -1, shopBuiltCount = -1;

        private void Start()
        {
            gm = GameManager.Instance;
            battle = BattleManager.Instance;
            BuildCanvas();
            if (gm != null)
            {
                gm.GoldChanged += OnGoldChanged;
                gm.Message += ShowMessage;
                gm.RegionChanged += OnRegionChanged;
                goldText.text = gm.Gold.ToString();
            }
        }

        private void OnDestroy()
        {
            if (gm == null) return;
            gm.GoldChanged -= OnGoldChanged;
            gm.Message -= ShowMessage;
            gm.RegionChanged -= OnRegionChanged;
        }

        // =====================================================================
        // Построение
        // =====================================================================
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

            // Золото — сверху по центру: панель в рамке, ромб-монета.
            var goldPanel = UIStyle.Panel("GoldPanel", root, FrameKind.Bronze, 2f).rectTransform;
            Place(goldPanel, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(290f, 78f));
            goldCoin = Img("Coin", goldPanel, new Color(0.25f, 0.16f, 0.05f)).rectTransform;
            goldCoin.anchorMin = goldCoin.anchorMax = new Vector2(0f, 0.5f);
            goldCoin.anchoredPosition = new Vector2(50f, 0f);
            goldCoin.sizeDelta = new Vector2(38f, 38f);
            goldCoin.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Img("CoinFace", goldCoin, GoldColor).rectTransform.sizeDelta = new Vector2(32f, 32f);
            Img("CoinShade", goldCoin, new Color(0.85f, 0.55f, 0.12f)).rectTransform.Also(r => { r.sizeDelta = new Vector2(16f, 32f); r.anchoredPosition = new Vector2(8f, 0f); });
            Img("CoinInner", goldCoin, new Color(0.55f, 0.32f, 0.06f)).rectTransform.sizeDelta = new Vector2(12f, 12f);
            var goldLabel = Txt("GoldLabel", goldPanel, "ЗОЛОТО", 14, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.5f, 0.7f));
            Stretch(goldLabel.rectTransform, 92f, 10f, 10f, 6f);
            goldText = Txt("Gold", goldPanel, "0", 40, TextAnchor.LowerLeft, GoldColor);
            Stretch(goldText.rectTransform, 92f, 4f, 10f, 6f);
            goldDeltaText = Txt("GoldDelta", root, "", 30, TextAnchor.MiddleCenter, GoldColor);
            Place(goldDeltaText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(300f, 40f));

            // Регион / соперник — слева сверху, на тающей тёмной полосе.
            var regionStrip = UIStyle.FadeStrip("RegionStrip", root, new Color(0f, 0f, 0f, 0.62f));
            Place(regionStrip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -10f), new Vector2(820f, 92f), new Vector2(0f, 1f));
            regionStripImg = regionStrip;
            regionText = Txt("Region", root, "", 22, TextAnchor.UpperLeft, Parchment);
            GameFont.MakeTitle(regionText, 22);
            Place(regionText.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(760f, 90f), new Vector2(0f, 1f));
            mobsText = Txt("Mobs", root, "", 22, TextAnchor.UpperRight, new Color(0.9f, 0.6f, 0.6f));
            Place(mobsText.rectTransform, new Vector2(1f, 1f), new Vector2(-28f, -300f), new Vector2(500f, 30f), new Vector2(1f, 1f));

            // Подсказки управления — снизу справа.
            hintPrompt = PromptText.Create(root, 24, new Color(0.95f, 0.92f, 0.85f, 1f), TextAnchor.LowerRight);
            Place(hintPrompt.Rect, new Vector2(1f, 0f), new Vector2(-24f, 18f), new Vector2(10f, 10f), new Vector2(1f, 0f));

            BuildBag();
            BuildPetPanel();

            playerRow = NewRect("PlayerCards", root);
            Place(playerRow, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(10f, 10f), new Vector2(0.5f, 0f));
            enemyRow = NewRect("EnemyCards", root);
            Place(enemyRow, new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(10f, 10f), new Vector2(1f, 1f));

            // Сообщения и баннер.
            // Сообщение (задание выполнено, новое задание…) — в золотой рамке, как остальные панели.
            messagePanel = UIStyle.Panel("MessagePanel", root, FrameKind.Gold, 2f).rectTransform;
            Place(messagePanel, new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(800f, 96f));
            messageGroup = messagePanel.gameObject.AddComponent<CanvasGroup>();
            messageGroup.alpha = 0f;
            messageGroup.blocksRaycasts = false;
            messageText = Txt("Message", messagePanel, "", 40, TextAnchor.MiddleCenter, Color.white);
            Stretch(messageText.rectTransform, 36f, 14f, 36f, 14f);
            bannerText = Txt("Banner", root, "", 64, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.6f));
            Place(bannerText.rectTransform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1700f, 260f));
            var bo = bannerText.gameObject.GetComponent<Outline>();
            bo.effectDistance = new Vector2(3f, -3f);

            BuildSetupPanel();
            BuildLevelPanel();
            BuildRewardPanel();
            BuildDeckPanel();
            BuildShopPanel();
        }

        private void BuildBag()
        {
            // Сумка-крестовина как в Elden Ring: слот 1 сверху, 2 справа, 3 снизу, 4 слева; на каждом — кнопка (стрелка D-pad или цифра).
            bagRect = UIStyle.Panel("Bag", root, FrameKind.Bronze, 2f).rectTransform;
            Place(bagRect, new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(240f, 240f), new Vector2(0f, 0f));
            bagGroup = bagRect.gameObject.AddComponent<CanvasGroup>();
            bagCenter = Txt("Center", bagRect, "СУМКА", 15, TextAnchor.MiddleCenter, Parchment);
            Place(bagCenter.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 60f));
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                var dir = BagDirs[i];
                var s = UIStyle.Panel("Slot" + i, bagRect, FrameKind.Plain, 1f);
                slotKind[i] = FrameKind.Plain;
                Place(s.rectTransform, new Vector2(0.5f, 0.5f), dir * 70f, new Vector2(64f, 64f));
                slotBg[i] = s;
                slotIcon[i] = Img("Icon", s.rectTransform, Color.clear);
                slotIcon[i].rectTransform.sizeDelta = new Vector2(48f, 48f);
                slotLabel[i] = Txt("Label", s.rectTransform, "", 15, TextAnchor.MiddleCenter, Color.white);
                Stretch(slotLabel[i].rectTransform, 0f, 0f, 0f, 0f);
                slotCount[i] = Txt("Count", s.rectTransform, "", 15, TextAnchor.LowerRight, Color.white);
                Stretch(slotCount[i].rectTransform, 2f, 1f, 4f, 1f);

                // Плашка кнопки — на внешнем краю слота; иконку ставит UpdateBag по устройству.
                var plate = NewRect("KeyPlate", s.rectTransform);
                plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 0.5f) + dir * 0.5f;
                plate.sizeDelta = new Vector2(30f, 30f);
                plate.anchoredPosition = dir * 8f;
                keyPlate[i] = plate;
            }
        }

        private static readonly Vector2[] BagDirs = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };

        /// <summary>Питомец в бою: имя, уровень, здоровье (над сумкой слева внизу).</summary>
        private void BuildPetPanel()
        {
            petPanel = UIStyle.Panel("PetPanel", root, FrameKind.Bronze, 2f).rectTransform;
            Place(petPanel, new Vector2(0f, 0f), new Vector2(18f, 270f), new Vector2(350f, 90f), new Vector2(0f, 0f));
            petName = Txt("Name", petPanel, "", 22, TextAnchor.UpperLeft, Parchment);
            Place(petName.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(230f, 28f), new Vector2(0f, 1f));
            petLevel = Txt("Level", petPanel, "", 20, TextAnchor.UpperRight, GoldColor);
            Place(petLevel.rectTransform, new Vector2(1f, 1f), new Vector2(-18f, -13f), new Vector2(110f, 28f), new Vector2(1f, 1f));
            var hpBg = Img("HpBg", petPanel, new Color(0.08f, 0.06f, 0.06f, 0.95f)).rectTransform;
            Place(hpBg, new Vector2(0f, 0f), new Vector2(16f, 28f), new Vector2(318f, 18f), new Vector2(0f, 0f));
            var petHpImg = Img("HpFill", hpBg, new Color(0.45f, 0.85f, 0.4f));
            UIStyle.MakeBar(petHpImg);
            petHpFill = petHpImg.rectTransform;
            petHpFill.anchorMin = Vector2.zero; petHpFill.anchorMax = Vector2.one; petHpFill.pivot = new Vector2(0f, 0.5f);
            petHpFill.offsetMin = petHpFill.offsetMax = Vector2.zero;
            var xpBg = Img("XpBg", petPanel, new Color(0.08f, 0.06f, 0.06f, 0.95f)).rectTransform;
            Place(xpBg, new Vector2(0f, 0f), new Vector2(16f, 15f), new Vector2(318f, 7f), new Vector2(0f, 0f));
            petXpFill = Img("XpFill", xpBg, new Color(0.5f, 0.75f, 1f)).rectTransform;
            petXpFill.anchorMin = Vector2.zero; petXpFill.anchorMax = Vector2.one; petXpFill.pivot = new Vector2(0f, 0.5f);
            petXpFill.offsetMin = petXpFill.offsetMax = Vector2.zero;
            petPanel.gameObject.SetActive(false);
        }

        private void UpdatePetPanel(bool show)
        {
            var pet = show && battle != null ? battle.BattlePet : null;
            petPanel.gameObject.SetActive(pet != null && pet.Def != null);
            if (pet == null || pet.Def == null) return;
            var actor = battle.PetActor;
            bool down = actor == null || actor.AI == null || actor.AI.IsDead;
            float hp = down ? 0f : actor.Health.Normalized;
            string col = ColorUtility.ToHtmlStringRGB(RarityInfo.Color(pet.Def.rarity));
            petName.text = down && gm.State == GameState.Playing
                ? $"<color=#{col}>{pet.Name}</color> <size=19><color=#ff8877>выбыл</color></size>"
                : $"<color=#{col}>{pet.Name}</color>";
            petLevel.text = $"ур. {pet.level}";
            petHpFill.anchorMax = new Vector2(Mathf.Clamp01(hp), 1f);
            petHpFill.GetComponent<Image>().color = Color.Lerp(new Color(0.9f, 0.3f, 0.25f), new Color(0.45f, 0.85f, 0.4f), hp);
            petXpFill.anchorMax = new Vector2(pet.XpNormalized, 1f);
        }

        private GameObject Overlay(string name, string title, out Text titleText, float alpha = 0.62f)
        {
            var panel = Img(name, root, new Color(0.02f, 0.015f, 0.03f, alpha)).gameObject;
            Stretch((RectTransform)panel.transform, 0f, 0f, 0f, 0f);
            titleText = Txt("Title", panel.transform, title, 54, TextAnchor.MiddleCenter, UIStyle.TitleColor);
            GameFont.MakeTitle(titleText, 54);
            var to = titleText.GetComponent<Outline>();
            if (to != null) { to.effectDistance = new Vector2(3f, -3f); to.effectColor = new Color(0.12f, 0.05f, 0f, 0.95f); }
            Place(titleText.rectTransform, new Vector2(0.5f, 0.9f), Vector2.zero, new Vector2(1700f, 100f));
            panel.SetActive(false);
            return panel;
        }

        /// <summary>Плашка подсказок в рамке (снизу по центру); размер подстраивается под текст в SetPlate.</summary>
        private static PromptText HintPlate(Transform parent, string text, float y, int size = 22)
        {
            var plate = UIStyle.Panel("HintPlate", parent, FrameKind.Plain, 2f).rectTransform;
            Place(plate, new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(600f, 56f), new Vector2(0.5f, 0f));
            return PlatePrompt(plate, text, size);
        }

        /// <summary>Подсказка с иконками внутри рамки: рамка растёт по содержимому.</summary>
        public static PromptText PlatePrompt(RectTransform plate, string text, int size = 22)
        {
            var v = plate.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(28, 28, 12, 12);
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = v.childForceExpandHeight = false;
            var fit = plate.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var p = PromptText.Create(plate, size, new Color(0.92f, 0.9f, 0.84f));
            DestroyImmediate(p.GetComponent<ContentSizeFitter>());
            SetPlate(p, text);
            return p;
        }

        private static void SetPlate(PromptText p, string text)
        {
            p.Set(text);
            var plate = p.transform.parent.gameObject;
            bool on = !string.IsNullOrEmpty(text);
            if (plate.activeSelf != on) plate.SetActive(on);
        }

        private void BuildSetupPanel()
        {
            setupPanel = Overlay("BattleSetup", "ВЫЗОВ НА ПАРТИЮ", out setupTitle);
            var t = setupPanel.transform;
            var mine = Txt("Mine", t, "ВАША КОЛОДА — выберите до 2 карт", 26, TextAnchor.MiddleLeft, Parchment);
            Place(mine.rectTransform, new Vector2(0f, 0.82f), new Vector2(80f, 0f), new Vector2(900f, 40f), new Vector2(0f, 0.5f));
            setupDeckRow = NewRect("DeckRow", t);
            Place(setupDeckRow, new Vector2(0f, 0.5f), new Vector2(80f, 60f), new Vector2(10f, 10f), new Vector2(0f, 0.5f));
            setupFoeInfo = Txt("Foe", t, "", 26, TextAnchor.MiddleRight, new Color(1f, 0.65f, 0.55f));
            Place(setupFoeInfo.rectTransform, new Vector2(1f, 0.82f), new Vector2(-80f, 0f), new Vector2(900f, 40f), new Vector2(1f, 0.5f));
            setupFoeRow = NewRect("FoeRow", t);
            Place(setupFoeRow, new Vector2(1f, 0.5f), new Vector2(-80f, 60f), new Vector2(10f, 10f), new Vector2(1f, 0.5f));
            setupControllers = Txt("Controllers", t, "", 26, TextAnchor.MiddleCenter, Color.white);
            Place(setupControllers.rectTransform, new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(1700f, 80f));
            setupPet = Txt("Pet", t, "", 26, TextAnchor.MiddleCenter, Color.white);
            Place(setupPet.rectTransform, new Vector2(0.5f, 0.155f), Vector2.zero, new Vector2(1700f, 40f));
            setupHint = HintPlate(t, "{lr} карта    {confirm} взять / убрать    {pet} питомец    {roll} бросить кости и начать", 40f);
        }

        private void BuildLevelPanel()
        {
            levelPanel = Overlay("LevelUp", "НОВЫЙ УРОВЕНЬ!", out levelTitle);
            var t = levelPanel.transform;
            levelCard = MakeCard(t, new Vector2(270f, 390f), false);
            Place(levelCard.rect, new Vector2(0.5f, 0.52f), new Vector2(-430f, 0f), new Vector2(270f, 390f));
            // Окно выбора: три плашки с иконками, выбранная — в золотой рамке со свечением.
            var win = UIStyle.Panel("Choices", t, FrameKind.Bronze).rectTransform;
            Place(win, new Vector2(0.5f, 0.52f), new Vector2(170f, 0f), new Vector2(720f, 400f));
            string[] names = { "УРОН", "СКОРОСТЬ", "ЗДОРОВЬЕ" };
            UIIcon[] icons = { UIIcon.Sword, UIIcon.Boot, UIIcon.Heart };
            for (int i = 0; i < 3; i++)
            {
                var bg = UIStyle.Panel("Opt" + i, win, FrameKind.Plain, 2f);
                Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f - i * 120f), new Vector2(660f, 108f), new Vector2(0.5f, 1f));
                levelOptBg[i] = bg;
                levelOptGlow[i] = UIStyle.Glow(bg.rectTransform, new Color(1f, 0.8f, 0.3f, 0.75f), 20f);
                levelOptGlow[i].gameObject.SetActive(false);
                var icon = UIStyle.Icon("Icon", bg.rectTransform, icons[i], 52f);
                Place(icon.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(44f, 44f), new Vector2(0f, 1f));
                var head = Txt("Head", bg.rectTransform, $"{i + 1}. {names[i]}", 34, TextAnchor.UpperLeft, UIStyle.TitleColor);
                GameFont.MakeTitle(head, 30);
                Stretch(head.rectTransform, 78f, 16f, 20f, 50f);
                levelOptText[i] = Txt("Body", bg.rectTransform, "", 22, TextAnchor.LowerLeft, new Color(0.86f, 0.85f, 0.8f));
                Stretch(levelOptText[i].rectTransform, 24f, 56f, 20f, 16f);
            }
            levelInfo = HintPlate(t, "", 40f);
        }

        private void BuildRewardPanel()
        {
            rewardPanel = Overlay("CardReward", BattleManager.DefaultRewardTitle, out rewardTitle);
            rewardRow = NewRect("Row", rewardPanel.transform);
            Place(rewardRow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            rewardHint = HintPlate(rewardPanel.transform, "{lr} выбор     {confirm} забрать карту", 40f);
        }

        private void BuildDeckPanel()
        {
            deckPanel = Overlay("Deck", "КОЛОДА ОТЦА", out _);
            deckGrid = NewRect("Grid", deckPanel.transform);
            Place(deckGrid, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(10f, 10f));
            deckInfo = HintPlate(deckPanel.transform, "", 30f, 22);
        }

        private void BuildShopPanel()
        {
            shopPanel = Overlay("Shop", "ЛАВКА", out _);
            shopList = NewRect("List", shopPanel.transform);
            Place(shopList, new Vector2(0.5f, 0.8f), Vector2.zero, new Vector2(1100f, 10f), new Vector2(0.5f, 1f));
            shopHint = Txt("Hint", shopPanel.transform, "", 28, TextAnchor.MiddleCenter, Parchment);
            Place(shopHint.rectTransform, new Vector2(0.5f, 0.2f), Vector2.zero, new Vector2(1600f, 50f));
            shopGold = HintPlate(shopPanel.transform, "", 40f);
        }

        // ---------------- Карта ----------------
        private CardView MakeCard(Transform parent, Vector2 size, bool bars)
        {
            var v = new CardView();
            v.frame = UIStyle.Panel("Card", parent, FrameKind.Bronze, 2f);
            v.rect = v.frame.rectTransform;
            v.rect.sizeDelta = size;
            v.glow = UIStyle.Glow(v.rect, new Color(1f, 0.8f, 0.3f, 0.85f), 28f);
            v.glow.gameObject.SetActive(false);
            v.inner = Img("Tint", v.rect, Color.clear);
            Stretch(v.inner.rectTransform, 8f, 8f, 8f, 8f);
            float w = size.x, h = size.y, pad = 12f;
            int titleSize = Mathf.RoundToInt(Mathf.Clamp(w * 0.095f, 18f, 28f));

            v.title = Txt("Title", v.rect, "", titleSize, TextAnchor.UpperLeft, Parchment);
            Place(v.title.rectTransform, new Vector2(0f, 1f), new Vector2(pad + 2f, -11f), new Vector2(w - 84f, titleSize + 10f), new Vector2(0f, 1f));
            v.level = Txt("Level", v.rect, "", Mathf.RoundToInt(Mathf.Clamp(w * 0.08f, 16f, 20f)), TextAnchor.UpperRight, new Color(0.9f, 0.84f, 1f));
            Place(v.level.rectTransform, new Vector2(1f, 1f), new Vector2(-pad - 2f, -13f), new Vector2(80f, 28f), new Vector2(1f, 1f));

            // Иллюстрация: тёмная кромка, подложка цвета класса, квадратный арт обрезан по высоте окна.
            float top = 16f + titleSize + 6f;
            float artH = Mathf.Round(h * (bars ? 0.36f : 0.44f));
            float aw = w - pad * 2f;
            var artFrame = Img("ArtFrame", v.rect, new Color(0.02f, 0.015f, 0.01f, 1f));
            Place(artFrame.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -top + 2f), new Vector2(aw + 4f, artH + 4f), new Vector2(0.5f, 1f));
            v.artBg = Img("ArtBg", artFrame.rectTransform, Color.gray);
            v.artBg.sprite = UIStyle.FadeSprite();
            Stretch(v.artBg.rectTransform, 2f, 2f, 2f, 2f);
            v.artBg.gameObject.AddComponent<RectMask2D>();
            v.art = Img("Art", v.artBg.rectTransform, Color.white);
            Place(v.art.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(aw, aw), new Vector2(0.5f, 1f));
            v.art.preserveAspect = true;
            v.artRaw = NewRect("Live", v.artBg.rectTransform).gameObject.AddComponent<RawImage>();
            v.artRaw.raycastTarget = false;
            Place(v.artRaw.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, aw * 0.02f), new Vector2(aw, aw), new Vector2(0.5f, 1f));
            v.artRaw.enabled = false;
            v.initial = Txt("Initial", v.artBg.rectTransform, "", Mathf.RoundToInt(artH * 0.6f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));
            Stretch(v.initial.rectTransform, 0f, 0f, 0f, 0f);
            v.badge = Txt("Badge", v.artBg.rectTransform, "", 16, TextAnchor.LowerRight, new Color(1f, 0.85f, 0.3f));
            Stretch(v.badge.rectTransform, 4f, 4f, 6f, 4f);

            float y = -top - artH - 10f;
            if (bars)
            {
                var hpBg = Img("HpBg", v.rect, new Color(0.14f, 0.03f, 0.03f, 1f)).rectTransform;
                Place(hpBg, new Vector2(0f, 1f), new Vector2(pad, y), new Vector2(w - pad * 2f, 20f), new Vector2(0f, 1f));
                var hpImg = Img("HpFill", hpBg, new Color(0.85f, 0.18f, 0.15f));
                UIStyle.MakeBar(hpImg);
                v.hpFill = hpImg.rectTransform;
                Stretch(v.hpFill, 0f, 0f, 0f, 0f);
                v.hpText = Txt("HpText", hpBg, "", 15, TextAnchor.MiddleCenter, Color.white);
                Stretch(v.hpText.rectTransform, 0f, 0f, 0f, 0f);
                y -= 26f;
            }
            v.stats = Txt("Stats", v.rect, "", Mathf.RoundToInt(Mathf.Clamp(w * 0.075f, 16f, 19f)), TextAnchor.UpperLeft, new Color(0.9f, 0.88f, 0.82f));
            float statsH = bars ? 40f : h + y - 44f;
            Place(v.stats.rectTransform, new Vector2(0f, 1f), new Vector2(pad + 2f, y), new Vector2(w - pad * 2f - 4f, statsH), new Vector2(0f, 1f));
            // Длинные описания ужимаются по месту, а не залезают на подпись редкости.
            v.stats.resizeTextForBestFit = true;
            v.stats.resizeTextMaxSize = v.stats.fontSize;
            v.stats.resizeTextMinSize = Mathf.Max(14, v.stats.fontSize - 4);
            v.stats.verticalOverflow = VerticalWrapMode.Truncate;
            y -= statsH;
            if (bars)
            {
                var xpBg = Img("XpBg", v.rect, new Color(0.08f, 0.04f, 0.12f, 1f)).rectTransform;
                Place(xpBg, new Vector2(0f, 1f), new Vector2(pad, y - 2f), new Vector2(w - pad * 2f, 7f), new Vector2(0f, 1f));
                var xpImg = Img("XpFill", xpBg, new Color(0.65f, 0.45f, 1f));
                UIStyle.MakeBar(xpImg);
                v.xpFill = xpImg.rectTransform;
                Stretch(v.xpFill, 0f, 0f, 0f, 0f);
                var abBg = Img("AbBg", v.rect, new Color(0.04f, 0.05f, 0.11f, 1f)).rectTransform;
                Place(abBg, new Vector2(0f, 1f), new Vector2(pad, y - 12f), new Vector2(w - pad * 2f, 7f), new Vector2(0f, 1f));
                v.abImage = Img("AbFill", abBg, new Color(0.4f, 0.7f, 1f));
                UIStyle.MakeBar(v.abImage);
                v.abFill = v.abImage.rectTransform;
                Stretch(v.abFill, 0f, 0f, 0f, 0f);
            }
            v.foot = Txt("Foot", v.rect, "", Mathf.RoundToInt(Mathf.Clamp(w * 0.07f, 15f, 18f)), TextAnchor.LowerCenter, new Color(0.9f, 0.9f, 0.94f));
            Place(v.foot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(w - 20f, 40f), new Vector2(0.5f, 0f));

            v.shade = Img("Shade", v.rect, new Color(0.05f, 0.03f, 0.06f, 0.92f));
            Stretch(v.shade.rectTransform, 4f, 4f, 4f, 4f);
            var shadeText = Txt("Text", v.shade.rectTransform, "КАРТА\nБИТА", 26, TextAnchor.MiddleCenter, new Color(0.8f, 0.35f, 0.3f));
            Stretch(shadeText.rectTransform, 0f, 0f, 0f, 0f);
            v.shade.gameObject.SetActive(false);
            return v;
        }

        private static string Initial(ClassDefinition c) => c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName.Substring(0, 1) : "?";

        private static string RarityName(CardRarity r) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(UIStyle.RarityColor(r))}>{UIStyle.RarityLabel(r)}</color>";

        private static void SetKind(CardView v, FrameKind kind)
        {
            if (v.kind == kind) return;
            v.kind = kind;
            UIStyle.SetFrame(v.frame, kind, 2f);
        }

        /// <summary>Арт карты: иллюстрация класса, иначе живая модель (Наследник, Легенда), иначе буква.</summary>
        private void SetArt(CardView v, ClassDefinition cls, Color tint)
        {
            var sp = cls != null ? cls.portrait : null;
            var live = sp == null && cls != null ? PortraitStage.Get(cls.modelPrefab) : null;
            v.art.enabled = sp != null;
            if (sp != null && v.art.sprite != sp) v.art.sprite = sp;
            v.artRaw.enabled = live != null;
            if (live != null)
            {
                live.Touch();
                live.Talk = 0f;
                if (v.artRaw.texture != live.Texture) v.artRaw.texture = live.Texture;
            }
            v.artBg.color = Color.Lerp(tint, new Color(0.05f, 0.04f, 0.05f), 0.5f);
            v.initial.text = sp == null && live == null ? Initial(cls) : "";
        }

        /// <summary>Карта без бойца (колода, подготовка, прокачка): уровень, очки, базовые числа.</summary>
        private void FillStatic(CardView v, HeroCard card, ClassDefinition cls, bool selected, bool cursor, string foot = null)
        {
            cls ??= card?.Class;
            Color tint = cls != null ? cls.color : Color.gray;
            SetArt(v, cls, tint);
            v.title.text = cls != null ? cls.displayName : "?";
            v.level.text = card != null ? $"ур. {card.level}" : "";
            v.badge.text = card != null && card.unspent > 0 ? $"+{card.unspent} очк." : "";
            sb.Clear();
            if (card != null)
            {
                sb.Append($"Урон <color=#FFE08A>{card.Damage:0}</color>  ·  HP <color=#FF9A8A>{card.MaxHealth:0}</color>\n");
                if (v.rect.sizeDelta.x >= 220f) sb.Append($"<color=#D2CABA>прокачка: урон {card.dmgPts} · скор. {card.spdPts} · HP {card.hpPts}</color>\n");
                sb.Append($"<color=#B89CFF>опыт {Mathf.FloorToInt(card.xp)}/{card.XpToNext:0}</color>\n");
            }
            if (cls != null)
            {
                sb.Append($"<color=#8FB8FF>{cls.abilityName}</color>");
                // На маленьких картах описание не влезает читаемым шрифтом — только название умения.
                if (!string.IsNullOrEmpty(cls.abilityDescription) && v.rect.sizeDelta.x >= 220f) sb.Append($": {cls.abilityDescription}");
            }
            v.stats.text = sb.ToString();
            v.foot.text = foot ?? (cls != null ? RarityName(cls.rarity) : "");
            v.shade.gameObject.SetActive(false);
            v.rect.localScale = Vector3.one * (cursor ? 1.08f : 1f);
            SetKind(v, cursor ? FrameKind.Gold : cls != null ? UIStyle.RarityFrame(cls.rarity) : FrameKind.Bronze);
            if (v.glow.gameObject.activeSelf != cursor) v.glow.gameObject.SetActive(cursor);
            v.inner.color = selected ? new Color(1f, 0.78f, 0.3f, 0.1f) : Color.clear;
        }

        /// <summary>Карта бойца на доске: живые HP, урон с учётом кубика и баффов, опыт, перезарядка умения.</summary>
        private void FillLive(CardView v, PlayerController p, BattleModifiers mods)
        {
            if (p == null) return;
            var cls = p.ClassDef;
            Color tint = p.Team == Team.Player ? p.IndexColor : (battle != null && battle.Trainer != null ? battle.Trainer.color : Color.red);
            SetArt(v, cls, cls != null ? cls.color : tint);
            SetKind(v, p.Team == Team.Player ? (cls != null ? UIStyle.RarityFrame(cls.rarity) : FrameKind.Bronze) : FrameKind.Blood);
            v.title.text = cls != null ? cls.displayName : "?";
            v.title.color = Color.Lerp(tint, Color.white, 0.55f);
            var card = p.Card;
            v.level.text = card != null ? $"ур. {card.level}" : "";
            v.badge.text = p.Team == Team.Player && p.Input != null ? (p.Input.IsHuman ? p.Input.DisplayName : "ИИ") : "";
            float hp = p.Health.Current, max = p.Health.Max;
            v.hpFill.anchorMax = new Vector2(max > 0f ? Mathf.Clamp01(hp / max) : 0f, 1f);
            v.hpText.text = $"{Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(max)}";
            float dmg = p.Stats != null ? p.Stats.Damage * p.Stats.BuffDamageMul * mods.damageMul : 0f;
            float aps = p.Stats != null && p.Stats.AttackCooldown > 0f ? 1f / p.Stats.AttackCooldown : 0f;
            v.stats.text = $"Урон <color=#FFE08A>{dmg:0}</color>  ·  {aps:0.0} уд/с";
            v.xpFill.anchorMax = new Vector2(card != null ? card.XpNormalized : 0f, 1f);
            float ready = p.Combat != null ? p.Combat.AbilityReady : 1f;
            v.abFill.anchorMax = new Vector2(ready, 1f);
            v.abImage.color = ready >= 1f ? new Color(0.5f, 0.85f, 1f) : new Color(0.25f, 0.35f, 0.6f);
            v.foot.text = $"d20 = {mods.roll}: {mods.label}";

            // Бита — карта переворачивается и темнеет.
            float target = p.IsDowned ? 1f : 0f;
            v.flip = Mathf.MoveTowards(v.flip, target, Time.unscaledDeltaTime * 3f);
            float angle = v.flip * 180f;
            v.rect.localRotation = Quaternion.Euler(0f, angle, 0f);
            v.shade.gameObject.SetActive(angle > 90f);
            if (angle > 90f) v.shade.rectTransform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        // =====================================================================
        // Обновление
        // =====================================================================
        private void Update()
        {
            if (gm == null || root == null) return;
            if (battle == null) battle = BattleManager.Instance;
            float dt = Time.unscaledDeltaTime;
            var st = gm.State;
            bool inBattle = battle != null && battle.InBattle;
            // Главное меню и катсцены на чердаке — HUD скрыт (выбор легендарной карты в эпилоге — виден).
            bool show = st != GameState.Menu
                        && !(gm.InAttic && (st == GameState.Cutscene || st == GameState.Overworld || st == GameState.Transition));
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            InteractPrompt.Draw((RectTransform)root, gm);

            // Золото.
            goldPunch = Mathf.MoveTowards(goldPunch, 0f, dt * 4f);
            goldText.rectTransform.localScale = Vector3.one * (1f + 0.25f * goldPunch);
            goldCoin.localRotation = Quaternion.Euler(0f, 0f, 45f + goldPunch * 90f);
            if (goldDeltaTimer > 0f)
            {
                goldDeltaTimer -= dt;
                var c = goldDeltaText.color;
                c.a = Mathf.Clamp01(goldDeltaTimer * 2f);
                goldDeltaText.color = c;
                if (goldDeltaTimer <= 0f) pendingDelta = 0;
            }
            if (messageTimer > 0f)
            {
                messageTimer -= dt;
                messageGroup.alpha = Mathf.Clamp01(messageTimer * 2f);
            }

            // Баннер боя.
            bool banner = inBattle && battle.Banner != null && Time.unscaledTime < battle.BannerTime;
            bannerText.gameObject.SetActive(banner);
            if (banner)
            {
                bannerText.text = battle.Banner;
                float left = battle.BannerTime - Time.unscaledTime;
                var c = bannerText.color;
                c.a = Mathf.Clamp01(left * 2.5f);
                bannerText.color = c;
            }

            // Регион / соперник.
            if (inBattle) regionText.text = $"<size=22><color=#D2CABA>Партия против</color></size>\n{battle.Trainer.displayName}" +
                                            (string.IsNullOrEmpty(battle.Trainer.title) ? "" : $" <size=22><color=#D2CABA>· {battle.Trainer.title}</color></size>");
            else if (AtticScene.Instance != null && gm.Hero != null && gm.Hero.gameObject.activeSelf
                     && Vector3.Distance(gm.Hero.transform.position, AtticScene.Instance.transform.position) < 60f)
                regionText.text = "Чердак отцовского дома";
            else regionText.text = gm.Region >= 0 && gm.regionNames != null && gm.Region < gm.regionNames.Length ? gm.regionNames[gm.Region] : "";

            regionStripImg.enabled = !string.IsNullOrEmpty(regionText.text);
            bool menus = st == GameState.BattleSetup || st == GameState.LevelUp || st == GameState.CardReward || st == GameState.Deck || st == GameState.Shop || st == GameState.Journal || st == GameState.Map;
            bagRect.gameObject.SetActive(!menus && (st == GameState.Overworld || st == GameState.Playing || st == GameState.BattleIntro));
            UpdateBag(inBattle);
            UpdateHint(st, inBattle);
            UpdateBattleCards(inBattle && (st == GameState.Playing || st == GameState.BattleIntro || st == GameState.BattleEnd || st == GameState.Cutscene));
            UpdatePetPanel(inBattle && (st == GameState.Playing || st == GameState.BattleEnd));

            UpdateSetup(st == GameState.BattleSetup && inBattle);
            UpdateLevelUp(st == GameState.LevelUp);
            UpdateReward(st == GameState.CardReward);
            UpdateDeck(st == GameState.Deck);
            UpdateShop(st == GameState.Shop && VillageShop.Current != null);
        }

        private void UpdateHint(GameState st, bool inBattle)
        {
            string h = "";
            if (st == GameState.Overworld) h = "{move} идти   {interact} говорить   {deck} колода   {journal} задания   {pause} меню";
            else if (st == GameState.Playing && inBattle) h = "{attack} атака   {ability} умение   {dodge} рывок   {item} сумка";
            hintPrompt.Set(h);
        }

        private void UpdateBag(bool inBattle)
        {
            Inventory inv = null;
            PlayerInputSource input = gm.Hero != null ? gm.Hero.Input : null;
            if (inBattle)
                foreach (var p in gm.Players) if (p != null && p.Input != null && p.Input.IsHuman) { inv = p.Inventory; input = p.Input; break; }
            // Зелья действуют только на героев карт в бою — вне боя сумка приглушена.
            bagGroup.alpha = inBattle ? 1f : 0.6f;
            bagCenter.text = inBattle ? "СУМКА" : "СУМКА\n<size=17><color=#D2CABA>в бою</color></size>";
            bool pad = input != null && input.UsingGamepad;
            if (bagGlyphPad != (pad ? 1 : 0))
            {
                bagGlyphPad = pad ? 1 : 0;
                for (int i = 0; i < Inventory.SlotCount; i++)
                {
                    for (int c = keyPlate[i].childCount - 1; c >= 0; c--) Destroy(keyPlate[i].GetChild(c).gameObject);
                    var g = InputGlyphs.Glyph(keyPlate[i], pad ? new[] { "dpad-u", "dpad-r", "dpad-d", "dpad-l" }[i] : (i + 1).ToString(), 30f);
                    g.anchorMin = g.anchorMax = g.pivot = new Vector2(0.5f, 0.5f);
                    g.anchoredPosition = Vector2.zero;
                }
            }
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                var s = gm.Bag[i];
                bool sel = inv != null && i == inv.Selected;
                var sk = sel ? FrameKind.Gold : FrameKind.Plain;
                if (slotKind[i] != sk) { slotKind[i] = sk; UIStyle.SetFrame(slotBg[i], sk, 1f); }
                slotIcon[i].color = s.IsEmpty ? Color.clear : s.item.color;
                slotLabel[i].text = s.IsEmpty ? "" : s.item.shortName;
                slotCount[i].text = s.IsEmpty || s.count <= 1 ? "" : "x" + s.count;
            }
        }

        private void UpdateBattleCards(bool show)
        {
            playerRow.gameObject.SetActive(show);
            enemyRow.gameObject.SetActive(show);
            mobsText.text = "";
            if (!show) return;

            Sync(playerCards, playerCardOwners, gm.Players, playerRow, new Vector2(240f, 300f));
            for (int i = 0; i < playerCards.Count; i++)
            {
                playerCards[i].rect.anchoredPosition = new Vector2((i - (playerCards.Count - 1) * 0.5f) * 256f, 150f);
                FillLive(playerCards[i], playerCardOwners[i], battle.PlayerMods);
            }
            Sync(enemyCards, enemyCardOwners, battle.EnemyHeroes, enemyRow, new Vector2(210f, 270f));
            for (int i = 0; i < enemyCards.Count; i++)
            {
                enemyCards[i].rect.anchoredPosition = new Vector2(-105f - (enemyCards.Count - 1 - i) * 222f, -135f);
                FillLive(enemyCards[i], enemyCardOwners[i], battle.EnemyMods);
            }
            int mobs = 0;
            foreach (var e in battle.Mobs) if (e != null && !e.IsDead) mobs++;
            if (battle.Mobs.Count > 0) mobsText.text = $"Мобы соперника: {mobs} / {battle.Mobs.Count}";
        }

        private void Sync(List<CardView> views, List<PlayerController> owners, List<PlayerController> source, RectTransform parent, Vector2 size)
        {
            bool same = owners.Count == source.Count;
            for (int i = 0; same && i < source.Count; i++) same = owners[i] == source[i];
            if (same) return;
            foreach (var v in views) Destroy(v.rect.gameObject);
            views.Clear();
            owners.Clear();
            foreach (var p in source)
            {
                var v = MakeCard(parent, size, true);
                Place(v.rect, new Vector2(0.5f, 0.5f), Vector2.zero, size);
                views.Add(v);
                owners.Add(p);
            }
        }

        // ---------------- Подготовка к бою ----------------
        private void UpdateSetup(bool show)
        {
            setupPanel.SetActive(show);
            if (!show) { setupBuiltFor = null; return; }
            var tr = battle.Trainer;
            if (setupBuiltFor != tr || setupCards.Count != gm.Deck.Count)
            {
                setupBuiltFor = tr;
                foreach (var v in setupCards) Destroy(v.rect.gameObject);
                foreach (var v in setupFoes) Destroy(v.rect.gameObject);
                setupCards.Clear();
                setupFoes.Clear();
                float w = gm.Deck.Count > 4 ? 170f : 200f;
                for (int i = 0; i < gm.Deck.Count; i++)
                {
                    var v = MakeCard(setupDeckRow, new Vector2(w, w * 1.45f), false);
                    v.rect.pivot = new Vector2(0f, 0.5f);
                    v.rect.anchorMin = v.rect.anchorMax = new Vector2(0f, 0.5f);
                    v.rect.anchoredPosition = new Vector2((i % 4) * (w + 14f), i < 4 ? 0f : -(w * 1.45f + 14f));
                    setupCards.Add(v);
                }
                var foes = tr.BuildCards();
                for (int i = 0; i < foes.Length; i++)
                {
                    var v = MakeCard(setupFoeRow, new Vector2(170f, 250f), false);
                    v.rect.pivot = new Vector2(1f, 0.5f);
                    v.rect.anchorMin = v.rect.anchorMax = new Vector2(1f, 0.5f);
                    v.rect.anchoredPosition = new Vector2(-(foes.Length - 1 - i) * 182f, 0f);
                    FillStatic(v, foes[i], null, false, false, "<color=#FF9988>соперник</color>");
                    setupFoes.Add(v);
                }
                setupTitle.text = $"ВЫЗОВ: {tr.displayName.ToUpper()}";
                sb.Clear();
                sb.Append(tr.displayName);
                if (!string.IsNullOrEmpty(tr.title)) sb.Append($" · {tr.title}");
                if (tr.mobs != null && tr.mobs.Length > 0)
                {
                    sb.Append("\n<size=20><color=#ddbbaa>+ мобы: ");
                    bool first = true;
                    foreach (var m in tr.mobs)
                    {
                        if (m == null || m.enemy == null) continue;
                        if (!first) sb.Append(", ");
                        sb.Append(m.enemy.displayName).Append(" ×").Append(m.count);
                        if (m.elite) sb.Append(" (элита)");
                        first = false;
                    }
                    sb.Append("</color></size>");
                }
                setupFoeInfo.text = sb.ToString();
            }
            for (int i = 0; i < setupCards.Count; i++)
            {
                int slot = battle.Selected.IndexOf(i);
                string foot = slot >= 0 ? $"<color=#FFD966>В БОЙ · герой {slot + 1}</color>" : null;
                FillStatic(setupCards[i], gm.Deck[i], null, slot >= 0, i == battle.Cursor, foot);
            }
            string first2 = battle.FirstInput != null ? battle.FirstInput.DisplayName : "—";
            string second = battle.SecondInput != null
                ? $"<color=#7CFC7C>{battle.SecondInput.DisplayName}</color> <size=20>(Esc / B на нём — отдать ИИ)</size>"
                : "<color=#D2CABA>ИИ</color> <size=20>(второй контроллер: Enter / A — взять героя)</size>";
            setupControllers.text = $"Герой 1: {first2}     ·     Герой 2: {second}";
            var pet = battle.BattlePet;
            if (gm.Pets.Count == 0) setupPet.text = "<color=#888888>Питомцев пока нет</color>";
            else
            {
                string petLabel = pet != null && pet.Def != null
                    ? $"<color=#{ColorUtility.ToHtmlStringRGB(RarityInfo.Color(pet.Def.rarity))}>{pet.Name}</color> · ур. {pet.level}" +
                      $"  <size=20><color=#D8D2C4>{pet.Def.traitText}</color></size>"
                    : "<color=#D2CABA>без питомца</color>";
                setupPet.text = $"Питомец: {petLabel}";
            }
        }

        // ---------------- Повышение уровня ----------------
        private void UpdateLevelUp(bool show)
        {
            levelPanel.SetActive(show);
            if (!show || battle == null || battle.LevelUpQueue.Count == 0) return;
            var card = battle.LevelUpQueue[0];
            FillStatic(levelCard, card, null, true, false);
            levelTitle.text = $"{card.Name.ToUpper()} — УРОВЕНЬ {card.level}";
            if (card.Class != null && card.Class.weaponFamily == WeaponFamily.Bow && card.level >= PlayerCombat.MagicArrowLevel)
                levelTitle.text += "\n<size=60%><color=#7FD8FF>Магические стрелы: рикошет к ещё "
                                   + PlayerCombat.MagicArrowRicochets + " врагам</color></size>";
            // Превью: значение сейчас → после вложения очка.
            var cls = card.Class;
            float cd = cls != null && cls.attackCooldown > 0f ? cls.attackCooldown : 0.5f;
            const string good = "<color=#74F274>", dim = "<color=#9a968c>";
            string[] body =
            {
                $"+{HeroCard.DamagePerPoint * 100f:0}% урона атак и умений   {good}{card.Damage:0} → {card.Damage + (cls != null ? cls.attackDamage : 10f) * HeroCard.DamagePerPoint:0}</color>   {dim}вложено {card.dmgPts}</color>",
                $"+{HeroCard.SpeedPerPoint * 100f:0}% бега, +{HeroCard.AttackSpeedPerPoint * 100f:0}% скорости атаки   {good}{card.AttackSpeedMul / cd:0.00} → {(card.AttackSpeedMul + HeroCard.AttackSpeedPerPoint) / cd:0.00} уд/с</color>   {dim}вложено {card.spdPts}</color>",
                $"+{HeroCard.HealthPerPoint * 100f:0}% здоровья   {good}{card.MaxHealth:0} → {card.MaxHealth + (cls != null ? cls.maxHealth : 100f) * HeroCard.HealthPerPoint:0}</color>   {dim}вложено {card.hpPts}</color>"
            };
            for (int i = 0; i < 3; i++)
            {
                bool cur = i == battle.StatCursor;
                var kind = cur ? FrameKind.Gold : FrameKind.Plain;
                if (levelOptKind[i] != kind) { levelOptKind[i] = kind; UIStyle.SetFrame(levelOptBg[i], kind, 2f); }
                if (levelOptGlow[i].gameObject.activeSelf != cur) levelOptGlow[i].gameObject.SetActive(cur);
                levelOptBg[i].rectTransform.localScale = Vector3.one * (cur ? 1.03f : 1f);
                levelOptText[i].text = body[i];
            }
            int more = battle.LevelUpQueue.Count - 1;
            SetPlate(levelInfo, $"Очков: {card.unspent}" + (more > 0 ? $"  ·  ещё карт с очками: {more}" : "") +
                                "      {ud} выбор    {confirm} вложить    {pick} сразу");
        }

        // ---------------- Награда босса ----------------
        private Text rewardTitle;

        private void UpdateReward(bool show)
        {
            rewardPanel.SetActive(show);
            if (!show) { rewardBuiltCount = -1; return; }
            if (rewardTitle != null && rewardTitle.text != battle.RewardTitle) rewardTitle.text = battle.RewardTitle;
            var list = battle.RewardChoices;
            if (rewardBuiltCount != list.Count)
            {
                rewardBuiltCount = list.Count;
                foreach (var v in rewardCards) Destroy(v.rect.gameObject);
                rewardCards.Clear();
                for (int i = 0; i < list.Count; i++)
                {
                    var v = MakeCard(rewardRow, new Vector2(300f, 440f), false);
                    Place(v.rect, new Vector2(0.5f, 0.5f), new Vector2((i - (list.Count - 1) * 0.5f) * 350f, 0f), new Vector2(300f, 440f));
                    rewardCards.Add(v);
                }
            }
            for (int i = 0; i < list.Count; i++)
            {
                var cls = list[i];
                FillStatic(rewardCards[i], null, cls, false, i == battle.RewardCursor);
                rewardCards[i].stats.text = $"{cls.description}\n\n<color=#8FB8FF>{cls.abilityName}</color>: {cls.abilityDescription}";
            }
        }

        // ---------------- Колода ----------------
        private void UpdateDeck(bool show)
        {
            deckPanel.SetActive(show);
            if (!show) { deckBuiltCount = -1; return; }
            if (deckBuiltCount != gm.Deck.Count)
            {
                deckBuiltCount = gm.Deck.Count;
                foreach (var v in deckCards) Destroy(v.rect.gameObject);
                deckCards.Clear();
                int n = gm.Deck.Count, perRow = Mathf.Min(5, Mathf.Max(1, n));
                float w = 230f, h = 330f;
                for (int i = 0; i < n; i++)
                {
                    int r = i / perRow, c = i % perRow;
                    int inRow = Mathf.Min(perRow, n - r * perRow);
                    var v = MakeCard(deckGrid, new Vector2(w, h), false);
                    Place(v.rect, new Vector2(0.5f, 0.5f), new Vector2((c - (inRow - 1) * 0.5f) * (w + 18f), -r * (h + 18f) + (n > perRow ? (h + 18f) * 0.5f : 0f)), new Vector2(w, h));
                    deckCards.Add(v);
                }
            }
            for (int i = 0; i < deckCards.Count; i++) FillStatic(deckCards[i], gm.Deck[i], null, false, i == gm.DeckCursor);
            var cur = gm.DeckCursor < gm.Deck.Count ? gm.Deck[gm.DeckCursor] : null;
            string spendKeys = cur != null && cur.unspent > 0 ? "{confirm} вложить очки    " : "";
            SetPlate(deckInfo, $"Карт: {gm.Deck.Count}     {{lr}} листать    {spendKeys}{{deck}} закрыть\n" +
                            "<size=20><color=#D2CABA>Опыт получают только карты, участвовавшие в партии. Новые карты — у торговца и от боссов регионов.</color></size>" +
                            PetsLine());
        }

        private string PetsLine()
        {
            if (gm.Pets.Count == 0) return "";
            sb.Clear();
            sb.Append("\n<size=22>Питомцы: ");
            for (int i = 0; i < gm.Pets.Count; i++)
            {
                var p = gm.Pets[i];
                if (i > 0) sb.Append("  ·  ");
                string col = p.Def != null ? ColorUtility.ToHtmlStringRGB(RarityInfo.Color(p.Def.rarity)) : "ffffff";
                sb.Append($"<color=#{col}>{p.Name}</color> ур. {p.level}");
                if (p.petId == gm.ActivePetId) sb.Append(" <color=#FFD966>(в бой)</color>");
            }
            sb.Append("</size>");
            return sb.ToString();
        }

        // ---------------- Лавка ----------------
        private void UpdateShop(bool show)
        {
            shopPanel.SetActive(show);
            if (!show) { shopBuiltCount = -1; return; }
            var shop = VillageShop.Current;
            if (shopBuiltCount != shop.Offers.Count)
            {
                shopBuiltCount = shop.Offers.Count;
                foreach (var r in shopRows) Destroy(r.gameObject);
                shopRows.Clear();
                shopRowText.Clear();
                for (int i = 0; i < shop.Offers.Count; i++)
                {
                    var bg = UIStyle.Panel("Row" + i, shopList, FrameKind.Plain, 2f);
                    shopRowKind[i % shopRowKind.Length] = FrameKind.Plain;
                    Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -i * 92f), new Vector2(1100f, 84f), new Vector2(0.5f, 1f));
                    var t = Txt("Text", bg.rectTransform, "", 24, TextAnchor.MiddleLeft, Parchment);
                    Stretch(t.rectTransform, 24f, 4f, 24f, 4f);
                    shopRows.Add(bg);
                    shopRowText.Add(t);
                }
            }
            for (int i = 0; i < shop.Offers.Count; i++)
            {
                var o = shop.Offers[i];
                bool cur = i == shop.Cursor;
                bool afford = gm.Gold >= o.price;
                var rk = cur ? FrameKind.Gold : FrameKind.Plain;
                if (shopRowKind[i % shopRowKind.Length] != rk) { shopRowKind[i % shopRowKind.Length] = rk; UIStyle.SetFrame(shopRows[i], rk, 2f); }
                string kind = o.hero != null ? "<color=#7FC8FF>карта героя</color>" : "<color=#9be39b>зелье</color>";
                string price = $"<color=#{(afford ? "FFD966" : "FF7766")}>{o.price} з.</color>";
                shopRowText[i].text = $"<color=#{ColorUtility.ToHtmlStringRGB(o.Color)}>{o.Name}</color>  <size=21>{kind}</size>   " +
                                      $"<size=21><color=#D8D2C4>{o.Description}</color></size>\n{price}";
            }
            shopHint.text = shop.Hint;
            SetPlate(shopGold, $"Золото: <color=#FFD966>{gm.Gold}</color>      {{ud}} выбор    {{confirm}} купить    {{back}} уйти");
        }

        // ---------------- События ----------------
        private void OnGoldChanged(int total, int delta)
        {
            goldText.text = total.ToString();
            goldPunch = 1f;
            pendingDelta += delta;
            goldDeltaText.text = pendingDelta >= 0 ? $"+{pendingDelta}" : pendingDelta.ToString();
            goldDeltaText.color = pendingDelta >= 0 ? GoldColor : new Color(1f, 0.45f, 0.4f);
            goldDeltaTimer = 1.4f;
        }

        private void ShowMessage(string text)
        {
            messageText.text = text;
            float w = Mathf.Clamp(messageText.preferredWidth + 80f, 360f, 1700f);
            messagePanel.sizeDelta = new Vector2(w, 96f);
            messageGroup.alpha = 1f;
            messageTimer = 5f;
        }

        private void OnRegionChanged(int region) { }

        // =====================================================================
        // Утилиты uGUI (используются и другими экранами)
        // =====================================================================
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
            t.fontSize = GameFont.Size(size);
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
