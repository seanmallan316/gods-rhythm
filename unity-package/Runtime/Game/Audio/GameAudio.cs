using System.Collections.Generic;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Procedurally synthesised placeholder audio, so the prototype has sound with no
    /// asset files: Helix notes (bell-like tones), simple SFX, and an ambient pad.
    /// Replace clips with recorded/produced audio later; call sites stay the same.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        public enum Sfx { Jump, Land, Roll, Bonk, Climb, Hurt, Swing, Hit, Parry, Splash, SailUp, SongLearned, Restore, Beat }

        public static GameAudio Instance { get; private set; }

        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float sfxVolume = 0.7f;
        [Range(0f, 1f)] public float noteVolume = 0.8f;
        [Range(0f, 1f)] public float ambientVolume = 0.25f;

        private const int SampleRate = 44100;
        private readonly Dictionary<Base, AudioClip> _notes = new Dictionary<Base, AudioClip>();
        private readonly Dictionary<Sfx, AudioClip> _sfx = new Dictionary<Sfx, AudioClip>();
        private AudioSource[] _pool;
        private int _next;
        private AudioSource _ambient;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            foreach (var b in Bases.All) _notes[b] = MakeBell(b.Frequency(), 1.6f, "note_" + b);
            BuildSfx();
            _pool = new AudioSource[16];
            for (int i = 0; i < _pool.Length; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _pool[i] = src;
            }
            _ambient = gameObject.AddComponent<AudioSource>();
            _ambient.clip = MakeAmbientPad(8f);
            _ambient.loop = true;
            _ambient.volume = ambientVolume * masterVolume;
            _ambient.Play();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Ambient pad volume follows how much song a place has (silent places are quiet).</summary>
        public void SetAmbientLevel(float song01)
        {
            if (_ambient != null) _ambient.volume = ambientVolume * masterVolume * Mathf.Lerp(0.15f, 1f, song01);
        }

        public static void PlayNote(Base b, float volume = 1f)
        {
            var a = Instance;
            if (a == null) return;
            a.PlayClip(a._notes[b], a.noteVolume * volume, 1f);
        }

        public static void Play(Sfx s, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            var a = Instance;
            if (a == null || !a._sfx.TryGetValue(s, out var clip)) return;
            a.PlayClip(clip, a.sfxVolume * volume, pitch * Random.Range(0.96f, 1.04f));
        }

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            var src = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            src.pitch = pitch;
            src.volume = volume * masterVolume;
            src.clip = clip;
            src.Play();
        }

        // ------------------------------------------------------------ synthesis

        private void BuildSfx()
        {
            _sfx[Sfx.Jump] = MakeSweep(320f, 620f, 0.12f, 0.35f, "jump");
            _sfx[Sfx.Land] = MakeThump(110f, 0.12f, 0.6f, "land");
            _sfx[Sfx.Roll] = MakeNoise(0.25f, 0.25f, 0.4f, "roll");
            _sfx[Sfx.Bonk] = MakeThump(80f, 0.2f, 0.9f, "bonk");
            _sfx[Sfx.Climb] = MakeNoise(0.18f, 0.2f, 0.25f, "climb");
            _sfx[Sfx.Hurt] = MakeSweep(500f, 180f, 0.22f, 0.5f, "hurt");
            _sfx[Sfx.Swing] = MakeNoise(0.14f, 0.35f, 0.9f, "swing");
            _sfx[Sfx.Hit] = MakeThump(160f, 0.1f, 0.9f, "hit");
            _sfx[Sfx.Parry] = MakeBell(1318.5f, 0.6f, "parry");
            _sfx[Sfx.Splash] = MakeNoise(0.6f, 0.6f, 0.2f, "splash");
            _sfx[Sfx.SailUp] = MakeNoise(0.4f, 0.4f, 0.1f, "sail");
            _sfx[Sfx.SongLearned] = MakeChord(new[] { 392f, 523.25f, 659.25f, 784f }, 2.4f, "learned");
            _sfx[Sfx.Restore] = MakeChord(new[] { 261.63f, 392f, 523.25f, 659.25f, 1046.5f }, 3.5f, "restore");
            _sfx[Sfx.Beat] = MakeThump(220f, 0.05f, 0.25f, "beat");
        }

        private static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Bell / marimba-like tone: a few inharmonic partials with exponential decay.</summary>
        public static AudioClip MakeBell(float freq, float seconds, string name)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            float[] ratios = { 1f, 2f, 3.01f, 4.2f, 5.43f };
            float[] amps = { 1f, 0.45f, 0.22f, 0.12f, 0.06f };
            float[] decays = { 2.6f, 4f, 6f, 9f, 12f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int p = 0; p < ratios.Length; p++)
                    s += amps[p] * Mathf.Exp(-decays[p] * t) * Mathf.Sin(2f * Mathf.PI * freq * ratios[p] * t);
                float attack = Mathf.Clamp01(t / 0.004f);
                d[i] = s * attack * 0.35f;
            }
            return Clip(name, d);
        }

        private static AudioClip MakeChord(float[] freqs, float seconds, string name)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            for (int k = 0; k < freqs.Length; k++)
            {
                float start = k * 0.09f; // arpeggiated
                for (int i = (int)(start * SampleRate); i < n; i++)
                {
                    float t = i / (float)SampleRate - start;
                    d[i] += Mathf.Exp(-1.6f * t) * (Mathf.Sin(2f * Mathf.PI * freqs[k] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * freqs[k] * t)) * 0.16f;
                }
            }
            return Clip(name, d);
        }

        private static AudioClip MakeSweep(float f0, float f1, float seconds, float gain, string name)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float f = Mathf.Lerp(f0, f1, u);
                phase += 2f * Mathf.PI * f / SampleRate;
                d[i] = Mathf.Sin(phase) * (1f - u) * gain;
            }
            return Clip(name, d);
        }

        private static AudioClip MakeThump(float freq, float seconds, float gain, string name)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float f = freq * (1f + 2f * Mathf.Exp(-t * 40f));
                phase += 2f * Mathf.PI * f / SampleRate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 18f) * gain;
            }
            return Clip(name, d);
        }

        private static AudioClip MakeNoise(float seconds, float gain, float brightness, string name)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * Mathf.Lerp(0.02f, 0.6f, brightness);
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f));
                d[i] = lp * env * gain;
            }
            return Clip(name, d);
        }

        /// <summary>Soft looping pad on the Helix pitches, so the world gently hums.</summary>
        private static AudioClip MakeAmbientPad(float seconds)
        {
            int n = (int)(SampleRate * seconds);
            var d = new float[n];
            float[] f = { 196f, 293.66f, 392f, 440f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int k = 0; k < f.Length; k++)
                {
                    // Whole cycles over the loop length so it loops seamlessly.
                    float fr = Mathf.Round(f[k] * seconds) / seconds;
                    float lfo = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (k + 1) / seconds * t);
                    s += Mathf.Sin(2f * Mathf.PI * fr * t) * lfo;
                }
                d[i] = s * 0.05f;
            }
            return Clip("ambient_pad", d);
        }
    }
}
