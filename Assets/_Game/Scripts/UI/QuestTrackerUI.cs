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

            bg = HUD.Img("QuestTracker", cgo.transform, PanelColor);
            panel = bg.rectTransform;
            HUD.Place(panel, new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(460f, 118f), new Vector2(1f, 1f));
            stripe = HUD.Img("Stripe", panel, Gold * 0.85f);
            var sr = stripe.rectTransform;
            sr.anchorMin = new Vector2(0f, 0f);
            sr.anchorMax = new Vector2(0f, 1f);
            sr.pivot = new Vector2(0f, 0.5f);
            sr.sizeDelta = new Vector2(5f, 0f);
            sr.anchoredPosition = Vector2.zero;

            caption = HUD.Txt("Caption", panel, "ЗАДАНИЕ  <size=13><color=#aaaaaa>J / Select — журнал</color></size>", 15, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.5f, 0.75f));
            HUD.Stretch(caption.rectTransform, 18f, 8f, 12f, 0f);
            title = HUD.Txt("Title", panel, "", 26, TextAnchor.UpperLeft, Gold);
            HUD.Stretch(title.rectTransform, 18f, 28f, 12f, 0f);
            objective = HUD.Txt("Objective", panel, "", 21, TextAnchor.UpperLeft, Parchment);
            HUD.Stretch(objective.rectTransform, 18f, 62f, 12f, 0f);
            hint = HUD.Txt("Hint", panel, "", 19, TextAnchor.UpperLeft, new Color(0.55f, 0.85f, 1f));
            HUD.Stretch(hint.rectTransform, 18f, 92f, 12f, 0f);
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
            bg.color = Color.Lerp(PanelColor, new Color(0.45f, 0.35f, 0.08f, 0.85f), flash);
            float s = 1f + flash * 0.06f;
            panel.localScale = new Vector3(s, s, 1f);
        }
    }
}
