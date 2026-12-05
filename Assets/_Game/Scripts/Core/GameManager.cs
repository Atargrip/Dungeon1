using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace DungeonJam
{
    public enum GameState { Overworld, BattleSetup, BattleIntro, Playing, BattleEnd, LevelUp, CardReward, Shop, Deck, Cutscene, Transition, Journal, Auction, Incubator, Map, Menu, Pause }

    // Центр игры: мир (деревня, луг, лес), ГГ, колода карт, сумка зелий, золото, побеждённые NPC, сохранение.
    // Бой целиком ведёт BattleManager на этом же объекте; State == Playing означает «идёт бой на доске».
    // Start раньше остальных: сохранение загружено и мир построен до того, как HUD и сюжет читают состояние.
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(BattleManager))]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        /// <summary>Главное меню выбрало «Продолжить» — загрузить сохранение.</summary>
        public static bool ContinueRequested;
        /// <summary>Запуск игры начинается с главного меню на чердаке.</summary>
        public static bool MenuRequested = true;
        /// <summary>«Новая игра» поверх старого сейва: сцена перезагружена, пролог сразу идёт из люка (без меню).</summary>
        public static bool HatchIntroRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ContinueRequested = false;
            MenuRequested = true;
            HatchIntroRequested = false;
        }

        public enum AtticStartMode { None, Menu, HatchIntro }
        /// <summary>Как сцена началась: обычная игра, меню на чердаке или пролог из люка.</summary>
        public AtticStartMode AtticStart { get; private set; }
        /// <summary>Куда вернуть героя при «Продолжить» (точка из сейва или старт карты).</summary>
        public Vector3 SavedStart { get; private set; }
        public const float MenuZoom = 0.62f;

        public static readonly Color[] PlayerColors =
        {
            new Color(0.35f, 0.75f, 1f), new Color(0.4f, 1f, 0.5f), new Color(1f, 0.85f, 0.3f), new Color(1f, 0.45f, 0.8f)
        };

        [Header("Данные")]
        public DungeonTheme theme;
        [Tooltip("Все карты героев в игре (стартовые, магазинные, легендарные)")]
        public ClassDefinition[] classes;
        [Tooltip("Карты, которые ГГ унаследовал от отца")]
        public ClassDefinition[] starterCards;
        [Tooltip("Класс ГГ в мире (модель, скорость ходьбы); не сражается")]
        public ClassDefinition heroClass;
        [Tooltip("Все питомцы в игре (вылупляются из яиц)")]
        public PetDefinition[] pets;
        public Light mainLight;

        [Header("Мир")]
        [Tooltip("Мир: OverworldBuilder (текстовая карта) или DioramaWorld (карта-диорама)")]
        public WorldProvider world;
        [Tooltip("Атмосфера регионов: 0 — деревня, 1 — луг, 2 — лес (не нужна, если мир сам меняет атмосферу)")]
        public LevelDefinition[] regionAtmosphere;
        public string[] regionNames = { "Деревня Тихий Ручей", "Медовый луг", "Шепчущий лес" };
        [Tooltip("NPC-игроки. Индекс = цифра на карте мира")]
        public TrainerDefinition[] trainers;

        [Header("Старт")]
        public int startGold = 40;
        public ItemDefinition[] startPotions;

        [Header("Настройки")]
        public float maxPlayerSpread = 14f;

        public GameState State { get; private set; } = GameState.Transition;
        public int Gold { get; private set; }
        public readonly List<HeroCard> Deck = new List<HeroCard>();
        /// <summary>Питомцы игрока (по одному каждого вида).</summary>
        public readonly List<PetInstance> Pets = new List<PetInstance>();
        /// <summary>Питомец, которого берём в бой (petId; пусто — без питомца).</summary>
        public string ActivePetId { get; set; }
        /// <summary>Яйца в инкубаторе (не больше EggInfo.IncubatorSlots).</summary>
        public readonly List<EggInstance> Eggs = new List<EggInstance>();
        /// <summary>На аукционе выставлен лот (яйцо редкости AuctionLot). Новый лот — после победы.</summary>
        public bool AuctionHasLot { get; set; } = true;
        public Rarity AuctionLot { get; set; } = Rarity.Common;
        public int AuctionCooldown { get; set; }
        public int EggsBought { get; set; }
        public int EggsHatched { get; set; }
        public readonly Inventory.Slot[] Bag = Inventory.NewSlots();
        public readonly HashSet<string> Defeated = new HashSet<string>();
        /// <summary>Открытые сундуки на карте мира (id сундука).</summary>
        public readonly HashSet<string> OpenedChests = new HashSet<string>();
        /// <summary>Управляемые сейчас герои: в мире — ГГ, в бою — карты игрока на доске.</summary>
        public readonly List<PlayerController> Players = new List<PlayerController>();
        public PlayerController Hero { get; private set; }
        public PlayerInputSource HeroInput { get; private set; }
        public int Region { get; private set; } = -1;
        /// <summary>Открытые на карте мира регионы (бит на регион, деревня — всегда).</summary>
        public int RevealedRegions { get; private set; } = 1;
        public bool IsRevealed(int region) => region >= 0 && (RevealedRegions & (1 << region)) != 0;
        public event System.Action<int> RegionRevealed;
        public bool IntroDone { get; set; }
        public bool IsNewGame { get; private set; }
        public Vector3 FallbackFocus => focusOverride ?? (Hero != null ? Hero.transform.position : Vector3.zero);

        public event System.Action<int, int> GoldChanged;   // (итого, изменение)
        public event System.Action StateChanged;
        public event System.Action<string> Message;
        public event System.Action DeckChanged;
        public event System.Action PetsChanged;
        public event System.Action EggsChanged;
        public event System.Action<int> RegionChanged;

        private Vector3? focusOverride;
        private GameState stateBeforeCutscene;
        private bool cutsceneActive;
        private float regionTimer;
        private BattleManager battle;
        private static GameManager lookup;

        private void Awake()
        {
            Instance = this;
            lookup = this;
            Time.timeScale = 1f;
            battle = GetComponent<BattleManager>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static ClassDefinition FindClass(string id)
        {
            var gm = Instance != null ? Instance : lookup;
            if (gm == null || gm.classes == null || string.IsNullOrEmpty(id)) return null;
            foreach (var c in gm.classes) if (c != null && c.name == id) return c;
            return null;
        }

        public static PetDefinition FindPet(string id)
        {
            var gm = Instance != null ? Instance : lookup;
            if (gm == null || gm.pets == null || string.IsNullOrEmpty(id)) return null;
            foreach (var p in gm.pets) if (p != null && p.name == id) return p;
            return null;
        }

        private void Start()
        {
            if (theme == null || world == null || heroClass == null)
            {
                Debug.LogError("[GameManager] Не заданы theme / world / heroClass. Запустите Tools > Dungeon > Build Template.");
                enabled = false;
                return;
            }
            world.Build();
            HeroInput = new AnyInput();

            var attic = AtticScene.Instance;
            AtticStart = attic == null ? AtticStartMode.None
                : HatchIntroRequested ? AtticStartMode.HatchIntro
                : MenuRequested ? AtticStartMode.Menu : AtticStartMode.None;
            MenuRequested = HatchIntroRequested = false;
            // Меню загружает сейв сразу: «Продолжить» — только подъём из люка и перенос на карту.
            var data = AtticStart == AtticStartMode.Menu || ContinueRequested ? SaveSystem.Load() : null;
            if (AtticStart == AtticStartMode.HatchIntro) data = null;
            ContinueRequested = false;
            IsNewGame = data == null;
            if (data != null) ApplySave(data);
            else NewGame();
            GoldChanged?.Invoke(Gold, 0); // HUD мог успеть показать 0 до загрузки

            // Позиция из сохранения — только если оно сделано на этой же карте.
            string scene = SceneManager.GetActiveScene().name;
            bool samePlace = data != null && data.hasPosition && (string.IsNullOrEmpty(data.scene) ? scene == "World" : data.scene == scene)
                && data.mapLayout == world.LayoutVersion; // карту перестроили — старая точка может оказаться в пустоте
            Vector3 start = samePlace ? data.position : world.HeroStart;
            SavedStart = start;
            if (AtticStart != AtticStartMode.None)
            {
                // Наследник ждёт внизу шахты люка; солнечный чердак в кадре меню.
                SpawnHero(attic.HatchBottom);
                Hero.SetScripted(true);
                Hero.transform.position = attic.HatchBottom;
                Hero.InputLocked = true;
                world.OnHeroSpawned(Hero);
                world.RefreshGates(this);
                world.SetOverworldActive(false); // атмосфера, звуки и живность карты спят, пока мы на чердаке
                attic.ResetChest();
                attic.ResetHatch();
                attic.SetSunny(true);
                if (IsoCameraRig.Instance != null)
                {
                    IsoCameraRig.Instance.SetFocusOverride(attic.MenuFocus, MenuZoom);
                    IsoCameraRig.Instance.Snap();
                }
                SetState(AtticStart == AtticStartMode.Menu ? GameState.Menu : GameState.Transition);
                return;
            }
            SpawnHero(start);
            world.OnHeroSpawned(Hero);
            world.RefreshGates(this);
            RefreshRegionAtmosphere(true);
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.Snap();
            SetState(GameState.Overworld);
        }

        private void NewGame()
        {
            Deck.Clear();
            if (starterCards != null) foreach (var c in starterCards) if (c != null) Deck.Add(HeroCard.Create(c));
            Gold = startGold;
            foreach (var s in Bag) { s.item = null; s.count = 0; }
            if (startPotions != null) foreach (var p in startPotions) AddToBag(p);
            Defeated.Clear();
            OpenedChests.Clear();
            Pets.Clear();
            ActivePetId = "";
            Eggs.Clear();
            AuctionHasLot = true;
            AuctionLot = Rarity.Common;
            AuctionCooldown = 0;
            EggsBought = EggsHatched = 0;
            IntroDone = false;
            RevealedRegions = 1;
            if (QuestManager.Instance != null) QuestManager.Instance.ResetAll();
        }

        private void SpawnHero(Vector3 pos)
        {
            Hero = Instantiate(theme.playerPrefab, pos + Vector3.up * 0.1f, Quaternion.Euler(0f, 45f, 0f));
            Hero.Init(0, HeroInput, heroClass, new Color(1f, 0.85f, 0.4f));
            Hero.name = "Hero";
            Hero.Health.Targetable = false;
            Hero.Health.Invulnerable = true;
            Players.Clear();
            Players.Add(Hero);
        }

        /// <summary>Спрятать ГГ на время боя (герои-карты на доске) и вернуть на место после.</summary>
        public void SetHeroActive(bool active, Vector3? pos = null)
        {
            if (Hero == null) return;
            if (active)
            {
                Hero.gameObject.SetActive(true);
                if (pos.HasValue) Hero.Teleport(pos.Value);
                Players.Clear();
                Players.Add(Hero);
            }
            else
            {
                Players.Remove(Hero);
                Hero.gameObject.SetActive(false);
            }
            if (world != null) world.SetOverworldActive(active);
        }

        public void SetFocus(Vector3 p) => focusOverride = p;
        public void ClearFocus() => focusOverride = null;

        private void Update()
        {
            switch (State)
            {
                case GameState.Overworld: UpdateOverworld(); break;
                case GameState.Deck: UpdateDeck(); break;
                case GameState.Journal: UpdateJournal(); break;
                case GameState.Map: UpdateMap(); break;
            }
        }

        // ---------------- Мир ----------------
        private void UpdateOverworld()
        {
            regionTimer -= Time.deltaTime;
            if (regionTimer <= 0f)
            {
                regionTimer = 0.4f;
                RefreshRegionAtmosphere(false);
            }
            if (HeroInput != null && HeroInput.TogglePressed && !DialogueUIBusy)
            {
                deckCursor = 0;
                SetState(GameState.Deck);
                QuestManager.NotifyAction("deck");
                AudioManager.Play(SoundId.UiConfirm);
            }
            else if (HeroInput != null && HeroInput.JournalPressed && !DialogueUIBusy && QuestManager.Instance != null)
            {
                SetState(GameState.Journal);
                QuestManager.NotifyAction("journal");
                AudioManager.Play(SoundId.UiConfirm);
            }
            else if (HeroInput != null && HeroInput.MapPressed && !DialogueUIBusy && WorldMapUI.Instance != null)
            {
                SetState(GameState.Map);
                QuestManager.NotifyAction("map");
                AudioManager.Play(SoundId.UiConfirm);
            }
        }

        // ---------------- Карта мира ----------------
        private void UpdateMap()
        {
            var input = HeroInput;
            if (input == null) { SetState(GameState.Overworld); return; }
            if (input.MapPressed || input.BackPressed || input.TogglePressed)
            {
                AudioManager.Play(SoundId.UiBack);
                SetState(GameState.Overworld);
            }
        }

        /// <summary>Открыть регион на карте мира (вход в него или победы в нём).</summary>
        public void RevealRegion(int region, bool announce)
        {
            if (region < 0 || region > 30 || IsRevealed(region)) return;
            RevealedRegions |= 1 << region;
            if (announce)
            {
                string n = regionNames != null && region < regionNames.Length ? regionNames[region] : "";
                ShowMessage($"Открыт регион на карте: {n}");
                AudioManager.Play(SoundId.Perk, 0.6f, 1.15f);
            }
            RegionRevealed?.Invoke(region);
        }

        // Старые сохранения: регионы, где уже есть победы или стражи позади, считаются открытыми.
        private void RevealFromProgress()
        {
            RevealedRegions |= 1;
            if (trainers == null) return;
            foreach (var t in trainers)
                if (t != null && IsDefeated(t)) RevealedRegions |= 1 << t.region;
        }

        // ---------------- Журнал заданий ----------------
        private void UpdateJournal()
        {
            var input = HeroInput;
            if (input == null) { SetState(GameState.Overworld); return; }
            if (input.JournalPressed || input.BackPressed || input.TogglePressed)
            {
                AudioManager.Play(SoundId.UiBack);
                SetState(GameState.Overworld);
            }
        }

        private static bool DialogueUIBusy => DialogueUI.Instance != null && DialogueUI.Instance.IsModalActive;

        public void RefreshRegionAtmosphere(bool force)
        {
            if (Hero == null || world == null) return;
            int r = world.RegionAt(Hero.transform.position);
            if (r == Region && !force) return;
            bool changed = r != Region;
            Region = r;
            if (!world.HandlesAtmosphere && regionAtmosphere != null && r >= 0 && r < regionAtmosphere.Length && regionAtmosphere[r] != null)
                ApplyAtmosphere(regionAtmosphere[r]);
            if (changed)
            {
                if (!force && regionNames != null && r < regionNames.Length) Message?.Invoke(regionNames[r]);
                if (r >= 0 && !IsRevealed(r) && !InAttic) RevealRegion(r, !force);
                RegionChanged?.Invoke(r);
            }
        }

        // ---------------- Колода ----------------
        private int deckCursor;
        public int DeckCursor => deckCursor;

        private void UpdateDeck()
        {
            var input = HeroInput;
            if (input == null || Deck.Count == 0) { SetState(GameState.Overworld); return; }
            int h = input.MenuHorizontal + input.MenuVertical;
            if (h != 0)
            {
                deckCursor = (deckCursor + h + Deck.Count) % Deck.Count;
                AudioManager.Play(SoundId.UiMove);
                DeckChanged?.Invoke();
            }
            if (input.ConfirmPressed && Deck[deckCursor].unspent > 0)
            {
                StartCoroutine(battle.LevelUpRoutine());
                return;
            }
            if (input.TogglePressed || input.BackPressed)
            {
                AudioManager.Play(SoundId.UiBack);
                SetState(GameState.Overworld);
            }
        }

        public bool HasCard(ClassDefinition c)
        {
            foreach (var card in Deck) if (card.Class == c) return true;
            return false;
        }

        public PetInstance GetPet(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var p in Pets) if (p.petId == id) return p;
            return null;
        }

        public PetInstance ActivePet => GetPet(ActivePetId);

        /// <summary>Новый питомец. Если такой уже есть — дубль превращается в опыт ему. Возвращает true, если питомец новый.</summary>
        public bool AddPet(PetDefinition def, out PetInstance pet, out int levels)
        {
            levels = 0;
            pet = def != null ? GetPet(def.name) : null;
            if (def == null) return false;
            if (pet != null)
            {
                levels = pet.AddXp(PetInstance.DuplicateXp(def));
                PetsChanged?.Invoke();
                return false;
            }
            pet = PetInstance.Create(def);
            Pets.Add(pet);
            if (string.IsNullOrEmpty(ActivePetId)) ActivePetId = def.name;
            PetsChanged?.Invoke();
            return true;
        }

        // ---------------- Яйца, инкубатор, аукцион ----------------
        public bool IncubatorFull => Eggs.Count >= EggInfo.IncubatorSlots;

        /// <summary>Купленное на аукционе яйцо — в инкубатор.</summary>
        public void AddEgg(Rarity r)
        {
            Eggs.Add(EggInstance.Create(r));
            EggsBought++;
            EggsChanged?.Invoke();
            if (QuestManager.Instance != null) QuestManager.Instance.Notify();
        }

        /// <summary>Лот ушёл (купили мы или бот): следующий появится после победы.</summary>
        public void CloseAuctionLot()
        {
            AuctionHasLot = false;
            AuctionCooldown = 1;
        }

        /// <summary>Новый лот: чем больше регионов пройдено, тем чаще редкие и легендарные яйца.</summary>
        public void RollAuctionLot()
        {
            int cleared = 0;
            for (int i = 0; i < 4; i++) if (IsRegionCleared(i)) cleared++;
            float legendary = 0.04f + 0.03f * cleared, rare = 0.22f + 0.06f * cleared;
            float r = Random.value;
            AuctionLot = r < legendary ? Rarity.Legendary : r < legendary + rare ? Rarity.Rare : Rarity.Common;
            AuctionHasLot = true;
            AuctionCooldown = 0;
        }

        /// <summary>Победа в партии: яйца зреют, на аукционе может появиться новый лот.</summary>
        public void OnBattleWon()
        {
            bool ready = false;
            foreach (var e in Eggs)
            {
                if (e.Ready) continue;
                e.winsLeft--;
                if (e.Ready) ready = true;
            }
            string msg = "";
            if (!AuctionHasLot && --AuctionCooldown <= 0)
            {
                RollAuctionLot();
                msg = $"На аукционе новый лот: {EggInfo.Name(AuctionLot).ToLower()}!";
            }
            if (ready) msg = (msg.Length > 0 ? msg + "\n" : "") + "Яйцо в инкубаторе готово вылупиться!";
            if (msg.Length > 0) ShowMessage(msg);
            EggsChanged?.Invoke();
        }

        /// <summary>Ускорить яйцо золотом: минус одна победа.</summary>
        public bool SpeedUpEgg(EggInstance e)
        {
            if (e == null || e.Ready || !TrySpendGold(EggInfo.SpeedCost(e.rarity))) return false;
            e.winsLeft--;
            EggsChanged?.Invoke();
            return true;
        }

        /// <summary>Вылупить готовое яйцо: случайный питомец его редкости (дубль — опыт).</summary>
        public PetDefinition HatchEgg(EggInstance e, out bool fresh, out PetInstance pet, out int levels)
        {
            fresh = false; pet = null; levels = 0;
            if (e == null || !e.Ready) return null;
            var pool = EggInfo.Pool(this, e.rarity);
            if (pool.Count == 0) return null;
            var def = pool[Random.Range(0, pool.Count)];
            Eggs.Remove(e);
            EggsHatched++;
            fresh = AddPet(def, out pet, out levels);
            EggsChanged?.Invoke();
            if (QuestManager.Instance != null) QuestManager.Instance.Notify();
            return def;
        }

        public void AddCard(HeroCard card)
        {
            if (card == null) return;
            Deck.Add(card);
            DeckChanged?.Invoke();
        }

        // ---------------- NPC ----------------
        public bool IsDefeated(TrainerDefinition t) => t != null && Defeated.Contains(t.name);

        public bool IsRegionCleared(int region)
        {
            if (trainers == null) return false;
            foreach (var t in trainers) if (t != null && t.isRegionBoss && t.region == region) return IsDefeated(t);
            return false;
        }

        /// <summary>Сколько обычных NPC (не стражей) региона уже обыграно.</summary>
        public int WinsInRegion(int region)
        {
            int n = 0;
            if (trainers != null)
                foreach (var t in trainers)
                    if (t != null && !t.isRegionBoss && t.region == region && IsDefeated(t)) n++;
            return n;
        }

        /// <summary>Последний регион маршрута — победа над его стражем запускает финал.</summary>
        public int FinalRegion
        {
            get
            {
                int m = 0;
                if (trainers != null) foreach (var t in trainers) if (t != null && t.isRegionBoss) m = Mathf.Max(m, t.region);
                return m;
            }
        }

        public void MarkDefeated(TrainerDefinition t)
        {
            if (t == null) return;
            Defeated.Add(t.name);
            if (world != null) world.RefreshGates(this);
            if (QuestManager.Instance != null) QuestManager.Instance.Notify();
            Save();
        }

        // ---------------- Катсцены ----------------
        /// <summary>Заморозить игру на время диалога (мир и бой стоят).</summary>
        public void BeginCutscene()
        {
            if (cutsceneActive) return;
            cutsceneActive = true;
            stateBeforeCutscene = State;
            SetState(GameState.Cutscene);
        }

        public void EndCutscene()
        {
            if (!cutsceneActive) return;
            cutsceneActive = false;
            if (State == GameState.Cutscene) SetState(stateBeforeCutscene);
        }

        // ---------------- Мобы ----------------
        /// <param name="level">Множители HP/урона уровня (null — без множителей).</param>
        public EnemyAI SpawnEnemy(EnemyDefinition def, Vector3 pos, LevelDefinition level, bool allowElite = true, float progress = 0f,
            Team team = Team.Enemy)
        {
            if (def == null || def.prefab == null) return null;
            if (!NavMesh.SamplePosition(pos, out var hit, 4f, NavMesh.AllAreas)) return null;
            var e = Instantiate(def.prefab, hit.position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            float hp = 1f, dmg = 1f;
            if (level != null)
            {
                hp = level.enemyHealthMultiplier * (def.isBoss ? 1f : 1f + level.progressHealthBonus * progress);
                dmg = level.enemyDamageMultiplier * (def.isBoss ? 1f : 1f + level.progressDamageBonus * progress);
            }
            e.Setup(def, hp, dmg, team);
            if (allowElite && !def.isBoss && level != null && level.eliteChance > 0f && Random.value < level.eliteChance)
                e.MakeElite(EliteInfo.All[Random.Range(0, EliteInfo.All.Length)]);
            return e;
        }

        public void ApplyAtmosphere(LevelDefinition level)
        {
            if (level == null) return;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = level.ambientColor * 1.35f;
            RenderSettings.ambientEquatorColor = level.ambientColor;
            RenderSettings.ambientGroundColor = level.ambientColor * 0.45f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = level.fogColor;
            RenderSettings.fogStartDistance = level.fogStart;
            RenderSettings.fogEndDistance = level.fogEnd;
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = level.fogColor;
            }
            if (mainLight != null)
            {
                mainLight.color = level.moonColor;
                mainLight.intensity = level.moonIntensity;
            }
        }

        public void ShowMessage(string text) => Message?.Invoke(text);

        // ---------------- Золото и сумка ----------------
        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            GoldChanged?.Invoke(Gold, amount);
        }

        public bool TrySpendGold(int amount)
        {
            if (amount < 0 || Gold < amount) return false;
            Gold -= amount;
            GoldChanged?.Invoke(Gold, -amount);
            return true;
        }

        public bool AddToBag(ItemDefinition item)
        {
            if (item == null || item.kind != ItemKind.Consumable) return false;
            foreach (var s in Bag)
                if (s.item == item && s.count < item.maxStack) { s.count++; DeckChanged?.Invoke(); return true; }
            foreach (var s in Bag)
                if (s.IsEmpty) { s.item = item; s.count = 1; DeckChanged?.Invoke(); return true; }
            return false;
        }

        public bool BagHasRoom(ItemDefinition item)
        {
            foreach (var s in Bag) if (s.IsEmpty || (s.item == item && s.count < item.maxStack)) return true;
            return false;
        }

        public bool TryGetPlayersCenter(PlayerController exclude, out Vector3 center)
        {
            center = Vector3.zero;
            int n = 0;
            foreach (var p in Players)
            {
                if (p == null || p == exclude || p.IsDowned) continue;
                center += p.transform.position;
                n++;
            }
            if (n == 0) return false;
            center /= n;
            return true;
        }

        // ---------------- Сохранение ----------------
        public void Save()
        {
            var d = new SaveData { gold = Gold, introDone = IntroDone, scene = SceneManager.GetActiveScene().name, mapLayout = world != null ? world.LayoutVersion : 0 };
            foreach (var c in Deck) d.deck.Add(c);
            foreach (var p in Pets) d.pets.Add(p);
            d.activePet = ActivePetId ?? "";
            foreach (var e in Eggs) d.eggs.Add(e);
            d.auctionNoLot = !AuctionHasLot;
            d.auctionLot = (int)AuctionLot;
            d.auctionCooldown = AuctionCooldown;
            d.eggsBought = EggsBought;
            d.eggsHatched = EggsHatched;
            foreach (var s in Bag) d.bag.Add(new SaveData.BagSlot { item = s.item != null ? s.item.name : "", count = s.count });
            d.defeated.AddRange(Defeated);
            d.openedChests.AddRange(OpenedChests);
            d.revealedRegions = RevealedRegions;
            if (QuestManager.Instance != null) QuestManager.Instance.Export(d);
            // На чердаке (пролог/эпилог) позицию не сохраняем — загрузка вернёт ГГ на карту.
            bool inAttic = InAttic;
            if (Hero != null && Hero.gameObject.activeSelf && !inAttic)
            {
                d.hasPosition = true;
                d.position = Hero.transform.position;
            }
            else if (Hero != null && !inAttic)
            {
                d.hasPosition = true;
                d.position = Hero.transform.position;
            }
            SaveSystem.Write(d);
        }

        private void ApplySave(SaveData d)
        {
            Gold = d.gold;
            IntroDone = d.introDone;
            Deck.Clear();
            foreach (var c in d.deck) if (c != null && FindClass(c.classId) != null) Deck.Add(c);
            if (Deck.Count == 0 && starterCards != null) foreach (var c in starterCards) Deck.Add(HeroCard.Create(c));
            for (int i = 0; i < Bag.Length; i++)
            {
                Bag[i].item = null;
                Bag[i].count = 0;
                if (i >= d.bag.Count || string.IsNullOrEmpty(d.bag[i].item)) continue;
                Bag[i].item = FindItem(d.bag[i].item);
                Bag[i].count = Bag[i].item != null ? d.bag[i].count : 0;
            }
            Defeated.Clear();
            foreach (var n in d.defeated) Defeated.Add(n);
            OpenedChests.Clear();
            Pets.Clear();
            if (d.pets != null) foreach (var p in d.pets) if (p != null && FindPet(p.petId) != null && GetPet(p.petId) == null) Pets.Add(p);
            ActivePetId = GetPet(d.activePet) != null ? d.activePet : "";
            Eggs.Clear();
            if (d.eggs != null) foreach (var e in d.eggs) if (e != null && Eggs.Count < EggInfo.IncubatorSlots) Eggs.Add(e);
            AuctionHasLot = !d.auctionNoLot;
            AuctionLot = (Rarity)Mathf.Clamp(d.auctionLot, 0, 3);
            AuctionCooldown = d.auctionCooldown;
            EggsBought = d.eggsBought;
            EggsHatched = d.eggsHatched;
            if (d.openedChests != null) foreach (var c in d.openedChests) OpenedChests.Add(c);
            if (QuestManager.Instance != null) QuestManager.Instance.Import(d);
            RevealedRegions = d.revealedRegions | 1;
            RevealFromProgress();
        }

        /// <summary>ГГ на чердаке (пролог/эпилог), а не на карте.</summary>
        public bool InAttic => AtticScene.Instance != null && Hero != null
                               && Vector3.Distance(Hero.transform.position, AtticScene.Instance.transform.position) < 60f;

        private ItemDefinition FindItem(string id)
        {
            if (theme != null && theme.shopPool != null)
                foreach (var it in theme.shopPool) if (it != null && it.name == id) return it;
            if (startPotions != null)
                foreach (var it in startPotions) if (it != null && it.name == id) return it;
            return null;
        }

        /// <summary>Сохранить и вернуться в главное меню на чердаке (сцена перезагружается).</summary>
        public void QuitToMenu()
        {
            Save();
            MenuRequested = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>«Новая игра» в меню. Сейва нет — данные уже новые, пролог идёт сразу.
        /// Сейв есть — он стирается, сцена перезагружается и пролог начинается из люка.</summary>
        public void StartNewGameFromMenu()
        {
            if (IsNewGame)
            {
                if (StoryDirector.Instance != null) StoryDirector.Instance.BeginIntroFromHatch();
                return;
            }
            SaveSystem.Delete();
            HatchIntroRequested = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>«Продолжить» в меню: подъём из люка, касание диорамы, перенос на точку сейва.</summary>
        public void ContinueFromMenu()
        {
            if (StoryDirector.Instance != null) StoryDirector.Instance.BeginContinueFromHatch(SavedStart);
        }

        /// <summary>Наследник оказывается на карте (после пролога или «Продолжить»).</summary>
        public void ArriveInWorld(Vector3 pos)
        {
            SetHeroActive(true, pos);
            if (world != null)
            {
                world.OnHeroSpawned(Hero);
                world.RefreshGates(this);
            }
            RefreshRegionAtmosphere(true);
            if (IsoCameraRig.Instance != null)
            {
                IsoCameraRig.Instance.SetFocusOverride(null);
                IsoCameraRig.Instance.Snap();
            }
        }

        public void SetState(GameState s)
        {
            State = s;
            StateChanged?.Invoke();
        }
    }
}
