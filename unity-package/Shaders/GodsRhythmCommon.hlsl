// God's Rhythm - shared helpers (colour grading, silence mechanic, procedural noise).
// Include AFTER Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl.
#ifndef GODS_RHYTHM_COMMON_INCLUDED
#define GODS_RHYTHM_COMMON_INCLUDED

// ---------------------------------------------------------------------------
// Global set from game code: Shader.SetGlobalFloat("_GR_Silence", 0..1).
// 0 (or never set) = normal world, 1 = fully silenced (grey, slightly darker).
// Deliberately NOT in any Properties block / UnityPerMaterial CBUFFER, so a
// material value can never shadow the global.
// ---------------------------------------------------------------------------
float _GR_Silence;

#define GR_SILENCE_DARKEN 0.12        // how much darker a fully silenced world becomes
#define GR_SILENCE_KEEP_COLOUR 0.14   // colour that survives full silence (keeps shapes readable)
#define GR_SILENCE_TINT half3(0.90h, 0.95h, 1.06h) // cold, overcast tint of the grey fog

half GR_Luminance(half3 c)
{
    return dot(c, half3(0.2126h, 0.7152h, 0.0722h));
}

// Per-material saturation: 0 = grey, 1 = unchanged, 2 = double saturation.
half3 GR_ApplySaturation(half3 c, half saturation)
{
    half l = GR_Luminance(c);
    return max(lerp(l.xxx, c, saturation), 0.0h);
}

// Story mechanic: silenced islands lose colour. The drained look is a cold, overcast grey that keeps
// a trace of hue and its contrast (a flat luminance grey read as "washed out", not "silenced").
half3 GR_ApplySilence(half3 c)
{
    half s = (half)saturate(_GR_Silence);
    half l = GR_Luminance(c);
    half3 drained = lerp(l.xxx, c, (half)GR_SILENCE_KEEP_COLOUR) * GR_SILENCE_TINT;
    // Push the drained tones apart a little around mid grey so silhouettes stay crisp.
    drained = max((drained - 0.5h) * 1.08h + 0.5h, 0.0h) * (1.0h - (half)GR_SILENCE_DARKEN);
    return lerp(c, drained, s);
}

// Toon band: soft step around a threshold. Softness is clamped so smoothstep
// never gets edge0 == edge1.
half GR_Band(half x, half threshold, half softness)
{
    half s = max(softness, 1e-4h);
    return smoothstep(threshold - s, threshold + s, x);
}

// ---------------------------------------------------------------------------
// Procedural noise (texture-free). Hashes after Dave Hoskins "hash without sine".
// ---------------------------------------------------------------------------
float GR_Hash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float2 GR_Hash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

// Smooth value noise in [0,1].
float GR_ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = GR_Hash12(i);
    float b = GR_Hash12(i + float2(1.0, 0.0));
    float c = GR_Hash12(i + float2(0.0, 1.0));
    float d = GR_Hash12(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// 4-octave fractal value noise in ~[0,1].
float GR_FBM(float2 p)
{
    float sum = 0.0;
    float amp = 0.5;
    [unroll]
    for (int o = 0; o < 4; o++)
    {
        sum += amp * GR_ValueNoise(p);
        p = p * 2.03 + float2(17.1, 9.7);
        amp *= 0.5;
    }
    return sum / 0.9375; // normalise (0.5+0.25+0.125+0.0625)
}

// Animated cellular (Voronoi / Worley) noise. Returns float2:
//  x = distance to nearest feature point (F1), y = F2 - F1 (cell-edge measure).
float2 GR_Voronoi(float2 p, float time)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    float f1 = 8.0;
    float f2 = 8.0;
    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 g = float2((float)x, (float)y);
            float2 o = GR_Hash22(cell + g);
            o = 0.5 + 0.5 * sin(time + 6.2831853 * o); // feature points orbit
            float2 r = g + o - f;
            float d = dot(r, r);
            if (d < f1)
            {
                f2 = f1;
                f1 = d;
            }
            else if (d < f2)
            {
                f2 = d;
            }
        }
    }
    f1 = sqrt(f1);
    f2 = sqrt(f2);
    return float2(f1, f2 - f1);
}

// Hand-painted value variation in ~[-1, 1]: slow world-space blotches plus a finer grain.
// Breaks up large flat-coloured surfaces (ground, stone, wood) without any texture.
half GR_PaintVariation(float3 positionWS, float scale)
{
    float2 p = positionWS.xz * scale + positionWS.y * (scale * 0.37);
    float broad = GR_FBM(p);
    float fine = GR_ValueNoise(p * 6.3 + 11.0);
    return (half)(broad * 0.8 + fine * 0.2) * 2.0h - 1.0h;
}

#endif // GODS_RHYTHM_COMMON_INCLUDED
