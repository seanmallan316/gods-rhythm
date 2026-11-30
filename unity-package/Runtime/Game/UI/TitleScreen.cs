using UnityEngine;
using UnityEngine.SceneManagement;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Opening title: the camera glides around the island while the logo fades in, then a menu offers
    /// Continue (when a save exists), New Game (wipes the save), Settings and Quit. Starting sweeps the
    /// shot down into the gameplay camera behind Asa; New Game instead fades the title and hands the camera
    /// to the <see cref="IntroCutscene"/>. Player input stays locked until then. Runs after
    /// the gameplay camera so it can override and then blend out of it.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class TitleScreen : MonoBehaviour
    {
        public static bool Active { get; private set; }

        public string title = "GOD'S RHYTHM";
        public string subtitle = "Every heart holds a song";
        [Tooltip("The flyover circles this point.")]
        public Vector3 orbitCenter = new Vector3(-1f, 6f, -26f); // the village (the island grew round it)
        public float orbitRadius = 45f;
        [Tooltip("Above the orbit centre: clears the village cliffs (~30 m) and the first hills.")]
        public float orbitHeight = 34f;
        [Tooltip("Degrees per second.")]
        public float orbitSpeed = 4f;
        public float blendSeconds = 1.8f;
        [Tooltip("Seconds after the title appears before the menu fades in.")]
        public float menuDelay = 1.6f;

        // Survives the scene reload that New Game does, so the fresh scene skips straight into play.
        private static bool _autoStart;
        // New Game (not Continue): play the intro cutscene once the title has faded.
        private static bool _introPending;

        [Tooltip("Play the intro cutscene on New Game.")]
        public bool playIntro = true;
        private bool _toIntro;

        private enum Page { Main, Settings, ConfirmNew }

        private Camera _cam;
        private ThirdPersonCamera _gameplayCam;
        private float _t, _blend = -1f, _fade, _menuT;
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private GUIStyle _titleStyle, _subStyle, _promptStyle;
        private Texture2D _vignette;
        private Page _page = Page.Main;
        private bool _startRequested;

        private void Start()
        {
            _cam = Camera.main;
            if (_cam == null) { enabled = false; return; }
            _gameplayCam = _cam.GetComponent<ThirdPersonCamera>();
            Active = true;
            SetPlayerLocked(true);
            _vignette = MakeVignette(128);
            MenuWidgets.ResetFocus();
            if (_autoStart)
            {
                _autoStart = false;
                _startRequested = true;
            }
        }

        private void OnDisable()
        {
            Active = false;
        }

        /// <summary>Start playing as if Continue (or the first New Game) was chosen: used by the benchmark mode.</summary>
        public void RequestStart() => _startRequested = true;

        private void OnDestroy()
        {
            if (_vignette != null) Destroy(_vignette);
        }

        private void LateUpdate()
        {
            if (_cam == null) return;
            _t += Time.unscaledDeltaTime;

            if (_blend < 0f)
            {
                // Flyover: a slow orbit that looks across the island.
                _fade = Mathf.Clamp01(_t / 2.5f);
                if (_t > menuDelay) _menuT += Time.unscaledDeltaTime;
                float a = (_t * orbitSpeed + 200f) * Mathf.Deg2Rad;
                Vector3 pos = orbitCenter + new Vector3(Mathf.Cos(a) * orbitRadius, orbitHeight + Mathf.Sin(_t * 0.15f) * 3f, Mathf.Sin(a) * orbitRadius);
                _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(orbitCenter + Vector3.down * 2f - pos));
                if (_startRequested && _t > 0.05f) BeginGame();
                return;
            }

            if (_toIntro)
            {
                // The intro owns the camera now (it runs after us); just fade the title away.
                _blend += Time.unscaledDeltaTime / 1.2f;
                _fade = 1f - Mathf.Clamp01(_blend);
                if (_blend >= 1f) enabled = false;
                return;
            }

            // Sweep from the flyover pose down into the gameplay camera (which has already run this frame).
            _blend += Time.unscaledDeltaTime / blendSeconds;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_blend));
            u = u * u * (3f - 2f * u);
            Vector3 targetPos = _cam.transform.position;
            Quaternion targetRot = _cam.transform.rotation;
            // Arc over the top rather than cutting through the hill.
            Vector3 p = Vector3.Lerp(_fromPos, targetPos, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 8f);
            _cam.transform.SetPositionAndRotation(p, Quaternion.Slerp(_fromRot, targetRot, u));
            _fade = 1f - Mathf.Clamp01(_blend * 2.5f);
            if (_blend >= 1f)
            {
                SetPlayerLocked(false);
                enabled = false;
            }
        }

        private void BeginGame()
        {
            if (_blend >= 0f) return;
            _startRequested = false;
            if (_page == Page.Settings) SettingsMenu.Close();
            _page = Page.Main;
            _fromPos = _cam.transform.position;
            _fromRot = _cam.transform.rotation;
            _blend = 0f;
            bool intro = _introPending && playIntro;
            _introPending = false;
            Active = false; // the HUD can come back while the camera sweeps in
            Time.timeScale = 1f;
            if (intro && IntroCutscene.Play())
            {
                // New Game: the intro takes the camera from the flyover and keeps Asa locked until it ends.
                _toIntro = true;
                GameInput.LockCursor(true);
                return;
            }
            if (_gameplayCam != null) _gameplayCam.enabled = true; // it runs first each frame; we blend out of the flyover into it
            GameInput.LockCursor(true);
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero, 0.7f);
        }

        /// <summary>Erases the save (and map / quest progress) and restarts the scene straight into play.</summary>
        private void NewGame()
        {
            bool hadSave = SaveSystem.HasSave;
            PlayerPrefs.DeleteKey(SaveSystem.Key);
            MapScreen.ClearDiscoveries();
            QuestTracker.ClearProgress();
            DemoEnding.ClearProgress();
            PlayerPrefs.Save();
            _introPending = true;
            if (!hadSave) { BeginGame(); return; } // nothing was loaded: this world is already fresh

            // A save was already applied to this scene under the title: reload it clean.
            Pickup.SetShards(0);
            _autoStart = true;
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else
            {
#if UNITY_EDITOR
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
                SceneManager.LoadScene(scene.name);
#endif
            }
        }

        private static void QuitGame()
        {
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetPlayerLocked(bool locked)
        {
            var pc = PlayerController.Instance != null ? PlayerController.Instance : FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.InputLocked = locked;
            if (locked && _gameplayCam != null) _gameplayCam.enabled = false;
            if (locked) GameInput.LockCursor(false);
        }

        private void OnGUI()
        {
            if (_fade <= 0.001f) return;
            GUI.depth = -20;
            if (_titleStyle == null)
            {
                _titleStyle = CelticStyle.NewStyle(CelticFont.Title, TextAnchor.MiddleCenter);
                _subStyle = CelticStyle.NewStyle(CelticFont.Italic, TextAnchor.MiddleCenter);
                _promptStyle = CelticStyle.NewStyle(CelticFont.BodySemi, TextAnchor.MiddleCenter);
            }
            float s = Screen.height / 1080f;
            _titleStyle.fontSize = CelticStyle.FontPx(CelticFont.Title, 118f * s, 20);
            CelticStyle.FitWidth(_titleStyle, title, Screen.width - 160f * s, 20);
            _subStyle.fontSize = CelticStyle.FontPx(CelticFont.Italic, 36f * s * CelticStyle.SoftScale(0.4f), 12);
            _promptStyle.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 22f * s * CelticStyle.SoftScale(0.6f), 10);

            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _fade * 0.85f);
            if (_vignette != null) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _vignette, ScaleMode.StretchToFill);
            GUI.color = old;

            bool inMenu = _blend < 0f && !_startRequested;
            if (inMenu && _page == Page.Settings)
            {
                if (SettingsMenu.Draw(s)) { SettingsMenu.Close(); _page = Page.Main; MenuNav.ConsumeBack(); }
                return;
            }

            // The logo: engraved gold Uncial lettering, letter-spaced, with a soft glow and a slow breath;
            // a knot-line divider unfurls under it, then the motto in italic.
            float breathe = 1f + Mathf.Sin(_t * 0.8f) * 0.01f;
            var titleRect = new Rect(0, Screen.height * 0.2f, Screen.width, 160 * s * breathe);
            float shine = 0.5f + 0.5f * Mathf.Sin(_t * 0.6f);
            Color top = Color.Lerp(CelticStyle.GoldLight, new Color(1f, 0.97f, 0.86f), shine * 0.35f);
            CelticStyle.TitleText(titleRect, title, _titleStyle, s * 1.8f, _fade, 10f * s, true, top, CelticStyle.Gold);
            float subA = _fade * Mathf.Clamp01((_t - 1f) / 1.5f);
            float divW = Mathf.Lerp(120f * s, Mathf.Min(760f * s, Screen.width * 0.6f), Mathf.Clamp01((_t - 0.6f) / 1.2f));
            CelticStyle.Divider(Screen.width * 0.5f, titleRect.yMax + 6f * s, divW, s * 1.2f, _fade * Mathf.Clamp01((_t - 0.5f) / 0.8f));
            var subRect = new Rect(0, titleRect.yMax + 26f * s, Screen.width, 50 * s);
            Shadowed(subRect, subtitle, _subStyle, new Color(0.86f, 0.93f, 1f, subA), 3f * s);
            GUI.color = old;

            if (!inMenu) return;
            float ma = Mathf.Clamp01(_menuT / 0.6f);
            if (ma <= 0f) return;

            var c0 = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, ma);
            if (_page == Page.ConfirmNew) DrawConfirm(s, ma);
            else DrawMain(s, ma);
            GUI.color = c0;

            // Hint line.
            string hint = GameInput.LastUsedGamepad ? $"D-pad / stick  choose        {GameInput.MenuConfirmKey}  select        {GameInput.MenuBackKey}  back" : "Arrows / mouse  choose        Enter  select        Esc  back";
            Shadowed(new Rect(0, Screen.height - 54f * s, Screen.width, 30f * s), hint, _promptStyle, new Color(1f, 1f, 1f, 0.6f * ma), 2f * s);
        }

        private void DrawMain(float s, float a)
        {
            bool hasSave = SaveSystem.HasSave;
            int rows = hasSave ? 4 : 3;
            float w = 440f * s, rowH = 58f * s, gap = 12f * s;
            float h = rows * (rowH + gap) + 56f * s;
            float rise = (1f - a) * 24f * s;
            var panel = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.52f + rise, w, h);
            MenuWidgets.Panel(panel, s, 0.9f * a);

            float x = panel.x + 40f * s, bw = panel.width - 80f * s, y = panel.y + 34f * s;
            MenuWidgets.Begin();
            bool cont = false;
            if (hasSave) { cont = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Continue", s, accent: true); y += rowH + gap; }
            bool fresh = MenuWidgets.Button(new Rect(x, y, bw, rowH), "New Game", s, accent: !hasSave); y += rowH + gap;
            bool settings = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Settings", s); y += rowH + gap;
            bool quit = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Quit", s);
            MenuWidgets.End();

            if (a < 0.5f) return; // ignore presses until the menu has mostly faded in
            if (cont) BeginGame();
            else if (fresh)
            {
                if (hasSave) { _page = Page.ConfirmNew; MenuWidgets.ResetFocus(); }
                else NewGame();
            }
            else if (settings) { _page = Page.Settings; SettingsMenu.Open(); }
            else if (quit) QuitGame();
        }

        private void DrawConfirm(float s, float a)
        {
            float w = 620f * s, rowH = 58f * s, gap = 12f * s;
            float h = 150f * s + 2f * (rowH + gap) + 16f * s;
            var panel = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.5f, w, h);
            MenuWidgets.Panel(panel, s, 0.92f * a);
            MenuWidgets.Title(new Rect(panel.x, panel.y + 22f * s, panel.width, 50f * s), "Start a new journey?", s);
            Shadowed(new Rect(panel.x + 20f * s, panel.y + 92f * s, panel.width - 40f * s, 40f * s), "Your saved progress will be erased.", _promptStyle, new Color(1f, 0.86f, 0.7f, a), 2f * s);

            float x = panel.x + 60f * s, bw = panel.width - 120f * s, y = panel.y + 140f * s;
            MenuWidgets.Begin();
            bool no = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Keep my save", s, accent: true); y += rowH + gap;
            bool yes = MenuWidgets.Button(new Rect(x, y, bw, rowH), "Erase and begin", s);
            MenuWidgets.End();

            if (no || MenuNav.Back) { _page = Page.Main; MenuWidgets.ResetFocus(); MenuNav.ConsumeBack(); }
            else if (yes) NewGame();
        }

        private static void Shadowed(Rect r, string text, GUIStyle style, Color color, float offset)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0.05f, 0.07f, 0.15f, color.a * 0.55f);
            GUI.Label(new Rect(r.x + offset, r.y + offset, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = c;
        }

        private static Texture2D MakeVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Title Vignette" };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx * 0.7f + dy * dy) - 0.35f);
                    px[y * size + x] = new Color(0.04f, 0.06f, 0.14f, Mathf.SmoothStep(0f, 0.75f, d));
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
