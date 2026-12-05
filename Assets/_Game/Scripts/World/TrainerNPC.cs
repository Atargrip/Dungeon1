using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // NPC-игрок в мире. Замечает ГГ (конус взгляда) → «!» и оклик «Сыграем?», но бой начинает только игрок:
    // подойти и нажать Взаимодействие (E / B). После победы стоит на месте и говорит «после боя».
    public class TrainerNPC : MonoBehaviour
    {
        public const float TalkRadius = 2.4f;
        /// <summary>Идёт вызов или бой с кем-то из NPC — остальные ждут.</summary>
        public static bool Busy => owner != null;
        private static TrainerNPC owner;

        public TrainerDefinition Def { get; private set; }

        private Transform model;
        private TextMesh nameLabel;
        private TextMesh mark;
        private TextMesh questMark;
        private float questMarkTimer;
        private Vector3 home;
        private Quaternion homeRot;
        private bool waitHeroLeave;   // после поражения ГГ не пристаёт снова, пока тот не отойдёт
        private float lookTimer;
        private float labelTimer;
        private float rematchOfferUntil = -1f; // предложил реванш — повторное E в этом окне начинает бой
        private TextMesh callout;     // облачко «Эй! Сыграем?» над NPC, когда он заметил ГГ
        private bool calledOut;       // окликнул — снова только после того, как ГГ уйдёт из поля зрения
        private float calloutTimer;

        public void Setup(TrainerDefinition def, GameObject fallbackModel)
        {
            Def = def;
            home = transform.position;
            homeRot = transform.rotation;
            this.fallbackModel = fallbackModel;
            SpawnModel(def.modelPrefab != null ? def.modelPrefab : fallbackModel);
            if (!string.IsNullOrEmpty(def.revealedName))
                SpeakerPortraits.Register(def.revealedName, def.revealedModel != null ? def.revealedModel : def.modelPrefab != null ? def.modelPrefab : fallbackModel);
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.45f;

            string title = string.IsNullOrEmpty(def.title) ? "" : $"<size=45>{def.title}</size>\n";
            nameLabel = WorldText.Create(transform, new Vector3(0f, 2.75f, 0f), title + def.displayName, Color.Lerp(def.color, Color.white, 0.35f), 0.62f);
            mark = WorldText.Create(transform, new Vector3(0f, 3.6f, 0f), "!", new Color(1f, 0.85f, 0.25f), 1.6f);
            mark.gameObject.SetActive(false);
            questMark = WorldText.Create(transform, new Vector3(0f, 3.55f, 0f), "!", new Color(1f, 0.85f, 0.25f), 1.4f);
            questMark.gameObject.SetActive(false);
            callout = WorldText.Create(transform, new Vector3(0f, 4.3f, 0f), "", new Color(1f, 0.92f, 0.6f), 0.62f);
            callout.gameObject.SetActive(false);
            if (QuestManager.Instance != null) QuestManager.Instance.RegisterNpc(def.name, def.displayName, def.color);
            RefreshLabel();
        }

        private GameObject fallbackModel;
        private bool revealed;

        private void SpawnModel(GameObject prefab)
        {
            if (model != null) Destroy(model.gameObject);
            model = null;
            if (prefab == null) return;
            if (Def != null) SpeakerPortraits.Register(Def.displayName, prefab);
            model = Instantiate(prefab, transform, false).transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
        }

        /// <summary>Сюжетное раскрытие: новый облик, имя и реплики (Незнакомец в маске → отец).</summary>
        public bool CanReveal => Def != null && !revealed && !string.IsNullOrEmpty(Def.revealFlag);

        public void Reveal()
        {
            if (!CanReveal) return;
            revealed = true;
            var src = Def;
            var c = Instantiate(src);
            c.name = src.name; // победы и задания привязаны к имени ассета
            if (!string.IsNullOrEmpty(src.revealedName)) c.displayName = src.revealedName;
            c.title = src.revealedTitle;
            if (src.revealedModel != null) c.modelPrefab = src.revealedModel;
            if (src.revealedChallengeLines != null && src.revealedChallengeLines.Length > 0) c.challengeLines = src.revealedChallengeLines;
            if (src.revealedWonLines != null && src.revealedWonLines.Length > 0) c.playerWonLines = src.revealedWonLines;
            if (src.revealedLostLines != null && src.revealedLostLines.Length > 0) c.playerLostLines = src.revealedLostLines;
            if (src.revealedAfterLines != null && src.revealedAfterLines.Length > 0) c.afterLines = src.revealedAfterLines;
            c.challengeDialogue = null;
            c.revealFlag = null;
            Def = c;
            SpawnModel(c.modelPrefab != null ? c.modelPrefab : fallbackModel);
            RefreshLabel();
        }

        /// <summary>Тренер на карте по имени ассета.</summary>
        public static TrainerNPC Find(string trainerAsset)
        {
            foreach (var n in FindObjectsByType<TrainerNPC>(FindObjectsSortMode.None))
                if (n.Def != null && n.Def.name == trainerAsset) return n;
            return null;
        }

        private void UpdateQuestMark()
        {
            if (questMark == null) return;
            questMarkTimer -= Time.deltaTime;
            if (questMarkTimer <= 0f)
            {
                questMarkTimer = 0.25f;
                var kind = QuestManager.Instance != null && !mark.gameObject.activeSelf ? QuestManager.Instance.MarkerFor(Def.name) : QuestManager.Marker.None;
                TalkNPC.SetMarker(questMark, kind);
            }
            if (questMark.gameObject.activeSelf)
                questMark.transform.localPosition = new Vector3(0f, 3.55f + Mathf.Sin(Time.time * 3f) * 0.12f, 0f);
        }

        private IEnumerator QuestTalk()
        {
            owner = this;
            yield return QuestManager.Instance.Talk(Def.name, Def.displayName, Def.color, Def.voicePitch, null);
            yield return null;
            owner = null;
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            var gm = GameManager.Instance;
            if (nameLabel == null || Def == null || gm == null) return;
            bool beaten = gm.IsDefeated(Def);
            string title = string.IsNullOrEmpty(Def.title) ? "" : $"<size=45>{Def.title}</size>\n";
            string lvl = beaten ? "<color=#8CE08C>✓</color>" : $"<size=45>ур. {Def.DifficultyLevel}</size>";
            string wins = "";
            if (!beaten && Def.requiredWins > 0)
            {
                int have = Mathf.Min(gm.WinsInRegion(Def.region), Def.requiredWins);
                string col = have >= Def.requiredWins ? "#8CE08C" : "#FFD27A";
                wins = $"\n<size=40><color={col}>Победы: {have}/{Def.requiredWins}</color></size>";
            }
            if (!beaten && Def.sideQuestsAny != null && Def.sideQuestsAny.Length > 0)
            {
                bool helped = SideQuestDone();
                string col = helped ? "#8CE08C" : "#FFD27A";
                wins += $"\n<size=40><color={col}>Поручение: {(helped ? 1 : 0)}/1</color></size>";
            }
            string text = $"{title}{Def.displayName} {lvl}{wins}";
            if (nameLabel.text != text) nameLabel.text = text;
        }

        /// <summary>Сколько ещё обычных NPC региона нужно обыграть, чтобы страж принял вызов.</summary>
        private int WinsLeft(GameManager gm) => Mathf.Max(0, Def.requiredWins - gm.WinsInRegion(Def.region));

        private bool RequirementsMet(GameManager gm, out TrainerDefinition missing)
        {
            missing = null;
            if (WinsLeft(gm) > 0) return false;
            if (Def.requires != null)
                foreach (var r in Def.requires)
                    if (r != null && !gm.IsDefeated(r)) { missing = r; return false; }
            return QuestRefusal() == null;
        }

        private bool SideQuestDone()
        {
            var qm = QuestManager.Instance;
            if (Def.sideQuestsAny == null || Def.sideQuestsAny.Length == 0 || qm == null) return true;
            foreach (var q in Def.sideQuestsAny)
                if (q != null && qm.IsDone(q)) return true;
            return false;
        }

        /// <summary>Чего не хватает по заданиям, чтобы страж принял вызов (null — всё есть).</summary>
        private string QuestRefusal()
        {
            var qm = QuestManager.Instance;
            if (qm == null) return null;
            if (Def.storyQuest != null && !qm.IsStarted(Def.storyQuest))
            {
                var t = qm.Tracked;
                return t != null ? $"Рано тебе ко мне, Наследник. Сначала дело: «{t.title}» — {qm.Objective(t)}."
                                 : "Рано тебе ко мне, Наследник. Сначала разберись с делами в этих краях.";
            }
            if (SideQuestDone()) return null;
            var names = new System.Collections.Generic.List<string>();
            foreach (var q in Def.sideQuestsAny)
                if (q != null) names.Add($"«{q.title}»");
            return "Без помощи людям за доску не сяду. Выполни хоть одно поручение в этих краях: " + string.Join(" или ", names) + ".";
        }

        public static string Rivals(int n)
        {
            int m10 = n % 10, m100 = n % 100;
            if (m10 == 1 && m100 != 11) return $"{n} соперника";
            return $"{n} соперников";
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (Def != null) UpdateQuestMark();
            if (gm == null || Def == null || gm.Hero == null || !gm.Hero.gameObject.activeInHierarchy) { HideCallout(); return; }
            if (gm.State != GameState.Overworld || Busy || TalkNPC.Busy) { HideCallout(); return; }
            if (DialogueUI.Instance != null && DialogueUI.Instance.IsModalActive) return;
            if (StoryDirector.Instance != null && StoryDirector.Instance.IntroRunning) return;

            labelTimer -= Time.deltaTime;
            if (labelTimer <= 0f)
            {
                labelTimer = 0.5f;
                if (CanReveal && gm.Defeated.Contains(Def.revealFlag)) Reveal();
                RefreshLabel();
            }

            Vector3 hero = gm.Hero.transform.position;
            Vector3 to = CombatUtil.Flat(hero - transform.position);
            float dist = to.magnitude;
            bool beaten = gm.IsDefeated(Def);

            // Поворот к ГГ, когда тот рядом.
            lookTimer -= Time.deltaTime;
            Quaternion want = dist < 5f && dist > 0.1f ? Quaternion.LookRotation(to) : homeRot;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 360f * Time.deltaTime);

            if (waitHeroLeave && dist > Def.sightRange + 2f) waitHeroLeave = false;
            if (calledOut && dist > Def.sightRange + 3f) calledOut = false;
            UpdateCallout(gm, hero, to, dist, beaten);
            bool talk = dist <= TalkRadius && gm.HeroInput != null && gm.HeroInput.InteractPressed;
            // Сначала дела по заданиям (выдать / принять), бой — следующим нажатием.
            if (talk && QuestManager.Instance != null && QuestManager.Instance.HasBusiness(Def.name))
            {
                StartCoroutine(QuestTalk());
                return;
            }

            if (beaten)
            {
                if (!talk) return;
                if (Def.rematch && Time.time < rematchOfferUntil)
                {
                    rematchOfferUntil = -1f;
                    StartCoroutine(Challenge(true));
                    return;
                }
                var after = Def.afterLines != null && Def.afterLines.Length > 0 ? Def.afterLines : Def.playerWonLines;
                if (Def.rematch)
                {
                    var lines = new string[(after != null ? after.Length : 0) + 1];
                    if (after != null) after.CopyTo(lines, 0);
                    lines[lines.Length - 1] = "Хочешь реванш? Нажми ещё раз — сыграем. Награда, правда, будет поменьше.";
                    StartCoroutine(Talk(lines, true));
                }
                else StartCoroutine(Talk(after));
                return;
            }
            if (!RequirementsMet(gm, out var missing))
            {
                if (!talk) return;
                int left = WinsLeft(gm);
                if (left > 0)
                    StartCoroutine(Talk(new[] { $"Сначала обыграй ещё {Rivals(left)} в этих краях. Тогда и я сяду за доску." }));
                else if (missing != null)
                    StartCoroutine(Talk(new[] { $"Сначала сыграй с {missing.displayName}. Тогда и поговорим." }));
                else
                    StartCoroutine(Talk(new[] { QuestRefusal() ?? "Не сейчас." }));
                return;
            }
            if (talk) StartCoroutine(Challenge());
        }

        // Заметил ГГ — «!», звук и облачко с подсказкой. Бой сам не начинает: решает игрок.
        private void UpdateCallout(GameManager gm, Vector3 hero, Vector3 to, float dist, bool beaten)
        {
            bool ready = !beaten && !waitHeroLeave && RequirementsMet(gm, out _);
            if (!calledOut && ready && Def.challengeOnSight && dist <= Def.sightRange && Sees(hero, to, dist))
            {
                calledOut = true;
                calloutTimer = 4f;
                AudioManager.PlayAt(SoundId.BossRoar, transform.position, 0.25f, 1.9f);
                Juice.Sparks(transform.position + Vector3.up * 3.4f, new Color(1f, 0.85f, 0.25f), 8, 3f);
            }
            calloutTimer -= Time.deltaTime;
            bool near = dist <= TalkRadius;
            bool business = QuestManager.Instance != null && QuestManager.Instance.HasBusiness(Def.name);
            if (near) InteractPrompt.Show(transform.position + Vector3.up * 3.3f, ready && !business ? "бросить вызов" : "говорить");
            bool show = ready && !near && calloutTimer > 0f && dist <= Def.sightRange + 2f;
            if (!show) { HideCallout(); return; }
            const string text = "Эй! Сыграем?";
            if (callout.text != text) callout.text = text;
            if (!callout.gameObject.activeSelf) callout.gameObject.SetActive(true);
            callout.transform.localPosition = new Vector3(0f, 4.3f + Mathf.Sin(Time.time * 2.5f) * 0.08f, 0f);
        }

        private void HideCallout()
        {
            if (callout != null && callout.gameObject.activeSelf) callout.gameObject.SetActive(false);
        }

        private bool Sees(Vector3 hero, Vector3 to, float dist)
        {
            if (Vector3.Dot(homeRot * Vector3.forward, to / Mathf.Max(0.01f, dist)) < 0.25f && dist > 2.5f) return false;
            Vector3 eye = transform.position + Vector3.up * 1.4f;
            Vector3 target = hero + Vector3.up * 1.2f;
            // Деревья/дома закрывают обзор.
            foreach (var hit in Physics.RaycastAll(eye, target - eye, Vector3.Distance(eye, target)))
            {
                if (hit.collider.isTrigger) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
                return false;
            }
            return true;
        }

        private IEnumerator Talk(string[] lines, bool offerRematch = false)
        {
            owner = this;
            if (DialogueUI.Instance != null) yield return DialogueUI.Instance.Say(Def.displayName, Def.color, lines, Def.voicePitch, Format);
            yield return null; // нажатие, закрывшее реплику, не должно сразу начать новый разговор
            owner = null;
            if (offerRematch) rematchOfferUntil = Time.time + 8f;
        }

        private string Format(string s) => s?.Replace("{hero}", "Наследник").Replace("{name}", Def.displayName);

        private IEnumerator Challenge(bool rematch = false)
        {
            owner = this;
            HideCallout();
            var gm = GameManager.Instance;
            var hero = gm.Hero;
            hero.InputLocked = true;
            gm.BeginCutscene();

            // ГГ поворачивается к NPC.
            Vector3 face = CombatUtil.Flat(transform.position - hero.transform.position);
            if (face.sqrMagnitude > 0.01f) hero.transform.rotation = Quaternion.LookRotation(face);
            gm.EndCutscene();

            var ui = DialogueUI.Instance;
            var opening = rematch ? new[] { "Реванш так реванш! В этот раз я тебя не пожалею." } : Def.challengeLines;
            // Первая встреча со стражем — сюжетный разговор с репликами Наследника, дальше — короткий вызов.
            string metKey = "__met_" + Def.name;
            if (!rematch && ui != null && Def.challengeDialogue != null && !gm.Defeated.Contains(metKey))
            {
                gm.Defeated.Add(metKey);
                yield return ui.PlayRoutine(Def.challengeDialogue, Format);
            }
            else if (ui != null && opening != null && opening.Length > 0)
                yield return ui.Say(Def.displayName, Def.color, opening, Def.voicePitch, Format);

            bool done = false, won = false;
            hero.InputLocked = false;
            BattleManager.Instance.StartBattle(Def, w => { won = w; done = true; });
            while (!done) yield return null;

            hero.InputLocked = true;
            var lines = won ? Def.playerWonLines : Def.playerLostLines;
            if (rematch && won) lines = new[] { "Снова твоя взяла. Хорошая партия — приходи ещё, потренируемся!" };
            if (ui != null && lines != null && lines.Length > 0) yield return ui.Say(Def.displayName, Def.color, lines, Def.voicePitch, Format);
            if (won) gm.MarkDefeated(Def);
            else waitHeroLeave = true;
            hero.InputLocked = false;

            // Возвращается на своё место.
            Vector3 from = transform.position;
            float back = Vector3.Distance(from, home);
            if (back > 0.2f)
            {
                transform.rotation = Quaternion.LookRotation(CombatUtil.Flat(home - from));
                float k = 0f;
                while (k < 1f)
                {
                    k += Time.deltaTime * 4f / back;
                    transform.position = Vector3.Lerp(from, home, k);
                    yield return null;
                }
            }
            RefreshLabel();
            owner = null;
        }

        private void OnDestroy()
        {
            if (owner == this) owner = null;
        }
    }
}
