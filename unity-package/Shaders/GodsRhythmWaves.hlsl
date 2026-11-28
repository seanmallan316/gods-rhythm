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

#endif // GODS_RHYTHM_WAVES_INCLUDED
