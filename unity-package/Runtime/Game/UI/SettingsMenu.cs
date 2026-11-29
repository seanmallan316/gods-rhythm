using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// The options page, shared by the pause menu and the title screen: volumes, look sensitivity,
    /// invert Y, quality preset, V-sync and the FPS counter. Changes apply at once and are saved by
    /// <see cref="GameSettings"/> when the page is left.
    /// </summary>
    public static class SettingsMenu
    {
        private static bool _dirty;
        private static bool _access; // showing the Accessibility sub-page

        /// <summary>Call when the page opens (resets the keyboard/gamepad focus).</summary>
        public static void Open() { MenuWidgets.ResetFocus(); _dirty = false; _access = false; }

        /// <summary>Saves if anything changed. Call when the page closes.</summary>
        public static void Close()
        {
            if (_dirty) GameSettings.Save();
            _dirty = false;
            _access = false;
            MenuWidgets.ResetFocus();
        }

        /// <summary>
        /// Draws the page centred on screen. Returns true when the player chose Back (or pressed Esc / B);
        /// the caller then calls <see cref="Close"/> and shows its previous page.
        /// </summary>
        public static bool Draw(float s)
        {
            if (_access)
            {
                if (DrawAccessibility(s))
                {
                    _access = false;
                    MenuWidgets.ResetFocus();
                    MenuNav.ConsumeBack();
                }
                return false;
            }

            float w = Mathf.Min(760f * s, Screen.width - 40f * s);
            float rowH = 56f * s, gap = 8f * s;
            int rows = 12;
            float h = 120f * s + rows * (rowH + gap) + 20f * s;
            var panel = new Rect(Screen.width * 0.5f - w * 0.5f, Mathf.Max(10f * s, Screen.height * 0.5f - h * 0.5f), w, h);
            MenuWidgets.Panel(panel, s);
            MenuWidgets.Title(new Rect(panel.x, panel.y + 18f * s, panel.width, 56f * s), "Settings", s);

            MenuWidgets.Begin();
            float x = panel.x + 36f * s, rw = panel.width - 72f * s;
            float y = panel.y + 96f * s;
            bool changed = false;

            changed |= MenuWidgets.Slider(new Rect(x, y, rw, rowH), "Master volume", ref GameSettings.MasterVolume, 0f, 1f, Pct(GameSettings.MasterVolume), s); y += rowH + gap;
            changed |= MenuWidgets.Slider(new Rect(x, y, rw, rowH), "Music volume", ref GameSettings.MusicVolume, 0f, 1f, Pct(GameSettings.MusicVolume), s); y += rowH + gap;
            changed |= MenuWidgets.Slider(new Rect(x, y, rw, rowH), "Sound effects", ref GameSettings.SfxVolume, 0f, 1f, Pct(GameSettings.SfxVolume), s); y += rowH + gap;
            changed |= MenuWidgets.Slider(new Rect(x, y, rw, rowH), "Look sensitivity", ref GameSettings.LookSensitivity, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.LookSensitivity.ToString("0.00") + "x", s); y += rowH + gap;
            changed |= MenuWidgets.Toggle(new Rect(x, y, rw, rowH), "Invert camera Y", ref GameSettings.InvertY, s); y += rowH + gap;
            int padStep = MenuWidgets.Cycle(new Rect(x, y, rw, rowH), "Controller buttons", GameSettings.PadLayoutName, s); y += rowH + gap;
            if (padStep != 0)
            {
                GameSettings.PadLayout = ((GameSettings.PadLayout + padStep) % 4 + 4) % 4;
                changed = true;
            }

            int q = GameSettings.DisplayedQuality;
            int qn = Mathf.Max(1, QualitySettings.names.Length);
            int step = MenuWidgets.Cycle(new Rect(x, y, rw, rowH), "Quality", GameSettings.QualityName(q), s); y += rowH + gap;
            if (step != 0)
            {
                GameSettings.QualityLevel = ((q + step) % qn + qn) % qn;
                changed = true;
            }
            changed |= MenuWidgets.Toggle(new Rect(x, y, rw, rowH), "V-sync", ref GameSettings.VSync, s); y += rowH + gap;
            changed |= MenuWidgets.Toggle(new Rect(x, y, rw, rowH), "Show FPS", ref GameSettings.ShowFps, s); y += rowH + gap;

            bool openAccess = MenuWidgets.Button(new Rect(x, y, rw, rowH), "Accessibility...", s);
            y += rowH + gap;

            if (MenuWidgets.Button(new Rect(x, y, rw, rowH), "Reset to defaults", s))
            {
                GameSettings.ResetToDefaults();
                changed = true;
            }
            y += rowH + gap;
            bool back = MenuWidgets.Button(new Rect(x, y, rw, rowH), "Back", s, accent: true);
            MenuWidgets.End();

            if (changed)
            {
                GameSettings.Apply();
                _dirty = true;
            }
            if (openAccess && !back)
            {
                _access = true;
                MenuWidgets.ResetFocus();
                return false;
            }
            return back || MenuNav.Back;
        }

        /// <summary>The Accessibility sub-page. Returns true on Back.</summary>
        private static bool DrawAccessibility(float s)
        {
            float w = Mathf.Min(820f * s, Screen.width - 40f * s);
            float rowH = 56f * s, gap = 8f * s;
            int rows = 6;
            float previewH = 70f * s;
            float h = 120f * s + rows * (rowH + gap) + previewH + 30f * s;
            var panel = new Rect(Screen.width * 0.5f - w * 0.5f, Mathf.Max(10f * s, Screen.height * 0.5f - h * 0.5f), w, h);
            MenuWidgets.Panel(panel, s);
            MenuWidgets.Title(new Rect(panel.x, panel.y + 18f * s, panel.width, 56f * s), "Accessibility", s);

            MenuWidgets.Begin();
            float x = panel.x + 36f * s, rw = panel.width - 72f * s;
            float y = panel.y + 96f * s;
            bool changed = false;

            changed |= MenuWidgets.Slider(new Rect(x, y, rw, rowH), "Text size", ref GameSettings.TextScale, GameSettings.MinTextScale, GameSettings.MaxTextScale, Mathf.RoundToInt(GameSettings.TextScale * 100f) + "%", s); y += rowH + gap;
            changed |= MenuWidgets.Toggle(new Rect(x, y, rw, rowH), "Captions", ref GameSettings.Captions, s); y += rowH + gap;
            changed |= MenuWidgets.Toggle(new Rect(x, y, rw, rowH), "Colour-blind Helix", ref GameSettings.ColorblindHelix, s); y += rowH + gap;
            int step = MenuWidgets.Cycle(new Rect(x, y, rw, rowH), "Camera shake", GameSettings.ShakeModeName, s); y += rowH + gap;
            if (step != 0)
            {
                GameSettings.ShakeMode = ((GameSettings.ShakeMode + step) % 3 + 3) % 3;
                changed = true;
            }

            // Live preview of the Helix keys and the text size.
            var pr = new Rect(x, y + 2f * s, rw, previewH - 8f * s);
            PromptDraw.Round(pr, new Color(0f, 0f, 0.04f, 0.3f), 14f * s);
            float kw = Mathf.Min(120f * s, rw / 4f - 12f * s), kh = pr.height - 16f * s;
            float kx = pr.center.x - 2f * (kw + 10f * s) + 5f * s;
            for (int k = 0; k < 4; k++)
            {
                var b = GodsRhythm.Core.Music.Bases.All[k];
                var kr = new Rect(kx + k * (kw + 10f * s), pr.y + 8f * s, kw, kh);
                HelixSymbols.DrawKey(kr, b, s, b.ToString());
            }
            y += previewH + gap;

            if (MenuWidgets.Button(new Rect(x, y, rw, rowH), "Reset accessibility", s))
            {
                GameSettings.ResetAccessibility();
                changed = true;
            }
            y += rowH + gap;
            bool back = MenuWidgets.Button(new Rect(x, y, rw, rowH), "Back", s, accent: true);
            MenuWidgets.End();

            if (changed)
            {
                GameSettings.Apply();
                _dirty = true;
            }
            return back || MenuNav.Back;
        }

        private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
    }

    /// <summary>
    /// The controls page for the pause menu (and anything else that wants it). Returns true on Back.
    /// </summary>
    public static class ControlsPage
    {
        /// <summary>The controls, with the gamepad buttons named the way the connected pad prints them.</summary>
        public static string Text
        {
            get
            {
                string s = GameInput.PadSouth, e = GameInput.PadEast;
                bool nin = GameInput.Style == GameInput.PadStyle.Nintendo;
                string atk = nin ? GameInput.PadNorth : GameInput.PadWest;
                string talk = nin ? GameInput.PadWest : GameInput.PadNorth;
                string lb = GameInput.PadLeftBumper, lt = GameInput.PadLeftTrigger;
                return
                    "Move   WASD / left stick          Walk   hold Alt\n" +
                    "Camera   mouse / right stick\n" +
                    $"Jump   Space / {s}          Roll   Left Shift / {e}\n" +
                    $"Staff   left mouse / {atk}          Lock on   hold right mouse / {lt}\n" +
                    "   While locked on: Jump + left/right = side hop, Jump + back = backflip\n" +
                    "Put staff away / take it out   R / D-pad down\n" +
                    $"Helix   hold Q / {lb}, then play notes 1 2 3 4  (A T C G)\n" +
                    $"   Gamepad: hold {lb} and press {s} {e} {GameInput.PadWest} {GameInput.PadNorth}\n" +
                    $"Boat   E / {talk} to board or go ashore, W / stick forward to sail, S / back to furl and row,\n" +
                    $"   A/D / stick to steer, Space / {s} sail up or down, Shift / {e} hop\n" +
                    $"Talk   E / {talk} near people\n" +
                    $"Map   M / {GameInput.PadView} button          Pause   Esc / Menu button\n" +
                    "Photo mode   P / click both sticks (L3 + R3)\n" +
                    "Help overlay   F1";
            }
        }

        private static GUIStyle _style;

        public static bool Draw(float s)
        {
            float w = Mathf.Min(980f * s, Screen.width - 40f * s);
            float h = 640f * s;
            var panel = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.5f - h * 0.5f, w, h);
            MenuWidgets.Panel(panel, s);
            MenuWidgets.Title(new Rect(panel.x, panel.y + 18f * s, panel.width, 56f * s), "Controls", s);
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperLeft, richText = false };
            _style.fontSize = Mathf.Max(11, Mathf.RoundToInt(24f * s));
            var tr = new Rect(panel.x + 48f * s, panel.y + 100f * s, panel.width - 96f * s, panel.height - 200f * s);
            PromptDraw.Round(new Rect(tr.x - 18f * s, tr.y - 12f * s, tr.width + 36f * s, tr.height + 24f * s), new Color(0f, 0f, 0.04f, 0.25f), 16f * s);
            _style.normal.textColor = new Color(0f, 0f, 0.05f, 0.55f);
            GUI.Label(new Rect(tr.x + 2f * s, tr.y + 2f * s, tr.width, tr.height), Text, _style);
            _style.normal.textColor = new Color(1f, 0.98f, 0.92f);
            GUI.Label(tr, Text, _style);

            MenuWidgets.Begin();
            bool back = MenuWidgets.Button(new Rect(panel.x + panel.width * 0.5f - 160f * s, panel.yMax - 82f * s, 320f * s, 56f * s), "Back", s, accent: true);
            MenuWidgets.End();
            return back || MenuNav.Back;
        }
    }

    /// <summary>
    /// Menu navigation from keyboard and gamepad (arrows / WASD / d-pad / left stick, Enter / Space / A to
    /// choose, Esc / B to go back), read once per frame so IMGUI's several passes all see the same presses.
    /// </summary>
    public static class MenuNav
    {
        private static int _frame = -1;
        private static bool _up, _down, _left, _right, _confirm, _back;
        private static float _repeatAt;
        private static Vector2 _lastStick;

        public static bool Up { get { Poll(); return _up; } }
        public static bool Down { get { Poll(); return _down; } }
        public static bool Left { get { Poll(); return _left; } }
        public static bool Right { get { Poll(); return _right; } }
        public static bool Confirm { get { Poll(); return _confirm; } }
        public static bool Back { get { Poll(); return _back; } }

        /// <summary>Marks this frame's confirm as used (so one press can't trigger two things).</summary>
        public static void ConsumeConfirm() { Poll(); _confirm = false; }
        public static void ConsumeBack() { Poll(); _back = false; }
        public static void ConsumeLeftRight() { Poll(); _left = _right = false; }

        private static void Poll()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            _up = _down = _left = _right = _confirm = _back = false;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                _up |= kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
                _down |= kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
                _left |= kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
                _right |= kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
                _confirm |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
                _back |= kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                _up |= pad.dpad.up.wasPressedThisFrame;
                _down |= pad.dpad.down.wasPressedThisFrame;
                _left |= pad.dpad.left.wasPressedThisFrame;
                _right |= pad.dpad.right.wasPressedThisFrame;
                // Nintendo pads confirm with A (right) and go back with B (bottom); the others the other way.
                bool nintendo = GameInput.Style == GameInput.PadStyle.Nintendo;
                _confirm |= (nintendo ? pad.buttonEast : pad.buttonSouth).wasPressedThisFrame;
                _back |= (nintendo ? pad.buttonSouth : pad.buttonEast).wasPressedThisFrame;
                Stick(pad.leftStick.ReadValue());
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            _up = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            _down = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            _left = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            _right = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            _confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
            _back = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace);
#endif
        }

        // The stick steps once when pushed, then repeats while held.
        private static void Stick(Vector2 v)
        {
            float now = Time.unscaledTime;
            Vector2 dir = Vector2.zero;
            if (Mathf.Abs(v.y) > 0.6f && Mathf.Abs(v.y) >= Mathf.Abs(v.x)) dir = new Vector2(0f, Mathf.Sign(v.y));
            else if (Mathf.Abs(v.x) > 0.6f) dir = new Vector2(Mathf.Sign(v.x), 0f);
            bool fresh = dir != Vector2.zero && dir != _lastStick;
            bool repeat = dir != Vector2.zero && dir == _lastStick && now >= _repeatAt;
            if (fresh) _repeatAt = now + 0.4f;
            else if (repeat) _repeatAt = now + 0.12f;
            if (fresh || repeat)
            {
                if (dir.y > 0f) _up = true;
                else if (dir.y < 0f) _down = true;
                else if (dir.x < 0f) _left = true;
                else if (dir.x > 0f) _right = true;
            }
            _lastStick = dir;
        }
    }

    /// <summary>
    /// Rounded IMGUI widgets in the dialogue box's style (deep blue-violet panels, cream highlights) with
    /// mouse and keyboard/gamepad focus. Wrap each page's widgets in <see cref="Begin"/>/<see cref="End"/>.
    /// </summary>
    public static class MenuWidgets
    {
        public static readonly Color PanelBody = new Color(0.10f, 0.11f, 0.22f, 0.94f);
        public static readonly Color PanelEdge = new Color(0.03f, 0.03f, 0.08f, 0.6f);
        public static readonly Color Cream = new Color(1f, 0.95f, 0.82f, 1f);
        public static readonly Color Gold = new Color(1f, 0.84f, 0.45f, 1f);
        public static readonly Color Ink = new Color(0.16f, 0.12f, 0.12f, 1f);

        private static int _focus, _row, _rowCount = 1, _navFrame = -1;
        private static Vector2 _lastMouse = new Vector2(-1f, -1f);
        private static bool _mouseMoved;
        private static GUIStyle _label, _title, _value;

        public static int Focus => _focus;

        public static void ResetFocus() { _focus = 0; }

        /// <summary>Starts a page: applies this frame's up/down to the focused row.</summary>
        public static void Begin()
        {
            EnsureStyles();
            _row = 0;
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                Vector2 mp = Event.current.mousePosition;
                _mouseMoved = (mp - _lastMouse).sqrMagnitude > 1f && _lastMouse.x >= 0f;
                _lastMouse = mp;
            }
            if (_navFrame != Time.frameCount)
            {
                _navFrame = Time.frameCount;
                if (MenuNav.Up) _focus--;
                if (MenuNav.Down) _focus++;
                if (_rowCount > 0) _focus = ((_focus % _rowCount) + _rowCount) % _rowCount;
                if (MenuNav.Up || MenuNav.Down) GameAudio.Play(GameAudio.Sfx.UiMove, Vector3.zero);
            }
        }

        public static void End()
        {
            if (Event.current != null && Event.current.type == EventType.Repaint) _rowCount = Mathf.Max(1, _row);
        }

        private static bool NextRow(Rect r)
        {
            int id = _row++;
            // Only a real mouse move by a visible, unlocked cursor takes focus: a cursor parked over a button
            // (or a locked cursor drifting) used to steal it, so Enter on the title chose Quit, not Continue.
            if (_mouseMoved && Cursor.visible && Cursor.lockState == CursorLockMode.None &&
                Event.current.type == EventType.Repaint && r.Contains(Event.current.mousePosition)) _focus = id;
            return id == _focus;
        }

        private static void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            _title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            _value = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
        }

        // ------------------------------------------------------------ drawing

        public static void Panel(Rect r, float s, float alpha = 1f)
        {
            float rad = 26f * s;
            PromptDraw.Round(new Rect(r.x - 3f * s, r.y - 3f * s, r.width + 6f * s, r.height + 6f * s), new Color(PanelEdge.r, PanelEdge.g, PanelEdge.b, PanelEdge.a * alpha), rad + 3f * s);
            PromptDraw.Round(r, new Color(PanelBody.r, PanelBody.g, PanelBody.b, PanelBody.a * alpha), rad);
            PromptDraw.Round(new Rect(r.x + 6f * s, r.y + 6f * s, r.width - 12f * s, r.height - 12f * s), new Color(1f, 1f, 1f, 0.05f * alpha), rad - 6f * s);
        }

        public static void Title(Rect r, string text, float s)
        {
            EnsureStyles();
            _title.fontSize = Mathf.Max(14, Mathf.RoundToInt(40f * s));
            Shadow(r, text, _title, Cream, 3f * s);
            // A small gold underline.
            float w = Mathf.Min(_title.CalcSize(new GUIContent(text)).x, r.width) * 0.5f;
            PromptDraw.Round(new Rect(r.center.x - w * 0.5f, r.yMax - 2f * s, w, 4f * s), new Color(Gold.r, Gold.g, Gold.b, 0.8f), 2f * s);
        }

        public static void Shadow(Rect r, string text, GUIStyle style, Color c, float off)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0.05f, 0.55f * c.a);
            GUI.Label(new Rect(r.x + off, r.y + off, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        private static void RowBack(Rect r, bool focused, float s, bool accent)
        {
            float rad = r.height * 0.5f;
            if (focused)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                PromptDraw.Round(new Rect(r.x - 3f * s, r.y - 3f * s, r.width + 6f * s, r.height + 6f * s), new Color(Gold.r, Gold.g, Gold.b, 0.35f + 0.3f * pulse), rad + 3f * s);
            }
            Color body = accent ? new Color(0.30f, 0.18f, 0.42f, 0.95f) : new Color(0.16f, 0.18f, 0.32f, 0.92f);
            if (focused) body = Color.Lerp(body, new Color(0.30f, 0.30f, 0.52f, 1f), 0.5f);
            PromptDraw.Round(r, body, rad);
            PromptDraw.Round(new Rect(r.x + 6f * s, r.y + 3f * s, r.width - 12f * s, r.height * 0.42f), new Color(1f, 1f, 1f, 0.07f), rad * 0.7f);
        }

        // ------------------------------------------------------------ widgets

        /// <summary>A full-width rounded button. Clicked by mouse or by Confirm while focused.</summary>
        public static bool Button(Rect r, string text, float s, bool accent = false, bool enabled = true)
        {
            EnsureStyles();
            bool focused = NextRow(r);
            RowBack(r, focused && enabled, s, accent);
            _title.fontSize = Mathf.Max(12, Mathf.RoundToInt(28f * s));
            Shadow(r, text, _title, enabled ? (focused ? Gold : Cream) : new Color(0.6f, 0.6f, 0.65f, 0.7f), 2f * s);
            if (!enabled) return false;
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (!clicked && focused && MenuNav.Confirm) { MenuNav.ConsumeConfirm(); clicked = true; }
            if (clicked) GameAudio.Play(GameAudio.Sfx.UiSelect, Vector3.zero);
            return clicked;
        }

        /// <summary>A labelled slider (mouse drag, or left/right while focused). Returns true if it changed.</summary>
        public static bool Slider(Rect r, string label, ref float value, float min, float max, string valueText, float s)
        {
            EnsureStyles();
            bool focused = NextRow(r);
            RowBack(r, focused, s, false);
            _label.fontSize = _value.fontSize = Mathf.Max(11, Mathf.RoundToInt(24f * s));
            var lr = new Rect(r.x + 26f * s, r.y, r.width * 0.36f, r.height);
            Shadow(lr, label, _label, focused ? Gold : Cream, 2f * s);

            var track = new Rect(r.x + r.width * 0.40f, r.center.y - 6f * s, r.width * 0.42f, 12f * s);
            var vr = new Rect(track.xMax + 10f * s, r.y, r.xMax - track.xMax - 30f * s, r.height);
            float old = value;
            float t = Mathf.InverseLerp(min, max, value);

            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            var hit = new Rect(track.x - 12f * s, r.y, track.width + 24f * s, r.height);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && hit.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        t = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        t = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
                    break;
                case EventType.Repaint:
                {
                    float rad = track.height * 0.5f;
                    PromptDraw.Round(new Rect(track.x - 2f * s, track.y - 2f * s, track.width + 4f * s, track.height + 4f * s), new Color(0f, 0f, 0.05f, 0.5f), rad + 2f * s);
                    PromptDraw.Round(track, new Color(0.06f, 0.07f, 0.14f, 1f), rad);
                    PromptDraw.Round(new Rect(track.x, track.y, Mathf.Max(track.height, track.width * t), track.height), focused ? Gold : new Color(0.62f, 0.78f, 1f, 1f), rad);
                    float k = 26f * s;
                    var knob = new Rect(track.x + track.width * t - k * 0.5f, track.center.y - k * 0.5f, k, k);
                    PromptDraw.Round(new Rect(knob.x, knob.y + 3f * s, knob.width, knob.height), new Color(0.55f, 0.47f, 0.33f, 1f), k * 0.5f);
                    PromptDraw.Round(knob, Cream, k * 0.5f);
                    break;
                }
            }
            if (focused)
            {
                float stepT = 0.05f;
                if (MenuNav.Left) { t = Mathf.Clamp01(t - stepT); }
                if (MenuNav.Right) { t = Mathf.Clamp01(t + stepT); }
                if (MenuNav.Left || MenuNav.Right) MenuNav.ConsumeLeftRight();
            }
            value = Mathf.Lerp(min, max, t);
            Shadow(vr, valueText, _value, Cream, 2f * s);
            return !Mathf.Approximately(old, value);
        }

        /// <summary>A labelled on/off switch. Returns true if it changed.</summary>
        public static bool Toggle(Rect r, string label, ref bool value, float s)
        {
            EnsureStyles();
            bool focused = NextRow(r);
            RowBack(r, focused, s, false);
            _label.fontSize = Mathf.Max(11, Mathf.RoundToInt(24f * s));
            Shadow(new Rect(r.x + 26f * s, r.y, r.width * 0.6f, r.height), label, _label, focused ? Gold : Cream, 2f * s);

            float sw = 72f * s, sh = 34f * s;
            var sr = new Rect(r.xMax - 30f * s - sw, r.center.y - sh * 0.5f, sw, sh);
            PromptDraw.Round(new Rect(sr.x - 2f * s, sr.y - 2f * s, sr.width + 4f * s, sr.height + 4f * s), new Color(0f, 0f, 0.05f, 0.5f), sh * 0.5f + 2f * s);
            PromptDraw.Round(sr, value ? new Color(0.45f, 0.78f, 0.52f, 1f) : new Color(0.06f, 0.07f, 0.14f, 1f), sh * 0.5f);
            float k = sh - 6f * s;
            var knob = new Rect(value ? sr.xMax - 3f * s - k : sr.x + 3f * s, sr.y + 3f * s, k, k);
            PromptDraw.Round(knob, Cream, k * 0.5f);

            bool flip = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (!flip && focused && (MenuNav.Confirm || MenuNav.Left || MenuNav.Right))
            {
                MenuNav.ConsumeConfirm();
                MenuNav.ConsumeLeftRight();
                flip = true;
            }
            if (flip)
            {
                value = !value;
                GameAudio.Play(GameAudio.Sfx.UiSelect, Vector3.zero, 1f, value ? 1.1f : 0.9f);
            }
            return flip;
        }

        /// <summary>A labelled "&lt; value &gt;" picker. Returns -1, 0 or +1.</summary>
        public static int Cycle(Rect r, string label, string valueText, float s)
        {
            EnsureStyles();
            bool focused = NextRow(r);
            RowBack(r, focused, s, false);
            _label.fontSize = _value.fontSize = Mathf.Max(11, Mathf.RoundToInt(24f * s));
            Shadow(new Rect(r.x + 26f * s, r.y, r.width * 0.36f, r.height), label, _label, focused ? Gold : Cream, 2f * s);

            float aw = 44f * s;
            var left = new Rect(r.x + r.width * 0.40f, r.y + 6f * s, aw, r.height - 12f * s);
            var right = new Rect(r.xMax - 30f * s - aw, r.y + 6f * s, aw, r.height - 12f * s);
            var mid = new Rect(left.xMax, r.y, right.x - left.xMax, r.height);
            PromptDraw.Round(left, new Color(1f, 1f, 1f, 0.10f), aw * 0.5f);
            PromptDraw.Round(right, new Color(1f, 1f, 1f, 0.10f), aw * 0.5f);
            _title.fontSize = Mathf.Max(11, Mathf.RoundToInt(24f * s));
            Shadow(left, "<", _title, Cream, 2f * s);
            Shadow(right, ">", _title, Cream, 2f * s);
            Shadow(mid, valueText, _title, focused ? Gold : Cream, 2f * s);

            int step = 0;
            if (GUI.Button(left, GUIContent.none, GUIStyle.none)) step = -1;
            else if (GUI.Button(right, GUIContent.none, GUIStyle.none)) step = 1;
            else if (focused && (MenuNav.Left || MenuNav.Right || MenuNav.Confirm))
            {
                step = MenuNav.Left ? -1 : 1;
                MenuNav.ConsumeLeftRight();
                MenuNav.ConsumeConfirm();
            }
            if (step != 0) GameAudio.Play(GameAudio.Sfx.UiMove, Vector3.zero, 0.8f);
            return step;
        }
    }
}
