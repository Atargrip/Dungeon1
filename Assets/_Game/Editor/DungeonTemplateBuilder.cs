using DungeonJam.Diorama;
using DungeonJam.Diorama.EditorTools;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DungeonJam.EditorTools
{
// Генерирует весь шаблон: материалы, префабы-плейсхолдеры, данные (классы/враги/предметы/уровни),
// профиль пост-обработки, сцены MainMenu и Dungeon, настройки URP.
// Меню: Tools > Dungeon > Build Template. Batch: -executeMethod DungeonJam.EditorTools.DungeonTemplateBuilder.Build
//
// Префабы, материалы и сцены пересоздаются при каждом запуске.
// Ассеты данных (Data/*) и профиль Volume создаются только если их нет — ваши правки баланса сохраняются.
public static class DungeonTemplateBuilder
{
    private const string Root = "Assets/_Game";
    private const string MatDir = Root + "/Rendering/Materials";
    private const string PrefabDir = Root + "/Prefabs";
    private const string DataDir = Root + "/Data";
    private const string SceneDir = Root + "/Scenes";
    private const string MenuScenePath = SceneDir + "/MainMenu.unity";
    private const string GameScenePath = SceneDir + "/World.unity";
    /// <summary>Основная игровая сцена: карта-диорама (старая текстовая карта World.unity больше не грузится из меню).</summary>
    private const string DioramaGameScenePath = SceneDir + "/Game.unity";
    private const string LegacyScenePath = SceneDir + "/Dungeon.unity";
    private const string VolumePath = Root + "/Rendering/DungeonVolumeProfile.asset";
    private const string WorldVolumePath = Root + "/Rendering/WorldVolumeProfile.asset";
    private const string MapPath = DataDir + "/World/WorldMap.txt";

    private class Mats
    {
        public Material floorA, floorB, wall, pillar, torchStick, flame, gold, portal, stone, playerBody, ring, dark,
            skeleton, archer, golem, boss, eyes, arrow, fireball, bolt, merchant, merchantHat, pedestal, wood, item, vfx,
            metal, orbFire, orbSpark, orbStorm, shock, bowString, leather, particle;
    }

    private class Prefabs
    {
        public GameObject floorA, floorB, wall, pillar, torch, portal, shopKeeper, pedestal, chest;
        public Pickup gold, item;
        public PlayerController player;
        public EnemyAI skeleton, archer, golem, boss;
        public Projectile arrow, fireball, bolt, spark, storm, shockwave;
        public EquipmentPickup equipmentPickup;
        public GameObject sword, axe, hammer, shortBow, longBow, crossbow, fireStaff, sparkWand, stormStaff,
            leatherArmor, chainArmor, plateArmor;
        public GameObject warriorModel, archerModel, mageModel, legendModel;
        public LevelStyle pit, ruins, throne, throneGold;

        // «Наследие отца»: новые герои, жители, мир, доски-арены.
        public Projectile boneBolt, note, seed;
        public GameObject dagger, mace, lute, boneStaff, druidStaff;
        public GameObject rogueModel, clericModel, necroModel, druidModel, bardModel, heirModel, merchantModel;
        public GameObject[] villagers;
        public LevelStyle boardVillage, boardMeadow, boardForest;
        public GameObject table, dice, card;
        public WorldTheme world;
        public GameObject arenaMeadow, arenaCave, arenaMountain, arenaVillage;
        public GameObject portcullis, runeBarrier;
    }

    [MenuItem("Tools/Dungeon/Build Template")]
    public static void BuildFromMenu()
    {
        if (!EditorUtility.DisplayDialog("Dungeon Template",
                "Пересоздать префабы, материалы и сцены шаблона?\n(Данные баланса в Assets/_Game/Data не перезаписываются.)",
                "Собрать", "Отмена")) return;
        Build();
        EditorSceneManager.OpenScene(MenuScenePath);
    }

    public static void Build()
    {
        EnsureFolder(MatDir);
        EnsureFolder(ProceduralTextures.TexDir);
        EnsureFolder(PrefabDir + "/Enemies");
        EnsureFolder(PrefabDir + "/Tiles");
        EnsureFolder(PrefabDir + "/Projectiles");
        EnsureFolder(DataDir + "/Classes");
        EnsureFolder(DataDir + "/Enemies");
        EnsureFolder(DataDir + "/Items");
        EnsureFolder(DataDir + "/Levels");
        EnsureFolder(DataDir + "/Loot");
        EnsureFolder(DataDir + "/Equipment");
        EnsureFolder(DataDir + "/Perks");
        EnsureFolder(PrefabDir + "/Weapons");
        EnsureFolder(PrefabDir + "/Characters");
        EnsureFolder(PrefabDir + "/Props");
        EnsureFolder(DataDir + "/Styles");
        EnsureFolder(DataDir + "/Dialogue");
        EnsureFolder(DataDir + "/Trainers");
        EnsureFolder(DataDir + "/World");
        EnsureFolder(SceneDir);

        ProceduralAudio.Generate();
        var m = CreateMaterials();
        var p = CreatePrefabs(m);
        var data = CreateData(p, m);
        var profile = CreateVolumeProfile();
        var worldProfile = CreateWorldVolumeProfile();
        ConfigureUrp();
        BuildMenuScene(profile);
        BuildWorldScene(data, worldProfile);
        BuildDioramaGameScene(data, worldProfile);
        // Старая сцена подземелья больше не используется.
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LegacyScenePath) != null) AssetDatabase.DeleteAsset(LegacyScenePath);

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(DioramaGameScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true)
        };
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[DungeonTemplate] Шаблон собран. Откройте " + MenuScenePath + " и нажмите Play.");
    }

    // =====================================================================
    // Материалы
    // =====================================================================
    private static Mats CreateMaterials()
    {
        // Процедурные текстуры камня с картами нормалей (см. ProceduralTextures).
        var flagA = ProceduralTextures.Flagstones("Flagstones_A", 11, 2, new Color(0.46f, 0.43f, 0.4f), new Color(0.1f, 0.09f, 0.09f));
        var flagB = ProceduralTextures.Flagstones("Flagstones_B", 37, 3, new Color(0.4f, 0.4f, 0.42f), new Color(0.09f, 0.09f, 0.1f));
        var bricks = ProceduralTextures.Bricks("Bricks", 5, 6, 2, new Color(0.42f, 0.38f, 0.37f), new Color(0.13f, 0.12f, 0.12f));
        var blocks = ProceduralTextures.Bricks("Blocks", 23, 4, 1, new Color(0.45f, 0.43f, 0.42f), new Color(0.14f, 0.13f, 0.13f));

        return new Mats
        {
            floorA = Textured(Lit("Floor_A", Color.white, default, 0.35f), flagA, 1.2f),
            floorB = Textured(Lit("Floor_B", new Color(0.92f, 0.92f, 0.98f), default, 0.35f), flagB, 1.2f),
            wall = Textured(Lit("Wall", Color.white, default, 0.2f), bricks, 1.4f),
            pillar = Textured(Lit("Pillar", Color.white, default, 0.25f), blocks, 1.2f),
            stone = Textured(Lit("Stone", new Color(0.85f, 0.85f, 0.95f), default, 0.25f), blocks, 1.2f),
            torchStick = Lit("TorchStick", new Color(0.25f, 0.15f, 0.08f)),
            flame = Lit("Flame", new Color(1f, 0.6f, 0.2f), new Color(6f, 2.6f, 0.6f)),
            gold = Lit("Gold", new Color(1f, 0.78f, 0.2f), new Color(2.2f, 1.5f, 0.2f), 0.8f, 0.9f),
            portal = Lit("Portal", new Color(0.1f, 0.3f, 0.5f), new Color(0.3f, 1.6f, 3.2f)),
            playerBody = Lit("PlayerBody", Color.white, default, 0.3f),
            ring = Lit("PlayerRing", Color.white, Color.white),
            dark = Lit("Dark", new Color(0.05f, 0.05f, 0.06f)),
            skeleton = Lit("Enemy_Skeleton", new Color(0.78f, 0.75f, 0.65f)),
            archer = Lit("Enemy_Archer", new Color(0.45f, 0.35f, 0.55f)),
            golem = Lit("Enemy_Golem", new Color(0.35f, 0.33f, 0.3f)),
            boss = Lit("Enemy_Boss", new Color(0.3f, 0.08f, 0.1f), default, 0.4f),
            eyes = Lit("Eyes", Color.red, new Color(4f, 0.3f, 0.1f)),
            arrow = Lit("Proj_Arrow", new Color(0.9f, 1f, 0.8f), new Color(1.5f, 2.5f, 1.2f)),
            fireball = Lit("Proj_Fireball", new Color(1f, 0.5f, 0.1f), new Color(5f, 1.6f, 0.3f)),
            bolt = Lit("Proj_Bolt", new Color(0.5f, 1f, 0.3f), new Color(1.2f, 3.5f, 0.6f)),
            merchant = Lit("Merchant", new Color(0.35f, 0.15f, 0.45f)),
            merchantHat = Lit("MerchantHat", new Color(0.9f, 0.7f, 0.2f), new Color(0.6f, 0.4f, 0.05f)),
            pedestal = Lit("Pedestal", new Color(0.3f, 0.27f, 0.3f)),
            wood = Lit("Wood", new Color(0.35f, 0.2f, 0.1f)),
            item = Lit("ItemPickup", Color.white, Color.white),
            vfx = Unlit("VFX_Unlit", Color.white),
            metal = Lit("Metal", new Color(0.62f, 0.62f, 0.66f), default, 0.65f, 0.85f),
            orbFire = Lit("Orb_Fire", new Color(1f, 0.5f, 0.1f), new Color(5f, 1.8f, 0.3f)),
            orbSpark = Lit("Orb_Spark", new Color(0.7f, 0.4f, 1f), new Color(2.5f, 1.2f, 5f)),
            orbStorm = Lit("Orb_Storm", new Color(0.4f, 0.8f, 1f), new Color(0.8f, 2.8f, 5f)),
            shock = Lit("Proj_Shockwave", new Color(1f, 0.6f, 0.2f), new Color(4f, 1.8f, 0.4f)),
            bowString = Lit("BowString", new Color(0.9f, 0.88f, 0.8f)),
            leather = Lit("Leather", new Color(0.45f, 0.28f, 0.15f), default, 0.25f),
            particle = ParticleMat("Particles_HDR", new Color(2.5f, 2.5f, 2.5f))
        };
    }

    private static Material ParticleMat(string name, Color hdr)
    {
        var mat = LoadOrCreateMaterial(name, "Universal Render Pipeline/Particles/Unlit");
        mat.SetColor("_BaseColor", hdr);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Lit(string name, Color baseColor, Color emission = default, float smoothness = 0.15f, float metallic = 0f)
    {
        var mat = LoadOrCreateMaterial(name, "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        // Эмиссия включена у всех — враги «светятся» при замахе через _EmissionColor.
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Textured(Material mat, ProceduralTextures.Result tex, float bumpScale)
    {
        mat.SetTexture("_BaseMap", tex.albedo);
        mat.SetTexture("_BumpMap", tex.normal);
        mat.SetFloat("_BumpScale", bumpScale);
        mat.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Unlit(string name, Color color)
    {
        var mat = LoadOrCreateMaterial(name, "Universal Render Pipeline/Unlit");
        mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreateMaterial(string name, string shaderName)
    {
        string path = $"{MatDir}/{name}.mat";
        var shader = Shader.Find(shaderName);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader) mat.shader = shader;
        return mat;
    }

    // =====================================================================
    // Префабы
    // =====================================================================
    private static Prefabs CreatePrefabs(Mats m)
    {
        var p = new Prefabs();

        // --- Блочная палитра и стили этажей (тайлы, свет, декор) ---
        var P = VoxelModels.CreatePalette();
        var W = VoxelModels.CreateWorldPalette();
        CreateStyles(p, P);
        DeleteLegacyTiles();
        CreateWorldPrefabs(p, P, W);
        CreateBoardStyles(p, P, W);
        // Арены-диорамы: блоки — каждый раз, сами арены — один раз (дальше правятся руками).
        var arenas = ArenaPrefabBuilder.Build(false);
        p.arenaMeadow = arenas.meadow;
        p.arenaCave = arenas.cave;
        p.arenaMountain = arenas.mountain;
        p.arenaVillage = arenas.village;

        // --- Портал ---
        {
            var go = new GameObject("Portal");
            var portal = go.AddComponent<Portal>();
            portal.discRenderer = VoxelModels.PortalParts(go.transform);
            portal.openColor = new Color(2.4f, 0.9f, 4.2f);
            portal.portalLight = AddLight(go.transform, "Light", new Vector3(0f, 1.5f, 0f), new Color(0.7f, 0.4f, 1f), 5f, 9f);
            p.portal = SaveGo(go, "Portal");
        }

        // --- Магазин ---
        {
            var go = new GameObject("ShopKeeper");
            go.AddComponent<ShopKeeper>();
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1f, 0f);
            col.height = 2f;
            col.radius = 0.5f;
            VoxelModels.Merchant("Merchant").transform.SetParent(go.transform, false);
            AddLight(go.transform, "Lantern", new Vector3(0f, 3.5f, 1.5f), new Color(1f, 0.85f, 0.5f), 3f, 11f);
            p.shopKeeper = SaveGo(go, "ShopKeeper");
        }
        {
            var go = new GameObject("ShopPedestal");
            var ped = go.AddComponent<ShopPedestal>();
            VoxelModels.PedestalParts(go.transform);
            var pcol = go.AddComponent<BoxCollider>();
            pcol.center = new Vector3(0f, 0.5f, 0f);
            pcol.size = new Vector3(0.9f, 1f, 0.9f);
            var anchor = new GameObject("ItemAnchor").transform;
            anchor.SetParent(go.transform, false);
            anchor.localPosition = new Vector3(0f, 1.5f, 0f);
            ped.itemAnchor = anchor;
            p.pedestal = SaveGo(go, "ShopPedestal");
        }

        // --- Сундук ---
        {
            var go = new GameObject("Chest");
            var chest = go.AddComponent<Chest>();
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.45f, 0f);
            col.size = new Vector3(1.3f, 0.9f, 0.9f);
            chest.lid = VoxelModels.ChestParts(go.transform);
            p.chest = SaveGo(go, "Chest");
        }

        // --- Подбираемое ---
        {
            var go = new GameObject("GoldCoin");
            var pick = go.AddComponent<Pickup>();
            pick.gold = 1;
            pick.magnetRadius = 5f;
            pick.visualRenderer = VoxelModels.CoinParts(go.transform);
            p.gold = SaveGo(go, "GoldCoin").GetComponent<Pickup>();
        }
        {
            var go = new GameObject("ItemPickup");
            var pick = go.AddComponent<Pickup>();
            pick.gold = 0;
            pick.magnetRadius = 0f;
            pick.collectRadius = 1f;
            pick.visualRenderer = new VoxelKit.VB()
                .Box(Vector3.zero, new Vector3(0.3f, 0.3f, 0.3f), m.item, new Vector3(45f, 45f, 0f))
                .Box(Vector3.zero, new Vector3(0.18f, 0.44f, 0.18f), m.item, new Vector3(0f, 45f, 0f))
                .Spawn("Obj_ItemGem", "Gem", go.transform, default, ShadowCastingMode.Off);
            p.item = SaveGo(go, "ItemPickup").GetComponent<Pickup>();
        }

        // --- Снаряды ---
        p.arrow = MakeProjectile("Arrow", PrimitiveType.Cube, new Vector3(0.1f, 0.1f, 0.8f), m.arrow, new Color(1.5f, 2.5f, 1.2f), 0.2f, null);
        p.fireball = MakeProjectile("Fireball", PrimitiveType.Sphere, Vector3.one * 0.5f, m.fireball, new Color(5f, 1.6f, 0.3f), 0.3f, new Color(1f, 0.5f, 0.15f));
        p.bolt = MakeProjectile("EnemyBolt", PrimitiveType.Sphere, Vector3.one * 0.35f, m.bolt, new Color(1.2f, 3.5f, 0.6f), 0.22f, new Color(0.4f, 1f, 0.3f));
        p.spark = MakeProjectile("Spark", PrimitiveType.Sphere, Vector3.one * 0.28f, m.orbSpark, new Color(2.5f, 1.2f, 5f), 0.2f, new Color(0.7f, 0.4f, 1f));
        p.storm = MakeProjectile("StormOrb", PrimitiveType.Sphere, Vector3.one * 0.6f, m.orbStorm, new Color(0.8f, 2.8f, 5f), 0.35f, new Color(0.4f, 0.8f, 1f));
        p.shockwave = MakeProjectile("Shockwave", PrimitiveType.Cube, new Vector3(1.8f, 0.25f, 0.35f), m.shock, new Color(4f, 1.8f, 0.4f), 0.7f, new Color(1f, 0.6f, 0.2f));
        p.boneBolt = MakeProjectile("BoneBolt", PrimitiveType.Cube, new Vector3(0.16f, 0.16f, 0.6f), P.glowPurple, new Color(2f, 0.8f, 4f), 0.22f, new Color(0.7f, 0.35f, 1f));
        p.note = MakeProjectile("Note", PrimitiveType.Cube, new Vector3(0.3f, 0.3f, 0.1f), P.glowGold, new Color(3f, 1.8f, 3f), 0.25f, new Color(1f, 0.6f, 1f));
        p.seed = MakeProjectile("Seed", PrimitiveType.Sphere, Vector3.one * 0.32f, P.glowGreen, new Color(0.8f, 3f, 0.6f), 0.22f, new Color(0.5f, 1f, 0.4f));

        // --- Модели оружия и брони (+Z — вдоль оружия, точка хвата в начале координат) ---
        p.sword = Model("Sword", t => VoxelModels.Sword(t));
        p.axe = Model("Axe", VoxelModels.Axe);
        p.hammer = Model("Hammer", VoxelModels.Hammer);
        p.shortBow = Model("ShortBow", t => VoxelModels.Bow(t, 0.5f, "W_ShortBow"));
        p.longBow = Model("LongBow", t => VoxelModels.Bow(t, 0.75f, "W_LongBow"));
        p.crossbow = Model("Crossbow", VoxelModels.Crossbow);
        p.fireStaff = Model("FireStaff", t => VoxelModels.Staff(t, "W_FireStaff", 1.05f, m.orbFire, new Color(1f, 0.5f, 0.15f)));
        p.sparkWand = Model("SparkWand", t => VoxelModels.Staff(t, "W_SparkWand", 0.4f, m.orbSpark, new Color(0.7f, 0.4f, 1f)));
        p.stormStaff = Model("StormStaff", t => VoxelModels.Staff(t, "W_StormStaff", 1.15f, m.orbStorm, new Color(0.4f, 0.8f, 1f)));
        p.leatherArmor = Model("LeatherArmor", t => VoxelModels.Armor(t, "W_LeatherArmor", P.leather, false));
        p.chainArmor = Model("ChainArmor", t => VoxelModels.Armor(t, "W_ChainArmor", P.iron, false));
        p.plateArmor = Model("PlateArmor", t => VoxelModels.Armor(t, "W_PlateArmor", P.steel, true));

        // --- Модели героев (кости для BlockyAnimator, оружие — в HandR) ---
        p.warriorModel = VoxelKit.SavePrefab(VoxelModels.Knight("Warrior", P.steel, P.gold, P.clothRed, P.clothRed, P.glowOrange, true, true), $"{PrefabDir}/Characters/Warrior.prefab");
        p.mageModel = VoxelKit.SavePrefab(VoxelModels.Mage("Mage"), $"{PrefabDir}/Characters/Mage.prefab");
        p.archerModel = VoxelKit.SavePrefab(VoxelModels.Archer("Archer"), $"{PrefabDir}/Characters/Archer.prefab");
        p.legendModel = VoxelKit.SavePrefab(VoxelModels.Knight("Legend", P.gold, P.clothWhite, P.clothWhite, P.clothRed, P.glowWhite, true, true), $"{PrefabDir}/Characters/Legend.prefab");
        CreateHeroModels(p, P, W);

        // --- Снаряжение на земле ---
        {
            var go = new GameObject("EquipmentPickup");
            var ep = go.AddComponent<EquipmentPickup>();
            var anchor = new GameObject("VisualAnchor").transform;
            anchor.SetParent(go.transform, false);
            anchor.localPosition = new Vector3(0f, 0.4f, 0f);
            var beam = Prim(PrimitiveType.Cylinder, "Beam", go.transform, new Vector3(0f, 1.2f, 0f), new Vector3(0.06f, 1.2f, 0.06f), m.vfx);
            beam.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            ep.visualAnchor = anchor;
            ep.beamRenderer = beam.GetComponent<Renderer>();
            ep.beamLight = AddLight(go.transform, "Light", new Vector3(0f, 1f, 0f), Color.white, 3f, 4.5f);
            p.equipmentPickup = SaveGo(go, "EquipmentPickup").GetComponent<EquipmentPickup>();
        }

        // --- Игрок ---
        {
            var go = new GameObject("Player");
            var cc = go.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1f, 0f);
            cc.height = 2f;
            cc.radius = 0.4f;
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.05f;
            var hp = go.AddComponent<Health>();
            hp.team = Team.Player;
            hp.invulnerableAfterHit = 0.5f;
            go.AddComponent<PlayerCombat>();
            go.AddComponent<Inventory>();
            go.AddComponent<PlayerStats>();
            go.AddComponent<Equipment>();
            go.AddComponent<PlayerProgression>();
            var pc = go.AddComponent<PlayerController>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            var body = Prim(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 1f, 0f), new Vector3(0.8f, 1f, 0.8f), m.playerBody);
            var weaponAnchor = new GameObject("WeaponAnchor").transform;
            weaponAnchor.SetParent(visual, false);
            weaponAnchor.localPosition = new Vector3(0.45f, 1f, 0.05f);
            var weaponCube = Prim(PrimitiveType.Cube, "Weapon", weaponAnchor, new Vector3(0f, 0f, 0.35f), new Vector3(0.12f, 0.12f, 0.8f), m.stone);
            pc.weaponAnchor = weaponAnchor;
            pc.weaponRenderer = weaponCube.GetComponent<Renderer>();
            var ring = Prim(PrimitiveType.Cylinder, "Ring", go.transform, new Vector3(0f, 0.03f, 0f), new Vector3(1.4f, 0.015f, 1.4f), m.ring);
            AddLight(go.transform, "Lantern", new Vector3(0f, 4f, 0f), new Color(1f, 0.82f, 0.6f), 6f, 13f);

            pc.visual = visual;
            pc.bodyRenderer = body.GetComponent<Renderer>();
            pc.ringRenderer = ring.GetComponent<Renderer>();
            p.player = SaveGo(go, "Player").GetComponent<PlayerController>();
        }

        // --- Враги ---
        p.skeleton = MakeEnemy("Skeleton", VoxelModels.Skeleton("Skeleton", false, 1f), 0.4f, 1.9f);
        p.archer = MakeEnemy("SkeletonArcher", VoxelModels.Skeleton("SkeletonArcher", true, 0.95f), 0.35f, 1.8f);
        p.golem = MakeEnemy("Golem", VoxelModels.Golem("Golem", 1.1f), 0.8f, 2.1f);
        p.boss = MakeEnemy("CryptLord", VoxelModels.CryptLord("CryptLord", 1.45f), 1.2f, 3.2f);
        return p;
    }

    // =====================================================================
    // Стили этажей: тайлы, свет и декор (блочные модели из VoxelModels)
    // =====================================================================
    private static void CreateStyles(Prefabs p, VoxelModels.Pal P)
    {
        Color teal = new Color(0.35f, 0.9f, 1f), orange = new Color(1f, 0.55f, 0.22f), gold = new Color(1f, 0.75f, 0.35f);

        // Этаж 1 «Яма отбросов»: мшистый серый камень, мокрые плиты, лужи, кости, бирюзовые огни.
        var pit = Asset<LevelStyle>($"{DataDir}/Styles/Style_Pit.asset", out _);
        pit.floorTiles = new[]
        {
            VoxelModels.Floor("Pit", "A", 11, new[] { P.floorPit, P.floorPit, P.floorPitCrack }),
            VoxelModels.Floor("Pit", "B", 12, new[] { P.floorPit, P.floorPitMoss }),
            VoxelModels.Floor("Pit", "C", 13, new[] { P.floorPitWet, P.floorPit }, P.water, 0.22f),
            VoxelModels.Floor("Pit", "D", 14, new[] { P.floorPitMoss, P.floorPitMoss, P.floorPit }, null, 0f, P.moss, 0.5f),
        };
        pit.wallTiles = new[]
        {
            VoxelModels.Wall("Pit", "A", 21, P.stoneBrickMoss, null, P.blocks, P.moss),
            VoxelModels.Wall("Pit", "B", 22, P.stoneBrick, null, P.blocks, P.moss),
            VoxelModels.Wall("Pit", "C", 23, P.stoneBrick, P.stoneBrickMoss, P.stoneBrick, P.moss),
        };
        pit.pillars = new[]
        {
            VoxelModels.Pillar("Pit", "A", 31, P.stoneBrick, P.blocks, P.moss, P.flameTeal, teal, false),
            VoxelModels.Pillar("Pit", "B", 32, P.stoneBrickMoss, P.blocks, P.moss, P.flameTeal, teal, true),
        };
        pit.torches = new[] { VoxelModels.WallTorch("Pit", P.flameTeal, teal), VoxelModels.Brazier("Pit", P.flameTeal, teal) };
        pit.floorDecor = new[]
        {
            VoxelModels.BonePile("Pit_Bones_A", 41), VoxelModels.BonePile("Pit_Bones_B", 42), VoxelModels.Rubble("Pit_Rubble", 43, P.stoneBrick),
            VoxelModels.Puddle("Pit_Puddle_A", 44), VoxelModels.Puddle("Pit_Puddle_B", 45), VoxelModels.MossPatch("Pit_Moss", 46, P.moss),
            VoxelModels.Mushrooms("Pit_Mushrooms", 47),
        };
        pit.floorObstacles = new[] { VoxelModels.BrokenPillar("Pit_BrokenPillar", P.stoneBrickMoss, P.blocks), VoxelModels.Crate("Pit_Crate") };
        pit.wallDecor = new[] { VoxelModels.Chains("Pit_Chains"), VoxelModels.IronBars("Pit_Bars") };
        pit.exitDecor = null;
        pit.decorDensity = 1.2f; pit.obstacleDensity = 0.8f; pit.wallDecorChance = 0.12f;

        // Этаж 2 «Затопленные пещеры»: заросшие руины, лианы, вода, деревья, ящики и бочки, оранжевые факелы, фиолетовые руны.
        var ruins = Asset<LevelStyle>($"{DataDir}/Styles/Style_Ruins.asset", out _);
        ruins.floorTiles = new[]
        {
            VoxelModels.Floor("Ruins", "A", 51, new[] { P.cobble, P.cobbleMoss }),
            VoxelModels.Floor("Ruins", "B", 52, new[] { P.cobbleMoss, P.grass }),
            VoxelModels.Floor("Ruins", "C", 53, new[] { P.cobble, P.cobbleMoss }, P.water, 0.25f),
            VoxelModels.Floor("Ruins", "D", 54, new[] { P.grass, P.grass, P.cobbleMoss }, null, 0f, P.leavesLight, 0.4f),
        };
        ruins.wallTiles = new[]
        {
            VoxelModels.Wall("Ruins", "A", 61, P.ruinStone, null, P.ruinStoneMoss, P.moss, P.leaves),
            VoxelModels.Wall("Ruins", "B", 62, P.ruinStoneMoss, null, P.ruinStone, P.moss, P.leavesLight),
            VoxelModels.Wall("Ruins", "C", 63, P.redBrick, P.ruinStone, P.ruinStoneMoss, P.moss, P.leaves),
        };
        ruins.pillars = new[]
        {
            VoxelModels.Pillar("Ruins", "A", 71, P.ruinStone, P.ruinStoneMoss, P.moss, P.flameOrange, orange, false),
            VoxelModels.Pillar("Ruins", "B", 72, P.ruinStoneMoss, P.ruinStone, P.moss, P.flameOrange, orange, true),
        };
        ruins.torches = new[] { VoxelModels.WallTorch("Ruins", P.flameOrange, orange), VoxelModels.Brazier("Ruins", P.flameOrange, orange) };
        ruins.floorDecor = new[]
        {
            VoxelModels.Roots("Ruins_Roots", 81), VoxelModels.Bush("Ruins_Bush", 82), VoxelModels.MossPatch("Ruins_Moss", 83, P.moss),
            VoxelModels.Puddle("Ruins_Puddle", 84), VoxelModels.Mushrooms("Ruins_Mushrooms", 85), VoxelModels.RuneSlab("Ruins_RuneSlab"),
        };
        ruins.floorObstacles = new[]
        {
            VoxelModels.Crate("Ruins_Crate"), VoxelModels.Barrel("Ruins_Barrel"), VoxelModels.Tree("Ruins_Tree", 86),
            VoxelModels.BrokenPillar("Ruins_BrokenPillar", P.ruinStoneMoss, P.ruinStone),
        };
        ruins.wallDecor = new[] { VoxelModels.WallVines("Ruins_Vines", 87), VoxelModels.Banner("Ruins_Banner", P.clothGreen) };
        ruins.exitDecor = null;
        ruins.decorDensity = 1.3f; ruins.obstacleDensity = 1.1f; ruins.wallDecorChance = 0.16f;

        // Этаж 3 «Тронный зал»: тёмный кирпич с красной полосой, колонны с фонарями, решётки, бирюзовое пламя, трон.
        var throne = Asset<LevelStyle>($"{DataDir}/Styles/Style_Throne.asset", out _);
        var throneFloors = new[]
        {
            VoxelModels.Floor("Throne", "A", 91, new[] { P.floorThrone }),
            VoxelModels.Floor("Throne", "B", 92, new[] { P.floorThrone, P.floorThroneCrack }),
            VoxelModels.Floor("Throne", "C", 93, new[] { P.floorThroneMoss, P.floorThrone }, null, 0f, P.moss, 0.3f),
        };
        throne.floorTiles = throneFloors;
        throne.wallTiles = new[]
        {
            VoxelModels.Wall("Throne", "A", 101, P.darkBrick, P.redBrick, P.blocks, P.moss),
            VoxelModels.Wall("Throne", "B", 102, P.darkBrickMoss, null, P.blocks, P.moss),
            VoxelModels.Wall("Throne", "C", 103, P.darkBrick, null, P.blocks),
        };
        throne.pillars = new[]
        {
            VoxelModels.Pillar("Throne", "A", 111, P.darkBrick, P.blocks, null, P.flameTeal, teal, false),
            VoxelModels.Pillar("Throne", "B", 112, P.darkBrick, P.blocks, P.moss, P.flameTeal, teal, true),
        };
        throne.torches = new[]
        {
            VoxelModels.HangingLantern("Throne", P.flameTeal, teal), VoxelModels.Brazier("Throne", P.flameTeal, teal), VoxelModels.WallTorch("Throne", P.flameTeal, teal),
        };
        throne.floorDecor = new[]
        {
            VoxelModels.BonePile("Throne_Bones", 121), VoxelModels.Candles("Throne_Candles", 122), VoxelModels.Rubble("Throne_Rubble", 123, P.blocks),
            VoxelModels.Puddle("Throne_Puddle", 124),
        };
        throne.floorObstacles = new[] { VoxelModels.BrokenPillar("Throne_BrokenPillar", P.darkBrick, P.blocks), VoxelModels.Barrel("Throne_Barrel") };
        throne.wallDecor = new[] { VoxelModels.Chains("Throne_Chains"), VoxelModels.IronBars("Throne_Bars"), VoxelModels.Banner("Throne_Banner", P.clothRed) };
        throne.exitDecor = VoxelModels.Throne("Throne_Seat", P.blocks, P.iron, P.flameTeal, P.clothBoss, teal);
        throne.decorDensity = 0.9f; throne.obstacleDensity = 0.7f; throne.wallDecorChance = 0.18f;

        // Пролог: тот же тронный зал во всём великолепии — золото, свечи, тёплый свет.
        var gold2 = Asset<LevelStyle>($"{DataDir}/Styles/Style_ThroneGold.asset", out _);
        gold2.floorTiles = new[] { throneFloors[0], throneFloors[1] };
        gold2.wallTiles = new[]
        {
            VoxelModels.Wall("ThroneGold", "A", 131, P.darkBrick, P.redBrick, P.gold),
            VoxelModels.Wall("ThroneGold", "B", 132, P.darkBrick, null, P.gold),
        };
        gold2.pillars = new[]
        {
            VoxelModels.Pillar("ThroneGold", "A", 141, P.darkBrick, P.gold, null, P.flameGold, gold, true),
            VoxelModels.Pillar("ThroneGold", "B", 142, P.darkBrick, P.gold, null, P.flameGold, gold, false),
        };
        gold2.torches = new[]
        {
            VoxelModels.HangingLantern("ThroneGold", P.flameGold, gold), VoxelModels.Brazier("ThroneGold", P.flameGold, gold), VoxelModels.WallTorch("ThroneGold", P.flameGold, gold),
        };
        gold2.floorDecor = new[] { VoxelModels.Candles("Gold_Candles_A", 151), VoxelModels.Candles("Gold_Candles_B", 152) };
        gold2.floorObstacles = new GameObject[0];
        gold2.wallDecor = new[] { VoxelModels.Banner("Gold_Banner", P.clothRed) };
        gold2.exitDecor = VoxelModels.Throne("Throne_Gold", P.blocks, P.gold, P.flameGold, P.clothRed, gold);
        gold2.decorDensity = 0.6f; gold2.obstacleDensity = 0f; gold2.wallDecorChance = 0.25f;

        Dirty(pit, ruins, throne, gold2);
        p.pit = pit; p.ruins = ruins; p.throne = throne; p.throneGold = gold2;

        // Запасной набор темы (если у уровня нет стиля) — «Яма».
        p.floorA = pit.floorTiles[0];
        p.floorB = pit.floorTiles[1];
        p.wall = pit.wallTiles[0];
        p.pillar = pit.pillars[0];
        p.torch = pit.torches[0];
    }

    // Старые тайлы из примитивов больше не используются.
    private static void DeleteLegacyTiles()
    {
        foreach (var n in new[] { "Floor_A", "Floor_B", "Wall", "Pillar", "Torch" })
        {
            string path = $"{PrefabDir}/Tiles/{n}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) AssetDatabase.DeleteAsset(path);
        }
    }

    // =====================================================================
    // «Наследие отца»: модели героев и жителей
    // =====================================================================
    private static GameObject SaveCharacter(GameObject go, string name) => VoxelKit.SavePrefab(go, $"{PrefabDir}/Characters/{name}.prefab");

    private static void CreateHeroModels(Prefabs p, VoxelModels.Pal P, VoxelModels.WPal W)
    {
        p.rogueModel = SaveCharacter(VoxelModels.Rogue("Rogue"), "Rogue");
        p.clericModel = SaveCharacter(VoxelModels.Cleric("Cleric"), "Cleric");
        p.necroModel = SaveCharacter(VoxelModels.Necromancer("Necromancer"), "Necromancer");
        p.druidModel = SaveCharacter(VoxelModels.Druid("Druid"), "Druid");
        p.bardModel = SaveCharacter(VoxelModels.Bard("Bard"), "Bard");
        p.merchantModel = SaveCharacter(VoxelModels.Merchant("Merchant"), "Merchant");
        p.heirModel = SaveCharacter(VoxelModels.Villager("Heir", new VoxelModels.Look
        {
            hair = P.leatherDark, shirt = W.clothBlue, pants = W.clothBrown, accent = P.leather, backpack = true
        }), "Heir");

        // Оружие новых героев (только визуал в руке).
        p.dagger = Model("Dagger", VoxelModels.Dagger);
        p.mace = Model("Mace", VoxelModels.Mace);
        p.lute = Model("Lute", VoxelModels.Lute);
        p.boneStaff = Model("BoneStaff", t => VoxelModels.Staff(t, "W_BoneStaff", 1.1f, P.glowPurple, new Color(0.7f, 0.35f, 1f)));
        p.druidStaff = Model("DruidStaff", t => VoxelModels.Staff(t, "W_DruidStaff", 1.1f, P.glowGreen, new Color(0.5f, 1f, 0.4f)));

        // Жители-игроки: по модели на каждого тренера (индексы = цифры на карте мира) + безымянный житель.
        var looks = new (string id, VoxelModels.Look look)[]
        {
            ("Villager_Tim", new VoxelModels.Look { hair = W.wheat, shirt = P.clothGreen, pants = W.clothBrown, accent = P.clothRed, hat = VoxelModels.Hat.Cap, scale = 0.86f }),
            ("Villager_Marta", new VoxelModels.Look { hair = P.rust, shirt = W.clothTeal, pants = W.clothBrown, accent = W.clothYellow, hat = VoxelModels.Hat.Kerchief, skirt = true, apron = true }),
            ("Villager_Boris", new VoxelModels.Look { hair = P.clothWhite, shirt = P.clothRed, pants = P.clothDark, accent = P.gold, beard = true, bigBeard = true, staff = true }),
            ("Villager_Efim", new VoxelModels.Look { hair = P.leatherDark, shirt = W.clothYellow, pants = W.clothBrown, accent = P.leather, hat = VoxelModels.Hat.Straw, beard = true }),
            ("Villager_Agata", new VoxelModels.Look { hair = P.shadow, shirt = P.clothGreenDark, pants = W.clothBrown, accent = P.clothGreen, hat = VoxelModels.Hat.Hood, skirt = true, staff = true }),
            ("Villager_Svyatoslav", new VoxelModels.Look { hair = P.leatherDark, shirt = W.clothBrown, pants = P.clothGreenDark, accent = P.leather, hat = VoxelModels.Hat.Hood, beard = true }),
            ("Villager_Gordey", new VoxelModels.Look { hair = W.wheat, shirt = P.clothWhite, pants = W.clothBlue, accent = W.clothBrown, hat = VoxelModels.Hat.Cap, apron = true, beard = true, scale = 1.08f }),
            ("Villager_Velimir", new VoxelModels.Look { hair = P.clothWhite, shirt = P.clothGreenDark, pants = W.clothBrown, accent = P.leaves, hat = VoxelModels.Hat.Hood, beard = true, bigBeard = true, staff = true }),
            ("Villager_Yarina", new VoxelModels.Look { hair = P.shadow, shirt = P.clothPurple, pants = P.clothDark, accent = P.clothBoss, hat = VoxelModels.Hat.Kerchief, skirt = true }),
            ("Villager_Stranger", new VoxelModels.Look { hair = P.leatherDark, shirt = P.clothDark, pants = P.clothDark, accent = P.clothBoss, hat = VoxelModels.Hat.Hood, mask = true, beard = true, scale = 1.06f }),
            // Карта-диорама: смотритель маяка, шахтёр, страж перевала, горный проводник.
            ("Villager_Keeper", new VoxelModels.Look { hair = P.clothWhite, shirt = W.clothBlue, pants = P.clothDark, accent = W.clothYellow, hat = VoxelModels.Hat.Cap, beard = true, bigBeard = true }),
            ("Villager_Miner", new VoxelModels.Look { hair = P.leatherDark, shirt = W.clothBrown, pants = P.clothDark, accent = P.iron, hat = VoxelModels.Hat.Cap, beard = true, backpack = true, scale = 0.95f }),
            ("Villager_PassGuard", new VoxelModels.Look { hair = P.shadow, shirt = P.clothRed, pants = P.clothDark, accent = P.steel, hat = VoxelModels.Hat.Hood, staff = true, scale = 1.1f }),
            ("Villager_Guide", new VoxelModels.Look { hair = W.wheat, shirt = W.clothTeal, pants = W.clothBrown, accent = P.leather, hat = VoxelModels.Hat.Feather, backpack = true, staff = true }),
            // Мирные жители (не играют, выдают задания).
            ("Villager_Mom", new VoxelModels.Look { hair = P.leatherDark, shirt = P.clothRed, pants = W.clothBrown, accent = P.clothWhite, hat = VoxelModels.Hat.Kerchief, skirt = true, apron = true, scale = 0.95f }),
            ("Villager", new VoxelModels.Look { hair = P.leatherDark, shirt = W.clothBlue, pants = W.clothBrown, accent = P.leather }),
        };
        p.villagers = new GameObject[looks.Length];
        for (int i = 0; i < looks.Length; i++) p.villagers[i] = SaveCharacter(VoxelModels.Villager(looks[i].id, looks[i].look), looks[i].id);
        if (p.world != null)
        {
            p.world.merchantModel = p.merchantModel;
            p.world.villagerModel = p.villagers[p.villagers.Length - 1];
            Dirty(p.world);
        }
    }

    // =====================================================================
    // Мир: земля по регионам, дома, заборы, вода, мост, ворота, лавка
    // =====================================================================
    private static void CreateWorldPrefabs(Prefabs p, VoxelModels.Pal P, VoxelModels.WPal W)
    {
        var w = Asset<WorldTheme>($"{DataDir}/World/WorldTheme.asset", out _);
        w.tileSize = 2f;
        var stump = VoxelModels.Stump("W_Stump");
        w.regions = new[]
        {
            new WorldTheme.Region
            {
                name = "Деревня",
                ground = new[]
                {
                    VoxelModels.Floor("WVillage", "A", 201, new[] { W.dirtGrass, W.meadow }),
                    VoxelModels.Floor("WVillage", "B", 202, new[] { W.meadow, W.meadow, W.dirtGrass }, null, 0f, W.flowerWhite, 0.2f),
                },
                tallGrass = new[] { VoxelModels.TallGrass("W_GrassV", 211, W.meadow, W.flowerWhite, W.flowerYellow) },
                trees = new[]
                {
                    VoxelModels.WorldTree("W_Oak_A", 221, P.leaves, P.leavesLight, false),
                    VoxelModels.WorldTree("W_Oak_B", 222, P.leavesLight, P.leaves, false),
                },
                rocks = new[] { VoxelModels.Rock("W_RockV", 231, W.stoneLight, P.moss) },
                decor = new[] { VoxelModels.FlowerPatch("W_FlowersV", 241, W.flowerRed, W.flowerYellow), stump },
                decorChance = 0.06f
            },
            new WorldTheme.Region
            {
                name = "Луг",
                ground = new[]
                {
                    VoxelModels.Floor("WMeadow", "A", 301, new[] { W.meadow, W.meadowLight }),
                    VoxelModels.Floor("WMeadow", "B", 302, new[] { W.meadowLight }, null, 0f, W.flowerYellow, 0.35f),
                    VoxelModels.Floor("WMeadow", "C", 303, new[] { W.meadow }, null, 0f, W.flowerRed, 0.25f),
                },
                tallGrass = new[]
                {
                    VoxelModels.TallGrass("W_GrassM_A", 311, W.meadowLight, W.flowerRed, W.flowerBlue),
                    VoxelModels.TallGrass("W_GrassM_B", 312, W.wheat, W.flowerYellow, W.flowerWhite),
                },
                trees = new[] { VoxelModels.WorldTree("W_Birch", 321, P.leavesLight, W.meadowLight, false) },
                rocks = new[] { VoxelModels.Rock("W_RockM", 331, W.stoneLight, W.meadow) },
                decor = new[]
                {
                    VoxelModels.FlowerPatch("W_FlowersM_A", 341, W.flowerBlue, W.flowerWhite),
                    VoxelModels.FlowerPatch("W_FlowersM_B", 342, W.flowerRed, W.flowerYellow),
                },
                decorChance = 0.14f
            },
            new WorldTheme.Region
            {
                name = "Лес",
                ground = new[]
                {
                    VoxelModels.Floor("WForest", "A", 401, new[] { W.forestFloor, W.forestMoss }),
                    VoxelModels.Floor("WForest", "B", 402, new[] { W.forestMoss }, null, 0f, P.moss, 0.3f),
                },
                tallGrass = new[] { VoxelModels.TallGrass("W_Fern", 411, P.leaves, W.flowerWhite, W.flowerBlue) },
                trees = new[]
                {
                    VoxelModels.WorldTree("W_Pine_A", 421, W.pine, W.pineDark, true),
                    VoxelModels.WorldTree("W_Pine_B", 422, W.pineDark, W.pine, true),
                    VoxelModels.WorldTree("W_DarkOak", 423, P.leaves, W.pineDark, false),
                },
                rocks = new[] { VoxelModels.Rock("W_RockF", 431, W.stoneLight, P.moss) },
                decor = new[] { VoxelModels.Mushrooms("W_Mushrooms", 441), VoxelModels.Roots("W_Roots", 442), stump },
                decorChance = 0.1f
            },
        };
        w.path = VoxelModels.Floor("WPath", "A", 501, new[] { W.dirt, W.dirt, W.dirtGrass });
        w.water = VoxelModels.Water("W_Water");
        w.bridge = VoxelModels.Bridge("W_Bridge");
        w.houses = new[]
        {
            VoxelModels.House("W_House_A", 601, W.roofRed, W.plaster),
            VoxelModels.House("W_House_B", 602, W.thatch, W.plaster),
            VoxelModels.House("W_House_C", 603, W.roofBlue, W.plaster),
        };
        w.fence = VoxelModels.Fence("W_Fence");
        w.well = VoxelModels.Well("W_Well");
        w.lamp = VoxelModels.Lamp("W_Lamp", P.flameGold, new Color(1f, 0.78f, 0.45f));
        w.stall = VoxelModels.Stall("W_Stall");
        w.gate = VoxelModels.Gate("W_Gate");
        Dirty(w);
        p.world = w;
        // Ворота между локациями карты-диорамы.
        p.portcullis = VoxelModels.Portcullis("W_Portcullis");
        p.runeBarrier = VoxelModels.RuneBarrier("W_RuneBarrier");

        // Настолка: стол под доской, кубик d20, карта героя.
        p.table = VoxelModels.GameTable("W_GameTable");
        p.dice = VoxelModels.Dice("W_Dice");
        p.card = VoxelModels.CardModel("W_Card");
    }

    // =====================================================================
    // Доски-арены по регионам: клетчатое поле, низкий бортик, укрытия, огни
    // =====================================================================
    private static void CreateBoardStyles(Prefabs p, VoxelModels.Pal P, VoxelModels.WPal W)
    {
        Color warm = new Color(1f, 0.75f, 0.4f), orange = new Color(1f, 0.55f, 0.22f), green = new Color(0.6f, 1f, 0.5f);

        var v = Asset<LevelStyle>($"{DataDir}/Styles/Style_BoardVillage.asset", out _);
        v.floorTiles = new[]
        {
            VoxelModels.Floor("BoardVillage", "A", 701, new[] { W.dirtGrass }),
            VoxelModels.Floor("BoardVillage", "B", 702, new[] { P.cobble }),
        };
        v.wallTiles = new[]
        {
            VoxelModels.BoardRim("BoardVillage", "A", 711, P.planks, P.gold),
            VoxelModels.BoardRim("BoardVillage", "B", 712, P.planks, P.gold),
        };
        v.pillars = new[] { VoxelModels.Barrel("BV_Barrel"), VoxelModels.Crate("BV_Crate") };
        v.torches = new[] { VoxelModels.Brazier("BoardVillage", P.flameGold, warm) };
        v.floorDecor = new[] { VoxelModels.FlowerPatch("BV_Flowers", 721, W.flowerRed, W.flowerWhite), VoxelModels.TallGrass("BV_Grass", 722, W.meadow, W.flowerYellow, W.flowerWhite) };
        v.floorObstacles = new GameObject[0];
        v.wallDecor = new GameObject[0];
        v.exitDecor = null;
        v.decorDensity = 1f; v.obstacleDensity = 0f; v.wallDecorChance = 0f;

        var m = Asset<LevelStyle>($"{DataDir}/Styles/Style_BoardMeadow.asset", out _);
        m.floorTiles = new[]
        {
            VoxelModels.Floor("BoardMeadow", "A", 731, new[] { W.meadow }),
            VoxelModels.Floor("BoardMeadow", "B", 732, new[] { W.meadowLight }, null, 0f, W.flowerYellow, 0.3f),
        };
        m.wallTiles = new[]
        {
            VoxelModels.BoardRim("BoardMeadow", "A", 741, W.stoneLight, P.planks),
            VoxelModels.BoardRim("BoardMeadow", "B", 742, W.stoneLight, P.planks),
        };
        m.pillars = new[] { VoxelModels.Rock("BM_Rock", 751, W.stoneLight, W.meadow) };
        m.torches = new[] { VoxelModels.Brazier("BoardMeadow", P.flameOrange, orange) };
        m.floorDecor = new[] { VoxelModels.FlowerPatch("BM_Flowers", 761, W.flowerBlue, W.flowerYellow), VoxelModels.TallGrass("BM_Grass", 762, W.wheat, W.flowerRed, W.flowerWhite) };
        m.floorObstacles = new GameObject[0];
        m.wallDecor = new GameObject[0];
        m.exitDecor = null;
        m.decorDensity = 1.2f; m.obstacleDensity = 0f; m.wallDecorChance = 0f;

        var f = Asset<LevelStyle>($"{DataDir}/Styles/Style_BoardForest.asset", out _);
        f.floorTiles = new[]
        {
            VoxelModels.Floor("BoardForest", "A", 771, new[] { W.forestFloor }),
            VoxelModels.Floor("BoardForest", "B", 772, new[] { W.forestMoss }, null, 0f, P.moss, 0.3f),
        };
        f.wallTiles = new[]
        {
            VoxelModels.BoardRim("BoardForest", "A", 781, P.bark, P.moss),
            VoxelModels.BoardRim("BoardForest", "B", 782, P.bark, P.moss),
        };
        f.pillars = new[] { VoxelModels.WorldTree("BF_Pine", 791, W.pine, W.pineDark, true), VoxelModels.Stump("BF_Stump") };
        f.torches = new[] { VoxelModels.Brazier("BoardForest", P.flameGold, green) };
        f.floorDecor = new[] { VoxelModels.Mushrooms("BF_Mushrooms", 795), VoxelModels.Roots("BF_Roots", 796) };
        f.floorObstacles = new GameObject[0];
        f.wallDecor = new GameObject[0];
        f.exitDecor = null;
        f.decorDensity = 1f; f.obstacleDensity = 0f; f.wallDecorChance = 0f;

        Dirty(v, m, f);
        p.boardVillage = v; p.boardMeadow = m; p.boardForest = f;
    }

    private static GameObject MakeFloor(string name, Material mat)
    {
        var go = new GameObject(name);
        Prim(PrimitiveType.Cube, "Mesh", go.transform, new Vector3(0f, -0.1f, 0f), new Vector3(2f, 0.2f, 2f), mat, true);
        return go;
    }

    private static void NotWalkable(GameObject go)
    {
        var mod = go.AddComponent<NavMeshModifier>();
        mod.overrideArea = true;
        mod.area = 1; // Not Walkable
    }

    private static GameObject Model(string name, System.Action<Transform> build)
    {
        var go = new GameObject(name);
        build(go.transform);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        return SaveGo(go, "Weapons/" + name);
    }

    private static void BowParts(Transform t, float limb, Mats m)
    {
        var up = Prim(PrimitiveType.Cube, "LimbTop", t, new Vector3(0f, limb * 0.45f, 0.12f), new Vector3(0.05f, limb, 0.06f), m.wood);
        up.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        var down = Prim(PrimitiveType.Cube, "LimbBottom", t, new Vector3(0f, -limb * 0.45f, 0.12f), new Vector3(0.05f, limb, 0.06f), m.wood);
        down.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
        Prim(PrimitiveType.Cube, "String", t, new Vector3(0f, 0f, -0.02f), new Vector3(0.01f, limb * 1.75f, 0.01f), m.bowString);
    }

    private static void StaffParts(Transform t, float halfLength, float orb, Material orbMat, Color light, Mats m)
    {
        Prim(PrimitiveType.Cylinder, "Shaft", t, new Vector3(0f, halfLength * 0.3f, 0.1f), new Vector3(0.07f, halfLength, 0.07f), m.wood);
        Prim(PrimitiveType.Sphere, "Orb", t, new Vector3(0f, halfLength * 1.3f + orb * 0.5f, 0.1f), Vector3.one * orb, orbMat);
        AddLight(t, "OrbLight", new Vector3(0f, halfLength * 1.3f + orb * 0.5f, 0.1f), light, 1.5f, 2.5f);
    }

    private static void ArmorParts(Transform t, Material mat, bool heavy)
    {
        Prim(PrimitiveType.Cube, "Chest", t, Vector3.zero, new Vector3(0.6f, 0.55f, 0.28f), mat);
        if (!heavy) return;
        Prim(PrimitiveType.Sphere, "ShoulderL", t, new Vector3(-0.38f, 0.25f, 0f), Vector3.one * 0.3f, mat);
        Prim(PrimitiveType.Sphere, "ShoulderR", t, new Vector3(0.38f, 0.25f, 0f), Vector3.one * 0.3f, mat);
    }

    private static Projectile MakeProjectile(string name, PrimitiveType shape, Vector3 scale, Material mat, Color impact, float radius, Color? lightColor)
    {
        var go = new GameObject(name);
        var proj = go.AddComponent<Projectile>();
        proj.radius = radius;
        proj.impactColor = impact;
        Prim(shape, "Mesh", go.transform, Vector3.zero, scale, mat).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        if (lightColor.HasValue) AddLight(go.transform, "Light", Vector3.zero, lightColor.Value, 3f, 5f);
        return SaveGo(go, "Projectiles/" + name).GetComponent<Projectile>();
    }

    private static EnemyAI MakeEnemy(string name, GameObject model, float radius, float height)
    {
        var go = new GameObject(name);
        var col = go.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, height * 0.5f, 0f);
        col.height = height;
        col.radius = radius;
        var agent = go.AddComponent<NavMeshAgent>();
        agent.radius = radius;
        agent.height = height;
        agent.baseOffset = 0f;
        go.AddComponent<Health>().team = Team.Enemy;
        var ai = go.AddComponent<EnemyAI>();

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        model.transform.SetParent(visual, false);
        ai.visual = visual;
        ai.bodyRenderer = model.GetComponentInChildren<Renderer>();
        return SaveGo(go, "Enemies/" + name).GetComponent<EnemyAI>();
    }

    private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static Light AddLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    private static GameObject SaveTile(GameObject go, string name) => SaveGo(go, name);

    private static GameObject SaveGo(GameObject go, string name)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    // =====================================================================
    // Данные
    // =====================================================================
    private class Data
    {
        public DungeonTheme theme;
        public WorldTheme world;
        public TextAsset map;
        public ClassDefinition[] classes, starters;
        public ClassDefinition heir;
        public TrainerDefinition[] trainers;
        public LevelDefinition[] regions;
        public ItemDefinition[] startPotions;
        public ItemDefinition[] chestItems;   // зелья в сундуках карты-диорамы: лечение, щит, скорость, бомба
        public Prefabs prefabs;
        public LevelDefinition[] arenas;      // деревня, луг, пещера, горы
        public Story story;
    }

    private class Story
    {
        public DialogueDefinition intro, introAfterCards, finale;
    }

    private static Data CreateData(Prefabs p, Mats m)
    {
        // --- Предметы (только расходники: оружия и пассивок больше нет) ---
        var heal = Item("HealthPotion", "Зелье лечения", "HP", "Восстанавливает 50 HP", new Color(1f, 0.2f, 0.25f), ItemKind.Consumable, ItemEffect.Heal, 50f, 0f, 20);
        var speed = Item("SpeedPotion", "Зелье скорости", "SPD", "+60% скорости на 6 с", new Color(0.3f, 0.9f, 1f), ItemKind.Consumable, ItemEffect.SpeedBoost, 1.6f, 6f, 15);
        var shield = Item("ShieldPotion", "Зелье щита", "SH", "-60% урона на 6 с", new Color(0.6f, 0.6f, 1f), ItemKind.Consumable, ItemEffect.Shield, 0.6f, 6f, 25);
        var bomb = Item("Bomb", "Бомба", "B", "Взрыв вокруг: 80 урона", new Color(1f, 0.55f, 0.15f), ItemKind.Consumable, ItemEffect.Bomb, 80f, 0f, 30);

        // --- Лут: зелья роняют только сильные мобы (элита, голем, босс) ---
        var common = Table("Loot_Common", 0.5f, true, (heal, 4f), (speed, 1f), (shield, 1f));
        var strongLoot = Table("Loot_Strong", 0.8f, true, (heal, 4f), (speed, 2f), (shield, 2f), (bomb, 1f));
        var bossLoot = Table("Loot_Boss", 1f, true, (heal, 2f), (shield, 1f), (speed, 1f));
        var chestLoot = Table("Loot_Chest", 1f, true, (heal, 3f), (shield, 2f), (bomb, 2f));

        // --- Мобы (часть колод NPC) ---
        var skeleton = Asset<EnemyDefinition>($"{DataDir}/Enemies/Skeleton.asset", out bool eNew);
        if (eNew)
        {
            skeleton.displayName = "Скелет";
            skeleton.maxHealth = 45f; skeleton.moveSpeed = 3.8f; skeleton.damage = 10f; skeleton.attackRange = 1.8f; skeleton.attackArc = 110f;
            skeleton.attackCooldown = 1.3f; skeleton.telegraphTime = 0.4f; skeleton.aggroRange = 11f;
            skeleton.goldMin = 1; skeleton.goldMax = 4; skeleton.spawnCost = 1;
        }
        skeleton.prefab = p.skeleton; skeleton.lootTable = common;

        var archerE = Asset<EnemyDefinition>($"{DataDir}/Enemies/SkeletonArcher.asset", out eNew);
        if (eNew)
        {
            archerE.displayName = "Скелет-лучник";
            archerE.maxHealth = 30f; archerE.moveSpeed = 3.4f; archerE.damage = 8f; archerE.attackCooldown = 2f; archerE.telegraphTime = 0.5f; archerE.aggroRange = 13f;
            archerE.ranged = true; archerE.projectileSpeed = 13f; archerE.preferredDistance = 8f;
            archerE.goldMin = 2; archerE.goldMax = 5; archerE.spawnCost = 2;
        }
        archerE.prefab = p.archer; archerE.projectilePrefab = p.bolt; archerE.lootTable = common;

        var golem = Asset<EnemyDefinition>($"{DataDir}/Enemies/Golem.asset", out eNew);
        if (eNew)
        {
            golem.displayName = "Голем";
            golem.maxHealth = 160f; golem.moveSpeed = 2.4f; golem.damage = 22f; golem.attackRange = 2.4f; golem.attackArc = 140f;
            golem.attackCooldown = 2.2f; golem.telegraphTime = 0.7f; golem.aggroRange = 10f;
            golem.goldMin = 5; golem.goldMax = 10; golem.spawnCost = 4;
        }
        golem.prefab = p.golem; golem.lootTable = strongLoot; golem.strong = true;

        var boss = Asset<EnemyDefinition>($"{DataDir}/Enemies/CryptLord.asset", out eNew);
        if (eNew)
        {
            boss.displayName = "Повелитель склепа";
            boss.maxHealth = 1200f; boss.moveSpeed = 2.8f; boss.damage = 30f; boss.attackRange = 3.8f; boss.attackArc = 360f;
            boss.attackCooldown = 2.6f; boss.telegraphTime = 0.9f; boss.aggroRange = 25f;
            boss.goldMin = 60; boss.goldMax = 100; boss.isBoss = true; boss.minionsPerWave = 4;
        }
        boss.prefab = p.boss; boss.lootTable = bossLoot; boss.minions = new[] { skeleton, archerE };
        Dirty(skeleton, archerE, golem, boss);

        // --- Оружие: только визуал в руке героя ---
        const WeaponFamily Melee = WeaponFamily.Melee, Bow = WeaponFamily.Bow, Staff = WeaponFamily.Staff;
        var sword = Visual("Sword", "Меч", Melee, p.sword);
        var shortBow = Visual("ShortBow", "Короткий лук", Bow, p.shortBow);
        var fireStaff = Visual("FireStaff", "Посох огня", Staff, p.fireStaff);
        var dagger = Visual("Dagger", "Кинжал", Melee, p.dagger);
        var mace = Visual("Mace", "Булава", Melee, p.mace);
        var lute = Visual("Lute", "Лютня", Staff, p.lute);
        var boneStaff = Visual("BoneStaff", "Костяной посох", Staff, p.boneStaff);
        var druidStaff = Visual("DruidStaff", "Посох друида", Staff, p.druidStaff);

        // --- Карты героев ---
        var warrior = Hero("Warrior", out bool cNew);
        if (cNew)
        {
            warrior.displayName = "Воин";
            warrior.description = "Ближний бой, много здоровья. Широкий удар мечом.";
            warrior.color = new Color(0.85f, 0.3f, 0.25f);
            warrior.maxHealth = 160f; warrior.moveSpeed = 6f;
            warrior.attackStyle = AttackStyle.MeleeArc; warrior.attackDamage = 24f; warrior.attackCooldown = 0.45f; warrior.attackRange = 2.4f; warrior.attackArc = 140f;
            warrior.abilityStyle = AbilityStyle.DashStrike; warrior.abilityName = "Рывок-сотрясение";
            warrior.abilityCooldown = 5f; warrior.abilityDamageMultiplier = 2f; warrior.abilityRadius = 3.5f; warrior.abilityColor = new Color(3f, 1.2f, 0.4f);
        }
        Card(warrior, CardRarity.Starter, 0, "Первая карта отца. Держит удар и врывается в гущу боя.", "Рывок вперёд и удар по площади, оглушает врагов.");
        warrior.modelPrefab = p.warriorModel; warrior.weaponFamily = Melee; warrior.startingWeapon = sword;

        var archer = Hero("Archer", out cNew);
        if (cNew)
        {
            archer.displayName = "Лучник";
            archer.description = "Дальний бой, быстрая стрельба. Держите дистанцию.";
            archer.color = new Color(0.3f, 0.75f, 0.35f);
            archer.maxHealth = 100f; archer.moveSpeed = 6.8f;
            archer.attackStyle = AttackStyle.Projectile; archer.attackDamage = 16f; archer.attackCooldown = 0.32f; archer.projectileSpeed = 26f;
            archer.abilityStyle = AbilityStyle.ArrowFan; archer.abilityName = "Веер стрел";
            archer.abilityCooldown = 4f; archer.abilityDamageMultiplier = 1.2f; archer.abilityColor = new Color(1.5f, 2.5f, 1.2f);
        }
        Card(archer, CardRarity.Starter, 0, "Вторая карта отца. Быстрые стрелы издалека.", "Веер из 5 стрел перед собой.");
        archer.modelPrefab = p.archerModel; archer.projectilePrefab = p.arrow; archer.weaponFamily = Bow; archer.startingWeapon = shortBow;

        var mage = Hero("Mage", out cNew);
        if (cNew)
        {
            mage.displayName = "Маг";
            mage.description = "Огненные шары со взрывом по области. Хрупкий.";
            mage.color = new Color(0.35f, 0.4f, 0.95f);
            mage.maxHealth = 85f; mage.moveSpeed = 6f;
            mage.attackStyle = AttackStyle.ExplosiveProjectile; mage.attackDamage = 22f; mage.attackCooldown = 0.7f; mage.projectileSpeed = 15f; mage.explosionRadius = 2.5f;
            mage.abilityStyle = AbilityStyle.FireRing; mage.abilityName = "Огненное кольцо";
            mage.abilityCooldown = 6f; mage.abilityDamageMultiplier = 2.5f; mage.abilityRadius = 5.5f; mage.abilityColor = new Color(4f, 1.2f, 0.3f);
        }
        Card(mage, CardRarity.Shop, 130, "Огненные шары по площади. Хрупкий, но больно бьёт.", "Кольцо огня вокруг себя.");
        mage.modelPrefab = p.mageModel; mage.projectilePrefab = p.fireball; mage.weaponFamily = Staff; mage.startingWeapon = fireStaff;

        var rogue = Hero("Rogue", out cNew);
        if (cNew)
        {
            rogue.displayName = "Плут";
            rogue.description = "Быстрые удары кинжалами, мало здоровья.";
            rogue.color = new Color(0.25f, 0.8f, 0.75f);
            rogue.maxHealth = 95f; rogue.moveSpeed = 7.2f;
            rogue.attackStyle = AttackStyle.MeleeArc; rogue.attackDamage = 13f; rogue.attackCooldown = 0.25f; rogue.attackRange = 2f; rogue.attackArc = 100f;
            rogue.abilityStyle = AbilityStyle.ShadowStep; rogue.abilityName = "Шаг тени";
            rogue.abilityCooldown = 5f; rogue.abilityDamageMultiplier = 1.6f; rogue.abilityRadius = 3f; rogue.abilityColor = new Color(0.4f, 2.5f, 2.2f);
        }
        Card(rogue, CardRarity.Shop, 120, "Исчезает и бьёт в спину. Быстрый и хрупкий.", "Телепорт за спину ближайшего врага и двойной удар.");
        rogue.modelPrefab = p.rogueModel; rogue.weaponFamily = Melee; rogue.startingWeapon = dagger;

        var cleric = Hero("Cleric", out cNew);
        if (cNew)
        {
            cleric.displayName = "Жрица";
            cleric.description = "Булава и свет: лечит союзников.";
            cleric.color = new Color(0.95f, 0.85f, 0.45f);
            cleric.maxHealth = 120f; cleric.moveSpeed = 6f;
            cleric.attackStyle = AttackStyle.MeleeArc; cleric.attackDamage = 18f; cleric.attackCooldown = 0.55f; cleric.attackRange = 2.3f; cleric.attackArc = 130f;
            cleric.abilityStyle = AbilityStyle.HealAlly; cleric.abilityName = "Исцеляющий свет";
            cleric.abilityCooldown = 8f; cleric.abilityDamageMultiplier = 1f; cleric.abilityRadius = 3.5f; cleric.abilityPower = 0.3f;
            cleric.abilityColor = new Color(3f, 2.6f, 1f);
        }
        Card(cleric, CardRarity.Shop, 140, "Лечит самого раненого союзника, жжёт врагов светом.", "Лечит союзного героя на 30% HP и бьёт врагов вокруг.");
        cleric.modelPrefab = p.clericModel; cleric.weaponFamily = Melee; cleric.startingWeapon = mace;

        var paladin = Hero("Paladin", out cNew);
        if (cNew)
        {
            paladin.displayName = "Паладин";
            paladin.description = "Тяжёлый доспех и святой щит.";
            paladin.color = new Color(1f, 0.8f, 0.35f);
            paladin.maxHealth = 170f; paladin.moveSpeed = 5.6f;
            paladin.attackStyle = AttackStyle.MeleeArc; paladin.attackDamage = 22f; paladin.attackCooldown = 0.5f; paladin.attackRange = 2.5f; paladin.attackArc = 150f;
            paladin.abilityStyle = AbilityStyle.HolyShield; paladin.abilityName = "Святой щит";
            paladin.abilityCooldown = 9f; paladin.abilityDamageMultiplier = 1f; paladin.abilityRadius = 4f; paladin.abilityDuration = 2f;
            paladin.abilityColor = new Color(3f, 2.5f, 1.2f);
        }
        Card(paladin, CardRarity.Legendary, 0, "Защитник: прикрывает себя и друга неуязвимостью.", "2 с неуязвимости себе и ближайшему союзнику, отбрасывает врагов.");
        paladin.modelPrefab = p.legendModel; paladin.weaponFamily = Melee; paladin.startingWeapon = sword;

        var bard = Hero("Bard", out cNew);
        if (cNew)
        {
            bard.displayName = "Бард";
            bard.description = "Ноты-снаряды и вдохновляющая песнь.";
            bard.color = new Color(0.95f, 0.45f, 0.85f);
            bard.maxHealth = 95f; bard.moveSpeed = 6.4f;
            bard.attackStyle = AttackStyle.Projectile; bard.attackDamage = 12f; bard.attackCooldown = 0.4f; bard.projectileSpeed = 20f;
            bard.abilityStyle = AbilityStyle.Song; bard.abilityName = "Песнь отваги";
            bard.abilityCooldown = 10f; bard.abilityDuration = 5f; bard.abilityPower = 0.2f; bard.abilityRadius = 14f;
            bard.abilityColor = new Color(2.5f, 1f, 2.5f);
        }
        Card(bard, CardRarity.Legendary, 0, "Сам бьёт слабо, но делает сильнее всю команду.", "+20% скорости и урона всем союзным героям на 5 с.");
        bard.modelPrefab = p.bardModel; bard.projectilePrefab = p.note; bard.weaponFamily = Staff; bard.startingWeapon = lute;

        var druid = Hero("Druid", out cNew);
        if (cNew)
        {
            druid.displayName = "Друид";
            druid.description = "Семена-снаряды и цепкие корни.";
            druid.color = new Color(0.45f, 0.8f, 0.3f);
            druid.maxHealth = 115f; druid.moveSpeed = 6f;
            druid.attackStyle = AttackStyle.Projectile; druid.attackDamage = 15f; druid.attackCooldown = 0.55f; druid.projectileSpeed = 18f;
            druid.abilityStyle = AbilityStyle.Roots; druid.abilityName = "Корни";
            druid.abilityCooldown = 7f; druid.abilityDamageMultiplier = 1.5f; druid.abilityRadius = 4f; druid.abilityDuration = 3f; druid.abilityPower = 0.5f;
            druid.abilityColor = new Color(0.8f, 2.6f, 0.6f);
        }
        Card(druid, CardRarity.Legendary, 0, "Опутывает врагов корнями: медленные цели — лёгкие цели.", "Корни под врагом: замедление на 50% и урон 3 с.");
        druid.modelPrefab = p.druidModel; druid.projectilePrefab = p.seed; druid.weaponFamily = Staff; druid.startingWeapon = druidStaff;

        var necro = Hero("Necromancer", out cNew);
        if (cNew)
        {
            necro.displayName = "Некромант";
            necro.description = "Костяные стрелы и армия на время.";
            necro.color = new Color(0.6f, 0.35f, 0.95f);
            necro.maxHealth = 90f; necro.moveSpeed = 6f;
            necro.attackStyle = AttackStyle.Projectile; necro.attackDamage = 15f; necro.attackCooldown = 0.5f; necro.projectileSpeed = 20f;
            necro.abilityStyle = AbilityStyle.RaiseDead; necro.abilityName = "Поднять мёртвых";
            necro.abilityCooldown = 12f; necro.summonCount = 2; necro.abilityDuration = 8f;
            necro.abilityColor = new Color(1.6f, 0.6f, 3f);
        }
        Card(necro, CardRarity.Legendary, 0, "Сражается чужими руками: скелеты на его стороне.", "Поднимает 2 скелетов, они бьются за вас 8 с.");
        necro.modelPrefab = p.necroModel; necro.projectilePrefab = p.boneBolt; necro.weaponFamily = Staff; necro.startingWeapon = boneStaff;
        necro.summon = skeleton;

        // ГГ в мире: не сражается сам (бьются карты), в колоду не входит.
        var heir = Hero("Heir", out cNew);
        if (cNew)
        {
            heir.displayName = "Наследник";
            heir.description = "Сын игрока-легенды. Носит с собой коробку с игрой отца.";
            heir.color = new Color(1f, 0.85f, 0.4f);
            heir.maxHealth = 100f; heir.moveSpeed = 6.5f;
        }
        heir.rarity = CardRarity.Starter;
        heir.modelPrefab = p.heirModel; heir.startingWeapon = null;
        Dirty(warrior, archer, mage, rogue, cleric, paladin, bard, druid, necro, heir);

        // --- Атмосфера регионов (день) и арены ---
        var rVillage = Level("Region_Village", "Деревня Тихий Ручей", null, 0);
        var rMeadow = Level("Region_Meadow", "Медовый луг", null, 1);
        var rForest = Level("Region_Forest", "Шепчущий лес", null, 2);
        var aVillage = Level("Arena_Village", "Доска: деревня", p.boardVillage, 0);
        var aMeadow = Level("Arena_Meadow", "Доска: луг", p.boardMeadow, 1);
        var aForest = Level("Arena_Forest", "Доска: пещера", p.boardForest, 4);
        var aFinal = Level("Arena_Final", "Последняя партия: горный склон", p.throne, 5);
        // Арена задаётся один раз — дальше можно сменить её в инспекторе LevelDefinition.
        // Деревня раньше дралась на луговой арене — переводим на свою, если её не меняли руками.
        if (aVillage != null && p.arenaVillage != null && aVillage.arenaPrefab == p.arenaMeadow) { aVillage.arenaPrefab = null; }
        ArenaOnce(aVillage, p.arenaVillage != null ? p.arenaVillage : p.arenaMeadow);
        ArenaOnce(aMeadow, p.arenaMeadow);
        ArenaOnce(aForest, p.arenaCave);
        ArenaOnce(aFinal, p.arenaMountain);

        // --- Тренеры: сложность растёт по маршруту ---
        var v = p.villagers;
        var t0 = Trainer("T0_Tim", v[0], aVillage, t =>
        {
            t.displayName = "Тим"; t.title = "Сосед"; t.color = new Color(0.55f, 0.85f, 0.45f); t.voicePitch = 1.35f; t.region = 0;
            t.heroes = new[] { H(warrior, 1) };
            t.aiSkill = 0.3f; t.rewardGold = 20; t.rewardXp = 50f;
            t.challengeLines = new[] { "Эй, {hero}! Это у тебя коробка отца? Сыграем! Я тоже кое-чему научился!" };
            t.playerLostLines = new[] { "Ха! Вот это партия! Иди потренируйся и приходи ещё — я подожду." };
            t.playerWonLines = new[] { "Ну ты даёшь! Играешь прямо как твой отец." };
            t.afterLines = new[] { "Марта у пруда говорит, что она сильнее всех в деревне. Проверь!" };
        });
        var t1 = Trainer("T1_Marta", v[1], aVillage, t =>
        {
            t.displayName = "Марта"; t.title = "Пастушка"; t.color = new Color(0.9f, 0.6f, 0.4f); t.voicePitch = 1.2f; t.region = 0;
            t.heroes = new[] { H(archer, 2) };
            t.mobs = new[] { Mob(skeleton, 2) };
            t.aiSkill = 0.4f; t.rewardGold = 30; t.rewardXp = 80f;
            t.challengeLines = new[] { "Твой отец обыграл меня трижды. Посмотрим, как с этим справишься ты!", "Мои скелетики уже на доске." };
            t.playerLostLines = new[] { "Не расстраивайся. Иди тренируйся, а потом — реванш!" };
            t.playerWonLines = new[] { "Хм. Неплохо. Староста Борис будет рад сыграть с тобой." };
            t.afterLines = new[] { "Борис сидит у ворот на луг. Без победы над ним туда никого не пускают." };
        });
        var t2 = Trainer("T2_Boris", v[2], aVillage, t =>
        {
            t.displayName = "Староста Борис"; t.title = "Хранитель ворот"; t.color = new Color(1f, 0.75f, 0.35f); t.voicePitch = 0.75f; t.region = 0;
            t.heroes = new[] { H(warrior, 4), H(mage, 3) };
            t.mobs = new[] { Mob(skeleton, 1, true) };
            t.aiSkill = 0.55f; t.rewardGold = 80; t.rewardXp = 150f;
            t.isRegionBoss = true;
            t.challengeLines = new[] { "Значит, ты — сын того самого игрока. Ворота на луг открываются только сильным.", "Покажи, чему ты научился!" };
            t.playerLostLines = new[] { "Рано тебе на луг. Иди тренируйся с соседями, потом возвращайся." };
            t.playerWonLines = new[] { "Хорошая партия! Ворота открыты.", "И вот — возьми карту из моей коллекции. Твой отец когда-то подарил мне её." };
            t.afterLines = new[] { "На лугу играют всерьёз. Пастух Ефим, травница Агата, охотник Святослав — а за ними мельник Гордей." };
        });
        var t3 = Trainer("T3_Efim", v[3], aMeadow, t =>
        {
            t.displayName = "Пастух Ефим"; t.color = new Color(0.95f, 0.85f, 0.4f); t.voicePitch = 0.9f; t.region = 1;
            t.heroes = new[] { H(rogue, 4), H(archer, 3) };
            t.aiSkill = 0.5f; t.rewardGold = 45; t.rewardXp = 120f;
            t.challengeLines = new[] { "Стой-стой! На лугу без партии не ходят. Мой Плут быстрее ветра!" };
            t.playerLostLines = new[] { "Овцы и те шустрее. Иди потренируйся, приходи потом." };
            t.playerWonLines = new[] { "Ловко! Видать, отцовская кровь." };
            t.afterLines = new[] { "Плутов продают в деревенской лавке. Полезная карта, советую." };
        });
        var t4 = Trainer("T4_Agata", v[4], aMeadow, t =>
        {
            t.displayName = "Травница Агата"; t.color = new Color(0.5f, 0.85f, 0.5f); t.voicePitch = 1.1f; t.region = 1;
            t.heroes = new[] { H(cleric, 5), H(warrior, 4) };
            t.mobs = new[] { Mob(archerE, 2) };
            t.aiSkill = 0.55f; t.rewardGold = 50; t.rewardXp = 140f;
            t.challengeLines = new[] { "Мои травы лечат, а моя Жрица — тем более. Сыграем, юноша?" };
            t.playerLostLines = new[] { "Синяки заживут. Иди тренируйся и возвращайся." };
            t.playerWonLines = new[] { "Ох! Даже Жрица не успела. Молодец." };
            t.afterLines = new[] { "Против Жрицы бей того, кого она лечит, — так быстрее." };
        });
        var t5 = Trainer("T5_Svyatoslav", v[5], aMeadow, t =>
        {
            t.displayName = "Охотник Святослав"; t.color = new Color(0.7f, 0.55f, 0.35f); t.voicePitch = 0.8f; t.region = 1;
            t.heroes = new[] { H(archer, 6), H(rogue, 5) };
            t.mobs = new[] { Mob(golem, 1) };
            t.aiSkill = 0.6f; t.rewardGold = 60; t.rewardXp = 170f;
            t.challengeLines = new[] { "Я тебя давно выследил. Посмотрим, как ты бегаешь от моих стрел — и от голема." };
            t.playerLostLines = new[] { "Добыча ушла... в смысле, ты проиграл. Иди тренируйся." };
            t.playerWonLines = new[] { "Хорошая охота. Признаю." };
            t.afterLines = new[] { "Голем роняет зелья, если его одолеть. Сильные враги — щедрые враги." };
        });
        var t6 = Trainer("T6_Gordey", v[6], aMeadow, t =>
        {
            t.displayName = "Мельник Гордей"; t.title = "Хозяин луга"; t.color = new Color(0.95f, 0.95f, 0.85f); t.voicePitch = 0.7f; t.region = 1;
            t.heroes = new[] { H(warrior, 7), H(cleric, 6), H(mage, 6), H(archer, 6) };
            t.aiSkill = 0.7f; t.rewardGold = 120; t.rewardXp = 260f;
            t.isRegionBoss = true;
            t.challengeLines = new[] { "Мельница мелет, а я играю. Четыре карты против твоих двух — честно? Твой отец справлялся.", "К доске!" };
            t.playerLostLines = new[] { "Перемолол. Иди тренируйся, мельница никуда не денется." };
            t.playerWonLines = new[] { "Вот это да! Лес открыт для тебя.", "Возьми карту — такие на дороге не валяются." };
            t.afterLines = new[] { "В лесу видели странника в маске. Играет так, будто знает все карты наперёд." };
        });
        var t7 = Trainer("T7_Velimir", v[7], aForest, t =>
        {
            t.displayName = "Лесник Велимир"; t.color = new Color(0.4f, 0.7f, 0.4f); t.voicePitch = 0.75f; t.region = 2;
            t.heroes = new[] { H(rogue, 8), H(mage, 8) };
            t.mobs = new[] { Mob(archerE, 2), Mob(golem, 1) };
            t.aiSkill = 0.7f; t.rewardGold = 80; t.rewardXp = 230f;
            t.challengeLines = new[] { "Лес не любит чужаков. Докажи, что ты свой." };
            t.playerLostLines = new[] { "Лес тебя не принял. Иди тренируйся и возвращайся." };
            t.playerWonLines = new[] { "Лес признал тебя. Проходи." };
            t.afterLines = new[] { "Ведунья Ярина живёт у старого дуба. Её карты... не совсем живые." };
        });
        var t8 = Trainer("T8_Yarina", v[8], aForest, t =>
        {
            t.displayName = "Ведунья Ярина"; t.color = new Color(0.7f, 0.45f, 0.95f); t.voicePitch = 1.05f; t.region = 2;
            t.heroes = new[] { H(necro, 9), H(cleric, 9), H(bard, 8) };
            t.aiSkill = 0.75f; t.rewardGold = 90; t.rewardXp = 260f;
            t.challengeLines = new[] { "Я видела тебя в отваре. Сыграем — и узнаешь, что видела я." };
            t.playerLostLines = new[] { "Отвар не врёт: ещё рано. Иди тренируйся." };
            t.playerWonLines = new[] { "Вот и сбылось. Тот, в маске, ждёт тебя на поляне." };
            t.afterLines = new[] { "Странник в маске говорил о сыне, который придёт с его коробкой..." };
        });
        var t9 = Trainer("T9_Stranger", v[9], aFinal, t =>
        {
            t.displayName = "Незнакомец в маске"; t.title = "???"; t.color = new Color(0.85f, 0.7f, 0.35f); t.voicePitch = 0.65f; t.region = 2;
            t.heroes = new[] { H(paladin, 11), H(necro, 10), H(druid, 10), H(mage, 10) };
            t.mobs = new[] { new TrainerDefinition.MobSpec { enemy = boss, count = 1, healthMul = 0.35f, damageMul = 0.7f } };
            t.aiSkill = 0.8f; t.rewardGold = 200; t.rewardXp = 400f;
            t.isRegionBoss = true;
            t.challengeLines = new[] { "Ты прошёл деревню, луг и лес. Каждый игрок в округе сыграл с тобой.", "Осталась последняя партия. Самая важная." };
            t.playerLostLines = new[] { "Не сегодня. Иди тренируйся — я подожду. Я умею ждать." };
            t.playerWonLines = new[] { "...Ты вырос. Возьми любую карту из моих — она твоя по праву." };
            t.afterLines = new[] { "Пойдём домой, сын. Сыграем ещё — дома." };
        });
        // --- Новые жители карты-диорамы ---
        var t10 = Trainer("T10_Keeper", v[10], aVillage, t =>
        {
            t.displayName = "Смотритель Игнат"; t.title = "Хранитель маяка"; t.color = new Color(0.55f, 0.75f, 1f); t.voicePitch = 0.85f; t.region = 0;
            t.heroes = new[] { H(archer, 3), H(warrior, 2) };
            t.mobs = new[] { Mob(skeleton, 1) };
            t.aiSkill = 0.45f; t.rewardGold = 35; t.rewardXp = 100f;
            t.challengeLines = new[] { "С маяка видно всю деревню — и как ты обыгрываешь соседей. Теперь моя очередь!" };
            t.playerLostLines = new[] { "Свет маяка тебе не помог. Иди тренируйся и возвращайся." };
            t.playerWonLines = new[] { "Хо! Курс верный, юнга. Отец бы тобой гордился." };
            t.afterLines = new[] { "У подножия маяка кто-то спрятал сундук. Поищи, пока чайки не утащили." };
        });
        var t11 = Trainer("T11_Miner", v[11], aForest, t =>
        {
            t.displayName = "Шахтёр Прохор"; t.title = "Рудокоп"; t.color = new Color(0.85f, 0.6f, 0.3f); t.voicePitch = 0.8f; t.region = 2;
            t.heroes = new[] { H(warrior, 8), H(cleric, 7) };
            t.mobs = new[] { Mob(golem, 1) };
            t.aiSkill = 0.65f; t.rewardGold = 85; t.rewardXp = 240f;
            t.challengeLines = new[] { "Через мой мост просто так не ходят. Сыграем — а голем подержит фонарь." };
            t.playerLostLines = new[] { "Завалило тебя, как штрек. Иди тренируйся." };
            t.playerWonLines = new[] { "Крепко бьёшь! Хоть в забой бери." };
            t.afterLines = new[] { "У кристального озера лежит старый сундук. Я его не трогаю — мне и руды хватает." };
        });
        var t12 = Trainer("T12_PassGuard", v[12], aForest, t =>
        {
            t.displayName = "Страж перевала Радим"; t.title = "Хранитель настила"; t.color = new Color(1f, 0.45f, 0.4f); t.voicePitch = 0.7f; t.region = 2;
            t.heroes = new[] { H(warrior, 10), H(cleric, 9), H(rogue, 9) };
            t.mobs = new[] { Mob(golem, 1, true) };
            t.aiSkill = 0.75f; t.rewardGold = 150; t.rewardXp = 320f;
            t.isRegionBoss = true;
            t.challengeLines = new[] { "Настил в горы держится на честном слове — и на мне.", "Пропущу только того, кто обыграет меня за доской." };
            t.playerLostLines = new[] { "В горы тебе рано. Иди тренируйся с пещерными, потом возвращайся." };
            t.playerWonLines = new[] { "Вот это партия! Настил открыт — ступай в горы.", "Держи карту. На перевале она тебе пригодится." };
            t.afterLines = new[] { "На вершине ждёт тот, в маске. Говорят, он знает все карты наперёд." };
        });
        var t13 = Trainer("T13_Guide", v[13], aFinal, t =>
        {
            t.displayName = "Проводник Елисей"; t.title = "Горный проводник"; t.color = new Color(0.5f, 0.95f, 0.85f); t.voicePitch = 1.05f; t.region = 3;
            t.heroes = new[] { H(archer, 10), H(bard, 10), H(druid, 9) };
            t.aiSkill = 0.75f; t.rewardGold = 120; t.rewardXp = 330f;
            t.challengeLines = new[] { "Дальше тропа к вершине. Без проводника там пропадёшь — а я вожу только тех, кто меня обыграет." };
            t.playerLostLines = new[] { "Сорвался с тропы. Иди тренируйся, гора подождёт." };
            t.playerWonLines = new[] { "Держишься на ногах крепко. Тропа твоя." };
            t.afterLines = new[] { "У вершины, под снегом, есть сундук. Его оставил тот, кто ждёт тебя наверху." };
        });

        // Связи между тренерами и награды-карты проставляются при каждой сборке.
        // На карте-диораме порядок задают стражи: requiredWins побед над обычными NPC своего региона.
        t0.requires = new TrainerDefinition[0];
        t1.requires = new TrainerDefinition[0];
        t2.requires = new TrainerDefinition[0];
        t6.requires = new TrainerDefinition[0];
        t9.requires = new TrainerDefinition[0];
        t12.requires = new TrainerDefinition[0];
        t2.bossChoices = new[] { paladin, bard };
        t6.bossChoices = new[] { druid, bard };
        t12.bossChoices = new[] { necro, druid };
        t9.bossChoices = new[] { necro, paladin, druid, bard };
        t9.isRegionBoss = true;
        t12.isRegionBoss = true;
        t2.requiredWins = 2;   // деревня: Тим, Марта, смотритель маяка
        t6.requiredWins = 2;   // луг: Ефим, Агата, Святослав
        t12.requiredWins = 2;  // пещера: Велимир, Ярина, шахтёр
        t9.requiredWins = 1;   // горы: проводник
        t9.region = 3;
        // Реплики, завязанные на места карты-диорамы (луг → рунный мост → пещера → горы).
        t6.playerWonLines = new[] { "Вот это да! Рунный мост теперь твой — путь в пещеру открыт.", "Возьми карту — такие на дороге не валяются." };
        t6.afterLines = new[] { "За мостом — Кристальная пещера. А в горах, говорят, ждёт странник в маске." };
        t7.displayName = "Отшельник Велимир";
        t7.challengeLines = new[] { "Пещера не любит чужаков. Докажи, что ты свой." };
        t7.playerLostLines = new[] { "Пещера тебя не приняла. Иди тренируйся и возвращайся." };
        t7.playerWonLines = new[] { "Пещера признала тебя. Ступай к настилу — Радим ждёт." };
        t7.afterLines = new[] { "Ведунья Ярина гадает у кристаллов. Её карты... не совсем живые." };
        t8.playerWonLines = new[] { "Вот и сбылось. Тот, в маске, ждёт тебя на вершине." };
        t9.challengeLines = new[] { "Ты прошёл деревню, луг, пещеру и перевал. Каждый игрок в округе сыграл с тобой.", "Осталась последняя партия. Самая важная." };
        var trainers = new[] { t0, t1, t2, t3, t4, t5, t6, t7, t8, t9, t10, t11, t12, t13 };
        Dirty(trainers);

        // --- Тема ---
        var theme = Asset<DungeonTheme>($"{DataDir}/DungeonTheme.asset", out _);
        theme.tileSize = 2f;
        theme.floorTiles = new[] { p.floorA, p.floorA, p.floorB };
        theme.wallTile = p.wall;
        theme.pillar = p.pillar;
        theme.torch = p.torch;
        theme.playerPrefab = p.player;
        theme.portal = p.portal;
        theme.shopKeeper = p.shopKeeper;
        theme.shopPedestal = p.pedestal;
        theme.chest = p.chest;
        theme.goldPickup = p.gold;
        theme.itemPickup = p.item;
        theme.shopPool = new[] { heal, speed, shield, bomb };
        theme.chestLoot = chestLoot;
        theme.vfxMaterial = m.vfx;
        theme.ghostMaterial = VoxelModels.P.ghost;
        theme.lootSettings = Asset<LootSettings>($"{DataDir}/Loot/LootSettings.asset", out _);
        theme.weapons = new EquipmentDefinition[0];
        theme.armors = new EquipmentDefinition[0];
        theme.perks = new PerkDefinition[0];
        theme.equipmentPickup = p.equipmentPickup;
        theme.shockwaveProjectile = p.shockwave;
        theme.particleMaterial = m.particle;
        theme.arenaTable = p.table;
        theme.dice = p.dice;
        theme.cardModel = p.card;
        theme.heroModel = p.heirModel;
        Dirty(theme);

        return new Data
        {
            theme = theme,
            world = p.world,
            map = AssetDatabase.LoadAssetAtPath<TextAsset>(MapPath),
            classes = new[] { warrior, archer, mage, rogue, cleric, paladin, bard, druid, necro },
            starters = new[] { warrior, archer },
            heir = heir,
            trainers = trainers,
            regions = new[] { rVillage, rMeadow, rForest },
            startPotions = new[] { heal, heal },
            chestItems = new[] { heal, shield, speed, bomb },
            prefabs = p,
            arenas = new[] { aVillage, aMeadow, aForest, aFinal },
            story = CreateStory()
        };
    }

    private static ClassDefinition Hero(string file, out bool created) => Asset<ClassDefinition>($"{DataDir}/Classes/{file}.asset", out created);

    private static void Card(ClassDefinition c, CardRarity rarity, int price, string tagline, string ability)
    {
        c.rarity = rarity;
        if (price > 0) c.price = price;
        if (string.IsNullOrEmpty(c.tagline)) c.tagline = tagline;
        if (string.IsNullOrEmpty(c.abilityDescription)) c.abilityDescription = ability;
    }

    private static EquipmentDefinition Visual(string file, string name, WeaponFamily family, GameObject visual)
    {
        var e = Asset<EquipmentDefinition>($"{DataDir}/Equipment/{file}.asset", out bool created);
        if (created) { e.displayName = name; e.shortName = name; e.slot = EquipmentSlot.Weapon; e.family = family; }
        e.visualPrefab = visual;
        Dirty(e);
        return e;
    }

    private static TrainerDefinition.HeroSpec H(ClassDefinition c, int level) => new TrainerDefinition.HeroSpec { hero = c, level = level };

    private static TrainerDefinition.MobSpec Mob(EnemyDefinition e, int count, bool elite = false) =>
        new TrainerDefinition.MobSpec { enemy = e, count = count, elite = elite };

    /// <summary>Тренер: команда, реплики и награда задаются один раз; модель и арена — при каждой сборке.</summary>
    private static TrainerDefinition Trainer(string file, GameObject model, LevelDefinition arena, System.Action<TrainerDefinition> init)
    {
        var t = Asset<TrainerDefinition>($"{DataDir}/Trainers/{file}.asset", out bool created);
        if (created) init(t);
        t.modelPrefab = model;
        t.arena = arena;
        Dirty(t);
        return t;
    }

    private static void ArenaOnce(LevelDefinition l, GameObject arena)
    {
        if (l == null || l.arenaPrefab != null || arena == null) return;
        l.arenaPrefab = arena;
        Dirty(l);
    }

    private static LevelDefinition Level(string file, string name, LevelStyle style, int preset)
    {
        var l = Asset<LevelDefinition>($"{DataDir}/Levels/{file}.asset", out bool created);
        if (created) l.displayName = name;
        l.style = style;
        l.enemyPool = new EnemyDefinition[0];
        Daylight(l, preset);
        return l;
    }

    // =====================================================================
    // Сюжет: диалоги (создаются один раз — правки текста в инспекторе сохраняются)
    // =====================================================================
    private struct Speaker
    {
        public string name;
        public Color color;
        public float pitch;
        public Speaker(string n, Color c, float p) { name = n; color = c; pitch = p; }
    }

    private static readonly Speaker Mom = new Speaker("Тётушка Дарья", new Color(1f, 0.6f, 0.55f), 1.1f);
    private static readonly Speaker HeroSp = new Speaker("Наследник", new Color(1f, 0.85f, 0.4f), 1.05f);
    private static readonly Speaker Letter = new Speaker("Письмо отца", new Color(0.95f, 0.88f, 0.7f), 0.85f);
    private static readonly Speaker Father = new Speaker("Отец", new Color(0.85f, 0.7f, 0.35f), 0.7f);

    private static Story CreateStory()
    {
        return new Story
        {
            intro = Dialogue("Intro_Box", DialogueMode.Modal,
                (Mom, "Проснулся? Сегодня ровно год, как отец ушёл за Заснеженный хребет."),
                (Mom, "Он оставил тебе коробку. Велел отдать, когда ты будешь готов."),
                (HeroSp, "Это же его настольная игра! Он никому не давал её трогать."),
                (Letter, "«Если ты читаешь это — пора. В коробке две мои первые карты: Воин и Лучник.»"),
                (Letter, "«Каждый в округе хоть раз играл со мной. Сыграй и ты с каждым — так ты найдёшь дорогу ко мне.»")),
            introAfterCards = Dialogue("Intro_AfterCards", DialogueMode.Modal,
                (HeroSp, "Воин и Лучник... Карты будто тёплые."),
                (Mom, "Начни с Тима, соседского мальчишки. Он вечно крутится у колодца."),
                (Mom, "А в лавке на площади торгуют зельями и картами. Удачи, сынок.")),
            finale = Dialogue("Finale_Father", DialogueMode.Modal,
                (Father, "Ты прошёл весь путь. Каждый игрок в округе это подтвердил."),
                (HeroSp, "Отец?! Под маской был ты?"),
                (Father, "Я должен был убедиться, что игра в надёжных руках. Она больше, чем просто карты."),
                (Father, "Деревня, руины, пещера, горы... В каждой партии — частичка тех, кто играл до нас."),
                (HeroSp, "Тогда сыграем ещё. Только теперь без масок."),
                (Father, "Договорились. Пойдём домой — мама наверняка испекла пирог."))
        };
    }

    private static DialogueDefinition Dialogue(string file, DialogueMode mode, params (Speaker who, string text)[] lines)
    {
        var d = Asset<DialogueDefinition>($"{DataDir}/Dialogue/{file}.asset", out bool created);
        if (created)
        {
            d.mode = mode;
            d.lines = new DialogueDefinition.Line[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                d.lines[i] = new DialogueDefinition.Line
                {
                    speaker = lines[i].who.name, color = lines[i].who.color, voicePitch = lines[i].who.pitch, text = lines[i].text
                };
            Dirty(d);
        }
        return d;
    }

    private static ItemDefinition Item(string file, string name, string shortName, string desc, Color color, ItemKind kind, ItemEffect effect,
        float value, float duration, int price)
    {
        var it = Asset<ItemDefinition>($"{DataDir}/Items/{file}.asset", out bool created);
        if (created)
        {
            it.displayName = name;
            it.shortName = shortName;
            it.description = desc;
            it.color = color;
            it.kind = kind;
            it.effect = effect;
            it.value = value;
            it.duration = duration;
            it.price = price;
            it.maxStack = 3;
            Dirty(it);
        }
        return it;
    }

    private static LootTable Table(string file, float chance, bool force, params (ItemDefinition item, float weight)[] entries)
    {
        var t = Asset<LootTable>($"{DataDir}/Loot/{file}.asset", out bool created);
        if (created || force)
        {
            t.dropChance = chance;
            t.entries = new LootTable.Entry[entries.Length];
            for (int i = 0; i < entries.Length; i++) t.entries[i] = new LootTable.Entry { item = entries[i].item, weight = entries[i].weight };
            Dirty(t);
        }
        return t;
    }

    private static T Asset<T>(string path, out bool created) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        created = a == null;
        if (created)
        {
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
        }
        return a;
    }

    private static void Dirty(params Object[] objs)
    {
        foreach (var o in objs) EditorUtility.SetDirty(o);
    }

    // =====================================================================
    // Освещение регионов и досок
    // =====================================================================

    /// <summary>Дневная атмосфера мира и досок: 0 — деревня, 1 — луг, 2 — лес, 3 — последняя партия.</summary>
    private static void Daylight(LevelDefinition l, int index)
    {
        switch (index)
        {
            case 0: // Деревня — тёплое утро
                l.ambientColor = new Color(0.55f, 0.52f, 0.47f); l.fogColor = new Color(0.62f, 0.74f, 0.85f);
                l.fogStart = 55f; l.fogEnd = 140f;
                l.moonColor = new Color(1f, 0.93f, 0.8f); l.moonIntensity = 1.25f;
                l.torchColor = new Color(1f, 0.75f, 0.4f); l.torchIntensity = 3f; l.torchChance = 0.12f;
                break;
            case 1: // Луг — золотистая дымка
                l.ambientColor = new Color(0.58f, 0.55f, 0.42f); l.fogColor = new Color(0.82f, 0.8f, 0.62f);
                l.fogStart = 55f; l.fogEnd = 140f;
                l.moonColor = new Color(1f, 0.88f, 0.65f); l.moonIntensity = 1.3f;
                l.torchColor = new Color(1f, 0.6f, 0.25f); l.torchIntensity = 3f; l.torchChance = 0.12f;
                break;
            case 2: // Лес — приглушённый зелёный полумрак
                l.ambientColor = new Color(0.3f, 0.38f, 0.3f); l.fogColor = new Color(0.22f, 0.32f, 0.26f);
                l.fogStart = 35f; l.fogEnd = 95f;
                l.moonColor = new Color(0.75f, 0.9f, 0.7f); l.moonIntensity = 0.8f;
                l.torchColor = new Color(0.6f, 1f, 0.5f); l.torchIntensity = 4.5f; l.torchChance = 0.16f;
                break;
            case 4: // Пещера — тёмная, свет кристаллов и ламп
                l.ambientColor = new Color(0.2f, 0.2f, 0.3f); l.fogColor = new Color(0.05f, 0.05f, 0.09f);
                l.fogStart = 45f; l.fogEnd = 110f;
                l.moonColor = new Color(0.55f, 0.6f, 0.9f); l.moonIntensity = 0.45f;
                l.torchColor = new Color(1f, 0.65f, 0.35f); l.torchIntensity = 3f; l.torchChance = 0.12f;
                break;
            case 5: // Горный склон — холодный ясный день
                l.ambientColor = new Color(0.55f, 0.6f, 0.7f); l.fogColor = new Color(0.66f, 0.76f, 0.88f);
                l.fogStart = 55f; l.fogEnd = 150f;
                l.moonColor = new Color(0.92f, 0.96f, 1f); l.moonIntensity = 1.35f;
                l.torchColor = new Color(1f, 0.8f, 0.5f); l.torchIntensity = 3f; l.torchChance = 0.12f;
                break;
            default: // Последняя партия — сумерки, бирюзовое пламя
                l.ambientColor = new Color(0.26f, 0.26f, 0.34f); l.fogColor = new Color(0.04f, 0.05f, 0.09f);
                l.fogStart = 38f; l.fogEnd = 90f;
                l.moonColor = new Color(0.6f, 0.7f, 1f); l.moonIntensity = 0.7f;
                l.torchColor = new Color(0.3f, 0.85f, 1f); l.torchIntensity = 6.5f; l.torchChance = 0.2f;
                break;
        }
        EditorUtility.SetDirty(l);
    }

    /// <summary>Сбрасывает атмосферу регионов и досок к пресету шаблона (баланс не трогает).</summary>
    [MenuItem("Tools/Dungeon/Reset Level Lighting")]
    public static void ResetLevelLighting()
    {
        var files = new (string file, int preset)[]
        {
            ("Region_Village", 0), ("Region_Meadow", 1), ("Region_Forest", 2),
            ("Arena_Village", 0), ("Arena_Meadow", 1), ("Arena_Forest", 4), ("Arena_Final", 5)
        };
        foreach (var (file, preset) in files)
        {
            var l = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"{DataDir}/Levels/{file}.asset");
            if (l != null) Daylight(l, preset);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[DungeonTemplate] Освещение регионов сброшено к пресету.");
    }

    // =====================================================================
    // Пост-обработка и URP
    // =====================================================================
    private static VolumeProfile CreateVolumeProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
        if (profile != null) return profile;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, VolumePath);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.85f);
        bloom.intensity.Override(1.4f);
        bloom.scatter.Override(0.72f);
        bloom.tint.Override(new Color(1f, 0.92f, 0.85f));

        var tonemap = profile.Add<Tonemapping>(true);
        tonemap.mode.Override(TonemappingMode.ACES);

        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(0.35f);
        color.contrast.Override(18f);
        color.saturation.Override(-18f);
        color.colorFilter.Override(new Color(0.93f, 0.95f, 1f));

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.32f);
        vignette.smoothness.Override(0.45f);

        var grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.18f);

        foreach (var c in profile.components)
        {
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
        }
        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static void ConfigureUrp()
    {
        foreach (var path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null) continue;
            asset.supportsHDR = true;
            asset.maxAdditionalLightsCount = 8;
            asset.shadowDistance = 60f;
            EditorUtility.SetDirty(asset);
        }
    }

    // =====================================================================
    // Сцены
    // =====================================================================
    private static Camera CreateCamera(Color background)
    {
        var go = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        cam.fieldOfView = 38f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 200f;
        go.AddComponent<AudioListener>();
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        return cam;
    }

    private static void CreateVolume(VolumeProfile profile)
    {
        var go = new GameObject("Global Volume (Dungeon)");
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 1f;
        v.sharedProfile = profile;
    }

    private static void SetupRenderSettings()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.3f, 0.3f, 0.4f); RenderSettings.ambientEquatorColor = new Color(0.22f, 0.22f, 0.3f); RenderSettings.ambientGroundColor = new Color(0.1f, 0.1f, 0.13f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.02f, 0.02f, 0.035f);
        RenderSettings.fogStartDistance = 38f;
        RenderSettings.fogEndDistance = 85f;
    }

    private static void BuildMenuScene(VolumeProfile profile)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupRenderSettings();
        var cam = CreateCamera(new Color(0.02f, 0.015f, 0.03f));
        cam.transform.SetPositionAndRotation(new Vector3(0f, 3f, -8f), Quaternion.Euler(12f, 0f, 0f));
        CreateVolume(profile);

        // Небольшая декорация за меню: пол и факелы.
        var floor = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Tiles/Throne/Floor_A.prefab");
        var wall = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Tiles/ThroneGold/Wall_A.prefab");
        var torch = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Tiles/ThroneGold/Torch.prefab");
        var deco = new GameObject("Decoration").transform;
        for (int x = -6; x <= 6; x++)
        {
            for (int z = -2; z <= 4; z++) PrefabUtility.InstantiatePrefab(floor, deco).Also(g => ((GameObject)g).transform.position = new Vector3(x * 2f, 0f, z * 2f));
            PrefabUtility.InstantiatePrefab(wall, deco).Also(g => ((GameObject)g).transform.position = new Vector3(x * 2f, 0f, 10f));
        }
        foreach (float x in new[] { -6f, 0f, 6f })
            PrefabUtility.InstantiatePrefab(torch, deco).Also(g => ((GameObject)g).transform.SetPositionAndRotation(new Vector3(x, 0f, 9f), Quaternion.Euler(0f, 180f, 0f)));

        new GameObject("MainMenu").AddComponent<MainMenu>();
        EditorSceneManager.SaveScene(scene, MenuScenePath);
    }

    private static void BuildWorldScene(Data data, VolumeProfile profile)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupRenderSettings();
        var cam = CreateCamera(new Color(0.62f, 0.74f, 0.85f));
        cam.farClipPlane = 260f;
        cam.gameObject.AddComponent<IsoCameraRig>();

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.93f, 0.8f);
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sunGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

        CreateVolume(profile);

        var gm = CreateGameManager(data, sun);
        gm.regionAtmosphere = data.regions;

        var worldGo = new GameObject("World");
        var world = worldGo.AddComponent<OverworldBuilder>();
        world.theme = data.world;
        world.map = data.map;
        gm.world = world;

        CreateHudAndStory(data);
        EditorSceneManager.SaveScene(scene, GameScenePath);
    }

    private static GameManager CreateGameManager(Data data, Light sun)
    {
        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<GameManager>();
        // BattleManager уже добавлен через [RequireComponent] у GameManager — второй сбивал состояния меню боя.
        if (gmGo.GetComponent<BattleManager>() == null) gmGo.AddComponent<BattleManager>();
        gm.theme = data.theme;
        gm.classes = data.classes;
        gm.starterCards = data.starters;
        gm.heroClass = data.heir;
        gm.mainLight = sun;
        gm.trainers = data.trainers;
        gm.startPotions = data.startPotions;
        return gm;
    }

    private static void CreateHudAndStory(Data data)
    {
        new GameObject("HUD").AddComponent<HUD>();

        // Сюжет и обучение
        var storyGo = new GameObject("Story");
        storyGo.AddComponent<DialogueUI>();
        storyGo.AddComponent<TutorialHints>();
        var story = storyGo.AddComponent<StoryDirector>();
        story.introDialogue = data.story.intro;
        story.introAfterCards = data.story.introAfterCards;
        story.finaleDialogue = data.story.finale;
    }

    // =====================================================================
    // Основная игра на карте-диораме (карту строит DioramaMapBuilder → MapDiorama.prefab)
    // =====================================================================
    [MenuItem("Tools/Dungeon/Build Diorama Game Scene")]
    public static void BuildDioramaGameSceneFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        // Данные и префабы уже собраны Build Template — берём их как есть, ничего не пересоздаём.
        var data = LoadDataForDioramaScene();
        if (data == null) return;
        BuildDioramaGameScene(data, AssetDatabase.LoadAssetAtPath<VolumeProfile>(WorldVolumePath));
        AssetDatabase.SaveAssets();
    }

    /// <summary>Собрать Data из готовых ассетов, не трогая материалы и префабы (быстрая пересборка сцены).</summary>
    private static Data LoadDataForDioramaScene()
    {
        T A<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
        var world = A<WorldTheme>($"{DataDir}/World/WorldTheme.asset");
        var theme = A<DungeonTheme>($"{DataDir}/DungeonTheme.asset");
        if (world == null || theme == null)
        {
            Debug.LogError("[DungeonTemplate] Сначала запустите Tools > Dungeon > Build Template.");
            return null;
        }
        var trainers = new System.Collections.Generic.List<TrainerDefinition>();
        foreach (var f in new[] { "T0_Tim", "T1_Marta", "T2_Boris", "T3_Efim", "T4_Agata", "T5_Svyatoslav", "T6_Gordey", "T7_Velimir",
                     "T8_Yarina", "T9_Stranger", "T10_Keeper", "T11_Miner", "T12_PassGuard", "T13_Guide" })
            trainers.Add(A<TrainerDefinition>($"{DataDir}/Trainers/{f}.asset"));
        ClassDefinition C(string f) => A<ClassDefinition>($"{DataDir}/Classes/{f}.asset");
        ItemDefinition I(string f) => A<ItemDefinition>($"{DataDir}/Items/{f}.asset");
        var p = new Prefabs
        {
            world = world,
            merchantModel = world.merchantModel,
            chest = theme.chest,
            portcullis = A<GameObject>($"{PrefabDir}/World/W_Portcullis.prefab"),
            runeBarrier = A<GameObject>($"{PrefabDir}/World/W_RuneBarrier.prefab"),
            villagers = new[] { world.villagerModel }
        };
        var heal = I("HealthPotion");
        var story = new Story
        {
            intro = A<DialogueDefinition>($"{DataDir}/Dialogue/Intro_Box.asset"),
            introAfterCards = A<DialogueDefinition>($"{DataDir}/Dialogue/Intro_AfterCards.asset"),
            finale = A<DialogueDefinition>($"{DataDir}/Dialogue/Finale_Father.asset")
        };
        return new Data
        {
            theme = theme,
            world = world,
            classes = new[] { C("Warrior"), C("Archer"), C("Mage"), C("Rogue"), C("Cleric"), C("Paladin"), C("Bard"), C("Druid"), C("Necromancer") },
            starters = new[] { C("Warrior"), C("Archer") },
            heir = C("Heir"),
            trainers = trainers.ToArray(),
            startPotions = new[] { heal, heal },
            chestItems = new[] { heal, I("ShieldPotion"), I("SpeedPotion"), I("Bomb") },
            prefabs = p,
            story = story
        };
    }

    // =====================================================================
    // Питомцы: модели, префабы бойцов, ассеты PetDefinition (перезаписываются при каждой сборке сцены)
    // =====================================================================
    private const string PetDataDir = DataDir + "/Pets";

    private static PetDefinition[] CreatePets()
    {
        EnsureFolder(PetDataDir);
        EnsureFolder(PrefabDir + "/Pets");
        var fireball = AssetDatabase.LoadAssetAtPath<Projectile>($"{PrefabDir}/Projectiles/Fireball.prefab");
        PetDefinition Pet(string file, string name, Rarity rarity, GameObject model, float radius, float height,
            float hp, float dmg, float speed, float range, float cooldown, PetTrait trait, string traitText, Color color)
        {
            var go = new GameObject(file);
            var col = go.AddComponent<CapsuleCollider>();
            col.direction = 1;
            col.center = new Vector3(0f, height * 0.5f, 0f);
            col.height = Mathf.Max(height, radius * 2f);
            col.radius = radius;
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = height;
            agent.baseOffset = 0f;
            go.AddComponent<Health>().team = Team.Player;
            var ai = go.AddComponent<EnemyAI>();
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            model.transform.SetParent(visual, false);
            ai.visual = visual;
            ai.bodyRenderer = model.GetComponentInChildren<Renderer>();
            var prefab = SaveGo(go, "Pets/" + file).GetComponent<EnemyAI>();

            var d = Asset<PetDefinition>($"{PetDataDir}/{file}.asset", out _);
            d.displayName = name; d.rarity = rarity; d.prefab = prefab;
            d.maxHealth = hp; d.damage = dmg; d.moveSpeed = speed; d.attackRange = range; d.attackCooldown = cooldown;
            d.attackArc = 120f; d.telegraphTime = 0.22f;
            d.ranged = false; d.projectilePrefab = null;
            d.trait = trait; d.traitText = traitText; d.color = color;
            Dirty(d);
            return d;
        }
        var dog = Pet("Pet_Dog", "Собака", Rarity.Common, VoxelModels.PetDog("Pet_Dog"), 0.3f, 0.7f,
            70f, 6f, 6.2f, 1.4f, 0.9f, PetTrait.Loyal, "Верная: зализывает раны, если её не трогают", new Color(0.85f, 0.6f, 0.35f));
        var wolf = Pet("Pet_Wolf", "Волк", Rarity.Common, VoxelModels.PetWolf("Pet_Wolf"), 0.35f, 0.85f,
            80f, 8f, 6f, 1.5f, 1.0f, PetTrait.Pack, "Стая: +35% урона рядом с героем", new Color(0.6f, 0.65f, 0.75f));
        var boar = Pet("Pet_Boar", "Кабан", Rarity.Common, VoxelModels.PetBoar("Pet_Boar"), 0.4f, 0.85f,
            110f, 7f, 5f, 1.5f, 1.2f, PetTrait.Charge, "Таран: удар может оглушить", new Color(0.55f, 0.4f, 0.3f));
        var tiger = Pet("Pet_Tiger", "Тигр", Rarity.Rare, VoxelModels.PetTiger("Pet_Tiger"), 0.4f, 0.95f,
            105f, 12f, 6.4f, 1.6f, 0.9f, PetTrait.Predator, "Хищник: +60% урона по раненым", new Color(1f, 0.55f, 0.15f));
        var bear = Pet("Pet_Bear", "Медведь", Rarity.Rare, VoxelModels.PetBear("Pet_Bear"), 0.55f, 1.25f,
            170f, 11f, 4.6f, 1.8f, 1.3f, PetTrait.ThickHide, "Толстая шкура: −30% входящего урона", new Color(0.5f, 0.32f, 0.2f));
        var dragon = Pet("Pet_Dragon", "Дракон", Rarity.Legendary, VoxelModels.PetDragon("Pet_Dragon"), 0.5f, 1.4f,
            150f, 14f, 5.2f, 1.8f, 1.4f, PetTrait.FireBreath, "Огненное дыхание: огненные шары поджигают", new Color(1f, 0.35f, 0.2f));
        bear.attackArc = 160f;
        boar.attackArc = 140f;
        dragon.ranged = fireball != null;
        dragon.projectilePrefab = fireball;
        dragon.projectileSpeed = 13f;
        dragon.preferredDistance = 6f;
        Dirty(bear, boar, dragon);
        return new[] { dog, wolf, boar, tiger, bear, dragon };
    }

    // =====================================================================
    // Аукцион яиц и инкубатор на площади деревни (модели и расстановка — при каждой сборке сцены)
    // =====================================================================
    // Помост и инкубатор повёрнуты к камере (на юго-запад): аукциониста видно в лицо, толпа стоит у площади.
    private static readonly Vector3 AuctionPosition = new Vector3(41.5f, 2f, 28.5f);
    private const float AuctionYaw = 225f;
    private static readonly Vector3 IncubatorPosition = new Vector3(44.3f, 2f, 24.6f);
    private const float IncubatorYaw = 225f;

    private static void CreateMarket()
    {
        EnsureFolder(PrefabDir + "/World/Eggs");
        var P = VoxelModels.P != null && VoxelModels.P.clothDark != null ? VoxelModels.P : VoxelModels.CreatePalette();
        var W = VoxelModels.W != null && VoxelModels.W.clothBlue != null ? VoxelModels.W : VoxelModels.CreateWorldPalette();
        var eggs = new[]
        {
            VoxelModels.Egg("Egg_Common", Rarity.Common),
            VoxelModels.Egg("Egg_Rare", Rarity.Rare),
            VoxelModels.Egg("Egg_Legendary", Rarity.Legendary),
        };
        var stage = VoxelModels.AuctionStage("W_AuctionStage");
        var incubator = VoxelModels.Incubator("W_Incubator");
        var auctioneer = SaveCharacter(VoxelModels.Villager("Villager_Auctioneer", new VoxelModels.Look
        {
            hair = P.clothWhite, shirt = P.clothRed, pants = P.clothDark, accent = P.gold, hat = VoxelModels.Hat.Feather, beard = true, scale = 1.05f
        }), "Villager_Auctioneer");
        var looks = new[]
        {
            new VoxelModels.Look { hair = P.leatherDark, shirt = W.clothBlue, pants = W.clothBrown, accent = P.gold, hat = VoxelModels.Hat.Cap, beard = true, bigBeard = true, scale = 1.05f }, // купец Савва
            new VoxelModels.Look { hair = P.rust, shirt = P.clothPurple, pants = P.clothDark, accent = W.clothYellow, hat = VoxelModels.Hat.Kerchief, skirt = true, apron = true }, // торговка Фрося
            new VoxelModels.Look { hair = W.wheat, shirt = P.clothGreenDark, pants = P.clothDark, accent = P.gold, hat = VoxelModels.Hat.Feather, scale = 1.08f },         // барин Аркадий
            new VoxelModels.Look { hair = P.shadow, shirt = W.clothTeal, pants = W.clothBrown, accent = P.leather, hat = VoxelModels.Hat.Straw, scale = 0.9f },
            new VoxelModels.Look { hair = P.clothWhite, shirt = W.clothYellow, pants = W.clothBrown, accent = P.clothRed, hat = VoxelModels.Hat.Kerchief, skirt = true, scale = 0.92f },
            new VoxelModels.Look { hair = P.leatherDark, shirt = P.clothRed, pants = W.clothBlue, accent = P.leather, hat = VoxelModels.Hat.None, backpack = true, scale = 0.8f },
        };
        var crowd = new GameObject[looks.Length];
        for (int i = 0; i < looks.Length; i++)
            crowd[i] = SaveCharacter(VoxelModels.Villager("Villager_Crowd" + i, looks[i]), "Villager_Crowd" + i);

        var market = new GameObject("Market").transform;
        var st = (GameObject)PrefabUtility.InstantiatePrefab(stage);
        st.transform.SetParent(market, false);
        st.transform.SetPositionAndRotation(AuctionPosition, Quaternion.Euler(0f, AuctionYaw, 0f));
        var house = st.AddComponent<AuctionHouse>();
        house.auctioneerModel = auctioneer;
        house.crowdModels = crowd;
        house.eggModels = eggs;

        var inc = (GameObject)PrefabUtility.InstantiatePrefab(incubator);
        inc.transform.SetParent(market, false);
        inc.transform.SetPositionAndRotation(IncubatorPosition, Quaternion.Euler(0f, IncubatorYaw, 0f));
        inc.AddComponent<IncubatorStation>().eggModels = eggs;

        new GameObject("MarketUI").AddComponent<MarketUI>();
    }

    /// <summary>Где в сцене игры стоит чердак (далеко от карты, чтобы его не было видно).</summary>
    private static readonly Vector3 AtticPosition = new Vector3(-2000f, 0f, 0f);

    private static void BuildDioramaGameScene(Data data, VolumeProfile fallbackProfile)
    {
        var mapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DioramaMapBuilder.MapPrefabPath);
        if (mapPrefab == null)
        {
            Debug.LogWarning($"[DungeonTemplate] Нет карты {DioramaMapBuilder.MapPrefabPath} — сцена {DioramaGameScenePath} не собрана. Запустите сборщик карты-диорамы.");
            return;
        }
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupRenderSettings();
        var cam = CreateCamera(new Color(0.58f, 0.74f, 0.87f));
        cam.farClipPlane = 300f;
        cam.gameObject.AddComponent<IsoCameraRig>();

        // Солнце — им управляет DioramaAtmosphereDirector (цвет, сила, угол по биому).
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.93f, 0.8f);
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.Soft;
        sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        RenderSettings.sun = sun;

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DioramaMapBuilder.VolumePath);
        CreateVolume(profile != null ? profile : fallbackProfile);

        var mapInst = (GameObject)PrefabUtility.InstantiatePrefab(mapPrefab);
        var mapData = mapInst.GetComponent<DioramaMapData>();

        // Туман для объёма, блики, солнечные лучи.
        var fxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapAtmosphereFxBuilder.PrefabPath);
        if (fxPrefab == null) fxPrefab = MapAtmosphereFxBuilder.Build();
        var fx = fxPrefab != null ? ((GameObject)PrefabUtility.InstantiatePrefab(fxPrefab)).GetComponent<MapAtmosphereFx>() : null;
        if (fx != null)
        {
            // Свои профили по биомам (в деревне/пещере/горах у карты свои частицы) и область поменьше.
            fx.map = mapData;
            fx.area = new Vector2(40f, 32f);
        }

        // Ветер: кроны и трава качаются.
        var windGo = new GameObject("WorldWind");
        var wind = windGo.AddComponent<WorldWind>();
        wind.map = mapData;

        // Плавная смена атмосферы по биомам и срез крыш/сводов над ГГ (цель задаёт DioramaWorld).
        var dirGo = new GameObject("DioramaDirector");
        var director = dirGo.AddComponent<DioramaAtmosphereDirector>();
        director.mapData = mapData;
        director.sun = sun;
        var cutaway = dirGo.AddComponent<DioramaCutaway>();
        cutaway.mapData = mapData;

        var gm = CreateGameManager(data, sun);
        gm.pets = CreatePets();
        if (mapData != null && mapData.zones.Count > 0)
        {
            gm.regionNames = new string[mapData.zones.Count];
            for (int i = 0; i < mapData.zones.Count; i++) gm.regionNames[i] = mapData.zones[i].displayName;
        }

        var worldGo = new GameObject("World");
        var world = worldGo.AddComponent<DioramaWorld>();
        world.map = mapData;
        world.director = director;
        world.cutaway = cutaway;
        world.fx = fx;
        world.wind = wind;
        var critterModels = VoxelModels.BuildCritters();
        world.chickenPrefab = critterModels[0];
        world.rabbitPrefab = critterModels[1];
        world.goatPrefab = critterModels[2];
        world.birdPrefab = critterModels[3];
        world.gullPrefab = critterModels[4];
        world.batPrefab = critterModels[5];
        var p = data.prefabs;
        world.villagerModel = p.villagers != null && p.villagers.Length > 0 ? p.villagers[p.villagers.Length - 1] : null;
        var worldTheme = AssetDatabase.LoadAssetAtPath<WorldTheme>($"{DataDir}/World/WorldTheme.asset");
        world.stallPrefab = worldTheme != null ? worldTheme.stall : null;
        world.merchantModel = p.merchantModel;
        world.portcullisPrefab = p.portcullis;
        world.runeBarrierPrefab = p.runeBarrier;
        world.woodenGatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DioramaKit.PrefabDir + "/Parts/D_BridgeBarricade.prefab");
        world.chestPrefab = p.chest;
        if (mapData != null && mapData.shopSpot != null)
        {
            world.shopPosition = mapData.shopSpot.position;
            world.shopYaw = mapData.shopSpot.eulerAngles.y;
        }
        var fate = ApplyFateStory();
        PlaceDioramaContent(world, data);
        gm.world = world;

        // Чердак отцовского дома (пролог и эпилог) — в стороне от карты.
        var atticPrefab = VoxelModels.Attic();
        if (atticPrefab != null)
        {
            var attic = (GameObject)PrefabUtility.InstantiatePrefab(atticPrefab);
            attic.transform.position = AtticPosition;
        }

        // Флюгер: бросок погоды на аренах (модель карты-диорамы) и флюгер на площади деревни.
        var vanePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DioramaKit.PrefabDir + "/Parts/D_Weathervane.prefab");
        var themeAsset = AssetDatabase.LoadAssetAtPath<DungeonTheme>($"{DataDir}/DungeonTheme.asset");
        if (themeAsset != null && vanePrefab != null && themeAsset.weathervane != vanePrefab)
        {
            themeAsset.weathervane = vanePrefab;
            Dirty(themeAsset);
        }
        if (vanePrefab != null)
        {
            var villageVane = (GameObject)PrefabUtility.InstantiatePrefab(vanePrefab);
            villageVane.name = "VillageWeathervane";
            villageVane.transform.SetPositionAndRotation(new Vector3(33f, 2f, 28.4f), Quaternion.Euler(0f, 30f, 0f));
            villageVane.transform.localScale = Vector3.one * 1.6f;
        }
        ArenaPrefabBuilder.UpdateWeatherSettings();
        CreateMarket();

        // Задания: менеджер на GameManager, трекер и журнал.
        var quests = gm.gameObject.AddComponent<QuestManager>();
        quests.database = CreateStoryQuests();
        var questUi = new GameObject("QuestUI");
        questUi.AddComponent<QuestTrackerUI>();
        questUi.AddComponent<QuestJournalUI>();
        DungeonJam.Diorama.EditorTools.WorldMapBaker.Bake();
        questUi.AddComponent<WorldMapUI>();

        CreateHudAndStory(data);
        var storyDir = Object.FindFirstObjectByType<StoryDirector>();
        if (storyDir != null)
        {
            storyDir.epilogueDialogue = fate.epilogue;
            storyDir.letterTitle = "Сын мой!";
            storyDir.letterBody = FatherLetter;
            storyDir.letterSignature = "— Твой отец";
            storyDir.introCaption = "Дождливый вечер." + "\n" + "Чердак старого дома. Пыльный сундук отца.";
            storyDir.finaleCaption = "Проклятие снято. Диорама судьбы — твоя." + "\n" + "Спасибо за игру!";
        }
        EditorSceneManager.SaveScene(scene, DioramaGameScenePath);
        Debug.Log("[DungeonTemplate] Сцена игры на карте-диораме: " + DioramaGameScenePath);
    }

    /// <summary>
    /// Кто где стоит на карте-диораме. Координаты мировые (клетка 2 м); высота уточняется лучом при старте.
    /// Деревня → (мост через реку) → Зелёный луг → (рунный мост через каньон) → Пещера Эха → (деревянный настил) → Вершина.
    /// </summary>
    private static void PlaceDioramaContent(DioramaWorld world, Data data)
    {
        // По пути, а не из data.trainers: после NewScene ссылки на ассеты могут быть выгружены (== null).
        TrainerDefinition T(string file)
        {
            var t = AssetDatabase.LoadAssetAtPath<TrainerDefinition>($"{DataDir}/Trainers/{file}.asset");
            if (t == null) Debug.LogWarning("[DungeonTemplate] Нет тренера " + file);
            return t;
        }
        void P(string file, float x, float y, float z, float yaw) =>
            world.trainers.Add(new DioramaWorld.Placement { trainer = T(file), position = new Vector3(x, y, z), yaw = yaw });

        world.trainers.Clear();
        // Деревня Тихий Ручей: трое жителей и староста у моста через реку.
        P("T0_Tim", 30f, 2f, 26.6f, 0f);            // площадь
        P("T1_Marta", 56f, 2f, 36f, 270f);          // ферма за ручьём
        P("T10_Keeper", 14f, 3f, 22.2f, 90f);       // маяк
        P("T2_Boris", 61.4f, 3f, 50f, 270f);        // у ворот деревни, перед мостом на луг
        // Зелёный луг: трое и мельник у рунного моста.
        P("T3_Efim", 86f, 3f, 28f, 0f);             // руины на юге
        P("T4_Agata", 98f, 3f, 26f, 200f);          // у пруда
        P("T5_Svyatoslav", 84f, 3f, 78f, 180f);     // северная роща
        P("T6_Gordey", 120f, 4f, 47.4f, 250f);       // терраса у мельницы, западный конец рунного моста
        // Пещера Эха: трое и страж у кристального моста.
        P("T7_Velimir", 150f, 3f, 38f, 270f);       // зал у входа
        P("T11_Miner", 161f, 3f, 30f, 270f);        // у шахтного моста
        P("T8_Yarina", 183f, 3f, 40f, 270f);        // дальний кристальный сад
        P("T12_PassGuard", 170.8f, 3f, 52.6f, 250f);  // восточный конец кристального моста, у выхода
        // Вершина Вечного Мороза: проводник и финал на вершине.
        P("T13_Guide", 108f + DioramaMapBuilder.ShiftM, 5f, 72.6f, 180f);   // перевал
        P("T9_Stranger", 98f + DioramaMapBuilder.ShiftM, 9f, 91.4f, 180f);  // вершина

        world.gates.Clear();
        world.gates.Add(new DioramaWorld.GateSpec { region = 0, center = new Vector3(67f, 3f, 50f), yaw = 90f, segments = 2, rune = false, wooden = true, openMessage = "Заграждение убрано — мост на Зелёный луг открыт!" });
        world.gates.Add(new DioramaWorld.GateSpec { region = 1, center = new Vector3(134.6f, 4f, 44f), yaw = 90f, segments = 2, rune = true, openMessage = "Руны погасли — путь в Пещеру Эха открыт!" });
        world.gates.Add(new DioramaWorld.GateSpec { region = 2, center = new Vector3(174f, 5f, 61f), yaw = 0f, segments = 2, rune = true, openMessage = "Настил к Вершине Вечного Мороза открыт!" });

        var items = data.chestItems ?? new ItemDefinition[0];
        ItemDefinition Item(int i) => i < items.Length ? items[i] : null;
        world.chests.Clear();
        world.chests.Add(new DioramaWorld.ChestSpec { id = "village_lighthouse", position = new Vector3(17.4f, 3f, 23.6f), yaw = 200f, gold = 30, item = Item(0) });
        world.chests.Add(new DioramaWorld.ChestSpec { id = "meadow_ruins", position = new Vector3(82f, 3f, 13.8f), yaw = 0f, gold = 50, item = Item(1) });
        world.chests.Add(new DioramaWorld.ChestSpec { id = "cave_lake", position = new Vector3(186f, 3f, 22f), yaw = 270f, gold = 80, item = Item(3) });
        world.chests.Add(new DioramaWorld.ChestSpec { id = "mountain_summit", position = new Vector3(106f + DioramaMapBuilder.ShiftM, 9f, 92.2f), yaw = 215f, gold = 120, item = Item(0) });

        // Живность. Овцы уже стоят на карте (в загоне фермы) — их оживляет DioramaWorld.
        void A(CritterKind k, float x, float y, float z, int count, float r) =>
            world.critters.Add(new DioramaWorld.CritterSpec { kind = k, center = new Vector3(x, y, z), count = count, radius = r });
        float E = DioramaMapBuilder.ShiftM;
        world.critters.Clear();
        A(CritterKind.Chicken, 52f, 2f, 32f, 5, 3.5f);    // деревня: у фермы Марты
        A(CritterKind.Chicken, 19f, 2f, 40f, 3, 2.5f);    // деревня: за забором у синего дома
        A(CritterKind.Gull, 20f, 10f, 12f, 4, 10f);        // над заливом у маяка
        A(CritterKind.Rabbit, 100f, 3f, 84f, 4, 6f);       // северный луг
        A(CritterKind.Rabbit, 80f, 3f, 36f, 3, 5f);        // у руин
        A(CritterKind.Rabbit, 108f, 3f, 56f, 3, 5f);       // у пшеничного поля
        A(CritterKind.Bird, 92f, 3f, 26f, 4, 3f);          // у пруда
        A(CritterKind.Bird, 78f, 3f, 52f, 3, 3f);          // у моста через реку
        A(CritterKind.Bird, 82f, 3f, 86f, 3, 3f);          // роща
        A(CritterKind.Gull, 70f, 9f, 40f, 2, 8f);          // над рекой
        A(CritterKind.Bat, 150f, 6.5f, 36f, 4, 4f);        // зал у входа
        A(CritterKind.Bat, 167f, 6f, 40f, 3, 3f);          // над кристальным озером
        A(CritterKind.Bat, 184f, 6f, 30f, 3, 3f);          // кристальный сад
        A(CritterKind.Goat, 104f + E, 7f, 78f, 3, 4f);     // горные уступы
        A(CritterKind.Goat, 96f + E, 9f, 86f, 2, 3f);      // у вершины

        // Мирные жители: тётушка Дарья у дома (рядом со стартом ГГ).
        world.talkers.Clear();
        world.talkers.Add(new DioramaWorld.TalkSpec
        {
            id = QuestNpcMom,
            displayName = Mom.name,
            title = "соседка, знала отца",
            color = Mom.color,
            pitch = Mom.pitch,
            model = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Characters/Villager_Mom.prefab"),
            position = new Vector3(21.6f, 2f, 33.4f),
            yaw = 120f,
            idleLines = new[]
            {
                "Твой отец всегда заходил ко мне на пирожки перед партией. Ох, и любил же он эту доску.",
                "«Проигрыш — тоже ход», — так он говорил. Не вешай нос, Наследник.",
                "Слышишь, как шумят деревья? К вечеру ветер усилится."
            }
        });
    }

    // =====================================================================
    // Сюжет «Диорама судьбы»: тексты по сценарию (перезаписываются при каждой сборке сцены)
    // =====================================================================
    private const string QuestNpcMom = "mom"; // id тётушки Дарьи (сохранения старых версий)

    private static readonly Speaker Voice = new Speaker("Голос Диорамы", new Color(0.55f, 0.82f, 1f), 0.9f);
    private static readonly Speaker BorisSp = new Speaker("Староста Борис", new Color(1f, 0.75f, 0.35f), 0.75f);
    private static readonly Speaker GordeySp = new Speaker("Мельник Гордей", new Color(0.95f, 0.95f, 0.85f), 0.7f);
    private static readonly Speaker RadimSp = new Speaker("Страж Радим", new Color(1f, 0.45f, 0.4f), 0.7f);
    private static readonly Speaker MaskSp = new Speaker("Незнакомец в маске", new Color(0.85f, 0.7f, 0.35f), 0.65f);

    /// <summary>Диалог по сценарию: создаётся или перезаписывается целиком.</summary>
    private static DialogueDefinition StoryDialogue(string file, params (Speaker who, string text)[] lines)
    {
        var d = Asset<DialogueDefinition>($"{DataDir}/Dialogue/{file}.asset", out _);
        d.mode = DialogueMode.Modal;
        d.lines = new DialogueDefinition.Line[lines.Length];
        for (int i = 0; i < lines.Length; i++)
            d.lines[i] = new DialogueDefinition.Line
            {
                speaker = lines[i].who.name, color = lines[i].who.color, voicePitch = lines[i].who.pitch, text = lines[i].text
            };
        Dirty(d);
        return d;
    }

    private static void Say(TrainerDefinition t, string[] challenge, string[] lost, string[] won, string[] after)
    {
        if (t == null) return;
        t.challengeLines = challenge;
        t.playerLostLines = lost;
        t.playerWonLines = won;
        t.afterLines = after;
        Dirty(t);
    }

    private const string FatherLetter =
        "Если ты читаешь эти строки, значит, я так и не спустился с ледяной вершины этой доски.\n\n" +
        "Почти у самого пика я бросил кубик судьбы — и выпала единица. Древнее проклятие заточило меня там, наверху.\n\n" +
        "Теперь ты — Наследник Диорамы. Сам в бой не лезь: твоя сила — в броске кости, в тактике и в отряде героев, которых ты соберёшь.\n\n" +
        "Начни с Тихого Ручья: найди Бориса у моста, помогай соседям, загляни на аукцион и в инкубатор.\n\n" +
        "Пройди по моим следам и освободи меня. И не бойся единицы — двадцатка всегда где-то рядом.";

    private class FateStory
    {
        public DialogueDefinition epilogue;
    }

    /// <summary>Тексты сценария: пролог, стражи, проклятие отца, эпилог; облик отца без маски.</summary>
    private static FateStory ApplyFateStory()
    {
        TrainerDefinition T(string f) => AssetDatabase.LoadAssetAtPath<TrainerDefinition>($"{DataDir}/Trainers/{f}.asset");
        var story = new FateStory();

        // --- Пролог: письмо из сундука, перенос в диораму.
        // Само письмо показывает экран на пергаменте (StoryDirector.letterBody, текст — FatherLetter), здесь — ответ Наследника.
        StoryDialogue("Intro_Box",
            (HeroSp, "Папа... Я найду тебя. Ну, кость судьбы, — не подведи!"));
        StoryDialogue("Intro_AfterCards",
            (HeroSp, "Невероятно... Отцовский макет на чердаке ожил! Это целый мир..."),
            (HeroSp, "А карты Воина и Лучника в моих руках светятся тёплым светом."),
            (Voice, "Добро пожаловать, Наследник. Твоё оружие — кость судьбы, погодный Флюгер и верная колода."),
            (Voice, "Войди в деревню и отыщи Старосту Бориса — он укажет тебе первый путь."));

        // --- Стражи: первая встреча — разговор с репликами Наследника.
        var boris = T("T2_Boris");
        var gordey = T("T6_Gordey");
        var radim = T("T12_PassGuard");
        var stranger = T("T9_Stranger");
        if (boris != null)
        {
            boris.title = "Староста деревни";
            boris.challengeDialogue = StoryDialogue("Boss_Boris",
                (HeroSp, "Я понял. Откроете мне дорогу за мост?"),
                (BorisSp, "Сначала докажи на тренировочной арене, что умеешь командовать отрядом!"),
                (BorisSp, "Бросай свой D20 — от него зависит, какую погоду принесёт Флюгер: ясное солнце для твоих бойцов или грозовой шторм."),
                (BorisSp, "Победишь меня — отдам тебе карту Паладина или Барда на выбор."));
            Say(boris,
                new[] { "Снова за доску, Наследник? Бросай кость!" },
                new[] { "Рано тебе за мост. Потренируйся с соседями и возвращайся." },
                new[] { "Браво, Наследник! В тебе сразу видна хватка отца. Держи обещанную карту — она не раз спасёт твой отряд.",
                        "Теперь иди через мост на Зелёный луг к мельнику Гордею. Он был последним Свидетелем, видевшим твоего отца перед подъёмом в горы." },
                new[] { "Мельник Гордей живёт у мельницы на Зелёном лугу. Он видел твоего отца последним." });
        }
        if (gordey != null)
        {
            gordey.title = "Свидетель, хозяин мельницы";
            gordey.challengeDialogue = StoryDialogue("Boss_Gordey",
                (HeroSp, "Господин Гордей, отец оставил у вас что-нибудь? Куда он пошёл дальше?"),
                (GordeySp, "Он ушёл к Пещере Эха, но наказал мне никого не пропускать без проверки."),
                (GordeySp, "Посмотрим, что принесёт сегодня погодный Флюгер после твоего броска! Одолеешь меня в честном бою на луговой арене — открою дорогу в пещеру и поделюсь редкой картой."),
                (HeroSp, "Вызов принят. Воин, Лучник — занять позиции!"));
            Say(gordey,
                new[] { "Флюгер скрипит — значит, к партии! Бросай кость, Наследник." },
                new[] { "Перемолол. Иди тренируйся, мельница никуда не денется." },
                new[] { "Крепкая у тебя команда, парень! Выбирай заслуженную карту — Друида или Барда.",
                        "Будь осторожен впереди: в Пещере Эха стоит Страж Радим. Там каждый выстрел может дать рикошет от кристаллов, если повезёт с погодой и броском кубика." },
                new[] { "Руны на мосту погасли — путь в Пещеру Эха открыт. Радим ждёт у кристального моста." });
        }
        if (radim != null)
        {
            radim.displayName = "Страж Радим";
            radim.title = "Страж перевала";
            radim.challengeDialogue = StoryDialogue("Boss_Radim",
                (RadimSp, "Стой, Наследник. Каждый кристалл этой пещеры хранит эхо прошлого. Твой отец прошёл здесь в лютую непогоду, стремясь добраться до самой вершины."),
                (HeroSp, "Я должен догнать его и снять проклятие. Пропустите меня на перевал!"),
                (RadimSp, "Путь на Вершину Вечного Мороза открыт только для истинного полководца. Бросай кость, испытай капризы погоды и докажи свою силу в бою!"),
                (RadimSp, "Победишь — открою проход наверх, проиграешь — останешься в пещере навсегда."),
                (HeroSp, "Я не отступлю. Отряд, в бой!"));
            Say(radim,
                new[] { "Кристаллы снова гудят. Бросай кость, Наследник." },
                new[] { "Пещера не отпускает слабых. Окрепни и возвращайся." },
                new[] { "Ты сильнее, чем кажется... Возьми карту Некроманта или Друида.",
                        "Проход к заснеженным ступеням открыт — поднимайся на Вершину Вечного Мороза, там тебя ждёт последний хранитель." },
                new[] { "Поднимайся на Вершину Вечного Мороза. Последний хранитель ждёт." });
        }
        if (stranger != null)
        {
            stranger.title = "Последний хранитель";
            stranger.challengeDialogue = StoryDialogue("Boss_Stranger",
                (MaskSp, "Ты всё-таки добрался до самого верха, Наследник... Прошёл все четыре земли, укротил погоду Флюгера и собрал свою колоду."),
                (HeroSp, "Этот голос... Отец?! Это ты? Зачем на тебе эта маска?"),
                (MaskSp, "Проклятие единицы приковало меня к этой вершине и сделало её стражем. Чары спадут только тогда, когда новый Наследник одолеет меня в честном поединке."),
                (MaskSp, "Выставляй всех своих лучших героев — пощады не будет!"),
                (HeroSp, "Прости, пап... Но именно так я тебя освобожу! Вся колода — вперёд!"));
            Say(stranger,
                new[] { "Снова ты... Выставляй лучших героев — проклятие не даст мне поддаться." },
                new[] { "Не сегодня. Проклятие держит крепко... Возвращайся сильнее — я подожду." },
                new[] { "...Довольно. Ты победил, сын." },
                new[] { "..." });
            // Легендарная карта — в эпилоге, на чердаке, а не после боя.
            stranger.bossChoices = new ClassDefinition[0];
            stranger.revealFlag = StoryDirector.FinaleFlag;
            stranger.revealedName = "Отец";
            stranger.revealedTitle = "Странник, бывший хозяин диорамы";
            stranger.revealedModel = FatherModel();
            stranger.revealedChallengeLines = new[] { "Ещё партию, сын? Теперь — просто ради удовольствия." };
            stranger.revealedWonLines = new[] { "Ха! Ученик превзошёл учителя. Ещё одну?" };
            stranger.revealedLostLines = new[] { "Не грусти — я играю на этой доске дольше, чем ты живёшь." };
            stranger.revealedAfterLines = new[] { "Я горжусь тобой. Диорама теперь твоя — а я с радостью сыграю ещё." };
            Dirty(stranger);
        }

        // --- Остальные тренеры: проклятие и слухи об отце.
        Say(T("T0_Tim"),
            new[] { "Эй, {hero}! Ты правда сын Странника? Того, что всех тут обыграл? Сыграем!" },
            new[] { "Ха! Вот это партия! Потренируйся и приходи ещё — я подожду." },
            new[] { "Ну ты даёшь! Играешь прямо как твой отец." },
            new[] { "Марта на ферме за ручьём говорит, что она сильнее всех в деревне. Проверь!" });
        Say(T("T1_Marta"),
            new[] { "Твой отец обыграл меня трижды, а потом ушёл в горы и не вернулся. Посмотрим, каков сын!", "Мои скелетики уже на доске." },
            new[] { "Не расстраивайся. Иди тренируйся, а потом — реванш!" },
            new[] { "Хм. Неплохо. Староста Борис будет рад сыграть с тобой." },
            new[] { "Борис стоит у моста через реку. Пока не обыграешь его — заграждение не уберут." });
        Say(T("T10_Keeper"),
            new[] { "С маяка видно всю диораму — даже вершину в облаках. Говорят, там и застрял твой отец. Сыграем?" },
            new[] { "Свет маяка тебе не помог. Иди тренируйся и возвращайся." },
            new[] { "Хо! Курс верный, юнга. Отец бы тобой гордился." },
            new[] { "Перед уходом твой отец оставил у маяка сундук. Поищи, пока чайки не утащили." });
        Say(T("T3_Efim"),
            new[] { "Стой-стой! На лугу без партии не ходят. Мой Плут быстрее ветра!" },
            new[] { "Овцы и те шустрее. Иди потренируйся, приходи потом." },
            new[] { "Ловко! Видать, отцовская кровь." },
            new[] { "Твой отец всё поглядывал на горы. А в руинах на юге, говорят, он что-то спрятал." });
        Say(T("T4_Agata"),
            new[] { "Мои травы лечат, а моя Жрица — тем более. Сыграем, юноша?" },
            new[] { "Синяки заживут. Иди тренируйся и возвращайся." },
            new[] { "Ох! Даже Жрица не успела. Молодец." },
            new[] { "Проклятие единицы травами не снять. Только честной партией — так шепчут старики." });
        Say(T("T5_Svyatoslav"),
            new[] { "Я тебя давно выследил. Посмотрим, как ты бегаешь от моих стрел — и от голема." },
            new[] { "Добыча ушла... в смысле, ты проиграл. Иди тренируйся." },
            new[] { "Хорошая охота. Признаю." },
            new[] { "Мельник Гордей видел твоего отца последним. Ищи его на террасе у мельницы." });
        Say(T("T7_Velimir"),
            new[] { "Пещера не любит чужаков. Докажи, что ты свой." },
            new[] { "Пещера тебя не приняла. Иди тренируйся и возвращайся." },
            new[] { "Пещера признала тебя. Эхо помнит и твоего отца." },
            new[] { "Эхо здесь повторяет шаги каждого, кто прошёл. Шаги твоего отца звучат до сих пор — к самой вершине." });
        Say(T("T11_Miner"),
            new[] { "Через мой шахтный мост просто так не ходят. Сыграем — а голем подержит фонарь." },
            new[] { "Завалило тебя, как штрек. Иди тренируйся." },
            new[] { "Крепко бьёшь! Хоть в забой бери." },
            new[] { "У кристального озера лежит старый сундук. Я его не трогаю — мне и руды хватает." });
        Say(T("T8_Yarina"),
            new[] { "Я видела тебя в кристалле. Сыграем — и узнаешь, что видела я." },
            new[] { "Кристалл не врёт: ещё рано. Иди тренируйся." },
            new[] { "Вот и сбылось. Тот, в маске, ждёт тебя на вершине." },
            new[] { "В кристалле я видела маску изо льда. А под ней — лицо, очень похожее на твоё." });
        Say(T("T13_Guide"),
            new[] { "Дальше тропа к вершине. Без проводника там пропадёшь — а я вожу только тех, кто меня обыграет." },
            new[] { "Сорвался с тропы. Иди тренируйся, гора подождёт." },
            new[] { "Держишься на ногах крепко. Тропа твоя." },
            new[] { "Метель наверху не стихает с тех пор, как там встал тот, в маске. Под снегом у вершины есть сундук." });

        // --- Эпилог.
        StoryDialogue("Finale_Father",
            (Father, "Горжусь тобой, сын. Ты положился не на слепую удачу кубика, а на свой ум, расчёт и отвагу."),
            (Father, "Проклятие разрушено — теперь эта диорама по праву твоя."),
            (HeroSp, "Пап... Ты свободен! Смотри — метель стихает."),
            (Father, "Смотри внимательнее: вся диорама просыпается."));
        story.epilogue = StoryDialogue("Epilogue_Attic",
            (HeroSp, "Двадцать... Кость судьбы сама легла на двадцать."),
            (Voice, "Проклятие единицы снято, Мастер Диорамы. Выбери легендарную карту — она твоя по праву."));
        return story;
    }

    /// <summary>Отец без маски: облик Незнакомца, лицо открыто, капюшон снят.</summary>
    private static GameObject FatherModel()
    {
        var P = VoxelModels.P != null && VoxelModels.P.clothDark != null ? VoxelModels.P : VoxelModels.CreatePalette();
        var W = VoxelModels.W != null && VoxelModels.W.clothBlue != null ? VoxelModels.W : VoxelModels.CreateWorldPalette();
        var look = new VoxelModels.Look { hair = P.leatherDark, shirt = W.clothBlue, pants = P.clothDark, accent = P.clothBoss, hat = VoxelModels.Hat.None, beard = true, scale = 1.06f };
        return SaveCharacter(VoxelModels.Villager("Villager_Father", look), "Villager_Father");
    }

    // =====================================================================
    // Задания: сюжетная цепочка по актам + побочные (ассеты перезаписываются при сборке сцены)
    // =====================================================================
    private static QuestDatabase CreateStoryQuests()
    {
        EnsureFolder(DataDir + "/Quests");
        QuestDefinition Q(string file) => Asset<QuestDefinition>($"{DataDir}/Quests/{file}.asset", out _);
        QuestStep S(QuestObjective type, string text, string target = null, int region = 0, int count = 1, string hint = null) =>
            new QuestStep { type = type, text = text, targetId = target, region = region, count = count, hint = hint ?? "" };
        var potion = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{DataDir}/Items/HealthPotion.asset");
        var shield = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{DataDir}/Items/ShieldPotion.asset");
        void Setup(QuestDefinition q, string title, string desc, string giver, string turnIn, QuestDefinition[] pre,
            string[] start, string[] progress, string[] complete, QuestStep[] steps, int gold, ItemDefinition item, string flag)
        {
            q.title = title; q.description = desc; q.giverId = giver; q.turnInId = turnIn;
            q.prerequisites = pre ?? new QuestDefinition[0];
            q.startLines = start ?? new string[0]; q.progressLines = progress ?? new string[0]; q.completeLines = complete ?? new string[0];
            q.steps = steps; q.rewardGold = gold; q.rewardItem = item; q.storyFlag = flag ?? "";
            q.rewardPet = null;
            q.tutorial = false;
            Dirty(q);
        }

        // --- Пролог в деревне: обучение (без него сюжет не начнётся).
        var s0 = Q("S0_FirstSteps");
        Setup(s0, "Первые шаги", "Голос Диорамы советует осмотреться: взглянуть на карту, познакомиться с соседкой, заглянуть в колоду и журнал заданий.",
            "", "", null, null, null, null,
            new[] { S(QuestObjective.DoAction, "Взгляни на карту Диорамы", "map", hint: "M / R3 — карта"),
                    S(QuestObjective.TalkTo, "Поговори с тётушкой Дарьей у её дома", QuestNpcMom, hint: "Подойди к ней и нажми E / B"),
                    S(QuestObjective.DoAction, "Открой свою колоду героев", "deck", hint: "Tab / Y — колода"),
                    S(QuestObjective.DoAction, "Загляни в журнал заданий", "journal", hint: "J / Select — журнал") }, 15, null, "");
        s0.tutorial = true;

        // --- Акт I. Деревня.
        var s1 = Q("S1_FindBoris");
        Setup(s1, "Найди старосту Бориса", "Голос Диорамы велел отыскать старосту Бориса. Он укажет первый путь к отцу.",
            "", "T2_Boris", new[] { s0 }, null, null,
            new[] { "Постой-ка, паренёк! Эти глаза... Неужели ты сын того самого Странника? Добро пожаловать в нашу деревню!",
                    "Ищешь отца? Знаю, куда он отправился." },
            new[] { S(QuestObjective.TalkTo, "Найди старосту Бориса у моста через реку", "T2_Boris", hint: "Мост — на востоке деревни, за площадью") }, 0, null, "act1_start");
        var s2 = Q("S2_ProveArena");
        Setup(s2, "Докажи на арене", "Борис уберёт заграждение с моста, только если Наследник докажет, что умеет командовать отрядом.",
            "T2_Boris", "", new[] { s1 },
            new[] { "Твой отец ушёл высоко в горы, к самой Вершине. Но путь туда охраняют стражи четырёх земель.",
                    "Прежде чем идти дальше, загляни в нашу лавку — найми Мага, Плута или Жрицу. А скоро на площади откроются аукцион яиц и инкубатор.",
                    "Мост за моей спиной закрыт. Обыграй двоих в деревне — а потом садись за доску со мной." },
            new[] { "Сначала соседи, потом я. Мост никуда не денется." }, null,
            new[] { S(QuestObjective.DoAction, "В партии выстрели Лучником по сопернику", "aim", hint: "Правый стик / мышь — прицел (пунктир), RT / ЛКМ — выстрел"),
                    S(QuestObjective.WinsInRegion, "Обыграй жителей деревни ({n}/{count})", null, 0, 2, "Подойди к жителю и нажми E / B — вызов"),
                    S(QuestObjective.RegionCleared, "Победи старосту Бориса у моста", null, 0, 1, "Борис сядет за доску, когда выполнишь хоть одно поручение соседей") }, 40, null, "act1_done");

        // --- Акт II. Зелёный луг.
        var s3 = Q("S3_Witness");
        Setup(s3, "Свидетель у мельницы", "Мельник Гордей — последний, кто видел отца перед подъёмом в горы.",
            "", "T6_Gordey", new[] { s2 }, null, null,
            new[] { "Ого! Давно к моей мельнице не заглядывали хозяева кости судьбы. Я — Свидетель того, как твой отец проходил здесь в прошлый раз.",
                    "Он был весел и уверен... А у подножия гор бросил кость — и выпала единица. Туман утянул его наверх, к вершине." },
            new[] { S(QuestObjective.ReachRegion, "Перейди мост на Зелёный луг", null, 1),
                    S(QuestObjective.TalkTo, "Найди мельника Гордея у мельницы", "T6_Gordey") }, 0, null, "");
        var s4 = Q("S4_MillerTrial");
        Setup(s4, "Испытание мельника", "Гордей откроет рунный мост к Пещере Эха, если Наследник выдержит испытание луга.",
            "T6_Gordey", "", new[] { s3 },
            new[] { "Отец наказал мне никого не пропускать без проверки.",
                    "Обыграй двоих на лугу — Ефима, Агату или Святослава. А потом приходи ко мне на террасу." },
            new[] { "Двоих луговых обыграй — тогда и поговорим за доской." }, null,
            new[] { S(QuestObjective.WinsInRegion, "Обыграй жителей луга ({n}/{count})", null, 1, 2),
                    S(QuestObjective.RegionCleared, "Победи мельника Гордея", null, 1, 1, "Гордей ждёт ещё и помощи луговым: найди тайник Ефима") }, 60, null, "act2_done");

        // --- Акт III. Пещера Эха.
        var s5 = Q("S5_EchoCave");
        Setup(s5, "Пещера Эха", "Отец ушёл к Пещере Эха. У кристального моста стоит страж перевала Радим.",
            "", "T12_PassGuard", new[] { s4 }, null, null,
            new[] { "Ты идёшь по следам Странника. Эхо этих сводов до сих пор повторяет его шаги.",
                    "Хочешь на перевал? Сперва пусть пещера тебя признает." },
            new[] { S(QuestObjective.ReachRegion, "Войди в Пещеру Эха", null, 2),
                    S(QuestObjective.TalkTo, "Найди стража Радима у кристального моста", "T12_PassGuard") }, 0, null, "");
        var s6 = Q("S6_PassGuard");
        Setup(s6, "Страж перевала", "Радим пропустит на Вершину Вечного Мороза только истинного полководца.",
            "T12_PassGuard", "", new[] { s5 },
            new[] { "Обыграй двоих в пещере — Велимира, Прохора или Ярину. Тогда сядем за доску и мы." },
            new[] { "Пещера ещё не признала тебя. Двоих обыграй — потом ко мне." }, null,
            new[] { S(QuestObjective.WinsInRegion, "Обыграй жителей пещеры ({n}/{count})", null, 2, 2),
                    S(QuestObjective.RegionCleared, "Победи стража Радима", null, 2, 1, "Радим ждёт и помощи шахтёру Прохору: сундук у озера") }, 80, null, "act3_done");

        // --- Акт IV. Вершина.
        var s7 = Q("S7_Summit");
        Setup(s7, "Вершина Вечного Мороза", "На вершине ждёт Незнакомец в маске — последний хранитель диорамы.",
            "", "", new[] { s6 }, null, null, null,
            new[] { S(QuestObjective.ReachRegion, "Поднимись на Вершину Вечного Мороза", null, 3),
                    S(QuestObjective.WinsInRegion, "Пройди испытание проводника Елисея", null, 3, 1),
                    S(QuestObjective.DefeatTrainer, "Одолей Незнакомца в маске", "T9_Stranger", hint: "Незнакомец примет вызов после поручения проводника Елисея") }, 0, null, "father_freed");

        // --- Побочные: тётушка Дарья, луг, пещера.
        var neighbours = Q("Q1_Neighbours");
        Setup(neighbours, "Добрые соседи", "Тётушка Дарья знала твоего отца. Она советует начать с соседей — они помнят, как он играл.",
            QuestNpcMom, QuestNpcMom, null,
            new[] { "Ох, Наследник! Вылитый отец. Я — Дарья, соседка. Он у меня пирожки таскал перед каждой партией.",
                    "Прежде чем идти далеко — сыграй с соседями: Тим у фонтана, Марта на ферме, Игнат у маяка.",
                    "Обыграй хотя бы двоих — и возвращайся, расскажешь." },
            new[] { "Ну как, сыграл с соседями? Двоих обыграй — и приходи." },
            new[] { "Двоих обыграл? Весь в отца! Вот, держи — откладывала на чёрный день.",
                    "И забери-ка пса. Это собака твоего отца — всё ждала его у калитки. Теперь будет ждать тебя. В партии она встанет рядом с твоими картами." },
            new[] { S(QuestObjective.WinsInRegion, "Обыграй соседей в деревне ({n}/{count})", null, 0, 2, "Подойди к жителю и нажми E / B — вызов") }, 30, null, "");
        neighbours.rewardPet = AssetDatabase.LoadAssetAtPath<PetDefinition>($"{PetDataDir}/Pet_Dog.asset");
        var egg = Q("Q6_Egg");
        Setup(egg, "Яйцо с аукциона", "Тётушка Дарья говорит: у отца всегда был зверь-напарник. На площади продают яйца — купи одно и вырасти питомца в инкубаторе.",
            QuestNpcMom, QuestNpcMom, new[] { neighbours },
            new[] { "Видал помост на площади? Это аукцион Фомы — там продают яйца зверей.",
                    "У твоего отца всегда был напарник на доске. Купи яйцо, положи в инкубатор рядом — и выигрывай партии: яйцо зреет от побед.",
                    "Торгуйся смело, но не зевай: купец Савва и барин Аркадий своего не упустят!" },
            new[] { "Ну что, купил яйцо? Помни: яйцо зреет от побед, а золото в инкубаторе ускоряет дело." },
            new[] { "Вылупился! Ох, какой хорошенький. Отец бы тобой гордился.", "Держи на корм — пригодится." },
            new[] { S(QuestObjective.BuyEggs, "Купи яйцо на аукционе", hint: "У помоста E — торги; A — ставка, Y — +3 шага"),
                    S(QuestObjective.HatchEggs, "Вырасти питомца в инкубаторе", hint: "Яйцо зреет от побед; в инкубаторе A — ускорить золотом") }, 40, null, "");
        var petChoice = Q("Q2_PetChoice");
        Setup(petChoice, "Верный друг", "Пёс отца теперь твой. Перед партией его можно поставить рядом с картами.",
            "", "", new[] { neighbours }, null, null, null,
            new[] { S(QuestObjective.DoAction, "Возьми питомца в партию", "pet", hint: "На подготовке к бою: LB / F — выбрать питомца") }, 10, null, "");
        petChoice.tutorial = true;
        var lighthouse = Q("Q3_Lighthouse");
        Setup(lighthouse, "Огонёк маяка", "Отец оставил у маяка сундук «для Наследника». Смотритель Игнат за ним присматривал.",
            QuestNpcMom, "T10_Keeper", new[] { neighbours },
            new[] { "Ещё одно. Перед уходом твой отец оставил у маяка сундук. Сказал: «Наследнику».",
                    "Найди его, а потом загляни к смотрителю Игнату — он за ним присматривал." },
            new[] { "Сундук у маяка, на берегу. Не пропустишь." },
            new[] { "Нашёл, значит. Твой отец часто сидел здесь и смотрел на вершину за лугом.",
                    "Говорил: «Если выпадет единица — сын доиграет за меня». Ступай, огонёк маяка тебя проводит." },
            new[] { S(QuestObjective.OpenChest, "Найди сундук отца у маяка", "village_lighthouse") }, 40, shield, "");
        var ruins = Q("Q4_RuinsCache");
        Setup(ruins, "Тайник в руинах", "Пастух Ефим видел, как Странник что-то прятал в руинах на юге луга.",
            "T3_Efim", "T3_Efim", new[] { s2 },
            new[] { "Слушай, Наследник. Твой отец, когда шёл через луг, что-то прятал в старых руинах на юге.",
                    "Сундук, кажется. Найдёшь — расскажи, что там." },
            new[] { "Руины на юге, за прудом. Ищи среди камней." },
            new[] { "Нашёл? Ну, значит, отец знал, что ты придёшь. Держи и от меня монетку." },
            new[] { S(QuestObjective.OpenChest, "Найди тайник отца в руинах", "meadow_ruins") }, 40, null, "");
        var lake = Q("Q5_LakeChest");
        Setup(lake, "Сундук у озера", "Шахтёр Прохор знает про старый сундук у кристального озера.",
            "T11_Miner", "T11_Miner", new[] { s4 },
            new[] { "У кристального озера лежит старый сундук. Я к нему не подхожу — кристаллы там гудят.",
                    "Может, тебе он нужнее. Загляни — потом расскажешь." },
            new[] { "Сундук у дальнего берега озера, за кристальным мостом." },
            new[] { "Ну что, не загудели кристаллы? Молодец. Держи зелье — в горах пригодится." },
            new[] { S(QuestObjective.OpenChest, "Найди сундук у кристального озера", "cave_lake") }, 0, potion, "");
        var summit = Q("Q7_SummitChest");
        Setup(summit, "Сундук под снегом", "Проводник Елисей знает про сундук, засыпанный снегом у самой вершины.",
            "T13_Guide", "T13_Guide", new[] { s6 },
            new[] { "Метель наверху не стихает с тех пор, как там встал тот, в маске.",
                    "Под снегом у вершины есть старый сундук. Откопай его — а потом поговорим о том, кто в маске." },
            new[] { "Сундук у самой вершины, под снегом. Смотри под ноги." },
            new[] { "Нашёл? Это сундук твоего отца — он оставил его, прежде чем подняться.",
                    "Теперь иди. Тот, в маске, ждёт тебя." },
            new[] { S(QuestObjective.OpenChest, "Откопай сундук у вершины", "mountain_summit") }, 60, shield, "");

        // Демо-задание прошлой версии больше не нужно.
        AssetDatabase.DeleteAsset($"{DataDir}/Quests/Q2_BeyondGate.asset");
        var db = Asset<QuestDatabase>($"{DataDir}/Quests/Quests.asset", out _);
        db.quests = new[] { s0, s1, s2, s3, s4, s5, s6, s7, neighbours, petChoice, egg, lighthouse, ruins, lake, summit };
        Dirty(db);

        // Стражи принимают вызов только после сюжетного задания региона и хотя бы одного поручения его жителей.
        void Gate(string trainer, QuestDefinition story, params QuestDefinition[] side)
        {
            var t = AssetDatabase.LoadAssetAtPath<TrainerDefinition>($"{DataDir}/Trainers/{trainer}.asset");
            if (t == null) return;
            t.storyQuest = story;
            t.sideQuestsAny = side;
            Dirty(t);
        }
        Gate("T2_Boris", s2, neighbours, lighthouse, egg);
        Gate("T6_Gordey", s4, ruins);
        Gate("T12_PassGuard", s6, lake);
        Gate("T9_Stranger", s7, summit);
        return db;
    }

    /// <summary>Дневной профиль пост-обработки для мира: без сильной виньетки и обесцвечивания подземелья.</summary>
    private static VolumeProfile CreateWorldVolumeProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(WorldVolumePath);
        if (profile != null) return profile;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, WorldVolumePath);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.7f);
        bloom.scatter.Override(0.65f);

        var tonemap = profile.Add<Tonemapping>(true);
        tonemap.mode.Override(TonemappingMode.Neutral);

        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(0.1f);
        color.contrast.Override(10f);
        color.saturation.Override(10f);

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.18f);
        vignette.smoothness.Override(0.5f);

        foreach (var c in profile.components)
        {
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
        }
        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static Object Also(this Object o, System.Action<Object> action)
    {
        action(o);
        return o;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
}
