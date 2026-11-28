using System;

namespace GodsRhythm.Core
{
    /// <summary>
    /// Minimal 2D vector for engine-independent gameplay code.
    /// For ground movement, X is world X and Y is world Z (the horizontal plane).
    /// </summary>
    [Serializable]
    public struct Float2 : IEquatable<Float2>
    {
        public float X;
        public float Y;

        public Float2(float x, float y) { X = x; Y = y; }

        public static readonly Float2 Zero = new Float2(0f, 0f);

        public float Length => (float)Math.Sqrt(X * X + Y * Y);
        public float LengthSquared => X * X + Y * Y;

        public Float2 Normalized
        {
            get
            {
                float len = Length;
                return len > 1e-6f ? new Float2(X / len, Y / len) : Zero;
            }
        }

        public static Float2 operator +(Float2 a, Float2 b) => new Float2(a.X + b.X, a.Y + b.Y);
        public static Float2 operator -(Float2 a, Float2 b) => new Float2(a.X - b.X, a.Y - b.Y);
        public static Float2 operator -(Float2 a) => new Float2(-a.X, -a.Y);
        public static Float2 operator *(Float2 a, float s) => new Float2(a.X * s, a.Y * s);
        public static Float2 operator *(float s, Float2 a) => new Float2(a.X * s, a.Y * s);
        public static Float2 operator /(Float2 a, float s) => new Float2(a.X / s, a.Y / s);

        public static float Dot(Float2 a, Float2 b) => a.X * b.X + a.Y * b.Y;

        /// <summary>Unit vector for a heading in radians (0 = +Y / world forward, clockwise positive).</summary>
        public static Float2 FromHeading(float radians) => new Float2((float)Math.Sin(radians), (float)Math.Cos(radians));

        /// <summary>Heading in radians (0 = +Y, clockwise positive), matching <see cref="FromHeading"/>.</summary>
        public float Heading => (float)Math.Atan2(X, Y);

        public bool Equals(Float2 other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Float2 o && Equals(o);
        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();
        public override string ToString() => $"({X:0.###}, {Y:0.###})";
    }

    public static class GMath
    {
        public const float Pi = (float)Math.PI;
        public const float TwoPi = (float)(Math.PI * 2.0);
        public const float Deg2Rad = Pi / 180f;
        public const float Rad2Deg = 180f / Pi;

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => Math.Abs(b - a) < 1e-9f ? 0f : Clamp01((v - a) / (b - a));

        /// <summary>Move <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxDelta"/>.</summary>
        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        /// <summary>Wrap an angle in radians to (-pi, pi].</summary>
        public static float WrapAngle(float a)
        {
            a %= TwoPi;
            if (a <= -Pi) a += TwoPi;
            else if (a > Pi) a -= TwoPi;
            return a;
        }

        /// <summary>Rotate heading <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxDelta"/> radians.</summary>
        public static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float delta = WrapAngle(target - current);
            if (Math.Abs(delta) <= maxDelta) return WrapAngle(target);
            return WrapAngle(current + Math.Sign(delta) * maxDelta);
        }

        /// <summary>Frame-rate independent exponential smoothing factor for a time constant.</summary>
        public static float SmoothFactor(float dt, float timeConstant) =>
            timeConstant <= 0f ? 1f : 1f - (float)Math.Exp(-dt / timeConstant);
    }
}
