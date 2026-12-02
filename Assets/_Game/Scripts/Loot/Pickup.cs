using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Подбираемый объект: золото (притягивается к игроку) или предмет.
    public class Pickup : MonoBehaviour
    {
        public static readonly List<Pickup> All = new List<Pickup>();

        public int gold;
        public ItemDefinition item;
        public Renderer visualRenderer;
        public float magnetRadius = 5f;
        public float magnetSpeed = 14f;
        public float collectRadius = 0.9f;
        public float collectDelay = 0.35f;
        public float groundHeight = 0.4f;

        private Vector3 velocity;
        private float age;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void Toss(Vector2 horizontal)
        {
            velocity = new Vector3(horizontal.x, 5f, horizontal.y);
        }

        public void SetItem(ItemDefinition def)
        {
            item = def;
            gold = 0;
            if (visualRenderer != null && def != null)
            {
                var m = visualRenderer.material;
                m.color = def.color;
                m.SetColor("_EmissionColor", def.color * 1.2f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;

            if (velocity != Vector3.zero)
            {
                velocity.y -= 20f * dt;
                var p = transform.position + velocity * dt;
                if (p.y <= groundHeight)
                {
                    p.y = groundHeight;
                    velocity = Vector3.zero;
                }
                transform.position = p;
            }
            transform.Rotate(0f, 180f * dt, 0f, Space.World);

            var gm = GameManager.Instance;
            if (age < collectDelay || gm == null || gm.State != GameState.Playing) return;

            var player = CombatUtil.NearestAlivePlayer(transform.position, gold > 0 ? magnetRadius : collectRadius + 0.5f);
            if (player == null) return;

            if (gold > 0)
            {
                velocity = Vector3.zero;
                transform.position = Vector3.MoveTowards(transform.position, player.transform.position + Vector3.up * 0.8f, magnetSpeed * dt);
            }

            if (Vector3.Distance(CombatUtil.Flat(transform.position), CombatUtil.Flat(player.transform.position)) < collectRadius)
                Collect(player);
        }

        private void Collect(PlayerController p)
        {
            var gm = GameManager.Instance;
            if (gold > 0)
            {
                gm.AddGold(gold);
                AudioManager.PlayAt(SoundId.Coin, transform.position);
                Destroy(gameObject);
            }
            else if (item != null && p.Inventory != null && p.Inventory.TryAdd(item))
            {
                DamageNumbers.Spawn(transform.position + Vector3.up, item.displayName, item.color);
                AudioManager.PlayAt(SoundId.ItemPickup, transform.position);
                Destroy(gameObject);
            }
        }
    }
}
