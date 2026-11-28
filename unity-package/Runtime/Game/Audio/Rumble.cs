using System.Collections.Generic;
using UnityEngine;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GodsRhythm.Game
{
    /// <summary>
    /// Gamepad rumble with short envelopes: Rumble.Hit(), Hurt(), Heavy(), Parry(), or Play(low, high, seconds).
    /// Pulses overlap (the strongest wins per motor) and fade out quickly. Runs on unscaled time so hit-stop
    /// doesn't stretch it; stops at once when the game is paused or the window loses focus. Only the gamepad
    /// the player is actually using shakes (a pad left on the desk stays still while playing on keyboard).
    /// Without the Input System package this is a no-op.
    /// </summary>
    public sealed class Rumble : MonoBehaviour
    {
        /// <summary>Settings: rumble on or off.</summary>
        public static bool Enabled = true;
        /// <summary>Settings: overall strength, 0..1.</summary>
        public static float Strength = 1f;
        /// <summary>Only rumble when the last input came from the gamepad.</summary>
        public static bool OnlyWhenUsingGamepad = true;

        private static Rumble _instance;

        private struct Pulse
        {
            public float Low, High, Start, Duration;
        }

        private readonly List<Pulse> _pulses = new List<Pulse>(8);
        private float _lastLow, _lastHigh;
        private bool _motorsOn;
        private bool _focused = true;
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private Gamepad _pad;
#endif

        // ------------------------------------------------------------ public API

        /// <summary>A sword hit landing: short and bright. strength above 1 for on-beat or finishing blows.</summary>
        public static void Hit(float strength = 1f) => Play(0.2f * strength, 0.5f * strength, 0.1f + 0.03f * Mathf.Max(0f, strength - 1f));

        /// <summary>Asa takes damage: a heavier low thud.</summary>
        public static void Hurt() => Play(0.75f, 0.35f, 0.28f);

        /// <summary>Big impacts nearby (the Warden's slam, armour shattering).</summary>
        public static void Heavy() => Play(1f, 0.45f, 0.5f);

        /// <summary>A parry: a sharp high click followed by a firmer ring.</summary>
        public static void Parry()
        {
            Play(0.15f, 0.95f, 0.08f);
            Play(0.5f, 0.6f, 0.16f, 0.07f);
        }

        /// <summary>One rumble pulse: motor speeds 0..1, length in seconds, optional delay.</summary>
        public static void Play(float low, float high, float seconds, float delay = 0f)
        {
            if (!Enabled || seconds <= 0f || !Application.isPlaying) return;
            var r = Ensure();
            if (r == null || !r._focused || HUD.IsMenuOpen) return;
            r._pulses.Add(new Pulse
            {
                Low = Mathf.Clamp01(low),
                High = Mathf.Clamp01(high),
                Start = Time.unscaledTime + Mathf.Max(0f, delay),
                Duration = seconds,
            });
            if (r._pulses.Count > 16) r._pulses.RemoveAt(0);
        }

        /// <summary>Stop all rumble now (cutscenes, menus, death).</summary>
        public static void StopAll()
        {
            if (_instance == null) return;
            _instance._pulses.Clear();
            _instance.Apply(0f, 0f, true);
        }

        private static Rumble Ensure()
        {
            if (_instance != null) return _instance;
            _instance = FindFirstObjectByType<Rumble>();
            if (_instance == null)
            {
                var go = new GameObject("Rumble") { hideFlags = HideFlags.HideInHierarchy };
                _instance = go.AddComponent<Rumble>();
            }
            return _instance;
        }

        // ------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;
        }

        private void OnDisable() => Apply(0f, 0f, true);

        private void OnDestroy()
        {
            Apply(0f, 0f, true);
            if (_instance == this) _instance = null;
        }

        private void OnApplicationFocus(bool focus)
        {
            _focused = focus;
            if (!focus) { _pulses.Clear(); Apply(0f, 0f, true); }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) { _pulses.Clear(); Apply(0f, 0f, true); }
        }

        private void Update()
        {
            if (!Enabled || !_focused || HUD.IsMenuOpen)
            {
                if (_pulses.Count > 0) _pulses.Clear();
                Apply(0f, 0f, false);
                return;
            }

            float now = Time.unscaledTime;
            float low = 0f, high = 0f;
            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                var p = _pulses[i];
                if (now < p.Start) continue;
                float u = (now - p.Start) / p.Duration;
                if (u >= 1f) { _pulses.RemoveAt(i); continue; }
                // A quick hit at full strength, then an eased fall.
                float env = (1f - u) * (1f - u);
                low = Mathf.Max(low, p.Low * env);
                high = Mathf.Max(high, p.High * env);
            }
            float k = Mathf.Clamp01(Strength);
            Apply(low * k, high * k, false);
        }

        private void Apply(float low, float high, bool force)
        {
#if GR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var pad = Gamepad.current;
            if (pad != _pad)
            {
                // Device changed: silence the old one.
                if (_pad != null && _pad.added) _pad.SetMotorSpeeds(0f, 0f);
                _pad = pad;
                _motorsOn = false;
                _lastLow = _lastHigh = 0f;
            }
            if (_pad == null) return;
            if (OnlyWhenUsingGamepad && !GameInput.LastUsedGamepad) low = high = 0f;
            if (low < 0.01f) low = 0f;
            if (high < 0.01f) high = 0f;
            bool on = low > 0f || high > 0f;
            if (!on)
            {
                if (_motorsOn || force) _pad.SetMotorSpeeds(0f, 0f);
                _motorsOn = false;
                _lastLow = _lastHigh = 0f;
                return;
            }
            if (!force && _motorsOn && Mathf.Abs(low - _lastLow) < 0.02f && Mathf.Abs(high - _lastHigh) < 0.02f) return;
            _pad.SetMotorSpeeds(low, high);
            _motorsOn = true;
            _lastLow = low;
            _lastHigh = high;
#else
            _motorsOn = false;
            _lastLow = low;
            _lastHigh = high;
#endif
        }
    }
}
