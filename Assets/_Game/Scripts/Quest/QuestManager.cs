using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    public enum QuestStatus { Locked, Available, Active, ReadyToTurnIn, Done }

    [Serializable]
    public class QuestSave
    {
        public string id;
        public int status;
        public int step;
        public int order;
    }

    // Задания: кто что выдал, на каком шаге, что можно сдать. Шаги проверяются по состоянию игры
    // (победы, сундуки, регион, золото), поэтому сделанное заранее засчитывается сразу при получении задания.
    // Разговоры с NPC (TalkNPC, TrainerNPC) идут через Talk — там выдача, сдача и реплики «как успехи».
    // Живёт на объекте GameManager; состояние — в сохранении (SaveData.quests / storyFlags).
    public class QuestManager : MonoBehaviour
    {
        public static QuestManager Instance { get; private set; }

        public QuestDatabase database;

        private class State
        {
            public QuestDefinition def;
            public QuestStatus status;
            public int step;
            public int order; // порядок взятия — трекер показывает последнее взятое
        }

        private readonly List<State> states = new List<State>();
        private readonly Dictionary<string, State> byId = new Dictionary<string, State>();
        private readonly Dictionary<string, (string name, Color color)> npcs = new Dictionary<string, (string, Color)>();
        private readonly HashSet<string> flags = new HashSet<string>();
        private int nextOrder;
        private bool dirty;
        private float evalTimer;

        public event Action Changed;
        /// <summary>Сдано задание с меткой сюжета (storyFlag).</summary>
        public event Action<string> StoryFlagRaised;

        public IReadOnlyCollection<string> Flags => flags;
        public bool HasFlag(string f) => !string.IsNullOrEmpty(f) && flags.Contains(f);

        private void Awake()
        {
            Instance = this;
            states.Clear();
            byId.Clear();
            if (database != null && database.quests != null)
                foreach (var q in database.quests)
                {
                    if (q == null || byId.ContainsKey(q.Id)) continue;
                    var s = new State { def = q };
                    states.Add(s);
                    byId[q.Id] = s;
                }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.GoldChanged += (_, __) => dirty = true;
                gm.RegionChanged += _ => dirty = true;
            }
            Evaluate(false);
        }

        private void Update()
        {
            // Шаги по состоянию игры: проверяем по событию или раз в полсекунды (победы, сундуки).
            evalTimer -= Time.unscaledDeltaTime;
            if (!dirty && evalTimer > 0f) return;
            evalTimer = 0.5f;
            dirty = false;
            var gm = GameManager.Instance;
            if (gm == null || gm.State == GameState.Transition) return;
            Evaluate(true);
        }

        /// <summary>Что-то изменилось в мире (победа, сундук, ворота) — проверить шаги в этом же кадре.</summary>
        public void Notify() => dirty = true;

        public const string ActionPrefix = "__act_";

        /// <summary>Игрок сделал обучающее действие (открыл колоду, журнал, карту…). Запоминается навсегда.</summary>
        public static void NotifyAction(string id)
        {
            var qm = Instance;
            if (qm == null || string.IsNullOrEmpty(id)) return;
            if (qm.flags.Add(ActionPrefix + id)) qm.dirty = true;
        }

        public bool DidAction(string id) => flags.Contains(ActionPrefix + id);

        // ------------------------------------------------------------------ NPC
        /// <summary>NPC сообщает своё имя для трекера («Мама ждёт тебя»).</summary>
        public void RegisterNpc(string id, string displayName, Color color)
        {
            if (!string.IsNullOrEmpty(id)) npcs[id] = (displayName, color);
        }

        public string NpcName(string id) => !string.IsNullOrEmpty(id) && npcs.TryGetValue(id, out var n) ? n.name : id;

        public enum Marker { None, Offer, TurnIn, InProgress }

        /// <summary>Что показать над NPC: «!» — есть задание, «?» жёлтый — можно сдать/поговорить, «?» серый — задание в процессе.</summary>
        public Marker MarkerFor(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return Marker.None;
            Marker m = Marker.None;
            foreach (var s in states)
            {
                switch (s.status)
                {
                    case QuestStatus.ReadyToTurnIn:
                        if (s.def.turnInId == npcId) return Marker.TurnIn;
                        break;
                    case QuestStatus.Active:
                        if (CurrentStepTalksTo(s, npcId)) return Marker.TurnIn;
                        if (s.def.turnInId == npcId && m == Marker.None) m = Marker.InProgress;
                        break;
                    case QuestStatus.Available:
                        if (s.def.giverId == npcId && m != Marker.Offer) m = Marker.Offer;
                        break;
                }
            }
            return m;
        }

        /// <summary>Есть ли у NPC что сказать по заданиям (выдать, принять, разговор по шагу).</summary>
        public bool HasBusiness(string npcId)
        {
            var m = MarkerFor(npcId);
            return m == Marker.Offer || m == Marker.TurnIn;
        }

        /// <summary>
        /// Разговор с NPC о заданиях: шаг «поговори», сдача готовых, выдача новых, иначе «как успехи».
        /// false — говорить не о чем (NPC скажет своё).
        /// </summary>
        public IEnumerator Talk(string npcId, string speaker, Color color, float pitch, Action<bool> spoke)
        {
            var ui = DialogueUI.Instance;
            bool said = false;
            Func<string, string> fmt = Format;

            // 1. Шаг «поговорить с …» засчитывается самим разговором.
            bool talked = false;
            foreach (var s in states)
            {
                if (s.status != QuestStatus.Active || !CurrentStepTalksTo(s, npcId)) continue;
                s.step++;
                talked = true;
            }
            if (talked) Evaluate(true);

            // 2. Сдача.
            foreach (var s in new List<State>(states))
            {
                if (s.status != QuestStatus.ReadyToTurnIn || s.def.turnInId != npcId) continue;
                said = true;
                if (ui != null && s.def.completeLines != null && s.def.completeLines.Length > 0)
                    yield return ui.Say(speaker, color, s.def.completeLines, pitch, fmt);
                Complete(s);
            }

            // 3. Выдача (после сдачи может открыться следующее задание у того же NPC).
            RefreshAvailability();
            foreach (var s in new List<State>(states))
            {
                if (s.status != QuestStatus.Available || s.def.giverId != npcId) continue;
                said = true;
                if (ui != null && s.def.startLines != null && s.def.startLines.Length > 0)
                    yield return ui.Say(speaker, color, s.def.startLines, pitch, fmt);
                StartQuest(s);
            }

            // 4. «Как успехи?»
            if (!said)
                foreach (var s in states)
                {
                    if (s.status != QuestStatus.Active || (s.def.turnInId != npcId && s.def.giverId != npcId)) continue;
                    if (s.def.progressLines == null || s.def.progressLines.Length == 0) continue;
                    said = true;
                    if (ui != null) yield return ui.Say(speaker, color, s.def.progressLines, pitch, fmt);
                    break;
                }
            spoke?.Invoke(said);
        }

        private static string Format(string s) => s?.Replace("{hero}", "Наследник");

        private bool CurrentStepTalksTo(State s, string npcId) =>
            s.def.steps != null && s.step < s.def.steps.Length && s.def.steps[s.step].type == QuestObjective.TalkTo && s.def.steps[s.step].targetId == npcId;

        // ------------------------------------------------------------------ ход заданий
        public void StartQuest(QuestDefinition q)
        {
            if (q != null && byId.TryGetValue(q.Id, out var s) && s.status <= QuestStatus.Available) StartQuest(s);
        }

        private void StartQuest(State s)
        {
            s.status = QuestStatus.Active;
            s.step = 0;
            s.order = ++nextOrder;
            var gm = GameManager.Instance;
            if (gm != null) gm.ShowMessage($"Новое задание: «{s.def.title}»");
            AudioManager.Play(SoundId.Perk, 0.8f);
            Evaluate(true);
            Changed?.Invoke();
            Save();
        }

        private void Complete(State s)
        {
            s.status = QuestStatus.Done;
            var gm = GameManager.Instance;
            if (gm != null)
            {
                if (s.def.rewardGold > 0) gm.AddGold(s.def.rewardGold);
                if (s.def.rewardItem != null && !gm.AddToBag(s.def.rewardItem)) gm.AddGold(s.def.rewardItem.price);
                string reward = s.def.rewardGold > 0 ? $"  +{s.def.rewardGold} золота" : "";
                if (s.def.rewardItem != null) reward += $"  +{s.def.rewardItem.displayName}";
                if (s.def.rewardPet != null)
                {
                    bool fresh = gm.AddPet(s.def.rewardPet, out var pet, out _);
                    reward += fresh ? $"  +питомец {s.def.rewardPet.displayName}" : $"  +опыт питомцу {s.def.rewardPet.displayName}";
                }
                gm.ShowMessage($"Задание выполнено: «{s.def.title}»{reward}");
            }
            AudioManager.Play(SoundId.LevelUp, 0.8f);
            if (!string.IsNullOrEmpty(s.def.storyFlag) && flags.Add(s.def.storyFlag)) StoryFlagRaised?.Invoke(s.def.storyFlag);
            RefreshAvailability();
            Changed?.Invoke();
            Save();
        }

        private static void Save()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.Hero != null) gm.Save();
        }

        /// <summary>Открыть задания, у которых выполнены все предыдущие. Без выдающего — начинаются сами.</summary>
        private bool RefreshAvailability()
        {
            bool changed = false;
            foreach (var s in states)
            {
                if (s.status != QuestStatus.Locked) continue;
                bool ok = true;
                if (s.def.prerequisites != null)
                    foreach (var p in s.def.prerequisites)
                        if (p != null && (!byId.TryGetValue(p.Id, out var ps) || ps.status != QuestStatus.Done)) { ok = false; break; }
                if (!ok) continue;
                s.status = QuestStatus.Available;
                changed = true;
                if (string.IsNullOrEmpty(s.def.giverId)) StartQuest(s);
            }
            return changed;
        }

        /// <summary>Продвинуть активные задания по состоянию мира.</summary>
        public void Evaluate(bool announce)
        {
            RefreshAvailability();
            var gm = GameManager.Instance;
            foreach (var s in states)
            {
                if (s.status != QuestStatus.Active) continue;
                var steps = s.def.steps;
                int before = s.step;
                while (steps != null && s.step < steps.Length && StepDone(steps[s.step], gm)) s.step++;
                if (steps == null || s.step >= steps.Length)
                {
                    if (string.IsNullOrEmpty(s.def.turnInId)) { Complete(s); continue; }
                    s.status = QuestStatus.ReadyToTurnIn;
                    if (announce && gm != null) gm.ShowMessage($"«{s.def.title}»: {NpcName(s.def.turnInId)} ждёт тебя");
                    AudioManager.Play(SoundId.Coin, 0.6f, 1.3f);
                    Save();
                }
                else if (s.step != before)
                {
                    if (announce && gm != null) gm.ShowMessage(StepText(s.def, s.step));
                    Save();
                }
            }
            // Счётчики шагов (победы, золото) меняются без смены шага — трекер обновляется всегда.
            Changed?.Invoke();
        }

        private static bool StepDone(QuestStep st, GameManager gm)
        {
            if (gm == null) return false;
            switch (st.type)
            {
                case QuestObjective.DefeatTrainer: return gm.Defeated.Contains(st.targetId);
                case QuestObjective.WinsInRegion: return gm.WinsInRegion(st.region) >= st.count;
                case QuestObjective.RegionCleared: return gm.IsRegionCleared(st.region);
                case QuestObjective.OpenChest: return gm.OpenedChests.Contains(st.targetId);
                case QuestObjective.ReachRegion: return gm.Region == st.region;
                case QuestObjective.HaveGold: return gm.Gold >= st.count;
                case QuestObjective.BuyEggs: return gm.EggsBought >= st.count;
                case QuestObjective.HatchEggs: return gm.EggsHatched >= st.count;
                case QuestObjective.DoAction: return Instance != null && Instance.DidAction(st.targetId);
                default: return false; // TalkTo — только разговором
            }
        }

        private static int Progress(QuestStep st, GameManager gm)
        {
            if (gm == null) return 0;
            switch (st.type)
            {
                case QuestObjective.WinsInRegion: return Mathf.Min(gm.WinsInRegion(st.region), st.count);
                case QuestObjective.HaveGold: return Mathf.Min(gm.Gold, st.count);
                case QuestObjective.BuyEggs: return Mathf.Min(gm.EggsBought, st.count);
                case QuestObjective.HatchEggs: return Mathf.Min(gm.EggsHatched, st.count);
                default: return StepDone(st, gm) ? st.count : 0;
            }
        }

        // ------------------------------------------------------------------ для интерфейса
        public string StepText(QuestDefinition q, int step)
        {
            if (q == null || q.steps == null || step < 0 || step >= q.steps.Length) return "";
            var st = q.steps[step];
            string t = string.IsNullOrEmpty(st.text) ? st.type.ToString() : st.text;
            return t.Replace("{n}", Progress(st, GameManager.Instance).ToString()).Replace("{count}", st.count.ToString())
                .Replace("{npc}", NpcName(st.targetId));
        }

        public QuestStatus StatusOf(QuestDefinition q) => q != null && byId.TryGetValue(q.Id, out var s) ? s.status : QuestStatus.Locked;
        public int StepOf(QuestDefinition q) => q != null && byId.TryGetValue(q.Id, out var s) ? s.step : 0;

        /// <summary>Задание для трекера: последнее взятое из невыполненных.</summary>
        public QuestDefinition Tracked
        {
            get
            {
                // Выбранное на большой карте — пока не сдано.
                if (Pinned != null && byId.TryGetValue(Pinned.Id, out var pin) &&
                    (pin.status == QuestStatus.Active || pin.status == QuestStatus.ReadyToTurnIn)) return pin.def;
                State best = null;
                foreach (var s in states)
                {
                    if (s.status != QuestStatus.Active && s.status != QuestStatus.ReadyToTurnIn) continue;
                    // Обучающие — первыми, среди равных — последнее взятое.
                    if (best == null || (s.def.tutorial && !best.def.tutorial) ||
                        (s.def.tutorial == best.def.tutorial && s.order > best.order)) best = s;
                }
                return best?.def;
            }
        }

        /// <summary>Текущая цель задания одной строкой (для трекера и журнала).</summary>
        public string Objective(QuestDefinition q)
        {
            if (q == null || !byId.TryGetValue(q.Id, out var s)) return "";
            if (s.status == QuestStatus.ReadyToTurnIn) return $"{NpcName(q.turnInId)} ждёт тебя";
            if (s.status == QuestStatus.Done) return "Выполнено";
            return StepText(q, s.step);
        }

        /// <summary>Подсказка (какую кнопку нажать) к текущему шагу задания, если есть.</summary>
        public string Hint(QuestDefinition q)
        {
            if (q == null || !byId.TryGetValue(q.Id, out var s) || s.status != QuestStatus.Active) return "";
            if (q.steps == null || s.step >= q.steps.Length) return "";
            return q.steps[s.step].hint ?? "";
        }

        /// <summary>Задание, выбранное для отслеживания на большой карте (null — авто).</summary>
        public QuestDefinition Pinned { get; set; }

        /// <summary>Текущий шаг активного задания (null — нет шага или задание ждёт сдачи).</summary>
        public QuestStep CurrentStep(QuestDefinition q)
        {
            if (q == null || !byId.TryGetValue(q.Id, out var s) || s.status != QuestStatus.Active) return null;
            return q.steps != null && s.step < q.steps.Length ? q.steps[s.step] : null;
        }

        public bool IsStarted(QuestDefinition q) => StatusOf(q) >= QuestStatus.Active;
        public bool IsDone(QuestDefinition q) => StatusOf(q) == QuestStatus.Done;

        /// <summary>Задания для журнала: активные (последние сверху), затем выполненные.</summary>
        public List<QuestDefinition> Journal(bool done)
        {
            var list = new List<State>();
            foreach (var s in states)
            {
                bool isDone = s.status == QuestStatus.Done;
                bool isActive = s.status == QuestStatus.Active || s.status == QuestStatus.ReadyToTurnIn;
                if (done ? isDone : isActive) list.Add(s);
            }
            list.Sort((a, b) => b.order.CompareTo(a.order));
            var r = new List<QuestDefinition>();
            foreach (var s in list) r.Add(s.def);
            return r;
        }

        // ------------------------------------------------------------------ сохранение
        public void ResetAll()
        {
            foreach (var s in states)
            {
                s.status = QuestStatus.Locked;
                s.step = 0;
                s.order = 0;
            }
            flags.Clear();
            nextOrder = 0;
            RefreshAvailability();
        }

        public void Export(SaveData d)
        {
            d.quests.Clear();
            foreach (var s in states)
                if (s.status != QuestStatus.Locked)
                    d.quests.Add(new QuestSave { id = s.def.Id, status = (int)s.status, step = s.step, order = s.order });
            d.storyFlags.Clear();
            d.storyFlags.AddRange(flags);
        }

        public void Import(SaveData d)
        {
            ResetAll();
            if (d.quests != null)
                foreach (var q in d.quests)
                {
                    if (q == null || string.IsNullOrEmpty(q.id) || !byId.TryGetValue(q.id, out var s)) continue;
                    s.status = (QuestStatus)Mathf.Clamp(q.status, 0, (int)QuestStatus.Done);
                    s.step = Mathf.Max(0, q.step);
                    s.order = q.order;
                    nextOrder = Mathf.Max(nextOrder, q.order);
                }
            flags.Clear();
            if (d.storyFlags != null) foreach (var f in d.storyFlags) flags.Add(f);
            RefreshAvailability();
            Changed?.Invoke();
        }
    }
}
