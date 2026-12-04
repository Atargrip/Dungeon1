using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    public enum SoundId
    {
        // Интерфейс
        UiMove, UiConfirm, UiBack, TypeBlip, TutorialTick,
        // Бой
        Swing, Shoot, Fireball, Explosion, Hit, Crit, EnemyDie, PlayerHurt, PlayerDown, Revive, Dash,
        AbilityWarrior, AbilityArcher, AbilityMage,
        // Мир
        Coin, ItemPickup, Equip, ChestOpen, PortalOpen, PortalEnter, LevelUp, Perk,
        // Сюжет
        BossRoar, Shatter, Fall, Victory, Defeat,
        // Музыка и фон
        MusicMenu, MusicPrologue, MusicExplore, MusicBoss, Ambient,
        // Погода арен (добавлять только в конец — номера сохранены в SoundLibrary)
        AmbMeadow, AmbCave, AmbWind, AmbRain, Drip, Thunder, Footstep, FootSnow, Splash, DiceHit,
        // Живность карты
        Baa, Cluck, Chirp, BatSqueak, GoatBleat, Gull, BirdFlap
    }

    // Библиотека звуков: id → клипы. Лежит в Resources/SoundLibrary — AudioManager находит её сам.
    // Чтобы заменить процедурную заглушку, перетащите свой клип в нужную запись — код менять не нужно.
    [CreateAssetMenu(menuName = "Dungeon/Sound Library", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public SoundId id;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 0.8f;
            [Range(0f, 0.5f)] public float pitchJitter = 0.06f;
            [Tooltip("Минимальный интервал между повторами, сек (защита от «каши»)")]
            public float cooldown = 0.03f;
        }

        public Entry[] entries;

        private Dictionary<SoundId, Entry> map;

        public Entry Get(SoundId id)
        {
            if (map == null)
            {
                map = new Dictionary<SoundId, Entry>();
                if (entries != null)
                    foreach (var e in entries)
                        if (e != null) map[e.id] = e;
            }
            return map.TryGetValue(id, out var entry) ? entry : null;
        }

        private void OnValidate() => map = null;
    }
}
