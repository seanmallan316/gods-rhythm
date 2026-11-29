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

        private GUIStyle _textStyle, _nameStyle;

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
            CelticStyle.ApplyFont(_textStyle, CelticFont.Body);
            _textStyle.normal.textColor = CelticStyle.ParchInk;
            _nameStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            CelticStyle.ApplyFont(_nameStyle, CelticFont.Title);
        }

        // The typed text with its last few letters fading in, rebuilt only when it changes.
        private readonly System.Text.StringBuilder _sb = new System.Text.StringBuilder(256);
        private string _builtText;
        private int _builtShown = -1, _builtFade = -1;
        private string _built = "";

        private static readonly string[] FadeHex = { "22", "44", "66", "88", "AA", "CC", "EE" };

        private string BuildTyped(int n)
        {
            const int Tail = 4;
            float frac = _shown - Mathf.Floor(_shown);
            int fadeKey = n >= _text.Length ? 0 : 1 + Mathf.Clamp(Mathf.FloorToInt(frac * 4f), 0, 3);
            if (ReferenceEquals(_builtText, _text) && _builtShown == n && _builtFade == fadeKey) return _built;
            _builtText = _text;
            _builtShown = n;
            _builtFade = fadeKey;
            _sb.Length = 0;
            int solid = n >= _text.Length ? n : Mathf.Max(0, n - Tail);
            AppendEscaped(_sb, _text, 0, solid);
            if (solid < n)
            {
                // The newest letters are fainter: each one a step lighter than the one before it.
                for (int i = solid; i < n; i++)
                {
                    int step = Mathf.Clamp(Mathf.RoundToInt((n - i - frac) * (FadeHex.Length / (float)Tail)), 0, FadeHex.Length - 1);
                    _sb.Append("<color=#").Append(InkHex).Append(FadeHex[step]).Append('>');
                    AppendEscaped(_sb, _text, i, i + 1);
                    _sb.Append("</color>");
                }
            }
            if (n < _text.Length)
            {
                _sb.Append("<color=#00000000>");
                AppendEscaped(_sb, _text, n, _text.Length);
                _sb.Append("</color>");
            }
            _built = _sb.ToString();
            return _built;
        }

        private const string InkHex = "301F12"; // CelticStyle.ParchInk

        // Rich text is on for the fades and the invisible tail, so stray angle brackets must not open a tag.
        private static void AppendEscaped(System.Text.StringBuilder sb, string s, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                char c = s[i];
                sb.Append(c);
                if (c == '<') sb.Append('​');
            }
        }

        private void OnGUI()
        {
            if (!_open || TitleScreen.Active || PhotoMode.Active) return;
            EnsureStyles();
            float s = Screen.height / 1080f;
            float ts = GameSettings.TextScale; // accessibility text size
            _textStyle.fontSize = CelticStyle.FontPx(CelticFont.Body, 30f * s * ts, 12);
            _nameStyle.fontSize = CelticStyle.FontPx(CelticFont.Title, 27f * s * Mathf.Lerp(1f, ts, 0.6f), 11);

            // Pop in: a quick ease-out scale from the bottom.
            float u = Mathf.Clamp01(_openT / 0.18f);
            float pop = 1f - (1f - u) * (1f - u);
            float w = Mathf.Min(1180f * s * Mathf.Lerp(1f, ts, 0.5f), Screen.width - 48f * s);
            float h = Mathf.Min(200f * s * ts, Screen.height * 0.45f);
            float cx = Screen.width * 0.5f;
            float bottom = Screen.height - 46f * s;
            var box = new Rect(cx - w * 0.5f * (0.9f + 0.1f * pop), bottom - h * pop, w * (0.9f + 0.1f * pop), h * pop);
            float alpha = pop;

            // Panel: warm parchment with fibres and darker edges, double gold rules and knot corners.
            CelticStyle.ParchmentPanel(box, s, 0.97f * alpha);
            if (u < 1f) return;

            // Name tag: the speaker's name in Uncial on a gold swallowtail ribbon, with a jewel in their colour.
            if (!string.IsNullOrEmpty(_speaker))
            {
                Vector2 ns = _nameStyle.CalcSize(CelticStyle.Temp(_speaker));
                float th = 50f * s * Mathf.Lerp(1f, ts, 0.4f);
                float tail = CelticStyle.RibbonTail(th);
                float jewel = th * 0.42f;
                var tag = new Rect(box.x + 30f * s, box.y - th * 0.52f, ns.x + tail * 2f + jewel + 22f * s, th);
                float tagA = Mathf.Clamp01(_openT / 0.35f);
                CelticStyle.Ribbon(tag, tagA);
                var jr = new Rect(tag.x + tail + 2f * s, tag.center.y - jewel * 0.5f, jewel, jewel);
                PromptDraw.Round(CelticStyle.Expand(jr, 2.5f * s), new Color(0.06f, 0.04f, 0.03f, 0.9f * tagA), jewel * 0.5f + 2.5f * s);
                PromptDraw.Round(CelticStyle.Expand(jr, 1.2f * s), new Color(CelticStyle.GoldDeep.r, CelticStyle.GoldDeep.g, CelticStyle.GoldDeep.b, tagA), jewel * 0.5f + 1.2f * s);
                PromptDraw.Round(jr, new Color(_nameColor.r, _nameColor.g, _nameColor.b, tagA), jewel * 0.5f);
                PromptDraw.Round(new Rect(jr.x + jewel * 0.2f, jr.y + jewel * 0.15f, jewel * 0.32f, jewel * 0.32f), new Color(1f, 1f, 1f, 0.7f * tagA), jewel * 0.16f);
                var nr = new Rect(jr.xMax + 6f * s, tag.y - th * 0.03f, ns.x + 8f * s, th);
                CelticStyle.InkText(nr, _speaker, _nameStyle, new Color(CelticStyle.ParchInk.r, CelticStyle.ParchInk.g, CelticStyle.ParchInk.b, tagA), Mathf.Max(1f, 1.2f * s));
            }

            // Typewriter text in dark ink; the newest letters fade in. The untyped rest is drawn invisible so
            // words never jump between lines.
            int n = Mathf.Clamp(Mathf.FloorToInt(_shown), 0, _text.Length);
            var textRect = new Rect(box.x + 46f * s, box.y + 38f * s, box.width - 110f * s, box.height - 56f * s);
            _textStyle.normal.textColor = CelticStyle.ParchInk;
            GUI.Label(textRect, BuildTyped(n), _textStyle);

            // Once the line has finished (narration advances by itself): a small spinning gold triskele,
            // or a still one in a soft glow on the last line.
            if (n >= _text.Length && !_auto)
            {
                bool last = _index + 1 >= _lines.Count;
                float bob = last ? 0f : Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 4f * s;
                float d = 34f * s;
                var ar = new Rect(box.xMax - 66f * s, box.yMax - 54f * s + bob, d, d);
                float glow = 0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
                CelticStyle.Tex(CelticStyle.Expand(ar, d * 0.45f), CelticStyle.GlowTexture, new Color(1f, 0.86f, 0.45f, glow));
                CelticStyle.Triskele(ar, last ? 0f : Time.unscaledTime * 140f, Color.white);
            }
        }

        private static float Luminance(Color c) => c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;

        // Rich text is on for the invisible tail, so stray angle brackets in a line must not open a tag.
        private static string Escape(string s) => s.IndexOf('<') < 0 ? s : s.Replace("<", "<​");
    }
}
