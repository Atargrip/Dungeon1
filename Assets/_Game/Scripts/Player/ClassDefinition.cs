using UnityEngine;

namespace DungeonJam
{
    public enum AttackStyle { MeleeArc, Projectile, ExplosiveProjectile }
    public enum AbilityStyle { DashStrike, ArrowFan, FireRing }

    // Класс персонажа. Создайте новый ассет (Create > Dungeon > Class) и добавьте в GameManager.classes.
    [CreateAssetMenu(menuName = "Dungeon/Class", fileName = "Class")]
    public class ClassDefinition : ScriptableObject
    {
        public string displayName = "Герой";
        [TextArea] public string description;
        public Color color = Color.white;
        [Tooltip("Необязательно: модель вместо капсулы-плейсхолдера")]
        public GameObject modelPrefab;
        [Tooltip("Имя осколка в диалогах (например «Осколок силы»). Если класс никто не выбрал, его осколок идёт рядом призраком и говорит эти реплики")]
        public string soulSpeaker;

        [Header("Снаряжение")]
        [Tooltip("Какое оружие может носить класс")]
        public WeaponFamily weaponFamily = WeaponFamily.Melee;
        [Tooltip("Оружие на старте (обычной редкости)")]
        public EquipmentDefinition startingWeapon;

        [Header("Характеристики")]
        public float maxHealth = 100f;
        public float moveSpeed = 6f;

        [Header("Основная атака")]
        public AttackStyle attackStyle = AttackStyle.MeleeArc;
        public float attackDamage = 20f;
        public float attackCooldown = 0.5f;
        public float attackRange = 2.2f;
        [Range(10f, 360f)] public float attackArc = 120f;
        public Projectile projectilePrefab;
        public float projectileSpeed = 18f;
        public float explosionRadius = 0f;

        [Header("Умение")]
        public AbilityStyle abilityStyle = AbilityStyle.DashStrike;
        public string abilityName = "Умение";
        public float abilityCooldown = 6f;
        public float abilityDamageMultiplier = 2f;
        public float abilityRadius = 4f;
        [ColorUsage(true, true)] public Color abilityColor = new Color(3f, 1.2f, 0.4f);
    }
}
