using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DungeonJam
{
    // Бой с NPC за настольной игрой:
    // подготовка (выбор 2 карт и второго контроллера) → доска → бросок d20 обеих сторон → призыв карт →
    // бой → награда / «иди тренируйся» → повышение уровня карт → выбор редкой карты (босс) → назад в мир.
    public class BattleManager : MonoBehaviour
    {
        public static BattleManager Instance { get; private set; }

        [Header("Кубики d20")]
        public DiceOutcome[] diceTable = DiceTable.Default();

        [Header("Правила")]
        [Tooltip("Сколько карт игрок выводит на доску")]
        public int maxPlayerHeroes = 2;
        [Range(0f, 1f)] [Tooltip("Доля золота, которую ГГ теряет при поражении")]
        public float lostGoldFraction = 0.2f;
        [Range(0f, 1f)] [Tooltip("Доля опыта за проигранный бой (тренировка)")]
        public float lossXpFraction = 0.25f;
        public int arenaSize = 12;

        public TrainerDefinition Trainer { get; private set; }
        /// <summary>Повторный бой с уже побеждённым NPC: награда меньше, без карты босса.</summary>
        public bool IsRematch { get; private set; }
        public Arena Arena { get; private set; }
        public readonly List<PlayerController> EnemyHeroes = new List<PlayerController>();
        public readonly List<HeroCard> PlayerCards = new List<HeroCard>();
        public readonly List<EnemyAI> Mobs = new List<EnemyAI>();
        public BattleModifiers PlayerMods { get; private set; } = BattleModifiers.Neutral;
        public BattleModifiers EnemyMods { get; private set; } = BattleModifiers.Neutral;
        public int PlayerRoll { get; private set; }
        public int EnemyRoll { get; private set; }
        public bool Won { get; private set; }
        public float XpEarned { get; private set; }
        public int GoldEarned { get; private set; }
        public int GoldLost { get; private set; }
        public string Banner { get; private set; }
        public float BannerTime { get; private set; }

        // --- Подготовка ---
        public readonly List<int> Selected = new List<int>();
        public int Cursor { get; private set; }
        public PlayerInputSource FirstInput { get; private set; }
        public PlayerInputSource SecondInput { get; private set; }
        /// <summary>Питомец, который выйдет в этот бой (null — без питомца).</summary>
        public PetInstance BattlePet { get; private set; }
        /// <summary>Питомец на доске.</summary>
        public PetBuddy PetActor { get; private set; }

        // --- Повышение уровня и награда ---
        public readonly List<HeroCard> LevelUpQueue = new List<HeroCard>();
        public int StatCursor { get; private set; }
        public readonly List<ClassDefinition> RewardChoices = new List<ClassDefinition>();
        public int RewardCursor { get; private set; }
        /// <summary>Заголовок экрана выбора карты.</summary>
        public string RewardTitle { get; private set; } = DefaultRewardTitle;
        public const string DefaultRewardTitle = "РЕДКАЯ КАРТА — ВЫБЕРИТЕ ОДНУ";

        /// <summary>Выбор одной карты вне боя (эпилог): экран наград, затем прокачка новой карты.</summary>
        public IEnumerator OfferCards(IEnumerable<ClassDefinition> choices, string title)
        {
            RewardChoices.Clear();
            foreach (var c in choices) if (c != null && !gm.HasCard(c) && !RewardChoices.Contains(c)) RewardChoices.Add(c);
            if (RewardChoices.Count == 0) yield break;
            RewardTitle = title;
            RewardCursor = 0;
            inputGuard = Time.unscaledTime + 0.5f;
            gm.SetState(GameState.CardReward);
            Changed?.Invoke();
            while (gm.State == GameState.CardReward) yield return null;
            RewardTitle = DefaultRewardTitle;
            yield return LevelUpRoutine();
            if (gm.State == GameState.Transition) gm.SetState(GameState.Overworld);
        }

        public event Action Changed;

        private GameManager gm;
        private Action<bool> onFinished;
        private Vector3 heroReturnPos;
        private bool battleOver;
        private float inputGuard;

        private void Awake()
        {
            // Лишний экземпляр (старые сцены) с пустой очередью сбрасывал экран прокачки в мир — убираем.
            // Оставляем первый компонент: его же находит GameManager через GetComponent.
            if (GetComponents<BattleManager>()[0] != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            gm = GetComponent<GameManager>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            BattleModifiers.Reset();
        }

        public bool InBattle => Trainer != null;

        /// <summary>Начать бой с NPC. onFinished(true) — ГГ победил.</summary>
        public void StartBattle(TrainerDefinition trainer, Action<bool> finished)
        {
            if (trainer == null || InBattle || gm == null) return;
            Trainer = trainer;
            IsRematch = gm.IsDefeated(trainer);
            onFinished = finished;
            Won = false;
            battleOver = false;
            Selected.Clear();
            for (int i = 0; i < gm.Deck.Count && Selected.Count < maxPlayerHeroes; i++) Selected.Add(i);
            Cursor = 0;
            BattlePet = gm.ActivePet;
            PetActor = null;
            FirstInput = HeroDeviceInput();
            SecondInput = null;
            inputGuard = Time.unscaledTime + 0.35f;
            gm.SetState(GameState.BattleSetup);
            AudioManager.Play(SoundId.UiConfirm);
            Changed?.Invoke();
        }

        /// <summary>Ввод первого игрока — устройство, которым сейчас управляют ГГ.</summary>
        private PlayerInputSource HeroDeviceInput() => DeviceInput(gm.HeroInput != null ? gm.HeroInput.Device : Keyboard.current);

        /// <summary>FirstInput не сериализуется: после перекомпиляции во время Play Mode он может пропасть — восстанавливаем.</summary>
        private PlayerInputSource EnsureFirstInput()
        {
            if (FirstInput == null || (FirstInput.Device != null && !FirstInput.Device.added)) FirstInput = HeroDeviceInput();
            return FirstInput;
        }

        /// <summary>Ввод, привязанный к одному устройству (ГГ в мире управляется любым — в бою второй контроллер свой).</summary>
        private static PlayerInputSource DeviceInput(InputDevice d)
        {
            if (d is Gamepad pad) return new GamepadInput(pad);
            return new KeyboardMouseInput();
        }

        private void Update()
        {
            if (gm == null) return;
            switch (gm.State)
            {
                case GameState.BattleSetup: UpdateSetup(); break;
                case GameState.Playing: if (InBattle) UpdateBattle(); break;
                case GameState.LevelUp: UpdateLevelUp(); break;
                case GameState.CardReward: UpdateReward(); break;
            }
        }

        // ---------------- Подготовка ----------------
        private void UpdateSetup()
        {
            if (Time.unscaledTime < inputGuard) return;
            var input = EnsureFirstInput();
            int n = gm.Deck.Count;
            if (n == 0) return;
            int h = input.MenuHorizontal + input.MenuVertical;
            if (h != 0)
            {
                Cursor = (Cursor + h + n) % n;
                AudioManager.Play(SoundId.UiMove);
                Changed?.Invoke();
            }
            if (input.ConfirmPressed)
            {
                if (Selected.Contains(Cursor)) Selected.Remove(Cursor);
                else
                {
                    if (Selected.Count >= maxPlayerHeroes) Selected.RemoveAt(Selected.Count - 1);
                    Selected.Add(Cursor);
                }
                AudioManager.Play(SoundId.UiConfirm);
                Changed?.Invoke();
            }
            if (input.UseItemPressed && gm.Pets.Count > 0) CyclePet();
            if (input.TogglePressed && Selected.Count > 0)
            {
                AudioManager.Play(SoundId.UiConfirm);
                StartCoroutine(BattleRoutine());
                return;
            }

            // Второй игрок: любое другое устройство — Enter / A, чтобы взять вторую карту; Esc / B — отдать её ИИ.
            var kb = Keyboard.current;
            if (kb != null && !(FirstInput is KeyboardMouseInput))
            {
                if (kb.enterKey.wasPressedThisFrame && !(SecondInput is KeyboardMouseInput)) SetSecond(new KeyboardMouseInput());
                else if (kb.escapeKey.wasPressedThisFrame && SecondInput is KeyboardMouseInput) SetSecond(null);
            }
            foreach (var pad in Gamepad.all)
            {
                if (FirstInput.Device == pad) continue;
                if (pad.buttonSouth.wasPressedThisFrame && SecondInput?.Device != pad) SetSecond(new GamepadInput(pad));
                else if (pad.buttonEast.wasPressedThisFrame && SecondInput?.Device == pad) SetSecond(null);
            }
        }

        /// <summary>LB / F на экране подготовки: следующий питомец (последний вариант — без питомца).</summary>
        private void CyclePet()
        {
            int i = BattlePet != null ? gm.Pets.IndexOf(BattlePet) : -1;
            i++;
            BattlePet = i < gm.Pets.Count ? gm.Pets[i] : null;
            gm.ActivePetId = BattlePet != null ? BattlePet.petId : "";
            AudioManager.Play(SoundId.UiMove);
            Changed?.Invoke();
        }

        private void SetSecond(PlayerInputSource input)
        {
            SecondInput = input;
            AudioManager.Play(input != null ? SoundId.UiConfirm : SoundId.UiBack);
            Changed?.Invoke();
        }

        // ---------------- Бой ----------------
        private IEnumerator BattleRoutine()
        {
            var ui = DialogueUI.Instance;
            gm.SetState(GameState.Transition);
            if (ui != null) yield return ui.FadeTo(Color.black, 1f, 0.35f);

            // Доска и атмосфера.
            heroReturnPos = gm.Hero != null ? gm.Hero.transform.position : Vector3.zero;
            gm.SetHeroActive(false);
            ArenaWeather.WaitForVane = true; // погоду решит бросок Флюгера
            Arena = ArenaBuilder.Build(Trainer.arena, gm.theme, Trainer.name.GetHashCode() ^ Time.frameCount, arenaSize);
            ArenaWeather.WaitForVane = false;
            if (Trainer.arena != null) gm.ApplyAtmosphere(Trainer.arena);
            gm.SetFocus(Arena.center);
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetBattleBounds(Arena.cameraBounds);
            gm.Players.Clear();
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.Snap();
            gm.SetState(GameState.BattleIntro);
            var rig = IsoCameraRig.Instance;
            // Облёт диорамы: камера кружит над доской, на экране — имя соперника.
            if (rig != null)
            {
                var ab = Arena.cameraBounds ?? new Bounds(Arena.center, Vector3.one * 30f);
                float radius = Mathf.Max(ab.extents.x, ab.extents.z);
                var fly = StartCoroutine(rig.Flyover(Arena.center, radius, 3.2f));
                if (ui != null) yield return ui.FadeTo(Color.black, 0f, 0.35f);
                string who = string.IsNullOrEmpty(Trainer.title) ? Trainer.displayName : $"{Trainer.title} {Trainer.displayName}";
                ShowBanner($"{who}\nвызывает на бой", 2.6f);
                yield return fly;
            }
            else if (ui != null) yield return ui.FadeTo(Color.black, 0f, 0.35f);

            Vector3 c = Arena.center;
            Vector3 toCam = new Vector3(-1f, 0f, -1f).normalized;
            Vector3 side = new Vector3(1f, 0f, -1f).normalized;

            // Флюгер: отдельный бросок D20 решает погоду (1–7 — худшая, 8–13 — обычная, 14–20 — лучшая).
            yield return VaneRoutine(c, toCam, side);

            // Бросок кубиков: честная физика, число — грань, легшая вверх.
            ShowBanner("Бросок костей!", 1.2f);
            if (rig != null) rig.SetFocusOverride(c, 0.55f);
            bool playerDone = false, enemyDone = false;
            StartCoroutine(DiceRoll.Roll(c + toCam * 1.5f - side * 1.8f, side, UnityEngine.Random.Range(1, 21), new Color(0.4f, 0.8f, 1f),
                n => { PlayerRoll = n; playerDone = true; }));
            StartCoroutine(DiceRoll.Roll(c - toCam * 1.5f + side * 1.8f, -side, UnityEngine.Random.Range(1, 21), Trainer.color,
                n => { EnemyRoll = n; enemyDone = true; }));
            while (!playerDone || !enemyDone) yield return null;
            PlayerMods = DiceTable.Resolve(diceTable, PlayerRoll);
            EnemyMods = DiceTable.Resolve(diceTable, EnemyRoll);
            BattleModifiers.Set(Team.Player, PlayerMods);
            BattleModifiers.Set(Team.Enemy, EnemyMods);
            ShowBanner($"Вы: {PlayerRoll} — {PlayerMods.label}\n{Trainer.displayName}: {EnemyRoll} — {EnemyMods.label}", 2.6f);
            Changed?.Invoke();
            yield return new WaitForSecondsRealtime(2.4f);
            if (rig != null) rig.SetFocusOverride(null);

            yield return new WaitForSecondsRealtime(1.2f);

            // Призыв карт.
            SpawnSides();
            var all = new List<PlayerController>(gm.Players);
            all.AddRange(EnemyHeroes);
            foreach (var p in all) p.InputLocked = true;
            ShowBanner("Карты на стол!", 1f);
            yield return CardSummon.Routine(all);
            SpawnMobs();
            SpawnPet();

            ShowBanner("В бой!", 0.9f);
            gm.SetState(GameState.Playing);
            Changed?.Invoke();
        }

        /// <summary>Погода, выпавшая на Флюгере в этом бою.</summary>
        public int VaneRoll { get; private set; }

        private IEnumerator VaneRoutine(Vector3 c, Vector3 toCam, Vector3 side)
        {
            var weather = Arena != null && Arena.root != null ? Arena.root.GetComponentInChildren<ArenaWeather>() : null;
            if (weather == null) yield break;
            var rig = IsoCameraRig.Instance;
            WeathervaneSpin vane = null;
            Vector3 vanePos = c;
            if (gm.theme != null && gm.theme.weathervane != null && FindVaneSpot(c, out vanePos))
                vane = WeathervaneSpin.Spawn(gm.theme.weathervane, vanePos, 0f, 2.2f, Arena.root);
            Vector3 look = vane != null ? Vector3.Lerp(c, vanePos, 0.5f) : c;
            if (rig != null) rig.SetFocusOverride(look, 0.6f);
            ShowBanner("Флюгер: бросок погоды!", 1.4f);
            bool done = false;
            int roll = 10;
            Vector3 land = Vector3.Lerp(c, vanePos, 0.45f) + toCam * 0.5f;
            StartCoroutine(DiceRoll.Roll(land, side, UnityEngine.Random.Range(1, 21), new Color(1f, 0.85f, 0.4f), n => { roll = n; done = true; }));
            while (!done) yield return null;
            VaneRoll = roll;
            var kind = weather.ForRoll(roll);
            // Стрелка указывает на «сторону» погоды: удача — к солнцу (вверх-вправо), неудача — к буре.
            var order = weather.LuckOrder;
            int idx = Mathf.Max(0, System.Array.IndexOf(order, kind));
            float yaw = order.Length > 1 ? Mathf.Lerp(200f, 20f, idx / (float)(order.Length - 1)) : 120f;
            if (vane != null) yield return vane.SpinTo(yaw, 1.6f);
            weather.Begin(kind);
            string luck = roll >= 14 ? "<color=#8CE08C>удача</color>" : roll <= 7 ? "<color=#FF8A7A>непогода</color>" : "<color=#FFD27A>как обычно</color>";
            string desc = ArenaWeather.Description;
            ShowBanner($"Флюгер: {roll} — {luck}" + (string.IsNullOrEmpty(desc) ? "" : "\n" + desc), 2.8f);
            Changed?.Invoke();
            yield return new WaitForSecondsRealtime(2.6f);
            if (rig != null) rig.SetFocusOverride(null);
        }

        /// <summary>Место для флюгера: на земле арены, подальше от камеры (дальний угол поля).</summary>
        private bool FindVaneSpot(Vector3 c, out Vector3 pos)
        {
            pos = c;
            var ab = Arena.cameraBounds ?? new Bounds(c, Vector3.one * 20f);
            Vector3[] dirs = { new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, -1f), new Vector3(-1f, 0f, 1f) };
            foreach (var d in dirs)
                foreach (float f in new[] { 0.32f, 0.22f, 0.42f })
                {
                    Vector3 p = c + new Vector3(d.x * ab.extents.x, 0f, d.z * ab.extents.z) * f;
                    if (!Physics.Raycast(p + Vector3.up * 12f, Vector3.down, out var hit, 30f, ArenaLayout.GroundMask, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.point.y - c.y) > 2.5f) continue;
                    pos = hit.point;
                    return true;
                }
            return false;
        }

        private void SpawnSides()
        {
            PlayerCards.Clear();
            EnemyHeroes.Clear();
            Mobs.Clear();
            XpEarned = 0f;
            GoldEarned = 0;
            for (int i = 0; i < Selected.Count && i < Arena.playerSpawns.Count; i++)
            {
                var card = gm.Deck[Selected[i]];
                if (card.Class == null) continue;
                PlayerInputSource input = i == 0 ? EnsureFirstInput() : SecondInput ?? new AIHeroInput(0.65f);
                var p = SpawnHero(card, input, Team.Player, i, Arena.playerSpawns[i], GameManager.PlayerColors[i % GameManager.PlayerColors.Length]);
                gm.Players.Add(p);
                PlayerCards.Add(card);
            }
            var foes = Trainer.BuildCards();
            for (int i = 0; i < foes.Length && i < Arena.enemySpawns.Count; i++)
            {
                if (foes[i].Class == null) continue;
                var p = SpawnHero(foes[i], new AIHeroInput(Trainer.aiSkill), Team.Enemy, i, Arena.enemySpawns[i], Trainer.color);
                EnemyHeroes.Add(p);
            }
        }

        private PlayerController SpawnHero(HeroCard card, PlayerInputSource input, Team team, int index, Vector3 pos, Color ring)
        {
            Vector3 face = CombatUtil.Flat(Arena.center - pos).normalized;
            var p = Instantiate(gm.theme.playerPrefab, pos + Vector3.up * 0.1f, Quaternion.LookRotation(face));
            p.Init(index, input, card.Class, ring, team, card);
            p.Health.ResetFull();
            return p;
        }

        private void SpawnMobs()
        {
            if (Trainer.mobs == null) return;
            int slot = 0;
            foreach (var m in Trainer.mobs)
            {
                if (m == null || m.enemy == null) continue;
                for (int i = 0; i < m.count; i++)
                {
                    Vector3 pos = Arena.mobSpawns[slot++ % Arena.mobSpawns.Count];
                    var e = gm.SpawnEnemy(m.enemy, pos, null, false, 0f, Team.Enemy);
                    if (e == null) continue;
                    e.ScaleStats(m.damageMul, m.healthMul);
                    if (m.elite) e.MakeElite(EliteInfo.All[UnityEngine.Random.Range(0, EliteInfo.All.Length)]);
                    e.ForceAggro();
                    Mobs.Add(e);
                    VFX.Ring(e.transform.position, 1.6f, new Color(2.5f, 0.4f, 1.6f), 0.5f);
                    VFX.Burst(e.transform.position + Vector3.up, 0.2f, 1.2f, new Color(2f, 0.3f, 1.5f), 0.3f);
                }
            }
        }

        private void SpawnPet()
        {
            PetActor = null;
            var def = BattlePet != null ? BattlePet.Def : null;
            if (def == null || def.prefab == null || Arena.playerSpawns.Count == 0) return;
            Vector3 home = Arena.playerSpawns[0];
            Vector3 fwd = CombatUtil.Flat(Arena.center - home).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 pos = home + fwd * 1.2f + right * 2f;
            QuestManager.NotifyAction("pet");
            var fighter = def.BuildFighter(BattlePet.level);
            var e = gm.SpawnEnemy(fighter, pos, null, false, 0f, Team.Player);
            if (e == null) e = gm.SpawnEnemy(fighter, home, null, false, 0f, Team.Player);
            if (e == null) return;
            e.transform.rotation = Quaternion.LookRotation(fwd);
            PetActor = PetBuddy.Attach(e, def, BattlePet);
            e.ForceAggro();
            VFX.Ring(e.transform.position, 1.4f, def.color * 2.2f, 0.5f);
            VFX.Burst(e.transform.position + Vector3.up * 0.6f, 0.2f, 1.1f, def.color * 2f, 0.3f);
            AudioManager.PlayAt(SoundId.UiConfirm, e.transform.position, 0.7f, 1.3f);
        }

        private void UpdateBattle()
        {
            if (battleOver) return;
            RescueFallen();
            bool playerAlive = false;
            foreach (var p in gm.Players) if (p != null && !p.IsDowned) { playerAlive = true; break; }
            int enemies = CombatUtil.CountAlive(Team.Enemy);
            if (enemies == 0) StartCoroutine(EndRoutine(true));
            else if (!playerAlive) StartCoroutine(EndRoutine(false));
        }

        /// <summary>Страховка диорамы: герой, упавший со стола/в щель между блоками, возвращается на точку своей стороны.</summary>
        private void RescueFallen()
        {
            if (Arena == null || float.IsNegativeInfinity(Arena.killY)) return;
            for (int side = 0; side < 2; side++)
            {
                var list = side == 0 ? gm.Players : EnemyHeroes;
                var spawns = side == 0 ? Arena.playerSpawns : Arena.enemySpawns;
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    if (p == null || spawns.Count == 0 || p.transform.position.y > Arena.killY) continue;
                    p.Teleport(spawns[i % spawns.Count] + Vector3.up * 0.1f);
                    VFX.Ring(p.transform.position, 1.6f, new Color(1f, 1f, 1f) * 2f, 0.4f);
                }
            }
        }

        public void OnHeroDown(PlayerController p)
        {
            if (!InBattle || p == null) return;
            DamageNumbers.Spawn(p.transform.position + Vector3.up * 2.8f, "КАРТА БИТА", new Color(1f, 0.5f, 0.4f), 1.1f);
            if (p.Team == Team.Enemy) XpEarned += 10f + 6f * (p.Card != null ? p.Card.level : 1);
            Changed?.Invoke();
        }

        public void OnMobKilled(EnemyAI e)
        {
            if (!InBattle || e == null || e.Team != Team.Enemy) return;
            XpEarned += e.XpReward;
            Changed?.Invoke();
        }

        private IEnumerator EndRoutine(bool won)
        {
            battleOver = true;
            Won = won;
            gm.SetState(GameState.BattleEnd);
            Juice.HitStop(0.12f);
            AudioManager.Play(won ? SoundId.Victory : SoundId.Defeat);
            ShowBanner(won ? "ПОБЕДА!" : "Поражение...", 2.2f);
            yield return new WaitForSecondsRealtime(1.2f);

            // Подобрать оставшееся на доске золото и зелья.
            foreach (var pk in Pickup.All.ToArray())
            {
                if (pk == null) continue;
                if (pk.gold > 0) gm.AddGold(pk.gold);
                else if (pk.item != null) gm.AddToBag(pk.item);
                Destroy(pk.gameObject);
            }

            float rewardMul = IsRematch ? Trainer.rematchRewardMul : 1f;
            float baseXp = Trainer.rewardXp * rewardMul;
            float xp = won ? baseXp + XpEarned : (baseXp + XpEarned) * lossXpFraction;
            if (won)
            {
                GoldEarned = Mathf.RoundToInt(Trainer.rewardGold * rewardMul);
                gm.AddGold(GoldEarned);
            }
            else
            {
                GoldLost = Mathf.FloorToInt(gm.Gold * lostGoldFraction);
                if (GoldLost > 0) gm.TrySpendGold(GoldLost);
            }
            XpEarned = xp;
            foreach (var card in PlayerCards)
            {
                int levels = card.AddXp(xp);
                if (levels > 0)
                {
                    AudioManager.Play(SoundId.LevelUp);
                    // Новый уровень: золотой столб и конфетти над героем этой карты (или над доской).
                    Vector3 at = Arena != null ? Arena.center : Vector3.zero;
                    foreach (var p in gm.Players) if (p != null && p.Card == card) { at = p.transform.position; break; }
                    PixelFx.Confetti(at + Vector3.up * 0.5f, 40, 6f);
                    PixelFx.Rise(at, new Color(3f, 2.4f, 0.6f), 30, 0.6f, 3.5f, 0.09f);
                }
            }
            string res = won
                ? $"+{GoldEarned} золота   +{Mathf.RoundToInt(xp)} опыта картам"
                : $"−{GoldLost} золота   +{Mathf.RoundToInt(xp)} опыта (тренировка)";
            if (BattlePet != null && BattlePet.Def != null)
            {
                int petLevels = BattlePet.AddXp(xp);
                if (petLevels > 0)
                {
                    AudioManager.Play(SoundId.LevelUp);
                    res += "\n" + $"{BattlePet.Name}: уровень {BattlePet.level}!";
                }
            }
            ShowBanner((won ? (IsRematch ? "ПОБЕДА В РЕВАНШЕ!\n" : "ПОБЕДА!\n") :"Поражение...\n") + res, 3f);
            Changed?.Invoke();
            yield return new WaitForSecondsRealtime(2.6f);

            ClearBoard();

            // Повышение уровня: выбор урон / скорость / HP для каждой карты с очками.
            yield return LevelUpRoutine();

            // Региональный босс: выбор одной редкой карты.
            if (won && !IsRematch && Trainer.isRegionBoss && Trainer.bossChoices != null)
            {
                RewardChoices.Clear();
                foreach (var c in Trainer.bossChoices) if (c != null && !gm.HasCard(c)) RewardChoices.Add(c);
                if (RewardChoices.Count > 0)
                {
                    RewardCursor = 0;
                    inputGuard = Time.unscaledTime + 0.4f;
                    gm.SetState(GameState.CardReward);
                    Changed?.Invoke();
                    while (gm.State == GameState.CardReward) yield return null;
                    yield return LevelUpRoutine(); // новая карта приходит с очками прокачки
                }
            }

            // Назад в мир.
            var ui = DialogueUI.Instance;
            gm.SetState(GameState.Transition);
            if (ui != null) yield return ui.FadeTo(Color.black, 1f, 0.3f);
            Arena?.Destroy();
            Arena = null;
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetBattleBounds(null);
            BattleModifiers.Reset();
            gm.Players.Clear();
            gm.SetHeroActive(true, heroReturnPos);
            gm.ClearFocus();
            gm.RefreshRegionAtmosphere(true);
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetFocusOverride(null);
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.Snap();
            gm.SetState(GameState.Overworld);
            if (won) gm.OnBattleWon(); // яйца зреют, новый лот на аукционе
            gm.Save();
            if (ui != null) yield return ui.FadeTo(Color.black, 0f, 0.3f);

            var cb = onFinished;
            Trainer = null;
            onFinished = null;
            Changed?.Invoke();
            cb?.Invoke(won);
        }

        private void ClearBoard()
        {
            foreach (var p in gm.Players) if (p != null) Destroy(p.gameObject);
            foreach (var p in EnemyHeroes) if (p != null) Destroy(p.gameObject);
            EnemyHeroes.Clear();
            PetActor = null;
            foreach (var e in EnemyAI.All.ToArray()) if (e != null) { e.gameObject.SetActive(false); Destroy(e.gameObject); }
            foreach (var p in Projectile.All.ToArray()) if (p != null) { p.gameObject.SetActive(false); Destroy(p.gameObject); }
            gm.Players.Clear();
        }

        // ---------------- Повышение уровня ----------------
        /// <summary>Распределение очков всех карт колоды (после боя или из меню колоды).</summary>
        public IEnumerator LevelUpRoutine()
        {
            LevelUpQueue.Clear();
            foreach (var card in gm.Deck) if (card.unspent > 0) LevelUpQueue.Add(card);
            if (LevelUpQueue.Count == 0) yield break;
            StatCursor = 0;
            inputGuard = Time.unscaledTime + 0.4f;
            gm.SetState(GameState.LevelUp);
            Changed?.Invoke();
            while (gm.State == GameState.LevelUp) yield return null;
        }

        private PlayerInputSource MenuInput => EnsureFirstInput() ?? gm.HeroInput;

        private void UpdateLevelUp()
        {
            if (Time.unscaledTime < inputGuard) return;
            if (LevelUpQueue.Count == 0 || LevelUpQueue[0].unspent <= 0)
            {
                if (LevelUpQueue.Count > 0) LevelUpQueue.RemoveAt(0);
                if (LevelUpQueue.Count == 0) { gm.SetState(InBattle ? GameState.Transition : GameState.Overworld); Changed?.Invoke(); }
                return;
            }
            var input = MenuInput;
            int h = input.MenuHorizontal + input.MenuVertical;
            if (h != 0)
            {
                StatCursor = (StatCursor + h + 3) % 3;
                AudioManager.Play(SoundId.UiMove);
                Changed?.Invoke();
            }
            int direct = input.DirectSlot;
            if (direct >= 0 && direct < 3) { StatCursor = direct; SpendSelected(); }
            else if (input.ConfirmPressed) SpendSelected();
        }

        private void SpendSelected()
        {
            var card = LevelUpQueue[0];
            card.Spend((CardStat)StatCursor);
            AudioManager.Play(SoundId.Perk);
            inputGuard = Time.unscaledTime + 0.15f;
            Changed?.Invoke();
        }

        // ---------------- Редкая карта от босса ----------------
        private void UpdateReward()
        {
            if (Time.unscaledTime < inputGuard || RewardChoices.Count == 0) return;
            var input = MenuInput;
            int h = input.MenuHorizontal + input.MenuVertical;
            if (h != 0)
            {
                RewardCursor = (RewardCursor + h + RewardChoices.Count) % RewardChoices.Count;
                AudioManager.Play(SoundId.UiMove);
                Changed?.Invoke();
            }
            if (input.ConfirmPressed)
            {
                var cls = RewardChoices[RewardCursor];
                // Новая карта приходит на уровне лучшей карты колоды минус 1 — сразу пригодна в бою.
                int lvl = 1;
                foreach (var c in gm.Deck) lvl = Mathf.Max(lvl, c.level - 1);
                var card = HeroCard.Create(cls, lvl);
                card.unspent = lvl - 1;
                gm.AddCard(card);
                AudioManager.Play(SoundId.Victory);
                gm.ShowMessage($"Новая карта: {cls.displayName}!");
                RewardChoices.Clear();
                gm.SetState(GameState.Transition);
                Changed?.Invoke();
            }
        }

        private void ShowBanner(string text, float seconds)
        {
            Banner = text;
            BannerTime = Time.unscaledTime + seconds;
            Changed?.Invoke();
        }
    }
}
