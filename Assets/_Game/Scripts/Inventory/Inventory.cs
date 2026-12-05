using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Сумка зелий: 4 слота расходников (стак до maxStack), общая для героев игрока + пассивные усиления.
    public class Inventory : MonoBehaviour
    {
        public const int SlotCount = 4;

        [Serializable]
        public class Slot
        {
            public ItemDefinition item;
            public int count;
            public bool IsEmpty => item == null || count <= 0;
        }

        /// <summary>Общая сумка зелий ГГ (GameManager.Bag): ей пользуются оба героя игрока в бою.</summary>
        public Slot[] Slots => GameManager.Instance != null ? GameManager.Instance.Bag : own;
        private readonly Slot[] own = NewSlots();

        public static Slot[] NewSlots() => new[] { new Slot(), new Slot(), new Slot(), new Slot() };
        public readonly List<ItemDefinition> Passives = new List<ItemDefinition>();
        public int Selected { get; private set; }
        public event Action Changed;

        private PlayerController pc;

        private void Awake() => pc = GetComponent<PlayerController>();

        public bool CanAdd(ItemDefinition item)
        {
            if (item == null) return false;
            if (item.kind == ItemKind.Passive) return true;
            foreach (var s in Slots) if (s.item == item && s.count < item.maxStack) return true;
            foreach (var s in Slots) if (s.IsEmpty) return true;
            return false;
        }

        public bool TryAdd(ItemDefinition item)
        {
            if (!CanAdd(item)) return false;
            if (item.kind == ItemKind.Passive)
            {
                ApplyPassive(item);
                Passives.Add(item);
                Changed?.Invoke();
                return true;
            }
            foreach (var s in Slots)
            {
                if (s.item == item && s.count < item.maxStack)
                {
                    s.count++;
                    Changed?.Invoke();
                    return true;
                }
            }
            foreach (var s in Slots)
            {
                if (!s.IsEmpty) continue;
                s.item = item;
                s.count = 1;
                Changed?.Invoke();
                return true;
            }
            return false;
        }

        public void Select(int index)
        {
            Selected = ((index % SlotCount) + SlotCount) % SlotCount;
            Changed?.Invoke();
        }

        public void UseSelected()
        {
            var s = Slots[Selected];
            if (s.IsEmpty || pc == null || pc.IsDowned) return;
            if (!ApplyConsumable(s.item))
            {
                GameManager.Instance?.ShowMessage("Здоровье и так полное");
                return;
            }
            AudioManager.PlayAt(s.item.effect == ItemEffect.Bomb ? SoundId.Explosion : SoundId.ItemPickup, transform.position);
            s.count--;
            if (s.count <= 0) s.item = null;
            Changed?.Invoke();
        }

        private bool ApplyConsumable(ItemDefinition item)
        {
            Vector3 pos = transform.position;
            switch (item.effect)
            {
                case ItemEffect.Heal:
                    if (pc.Health.Current >= pc.Health.Max) return false;
                    pc.Health.Heal(item.value);
                    VFX.Ring(pos, 1.6f, new Color(0.4f, 2.5f, 0.5f), 0.4f);
                    return true;
                case ItemEffect.SpeedBoost:
                    pc.AddSpeedBuff(item.value, item.duration);
                    VFX.Ring(pos, 1.6f, new Color(0.4f, 1.8f, 3f), 0.4f);
                    DamageNumbers.Spawn(pos + Vector3.up * 2.5f, "СКОРОСТЬ", item.color);
                    return true;
                case ItemEffect.Shield:
                    StartCoroutine(ShieldRoutine(item));
                    return true;
                case ItemEffect.Bomb:
                    CombatUtil.AreaDamage(pos, 4.5f, item.value, pc.Team, gameObject, default, 360f, 1f, 2f);
                    VFX.Burst(pos + Vector3.up, 0.5f, 4.5f, new Color(4f, 1.5f, 0.3f), 0.4f);
                    return true;
                default:
                    ApplyPassive(item);
                    return true;
            }
        }

        private void ApplyPassive(ItemDefinition item)
        {
            switch (item.effect)
            {
                case ItemEffect.DamageUp: pc.Stats.AddPermanent(StatType.Damage, item.value); break;
                case ItemEffect.MaxHealthUp: pc.Stats.AddPermanent(StatType.MaxHealth, item.value); break;
                case ItemEffect.AttackSpeedUp: pc.Stats.AddPermanent(StatType.AttackSpeed, item.value); break;
                case ItemEffect.Heal: pc.Health.Heal(item.value); break;
                case ItemEffect.SpeedBoost: pc.AddSpeedBuff(item.value, item.duration); break;
            }
            DamageNumbers.Spawn(transform.position + Vector3.up * 2.6f, item.displayName, item.color, 1.1f);
        }

        private IEnumerator ShieldRoutine(ItemDefinition item)
        {
            pc.Health.DamageTakenMultiplier = Mathf.Clamp01(1f - item.value);
            DamageNumbers.Spawn(transform.position + Vector3.up * 2.5f, "ЩИТ", item.color);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            disc.transform.localScale = new Vector3(2.2f, 0.01f, 2.2f);
            var mat = VFX.CreateMaterial(new Color(0.5f, 0.8f, 3f));
            disc.GetComponent<MeshRenderer>().sharedMaterial = mat;
            yield return new WaitForSeconds(item.duration);
            pc.Health.DamageTakenMultiplier = 1f;
            Destroy(disc);
            Destroy(mat);
        }
    }
}
