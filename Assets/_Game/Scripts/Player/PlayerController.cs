using UnityEngine;

namespace DungeonJam
{
    // Движение, рывок, прицел, воскрешение и ввод инвентаря одного игрока.
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Ссылки (заполняет билдер)")]
        public Transform visual;
        public Renderer bodyRenderer;
        public Renderer ringRenderer;
        [Tooltip("Точка в руке, куда ставится модель оружия")]
        public Transform weaponAnchor;
        [Tooltip("Куб-плейсхолдер оружия (скрывается, если у оружия есть своя модель)")]
        public Renderer weaponRenderer;

        [Header("Движение")]
        public float gravity = -30f;
        public float dodgeSpeed = 17f;
        public float dodgeDuration = 0.18f;
        public float dodgeCooldown = 0.8f;

        [Header("Воскрешение")]
        public float reviveTime = 2f;
        public float reviveRadius = 2.4f;

        public int PlayerIndex { get; private set; }
        public PlayerInputSource Input { get; private set; }
        public ClassDefinition ClassDef { get; private set; }
        public Health Health { get; private set; }
        public PlayerCombat Combat { get; private set; }
        public Inventory Inventory { get; private set; }
        public PlayerStats Stats { get; private set; }
        public Equipment Equipment { get; private set; }
        public PlayerProgression Progression { get; private set; }
        public Color IndexColor { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public bool IsDowned => Health != null && Health.IsDead;
        public bool IsDashing => dashTimer > 0f;
        /// <summary>Ввод отключён (катсцена Раскола).</summary>
        public bool InputLocked { get; set; }
        public float ReviveProgress => Mathf.Clamp01(reviveProgress / reviveTime);
        public float SpeedMultiplier => speedBuffTimer > 0f ? speedBuffMultiplier : 1f;

        private CharacterController cc;
        private float verticalVelocity, dashTimer, dashCooldownTimer, dashSpeed, reviveProgress;
        private float speedBuffTimer, speedBuffMultiplier = 1f;
        private Vector3 dashDir;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            Health = GetComponent<Health>();
            Combat = GetComponent<PlayerCombat>();
            Inventory = GetComponent<Inventory>();
            Stats = GetComponent<PlayerStats>();
            Equipment = GetComponent<Equipment>();
            Progression = GetComponent<PlayerProgression>();
        }

        public void Init(int index, PlayerInputSource input, ClassDefinition def, Color indexColor)
        {
            PlayerIndex = index;
            Input = input;
            ClassDef = def;
            IndexColor = indexColor;
            name = $"Player{index + 1}_{def.displayName}";

            Health.team = Team.Player;

            if (def.modelPrefab != null && visual != null)
            {
                var model = Instantiate(def.modelPrefab, visual, false);
                if (bodyRenderer) bodyRenderer.enabled = false;
                // Оружие — в правую руку модели, чтобы двигалось вместе с ней.
                var hand = FindDeep(model.transform, "HandR");
                if (hand != null && weaponAnchor != null)
                {
                    weaponAnchor.SetParent(hand, false);
                    weaponAnchor.localPosition = Vector3.zero;
                    weaponAnchor.localRotation = Quaternion.identity;
                }
                Anim = model.GetComponent<BlockyAnimator>();
            }
            else if (bodyRenderer) bodyRenderer.material.color = def.color;

            if (ringRenderer)
            {
                ringRenderer.material.color = indexColor;
                ringRenderer.material.SetColor("_EmissionColor", indexColor * 0.6f);
            }

            Health.CacheRenderers();
            Health.Died += OnDied;
            Health.Damaged += _ => Juice.Shake(0.22f, 0.15f);
            if (Combat) Combat.Init(this, def);
            if (Stats) Stats.Init();
            else Health.SetMax(def.maxHealth, true);
        }

        /// <summary>Процедурная анимация модели класса (может отсутствовать).</summary>
        public BlockyAnimator Anim { get; private set; }

        private static Transform FindDeep(Transform root, string boneName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == boneName) return t;
            return null;
        }

        public void Teleport(Vector3 pos)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            verticalVelocity = 0f;
            dashTimer = 0f;
        }

        public void Dash(Vector3 dir, float speed, float duration)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Facing;
            dashDir = dir.normalized;
            dashSpeed = speed;
            dashTimer = duration;
        }

        public void AddSpeedBuff(float multiplier, float duration)
        {
            speedBuffMultiplier = Mathf.Max(1f, multiplier);
            speedBuffTimer = duration;
        }

        private void OnDied()
        {
            reviveProgress = 0f;
            dashTimer = 0f;
            Health.Invulnerable = false;

            // Дар «Второе дыхание»: раз за этаж встаём сами.
            if (Stats != null && Stats.TryUseSecondWind())
            {
                Health.Revive(0.3f);
                AudioManager.PlayAt(SoundId.Revive, transform.position);
                DamageNumbers.Spawn(transform.position + Vector3.up * 2.8f, "ВТОРОЕ ДЫХАНИЕ", new Color(0.5f, 1f, 0.7f), 1.3f);
                VFX.Ring(transform.position, 3f, new Color(0.6f, 3f, 1f), 0.5f);
                return;
            }
            AudioManager.PlayAt(SoundId.PlayerDown, transform.position);
            if (GameManager.Instance != null) GameManager.Instance.OnPlayerDowned(this);
        }

        private void Update()
        {
            if (Input == null) return;
            float dt = Time.deltaTime;
            var gm = GameManager.Instance;
            bool playing = gm != null && gm.State == GameState.Playing;
            Vector3 velocity = Vector3.zero;

            if (playing && !IsDowned && !InputLocked)
            {
                if (dashCooldownTimer > 0f) dashCooldownTimer -= dt;
                if (speedBuffTimer > 0f) speedBuffTimer -= dt;

                Vector3 move = IsoCameraRig.ToWorld(Input.Move);
                if (move.sqrMagnitude > 1f) move.Normalize();

                if (Input.TryGetAim(transform.position, out var aim)) Facing = aim;
                else if (move.sqrMagnitude > 0.04f) Facing = move.normalized;

                if (Input.DodgePressed && dashCooldownTimer <= 0f && dashTimer <= 0f)
                {
                    Dash(move.sqrMagnitude > 0.04f ? move : Facing, dodgeSpeed, dodgeDuration);
                    dashCooldownTimer = dodgeCooldown;
                    AudioManager.PlayAt(SoundId.Dash, transform.position);
                    if (Combat != null) Combat.OnDodge(dodgeDuration);
                }

                if (dashTimer > 0f)
                {
                    dashTimer -= dt;
                    velocity = dashDir * dashSpeed;
                }
                else
                {
                    float slow = Combat != null ? Combat.MoveSlowFactor : 1f;
                    float baseSpeed = Stats != null ? Stats.MoveSpeed : ClassDef.moveSpeed;
                    velocity = move * baseSpeed * SpeedMultiplier * slow;
                }
                Health.Invulnerable = dashTimer > 0f;

                velocity = ApplyTether(gm, velocity, dt);
                HandleInventoryInput();
            }
            else if (playing && IsDowned)
            {
                UpdateRevive(gm, dt);
            }

            verticalVelocity = cc.isGrounded ? -2f : verticalVelocity + gravity * dt;
            velocity.y = verticalVelocity;
            if (cc.enabled) cc.Move(velocity * dt);
            UpdateVisual();
        }

        // Не даём игрокам в коопе разбежаться за пределы экрана.
        private Vector3 ApplyTether(GameManager gm, Vector3 v, float dt)
        {
            if (!gm.TryGetPlayersCenter(this, out var center)) return v;
            Vector3 to = transform.position + v * dt - center;
            to.y = 0f;
            if (to.magnitude > gm.maxPlayerSpread)
            {
                Vector3 n = to.normalized;
                float outward = Vector3.Dot(v, n);
                if (outward > 0f) v -= n * outward;
            }
            return v;
        }

        private void UpdateRevive(GameManager gm, float dt)
        {
            bool helped = false;
            foreach (var p in gm.Players)
            {
                if (p == this || p.IsDowned || p.Input == null || !p.Input.InteractHeld) continue;
                if ((p.transform.position - transform.position).sqrMagnitude < reviveRadius * reviveRadius)
                {
                    helped = true;
                    break;
                }
            }
            reviveProgress = helped ? reviveProgress + dt : Mathf.Max(0f, reviveProgress - dt * 0.5f);
            if (reviveProgress >= reviveTime)
            {
                reviveProgress = 0f;
                Health.Revive(0.5f);
                AudioManager.PlayAt(SoundId.Revive, transform.position);
                DamageNumbers.Spawn(transform.position + Vector3.up * 2.5f, "ВОСКРЕШЁН", new Color(0.4f, 1f, 0.5f), 1.2f);
            }
        }

        private void HandleInventoryInput()
        {
            if (Inventory == null) return;
            int direct = Input.DirectSlot;
            if (direct >= 0) Inventory.Select(direct);
            int delta = Input.SlotDelta;
            if (delta != 0) Inventory.Select(Inventory.Selected + delta);
            if (Input.UseItemPressed) Inventory.UseSelected();
        }

        private void UpdateVisual()
        {
            if (visual == null) return;
            Quaternion look = Quaternion.LookRotation(Facing, Vector3.up);
            if (IsDowned)
            {
                visual.rotation = look * Quaternion.Euler(90f, 0f, 0f);
                visual.localPosition = new Vector3(0f, 0.45f, 0f);
            }
            else
            {
                visual.rotation = Quaternion.Slerp(visual.rotation, look, 1f - Mathf.Exp(-25f * Time.deltaTime));
                visual.localPosition = Vector3.zero;
            }
        }
    }
}
