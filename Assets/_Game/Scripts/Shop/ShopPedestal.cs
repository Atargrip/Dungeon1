using UnityEngine;

namespace DungeonJam
{
    // Товар магазина (расходник/руна или снаряжение): подойди и нажми Взаимодействие — покупка за общее золото.
    public class ShopPedestal : MonoBehaviour
    {
        public float interactRadius = 1.9f;
        public Transform itemAnchor;

        private ItemDefinition item;
        private EquipmentInstance gear;
        private TextMesh label;
        private GameObject display;
        private Material displayMat;
        private bool sold;
        private PlayerController shownFor;
        private bool shownAffordable;

        private int Price => gear != null ? gear.Price : item != null ? item.price : 0;
        private bool HasGoods => item != null || gear != null;

        public void Setup(ItemDefinition def)
        {
            item = def;
            CreateDisplay(def.color * 1.6f, null);
        }

        public void SetupEquipment(EquipmentInstance instance)
        {
            gear = instance;
            CreateDisplay(instance.Color * 1.6f, instance.def.visualPrefab);
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 2f, 0f);
            glow.type = LightType.Point;
            glow.color = instance.Color;
            glow.intensity = 3f;
            glow.range = 4f;
        }

        private void CreateDisplay(Color hdr, GameObject prefab)
        {
            Transform anchor = itemAnchor != null ? itemAnchor : transform;
            if (prefab != null) display = Instantiate(prefab, anchor, false);
            else
            {
                display = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(display.GetComponent<Collider>());
                display.transform.SetParent(anchor, false);
                display.transform.localScale = Vector3.one * 0.5f;
                displayMat = VFX.CreateMaterial(hdr);
                display.GetComponent<MeshRenderer>().sharedMaterial = displayMat;
            }
            label = WorldText.Create(transform, new Vector3(0f, 2.6f, 0f), "", Color.white, 0.7f);
            RefreshLabel(null, false);
        }

        private void RefreshLabel(PlayerController near, bool affordable)
        {
            shownFor = near;
            shownAffordable = affordable;
            if (label == null || !HasGoods) return;
            if (sold)
            {
                label.text = "ПРОДАНО";
                label.color = new Color(0.5f, 0.5f, 0.5f);
                return;
            }

            string priceColor = near == null ? "FFD966" : affordable ? "7CFC7C" : "FF7766";
            string price = $"<color=#{priceColor}>{Price} золота</color>";
            label.color = Color.white;

            if (gear != null)
            {
                string name = $"<color=#{RarityInfo.Hex(gear.rarity)}><b>{gear.Name}</b></color>";
                if (near == null) { label.text = $"{name}\n{price}"; return; }
                string extra;
                if (near.Equipment != null && !near.Equipment.CanEquip(gear, out string reason)) extra = $"<color=#FF7766>{reason}</color>";
                else extra = gear.CompareTo(near.Equipment != null ? near.Equipment.Get(gear.def.slot) : null);
                label.text = $"{name}\n<color=#{RarityInfo.Hex(gear.rarity)}>{RarityInfo.Label(gear.rarity)}</color>\n" +
                             $"{gear.StatsLine()}{gear.AffixLines()}\n{extra}\n{price}  [E / B]";
                return;
            }

            label.text = near != null
                ? $"<b>{item.displayName}</b>\n{item.description}\n{price}  [E / B]"
                : $"<b>{item.displayName}</b>\n{price}";
        }

        private void Update()
        {
            if (sold || !HasGoods) return;
            if (display != null) display.transform.localPosition = Vector3.up * Mathf.Sin(Time.time * 2f) * 0.1f;
            if (display != null && gear != null) display.transform.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);

            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;

            PlayerController near = null;
            foreach (var p in gm.Players)
            {
                if (p == null || p.IsDowned) continue;
                if ((p.transform.position - transform.position).sqrMagnitude > interactRadius * interactRadius) continue;
                near = p;
                if (p.Input.InteractPressed)
                {
                    TryBuy(gm, p);
                    break;
                }
            }
            bool affordable = gm.Gold >= Price;
            if (!sold && (near != shownFor || affordable != shownAffordable)) RefreshLabel(near, affordable);
        }

        private void TryBuy(GameManager gm, PlayerController p)
        {
            Vector3 pos = transform.position + Vector3.up * 2f;
            if (gm.Gold < Price)
            {
                DamageNumbers.Spawn(pos, "Не хватает золота", new Color(1f, 0.4f, 0.4f));
                return;
            }

            if (gear != null)
            {
                string reason = "Нельзя надеть";
                if (p.Equipment == null || !p.Equipment.CanEquip(gear, out reason))
                {
                    DamageNumbers.Spawn(pos, reason ?? "Нельзя надеть", new Color(1f, 0.4f, 0.4f));
                    return;
                }
                gm.TrySpendGold(Price);
                var old = p.Equipment.Equip(gear);
                if (old != null) Loot.SpawnEquipment(transform.position + transform.forward * 1.2f, old, 0.5f);
            }
            else
            {
                if (p.Inventory == null || !p.Inventory.CanAdd(item))
                {
                    DamageNumbers.Spawn(pos, "Инвентарь полон", new Color(1f, 0.4f, 0.4f));
                    return;
                }
                gm.TrySpendGold(Price);
                p.Inventory.TryAdd(item);
            }

            sold = true;
            AudioManager.PlayAt(SoundId.Coin, transform.position, 1f, 0.8f);
            if (display != null) Destroy(display);
            RefreshLabel(null, false);
            VFX.Burst(pos, 0.2f, 1.2f, new Color(3f, 2.4f, 0.6f), 0.3f);
            Juice.Sparks(pos, new Color(1f, 0.85f, 0.3f), 14, 6f);
        }

        private void OnDestroy()
        {
            if (displayMat != null) Destroy(displayMat);
        }
    }
}
