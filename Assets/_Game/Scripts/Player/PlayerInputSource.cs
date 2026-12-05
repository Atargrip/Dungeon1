using UnityEngine;
using UnityEngine.InputSystem;

namespace DungeonJam
{
    // Источник ввода одного игрока. Каждое устройство = отдельный игрок (локальный кооп).
    // Чтение напрямую с устройства — надёжно и без настройки схем управления.
    public abstract class PlayerInputSource
    {
        public abstract InputDevice Device { get; }
        public abstract string DisplayName { get; }
        public abstract Vector2 Move { get; }
        /// <summary>Направление прицела в мире (XZ). false — прицел не задан (тогда смотрим по движению).</summary>
        public abstract bool TryGetAim(Vector3 origin, out Vector3 dir);
        public abstract bool AttackHeld { get; }
        public abstract bool AbilityPressed { get; }
        public abstract bool DodgePressed { get; }
        public abstract bool InteractPressed { get; }
        public abstract bool InteractHeld { get; }
        public abstract bool UseItemPressed { get; }
        public abstract int SlotDelta { get; }
        public virtual int DirectSlot => -1;
        /// <summary>Быстрое применение слота сумки (как в Elden Ring): D-pad ↑→↓← или 1-4. -1 — не нажато.</summary>
        public virtual int QuickSlot => DirectSlot;
        protected static int Dpad(Gamepad g) =>
            g.dpad.up.wasPressedThisFrame ? 0 : g.dpad.right.wasPressedThisFrame ? 1 : g.dpad.down.wasPressedThisFrame ? 2 : g.dpad.left.wasPressedThisFrame ? 3 : -1;
        public abstract bool ConfirmPressed { get; }
        public abstract bool BackPressed { get; }
        public abstract int MenuHorizontal { get; }
        /// <summary>Переключатель (колода карт в мире, смена слота в подготовке боя): Tab / Y.</summary>
        public virtual bool TogglePressed => false;
        /// <summary>Журнал заданий: J / Select (View).</summary>
        public virtual bool JournalPressed => false;
        /// <summary>Большая карта мира (M / R3).</summary>
        public virtual bool MapPressed => false;
        /// <summary>Сейчас играют геймпадом (для довода прицела).</summary>
        public virtual bool UsingGamepad => false;
        /// <summary>Вертикаль в меню (выбор карты в колоде): -1 вверх, 1 вниз.</summary>
        public virtual int MenuVertical => 0;
        /// <summary>Move задан относительно камеры (люди). ИИ задаёт направление прямо в мире (XZ).</summary>
        public virtual bool CameraRelative => true;
        /// <summary>Управляет человек (ИИ-героям не нужна привязка к партнёру, подсказки кнопок и т.п.).</summary>
        public virtual bool IsHuman => true;

        public bool IsConnected => Device != null && Device.added;
    }

    public class KeyboardMouseInput : PlayerInputSource
    {
        private static Keyboard Kb => Keyboard.current;
        private static Mouse Ms => Mouse.current;

        public override InputDevice Device => Kb;
        public override string DisplayName => "Клавиатура";

        public override Vector2 Move
        {
            get
            {
                var k = Kb;
                if (k == null) return Vector2.zero;
                float x = 0f, y = 0f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) y -= 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) y += 1f;
                return new Vector2(x, y).normalized;
            }
        }

        public override bool TryGetAim(Vector3 origin, out Vector3 dir)
        {
            dir = Vector3.zero;
            var cam = Camera.main;
            var m = Ms;
            if (cam == null || m == null) return false;
            var ray = cam.ScreenPointToRay(m.position.ReadValue());
            var plane = new Plane(Vector3.up, new Vector3(0f, origin.y + 1f, 0f));
            if (!plane.Raycast(ray, out float enter)) return false;
            dir = ray.GetPoint(enter) - origin;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.04f) return false;
            dir.Normalize();
            return true;
        }

        public override bool AttackHeld => Ms != null && Ms.leftButton.isPressed;
        public override bool AbilityPressed => (Ms != null && Ms.rightButton.wasPressedThisFrame) || (Kb != null && Kb.qKey.wasPressedThisFrame);
        public override bool DodgePressed => Kb != null && (Kb.spaceKey.wasPressedThisFrame || Kb.leftShiftKey.wasPressedThisFrame);
        public override bool InteractPressed => Kb != null && Kb.eKey.wasPressedThisFrame;
        public override bool InteractHeld => Kb != null && Kb.eKey.isPressed;
        public override bool UseItemPressed => Kb != null && Kb.fKey.wasPressedThisFrame;

        public override int SlotDelta
        {
            get
            {
                if (Ms == null) return 0;
                float s = Ms.scroll.ReadValue().y;
                return s > 0.1f ? -1 : s < -0.1f ? 1 : 0;
            }
        }

        public override int DirectSlot
        {
            get
            {
                var k = Kb;
                if (k == null) return -1;
                if (k.digit1Key.wasPressedThisFrame) return 0;
                if (k.digit2Key.wasPressedThisFrame) return 1;
                if (k.digit3Key.wasPressedThisFrame) return 2;
                if (k.digit4Key.wasPressedThisFrame) return 3;
                return -1;
            }
        }

        public override bool ConfirmPressed => Kb != null && (Kb.enterKey.wasPressedThisFrame || Kb.spaceKey.wasPressedThisFrame);
        public override bool BackPressed => Kb != null && Kb.escapeKey.wasPressedThisFrame;
        public override bool TogglePressed => Kb != null && Kb.tabKey.wasPressedThisFrame;
        public override bool JournalPressed => Kb != null && Kb.jKey.wasPressedThisFrame;
        public override bool MapPressed => Kb != null && Kb.mKey.wasPressedThisFrame;

        public override int MenuHorizontal
        {
            get
            {
                var k = Kb;
                if (k == null) return 0;
                if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) return -1;
                if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame) return 1;
                return 0;
            }
        }

        public override int MenuVertical
        {
            get
            {
                var k = Kb;
                if (k == null) return 0;
                if (k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame) return -1;
                if (k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame) return 1;
                return 0;
            }
        }
    }

    // Ввод пролога: героем управляет любое устройство (клавиатура+мышь или любой геймпад).
    // Device — последнее активное устройство (по нему подсказки показывают нужные кнопки).
    public class AnyInput : PlayerInputSource
    {
        private readonly KeyboardMouseInput kb = new KeyboardMouseInput();
        private Gamepad pad;
        private bool padActive;
        private int trackedFrame = -1;

        public AnyInput()
        {
            pad = Gamepad.current;
            padActive = pad != null && Mouse.current == null;
        }

        public override bool UsingGamepad { get { Track(); return padActive && pad != null; } }

        private void Track()
        {
            if (trackedFrame == Time.frameCount) return;
            trackedFrame = Time.frameCount;
            foreach (var g in Gamepad.all)
            {
                if (g.leftStick.ReadValue().sqrMagnitude > 0.1f || g.rightStick.ReadValue().sqrMagnitude > 0.1f ||
                    g.buttonSouth.isPressed || g.buttonWest.isPressed || g.buttonNorth.isPressed || g.buttonEast.isPressed ||
                    g.rightTrigger.isPressed || g.leftTrigger.isPressed || g.rightShoulder.isPressed || g.leftShoulder.isPressed)
                {
                    pad = g;
                    padActive = true;
                    return;
                }
            }
            var k = Keyboard.current;
            var m = Mouse.current;
            if ((k != null && k.anyKey.isPressed) || (m != null && (m.delta.ReadValue().sqrMagnitude > 4f || m.leftButton.isPressed || m.rightButton.isPressed)))
                padActive = false;
        }

        private static bool AnyPad(System.Func<Gamepad, bool> f)
        {
            foreach (var g in Gamepad.all) if (f(g)) return true;
            return false;
        }

        public override InputDevice Device { get { Track(); return padActive && pad != null ? pad : (InputDevice)Keyboard.current ?? pad; } }
        public override string DisplayName => "любое устройство";

        public override Vector2 Move
        {
            get
            {
                Vector2 v = kb.Move;
                foreach (var g in Gamepad.all)
                {
                    Vector2 s = g.leftStick.ReadValue();
                    if (s.sqrMagnitude > v.sqrMagnitude) v = s;
                }
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        public override bool TryGetAim(Vector3 origin, out Vector3 dir)
        {
            Track();
            if (padActive && pad != null)
            {
                Vector2 rs = pad.rightStick.ReadValue();
                dir = Vector3.zero;
                if (rs.sqrMagnitude < 0.12f) return false;
                dir = IsoCameraRig.ToWorld(rs).normalized;
                return true;
            }
            return kb.TryGetAim(origin, out dir);
        }

        public override bool AttackHeld => kb.AttackHeld || AnyPad(g => g.rightTrigger.isPressed || g.buttonWest.isPressed);
        public override bool AbilityPressed => kb.AbilityPressed || AnyPad(g => g.rightShoulder.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame);
        public override bool DodgePressed => kb.DodgePressed || AnyPad(g => g.buttonSouth.wasPressedThisFrame || g.leftTrigger.wasPressedThisFrame);
        public override bool InteractPressed => kb.InteractPressed || AnyPad(g => g.buttonEast.wasPressedThisFrame);
        public override bool InteractHeld => kb.InteractHeld || AnyPad(g => g.buttonEast.isPressed);
        public override bool UseItemPressed => kb.UseItemPressed || AnyPad(g => g.leftShoulder.wasPressedThisFrame);
        public override int SlotDelta => kb.SlotDelta;
        public override int QuickSlot
        {
            get
            {
                int k = kb.DirectSlot;
                if (k >= 0) return k;
                foreach (var g in Gamepad.all) { int d = Dpad(g); if (d >= 0) return d; }
                return -1;
            }
        }
        public override bool ConfirmPressed => kb.ConfirmPressed || AnyPad(g => g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame);
        public override bool BackPressed => kb.BackPressed || AnyPad(g => g.buttonEast.wasPressedThisFrame);
        public override bool TogglePressed => kb.TogglePressed || AnyPad(g => g.buttonNorth.wasPressedThisFrame);
        public override bool JournalPressed => kb.JournalPressed || AnyPad(g => g.selectButton.wasPressedThisFrame);
        public override bool MapPressed => kb.MapPressed || AnyPad(g => g.rightStickButton.wasPressedThisFrame);
        public override int MenuHorizontal
        {
            get
            {
                int k = kb.MenuHorizontal;
                if (k != 0) return k;
                foreach (var g in Gamepad.all)
                {
                    if (g.dpad.left.wasPressedThisFrame || g.leftStick.left.wasPressedThisFrame) return -1;
                    if (g.dpad.right.wasPressedThisFrame || g.leftStick.right.wasPressedThisFrame) return 1;
                }
                return 0;
            }
        }

        public override int MenuVertical
        {
            get
            {
                int k = kb.MenuVertical;
                if (k != 0) return k;
                foreach (var g in Gamepad.all)
                {
                    if (g.dpad.up.wasPressedThisFrame || g.leftStick.up.wasPressedThisFrame) return -1;
                    if (g.dpad.down.wasPressedThisFrame || g.leftStick.down.wasPressedThisFrame) return 1;
                }
                return 0;
            }
        }
    }

    public class GamepadInput : PlayerInputSource
    {
        private readonly Gamepad pad;
        public GamepadInput(Gamepad pad) { this.pad = pad; }

        public override InputDevice Device => pad;
        public override string DisplayName => "Геймпад";
        public override Vector2 Move => pad.leftStick.ReadValue();

        public override bool TryGetAim(Vector3 origin, out Vector3 dir)
        {
            Vector2 rs = pad.rightStick.ReadValue();
            dir = Vector3.zero;
            if (rs.sqrMagnitude < 0.12f) return false;
            dir = IsoCameraRig.ToWorld(rs).normalized;
            return true;
        }

        public override bool AttackHeld => pad.rightTrigger.isPressed || pad.buttonWest.isPressed;
        public override bool AbilityPressed => pad.rightShoulder.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame;
        public override bool DodgePressed => pad.buttonSouth.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame;
        public override bool InteractPressed => pad.buttonEast.wasPressedThisFrame;
        public override bool InteractHeld => pad.buttonEast.isPressed;
        public override bool UseItemPressed => pad.leftShoulder.wasPressedThisFrame;
        public override int SlotDelta => 0; // D-pad занят быстрыми слотами
        public override int QuickSlot => Dpad(pad);
        public override bool ConfirmPressed => pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
        public override bool BackPressed => pad.buttonEast.wasPressedThisFrame;
        public override bool TogglePressed => pad.buttonNorth.wasPressedThisFrame;
        public override bool JournalPressed => pad.selectButton.wasPressedThisFrame;
        public override bool MapPressed => pad.rightStickButton.wasPressedThisFrame;
        public override bool UsingGamepad => true;

        public override int MenuHorizontal
        {
            get
            {
                if (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame) return -1;
                if (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame) return 1;
                return 0;
            }
        }

        public override int MenuVertical
        {
            get
            {
                if (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame) return -1;
                if (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame) return 1;
                return 0;
            }
        }
    }
}
