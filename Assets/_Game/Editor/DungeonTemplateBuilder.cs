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

    private static readonly Speaker Mom = new Speaker("Мама", new Color(1f, 0.6f, 0.55f), 1.15f);
    private static readonly Speaker HeroSp = new Speaker("Наследник", new Color(1f, 0.85f, 0.4f), 1.05f);
    private static readonly Speaker Letter = new Speaker("Письмо отца", new Color(0.95f, 0.88f, 0.7f), 0.85f);
    private static readonly Speaker Father = new Speaker("Отец", new Color(0.85f, 0.7f, 0.35f), 0.7f);

    private static Story CreateStory()
    {
        return new Story
        {
            intro = Dialogue("Intro_Box", DialogueMode.Modal,
                (Mom, "Проснулся? Сегодня ровно год, как отец ушёл в Шепчущий лес."),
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
                (Father, "Деревня, луг, лес... В каждой партии — частичка тех, кто играл до нас."),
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

        // Плавная смена атмосферы по биомам и срез крыш/сводов над ГГ (цель задаёт DioramaWorld).
        var dirGo = new GameObject("DioramaDirector");
        var director = dirGo.AddComponent<DioramaAtmosphereDirector>();
        director.mapData = mapData;
        director.sun = sun;
        var cutaway = dirGo.AddComponent<DioramaCutaway>();
        cutaway.mapData = mapData;

        var gm = CreateGameManager(data, sun);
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
        var p = data.prefabs;
        world.villagerModel = p.villagers != null && p.villagers.Length > 0 ? p.villagers[p.villagers.Length - 1] : null;
        var worldTheme = AssetDatabase.LoadAssetAtPath<WorldTheme>($"{DataDir}/World/WorldTheme.asset");
        world.stallPrefab = worldTheme != null ? worldTheme.stall : null;
        world.merchantModel = p.merchantModel;
        world.portcullisPrefab = p.portcullis;
        world.runeBarrierPrefab = p.runeBarrier;
        world.chestPrefab = p.chest;
        if (mapData != null && mapData.shopSpot != null)
        {
            world.shopPosition = mapData.shopSpot.position;
            world.shopYaw = mapData.shopSpot.eulerAngles.y;
        }
        PlaceDioramaContent(world, data);
        gm.world = world;

        CreateHudAndStory(data);
        EditorSceneManager.SaveScene(scene, DioramaGameScenePath);
        Debug.Log("[DungeonTemplate] Сцена игры на карте-диораме: " + DioramaGameScenePath);
    }

    /// <summary>
    /// Кто где стоит на карте-диораме. Координаты мировые (клетка 2 м); высота уточняется лучом при старте.
    /// Деревня → (ворота в арке) → луг → (рунный мост через каньон) → пещера → (деревянный настил) → горы.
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
        // Деревня Тихий Ручей: трое жителей и староста у ворот.
        P("T0_Tim", 30f, 2f, 26.6f, 0f);            // площадь
        P("T1_Marta", 56f, 2f, 36f, 270f);          // ферма за рекой
        P("T10_Keeper", 14f, 3f, 22.2f, 90f);       // маяк
        P("T2_Boris", 61.4f, 3f, 50f, 270f);        // у каменной арки на луг
        // Изумрудные руины (луг): трое и мельник на рунном мосту.
        P("T3_Efim", 68.6f, 3f, 36f, 0f);           // руины
        P("T4_Agata", 67f, 3f, 29f, 270f);          // южная поляна
        P("T5_Svyatoslav", 71f, 3f, 57f, 180f);     // северный луг
        P("T6_Gordey", 75f, 4f, 44f, 270f);         // западный конец рунного моста
        // Кристальная пещера: трое и страж настила в горы.
        P("T8_Yarina", 98f, 3f, 44f, 270f);         // кристаллы
        P("T11_Miner", 106.6f, 3f, 40.5f, 270f);    // у шахтного моста
        P("T7_Velimir", 108f, 3f, 48f, 180f);       // у выхода
        P("T12_PassGuard", 108.6f, 5f, 58.6f, 180f); // у деревянного настила
        // Заснеженный хребет: проводник и финал на вершине.
        P("T13_Guide", 108f, 5f, 72.6f, 180f);      // перевал
        P("T9_Stranger", 98f, 9f, 91.4f, 180f);     // вершина

        world.gates.Clear();
        world.gates.Add(new DioramaWorld.GateSpec { region = 0, center = new Vector3(65f, 3f, 50f), yaw = 90f, segments = 2, rune = false, openMessage = "Решётка поднята — путь на луг открыт!" });
        world.gates.Add(new DioramaWorld.GateSpec { region = 1, center = new Vector3(84.6f, 4f, 44f), yaw = 90f, segments = 2, rune = true, openMessage = "Руны погасли — рунный мост открыт!" });
        world.gates.Add(new DioramaWorld.GateSpec { region = 2, center = new Vector3(110f, 5f, 61f), yaw = 0f, segments = 2, rune = true, openMessage = "Настил в горы открыт!" });

        var items = data.chestItems ?? new ItemDefinition[0];
        ItemDefinition Item(int i) => i < items.Length ? items[i] : null;
        world.chests.Clear();
        world.chests.Add(new DioramaWorld.ChestSpec { id = "village_lighthouse", position = new Vector3(17.4f, 3f, 23.6f), yaw = 200f, gold = 30, item = Item(0) });
        world.chests.Add(new DioramaWorld.ChestSpec { id = "meadow_ruins", position = new Vector3(68f, 3f, 23.8f), yaw = 0f, gold = 50, item = Item(1) });
        world.chests.Add(new DioramaWorld.ChestSpec { id = "cave_lake", position = new Vector3(99f, 3f, 35f), yaw = 90f, gold = 80, item = Item(3) });
        world.chests.Add(new DioramaWorld.ChestSpec { id = "mountain_summit", position = new Vector3(106f, 9f, 92.2f), yaw = 215f, gold = 120, item = Item(0) });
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
