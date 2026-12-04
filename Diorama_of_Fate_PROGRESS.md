# «Диорама судьбы» — что сделано и как продолжать

Сводка работы по приведению игры к сценарию `Diorama_of_Fate_Scenario_RU-v2.docx` (декабрь 2026).
Файл для передачи в новый чат: здесь решения, сделанное по этапам, ключевые файлы, способ проверки и что осталось.

- Проект: Unity 6000.0.85f2, URP, namespace `DungeonJam` (редакторские сборщики — `DungeonJam.EditorTools`).
- Ветка: `feature/card-world`. **Всё ниже НЕ закоммичено** (около 700 изменённых и новых файлов, много шума от пересборки префабов). Коммит — только по просьбе пользователя.
- Основная сцена: `Assets/_Game/Scenes/Game.unity`. Собирается меню **Tools/Dungeon/Build Diorama Game Scene** (`DungeonTemplateBuilder.BuildDioramaGameScene`). Карту собирает `DioramaMapBuilder` → `MapDiorama.prefab`.
- План работ: `C:\Users\Aset\.claude\plans\c-users-aset-downloads-dioram-jazzy-hopper-of-11bea2df-91fc-4725-8e7f-dbc0b1b00bd7.md`.

## Правила работы (от пользователя)

- Отвечать по-русски. Пользователь играет с геймпадом.
- Только оригинальный процедурный/воксельный контент, никаких сторонних ассетов.
- Коммит — только когда пользователь попросит; не переспрашивать «закоммитить?».
- После каждого этапа: проверка в Play Mode, затем пауза на плейтест пользователя.
- Перед Play Mode копировать `save.json` пользователя, после — вернуть. Сбросить `PlayerSettings.runInBackground` в false. Не править скрипты во время Play Mode.

## Решения по сценарию (итог опросников)

- Название «ДИОРАМА СУДЬБЫ». Пролог на воксельном чердаке: дождь, сундук, письмо отца, физический D20, вспышка — герой в деревне, «Голос Диорамы» отправляет к Борису.
- Мама → тётушка Дарья, соседка (id NPC "mom" сохранён).
- Отец проклят «единицей»; Незнакомец в маске на вершине — это отец. После победы маска рассыпается.
- Эпилог: диалог на вершине → золотая волна по 4 регионам → чердак, D20 сам ложится на 20 → выбор одной из 4 легендарных карт → свободная игра, отец без маски принимает реванш.
- Локации: деревня Тихий Ручей (0), Зелёный луг с мельницей Гордея (1), Пещера Эха (2), Вершина Вечного Мороза (3). Между деревней и лугом река с мостом, закрытым до победы над Борисом.
- Все 10 тренеров остаются, правило «2 победы до стража» тоже.
- Флюгер: отдельный D20 на погоду. Пещерные погоды: «Кристальный резонанс», «Подземный сквозняк», «Темнота».
- Лучник после 10 уровня стреляет магическими стрелами с рикошетом.
- Питомцы (6 видов), растут уровнями как карты, дубль → опыт. Аукцион с ботами в реальном времени, инкубатор зреет от побед, золото ускоряет.

## Этап 0. graphify

Граф кода в `graphify-out/` (обновлять: `/graphify Assets/_Game --update`).

## Этап 1. Карта (сделано, ждёт плейтеста)

- `DioramaMap/Editor/DioramaMapBuilder.cs`: ширина сетки 97, `Shift` = 25 клеток (`ShiftM` = 50 м) — горы сдвинуты на восток; задник (`DioramaBackdropBuilder`) и `DioramaGapFiller` берут `ShiftM`.
- Река x33–35 с деревянным мостом; ворота Бориса — заграждение `D_BridgeBarricade` (`GateSpec.wooden`).
- Луг x36–61: руины, пруд, поля, роща, мельница `D_Windmill` с флюгером `D_Weathervane`.
- Пещера x70–96: три зала, озеро, шахтный и кристальный мосты.
- `ValidateGates` при сборке проверяет, что стражей нельзя обойти.
- `SaveData.mapLayout` + `WorldProvider.LayoutVersion` (=2): позиция из старой раскладки не восстанавливается.
- Мировые координаты = (клетка + 0.5) · 2. Расстановка NPC, ворот, сундуков, живности — `DungeonTemplateBuilder.PlaceDioramaContent`.

## Этап 2. Сюжет (сделано, пролог и эпилог проверены)

- `Scripts/Story/AtticScene.cs` + `Editor/VoxelModels.Attic.cs` (префаб `W_Attic`, стоит в Game.unity на (-2000,0,0)).
- `Scripts/Story/StoryDirector.cs`: пролог (чердак → сундук → письмо → D20 → вспышка → деревня → «Голос Диорамы») и финал (reveal отца, золотая волна, чердак, D20=20, `BattleManager.OfferCards` легендарных карт, флаг `__finale`).
- `DiceRoll.Roll(..., force)`; `TrainerDefinition`: `challengeDialogue` + поля reveal; `TrainerNPC.Reveal()`, `Find(asset)`; отметка первой встречи `__met_<asset>` в `Defeated`.
- Тексты сценария пишет `DungeonTemplateBuilder.ApplyFateStory()` при каждой сборке сцены (правки в инспекторе теряются). Задания — `CreateStoryQuests()`: сюжет S1–S7 и побочные Q1_Neighbours, Q3_Lighthouse, Q4_RuinsCache, Q5_LakeChest, Q6_Egg.
- `MainMenu`: «ДИОРАМА СУДЬБЫ». `GameManager.Save` не пишет позицию героя на чердаке.

## Этап 3. Флюгер и погоды пещеры (сделано, проверено)

- `Battle/ArenaWeather.cs`: `CrystalResonance`, `UndergroundDraft` (в конце enum), `luckOrder`, `ForRoll` (1–7 / 8–13 / 14–20), `WaitForVane`, `Begin`.
- `Battle/WeathervaneSpin.cs`; `BattleManager.VaneRoutine` бросает D20 после облёта арены и крутит флюгер.
- `ArenaPrefabBuilder.UpdateWeatherSettings` (меню Tools/Dungeon/Update Arena Weather): пещера Темнота → Сквозняк → Резонанс, горы — метель.
- Резонанс: +1 рикошет снарядам Лучника/Мага/Барда (`PlayerCombat.Fire`, `Projectile.EnableRicochet`). Магические стрелы Лучника с 10 ур. — 2 рикошета.

## Этап 4. Питомцы (сделано, проверено)

Файлы `Scripts/Pets/`:
- `PetDefinition` (SO): имя, редкость, HP, урон, скорость, особенность (`PetTrait`), `BuildFighter(level)` — временный `EnemyDefinition` (+8% HP и +7% урона за уровень).
- `PetInstance`: уровень и опыт по кривой карты (`30 + (lvl-1)·25`), `DuplicateXp`.
- `PetBuddy`: анимация лап/головы/хвоста/крыльев и особенности.

| Питомец | Редкость | Особенность |
|---|---|---|
| Собака | обычный | Loyal — лечится, если её не бьют 3 с |
| Волк | обычный | Pack — +35% урона рядом с героем |
| Кабан | обычный | Charge — 30% оглушить |
| Тигр | редкий | Predator — +60% урона по целям < 40% HP |
| Медведь | редкий | ThickHide — −30% входящего урона |
| Дракон | легендарный | FireBreath — огненные шары с поджогом |

- В бою питомец — `EnemyAI` с `Team.Player`, спавн `BattleManager.SpawnPet` после мобов. `Health.AggroDistanceMul = 2.2` — ИИ бьёт питомца, только если он заметно ближе героя.
- Выбор на экране подготовки: LB / F по кругу (включая «без питомца»), хранится в `gm.ActivePetId`. HUD: строка на подготовке, панель над сумкой в бою, список в колоде.
- `GameManager`: `pets`, `Pets`, `AddPet` (дубль → опыт), `FindPet`. `SaveData.pets`, `activePet`.
- `EnemyAI`: `BonusDamageMul`, `Target`, событие `DealtDamage`, голубой замах у стороны игрока.
- Сборщик `CreatePets()`: модели `Editor/VoxelModels.Pets.cs`, префабы `Prefabs/Pets/`, ассеты `Data/Pets/Pet_*.asset`. Первая собака — награда за Q1_Neighbours (`QuestDefinition.rewardPet`).

## Этап 5. Аукцион и инкубатор (сделано, проверено)

Файлы:
- `Scripts/Pets/EggInstance.cs` — `EggInstance` и таблица `EggInfo`.
- `Scripts/Market/AuctionHouse.cs` — торги; `IncubatorStation.cs` — инкубатор; `CrowdMember.cs` — толпа.
- `Scripts/UI/MarketUI.cs` — окна (состояния `GameState.Auction` / `Incubator`, в конце enum).
- `Editor/VoxelModels.Market.cs` — помост, инкубатор, яйца; сборщик `DungeonTemplateBuilder.CreateMarket()`.

| Яйцо | Старт цены | Шаг | Созревает | Ускорение за победу | Кто вылупится |
|---|---|---|---|---|---|
| Обычное | 25 | 5 | 2 победы | 20 | собака, волк, кабан |
| Редкое | 70 | 10 | 3 победы | 45 | тигр, медведь |
| Легендарное | 180 | 20 | 5 побед | 90 | дракон |

- Торги: 3 бота (купец Савва, торговка Фрося, барин Аркадий) со скрытым лимитом, ставят с задержкой 1–2.4 с, «Пас!» на лимите. После ставки молоток через 6 с («Раз!.. Два!.. Продано!»). A/Enter +1 шаг, Y/Tab +3 шага, B/Esc — уйти (нельзя, пока лидируешь).
- Лот после продажи закрывается; новый появляется после выигранной партии (`GameManager.OnBattleWon`, вызывается в конце `BattleManager.EndRoutine`). Шанс редких/легендарных растёт с числом пройденных регионов.
- Инкубатор: 3 гнезда, A — ускорить золотом или вылупить; анимация вылупления и реплика питомца.
- Сохранение: `SaveData.eggs`, `auctionNoLot`, `auctionLot`, `auctionCooldown`, `eggsBought`, `eggsHatched`.
- Расстановка: помост (41.5, 2, 28.5), инкубатор (44.3, 2, 24.6), оба yaw 225 (лицом к камере). Аукционист `Villager_Auctioneer`, толпа `Villager_Crowd0..5`.
- Задание тётушки Q6_Egg «Яйцо с аукциона» (после Q1): `QuestObjective.BuyEggs` → `HatchEggs`, 40 золота.

## Этап 6. Карта, задания-онбординг, эффекты, звук, прицел, письмо (в работе)

План: `C:\Users\Aset\.claude\plans\d-unity-dungeon1-diorama-of-f-mossy-petal-of-fe3d8502-682f-4874-949d-89abb803cdae.md` (блоки 0–6).

- Блок 0 (сделан, проверен): тренеры больше не начинают бой сами. Заметив героя, окликают «Эй! Сыграем?» (4 с), вблизи — «[E / B] бросить вызов». Бой только по нажатию. `TrainerNPC.UpdateCallout`, `Challenge(bool rematch)`.
- Блок 1 (сделан): ветер `ProceduralAudio.AmbWind` — «коричневый» шум + мягкий шорох до ~900 Гц + тихий свист на пиках порывов (`Gust`, `BrownBed`); центр спектра ~300 Гц вместо ~3800 Гц. Громкость: библиотека 0.6→0.3, горы на карте 0.75→0.45, метель на арене ×0.5 и `AudioLowPassFilter` 700–2200 Гц по порыву. Слой ветра в `Ambient()` тоже переделан.
- Блок 2 (сделан, проверен):
  - Шрифты (SIL OFL 1.1, лицензии рядом) в `Assets/_Game/Resources/Fonts/`: Handjet — весь UI-текст (`GameFont.Get`, размер через `GameFont.Size`: ×1.12 + 3), Press Start 2P — заголовки (`GameFont.MakeTitle`: название в меню, регион, заголовки оверлеев, «Сын мой!») и подписи в мире (`WorldText`, `GameFont.WorldScale` 0.9). Pixelify Sans отвергнут: нет «П», странные «Е/Б/в».
  - Импорт: `Editor/UiAssetImport.cs` — `Resources/UI/*` спрайты Point без сжатия, шрифты HintedRaster.
  - Письмо: `Resources/UI/Parchment.png` (картинка пользователя), `DialogueUI.ShowLetter` (разворот листа, печать текста, подпись, A/Enter, удержание Esc/B). Текст — `DungeonTemplateBuilder.FatherLetter`, поля `StoryDirector.letterTitle/letterBody/letterSignature`. `Intro_Box` теперь только ответ Наследника.
  - Переполнение текста: `GameFont.Fit(text, full, max, min)` подбирает размер под высоту рамки до посимвольной печати — в письме, окне диалога и коротких репликах (`DialogueUI`). Проверено в 1920×1080.
  - Попутно: из рабочей копии пропала папка `Assets/_Game/Models` (удалена ~18:03 вне этой работы) — восстановлена из git по согласию пользователя, сцена пересобрана, у 588 префабов меши на месте.
- Блок 3 (сделан, проверен):
  - Стражи: `TrainerDefinition.storyQuest` + `sideQuestsAny`; `TrainerNPC.QuestRefusal` — отказ с причиной, подпись «Поручение: 0/1». Привязка в конце `CreateStoryQuests` (`Gate`): Борис — S2 + {Q1, Q3, Q6}; Гордей — S4 + {Q4}; Радим — S6 + {Q5}; Незнакомец — S7 + {Q7}.
  - Новые задания: `S0_FirstSteps` (обучение: тётушка → колода → журнал, 15 золота; S1 теперь после S0), `Q2_PetChoice` (после Q1: взять питомца в партию), `Q7_SummitChest` (Елисей, сундук `mountain_summit`).
  - Онбординг: `QuestObjective.DoAction` (флаги `__act_<id>` в storyFlags, `QuestManager.NotifyAction`: deck, journal, pet; map и aim — в блоках 4–5), `QuestStep.hint` — голубая строка с кнопкой в трекере, `QuestDefinition.tutorial` — такие задания трекер показывает первыми.
  - В сейве пользователя (игра пройдена) появятся S0, Q2 и Q7 — S0 будет первым в трекере, пока не открыть колоду и журнал и не поговорить с тётушкой.
- Блок 4 (сделан, проверен в Play Mode):
  - Рисунок карты: `DioramaMap/Editor/WorldMapBaker.cs` (меню *Tools/Dungeon/Bake World Map*, вызывается из сборки сцены) — по сетке `DioramaMapBuilder.GridForWorldMap()` 6 px на клетку, палитра пергамента, чернильные контуры обрывов и берегов → `Resources/UI/WorldMap.png`; `Resources/UI/WorldMapData.asset` (`Scripts/UI/WorldMapData.cs`): регион каждой клетки (пустота — по ближайшей суше), центры регионов, мельница.
  - `Scripts/UI/WorldMapUI.cs`: круглая мини-карта слева сверху (повёрнута как камера, центр — ГГ, «С» — север, подпись «M / R3 — карта»); большая карта — `GameState.Map`, кнопка **M / R3** (`PlayerInputSource.MapPressed`), закрыть M/R3/B/Esc/Tab. Фон — `Resources/UI/MapFrame.png` (пергамент с золотой рамкой, картинка пользователя). Справа список заданий: ↑/↓ — какое вести (`QuestManager.Pinned`), легенда значков.
  - Значки: соперник (меч, серый — побеждён), страж (корона), жители с делом (! / ?), неоткрытые сундуки, закрытые ворота (`DioramaWorld.GetGates`), лавка, аукцион, инкубатор, мельница. Кольцо — цель отслеживаемого задания (`QuestManager.CurrentStep`: NPC / сундук / ближайший соперник региона / страж / аукцион / инкубатор); на мини-карте прижимается к краю.
  - Туман: неоткрытый регион — чистый пергамент; следующий после побеждённого стража — полупрозрачный силуэт с «?»; при входе в регион — `GameManager.RevealRegion` («Открыт регион на карте: …», туман тает). Маска `SaveData.revealedRegions`; у старых сейвов открываются регионы, где уже есть победы.
  - S0 начинается шагом «Взгляни на карту Диорамы» (`DoAction map`, подсказка «M / R3 — карта»).
- Блок 5 (сделан, прицел виден в бою — подтвердил пользователь):
  - `Scripts/Player/AimIndicator.cs` — вешается в `PlayerCombat.Init` на героев людей, рисуется только у стрелков (не MeleeArc) в бою: бегущий пунктир по земле до стены/врага (SphereCast по `ArenaLayout.CombatMask`, линия до 15 м), красное кольцо на враге, в которого полетит выстрел, у Мага — пунктирный круг взрыва (`ExplosionRadius`). Без ввода прицела бледнее. Один динамический меш, материал Sprites/Default.
  - Довод на геймпаде: `PlayerCombat.AimDirection` — враг в конусе ±8° и до 20 м (`AssistAngle`, `AssistRange`); работает для обычного выстрела и веера Лучника. `PlayerInputSource.UsingGamepad` стал виртуальным (AnyInput — по последнему устройству, GamepadInput — всегда).
  - Онбординг: первый выстрел человека-стрелка → `NotifyAction("aim")`; в S2 первым шагом «В партии выстрели Лучником по сопернику» с подсказкой про стик/мышь и RT/ЛКМ.
- Блок 6 (сделан, проверен в Play Mode: эффекты сняты скриншотом с замедлением времени, полная партия без ошибок в консоли):
  - `Scripts/Core/PixelFx.cs` — пиксельные частицы-кубики: 4 постоянные ParticleSystem на сцену (Glow / Float — светятся HDR-цветом, Solid — обломки, Smoke — дым), материал — копия `theme.particleMaterial` с белым `_BaseColor` (яркость задаёт цвет). Системы зациклены (`loop`, без emission) — иначе через duration останавливаются и выпущенные кубики не рисуются. Готовые эффекты: `Burst`, `Cone`, `Rise`, `RingBurst`, `Smoke`, `Chunks` (+`PaletteOf` — цвета модели, у текстур — средний цвет через GPU 2×2), `Confetti`, `Pluses` (лечение), `Notes` (песнь), `Flash` (точечный свет, `LightFade`).
  - Снаряды (`Projectile`): след `TrailRenderer` цветом попадания (у огненного шара толще + угольки и дымок в полёте), щепки конусом назад при попадании + вспышка по цели; взрыв Мага — `Projectile.ExplosionFx`: огненные кубики, кольцо, дым, вспышка, подпалина `VFX.Scorch`.
  - Ближний бой: `VFX.Slash` теперь меш-полумесяц `SlashArc` по дуге удара (раскрывается и истончается, ширина = `stats.Arc`) + искры. Крит (`PlayerStats`): белые и золотые кубики, вспышка, кольцо. Смерть врага (`EnemyAI.OnDied`) — модель разлетается на воксели своих цветов (у стража больше и крупнее). Смерть карты героя (`PlayerController.OnDied`) — огонь, угольки вверх, дым, вспышка.
  - D20 (`DiceRoll`): при броске вспышка, свист и светящийся след; число «прыгает» (`PunchScale`); по результату `TierFx`: 1 — осколки, 2–9 — серый дымок, 10–14 — голубое кольцо кубиков, 15–19 — золотые искры и вспышка, 20 — ещё 8 лучей и конфетти.
  - Умения (`PlayerCombat`): огненное кольцо — огонь по краю и угольки; рывок, веер стрел, шаг тени, лечение (плюсики), призыв (кости и фиолетовый дым), святой щит (купол искр), корни (лозы из кубиков), песнь (ноты), удар после рывка (пыль).
  - Конфетти: сундук (`WorldChest`), вылупление (`IncubatorStation`, ещё скорлупа), новый уровень карты после боя (`BattleManager`, над героем этой карты).
- Этап 6 по плану сделан полностью; ждёт плейтеста с геймпадом.

## Этап 7. Главное меню на чердаке (сделано, проверено в Play Mode)

План: `C:\Users\Aset\.claude\plans\d-unity-dungeon1-diorama-of-f-elegant-hammock-of-488b0f16-a1e3-4cab-a339-59554fb134d3.md`.

- Отдельной сцены `MainMenu.unity` и `MainMenu.cs` больше нет. Меню — `Scripts/UI/AtticMenu.cs` в `Game.unity`, Game — первая сцена в сборке (`DungeonTemplateBuilder.UseAtticMenuScenes`).
- Пункты: Продолжить (серый без сейва) / Новая игра (при сейве — подтверждение) / Настройки / Выйти. Выделенный пункт — солнечный цвет, сдвиг, голубой ромб-D20. Уход: пункты по очереди влево, название и тень тают.
- Настройки — `Scripts/Core/GameSettings.cs` (PlayerPrefs): общая громкость, музыка, звуки, полный экран, разрешение, тряска экрана (`IsoCameraRig.Shake` смотрит на флаг).
- Запуск: `GameManager.MenuRequested` (сброс статиков в `ResetStatics`), `AtticStart` = Menu / HatchIntro / None. В меню сейв уже загружен, герой ждёт внизу шахты люка (`PlayerController.SetScripted`), карта спит (`SetOverworldActive(false)`), состояние `GameState.Menu` (HUD скрыт).
- «Продолжить» — `StoryDirector.ContinueFromHatch`: люк, подъём, проход к столу, касание диорамы, голубая вспышка, `GameManager.ArriveInWorld(SavedStart)`.
- «Новая игра» без сейва — сразу `IntroFromHatch`; поверх сейва — сейв стирается, сцена перезагружается с `HatchIntroRequested`. `IntroFromHatch`: подъём, солнце уходит за тучи (`AtticScene.ChangeWeather(0)`), дождь, дальше прежний пролог (`IntroFromChest`).
- Чердак (`VoxelModels.Attic`): стропила повёрнуты на 180° по Y, люк в полу у ближнего края (шахта, лестница, крышка `HatchLid` на петлях к +X), отдельное стекло окна, маркеры `HatchBottom/HatchTop/SunWindow/MenuFocus`.
- `AtticScene`: солнце/гроза (spot-луч, полосы `FX_Ray`, пыль `FX_PixelAdd`, цвет стекла, дождь, молнии, звук `AmbMeadow`/`AmbRain`), своя атмосфера в LateUpdate (тёмный фон без тумана, приглушённое солнце карты), `OpenHatch`, `ClimbOut` (поза `BlockyAnimator.Climb`), `WalkTo`. В эпилоге дождь стихает и выходит солнце.
- HUD и трекер заданий скрыты в катсценах на чердаке.
- На плейтест: геймпад в меню (стик/крестовина, A/B), звук и вид меню; полный экран и разрешение в редакторе не применяются — проверять в сборке.

## Как проверять (Unity CLI)

- Компиляция: `unity recompile --timeout 240`. Сборка сцены: `unity command script eval --timeout 600 --code 'UnityEditor.EditorApplication.ExecuteMenuItem("Tools/Dungeon/Build Diorama Game Scene"); return "R ok";'`. Вывод eval иногда пустой — возвращать строку с префиксом `R` и фильтровать `grep "^R"`. Ошибка «сервер Pipeline недоступен» сразу после перекомпиляции — просто повторить.
- Play Mode: `EditorApplication.isPlaying = true`, затем `Application.runInBackground = true; PlayerSettings.runInBackground = true;` (иначе время стоит, скриншоты чёрные). Скриншот: `unity command capture game_view --output-path <вне Assets>`.
- Прямой запуск Game.unity — новая игра с прологом; пролог пропускается удержанием Esc (`InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Escape))`, потом пустое состояние).
- `wasPressedThisFrame` от событий из eval не срабатывает — методы вызывать через reflection (`BattleRoutine`, `CyclePet`, `SpendSelected`, `AuctionHouse.Open/Begin/PlaceBid`, `IncubatorStation.Open/Hatch`).
- Сейв: `C:/Users/Aset/AppData/LocalLow/DefaultCompany/Dungeon1/save.json`. Резервная копия настоящего сейва пользователя: `C:/Users/Aset/AppData/Local/Temp/claude/s/458006477258/scratchpad/savebak/save_user.json` (перед Play Mode копировать, после — вернуть). Сейчас сейв восстановлен.

## Не проверено / на плейтест

- Кнопки на геймпаде (LB / F — смена питомца, A/Y/B на аукционе и в инкубаторе) — в тестах вызывались напрямую из кода.
- Огненные шары дракона глазами не видел (модель и урон проверены).
- Новое место вывески лота (на полотнище арки) — после последнего скриншота.
- У пользователя задание Q1_Neighbours активно: собака придёт после двух побед в деревне.

## Что дальше

- Плейтест всех 5 этапов пользователем с геймпадом, правки по отзывам.
- Коммит — когда пользователь попросит (исключения из git — см. память `git-workflow`).
