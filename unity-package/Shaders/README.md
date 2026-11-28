# God's Rhythm shaders (Unity 6, URP 17)

Hand-written HLSL/ShaderLab for the storybook cel look. Every shader keeps all
material properties in `CBUFFER_START(UnityPerMaterial)` (SRP Batcher compatible)
and supports GPU instancing. None of them has been compiled yet, because Unity was
not available when they were written. Check the **Known risks** section first.

| File | Shader name | Purpose |
|---|---|---|
| `GodsRhythmToon.shader` | `GodsRhythm/Toon` | Cel-shaded lit surface with an inverted-hull outline |
| `GodsRhythmOcean.shader` | `GodsRhythm/Ocean` | Gerstner-wave toon sea with depth colour and foam |
| `GodsRhythmSky.shader` | `GodsRhythm/SkyGradient` | Skybox: gradient, toon sun, procedural clouds |
| `GodsRhythmHelixGlow.shader` | `GodsRhythm/HelixGlow` | Additive glow for the Helix keyboard and note particles |
| `GodsRhythmWorldText.shader` | `GodsRhythm/WorldText` | Sign text (TextMesh) that is hidden by terrain and fades with distance, with a soft drop shadow |
| `GodsRhythmWaves.hlsl` | (include) | The Gerstner wave function. C# buoyancy must match it |
| `GodsRhythmCommon.hlsl` | (include) | `_GR_Silence`, saturation, toon band step, procedural noise |

## Global shader properties (set from C#)

Do **not** add these to any material's Properties block. A material value would hide the global.

| Global | Type | Set with | Meaning |
|---|---|---|---|
| `_GR_Silence` | float 0..1 | `Shader.SetGlobalFloat` | 0 (or never set) gives the normal world. 1 makes the world fully silenced: a cold, overcast grey that keeps 14% of its colour and a little extra contrast, 12% darker. Toon, Ocean and Sky use it; HelixGlow and WorldText ignore it. |
| `_GR_Wind` | float4 | `WindSystem` | (dirX * strength, dirZ * strength, strength, time). Drives foliage sway and drifts the cloud shadows. When unset (outside Play), shaders use a gentle default so the editor view still moves. |
| `_GR_CloudShadow` | float 0..1 | `WindSystem` | Darkness of the cloud shadows that drift over land (full toon band) and sea (gentle dimming). |
| `_GR_WaveTime` | float, seconds | `Shader.SetGlobalFloat` | Wave clock. Use the **same** value the CPU buoyancy code uses, not `_Time`. |
| `_GR_Wave0`..`_GR_Wave3` | float4 | `Shader.SetGlobalVector` | (dirX, dirZ, wavelength m, amplitude m) |
| `_GR_WaveSteepness` | float4 | `Shader.SetGlobalVector` | Q for waves 0..3, from 0 to 1 |
| `_GR_WavePhase` | float4 | `Shader.SetGlobalVector` | Phase offset in radians for waves 0..3 |

If nothing is set, every value is 0 and the sea is flat.

## Wave formula (C# must mirror it exactly)

The waves are evaluated at the **undisplaced** world position `p`. Object space is first transformed to world space.

```
for each wave i (0..3):
    dir = (_GR_Wave_i.x, _GR_Wave_i.y)
    d   = |dir| > 1e-6 ? dir / |dir| : (1, 0)
    L   = max(_GR_Wave_i.z, 0.001)          // wavelength (m)
    A   = _GR_Wave_i.w                      // amplitude (m)
    Q   = _GR_WaveSteepness[i]
    k   = 2*PI / L
    w   = sqrt(9.81 * k)
    f   = k * dot(d, p.xz) - w * _GR_WaveTime + _GR_WavePhase[i]
    displacement.x += Q * A * d.x * cos(f)
    displacement.z += Q * A * d.y * cos(f)
    displacement.y += A * sin(f)
displacedWS = p + displacement
```

Normals come from the analytic partial derivatives (GPU Gems 1, ch. 1). The derivatives start at `dPdx = (1,0,0)` and `dPdz = (0,0,1)`, and each wave adds:

```
dPdx += (-Q*k*A*d.x*d.x*sin f,  k*A*d.x*cos f, -Q*k*A*d.x*d.y*sin f)
dPdz += (-Q*k*A*d.x*d.y*sin f,  k*A*d.y*cos f, -Q*k*A*d.y*d.y*sin f)
normal = normalize(cross(dPdz, dPdx))
```

**Buoyancy note:** a vertex at `p` moves horizontally. To find the water height at a world point
`x`, iterate a few times: start with `p = x.xz`, then repeat `p = x.xz - displacement(p).xz`.

**Steepness note:** Q is used directly. It is not divided by `k*A*numWaves` as in GPU Gems. The surface
loops when the sum of `Q*k*A` over all waves is greater than 1. Keep that sum at or below about 0.9.

## GodsRhythm/Toon

Passes:
- `UniversalForward`: lit surface.
- `SRPDefaultUnlit`: outline.
- `ShadowCaster`.
- `DepthOnly`.
- `DepthNormals`: needed for SSAO.

| Property | Default | Notes |
|---|---|---|
| `_BaseMap`, `_BaseColor` | white | Lit band = `BaseMap * BaseColor * lightColor` |
| `_ShadeColor` | (0.55,0.58,0.82) | Shadow band = `BaseMap * ShadeColor`. It is not multiplied by light colour, as specified. |
| `_BandThreshold` / `_BandSoftness` | 0.5 / 0.03 | Applied to `NdotL * shadowAtten * distanceAtten` |
| `_AmbientStrength` | 0.4 | Scales `SampleSH(normal)` ambient light |
| `_UseVertexColor` | 0 | When 1, base and shade colours are multiplied by the mesh vertex colour. Unity supplies white for meshes without vertex colours, so this is safe on any mesh. |
| `_WindAmount`, `_WindSpeed` | 0, 1.8 | Wind sway in metres, scaled per vertex by the **vertex colour alpha** (0 = rooted, 1 = free tip). Applied in every pass, so outlines, shadows and depth move with the leaves. |
| `_Caustics` | 0 | When 1, surfaces below sea level (y < 0) get animated caustic light lines, fading out by ~7 m deep. |
| `_PaintStrength`, `_PaintScale` | 0, 0.15 | Hand-painted value variation: world-space FBM blotches (warmer where lighter) multiplied into base and shade. Breaks up big flat surfaces with no texture. 0 = off. |
| `_UseSecondBand`, `_SecondBandThreshold`, `_SecondBandColor` | off, 0.2 | Adds a mid band. Below the lower threshold is shade, between the thresholds is `albedo*SecondBandColor*light`, above the higher threshold is lit. |
| `_SpecColor`, `_SpecSize`, `_SpecSoftness` | white, 0.03, 0.01 | Stepped Blinn-Phong: `smoothstep` on NdotH around `1 - SpecSize`. Lit band only. |
| `_RimColor`, `_RimPower`, `_RimStrength` | -, 4, 0.35 | Stepped fresnel rim, multiplied by the lit band so it appears only on the lit side |
| `_EmissionMap`, `_EmissionColor` | white, black | Emission uses the Base Map tiling and offset |
| `_Saturation` | 1 | Applied after fog and before `_GR_Silence`, so silence always ends fully grey |
| `_OutlineEnabled` | 1 | 0 collapses the hull, so nothing is drawn |
| `_OutlineColor`, `_OutlineWidth` | dark, 1.5 | Width is in pixels at 1080p and scales with screen height. It is extruded in clip space, so it stays roughly constant on screen. |
| `_Strata`, `_StrataHeight`, `_StrataWarp`, `_StrataColorA`, `_StrataColorB` | 0 (off), 1.6, 0.8 | Realistic rock layer, world space and texture-free: tilted, noise-warped horizontal bands with sub-layers and dark seams, applied to albedo before the toon lighting. Static objects only (the pattern would slide on moving ones). |
| `_CrackStrength`, `_CrackScale`, `_CavityStrength` | 0.6, 0.3, 0.5 | Vertical crevices on walls (normal-weighted on the X and Z planes), ledge undersides and pockets darkened, plus a wet tide line near sea level |
| `_MossColor`, `_MossAmount`, `_MossThreshold` | green, 0 (off), 0.6 | Moss on upward-facing surfaces (`normal.y` above the threshold, noise-broken) |

Additional lights:
- Per pixel (`_ADDITIONAL_LIGHTS`), with Forward+ supported through `LIGHT_LOOP_BEGIN/END`.
- Per vertex (`_ADDITIONAL_LIGHTS_VERTEX`).
- Light falls off in 4 stepped rings.

SSAO is applied through `_SCREEN_SPACE_OCCLUSION`.

Outline tip: on hard-edged meshes the hull splits at the corners. Use smoothed normals on those meshes.

## GodsRhythm/Ocean

Rendering setup:
- Queue `Transparent`, opaque output (`Blend Off`, `ZWrite On`).
- The camera depth texture is copied after opaques, so the sea never samples its own depth.
- No ShadowCaster pass: the sea does not cast shadows.
- `DepthOnly` and `DepthNormals` passes exist but only run if you move the material into the opaque queue range. In that case the shore and depth effects break.
- Use a flat grid mesh, with enough tessellation for the shortest wavelength (at least about 4 vertices per wavelength).
- Enlarge the renderer bounds by the maximum displacement so waves are not culled.

| Property | Notes |
|---|---|
| `_ShallowColor`, `_DeepColor`, `_DepthFade` | Colour blend by water thickness (scene eye depth minus water eye depth) |
| `_Refraction`, `_Clarity`, `_RefractionDistortion` | Clear shallows: the opaque scene behind the water is refracted by the wave normals and shows through with exp(-thickness / clarity). Needs **Opaque Texture** on the URP asset (the scene builder turns it on); leave `_Refraction` at 0 otherwise or the shallows go black. Objects in front of the water are never refracted into it. |
| `_ShadowTint`, `_BandThreshold`, `_BandSoftness`, `_AmbientStrength` | Toon lighting: shadowed water is tinted, lit water is multiplied by light colour |
| `_HorizonColor`, `_FresnelPower`, `_HorizonStrength` | Fresnel sky tint |
| `_SpecColor`, `_SpecSize`, `_SpecSoftness` | Stepped sun glint from the main light, masked by shadow |
| `_FoamColor` | Alpha sets foam opacity |
| `_ShoreFoamWidth` | Foam where thickness is less than this width (m) |
| `_CrestFoamThreshold`, `_CrestFoamSoftness`, `_CrestFoamCoverage` | Crest foam from `max(height01, 1 - jacobian)` |
| `_FoamScale`, `_FoamSpeed`, `_FoamDistortion` | Animated, domain-warped Voronoi cells. No textures are used. |

Realistic surface detail (shading only: the Gerstner displacement, and so the CPU buoyancy, is unchanged):

| Property | Notes |
|---|---|
| `_DetailStrength`, `_DetailScale`, `_DetailSpeed`, `_DetailChop`, `_DetailWindStretch` | 4 octaves of wind-aligned small chop in the normals, scaled by wind strength (`_GR_Wind`); octaves fade out below a pixel |
| `_DiffuseDetail` | How much of the chop reaches the toon light bands (the full detail drives reflection, glints and refraction) |
| `_SkyZenithColor`, `_EnvReflection` | Fresnel sky reflection (horizon to zenith, warm near the sun), optionally blended with the skybox reflection probe |
| `_SSSColor`, `_SSSStrength` | Light through the backs of waves when looking towards the sun |
| `_GlitterStrength`, `_GlitterScale`, `_GlitterSpread`, `_GlitterSpeed` | Twinkling facet glitter; raise `_GlitterScale` for finer sparkle |
| `_SunStreak`, `_SunStreakPower` | The road of sunlight on the water |
| `_Whitecaps`, `_WhitecapThreshold`, `_WhitecapSoftness`, `_FoamStreaks` | Whitecaps on crests (from the crest term plus the chop, stronger with wind, none on calm water) breaking into wind-aligned streaks |

Foam has two parts. **Shore foam** is a solid lip at the waterline plus bands that wash in towards the beach, thinning offshore. **Crest foam** is small flecks (a finer cell pattern) on the sharpest crests, only inside slowly drifting patches, so open water stays clean. All foam fades out past ~90 m, where the cells would shrink below a pixel. The open sea also gets a slow, broad colour drift, lighter wave tops, and a sun glint broken into moving glitter (a plain stepped glint forms big white shapes that read as foam).

The sea needs **Depth Texture** enabled on the URP asset or camera. If it is off, `_CameraDepthTexture` is
black. With reversed-Z (D3D11/12, Vulkan, Metal) black reads as the far plane, so the sea shows the deep colour
and no shore foam. A negative thickness is also treated as deep water.

## GodsRhythm/SkyGradient

Use it as the skybox material.

| Property | Notes |
|---|---|
| `_TopColor`, `_HorizonColor`, `_BottomColor`, `_HorizonSharpness` | Three-colour vertical gradient |
| `_SunColor`, `_SunSize`, `_SunSoftness` | Sun disc. Size is `1 - cos(angle)`. |
| `_SunHaloSize`, `_SunHaloStrength` | Halo drawn as two toon rings |
| `_UseCustomSunDirection`, `_SunDirection` | Normally follows `_MainLightPosition` (the URP main light). The custom direction is used when this is toggled on or when there is no main light. |
| `_CloudColor`, `_CloudShadeColor`, `_CloudCoverage`, `_CloudSoftness`, `_CloudScale`, `_CloudSpeed`, `_CloudStretch` | Puffy cumulus projected onto a virtual plane and animated with `_Time`. A second sample offset towards the sun decides each puff's lit and shaded side (two-tone toon volume). |
| `_CloudPuff`, `_CloudLining` | Domain-warp amount (rounder, billowing shapes) and the silver-lining glow on thin rims near the sun |
| `_BankHeight`, `_BankStrength` | A distant cloud bank along the horizon (seamless all the way round), lit on top and melting into the haze at its base |
| `_CloudBillow`, `_CloudEdgeWisp` | Cauliflower puffs (two Worley layers) on the cloud edges, and how wispy the edges are |
| `_CloudSelfShadow`, `_CloudLightStep` | Self-shadowing from 3 density samples stepped towards the sun (longer steps for a low sun) |
| `_CloudUnderside`, `_CloudHaze`, `_CloudEvolve` | Grey-blue thick undersides, distance fade into the horizon, and slow shape change over time |

The sun is a small HDR disc (bloom gives it glare) with a soft glow: `_SunHaloSize` sets the glow radius and `_SunHaloStrength` its brightness.

## GodsRhythm/HelixGlow

Additive (`Blend One One`, `ZWrite Off`), Transparent queue. Works on meshes and particles.

| Property | Notes |
|---|---|
| `_BaseMap` | Optional glow mask or particle texture |
| `_Color` (HDR), `_Intensity` | Base glow |
| `_PulseSpeed`, `_PulseAmount`, `_PulseSpread` | `1 + amount*sin(time*speed + worldY*spread)`: a pulse that travels up the helix |
| `_FresnelColor`, `_FresnelPower`, `_FresnelStrength` | Soft edge glow. Skipped when a mesh has no normals. |
| `_Cull` | Default Back |

Vertex colour (rgb and alpha) is multiplied in. Fog fades the glow towards black. `_GR_Silence` is ignored.

## Known risks (URP 17 API points not verified in Unity)

1. **Forward+ naming.** URP 17.0 (Unity 6000.0) uses the `_FORWARD_PLUS` keyword and `USE_FORWARD_PLUS`. Later 17.x versions renamed these to `_CLUSTER_LIGHT_LOOP` and `USE_CLUSTER_LIGHT_LOOP`. The Toon shader compiles variants for both and defaults both macros to 0 if they are missing.
   - The directional-light pre-loop needs `URP_FP_DIRECTIONAL_LIGHTS_COUNT`. If that macro was renamed, the pre-loop is skipped and additional *directional* lights are lost in Forward+. Point and spot lights are unaffected.
   - `LIGHT_LOOP_BEGIN` needs a local variable named `inputData` with `positionWS` and `normalizedScreenSpaceUV` set.
2. **Screen-space shadows.** With `_MAIN_LIGHT_SHADOWS_SCREEN`, the Toon shader passes `float4(screenUV, 0, 1)` as the shadow coordinate, relying on `SampleScreenSpaceShadowmap` dividing by w. The Ocean defines `_SURFACE_TYPE_TRANSPARENT` so URP samples the regular shadow map. It assumes URP restores the cascade keywords for transparents. If the renderer's *Transparent Receive Shadows* option is off, the sea gets no shadows.
3. **Function signatures assumed:**
   - `GetMainLight(float4 shadowCoord, float3 positionWS, half4 shadowMask)`
   - `GetAdditionalLight(uint, float3, half4)`
   - `GetAdditionalLight(uint, float3)`
   - `GetScreenSpaceAmbientOcclusion(float2)` returning `directAmbientOcclusion` and `indirectAmbientOcclusion`
   - `GetWorldSpaceNormalizeViewDir`
   - `GetNormalizedScreenSpaceUV(float4)`
   - `TransformWorldToHClipDir`
   - `ApplyShadowBias(float3, float3, float3)`
   - `SampleSceneDepth`
   - `MixFogColor`
   - `PackNormalOctQuadEncode` and `PackFloat2To888`
4. **Shadow caster.** Shadow clamping is done manually with `UNITY_NEAR_CLIP_VALUE` instead of `ApplyShadowClamping`. Alpha clipping is not supported.
5. **Not handled:**
   - Light layers / rendering layers (`_LIGHT_LAYERS`, `_WRITE_RENDERING_LAYERS`).
   - Light cookies.
   - Lightmaps and shadowmask: `shadowMask` is fixed at 1, so the shaders are realtime-only.
   - DOTS instancing and Adaptive Probe Volumes: `SampleSH` uses the classic SH globals, so APV-lit scenes may look flat.
   - A Deferred GBuffer pass: in Deferred, Unity falls back to rendering these shaders in the forward pass.
   - Motion vectors.
6. **Outline pass.** It uses `LightMode = SRPDefaultUnlit`, which URP draws in the opaque pass together with `UniversalForward`. If the outline does not appear in some renderer setup, switch to a Render Objects feature that uses a custom LightMode.
7. **Depth texture mode.** The Ocean needs the depth copy to happen *after opaques*, which is the default. If the URP asset sets "Depth Texture Mode: After Transparents", shore foam breaks.
8. **Shadow caster globals.** The ShadowCaster pass declares `float3 _LightDirection; float3 _LightPosition;` itself, as URP's `ShadowCasterPass.hlsl` does. If a future `Shadows.hlsl` also declares them, delete the two lines.
