using UnityEngine;
using UnityEngine.UI;

namespace DungeonJam
{
    // Трекер задания — справа сверху в мире: название текущего задания и что сделать сейчас.
    // При смене цели панель коротко вспыхивает.
    public class QuestTrackerUI : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.03f, 0.03f, 0.05f, 0.72f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        private static readonly Color Parchment = new Color(0.93f, 0.86f, 0.7f);

        private RectTransform panel;
        private Image bg, stripe;
        private Text caption, title, objective, hint;
        private string lastObjective, lastTitle;
        private float flash, refresh;
        private bool hooked;

        private void Start()
        {
            var cgo = new GameObject("Quest Tracker Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            bg = UIStyle.Panel("QuestTracker", cgo.transform, FrameKind.Bronze, 2f);
            panel = bg.rectTransform;
            HUD.Place(panel, new Vector2(0f, 1f), new Vector2(24f, -118f), new Vector2(470f, 128f), new Vector2(0f, 1f));
            stripe = HUD.Img("Stripe", panel, Color.clear);
            var sr = stripe.rectTransform;
            sr.anchorMin = new Vector2(0f, 0f);
            sr.anchorMax = new Vector2(0f, 1f);
            sr.pivot = new Vector2(0f, 0.5f);
            sr.sizeDelta = new Vector2(5f, 0f);
            sr.anchoredPosition = Vector2.zero;

            caption = HUD.Txt("Caption", panel, "ЗАДАНИЕ", 16, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.5f, 0.95f));
            HUD.Stretch(caption.rectTransform, 22f, 12f, 16f, 0f);
            var journalKey = PromptText.Create(panel, 16, new Color(0.82f, 0.79f, 0.73f), TextAnchor.UpperRight);
            HUD.Place(journalKey.Rect, new Vector2(1f, 1f), new Vector2(-16f, -8f), new Vector2(10f, 10f), new Vector2(1f, 1f));
            journalKey.Set("{journal} журнал");
            title = HUD.Txt("Title", panel, "", 26, TextAnchor.UpperLeft, Gold);
            HUD.Stretch(title.rectTransform, 22f, 32f, 16f, 0f);
            objective = HUD.Txt("Objective", panel, "", 21, TextAnchor.UpperLeft, Parchment);
            HUD.Stretch(objective.rectTransform, 22f, 66f, 16f, 0f);
            hint = HUD.Txt("Hint", panel, "", 19, TextAnchor.UpperLeft, new Color(0.55f, 0.85f, 1f));
            HUD.Stretch(hint.rectTransform, 22f, 96f, 16f, 0f);
            panel.gameObject.SetActive(false);
        }

        private void Hook()
        {
            if (hooked || QuestManager.Instance == null) return;
            hooked = true;
            QuestManager.Instance.Changed += () => refresh = 0f;
        }

        private void Update()
        {
            if (panel == null) return;
            Hook();
            var gm = GameManager.Instance;
            var qm = QuestManager.Instance;
            var battle = BattleManager.Instance;
            bool inBattle = battle != null && battle.InBattle;
            bool show = gm != null && qm != null && !inBattle && !gm.InAttic &&
                        (gm.State == GameState.Overworld || gm.State == GameState.Cutscene || gm.State == GameState.Shop);
            var q = show ? qm.Tracked : null;
            if (q == null)
            {
                if (panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                lastTitle = null;
                return;
            }
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);

            refresh -= Time.unscaledDeltaTime;
            if (refresh <= 0f)
            {
                refresh = 0.3f;
                string obj = qm.Objective(q);
                string tip = qm.Hint(q);
                if (obj != lastObjective || q.title != lastTitle || tip != hint.text)
                {
                    if (lastTitle != null) flash = 1f; // не вспыхивать при самом первом показе
                    lastObjective = obj;
                    lastTitle = q.title;
                    title.text = q.title;
                    bool ready = qm.StatusOf(q) == QuestStatus.ReadyToTurnIn;
                    objective.text = (ready ? "<color=#ffd65a>» </color>" : "» ") + obj;
                    // Высота под текст (длинные цели переносятся); подсказка с кнопкой — под целью.
                    float objH = Mathf.Max(30f, objective.preferredHeight);
                    hint.text = tip;
                    hint.rectTransform.offsetMax = new Vector2(-12f, -(66f + objH));
                    float h = 70f + objH + (string.IsNullOrEmpty(tip) ? 0f : hint.preferredHeight + 6f);
                    panel.sizeDelta = new Vector2(460f, h);
                }
            }

            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 1.5f);
            bg.color = Color.Lerp(Color.white, new Color(1.6f, 1.3f, 0.6f, 1f), flash);
            float s = 1f + flash * 0.06f;
            panel.localScale = new Vector3(s, s, 1f);
        }
    }
}
