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
        public bool StowPressed;      // put the staff away on his back / take it out again (R / d-pad down)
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

        /// <summary>Which face-button lettering the connected pad uses. The game binds buttons by position
        /// (bottom = jump, right = roll, left = attack, top = talk), so only the names on screen change.</summary>
        public enum PadStyle { Xbox, Nintendo, PlayStation }

        /// <summary>The lettering of the gamepad in use: Switch Pro (and the many Bluetooth pads that report
        /// as one) -> Nintendo; DualShock / DualSense -> PlayStation; anything else (XInput) -> Xbox.</summary>
        public static PadStyle Style
        {
            get
            {
                // The player can pick the lettering in Settings (for pads that connect in Xbox mode, say).
                if (GameSettings.PadLayout == 1) return PadStyle.Nintendo;
                if (GameSettings.PadLayout == 2) return PadStyle.Xbox;
                if (GameSettings.PadLayout == 3) return PadStyle.PlayStation;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
                var pad = Gamepad.current;
                if (pad is UnityEngine.InputSystem.Switch.SwitchProControllerHID) return PadStyle.Nintendo;
                if (pad is UnityEngine.InputSystem.DualShock.DualShockGamepad) return PadStyle.PlayStation;
                if (pad != null)
                {
                    string n = (pad.description.product + " " + pad.description.manufacturer).ToLowerInvariant();
                    if (n.Contains("pro controller") || n.Contains("nintendo") || n.Contains("switch")) return PadStyle.Nintendo;
                    if (n.Contains("dualshock") || n.Contains("dualsense") || n.Contains("wireless controller")) return PadStyle.PlayStation;
                }
#endif
                return PadStyle.Xbox;
            }
        }

        // Face buttons by position, named the way the pad in hand prints them.
        public static string PadSouth => Style == PadStyle.Nintendo ? "B" : Style == PadStyle.PlayStation ? "Cross" : "A";
        public static string PadEast => Style == PadStyle.Nintendo ? "A" : Style == PadStyle.PlayStation ? "Circle" : "B";
        public static string PadWest => Style == PadStyle.Nintendo ? "Y" : Style == PadStyle.PlayStation ? "Square" : "X";
        public static string PadNorth => Style == PadStyle.Nintendo ? "X" : Style == PadStyle.PlayStation ? "Triangle" : "Y";
        public static string PadLeftBumper => Style == PadStyle.Nintendo ? "L" : Style == PadStyle.PlayStation ? "L1" : "LB";
        public static string PadLeftTrigger => Style == PadStyle.Nintendo ? "ZL" : Style == PadStyle.PlayStation ? "L2" : "LT";
        public static string PadRightTrigger => Style == PadStyle.Nintendo ? "ZR" : Style == PadStyle.PlayStation ? "R2" : "RT";
        public static string PadRightBumper => Style == PadStyle.Nintendo ? "R" : Style == PadStyle.PlayStation ? "R1" : "RB";
        public static string PadView => Style == PadStyle.Nintendo ? "-" : Style == PadStyle.PlayStation ? "Share" : "View";

#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        /// <summary>The attack / talk buttons. Xbox and PlayStation: left = attack, top = talk. Nintendo-lettered
        /// pads (Switch Pro and lookalikes): Y (left) = talk, X (top) = attack, as printed on those pads.</summary>
        public static UnityEngine.InputSystem.Controls.ButtonControl AttackButton(Gamepad pad) =>
            Style == PadStyle.Nintendo ? pad.buttonNorth : pad.buttonWest;
        public static UnityEngine.InputSystem.Controls.ButtonControl TalkButton(Gamepad pad) =>
            Style == PadStyle.Nintendo ? pad.buttonWest : pad.buttonNorth;
#endif

        // Button names for on-screen prompts, following the device last used.
        public static string InteractKey => LastUsedGamepad ? (Style == PadStyle.Nintendo ? PadWest : PadNorth) : "E";
        public static string AttackKey => LastUsedGamepad ? (Style == PadStyle.Nintendo ? PadNorth : PadWest) : "Click";
        public static string JumpKey => LastUsedGamepad ? PadSouth : "Space";
        public static string SailKey => LastUsedGamepad ? PadSouth : "Space";
        public static string HopKey => LastUsedGamepad ? PadEast : "Shift";
        public static string HelixKey => LastUsedGamepad ? PadLeftBumper : "Q";
        public static string LockOnKey => LastUsedGamepad ? PadLeftTrigger : "Right mouse";
        public static string DiveKey => LastUsedGamepad ? PadEast : "Shift";
        public static string StowKey => LastUsedGamepad ? "D-pad down" : "R";
        /// <summary>Menu confirm / back on the pad (Nintendo: A / B on the right / bottom; others bottom / right).</summary>
        public static string MenuConfirmKey => Style == PadStyle.Nintendo ? "A" : PadSouth;
        public static string MenuBackKey => Style == PadStyle.Nintendo ? "B" : PadEast;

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
                f.StowPressed = kb.rKey.wasPressedThisFrame;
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
                    f.AttackPressed |= AttackButton(pad).wasPressedThisFrame;
                    f.InteractPressed |= TalkButton(pad).wasPressedThisFrame;
                    f.SailTogglePressed |= pad.buttonSouth.wasPressedThisFrame;
                    f.BoatHopPressed |= pad.buttonEast.wasPressedThisFrame;
                }
                f.LockOnHeld |= pad.leftTrigger.ReadValue() > 0.4f;
                f.HelpPressed |= pad.selectButton.wasPressedThisFrame;
                f.PausePressed |= pad.startButton.wasPressedThisFrame;
                f.StowPressed |= pad.dpad.down.wasPressedThisFrame;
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
            f.StowPressed = Input.GetKeyDown(KeyCode.R);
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
