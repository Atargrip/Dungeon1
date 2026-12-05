using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Аукцион яиц на площади деревни: помост, аукционист, толпа. Подойти и нажать Взаимодействие.
    // Торги идут в реальном времени: 3 бота со скрытым лимитом перебивают ставку с задержкой; после каждой ставки
    // таймер молотка начинается заново («Раз!.. Два!.. Продано!»). Меню рисует AuctionUI (GameState.Auction).
    public class AuctionHouse : MonoBehaviour
    {
        public enum Phase { Closed, Intro, Bidding, Sold }

        public class Bidder
        {
            public string name;
            public Color color;
            public int limit;
            public float next;
            public float eagerness;
            public bool passed;
            public CrowdMember who;
        }

        public const float InteractRadius = 3.6f;
        public const float HammerTime = 6f;
        public static AuctionHouse Current { get; private set; }

        [Header("Модели (задаёт сборщик сцены)")]
        public GameObject auctioneerModel;
        public GameObject[] crowdModels;
        [Tooltip("Яйца по редкости: обычное, редкое, легендарное")]
        public GameObject[] eggModels;

        // --- Состояние торгов (читает AuctionUI) ---
        public Phase State { get; private set; } = Phase.Closed;
        public Rarity Lot { get; private set; }
        public int Price { get; private set; }
        public int Step { get; private set; }
        /// <summary>Лидер торгов: null — ставок ещё нет; LeaderIsPlayer — это мы.</summary>
        public Bidder Leader { get; private set; }
        public bool LeaderIsPlayer { get; private set; }
        public bool HasBids => LeaderIsPlayer || Leader != null;
        public float Timer { get; private set; }
        public int Calls { get; private set; }
        public string Hint { get; private set; }
        public bool PlayerWon { get; private set; }
        public readonly List<string> Log = new List<string>();
        public readonly List<Bidder> Bidders = new List<Bidder>();

        public static readonly Color AuctioneerColor = new Color(1f, 0.8f, 0.45f);
        public const string AuctioneerName = "Аукционист Фома";

        private static readonly (string name, Color color)[] BotNames =
        {
            ("Купец Савва", new Color(0.55f, 0.85f, 1f)),
            ("Торговка Фрося", new Color(1f, 0.6f, 0.75f)),
            ("Барин Аркадий", new Color(0.75f, 0.95f, 0.55f)),
        };

        private Transform lectern, lotSpot;
        private CrowdMember auctioneer;
        private readonly List<CrowdMember> crowd = new List<CrowdMember>();
        private GameObject lotEgg;
        private Light lotLight;
        private TextMesh label, sign;
        private float guard, phaseTimer;
        private bool shownLot;
        private Rarity shownRarity;

        private void Start()
        {
            // Помост ставится на землю карты.
            if (Physics.Raycast(transform.position + Vector3.up * 8f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                transform.position = hit.point;
            lectern = transform.Find("Lectern");
            lotSpot = transform.Find("LotSpot");
            if (lotSpot == null) lotSpot = transform;
            if (auctioneerModel != null && lectern != null)
            {
                auctioneer = CrowdMember.Spawn(auctioneerModel, lectern, null, transform);
                SpeakerPortraits.Register(AuctioneerName, auctioneerModel);
                auctioneer.name = "Auctioneer";
            }
            for (int i = 0; i < 8; i++)
            {
                var a = transform.Find("Crowd" + i);
                if (a == null) break;
                var model = crowdModels != null && crowdModels.Length > 0 ? crowdModels[i % crowdModels.Length] : null;
                crowd.Add(CrowdMember.Spawn(model, a, lotSpot, transform));
            }
            label = WorldText.Create(transform, new Vector3(0f, 3f, 3f), "", new Color(1f, 0.85f, 0.4f), 0.55f);
            sign = WorldText.Create(transform, new Vector3(0f, 3.05f, -2.6f), "", Color.white, 0.6f); // на полотнище арки
            lotLight = new GameObject("LotLight").AddComponent<Light>();
            lotLight.transform.SetParent(lotSpot, false);
            lotLight.transform.localPosition = new Vector3(0f, 0.8f, 0.3f);
            lotLight.type = LightType.Point;
            lotLight.range = 3f;
            lotLight.intensity = 0f;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Hero == null) return;
            SyncLot(gm);
            if (gm.State == GameState.Auction && Current == this)
            {
                UpdateAuction(gm);
                return;
            }
            if (gm.State != GameState.Overworld)
            {
                if (label != null) label.gameObject.SetActive(false);
                return;
            }
            bool near = CombatUtil.Flat(gm.Hero.transform.position - (transform.position + transform.forward * 2.5f)).magnitude <= InteractRadius;
            if (label != null)
            {
                label.gameObject.SetActive(near);
                label.text = "Аукцион яиц";
            }
            if (!near || TrainerNPC.Busy || TalkNPC.Busy || (DialogueUI.Instance != null && DialogueUI.Instance.IsModalActive)) return;
            if (StoryDirector.Instance != null && StoryDirector.Instance.IntroRunning) return;
            InteractPrompt.Show(label != null ? label.transform.position + Vector3.up * 0.6f : transform.position + Vector3.up * 3f, "участвовать");
            if (gm.HeroInput != null && gm.HeroInput.InteractPressed) StartCoroutine(Open(gm));
        }

        /// <summary>Яйцо-лот на подставке и вывеска над помостом.</summary>
        private void SyncLot(GameManager gm)
        {
            bool show = (gm.AuctionHasLot && State == Phase.Closed) || State == Phase.Intro || State == Phase.Bidding;
            Rarity r = State == Phase.Closed ? gm.AuctionLot : Lot;
            if (show != shownLot || (show && r != shownRarity))
            {
                if (lotEgg != null) Destroy(lotEgg);
                lotEgg = null;
                shownLot = show;
                shownRarity = r;
                var prefab = EggModel(r);
                if (show && prefab != null)
                {
                    lotEgg = Instantiate(prefab, lotSpot.position, Quaternion.identity, lotSpot);
                    foreach (var c in lotEgg.GetComponentsInChildren<Collider>()) Destroy(c);
                }
                if (lotLight != null)
                {
                    lotLight.color = EggInfo.Color(r);
                    lotLight.intensity = show ? 2.5f : 0f;
                }
            }
            if (lotEgg != null) lotEgg.transform.localRotation = Quaternion.Euler(0f, Time.time * 40f, Mathf.Sin(Time.time * 2f) * 4f);
            if (sign != null)
                sign.text = gm.AuctionHasLot || State != Phase.Closed
                    ? $"Лот: <color=#{ColorUtility.ToHtmlStringRGB(EggInfo.Color(r))}>{EggInfo.Name(r)}</color>"
                    : "<color=#aaaaaa>Новый лот — после победы</color>";
        }

        public GameObject EggModel(Rarity r)
        {
            if (eggModels == null || eggModels.Length == 0) return null;
            int i = r == Rarity.Legendary ? 2 : r == Rarity.Common ? 0 : 1;
            return eggModels[Mathf.Min(i, eggModels.Length - 1)];
        }

        private IEnumerator Open(GameManager gm)
        {
            var ui = DialogueUI.Instance;
            if (!gm.AuctionHasLot)
            {
                if (ui != null) yield return ui.Say(AuctioneerName, AuctioneerColor,
                    new[] { "Лоты на сегодня разобраны! Сыграй партию-другую — к следующей победе привезут новое яйцо." }, 0.8f);
                yield break;
            }
            if (gm.IncubatorFull)
            {
                if (ui != null) yield return ui.Say(AuctioneerName, AuctioneerColor,
                    new[] { "Твой инкубатор полон, Наследник. Сначала вылупи хоть одно яйцо — он тут, рядом с помостом." }, 0.8f);
                yield break;
            }
            Begin(gm);
        }

        private void Begin(GameManager gm)
        {
            Current = this;
            Lot = gm.AuctionLot;
            Price = EggInfo.StartPrice(Lot);
            Step = EggInfo.BidStep(Lot);
            Leader = null;
            LeaderIsPlayer = false;
            PlayerWon = false;
            Calls = 0;
            Log.Clear();
            Hint = "";
            // Боты: скрытый лимит и характер. Чем реже яйцо, тем осторожнее они переплачивают.
            Vector2 k = Lot == Rarity.Legendary ? new Vector2(1.1f, 2.2f) : Lot == Rarity.Common ? new Vector2(1.3f, 3f) : new Vector2(1.2f, 2.6f);
            Bidders.Clear();
            for (int i = 0; i < BotNames.Length; i++)
            {
                int limit = Mathf.RoundToInt(Price * Random.Range(k.x, k.y) / Step) * Step;
                Bidders.Add(new Bidder
                {
                    name = BotNames[i].name, color = BotNames[i].color, limit = Mathf.Max(Price, limit),
                    eagerness = Random.Range(0.35f, 0.8f), who = i < crowd.Count ? crowd[i] : null
                });
            }
            State = Phase.Intro;
            phaseTimer = 2.2f;
            guard = Time.unscaledTime + 0.3f;
            gm.SetState(GameState.Auction);
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetFocusOverride(lotSpot.position - transform.forward * 1.5f, 0.6f);
            AddLog($"<color=#{ColorUtility.ToHtmlStringRGB(AuctioneerColor)}>Фома:</color> {EggInfo.Name(Lot)}! Начальная цена — {Price} золота!");
            if (auctioneer != null) { auctioneer.Hop(0.2f); auctioneer.Say("Лот!", AuctioneerColor); }
            AudioManager.Play(SoundId.UiConfirm);
        }

        private void UpdateAuction(GameManager gm)
        {
            float dt = Time.unscaledDeltaTime;
            switch (State)
            {
                case Phase.Intro:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f)
                    {
                        State = Phase.Bidding;
                        Timer = HammerTime + 3f; // первые ставки — подольше
                        foreach (var b in Bidders) b.next = Time.unscaledTime + Random.Range(1.2f, 3.2f);
                    }
                    break;
                case Phase.Bidding:
                    UpdateBots();
                    UpdatePlayer(gm);
                    if (State != Phase.Bidding) break;
                    Timer -= dt;
                    if (HasBids && Calls == 0 && Timer < 3.6f) Call("Раз!");
                    else if (HasBids && Calls == 1 && Timer < 1.8f) Call("Два!");
                    if (Timer <= 0f)
                    {
                        if (HasBids) Sell(gm);
                        else Timer = HammerTime; // никто не торгуется — ждём
                    }
                    break;
                case Phase.Sold:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f) Close(gm);
                    break;
            }
        }

        public int NextBid(int steps) => HasBids ? Price + Step * steps : Price + Step * (steps - 1);

        private void UpdatePlayer(GameManager gm)
        {
            if (Time.unscaledTime < guard) return;
            var input = gm.HeroInput;
            if (input == null) return;
            int steps = input.ConfirmPressed ? 1 : input.TogglePressed ? 3 : 0;
            if (steps > 0)
            {
                if (LeaderIsPlayer) { Fail("Твоя ставка и так лидирует."); return; }
                int bid = NextBid(steps);
                if (gm.Gold < bid) { Fail($"Не хватает золота: нужно {bid}."); return; }
                PlaceBid(null, bid);
                if (gm.Hero != null) DamageNumbers.Spawn(gm.Hero.transform.position + Vector3.up * 2.6f, $"{bid}!", new Color(1f, 0.85f, 0.3f), 0.9f);
                return;
            }
            if (input.BackPressed || input.InteractPressed)
            {
                if (LeaderIsPlayer) { Fail("Твоя ставка лидирует — дождись молотка!"); return; }
                // Ушёл с торгов: лот достаётся тому, кто лидирует (если ставки были).
                if (Leader != null)
                {
                    AddLog("Ты уходишь с торгов.");
                    Sell(gm);
                }
                else Close(gm);
                AudioManager.Play(SoundId.UiBack);
            }
        }

        private void UpdateBots()
        {
            float now = Time.unscaledTime;
            foreach (var b in Bidders)
            {
                if (b.passed || b == Leader || now < b.next) continue;
                int bid = NextBid(1);
                if (bid > b.limit)
                {
                    b.passed = true;
                    AddLog($"<color=#{ColorUtility.ToHtmlStringRGB(b.color)}>{b.name}:</color> «Пас!»");
                    if (b.who != null) b.who.Say("Пас!", new Color(0.8f, 0.8f, 0.8f));
                    continue;
                }
                // Чем ближе молоток, тем охотнее перебивают («снайперы»).
                float chance = Timer < 2f ? 0.9f : b.eagerness;
                b.next = now + Random.Range(1f, 2.4f);
                if (Random.value < chance) PlaceBid(b, bid);
            }
        }

        private void PlaceBid(Bidder bot, int bid)
        {
            Price = bid;
            Leader = bot;
            LeaderIsPlayer = bot == null;
            Timer = HammerTime;
            Calls = 0;
            Hint = "";
            float now = Time.unscaledTime;
            foreach (var b in Bidders) if (b != bot) b.next = Mathf.Max(b.next, now + Random.Range(1f, 2.2f));
            if (bot != null)
            {
                AddLog($"<color=#{ColorUtility.ToHtmlStringRGB(bot.color)}>{bot.name}:</color> {bid}!");
                if (bot.who != null) { bot.who.Hop(); bot.who.Say($"{bid}!", bot.color); }
                AudioManager.Play(SoundId.Coin, 0.5f, 0.85f);
            }
            else
            {
                AddLog($"<color=#FFD966>Ты:</color> {bid}!");
                AudioManager.Play(SoundId.Coin, 0.8f, 1.1f);
            }
            if (auctioneer != null) auctioneer.Hop(0.12f);
        }

        private void Call(string text)
        {
            Calls++;
            string who = LeaderIsPlayer ? "у тебя" : Leader != null ? $"у {Leader.name}" : "";
            AddLog($"<color=#{ColorUtility.ToHtmlStringRGB(AuctioneerColor)}>Фома:</color> {Price} {who} — {text}");
            if (auctioneer != null) { auctioneer.Hop(0.15f); auctioneer.Say(text, AuctioneerColor); }
            AudioManager.Play(SoundId.Hit, 0.6f, Calls == 1 ? 0.9f : 1.1f);
        }

        private void Sell(GameManager gm)
        {
            State = Phase.Sold;
            phaseTimer = 2.8f;
            PlayerWon = LeaderIsPlayer && gm.TrySpendGold(Price);
            string buyer = PlayerWon ? "тебе" : Leader != null ? Leader.name : "никому";
            AddLog($"<color=#{ColorUtility.ToHtmlStringRGB(AuctioneerColor)}>Фома:</color> Продано! {EggInfo.Name(Lot)} — {buyer} за {Price}!");
            if (auctioneer != null) { auctioneer.Hop(0.3f); auctioneer.Say("Продано!", AuctioneerColor); }
            AudioManager.Play(SoundId.Explosion, 0.35f, 1.6f); // удар молотка
            if (PlayerWon)
            {
                gm.AddEgg(Lot);
                AudioManager.Play(SoundId.Victory, 0.7f);
                foreach (var c in crowd) c.Hop(Random.Range(0.25f, 0.45f));
                Juice.Sparks(lotSpot.position + Vector3.up * 0.4f, EggInfo.Color(Lot), 24, 4f);
                Hint = "Яйцо отправлено в инкубатор рядом с помостом.";
            }
            else
            {
                if (Leader != null && Leader.who != null) Leader.who.Hop(0.45f);
                Hint = "В следующий раз повезёт! Новый лот — после победы.";
            }
            gm.CloseAuctionLot();
            gm.Save();
        }

        private void Close(GameManager gm)
        {
            State = Phase.Closed;
            Current = null;
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetFocusOverride(null);
            gm.SetState(GameState.Overworld);
            gm.Save();
        }

        private void Fail(string text)
        {
            Hint = text;
            AudioManager.Play(SoundId.UiBack);
        }

        private void AddLog(string line)
        {
            Log.Add(line);
            while (Log.Count > 7) Log.RemoveAt(0);
        }
    }
}
