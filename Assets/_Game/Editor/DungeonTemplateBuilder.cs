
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
    private const string GameScenePath = SceneDir + "/Dungeon.unity";
    private const string VolumePath = Root + "/Rendering/DungeonVolumeProfile.asset";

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
        EnsureFolder(SceneDir);

        ProceduralAudio.Generate();
        var m = CreateMaterials();
        var p = CreatePrefabs(m);
        var data = CreateData(p, m);
        var profile = CreateVolumeProfile();
        ConfigureUrp();
        BuildMenuScene(profile);
        BuildGameScene(data, profile);

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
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
        CreateStyles(p, P);
        DeleteLegacyTiles();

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
        public ClassDefinition[] classes;
        public LevelDefinition[] levels;
        public LevelDefinition prologue;
        public ClassDefinition legend;
        public EquipmentDefinition legendWeapon, legendArmor;
        public Story story;
    }

    private class Story
    {
        public DialogueDefinition prologueIntro, prologueBossSighted, prologueBossHalf, prologueShatter,
            floor1, floor2, floor3, bossEncounter, victory, relicSpotted, relicRecovered;
    }

    private static Data CreateData(Prefabs p, Mats m)
    {
        // --- Предметы ---
        var heal = Item("HealthPotion", "Зелье лечения", "HP", "Восстанавливает 50 HP", new Color(1f, 0.2f, 0.25f), ItemKind.Consumable, ItemEffect.Heal, 50f, 0f, 20);
        var speed = Item("SpeedPotion", "Зелье скорости", "SPD", "+60% скорости на 6 с", new Color(0.3f, 0.9f, 1f), ItemKind.Consumable, ItemEffect.SpeedBoost, 1.6f, 6f, 15);
        var shield = Item("ShieldPotion", "Зелье щита", "SH", "-60% урона на 6 с", new Color(0.6f, 0.6f, 1f), ItemKind.Consumable, ItemEffect.Shield, 0.6f, 6f, 25);
        var bomb = Item("Bomb", "Бомба", "B", "Взрыв вокруг: 80 урона", new Color(1f, 0.55f, 0.15f), ItemKind.Consumable, ItemEffect.Bomb, 80f, 0f, 30);
        var dmgUp = Item("DamageUp", "Руна силы", "DMG+", "+20% урона навсегда", new Color(1f, 0.3f, 0.6f), ItemKind.Passive, ItemEffect.DamageUp, 0.2f, 0f, 60);
        var hpUp = Item("MaxHealthUp", "Сердце героя", "HP+", "+25 к макс. здоровью", new Color(1f, 0.45f, 0.45f), ItemKind.Passive, ItemEffect.MaxHealthUp, 25f, 0f, 50);
        var asUp = Item("AttackSpeedUp", "Перчатки ярости", "AS+", "+15% скорости атаки", new Color(1f, 1f, 0.4f), ItemKind.Passive, ItemEffect.AttackSpeedUp, 0.15f, 0f, 55);

        // --- Лут ---
        var common = Table("Loot_Common", 0.18f, (heal, 6f), (speed, 2f), (shield, 2f), (bomb, 2f), (dmgUp, 0.5f), (hpUp, 0.5f), (asUp, 0.5f));
        var chestLoot = Table("Loot_Chest", 1f, (heal, 3f), (shield, 2f), (bomb, 2f), (dmgUp, 1f), (hpUp, 1f), (asUp, 1f));
        var bossLoot = Table("Loot_Boss", 1f, (dmgUp, 1f), (hpUp, 1f), (asUp, 1f));

        // --- Классы ---
        var warrior = Asset<ClassDefinition>($"{DataDir}/Classes/Warrior.asset", out bool cNew);
        if (cNew)
        {
            warrior.displayName = "Воин";
            warrior.description = "Ближний бой, много здоровья. Широкий удар мечом.";
            warrior.color = new Color(0.85f, 0.3f, 0.25f);
            warrior.maxHealth = 160f; warrior.moveSpeed = 6f;
            warrior.attackStyle = AttackStyle.MeleeArc; warrior.attackDamage = 24f; warrior.attackCooldown = 0.45f; warrior.attackRange = 2.4f; warrior.attackArc = 140f;
            warrior.abilityStyle = AbilityStyle.DashStrike; warrior.abilityName = "Рывок-сотрясение (оглушает)";
            warrior.abilityCooldown = 5f; warrior.abilityDamageMultiplier = 2f; warrior.abilityRadius = 3.5f; warrior.abilityColor = new Color(3f, 1.2f, 0.4f);
        }
        var archer = Asset<ClassDefinition>($"{DataDir}/Classes/Archer.asset", out cNew);
        if (cNew)
        {
            archer.displayName = "Лучник";
            archer.description = "Дальний бой, быстрая стрельба. Держите дистанцию.";
            archer.color = new Color(0.3f, 0.75f, 0.35f);
            archer.maxHealth = 100f; archer.moveSpeed = 6.8f;
            archer.attackStyle = AttackStyle.Projectile; archer.attackDamage = 16f; archer.attackCooldown = 0.32f; archer.projectileSpeed = 26f;
            archer.abilityStyle = AbilityStyle.ArrowFan; archer.abilityName = "Веер из 5 стрел";
            archer.abilityCooldown = 4f; archer.abilityDamageMultiplier = 1.2f; archer.abilityColor = new Color(1.5f, 2.5f, 1.2f);
        }
        archer.projectilePrefab = p.arrow;
        var mage = Asset<ClassDefinition>($"{DataDir}/Classes/Mage.asset", out cNew);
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
        mage.projectilePrefab = p.fireball;
        Dirty(warrior, archer, mage);

        // --- Враги ---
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
        golem.prefab = p.golem; golem.lootTable = common;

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

        // --- Уровни ---
        var l1 = Asset<LevelDefinition>($"{DataDir}/Levels/Level1_Crypt.asset", out bool lNew);
        if (lNew)
        {
            l1.displayName = "Крипта";
            l1.roomCount = 6; l1.roomSizeMin = new Vector2Int(6, 6); l1.roomSizeMax = new Vector2Int(10, 10);
            l1.enemyBudgetPerRoom = 3; l1.shopChance = 0.5f; l1.chestChance = 0.5f;
            LightingPreset(l1, 0);
        }
        l1.enemyPool = new[] { skeleton, skeleton, archerE };

        var l2 = Asset<LevelDefinition>($"{DataDir}/Levels/Level2_Caves.asset", out lNew);
        if (lNew)
        {
            l2.displayName = "Затопленные пещеры";
            l2.roomCount = 8; l2.roomSizeMin = new Vector2Int(6, 6); l2.roomSizeMax = new Vector2Int(11, 11);
            l2.enemyBudgetPerRoom = 4; l2.shopChance = 0.5f; l2.chestChance = 0.6f;
            l2.enemyHealthMultiplier = 1.3f; l2.enemyDamageMultiplier = 1.2f;
            LightingPreset(l2, 1);
        }
        l2.enemyPool = new[] { skeleton, archerE, golem };

        var l3 = Asset<LevelDefinition>($"{DataDir}/Levels/Level3_Lair.asset", out lNew);
        if (lNew)
        {
            l3.displayName = "Логово Повелителя";
            l3.roomCount = 8; l3.roomSizeMin = new Vector2Int(7, 7); l3.roomSizeMax = new Vector2Int(12, 12);
            l3.enemyBudgetPerRoom = 5; l3.shopChance = 0.8f; l3.chestChance = 0.5f;
            l3.enemyHealthMultiplier = 1.6f; l3.enemyDamageMultiplier = 1.4f;
            LightingPreset(l3, 2);
        }
        l3.enemyPool = new[] { skeleton, archerE, golem };
        l3.boss = boss;

        // Сюжет: подъём со дна обратно к тронному залу.
        l1.displayName = "Яма отбросов";
        l2.displayName = "Затопленные пещеры";
        l3.displayName = "Тронный зал";

        // Большие этажи (~2.2× комнат: 6/8/8 → 13/18/18): сетка слотов, старт в углу, выход в самом дальнем углу.
        // Сложность растёт к выходу и плавно переходит в следующий этаж:
        // HP: 1.0 → 1.3 | 1.3 → 1.63 | 1.6 → 2.0;  урон: 1.0 → 1.2 | 1.2 → 1.44 | 1.4 → 1.61.
        ConfigureFloor(l1, new Vector2Int(5, 4), 13, 3, 1.0f, 1.0f, 0.30f, 0.20f, 1, new Vector2(0.6f, 1.4f));
        ConfigureFloor(l2, new Vector2Int(6, 4), 18, 4, 1.3f, 1.2f, 0.25f, 0.20f, 2, new Vector2(0.7f, 1.5f));
        ConfigureFloor(l3, new Vector2Int(6, 4), 18, 5, 1.6f, 1.4f, 0.25f, 0.15f, 3, new Vector2(0.8f, 1.5f));
        Dirty(l1, l2, l3);

        var prologue = Asset<LevelDefinition>($"{DataDir}/Levels/Level0_Prologue.asset", out lNew);
        if (lNew)
        {
            prologue.displayName = "Тронный зал";
            prologue.roomCount = 2; prologue.roomSizeMin = new Vector2Int(9, 9); prologue.roomSizeMax = new Vector2Int(12, 12);
            prologue.enemyBudgetPerRoom = 0; prologue.shopChance = 0f; prologue.chestChance = 0f; prologue.pillarChance = 1f;
            prologue.enemyHealthMultiplier = 3f; prologue.enemyDamageMultiplier = 0.4f; prologue.eliteChance = 0f;
            LightingPreset(prologue, 3);
        }
        prologue.enemyPool = new[] { skeleton };
        prologue.boss = boss;
        Dirty(prologue);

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
        theme.shopPool = new[] { heal, speed, shield, bomb, dmgUp, hpUp, asUp };
        theme.chestLoot = chestLoot;
        theme.vfxMaterial = m.vfx;
        theme.ghostMaterial = VoxelModels.P.ghost;

        // --- Снаряжение ---
        const WeaponFamily Melee = WeaponFamily.Melee, Bow = WeaponFamily.Bow, Staff = WeaponFamily.Staff;
        var sword = Weapon("Sword", "Меч", "Меч", Melee, AttackStyle.MeleeArc, 24f, 0.45f, 2.4f, 140f, null, 0f, 0f, 0, 0f, 0f, DamageElement.Physical, 0f, 0f, 40, p.sword);
        var axe = Weapon("Axe", "Топор", "Топор", Melee, AttackStyle.MeleeArc, 32f, 0.65f, 2.5f, 210f, null, 0f, 0f, 0, 0f, 0f, DamageElement.Physical, 0f, 0f, 45, p.axe);
        var hammer = Weapon("Hammer", "Молот", "Молот", Melee, AttackStyle.MeleeArc, 48f, 1f, 2.7f, 130f, null, 0f, 0f, 0, 0.6f, 0f, DamageElement.Physical, 0f, 0f, 50, p.hammer);
        var shortBow = Weapon("ShortBow", "Короткий лук", "Лук", Bow, AttackStyle.Projectile, 14f, 0.28f, 0f, 0f, p.arrow, 26f, 0f, 0, 0f, 0f, DamageElement.Physical, 0f, 0f, 40, p.shortBow);
        var longBow = Weapon("LongBow", "Длинный лук", "Дл.лук", Bow, AttackStyle.Projectile, 26f, 0.55f, 0f, 0f, p.arrow, 34f, 0f, 1, 0f, 0f, DamageElement.Physical, 0f, 0f, 45, p.longBow);
        var crossbow = Weapon("Crossbow", "Арбалет", "Арбал.", Bow, AttackStyle.Projectile, 36f, 0.85f, 0f, 0f, p.arrow, 30f, 0f, 0, 0f, 0.1f, DamageElement.Physical, 0f, 0f, 50, p.crossbow);
        var fireStaff = Weapon("FireStaff", "Посох огня", "Посох", Staff, AttackStyle.ExplosiveProjectile, 22f, 0.7f, 0f, 0f, p.fireball, 15f, 2.5f, 0, 0f, 0f, DamageElement.Fire, 6f, 0f, 40, p.fireStaff);
        var sparkWand = Weapon("SparkWand", "Жезл искр", "Жезл", Staff, AttackStyle.Projectile, 11f, 0.22f, 0f, 0f, p.spark, 24f, 0f, 0, 0f, 0f, DamageElement.Lightning, 0f, 0f, 45, p.sparkWand);
        var stormStaff = Weapon("StormStaff", "Посох бури", "Буря", Staff, AttackStyle.ExplosiveProjectile, 32f, 1.15f, 0f, 0f, p.storm, 12f, 3.5f, 0, 0f, 0f, DamageElement.Lightning, 0f, 0.35f, 50, p.stormStaff);
        var leather = ArmorDef("LeatherArmor", "Кожаный доспех", "Кожа", 0.1f, 0f, 1.05f, 35, p.leatherArmor);
        var chain = ArmorDef("ChainArmor", "Кольчуга", "Кольч.", 0.2f, 20f, 1f, 45, p.chainArmor);
        var plate = ArmorDef("PlateArmor", "Латы", "Латы", 0.35f, 40f, 0.9f, 55, p.plateArmor);

        // --- Легенда (герой пролога) и её реликвии ---
        var legendBlade = Weapon("LegendBlade", "Клинок Легенды", "Клинок", Melee, AttackStyle.MeleeArc, 130f, 0.32f, 3.6f, 240f, null, 0f, 0f, 0, 0.3f, 0.25f, DamageElement.Fire, 25f, 0f, 999, p.sword);
        var legendArmor = ArmorDef("LegendArmor", "Доспех Легенды", "Легенда", 0.3f, 60f, 1.05f, 300, p.plateArmor);
        var flameSword = Weapon("FlameSword", "Пламенный клинок", "Пламя", Melee, AttackStyle.MeleeArc, 34f, 0.45f, 2.6f, 160f, null, 0f, 0f, 0, 0f, 0.05f, DamageElement.Fire, 8f, 0f, 150, p.sword);
        var dawnBow = Weapon("DawnBow", "Лук Зари", "Заря", Bow, AttackStyle.Projectile, 24f, 0.3f, 0f, 0f, p.arrow, 30f, 0f, 1, 0f, 0.1f, DamageElement.Physical, 0f, 0f, 150, p.longBow);
        var novaStaff = Weapon("NovaStaff", "Посох Сверхновой", "Нова", Staff, AttackStyle.ExplosiveProjectile, 30f, 0.65f, 0f, 0f, p.fireball, 16f, 3.2f, 0, 0f, 0f, DamageElement.Fire, 8f, 0f, 150, p.fireStaff);

        var legend = Asset<ClassDefinition>($"{DataDir}/Classes/Legend.asset", out cNew);
        if (cNew)
        {
            legend.displayName = "Легенда";
            legend.description = "Всемогущий герой пролога. В лобби не выбирается.";
            legend.color = new Color(1f, 0.8f, 0.35f);
            legend.maxHealth = 2500f; legend.moveSpeed = 7.5f;
            legend.attackStyle = AttackStyle.MeleeArc; legend.attackDamage = 130f; legend.attackCooldown = 0.32f; legend.attackRange = 3.6f; legend.attackArc = 240f;
            legend.abilityStyle = AbilityStyle.FireRing; legend.abilityName = "Сверхновая";
            legend.abilityCooldown = 2.5f; legend.abilityDamageMultiplier = 3f; legend.abilityRadius = 7f; legend.abilityColor = new Color(5f, 3f, 0.8f);
        }
        legend.weaponFamily = Melee; legend.startingWeapon = legendBlade;
        Dirty(legend);

        l1.relicPool = new[] { legendArmor };
        l2.relicPool = new[] { flameSword, dawnBow, novaStaff };
        l3.relicPool = new EquipmentDefinition[0];
        Dirty(l1, l2, l3);

        l1.style = p.pit; l2.style = p.ruins; l3.style = p.throne; prologue.style = p.throneGold;
        // Атмосфера под стиль этажа (проставляется при каждом Build Template).
        LightingPreset(l1, 0); LightingPreset(l2, 1); LightingPreset(l3, 2); LightingPreset(prologue, 3);
        Dirty(l1, l2, l3, prologue);

        warrior.modelPrefab = p.warriorModel; archer.modelPrefab = p.archerModel; mage.modelPrefab = p.mageModel;
        // Имена осколков в диалогах: невыбранный класс идёт рядом призраком и говорит свои реплики.
        warrior.soulSpeaker = Might.name; archer.soulSpeaker = Aim.name; mage.soulSpeaker = Magic.name;
        legend.modelPrefab = p.legendModel;
        Dirty(legend);
        warrior.weaponFamily = Melee; warrior.startingWeapon = sword;
        archer.weaponFamily = Bow; archer.startingWeapon = shortBow;
        mage.weaponFamily = Staff; mage.startingWeapon = fireStaff;
        Dirty(warrior, archer, mage);

        // --- Дары ---
        Color any = new Color(1f, 0.85f, 0.45f), wc = new Color(1f, 0.45f, 0.35f), ac = new Color(0.45f, 1f, 0.5f), mc = new Color(0.55f, 0.65f, 1f);
        var perks = new[]
        {
            Perk("Vampirism", "Вампиризм", "ВАМП", "5% нанесённого урона лечит вас", null, 3, any, PerkEffect.StatBonus, 0f, StatType.Lifesteal, 0.05f),
            Perk("SecondWind", "Второе дыхание", "ВДОХ", "Раз за этаж: вместо падения встаёте с 30% HP", null, 1, any, PerkEffect.SecondWind, 0f),
            Perk("DashStrike", "Удар рывком", "РЫВОК", "Рывок наносит урон вокруг в конце", null, 2, any, PerkEffect.DashStrike, 0.8f),
            Perk("Thorns", "Шипы", "ШИПЫ", "Атакующие вас получают 12 урона", null, 3, any, PerkEffect.StatBonus, 0f, StatType.Thorns, 12f),
            Perk("QuickAbility", "Быстрое умение", "КД", "−20% перезарядки умения", null, 2, any, PerkEffect.StatBonus, 0f, StatType.AbilityCooldown, 0.2f),
            Perk("Greed", "Жадность", "ЗОЛОТО", "+35% золота с врагов", null, 2, any, PerkEffect.StatBonus, 0f, StatType.GoldFind, 0.35f),
            Perk("Toughness", "Закалка", "ЗАКАЛ", "+30 к максимальному здоровью", null, 3, any, PerkEffect.StatBonus, 0f, StatType.MaxHealth, 30f),

            Perk("Shockwave", "Ударная волна", "ВОЛНА", "Каждый 3-й удар выпускает пробивающую волну", warrior, 2, wc, PerkEffect.Shockwave, 0.8f),
            Perk("WideSwing", "Широкий замах", "ЗАМАХ", "+50° дуги и +20% дальности удара", warrior, 2, wc, PerkEffect.StatBonus, 0f, StatType.ArcBonus, 50f, StatType.RangeBonus, 0.2f),
            Perk("Rage", "Ярость", "ЯРОСТЬ", "+40% урона, когда здоровья меньше 40%", warrior, 2, wc, PerkEffect.Rage, 0.4f),
            Perk("StunStrikes", "Оглушающие удары", "ОГЛУШ", "Удары оглушают врагов на 0.35 с", warrior, 2, wc, PerkEffect.StatBonus, 0f, StatType.StunOnHit, 0.35f),

            Perk("ExtraArrow", "Дополнительная стрела", "+СТРЕЛА", "+1 стрела в залпе (веером)", archer, 3, ac, PerkEffect.StatBonus, 0f, StatType.ExtraProjectiles, 1f),
            Perk("Pierce", "Пронзание", "ПРОНЗ", "Стрелы пробивают ещё одну цель", archer, 3, ac, PerkEffect.StatBonus, 0f, StatType.Pierce, 1f),
            Perk("ExplosiveArrows", "Взрывные стрелы", "ВЗРЫВ", "Стрелы взрываются при попадании", archer, 1, ac, PerkEffect.StatBonus, 0f, StatType.ExplosionFlat, 1.4f),
            Perk("Precision", "Меткость", "КРИТ", "+15% шанса крита, +30% крит. урона", archer, 2, ac, PerkEffect.StatBonus, 0f, StatType.CritChance, 0.15f, StatType.CritDamage, 0.3f),

            Perk("FireAttacks", "Огненные атаки", "ОГОНЬ", "Атаки поджигают: 8 урона в секунду", mage, 3, mc, PerkEffect.StatBonus, 0f, StatType.BurnDps, 8f),
            Perk("BigExplosion", "Большой взрыв", "РАДИУС", "+35% радиуса взрывов", mage, 2, mc, PerkEffect.StatBonus, 0f, StatType.ExplosionRadius, 0.35f),
            Perk("ChainLightning", "Цепная молния", "МОЛНИЯ", "Попадания бьют молнией 2 врагов рядом", mage, 2, mc, PerkEffect.ChainLightning, 0.5f),
            Perk("DoubleCast", "Двойной каст", "×2", "+1 снаряд в каждой атаке", mage, 2, mc, PerkEffect.StatBonus, 0f, StatType.ExtraProjectiles, 1f),
        };

        theme.lootSettings = Asset<LootSettings>($"{DataDir}/Loot/LootSettings.asset", out _);
        theme.weapons = new[] { sword, axe, hammer, shortBow, longBow, crossbow, fireStaff, sparkWand, stormStaff };
        theme.armors = new[] { leather, chain, plate };
        theme.perks = perks;
        theme.equipmentPickup = p.equipmentPickup;
        theme.shockwaveProjectile = p.shockwave;
        theme.particleMaterial = m.particle;
        Dirty(theme);

        return new Data
        {
            theme = theme, classes = new[] { warrior, archer, mage }, levels = new[] { l1, l2, l3 },
            prologue = prologue, legend = legend, legendWeapon = legendBlade, legendArmor = legendArmor,
            story = CreateStory()
        };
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

    private static readonly Speaker Legend = new Speaker("Легенда", new Color(1f, 0.8f, 0.35f), 0.9f);
    private static readonly Speaker Lord = new Speaker("Повелитель склепа", new Color(1f, 0.32f, 0.25f), 0.55f);
    private static readonly Speaker Voice = new Speaker("Голос сверху", new Color(0.85f, 0.35f, 0.3f), 0.5f);
    private static readonly Speaker Might = new Speaker("Осколок силы", new Color(1f, 0.5f, 0.4f), 0.8f);
    private static readonly Speaker Aim = new Speaker("Осколок меткости", new Color(0.45f, 1f, 0.5f), 1.2f);
    private static readonly Speaker Magic = new Speaker("Осколок магии", new Color(0.55f, 0.7f, 1f), 1f);

    private static Story CreateStory()
    {
        return new Story
        {
            prologueIntro = Dialogue("Prologue_Intro", DialogueMode.Modal,
                (Legend, "Последний зал. Последний босс. Сундуки вскрыты, ловушки обезврежены..."),
                (Legend, "Честно? Даже скучно.")),
            prologueBossSighted = Dialogue("Prologue_BossSighted", DialogueMode.Bark,
                (Lord, "А, герой. Опять. Каждый век одно и то же.")),
            prologueBossHalf = Dialogue("Prologue_BossHalf", DialogueMode.Bark,
                (Lord, "Ты хоть знаешь, сколько стоит ремонт этого трона?!"),
                (Legend, "Пришли счёт моему казначею.")),
            prologueShatter = Dialogue("Prologue_Shatter", DialogueMode.ModalLive,
                (Lord, "ХВАТИТ!"),
                (Lord, "Приходите, бьёте, выносите сокровища... НАДОЕЛИ!"),
                (Lord, "Начните. С. НАЧАЛА!"),
                (Legend, "Погоди, это что, люк?.."),
                (Lord, "РАСКОЛ!")),
            floor1 = Dialogue("Floor1_Intro", DialogueMode.Modal,
                (Might, "Ох... Где мы? И почему я — только треть себя?"),
                (Magic, "На самом дне. Сюда Повелитель сбрасывает мусор. И, похоже, героев."),
                (Voice, "Добро пожаловать в Яму отбросов! Ваши вещички я раздал местным. Носят — не жалуются!"),
                (Aim, "Значит, наверх. Этаж за этажом. И заберём своё.")),
            floor2 = Dialogue("Floor2_Intro", DialogueMode.Bark,
                (Voice, "Ещё живы?! Ладно. Перестрою подземелье — заблудитесь!"),
                (Magic, "Он каждый раз двигает комнаты. Нервничает.")),
            floor3 = Dialogue("Floor3_Intro", DialogueMode.Bark,
                (Voice, "Вы что, серьёзно лезете обратно? ОХРАНА!"),
                (Might, "Знакомый зал. В прошлый раз мы были тут... целыми.")),
            bossEncounter = Dialogue("Boss_Encounter", DialogueMode.Modal,
                (Lord, "Опять вы. Только теперь — по кусочкам."),
                (Might, "Верни наш шмот, и разойдёмся."),
                (Lord, "Никогда! Это теперь МОЯ коллекция!")),
            victory = Dialogue("Victory", DialogueMode.Modal,
                (Lord, "Ладно! ЛАДНО! Забирайте свой хлам и уходите через парадную!"),
                (Magic, "Можем снова слиться в одного героя..."),
                (Aim, "...Или нет. Втроём веселее."),
                (Might, "Согласен. И лут делить интереснее.")),
            relicSpotted = Dialogue("Relic_Spotted", DialogueMode.Bark,
                (Might, "Эй! Этот {enemy} нацепил наш {item}!")),
            relicRecovered = Dialogue("Relic_Recovered", DialogueMode.Bark,
                (Magic, "{item} снова наш! Правда, сила в нём едва теплится."))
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

    private static EquipmentDefinition Weapon(string file, string name, string shortName, WeaponFamily family, AttackStyle style,
        float damage, float cooldown, float range, float arc, Projectile projectile, float projectileSpeed, float explosion,
        int pierce, float stun, float crit, DamageElement element, float burn, float slow, int price, GameObject visual)
    {
        var e = Asset<EquipmentDefinition>($"{DataDir}/Equipment/{file}.asset", out bool created);
        if (created)
        {
            e.displayName = name; e.shortName = shortName; e.slot = EquipmentSlot.Weapon; e.family = family;
            e.attackStyle = style; e.damage = damage; e.cooldown = cooldown; e.range = range; e.arc = Mathf.Max(10f, arc);
            e.projectileSpeed = projectileSpeed; e.explosionRadius = explosion; e.pierce = pierce; e.stun = stun;
            e.critBonus = crit; e.element = element; e.burnDps = burn; e.slow = slow; e.basePrice = price;
        }
        e.projectilePrefab = projectile;
        e.visualPrefab = visual;
        Dirty(e);
        return e;
    }

    private static EquipmentDefinition ArmorDef(string file, string name, string shortName, float armor, float health, float speedMul, int price, GameObject visual)
    {
        var e = Asset<EquipmentDefinition>($"{DataDir}/Equipment/{file}.asset", out bool created);
        if (created)
        {
            e.displayName = name; e.shortName = shortName; e.slot = EquipmentSlot.Armor;
            e.armor = armor; e.bonusHealth = health; e.moveSpeedMultiplier = speedMul; e.basePrice = price;
        }
        e.visualPrefab = visual;
        Dirty(e);
        return e;
    }

    private static PerkDefinition Perk(string file, string name, string shortName, string desc, ClassDefinition cls, int maxStacks,
        Color color, PerkEffect effect, float value, StatType? stat = null, float statValue = 0f, StatType? stat2 = null, float stat2Value = 0f)
    {
        var p = Asset<PerkDefinition>($"{DataDir}/Perks/{file}.asset", out bool created);
        if (created)
        {
            p.displayName = name; p.shortName = shortName; p.description = desc; p.maxStacks = maxStacks; p.color = color;
            p.effect = effect; p.value = value;
            p.useStat = stat.HasValue; if (stat.HasValue) { p.stat = stat.Value; p.statValue = statValue; }
            p.useStat2 = stat2.HasValue; if (stat2.HasValue) { p.stat2 = stat2.Value; p.stat2Value = stat2Value; }
        }
        p.requiredClass = cls;
        Dirty(p);
        return p;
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

    private static LootTable Table(string file, float chance, params (ItemDefinition item, float weight)[] entries)
    {
        var t = Asset<LootTable>($"{DataDir}/Loot/{file}.asset", out bool created);
        if (created)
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
    // Освещение уровней
    // =====================================================================

    /// <summary>Пресет атмосферы: читаемая база (ambient + луна с тенями), темнота — только вдали (туман за камерой).</summary>
    // Размер этажа и кривая сложности (проставляются при каждом Build Template).
    private static void ConfigureFloor(LevelDefinition l, Vector2Int grid, int rooms, int budget, float hp, float dmg,
        float hpBonus, float dmgBonus, int startMaxCost, Vector2 budgetRange)
    {
        l.layoutGrid = grid;
        l.roomCount = rooms;
        l.enemyBudgetPerRoom = budget;
        l.enemyHealthMultiplier = hp;
        l.enemyDamageMultiplier = dmg;
        l.progressHealthBonus = hpBonus;
        l.progressDamageBonus = dmgBonus;
        l.progressEliteBonus = 0.06f;
        l.startMaxEnemyCost = startMaxCost;
        l.budgetScaleRange = budgetRange;
    }

    private static void LightingPreset(LevelDefinition l, int index)
    {
        l.fogStart = 38f;
        l.fogEnd = 85f;
        switch (index)
        {
            case 0: // Яма отбросов — сырой холодный камень, бирюзовые огни
                l.ambientColor = new Color(0.16f, 0.22f, 0.24f); l.fogColor = new Color(0.01f, 0.03f, 0.035f);
                l.moonColor = new Color(0.45f, 0.75f, 0.85f); l.moonIntensity = 0.5f;
                l.torchColor = new Color(0.35f, 0.9f, 1f); l.torchIntensity = 6f; l.torchChance = 0.16f;
                break;
            case 1: // Затопленные пещеры — заросшие руины, зеленоватый полумрак, оранжевые факелы
                l.ambientColor = new Color(0.2f, 0.25f, 0.17f); l.fogColor = new Color(0.02f, 0.035f, 0.02f);
                l.moonColor = new Color(0.6f, 0.8f, 0.55f); l.moonIntensity = 0.55f;
                l.torchColor = new Color(1f, 0.55f, 0.22f); l.torchIntensity = 6.5f; l.torchChance = 0.18f;
                break;
            case 2: // Тронный зал — холодный синий, бирюзовое пламя
                l.ambientColor = new Color(0.22f, 0.24f, 0.32f); l.fogColor = new Color(0.015f, 0.02f, 0.04f);
                l.moonColor = new Color(0.55f, 0.68f, 1f); l.moonIntensity = 0.62f;
                l.torchColor = new Color(0.3f, 0.85f, 1f); l.torchIntensity = 6.5f; l.torchChance = 0.2f;
                break;
            case 3: // Пролог — золотой тронный зал во всём великолепии
                l.ambientColor = new Color(0.32f, 0.26f, 0.18f); l.fogColor = new Color(0.05f, 0.035f, 0.02f);
                l.moonColor = new Color(1f, 0.82f, 0.55f); l.moonIntensity = 0.7f;
                l.torchColor = new Color(1f, 0.7f, 0.3f); l.torchIntensity = 7f; l.torchChance = 0.3f;
                break;
            default: // Логово — красный
                l.ambientColor = new Color(0.28f, 0.12f, 0.12f); l.fogColor = new Color(0.06f, 0.015f, 0.015f);
                l.moonColor = new Color(0.9f, 0.4f, 0.35f); l.moonIntensity = 0.45f;
                l.torchColor = new Color(1f, 0.3f, 0.15f); l.torchIntensity = 6.5f;
                break;
        }
        EditorUtility.SetDirty(l);
    }

    /// <summary>Сбрасывает освещение уровней и экспозицию к пресету шаблона (баланс не трогает).</summary>
    [MenuItem("Tools/Dungeon/Reset Level Lighting")]
    public static void ResetLevelLighting()
    {
        string[] files = { "Level1_Crypt", "Level2_Caves", "Level3_Lair", "Level0_Prologue" };
        for (int i = 0; i < files.Length; i++)
        {
            var l = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"{DataDir}/Levels/{files[i]}.asset");
            if (l != null) LightingPreset(l, i);
        }
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
        if (profile != null)
        {
            if (profile.TryGet<ColorAdjustments>(out var ca)) ca.postExposure.Override(0.35f);
            if (profile.TryGet<Vignette>(out var vg)) vg.intensity.Override(0.32f);
            EditorUtility.SetDirty(profile);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[DungeonTemplate] Освещение уровней сброшено к пресету.");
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

    private static void BuildGameScene(Data data, VolumeProfile profile)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupRenderSettings();
        var cam = CreateCamera(new Color(0.02f, 0.02f, 0.035f));
        cam.gameObject.AddComponent<IsoCameraRig>();

        var lightGo = new GameObject("Moonlight");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.45f, 0.55f, 0.85f);
        light.intensity = 0.55f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

        CreateVolume(profile);

        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<GameManager>();
        var gen = gmGo.AddComponent<DungeonGenerator>();
        gen.theme = data.theme;
        gm.theme = data.theme;
        gm.classes = data.classes;
        gm.levels = data.levels;
        gm.generator = gen;
        gm.mainLight = light;
        gm.prologueLevel = data.prologue;
        gm.legendClass = data.legend;
        gm.legendWeapon = data.legendWeapon;
        gm.legendArmor = data.legendArmor;

        new GameObject("HUD").AddComponent<HUD>();

        // Сюжет и онбординг
        var storyGo = new GameObject("Story");
        storyGo.AddComponent<DialogueUI>();
        storyGo.AddComponent<TutorialHints>();
        var story = storyGo.AddComponent<StoryDirector>();
        var st = data.story;
        story.prologueIntro = st.prologueIntro;
        story.prologueBossSighted = st.prologueBossSighted;
        story.prologueBossHalf = st.prologueBossHalf;
        story.prologueShatter = st.prologueShatter;
        story.floor1Intro = st.floor1;
        story.floor2Intro = st.floor2;
        story.floor3Intro = st.floor3;
        story.bossEncounter = st.bossEncounter;
        story.victory = st.victory;
        story.relicSpotted = st.relicSpotted;
        story.relicRecovered = st.relicRecovered;
        EditorSceneManager.SaveScene(scene, GameScenePath);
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
