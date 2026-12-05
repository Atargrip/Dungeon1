using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Инкубатор у аукциона: три гнезда с яйцами. Яйцо зреет N побед (EggInfo.Wins), золото ускоряет.
    // Готовое яйцо вылупляется с анимацией: питомец новый — в команду, дубль — опыт уже имеющемуся.
    // Меню рисует IncubatorUI (GameState.Incubator).
    public class IncubatorStation : MonoBehaviour
    {
        public const float InteractRadius = 3f;
        public static IncubatorStation Current { get; private set; }

        [Tooltip("Яйца по редкости: обычное, редкое, легендарное")]
        public GameObject[] eggModels;

        public int Cursor { get; private set; }
        public string Hint { get; private set; }
        public bool Hatching { get; private set; }

        private readonly Transform[] slots = new Transform[EggInfo.IncubatorSlots];
        private readonly GameObject[] slotEggs = new GameObject[EggInfo.IncubatorSlots];
        private readonly EggInstance[] slotOwner = new EggInstance[EggInfo.IncubatorSlots];
        private Light warm;
        private TextMesh label;
        private float guard;

        private void Start()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 8f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                transform.position = hit.point;
            for (int i = 0; i < slots.Length; i++) slots[i] = transform.Find("Slot" + i);
            warm = GetComponentInChildren<Light>();
            label = WorldText.Create(transform, new Vector3(0f, 2.6f, 0f), "", new Color(1f, 0.8f, 0.5f), 0.5f);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Hero == null) return;
            SyncEggs(gm);
            if (gm.State == GameState.Incubator && Current == this && !Hatching)
            {
                UpdateMenu(gm);
                return;
            }
            if (gm.State != GameState.Overworld || Hatching)
            {
                if (label != null) label.gameObject.SetActive(false);
                return;
            }
            bool near = CombatUtil.Flat(gm.Hero.transform.position - transform.position).magnitude <= InteractRadius;
            int ready = 0;
            foreach (var e in gm.Eggs) if (e.Ready) ready++;
            if (label != null)
            {
                label.gameObject.SetActive(near || ready > 0);
                label.text = ready > 0 ? "Инкубатор\n<size=45><color=#7CFC7C>яйцо готово!</color></size>" : "Инкубатор";
            }
            if (!near || TrainerNPC.Busy || TalkNPC.Busy || (DialogueUI.Instance != null && DialogueUI.Instance.IsModalActive)) return;
            if (StoryDirector.Instance != null && StoryDirector.Instance.IntroRunning) return;
            InteractPrompt.Show(label != null ? label.transform.position + Vector3.up * 0.6f : transform.position + Vector3.up * 3f, "открыть");
            if (gm.HeroInput != null && gm.HeroInput.InteractPressed) Open(gm);
        }

        /// <summary>Модели яиц в гнёздах; готовые покачиваются.</summary>
        private void SyncEggs(GameManager gm)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var e = i < gm.Eggs.Count ? gm.Eggs[i] : null;
                if (slotOwner[i] != e || (e != null && slotEggs[i] == null))
                {
                    if (slotEggs[i] != null) Destroy(slotEggs[i]);
                    slotEggs[i] = null;
                    slotOwner[i] = e;
                    var prefab = e != null ? EggModel(e.rarity) : null;
                    if (prefab != null && slots[i] != null)
                    {
                        slotEggs[i] = Instantiate(prefab, slots[i].position, slots[i].rotation, slots[i]);
                        foreach (var c in slotEggs[i].GetComponentsInChildren<Collider>()) Destroy(c);
                    }
                }
                if (slotEggs[i] != null && e != null && !(Hatching && i == Cursor))
                {
                    float w = e.Ready ? Mathf.Sin(Time.time * 9f + i) * 8f : Mathf.Sin(Time.time * 1.3f + i) * 1.5f;
                    slotEggs[i].transform.localRotation = Quaternion.Euler(w, 0f, w * 0.5f);
                }
            }
            if (warm != null) warm.intensity = 1.6f + Mathf.Sin(Time.time * 2.3f) * 0.25f + (gm.Eggs.Count > 0 ? 0.8f : 0f);
        }

        public GameObject EggModel(Rarity r)
        {
            if (eggModels == null || eggModels.Length == 0) return null;
            int i = r == Rarity.Legendary ? 2 : r == Rarity.Common ? 0 : 1;
            return eggModels[Mathf.Min(i, eggModels.Length - 1)];
        }

        private void Open(GameManager gm)
        {
            Current = this;
            Cursor = 0;
            for (int i = 0; i < gm.Eggs.Count; i++) if (gm.Eggs[i].Ready) { Cursor = i; break; }
            Hint = gm.Eggs.Count == 0 ? "Гнёзда пусты. Яйца продают на аукционе у помоста." : "";
            guard = Time.unscaledTime + 0.25f;
            gm.SetState(GameState.Incubator);
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetFocusOverride(transform.position, 0.6f);
            AudioManager.Play(SoundId.UiConfirm);
        }

        private void UpdateMenu(GameManager gm)
        {
            if (Time.unscaledTime < guard) return;
            var input = gm.HeroInput;
            if (input == null) return;
            int n = gm.Eggs.Count;
            int h = input.MenuVertical + input.MenuHorizontal;
            if (n > 0 && h != 0)
            {
                Cursor = (Cursor + h + n) % n;
                Hint = "";
                AudioManager.Play(SoundId.UiMove);
            }
            Cursor = Mathf.Clamp(Cursor, 0, Mathf.Max(0, n - 1));
            if (n > 0 && input.ConfirmPressed)
            {
                var e = gm.Eggs[Cursor];
                if (e.Ready) StartCoroutine(Hatch(gm, e));
                else if (gm.SpeedUpEgg(e))
                {
                    Hint = e.Ready ? "Яйцо готово! Нажми ещё раз — вылупить." : $"Тепло прибавлено: осталось побед — {e.winsLeft}.";
                    AudioManager.Play(SoundId.Coin);
                    if (slotEggs[Cursor] != null) Juice.Sparks(slotEggs[Cursor].transform.position, new Color(1f, 0.6f, 0.2f), 10, 2f);
                    gm.Save();
                }
                else
                {
                    Hint = $"Не хватает золота: нужно {EggInfo.SpeedCost(e.rarity)}.";
                    AudioManager.Play(SoundId.UiBack);
                }
                return;
            }
            if (input.BackPressed || input.TogglePressed || input.InteractPressed) Close(gm);
        }

        private void Close(GameManager gm)
        {
            AudioManager.Play(SoundId.UiBack);
            Current = null;
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetFocusOverride(null);
            gm.SetState(GameState.Overworld);
            gm.Save();
        }

        private IEnumerator Hatch(GameManager gm, EggInstance egg)
        {
            Hatching = true;
            int slot = Cursor;
            var eggGo = slotEggs[slot];
            Vector3 pos = eggGo != null ? eggGo.transform.position : transform.position + Vector3.up;
            Color col = EggInfo.Color(egg.rarity);
            gm.SetState(GameState.Cutscene);
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetFocusOverride(pos, 0.45f);

            // Яйцо качается всё сильнее, трещит — и лопается.
            float t = 0f;
            float crack = 0f;
            while (t < 1.8f)
            {
                t += Time.unscaledDeltaTime;
                float k = t / 1.8f;
                if (eggGo != null)
                {
                    float w = Mathf.Sin(t * Mathf.Lerp(8f, 30f, k)) * Mathf.Lerp(6f, 22f, k);
                    eggGo.transform.localRotation = Quaternion.Euler(w, 0f, w * 0.6f);
                    eggGo.transform.localScale = Vector3.one * (1f + 0.08f * k);
                }
                crack -= Time.unscaledDeltaTime;
                if (crack <= 0f)
                {
                    crack = Mathf.Lerp(0.45f, 0.12f, k);
                    AudioManager.PlayAt(SoundId.Hit, pos, 0.4f, Mathf.Lerp(1.6f, 2.2f, k));
                    Juice.Sparks(pos, col, 4, 1.5f);
                }
                yield return null;
            }

            var def = gm.HatchEgg(egg, out bool fresh, out var pet, out int levels);
            if (eggGo != null) Destroy(eggGo);
            slotEggs[slot] = null;
            slotOwner[slot] = null;
            AudioManager.PlayAt(SoundId.Shatter, pos, 0.8f, 1.3f);
            AudioManager.Play(SoundId.Victory, 0.8f);
            VFX.Ring(pos, 1.6f, col * 2.5f, 0.6f);
            VFX.Burst(pos, 0.3f, 1.4f, col * 2.2f, 0.4f);
            Juice.Sparks(pos, col, 40, 5f);
            // Скорлупа разлетается, сверху — конфетти.
            PixelFx.Chunks(pos, new[] { col, Color.Lerp(col, Color.white, 0.6f), new Color(0.95f, 0.92f, 0.85f) }, 24, 4f, 0.12f, 0.25f);
            PixelFx.Confetti(pos, 50, 6f);
            PixelFx.Flash(pos + Vector3.up * 0.5f, col, 6f, 5f, 0.35f);

            // Питомец выпрыгивает из скорлупы.
            GameObject show = null;
            if (def != null && def.prefab != null)
            {
                // Сбоку от инкубатора, чтобы не прыгнуть на героя, стоящего перед ним.
                Vector3 front = transform.position + transform.forward * 1.2f + transform.right * 1.8f;
                show = Instantiate(def.prefab.gameObject, pos, Quaternion.LookRotation(-transform.forward));
                foreach (var b in show.GetComponentsInChildren<Behaviour>())
                    if (b is EnemyAI || b is UnityEngine.AI.NavMeshAgent) b.enabled = false;
                foreach (var c in show.GetComponentsInChildren<Collider>()) c.enabled = false;
                var h = show.GetComponent<Health>();
                if (h != null) h.Targetable = false;
                float j = 0f;
                while (j < 1f)
                {
                    j += Time.unscaledDeltaTime / 0.7f;
                    show.transform.position = Vector3.Lerp(pos, front, j) + Vector3.up * Mathf.Sin(j * Mathf.PI) * 1.2f;
                    yield return null;
                }
                if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetFocusOverride(front, 0.4f);
            }

            var ui = DialogueUI.Instance;
            if (def != null && ui != null)
            {
                string rarity = PetDefinition.RarityName(def.rarity);
                string[] lines = fresh
                    ? new[] { $"Вылупился {def.displayName.ToLower()}! Это {rarity} питомец.", $"{def.traitText}.",
                              "Перед партией выбери питомца кнопкой LB / F — он выйдет на доску рядом с твоими картами." }
                    : new[] { $"Снова {def.displayName.ToLower()}! Такой у тебя уже есть.",
                              $"Малыш делится силой со старшим: +{Mathf.RoundToInt(PetInstance.DuplicateXp(def))} опыта" +
                              (levels > 0 ? $" — {def.displayName} теперь {pet.level} уровня!" : ".") };
                yield return ui.Say(def.displayName, Color.Lerp(def.color, Color.white, 0.3f), lines, 1.2f);
            }
            if (show != null) Destroy(show);
            Hatching = false;
            Current = null;
            if (IsoCameraRig.Instance != null) IsoCameraRig.Instance.SetFocusOverride(null);
            gm.SetState(GameState.Overworld);
            gm.Save();
        }
    }
}
