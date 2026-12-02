using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DungeonJam
{
    public enum GameState { Lobby, Playing, Transition, PerkSelect, GameOver, Victory, Cutscene }

    // Центр игры: лобби локального коопа, загрузка уровней, золото команды, победа/поражение.
    public class GameManager : MonoBehaviour
    {
        public class LobbySlot
        {
            public PlayerInputSource input;
            public int classIndex;
            public bool ready;
            public int joinFrame;
        }

        /// <summary>Выбор дара после этажа: 3 варианта на игрока.</summary>
        public class PerkOffer
        {
            public PlayerController player;
            public List<PerkDefinition> options = new List<PerkDefinition>();
            public int selected;
            public bool confirmed;
        }

        public readonly List<PerkOffer> PerkOffers = new List<PerkOffer>();

        public static GameManager Instance { get; private set; }

        public static readonly Color[] PlayerColors =
        {
            new Color(1f, 0.35f, 0.3f), new Color(0.3f, 0.6f, 1f), new Color(0.4f, 1f, 0.4f), new Color(1f, 0.85f, 0.3f)
        };

        [Header("Данные")]
        public DungeonTheme theme;
        public ClassDefinition[] classes;
        public LevelDefinition[] levels;
        public DungeonGenerator generator;
        public Light mainLight;

        [Header("Пролог")]
        [Tooltip("Уровень пролога (тронный зал). Пусто — пролога нет")]
        public LevelDefinition prologueLevel;
        [Tooltip("Класс всемогущего героя пролога")]
        public ClassDefinition legendClass;
        public EquipmentDefinition legendWeapon;
        public EquipmentDefinition legendArmor;
        [Tooltip("Сколько врагов-«манекенов» ждут героя в стартовой комнате пролога")]
        public int prologueDummies = 3;

        [Header("Настройки")]
        [Range(1, 4)] public int maxPlayers = 4;
        public float maxPlayerSpread = 14f;
        [Tooltip("0 = случайный сид каждый забег")] public int seed;
        public float lobbyCountdown = 3f;
        public string mainMenuScene = "MainMenu";

        public GameState State { get; private set; } = GameState.Lobby;
        public int Gold { get; private set; }
        public int TotalGoldCollected { get; private set; }
        public int LevelIndex { get; private set; }
        public LevelDefinition CurrentLevel => levels != null && LevelIndex >= 0 && LevelIndex < levels.Length ? levels[LevelIndex] : null;
        public readonly List<PlayerController> Players = new List<PlayerController>();
        public readonly List<LobbySlot> Lobby = new List<LobbySlot>();
        /// <summary>Осколки невыбранных классов — призраки рядом с игроками.</summary>
        public readonly List<SoulCompanion> Companions = new List<SoulCompanion>();
        /// <summary>Помогают ли призраки-компаньоны в бою (переключается в лобби, Tab / Y). Хранится между запусками.</summary>
        public bool CompanionsHelp { get; private set; } = true;
        private const string CompanionsHelpKey = "CompanionsHelp";
        public Portal ExitPortal { get; private set; }
        public float LobbyCountdown { get; private set; } = -1f;
        /// <summary>Пролог уже показан в этой сессии — «Заново» сразу ведёт в лобби.</summary>
        public static bool PrologueSeen;
        public bool InPrologue { get; private set; }
        public LevelDefinition ActiveLevel => InPrologue ? prologueLevel : CurrentLevel;
        public Vector3 FallbackFocus => generator != null && generator.StartRoom != null ? generator.StartRoom.Center : Vector3.zero;

        public int EnemiesAlive
        {
            get
            {
                int c = 0;
                foreach (var e in EnemyAI.All) if (!e.IsDead) c++;
                return c;
            }
        }

        public event System.Action<int, int> GoldChanged;   // (итого, изменение)
        public event System.Action LevelStarted;
        public event System.Action StateChanged;
        public event System.Action<string> Message;
        public event System.Action<EnemyAI> EnemyKilled;

        private int runSeed;
        private float endTimer;
        private GameState stateBeforeCutscene;
        private bool cutsceneActive;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            runSeed = seed != 0 ? seed : System.Environment.TickCount;
            CompanionsHelp = PlayerPrefs.GetInt(CompanionsHelpKey, 1) == 1;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (levels == null || levels.Length == 0 || theme == null || generator == null)
            {
                Debug.LogError("[GameManager] Не заданы levels / theme / generator. Запустите Tools > Dungeon > Build Template.");
                enabled = false;
                return;
            }
            if (!PrologueSeen && prologueLevel != null && legendClass != null) BeginPrologue();
            else
            {
                LoadLevel(0);   // уровень виден за лобби
                SetState(GameState.Lobby);
            }
        }

        private void Update()
        {
            switch (State)
            {
                case GameState.Lobby: UpdateLobby(); break;
                case GameState.Playing: UpdatePlaying(); break;
                case GameState.PerkSelect: UpdatePerkSelect(); break;
                case GameState.GameOver:
                case GameState.Victory: UpdateEnd(); break;
            }
        }

        // ---------------- Пролог ----------------
        // Один всемогущий герой (управляет любое устройство) в тронном зале. Раскол запускает StoryDirector.
        private void BeginPrologue()
        {
            InPrologue = true;
            LoadLevel(prologueLevel, -7);
            var hero = Instantiate(theme.playerPrefab, FallbackFocus + Vector3.up * 0.1f, Quaternion.identity);
            hero.Init(0, new AnyInput(), legendClass, new Color(1f, 0.8f, 0.3f));
            if (hero.Equipment != null)
            {
                if (legendWeapon != null) hero.Equipment.Equip(EquipmentInstance.Create(legendWeapon, Rarity.Legendary, 0, null));
                if (legendArmor != null) hero.Equipment.Equip(EquipmentInstance.Create(legendArmor, Rarity.Legendary, 0, null));
            }
            if (hero.Stats != null) hero.Health.SetMax(hero.Stats.MaxHealth, true);
            Players.Add(hero);
            PlacePlayersAtStart();

            // Манекены для обучения — в стартовой комнате, на расстоянии от героя.
            var pool = prologueLevel.enemyPool;
            if (pool != null && pool.Length > 0 && generator.StartRoom != null)
            {
                var rng = new System.Random(runSeed);
                for (int i = 0; i < prologueDummies; i++)
                {
                    Vector3 offset = Quaternion.Euler(0f, 30f + i * 360f / Mathf.Max(1, prologueDummies), 0f) * Vector3.forward * 5f;
                    SpawnEnemy(pool[rng.Next(pool.Length)], FallbackFocus + offset, prologueLevel, false);
                }
            }
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.Snap();
            SetState(GameState.Playing);
        }

        /// <summary>Конец пролога (после Раскола): герой исчезает, на дне подземелья — лобби осколков.</summary>
        public void EndPrologue()
        {
            if (!InPrologue) return;
            PrologueSeen = true;
            InPrologue = false;
            cutsceneActive = false;
            foreach (var p in Players) if (p != null) Destroy(p.gameObject);
            Players.Clear();
            LoadLevel(0);
            SetState(GameState.Lobby);
        }

        // ---------------- Катсцены ----------------
        /// <summary>Заморозить игру на время диалога (всё, что ждёт State == Playing, стоит).</summary>
        public void BeginCutscene()
        {
            if (cutsceneActive || State == GameState.GameOver || State == GameState.Victory) return;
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

        // ---------------- Лобби ----------------
        private void UpdateLobby()
        {
            if (Lobby.Count < maxPlayers)
            {
                var kb = Keyboard.current;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) && !IsDeviceUsed(kb))
                    Join(new KeyboardMouseInput());
                foreach (var pad in Gamepad.all)
                    if ((pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) && !IsDeviceUsed(pad))
                        Join(new GamepadInput(pad));
            }

            for (int i = Lobby.Count - 1; i >= 0; i--)
            {
                var s = Lobby[i];
                if (!s.input.IsConnected) { Lobby.RemoveAt(i); continue; }
                if (s.joinFrame == Time.frameCount) continue;

                int h = s.input.MenuHorizontal;
                if (h != 0 && !s.ready)
                {
                    s.classIndex = (s.classIndex + h + classes.Length) % classes.Length;
                    AudioManager.Play(SoundId.UiMove);
                }
                if (s.input.ConfirmPressed && !s.ready)
                {
                    s.ready = true;
                    AudioManager.Play(SoundId.UiConfirm);
                }
                if (s.input.TogglePressed)
                {
                    CompanionsHelp = !CompanionsHelp;
                    PlayerPrefs.SetInt(CompanionsHelpKey, CompanionsHelp ? 1 : 0);
                    PlayerPrefs.Save();
                    AudioManager.Play(SoundId.UiMove);
                }
                if (s.input.BackPressed)
                {
                    if (s.ready) s.ready = false;
                    else Lobby.RemoveAt(i);
                    AudioManager.Play(SoundId.UiBack);
                }
            }

            if (Lobby.Count > 0 && Lobby.TrueForAll(s => s.ready))
            {
                if (LobbyCountdown < 0f) LobbyCountdown = lobbyCountdown;
                LobbyCountdown -= Time.deltaTime;
                if (LobbyCountdown <= 0f) StartGame();
            }
            else LobbyCountdown = -1f;
        }

        private bool IsDeviceUsed(InputDevice d)
        {
            foreach (var s in Lobby) if (s.input.Device == d) return true;
            return false;
        }

        private void Join(PlayerInputSource input)
        {
            Lobby.Add(new LobbySlot { input = input, classIndex = Lobby.Count % classes.Length, joinFrame = Time.frameCount });
            LobbyCountdown = -1f;
            AudioManager.Play(SoundId.UiConfirm);
        }

        private void StartGame()
        {
            LobbyCountdown = -1f;
            for (int i = 0; i < Lobby.Count; i++)
            {
                var s = Lobby[i];
                var p = Instantiate(theme.playerPrefab, FallbackFocus + Vector3.up * 0.1f, Quaternion.identity);
                var cls = classes[s.classIndex];
                p.Init(i, s.input, cls, PlayerColors[i % PlayerColors.Length]);
                if (cls.startingWeapon != null && p.Equipment != null)
                    p.Equipment.Equip(EquipmentInstance.Create(cls.startingWeapon, Rarity.Common, 0, null));
                if (p.Stats != null) p.Health.SetMax(p.Stats.MaxHealth, true);
                Players.Add(p);
            }
            Gold = 0;
            TotalGoldCollected = 0;
            GoldChanged?.Invoke(0, 0);
            PlacePlayersAtStart();
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.Snap();
            SetState(GameState.Playing);
            AnnounceLevel();
            // Души выбранных осколков падают сверху; после приземления появляются призраки невыбранных.
            StartCoroutine(SoulFall.Routine(Players, SpawnCompanions));
        }

        /// <summary>Классы, которые никто не выбрал, идут рядом призраками (говорят свои реплики, помогают в бою).</summary>
        private void SpawnCompanions()
        {
            foreach (var c in Companions) if (c != null) Destroy(c.gameObject);
            Companions.Clear();
            if (classes == null) return;
            int slot = 0;
            foreach (var cls in classes)
            {
                if (cls == null) continue;
                bool chosen = false;
                foreach (var p in Players) if (p != null && p.ClassDef == cls) { chosen = true; break; }
                if (chosen) continue;
                Vector3 pos = TryGetPlayersCenter(null, out var c0) ? c0 : FallbackFocus;
                Companions.Add(SoulCompanion.Spawn(cls, slot++, pos, theme != null ? theme.ghostMaterial : null));
            }
        }

        // ---------------- Игра ----------------
        private void UpdatePlaying()
        {
            if (InPrologue) return;
            if (Players.Count > 0 && Players.TrueForAll(p => p.IsDowned))
            {
                SetState(GameState.GameOver);
                return;
            }
            var level = CurrentLevel;
            if (ExitPortal != null && !ExitPortal.IsOpen && level != null && level.boss == null && EnemiesAlive == 0)
            {
                ExitPortal.SetOpen(true);
                Message?.Invoke("Все враги повержены — портал открыт!");
            }
        }

        public void OnEnemyKilled(EnemyAI enemy)
        {
            // Опыт делится на всю группу (кооп).
            float xp = enemy.XpReward;
            foreach (var p in Players) if (p != null && p.Progression != null) p.Progression.AddXp(xp);

            if (enemy.definition != null && enemy.definition.isBoss && ExitPortal != null && !InPrologue)
            {
                ExitPortal.SetOpen(true);
                Message?.Invoke(LevelIndex + 1 >= levels.Length ? "Повелитель повержен!" : "Босс повержен! Портал открыт");
            }
            EnemyKilled?.Invoke(enemy);
        }

        public void OnPlayerDowned(PlayerController p)
        {
            if (Players.Count > 1) Message?.Invoke($"Игрок {p.PlayerIndex + 1} повержен! Удерживайте Взаимодействие рядом, чтобы поднять");
        }

        public void UsePortal()
        {
            if (State != GameState.Playing || InPrologue) return;
            AudioManager.Play(SoundId.PortalEnter);
            if (LevelIndex + 1 >= levels.Length) SetState(GameState.Victory);
            else if (!StartPerkSelect()) StartCoroutine(NextLevelRoutine());
        }

        public void ShowMessage(string text) => Message?.Invoke(text);

        // ---------------- Выбор дара ----------------
        private bool StartPerkSelect()
        {
            if (theme.perks == null || theme.perks.Length == 0) return false;
            PerkOffers.Clear();
            foreach (var p in Players)
            {
                if (p == null || p.Stats == null) continue;
                var offer = new PerkOffer { player = p };
                var pool = new List<PerkDefinition>();
                foreach (var perk in theme.perks)
                {
                    if (perk == null || p.Stats.Stacks(perk) >= perk.maxStacks) continue;
                    if (perk.requiredClass != null && perk.requiredClass != p.ClassDef) continue;
                    pool.Add(perk);
                    if (perk.requiredClass != null) pool.Add(perk); // дары своего класса — вдвое чаще
                }
                while (offer.options.Count < 3 && pool.Count > 0)
                {
                    var pick = pool[Random.Range(0, pool.Count)];
                    offer.options.Add(pick);
                    pool.RemoveAll(x => x == pick);
                }
                if (offer.options.Count > 0) PerkOffers.Add(offer);
            }
            if (PerkOffers.Count == 0) return false;
            SetState(GameState.PerkSelect);
            return true;
        }

        private void UpdatePerkSelect()
        {
            if (endTimer < 0.3f) { endTimer += Time.deltaTime; return; } // защита от случайного нажатия
            foreach (var o in PerkOffers)
            {
                if (o.confirmed || o.player == null || o.player.Input == null) continue;
                var input = o.player.Input;
                int h = input.MenuHorizontal;
                if (h != 0)
                {
                    o.selected = (o.selected + h + o.options.Count) % o.options.Count;
                    AudioManager.Play(SoundId.UiMove);
                }
                int direct = input.DirectSlot;
                if (direct >= 0 && direct < o.options.Count) { o.selected = direct; Confirm(o); }
                else if (input.ConfirmPressed) Confirm(o);
            }
            if (PerkOffers.TrueForAll(o => o.confirmed)) StartCoroutine(NextLevelRoutine());
        }

        private static void Confirm(PerkOffer o)
        {
            var perk = o.options[o.selected];
            o.player.Stats.AddPerk(perk);
            o.confirmed = true;
            AudioManager.Play(SoundId.Perk);
        }

        private IEnumerator NextLevelRoutine()
        {
            SetState(GameState.Transition);
            Message?.Invoke("Подъём выше...");
            yield return new WaitForSeconds(1f);
            LoadLevel(LevelIndex + 1);
            foreach (var p in Players)
            {
                if (p.IsDowned) p.Health.Revive(0.35f);
                if (p.Stats != null) p.Stats.OnNewFloor();
            }
            PlacePlayersAtStart();
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.Snap();
            SetState(GameState.Playing);
            AnnounceLevel();
        }

        private void LoadLevel(int index)
        {
            LevelIndex = index;
            LoadLevel(CurrentLevel, index);
        }

        private void LoadLevel(LevelDefinition level, int seedOffset)
        {
            ClearLevelObjects();
            generator.theme = theme;
            generator.Generate(level, runSeed + seedOffset * 7919);
            ApplyAtmosphere(level);
            SpawnLevelContent(level);
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.Snap();
            LevelStarted?.Invoke();
        }

        private void ClearLevelObjects()
        {
            foreach (var e in EnemyAI.All.ToArray()) { e.gameObject.SetActive(false); Destroy(e.gameObject); }
            foreach (var p in Pickup.All.ToArray()) { p.gameObject.SetActive(false); Destroy(p.gameObject); }
            foreach (var p in Projectile.All.ToArray()) { p.gameObject.SetActive(false); Destroy(p.gameObject); }
            foreach (var p in EquipmentPickup.All.ToArray()) { p.gameObject.SetActive(false); Destroy(p.gameObject); }
            ExitPortal = null;
        }

        private void SpawnLevelContent(LevelDefinition level)
        {
            var rng = new System.Random(runSeed + (InPrologue ? -1 : LevelIndex) * 31 + 1);
            foreach (var room in generator.Rooms)
            {
                switch (room.type)
                {
                    case RoomType.Normal:
                        SpawnEnemies(room, level, rng, 1f);
                        break;
                    case RoomType.Chest:
                        SpawnEnemies(room, level, rng, 0.6f);
                        if (theme.chest != null)
                            Instantiate(theme.chest, room.Center, Quaternion.Euler(0f, rng.Next(4) * 90f + 45f, 0f), generator.Root);
                        break;
                    case RoomType.Shop:
                        if (theme.shopKeeper != null)
                        {
                            var keeper = Instantiate(theme.shopKeeper, room.Center, Quaternion.Euler(0f, 225f, 0f), generator.Root);
                            var shop = keeper.GetComponent<ShopKeeper>();
                            if (shop != null) shop.Setup(theme, rng);
                        }
                        break;
                    case RoomType.Exit:
                        if (theme.portal != null)
                        {
                            // Портал — в самом дальнем углу комнаты выхода.
                            Vector3 portalPos = room.FarCorner;
                            if (NavMesh.SamplePosition(portalPos, out var portalHit, 3f, NavMesh.AllAreas)) portalPos = portalHit.position;
                            ExitPortal = Instantiate(theme.portal, portalPos, Quaternion.identity, generator.Root).GetComponent<Portal>();
                        }
                        if (level.boss != null)
                        {
                            SpawnEnemy(level.boss, Vector3.Lerp(room.Center, room.FarCorner, 0.35f), level);
                            if (ExitPortal != null) ExitPortal.SetOpen(false);
                        }
                        else
                        {
                            SpawnEnemies(room, level, rng, 1f);
                            if (ExitPortal != null) ExitPortal.SetOpen(!level.requireClearToExit);
                        }
                        break;
                }
            }
            if (!InPrologue) SpawnRelicBearer(level, rng);
        }

        // Мини-босс «носит ваш шмот»: обычный враг с легендарной вещью из пролога, выпадает при смерти.
        private void SpawnRelicBearer(LevelDefinition level, System.Random rng)
        {
            if (level.relicPool == null || level.relicPool.Length == 0) return;
            var candidates = new List<EquipmentDefinition>();
            foreach (var d in level.relicPool)
            {
                if (d == null) continue;
                if (d.slot == EquipmentSlot.Armor || Players.Count == 0) { candidates.Add(d); continue; }
                foreach (var p in Players)
                    if (p != null && p.ClassDef != null && p.ClassDef.weaponFamily == d.family) { candidates.Add(d); break; }
            }
            if (candidates.Count == 0) return;
            var relic = candidates[rng.Next(candidates.Count)];

            var bearers = new List<EnemyAI>();
            Vector3 start = FallbackFocus;
            // На большом этаже реликвия — где-то в середине пути, а не у самого входа.
            float minDist = 14f;
            if (generator.ExitRoom != null) minDist = Mathf.Max(minDist, Vector3.Distance(start, generator.ExitRoom.Center) * 0.3f);
            foreach (var e in EnemyAI.All)
                if (e != null && !e.IsDead && e.definition != null && !e.definition.isBoss && !e.IsElite &&
                    (e.transform.position - start).sqrMagnitude > minDist * minDist) bearers.Add(e);
            if (bearers.Count == 0)
                foreach (var e in EnemyAI.All)
                    if (e != null && !e.IsDead && e.definition != null && !e.definition.isBoss) bearers.Add(e);
            if (bearers.Count == 0) return;
            bearers[rng.Next(bearers.Count)].MakeRelicBearer(relic);
        }

        private void SpawnEnemies(DungeonGenerator.Room room, LevelDefinition level, System.Random rng, float budgetScale)
        {
            if (level.enemyPool == null || level.enemyPool.Length == 0) return;
            // Нарастание сложности: чем дальше комната от старта, тем больше врагов и тем они «дороже».
            float progress = room.progress;
            float scale = budgetScale * Mathf.Lerp(level.budgetScaleRange.x, level.budgetScaleRange.y, progress);
            int budget = Mathf.Max(1, Mathf.RoundToInt((level.enemyBudgetPerRoom + rng.Next(0, 3)) * scale));
            int maxCost = level.startMaxEnemyCost + Mathf.FloorToInt(progress * 4f + 0.001f);
            int cheapest = int.MaxValue;
            foreach (var d in level.enemyPool) if (d != null && d.prefab != null) cheapest = Mathf.Min(cheapest, Mathf.Max(1, d.spawnCost));
            maxCost = Mathf.Max(maxCost, cheapest);
            int guard = 0;
            while (budget > 0 && guard++ < 80)
            {
                var def = level.enemyPool[rng.Next(level.enemyPool.Length)];
                if (def == null || def.prefab == null) continue;
                int cost = Mathf.Max(1, def.spawnCost);
                if (cost > maxCost) continue;
                if (cost > budget) { if (budget < cheapest) break; continue; }
                budget -= cost;
                SpawnEnemy(def, generator.RandomPointInRoom(room, rng, 2), level, true, progress);
            }
        }

        /// <param name="progress">0 — у старта этажа, 1 — у выхода: враг постепенно крепче (см. LevelDefinition «Нарастание сложности»).</param>
        public EnemyAI SpawnEnemy(EnemyDefinition def, Vector3 pos, LevelDefinition level, bool allowElite = true, float progress = 0f)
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
            e.Setup(def, hp, dmg);
            if (allowElite && !def.isBoss && level != null)
            {
                float chance = level.eliteChance >= 0f ? level.eliteChance : 0.06f + 0.04f * LevelIndex;
                if (chance > 0f) chance += level.progressEliteBonus * progress;
                if (Random.value < chance) e.MakeElite(EliteInfo.All[Random.Range(0, EliteInfo.All.Length)]);
            }
            return e;
        }

        private void PlacePlayersAtStart()
        {
            Vector3 c = FallbackFocus;
            for (int i = 0; i < Players.Count; i++)
            {
                Vector3 offset = Players.Count > 1 ? Quaternion.Euler(0f, i * 90f + 45f, 0f) * Vector3.forward * 1.5f : Vector3.zero;
                Players[i].Teleport(c + offset + Vector3.up * 0.1f);
            }
        }

        private void ApplyAtmosphere(LevelDefinition level)
        {
            // Трёхцветный ambient: прохладнее сверху, темнее снизу — объём без «плоской» засветки.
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

        private void AnnounceLevel()
        {
            var level = CurrentLevel;
            if (level == null) return;
            string extra = level.boss != null ? "\nВпереди Повелитель!" : "";
            Message?.Invoke($"Глубина {levels.Length - LevelIndex}: {level.displayName}{extra}");
        }

        // ---------------- Золото ----------------
        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            TotalGoldCollected += amount;
            GoldChanged?.Invoke(Gold, amount);
        }

        public bool TrySpendGold(int amount)
        {
            if (amount < 0 || Gold < amount) return false;
            Gold -= amount;
            GoldChanged?.Invoke(Gold, -amount);
            return true;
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

        // ---------------- Конец игры ----------------
        private void UpdateEnd()
        {
            endTimer += Time.deltaTime;
            if (endTimer < 1f) return;
            var kb = Keyboard.current;
            bool restart = kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
            bool menu = kb != null && kb.escapeKey.wasPressedThisFrame;
            foreach (var pad in Gamepad.all)
            {
                restart |= pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
                menu |= pad.buttonEast.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame;
            }
            if (restart) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            else if (menu && Application.CanStreamedLevelBeLoaded(mainMenuScene)) SceneManager.LoadScene(mainMenuScene);
        }

        private void SetState(GameState s)
        {
            State = s;
            endTimer = 0f;
            StateChanged?.Invoke();
        }
    }
}
