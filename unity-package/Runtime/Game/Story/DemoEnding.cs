using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// The end of the demo. Once the Grey Warden is freed and the Shrine Isle chest (the Heart Container)
    /// has been opened, and things are calm for a moment, the camera pulls back over the restored island
    /// and a "Thank you for playing" card shows the run's stats: time played, song shards, enemies freed,
    /// perfect beats and songs learned. A press returns to free play. Shown once per save
    /// (<see cref="ClearProgress"/> on New Game resets it). Also keeps the play-time and perfect-beat
    /// counters (PlayerPrefs) that the card reports.
    /// </summary>
    [DefaultExecutionOrder(1002)]
    public sealed class DemoEnding : MonoBehaviour
    {
        public static DemoEnding Instance { get; private set; }
        /// <summary>True while the ending sequence is on screen (input locked, HUD hidden).</summary>
        public static bool Playing { get; private set; }

        private const string SeenKey = "GodsRhythm.Demo.EndingSeen";
        private const string TimeKey = "GodsRhythm.Stats.PlaySeconds";
        private const string PerfectKey = "GodsRhythm.Stats.PerfectBeats";

        [Tooltip("Save id of the Shrine Isle chest (TreasureChest.FlagId).")]
        public string shrineChestFlag = "chest:shrine-isle";
        [Tooltip("Seconds of calm after both goals are done before the ending starts.")]
        public float delay = 3.5f;
        [Tooltip("Seconds of camera pull-back before the card appears.")]
        public float pullBackSeconds = 5f;
        public string title = "Thank you for playing";
        public string subtitle = "the God's Rhythm demo";

        [Header("Narration")]
        [Tooltip("Spoken by the narrator (VoiceLines speaker \"Narrator\") while the camera pulls back; the card waits for it.")]
        [TextArea(2, 3)]
        public string[] narration =
        {
            "And so the silence broke... not with a battle cry, but with a song.",
            "The wind remembered its rhythm. The waves remembered their voices. And every heart on the island began to sing again.",
            "But the sea is wide. And somewhere beyond the horizon, other songs are still waiting to be found.",
        };
        [Tooltip("Seconds each narration line stays up when it has no recording.")]
        public float narrationLineSeconds = 4.5f;
        public Color narrationColor = new Color(1f, 0.86f, 0.52f);

        private float _playSeconds;
        private int _perfect;
        private float _lastNoteTime = -1f;
        private float _nextFlush, _nextPoll;
        private bool _seen;
        private float _calmFor;

        // Sequence
        private float _t;
        private Camera _cam;
        private ThirdPersonCamera _tpc;
        private PlayerController _pc;
        private Vector3 _focus, _dir, _startPos;
        private Quaternion _startRot;
        private float _orbit;
        private bool _burst, _closing;
        private bool _narrationStarted, _narrating;
        private float _cardT = -1f, _closeT;
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private Vector3 _lastPos;
        private Quaternion _lastRot;
        private string[] _statLines = new string[0];

        private GUIStyle _titleStyle, _subStyle, _statStyle, _valueStyle, _hintStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            _playSeconds = PlayerPrefs.GetFloat(TimeKey, 0f);
            _perfect = PlayerPrefs.GetInt(PerfectKey, 0);
            _seen = PlayerPrefs.GetInt(SeenKey, 0) != 0;
            _nextFlush = Time.unscaledTime + 15f;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Flush();
            if (Playing) { Playing = false; if (_pc != null) _pc.InputLocked = false; if (_tpc != null) _tpc.enabled = true; }
            Instance = null;
        }

        private void OnApplicationQuit() => Flush();
        private void OnApplicationPause(bool paused) { if (paused) Flush(); }

        /// <summary>Forgets the stats and the "ending seen" mark (New Game).</summary>
        public static void ClearProgress()
        {
            PlayerPrefs.DeleteKey(SeenKey);
            PlayerPrefs.DeleteKey(TimeKey);
            PlayerPrefs.DeleteKey(PerfectKey);
            if (Instance != null)
            {
                Instance._seen = false;
                Instance._playSeconds = 0f;
                Instance._perfect = 0;
            }
        }

        /// <summary>Seconds played on this save (outside menus and cutscenes).</summary>
        public static float PlaySeconds => Instance != null ? Instance._playSeconds : PlayerPrefs.GetFloat(TimeKey, 0f);
        /// <summary>Helix notes played exactly on the beat on this save.</summary>
        public static int PerfectBeats => Instance != null ? Instance._perfect : PlayerPrefs.GetInt(PerfectKey, 0);

        private void Flush()
        {
            PlayerPrefs.SetFloat(TimeKey, _playSeconds);
            PlayerPrefs.SetInt(PerfectKey, _perfect);
        }

        // ------------------------------------------------------------ tracking

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool inPlay = !TitleScreen.Active && !HUD.IsMenuOpen && !IntroCutscene.Playing && !Playing;
            if (inPlay) _playSeconds += Mathf.Min(dt, 0.25f);
            if (Time.unscaledTime >= _nextFlush) { _nextFlush = Time.unscaledTime + 15f; Flush(); }
            TrackPerfectBeats();

            if (Playing) { Sequence(dt); return; }
            if (_seen || !inPlay) { _calmFor = 0f; return; }
            if (SaveSystem.Instance != null && !SaveSystem.Loaded) return;

            if (Time.unscaledTime >= _nextPoll)
            {
                _nextPoll = Time.unscaledTime + 0.5f;
                if (!GoalsDone()) { _calmFor = -1f; return; }
                if (_calmFor < 0f) _calmFor = 0f;
            }
            if (_calmFor < 0f) return;
            if (Calm()) _calmFor += dt;
            else _calmFor = 0f;
            if (_calmFor >= delay) Begin();
        }

        private void TrackPerfectBeats()
        {
            var h = HelixController.Instance;
            if (h == null) return;
            var recent = h.RecentNotes;
            if (recent == null || recent.Count == 0) return;
            float last = recent[recent.Count - 1].time;
            if (Mathf.Approximately(last, _lastNoteTime)) return;
            _lastNoteTime = last;
            if (h.LastGrade == BeatGrade.Perfect) _perfect++;
        }

        /// <summary>Starts the ending now (the Maestro's defeat), whatever the goals; shown even if seen before.</summary>
        public static bool PlayNow(string newTitle = "The world sings again", string newSubtitle = "Thank you for playing the God's Rhythm demo")
        {
            var d = Instance;
            if (d == null || Playing) return false;
            if (!string.IsNullOrEmpty(newTitle)) d.title = newTitle;
            if (!string.IsNullOrEmpty(newSubtitle)) d.subtitle = newSubtitle;
            d.Begin();
            return Playing;
        }

        private bool GoalsDone()
        {
            if (MaestroBoss.Instance != null && !MaestroBoss.Instance.Defeated) return false; // the true ending is the Maestro
            if (ChapterOne.BlocksDemoEnding) return false; // the story is still being told
            bool anyWarden = false, wardenFreed = true;
            foreach (var g in FindObjectsByType<GreyWarden>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                anyWarden = true;
                if (g.Current != GreyWarden.State.Freed) wardenFreed = false;
            }
            var chest = ShrineChest();
            if (!anyWarden && chest == null) return false; // nothing to finish in this scene
            if (!wardenFreed) return false;
            return chest == null || (chest.Opened && !chest.Busy);
        }

        private TreasureChest ShrineChest()
        {
            TreasureChest heart = null;
            foreach (var c in FindObjectsByType<TreasureChest>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.FlagId == shrineChestFlag) return c;
                if (heart == null && c.contents == ChestContents.HeartContainer) heart = c;
            }
            return heart;
        }

        private static bool Calm()
        {
            if (DialogueBox.IsOpen || HUD.IsMenuOpen || GameOverScreen.Active || TitleScreen.Active) return false;
            if (ChapterOne.CutscenePlaying) return false;
            var pc = PlayerController.Instance;
            if (pc == null || pc.Health == null || pc.Health.IsDead) return false;
            if (!pc.IsOnBoat && !pc.IsOnGround) return false;
            var tpc = ThirdPersonCamera.Instance;
            if (tpc != null && tpc.InCinematic) return false;
            return Camera.main != null;
        }

        // ------------------------------------------------------------ sequence

        private void Begin()
        {
            _cam = Camera.main;
            _pc = PlayerController.Instance;
            if (_cam == null || _pc == null) return;
            _tpc = _cam.GetComponent<ThirdPersonCamera>();
            if (_tpc == null) _tpc = ThirdPersonCamera.Instance;
            if (_tpc != null) _tpc.enabled = false;
            _pc.InputLocked = true;
            var helix = HelixController.Instance;
            if (helix != null && helix.visual != null) helix.visual.SetOut(false);

            _focus = _pc.transform.position;
            _startPos = _cam.transform.position;
            _startRot = _cam.transform.rotation;
            _dir = _startPos - _focus; _dir.y = 0f;
            _dir = _dir.sqrMagnitude > 0.01f ? _dir.normalized : -Vector3.forward;
            _orbit = 0f;
            _t = 0f;
            _burst = false;
            _closing = false;
            _narrationStarted = _narrating = false;
            _cardT = -1f;
            _statLines = BuildStats();
            _lastPos = _startPos; _lastRot = _startRot;
            Playing = true;
            Flush();

            MusicDirector.Victory();
            HUD.Caption("[A joyful fanfare plays]", 3.5f);
        }

        private void Sequence(float dt)
        {
            _t += dt;
            if (_pc != null && !_pc.InputLocked && !_closing) _pc.InputLocked = true;

            if (!_burst && _t > 0.8f)
            {
                _burst = true;
                Vector3 at = _focus + Vector3.up * 1.2f;
                GameFX.ColourBurst(at, GameFX.HelixPalette(), 60);
                GameFX.Ring(_focus + Vector3.up * 0.1f, new Color(1f, 0.9f, 0.6f), 9f, 72, 0.32f);
                foreach (var b in Bases.All) GameFX.Notes(at, GameSettings.HelixColor(b), 6);
                GameAudio.Play(GameAudio.Sfx.Restore, Vector3.zero, 0.6f);
            }

            // The narrator tells the epilogue over the pull-back (subtitled in the dialogue box, no name tag).
            if (!_narrationStarted && _t > 1.6f)
            {
                _narrationStarted = true;
                if (narration != null && narration.Length > 0 && !DialogueBox.IsOpen)
                    _narrating = DialogueBox.OpenTimed("", narration, narrationColor, narrationLineSeconds, this, 1.15f,
                        () => _narrating = false, VoiceLines.NarratorSpeaker);
            }

            // The card follows the narration (with a safety cap if the box is held up).
            bool narrationDone = !_narrating || _t > pullBackSeconds + 40f;
            if (_cardT < 0f && _t >= pullBackSeconds && _narrationStarted && narrationDone)
            {
                if (_narrating) { _narrating = false; DialogueBox.CloseNow(); }
                _cardT = 0f;
                GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero, 0.6f);
            }
            if (_cardT >= 0f) _cardT += dt;

            if (!_closing && _cardT > 2.5f && ContinuePressed()) BeginClose();
            if (_closing)
            {
                _closeT += dt;
                if (_closeT >= 1.6f) End();
            }
        }

        private void BeginClose()
        {
            _closing = true;
            _closeT = 0f;
            _fromPos = _lastPos;
            _fromRot = _lastRot;
            if (_tpc != null) _tpc.enabled = true;
            GameAudio.Play(GameAudio.Sfx.Beat, Vector3.zero, 0.4f, 1.5f);
        }

        private void End()
        {
            Playing = false;
            _closing = false;
            _seen = true;
            PlayerPrefs.SetInt(SeenKey, 1);
            Flush();
            PlayerPrefs.Save();
            if (_tpc != null) _tpc.enabled = true;
            if (_pc != null) _pc.InputLocked = false;
            GameInput.LockCursor(true);
            HUD.ShowMessage("The island is yours to explore.", 3.5f);
        }

        private void LateUpdate()
        {
            if (!Playing || _cam == null) return;
            if (_closing)
            {
                // Ease from the ending shot into the gameplay camera, which has already run this frame.
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_closeT / 1.6f));
                Vector3 target = _cam.transform.position;
                Quaternion targetRot = _cam.transform.rotation;
                _cam.transform.SetPositionAndRotation(Vector3.Lerp(_fromPos, target, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 4f, Quaternion.Slerp(_fromRot, targetRot, u));
                return;
            }

            // Pull back and up from Asa while slowly orbiting, until the restored island fills the frame.
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / (pullBackSeconds + 3f)));
            _orbit += Time.unscaledDeltaTime * Mathf.Lerp(4f, 7f, e);
            Vector3 d = Quaternion.Euler(0f, _orbit, 0f) * _dir;
            Vector3 pos = _focus + d * Mathf.Lerp(6f, 62f, e) + Vector3.up * Mathf.Lerp(2.4f, 32f, e);
            float ground = GroundY(pos) + 2f;
            if (pos.y < ground) pos.y = ground;
            if (OceanSystem.Instance != null) pos.y = Mathf.Max(pos.y, OceanSystem.Instance.HeightAt(pos) + 1f);
            Vector3 look = Vector3.Lerp(_focus + Vector3.up * 1.2f, Vector3.Lerp(_focus, Vector3.zero, 0.35f), e);
            // Keep the view clear: if scenery (the Silent Organ's pipes, cliffs) sits between the camera and
            // what it looks at, pull the camera in front of it.
            Vector3 toCam = pos - look;
            if (toCam.sqrMagnitude > 1f && Physics.SphereCast(look, 0.6f, toCam.normalized, out RaycastHit block, toCam.magnitude, ~0, QueryTriggerInteraction.Ignore))
                pos = Vector3.Lerp(_lastPos == Vector3.zero ? pos : _lastPos, block.point - toCam.normalized * 1.2f, 0.35f);
            Quaternion rot = Quaternion.LookRotation(look - pos);
            if (_t < 1.2f)
            {
                float w = Mathf.SmoothStep(0f, 1f, _t / 1.2f);
                pos = Vector3.Lerp(_startPos, pos, w);
                rot = Quaternion.Slerp(_startRot, rot, w);
            }
            _cam.transform.SetPositionAndRotation(pos, rot);
            _lastPos = pos;
            _lastRot = rot;
        }

        private static float GroundY(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 60f, p.z), Vector3.down, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return -100f;
        }

        private static bool ContinuePressed()
        {
            var input = GameInput.Current;
            if (input.InteractPressed || input.JumpPressed || MenuNav.Confirm) return true;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) return true;
#endif
            return false;
        }

        private string[] BuildStats()
        {
            int husks = 0, huskTotal = 0, wisps = 0, wispTotal = 0, wardens = 0, wardenTotal = 0;
            foreach (var h in FindObjectsByType<SilentHusk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { huskTotal++; if (h.Current == SilentHusk.State.Freed) husks++; }
            foreach (var w in FindObjectsByType<MuteWisp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { wispTotal++; if (w.Current == MuteWisp.State.Freed) wisps++; }
            foreach (var g in FindObjectsByType<GreyWarden>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { wardenTotal++; if (g.Current == GreyWarden.State.Freed) wardens++; }
            int freed = husks + wisps + wardens;
            int total = huskTotal + wispTotal + wardenTotal;
            if (MaestroBoss.Instance != null) { total++; if (MaestroBoss.Instance.Defeated) freed++; } // the Maestro counts too

            int songs = GameSession.Instance != null ? GameSession.Instance.Songs.Known.Count : 0;
            int hearts = 0;
            if (_pc != null && _pc.Health != null) hearts = _pc.Health.MaxQuarters / Health.QuartersPerHeart;

            int secs = Mathf.FloorToInt(_playSeconds);
            string time = secs >= 3600 ? $"{secs / 3600}:{secs / 60 % 60:00}:{secs % 60:00}" : $"{secs / 60}:{secs % 60:00}";
            return new[]
            {
                "Time played|" + time,
                "Song shards found|" + Pickup.Shards,
                "Enemies freed|" + freed + " / " + total,
                "Perfect beats|" + _perfect,
                "Songs learned|" + songs,
                "Hearts|" + hearts,
            };
        }

        // ------------------------------------------------------------ drawing

        private void OnGUI()
        {
            if (!Playing || _cardT < 0f) return;
            GUI.depth = -15;
            float s = Screen.height / 1080f;
            float ts = GameSettings.TextScale;
            if (_titleStyle == null)
            {
                _titleStyle = CelticStyle.NewStyle(CelticFont.Title, TextAnchor.MiddleCenter);
                _subStyle = CelticStyle.NewStyle(CelticFont.Italic, TextAnchor.MiddleCenter, wrap: true);
                _statStyle = CelticStyle.NewStyle(CelticFont.BodySemi, TextAnchor.MiddleLeft);
                _valueStyle = CelticStyle.NewStyle(CelticFont.HeadingBold, TextAnchor.MiddleRight);
                _hintStyle = CelticStyle.NewStyle(CelticFont.Italic, TextAnchor.MiddleCenter, wrap: true);
            }
            _titleStyle.fontSize = CelticStyle.FontPx(CelticFont.Title, 58f * s * Mathf.Lerp(1f, ts, 0.5f), 14);
            _subStyle.fontSize = CelticStyle.FontPx(CelticFont.Italic, 32f * s * Mathf.Lerp(1f, ts, 0.5f), 11);
            _statStyle.fontSize = CelticStyle.FontPx(CelticFont.BodySemi, 26f * s * ts, 11);
            _valueStyle.fontSize = CelticStyle.FontPx(CelticFont.HeadingBold, 25f * s * ts, 11);
            _hintStyle.fontSize = CelticStyle.FontPx(CelticFont.Italic, 22f * s * ts, 10);

            float closeA = _closing ? 1f - Mathf.Clamp01(_closeT / 0.6f) : 1f;
            float a = Mathf.Clamp01(_cardT / 1.2f) * closeA;
            if (a <= 0.001f) return;

            // A soft darkening so the card reads over the bright island.
            var prev = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.08f, 0.35f * a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;

            float rowH = 44f * s * ts;
            float w = Mathf.Min(820f * s * Mathf.Lerp(1f, ts, 0.4f), Screen.width - 40f * s);
            float h = 220f * s + _statLines.Length * rowH + 90f * s;
            float rise = (1f - Mathf.Clamp01(_cardT / 1.2f)) * 30f * s;
            var panel = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.5f - h * 0.5f + rise, w, h);
            MenuWidgets.Panel(panel, s, 0.95f * a);

            // Four jewels in the note colours, set into the top of the knotwork frame.
            float band = CelticStyle.BandWidth(panel, s);
            float sw = (panel.width - 200f * s) / 4f;
            float jd = band * 1.15f;
            for (int k = 0; k < 4; k++)
            {
                Color c = GameSettings.HelixColor(Bases.All[k]);
                float jx = panel.x + 100f * s + (k + 0.5f) * sw, jy = panel.y + band * 0.5f;
                var jr = new Rect(jx - jd * 0.5f, jy - jd * 0.5f, jd, jd);
                PromptDraw.Round(CelticStyle.Expand(jr, 3f * s), new Color(0.06f, 0.04f, 0.03f, 0.9f * a), jd * 0.5f + 3f * s);
                PromptDraw.Round(CelticStyle.Expand(jr, 1.5f * s), new Color(CelticStyle.Gold.r, CelticStyle.Gold.g, CelticStyle.Gold.b, a), jd * 0.5f + 1.5f * s);
                PromptDraw.Round(jr, new Color(c.r, c.g, c.b, a), jd * 0.5f);
                PromptDraw.Round(new Rect(jr.x + jd * 0.2f, jr.y + jd * 0.15f, jd * 0.32f, jd * 0.32f), new Color(1f, 1f, 1f, 0.65f * a), jd * 0.16f);
            }

            CelticStyle.FitWidth(_titleStyle, title, panel.width - 80f * s, 12);
            CelticStyle.TitleText(new Rect(panel.x + 20f * s, panel.y + 34f * s, panel.width - 40f * s, 80f * s), title, _titleStyle, s, a, 3f * s);
            CelticStyle.Divider(panel.center.x, panel.y + 118f * s, Mathf.Min(panel.width - 120f * s, 520f * s), s, a);
            MenuWidgets.Shadow(new Rect(panel.x + 20f * s, panel.y + 128f * s, panel.width - 40f * s, 46f * s), subtitle, _subStyle, new Color(0.85f, 0.93f, 1f, a), 2f * s);

            float y = panel.y + 184f * s;
            float x = panel.x + 70f * s, rw = panel.width - 140f * s;
            for (int i = 0; i < _statLines.Length; i++)
            {
                // Each stat slides in a beat after the last.
                float la = Mathf.Clamp01((_cardT - 0.6f - i * 0.18f) / 0.4f) * a;
                if (la <= 0f) { y += rowH; continue; }
                string[] parts = _statLines[i].Split('|');
                var r = new Rect(x, y, rw, rowH);
                if ((i & 1) == 0) PromptDraw.Round(new Rect(r.x - 16f * s, r.y + 3f * s, r.width + 32f * s, r.height - 6f * s), new Color(1f, 1f, 1f, 0.05f * la), 12f * s);
                MenuWidgets.Shadow(r, parts[0], _statStyle, new Color(1f, 0.95f, 0.82f, la), 2f * s);
                if (parts.Length > 1) MenuWidgets.Shadow(r, parts[1], _valueStyle, new Color(MenuWidgets.Gold.r, MenuWidgets.Gold.g, MenuWidgets.Gold.b, la), 2f * s);
                y += rowH;
            }

            if (_cardT > 2.5f && !_closing)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 3f);
                string key = GameInput.LastUsedGamepad ? GameInput.PadSouth : "E";
                MenuWidgets.Shadow(new Rect(panel.x, panel.yMax - 66f * s, panel.width, 40f * s), $"Press {key} to keep exploring", _hintStyle, new Color(1f, 1f, 1f, pulse * a), 2f * s);
            }
        }
    }
}
