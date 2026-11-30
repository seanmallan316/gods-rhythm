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
        // Resolution scale choices; -1 = automatic.
        private static readonly float[] ScaleSteps = { -1f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f };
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
            float rowH = 52f * s, gap = 6f * s;
            int rows = 15;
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
            // Resolution scale: Auto, then fixed steps. Big win on integrated graphics; the UI stays sharp.
            int ri = System.Array.IndexOf(ScaleSteps, GameSettings.RenderScale);
            string rName = GameSettings.RenderScale <= 0f ? "Auto (" + Pct(GameSettings.EffectiveRenderScale) + ")" : Pct(GameSettings.RenderScale);
            if (ri < 0) ri = 0;
            step = MenuWidgets.Cycle(new Rect(x, y, rw, rowH), "Resolution scale", rName, s); y += rowH + gap;
            if (step != 0)
            {
                ri = ((ri + step) % ScaleSteps.Length + ScaleSteps.Length) % ScaleSteps.Length;
                GameSettings.RenderScale = ScaleSteps[ri];
                changed = true;
            }
            step = MenuWidgets.Cycle(new Rect(x, y, rw, rowH), "Effects (shadows, ambient occlusion)", GameSettings.EffectsName, s); y += rowH + gap;
            if (step != 0)
            {
                GameSettings.Effects = ((GameSettings.Effects + 1 + step) % 4 + 4) % 4 - 1;
                changed = true;
            }
            string aName = GameSettings.AntiAliasing < 0 ? "Auto (" + (GameSettings.EffectiveAntiAliasing ? "on" : "off") + ")" : GameSettings.AntiAliasing == 1 ? "On" : "Off";
            step = MenuWidgets.Cycle(new Rect(x, y, rw, rowH), "Anti-aliasing", aName, s); y += rowH + gap;
            if (step != 0)
            {
                GameSettings.AntiAliasing = ((GameSettings.AntiAliasing + 1 + step) % 3 + 3) % 3 - 1;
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
            int rows = 7;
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
            step = MenuWidgets.Cycle(new Rect(x, y, rw, rowH), "Rhythm assist (wider beat timing)", GameSettings.RhythmAssistName, s); y += rowH + gap;
            if (step != 0)
            {
                GameSettings.RhythmAssist = ((GameSettings.RhythmAssist + step) % 3 + 3) % 3;
                changed = true;
            }

            // Live preview of the Helix keys and the text size.
            var pr = new Rect(x, y + 2f * s, rw, previewH - 8f * s);
            CelticStyle.Round(pr, new Color(0.01f, 0.02f, 0.05f, 0.35f), 10f * s);
            CelticStyle.Outline(pr, new Color(CelticStyle.Gold.r, CelticStyle.Gold.g, CelticStyle.Gold.b, 0.3f), Mathf.Max(1f, 1.2f * s), 10f * s);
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
            if (_style == null) _style = CelticStyle.NewStyle(CelticFont.Body, TextAnchor.UpperLeft, wrap: true);
            var tr = new Rect(panel.x + 48f * s, panel.y + 100f * s, panel.width - 96f * s, panel.height - 200f * s);
            string text = Text;
            _style.fontSize = CelticStyle.FontPx(CelticFont.Body, 24f * s * GameSettings.TextScale, 11);
            CelticStyle.FitHeight(_style, text, tr.width, tr.height, 10);
            // A darker inset well with a fine gold rule.
            var well = new Rect(tr.x - 18f * s, tr.y - 12f * s, tr.width + 36f * s, tr.height + 24f * s);
            CelticStyle.Round(well, new Color(0.01f, 0.02f, 0.05f, 0.38f), 10f * s);
            CelticStyle.Outline(well, new Color(CelticStyle.Gold.r, CelticStyle.Gold.g, CelticStyle.Gold.b, 0.35f), Mathf.Max(1f, 1.2f * s), 10f * s);
            _style.normal.textColor = new Color(0f, 0f, 0.05f, 0.55f);
            GUI.Label(new Rect(tr.x + 2f * s, tr.y + 2f * s, tr.width, tr.height), text, _style);
            _style.normal.textColor = new Color(1f, 0.97f, 0.90f);
            GUI.Label(tr, text, _style);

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
    /// IMGUI menu widgets in the <see cref="CelticStyle"/> look (vellum panels with gold knotwork, enamel
    /// plaques, cut-gem focus jewels, a shimmer on the focused row) with mouse and keyboard/gamepad focus.
    /// Wrap each page's widgets in <see cref="Begin"/>/<see cref="End"/>. A page unfolds for ~0.2 s after
    /// <see cref="ResetFocus"/> (which every page change calls).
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
        private static GUIStyle _label, _title, _value, _button;
        private static float _openedAt = -10f;
        private static Color _savedColor = Color.white;
        private static bool _colorPushed;

        public static int Focus => _focus;

        public static void ResetFocus() { _focus = 0; _openedAt = Time.unscaledTime; }

        /// <summary>0..1 over the ~0.22 s after the current page opened (drives the unfold).</summary>
        public static float OpenT => Mathf.Clamp01((Time.unscaledTime - _openedAt) / 0.22f);

        // The widgets fade in a touch after the panel starts to unfold.
        private static float ContentFade => Mathf.Clamp01((OpenT - 0.3f) / 0.7f);

        /// <summary>Starts a page: applies this frame's up/down to the focused row.</summary>
        public static void Begin()
        {
            EnsureStyles();
            _row = 0;
            _savedColor = GUI.color;
            float fade = ContentFade;
            _colorPushed = fade < 0.999f;
            if (_colorPushed) GUI.color = new Color(_savedColor.r, _savedColor.g, _savedColor.b, _savedColor.a * fade);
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
            if (_colorPushed) { GUI.color = _savedColor; _colorPushed = false; }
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
            _label = CelticStyle.NewStyle(CelticFont.BodySemi, TextAnchor.MiddleLeft);
            _title = CelticStyle.NewStyle(CelticFont.Title, TextAnchor.MiddleCenter);
            _value = CelticStyle.NewStyle(CelticFont.Heading, TextAnchor.MiddleRight);
            _button = CelticStyle.NewStyle(CelticFont.HeadingBold, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------ drawing

        /// <summary>The page panel: dark vellum with the gold knotwork frame; unfolds after a page change.</summary>
        public static void Panel(Rect r, float s, float alpha = 1f)
        {
            CelticStyle.Panel(r, s, alpha, OpenT);
        }

        /// <summary>A page title: engraved gold Uncial lettering over a knot-line divider.</summary>
        public static void Title(Rect r, string text, float s)
        {
            EnsureStyles();
            float fade = Mathf.Clamp01(OpenT * 1.5f - 0.2f);
            _title.fontSize = CelticStyle.FontPx(CelticFont.Title, 44f * s * CelticStyle.SoftScale(0.4f), 14);
            CelticStyle.FitWidth(_title, text, r.width - 80f * s, 12);
            CelticStyle.TitleText(new Rect(r.x, r.y - 4f * s, r.width, r.height), text, _title, s, fade, 3f * s);
            float tw = Mathf.Min(_title.CalcSize(CelticStyle.Temp(text)).x + 120f * s, r.width - 60f * s);
            CelticStyle.Divider(r.center.x, r.yMax + 2f * s, tw, s, fade);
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

        // An enamel plaque with a gold rule; the focused one glows, and a gold shimmer sweeps across it.
        private static void RowBack(Rect r, bool focused, float s, bool accent)
        {
            if (focused)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                CelticStyle.Halo(r, 9f * s, new Color(CelticStyle.Gold.r, CelticStyle.Gold.g, CelticStyle.Gold.b, 0.28f + 0.18f * pulse));
            }
            CelticStyle.Plate(r, focused ? CelticPlate.Focus : accent ? CelticPlate.Accent : CelticPlate.Normal, s, focused ? 1f : 0.93f);
            if (focused) CelticStyle.Shimmer(CelticStyle.Inset(r, 4f * s), Time.unscaledTime * 0.55f, 0.32f);
        }

        // The jewel at a row's left end: dim when idle, glowing when focused.
        private static void RowGem(Rect r, bool focused, float s, CelticGem gem)
        {
            float d = Mathf.Min(24f * s, r.height * 0.5f);
            var gr = new Rect(r.x + 15f * s, r.center.y - d * 0.5f, d, d);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
            if (focused) CelticStyle.Gem(gr, gem, 1f, 0.55f + 0.35f * pulse);
            else CelticStyle.Gem(gr, gem, new Color(0.55f, 0.58f, 0.66f, 0.8f), 0f);
        }

        private static float RowTextScale => CelticStyle.SoftScale(0.5f);

        // ------------------------------------------------------------ widgets

        /// <summary>A full-width rounded button. Clicked by mouse or by Confirm while focused.</summary>
        public static bool Button(Rect r, string text, float s, bool accent = false, bool enabled = true)
        {
            EnsureStyles();
            bool focused = NextRow(r);
            bool lit = focused && enabled;
            RowBack(r, lit, s, accent);
            // Jewels at both ends: set gems when focused, small gold lozenges otherwise.
            float d = Mathf.Min(24f * s, r.height * 0.46f);
            if (lit)
            {
                float glow = 0.6f + 0.3f * Mathf.Sin(Time.unscaledTime * 4f);
                CelticGem gem = accent ? CelticGem.Emerald : CelticGem.Sapphire;
                CelticStyle.Gem(new Rect(r.x + 16f * s, r.center.y - d * 0.5f, d, d), gem, 1f, glow);
                CelticStyle.Gem(new Rect(r.xMax - 16f * s - d, r.center.y - d * 0.5f, d, d), gem, 1f, glow);
            }
            else
            {
                float da = enabled ? 0.75f : 0.35f;
                CelticStyle.Diamond(new Vector2(r.x + 16f * s + d * 0.5f, r.center.y), 9f * s, da);
                CelticStyle.Diamond(new Vector2(r.xMax - 16f * s - d * 0.5f, r.center.y), 9f * s, da);
            }
            _button.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 27f * s * RowTextScale, 11);
            CelticStyle.FitWidth(_button, text, r.width - 2f * (d + 30f * s), 10);
            Color tc = enabled ? (focused ? CelticStyle.GoldLight : Cream) : new Color(0.62f, 0.62f, 0.68f, 0.6f);
            Shadow(r, text, _button, tc, 2f * s);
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
            RowGem(r, focused, s, CelticGem.Sapphire);
            _label.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 26f * s * RowTextScale, 11);
            _value.fontSize = CelticStyle.FontPx(CelticFont.Heading, 22f * s * RowTextScale, 10);
            var lr = new Rect(r.x + 50f * s, r.y, r.width * 0.40f - 58f * s, r.height);
            CelticStyle.FitWidth(_label, label, lr.width, 10);
            Shadow(lr, label, _label, focused ? CelticStyle.GoldLight : Cream, 2f * s);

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
                    // A gold-rimmed groove, a gold fill and a cut sapphire for the knob.
                    float rad = track.height * 0.5f;
                    CelticStyle.Round(CelticStyle.Expand(track, 3f * s), new Color(CelticStyle.Ink.r, CelticStyle.Ink.g, CelticStyle.Ink.b, 0.85f), rad + 3f * s);
                    CelticStyle.Round(CelticStyle.Expand(track, 1.6f * s), CelticStyle.GoldDeep, rad + 1.6f * s);
                    CelticStyle.Round(track, new Color(0.03f, 0.04f, 0.09f, 1f), rad);
                    var fill = new Rect(track.x, track.y, Mathf.Max(track.height, track.width * t), track.height);
                    CelticStyle.Round(fill, focused ? CelticStyle.Gold : new Color(0.72f, 0.56f, 0.30f, 1f), rad);
                    CelticStyle.Round(new Rect(fill.x + 2f * s, fill.y + 1.5f * s, Mathf.Max(0f, fill.width - 4f * s), fill.height * 0.4f), new Color(1f, 0.96f, 0.82f, focused ? 0.55f : 0.3f), rad * 0.5f);
                    float k = 30f * s;
                    var knob = new Rect(track.x + track.width * t - k * 0.5f, track.center.y - k * 0.5f, k, k);
                    CelticStyle.Gem(knob, CelticGem.Sapphire, 1f, focused ? 0.65f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f) : 0f);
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
            CelticStyle.FitWidth(_value, valueText, vr.width, 9);
            Shadow(vr, valueText, _value, focused ? CelticStyle.GoldLight : Cream, 2f * s);
            return !Mathf.Approximately(old, value);
        }

        /// <summary>A labelled on/off switch. Returns true if it changed.</summary>
        public static bool Toggle(Rect r, string label, ref bool value, float s)
        {
            EnsureStyles();
            bool focused = NextRow(r);
            RowBack(r, focused, s, false);
            RowGem(r, focused, s, CelticGem.Emerald);
            _label.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 26f * s * RowTextScale, 11);
            float sw = 76f * s, sh = 34f * s;
            var labelR = new Rect(r.x + 50f * s, r.y, r.width - sw - 100f * s, r.height);
            CelticStyle.FitWidth(_label, label, labelR.width, 10);
            Shadow(labelR, label, _label, focused ? CelticStyle.GoldLight : Cream, 2f * s);

            // A gold-rimmed groove; an emerald set at the right when on, a dull stone at the left when off.
            var sr = new Rect(r.xMax - 30f * s - sw, r.center.y - sh * 0.5f, sw, sh);
            CelticStyle.Round(CelticStyle.Expand(sr, 3f * s), new Color(CelticStyle.Ink.r, CelticStyle.Ink.g, CelticStyle.Ink.b, 0.85f), sh * 0.5f + 3f * s);
            CelticStyle.Round(CelticStyle.Expand(sr, 1.6f * s), CelticStyle.GoldDeep, sh * 0.5f + 1.6f * s);
            CelticStyle.Round(sr, value ? new Color(0.06f, 0.33f, 0.24f, 1f) : new Color(0.03f, 0.04f, 0.09f, 1f), sh * 0.5f);
            float k = sh + 2f * s;
            var knob = new Rect(value ? sr.xMax + 1f * s - k : sr.x - 1f * s, sr.center.y - k * 0.5f, k, k);
            if (value) CelticStyle.Gem(knob, CelticGem.Emerald, 1f, focused ? 0.7f : 0.3f);
            else CelticStyle.Gem(knob, CelticGem.Sapphire, new Color(0.5f, 0.52f, 0.58f, 1f), 0f);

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
            RowGem(r, focused, s, CelticGem.Sapphire);
            _label.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 26f * s * RowTextScale, 11);
            var labelR = new Rect(r.x + 50f * s, r.y, r.width * 0.40f - 58f * s, r.height);
            CelticStyle.FitWidth(_label, label, labelR.width, 10);
            Shadow(labelR, label, _label, focused ? CelticStyle.GoldLight : Cream, 2f * s);

            float aw = 44f * s;
            var left = new Rect(r.x + r.width * 0.40f, r.y + 6f * s, aw, r.height - 12f * s);
            var right = new Rect(r.xMax - 30f * s - aw, r.y + 6f * s, aw, r.height - 12f * s);
            var mid = new Rect(left.xMax, r.y, right.x - left.xMax, r.height);
            // The arrows are little bronze coins.
            float cd = Mathf.Min(aw, r.height - 16f * s);
            int ap = Mathf.Max(10, Mathf.RoundToInt(cd * 0.62f));
            CelticStyle.KeyCoin(new Rect(left.center.x - cd * 0.5f, r.center.y - cd * 0.5f, cd, cd), "<", focused ? 1f : 0.8f, ap);
            CelticStyle.KeyCoin(new Rect(right.center.x - cd * 0.5f, r.center.y - cd * 0.5f, cd, cd), ">", focused ? 1f : 0.8f, ap);
            _value.fontSize = CelticStyle.FontPx(CelticFont.Heading, 23f * s * RowTextScale, 10);
            var oldAlign = _value.alignment;
            _value.alignment = TextAnchor.MiddleCenter;
            CelticStyle.FitWidth(_value, valueText, mid.width - 12f * s, 9);
            Shadow(mid, valueText, _value, focused ? CelticStyle.GoldLight : Cream, 2f * s);
            _value.alignment = oldAlign;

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
