using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Снаряжение на земле: световой столб цвета редкости, подпись, сравнение с надетым, [E / B] — надеть.
    public class EquipmentPickup : MonoBehaviour
    {
        public static readonly List<EquipmentPickup> All = new List<EquipmentPickup>();

        public Transform visualAnchor;
        public Renderer beamRenderer;
        public Light beamLight;
        public float interactRadius = 2f;
        public float groundHeight = 0.3f;

        public EquipmentInstance Item { get; private set; }

        private TextMesh label;
        private Material beamMat;
        private Vector3 velocity;
        private float age;
        private PlayerController shownFor;
        private bool shownNear;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void Setup(EquipmentInstance item)
        {
            Item = item;
            Color c = item.Color;
            if (beamRenderer != null)
            {
                beamMat = VFX.CreateMaterial(c * (1f + (int)item.rarity * 0.6f));
                beamRenderer.sharedMaterial = beamMat;
                var t = beamRenderer.transform;
                t.localScale = new Vector3(t.localScale.x, 1.2f + 0.6f * (int)item.rarity, t.localScale.z);
                t.localPosition = new Vector3(0f, t.localScale.y, 0f);
            }
            if (beamLight != null)
            {
                beamLight.color = c;
                beamLight.intensity = 2f + (int)item.rarity;
            }

            Transform anchor = visualAnchor != null ? visualAnchor : transform;
            if (item.def.visualPrefab != null) Instantiate(item.def.visualPrefab, anchor, false);
            else
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(cube.GetComponent<Collider>());
                cube.transform.SetParent(anchor, false);
                cube.transform.localScale = new Vector3(0.3f, 0.3f, item.IsWeapon ? 1f : 0.5f);
                cube.GetComponent<MeshRenderer>().material.color = c;
            }

            label = WorldText.Create(transform, new Vector3(0f, 2.2f, 0f), "", c, 0.75f);
            Refresh(null);
        }

        public void Toss(Vector2 horizontal) => velocity = new Vector3(horizontal.x, 5f, horizontal.y);

        public static EquipmentPickup Nearest(PlayerController p, float radius)
        {
            EquipmentPickup best = null;
            float bestSq = radius * radius;
            foreach (var e in All)
            {
                float sq = (CombatUtil.Flat(e.transform.position - p.transform.position)).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = e; }
            }
            return best;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (velocity != Vector3.zero)
            {
                velocity.y -= 20f * dt;
                var pos = transform.position + velocity * dt;
                if (pos.y <= groundHeight)
                {
                    pos.y = groundHeight;
                    velocity = Vector3.zero;
                }
                transform.position = pos;
            }
            if (visualAnchor != null) visualAnchor.Rotate(0f, 70f * dt, 0f, Space.World);

            var gm = GameManager.Instance;
            if (Item == null || gm == null || gm.State != GameState.Playing || age < 0.3f) return;

            PlayerController closest = null;
            foreach (var p in gm.Players)
            {
                if (p == null || p.IsDowned || Nearest(p, interactRadius) != this) continue;
                if (closest == null) closest = p;
                if (p.Input.InteractPressed)
                {
                    TryEquip(p);
                    return;
                }
            }
            if (closest != shownFor || (closest != null) != shownNear) Refresh(closest);
        }

        private void Refresh(PlayerController p)
        {
            shownFor = p;
            shownNear = p != null;
            if (label == null) return;
            string head = $"<b>{Item.Name}</b>";
            if (p == null)
            {
                label.text = head;
                label.color = Item.Color;
                return;
            }
            label.color = Color.white;
            string rarity = $"<color=#{RarityInfo.Hex(Item.rarity)}>{RarityInfo.Label(Item.rarity)}</color>";
            string body = $"<color=#{RarityInfo.Hex(Item.rarity)}>{head}</color>\n{rarity}\n{Item.StatsLine()}{Item.AffixLines()}";
            if (p.Equipment != null && !p.Equipment.CanEquip(Item, out string reason))
                label.text = $"{body}\n<color=#FF7766>{reason}</color>";
            else
            {
                var current = p.Equipment != null ? p.Equipment.Get(Item.def.slot) : null;
                label.text = $"{body}\n{Item.CompareTo(current)}\n<color=#FFD966>[E / B] надеть</color>";
            }
        }

        private void TryEquip(PlayerController p)
        {
            if (p.Equipment == null) return;
            if (!p.Equipment.CanEquip(Item, out string reason))
            {
                DamageNumbers.Spawn(transform.position + Vector3.up * 2f, reason, new Color(1f, 0.45f, 0.4f));
                return;
            }
            var old = p.Equipment.Equip(Item);
            DamageNumbers.Spawn(p.transform.position + Vector3.up * 2.6f, Item.Name, Item.Color, 1.1f);
            Juice.Sparks(transform.position + Vector3.up, Item.Color, 16, 6f);
            if (old != null) Loot.SpawnEquipment(transform.position, old, 0.6f);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (beamMat != null) Destroy(beamMat);
        }
    }
}
