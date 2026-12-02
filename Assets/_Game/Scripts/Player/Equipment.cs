using System;
using UnityEngine;

namespace DungeonJam
{
    // Слоты снаряжения игрока: оружие и броня. Оружие — только своего типа (класса), броня — любая.
    public class Equipment : MonoBehaviour
    {
        public EquipmentInstance Weapon { get; private set; }
        public EquipmentInstance Armor { get; private set; }
        public event Action Changed;
        /// <summary>Любой игрок что-то надел (сюжет: «реликвия вернулась»).</summary>
        public static event Action<PlayerController, EquipmentInstance> AnyEquipped;

        private PlayerController pc;
        private PlayerStats stats;
        private GameObject weaponVisual;

        private void Awake()
        {
            pc = GetComponent<PlayerController>();
            stats = GetComponent<PlayerStats>();
        }

        public EquipmentInstance Get(EquipmentSlot slot) => slot == EquipmentSlot.Weapon ? Weapon : Armor;

        public bool CanEquip(EquipmentInstance item, out string reason)
        {
            reason = null;
            if (item == null || item.def == null) { reason = "Нет предмета"; return false; }
            if (item.def.slot == EquipmentSlot.Armor) return true;
            if (pc != null && pc.ClassDef != null && pc.ClassDef.weaponFamily != item.def.family)
            {
                reason = "Только для: " + EquipmentDefinition.FamilyOwner(item.def.family);
                return false;
            }
            return true;
        }

        /// <summary>Надевает предмет и возвращает снятый (его нужно выбросить на землю).</summary>
        public EquipmentInstance Equip(EquipmentInstance item)
        {
            if (!CanEquip(item, out _)) return null;
            EquipmentInstance old;
            if (item.def.slot == EquipmentSlot.Weapon)
            {
                old = Weapon;
                Weapon = item;
                UpdateWeaponVisual();
            }
            else
            {
                old = Armor;
                Armor = item;
            }
            if (stats != null) stats.Recalculate();
            Changed?.Invoke();
            var gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.Playing)
            {
                AudioManager.PlayAt(SoundId.Equip, transform.position);
                AnyEquipped?.Invoke(pc, item);
            }
            return old;
        }

        private void UpdateWeaponVisual()
        {
            if (pc == null) return;
            if (weaponVisual != null) Destroy(weaponVisual);
            weaponVisual = null;
            var anchor = pc.weaponAnchor;
            if (Weapon == null || anchor == null) return;

            if (Weapon.def.visualPrefab != null)
            {
                weaponVisual = Instantiate(Weapon.def.visualPrefab, anchor, false);
                if (pc.weaponRenderer != null) pc.weaponRenderer.enabled = false;
                if (Weapon.rarity >= Rarity.Epic)
                {
                    var glow = new GameObject("RarityGlow").AddComponent<Light>();
                    glow.transform.SetParent(weaponVisual.transform, false);
                    glow.transform.localPosition = new Vector3(0f, 0f, 0.6f);
                    glow.type = LightType.Point;
                    glow.color = Weapon.Color;
                    glow.range = 2.5f;
                    glow.intensity = 2f;
                }
            }
            else if (pc.weaponRenderer != null)
            {
                pc.weaponRenderer.enabled = true;
                pc.weaponRenderer.material.color = Weapon.Color;
            }

            var h = GetComponent<Health>();
            if (h != null) h.CacheRenderers();
        }
    }
}
