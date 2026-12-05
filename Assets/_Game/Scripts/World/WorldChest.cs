using UnityEngine;

namespace DungeonJam
{
    // Сундук на карте мира: подойти и нажать Взаимодействие (E / B) — золото и зелье. Открывается один раз,
    // открытые сундуки хранятся в сохранении (GameManager.OpenedChests).
    public class WorldChest : MonoBehaviour
    {
        public const float InteractRadius = 2.2f;

        public string id;
        public int gold = 30;
        public ItemDefinition item;
        public Transform lid;

        private bool opened;
        private TextMesh hint;
        private float lidAngle;

        private void Start()
        {
            hint = WorldText.Create(transform, new Vector3(0f, 1.9f, 0f), "Сундук", new Color(1f, 0.85f, 0.4f), 0.55f);
            hint.gameObject.SetActive(false);
            var gm = GameManager.Instance;
            if (gm != null && gm.OpenedChests.Contains(id)) SetOpened(true);
        }

        private void SetOpened(bool instant)
        {
            opened = true;
            if (hint != null) hint.gameObject.SetActive(false);
            if (instant) lidAngle = 1f;
            ApplyLid();
        }

        private void ApplyLid()
        {
            if (lid != null) lid.localRotation = Quaternion.Euler(-110f * Mathf.SmoothStep(0f, 1f, lidAngle), 0f, 0f);
        }

        private void Update()
        {
            if (opened)
            {
                if (lidAngle < 1f)
                {
                    lidAngle = Mathf.Min(1f, lidAngle + Time.deltaTime * 2.5f);
                    ApplyLid();
                }
                return;
            }
            var gm = GameManager.Instance;
            if (gm == null || gm.Hero == null || gm.State != GameState.Overworld) return;
            bool near = CombatUtil.Flat(gm.Hero.transform.position - transform.position).sqrMagnitude <= InteractRadius * InteractRadius
                        && Mathf.Abs(gm.Hero.transform.position.y - transform.position.y) < 2f;
            if (hint != null && hint.gameObject.activeSelf != near) hint.gameObject.SetActive(near);
            if (!near || TrainerNPC.Busy || (DialogueUI.Instance != null && DialogueUI.Instance.IsModalActive)) return;
            InteractPrompt.Show(transform.position + Vector3.up * 2.4f, "открыть");
            if (gm.HeroInput != null && gm.HeroInput.InteractPressed) Open(gm);
        }

        private void Open(GameManager gm)
        {
            SetOpened(false);
            gm.OpenedChests.Add(id);
            if (QuestManager.Instance != null) QuestManager.Instance.Notify();
            AudioManager.PlayAt(SoundId.ChestOpen, transform.position);
            Juice.Sparks(transform.position + Vector3.up, new Color(1f, 0.85f, 0.3f), 18, 7f);
            VFX.Burst(transform.position + Vector3.up, 0.3f, 1.5f, new Color(3f, 2.2f, 0.6f), 0.3f);
            PixelFx.Confetti(transform.position + Vector3.up * 0.8f, 45, 6.5f);
            PixelFx.Rise(transform.position + Vector3.up * 0.6f, new Color(3f, 2.3f, 0.6f), 16, 0.5f, 2f, 0.08f);
            PixelFx.Flash(transform.position + Vector3.up, new Color(1f, 0.8f, 0.35f), 6f, 5f, 0.4f);

            string msg = "Сундук:";
            if (gold > 0)
            {
                gm.AddGold(gold);
                AudioManager.PlayAt(SoundId.Coin, transform.position);
                msg += $" +{gold} золота";
            }
            if (item != null)
            {
                if (gm.AddToBag(item)) msg += (gold > 0 ? ", " : " ") + item.displayName;
                else
                {
                    // Сумка полна — зелье превращается в золото, чтобы награда не пропала.
                    int coins = Mathf.Max(5, item.price / 2);
                    gm.AddGold(coins);
                    msg += $" (сумка полна: зелье продано за {coins})";
                }
            }
            gm.ShowMessage(msg);
            gm.Save();
        }
    }
}
