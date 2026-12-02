using UnityEngine;

namespace DungeonJam
{
    // Все модифицируемые характеристики игрока. Используются аффиксами снаряжения, рунами и дарами.
    public enum StatType
    {
        Damage,           // доля (+0.2 = +20% урона)
        AttackSpeed,      // доля
        CritChance,       // доля
        CritDamage,       // прибавка к множителю крита
        Lifesteal,        // доля урона в лечение
        BurnDps,          // урон поджога в секунду
        SlowOnHit,        // доля замедления
        StunOnHit,        // секунды оглушения
        ExtraProjectiles, // штуки
        Pierce,           // штуки
        Armor,            // доля снижения урона
        MaxHealth,        // единицы
        MoveSpeed,        // доля
        HealthRegen,      // HP в секунду
        Thorns,           // урон атакующему
        AbilityCooldown,  // доля сокращения
        GoldFind,         // доля
        ExplosionRadius,  // доля
        ExplosionFlat,    // метры (взрыв у оружия без взрыва)
        ArcBonus,         // градусы дуги ближнего удара
        RangeBonus        // доля дальности
    }

    public static class StatText
    {
        public static string Format(StatType stat, float v)
        {
            string sign = v >= 0f ? "+" : "−";
            float a = Mathf.Abs(v);
            string Pct(string name) => $"{sign}{a * 100f:0}% {name}";
            switch (stat)
            {
                case StatType.Damage: return Pct("урона");
                case StatType.AttackSpeed: return Pct("скорости атаки");
                case StatType.CritChance: return Pct("шанса крита");
                case StatType.CritDamage: return Pct("крит. урона");
                case StatType.Lifesteal: return Pct("вампиризма");
                case StatType.BurnDps: return $"Поджог {a:0} урона/с";
                case StatType.SlowOnHit: return $"Замедление {a * 100f:0}%";
                case StatType.StunOnHit: return $"Оглушение {a:0.##} с";
                case StatType.ExtraProjectiles: return $"{sign}{a:0} снаряд";
                case StatType.Pierce: return $"Пронзание {sign}{a:0}";
                case StatType.Armor: return Pct("брони");
                case StatType.MaxHealth: return $"{sign}{a:0} к здоровью";
                case StatType.MoveSpeed: return Pct("скорости");
                case StatType.HealthRegen: return $"{sign}{a:0.#} HP/с";
                case StatType.Thorns: return $"Шипы {a:0}";
                case StatType.AbilityCooldown: return $"−{a * 100f:0}% перезарядки умения";
                case StatType.GoldFind: return Pct("золота");
                case StatType.ExplosionRadius: return Pct("радиуса взрыва");
                case StatType.ExplosionFlat: return $"Взрыв, радиус {a:0.#}";
                case StatType.ArcBonus: return $"{sign}{a:0}° дуги удара";
                case StatType.RangeBonus: return Pct("дальности");
            }
            return $"{stat} {v}";
        }
    }
}
