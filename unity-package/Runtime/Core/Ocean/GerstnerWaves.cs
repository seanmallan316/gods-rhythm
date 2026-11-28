using System;

namespace GodsRhythm.Core.Ocean
{
    [Serializable]
    public struct WaveParams
    {
        /// <summary>Direction the wave travels, in the XZ plane (need not be normalised).</summary>
        public float DirX, DirZ;
        /// <summary>Crest-to-crest distance in metres.</summary>
        public float Wavelength;
        /// <summary>Height of the crest above rest level in metres.</summary>
        public float Amplitude;
        /// <summary>Gerstner steepness 0..1 (sharper crests, horizontal pinching).</summary>
        public float Steepness;
        /// <summary>Phase offset in radians.</summary>
        public float Phase;

        public WaveParams(float dirX, float dirZ, float wavelength, float amplitude, float steepness, float phase = 0f)
        {
            DirX = dirX; DirZ = dirZ; Wavelength = wavelength; Amplitude = amplitude; Steepness = steepness; Phase = phase;
        }
    }

    /// <summary>
    /// CPU version of the ocean wave function. It MUST match GodsRhythmWaves.hlsl exactly,
    /// so boats float on the waves the player sees.
    /// For each wave: d = normalize(dir); k = 2pi/L; w = sqrt(9.81 k); f = k (d . p.xz) - w t + phase;
    /// x += Q A d.x cos f;  z += Q A d.z cos f;  y += A sin f.
    /// </summary>
    public sealed class GerstnerWaves
    {
        public const int MaxWaves = 4;
        public const float G = 9.81f;

        public WaveParams[] Waves { get; } = new WaveParams[MaxWaves];
        /// <summary>Global amplitude multiplier (for example calmer near islands or with the Song of Still Waters).</summary>
        public float AmplitudeScale { get; set; } = 1f;

        /// <summary>
        /// Default sea, scaled from the reference ocean (four swells, 6-7 s periods)
        /// down to a cosier size for God's Rhythm's islands.
        /// </summary>
        public static GerstnerWaves CreateDefault()
        {
            var w = new GerstnerWaves();
            w.Waves[0] = new WaveParams(1f, 0.25f, 38f, 0.55f, 0.55f, 0f);
            w.Waves[1] = new WaveParams(0.6f, 1f, 24f, 0.35f, 0.5f, 1.3f);
            w.Waves[2] = new WaveParams(-0.4f, 1f, 14f, 0.18f, 0.45f, 2.1f);
            w.Waves[3] = new WaveParams(1f, -0.7f, 8f, 0.08f, 0.4f, 4.0f);
            return w;
        }

        public static float AngularFrequency(float wavelength)
        {
            float k = 2f * (float)Math.PI / wavelength;
            return (float)Math.Sqrt(G * k);
        }

        /// <summary>Period in seconds of a deep-water wave with this wavelength.</summary>
        public static float Period(float wavelength) => 2f * (float)Math.PI / AngularFrequency(wavelength);

        /// <summary>Displaced position of the rest-position grid point (x, z) at time t.</summary>
        public void Displace(float x, float z, float t, out float dx, out float dy, out float dz)
        {
            dx = 0f; dy = 0f; dz = 0f;
            for (int i = 0; i < MaxWaves; i++)
            {
                var wv = Waves[i];
                if (wv.Amplitude <= 0f) continue;
                // Same guards as GodsRhythmWaves.hlsl: zero direction -> (1, 0), wavelength >= 0.001.
                float len = (float)Math.Sqrt(wv.DirX * wv.DirX + wv.DirZ * wv.DirZ);
                float ddx = 1f, ddz = 0f;
                if (len >= 1e-6f) { ddx = wv.DirX / len; ddz = wv.DirZ / len; }
                float k = 2f * (float)Math.PI / Math.Max(wv.Wavelength, 0.001f);
                float w = (float)Math.Sqrt(G * k);
                float f = k * (ddx * x + ddz * z) - w * t + wv.Phase;
                float a = wv.Amplitude * AmplitudeScale;
                float qa = wv.Steepness * a;
                float c = (float)Math.Cos(f), s = (float)Math.Sin(f);
                dx += qa * ddx * c;
                dz += qa * ddz * c;
                dy += a * s;
            }
        }

        /// <summary>
        /// Water surface height at world position (x, z). Gerstner waves move points sideways,
        /// so we search for the rest point that ends up at (x, z) with a few fixed-point steps.
        /// </summary>
        public float HeightAt(float x, float z, float t, float seaLevel = 0f, int iterations = 4)
        {
            float px = x, pz = z;
            float dx = 0f, dy = 0f, dz = 0f;
            for (int i = 0; i < iterations; i++)
            {
                Displace(px, pz, t, out dx, out dy, out dz);
                px = x - dx;
                pz = z - dz;
            }
            Displace(px, pz, t, out dx, out dy, out dz);
            return seaLevel + dy;
        }

        /// <summary>Approximate surface normal at (x, z) using finite differences of <see cref="HeightAt"/>.</summary>
        public void NormalAt(float x, float z, float t, out float nx, out float ny, out float nz, float eps = 0.25f)
        {
            float hL = HeightAt(x - eps, z, t), hR = HeightAt(x + eps, z, t);
            float hD = HeightAt(x, z - eps, t), hU = HeightAt(x, z + eps, t);
            nx = hL - hR; ny = 2f * eps; nz = hD - hU;
            float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            nx /= len; ny /= len; nz /= len;
        }
    }
}
