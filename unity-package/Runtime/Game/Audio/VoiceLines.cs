using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Recorded dialogue (voice acting). Every spoken line has a clip named by <see cref="Key"/>:
    /// slug(speaker) + "_" + FNV-1a 32-bit hash (8 lowercase hex chars) of the normalised line, stored at
    /// Resources/GRVoice/&lt;key&gt;.mp3 (Runtime/Game/Audio/Resources/GRVoice). See docs/voice/README.md.
    ///
    /// Normalising: rich-text tags (&lt;b&gt;, &lt;color=...&gt;) are stripped, whitespace (newlines too) collapses to
    /// single spaces, and the ends are trimmed. The hash runs over the UTF-8 bytes of that string.
    /// Lines that contain a runtime button token ({interact}, {attack} ...) are not voiced: the button shown
    /// depends on the device in use, so <see cref="Key"/> returns null for them (they keep the typing blips).
    /// Lines built at runtime with numbers or directions in them simply have no clip.
    ///
    /// One voice channel plays everything (2D, not muffled by the underwater listener filter), so two lines
    /// never talk over each other. It follows the same volume as Asa's voice (GameAudio voice x master x
    /// GameAudio.SfxVolume, which the settings menu scales), pauses with the pause menu, and ducks the music
    /// while someone speaks (<see cref="MusicDuck"/>). <see cref="Level"/> is the playing line's loudness
    /// (0..1) for mouths and jaws.
    /// </summary>
    public static class VoiceLines
    {
        public const string ResourceFolder = "GRVoice";
        /// <summary>Speaker name used for narration (the intro, the ending, story captions).</summary>
        public const string NarratorSpeaker = "Narrator";

        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        private static readonly StringBuilder Sb = new StringBuilder(256);
        private static VoiceChannel _player;

        // ------------------------------------------------------------ keys

        /// <summary>True if the line carries a runtime button token such as {attack}.</summary>
        public static bool HasButtonToken(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            int open = text.IndexOf('{');
            return open >= 0 && text.IndexOf('}', open) > open;
        }

        /// <summary>Strips rich-text tags, collapses whitespace to single spaces and trims.</summary>
        public static string Normalise(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            Sb.Length = 0;
            bool space = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '<')
                {
                    int close = text.IndexOf('>', i + 1);
                    if (close > i && IsRichTag(text, i + 1, close)) { i = close; continue; }
                }
                if (char.IsWhiteSpace(c)) { space = Sb.Length > 0; continue; }
                if (space) { Sb.Append(' '); space = false; }
                Sb.Append(c);
            }
            return Sb.ToString();
        }

        // A Unity rich-text tag: <b> </b> <i> <size=..> <color=..> <material=..> <quad ..>.
        private static bool IsRichTag(string s, int start, int end)
        {
            int i = start;
            if (i < end && s[i] == '/') i++;
            int nameStart = i;
            while (i < end && char.IsLetter(s[i])) i++;
            if (i == nameStart) return false;
            string name = s.Substring(nameStart, i - nameStart).ToLowerInvariant();
            if (i < end && s[i] != '=' && s[i] != ' ') return false;
            return name == "b" || name == "i" || name == "size" || name == "color" || name == "material" || name == "quad";
        }

        /// <summary>"Captain Isolde Brine" -> "captain_isolde_brine" (lowercase letters and digits, '_' between words).</summary>
        public static string Slug(string speaker)
        {
            if (string.IsNullOrEmpty(speaker)) return "anon";
            var sb = new StringBuilder(speaker.Length);
            bool gap = false;
            foreach (char ch in speaker)
            {
                char c = char.ToLowerInvariant(ch);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    if (gap && sb.Length > 0) sb.Append('_');
                    gap = false;
                    sb.Append(c);
                }
                else gap = true;
            }
            return sb.Length > 0 ? sb.ToString() : "anon";
        }

        /// <summary>FNV-1a 32-bit over the UTF-8 bytes of the string.</summary>
        public static uint Fnv1a(string s)
        {
            uint h = 2166136261u;
            byte[] bytes = Encoding.UTF8.GetBytes(s ?? "");
            for (int i = 0; i < bytes.Length; i++)
            {
                h ^= bytes[i];
                h = unchecked(h * 16777619u);
            }
            return h;
        }

        /// <summary>The clip name for a line, or null if the line isn't voiced (button tokens, no letters).</summary>
        public static string Key(string speaker, string text)
        {
            if (string.IsNullOrEmpty(text) || HasButtonToken(text)) return null;
            string n = Normalise(text);
            bool letters = false;
            for (int i = 0; i < n.Length && !letters; i++) letters = char.IsLetter(n[i]);
            if (!letters) return null;
            return Slug(speaker) + "_" + Fnv1a(n).ToString("x8");
        }

        /// <summary>The recorded clip for a line (Resources/GRVoice/&lt;key&gt;), or null. Results, misses too, are cached.</summary>
        public static AudioClip Find(string speaker, string text)
        {
            string key = Key(speaker, text);
            if (key == null) return null;
            if (Cache.TryGetValue(key, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(ResourceFolder + "/" + key);
            Cache[key] = clip;
            return clip;
        }

        // ------------------------------------------------------------ playback

        /// <summary>The voice channel's volume (same chain as <see cref="GameAudio.Voice"/>).</summary>
        public static float Volume
        {
            get
            {
                var a = GameAudio.Instance;
                float v = a != null ? a.voiceVolume * a.masterVolume : 0.64f * GameSettings.SfxVolume;
                return Mathf.Clamp01(v * GameAudio.SfxVolume * 1.2f);
            }
        }

        /// <summary>True while a voice line is playing.</summary>
        public static bool IsPlaying => _player != null && _player.Playing;
        /// <summary>The clip playing now, or null.</summary>
        public static AudioClip Current => IsPlaying ? _player.Source.clip : null;
        /// <summary>Loudness of the playing line, 0..1 (smoothed), for lip sync.</summary>
        public static float Level => _player != null ? _player.Level : 0f;
        /// <summary>Music gain while someone speaks (1 = no duck). Read by the MusicDirector.</summary>
        public static float MusicDuck => _player != null ? _player.Duck : 1f;

        /// <summary>Plays a clip on the voice channel, cutting off whatever line was playing.</summary>
        public static void Play(AudioClip clip)
        {
            if (clip == null) return;
            var p = Player();
            if (p == null) return;
            p.PlayLine(clip, Volume);
        }

        /// <summary>Stops the line playing now (if any).</summary>
        public static void Stop()
        {
            if (_player != null) _player.StopLine();
        }

        /// <summary>
        /// Speaks a line outside the dialogue box (a caption, a shouted praise, a narrator beat). Returns the
        /// clip length in seconds, or 0 if the line has no recording.
        /// </summary>
        public static float Speak(string speaker, string text)
        {
            var clip = Find(speaker, text);
            if (clip == null) return 0f;
            Play(clip);
            return clip.length;
        }

        /// <summary>Narrator line (speaker "Narrator").</summary>
        public static float Narrate(string text) => Speak(NarratorSpeaker, text);

        private static VoiceChannel Player()
        {
            if (_player != null) return _player;
            if (!Application.isPlaying) return null;
            var go = new GameObject("Voice Lines");
            Object.DontDestroyOnLoad(go);
            _player = go.AddComponent<VoiceChannel>();
            return _player;
        }

        internal static void Forget(VoiceChannel channel)
        {
            if (_player == channel) _player = null;
        }
    }
}
