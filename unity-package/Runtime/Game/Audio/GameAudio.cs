using System.Collections.Generic;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Game audio: produced sound effects, Asa's voice and world ambience loaded from
    /// Resources/GRAudio (generated with ElevenLabs), with the original procedural synthesis
    /// kept as a fallback for anything missing. Call sites use Play(Sfx), Voice(line) and PlayNote.
    ///
    /// Clip naming: "<key>_<n>.mp3" for variations (sfx_hit_1, sfx_hit_2...) or "<key>.mp3".
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        public enum Sfx
        {
            Jump, Land, Roll, Bonk, Climb, Hurt, Swing, Hit, Parry, Splash, SailUp, SongLearned, Restore, Beat,
            Footstep, FootstepWood, HuskAlert, HuskWindup, HuskHurt, HuskFreed,
            // Round 3: produced one-shots for the round 1–2 features.
            PotBreak, CrateBreak, ChestOpen, LadderCreak, ShieldBlock,
            Thunder, ThunderFar, DolphinSplash, FishSplash, GrassCut, BushRustle,
            DialogueBlip, PickupHeart, PickupShard, WispOrb, WardenRoar, SpinAttack, ChargeUp,
            UiMove, UiSelect,
        }

        public enum VoiceLine { Jump, Attack, Finisher, Hurt, Climb, Roll }

        public static GameAudio Instance { get; private set; }

        private static float _musicVolume = 0.8f, _sfxVolume = 1f;

        /// <summary>Player setting (settings menu): music loudness, 0..1. Read by <see cref="MusicDirector"/>.</summary>
        public static float MusicVolume { get => _musicVolume; set => _musicVolume = Mathf.Clamp01(value); }

        /// <summary>Player setting (settings menu): sound effects, voice, Helix notes and ambience, 0..1.</summary>
        public static float SfxVolume { get => _sfxVolume; set => _sfxVolume = Mathf.Clamp01(value); }

        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float sfxVolume = 0.75f;
        [Range(0f, 1f)] public float voiceVolume = 0.8f;
        [Range(0f, 1f)] public float noteVolume = 0.8f;
        [Range(0f, 1f)] public float ambientVolume = 0.6f;

        private const int SampleRate = 44100;
        private const string ResourceFolder = "GRAudio";

        private readonly Dictionary<string, List<AudioClip>> _bank = new Dictionary<string, List<AudioClip>>();
        private readonly Dictionary<string, int> _lastPick = new Dictionary<string, int>();
        private readonly Dictionary<Base, AudioClip> _notes = new Dictionary<Base, AudioClip>();
        private readonly Dictionary<Base, float> _notePitch = new Dictionary<Base, float>();
        private readonly Dictionary<Sfx, AudioClip> _synth = new Dictionary<Sfx, AudioClip>();
        private AudioSource[] _pool;
        private int _next;
        private AudioSource _voice;
        private AudioSource _pad;

        // Ambience
        private CrossfadeLoop _ocean, _wind, _silence, _boatWater, _rain;
        private float _song01 = 1f;
        private float _nextGull;
        private BoatController _boat;
        private Vector3 _boatLastPos;
        private float _boatSpeed;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            LoadBank();
            BuildSynthFallbacks();
            BuildNotes();
            BuildThunder();

            _pool = new AudioSource[20];
            for (int i = 0; i < _pool.Length; i++)
            {
                var go = new GameObject("SFX " + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 4f;
                src.maxDistance = 60f;
                src.dopplerLevel = 0f;
                _pool[i] = src;
            }
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0f;

            _pad = gameObject.AddComponent<AudioSource>();
            _pad.clip = MakeAmbientPad(8f);
            _pad.loop = true;
            _pad.volume = 0f;
            _pad.Play();

            _ocean = new CrossfadeLoop(gameObject, Pick("amb_ocean"), 2.5f);
            _wind = new CrossfadeLoop(gameObject, Pick("amb_wind"), 2.5f);
            _silence = new CrossfadeLoop(gameObject, Pick("amb_silence"), 3f);
            _boatWater = new CrossfadeLoop(gameObject, Pick("amb_boat"), 1.5f);
            _rain = new CrossfadeLoop(gameObject, Pick("amb_rain"), 2f);
            _nextGull = Time.time + Random.Range(4f, 9f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ public API

        /// <summary>How much song a place has (0 silenced, 1 restored): drives the ambience mix.</summary>
        public void SetAmbientLevel(float song01) => _song01 = Mathf.Clamp01(song01);

        public static void PlayNote(Base b, float volume = 1f)
        {
            var a = Instance;
            if (a == null || !a._notes.TryGetValue(b, out var clip)) return;
            a.PlayAt(clip, a.noteVolume * volume, a._notePitch[b], Vector3.zero, 0f);
        }

        public static void Play(Sfx s, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            var a = Instance;
            if (a == null) return;
            a.PlaySfx(s, position, volume, pitch);
        }

        /// <summary>
        /// A processed clip from the bank by key (e.g. "amb_waterfall"): one-shots trimmed and normalised,
        /// ambience beds loudness-matched (rain and waterfall also made seamless). Null if GameAudio is not
        /// up yet or the key has no takes; callers should fall back to Resources.Load("GRAudio/<key>_1").
        /// </summary>
        public static AudioClip GetClip(string key)
        {
            var a = Instance;
            return a != null ? a.Pick(key) : null;
        }

        /// <summary>
        /// Thunder for a lightning strike <paramref name="distance"/> metres away (call it after the sound delay).
        /// Near strikes (under ~400 m) use the punchy near pool; far ones roll in low-passed. Every call picks a
        /// different take from the last, with random pitch, level, tone and often a delayed second rumble layered on.
        /// </summary>
        public static void PlayThunder(Vector3 position, float distance, float volume = 1f)
        {
            var a = Instance;
            if (a == null) return;
            a.PlayThunderTake(distance < NearThunderDistance, position, volume, 1f, distance);
        }

        /// <summary>Strikes closer than this (metres) count as near thunder.</summary>
        public const float NearThunderDistance = 400f;

        /// <summary>Asa's voice. chance lets frequent actions (jumps, swings) speak only some of the time.</summary>
        public static void Voice(VoiceLine line, float chance = 1f)
        {
            var a = Instance;
            if (a == null || Random.value > chance) return;
            // One voice at a time: never stack a new grunt on one that has only just started.
            if (a._voice.isPlaying && a._voice.time < 0.35f && line != VoiceLine.Hurt) return;
            var clip = a.Pick(VoiceKey(line));
            if (clip == null) return;
            a._voice.Stop();
            a._voice.clip = clip;
            a._voice.pitch = Random.Range(0.97f, 1.04f);
            a._voice.volume = a.voiceVolume * a.masterVolume * SfxVolume * (line == VoiceLine.Finisher ? 1f : 0.85f);
            a._voice.Play();
        }

        // ------------------------------------------------------------ sfx routing

        private void PlaySfx(Sfx s, Vector3 pos, float volume, float pitch)
        {
            float jitter = Random.Range(0.95f, 1.05f);
            switch (s)
            {
                case Sfx.Jump: Bank("sfx_jump", s, pos, 0.6f * volume, pitch * jitter, 0.2f); Voice(VoiceLine.Jump, 0.35f); break;
                case Sfx.Land: Bank("sfx_land", s, pos, 0.75f * volume, pitch * jitter, 0.2f); break;
                case Sfx.Roll: Bank("sfx_roll", s, pos, 0.7f * volume, pitch * jitter, 0.2f); Voice(VoiceLine.Roll, 0.5f); break;
                case Sfx.Bonk: Bank("sfx_bonk", s, pos, 0.8f * volume, pitch, 0.2f); break;
                case Sfx.Climb: Bank("sfx_climb", s, pos, 0.7f * volume, pitch * jitter, 0.2f); Voice(VoiceLine.Climb, 0.7f); break;
                case Sfx.Hurt: Bank("sfx_hit", s, pos, 0.45f * volume, 0.8f, 0.2f); Voice(VoiceLine.Hurt); break;
                case Sfx.Swing: Bank("sfx_swing", s, pos, 0.75f * volume, pitch * jitter, 0.2f); break;
                case Sfx.Hit: Bank("sfx_hit", s, pos, 0.9f * volume, pitch * jitter, 0.4f); break;
                case Sfx.Parry: Bank("sfx_parry", s, pos, 0.85f * volume, pitch, 0.3f); break;
                case Sfx.Splash: Bank("sfx_splash", s, pos, 0.8f * volume, pitch * jitter, 0.6f); break;
                case Sfx.SailUp: Bank("sfx_sail", s, pos, 0.8f * volume, pitch, 0.4f); break;
                case Sfx.SongLearned: Bank("sfx_learned", s, pos, 0.85f * volume, 1f, 0f); break;
                case Sfx.Restore: Bank("sfx_restore", s, pos, 0.8f * volume, pitch, pos == Vector3.zero ? 0f : 0.5f); break;
                case Sfx.Beat: PlayAt(_synth[Sfx.Beat], sfxVolume * volume, pitch, pos, 0f); break;
                case Sfx.Footstep: Bank("sfx_step_grass", s, pos, 0.35f * volume, pitch * Random.Range(0.92f, 1.08f), 0.25f); break;
                case Sfx.FootstepWood: Bank("sfx_step_wood", s, pos, 0.45f * volume, pitch * Random.Range(0.92f, 1.08f), 0.25f); break;
                case Sfx.HuskAlert: Bank("husk_alert", s, pos, 0.8f * volume, pitch * jitter, 0.85f); break;
                case Sfx.HuskWindup: Bank("husk_windup", s, pos, 0.75f * volume, pitch * jitter, 0.85f); break;
                case Sfx.HuskHurt: Bank("husk_hurt", s, pos, 0.75f * volume, pitch * jitter, 0.85f); break;
                case Sfx.HuskFreed: Bank("husk_freed", s, pos, 0.9f * volume, pitch, 0.7f); break;
                case Sfx.PotBreak: Bank("sfx_pot", s, pos, 0.8f * volume, pitch * jitter, 0.6f); break;
                case Sfx.CrateBreak: Bank("sfx_crate", s, pos, 0.85f * volume, pitch * jitter, 0.6f); break;
                case Sfx.ChestOpen: Bank("sfx_chest", s, pos, 0.8f * volume, pitch, 0.4f); break;
                case Sfx.LadderCreak: Bank("sfx_ladder", s, pos, 0.4f * volume, pitch * Random.Range(0.92f, 1.08f), 0.25f); break;
                case Sfx.ShieldBlock: Bank("sfx_shield", s, pos, 0.85f * volume, pitch * jitter, 0.5f); break;
                case Sfx.Thunder: PlayThunderTake(true, pos, volume, pitch, 250f); break;
                case Sfx.ThunderFar: PlayThunderTake(false, pos, volume, pitch, 1200f); break;
                case Sfx.DolphinSplash: Bank("sfx_dolphin", s, pos, 0.75f * volume, pitch * jitter, 0.7f); break;
                case Sfx.FishSplash: Bank("sfx_fish", s, pos, 0.6f * volume, pitch * Random.Range(0.9f, 1.15f), 0.7f); break;
                case Sfx.GrassCut: Bank("sfx_grass_cut", s, pos, 0.6f * volume, pitch * Random.Range(0.9f, 1.1f), 0.4f); break;
                case Sfx.BushRustle: Bank("sfx_bush", s, pos, 0.55f * volume, pitch * Random.Range(0.9f, 1.1f), 0.5f); break;
                case Sfx.DialogueBlip: Bank("sfx_blip", s, pos, 0.5f * volume, pitch, 0f); break;
                case Sfx.PickupHeart: Bank("sfx_pickup_heart", s, pos, 0.7f * volume, pitch, 0f); break;
                case Sfx.PickupShard: Bank("sfx_pickup_shard", s, pos, 0.75f * volume, pitch, 0f); break;
                case Sfx.WispOrb: Bank("sfx_wisp_orb", s, pos, 0.7f * volume, pitch * jitter, 0.75f); break;
                case Sfx.WardenRoar: Bank("warden_roar", s, pos, 1f * volume, pitch * jitter, 0.6f); break;
                case Sfx.SpinAttack: Bank("sfx_spin", s, pos, 0.8f * volume, pitch * jitter, 0.2f); break;
                case Sfx.ChargeUp: Bank("sfx_charge", s, pos, 0.6f * volume, pitch, 0.2f); break;
                case Sfx.UiMove: Bank("ui_move", s, Vector3.zero, 0.45f * volume, pitch * Random.Range(0.97f, 1.03f), 0f); break;
                case Sfx.UiSelect: Bank("ui_select", s, Vector3.zero, 0.6f * volume, pitch, 0f); break;
            }
        }

        /// <summary>Plays a random variation of a bank (never the same take twice running), or the synth fallback.</summary>
        private void Bank(string key, Sfx fallback, Vector3 pos, float volume, float pitch, float spatial)
        {
            var clip = Pick(key);
            if (clip == null && !_synth.TryGetValue(fallback, out clip)) return;
            PlayAt(clip, sfxVolume * volume, pitch, pos, spatial);
        }

        private void PlayAt(AudioClip clip, float volume, float pitch, Vector3 pos, float spatial)
        {
            if (clip == null) return;
            var src = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            src.transform.position = pos;
            src.spatialBlend = pos == Vector3.zero ? 0f : spatial;
            src.pitch = pitch;
            src.volume = volume * masterVolume * SfxVolume;
            src.clip = clip;
            src.Play();
        }

        // ------------------------------------------------------------ thunder

        private const int ThunderVoices = 6;
        private AudioSource[] _thunderSrc;
        private AudioLowPassFilter[] _thunderLp;
        private int _thunderNext;
        private readonly List<AudioClip> _thunderFarAll = new List<AudioClip>(), _thunderNearAll = new List<AudioClip>();
        private readonly List<AudioClip> _thunderFarBag = new List<AudioClip>(), _thunderNearBag = new List<AudioClip>();
        private AudioClip _lastThunder;

        /// <summary>
        /// Dedicated thunder voices (long takes must not be cut off by the round-robin SFX pool), each with a
        /// low-pass filter so distance and layering can darken the tone.
        /// </summary>
        private void BuildThunder()
        {
            _thunderSrc = new AudioSource[ThunderVoices];
            _thunderLp = new AudioLowPassFilter[ThunderVoices];
            for (int i = 0; i < ThunderVoices; i++)
            {
                var go = new GameObject("Thunder " + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 40f;
                src.maxDistance = 600f;
                src.dopplerLevel = 0f;
                src.spread = 140f;
                src.priority = 32;
                var lp = go.AddComponent<AudioLowPassFilter>();
                lp.cutoffFrequency = 22000f;
                lp.enabled = false;
                _thunderSrc[i] = src;
                _thunderLp[i] = lp;
            }

            // Far pool: every far take. Near pool: the near takes plus the punchiest (highest RMS) far takes.
            if (_bank.TryGetValue("sfx_thunder_far", out var far)) _thunderFarAll.AddRange(far);
            if (_bank.TryGetValue("sfx_thunder_near", out var near)) _thunderNearAll.AddRange(near);
            if (_thunderFarAll.Count > 0)
            {
                var byLoud = new List<AudioClip>(_thunderFarAll);
                var rms = new Dictionary<AudioClip, float>();
                foreach (var c in byLoud) rms[c] = Rms(c);
                byLoud.Sort((x, y) => rms[y].CompareTo(rms[x]));
                int take = Mathf.Clamp(byLoud.Count / 2, 1, 3);
                for (int i = 0; i < take; i++)
                    if (!_thunderNearAll.Contains(byLoud[i])) _thunderNearAll.Add(byLoud[i]);
            }
        }

        private void PlayThunderTake(bool near, Vector3 pos, float volume, float pitch, float distance)
        {
            var clip = NextThunder(near, null);
            if (clip == null)
            {
                Bank(near ? "sfx_thunder_near" : "sfx_thunder_far", near ? Sfx.Thunder : Sfx.ThunderFar, pos, volume, pitch, 0.25f);
                return;
            }
            _lastThunder = clip;

            float far01 = Mathf.InverseLerp(NearThunderDistance, 1800f, distance);
            float p = pitch * Random.Range(0.85f, 1.08f);
            float v = volume * Random.Range(0.85f, 1.1f);
            // Distance eats the highs: near strikes crack bright, far ones arrive as a dark roll.
            float cutoff = near ? 22000f : Mathf.Lerp(9000f, 1800f, far01) * Random.Range(0.8f, 1.2f);
            PlayThunderVoice(clip, v, p, pos, cutoff, 0f);

            // Often a second, darker take rolls in behind the first, so the rumble runs on and never repeats.
            if (Random.value < (near ? 0.55f : 0.75f))
            {
                var layer = NextThunder(false, clip);
                if (layer != null && layer != clip)
                    PlayThunderVoice(layer, v * Random.Range(0.4f, 0.65f), Mathf.Max(0.5f, p * Random.Range(0.82f, 0.95f)),
                        pos, Random.Range(450f, 1100f), Random.Range(0.3f, 1.2f));
            }
        }

        private void PlayThunderVoice(AudioClip clip, float volume, float pitch, Vector3 pos, float cutoff, float delay)
        {
            if (_thunderSrc == null || clip == null) return;
            // Prefer an idle voice; otherwise steal the oldest (round robin).
            int idx = -1;
            for (int k = 0; k < ThunderVoices; k++)
            {
                int i = (_thunderNext + k) % ThunderVoices;
                if (!_thunderSrc[i].isPlaying) { idx = i; break; }
            }
            if (idx < 0) idx = _thunderNext;
            _thunderNext = (idx + 1) % ThunderVoices;

            var src = _thunderSrc[idx];
            src.Stop();
            src.transform.position = pos;
            // Big and mostly non-directional: a hint of direction, but it fills the sky.
            src.spatialBlend = pos == Vector3.zero ? 0f : 0.25f;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(sfxVolume * volume * masterVolume * SfxVolume);
            src.clip = clip;
            var lp = _thunderLp[idx];
            lp.enabled = cutoff < 20000f;
            lp.cutoffFrequency = Mathf.Clamp(cutoff, 200f, 22000f);
            if (delay > 0f) src.PlayDelayed(delay); else src.Play();
        }

        /// <summary>
        /// Shuffle bag over the pool: every take plays before any repeats, and the pick is never the take that
        /// played last (nor <paramref name="avoid"/>, used so a layer never doubles its main take).
        /// </summary>
        private AudioClip NextThunder(bool near, AudioClip avoid)
        {
            var all = near ? _thunderNearAll : _thunderFarAll;
            var bag = near ? _thunderNearBag : _thunderFarBag;
            if (all.Count == 0) return null;
            if (all.Count == 1) return all[0];
            for (int pass = 0; pass < 2; pass++)
            {
                if (bag.Count == 0 || pass == 1)
                {
                    bag.Clear();
                    bag.AddRange(all);
                    for (int i = bag.Count - 1; i > 0; i--)
                    {
                        int j = Random.Range(0, i + 1);
                        var t = bag[i]; bag[i] = bag[j]; bag[j] = t;
                    }
                }
                for (int i = 0; i < bag.Count; i++)
                {
                    var c = bag[i];
                    if (c == _lastThunder || c == avoid) continue;
                    bag.RemoveAt(i);
                    return c;
                }
            }
            // Only reachable with two takes where both are excluded: anything but the last one.
            foreach (var c in all) if (c != _lastThunder) return c;
            return all[0];
        }

        private static float Rms(AudioClip clip)
        {
            if (!ReadSamples(clip, out var data, out _, out _) || data.Length == 0) return 0f;
            double sum = 0;
            for (int i = 0; i < data.Length; i++) sum += data[i] * data[i];
            return (float)System.Math.Sqrt(sum / data.Length);
        }

        private static string VoiceKey(VoiceLine line)
        {
            switch (line)
            {
                case VoiceLine.Jump: return "vo_jump";
                case VoiceLine.Attack: return "vo_attack";
                case VoiceLine.Finisher: return "vo_finisher";
                case VoiceLine.Hurt: return "vo_hurt";
                case VoiceLine.Climb: return "vo_climb";
                default: return "vo_roll";
            }
        }

        // ------------------------------------------------------------ ambience

        private void Update()
        {
            var player = PlayerController.Instance;
            float dt = Time.deltaTime;
            // Ambience beds follow the SFX setting (gulls go through PlayAt, which applies it itself).
            float ambOneShot = ambientVolume * masterVolume;
            float amb = ambOneShot * SfxVolume;
            float silence = 1f - _song01;

            // Where is Asa? Near the shore the sea is loud; up on the hill the wind takes over.
            float shore = 0.5f, height01 = 0f;
            bool onBoat = player != null && player.IsOnBoat;
            if (player != null)
            {
                Vector3 p = player.transform.position;
                float r = new Vector2(p.x, p.z).magnitude;
                shore = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(15f, 52f, r));
                height01 = Mathf.InverseLerp(2f, 10f, p.y);
            }
            if (onBoat) shore = 1f;
            float windStrength = WindSystem.Instance != null ? WindSystem.Instance.strength : 0.7f;

            _ocean.Tick(dt, amb * Mathf.Lerp(0.22f, 0.75f, shore));
            _wind.Tick(dt, amb * (0.18f + 0.3f * height01 + (onBoat ? 0.25f : 0f)) * Mathf.Lerp(0.6f, 1.2f, windStrength) * Mathf.Lerp(1f, 0.6f, silence));
            _silence.Tick(dt, amb * 0.7f * Mathf.SmoothStep(0f, 1f, silence));

            // Boat water rushes with the boat's speed.
            if (_boat == null) _boat = FindFirstObjectByType<BoatController>();
            if (_boat != null && dt > 0f)
            {
                Vector3 bp = _boat.transform.position;
                float v = new Vector2(bp.x - _boatLastPos.x, bp.z - _boatLastPos.z).magnitude / dt;
                _boatLastPos = bp;
                _boatSpeed = Mathf.Lerp(_boatSpeed, Mathf.Min(v, 30f), 1f - Mathf.Exp(-3f * dt));
            }
            _boatWater.Tick(dt, onBoat ? amb * Mathf.Clamp01(_boatSpeed / 12f) * 0.9f : 0f);

            // Rain bed follows the weather's rain amount (no Weather in the scene: silent).
            float rain01 = Weather.Instance != null ? Mathf.Clamp01(Weather.Instance.RainAmount) : 0f;
            _rain.Tick(dt, amb * 0.85f * rain01);

            // The world's soft hum follows the song of the place (tucked under the music when it plays).
            float padDuck = MusicDirector.Instance != null && MusicVolume > 0.01f ? 0.35f : 1f;
            if (_pad != null) _pad.volume = Mathf.Lerp(_pad.volume, amb * 0.12f * _song01 * padDuck, 1f - Mathf.Exp(-1.5f * dt));

            // Gulls call now and then, from somewhere out over the water (fewer in a silenced place).
            if (Time.time >= _nextGull && player != null)
            {
                _nextGull = Time.time + Random.Range(7f, 18f) * Mathf.Lerp(1f, 2.5f, silence);
                var clip = Pick("amb_gulls");
                if (clip != null)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    Vector3 at = player.transform.position + new Vector3(Mathf.Cos(a) * 22f, 14f, Mathf.Sin(a) * 22f);
                    PlayAt(clip, ambOneShot * Mathf.Lerp(0.35f, 0.65f, shore) * Mathf.Lerp(1f, 0.3f, silence), Random.Range(0.94f, 1.06f), at, 0.75f);
                }
            }
        }

        /// <summary>A looping ambience bed played on two sources that crossfade, so non-seamless clips never click.</summary>
        private sealed class CrossfadeLoop
        {
            private readonly AudioSource _a, _b;
            private readonly AudioClip _clip;
            private readonly float _fade;
            private AudioSource _cur, _nextSrc;
            private float _volume;

            public CrossfadeLoop(GameObject host, AudioClip clip, float fade)
            {
                _clip = clip;
                if (clip == null) return;
                _fade = Mathf.Min(fade, clip.length * 0.3f);
                _a = host.AddComponent<AudioSource>();
                _b = host.AddComponent<AudioSource>();
                foreach (var s in new[] { _a, _b })
                {
                    s.clip = clip; s.loop = false; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
                }
                _cur = _a; _nextSrc = _b;
                _cur.time = Random.Range(0f, clip.length * 0.5f);
                _cur.Play();
            }

            public void Tick(float dt, float target)
            {
                if (_clip == null) return;
                _volume = Mathf.Lerp(_volume, target, 1f - Mathf.Exp(-1.2f * dt));
                float remaining = _clip.length - _cur.time;
                if (!_cur.isPlaying || remaining <= _fade)
                {
                    if (!_nextSrc.isPlaying) { _nextSrc.time = 0f; _nextSrc.Play(); }
                    float t = _cur.isPlaying ? 1f - Mathf.Clamp01(remaining / _fade) : 1f;
                    _cur.volume = _volume * Mathf.Sqrt(1f - t);
                    _nextSrc.volume = _volume * Mathf.Sqrt(t);
                    if (!_cur.isPlaying || t >= 0.999f) { _cur.Stop(); var tmp = _cur; _cur = _nextSrc; _nextSrc = tmp; }
                }
                else _cur.volume = _volume;
            }
        }

        // ------------------------------------------------------------ loading

        private void LoadBank()
        {
            foreach (var raw in Resources.LoadAll<AudioClip>(ResourceFolder))
            {
                string key = raw.name;
                int us = key.LastIndexOf('_');
                if (us > 0 && int.TryParse(key.Substring(us + 1), out _)) key = key.Substring(0, us);
                // Thunder keeps its whole take: a soft start gate (slow-building growls keep their build) and a
                // low tail gate with a long fade, so the rumble rolls all the way out.
                bool thunder = key.StartsWith("sfx_thunder");
                var clip = key.StartsWith("amb_") ? Balance(raw, 0.12f)
                    : thunder ? Trim(raw, 0f, 0.02f, 0.05f, 0.6f)
                    : Trim(raw, MaxLength(key));
                if (key == "amb_rain" || key == "amb_waterfall") clip = Seamless(clip, 1.5f);
                if (!_bank.TryGetValue(key, out var list)) _bank[key] = list = new List<AudioClip>();
                list.Add(clip);
            }
        }

        /// <summary>Longest a one-shot may ring (seconds); generated takes often run on or hold a second hit.</summary>
        private static float MaxLength(string key)
        {
            switch (key)
            {
                case "sfx_step_grass": case "sfx_step_wood": return 0.45f;
                case "sfx_jump": case "sfx_land": return 0.7f;
                case "sfx_swing": return 0.8f;
                case "sfx_hit": case "sfx_roll": return 1.0f;
                case "sfx_bonk": case "sfx_climb": return 1.3f;
                case "sfx_parry": case "husk_hurt": return 1.6f;
                case "sfx_blip": return 0.16f;
                case "ui_move": return 0.2f;
                case "ui_select": return 0.6f;
                case "sfx_ladder": return 0.6f;
                case "sfx_shield": case "sfx_grass_cut": return 0.8f;
                case "sfx_fish": case "sfx_bush": case "sfx_spin": return 1.0f;
                case "sfx_pot": case "sfx_pickup_heart": return 1.3f;
                case "sfx_crate": case "sfx_wisp_orb": return 1.6f;
                case "sfx_pickup_shard": case "sfx_charge": return 2.2f;
                case "sfx_chest": case "sfx_dolphin": return 2.6f;
                case "warden_roar": return 3.5f;
                default: return 0f; // whole take (thunder rolls out to its natural end)
            }
        }

        /// <summary>
        /// One-shots: cut the dead air before the sound starts (game sounds must land on the frame they are
        /// triggered), cap the length with a short fade, and normalise the peak so every take sits at one level.
        /// </summary>
        private static AudioClip Trim(AudioClip clip, float maxSeconds, float startGate = 0.08f, float tailGate = 0.25f, float fadeSeconds = 0.04f)
        {
            if (!ReadSamples(clip, out var data, out int ch, out int fs)) return clip;
            int frames = data.Length / ch;
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            if (peak < 1e-4f) return clip;
            float gate = peak * startGate;
            int first = 0, last = frames - 1;
            while (first < frames && MaxAbs(data, first, ch) < gate) first++;
            while (last > first && MaxAbs(data, last, ch) < gate * tailGate) last--;
            first = Mathf.Max(0, first - (int)(0.008f * fs));           // keep the attack's first few ms
            last = Mathf.Min(frames - 1, last + (int)(0.05f * fs));      // and a little tail
            if (maxSeconds > 0f) last = Mathf.Min(last, first + (int)(maxSeconds * fs));
            int len = last - first + 1;
            float gain = Mathf.Min(0.85f / peak, 10f);
            int fade = Mathf.Max(1, Mathf.Min((int)(fadeSeconds * fs), len / 4));
            var outData = new float[len * ch];
            for (int f = 0; f < len; f++)
            {
                float env = f >= len - fade ? (len - 1 - f) / (float)fade : 1f;
                for (int c = 0; c < ch; c++) outData[f * ch + c] = data[(first + f) * ch + c] * gain * env;
            }
            var result = AudioClip.Create(clip.name, len, ch, fs, false);
            result.SetData(outData, 0);
            return result;
        }

        /// <summary>Ambience beds: match loudness (RMS) so the mix is set by the code, not by each take.</summary>
        private static AudioClip Balance(AudioClip clip, float targetRms)
        {
            if (!ReadSamples(clip, out var data, out int ch, out int fs)) return clip;
            double sum = 0; float peak = 0f;
            for (int i = 0; i < data.Length; i++) { sum += data[i] * data[i]; peak = Mathf.Max(peak, Mathf.Abs(data[i])); }
            float rms = (float)System.Math.Sqrt(sum / Mathf.Max(1, data.Length));
            if (rms < 1e-5f) return clip;
            float gain = Mathf.Min(targetRms / rms, 0.95f / Mathf.Max(peak, 1e-4f), 12f);
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
            var result = AudioClip.Create(clip.name, data.Length / ch, ch, fs, false);
            result.SetData(data, 0);
            return result;
        }

        /// <summary>
        /// Makes a bed loop without a seam: the last <paramref name="overlapSeconds"/> are crossfaded (equal
        /// power) into the start, and the clip is shortened by that much, so end flows straight into start.
        /// </summary>
        private static AudioClip Seamless(AudioClip clip, float overlapSeconds)
        {
            if (!ReadSamples(clip, out var data, out int ch, out int fs)) return clip;
            int frames = data.Length / ch;
            int fade = Mathf.Min((int)(overlapSeconds * fs), frames / 3);
            if (fade < 64) return clip;
            int len = frames - fade;
            var outData = new float[len * ch];
            for (int f = 0; f < len; f++)
            {
                if (f < fade)
                {
                    float t = f / (float)fade;
                    float gIn = Mathf.Sqrt(t), gOut = Mathf.Sqrt(1f - t);
                    for (int c = 0; c < ch; c++) outData[f * ch + c] = data[f * ch + c] * gIn + data[(len + f) * ch + c] * gOut;
                }
                else
                    for (int c = 0; c < ch; c++) outData[f * ch + c] = data[f * ch + c];
            }
            var result = AudioClip.Create(clip.name, len, ch, fs, false);
            result.SetData(outData, 0);
            return result;
        }

        private static bool ReadSamples(AudioClip clip, out float[] data, out int channels, out int frequency)
        {
            data = null; channels = clip != null ? clip.channels : 1; frequency = clip != null ? clip.frequency : SampleRate;
            if (clip == null) return false;
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            data = new float[clip.samples * clip.channels];
            return clip.GetData(data, 0);
        }

        private static float MaxAbs(float[] data, int frame, int ch)
        {
            float m = 0f;
            for (int c = 0; c < ch; c++) m = Mathf.Max(m, Mathf.Abs(data[frame * ch + c]));
            return m;
        }

        private AudioClip Pick(string key)
        {
            if (!_bank.TryGetValue(key, out var list) || list.Count == 0) return null;
            if (list.Count == 1) return list[0];
            _lastPick.TryGetValue(key, out int last);
            int i = Random.Range(0, list.Count - 1);
            if (i >= last) i++;
            _lastPick[key] = i;
            return list[i];
        }

        /// <summary>
        /// Helix notes come from one produced crystal note, retuned to each key. Its real pitch is
        /// measured (autocorrelation), so the four keys stay in tune whatever note the take landed on.
        /// </summary>
        private void BuildNotes()
        {
            // Use the take that needs the least retuning across the four keys (big shifts sound slurred).
            AudioClip source = null;
            float measured = 0f, bestCost = float.MaxValue;
            if (_bank.TryGetValue("sfx_note", out var takes))
                foreach (var t in takes)
                {
                    float f = MeasurePitch(t);
                    if (f <= 0f) continue;
                    float cost = 0f;
                    foreach (var b in Bases.All) cost += Mathf.Abs(Mathf.Log(b.Frequency() / f));
                    if (cost < bestCost) { bestCost = cost; source = t; measured = f; }
                }
            foreach (var b in Bases.All)
            {
                float target = b.Frequency();
                float ratio = measured > 0f ? target / measured : 0f;
                if (source != null && ratio > 0.3f && ratio < 3.5f)
                {
                    _notes[b] = source;
                    _notePitch[b] = ratio;
                }
                else
                {
                    _notes[b] = MakeBell(target, 1.6f, "note_" + b);
                    _notePitch[b] = 1f;
                }
            }
            if (source != null) Debug.Log($"[God's Rhythm] Helix notes tuned from '{source.name}' (measured {measured:F1} Hz).");
        }

        /// <summary>Median of several windows in the sustain (the strike transient right after the attack is inharmonic).</summary>
        private static float MeasurePitch(AudioClip clip)
        {
            var found = new List<float>();
            foreach (float at in new[] { 0.35f, 0.6f, 0.9f, 1.3f })
            {
                float f = MeasurePitchAt(clip, at);
                if (f > 0f) found.Add(f);
            }
            if (found.Count == 0) return 0f;
            found.Sort();
            return found[found.Count / 2];
        }

        private static float MeasurePitchAt(AudioClip clip, float atSeconds)
        {
            if (clip == null || clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData()) return 0f;
            int ch = clip.channels, fs = clip.frequency;
            int start = (int)(atSeconds * fs);
            if (start + 4096 >= clip.samples) return 0f;
            int n = Mathf.Min(4096, clip.samples - start);
            if (n < 1024) return 0f;
            var raw = new float[n * ch];
            if (!clip.GetData(raw, start)) return 0f;
            var x = new float[n];
            for (int i = 0; i < n; i++) { float s = 0f; for (int c = 0; c < ch; c++) s += raw[i * ch + c]; x[i] = s / ch; }
            int minLag = fs / 1400, maxLag = Mathf.Min(fs / 90, n / 2);
            var r = new float[maxLag + 1];
            float best = 0f;
            for (int lag = minLag; lag <= maxLag; lag++)
            {
                double num = 0, e0 = 0, e1 = 0;
                for (int i = 0; i + lag < n; i++) { num += x[i] * x[i + lag]; e0 += x[i] * x[i]; e1 += x[i + lag] * x[i + lag]; }
                r[lag] = (float)(num / System.Math.Sqrt(e0 * e1 + 1e-12));
                if (r[lag] > best) best = r[lag];
            }
            if (best < 0.6f) return 0f; // not clearly pitched
            // The first strong peak avoids octave errors.
            for (int lag = minLag + 1; lag < maxLag; lag++)
                if (r[lag] >= best * 0.9f && r[lag] >= r[lag - 1] && r[lag] >= r[lag + 1])
                    return fs / (float)lag;
            return 0f;
        }

        // ------------------------------------------------------------ synthesis (fallbacks)

        private void BuildSynthFallbacks()
        {
            _synth[Sfx.Jump] = MakeSweep(320f, 620f, 0.12f, 0.35f, "jump");
            _synth[Sfx.Land] = MakeThump(110f, 0.12f, 0.6f, "land");
            _synth[Sfx.Roll] = MakeNoise(0.25f, 0.25f, 0.4f, "roll");
            _synth[Sfx.Bonk] = MakeThump(80f, 0.2f, 0.9f, "bonk");
            _synth[Sfx.Climb] = MakeNoise(0.18f, 0.2f, 0.25f, "climb");
            _synth[Sfx.Hurt] = MakeSweep(500f, 180f, 0.22f, 0.5f, "hurt");
            _synth[Sfx.Swing] = MakeNoise(0.14f, 0.35f, 0.9f, "swing");
            _synth[Sfx.Hit] = MakeThump(160f, 0.1f, 0.9f, "hit");
            _synth[Sfx.Parry] = MakeBell(1318.5f, 0.6f, "parry");
            _synth[Sfx.Splash] = MakeNoise(0.6f, 0.6f, 0.2f, "splash");
            _synth[Sfx.SailUp] = MakeNoise(0.4f, 0.4f, 0.1f, "sail");
            _synth[Sfx.SongLearned] = MakeChord(new[] { 392f, 523.25f, 659.25f, 784f }, 2.4f, "learned");
            _synth[Sfx.Restore] = MakeChord(new[] { 261.63f, 392f, 523.25f, 659.25f, 1046.5f }, 3.5f, "restore");
            _synth[Sfx.Beat] = MakeThump(220f, 0.05f, 0.25f, "beat");

            // Fallbacks for the round 3 keys, so a missing take degrades to the old placeholder feel.
            _synth[Sfx.PotBreak] = MakeNoise(0.22f, 0.5f, 0.85f, "pot");
            _synth[Sfx.CrateBreak] = MakeThump(140f, 0.18f, 0.8f, "crate");
            _synth[Sfx.ChestOpen] = MakeSweep(160f, 120f, 0.5f, 0.3f, "chest");
            _synth[Sfx.LadderCreak] = MakeSweep(240f, 200f, 0.12f, 0.15f, "ladder");
            _synth[Sfx.ShieldBlock] = MakeThump(180f, 0.12f, 0.8f, "shield");
            _synth[Sfx.Thunder] = MakeNoise(1.6f, 0.6f, 0.06f, "thunder");
            _synth[Sfx.ThunderFar] = MakeNoise(2.4f, 0.4f, 0.03f, "thunder_far");
            _synth[Sfx.DolphinSplash] = _synth[Sfx.Splash];
            _synth[Sfx.FishSplash] = MakeNoise(0.25f, 0.3f, 0.35f, "fish");
            _synth[Sfx.GrassCut] = MakeNoise(0.16f, 0.3f, 0.8f, "grass");
            _synth[Sfx.BushRustle] = MakeNoise(0.3f, 0.25f, 0.5f, "bush");
            _synth[Sfx.DialogueBlip] = _synth[Sfx.Beat];
            _synth[Sfx.PickupHeart] = MakeChord(new[] { 523.25f, 784f }, 0.8f, "heart");
            _synth[Sfx.PickupShard] = MakeChord(new[] { 784f, 1046.5f, 1318.5f }, 1.2f, "shard");
            _synth[Sfx.WispOrb] = MakeNoise(0.5f, 0.3f, 0.15f, "orb");
            _synth[Sfx.WardenRoar] = MakeSweep(90f, 55f, 1.2f, 0.6f, "roar");
            _synth[Sfx.SpinAttack] = MakeNoise(0.4f, 0.4f, 0.8f, "spin");
            _synth[Sfx.ChargeUp] = MakeSweep(400f, 1200f, 1.2f, 0.2f, "charge");
            _synth[Sfx.UiMove] = MakeThump(420f, 0.04f, 0.25f, "ui_move");
            _synth[Sfx.UiSelect] = MakeBell(880f, 0.35f, "ui_select");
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

        /// <summary>Soft looping pad on the Helix pitches, so a restored world gently hums.</summary>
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
