using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // NPC-игрок в мире. Замечает ГГ (конус взгляда) → «!» → подходит → вызов → бой за доской.
    // Можно подойти самому и нажать Взаимодействие (E / X). После победы стоит на месте и говорит «после боя».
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
        private Vector3 home;
        private Quaternion homeRot;
        private bool waitHeroLeave;   // после поражения ГГ не пристаёт снова, пока тот не отойдёт
        private float lookTimer;

        public void Setup(TrainerDefinition def, GameObject fallbackModel)
        {
            Def = def;
            home = transform.position;
            homeRot = transform.rotation;
            var prefab = def.modelPrefab != null ? def.modelPrefab : fallbackModel;
            if (prefab != null)
            {
                model = Instantiate(prefab, transform, false).transform;
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.identity;
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.45f;

            string title = string.IsNullOrEmpty(def.title) ? "" : $"<size=45>{def.title}</size>\n";
            nameLabel = WorldText.Create(transform, new Vector3(0f, 2.75f, 0f), title + def.displayName, def.color, 0.55f);
            mark = WorldText.Create(transform, new Vector3(0f, 3.6f, 0f), "!", new Color(1f, 0.85f, 0.25f), 1.6f);
            mark.gameObject.SetActive(false);
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            var gm = GameManager.Instance;
            if (nameLabel == null || Def == null || gm == null) return;
            bool beaten = gm.IsDefeated(Def);
            string title = string.IsNullOrEmpty(Def.title) ? "" : $"<size=45>{Def.title}</size>\n";
            string lvl = beaten ? "<color=#8CE08C>✓</color>" : $"<size=45>ур. {Def.DifficultyLevel}</size>";
            nameLabel.text = $"{title}{Def.displayName} {lvl}";
        }

        private bool RequirementsMet(GameManager gm, out TrainerDefinition missing)
        {
            missing = null;
            if (Def.requires == null) return true;
            foreach (var r in Def.requires)
                if (r != null && !gm.IsDefeated(r)) { missing = r; return false; }
            return true;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || Def == null || gm.Hero == null || !gm.Hero.gameObject.activeInHierarchy) return;
            if (gm.State != GameState.Overworld || Busy) return;
            if (DialogueUI.Instance != null && DialogueUI.Instance.IsModalActive) return;
            if (StoryDirector.Instance != null && StoryDirector.Instance.IntroRunning) return;

            Vector3 hero = gm.Hero.transform.position;
            Vector3 to = CombatUtil.Flat(hero - transform.position);
            float dist = to.magnitude;
            bool beaten = gm.IsDefeated(Def);

            // Поворот к ГГ, когда тот рядом.
            lookTimer -= Time.deltaTime;
            Quaternion want = dist < 5f && dist > 0.1f ? Quaternion.LookRotation(to) : homeRot;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 360f * Time.deltaTime);

            if (waitHeroLeave && dist > Def.sightRange + 2f) waitHeroLeave = false;
            bool talk = dist <= TalkRadius && gm.HeroInput != null && gm.HeroInput.InteractPressed;

            if (beaten)
            {
                if (talk) StartCoroutine(Talk(Def.afterLines != null && Def.afterLines.Length > 0 ? Def.afterLines : Def.playerWonLines));
                return;
            }
            if (!RequirementsMet(gm, out var missing))
            {
                if (talk) StartCoroutine(Talk(new[] { $"Сначала сыграй с {missing.displayName}. Тогда и поговорим." }));
                return;
            }
            if (talk)
            {
                StartCoroutine(Challenge(false));
                return;
            }
            if (Def.challengeOnSight && !waitHeroLeave && dist <= Def.sightRange && Sees(hero, to, dist))
                StartCoroutine(Challenge(true));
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

        private IEnumerator Talk(string[] lines)
        {
            owner = this;
            if (DialogueUI.Instance != null) yield return DialogueUI.Instance.Say(Def.displayName, Def.color, lines, Def.voicePitch, Format);
            owner = null;
        }

        private string Format(string s) => s?.Replace("{hero}", "Наследник").Replace("{name}", Def.displayName);

        private IEnumerator Challenge(bool spotted)
        {
            owner = this;
            var gm = GameManager.Instance;
            var hero = gm.Hero;
            hero.InputLocked = true;
            gm.BeginCutscene();

            if (spotted)
            {
                mark.gameObject.SetActive(true);
                AudioManager.PlayAt(SoundId.BossRoar, transform.position, 0.35f, 1.8f);
                Juice.Sparks(transform.position + Vector3.up * 3.4f, new Color(1f, 0.85f, 0.25f), 10, 4f);
                yield return new WaitForSecondsRealtime(0.7f);
                mark.gameObject.SetActive(false);

                // Подходит к ГГ.
                Vector3 start = transform.position;
                Vector3 dir = CombatUtil.Flat(hero.transform.position - start);
                float walk = Mathf.Max(0f, dir.magnitude - 1.8f);
                Vector3 end = start + dir.normalized * walk;
                float t = 0f, dur = walk / 4.5f;
                if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
                while (t < dur)
                {
                    t += Time.unscaledDeltaTime;
                    transform.position = Vector3.Lerp(start, end, Mathf.Clamp01(t / dur));
                    yield return null;
                }
            }
            // ГГ поворачивается к NPC.
            Vector3 face = CombatUtil.Flat(transform.position - hero.transform.position);
            if (face.sqrMagnitude > 0.01f) hero.transform.rotation = Quaternion.LookRotation(face);
            gm.EndCutscene();

            var ui = DialogueUI.Instance;
            if (ui != null && Def.challengeLines != null && Def.challengeLines.Length > 0)
                yield return ui.Say(Def.displayName, Def.color, Def.challengeLines, Def.voicePitch, Format);

            bool done = false, won = false;
            hero.InputLocked = false;
            BattleManager.Instance.StartBattle(Def, w => { won = w; done = true; });
            while (!done) yield return null;

            hero.InputLocked = true;
            var lines = won ? Def.playerWonLines : Def.playerLostLines;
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
