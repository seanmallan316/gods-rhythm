using System.Collections.Generic;
using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// On-screen display drawn with IMGUI (no UI assets needed): hearts and the song-shard counter, a
    /// compass strip with landmarks, the wind gauge, Helix notes and song hints, beat pulse, parry
    /// prompt, lock-on marker, messages, help (F1), the FPS counter and the pause menu (Esc / Start:
    /// Resume, Settings, Controls, Quit). It also routes the map key (M / gamepad View) to
    /// <see cref="MapScreen"/>.
    /// </summary>
    public sealed class HUD : MonoBehaviour
    {
        public static HUD Instance { get; private set; }

        /// <summary>True while the pause menu (any page), the map or photo mode is open. The game is paused then.</summary>
        public static bool IsMenuOpen => _paused || MapScreen.IsOpen || PhotoMode.Active;
        /// <summary>True while the pause menu itself is open.</summary>
        public static bool IsPaused => _paused;
        /// <summary>True while a full-screen sequence (photo mode, the intro, the demo ending) hides the HUD.</summary>
        public static bool Hidden => PhotoMode.Active || IntroCutscene.Playing || DemoEnding.Playing || ChapterOne.CutscenePlaying;

        private enum Page { Main, Settings, Controls }

        private static bool _paused;
        private static Page _page;
        private static string _message;
        private static float _messageUntil;
        private static string _caption;
        private static float _captionUntil;
        private bool _showHelp = true;
        private float _helpAutoHide;
        private GUIStyle _big, _small, _center, _box, _pill, _compass, _tiny, _heading, _bossName;
        private Texture2D _white;

        private int _shownShards = -1;
        private float _shardPop = 1f;
        private float _fps, _fpsTimer;
        private int _fpsFrames;
        private float _pausedAt;

        private void Awake()
        {
            Instance = this;
            _paused = false;
            _page = Page.Main;
            _helpAutoHide = Time.unscaledTime + 14f;
        }

        private void Start()
        {
            // Settings load themselves on boot; apply again so the scene's audio and camera pick them up.
            if (!GameSettings.IsLoaded) GameSettings.Load();
            GameSettings.Apply();

            // Meta features live on the systems object; add them if this scene was built before they existed.
            if (FindFirstObjectByType<PhotoMode>() == null) gameObject.AddComponent<PhotoMode>();
            if (FindFirstObjectByType<SaveIndicator>() == null) gameObject.AddComponent<SaveIndicator>();
            if (FindFirstObjectByType<DemoEnding>() == null) gameObject.AddComponent<DemoEnding>();
        }

        private void OnEnable() { Pickup.ShardsChanged += OnShards; }
        private void OnDisable() { Pickup.ShardsChanged -= OnShards; }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            if (_paused) Time.timeScale = 1f;
            _paused = false;
        }

        private void OnShards(int total) { if (total > _shownShards && _shownShards >= 0) _shardPop = 0f; _shownShards = total; }

        public static void ShowMessage(string text, float seconds)
        {
            _message = text;
            _messageUntil = Time.unscaledTime + seconds;
        }

        /// <summary>
        /// A caption for an important sound ("[The music fades into silence]"). Shown only when captions are
        /// on in the accessibility settings; drawn even while cutscenes hide the rest of the HUD.
        /// </summary>
        public static void Caption(string text, float seconds)
        {
            _caption = text;
            _captionUntil = Time.unscaledTime + seconds;
        }

        // ------------------------------------------------------------ menus

        /// <summary>Opens the pause menu (no effect on the title or while it is already open).</summary>
        public static void Pause()
        {
            if (_paused || TitleScreen.Active) return;
            if (MapScreen.IsOpen) MapScreen.Close();
            _paused = true;
            _page = Page.Main;
            MenuWidgets.ResetFocus();
            Time.timeScale = 0f;
            GameInput.LockCursor(false);
            if (Instance != null) Instance._pausedAt = Time.unscaledTime;
        }

        /// <summary>Closes the pause menu and resumes play.</summary>
        public static void Resume()
        {
            if (!_paused) return;
            if (_page == Page.Settings) SettingsMenu.Close();
            _paused = false;
            _page = Page.Main;
            Time.timeScale = 1f;
            GameInput.LockCursor(true);
        }

        private void Update()
        {
            // FPS (unscaled, smoothed over half a second).
            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f) { _fps = _fpsFrames / _fpsTimer; _fpsFrames = 0; _fpsTimer = 0f; }
            _shardPop = Mathf.MoveTowards(_shardPop, 1f, Time.unscaledDeltaTime * 3f);

            if (TitleScreen.Active) return; // the title owns the screen and the keys until the game starts
            if (Hidden) return;             // photo mode / cutscenes own the keys
            var input = GameInput.Current;
            bool select = PadSelectPressed();

            // F1 toggles help (the gamepad View button now opens the map instead).
            if (input.HelpPressed && !select) _showHelp = !_showHelp;
            if (_showHelp && Time.unscaledTime > _helpAutoHide && _helpAutoHide > 0f) { _showHelp = false; _helpAutoHide = -1f; }

            // The map.
            bool mapKey = MapKeyPressed() || select;
            if (MapScreen.IsOpen)
            {
                if (mapKey || input.PausePressed || MenuNav.Back) MapScreen.Close();
                return;
            }
            if (mapKey && !_paused && CanOpenMap())
            {
                MapScreen.Open();
                return;
            }

            // Pause menu: Esc / Start opens it; on the main page Esc / Start / B closes it. Sub-pages handle
            // their own Back (in OnGUI).
            if (!_paused)
            {
                if (input.PausePressed) Pause();
            }
            else if (_page == Page.Main && Time.unscaledTime > _pausedAt + 0.05f && (input.PausePressed || MenuNav.Back))
            {
                Resume();
            }
        }

        private static bool CanOpenMap()
        {
            if (MapScreen.Instance == null || DialogueBox.IsOpen || GameOverScreen.Active) return false;
            var pc = PlayerController.Instance;
            return pc != null && (pc.Health == null || !pc.Health.IsDead);
        }

        private static bool MapKeyPressed()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.M);
#else
            return false;
#endif
        }

        private static bool PadSelectPressed()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            return Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame;
#else
            return false;
#endif
        }

        // ------------------------------------------------------------ drawing

        private void EnsureStyles()
        {
            if (_big != null) return;
            _white = Texture2D.whiteTexture;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _big.normal.textColor = Color.white;
            _small = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            _small.normal.textColor = Color.white;
            _center = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            _box = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.UpperLeft, wordWrap = true };
            _box.normal.textColor = new Color(1f, 0.98f, 0.92f);
            _pill = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            _compass = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            _tiny = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, wordWrap = false, clipping = TextClipping.Overflow };
            // The Celtic typefaces (fall back to the built-in font when the GRFonts files are missing).
            CelticStyle.ApplyFont(_big, CelticFont.HeadingBold);
            CelticStyle.ApplyFont(_small, CelticFont.Body);
            CelticStyle.ApplyFont(_center, CelticFont.BodySemi);
            CelticStyle.ApplyFont(_box, CelticFont.Body);
            CelticStyle.ApplyFont(_pill, CelticFont.HeadingBold);
            CelticStyle.ApplyFont(_compass, CelticFont.HeadingBold);
            CelticStyle.ApplyFont(_tiny, CelticFont.BodySemi);
            _heading = CelticStyle.NewStyle(CelticFont.Heading, TextAnchor.MiddleLeft);
            _bossName = CelticStyle.NewStyle(CelticFont.Title, TextAnchor.MiddleCenter);
        }

        private void OnGUI()
        {
            if (TitleScreen.Active || PhotoMode.Active) return;
            GUI.depth = _paused ? -5 : 0; // the pause menu sits above the prompts and the objective line
            EnsureStyles();
            float s = Screen.height / 1080f;
            _big.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 26f * s * 1.15f, 12);
            _center.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 18f * s * 1.1f, 10);
            _box.fontSize = CelticStyle.FontPx(CelticFont.Body, 17f * s, 10);

            if (Hidden)
            {
                // Cutscenes keep only the captions and the centre message.
                DrawMessage(s);
                DrawCaption(s);
                return;
            }
            var player = PlayerController.Instance;

            float heartsRight = 24f * s;
            if (player != null && player.Health != null) heartsRight = DrawHearts(player.Health, s);
            float afterShards = DrawShards(heartsRight, s);
            DrawSongKeys(afterShards, s);
            DrawCompass(player, s);
            DrawWind(s);
            DrawHelix(s);
            DrawEnemyBars(player, s);
            DrawCombatMarkers(player, s);

            if (!MapScreen.IsOpen) DrawMessage(s);
            DrawCaption(s);

            if (!GameInput.CursorLocked && !IsMenuOpen)
                Shadowed(new Rect(0, Screen.height - 40f * s, Screen.width, 30f * s), "Click the game to control the camera with the mouse", _center, 0.8f);

            if (GameSettings.ShowFps) DrawFps(s);
            if (_showHelp && !IsMenuOpen) DrawHelp(s);
            if (_paused) DrawPause(s);
        }

        /// <summary>The centre message, scaled by the text-size setting; with captions on it sits on a dark plate.</summary>
        private void DrawMessage(float s)
        {
            if (string.IsNullOrEmpty(_message) || Time.unscaledTime >= _messageUntil) return;
            float a = Mathf.Clamp01((_messageUntil - Time.unscaledTime) * 2f);
            float ts = GameSettings.TextScale;
            int size = _big.fontSize;
            _big.fontSize = Mathf.Max(12, Mathf.RoundToInt(size * ts));
            float h = 110f * s * ts;
            var r = new Rect(Screen.width * 0.15f, Screen.height * 0.68f, Screen.width * 0.7f, h);
            if (GameSettings.Captions)
            {
                // A dark enamel plate with a fine gold rule, so the line reads over a bright sky.
                Vector2 sz = _big.CalcSize(CelticStyle.Temp(_message));
                float tw = Mathf.Min(r.width, sz.x + 64f * s);
                float th = Mathf.Min(r.height, _big.CalcHeight(CelticStyle.Temp(_message), r.width) + 22f * s);
                var plate = new Rect(r.center.x - tw * 0.5f, r.center.y - th * 0.5f, tw, th);
                CelticStyle.Round(plate, new Color(0.02f, 0.04f, 0.09f, 0.62f * a), 12f * s);
                CelticStyle.Outline(CelticStyle.Inset(plate, 3f * s), new Color(CelticStyle.Gold.r, CelticStyle.Gold.g, CelticStyle.Gold.b, 0.45f * a), Mathf.Max(1f, 1.2f * s), 10f * s);
            }
            var oldCol = _big.normal.textColor;
            _big.normal.textColor = new Color(1f, 0.92f, 0.70f, 1f);
            Shadowed(r, _message, _big, a);
            _big.normal.textColor = oldCol;
            _big.fontSize = size;
        }

        /// <summary>Sound captions (accessibility): a small bracketed line low on the screen, above the dialogue box.</summary>
        private void DrawCaption(float s)
        {
            if (!GameSettings.Captions || string.IsNullOrEmpty(_caption) || Time.unscaledTime >= _captionUntil) return;
            float a = Mathf.Clamp01((_captionUntil - Time.unscaledTime) * 2f);
            float ts = GameSettings.TextScale;
            int size = _center.fontSize;
            _center.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 23f * s * ts, 10);
            Vector2 sz = _center.CalcSize(CelticStyle.Temp(_caption));
            float w = Mathf.Min(sz.x + 48f * s, Screen.width - 40f * s), h = sz.y + 16f * s;
            float y = DialogueBox.IsOpen ? Screen.height - (46f + 200f * ts + 40f) * s - h : Screen.height * 0.86f;
            var r = new Rect(Screen.width * 0.5f - w * 0.5f, y, w, h);
            CelticStyle.Round(r, new Color(0.01f, 0.02f, 0.05f, 0.72f * a), 10f * s);
            CelticStyle.Outline(CelticStyle.Inset(r, 2.5f * s), new Color(CelticStyle.Gold.r, CelticStyle.Gold.g, CelticStyle.Gold.b, 0.4f * a), Mathf.Max(1f, 1f * s), 8f * s);
            var c = _center.normal.textColor;
            _center.normal.textColor = new Color(1f, 0.97f, 0.86f, a);
            GUI.Label(r, _caption, _center);
            _center.normal.textColor = c;
            _center.fontSize = size;
        }

        private void Shadowed(Rect r, string text, GUIStyle style, float alpha)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.6f * alpha);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            style.normal.textColor = new Color(c.r, c.g, c.b, alpha);
            GUI.Label(r, text, style);
            style.normal.textColor = c;
        }

        private void Fill(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = prev;
        }

        /// <summary>Draws the hearts; returns the x just right of the last one.</summary>
        private float DrawHearts(Health h, float s)
        {
            int hearts = h.MaxQuarters / Health.QuartersPerHeart;
            float size = 40f * s;
            float right = 24f * s;
            // On the last heart it beats softly.
            bool low = h.Quarters > 0 && h.Quarters <= Health.QuartersPerHeart;
            float beat = low ? 1f + 0.07f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f)), 6f) : 1f;
            for (int i = 0; i < hearts; i++)
            {
                int q = Mathf.Clamp(h.Quarters - i * Health.QuartersPerHeart, 0, Health.QuartersPerHeart);
                var r = new Rect(20f * s + i * (size + 2f * s), 20f * s, size, size);
                // A knot-rimmed gold heart; its ruby fills in quarters, left to right.
                float k = (low && i == 0) ? beat : 1f;
                var hr = new Rect(r.center.x - size * 0.5f * k, r.center.y - size * 0.5f * k, size * k, size * k);
                CelticStyle.Heart(hr, q / (float)Health.QuartersPerHeart, 1f);
                right = r.xMax;
            }
            return right;
        }

        /// <summary>The permanent song-shard counter: a small pill right of the hearts.</summary>
        private float DrawShards(float afterHearts, float s)
        {
            if (_shownShards < 0) _shownShards = Pickup.Shards;
            int n = Pickup.Shards;
            float pop = 1f + Mathf.Sin(Mathf.Clamp01(_shardPop) * Mathf.PI) * 0.18f;
            _pill.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 24f * s, 11);
            string text = n.ToString();
            Vector2 ts = _pill.CalcSize(CelticStyle.Temp(text));
            float h = 40f * s * pop;
            float w = (ts.x + 70f * s) * pop;
            var r = new Rect(afterHearts + 14f * s, 20f * s + (40f * s - h) * 0.5f, w, h);
            if (_shardPop < 1f) CelticStyle.Halo(r, 10f * s, new Color(0.55f, 0.88f, 1f, 0.5f * (1f - _shardPop)));
            CelticStyle.Plate(r, CelticPlate.Normal, s, 0.92f);

            // Shard icon: a pale-blue crystal lozenge in a gold setting, with a glint.
            float d = 19f * s * pop;
            var c = new Vector2(r.x + 24f * s * pop, r.center.y);
            var mat = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, c);
            PromptDraw.Round(new Rect(c.x - d * 0.5f - 3.5f * s, c.y - d * 0.5f - 3.5f * s, d + 7f * s, d + 7f * s), new Color(0.06f, 0.04f, 0.03f, 0.95f), 4f * s);
            PromptDraw.Round(new Rect(c.x - d * 0.5f - 2f * s, c.y - d * 0.5f - 2f * s, d + 4f * s, d + 4f * s), CelticStyle.Gold, 3.5f * s);
            PromptDraw.Round(new Rect(c.x - d * 0.5f, c.y - d * 0.5f, d, d), new Color(0.50f, 0.85f, 1f, 1f), 2.5f * s);
            PromptDraw.Round(new Rect(c.x - d * 0.5f, c.y - d * 0.5f, d * 0.5f, d), new Color(0.80f, 0.96f, 1f, 0.55f), 2f * s);
            PromptDraw.Round(new Rect(c.x - d * 0.38f, c.y - d * 0.38f, d * 0.3f, d * 0.3f), new Color(1f, 1f, 1f, 0.9f), 1.5f * s);
            GUI.matrix = mat;

            var lr = new Rect(c.x + 20f * s * pop, r.y, ts.x + 6f * s, r.height);
            _pill.normal.textColor = new Color(0f, 0f, 0f, 0.5f);
            GUI.Label(new Rect(lr.x + 2f * s, lr.y + 2f * s, lr.width, lr.height), text, _pill);
            _pill.normal.textColor = CelticStyle.GoldLight;
            GUI.Label(lr, text, _pill);
            return r.xMax;
        }

        /// <summary>The four Song Keys beside the shard counter: a little key per note, lit in its colour once found.</summary>
        private void DrawSongKeys(float x, float s)
        {
            if (!SongKey.AnyInScene) return;
            float h = 40f * s;
            var r = new Rect(x + 10f * s, 20f * s, 108f * s, h);
            CelticStyle.Plate(r, CelticPlate.Normal, s, 0.92f);
            for (int i = 0; i < 4; i++)
            {
                var b = Bases.All[i];
                bool have = SongKey.Has(b);
                Color c = have ? GameSettings.HelixColor(b) : new Color(0.35f, 0.38f, 0.48f, 0.7f);
                Color bronze = have ? CelticStyle.Gold : new Color(0.3f, 0.32f, 0.4f, 0.7f);
                float cx = r.x + 24f * s + i * 20f * s, top = r.y + 7f * s;
                if (have) PromptDraw.Round(new Rect(cx - 7.5f * s, top - 1.5f * s, 15f * s, 15f * s), new Color(0.06f, 0.04f, 0.03f, 0.9f), 7.5f * s);
                PromptDraw.Round(new Rect(cx - 6f * s, top, 12f * s, 12f * s), bronze, 6f * s);
                PromptDraw.Round(new Rect(cx - 3.5f * s, top + 2.5f * s, 7f * s, 7f * s), c, 3.5f * s);
                PromptDraw.Round(new Rect(cx - 2f * s, top + 11f * s, 4f * s, 16f * s), c, 1.5f * s);
                PromptDraw.Round(new Rect(cx + 2f * s, top + 19f * s, 5f * s, 3f * s), bronze, 1f * s);
                PromptDraw.Round(new Rect(cx + 2f * s, top + 24f * s, 5f * s, 3f * s), bronze, 1f * s);
            }
        }

        private readonly List<(Vector3 pos, Color col, string label)> _marks = new List<(Vector3, Color, string)>(4);

        /// <summary>A strip at the top centre: N/E/S/W and ticks for the view direction, plus landmarks.</summary>
        private void DrawCompass(PlayerController player, float s)
        {
            var tpc = ThirdPersonCamera.Instance;
            var cam = Camera.main;
            if (tpc == null && cam == null) return;
            float yaw = tpc != null ? tpc.Yaw : cam.transform.eulerAngles.y;
            if (cam != null && tpc != null && (tpc.InCinematic || !tpc.enabled)) yaw = cam.transform.eulerAngles.y;

            float w = Mathf.Min(560f * s, Screen.width * 0.42f), h = 40f * s;
            var r = new Rect(Screen.width * 0.5f - w * 0.5f, 18f * s, w, h);
            // A bronze astrolabe strip: an engraved rim around a dark scale.
            CelticStyle.CompassStrip(r, 0.95f);
            float half = w * 0.5f - 30f * s;
            float cx = r.center.x;
            const float span = 90f;

            for (int deg = 0; deg < 360; deg += 15)
            {
                float rel = Mathf.DeltaAngle(yaw, deg);
                if (Mathf.Abs(rel) > span) continue;
                float x = cx + rel / span * half;
                float fade = 1f - Mathf.Pow(Mathf.Abs(rel) / span, 2f);
                if (deg % 90 == 0)
                {
                    string l = deg == 0 ? "N" : deg == 90 ? "E" : deg == 180 ? "S" : "W";
                    _compass.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 22f * s, 10);
                    Color c = deg == 0 ? new Color(1f, 0.50f, 0.42f, fade) : new Color(CelticStyle.GoldLight.r, CelticStyle.GoldLight.g, CelticStyle.GoldLight.b, fade);
                    var lr = new Rect(x - 20f * s, r.y, 40f * s, h);
                    _compass.normal.textColor = new Color(0f, 0f, 0f, 0.5f * fade);
                    GUI.Label(new Rect(lr.x + 1.5f * s, lr.y + 1.5f * s, lr.width, lr.height), l, _compass);
                    _compass.normal.textColor = c;
                    GUI.Label(lr, l, _compass);
                }
                else
                {
                    float th = (deg % 45 == 0 ? 14f : 8f) * s;
                    if (deg % 45 == 0) CelticStyle.Diamond(new Vector2(x, r.center.y), 8f * s, 0.85f * fade);
                    else PromptDraw.Round(new Rect(x - 1f * s, r.center.y - th * 0.5f, 2f * s, th), new Color(0.94f, 0.75f, 0.38f, 0.7f * fade), 1f * s);
                }
            }

            // The lubber mark: a ruby set in the rim at the centre.
            float gd = 16f * s;
            CelticStyle.Gem(new Rect(cx - gd * 0.5f, r.y - gd * 0.45f, gd, gd), CelticGem.Ruby, 1f, 0.25f);
            PromptDraw.Round(new Rect(cx - 1f * s, r.y + gd * 0.55f, 2f * s, r.height - gd * 0.55f - 9f * s), new Color(1f, 0.5f, 0.42f, 0.55f), 1f * s);

            // Landmarks (skipped when missing).
            if (player == null) return;
            _marks.Clear();
            var wardenT = MapLandmarks.Warden;
            if (wardenT != null)
            {
                var wc = wardenT.GetComponent<GreyWarden>();
                if (wc == null || wc.Current != GreyWarden.State.Freed) _marks.Add((wardenT.position, new Color(0.72f, 0.42f, 0.95f), "Warden"));
            }
            var boat = MapLandmarks.Boat;
            if (boat != null && !player.IsOnBoat) _marks.Add((boat.position, new Color(0.85f, 0.62f, 0.35f), "Boat"));
            var far = MapLandmarks.FarIsland;
            if (far != null) _marks.Add((MapLandmarks.TryFarBounds(out var fb) ? fb.center : far.position, new Color(0.40f, 0.85f, 0.65f), "Isle"));

            Vector3 p = player.transform.position;
            _tiny.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 15f * s * CelticStyle.SoftScale(0.5f), 8);
            _tiny.alignment = TextAnchor.UpperCenter;
            foreach (var m in _marks)
            {
                Vector3 d = m.pos - p; d.y = 0f;
                float dist = d.magnitude;
                if (dist < 3f) continue;
                float bearing = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float rel = Mathf.DeltaAngle(yaw, bearing);
                bool edge = Mathf.Abs(rel) > span;
                rel = Mathf.Clamp(rel, -span, span);
                float x = cx + rel / span * half;
                float dot = (edge ? 9f : 13f) * s;
                float a = edge ? 0.55f : 1f;
                var dr = new Rect(x - dot * 0.5f, r.yMax + 4f * s, dot, dot);
                var mat = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, dr.center);
                PromptDraw.Round(new Rect(dr.x - 3.5f * s, dr.y - 3.5f * s, dr.width + 7f * s, dr.height + 7f * s), new Color(0.06f, 0.04f, 0.03f, 0.8f * a), 3.5f * s);
                PromptDraw.Round(new Rect(dr.x - 2f * s, dr.y - 2f * s, dr.width + 4f * s, dr.height + 4f * s), new Color(0.94f, 0.75f, 0.38f, a), 3f * s);
                PromptDraw.Round(dr, new Color(m.col.r, m.col.g, m.col.b, a), 2f * s);
                GUI.matrix = mat;
                if (!edge)
                {
                    string label = m.label + "  " + Mathf.RoundToInt(dist) + "m";
                    var lr = new Rect(x - 60f * s, dr.yMax + 3f * s, 120f * s, 20f * s);
                    _tiny.normal.textColor = new Color(0f, 0f, 0f, 0.55f);
                    GUI.Label(new Rect(lr.x + 1f, lr.y + 1f, lr.width, lr.height), label, _tiny);
                    _tiny.normal.textColor = new Color(m.col.r * 0.4f + 0.6f, m.col.g * 0.4f + 0.6f, m.col.b * 0.4f + 0.6f, 1f);
                    GUI.Label(lr, label, _tiny);
                }
            }
        }

        private void DrawWind(float s)
        {
            var wind = WindSystem.Instance;
            var cam = ThirdPersonCamera.Instance;
            if (wind == null || cam == null) return;
            float size = 90f * s;
            var center = new Vector2(Screen.width - 24f * s - size * 0.5f, 24f * s + size * 0.5f);
            // A bronze dial with an engraved scale; the wind runs across it as a trail of gold beads.
            CelticStyle.Dial(new Rect(center.x - size / 2, center.y - size / 2, size, size), 0.95f);
            // Arrow relative to camera yaw.
            float rel = (wind.windYaw - cam.Yaw) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Sin(rel), -Mathf.Cos(rel));
            for (int i = 0; i < 9; i++)
            {
                float u = i / 8f;
                var p = center + dir * Mathf.Lerp(-size * 0.3f, size * 0.32f, u);
                float d = Mathf.Lerp(5f, 11f, u) * s;
                PromptDraw.Round(new Rect(p.x - d / 2 - 1.5f * s, p.y - d / 2 - 1.5f * s, d + 3f * s, d + 3f * s), new Color(0.06f, 0.04f, 0.03f, 0.7f * Mathf.Lerp(0.35f, 1f, u)), d * 0.5f + 1.5f * s);
                PromptDraw.Round(new Rect(p.x - d / 2, p.y - d / 2, d, d), new Color(1f, 0.91f, 0.64f, Mathf.Lerp(0.35f, 1f, u)), d * 0.5f);
            }
            int oldSize = _compass.fontSize;
            _compass.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 17f * s, 9);
            var oldCol = _compass.normal.textColor;
            _compass.normal.textColor = CelticStyle.GoldLight;
            Shadowed(new Rect(center.x - size / 2, center.y + size / 2 + 2f * s, size, 24f * s), "WIND", _compass, 0.9f);
            _compass.normal.textColor = oldCol;
            _compass.fontSize = oldSize;
        }

        private void DrawHelix(float s)
        {
            var helix = HelixController.Instance;
            var session = GameSession.Instance;
            if (helix == null || session == null) return;

            // Beat pulse: a small dot at the bottom centre that flashes on every beat.
            float phase = session.Beat.BeatPhase;
            float pulse = Mathf.Pow(1f - phase, 6f);
            float ps = (16f + 10f * pulse) * s;
            PromptDraw.Round(new Rect(Screen.width * 0.5f - ps / 2, Screen.height - 70f * s - ps / 2, ps, ps), new Color(1f, 0.95f, 0.7f, 0.25f + 0.6f * pulse * (helix.IsOut ? 1f : 0.4f)), ps * 0.5f);

            if (!helix.IsOut) return;

            // Keys and their bindings.
            string[] keys = { "1 / J", "2 / K", "3 / L", "4 / ;" };
            float w = 120f * s, h = 54f * s;
            float x0 = Screen.width * 0.5f - 2f * (w + 10f * s);
            for (int k = 0; k < 4; k++)
            {
                var b = Bases.All[k];
                var r = new Rect(x0 + k * (w + 10f * s), Screen.height - 170f * s, w, h);
                HelixSymbols.DrawKey(r, b, s, $"{b}   [{keys[k]}]");
            }

            // Recently played notes (with their shape symbols in colour-blind mode).
            var recent = helix.RecentNotes;
            if (GameSettings.ColorblindHelix && recent.Count > 0)
            {
                float d = 26f * s, gapN = 12f * s;
                float total = recent.Count * (d + gapN) - gapN;
                float nx = Screen.width * 0.5f - total * 0.5f;
                for (int i = 0; i < recent.Count; i++)
                {
                    var nr = new Rect(nx + i * (d + gapN), Screen.height - 222f * s, d, d);
                    HelixSymbols.DrawSymbol(new Rect(nr.x - 2f * s, nr.y - 2f * s, nr.width + 4f * s, nr.height + 4f * s), recent[i].note, new Color(0f, 0f, 0f, 0.55f));
                    HelixSymbols.DrawSymbol(nr, recent[i].note, GameSettings.HelixColor(recent[i].note));
                }
            }
            else
            {
                var sb = new System.Text.StringBuilder();
                foreach (var n in recent) sb.Append(n.note).Append(' ');
                Shadowed(new Rect(0, Screen.height - 230f * s, Screen.width, 40f * s), sb.ToString(), _big, 1f);
            }

            // Song list with progress hints, on a small knotwork panel.
            var list = new System.Text.StringBuilder();
            foreach (var song in session.Songs.Known)
            {
                int prog = session.Songs.PrefixProgress(song);
                list.Append(prog > 0 ? "> " : "   ").Append(song.DisplayName).Append("   ").Append(song.Notation).Append('\n');
            }
            float lineH = _box.fontSize * 1.3f;
            var box = new Rect(24f * s, Screen.height * 0.35f, 400f * s, 84f * s + lineH * session.Songs.Known.Count);
            CelticStyle.Panel(box, s, 0.9f, 1f, 12f * s);
            _heading.fontSize = CelticStyle.FontPx(CelticFont.Heading, 21f * s, 10);
            _heading.alignment = TextAnchor.MiddleCenter;
            CelticStyle.ShadowText(new Rect(box.x, box.y + 16f * s, box.width, 30f * s), "Songs you know", _heading, CelticStyle.GoldLight, 2f * s);
            CelticStyle.Divider(box.center.x, box.y + 50f * s, box.width - 70f * s, s * 0.75f, 0.9f);
            GUI.Label(new Rect(box.x + 24f * s, box.y + 62f * s, box.width - 48f * s, box.height - 72f * s), list.ToString(), _box);
        }

        private void Panel(Rect r, float s, float alpha)
        {
            CelticStyle.Panel(r, s, alpha, 1f, 14f * s);
        }

        private void DrawCombatMarkers(PlayerController player, float s)
        {
            var cam = Camera.main;
            if (player == null || cam == null) return;

            if (player.CurrentLockTarget != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(player.CurrentLockTarget.MarkerPosition);
                if (sp.z > 0f)
                {
                    float d = 18f * s;
                    var r = new Rect(sp.x - d / 2, Screen.height - sp.y - d / 2, d, d);
                    var mat = GUI.matrix;
                    GUIUtility.RotateAroundPivot(45f, r.center);
                    PromptDraw.Round(new Rect(r.x - 2f * s, r.y - 2f * s, r.width + 4f * s, r.height + 4f * s), new Color(0.2f, 0.12f, 0f, 0.7f), 4f * s);
                    PromptDraw.Round(r, new Color(1f, 0.85f, 0.2f, 0.95f), 3f * s);
                    GUI.matrix = mat;
                    // A slowly turning triskele ring around the marker.
                    float tk = d * 2.3f;
                    CelticStyle.Triskele(new Rect(r.center.x - tk * 0.5f, r.center.y - tk * 0.5f, tk, tk), Time.unscaledTime * 60f, new Color(1f, 1f, 1f, 0.55f));
                }
            }

            var parry = EnemyRegistry.ParryPromptNear(player.transform.position, 4.2f);
            if (parry != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(parry.ParryPosition + Vector3.up * 2.9f);
                if (sp.z > 0f)
                {
                    var oldCol = _big.normal.textColor;
                    _big.normal.textColor = CelticStyle.GoldLight;
                    Shadowed(new Rect(sp.x - 160f * s, Screen.height - sp.y - 30f * s, 320f * s, 50f * s), "PARRY! (attack now)", _big, 1f);
                    _big.normal.textColor = oldCol;
                }
            }
        }

        /// <summary>
        /// Small bars over enemies you've hurt, and a big named bar near the top of the screen for a boss
        /// (under the compass). Each bar keeps a trailing "recent damage" segment that drains after the hit.
        /// </summary>
        private readonly Dictionary<IEnemyStatus, float> _trail = new Dictionary<IEnemyStatus, float>();

        private void DrawEnemyBars(PlayerController player, float s)
        {
            var cam = Camera.main;
            if (player == null || cam == null) return;
            IEnemyStatus boss = null;
            foreach (var e in EnemyRegistry.All)
            {
                if (e == null) continue;
                if (!_trail.TryGetValue(e, out float trail)) trail = e.Health01;
                trail = trail > e.Health01 ? Mathf.MoveTowards(trail, e.Health01, Time.unscaledDeltaTime * 0.35f) : e.Health01;
                _trail[e] = trail;
                if (!e.ShowBar) continue;
                if (e.IsBoss) { boss = e; continue; }
                Vector3 wp = e.BarPosition;
                if ((wp - player.transform.position).sqrMagnitude > 30f * 30f) continue;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f) continue;
                float w = 84f * s, h = 9f * s;
                var r = new Rect(sp.x - w / 2, Screen.height - sp.y - h / 2, w, h);
                Bar(r, e.Health01, trail, new Color(0.95f, 0.34f, 0.3f), s);
            }
            if (boss != null)
            {
                _trail.TryGetValue(boss, out float bt);
                float w = Mathf.Min(760f * s, Screen.width * 0.6f), h = 18f * s;
                var r = new Rect(Screen.width * 0.5f - w / 2, 150f * s, w, h);
                // The name in engraved Uncial lettering, the bar capped with knot medallions.
                _bossName.fontSize = CelticStyle.FontPx(CelticFont.Title, 30f * s * CelticStyle.SoftScale(0.5f), 12);
                CelticStyle.TitleText(new Rect(r.x, r.y - 40f * s, w, 34f * s), boss.DisplayName, _bossName, s, 1f, 2f * s, false);
                Bar(r, boss.Health01, bt, new Color(0.86f, 0.3f, 0.95f), s);
                float m = h * 2.1f;
                CelticStyle.Medallion(new Rect(r.x - m * 0.75f, r.center.y - m * 0.5f, m, m), 1f);
                CelticStyle.Medallion(new Rect(r.xMax - m * 0.25f, r.center.y - m * 0.5f, m, m), 1f);
            }
        }

        private void Bar(Rect r, float value, float trail, Color fill, float s)
        {
            float b = Mathf.Max(1f, 2f * s);
            float rad = r.height * 0.5f;
            // A thin gold rim around a dark groove.
            PromptDraw.Round(new Rect(r.x - b * 2f, r.y - b * 2f, r.width + 4 * b, r.height + 4 * b), new Color(0.06f, 0.04f, 0.03f, 0.75f), rad + b * 2f);
            PromptDraw.Round(new Rect(r.x - b, r.y - b, r.width + 2 * b, r.height + 2 * b), new Color(0.58f, 0.38f, 0.14f, 0.95f), rad + b);
            PromptDraw.Round(r, new Color(0.06f, 0.05f, 0.09f, 0.92f), rad);
            if (trail > 0f) PromptDraw.Round(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * trail), r.height), new Color(1f, 0.92f, 0.75f, 0.85f), rad);
            if (value > 0f)
            {
                PromptDraw.Round(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * value), r.height), fill, rad);
                PromptDraw.Round(new Rect(r.x + 2f, r.y + 1f, Mathf.Max(0f, r.width * value - 4f), r.height * 0.35f), new Color(1f, 1f, 1f, 0.22f), rad * 0.5f); // sheen
            }
        }

        private void DrawFps(float s)
        {
            _tiny.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 17f * s, 9);
            _tiny.alignment = TextAnchor.MiddleRight;
            string t = Mathf.RoundToInt(_fps) + " FPS";
            var r = new Rect(Screen.width - 150f * s, 150f * s, 126f * s, 24f * s);
            PromptDraw.Round(new Rect(r.x + 40f * s, r.y, r.width - 40f * s, r.height), new Color(0.02f, 0.03f, 0.07f, 0.45f), 10f * s);
            _tiny.normal.textColor = _fps >= 55f ? new Color(0.7f, 1f, 0.75f) : _fps >= 30f ? new Color(1f, 0.92f, 0.6f) : new Color(1f, 0.6f, 0.55f);
            GUI.Label(new Rect(r.x, r.y, r.width - 10f * s, r.height), t, _tiny);
        }

        private void DrawHelp(float s)
        {
            string text =
                "GOD'S RHYTHM - controls   (F1 to hide/show)\n\n" +
                ControlsPage.Text + "\n\n" +
                "Try: answer the singing stone, play the Song of Breath (G A C  C A G)\n" +
                "to turn the wind, then sail. Free the grey husks.\n" +
                "Wisps: swing at their silence orbs to bat them back (on the beat = faster).";
            var r = new Rect(Screen.width - 700f * s, Screen.height - 610f * s, 670f * s, 580f * s);
            Panel(r, s, 0.9f);
            var tr = new Rect(r.x + 32f * s, r.y + 28f * s, r.width - 64f * s, r.height - 52f * s);
            int size = _box.fontSize;
            _box.fontSize = CelticStyle.FontPx(CelticFont.Body, 17f * s * GameSettings.TextScale, 10);
            CelticStyle.FitHeight(_box, text, tr.width, tr.height, 9);
            GUI.Label(tr, text, _box);
            _box.fontSize = size;
        }

        private void DrawPause(float s)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.02f, 0.05f, 0.58f));
            switch (_page)
            {
                case Page.Settings:
                    if (SettingsMenu.Draw(s)) { SettingsMenu.Close(); _page = Page.Main; MenuWidgets.ResetFocus(); MenuNav.ConsumeBack(); }
                    return;
                case Page.Controls:
                    if (ControlsPage.Draw(s)) { _page = Page.Main; MenuWidgets.ResetFocus(); MenuNav.ConsumeBack(); }
                    return;
            }

            float w = 460f * s, rowH = 60f * s, gap = 12f * s;
            string objective = QuestTracker.Current;
            float extra = string.IsNullOrEmpty(objective) ? 0f : 40f * s;
            float h = 130f * s + extra + 5f * (rowH + gap) + 20f * s;
            var r = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.5f - h * 0.5f, w, h);
            MenuWidgets.Panel(r, s);
            MenuWidgets.Title(new Rect(r.x, r.y + 20f * s, r.width, 56f * s), "Paused", s);
            if (extra > 0f)
            {
                // The current objective, in italic under the title's divider.
                var oldFont = _center.font;
                var oldStyle = _center.fontStyle;
                int oldSize = _center.fontSize;
                CelticStyle.ApplyFont(_center, CelticFont.Italic);
                _center.fontSize = CelticStyle.FontPx(CelticFont.Italic, 21f * s * CelticStyle.SoftScale(0.5f), 10);
                CelticStyle.FitWidth(_center, objective, r.width - 70f * s, 9);
                _center.normal.textColor = new Color(1f, 0.88f, 0.62f);
                Shadowed(new Rect(r.x + 20f * s, r.y + 94f * s, r.width - 40f * s, 30f * s), objective, _center, MenuWidgets.OpenT);
                _center.normal.textColor = Color.white;
                _center.font = oldFont;
                _center.fontStyle = oldStyle;
                _center.fontSize = oldSize;
            }

            float x = r.x + 50f * s, bw = r.width - 100f * s;
            float y = r.y + 110f * s + extra;
            MenuWidgets.Begin();
            bool resume = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Resume", s, accent: true); y += rowH + gap;
            bool settings = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Settings", s); y += rowH + gap;
            bool controls = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Controls", s); y += rowH + gap;
            bool photo = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Photo mode", s, enabled: PhotoMode.CanEnter(ignorePause: true)); y += rowH + gap;
            bool quit = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Quit", s);
            MenuWidgets.End();

            if (resume) Resume();
            else if (photo)
            {
                Resume();
                PhotoMode.Enter();
            }
            else if (settings) { _page = Page.Settings; SettingsMenu.Open(); }
            else if (controls) { _page = Page.Controls; MenuWidgets.ResetFocus(); }
            else if (quit)
            {
                GameSettings.Save();
                if (SaveSystem.Instance != null && SaveSystem.Loaded) SaveSystem.Instance.Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }
    }

    /// <summary>
    /// Helix note keys and their accessibility shapes (A circle, T triangle, C square, G diamond), drawn
    /// with plain IMGUI quads so they never depend on font glyphs. Colours follow
    /// <see cref="GameSettings.HelixColor"/>; shapes show only in colour-blind mode.
    /// </summary>
    public static class HelixSymbols
    {
        private static GUIStyle _label;

        /// <summary>A rounded note key in its colour, with the shape symbol (colour-blind mode) and a label.</summary>
        public static void DrawKey(Rect r, Base b, float s, string label)
        {
            Color c = GameSettings.HelixColor(b);
            // An enamel key in the note's colour, set in a gold rim like the Helix's rungs.
            PromptDraw.Round(new Rect(r.x - 4f * s, r.y - 4f * s, r.width + 8f * s, r.height + 8f * s), new Color(0.06f, 0.04f, 0.03f, 0.85f), 15f * s);
            PromptDraw.Round(new Rect(r.x - 2.5f * s, r.y - 2.5f * s, r.width + 5f * s, r.height + 5f * s), CelticStyle.Gold, 14f * s);
            PromptDraw.Round(new Rect(r.x - 0.5f * s, r.y - 0.5f * s, r.width + 1f * s, r.height + 1f * s), new Color(0.06f, 0.04f, 0.03f, 0.9f), 12.5f * s);
            PromptDraw.Round(r, new Color(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f, 0.95f), 12f * s);
            PromptDraw.Round(new Rect(r.x + 3f * s, r.y + 2.5f * s, r.width - 6f * s, r.height * 0.55f), new Color(Mathf.Min(1f, c.r * 1.1f), Mathf.Min(1f, c.g * 1.1f), Mathf.Min(1f, c.b * 1.1f), 0.9f), 10f * s);
            PromptDraw.Round(new Rect(r.x + 8f * s, r.y + 4f * s, r.width - 16f * s, r.height * 0.18f), new Color(1f, 1f, 1f, 0.22f), 5f * s);
            Rect textRect = r;
            if (GameSettings.ColorblindHelix)
            {
                float d = Mathf.Min(r.height * 0.56f, 30f * s);
                var sr = new Rect(r.x + 10f * s, r.center.y - d * 0.5f, d, d);
                // A dark disc behind a white shape reads on every key colour.
                PromptDraw.Round(new Rect(sr.x - 4f * s, sr.y - 4f * s, sr.width + 8f * s, sr.height + 8f * s), new Color(0.05f, 0.05f, 0.1f, 0.75f), (d + 8f * s) * 0.5f);
                DrawSymbol(sr, b, Color.white);
                textRect = new Rect(sr.xMax + 2f * s, r.y, r.xMax - sr.xMax - 4f * s, r.height);
            }
            if (_label == null) _label = CelticStyle.NewStyle(CelticFont.HeadingBold, TextAnchor.MiddleCenter);
            _label.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 19f * s * CelticStyle.SoftScale(0.4f), 10);
            if (GameSettings.ColorblindHelix && textRect.width < 80f * s) _label.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 16f * s, 9);
            CelticStyle.FitWidth(_label, label, textRect.width - 6f * s, 8);
            var old = _label.normal.textColor;
            _label.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(textRect.x + 2f, textRect.y + 2f, textRect.width, textRect.height), label, _label);
            _label.normal.textColor = Color.white;
            GUI.Label(textRect, label, _label);
            _label.normal.textColor = old;
        }

        /// <summary>The note's shape filling the rect: A circle, T triangle, C square, G diamond.</summary>
        public static void DrawSymbol(Rect r, Base b, Color c)
        {
            switch (b)
            {
                case Base.A:
                    PromptDraw.Round(r, c, r.width * 0.5f);
                    break;
                case Base.T:
                {
                    // Stacked strips make a crisp upward triangle.
                    const int rows = 10;
                    float rh = r.height / rows;
                    var prev = GUI.color;
                    GUI.color = c;
                    for (int i = 0; i < rows; i++)
                    {
                        float w = r.width * (i + 1f) / rows;
                        GUI.DrawTexture(new Rect(r.center.x - w * 0.5f, r.y + i * rh, w, rh + 0.5f), Texture2D.whiteTexture);
                    }
                    GUI.color = prev;
                    break;
                }
                case Base.C:
                {
                    float inset = r.width * 0.08f;
                    PromptDraw.Round(new Rect(r.x + inset, r.y + inset, r.width - 2f * inset, r.height - 2f * inset), c, r.width * 0.08f);
                    break;
                }
                default:
                {
                    var mat = GUI.matrix;
                    float k = r.width * 0.70f;
                    GUIUtility.RotateAroundPivot(45f, r.center);
                    PromptDraw.Round(new Rect(r.center.x - k * 0.5f, r.center.y - k * 0.5f, k, k), c, k * 0.1f);
                    GUI.matrix = mat;
                    break;
                }
            }
        }
    }
}
