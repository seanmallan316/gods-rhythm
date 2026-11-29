using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The dialogue voice channel behind <see cref="VoiceLines"/>: one 2D AudioSource (not muffled by the
    /// underwater listener filter), a loudness meter for lip sync, the music duck, and pausing with the
    /// pause menu. Created on demand by <see cref="VoiceLines"/>; don't add it by hand.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class VoiceChannel : MonoBehaviour
    {
        public AudioSource Source { get; private set; }
        /// <summary>Loudness of the playing line, 0..1 (smoothed).</summary>
        public float Level { get; private set; }
        /// <summary>Music gain, 1 when quiet, lower while someone speaks.</summary>
        public float Duck { get; private set; } = 1f;
        public bool Playing => Source != null && (Source.isPlaying || _paused);

        [Range(0f, 1f)] public float musicDuck = 0.55f;

        private readonly float[] _samples = new float[256];
        private bool _paused;

        private void Awake()
        {
            Source = gameObject.AddComponent<AudioSource>();
            Source.playOnAwake = false;
            Source.loop = false;
            Source.spatialBlend = 0f;
            Source.dopplerLevel = 0f;
            Source.priority = 16;                // dialogue wins over effects when voices run short
            Source.bypassListenerEffects = true; // stays clear underwater (the listener low-pass muffles the rest)
        }

        private void OnDestroy() => VoiceLines.Forget(this);

        /// <summary>Starts a line, cutting off the one playing.</summary>
        public void PlayLine(AudioClip clip, float volume)
        {
            if (Source == null || clip == null) return;
            Source.Stop();
            _paused = false;
            Source.clip = clip;
            Source.volume = volume;
            Source.Play();
        }

        /// <summary>Stops the line playing (or paused) now.</summary>
        public void StopLine()
        {
            if (Source == null) return;
            Source.Stop();
            _paused = false;
        }

        private void Update()
        {
            if (Source == null) return;
            float dt = Time.unscaledDeltaTime;

            // Pause with the pause menu (timeScale 0 doesn't stop an AudioSource).
            bool menu = HUD.IsMenuOpen;
            if (menu && Source.isPlaying) { Source.Pause(); _paused = true; }
            else if (!menu && _paused) { Source.UnPause(); _paused = false; }

            bool speaking = Source.isPlaying;
            if (speaking) Source.volume = VoiceLines.Volume; // follow the settings live

            // Loudness for the mouths: RMS of the latest output, squashed into 0..1.
            float target = 0f;
            if (speaking)
            {
                Source.GetOutputData(_samples, 0);
                float sum = 0f;
                for (int i = 0; i < _samples.Length; i++) sum += _samples[i] * _samples[i];
                float rms = Mathf.Sqrt(sum / _samples.Length) / Mathf.Max(0.05f, Source.volume);
                target = Mathf.Clamp01((rms - 0.015f) * 6f);
            }
            Level = Mathf.Lerp(Level, target, 1f - Mathf.Exp(-(target > Level ? 40f : 18f) * dt));

            // Duck the music under speech: quick down, slow back up.
            float duckTarget = speaking || _paused ? musicDuck : 1f;
            Duck = Mathf.MoveTowards(Duck, duckTarget, dt * (duckTarget < Duck ? 3f : 0.7f));
        }
    }
}
