using UnityEngine;

namespace DungeonJam
{
    // Подсказка «{interact} действие» над объектом рядом с героем. Объекты зовут Show каждый кадр, пока герой
    // в радиусе; HUD рисует одну плашку — для ближайшего к герою объекта.
    public static class InteractPrompt
    {
        private static int frame = -1;
        private static float bestSq;
        private static Vector3 point;
        private static string action;
        private static RectTransform plate;
        private static PromptText text;

        public static void Show(Vector3 world, string what)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Hero == null) return;
            if (frame != Time.frameCount) { frame = Time.frameCount; bestSq = float.MaxValue; }
            float d = (gm.Hero.transform.position - world).sqrMagnitude;
            if (d >= bestSq) return;
            bestSq = d;
            point = world;
            action = what;
        }

        /// <summary>Вызывается из HUD.Update; Show этого или прошлого кадра (порядок Update не задан).</summary>
        internal static void Draw(RectTransform root, GameManager gm)
        {
            bool on = frame >= Time.frameCount - 1 && gm.State == GameState.Overworld && Camera.main != null;
            Vector3 sp = on ? Camera.main.WorldToScreenPoint(point) : Vector3.zero;
            on &= sp.z > 0f;
            if (plate == null)
            {
                if (!on) return;
                plate = UIStyle.Panel("InteractPrompt", root, FrameKind.Plain, 2f).rectTransform;
                HUD.Place(plate, new Vector2(0f, 0f), Vector2.zero, new Vector2(100f, 50f), new Vector2(0.5f, 0f));
                text = HUD.PlatePrompt(plate, "", 26);
            }
            if (plate.gameObject.activeSelf != on) plate.gameObject.SetActive(on);
            if (!on) return;
            text.Set("{interact} " + action);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var local);
            plate.anchoredPosition = local + root.rect.size * root.pivot;
        }
    }
}
