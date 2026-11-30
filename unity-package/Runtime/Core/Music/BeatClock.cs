using System;

namespace GodsRhythm.Core.Music
{
    /// <summary>
    /// The world's pulse. Tracks musical time so gameplay can check whether an
    /// action landed on the beat. Driven by the audio clock in the engine layer
    /// (call <see cref="SetTime"/> with the audio DSP time) so visuals and sound agree.
    /// </summary>
    public sealed class BeatClock
    {
        private double _time;
        private double _originTime;

        public float Bpm { get; private set; }
        public int BeatsPerBar { get; set; } = 4;

        public BeatClock(float bpm = 96f) { SetBpm(bpm, 0.0); }

        public double SecondsPerBeat => 60.0 / Bpm;

        /// <summary>Change tempo, keeping the current beat position continuous.</summary>
        public void SetBpm(float bpm, double atTime)
        {
            if (bpm <= 0f) throw new ArgumentOutOfRangeException(nameof(bpm));
            double beatNow = Bpm > 0f ? BeatAt(atTime) : 0.0;
            Bpm = bpm;
            _originTime = atTime - beatNow * SecondsPerBeat;
        }

        public void SetTime(double time) => _time = time;
        public void Advance(double dt) => _time += dt;
        public double Time => _time;

        public double BeatAt(double time) => (time - _originTime) / SecondsPerBeat;
        public double CurrentBeat => BeatAt(_time);

        /// <summary>0..1 position within the current beat (0 = exactly on the beat).</summary>
        public float BeatPhase
        {
            get
            {
                double b = CurrentBeat;
                return (float)(b - Math.Floor(b));
            }
        }

        public int BeatIndex => (int)Math.Floor(CurrentBeat);
        public int BarIndex => (int)Math.Floor(CurrentBeat / BeatsPerBar);

        /// <summary>Signed seconds from the nearest beat (negative = early).</summary>
        public double OffsetFromNearestBeat(double time)
        {
            double b = BeatAt(time);
            double nearest = Math.Round(b);
            return (b - nearest) * SecondsPerBeat;
        }

        /// <summary>True if <paramref name="time"/> is within ±window seconds of a beat.</summary>
        public bool IsOnBeat(double time, double window) => Math.Abs(OffsetFromNearestBeat(time)) <= window;

        /// <summary>Rates timing: 1 = perfect, falling to 0 at the window edge.</summary>
        public float Accuracy(double time, double window)
        {
            double off = Math.Abs(OffsetFromNearestBeat(time));
            if (off >= window) return 0f;
            return (float)(1.0 - off / window);
        }
    }

    public enum BeatGrade { Miss, Good, Great, Perfect }

    public static class BeatJudge
    {
        // Windows in seconds (generous; off-beat play is never punished, on-beat play is rewarded).
        public const double BasePerfectWindow = 0.05;
        public const double BaseGreatWindow = 0.09;
        public const double BaseGoodWindow = 0.14;

        /// <summary>Rhythm assist: every timing window is scaled by this (1 = normal). Set from the accessibility settings.</summary>
        public static double Assist = 1.0;

        public static double PerfectWindow => BasePerfectWindow * Assist;
        public static double GreatWindow => BaseGreatWindow * Assist;
        public static double GoodWindow => BaseGoodWindow * Assist;

        public static BeatGrade Grade(BeatClock clock, double time)
        {
            double off = Math.Abs(clock.OffsetFromNearestBeat(time));
            if (off <= PerfectWindow) return BeatGrade.Perfect;
            if (off <= GreatWindow) return BeatGrade.Great;
            if (off <= GoodWindow) return BeatGrade.Good;
            return BeatGrade.Miss;
        }

        /// <summary>Damage multiplier for an attack graded on the beat.</summary>
        public static float DamageMultiplier(BeatGrade g)
        {
            switch (g)
            {
                case BeatGrade.Perfect: return 1.5f;
                case BeatGrade.Great: return 1.25f;
                case BeatGrade.Good: return 1.1f;
                default: return 1f;
            }
        }
    }
}
