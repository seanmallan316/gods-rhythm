using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>One frame of player input, device-independent.</summary>
    public struct InputFrame
    {
        public Vector2 Move;          // left stick / WASD, magnitude 0..1
        public Vector2 Look;          // degrees this frame (mouse or right stick)
        public bool JumpPressed, JumpHeld;
        public bool RollPressed;
        public bool AttackPressed;
        public bool LockOnHeld;
        public bool HelixHeld;        // hold to bring out the Helix keyboard
        public bool NoteA, NoteT, NoteC, NoteG; // pressed this frame while the Helix is out
        public bool InteractPressed;  // talk, board/leave boat, read signs (E / gamepad Y = north button)
        public bool SailTogglePressed;
        public bool BoatHopPressed;
        public bool HelpPressed;
        public bool PausePressed;
        public bool UsingGamepad;
    }

    /// <summary>
    /// Reads keyboard, mouse and gamepad. Uses the Input System package when it is the
    /// active input backend, otherwise the legacy Input Manager, so the project works with
    /// either "Active Input Handling" setting.
    /// </summary>
    public static class GameInput
    {
        public static float MouseSensitivity = 0.12f;   // degrees per pixel
        public static float StickLookSpeed = 160f;      // degrees per second at full tilt
        public static bool InvertY = false;

        private static int _lastFrame = -1;
        private static InputFrame _cached;

        /// <summary>Input for the current frame (cached so every system sees the same presses).</summary>
        public static InputFrame Current
        {
            get
            {
                if (Time.frameCount != _lastFrame)
                {
                    _lastFrame = Time.frameCount;
                    _cached = Read();
                }
                return _cached;
            }
        }

        public static bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>
        /// True when the last button or stick the player touched was on a gamepad (false after any key,
        /// mouse click or mouse movement). Prompts use it to show the right glyph.
        /// </summary>
        public static bool LastUsedGamepad { get; private set; }

        // Button names for on-screen prompts, following the device last used.
        public static string InteractKey => LastUsedGamepad ? "Y" : "E";
        public static string AttackKey => LastUsedGamepad ? "X" : "Click";
        public static string JumpKey => LastUsedGamepad ? "A" : "Space";
        public static string SailKey => LastUsedGamepad ? "A" : "Space";
        public static string HopKey => LastUsedGamepad ? "B" : "Shift";
        public static string HelixKey => LastUsedGamepad ? "LB" : "Q";
        public static string LockOnKey => LastUsedGamepad ? "LT" : "Right mouse";

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private static InputFrame Read()
        {
            var f = new InputFrame();
            float dt = Time.unscaledDeltaTime;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            Vector2 move = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                // Walk modifier: hold Left Alt to move at half tilt (keyboards have no analog).
                if (kb.leftAltKey.isPressed) move *= 0.55f;
            }
            if (move.sqrMagnitude > 1f) move.Normalize();

            bool helix = false;
            if (kb != null)
            {
                helix = kb.qKey.isPressed;
                f.JumpPressed = kb.spaceKey.wasPressedThisFrame;
                f.JumpHeld = kb.spaceKey.isPressed;
                f.RollPressed = kb.leftShiftKey.wasPressedThisFrame;
                f.InteractPressed = kb.eKey.wasPressedThisFrame;
                f.SailTogglePressed = kb.spaceKey.wasPressedThisFrame;
                f.BoatHopPressed = kb.leftShiftKey.wasPressedThisFrame;
                f.HelpPressed = kb.f1Key.wasPressedThisFrame;
                f.PausePressed = kb.escapeKey.wasPressedThisFrame;
                f.NoteA = kb.digit1Key.wasPressedThisFrame || kb.jKey.wasPressedThisFrame;
                f.NoteT = kb.digit2Key.wasPressedThisFrame || kb.kKey.wasPressedThisFrame;
                f.NoteC = kb.digit3Key.wasPressedThisFrame || kb.lKey.wasPressedThisFrame;
                f.NoteG = kb.digit4Key.wasPressedThisFrame || kb.semicolonKey.wasPressedThisFrame;
            }
            if (mouse != null)
            {
                f.AttackPressed = mouse.leftButton.wasPressedThisFrame;
                f.LockOnHeld = mouse.rightButton.isPressed;
                if (CursorLocked)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    f.Look = new Vector2(d.x, InvertY ? d.y : -d.y) * MouseSensitivity;
                }
            }
            if (pad != null)
            {
                Vector2 ls = pad.leftStick.ReadValue();
                if (ls.sqrMagnitude > move.sqrMagnitude) { move = ls; f.UsingGamepad = true; }
                Vector2 rs = pad.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.01f)
                {
                    f.Look += new Vector2(rs.x, InvertY ? rs.y : -rs.y) * (StickLookSpeed * dt);
                    f.UsingGamepad = true;
                }
                bool padHelix = pad.leftShoulder.isPressed;
                helix |= padHelix;
                if (padHelix)
                {
                    // While the Helix is out, the face buttons play notes instead of actions.
                    f.NoteA |= pad.buttonSouth.wasPressedThisFrame;
                    f.NoteT |= pad.buttonEast.wasPressedThisFrame;
                    f.NoteC |= pad.buttonWest.wasPressedThisFrame;
                    f.NoteG |= pad.buttonNorth.wasPressedThisFrame;
                }
                else
                {
                    f.JumpPressed |= pad.buttonSouth.wasPressedThisFrame;
                    f.JumpHeld |= pad.buttonSouth.isPressed;
                    f.RollPressed |= pad.buttonEast.wasPressedThisFrame;
                    f.AttackPressed |= pad.buttonWest.wasPressedThisFrame;
                    f.InteractPressed |= pad.buttonNorth.wasPressedThisFrame;
                    f.SailTogglePressed |= pad.buttonSouth.wasPressedThisFrame;
                    f.BoatHopPressed |= pad.buttonEast.wasPressedThisFrame;
                }
                f.LockOnHeld |= pad.leftTrigger.ReadValue() > 0.4f;
                f.HelpPressed |= pad.selectButton.wasPressedThisFrame;
                f.PausePressed |= pad.startButton.wasPressedThisFrame;
            }
            f.Move = move;
            f.HelixHeld = helix;

            // Which device did the player touch last? (Only changes on real activity, so an idle pad
            // doesn't flip the prompts back and forth.)
            bool kbActive = (kb != null && kb.anyKey.wasPressedThisFrame) ||
                            (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                                               mouse.delta.ReadValue().sqrMagnitude > 4f));
            bool padActive = pad != null &&
                             (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                              pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                              pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
                              pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
                              pad.leftTrigger.ReadValue() > 0.4f || pad.rightTrigger.ReadValue() > 0.4f ||
                              pad.leftStick.ReadValue().sqrMagnitude > 0.09f || pad.rightStick.ReadValue().sqrMagnitude > 0.09f);
            if (padActive) LastUsedGamepad = true;
            else if (kbActive) LastUsedGamepad = false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            Vector2 move = Vector2.zero;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;
            if (Input.GetKey(KeyCode.LeftAlt)) move *= 0.55f;
            if (move.sqrMagnitude > 1f) move.Normalize();
            f.Move = move;
            f.JumpPressed = Input.GetKeyDown(KeyCode.Space);
            f.JumpHeld = Input.GetKey(KeyCode.Space);
            f.RollPressed = Input.GetKeyDown(KeyCode.LeftShift);
            f.AttackPressed = Input.GetMouseButtonDown(0);
            f.LockOnHeld = Input.GetMouseButton(1);
            f.HelixHeld = Input.GetKey(KeyCode.Q);
            f.NoteA = Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.J);
            f.NoteT = Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.K);
            f.NoteC = Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.L);
            f.NoteG = Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Semicolon);
            f.InteractPressed = Input.GetKeyDown(KeyCode.E);
            f.SailTogglePressed = Input.GetKeyDown(KeyCode.Space);
            f.BoatHopPressed = Input.GetKeyDown(KeyCode.LeftShift);
            f.HelpPressed = Input.GetKeyDown(KeyCode.F1);
            f.PausePressed = Input.GetKeyDown(KeyCode.Escape);
            if (CursorLocked)
                f.Look = new Vector2(Input.GetAxisRaw("Mouse X"), (InvertY ? 1f : -1f) * Input.GetAxisRaw("Mouse Y")) * (MouseSensitivity * 20f);
#endif
            return f;
        }

        /// <summary>True on the frame the player clicks into the game window (used to capture the mouse).</summary>
        public static bool ClickedThisFrame()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButtonDown(0);
#else
            return false;
#endif
        }
    }
}
