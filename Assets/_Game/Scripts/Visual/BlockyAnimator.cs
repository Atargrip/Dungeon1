using UnityEngine;

namespace DungeonJam
{
    // Процедурная анимация блочного персонажа: ходьба по фактической скорости, дыхание, замах (телеграф),
    // удар, выстрел, каст, реакция на урон, развевающийся плащ. Кости ищутся по именам:
    // Hips, Torso, Head, ArmL, ArmR, LegL, LegR, Cape (любой может отсутствовать).
    public class BlockyAnimator : MonoBehaviour
    {
        public enum Style { Melee, Bow, Cast, Slam }

        [Tooltip("Чем атакует персонаж по умолчанию (определяет позу замаха и удара)")]
        public Style style = Style.Melee;
        public float walkSwing = 38f;
        [Tooltip("Скорость, при которой шаг считается полным")]
        public float fullSpeed = 5f;
        public float strideLength = 1.4f;

        /// <summary>Поза лазания по лестнице, 0..1 (руки тянутся вверх, ноги шагают по перекладинам).</summary>
        public float Climb { get; set; }

        [Tooltip("Анимировать по реальному времени (портреты в диалогах, когда игра на паузе)")]
        public bool unscaledTime;
        /// <summary>0..1 — персонаж говорит: кивает головой, жестикулирует (портрет в диалоге).</summary>
        public float Talk { get; set; }
        private float talkK;

        private Transform hips, torso, head, armL, armR, legL, legR, cape;
        private Quaternion rArmL, rArmR, rLegL, rLegR, rTorso, rHead, rCape;
        private Vector3 hipsPos;
        private Vector3 lastPos;
        private float speed, phase, time, climbPhase;
        private float actionT = 1f, actionDur = 0.3f, windup, hitT = 1f;
        private Style actionStyle;

        private void Awake()
        {
            hips = Find("Hips"); torso = Find("Torso"); head = Find("Head");
            armL = Find("ArmL"); armR = Find("ArmR"); legL = Find("LegL"); legR = Find("LegR"); cape = Find("Cape");
            if (hips) hipsPos = hips.localPosition;
            rArmL = Rest(armL); rArmR = Rest(armR); rLegL = Rest(legL); rLegR = Rest(legR);
            rTorso = Rest(torso); rHead = Rest(head); rCape = Rest(cape);
            lastPos = transform.position;
            time = Random.value * 10f;
        }

        private void Start()
        {
            var h = GetComponentInParent<Health>();
            if (h != null) h.Damaged += _ => Hit();
        }

        private static Quaternion Rest(Transform t) => t != null ? t.localRotation : Quaternion.identity;

        private Transform Find(string boneName)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == boneName) return t;
            return null;
        }

        /// <summary>Удар / выстрел / каст в стиле персонажа (или указанном).</summary>
        public void Attack(float duration = 0.32f) => Attack(style, duration);

        public void Attack(Style s, float duration = 0.32f)
        {
            actionStyle = s;
            actionDur = Mathf.Max(0.08f, duration);
            actionT = 0f;
            windup = 0f;
        }

        /// <summary>Замах перед ударом, 0..1 (телеграф врага).</summary>
        public void SetWindup(float k) => windup = Mathf.Clamp01(k);

        public void Hit() => hitT = 0f;

        private static float Ease(float t) => t * t * (3f - 2f * t);

        private void LateUpdate()
        {
            float dt = unscaledTime ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : Time.deltaTime;
            if (dt <= 0f) return;
            time += dt;

            Vector3 p = transform.position;
            Vector3 d = p - lastPos;
            float vy = Mathf.Abs(d.y) / dt;
            d.y = 0f;
            lastPos = p;
            float inst = d.magnitude / dt;
            if (inst > 25f) inst = 0f; // телепорт
            speed = Mathf.Lerp(speed, inst, 1f - Mathf.Exp(-12f * dt));
            float move = Mathf.Clamp01(speed / fullSpeed);
            phase += speed * dt * (Mathf.PI / Mathf.Max(0.3f, strideLength * 0.5f));
            float sw = Mathf.Sin(phase) * walkSwing * move;
            float idle = 1f - move;

            // Базовые позы рук: оружие немного поднято.
            float armRX = sw * 0.7f, armLX = -sw * 0.7f, armRY = 0f, armLY = 0f, armRZ = 0f, armLZ = 0f;
            float torsoX = 0f, torsoY = 0f;
            switch (style)
            {
                case Style.Melee: armRX += -18f; break;
                case Style.Bow: armRX = armRX * 0.4f - 45f; break;
                case Style.Cast: armRX = armRX * 0.5f - 30f; break;
            }

            // Замах (телеграф): рука уходит назад-вверх.
            if (windup > 0f)
            {
                float k = Ease(windup);
                switch (style)
                {
                    case Style.Melee: armRX = Mathf.Lerp(armRX, -155f, k); torsoY = 22f * k; break;
                    case Style.Bow: armRX = Mathf.Lerp(armRX, -90f, k); armLX = Mathf.Lerp(armLX, -85f, k); armLY = -35f * k; torsoY = -15f * k; break;
                    case Style.Cast: armRX = Mathf.Lerp(armRX, -170f, k); armLX = Mathf.Lerp(armLX, -60f, k); break;
                    case Style.Slam: armRX = Mathf.Lerp(armRX, -165f, k); armLX = Mathf.Lerp(armLX, -165f, k); torsoX = -12f * k; break;
                }
            }

            // Действие.
            if (actionT < 1f)
            {
                actionT += dt / actionDur;
                float t = Mathf.Clamp01(actionT);
                switch (actionStyle)
                {
                    case Style.Melee:
                        if (t < 0.3f) { float k = Ease(t / 0.3f); armRX = Mathf.Lerp(armRX, -160f, k); torsoY = 25f * k; }
                        else { float k = Ease((t - 0.3f) / 0.7f); armRX = Mathf.Lerp(-160f, -15f, k); torsoY = Mathf.Lerp(25f, -28f, k); armRZ = -10f * (1f - k); }
                        break;
                    case Style.Bow:
                    {
                        float hold = t < 0.75f ? 1f : 1f - Ease((t - 0.75f) / 0.25f);
                        armRX = Mathf.Lerp(armRX, -90f, hold);
                        armLX = Mathf.Lerp(armLX, -88f, hold);
                        armLY = -35f * hold;
                        torsoY = -18f * hold;
                        torsoX = t > 0.55f && t < 0.75f ? -6f : 0f; // отдача
                        break;
                    }
                    case Style.Cast:
                        if (t < 0.4f) { float k = Ease(t / 0.4f); armRX = Mathf.Lerp(armRX, -175f, k); armLX = Mathf.Lerp(armLX, -50f, k); }
                        else { float k = Ease((t - 0.4f) / 0.6f); armRX = Mathf.Lerp(-175f, -75f, k); armLX = Mathf.Lerp(-50f, -20f, k); torsoX = 8f * (1f - k); }
                        break;
                    case Style.Slam:
                        if (t < 0.35f) { float k = Ease(t / 0.35f); armRX = armLX = Mathf.Lerp(armRX, -165f, k); torsoX = -12f * k; }
                        else { float k = Ease((t - 0.35f) / 0.65f); armRX = armLX = Mathf.Lerp(-165f, -25f, k); torsoX = Mathf.Lerp(-12f, 22f, Mathf.Min(1f, k * 1.5f)) * (1f - k * 0.6f); }
                        break;
                }
            }

            // Лестница: руки поочерёдно перехватывают тетивы, ноги переступают — в такт подъёму.
            float legSw = sw;
            if (Climb > 0f)
            {
                climbPhase += Mathf.Min(vy, 6f) * dt * (Mathf.PI / 0.34f);
                float c = Mathf.Sin(climbPhase), k = Climb;
                armRX = Mathf.Lerp(armRX, -150f + 28f * c, k);
                armLX = Mathf.Lerp(armLX, -150f - 28f * c, k);
                armRZ = Mathf.Lerp(armRZ, -8f, k);
                armLZ = Mathf.Lerp(armLZ, 8f, k);
                legSw = Mathf.Lerp(sw, 40f * c, k);
                torsoX = Mathf.Lerp(torsoX, 6f, k);
            }

            // Реакция на урон — отклон назад.
            if (hitT < 1f)
            {
                hitT += dt / 0.22f;
                torsoX -= 14f * (1f - Ease(Mathf.Clamp01(hitT)));
            }

            float breathe = Mathf.Sin(time * 2.2f) * idle;

            // Речь: кивки головой и жест свободной рукой.
            talkK = Mathf.MoveTowards(talkK, Mathf.Clamp01(Talk), dt * 4f);
            float headNod = 0f, headTurn = 0f;
            if (talkK > 0f)
            {
                headNod = (Mathf.Sin(time * 9.3f) * 4f + Mathf.Sin(time * 5.1f) * 3f) * talkK;
                headTurn = Mathf.Sin(time * 1.9f) * 6f * talkK;
                armLX += (-22f + Mathf.Sin(time * 3.7f) * 10f) * talkK;
                armLZ += 6f * talkK;
                torsoY += Mathf.Sin(time * 1.3f) * 4f * talkK;
            }
            if (legL) legL.localRotation = rLegL * Quaternion.Euler(Climb > 0f ? Mathf.Min(0f, -legSw) - 10f : sw, 0f, 0f);
            if (legR) legR.localRotation = rLegR * Quaternion.Euler(Climb > 0f ? Mathf.Min(0f, legSw) - 10f : -sw, 0f, 0f);
            if (armL) armL.localRotation = rArmL * Quaternion.Euler(armLX + breathe * 2f, armLY, armLZ + 3f * idle);
            if (armR) armR.localRotation = rArmR * Quaternion.Euler(armRX + breathe * 2f, armRY, armRZ - 3f * idle);
            if (torso) torso.localRotation = rTorso * Quaternion.Euler(torsoX + 4f * move, torsoY, Mathf.Sin(phase) * 2.5f * move);
            if (head) head.localRotation = rHead * Quaternion.Euler(-torsoX * 0.4f + breathe * 1.5f + headNod, -torsoY * 0.5f + headTurn, 0f);
            if (hips) hips.localPosition = hipsPos + Vector3.up * (Mathf.Abs(Mathf.Cos(phase)) * 0.06f * move + breathe * 0.012f);
            if (cape) cape.localRotation = rCape * Quaternion.Euler(8f + 32f * move + Mathf.Sin(time * 3.1f) * 3f + Mathf.Abs(sw) * 0.15f, 0f, Mathf.Sin(time * 1.7f) * 2f);
        }
    }
}
