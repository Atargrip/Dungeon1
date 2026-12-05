using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // Карта мира: круглая мини-карта слева сверху (повёрнута как камера, центр — ГГ) и большая карта по M / R3.
    // Рисунок — Resources/UI/WorldMap.png (запекает WorldMapBaker), регионы клеток — WorldMapData.
    // Туман: неоткрытый регион закрыт, следующий после побеждённого стража — силуэт с «?», открытый — чистый.
    // Значки: тренеры, стражи, жители с заданиями (! / ?), сундуки, ворота, рынок, аукцион, инкубатор, мельница,
    // кольцо — цель отслеживаемого задания (на мини-карте прижимается к краю, если далеко).
    public class WorldMapUI : MonoBehaviour
    {
        public static WorldMapUI Instance { get; private set; }

        private static readonly Color Paper = new Color(0.91f, 0.85f, 0.70f);
        private static readonly Color InkCol = new Color(0.28f, 0.18f, 0.10f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f);

        private const float MiniRadius = 125f;
        private const float MiniPpm = 4f;
        private const float BigPpm = 3.55f;

        private WorldMapData data;
        private Texture2D mapTex, fogTex;
        private Color32[] fogPx;
        private float[] regionFog = new float[0], regionFogTarget = new float[0];
        private int fogKey = -1;

        // Мини-карта
        private RectTransform miniRoot, miniRotor, miniMap, miniIcons, miniNorth;
        private Image miniHero;
        private readonly List<Icon> miniPool = new List<Icon>();
        private Icon miniTarget;

        // Большая карта
        private RectTransform bigRoot, bigRotor, bigMap, bigIcons, questList;
        private Image bigHero;
        private Icon bigTarget;
        private readonly List<Icon> bigPool = new List<Icon>();
        private readonly List<Text> bigRegionLabels = new List<Text>();
        private readonly List<Text> questRows = new List<Text>();
        private Text questHeader, footer;
        private readonly List<QuestDefinition> quests = new List<QuestDefinition>();
        private int questCursor;
        private bool bigWasOpen;

        // Места интереса
        private struct Poi
        {
            public Vector3 pos;
            public Sprite sprite;
            public Color color;
            public string glyph;
            public Color glyphColor;
            public int region;     // -1 — показывать всегда
            public float size;
        }

        private class Icon
        {
            public RectTransform rt;
            public Image img;
            public Text glyph;
        }

        private readonly List<Poi> pois = new List<Poi>();
        private float poiTimer;
        private Vector3? target;
        /// <summary>Куда идти: цель отслеживаемого задания, а без неё — ближайший, кто даёт новое задание.</summary>
        public Vector3? QuestTarget => target;
        public bool TargetIsOffer { get; private set; }
        public bool MiniVisible => miniRoot != null && miniRoot.gameObject.activeSelf;
        private TrainerNPC[] trainerNpcs;
        private TalkNPC[] talkNpcs;
        private WorldChest[] chests;
        private Vector3? shopPos, auctionPos, incubatorPos;
        private readonly List<(Vector3 center, bool open, int region)> gates = new List<(Vector3, bool, int)>();

        private static Sprite sSword, sCrown, sChest, sLock, sArch, sBag, sEgg, sMill, sPerson, sArrow, sCircle, sRing, sDot;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            gameObject.AddComponent<QuestBeacon>();
            data = WorldMapData.Load();
            var spr = Resources.Load<Sprite>(WorldMapData.TexturePath);
            mapTex = spr != null ? spr.texture : null;
            if (data == null || mapTex == null)
            {
                Debug.LogWarning("[WorldMap] Нет WorldMapData / WorldMap.png — запустите Tools > Dungeon > Bake World Map.");
                enabled = false;
                return;
            }
            MakeSprites();
            int rc = Mathf.Max(1, data.RegionCount);
            regionFog = new float[rc];
            regionFogTarget = new float[rc];
            fogTex = new Texture2D(data.cellsX, data.cellsZ, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            fogPx = new Color32[data.cellsX * data.cellsZ];

            var cgo = new GameObject("World Map Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            BuildMini(cgo.transform);
            BuildBig(cgo.transform);

            var gm = GameManager.Instance;
            if (gm != null) gm.RegionRevealed += _ => fogKey = -1;
            UpdateFog(true);
        }

        // ------------------------------------------------------------------ построение
        private void BuildMini(Transform parent)
        {
            float d = MiniRadius * 2f;
            miniRoot = HUD.NewRect("MiniMap", parent);
            HUD.Place(miniRoot, new Vector2(1f, 1f), new Vector2(-34f, -22f), new Vector2(d + 12f, d + 12f), new Vector2(1f, 1f));

            var rim = HUD.Img("Rim", miniRoot, new Color(0.22f, 0.14f, 0.08f, 0.95f));
            rim.sprite = sCircle;
            HUD.Stretch(rim.rectTransform, 0f, 0f, 0f, 0f);

            var mask = HUD.Img("Mask", miniRoot, Paper);
            mask.sprite = sCircle;
            HUD.Stretch(mask.rectTransform, 6f, 6f, 6f, 6f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            miniRotor = HUD.NewRect("Rotor", mask.rectTransform);
            HUD.Place(miniRotor, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            miniMap = MakeMapLayers(miniRotor, MiniPpm);

            miniIcons = HUD.NewRect("Icons", mask.rectTransform);
            HUD.Place(miniIcons, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var ring = HUD.Img("Ring", miniRoot, new Color(0.35f, 0.24f, 0.12f, 1f));
            ring.sprite = sRing;
            HUD.Stretch(ring.rectTransform, 2f, 2f, 2f, 2f);

            miniHero = HUD.Img("Hero", miniRoot, new Color(1f, 0.92f, 0.45f));
            miniHero.sprite = sArrow;
            HUD.Place(miniHero.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));

            var n = HUD.Txt("North", miniRoot, "С", 15, TextAnchor.MiddleCenter, new Color(0.98f, 0.92f, 0.75f));
            GameFont.MakeTitle(n, 13);
            miniNorth = n.rectTransform;
            HUD.Place(miniNorth, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));

            miniTarget = MakeIcon(miniRoot, sRing, 30f);
            miniTarget.img.color = new Color(1f, 0.35f, 0.2f);

            var hint = HUD.Txt("Hint", miniRoot, "<color=#FFD966>M / R3</color> — карта", 15, TextAnchor.UpperCenter, new Color(0.95f, 0.9f, 0.8f, 0.85f));
            HUD.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(300f, 26f), new Vector2(0.5f, 1f));
        }

        private RectTransform MakeMapLayers(RectTransform rotor, float ppm)
        {
            var size = data.WorldSize * ppm;
            var map = HUD.NewRect("Map", rotor);
            map.anchorMin = map.anchorMax = new Vector2(0.5f, 0.5f);
            map.pivot = Vector2.zero;
            map.sizeDelta = size;
            var img = map.gameObject.AddComponent<RawImage>();
            img.texture = mapTex;
            img.raycastTarget = false;

            var fog = HUD.NewRect("Fog", map);
            HUD.Stretch(fog, 0f, 0f, 0f, 0f);
            var fimg = fog.gameObject.AddComponent<RawImage>();
            fimg.texture = fogTex;
            fimg.raycastTarget = false;
            return map;
        }

        private void BuildBig(Transform parent)
        {
            var shade = HUD.Img("MapShade", parent, new Color(0.02f, 0.015f, 0.01f, 0.78f));
            HUD.Stretch(shade.rectTransform, 0f, 0f, 0f, 0f);
            bigRoot = shade.rectTransform;

            var paperSprite = Resources.Load<Sprite>("UI/MapFrame"); // пергамент с золотой рамкой (картинка пользователя)
            var sheet = HUD.Img("Sheet", bigRoot, paperSprite != null ? Color.white : Paper);
            sheet.sprite = paperSprite;
            sheet.preserveAspect = true;
            HUD.Place(sheet.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-250f, 0f), new Vector2(1000f, 965f));

            var title = HUD.Txt("Title", sheet.rectTransform, "КАРТА ДИОРАМЫ", 26, TextAnchor.UpperCenter, new Color(0.32f, 0.2f, 0.1f));
            GameFont.MakeTitle(title, 24);
            title.GetComponent<Outline>().effectColor = new Color(1f, 0.95f, 0.8f, 0.4f);
            HUD.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(700f, 40f), new Vector2(0.5f, 1f));

            // Окно с картой (обрезает края пергаментом).
            var window = HUD.Img("Window", sheet.rectTransform, Color.clear);
            HUD.Place(window.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(780f, 720f));
            window.gameObject.AddComponent<RectMask2D>();
            bigRotor = HUD.NewRect("Rotor", window.rectTransform);
            HUD.Place(bigRotor, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bigMap = MakeMapLayers(bigRotor, BigPpm);
            bigMap.anchoredPosition = -data.WorldSize * 0.5f * BigPpm;

            for (int i = 0; i < data.RegionCount; i++)
            {
                var t = HUD.Txt("Region" + i, window.rectTransform, "", 15, TextAnchor.MiddleCenter, new Color(0.25f, 0.15f, 0.07f));
                GameFont.MakeTitle(t, 13);
                t.GetComponent<Outline>().effectColor = new Color(1f, 0.96f, 0.85f, 0.85f);
                HUD.Place(t.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 60f));
                bigRegionLabels.Add(t);
            }

            bigIcons = HUD.NewRect("Icons", window.rectTransform);
            HUD.Place(bigIcons, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bigTarget = MakeIcon(window.rectTransform, sRing, 40f);
            bigTarget.img.color = new Color(1f, 0.3f, 0.15f);
            bigHero = HUD.Img("Hero", window.rectTransform, new Color(1f, 0.92f, 0.45f));
            bigHero.sprite = sArrow;
            HUD.Place(bigHero.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));

            // Справа: задания и легенда.
            var side = UIStyle.Panel("Side", bigRoot, FrameKind.Bronze).rectTransform;
            HUD.Place(side, new Vector2(0.5f, 0.5f), new Vector2(560f, 0f), new Vector2(620f, 900f));
            var stripe = HUD.Img("Stripe", side, Color.clear).rectTransform;
            stripe.anchorMin = new Vector2(0f, 1f);
            stripe.anchorMax = new Vector2(1f, 1f);
            stripe.pivot = new Vector2(0.5f, 1f);
            stripe.sizeDelta = new Vector2(0f, 4f);

            questHeader = HUD.Txt("QHeader", side, "ЗАДАНИЯ", 20, TextAnchor.UpperLeft, Gold);
            GameFont.MakeTitle(questHeader, 18);
            HUD.Place(questHeader.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -26f), new Vector2(560f, 34f), new Vector2(0f, 1f));
            questList = HUD.NewRect("Quests", side);
            HUD.Place(questList, new Vector2(0f, 1f), new Vector2(20f, -70f), new Vector2(580f, 440f), new Vector2(0f, 1f));
            for (int i = 0; i < 8; i++)
            {
                var row = HUD.Txt("Q" + i, questList, "", 19, TextAnchor.UpperLeft, Paper);
                HUD.Place(row.rectTransform, new Vector2(0f, 1f), new Vector2(8f, -i * 55f), new Vector2(564f, 54f), new Vector2(0f, 1f));
                questRows.Add(row);
            }

            var legendTitle = HUD.Txt("LHeader", side, "ОБОЗНАЧЕНИЯ", 18, TextAnchor.UpperLeft, Gold);
            GameFont.MakeTitle(legendTitle, 16);
            HUD.Place(legendTitle.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -540f), new Vector2(560f, 30f), new Vector2(0f, 1f));
            var legend = new (Sprite s, Color c, string text)[]
            {
                (sArrow, new Color(1f, 0.92f, 0.45f), "ты"),
                (sRing, new Color(1f, 0.3f, 0.15f), "цель задания"),
                (sSword, new Color(0.9f, 0.32f, 0.25f), "соперник"),
                (sCrown, Gold, "страж региона"),
                (sPerson, new Color(0.95f, 0.9f, 0.75f), "житель  (! — задание, ? — сдать)"),
                (sChest, new Color(0.85f, 0.6f, 0.25f), "сундук"),
                (sLock, new Color(0.75f, 0.35f, 0.3f), "закрытые ворота"),
                (sBag, new Color(0.95f, 0.8f, 0.35f), "лавка"),
                (sEgg, new Color(0.6f, 0.85f, 0.95f), "аукцион и инкубатор"),
            };
            for (int i = 0; i < legend.Length; i++)
            {
                int col = i % 2, row = i / 2;
                var pos = new Vector2(30f + col * 290f, -584f - row * 52f);
                var ic = HUD.Img("L" + i, side, legend[i].c);
                ic.sprite = legend[i].s;
                HUD.Place(ic.rectTransform, new Vector2(0f, 1f), pos, new Vector2(26f, 26f), new Vector2(0f, 1f));
                var lt = HUD.Txt("LT" + i, side, legend[i].text, 16, TextAnchor.UpperLeft, new Color(0.85f, 0.8f, 0.7f));
                HUD.Place(lt.rectTransform, new Vector2(0f, 1f), pos + new Vector2(36f, 2f), new Vector2(250f, 48f), new Vector2(0f, 1f));
            }

            footer = HUD.Txt("Foot", side, "↑/↓ — какое задание вести  ·  M / R3 / B — закрыть", 16, TextAnchor.LowerCenter, new Color(0.7f, 0.66f, 0.58f));
            HUD.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(580f, 30f), new Vector2(0.5f, 0f));

            bigRoot.gameObject.SetActive(false);
        }

        private Icon MakeIcon(RectTransform parent, Sprite s, float size)
        {
            var ic = new Icon();
            ic.img = HUD.Img("Icon", parent, Color.white);
            ic.img.sprite = s;
            ic.rt = ic.img.rectTransform;
            HUD.Place(ic.rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            ic.glyph = HUD.Txt("Glyph", ic.rt, "", 14, TextAnchor.LowerCenter, Gold);
            GameFont.MakeTitle(ic.glyph, 14);
            HUD.Place(ic.glyph.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(40f, 26f), new Vector2(0.5f, 0f));
            return ic;
        }

        // ------------------------------------------------------------------ кадр
        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (gm == null || miniRoot == null) return;
            var hero = gm.Hero;
            bool heroOk = hero != null && hero.gameObject.activeInHierarchy && !gm.InAttic;
            bool intro = StoryDirector.Instance != null && StoryDirector.Instance.IntroRunning;

            bool showBig = heroOk && gm.State == GameState.Map;
            bool showMini = heroOk && !intro && (gm.State == GameState.Overworld || gm.State == GameState.Shop);
            if (gm.State == GameState.Map && !heroOk) gm.SetState(GameState.Overworld);

            if (showMini != miniRoot.gameObject.activeSelf) miniRoot.gameObject.SetActive(showMini);
            if (showBig != bigRoot.gameObject.activeSelf) bigRoot.gameObject.SetActive(showBig);
            if (!showMini && !showBig)
            {
                bigWasOpen = false;
                return;
            }

            UpdateFog(false);
            poiTimer -= Time.unscaledDeltaTime;
            if (poiTimer <= 0f || (showBig && !bigWasOpen))
            {
                poiTimer = 0.3f;
                CollectPois(gm);
            }

            float yaw = IsoCameraRig.Instance != null ? IsoCameraRig.Instance.yaw : 45f;
            var hp = new Vector2(hero.transform.position.x, hero.transform.position.z);
            // Корень героя не вращается — поворачивается только модель; взгляд хранится в Facing.
            var fwd = new Vector2(hero.Facing.x, hero.Facing.z);

            if (showMini) DrawMini(hp, fwd, yaw);
            if (showBig)
            {
                if (!bigWasOpen)
                {
                    bigWasOpen = true;
                    questCursor = -1;
                    AudioManager.Play(SoundId.ItemPickup, 0.5f, 0.8f);
                }
                DrawBig(gm, hp, fwd, yaw);
            }
            else bigWasOpen = false;
        }

        private static Vector2 Rot(Vector2 v, float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private static float ArrowAngle(Vector2 screenDir) => Mathf.Atan2(screenDir.y, screenDir.x) * Mathf.Rad2Deg - 90f;

        private void DrawMini(Vector2 hp, Vector2 fwd, float yaw)
        {
            miniRotor.localRotation = Quaternion.Euler(0f, 0f, yaw);
            miniMap.anchoredPosition = -hp * MiniPpm;
            miniHero.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ArrowAngle(Rot(fwd, yaw)));
            miniNorth.anchoredPosition = Rot(Vector2.up, yaw) * (MiniRadius - 4f);

            float lim = MiniRadius - 10f;
            int used = 0;
            foreach (var p in pois)
            {
                if (!Visible(p)) continue;
                var sp = Rot(new Vector2(p.pos.x, p.pos.z) - hp, yaw) * MiniPpm;
                if (sp.sqrMagnitude > lim * lim) continue;
                var ic = Take(miniPool, miniIcons, used++, 22f);
                Show(ic, p, sp, 0.85f);
            }
            for (int i = used; i < miniPool.Count; i++) miniPool[i].rt.gameObject.SetActive(false);

            miniTarget.rt.gameObject.SetActive(target.HasValue);
            if (target.HasValue)
            {
                var sp = Rot(new Vector2(target.Value.x, target.Value.z) - hp, yaw) * MiniPpm;
                bool edge = sp.magnitude > lim;
                if (edge) sp = sp.normalized * lim;
                miniTarget.rt.anchoredPosition = sp;
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.12f;
                miniTarget.rt.localScale = Vector3.one * (edge ? 0.7f : pulse);
                miniTarget.glyph.text = edge ? "»" : "";
                miniTarget.glyph.color = miniTarget.img.color;
                miniTarget.rt.localRotation = edge ? Quaternion.Euler(0f, 0f, ArrowAngle(sp) + 90f) : Quaternion.identity;
            }
        }

        private void DrawBig(GameManager gm, Vector2 hp, Vector2 fwd, float yaw)
        {
            var center = data.WorldSize * 0.5f;
            bigRotor.localRotation = Quaternion.Euler(0f, 0f, yaw);
            bigHero.rectTransform.anchoredPosition = Rot(hp - center, yaw) * BigPpm;
            bigHero.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ArrowAngle(Rot(fwd, yaw)));
            bigHero.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.1f);

            int used = 0;
            foreach (var p in pois)
            {
                if (!Visible(p)) continue;
                var ic = Take(bigPool, bigIcons, used++, 24f);
                Show(ic, p, Rot(new Vector2(p.pos.x, p.pos.z) - center, yaw) * BigPpm, 1.15f);
            }
            for (int i = used; i < bigPool.Count; i++) bigPool[i].rt.gameObject.SetActive(false);

            bigTarget.rt.gameObject.SetActive(target.HasValue);
            if (target.HasValue)
            {
                bigTarget.rt.anchoredPosition = Rot(new Vector2(target.Value.x, target.Value.z) - center, yaw) * BigPpm;
                bigTarget.rt.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.12f);
            }

            for (int i = 0; i < bigRegionLabels.Count; i++)
            {
                var t = bigRegionLabels[i];
                bool open = gm.IsRevealed(i);
                bool known = !open && Known(gm, i);
                t.text = open ? RegionName(gm, i) : known ? "?" : "";
                t.fontSize = known ? 40 : 15;
                t.rectTransform.anchoredPosition = Rot(data.regionCenters[i] - center, yaw) * BigPpm + new Vector2(0f, open ? 0f : 0f);
            }

            UpdateQuestList(gm);
        }

        private string RegionName(GameManager gm, int i)
        {
            if (gm.regionNames != null && i < gm.regionNames.Length && !string.IsNullOrEmpty(gm.regionNames[i])) return gm.regionNames[i];
            return data.regionNames != null && i < data.regionNames.Length ? data.regionNames[i] : "";
        }

        private void UpdateQuestList(GameManager gm)
        {
            var qm = QuestManager.Instance;
            quests.Clear();
            if (qm != null) quests.AddRange(qm.Journal(false));
            var tracked = qm != null ? qm.Tracked : null;
            if (questCursor < 0) questCursor = Mathf.Max(0, quests.IndexOf(tracked));
            int v = gm.HeroInput != null ? gm.HeroInput.MenuVertical : 0;
            if (v != 0 && quests.Count > 0 && qm != null)
            {
                questCursor = (questCursor + v + quests.Count) % quests.Count;
                qm.Pinned = quests[questCursor];
                tracked = quests[questCursor];
                poiTimer = 0f;
                AudioManager.Play(SoundId.UiMove);
            }
            questCursor = quests.Count == 0 ? 0 : Mathf.Clamp(questCursor, 0, quests.Count - 1);
            int first = Mathf.Clamp(questCursor - questRows.Count + 1, 0, Mathf.Max(0, quests.Count - questRows.Count));
            for (int i = 0; i < questRows.Count; i++)
            {
                int k = first + i;
                var row = questRows[i];
                if (k >= quests.Count)
                {
                    row.text = i == 0 && quests.Count == 0 ? "<color=#9a9282>Заданий нет. Ищи «!» над жителями.</color>" : "";
                    continue;
                }
                var q = quests[k];
                bool sel = q == tracked;
                string mark = sel ? "<color=#ff6a40>◉</color> " : "<color=#7a7266>○</color> ";
                string head = sel ? $"<color=#ffd65a>{q.title}</color>" : q.title;
                row.text = $"{mark}{head}\n<size={GameFont.Size(14)}><color=#b8ad98>   {qm.Objective(q)}</color></size>";
            }
        }

        private bool Visible(Poi p)
        {
            var gm = GameManager.Instance;
            return p.region < 0 || gm == null || gm.IsRevealed(p.region);
        }

        private static Icon Take(List<Icon> pool, RectTransform parent, int i, float size)
        {
            while (pool.Count <= i)
            {
                var ic = new Icon();
                ic.img = HUD.Img("Poi", parent, Color.white);
                ic.rt = ic.img.rectTransform;
                HUD.Place(ic.rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
                ic.glyph = HUD.Txt("Glyph", ic.rt, "", 14, TextAnchor.LowerCenter, Gold);
                GameFont.MakeTitle(ic.glyph, 14);
                ic.glyph.GetComponent<Outline>().effectDistance = new Vector2(2f, -2f);
                HUD.Place(ic.glyph.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(40f, 24f), new Vector2(0.5f, 0f));
                pool.Add(ic);
            }
            return pool[i];
        }

        private static void Show(Icon ic, Poi p, Vector2 pos, float scale)
        {
            ic.rt.gameObject.SetActive(true);
            ic.rt.anchoredPosition = pos;
            ic.rt.localScale = Vector3.one * (p.size * scale);
            ic.img.sprite = p.sprite;
            ic.img.color = p.color;
            ic.glyph.text = p.glyph ?? "";
            ic.glyph.color = p.glyphColor;
            if (!string.IsNullOrEmpty(p.glyph))
                ic.glyph.rectTransform.anchoredPosition = new Vector2(0f, -1f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 3f);
        }

        // ------------------------------------------------------------------ места интереса
        private int RegionAt(Vector3 w)
        {
            int x = Mathf.FloorToInt(w.x / data.cellSize), z = Mathf.FloorToInt(w.z / data.cellSize);
            return data.RegionOfCell(x, z);
        }

        private void CollectPois(GameManager gm)
        {
            var qm = QuestManager.Instance;
            if (trainerNpcs == null || trainerNpcs.Length == 0)
            {
                trainerNpcs = FindObjectsByType<TrainerNPC>(FindObjectsSortMode.None);
                talkNpcs = FindObjectsByType<TalkNPC>(FindObjectsSortMode.None);
                chests = FindObjectsByType<WorldChest>(FindObjectsSortMode.None);
                var shop = FindFirstObjectByType<VillageShop>();
                if (shop != null) shopPos = shop.transform.position;
                var auc = FindFirstObjectByType<AuctionHouse>();
                if (auc != null) auctionPos = auc.transform.position;
                var inc = FindFirstObjectByType<IncubatorStation>();
                if (inc != null) incubatorPos = inc.transform.position;
            }
            pois.Clear();

            foreach (var t in trainerNpcs)
            {
                if (t == null || t.Def == null) continue;
                bool beaten = gm.IsDefeated(t.Def);
                bool boss = t.Def.isRegionBoss;
                var col = beaten ? new Color(0.55f, 0.52f, 0.48f) : boss ? Gold : new Color(0.9f, 0.32f, 0.25f);
                Add(t.transform.position, boss ? sCrown : sSword, col, boss ? 1.2f : 1f, Marker(qm, t.Def.name));
            }
            foreach (var n in talkNpcs)
            {
                if (n == null) continue;
                var m = Marker(qm, n.npcId);
                if (string.IsNullOrEmpty(m.glyph)) continue; // без дела — не загромождаем
                Add(n.transform.position, sPerson, Color.Lerp(n.color, Color.white, 0.35f), 0.95f, m);
            }
            foreach (var c in chests)
            {
                if (c == null || gm.OpenedChests.Contains(c.id)) continue;
                Add(c.transform.position, sChest, new Color(0.85f, 0.6f, 0.25f), 0.9f, default);
            }
            if (gm.world is DioramaWorld dw)
            {
                dw.GetGates(gates);
                foreach (var g in gates)
                    if (!g.open) Add(g.center, sLock, new Color(0.75f, 0.35f, 0.3f), 1f, default);
            }
            if (shopPos.HasValue) Add(shopPos.Value, sBag, new Color(0.95f, 0.8f, 0.35f), 1f, default);
            if (auctionPos.HasValue) Add(auctionPos.Value, sEgg, new Color(1f, 0.85f, 0.45f), 1f, default);
            if (incubatorPos.HasValue) Add(incubatorPos.Value, sEgg, new Color(0.6f, 0.85f, 0.95f), 1f, default);
            if (data.windmill != Vector2.zero) Add(new Vector3(data.windmill.x, 0f, data.windmill.y), sMill, new Color(0.45f, 0.3f, 0.18f), 1f, default);

            target = FindTarget(gm, qm);
            TargetIsOffer = !target.HasValue;
            if (!target.HasValue) target = NearestOffer(gm, qm);
        }

        private Vector3? NearestOffer(GameManager gm, QuestManager qm)
        {
            if (qm == null || gm.Hero == null) return null;
            Vector3? best = null;
            float bd = float.MaxValue;
            var hp = gm.Hero.transform.position;
            void Try(string id, Vector3 pos)
            {
                if (qm.MarkerFor(id) != QuestManager.Marker.Offer) return;
                float d = (pos - hp).sqrMagnitude;
                if (d < bd) { bd = d; best = pos; }
            }
            if (talkNpcs != null) foreach (var n in talkNpcs) if (n != null) Try(n.npcId, n.transform.position);
            if (trainerNpcs != null) foreach (var t in trainerNpcs) if (t != null && t.Def != null) Try(t.Def.name, t.transform.position);
            return best;
        }

        private (string glyph, Color color) Marker(QuestManager qm, string id)
        {
            if (qm == null) return default;
            switch (qm.MarkerFor(id))
            {
                case QuestManager.Marker.Offer: return ("!", new Color(1f, 0.85f, 0.25f));
                case QuestManager.Marker.TurnIn: return ("?", new Color(1f, 0.85f, 0.25f));
                case QuestManager.Marker.InProgress: return ("?", new Color(0.75f, 0.75f, 0.75f));
                default: return default;
            }
        }

        private void Add(Vector3 pos, Sprite s, Color c, float size, (string glyph, Color color) m)
        {
            pois.Add(new Poi { pos = pos, sprite = s, color = c, size = size, glyph = m.glyph, glyphColor = m.color, region = RegionAt(pos) });
        }

        private Vector3? NpcPos(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (talkNpcs != null)
                foreach (var n in talkNpcs) if (n != null && n.npcId == id) return n.transform.position;
            if (trainerNpcs != null)
                foreach (var t in trainerNpcs) if (t != null && t.Def != null && t.Def.name == id) return t.transform.position;
            return null;
        }

        private Vector3? FindTarget(GameManager gm, QuestManager qm)
        {
            if (qm == null) return null;
            var q = qm.Tracked;
            if (q == null) return null;
            if (qm.StatusOf(q) == QuestStatus.ReadyToTurnIn) return NpcPos(q.turnInId);
            var st = qm.CurrentStep(q);
            if (st == null) return null;
            switch (st.type)
            {
                case QuestObjective.TalkTo:
                case QuestObjective.DefeatTrainer:
                    return NpcPos(st.targetId);
                case QuestObjective.OpenChest:
                    if (chests != null) foreach (var c in chests) if (c != null && c.id == st.targetId) return c.transform.position;
                    return null;
                case QuestObjective.WinsInRegion:
                {
                    Vector3? best = null;
                    float bd = float.MaxValue;
                    var hp = gm.Hero.transform.position;
                    foreach (var t in trainerNpcs)
                    {
                        if (t == null || t.Def == null || t.Def.isRegionBoss || t.Def.region != st.region || gm.IsDefeated(t.Def)) continue;
                        float d = (t.transform.position - hp).sqrMagnitude;
                        if (d < bd) { bd = d; best = t.transform.position; }
                    }
                    return best;
                }
                case QuestObjective.RegionCleared:
                    foreach (var t in trainerNpcs)
                        if (t != null && t.Def != null && t.Def.isRegionBoss && t.Def.region == st.region) return t.transform.position;
                    return null;
                case QuestObjective.ReachRegion:
                    if (st.region >= 0 && st.region < data.RegionCount)
                        return new Vector3(data.regionCenters[st.region].x, 0f, data.regionCenters[st.region].y);
                    return null;
                case QuestObjective.BuyEggs: return auctionPos;
                case QuestObjective.HatchEggs: return incubatorPos;
                default: return null;
            }
        }

        // ------------------------------------------------------------------ туман
        private static bool Known(GameManager gm, int region) => region > 0 && gm.IsRegionCleared(region - 1);

        private void UpdateFog(bool force)
        {
            var gm = GameManager.Instance;
            if (gm == null || fogTex == null) return;
            int key = gm.RevealedRegions * 64;
            for (int r = 0; r < regionFogTarget.Length; r++) if (Known(gm, r)) key += 1 << r;
            if (key != fogKey)
            {
                fogKey = key;
                for (int r = 0; r < regionFogTarget.Length; r++)
                    regionFogTarget[r] = gm.IsRevealed(r) ? 0f : Known(gm, r) ? 0.6f : 1f;
                if (force) System.Array.Copy(regionFogTarget, regionFog, regionFog.Length);
                force = true;
            }
            bool moving = false;
            for (int r = 0; r < regionFog.Length; r++)
            {
                if (Mathf.Approximately(regionFog[r], regionFogTarget[r])) continue;
                regionFog[r] = Mathf.MoveTowards(regionFog[r], regionFogTarget[r], Time.unscaledDeltaTime * 0.7f);
                moving = true;
            }
            if (!moving && !force) return;

            int w = data.cellsX, h = data.cellsZ;
            for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                int r = data.regions[x + z * w];
                float a = r < regionFog.Length ? regionFog[r] : 0f;
                if (a > 0f)
                {
                    float n = Noise(x, z);
                    // Цвет бумаги с лёгкими «облачными» разводами — неоткрытое выглядит чистым пергаментом.
                    a = Mathf.Clamp01(a + (n - 0.5f) * 0.08f);
                    float k = 0.9f + n * 0.12f;
                    fogPx[x + z * w] = new Color32((byte)(232 * k), (byte)(216 * k), (byte)(178 * k), (byte)(a * 255));
                }
                else fogPx[x + z * w] = new Color32(0, 0, 0, 0);
            }
            fogTex.SetPixels32(fogPx);
            fogTex.Apply(false);
        }

        private static float Noise(int x, int z)
        {
            float v = Mathf.PerlinNoise(x * 0.23f + 11.3f, z * 0.23f + 4.1f) * 0.7f + Mathf.PerlinNoise(x * 0.61f, z * 0.61f + 7.7f) * 0.3f;
            return Mathf.Clamp01(v);
        }

        // ------------------------------------------------------------------ пиксельные значки
        private static void MakeSprites()
        {
            if (sSword != null) return;
            sSword = Pix(
                "........##",
                ".......###",
                "......###.",
                ".....###..",
                "#...###...",
                "##.###....",
                ".####.....",
                "..##......",
                ".####.....",
                "##..#.....");
            sCrown = Pix(
                "#...##...#",
                "##..##..##",
                "###.##.###",
                "##########",
                "##########",
                "##########",
                "##########");
            sChest = Pix(
                ".########.",
                "##########",
                "##########",
                "..........",
                "####..####",
                "##########",
                "##########");
            sLock = Pix(
                "...####...",
                "..##..##..",
                "..#....#..",
                "..#....#..",
                "##########",
                "####..####",
                "####..####",
                "##########",
                "##########");
            sArch = sLock;
            sBag = Pix(
                "...####...",
                "....##....",
                "..######..",
                ".########.",
                "####..####",
                "###.##.###",
                "####..####",
                ".########.",
                "..######..");
            sEgg = Pix(
                "...##...",
                "..####..",
                ".######.",
                ".######.",
                "########",
                "########",
                ".######.",
                "..####..");
            sMill = Pix(
                "##.....##",
                "###...###",
                ".###.###.",
                "..#####..",
                "...###...",
                "..#####..",
                ".###.###.",
                "###...###",
                "##.....##");
            sPerson = Pix(
                "..###..",
                "..###..",
                "...#...",
                "#######",
                "..###..",
                "..###..",
                ".##.##.",
                ".##.##.");
            sArrow = Pix(
                "....#....",
                "...###...",
                "..#####..",
                ".#######.",
                "#########",
                "...###...",
                "...###...",
                "...###...");
            sCircle = Disc(128, 0f, 1f);
            sRing = Disc(64, 0.78f, 1f);
            sDot = Disc(16, 0f, 1f);
        }

        internal static Sprite Pix(params string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            int tw = w + 2, th = h + 2;
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[tw * th];
            bool On(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && rows[h - 1 - y][x] == '#';
            var outline = new Color32(40, 24, 12, 255);
            for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                int sx = x - 1, sy = y - 1;
                if (On(sx, sy)) { px[x + y * tw] = new Color32(255, 255, 255, 255); continue; }
                bool near = false;
                for (int dy = -1; dy <= 1 && !near; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (On(sx + dx, sy + dy)) { near = true; break; }
                px[x + y * tw] = near ? outline : new Color32(0, 0, 0, 0);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            int s = Mathf.Max(tw, th);
            return Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), s);
        }

        private static Sprite Disc(int size, float inner, float outer)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x - c, y - c).magnitude / c;
                float a = Mathf.Clamp01((outer - d) * c) * (inner > 0f ? Mathf.Clamp01((d - inner) * c) : 1f);
                px[x + y * size] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
