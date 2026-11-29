using System.Collections.Generic;
using GodsRhythm.Core.Music;
using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// The New Game intro (about 30 s, skippable by holding Interact or Esc / Start). After the title fades:
    /// sweeping shots of the island in full colour with a soft Helix melody, then the silence rolls in from
    /// the sea (the world's colour drains through the _GR_Silence shader global), the villagers freeze grey,
    /// and Asa wakes holding the Helix (a <see cref="ThirdPersonCamera.PlayCinematic"/> shot that eases back
    /// into the gameplay camera). The Singing Stone narrates through <see cref="DialogueBox.OpenTimed"/>.
    /// Asa's input stays locked until it ends. Started by <see cref="TitleScreen"/> on New Game only.
    /// Runs after the gameplay camera and <see cref="SongZone"/> so it can own the camera and the colour.
    /// </summary>
    [DefaultExecutionOrder(1001)]
    public sealed class IntroCutscene : MonoBehaviour
    {
        public static IntroCutscene Instance { get; private set; }
        /// <summary>True while the intro is playing (input locked, HUD hidden).</summary>
        public static bool Playing { get; private set; }

        private static readonly int SilenceId = Shader.PropertyToID("_GR_Silence");

        [Header("Narration")]
        public string speaker = "The Singing Stone";
        public Color speakerColor = new Color(0.52f, 0.86f, 0.92f);
        [Tooltip("Whose recordings narrate the lines (VoiceLines key speaker; the tag still shows the speaker above).")]
        public string voiceSpeaker = VoiceLines.NarratorSpeaker;
        [Tooltip("Seconds each narration line stays up; the shots are timed to the lines.")]
        public float lineSeconds = 4.8f;
        [TextArea(2, 3)]
        public string[] lines =
        {
            "Listen... Long ago, every heart on this island held a song.",
            "The wind, the waves and the people kept one rhythm, and the island shone with colour.",
            "Then a silence came in from the sea.",
            "It swallowed every song. The colour drained away, and the people stood still and grey.",
            "But one song is left. Wake up, Asa. The Helix still hums in your hands.",
            "Come and find me, the Singing Stone. Answer my song, and bring the music home.",
        };

        [Header("Places")]
        public Vector3 islandCenter = Vector3.zero;
        public float islandRadius = 55f;
        public Vector3 villageCenter = new Vector3(-1f, 0f, -29f);
        [Tooltip("Direction (XZ) the silence rolls in from.")]
        public Vector3 silenceFrom = new Vector3(0.55f, 0f, 0.85f);

        [Header("Skip")]
        public float skipHoldSeconds = 0.9f;

        // Timeline (seconds), derived from the narration timing in Begin().
        private const float LineStart = 0.8f;
        private float _tB, _tC1, _tC2, _tFade, _tD, _tEnd;

        private float _t;
        private Camera _cam;
        private ThirdPersonCamera _tpc;
        private PlayerController _pc;
        private GameObject _anchor;
        private Vector3 _startPos;
        private Quaternion _startRot;
        private int _shot = -1;
        private Vector3 _p0, _p1, _look0, _look1;

        private float _black, _bars, _skipHeld, _skipFade = -1f;
        private float _silence, _weight;      // the colour override: silence value and how much it wins
        private bool _releasing;
        private bool _cineStarted, _woke, _celebrated, _drainCaption, _frozeVillagers;
        private readonly List<Villager> _frozen = new List<Villager>();

        private int _musicStep;
        private float _nextMusic, _nextRing;
        // The opening melody: the Song of Breath and an answer (-1 = rest).
        private static readonly int[] Melody = { 3, 0, 2, -1, 2, 0, 3, -1, 1, 2, 0, -1, 3, 0, 3, -1 };

        private GUIStyle _skipStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (Playing) Finish();
            Instance = null;
        }

        /// <summary>Starts the intro (creates the component if the scene has none). Returns false if it can't run.</summary>
        public static bool Play()
        {
            if (Playing) return true;
            var cam = Camera.main;
            var pc = PlayerController.Instance != null ? PlayerController.Instance : FindFirstObjectByType<PlayerController>();
            if (cam == null || pc == null) return false;
            if (Instance == null) new GameObject("Intro Cutscene").AddComponent<IntroCutscene>();
            if (Instance == null) return false;
            Instance.Begin(cam, pc);
            return true;
        }

        private void Begin(Camera cam, PlayerController pc)
        {
            _cam = cam;
            _pc = pc;
            _tpc = cam.GetComponent<ThirdPersonCamera>();
            if (_tpc == null) _tpc = ThirdPersonCamera.Instance;
            if (_tpc != null) _tpc.enabled = false;
            _pc.InputLocked = true;
            Time.timeScale = 1f;

            // Recorded narration sets the pace: each shot lasts at least as long as the longest voiced line.
            float L = Mathf.Max(2.5f, lineSeconds);
            if (lines != null)
                foreach (var line in lines)
                {
                    var clip = VoiceLines.Find(voiceSpeaker, line);
                    if (clip != null) L = Mathf.Max(L, clip.length + 0.45f);
                }
            _lineLength = L;
            _tB = LineStart + L;
            _tC1 = LineStart + 2f * L;
            _tC2 = LineStart + 3f * L;
            _tD = LineStart + 4f * L;
            _tFade = _tD - 0.6f;
            _tEnd = LineStart + Mathf.Max(6, lines.Length) * L + 0.2f;

            _t = 0f;
            _shot = -1;
            _startPos = cam.transform.position;
            _startRot = cam.transform.rotation;
            _black = 0f; _bars = 0f; _skipHeld = 0f; _skipFade = -1f;
            _silence = 0f; _weight = 1f; _releasing = false;
            _cineStarted = _woke = _celebrated = _drainCaption = _frozeVillagers = false;
            _musicStep = 0; _nextMusic = 0.8f; _nextRing = 0f;
            _narrationStarted = false;
            Playing = true;
            HUD.Caption("[Gentle music plays]", 3.5f);
        }

        private bool _narrationStarted;
        private float _lineLength = 4.8f;

        private void Update()
        {
            if (!Playing) return;
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            if (_pc != null && !_pc.InputLocked) _pc.InputLocked = true;

            // Skip: hold Interact / Esc / Start.
            if (_skipFade < 0f)
            {
                if (SkipHeld()) _skipHeld += dt;
                else _skipHeld = Mathf.MoveTowards(_skipHeld, 0f, dt * 2f);
                if (_skipHeld >= skipHoldSeconds) { _skipFade = 0f; DialogueBox.CloseNow(); }
            }
            else
            {
                _skipFade += dt;
                _black = Mathf.Max(_black, Mathf.Clamp01(_skipFade / 0.35f));
                if (_skipFade >= 0.45f) { Finish(); return; }
            }

            if (!_narrationStarted && _t >= LineStart)
            {
                _narrationStarted = true;
                if (!DialogueBox.IsOpen) DialogueBox.OpenTimed(speaker, lines, speakerColor, _lineLength, this, 1.15f, null, voiceSpeaker);
            }

            Music();
            Events();
            if (_t >= _tEnd) Finish();
        }

        /// <summary>One-off moments along the timeline.</summary>
        private void Events()
        {
            // The silence rolls in: grey rings sweep from the horizon to the shore while the colour drains.
            if (_t >= _tC1 && _t < _tC2)
            {
                if (!_drainCaption) { _drainCaption = true; HUD.Caption("[A hush rolls in from the sea]", 4f); }
                if (_t >= _nextRing)
                {
                    _nextRing = _t + 0.55f;
                    Vector3 dir = Flat(silenceFrom);
                    float u = Mathf.InverseLerp(_tC1, _tC2, _t);
                    Vector3 at = islandCenter + dir * Mathf.Lerp(170f, islandRadius + 4f, u);
                    at.y = SeaY(at) + 0.4f;
                    GameFX.Ring(at, new Color(0.62f, 0.63f, 0.68f), 10f, 72, 0.7f);
                    GameAudio.Play(GameAudio.Sfx.Splash, Vector3.zero, 0.12f, 0.55f);
                }
            }
            float drain = Mathf.InverseLerp(_tC1 + 0.8f, _tC2 + 1.2f, _t);
            _silence = Mathf.SmoothStep(0f, 1f, drain);

            // The villagers freeze, grey.
            if (!_frozeVillagers && _t >= _tC2 + 0.6f)
            {
                _frozeVillagers = true;
                HUD.Caption("[The music stops]", 3f);
                // Copy: a disabled villager removes itself from Villager.All.
                var all = new List<Villager>(Villager.All);
                foreach (var v in all)
                {
                    if (v == null || !v.enabled) continue;
                    v.enabled = false;
                    _frozen.Add(v);
                    GameFX.Ring(v.transform.position + Vector3.up * 0.2f, new Color(0.55f, 0.56f, 0.6f), 3f, 40, 0.3f);
                }
            }

            // Fade to black, then Asa wakes.
            if (_t >= _tFade && _t < _tD) _black = Mathf.Max(_black, Mathf.InverseLerp(_tFade, _tD, _t));
            if (_t >= _tD && !_cineStarted) StartWakeShot();
            if (_cineStarted && _skipFade < 0f) _black = 1f - Mathf.Clamp01((_t - _tD - 0.2f) / 0.8f);

            if (_cineStarted && !_woke && _t >= _tD + 1.4f)
            {
                _woke = true;
                var helix = HelixController.Instance;
                if (helix != null && helix.visual != null) helix.visual.SetOut(true);
                Vector3 at = helix != null && helix.visual != null ? helix.visual.transform.position : _pc.transform.position + Vector3.up;
                foreach (var b in Bases.All) GameFX.Notes(at, GameSettings.HelixColor(b), 5);
                GameFX.Ring(_pc.transform.position + Vector3.up * 0.1f, new Color(1f, 0.88f, 0.55f), 4f, 48, 0.3f);
                GameAudio.PlayNote(Base.C, 0.5f);
                HUD.Caption("[The Helix hums softly]", 3.5f);
                _releasing = true; // a little of the island's own colour comes back around Asa
            }
            if (_woke && !_celebrated && _t >= _tD + 5f)
            {
                _celebrated = true;
                var helix = HelixController.Instance;
                if (helix != null && helix.visual != null) helix.visual.Celebrate();
                GameAudio.PlayNote(Base.G, 0.4f);
            }
        }

        private void Music()
        {
            // A soft Helix melody over the colourful shots; it thins out as the silence arrives.
            if (_t < _nextMusic || _t > _tC1 + 1.5f) return;
            float beat = 60f / 96f;
            _nextMusic += beat;
            int n = Melody[_musicStep % Melody.Length];
            _musicStep++;
            if (n < 0) return;
            float fade = 1f - Mathf.InverseLerp(_tC1 - 1f, _tC1 + 1.5f, _t);
            if (fade <= 0.02f) return;
            GameAudio.PlayNote(Bases.All[n], 0.32f * fade);
        }

        private void StartWakeShot()
        {
            _cineStarted = true;
            if (_tpc != null) _tpc.enabled = true;
            if (_anchor == null) _anchor = new GameObject("Intro Wake Anchor");
            float yaw = _pc.visual != null ? _pc.visual.eulerAngles.y : _pc.transform.eulerAngles.y;
            _anchor.transform.SetPositionAndRotation(_pc.transform.position, Quaternion.Euler(0f, yaw, 0f));
            if (_tpc != null)
                _tpc.PlayCinematic(_anchor.transform, new Vector3(0.9f, 0.55f, 2.3f), new Vector3(2.2f, 1.7f, 4.6f), 0.95f, Mathf.Max(1f, _tEnd - _tD - 0.3f));
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            // Colour override: after SongZone has written its value this frame, pull it toward ours.
            if (Playing || _releasing)
            {
                if (_releasing) _weight = Mathf.MoveTowards(_weight, 0f, dt / 3f);
                if (_weight > 0.0001f)
                {
                    float zone = Shader.GetGlobalFloat(SilenceId);
                    Shader.SetGlobalFloat(SilenceId, Mathf.Lerp(zone, _silence, _weight));
                }
                else if (!Playing) _releasing = false;
            }

            if (!Playing) { _bars = Mathf.MoveTowards(_bars, 0f, dt * 1.5f); _black = Mathf.MoveTowards(_black, 0f, dt * 2f); return; }
            _bars = Mathf.MoveTowards(_bars, 1f, dt);
            if (_cam == null || _cineStarted) return; // the wake shot belongs to the gameplay camera

            int shot = _t < _tB ? 0 : _t < _tC1 ? 1 : _t < _tC2 ? 2 : 3;
            if (shot != _shot) SetupShot(shot);
            float start = shot == 0 ? 0f : shot == 1 ? _tB : shot == 2 ? _tC1 : _tC2;
            float end = shot == 0 ? _tB : shot == 1 ? _tC1 : shot == 2 ? _tC2 : _tD;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, _t));
            Vector3 pos = Vector3.Lerp(_p0, _p1, u);
            Quaternion rot = Quaternion.LookRotation(Vector3.Lerp(_look0, _look1, u) - pos);

            // The first shot eases out of wherever the title left the camera.
            if (shot == 0 && _t < 2.2f)
            {
                float w = Mathf.SmoothStep(0f, 1f, _t / 2.2f);
                pos = Vector3.Lerp(_startPos, pos, w);
                rot = Quaternion.Slerp(_startRot, rot, w);
            }
            _cam.transform.SetPositionAndRotation(pos, rot);
            if (_tpc != null) _cam.fieldOfView = _tpc.fieldOfView;
        }

        private void SetupShot(int shot)
        {
            _shot = shot;
            Vector3 v = villageCenter;
            v.y = GroundY(v, 2f);
            Vector3 top = islandCenter + Vector3.up * 5f;
            switch (shot)
            {
                case 0: // Wide over the sea toward the island.
                {
                    Vector3 d = Flat(new Vector3(0.75f, 0f, -0.66f));
                    _p0 = islandCenter + d * (islandRadius + 55f) + Vector3.up * 26f;
                    _p1 = islandCenter + d * (islandRadius + 12f) + Vector3.up * 17f;
                    _look0 = top; _look1 = top + Vector3.down * 1f;
                    break;
                }
                case 1: // A low truck past the village.
                    _p0 = v + new Vector3(-11f, 3.2f, -9f);
                    _p1 = v + new Vector3(9f, 3.4f, -10f);
                    _look0 = v + new Vector3(-2f, 1.4f, 0f);
                    _look1 = v + new Vector3(2f, 1.4f, 0f);
                    break;
                case 2: // On the shore, looking out to sea as the silence comes in.
                {
                    Vector3 d = Flat(silenceFrom);
                    Vector3 side = Vector3.Cross(Vector3.up, d);
                    Vector3 shore = islandCenter + d * (islandRadius * 0.82f);
                    shore.y = GroundY(shore, 2f);
                    _p0 = shore + Vector3.up * 3.5f - d * 3f - side * 2f;
                    _p1 = shore + Vector3.up * 4.5f - d * 6f + side * 2f;
                    Vector3 sea = islandCenter + d * 160f;
                    sea.y = SeaY(sea) + 3f;
                    _look0 = sea;
                    _look1 = Vector3.Lerp(sea, shore + Vector3.up * 2f, 0.25f);
                    break;
                }
                default: // The grey village, a slow push in on the still villagers.
                    _p0 = v + new Vector3(7f, 3f, -9f);
                    _p1 = v + new Vector3(3.5f, 2.2f, -5f);
                    _look0 = v + new Vector3(0f, 1.3f, 0f);
                    _look1 = v + new Vector3(-0.5f, 1.2f, 0f);
                    break;
            }
            // Keep the whole move clear of the ground and the sea (one lift for the whole path, so it stays smooth).
            float lift = 0f;
            for (int i = 0; i <= 4; i++)
            {
                Vector3 p = Vector3.Lerp(_p0, _p1, i / 4f);
                lift = Mathf.Max(lift, Mathf.Max(GroundY(p, -100f) + 1.6f, SeaY(p) + 0.8f) - p.y);
            }
            _p0.y += lift; _p1.y += lift;
        }

        private void Finish()
        {
            if (!Playing) return;
            Playing = false;
            DialogueBox.CloseNow();
            foreach (var v in _frozen) if (v != null) v.enabled = true;
            _frozen.Clear();
            var helix = HelixController.Instance;
            if (helix != null && helix.visual != null && !helix.IsOut) helix.visual.SetOut(false);

            if (_tpc != null)
            {
                _tpc.enabled = true;
                // Cut any wake shot short: the gameplay camera eases back in by itself.
                if (_cineStarted && _anchor != null && _tpc.InCinematic)
                    _tpc.PlayCinematic(_anchor.transform, new Vector3(2.2f, 1.7f, 4.6f), new Vector3(2.2f, 1.7f, 4.6f), 0.95f, 0.01f);
            }
            if (_anchor != null) Destroy(_anchor, 1f);
            _anchor = null;
            _releasing = true;
            if (_pc != null) _pc.InputLocked = false;
            GameInput.LockCursor(true);
            HUD.ShowMessage($"Hold {GameInput.HelixKey} to raise the Helix", 3.5f);
        }

        // ------------------------------------------------------------ helpers

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private static float GroundY(Vector3 p, float fallback)
        {
            if (Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return fallback;
        }

        private static float SeaY(Vector3 p) => OceanSystem.Instance != null ? OceanSystem.Instance.HeightAt(p) : 0f;

        private static bool SkipHeld()
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && (kb.eKey.isPressed || kb.escapeKey.isPressed)) return true;
            var pad = Gamepad.current;
            return pad != null && (pad.buttonNorth.isPressed || pad.startButton.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Escape);
#else
            return false;
#endif
        }

        // ------------------------------------------------------------ drawing

        private void OnGUI()
        {
            if (_bars <= 0.001f && _black <= 0.001f) return;
            GUI.depth = 10; // behind the dialogue box
            float s = Screen.height / 1080f;

            // Letterbox bars.
            float bh = Screen.height * 0.1f * Mathf.SmoothStep(0f, 1f, _bars);
            if (bh > 0.5f)
            {
                Fill(new Rect(0, 0, Screen.width, bh), Color.black);
                Fill(new Rect(0, Screen.height - bh, Screen.width, bh), Color.black);
            }

            if (Playing && _skipFade < 0f)
            {
                if (_skipStyle == null) _skipStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, wordWrap = false, clipping = TextClipping.Overflow };
                _skipStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(17f * s * GameSettings.TextScale));
                string key = GameInput.InteractKey;
                string text = $"Hold {key} to skip";
                float a = _skipHeld > 0f ? 1f : 0.55f;
                var r = new Rect(Screen.width - 330f * s, Screen.height - bh * 0.5f - 14f * s, 260f * s, 28f * s);
                _skipStyle.normal.textColor = new Color(1f, 0.97f, 0.88f, a);
                GUI.Label(r, text, _skipStyle);
                // Progress ring stand-in: a small pill that fills while held.
                var pill = new Rect(r.xMax + 12f * s, r.center.y - 6f * s, 40f * s, 12f * s);
                PromptDraw.Round(pill, new Color(1f, 1f, 1f, 0.2f * a), 6f * s);
                float p = Mathf.Clamp01(_skipHeld / skipHoldSeconds);
                if (p > 0f) PromptDraw.Round(new Rect(pill.x, pill.y, Mathf.Max(pill.height, pill.width * p), pill.height), MenuWidgets.Gold, 6f * s);
            }

            if (_black > 0.001f) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, _black));
        }

        private static void Fill(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
