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

// ---------------------------------------------------------------------------
// Wind, cloud shadows and caustics. Globals set by WindSystem:
//   _GR_Wind        = (dirX * strength, dirZ * strength, strength, time)
//   _GR_CloudShadow = 0..1, how dark drifting cloud shadows are
// Outside Play mode nothing sets them, so gentle defaults keep the editor alive too.
// ---------------------------------------------------------------------------
float4 _GR_Wind;
float _GR_CloudShadow;

bool GR_WindIsLive() { return _GR_Wind.z > 0.001; }
float2 GR_WindVector() { return GR_WindIsLive() ? _GR_Wind.xy : float2(0.42, 0.42); }
float GR_WindStrength() { return GR_WindIsLive() ? _GR_Wind.z : 0.6; }
float GR_WindTime() { return GR_WindIsLive() ? _GR_Wind.w : _Time.y; }

// Sways a vertex downwind. sway (vertex colour alpha) is 0 where the plant is rooted and 1 at its
// tips; amount is the material's sway distance in metres. Gusts roll across the island downwind.
float3 GR_ApplyWind(float3 positionWS, half sway, half amount, float speed)
{
    if (amount <= 0.0001h || sway <= 0.001h) return positionWS;
    float2 v = GR_WindVector();
    float strength = GR_WindStrength();
    float t = GR_WindTime();
    float2 dir = v / max(length(v), 1e-4);
    float phase = t * speed + dot(positionWS.xz, float2(0.21, 0.17));
    float gust = 0.55 + 0.45 * sin(t * 0.6 - dot(positionWS.xz, dir) * 0.05);
    float s = 0.35 + 0.45 * sin(phase) + 0.2 * sin(phase * 2.7 + 1.3);
    float w = (float)(sway * amount) * strength;
    float3 offset;
    offset.xz = dir * (s * gust * w) + float2(-dir.y, dir.x) * (sin(phase * 1.7) * 0.25 * w);
    offset.y = -abs(s * gust) * w * 0.2; // bending also pulls the tip down a little
    return positionWS + offset;
}

// 1 in sunlight, lower under the drifting cloud shadows.
half GR_CloudShadowAt(float3 positionWS)
{
    float strength = GR_WindIsLive() ? _GR_CloudShadow : 0.5;
    if (strength <= 0.001) return 1.0h;
    float2 drift = GR_WindVector() * (GR_WindTime() * 2.2);
    float n = GR_FBM((positionWS.xz - drift) * 0.011 + 3.7);
    return (half)(1.0 - smoothstep(0.56, 0.64, n) * strength);
}

// Bright rippling light lines on the sea floor (0..~1), strongest a little under the surface.
half GR_Caustics(float3 positionWS)
{
    float below = -positionWS.y;
    if (below <= 0.02) return 0.0h;
    float t = _Time.y;
    float2 p = positionWS.xz * 0.7;
    float2 a = GR_Voronoi(p + float2(t * 0.11, t * 0.07), t * 1.1);
    float2 b = GR_Voronoi(p * 1.37 + float2(-t * 0.08, t * 0.1) + 7.3, t * 0.8 + 2.0);
    float lines = (1.0 - smoothstep(0.0, 0.14, a.y)) * 0.6 + (1.0 - smoothstep(0.0, 0.12, b.y)) * 0.5;
    float fade = smoothstep(0.02, 0.5, below) * (1.0 - smoothstep(2.0, 7.0, below));
    return (half)(saturate(lines) * fade);
}

#if defined(UNIVERSAL_LIGHTING_INCLUDED)
// Fog that glows warmer and brighter towards the sun (sunlight scattering in the haze).
half3 GR_FogColor(float3 positionWS)
{
    float3 view = normalize(positionWS - GetCameraPositionWS());
    Light sun = GetMainLight();
    half glow = (half)pow(saturate(dot(view, sun.direction)), 6.0);
    return unity_FogColor.rgb + sun.color * glow * 0.45h;
}

half3 GR_MixFog(half3 color, float fogFactor, float3 positionWS)
{
    return MixFogColor(color, GR_FogColor(positionWS), fogFactor);
}

// Soft hemispheric ambient: URP's SH in the normal direction, averaged with an explicit sky / ground
// hemisphere (SH straight up vs straight down) whose lower half is tinted by a warm ground bounce.
half3 GR_HemiAmbient(half3 normalWS, half3 groundBounceTint)
{
    half3 shN = SampleSH(normalWS);
    half3 shUp = SampleSH(half3(0.0h, 1.0h, 0.0h));
    half3 shDown = SampleSH(half3(0.0h, -1.0h, 0.0h)) * groundBounceTint;
    half t = (half)smoothstep(-1.0, 1.0, (float)normalWS.y);
    return lerp(shN, lerp(shDown, shUp, t), 0.5h);
}
#endif

// ---------------------------------------------------------------------------
// Soft, semi-realistic shading helpers (the Toon shader's _ShadingStyle = 1 path, and the grass).
// Pure maths: no material properties, so any shader can use them.
// ---------------------------------------------------------------------------

// Wrapped diffuse with a soft terminator: wrap 0 = Lambert, 1 = half-Lambert squared. Peak stays 1.
half GR_WrapDiffuse(half ndl, half wrap)
{
    float w = saturate((float)wrap);
    return (half)pow(saturate(((float)ndl + w) / (1.0 + w)), 1.0 + w);
}

// Shadow edge: softness 1 keeps URP's linear PCF penumbra, 0 tightens it with a smoothstep.
half GR_SoftShadow(half atten, half softness)
{
    half a = saturate(atten);
    return lerp(a * a * (3.0h - 2.0h * a), a, saturate(softness));
}

// Warm, saturated light where it turns into shade (the N.L terminator and shadow penumbrae), like light
// scattering under skin, bark or leaves. Returns a multiplier for the direct light (luminance preserved).
half3 GR_TerminatorTint(half ndl, half wrap, half shadow, half3 tintColor, half strength)
{
    float n = (float)ndl;
    float w = (float)wrap;
    float term = smoothstep(-w - 0.05, 0.0, n) * (1.0 - smoothstep(0.0, 0.35 + 0.3 * w, n));
    float pen = 4.0 * (float)shadow * (1.0 - (float)shadow) * saturate((n + w) * 2.0);
    half k = (half)saturate(term + pen) * saturate(strength);
    half3 tc = tintColor / max(GR_Luminance(tintColor), 0.05h);
    return lerp(half3(1.0h, 1.0h, 1.0h), tc, k);
}

// GGX specular (URP's DirectBRDFSpecular form), already multiplied by N.L and F0. Float maths so a
// glancing highlight can't overflow half precision.
half GR_GGXSpecular(half3 normalWS, half3 lightDirWS, half3 viewDirWS, half smoothness, half f0)
{
    float3 n = (float3)normalWS;
    float3 l = (float3)lightDirWS;
    float3 h = SafeNormalize(l + (float3)viewDirWS);
    float nh = saturate(dot(n, h));
    float lh = saturate(dot(l, h));
    float pr = 1.0 - saturate((float)smoothness);
    float r = max(pr * pr, 0.0078125);
    float r2 = r * r;
    float d = nh * nh * (r2 - 1.0) + 1.00001;
    float specTerm = r2 / ((d * d) * max(0.1, lh * lh) * (r * 4.0 + 2.0));
    return (half)(min(specTerm, 100.0) * (float)f0 * saturate(dot(n, l)));
}

// Schlick Fresnel.
half GR_FresnelSchlick(half ndv, half f0)
{
    half x = 1.0h - saturate(ndv);
    half x2 = x * x;
    return f0 + (1.0h - f0) * (x2 * x2 * x);
}

// Cheap cavity term from screen-space derivatives of the interpolated normal: signed curvature (1/m),
// negative in creases. Pass ddx/ddy of positionWS and of the (unnormalised) normal, taken OUTSIDE any
// dynamic branch. Returns 0..1 occlusion (1 = deep crease or overhang), faded with distance.
half GR_CavityOcclusion(float3 dpdx, float3 dpdy, float3 dndx, float3 dndy, half3 normalWS, float distanceToCamera)
{
    float curv = (dot(dndx, dpdx) + dot(dndy, dpdy)) / max(dot(dpdx, dpdx) + dot(dpdy, dpdy), 1e-6);
    float concave = saturate(-curv * 0.6) * (1.0 - smoothstep(25.0, 60.0, distanceToCamera));
    float under = saturate(-(float)normalWS.y);
    return (half)saturate(concave * 0.7 + under * 0.4);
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

// ---------------------------------------------------------------------------
// Realistic rock layer (texture-free, world space). Used by the Toon shader when _Strata > 0:
// horizontal sediment strata, vertical cracks / crevices, cavity and wet tide-line darkening, and moss
// on upward-facing surfaces. Everything here only tints the surface colour; lighting stays toon.
// pixelWS is the size of one screen pixel in metres at the shaded point; fine detail fades with it instead
// of shimmering. It is passed in (not fwidth) so the functions are safe inside dynamic branches.
// ---------------------------------------------------------------------------

// Crack lines from static cellular noise: ~1 on a cell edge, 0 away from it. fw is the pixel footprint
// in p units: far away the lines widen and soften instead of breaking into sparkles.
float GR_RockCrackLines(float2 p, float fw)
{
    float edge = GR_Voronoi(p, 0.0).y;
    float width = 0.045 + fw * 1.25;
    float crackLine = (1.0 - smoothstep(0.0, width, edge)) * lerp(1.0, 0.4, saturate(fw * 3.0));
    float crevice = 1.0 - smoothstep(0.0, 0.28 + fw, edge); // the shadowed walls either side
    return saturate(crackLine * 0.75 + crevice * 0.3);
}

// Colour multiplier for weathered cliff rock (1 = unchanged). bandHeight in metres, crackScale in cells per metre.
half3 GR_RockTone(float3 positionWS, half3 normalWS, float pixelWS, float bandHeight, half warp, half3 toneA, half3 toneB,
                  half crackStrength, float crackScale, half cavityStrength)
{
    float3 p = positionWS;
    float3 n = (float3)normalWS;

    // ---- Strata: horizontal layers that tilt gently over tens of metres and wobble along their edges.
    float h = max(bandHeight, 0.05);
    float tilt = GR_ValueNoise(p.xz * 0.03 + 5.3) - 0.5;
    float wobble = GR_ValueNoise(float2(p.x, p.y * 0.6) * 0.5 + 1.9) + GR_ValueNoise(float2(p.z, p.y * 0.6) * 0.5 + 7.7) - 1.0;
    float t = p.y / h + (tilt * 2.0 + wobble * 0.3) * (float)warp;
    float fwT = pixelWS / h;
    float detail = 1.0 - smoothstep(0.25, 0.8, fwT);     // fine layer detail fades once bands are a few pixels tall
    float bandVis = 1.0 - smoothstep(0.5, 1.5, fwT);     // band tones blend to their average when sub-pixel
    float id = floor(t);
    float f = t - id;
    half3 strata = lerp(toneB, toneA, (half)GR_Hash12(float2(id, 7.31)));
    strata *= (half)lerp(1.0, 0.9 + 0.2 * GR_Hash12(float2(floor(t * 2.7 + 0.37), 3.17)), detail); // thinner sub-layers
    strata = lerp((toneA + toneB) * 0.5h, strata, (half)bandVis);
    // Each layer is undercut (darker) at its base and weathered pale at its lip, with a dark seam between layers.
    float lip = lerp(0.86, 1.06, smoothstep(0.0, 1.0, f));
    float seam = 1.0 - smoothstep(0.0, max(0.05, fwT * 1.5), min(f, 1.0 - f));
    float grain = (GR_ValueNoise(float2(p.x * 0.7, p.y * 4.5)) + GR_ValueNoise(float2(p.z * 0.7, p.y * 4.5 + 3.1))) * 0.5;
    float layerShade = lerp(1.0, lip * (1.0 - 0.4 * seam) * (0.88 + 0.24 * grain), detail);

    // ---- Vertical cracks: cellular edges in cells ~3x taller than wide, projected on the two vertical
    // planes (weighted by the normal, so no stretching) and faded out on flat tops.
    float vertical = 1.0 - smoothstep(0.5, 0.85, abs(n.y));
    float2 w2 = n.xz * n.xz;
    w2 *= w2;
    w2 /= max(w2.x + w2.y, 1e-4);
    float cs = max(crackScale, 1e-3);
    float jag = (GR_ValueNoise(float2(p.y * cs * 2.3, (p.x + p.z) * cs * 0.5)) - 0.5) * 0.4;
    float2 qx = float2(p.z * cs + jag, p.y * cs * 0.33);
    float2 qz = float2(p.x * cs + jag, p.y * cs * 0.33);
    float fwQ = pixelWS * cs;
    float cracks = GR_RockCrackLines(qx, fwQ) * w2.x + GR_RockCrackLines(qz, fwQ) * w2.y;
    // Not every cell edge is a crack: keep the ones inside slowly varying patches.
    cracks *= vertical * smoothstep(0.3, 0.62, GR_ValueNoise(float2(p.x - p.z, p.y * 0.4) * cs * 0.7 + 2.7));

    // ---- Cavities: overhang undersides, weathered pockets, crevice walls, and a wet dark band at the tide line.
    float overhang = saturate(-n.y * 1.5);
    float pocketN = (GR_ValueNoise(float2(p.x, p.y) * 0.21 + 1.7) + GR_ValueNoise(float2(p.z, p.y) * 0.21 + 8.1)) * 0.5;
    float pockets = smoothstep(0.58, 0.8, pocketN) * vertical;
    float wet = 1.0 - smoothstep(0.3, 2.2, p.y + (pocketN - 0.5) * 1.2);
    float occlusion = saturate(overhang * 0.6 + pockets * 0.45 + cracks * 0.35);

    half3 tone = strata * (half)layerShade;
    tone *= (half)(1.0 - cracks * (float)crackStrength * 0.7);
    tone *= (half)(1.0 - occlusion * (float)cavityStrength * 0.6);
    tone *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.6h, 0.62h, 0.66h), (half)(wet * (float)cavityStrength));
    return tone;
}

// Moss / grass on upward-facing surfaces. amount 0..1 sets coverage (0 = none) and threshold is the
// normal.y where moss begins at amount 0.5. Returns the 0..1 mask and adds painted variation to mossColor.
half GR_MossMask(float3 positionWS, half3 normalWS, half amount, half threshold, inout half3 mossColor)
{
    float n1 = GR_ValueNoise(positionWS.xz * 0.35 + positionWS.y * 0.21 + 4.4);
    float n2 = GR_ValueNoise(positionWS.xz * 1.9 + positionWS.y * 0.7 + 9.1);
    float up = (float)normalWS.y + (n1 - 0.5) * 0.5 + (n2 - 0.5) * 0.16 + ((float)amount - 0.5) * 0.5;
    float m = smoothstep((float)threshold - 0.07, (float)threshold + 0.07, up);
    m *= smoothstep(0.8, 2.0, positionWS.y); // salt spray keeps the tide line bare
    m *= saturate((float)amount * 5.0);
    mossColor *= (half)(0.8 + 0.4 * n2);
    mossColor = lerp(mossColor, mossColor * half3(1.18h, 1.08h, 0.62h), (half)(n1 * 0.6)); // sun-dried patches
    return (half)saturate(m);
}

#endif // GODS_RHYTHM_COMMON_INCLUDED
