using System;
using UnityEngine;

namespace DungeonJam
{
    // Опыт и уровень персонажа. Уровень даёт +8% урона и +10 HP (считается в PlayerStats).
    public class PlayerProgression : MonoBehaviour
    {
        public float baseXpToLevel = 30f;
        public float xpPerLevelGrowth = 25f;

        public int Level { get; private set; } = 1;
        public float Xp { get; private set; }
        public float XpToNext => baseXpToLevel + (Level - 1) * xpPerLevelGrowth;
        public float XpNormalized => Mathf.Clamp01(Xp / XpToNext);
        public event Action<int> LeveledUp;

        private PlayerStats stats;
        private Health health;

        private void Awake()
        {
            stats = GetComponent<PlayerStats>();
            health = GetComponent<Health>();
        }

        public void AddXp(float amount)
        {
            if (amount <= 0f) return;
            Xp += amount;
            while (Xp >= XpToNext)
            {
                Xp -= XpToNext;
                Level++;
                OnLevelUp();
            }
        }

        private void OnLevelUp()
        {
            if (stats != null) stats.Recalculate();
            if (health != null && !health.IsDead) health.Heal(health.Max * 0.3f, false);
            Vector3 pos = transform.position;
            DamageNumbers.Spawn(pos + Vector3.up * 3f, $"УРОВЕНЬ {Level}!", new Color(0.75f, 0.55f, 1f), 1.6f);
            VFX.Ring(pos, 3f, new Color(1.5f, 0.9f, 3.5f), 0.5f);
            Juice.Sparks(pos + Vector3.up, new Color(0.8f, 0.6f, 1f), 24, 8f);
            Juice.Shake(0.15f, 0.2f);
            AudioManager.PlayAt(SoundId.LevelUp, pos);
            LeveledUp?.Invoke(Level);
        }
    }
}
