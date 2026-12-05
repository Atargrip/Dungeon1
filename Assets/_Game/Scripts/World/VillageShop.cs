using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Лавка в деревне: зелья и «магазинные» карты героев за золото. Подойти и нажать Взаимодействие.
    // Меню рисует HUD (состояние GameState.Shop): VillageShop.Current, Offers, Cursor.
    public class VillageShop : MonoBehaviour
    {
        public class Offer
        {
            public ItemDefinition item;
            public ClassDefinition hero;
            public int price;
            public string Name => hero != null ? hero.displayName : item != null ? item.displayName : "?";
            public string Description => hero != null ? (string.IsNullOrEmpty(hero.tagline) ? hero.description : hero.tagline) : item != null ? item.description : "";
            public Color Color => hero != null ? hero.color : item != null ? item.color : Color.white;
        }

        public const float InteractRadius = 3f;
        public static VillageShop Current { get; private set; }

        public readonly List<Offer> Offers = new List<Offer>();
        public int Cursor { get; private set; }
        public string Hint { get; private set; }
        public event System.Action Changed;

        private TextMesh label;
        private float guard;

        /// <summary>Прилавок с торговцем за ним (торговец — на merchantOffset позади по локальному +Z).</summary>
        public static VillageShop Spawn(GameObject stallPrefab, GameObject merchantModel, Vector3 pos, float yaw, float merchantOffset, Transform parent)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var stall = stallPrefab != null ? Instantiate(stallPrefab, pos, rot, parent) : null;
            if (stall == null)
            {
                stall = new GameObject("Shop");
                stall.transform.SetParent(parent, false);
                stall.transform.SetPositionAndRotation(pos, rot);
            }
            if (merchantModel != null)
                Instantiate(merchantModel, pos + rot * new Vector3(0f, 0f, merchantOffset), rot * Quaternion.Euler(0f, 180f, 0f), stall.transform);
            return stall.AddComponent<VillageShop>();
        }

        private void Start()
        {
            label = WorldText.Create(transform, new Vector3(0f, 3.4f, 0f), "Лавка", new Color(1f, 0.85f, 0.4f), 0.55f);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void Rebuild(GameManager gm)
        {
            Offers.Clear();
            if (gm.theme != null && gm.theme.shopPool != null)
                foreach (var it in gm.theme.shopPool)
                    if (it != null && it.kind == ItemKind.Consumable) Offers.Add(new Offer { item = it, price = it.price });
            if (gm.classes != null)
                foreach (var c in gm.classes)
                    if (c != null && c.rarity == CardRarity.Shop && !gm.HasCard(c)) Offers.Add(new Offer { hero = c, price = c.price });
            Cursor = Mathf.Clamp(Cursor, 0, Mathf.Max(0, Offers.Count - 1));
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Hero == null) return;
            if (gm.State == GameState.Overworld)
            {
                bool near = CombatUtil.Flat(gm.Hero.transform.position - transform.position).magnitude <= InteractRadius;
                if (label != null) label.gameObject.SetActive(near);
                if (!near || TrainerNPC.Busy || (DialogueUI.Instance != null && DialogueUI.Instance.IsModalActive)) return;
                InteractPrompt.Show(transform.position + Vector3.up * 3.9f, "торговать");
                if (gm.HeroInput != null && gm.HeroInput.InteractPressed) Open(gm);
                return;
            }
            if (gm.State == GameState.Shop && Current == this) UpdateMenu(gm);
        }

        private void Open(GameManager gm)
        {
            Current = this;
            Rebuild(gm);
            Hint = "Заходи, заходи! Зелья свежие, карты — почти новые.";
            guard = Time.unscaledTime + 0.25f;
            gm.SetState(GameState.Shop);
            AudioManager.Play(SoundId.UiConfirm);
            Changed?.Invoke();
        }

        private void UpdateMenu(GameManager gm)
        {
            if (Time.unscaledTime < guard) return;
            var input = gm.HeroInput;
            if (input == null) return;
            int n = Offers.Count;
            int h = input.MenuVertical + input.MenuHorizontal;
            if (n > 0 && h != 0)
            {
                Cursor = (Cursor + h + n) % n;
                AudioManager.Play(SoundId.UiMove);
                Changed?.Invoke();
            }
            if (n > 0 && input.ConfirmPressed) Buy(gm, Offers[Cursor]);
            if (input.BackPressed || input.TogglePressed || input.InteractPressed)
            {
                AudioManager.Play(SoundId.UiBack);
                Current = null;
                gm.SetState(GameState.Overworld);
                gm.Save();
                Changed?.Invoke();
            }
        }

        private void Buy(GameManager gm, Offer o)
        {
            if (o.item != null && !gm.BagHasRoom(o.item))
            {
                Fail("Сумка полна — сначала используй что-нибудь.");
                return;
            }
            if (!gm.TrySpendGold(o.price))
            {
                Fail("Не хватает золота. Сыграй ещё пару партий!");
                return;
            }
            if (o.item != null)
            {
                gm.AddToBag(o.item);
                Hint = $"{o.item.displayName} — в сумке.";
                AudioManager.Play(SoundId.Coin);
            }
            else if (o.hero != null)
            {
                // Карта приходит чуть слабее лучшей в колоде, с очками прокачки.
                int lvl = 1;
                foreach (var c in gm.Deck) lvl = Mathf.Max(lvl, c.level - 1);
                var card = HeroCard.Create(o.hero, lvl);
                card.unspent = lvl - 1;
                gm.AddCard(card);
                Hint = $"Карта «{o.hero.displayName}» теперь твоя! Очки прокачки — в колоде (Tab).";
                AudioManager.Play(SoundId.Victory, 0.7f);
                Offers.Remove(o);
                Cursor = Mathf.Clamp(Cursor, 0, Mathf.Max(0, Offers.Count - 1));
            }
            gm.Save();
            Changed?.Invoke();
        }

        private void Fail(string text)
        {
            Hint = text;
            AudioManager.Play(SoundId.UiBack);
            Changed?.Invoke();
        }
    }
}
