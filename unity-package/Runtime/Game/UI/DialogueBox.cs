using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// IMGUI dialogue box: a name tag, typewriter text, and a bobbing "next" arrow. Lines with a recorded
    /// voice (<see cref="VoiceLines"/>) play it and type in step with it; the rest type with soft voice blips. Interact, Attack or Jump skips the typing, then advances to the next line; the last
    /// press closes it. Asa's input is locked while it is open.
    /// Lines may contain button tokens that follow the device in use: {interact} {attack} {jump}
    /// {sail} {hop} {helix} {lockon}.
    /// Runs after gameplay scripts so the press that closes the box can't also swing or jump.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class DialogueBox : MonoBehaviour
    {
        public static DialogueBox Instance { get; private set; }

        /// <summary>True while a conversation is on screen.</summary>
        public static bool IsOpen => Instance != null && Instance._open;
        /// <summary>True while the current line is still typing out.</summary>
        public static bool IsTyping => IsOpen && Instance._shown < Instance._text.Length;
        /// <summary>Whoever opened the current conversation (e.g. a <see cref="Villager"/>), or null.</summary>
        public static object Owner => IsOpen ? Instance._owner : null;
        /// <summary>Time.frameCount of the last close (so the closing press doesn't immediately reopen a talk).</summary>
        public static int LastClosedFrame { get; private set; } = -1;
        /// <summary>True while the current line's recorded voice (<see cref="VoiceLines"/>) is playing.</summary>
        public static bool IsVoiced => IsOpen && Instance._clip != null && VoiceLines.IsPlaying && VoiceLines.Current == Instance._clip;
        /// <summary>True while the current speaker is talking: the voice clip plays or the text still types.</summary>
        public static bool IsSpeaking => IsVoiced || IsTyping;
        /// <summary>Loudness of the voiced line (0..1) for mouths; 0 when unvoiced.</summary>
        public static float VoiceLevel => IsVoiced ? VoiceLines.Level : 0f;

        [Tooltip("Characters per second.")]
        public float charsPerSecond = 40f;
        [Tooltip("Extra pause after . ! ? and after commas.")]
        public float sentencePause = 0.22f, commaPause = 0.08f;
        [Tooltip("A blip every this many letters.")]
        public int blipEvery = 3;
        [Range(0f, 1f)] public float blipVolume = 0.16f;

        private bool _open;
        private readonly List<string> _lines = new List<string>();
        private int _index;
        private string _text = "";
        private float _shown;
        private int _lastBlipChar;
        private float _pause;
        private string _speaker = "";
        private Color _nameColor = Color.white;
        private object _owner;
        private float _pitch = 1.8f;
        private int _openedFrame = -1;
        private float _openT;
        private bool _lockedPlayer;
        private System.Action _onClosed;
        private bool _auto;            // narration: lines advance on a timer, presses are ignored
        private float _autoSeconds = 4f;
        private float _lineT;
        private string _voiceSpeaker = "";   // whose recordings to look up (usually the name on the tag)
        private AudioClip _clip;             // the current line's recording, or null (then it blips)
        private float _voicedCps;            // typing speed that finishes around 85% into the clip

        private GUIStyle _textStyle, _nameStyle, _arrowStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (_open) Close();
            Instance = null;
        }

        /// <summary>
        /// Opens a conversation. Returns false if there is nothing to say or one is already open.
        /// Creates the box if the scene doesn't have one. Each line plays its recorded voice if there is one
        /// (looked up under <paramref name="voiceSpeaker"/>, default the shown <paramref name="speaker"/>).
        /// </summary>
        public static bool Open(string speaker, IList<string> lines, Color nameColor, object owner = null, float voicePitch = 1.8f, System.Action onClosed = null, string voiceSpeaker = null)
        {
            if (lines == null) return false;
            if (Instance == null) new GameObject("Dialogue Box").AddComponent<DialogueBox>();
            var box = Instance;
            if (box == null || box._open) return false;
            box._lines.Clear();
            foreach (var l in lines) if (!string.IsNullOrEmpty(l)) box._lines.Add(l);
            if (box._lines.Count == 0) return false;

            box._speaker = speaker ?? "";
            box._voiceSpeaker = string.IsNullOrEmpty(voiceSpeaker) ? box._speaker : voiceSpeaker;
            box._nameColor = nameColor;
            box._owner = owner;
            box._pitch = voicePitch;
            box._onClosed = onClosed;
            box._auto = false;
            box._open = true;
            box._openedFrame = Time.frameCount;
            box._openT = 0f;
            box.ShowLine(0);

            var p = PlayerController.Instance;
            box._lockedPlayer = p != null && !p.InputLocked;
            if (p != null) p.InputLocked = true;
            return true;
        }

        /// <summary>
        /// Opens narration for a cutscene: each line stays up for <paramref name="secondsPerLine"/> (from when it
        /// starts typing) and then the next one follows; the last closes the box. A voiced line stays up until its
        /// recording has finished, if that is longer. Presses are ignored, so the cutscene controls skipping (via
        /// <see cref="CloseNow"/>). Returns false if a conversation is already open.
        /// </summary>
        public static bool OpenTimed(string speaker, IList<string> lines, Color nameColor, float secondsPerLine, object owner = null, float voicePitch = 1.8f, System.Action onClosed = null, string voiceSpeaker = null)
        {
            if (!Open(speaker, lines, nameColor, owner, voicePitch, onClosed, voiceSpeaker)) return false;
            Instance._auto = true;
            Instance._autoSeconds = Mathf.Max(1f, secondsPerLine);
            Instance._lineT = 0f;
            return true;
        }

        /// <summary>Closes the box now (e.g. if a cutscene needs the screen).</summary>
        public static void CloseNow()
        {
            if (IsOpen) Instance.Close();
        }

        private void ShowLine(int i)
        {
            _index = i;
            _text = Format(_lines[i]);
            _shown = 0f;
            _lastBlipChar = 0;
            _pause = 0f;
            _lineT = 0f;
            StartVoice();
        }

        /// <summary>Plays the line's recording (if any) and paces the typing to it: done ~85% of the way in.</summary>
        private void StartVoice()
        {
            StopVoice();
            _clip = VoiceLines.Find(_voiceSpeaker, _lines[_index]);
            if (_clip == null) return;
            VoiceLines.Play(_clip);
            float typeSeconds = Mathf.Max(0.3f, _clip.length * 0.85f);
            _voicedCps = Mathf.Max(6f, _text.Length / typeSeconds);
        }

        private void StopVoice()
        {
            if (_clip != null && VoiceLines.Current == _clip) VoiceLines.Stop();
            _clip = null;
        }

        private void Close()
        {
            StopVoice();
            _open = false;
            _auto = false;
            LastClosedFrame = Time.frameCount;
            var p = PlayerController.Instance;
            if (p != null && _lockedPlayer && !TitleScreen.Active) p.InputLocked = false;
            _lockedPlayer = false;
            _owner = null;
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        private static string Format(string s)
        {
            if (s.IndexOf('{') < 0) return s;
            return s.Replace("{interact}", GameInput.InteractKey)
                    .Replace("{attack}", GameInput.AttackKey)
                    .Replace("{jump}", GameInput.JumpKey)
                    .Replace("{sail}", GameInput.SailKey)
                    .Replace("{hop}", GameInput.HopKey)
                    .Replace("{helix}", GameInput.HelixKey)
                    .Replace("{lockon}", GameInput.LockOnKey);
        }

        private void Update()
        {
            if (!_open || HUD.IsMenuOpen) return;
            float dt = Time.unscaledDeltaTime;
            _openT += dt;

            // Keep Asa still for the whole talk (something else may have unlocked her, e.g. a respawn).
            var p = PlayerController.Instance;
            if (p != null && !p.InputLocked) { p.InputLocked = true; _lockedPlayer = true; }

            Type(dt);

            if (_auto)
            {
                _lineT += dt;
                // A voiced line holds until its recording has finished (plus a breath).
                float hold = _clip != null ? Mathf.Max(_autoSeconds, _clip.length + 0.45f) : _autoSeconds;
                if (_lineT < hold) return;
                if (_index + 1 < _lines.Count) ShowLine(_index + 1);
                else Close();
                return;
            }

            if (Time.frameCount == _openedFrame) return; // the press that opened the box
            var input = GameInput.Current;
            if (!(input.InteractPressed || input.AttackPressed || input.JumpPressed)) return;

            if (_shown < _text.Length)
            {
                _shown = _text.Length; // skip the typing (the voice, if any, carries on)
                return;
            }
            if (_index + 1 < _lines.Count)
            {
                ShowLine(_index + 1);
                if (_clip == null)
                    GameAudio.Play(GameAudio.Sfx.DialogueBlip, Vector3.zero, blipVolume * 1.4f, Mathf.Lerp(1f, _pitch, 0.3f) * 0.9f);
            }
            else Close();
        }

        private void Type(float dt)
        {
            if (_shown >= _text.Length) return;
            bool voiced = _clip != null;
            // Voiced lines type at an even pace matched to the recording (its own pauses are in the audio).
            if (!voiced && _pause > 0f) { _pause -= dt; return; }
            float before = _shown;
            _shown = Mathf.Min(_text.Length, _shown + (voiced ? _voicedCps : charsPerSecond) * dt);
            if (voiced) return;
            int from = Mathf.FloorToInt(before), to = Mathf.FloorToInt(_shown);
            for (int i = from; i < to && i < _text.Length; i++)
            {
                char c = _text[i];
                if (char.IsLetterOrDigit(c) && i - _lastBlipChar >= blipEvery)
                {
                    _lastBlipChar = i;
                    // A soft, high blip with a little wobble in pitch, like a voice.
                    GameAudio.Play(GameAudio.Sfx.DialogueBlip, Vector3.zero, blipVolume, Mathf.Lerp(1f, _pitch, 0.3f) * Random.Range(0.94f, 1.06f));
                }
                bool endOfWord = i + 1 >= _text.Length || _text[i + 1] == ' ' || _text[i + 1] == '\n';
                if ((c == '.' || c == '!' || c == '?') && endOfWord && i + 1 < _text.Length)
                {
                    _pause = sentencePause;
                    _shown = i + 1;
                    break;
                }
                if ((c == ',' || c == ';' || c == ':') && endOfWord)
                {
                    _pause = commaPause;
                    _shown = i + 1;
                    break;
                }
            }
        }

        private void EnsureStyles()
        {
            if (_textStyle != null) return;
            _textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, alignment = TextAnchor.UpperLeft };
            _textStyle.normal.textColor = new Color(1f, 0.98f, 0.92f);
            _nameStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            _arrowStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }

        private void OnGUI()
        {
            if (!_open || TitleScreen.Active || PhotoMode.Active) return;
            EnsureStyles();
            float s = Screen.height / 1080f;
            float ts = GameSettings.TextScale; // accessibility text size
            _textStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(30f * s * ts));
            _nameStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(25f * s * Mathf.Lerp(1f, ts, 0.6f)));
            _arrowStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(24f * s));

            // Pop in: a quick ease-out scale from the bottom.
            float u = Mathf.Clamp01(_openT / 0.18f);
            float pop = 1f - (1f - u) * (1f - u);
            float w = Mathf.Min(1180f * s * Mathf.Lerp(1f, ts, 0.5f), Screen.width - 48f * s);
            float h = Mathf.Min(200f * s * ts, Screen.height * 0.45f);
            float cx = Screen.width * 0.5f;
            float bottom = Screen.height - 46f * s;
            var box = new Rect(cx - w * 0.5f * (0.9f + 0.1f * pop), bottom - h * pop, w * (0.9f + 0.1f * pop), h * pop);
            float alpha = pop;

            // Panel: a dark outline, deep blue-violet body, faint lighter inner rim.
            float rad = 22f * s;
            PromptDraw.Round(new Rect(box.x - 3f * s, box.y - 3f * s, box.width + 6f * s, box.height + 6f * s), new Color(0.03f, 0.03f, 0.08f, 0.55f * alpha), rad + 3f * s);
            PromptDraw.Round(box, new Color(0.10f, 0.11f, 0.22f, 0.90f * alpha), rad);
            PromptDraw.Round(new Rect(box.x + 6f * s, box.y + 6f * s, box.width - 12f * s, box.height - 12f * s), new Color(1f, 1f, 1f, 0.05f * alpha), rad - 6f * s);
            if (u < 1f) return;

            // Name tag on the top-left edge.
            if (!string.IsNullOrEmpty(_speaker))
            {
                Vector2 ns = _nameStyle.CalcSize(new GUIContent(_speaker));
                var tag = new Rect(box.x + 34f * s, box.y - 24f * s, ns.x + 40f * s, 46f * s);
                PromptDraw.Round(new Rect(tag.x - 2f * s, tag.y - 2f * s, tag.width + 4f * s, tag.height + 4f * s), new Color(0.03f, 0.03f, 0.08f, 0.6f), 16f * s);
                PromptDraw.Round(tag, _nameColor, 14f * s);
                PromptDraw.Round(new Rect(tag.x + 4f * s, tag.y + 3f * s, tag.width - 8f * s, tag.height * 0.42f), new Color(1f, 1f, 1f, 0.18f), 10f * s);
                _nameStyle.normal.textColor = Luminance(_nameColor) > 0.55f ? new Color(0.14f, 0.1f, 0.12f) : Color.white;
                GUI.Label(tag, _speaker, _nameStyle);
            }

            // Typewriter text. The untyped rest is drawn invisible so words never jump between lines.
            int n = Mathf.Clamp(Mathf.FloorToInt(_shown), 0, _text.Length);
            string visible = Escape(_text.Substring(0, n));
            string rest = n < _text.Length ? "<color=#00000000>" + Escape(_text.Substring(n)) + "</color>" : "";
            var textRect = new Rect(box.x + 46f * s, box.y + 38f * s, box.width - 110f * s, box.height - 56f * s);
            var shadow = new Rect(textRect.x + 2f * s, textRect.y + 2f * s, textRect.width, textRect.height);
            var c = _textStyle.normal.textColor;
            _textStyle.normal.textColor = new Color(0f, 0f, 0.05f, 0.55f);
            GUI.Label(shadow, "<color=#00000088>" + visible + "</color>" + rest, _textStyle);
            _textStyle.normal.textColor = c;
            GUI.Label(textRect, visible + rest, _textStyle);

            // A little bobbing arrow once the line has finished (narration advances by itself).
            if (n >= _text.Length && !_auto)
            {
                float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 6f * s;
                var ar = new Rect(box.xMax - 64f * s, box.yMax - 50f * s + bob, 36f * s, 30f * s);
                bool last = _index + 1 >= _lines.Count;
                _arrowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.5f);
                GUI.Label(new Rect(ar.x + 2f * s, ar.y + 2f * s, ar.width, ar.height), last ? "■" : "▼", _arrowStyle);
                _arrowStyle.normal.textColor = new Color(1f, 0.86f, 0.45f);
                GUI.Label(ar, last ? "■" : "▼", _arrowStyle);
            }
        }

        private static float Luminance(Color c) => c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;

        // Rich text is on for the invisible tail, so stray angle brackets in a line must not open a tag.
        private static string Escape(string s) => s.IndexOf('<') < 0 ? s : s.Replace("<", "<​");
    }
}
