using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // Окна аукциона (GameState.Auction) и инкубатора (GameState.Incubator). Панель справа — чтобы было видно помост и толпу.
    public class MarketUI : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.04f, 0.035f, 0.05f, 0.93f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        private static readonly Color Parchment = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Dim = new Color(0.6f, 0.58f, 0.52f);

        private RectTransform auctionPanel, incubatorPanel, timerFill;
        private Text aTitle, aLot, aPrice, aLeader, aCall, aLog, aHint, aBots;
        private PromptText aKeys, iKeys;
        private Image eggIcon, eggTop, timerImg;
        private Text iTitle, iHint;
        private readonly Image[] iRow = new Image[EggInfo.IncubatorSlots];
        private readonly Text[] iRowText = new Text[EggInfo.IncubatorSlots];
        private readonly Image[] iRowBar = new Image[EggInfo.IncubatorSlots];

        private void Start()
        {
            var cgo = new GameObject("Market Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            BuildAuction(cgo.transform);
            BuildIncubator(cgo.transform);
        }

        private static RectTransform Panel(string name, Transform parent, Vector2 size)
        {
            var p = UIStyle.Panel(name, parent, FrameKind.Bronze).rectTransform;
            HUD.Place(p, new Vector2(1f, 0.5f), new Vector2(-40f, 30f), size, new Vector2(1f, 0.5f));
            var top = HUD.Img("Stripe", p, Color.clear).rectTransform;
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = new Vector2(1f, 1f);
            top.pivot = new Vector2(0.5f, 1f);
            top.sizeDelta = new Vector2(0f, 4f);
            top.anchoredPosition = Vector2.zero;
            p.gameObject.SetActive(false);
            return p;
        }

        private static PromptText Keys(RectTransform parent, Vector2 pos)
        {
            var p = PromptText.Create(parent, 21, Dim, TextAnchor.UpperLeft);
            HUD.Place(p.Rect, new Vector2(0f, 1f), pos, new Vector2(10f, 10f), new Vector2(0f, 1f));
            return p;
        }

        private static Text T(string name, RectTransform parent, int size, TextAnchor a, Color c, Vector2 pos, Vector2 sz)
        {
            var t = HUD.Txt(name, parent, "", size, a, c);
            HUD.Place(t.rectTransform, new Vector2(0f, 1f), pos, sz, new Vector2(0f, 1f));
            return t;
        }

        private void BuildAuction(Transform root)
        {
            auctionPanel = Panel("Auction", root, new Vector2(640f, 760f));
            aTitle = T("Title", auctionPanel, 34, TextAnchor.UpperLeft, Gold, new Vector2(30f, -20f), new Vector2(580f, 46f));
            aTitle.text = "АУКЦИОН ЯИЦ";
            var iconBg = UIStyle.Panel("EggBg", auctionPanel, FrameKind.Plain, 2f).rectTransform;
            HUD.Place(iconBg, new Vector2(0f, 1f), new Vector2(30f, -80f), new Vector2(110f, 130f), new Vector2(0f, 1f));
            eggIcon = HUD.Img("Egg", iconBg, Color.white);
            eggIcon.rectTransform.sizeDelta = new Vector2(62f, 70f);
            eggIcon.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            eggTop = HUD.Img("EggTop", iconBg, Color.white);
            eggTop.rectTransform.sizeDelta = new Vector2(40f, 22f);
            eggTop.rectTransform.anchoredPosition = new Vector2(0f, 35f);
            aLot = T("Lot", auctionPanel, 24, TextAnchor.UpperLeft, Parchment, new Vector2(160f, -80f), new Vector2(450f, 130f));
            aPrice = T("Price", auctionPanel, 52, TextAnchor.MiddleLeft, Gold, new Vector2(30f, -222f), new Vector2(580f, 64f));
            aLeader = T("Leader", auctionPanel, 24, TextAnchor.UpperLeft, Parchment, new Vector2(30f, -290f), new Vector2(580f, 34f));
            var tb = HUD.Img("TimerBg", auctionPanel, new Color(0.1f, 0.08f, 0.06f, 1f)).rectTransform;
            HUD.Place(tb, new Vector2(0f, 1f), new Vector2(30f, -332f), new Vector2(580f, 14f), new Vector2(0f, 1f));
            timerImg = HUD.Img("TimerFill", tb, Gold);
            timerFill = timerImg.rectTransform;
            timerFill.anchorMin = Vector2.zero; timerFill.anchorMax = Vector2.one; timerFill.pivot = new Vector2(0f, 0.5f);
            timerFill.offsetMin = timerFill.offsetMax = Vector2.zero;
            aCall = T("Call", auctionPanel, 30, TextAnchor.UpperRight, new Color(1f, 0.6f, 0.4f), new Vector2(30f, -350f), new Vector2(580f, 40f));
            aBots = T("Bots", auctionPanel, 19, TextAnchor.UpperLeft, Dim, new Vector2(30f, -356f), new Vector2(420f, 40f));
            aLog = T("Log", auctionPanel, 21, TextAnchor.UpperLeft, Parchment, new Vector2(30f, -400f), new Vector2(580f, 220f));
            aHint = T("Hint", auctionPanel, 21, TextAnchor.UpperLeft, new Color(1f, 0.75f, 0.5f), new Vector2(30f, -626f), new Vector2(580f, 54f));
            aKeys = Keys(auctionPanel, new Vector2(30f, -680f));
        }

        private void BuildIncubator(Transform root)
        {
            incubatorPanel = Panel("Incubator", root, new Vector2(640f, 560f));
            iTitle = T("Title", incubatorPanel, 34, TextAnchor.UpperLeft, Gold, new Vector2(30f, -20f), new Vector2(580f, 46f));
            iTitle.text = "ИНКУБАТОР";
            for (int i = 0; i < iRow.Length; i++)
            {
                iRow[i] = UIStyle.Panel("Row" + i, incubatorPanel, FrameKind.Plain, 2f);
                HUD.Place(iRow[i].rectTransform, new Vector2(0f, 1f), new Vector2(24f, -84f - i * 120f), new Vector2(592f, 108f), new Vector2(0f, 1f));
                iRowText[i] = HUD.Txt("Text", iRow[i].rectTransform, "", 22, TextAnchor.UpperLeft, Parchment);
                HUD.Stretch(iRowText[i].rectTransform, 16f, 10f, 12f, 26f);
                var bg = HUD.Img("BarBg", iRow[i].rectTransform, new Color(0.1f, 0.08f, 0.06f, 1f)).rectTransform;
                HUD.Place(bg, new Vector2(0f, 0f), new Vector2(16f, 10f), new Vector2(560f, 10f), new Vector2(0f, 0f));
                iRowBar[i] = HUD.Img("Bar", bg, Gold);
                var r = iRowBar[i].rectTransform;
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0f, 0.5f);
                r.offsetMin = r.offsetMax = Vector2.zero;
            }
            iHint = T("Hint", incubatorPanel, 21, TextAnchor.UpperLeft, new Color(1f, 0.75f, 0.5f), new Vector2(30f, -448f), new Vector2(580f, 50f));
            iKeys = Keys(incubatorPanel, new Vector2(30f, -496f));
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || auctionPanel == null) return;
            var a = AuctionHouse.Current;
            bool showA = gm.State == GameState.Auction && a != null;
            auctionPanel.gameObject.SetActive(showA);
            if (showA) UpdateAuction(gm, a);
            var inc = IncubatorStation.Current;
            bool showI = gm.State == GameState.Incubator && inc != null;
            incubatorPanel.gameObject.SetActive(showI);
            if (showI) UpdateIncubator(gm, inc);
        }

        private void UpdateAuction(GameManager gm, AuctionHouse a)
        {
            Color ec = EggInfo.Color(a.Lot);
            eggIcon.color = ec;
            eggTop.color = ec;
            aLot.text = $"<color=#{ColorUtility.ToHtmlStringRGB(ec)}>{EggInfo.Name(a.Lot)}</color>\n" +
                        $"<size=19>Вылупится: {EggInfo.PoolText(gm, a.Lot)}\nЗреет побед: {EggInfo.Wins(a.Lot)}  ·  шаг ставки {a.Step}</size>";
            aPrice.text = a.HasBids ? $"{a.Price} <size=26>золота</size>" : $"от {a.Price} <size=26>золота</size>";
            aLeader.text = a.LeaderIsPlayer ? "Лидирует: <color=#7CFC7C>ты</color>"
                : a.Leader != null ? $"Лидирует: <color=#{ColorUtility.ToHtmlStringRGB(a.Leader.color)}>{a.Leader.name}</color>"
                : "<color=#aaaaaa>Ставок пока нет</color>";
            bool bidding = a.State == AuctionHouse.Phase.Bidding;
            float k = bidding ? Mathf.Clamp01(a.Timer / AuctionHouse.HammerTime) : a.State == AuctionHouse.Phase.Sold ? 0f : 1f;
            timerFill.anchorMax = new Vector2(k, 1f);
            timerImg.color = Color.Lerp(new Color(1f, 0.35f, 0.25f), Gold, k);
            aCall.text = a.State == AuctionHouse.Phase.Sold ? "ПРОДАНО!" : a.Calls == 1 ? "Раз!" : a.Calls >= 2 ? "Два!" : "";
            int active = 0;
            foreach (var b in a.Bidders) if (!b.passed) active++;
            aBots.text = $"В торгах: {active} из {a.Bidders.Count}";
            aLog.text = string.Join("\n", a.Log);
            aHint.text = a.State == AuctionHouse.Phase.Sold
                ? (a.PlayerWon ? "<color=#7CFC7C>Яйцо твоё!</color> " : "") + a.Hint
                : a.Hint;
            aKeys.Set(bidding
                ? $"Твоё золото: <color=#FFD966>{gm.Gold}</color>\n{{confirm}} ставка {a.NextBid(1)}   {{deck}} {a.NextBid(3)}   {{back}} уйти"
                : a.State == AuctionHouse.Phase.Intro ? "Аукционист представляет лот..." : "");
        }

        private void UpdateIncubator(GameManager gm, IncubatorStation inc)
        {
            for (int i = 0; i < iRow.Length; i++)
            {
                var e = i < gm.Eggs.Count ? gm.Eggs[i] : null;
                bool sel = e != null && i == inc.Cursor;
                var rk = sel ? FrameKind.Gold : FrameKind.Plain;
                if (iRow[i].sprite != UIStyle.FrameSprite(rk)) UIStyle.SetFrame(iRow[i], rk, 2f);
                if (e == null)
                {
                    iRowText[i].text = "<color=#777777>Пустое гнездо</color>";
                    iRowBar[i].rectTransform.anchorMax = new Vector2(0f, 1f);
                    continue;
                }
                string col = ColorUtility.ToHtmlStringRGB(EggInfo.Color(e.rarity));
                string state = e.Ready ? "<color=#7CFC7C>ГОТОВО — вылупить!</color>"
                    : $"ещё побед: {e.winsLeft}  ·  <size=19>ускорить: {EggInfo.SpeedCost(e.rarity)} золота</size>";
                iRowText[i].text = $"<color=#{col}>{EggInfo.Name(e.rarity)}</color>  {state}\n<size=18><color=#aaaaaa>{EggInfo.PoolText(gm, e.rarity)}</color></size>";
                float total = Mathf.Max(1, e.winsTotal);
                iRowBar[i].rectTransform.anchorMax = new Vector2(Mathf.Clamp01(1f - e.winsLeft / total), 1f);
                iRowBar[i].color = e.Ready ? new Color(0.45f, 0.9f, 0.4f) : Gold;
            }
            iHint.text = inc.Hint;
            iKeys.Set($"Твоё золото: <color=#FFD966>{gm.Gold}</color>\n{{ud}} гнездо   {{confirm}} вылупить / ускорить   {{back}} закрыть");
        }
    }
}
