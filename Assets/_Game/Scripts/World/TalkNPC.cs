using System.Collections;
using UnityEngine;

namespace DungeonJam
{
    // Мирный житель: не играет в карты, а говорит — выдаёт и принимает задания (QuestManager), иначе болтает.
    // Над головой маркер задания: «!» — есть задание, «?» — можно сдать, серый «?» — задание в процессе.
    public class TalkNPC : MonoBehaviour
    {
        /// <summary>Идёт разговор с мирным жителем — остальные NPC ждут.</summary>
        public static bool Busy => owner != null;
        private static TalkNPC owner;

        public string npcId;
        public string displayName;
        public string title;
        public Color color = Color.white;
        public float voicePitch = 1f;
        [TextArea] public string[] idleLines;

        private TextMesh nameLabel, marker;
        private Quaternion homeRot;
        private float markerTimer;
        private int idleIndex;

        public void Setup(string id, string name, string npcTitle, Color c, float pitch, string[] lines, GameObject modelPrefab)
        {
            npcId = id;
            displayName = name;
            title = npcTitle;
            color = c;
            voicePitch = pitch;
            idleLines = lines;
            homeRot = transform.rotation;
            SpeakerPortraits.Register(displayName, modelPrefab);
            if (modelPrefab != null)
            {
                var model = Instantiate(modelPrefab, transform, false).transform;
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.identity;
                foreach (var col in model.GetComponentsInChildren<Collider>()) Destroy(col);
            }
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.9f, 0f);
            cap.height = 1.8f;
            cap.radius = 0.45f;

            string t = string.IsNullOrEmpty(title) ? "" : $"<size=45>{title}</size>\n";
            nameLabel = WorldText.Create(transform, new Vector3(0f, 2.75f, 0f), t + displayName, Color.Lerp(color, Color.white, 0.35f), 0.62f);
            marker = WorldText.Create(transform, new Vector3(0f, 3.5f, 0f), "!", new Color(1f, 0.85f, 0.25f), 1.6f);
            marker.gameObject.SetActive(false);
            if (QuestManager.Instance != null) QuestManager.Instance.RegisterNpc(npcId, displayName, color);
        }

        private void Start()
        {
            // Если NPC поставлен в сцене руками, а не через Setup.
            if (nameLabel == null && !string.IsNullOrEmpty(npcId)) Setup(npcId, displayName, title, color, voicePitch, idleLines, null);
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            UpdateMarker();
            if (gm == null || gm.Hero == null || !gm.Hero.gameObject.activeInHierarchy) return;
            if (gm.State != GameState.Overworld || Busy || TrainerNPC.Busy) return;
            if (DialogueUI.Instance != null && DialogueUI.Instance.IsModalActive) return;
            if (StoryDirector.Instance != null && StoryDirector.Instance.IntroRunning) return;

            Vector3 to = CombatUtil.Flat(gm.Hero.transform.position - transform.position);
            float dist = to.magnitude;
            Quaternion want = dist < 5f && dist > 0.1f ? Quaternion.LookRotation(to) : homeRot;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 360f * Time.deltaTime);

            if (dist > TrainerNPC.TalkRadius) return;
            InteractPrompt.Show(transform.position + Vector3.up * 3.1f, "говорить");
            if (gm.HeroInput != null && gm.HeroInput.InteractPressed)
                StartCoroutine(Talk());
        }

        private void UpdateMarker()
        {
            if (marker == null) return;
            markerTimer -= Time.deltaTime;
            if (markerTimer <= 0f)
            {
                markerTimer = 0.25f;
                SetMarker(marker, QuestManager.Instance != null ? QuestManager.Instance.MarkerFor(npcId) : QuestManager.Marker.None);
            }
            if (marker.gameObject.activeSelf)
                marker.transform.localPosition = new Vector3(0f, 3.5f + Mathf.Sin(Time.time * 3f) * 0.12f, 0f);
        }

        /// <summary>Общий вид маркера задания (и у тренеров).</summary>
        public static void SetMarker(TextMesh m, QuestManager.Marker kind)
        {
            if (m == null) return;
            bool on = kind != QuestManager.Marker.None;
            if (m.gameObject.activeSelf != on) m.gameObject.SetActive(on);
            if (!on) return;
            m.text = kind == QuestManager.Marker.Offer ? "!" : "?";
            m.color = kind == QuestManager.Marker.InProgress ? new Color(0.7f, 0.7f, 0.7f) : new Color(1f, 0.85f, 0.25f);
        }

        private IEnumerator Talk()
        {
            owner = this;
            bool spoke = false;
            var qm = QuestManager.Instance;
            if (qm != null) yield return qm.Talk(npcId, displayName, color, voicePitch, s => spoke = s);
            if (!spoke && idleLines != null && idleLines.Length > 0 && DialogueUI.Instance != null)
            {
                var line = idleLines[idleIndex % idleLines.Length];
                idleIndex++;
                yield return DialogueUI.Instance.Say(displayName, color, new[] { line }, voicePitch, s => s?.Replace("{hero}", "Наследник"));
            }
            yield return null; // нажатие, закрывшее реплику, не должно сразу начать новый разговор
            owner = null;
        }

        private void OnDestroy()
        {
            if (owner == this) owner = null;
        }
    }
}
