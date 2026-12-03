using System;
using UnityEngine;

namespace DungeonJam
{
    // Опыт и уровень героя хранятся в его карте (HeroCard). Компонент начисляет опыт и показывает эффект
    // повышения; очко прокачки (урон / скорость / HP) игрок распределяет после боя.
    public class PlayerProgression : MonoBehaviour
    {
        public int Level => card != null ? card.level : 1;
        public float Xp => card != null ? card.xp : 0f;
        public float XpToNext => card != null ? card.XpToNext : 30f;
        public float XpNormalized => card != null ? card.XpNormalized : 0f;
        public event Action<int> LeveledUp;

        private PlayerController pc;
        private HeroCard card => pc != null ? pc.Card : null;

        private void Awake() => pc = GetComponent<PlayerController>();

        public void AddXp(float amount)
        {
            if (card == null) return;
            int gained = card.AddXp(amount);
            if (gained > 0) OnLevelUp();
        }

        private void OnLevelUp()
        {
            Vector3 pos = transform.position;
            DamageNumbers.Spawn(pos + Vector3.up * 3f, $"УРОВЕНЬ {Level}!", new Color(0.75f, 0.55f, 1f), 1.6f);
            VFX.Ring(pos, 3f, new Color(1.5f, 0.9f, 3.5f), 0.5f);
            Juice.Sparks(pos + Vector3.up, new Color(0.8f, 0.6f, 1f), 24, 8f);
            AudioManager.PlayAt(SoundId.LevelUp, pos);
            LeveledUp?.Invoke(Level);
        }
    }
}
