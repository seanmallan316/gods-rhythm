using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Adaptive music. Picks a state (Title, Explore, Combat, Boss, Sailing, plus a Victory sting) from what is
    /// happening around Asa and moves between them on bar lines of the world's BeatClock, so changes land
    /// musically. Tracks come from Resources/GRMusic (see the README there): one full clip per state, or stems
    /// (base, rhythm, melody) that fade in with intensity. A clip named like "combat_120bpm" sets the world
    /// tempo while it plays. With no clips, a soft procedural placeholder (pad chords, a light pulse on the
    /// beat, more drive in Combat and Boss) is synthesised once, so the game has music until real tracks arrive.
    /// </summary>
    public sealed class MusicDirector : MonoBehaviour
    {
        public enum State { None, Title, Explore, Combat, Boss, Sailing, Victory }

        public static MusicDirector Instance { get; private set; }

        /// <summary>The state the music is playing now (after the bar-line switch).</summary>
        public static State Current => Instance != null ? Instance._committed : State.None;

        /// <summary>
        /// Optional hook for a time-of-day system: return true at night (Explore then uses explore_night).
        /// When unset, night is guessed from RenderSettings.sun (below the horizon or very dim).
        /// </summary>
        public static System.Func<bool> NightProvider;

        [Header("Mix")]
        [Range(0f, 1.5f)] public float clipGain = 0.8f;
        [Range(0f, 1f)] public float placeholderGain = 0.32f;
        [Tooltip("In silenced places the music is quieter and sparser; it fills out as the song is restored.")]
        public bool followRestoration = true;
        [Range(0f, 1f)] public float pauseDuck = 0.55f;

        [Header("Detection")]
        public float combatRadius = 15f;
        [Tooltip("Seconds combat music holds after the last engaged enemy.")]
        public float combatHold = 4f;
        public float bossRadius = 45f;
        public float bossHold = 2f;

        [Header("Transitions")]
        [Tooltip("Beats the old track takes to fade out after the bar line.")]
        public float fadeOutBeats = 2f;
        [Tooltip("Beats the new track takes to fade in from the bar line (short, so the downbeat lands).")]
        public float fadeInBeats = 0.25f;
        [Tooltip("Seconds of scheduling headroom: a bar line closer than this waits for the next one.")]
        public float lookahead = 0.15f;
        public bool logTracks = true;

        private const string Folder = "GRMusic";
        private static readonly string[] StemNames = { "base", "rhythm", "melody" };
        private static readonly string[] TrackKeys = { "title", "explore", "explore_night", "combat", "boss", "sailing" };
        private static readonly Regex BpmRx = new Regex(@"[_\-\s]*(\d{2,3}(?:\.\d+)?)\s*bpm", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Built once per tempo and kept across scene reloads.
        private static AudioClip[] _procClips;
        private static float _procBpm;
        private static AudioClip _procVictory;

        private readonly Dictionary<string, Track> _tracks = new Dictionary<string, Track>();
        private Track _proc;
        private Track _current;
        private AudioClip _victoryClip;
        private AudioSource _sting;
        private GameObject _host;

        private BeatClock _ownClock;
        private float _baseBpm = 96f;

        private State _committed = State.None;
        private bool _hasPending;
        private State _pendingState;
        private Track _pendingTrack;
        private double _pendingAt;

        private float _intensity = 0.5f, _intensityTarget = 0.5f;
        private float _stateGain = 1f;
        private float _duck = 1f;
        private double _duckFrom = -1, _duckUntil = -1;
        private double _lastDsp;
        private float _startedAt;

        // Detection
        private float _lastCombat = -999f, _lastBoss = -999f, _nextScan;
        private int _engaged;
        private GreyWarden[] _wardens = new GreyWarden[0];
        private readonly Dictionary<GreyWarden, bool> _wardenWasActive = new Dictionary<GreyWarden, bool>();
        private float _nextWardenSearch;
        private GreyWarden _bossNow;

        private readonly float[] _w = new float[5];

        private sealed class Layer
        {
            public AudioClip Clip;
            public AudioSource A, B;
            public float Vol;
        }

        private sealed class Track
        {
            public string Key;
            public bool Procedural;
            public bool Stems;
            public float Bpm;            // 0 = untagged (keeps the world tempo)
            public double LoopSeconds;
            public Layer[] Layers;
            public bool Playing;
            public bool UseA;
            public double StartAt, NextLoopAt;
            public double FadeOutStart = -1, FadeOutLen = 1;
            public double FadeInLen = 0.1;
        }

        // ------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            _host = new GameObject("Music");
            _host.transform.SetParent(transform, false);
            _sting = NewSource();

            var clock = Clock;
            _baseBpm = clock != null ? clock.Bpm : 96f;
            LoadClips();
            BuildProcedural(_baseBpm);
            _startedAt = Time.unscaledTime;
            _lastDsp = AudioSettings.dspTime;
        }

        private void OnDisable()
        {
            foreach (var t in AllTracks()) StopTrack(t);
            if (_sting != null) _sting.Stop();
            _current = null;
            _committed = State.None;
            _hasPending = false;
        }

        private BeatClock Clock
        {
            get
            {
                var s = GameSession.Instance;
                if (s != null && s.Beat != null) return s.Beat;
                if (_ownClock == null) _ownClock = new BeatClock(96f);
                _ownClock.SetTime(AudioSettings.dspTime);
                return _ownClock;
            }
        }

        // ------------------------------------------------------------ public API

        /// <summary>Plays the victory sting on the next beat and tucks the music under it (boss freed, camp cleared...).</summary>
        public static void Victory()
        {
            if (Instance != null && Instance.isActiveAndEnabled) Instance.PlayVictory();
        }

        // ------------------------------------------------------------ update

        private void Update()
        {
            if (_host == null) return;
            double dsp = AudioSettings.dspTime;
            float dt = Mathf.Clamp((float)(dsp - _lastDsp), 0f, 0.25f);
            if (dt <= 0f) dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _lastDsp = dsp;

            // Give the title screen a moment to claim the screen before the first decision.
            if (Time.unscaledTime - _startedAt < 0.2f) return;

            State desired = Desire(out float desiredIntensity, out bool night);
            Track want = TrackFor(desired, night);

            // Commit a scheduled change once its bar line has passed.
            if (_hasPending && dsp >= _pendingAt) Commit();

            if (!_hasPending)
            {
                if (_current == null)
                {
                    Schedule(desired, want, dsp, true, desiredIntensity);
                }
                else if (want != _current)
                {
                    Schedule(desired, want, dsp, false, desiredIntensity);
                }
                else if (desired != _committed)
                {
                    // Same track, new mix: land it on the next half bar.
                    _hasPending = true;
                    _pendingState = desired;
                    _pendingTrack = _current;
                    _pendingAt = NextBoundary(dsp, Mathf.Max(1, Clock.BeatsPerBar / 2));
                }
            }
            if (desired == _committed) _intensityTarget = desiredIntensity;

            _intensity = Mathf.MoveTowards(_intensity, _intensityTarget, dt * 0.35f);
            float gainTarget = StateGain(_committed);
            _stateGain = Mathf.MoveTowards(_stateGain, gainTarget, dt * 0.4f);

            // Duck under the victory sting.
            float duckTarget = dsp >= _duckFrom && dsp < _duckUntil ? 0.25f : 1f;
            _duck = Mathf.MoveTowards(_duck, duckTarget, dt * (duckTarget < _duck ? 4f : 0.6f));

            float master = GameAudio.MusicVolume * (GameAudio.Instance != null ? GameAudio.Instance.masterVolume : 1f) * _duck;
            if (HUD.IsMenuOpen) master *= pauseDuck;
            master *= VoiceLines.MusicDuck; // dip under spoken dialogue

            foreach (var t in AllTracks()) TickTrack(t, dsp, dt, master);
            if (_sting != null) _sting.volume = GameAudio.MusicVolume * (GameAudio.Instance != null ? GameAudio.Instance.masterVolume : 1f) * clipGain;
        }

        private IEnumerable<Track> AllTracks()
        {
            if (_proc != null) yield return _proc;
            foreach (var kv in _tracks) yield return kv.Value;
        }

        private void Schedule(State state, Track track, double dsp, bool first, float intensity)
        {
            if (track == null) return;
            var clock = Clock;
            double at = NextBoundary(dsp, clock.BeatsPerBar);
            _hasPending = true;
            _pendingState = state;
            _pendingTrack = track;
            _pendingAt = at;

            // The new track starts exactly on the bar line; the old one fades out from there.
            ComputeWeights(track, state, intensity, _w);
            for (int i = 0; i < track.Layers.Length; i++) track.Layers[i].Vol = _w[i];
            _intensity = _intensityTarget = intensity;
            StartTrack(track, at, clock.SecondsPerBeat);
            if (_current != null && _current != track)
            {
                _current.FadeOutStart = at;
                _current.FadeOutLen = Mathf.Max(0.05f, fadeOutBeats) * clock.SecondsPerBeat;
            }
            if (first) _stateGain = StateGain(state);
        }

        private void Commit()
        {
            _hasPending = false;
            _committed = _pendingState;
            if (_pendingTrack != null && _pendingTrack != _current)
            {
                _current = _pendingTrack;
                // Tempo follows the track: a tagged clip sets it, untagged and placeholder music use the base tempo.
                float bpm = _current.Bpm > 0f ? _current.Bpm : _baseBpm;
                var clock = Clock;
                if (bpm > 0f && Mathf.Abs(clock.Bpm - bpm) > 0.01f) clock.SetBpm(bpm, _pendingAt);
            }
        }

        /// <summary>DSP time of the next multiple of <paramref name="beats"/> on the world clock, at least lookahead away.</summary>
        private double NextBoundary(double dsp, int beats)
        {
            var clock = Clock;
            double t0 = dsp + Mathf.Max(0.02f, lookahead);
            double beat = clock.BeatAt(t0);
            double target = System.Math.Ceiling(beat / beats - 1e-6) * beats;
            return t0 + (target - beat) * clock.SecondsPerBeat;
        }

        // ------------------------------------------------------------ state choice

        private State Desire(out float intensity, out bool night)
        {
            night = IsNight();
            float now = Time.unscaledTime;
            if (TitleScreen.Active) { intensity = 0.3f; return State.Title; }
            if (IntroCutscene.Playing) { intensity = 0.25f; return State.Title; }

            var player = PlayerController.Instance;
            if (player == null) { intensity = 0.5f; return State.Explore; }
            Vector3 p = player.transform.position;

            ScanWardens(p, now);
            if (MaestroBoss.FightActive)
            {
                _lastBoss = now;
                intensity = MaestroBoss.MusicIntensity;
                return State.Boss;
            }
            if (_bossNow != null) _lastBoss = now;
            if (now - _lastBoss < bossHold)
            {
                intensity = _bossNow != null && !_bossNow.Armoured ? 1f : 0.8f;
                return State.Boss;
            }

            if (now >= _nextScan)
            {
                _nextScan = now + 0.25f;
                _engaged = CountEngaged(p);
            }
            if (_engaged > 0) _lastCombat = now;
            if (now - _lastCombat < combatHold)
            {
                intensity = Mathf.Clamp01(0.6f + 0.15f * _engaged);
                return State.Combat;
            }

            if (player.IsOnBoat) { intensity = 0.8f; return State.Sailing; }

            float song = 1f;
            if (followRestoration)
            {
                var zone = SongZone.At(p);
                if (zone != null && zone.Place != null) song = 1f - zone.Place.Silence;
            }
            intensity = Mathf.Lerp(0.3f, 0.8f, song) * (night ? 0.65f : 1f);
            return State.Explore;
        }

        private float StateGain(State s)
        {
            switch (s)
            {
                case State.Title: return 0.85f;
                case State.Sailing: return 0.9f;
                case State.Combat: return 1f;
                case State.Boss: return 1.05f;
                default:
                {
                    float g = 0.9f;
                    if (followRestoration && PlayerController.Instance != null)
                    {
                        var zone = SongZone.At(PlayerController.Instance.transform.position);
                        if (zone != null && zone.Place != null) g = Mathf.Lerp(0.55f, 0.9f, 1f - zone.Place.Silence);
                    }
                    return g;
                }
            }
        }

        private int CountEngaged(Vector3 p)
        {
            int n = 0;
            float r2 = combatRadius * combatRadius;
            var all = EnemyRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                if (s == null) continue;
                if (s is Object o && o == null) continue; // destroyed but not yet unregistered
                if (s.IsBoss) continue;                   // bosses have their own music
                bool engaged = s.ShowBar;
                if (!engaged && s is SilentHusk h)
                    engaged = h.Current == SilentHusk.State.Circle || h.Current == SilentHusk.State.WindUp || h.Current == SilentHusk.State.Strike;
                if (!engaged) continue;
                Vector3 d = s.BarPosition - p;
                d.y *= 0.5f;
                if (d.sqrMagnitude <= r2) n++;
            }
            return n;
        }

        private void ScanWardens(Vector3 p, float now)
        {
            if (now >= _nextWardenSearch)
            {
                _nextWardenSearch = now + 2f;
                _wardens = FindObjectsByType<GreyWarden>(FindObjectsSortMode.None);
            }
            _bossNow = null;
            foreach (var w in _wardens)
            {
                if (w == null || !w.isActiveAndEnabled) continue;
                bool active = w.Current != GreyWarden.State.Dormant && w.Current != GreyWarden.State.Freed;
                _wardenWasActive.TryGetValue(w, out bool was);
                if (was && w.Current == GreyWarden.State.Freed)
                {
                    PlayVictory();
                    _lastBoss = -999f;
                }
                _wardenWasActive[w] = active;
                if (active && (w.transform.position - p).sqrMagnitude <= bossRadius * bossRadius) _bossNow = w;
            }
        }

        private static bool IsNight()
        {
            if (NightProvider != null)
            {
                try { return NightProvider(); } catch { return false; }
            }
            var sun = RenderSettings.sun;
            if (sun == null || !sun.isActiveAndEnabled) return false;
            return sun.transform.forward.y > 0.05f || sun.intensity < 0.12f;
        }

        // ------------------------------------------------------------ tracks

        private Track TrackFor(State s, bool night)
        {
            switch (s)
            {
                case State.Title: return Find("title", "explore");
                case State.Sailing: return Find("sailing", "explore");
                case State.Combat: return Find("combat");
                case State.Boss: return Find("boss", "combat");
                default: return night ? Find("explore_night", "explore") : Find("explore");
            }
        }

        private Track Find(string a, string b = null)
        {
            if (_tracks.TryGetValue(a, out var t)) return t;
            if (b != null && _tracks.TryGetValue(b, out t)) return t;
            return _proc;
        }

        private void ComputeWeights(Track t, State s, float i, float[] w)
        {
            for (int k = 0; k < w.Length; k++) w[k] = 0f;
            if (t == null) return;
            if (t.Procedural)
            {
                // pad, pulse, sparkle, drive, boss
                switch (s)
                {
                    case State.Title: w[0] = 1f; w[2] = 0.25f; break;
                    case State.Sailing: w[0] = 1f; w[1] = 0.75f; w[2] = 0.8f; break;
                    case State.Combat: w[0] = 0.75f; w[1] = 1f; w[2] = 0.25f; w[3] = Mathf.Lerp(0.65f, 1f, i); break;
                    case State.Boss: w[0] = 0.6f; w[1] = 1f; w[3] = 1f; w[4] = Mathf.Lerp(0.6f, 1f, i); break;
                    default:
                        w[0] = 1f;
                        w[1] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.55f, i)) * 0.8f;
                        w[2] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.85f, i)) * 0.7f;
                        break;
                }
                return;
            }
            if (!t.Stems) { w[0] = 1f; return; }
            // Stems: base always, rhythm and melody join as intensity rises.
            w[0] = 1f;
            w[1] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.45f, i));
            w[2] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.75f, i));
        }

        private void StartTrack(Track t, double at, double spb)
        {
            foreach (var l in t.Layers)
            {
                if (l.A == null) { l.A = NewSource(); l.B = NewSource(); }
                l.A.Stop(); l.B.Stop();
                if (l.Clip == null) continue;
                l.A.clip = l.Clip;
                l.A.volume = 0f;
                l.A.PlayScheduled(at);
            }
            t.Playing = true;
            t.UseA = true;
            t.StartAt = at;
            t.NextLoopAt = at + t.LoopSeconds;
            t.FadeOutStart = -1;
            t.FadeInLen = Mathf.Max(0.01f, fadeInBeats) * spb;
        }

        private static void StopTrack(Track t)
        {
            if (t == null) return;
            foreach (var l in t.Layers)
            {
                if (l.A != null) l.A.Stop();
                if (l.B != null) l.B.Stop();
            }
            t.Playing = false;
            t.FadeOutStart = -1;
        }

        private void TickTrack(Track t, double dsp, float dt, float master)
        {
            if (!t.Playing) return;

            // Loop on the bar grid: the next pass is scheduled on the other source, so a tail can ring over it.
            if (t.LoopSeconds > 0.5 && dsp > t.NextLoopAt - 1.0)
            {
                foreach (var l in t.Layers)
                {
                    if (l.Clip == null) continue;
                    var src = t.UseA ? l.B : l.A;
                    src.Stop();
                    src.clip = l.Clip;
                    src.PlayScheduled(t.NextLoopAt);
                }
                t.UseA = !t.UseA;
                t.NextLoopAt += t.LoopSeconds;
            }

            float fade = 1f;
            if (t.FadeOutStart >= 0)
            {
                fade = 1f - Mathf.Clamp01((float)((dsp - t.FadeOutStart) / t.FadeOutLen));
                if (dsp >= t.FadeOutStart + t.FadeOutLen) { StopTrack(t); return; }
            }
            float fadeIn = Mathf.Clamp01((float)((dsp - t.StartAt) / t.FadeInLen));

            bool live = t == _current && t.FadeOutStart < 0 || t == _pendingTrack && _hasPending;
            if (live)
            {
                State s = t == _pendingTrack && _hasPending ? _pendingState : _committed;
                ComputeWeights(t, s, _intensity, _w);
                // Layers move over about a bar, so new parts swell in rather than pop.
                float rate = dt / Mathf.Max(0.5f, (float)(Clock.SecondsPerBeat * Clock.BeatsPerBar));
                for (int i = 0; i < t.Layers.Length; i++) t.Layers[i].Vol = Mathf.MoveTowards(t.Layers[i].Vol, _w[i], rate);
            }

            float gain = master * (t.Procedural ? placeholderGain : clipGain) * _stateGain * fade * fadeIn;
            foreach (var l in t.Layers)
            {
                if (l.A == null) continue;
                float v = gain * l.Vol;
                l.A.volume = v;
                l.B.volume = v;
            }
        }

        private AudioSource NewSource()
        {
            var s = _host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.priority = 8;
            s.bypassReverbZones = true;
            s.dopplerLevel = 0f;
            s.volume = 0f;
            return s;
        }

        private void PlayVictory()
        {
            if (_sting == null) return;
            var clip = _victoryClip;
            if (clip == null)
            {
                if (_procVictory == null) _procVictory = MusicSynth.Victory();
                clip = _procVictory;
            }
            double dsp = AudioSettings.dspTime;
            double at = NextBoundary(dsp, 1);
            _sting.Stop();
            _sting.clip = clip;
            _sting.PlayScheduled(at);
            _duckFrom = at - 0.05;
            _duckUntil = at + clip.length * 0.85;
        }

        // ------------------------------------------------------------ loading

        private void LoadClips()
        {
            var layers = new Dictionary<string, Dictionary<string, AudioClip>>();
            var bpms = new Dictionary<string, float>();
            foreach (var c in Resources.LoadAll<AudioClip>(Folder))
            {
                if (c == null) continue;
                string name = c.name.ToLowerInvariant().Trim();
                float bpm = 0f;
                var m = BpmRx.Match(name);
                if (m.Success)
                {
                    float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out bpm);
                    name = name.Remove(m.Index, m.Length);
                }
                name = name.Replace(' ', '_').Replace('-', '_').Trim('_');
                string stem = "full";
                foreach (var s in StemNames)
                    if (name.EndsWith("_" + s)) { stem = s; name = name.Substring(0, name.Length - s.Length - 1); break; }

                if (name == "victory") { _victoryClip = c; c.LoadAudioData(); continue; }
                if (System.Array.IndexOf(TrackKeys, name) < 0)
                {
                    Debug.LogWarning($"[God's Rhythm] Music clip '{c.name}' in Resources/{Folder} doesn't match a music state name; see the README there.");
                    continue;
                }
                if (!layers.TryGetValue(name, out var dict)) layers[name] = dict = new Dictionary<string, AudioClip>();
                dict[stem] = c;
                if (bpm > 0f) bpms[name] = bpm;
                c.LoadAudioData();
            }

            foreach (var kv in layers)
            {
                var d = kv.Value;
                bool stems = d.ContainsKey("rhythm") || d.ContainsKey("melody") || d.ContainsKey("base");
                var t = new Track { Key = kv.Key };
                bpms.TryGetValue(kv.Key, out t.Bpm);
                if (stems)
                {
                    d.TryGetValue("base", out var b);
                    if (b == null) d.TryGetValue("full", out b); // a full mix can stand in as the base stem
                    d.TryGetValue("rhythm", out var r);
                    d.TryGetValue("melody", out var mel);
                    t.Stems = true;
                    t.Layers = new[] { new Layer { Clip = b }, new Layer { Clip = r }, new Layer { Clip = mel } };
                }
                else
                {
                    t.Layers = new[] { new Layer { Clip = d["full"] } };
                }
                float len = 0f;
                foreach (var l in t.Layers) if (l.Clip != null) len = Mathf.Max(len, l.Clip.length);
                if (len <= 0.5f) continue;
                if (t.Bpm > 0f)
                {
                    double bar = 4.0 * 60.0 / t.Bpm;
                    int bars = Mathf.Max(1, Mathf.RoundToInt((float)(len / bar)));
                    t.LoopSeconds = bars * bar;
                }
                else t.LoopSeconds = len;
                _tracks[kv.Key] = t;
                if (logTracks)
                    Debug.Log($"[God's Rhythm] Music '{kv.Key}': {(t.Stems ? "stems" : "full mix")}, {(t.Bpm > 0f ? t.Bpm.ToString("0.#", CultureInfo.InvariantCulture) + " BPM" : "untagged tempo")}, loop {t.LoopSeconds:F2}s.");
            }
        }

        private void BuildProcedural(float bpm)
        {
            if (_procClips == null || Mathf.Abs(_procBpm - bpm) > 0.01f)
            {
                _procClips = MusicSynth.BuildLayers(bpm);
                _procBpm = bpm;
            }
            var layers = new Layer[_procClips.Length];
            for (int i = 0; i < layers.Length; i++) layers[i] = new Layer { Clip = _procClips[i] };
            _proc = new Track
            {
                Key = "placeholder",
                Procedural = true,
                Bpm = 0f, // the base tempo
                LoopSeconds = MusicSynth.Bars * 4.0 * 60.0 / bpm,
                Layers = layers,
            };
        }
    }

    /// <summary>
    /// The placeholder score: a four-bar loop (C, Am, F, G, around the Helix's G A C E) rendered once to PCM.
    /// Layers: 0 pad chords, 1 soft pulse, 2 bell sparkle, 3 combat drive, 4 boss drums and drone.
    /// </summary>
    internal static class MusicSynth
    {
        public const int Bars = 4;
        private const int SR = 44100;

        // Chord voicings per bar, plus a bass root.
        private static readonly float[][] Chords =
        {
            new[] { 196.00f, 261.63f, 329.63f },  // C (G3 C4 E4)
            new[] { 220.00f, 261.63f, 329.63f },  // Am (A3 C4 E4)
            new[] { 220.00f, 261.63f, 349.23f },  // F (A3 C4 F4)
            new[] { 196.00f, 246.94f, 293.66f },  // G (G3 B3 D4)
        };
        private static readonly float[] Roots = { 130.81f, 110.00f, 87.31f, 98.00f };
        private static readonly float[][] Sparkle =
        {
            new[] { 523.25f, 659.25f, 783.99f, 880.00f },
            new[] { 440.00f, 523.25f, 659.25f, 783.99f },
            new[] { 440.00f, 523.25f, 698.46f, 880.00f },
            new[] { 392.00f, 493.88f, 587.33f, 783.99f },
        };

        public static AudioClip[] BuildLayers(float bpm)
        {
            double spb = 60.0 / bpm;
            double bar = spb * 4.0;
            int n = Mathf.RoundToInt((float)(bar * Bars * SR));
            var rng = new System.Random(1234);

            // 0: pad
            var pad = new float[n];
            for (int b = 0; b < Bars; b++)
            {
                double t0 = b * bar;
                foreach (float f in Chords[b]) PadVoice(pad, t0, bar, f, 0.22f);
                PadVoice(pad, t0, bar, Roots[b], 0.16f);
            }

            // 1: pulse (soft kick on 1 and 3, a light tick on 2 and 4, a whisper of shaker on the off-beats)
            var pulse = new float[n];
            for (int beat = 0; beat < Bars * 4; beat++)
            {
                double t = beat * spb;
                if (beat % 2 == 0) Thump(pulse, t, 120f, 52f, 9f, 0.4f, 0.9f);
                else Noise(pulse, t, 28f, 0.15f, 0.35f, 0.35f, true, rng);
                Noise(pulse, t + spb * 0.5, 60f, 0.07f, 0.12f, 0.6f, true, rng);
            }

            // 2: sparkle (bell arpeggio on eighths, with rests)
            var sparkle = new float[n];
            int[] pattern = { 0, -1, 1, 2, -1, 3, 2, -1 };
            for (int b = 0; b < Bars; b++)
                for (int e = 0; e < 8; e++)
                {
                    int k = pattern[(e + b * 3) % pattern.Length];
                    if (k < 0) continue;
                    Bell(sparkle, b * bar + e * spb * 0.5, Sparkle[b][k], 0.3f, 1.4f);
                }

            // 3: drive (eighth-note bass, sixteenth hats, backbeat snare)
            var drive = new float[n];
            for (int b = 0; b < Bars; b++)
                for (int e = 0; e < 8; e++)
                {
                    double t = b * bar + e * spb * 0.5;
                    float f = Roots[b] * (e % 2 == 1 ? 2f : 1f);
                    Bass(drive, t, spb * 0.42, f, 0.45f);
                }
            for (int s = 0; s < Bars * 16; s++)
            {
                double t = s * spb * 0.25;
                Noise(drive, t, 85f, 0.06f, s % 2 == 0 ? 0.22f : 0.1f, 0.85f, true, rng);
                if (s % 8 == 4)
                {
                    Noise(drive, t, 16f, 0.25f, 0.5f, 0.45f, false, rng);
                    Thump(drive, t, 230f, 180f, 20f, 0.15f, 0.35f);
                }
            }

            // 4: boss (low pulsing drone and tom pattern)
            var boss = new float[n];
            int[] toms = { 0, 3, 6, 8, 11, 14 };
            for (int b = 0; b < Bars; b++)
            {
                double t0 = b * bar;
                Drone(boss, t0, bar, Roots[b] * 0.5f, 0.5f, (float)(2.0 / spb));
                foreach (int s in toms)
                    Thump(boss, t0 + s * spb * 0.25, s % 2 == 0 ? 140f : 110f, s % 2 == 0 ? 80f : 65f, 11f, 0.35f, 0.75f);
            }

            return new[]
            {
                Make("music_pad", pad, 0.6f),
                Make("music_pulse", pulse, 0.55f),
                Make("music_sparkle", sparkle, 0.5f),
                Make("music_drive", drive, 0.55f),
                Make("music_boss", boss, 0.6f),
            };
        }

        public static AudioClip Victory()
        {
            // Long enough that nothing wraps round to the start (this one does not loop).
            int n = (int)(SR * 4.2f);
            var d = new float[n];
            float[] arp = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.51f };
            for (int i = 0; i < arp.Length; i++) Bell(d, i * 0.1, arp[i], 0.45f, 2.6f);
            foreach (float f in new[] { 130.81f, 261.63f, 329.63f, 392f, 523.25f }) PadVoice(d, 0.45, 1.6, f, 0.2f, 0.55f);
            return Make("music_victory", d, 0.75f);
        }

        private static AudioClip Make(string name, float[] d, float peakTarget)
        {
            float peak = 0f;
            for (int i = 0; i < d.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            if (peak > 1e-5f)
            {
                float g = peakTarget / peak;
                for (int i = 0; i < d.Length; i++) d[i] *= g;
            }
            var clip = AudioClip.Create(name, d.Length, 1, SR, false);
            clip.SetData(d, 0);
            return clip;
        }

        // All instruments wrap around the buffer end, so tails ring into the loop's start and it loops seamlessly.

        private static void PadVoice(float[] buf, double start, double hold, float f, float amp, float release = 0.5f)
        {
            int n = buf.Length;
            int s0 = (int)(start * SR);
            int len = Mathf.Min(n, (int)((hold + release * 3.2) * SR));
            double w = 2.0 * System.Math.PI * f / SR;
            double w2 = w * 1.0023;
            const float attack = 0.55f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float env = t < attack ? Mathf.SmoothStep(0f, 1f, t / attack) : 1f;
                if (t > hold) env *= Mathf.Exp(-(t - (float)hold) / release);
                float trem = 0.85f + 0.15f * Mathf.Sin(t * 2.1f + f * 0.01f);
                float s = (float)(System.Math.Sin(w * i) + 0.18 * System.Math.Sin(2.0 * w * i) + 0.8 * System.Math.Sin(w2 * i));
                buf[(s0 + i) % n] += s * env * trem * amp;
            }
        }

        private static void Thump(float[] buf, double start, float f0, float f1, float decay, float seconds, float amp)
        {
            int n = buf.Length;
            int s0 = (int)(start * SR);
            int len = (int)(seconds * SR);
            double phase = 0.0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float f = f1 + (f0 - f1) * Mathf.Exp(-t * 30f);
                phase += 2.0 * System.Math.PI * f / SR;
                float env = Mathf.Exp(-t * decay) * Mathf.Clamp01(t / 0.002f);
                buf[(s0 + i) % n] += (float)System.Math.Sin(phase) * env * amp;
            }
        }

        private static void Noise(float[] buf, double start, float decay, float seconds, float amp, float brightness, bool highpass, System.Random rng)
        {
            int n = buf.Length;
            int s0 = (int)(start * SR);
            int len = (int)(seconds * SR);
            float lp = 0f;
            float coef = Mathf.Lerp(0.03f, 0.7f, brightness);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * coef;
                float s = highpass ? white - lp : lp;
                float env = Mathf.Exp(-t * decay) * Mathf.Clamp01(t / 0.001f);
                buf[(s0 + i) % n] += s * env * amp;
            }
        }

        private static void Bell(float[] buf, double start, float f, float amp, float seconds)
        {
            int n = buf.Length;
            int s0 = (int)(start * SR);
            int len = (int)(seconds * SR);
            double w = 2.0 * System.Math.PI * f / SR;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float s = Mathf.Exp(-t * 3f) * (float)System.Math.Sin(w * i)
                        + 0.35f * Mathf.Exp(-t * 6f) * (float)System.Math.Sin(2.0 * w * i)
                        + 0.12f * Mathf.Exp(-t * 10f) * (float)System.Math.Sin(3.01 * w * i);
                buf[(s0 + i) % n] += s * Mathf.Clamp01(t / 0.004f) * amp;
            }
        }

        private static void Bass(float[] buf, double start, double gate, float f, float amp)
        {
            int n = buf.Length;
            int s0 = (int)(start * SR);
            int len = (int)((gate + 0.05) * SR);
            double w = 2.0 * System.Math.PI * f / SR;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Clamp01(t / 0.005f) * Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(t / 0.15f));
                if (t > gate) env *= Mathf.Clamp01(1f - (t - (float)gate) / 0.05f);
                double s = 0.0;
                for (int h = 1; h <= 5; h++) s += System.Math.Sin(w * h * i) / h; // soft saw
                buf[(s0 + i) % n] += (float)s * env * amp;
            }
        }

        private static void Drone(float[] buf, double start, double hold, float f, float amp, float tremHz)
        {
            int n = buf.Length;
            int s0 = (int)(start * SR);
            int len = (int)((hold + 0.6) * SR);
            double w = 2.0 * System.Math.PI * f / SR;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.3f));
                if (t > hold) env *= Mathf.Exp(-(t - (float)hold) / 0.2f);
                float trem = 0.65f + 0.35f * Mathf.Cos(2f * Mathf.PI * tremHz * t);
                float s = (float)(System.Math.Sin(w * i) + 0.5 * System.Math.Sin(2.0 * w * i) + 0.2 * System.Math.Sin(3.0 * w * i));
                buf[(s0 + i) % n] += s * env * trem * amp;
            }
        }
    }
}
