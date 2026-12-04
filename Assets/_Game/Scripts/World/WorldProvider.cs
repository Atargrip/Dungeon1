using UnityEngine;

namespace DungeonJam
{
    // Мир, по которому ходит ГГ: старая текстовая карта (OverworldBuilder) или карта-диорама (DioramaWorld).
    // GameManager знает только этот интерфейс: старт ГГ, регион под ногами, ворота между регионами.
    public abstract class WorldProvider : MonoBehaviour
    {
        public abstract Vector3 HeroStart { get; }

        /// <summary>Расставить NPC, лавку, ворота и т.п. Вызывается один раз в GameManager.Start.</summary>
        public abstract void Build();

        /// <summary>Индекс региона в точке (0 — деревня, дальше по маршруту).</summary>
        public abstract int RegionAt(Vector3 pos);

        /// <summary>Открыть ворота регионов, чьи стражи побеждены.</summary>
        public abstract void RefreshGates(GameManager gm);

        /// <summary>Мир сам меняет свет и туман по регионам — GameManager не применяет regionAtmosphere.</summary>
        public virtual bool HandlesAtmosphere => false;

        /// <summary>Версия раскладки карты: если в сохранении другая, позиция ГГ не восстанавливается.</summary>
        public virtual int LayoutVersion => 0;

        /// <summary>ГГ появился в мире (цели камеры, атмосферы, среза крыш).</summary>
        public virtual void OnHeroSpawned(PlayerController hero) { }

        /// <summary>false — ГГ ушёл за доску (бой на арене), true — вернулся в мир.</summary>
        public virtual void SetOverworldActive(bool active) { }
    }
}
