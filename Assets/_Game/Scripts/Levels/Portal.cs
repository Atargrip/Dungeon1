using UnityEngine;

namespace DungeonJam
{
    // Портал на следующий уровень. Активируется по условию уровня (сразу / после зачистки / после босса).
    public class Portal : MonoBehaviour
    {
        public Renderer discRenderer;
        public Light portalLight;
        public float radius = 1.4f;
        [ColorUsage(true, true)] public Color openColor = new Color(0.3f, 1.6f, 3.2f);
        [ColorUsage(true, true)] public Color closedColor = new Color(0.04f, 0.04f, 0.06f);

        public bool IsOpen { get; private set; } = true;
        private TextMesh label;

        private void Awake()
        {
            label = WorldText.Create(transform, new Vector3(0f, 4.4f, 0f), "ВЫХОД", new Color(0.6f, 0.9f, 1f), 1.2f);
        }

        public void SetOpen(bool open)
        {
            var gm = GameManager.Instance;
            if (open && !IsOpen && gm != null && gm.State == GameState.Playing) AudioManager.Play(SoundId.PortalOpen);
            IsOpen = open;
            if (discRenderer != null) discRenderer.material.SetColor("_EmissionColor", open ? openColor : closedColor);
            if (portalLight != null) portalLight.enabled = open;
            if (label != null) label.text = open ? "ВЫХОД" : "ЗАКРЫТО";
        }

        private void Update()
        {
            if (discRenderer != null) discRenderer.transform.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
            var gm = GameManager.Instance;
            if (!IsOpen || gm == null || gm.State != GameState.Playing) return;
            foreach (var p in gm.Players)
            {
                if (p == null || p.IsDowned) continue;
                if (Vector3.Distance(CombatUtil.Flat(p.transform.position), CombatUtil.Flat(transform.position)) < radius)
                {
                    gm.ShowMessage("Портал молчит.");
                    return;
                }
            }
        }
    }
}
