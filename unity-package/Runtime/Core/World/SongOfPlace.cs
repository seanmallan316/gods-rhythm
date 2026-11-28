using System;

namespace GodsRhythm.Core.World
{
    /// <summary>
    /// How much of a place's song remains. 0 = fully silenced (grey, still, quiet),
    /// 1 = fully restored (full colour, wind, music). Drives the shader global _GR_Silence = 1 - Song.
    /// Changes ease in smoothly so restoration feels like colour flooding back.
    /// </summary>
    public sealed class SongOfPlace
    {
        public string Id { get; }
        public float Target { get; private set; }
        public float Current { get; private set; }
        /// <summary>Seconds to ease most of the way to a new target.</summary>
        public float EaseTime { get; set; } = 2.5f;

        public event Action<SongOfPlace> FullyRestored;

        public SongOfPlace(string id, float initial)
        {
            Id = id;
            Target = Current = GMath.Clamp01(initial);
        }

        public float Silence => 1f - Current;

        public void SilenceBy(float amount) => SetTarget(Target - amount);
        public void RestoreBy(float amount) => SetTarget(Target + amount);

        public void SetTarget(float value, bool instant = false)
        {
            Target = GMath.Clamp01(value);
            if (instant) Current = Target;
        }

        public void Tick(float dt)
        {
            if (Math.Abs(Current - Target) < 1e-4f) { Current = Target; return; }
            bool wasFull = Current >= 0.999f;
            Current += (Target - Current) * GMath.SmoothFactor(dt, EaseTime / 3f);
            if (Math.Abs(Current - Target) < 1e-3f) Current = Target;
            if (!wasFull && Current >= 0.999f) FullyRestored?.Invoke(this);
        }
    }
}
