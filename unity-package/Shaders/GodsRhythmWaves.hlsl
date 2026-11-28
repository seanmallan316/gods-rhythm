// God's Rhythm - Gerstner wave model shared by GPU shaders.
// THE C# BUOYANCY CODE MUST IMPLEMENT EXACTLY THE SAME MATH (see README.md).
//
// Globals (set from C# every frame with Shader.SetGlobalFloat / SetGlobalVector):
//   float  _GR_WaveTime        seconds (use the same clock as the CPU buoyancy code)
//   float4 _GR_Wave0.._GR_Wave3 (dirX, dirZ, wavelength [m], amplitude [m])
//   float4 _GR_WaveSteepness   Q for wave 0..3 (x,y,z,w), 0..1
//   float4 _GR_WavePhase       phase offset in radians for wave 0..3
// Unset globals read as 0, giving a flat sea.
//
// Per wave i, at undisplaced world position p:
//   d = normalize(dir)          (if |dir| < 1e-6, d = (1, 0))
//   k = 2*PI / wavelength       (wavelength clamped to >= 0.001)
//   w = sqrt(9.81 * k)
//   f = k * dot(d, p.xz) - w * _GR_WaveTime + phase
//   p.x += Q * A * d.x * cos(f)
//   p.z += Q * A * d.y * cos(f)
//   p.y += A * sin(f)
#ifndef GODS_RHYTHM_WAVES_INCLUDED
#define GODS_RHYTHM_WAVES_INCLUDED

#define GR_GRAVITY 9.81
#define GR_TWO_PI  6.28318530718

float  _GR_WaveTime;
float4 _GR_Wave0;
float4 _GR_Wave1;
float4 _GR_Wave2;
float4 _GR_Wave3;
float4 _GR_WaveSteepness;
float4 _GR_WavePhase;

struct GRWaveSample
{
    float3 displacement; // add to the undisplaced world position
    float3 normal;       // analytic world-space normal (unit length)
    float  height01;     // displacement.y remapped from [-sumA, +sumA] to [0,1] (0.5 when flat)
    float  jacobian;     // horizontal Jacobian determinant: 1 = undisturbed, < 1 = compressed crest, <= 0 = folding
    float  amplitudeSum; // sum of |A| over all waves
};

// Accumulates one Gerstner wave and its partial derivatives (GPU Gems 1, ch. 1).
void GR_AccumulateGerstner(float4 wave, float steepness, float phase, float2 pXZ,
                           inout float3 disp, inout float3 dPdx, inout float3 dPdz, inout float ampSum)
{
    float2 dir = wave.xy;
    float len = length(dir);
    float2 d = (len > 1e-6) ? (dir / len) : float2(1.0, 0.0);
    float wavelength = max(wave.z, 0.001);
    float A = wave.w;
    float Q = steepness;

    float k = GR_TWO_PI / wavelength;
    float w = sqrt(GR_GRAVITY * k);
    float f = k * dot(d, pXZ) - w * _GR_WaveTime + phase;

    float s;
    float c;
    sincos(f, s, c);

    disp.x += Q * A * d.x * c;
    disp.z += Q * A * d.y * c;
    disp.y += A * s;

    // Partial derivatives of the displaced position w.r.t. undisplaced x and z.
    float kA = k * A;
    dPdx += float3(-Q * kA * d.x * d.x * s,  kA * d.x * c, -Q * kA * d.x * d.y * s);
    dPdz += float3(-Q * kA * d.x * d.y * s,  kA * d.y * c, -Q * kA * d.y * d.y * s);

    ampSum += abs(A);
}

// Full wave evaluation at an UNDISPLACED world position.
GRWaveSample GR_SampleWaves(float3 positionWS)
{
    float3 disp = float3(0.0, 0.0, 0.0);
    float3 dPdx = float3(1.0, 0.0, 0.0);
    float3 dPdz = float3(0.0, 0.0, 1.0);
    float ampSum = 0.0;
    float2 p = positionWS.xz;

    GR_AccumulateGerstner(_GR_Wave0, _GR_WaveSteepness.x, _GR_WavePhase.x, p, disp, dPdx, dPdz, ampSum);
    GR_AccumulateGerstner(_GR_Wave1, _GR_WaveSteepness.y, _GR_WavePhase.y, p, disp, dPdx, dPdz, ampSum);
    GR_AccumulateGerstner(_GR_Wave2, _GR_WaveSteepness.z, _GR_WavePhase.z, p, disp, dPdx, dPdz, ampSum);
    GR_AccumulateGerstner(_GR_Wave3, _GR_WaveSteepness.w, _GR_WavePhase.w, p, disp, dPdx, dPdz, ampSum);

    GRWaveSample o;
    o.displacement = disp;
    // Surface normal = dP/dz x dP/dx (gives +Y for a flat sea).
    o.normal = normalize(cross(dPdz, dPdx));
    o.amplitudeSum = ampSum;
    o.height01 = (ampSum > 1e-5) ? saturate(disp.y / ampSum * 0.5 + 0.5) : 0.5;
    o.jacobian = dPdx.x * dPdz.z - dPdx.z * dPdz.x;
    return o;
}

// Displacement only (cheaper; for shadow/depth passes or other shaders).
float3 GR_GerstnerDisplacement(float3 positionWS)
{
    return GR_SampleWaves(positionWS).displacement;
}

// ===========================================================================
// SHADING-ONLY DETAIL. Everything below this line only bends normals and drives
// glints / foam. It never moves vertices, so the C# buoyancy model does NOT mirror
// it and does not need to. Self-contained (own hashes) so it does not depend on
// GodsRhythmCommon.hlsl.
// ===========================================================================

float GR_DetailHash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float2 GR_DetailHash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

// Smooth value noise with analytic derivatives: returns (value in [0,1], d/dp.x, d/dp.y).
float3 GR_DetailNoiseD(float2 p)
{
    float2 i = floor(p);
    float2 f = p - i;
    float2 u = f * f * (3.0 - 2.0 * f);
    float2 du = 6.0 * f * (1.0 - f);
    float a = GR_DetailHash12(i);
    float b = GR_DetailHash12(i + float2(1.0, 0.0));
    float c = GR_DetailHash12(i + float2(0.0, 1.0));
    float d = GR_DetailHash12(i + float2(1.0, 1.0));
    float k1 = b - a;
    float k2 = c - a;
    float k4 = a - b - c + d;
    float v = a + k1 * u.x + k2 * u.y + k4 * u.x * u.y;
    float2 g = du * float2(k1 + k4 * u.y, k2 + k4 * u.x);
    return float3(v, g);
}

struct GRDetailSample
{
    float2 slope;    // d(height)/dx, d(height)/dz of the small chop (unitless slope)
    float  height01; // small-chop height, ~0.5 average, higher on the little crests
    float  lost;     // 0..1, how much of the chop was filtered away (distance / grazing angle)
};

// Small, choppy, wind-aligned waves as a multi-octave scrolling height field.
//   p          undisplaced world xz (m)
//   windDir    unit vector the wind blows TOWARDS (xz)
//   baseFreq   pattern cells per metre of the largest octave
//   speed      scroll speed multiplier (1 = deep-water phase speed, slightly slowed)
//   chop       0 = rounded ripples, 1 = sharp ridged crests
//   stretch    >1 elongates crests across the wind
//   footprint  world size of one pixel (m); octaves finer than a pixel fade out (no shimmer)
GRDetailSample GR_SampleDetailWaves(float2 p, float time, float2 windDir, float baseFreq,
                                    float speed, float chop, float stretch, float footprint)
{
    float2 wu = windDir;
    float2 wv = float2(-windDir.y, windDir.x);
    float st = max(stretch, 1.0);
    float freq = max(baseFreq, 1e-3);
    float amp = 1.0;
    float2 slope = float2(0.0, 0.0);
    float h = 0.0;
    float ampSum = 0.0;
    float lost = 0.0;

    [unroll]
    for (int o = 0; o < 4; o++)
    {
        // Each octave is turned a little off the wind so the chop crosses itself (short waves are more random).
        float ang = (float)o * 0.3 * (((o & 1) == 1) ? 1.0 : -1.0);
        float sa;
        float ca;
        sincos(ang, sa, ca);
        float2 au = ca * wu + sa * wv;   // along-wind axis of this octave
        float2 av = -sa * wu + ca * wv;  // across-wind axis
        // Deep-water dispersion: phase speed sqrt(g / k), expressed in pattern units per second.
        float scroll = sqrt(GR_GRAVITY * freq / GR_TWO_PI) * time * speed * 0.6;
        float2 q = float2(dot(p, au) * freq - scroll, dot(p, av) * freq / st) + (float)o * float2(17.31, 7.97);

        float3 n = GR_DetailNoiseD(q);
        // Ridge transform for sharp, choppy crests (peaks along the mid contour of the noise).
        float sgn = (n.x >= 0.5) ? 1.0 : -1.0;
        float ridge = 1.0 - abs(2.0 * n.x - 1.0);
        float hv = lerp(n.x, ridge, chop);
        float2 dhv = n.yz * lerp(1.0, -2.0 * sgn, chop);

        // Constant steepness per octave: slope = amp * dh/dq (the 1/freq height scale cancels freq).
        float2 octSlope = amp * (dhv.x * au + (dhv.y / st) * av);
        // Fade an octave once its cells approach pixel size.
        float fade = 1.0 - smoothstep(0.3, 0.8, footprint * freq);

        slope += octSlope * fade;
        h += lerp(0.5, hv, fade) * amp;
        lost += (1.0 - fade) * amp;
        ampSum += amp;

        freq *= 2.07;
        amp *= 0.62;
    }

    GRDetailSample o2;
    o2.slope = slope * 0.25;          // ~0.2 rms slope at strength 1: a moderate breeze
    o2.height01 = h / ampSum;
    o2.lost = lost / ampSum;
    return o2;
}

// Sun glitter: every small cell is a facet with a random tilt that re-rolls now and then, flashing
// when it mirrors the sun. Returns 0..1. Pinpoint-shaped, and faded once a cell is below a pixel.
float GR_SunGlitter(float2 p, float time, float3 normalWS, float3 halfDir, float cellsPerMetre,
                    float spread, float twinkleRate, float threshold, float softness, float footprint)
{
    float2 gp = p * max(cellsPerMetre, 1e-3);
    float2 cell = floor(gp);
    float2 r0 = GR_DetailHash22(cell);
    float phase = time * twinkleRate + r0.x * 17.0;
    float epoch = fmod(floor(phase), 1024.0);   // wrapped so the hash keeps its precision
    float life = sin(frac(phase) * 3.14159265); // each glint fades in and out
    float2 r1 = GR_DetailHash22(cell + epoch * float2(7.13, 3.71));
    float3 facet = normalize(normalWS + float3(r1.x - 0.5, 0.0, r1.y - 0.5) * (2.0 * spread));
    float s = max(softness, 1e-4);
    float flash = smoothstep(threshold - s, threshold + s, dot(facet, halfDir));
    float2 local = frac(gp) - (0.25 + 0.5 * r0);
    float pinpoint = 1.0 - smoothstep(0.08, 0.26, length(local));
    float aa = 1.0 - smoothstep(0.25, 0.6, footprint * cellsPerMetre);
    return flash * pinpoint * life * aa;
}

// Breaking surf on a sloping beach (shading only; never moves vertices).
//   s          vertical water depth / surf-zone depth: 0 at the waterline, 1 at the outer edge of the zone
//   p          undisplaced world xz (m), for variation along the coast
//   period     seconds between breakers of one set (two sets run half a period apart)
//   crestWidth width of the white crest line, as a fraction of the zone
//   trail      length of the fresh foam wash behind a breaker, as a fraction of the zone
//   breakAt    where a swell line starts to break, as a fraction of the zone
// Returns x = crest (solid white lip of a breaking wave / the edge of the run-up),
//         y = wash (foam sheet left behind by the breaker, 0..1),
//         z = face (the unbroken swell line just before it breaks, for a bright turquoise face),
//         w = age of the wash (0 fresh, 1 old: thin lace).
// Each breaker rolls in from the outer edge, slows as it climbs the beach, breaks, runs up to the
// waterline as a thin bore, then its edge slides back (backwash) while its foam thins to lace.
float4 GR_ShoreSurf(float s, float2 p, float time, float period, float crestWidth, float trail, float breakAt)
{
    float4 o = float4(0.0, 0.0, 0.0, 1.0);
    // Slow variation along the coast: neighbouring stretches break at different moments (curved,
    // peeling lines rather than rings that follow the depth contour exactly).
    float alongN = GR_DetailNoiseD(p * 0.045).x;
    float wob = GR_DetailNoiseD(p * 0.23 + 13.7).x;
    s = max(s + (wob - 0.5) * 0.08, 0.0);
    float invP = 1.0 / max(period, 0.5);
    float w = max(crestWidth, 0.005);
    float tr = max(trail, 0.01);
    const float runEnd = 0.58; // fraction of the cycle spent rolling in; the rest is backwash

    [unroll]
    for (int k = 0; k < 2; k++)
    {
        float kf = (float)k;
        float tau = frac(time * invP + kf * 0.5 + alongN * (0.7 + kf * 0.25));
        float u = saturate(tau / runEnd);
        // Position of the line: decelerates as it climbs the beach.
        float frontRun = lerp(1.15, 0.03, 1.0 - (1.0 - u) * (1.0 - u));
        float back = smoothstep(runEnd, 1.0, tau);
        float front = frontRun + back * 0.2; // the edge slides back down the beach
        // Has it broken yet (from the break point inwards)?
        float brk = smoothstep(breakAt + 0.06, breakAt - 0.12, frontRun);
        // A little lull in strength between sets.
        float setStrength = lerp(0.75, 1.0, GR_DetailHash12(float2(floor(time * invP + kf * 0.5 + alongN * (0.7 + kf * 0.25)), kf * 7.0)));

        float d = s - front; // > 0: offshore of the line (behind it), < 0: shoreward (ahead of it)

        // Crest: sharp leading edge, softer trailing side; fades out as the run-up ends.
        float wd = d < 0.0 ? w * 0.55 : w * 1.3;
        float crestI = brk * (1.0 - smoothstep(runEnd - 0.06, runEnd + 0.08, tau)) * setStrength;
        // The run-up bore at the very end is thinner and dimmer.
        crestI *= lerp(0.65, 1.0, smoothstep(0.03, 0.25, frontRun));
        float crest = crestI * exp(-(d * d) / (wd * wd));

        // Face: the steepening swell before it breaks, just ahead of where the crest will be.
        float faceI = (1.0 - brk) * saturate((1.15 - frontRun) * 4.0) * (1.0 - back);
        float df = d + w;
        float face = faceI * exp(-(df * df) / (w * w * 6.0));

        // Wash: the foam sheet the breaker leaves behind it, only where it has already broken.
        float behind = smoothstep(0.0, w * 0.6, d) * smoothstep(breakAt + 0.12, breakAt - 0.08, s);
        float fresh = exp(-max(d, 0.0) / tr);
        float sheetFade = 1.0 - back * 0.8;
        // During the backwash the thin water between the sliding edge and the beach stays foamy too.
        float runup = back * smoothstep(0.0, 0.08, front - s) * (1.0 - back) * 1.4;
        float wash = (brk * behind * lerp(0.3, 1.0, fresh) * sheetFade + runup) * setStrength;
        float age = saturate(max(1.0 - fresh, back));

        o.x = max(o.x, crest);
        o.z = max(o.z, face);
        if (wash > o.y)
        {
            o.y = wash;
            o.w = age;
        }
    }
    o.y = saturate(o.y);
    return o;
}

#endif // GODS_RHYTHM_WAVES_INCLUDED
