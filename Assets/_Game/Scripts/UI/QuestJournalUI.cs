using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // Журнал заданий (J / Select): слева список — активные, затем выполненные; справа — описание и шаги.
    // Будущие шаги не показываются (не спойлерим), выполненные отмечены галочкой.
    public class QuestJournalUI : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.04f, 0.035f, 0.05f, 0.97f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        private static readonly Color Parchment = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Dim = new Color(0.6f, 0.58f, 0.52f);

        private const int MaxRows = 12;

        private RectTransform root;
        private readonly Image[] rowBg = new Image[MaxRows];
        private readonly Text[] rowText = new Text[MaxRows];
        private Text header, detailTitle, detailBody, emptyText;
        private readonly List<QuestDefinition> items = new List<QuestDefinition>();
        private readonly List<bool> itemDone = new List<bool>();
        private int cursor;
        private bool wasOpen, dirty, hooked;

        private void Start()
        {
            var cgo = new GameObject("Quest Journal Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var shade = HUD.Img("Shade", cgo.transform, new Color(0f, 0f, 0f, 0.6f));
            HUD.Stretch(shade.rectTransform, 0f, 0f, 0f, 0f);
            root = shade.rectTransform;

            var panel = UIStyle.Panel("Journal", root, FrameKind.Bronze).rectTransform;
            HUD.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280f, 720f));
            var top = HUD.Img("Stripe", panel, Color.clear).rectTransform;
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = new Vector2(1f, 1f);
            top.pivot = new Vector2(0.5f, 1f);
            top.sizeDelta = new Vector2(0f, 4f);
            top.anchoredPosition = Vector2.zero;

            header = HUD.Txt("Header", panel, "ЖУРНАЛ ЗАДАНИЙ", 34, TextAnchor.UpperLeft, Gold);
            GameFont.MakeTitle(header, 30);
            HUD.Place(header.rectTransform, new Vector2(0f, 1f), new Vector2(36f, -26f), new Vector2(800f, 50f), new Vector2(0f, 1f));

            var list = UIStyle.Panel("List", panel, FrameKind.Plain, 2f).rectTransform;
            HUD.Place(list, new Vector2(0f, 1f), new Vector2(28f, -86f), new Vector2(440f, 560f), new Vector2(0f, 1f));
            for (int i = 0; i < MaxRows; i++)
            {
                rowBg[i] = HUD.Img("Row" + i, list, Color.clear);
                HUD.Place(rowBg[i].rectTransform, new Vector2(0f, 1f), new Vector2(10f, -10f - i * 46f), new Vector2(420f, 42f), new Vector2(0f, 1f));
                rowText[i] = HUD.Txt("Text", rowBg[i].rectTransform, "", 21, TextAnchor.MiddleLeft, Parchment);
                HUD.Stretch(rowText[i].rectTransform, 14f, 0f, 8f, 0f);
                rowText[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            emptyText = HUD.Txt("Empty", list, "Пока заданий нет.\nПоговори с жителями — над теми, кому нужна помощь, горит «!».", 20, TextAnchor.UpperLeft, Dim);
            HUD.Stretch(emptyText.rectTransform, 16f, 16f, 16f, 16f);

            detailTitle = HUD.Txt("DetailTitle", panel, "", 30, TextAnchor.UpperLeft, Gold);
            HUD.Place(detailTitle.rectTransform, new Vector2(0f, 1f), new Vector2(500f, -90f), new Vector2(740f, 44f), new Vector2(0f, 1f));
            detailBody = HUD.Txt("DetailBody", panel, "", 21, TextAnchor.UpperLeft, Parchment);
            HUD.Place(detailBody.rectTransform, new Vector2(0f, 1f), new Vector2(500f, -140f), new Vector2(740f, 500f), new Vector2(0f, 1f));

            var foot = PromptText.Create(panel, 20, Dim, TextAnchor.LowerRight);
            HUD.Place(foot.Rect, new Vector2(1f, 0f), new Vector2(-28f, 16f), new Vector2(10f, 10f), new Vector2(1f, 0f));
            foot.Set("{ud} выбор   {journal} закрыть");

            root.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (root == null) return;
            var gm = GameManager.Instance;
            var qm = QuestManager.Instance;
            if (!hooked && qm != null)
            {
                hooked = true;
                qm.Changed += () => dirty = true;
            }
            bool open = gm != null && qm != null && gm.State == GameState.Journal;
            if (open != root.gameObject.activeSelf) root.gameObject.SetActive(open);
            if (!open)
            {
                wasOpen = false;
                return;
            }
            if (!wasOpen)
            {
                wasOpen = true;
                cursor = 0;
                dirty = true;
            }
            int v = gm.HeroInput != null ? gm.HeroInput.MenuVertical : 0;
            if (v != 0 && items.Count > 0)
            {
                cursor = (cursor + v + items.Count) % items.Count;
                AudioManager.Play(SoundId.UiMove);
                dirty = true;
            }
            if (dirty) Rebuild(qm);
        }

        private void Rebuild(QuestManager qm)
        {
            dirty = false;
            items.Clear();
            itemDone.Clear();
            foreach (var q in qm.Journal(false)) { items.Add(q); itemDone.Add(false); }
            foreach (var q in qm.Journal(true)) { items.Add(q); itemDone.Add(true); }
            cursor = items.Count == 0 ? 0 : Mathf.Clamp(cursor, 0, items.Count - 1);
            emptyText.gameObject.SetActive(items.Count == 0);

            int first = Mathf.Clamp(cursor - MaxRows + 1, 0, Mathf.Max(0, items.Count - MaxRows));
            for (int i = 0; i < MaxRows; i++)
            {
                int k = first + i;
                bool has = k < items.Count;
                rowBg[i].gameObject.SetActive(has);
                if (!has) continue;
                bool sel = k == cursor;
                bool done = itemDone[k];
                bool ready = !done && qm.StatusOf(items[k]) == QuestStatus.ReadyToTurnIn;
                var rk = sel ? FrameKind.Gold : FrameKind.Plain;
                if (rowBg[i].sprite != UIStyle.FrameSprite(rk)) UIStyle.SetFrame(rowBg[i], rk, 1f);
                string mark = done ? "<color=#8CE08C>✓</color> " : ready ? "<color=#ffd65a>?</color> " : "<color=#ffd65a>!</color> ";
                rowText[i].text = mark + items[k].title;
                rowText[i].color = sel ? new Color(1f, 0.9f, 0.6f) : done ? Dim : Parchment;
            }

            if (items.Count == 0)
            {
                detailTitle.text = "";
                detailBody.text = "";
                return;
            }
            var quest = items[cursor];
            var status = qm.StatusOf(quest);
            detailTitle.text = quest.title;
            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrEmpty(quest.giverId)) sb.Append($"<size=17><color=#aaaaaa>Задание от: {qm.NpcName(quest.giverId)}</color></size>\n\n");
            if (!string.IsNullOrEmpty(quest.description)) sb.Append(quest.description).Append("\n\n");
            int step = qm.StepOf(quest);
            if (quest.steps != null)
                for (int i = 0; i < quest.steps.Length; i++)
                {
                    bool stepDone = status == QuestStatus.Done || status == QuestStatus.ReadyToTurnIn || i < step;
                    if (!stepDone && i > step) break; // дальше — сюрприз
                    string text = qm.StepText(quest, i);
                    sb.Append(stepDone ? $"<color=#8CE08C>✓ {text}</color>\n" : $"<color=#ffd65a>» {text}</color>\n");
                }
            if (status == QuestStatus.ReadyToTurnIn) sb.Append($"<color=#ffd65a>» {qm.NpcName(quest.turnInId)} ждёт тебя</color>\n");
            if (status == QuestStatus.Done) sb.Append("\n<color=#8CE08C>Задание выполнено.</color>\n");
            var reward = new List<string>();
            if (quest.rewardGold > 0) reward.Add($"{quest.rewardGold} золота");
            if (quest.rewardItem != null) reward.Add(quest.rewardItem.displayName);
            if (reward.Count > 0) sb.Append($"\n<size=18><color=#aaaaaa>Награда:</color> <color=#ffd14a>{string.Join(", ", reward)}</color></size>");
            detailBody.text = sb.ToString();
        }
    }
}
