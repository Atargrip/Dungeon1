using UnityEngine;

namespace DungeonJam
{
    // Сундук: Взаимодействие рядом — золото и предмет.
    public class Chest : MonoBehaviour
    {
        public Transform lid;
        public float interactRadius = 2f;
        public int goldMin = 10;
        public int goldMax = 30;
        public LootTable lootTable;

        private bool opened;
        private TextMesh hint;

        private void Start()
        {
            hint = WorldText.Create(transform, new Vector3(0f, 1.9f, 0f), "[E / B] открыть", new Color(1f, 0.85f, 0.4f), 0.8f);
            hint.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (opened) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;

            bool anyNear = false;
            foreach (var p in gm.Players)
            {
                if (p == null || p.IsDowned) continue;
                if ((p.transform.position - transform.position).sqrMagnitude > interactRadius * interactRadius) continue;
                anyNear = true;
                if (p.Input.InteractPressed)
                {
                    Open(gm);
                    return;
                }
            }
            hint.gameObject.SetActive(anyNear);
        }

        private void Open(GameManager gm)
        {
            opened = true;
            hint.gameObject.SetActive(false);
            AudioManager.PlayAt(SoundId.ChestOpen, transform.position);
            if (lid != null) lid.localRotation = Quaternion.Euler(-110f, 0f, 0f);
            Vector3 pos = transform.position + transform.forward * 0.8f;
            Loot.SpawnGold(pos, Random.Range(goldMin, goldMax + 1));
            var table = lootTable != null ? lootTable : gm.theme.chestLoot;
            var item = table != null ? table.Roll() : null;
            if (item != null) Loot.SpawnItem(pos, item);
            Loot.SpawnEquipment(pos, Loot.RollEquipment(gm.LevelIndex, Rarity.Common));
            Juice.Sparks(transform.position + Vector3.up, new Color(1f, 0.85f, 0.3f), 18, 7f);
            VFX.Burst(transform.position + Vector3.up, 0.3f, 1.5f, new Color(3f, 2.2f, 0.6f), 0.3f);
        }
    }
}
