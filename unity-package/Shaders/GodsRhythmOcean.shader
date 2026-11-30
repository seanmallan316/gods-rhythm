// God's Rhythm - ocean with Gerstner waves (shared with C# buoyancy), toon light bands plus realistic
// detail: wind-aligned chop normals, sky fresnel reflection, subsurface wave backs, sun glitter, whitecaps.
// The chop / glitter / whitecaps are shading only; vertex displacement is exactly the CPU-mirrored model.
// Unity 6 / URP 17. SRP-Batcher compatible.
// Rendered in the Transparent queue (opaque output, ZWrite On) so that the camera depth
// texture it samples for shoreline foam / depth colour does not contain the water itself.
Shader "GodsRhythm/Ocean"
{
    Properties
    {
        [Header(Water Colour)]
        _ShallowColor ("Shallow Colour", Color) = (0.30, 0.88, 0.85, 1)
        _DeepColor ("Deep Colour", Color) = (0.04, 0.32, 0.60, 1)
        _DepthFade ("Depth Fade Distance (m)", Float) = 5
        [Header(Clear Shallows)]
        _Refraction ("See-Through Shallows (needs Opaque Texture)", Range(0, 1)) = 0
        _Clarity ("Clarity Depth (m)", Float) = 2.2
        _RefractionDistortion ("Refraction Distortion", Range(0, 0.1)) = 0.03
        _ShadowTint ("Shadow / Shade Tint", Color) = (0.55, 0.62, 0.85, 1)
        _BandThreshold ("Light Band Threshold", Range(0, 1)) = 0.35
        _BandSoftness ("Light Band Softness", Range(0.001, 0.5)) = 0.05
        _AmbientStrength ("Ambient (SH) Strength", Range(0, 2)) = 0.25

        [Header(Sky Reflection)]
        _HorizonColor ("Horizon / Sky Tint", Color) = (0.78, 0.92, 1.0, 1)
        _FresnelPower ("Fresnel Power", Range(0.5, 10)) = 4
        _HorizonStrength ("Horizon Tint Strength", Range(0, 1)) = 0.65

        [Header(Toon Sun Highlight)]
        [HDR] _SpecColor ("Highlight Colour", Color) = (1.4, 1.35, 1.2, 1)
        _SpecSize ("Highlight Size", Range(0, 0.2)) = 0.012
        _SpecSoftness ("Highlight Softness", Range(0.0005, 0.05)) = 0.003

        [Header(Foam)]
        _FoamColor ("Foam Colour (alpha = opacity)", Color) = (1, 1, 1, 1)
        _ShoreFoamWidth ("Shore Foam Width (m)", Float) = 1.5
        _CrestFoamThreshold ("Crest Foam Threshold", Range(0, 1)) = 0.72
        _CrestFoamSoftness ("Crest Foam Softness", Range(0.001, 0.5)) = 0.08
        _CrestFoamCoverage ("Crest Foam Coverage", Range(0, 1)) = 0.75
        _FoamScale ("Foam Pattern Scale (cells per m)", Float) = 0.6
        _FoamSpeed ("Foam Animation Speed", Float) = 0.8
        _FoamDistortion ("Foam Swirl Distortion", Range(0, 3)) = 1.2

        [Header(Detail Chop)]
        _DetailStrength ("Detail Normal Strength", Range(0, 2)) = 0.7
        _DetailScale ("Detail Wave Scale (cells per m)", Float) = 0.45
        _DetailSpeed ("Detail Scroll Speed", Range(0, 3)) = 1
        _DetailChop ("Detail Choppiness", Range(0, 1)) = 0.55
        _DetailWindStretch ("Detail Wind Stretch", Range(1, 4)) = 2
        _DiffuseDetail ("Detail In Light Bands", Range(0, 1)) = 0.3

        [Header(Realistic Reflection)]
        _SkyZenithColor ("Reflected Zenith Colour", Color) = (0.24, 0.50, 0.92, 1)
        _EnvReflection ("Skybox Reflection Probe Blend", Range(0, 1)) = 0.5

        [Header(Subsurface)]
        _SSSColor ("Subsurface Colour", Color) = (0.08, 0.72, 0.62, 1)
        _SSSStrength ("Subsurface Strength", Range(0, 2)) = 0.6

        [Header(Sun Glitter)]
        _GlitterStrength ("Glitter Strength", Range(0, 6)) = 2.5
        _GlitterScale ("Glitter Cells per m", Float) = 5
        _GlitterSpread ("Glitter Facet Spread", Range(0, 1)) = 0.35
        _GlitterSpeed ("Glitter Twinkle Rate", Float) = 5
        _SunStreak ("Sun Path Strength", Range(0, 3)) = 0.6
        _SunStreakPower ("Sun Path Sharpness", Range(16, 2048)) = 300

        [Header(Whitecaps)]
        _Whitecaps ("Whitecap Amount", Range(0, 1)) = 0.6
        _WhitecapThreshold ("Whitecap Threshold", Range(0, 1)) = 0.66
        _WhitecapSoftness ("Whitecap Softness", Range(0.001, 0.5)) = 0.12
        _FoamStreaks ("Wind Foam Streaks", Range(0, 1)) = 0.4

        [Header(Lagoon Shallows)]
        _LagoonColor ("Lagoon Turquoise", Color) = (0.36, 0.95, 0.86, 1)
        _LagoonDepth ("Lagoon Depth (m, vertical)", Float) = 3.5
        _LagoonStrength ("Lagoon Strength", Range(0, 1)) = 0.55

        [Header(Breaking Surf)]
        _Surf ("Breaking Surf Amount", Range(0, 1)) = 1
        _SurfDepth ("Surf Zone Depth (m, vertical)", Float) = 2.2
        _SurfPeriod ("Breaker Period (s)", Float) = 7
        _SurfBreakDepth ("Break Point (fraction of zone)", Range(0.2, 1)) = 0.72
        _SurfCrestWidth ("Crest Width (fraction of zone)", Range(0.01, 0.3)) = 0.07
        _SurfTrail ("Foam Wash Length (fraction of zone)", Range(0.05, 1)) = 0.4
        _SurfLaceScale ("Lace Cells per m", Float) = 1.6
        _SurfLace ("Lingering Lace", Range(0, 1)) = 0.8
        _SurfFaceColor ("Wave Face Colour", Color) = (0.45, 1.0, 0.88, 1)
        _SurfFaceStrength ("Wave Face Strength", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 300

        HLSLINCLUDE
        // Tell URP's shadow code this surface is drawn after opaques (no screen-space shadow texture lookups).
        #define _SURFACE_TYPE_TRANSPARENT 1

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
        #include "GodsRhythmCommon.hlsl"
        #include "GodsRhythmWaves.hlsl"

        // Global set by PlayerVisual while Asa swims: xyz = his position, w = radius (0 = off). Not a material
        // property (like _GR_Silence in GodsRhythmCommon.hlsl), so it stays outside UnityPerMaterial.
        float4 _GR_SwimmerPos;

        CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor;
            half4 _DeepColor;
            float _DepthFade;
            half  _Refraction;
            float _Clarity;
            float _RefractionDistortion;
            half4 _ShadowTint;
            half  _BandThreshold;
            half  _BandSoftness;
            half  _AmbientStrength;
            half4 _HorizonColor;
            half  _FresnelPower;
            half  _HorizonStrength;
            half4 _SpecColor;
            half  _SpecSize;
            half  _SpecSoftness;
            half4 _FoamColor;
            float _ShoreFoamWidth;
            half  _CrestFoamThreshold;
            half  _CrestFoamSoftness;
            half  _CrestFoamCoverage;
            float _FoamScale;
            float _FoamSpeed;
            float _FoamDistortion;
            half  _DetailStrength;
            float _DetailScale;
            float _DetailSpeed;
            half  _DetailChop;
            float _DetailWindStretch;
            half  _DiffuseDetail;
            half4 _SkyZenithColor;
            half  _EnvReflection;
            half4 _SSSColor;
            half  _SSSStrength;
            half  _GlitterStrength;
            float _GlitterScale;
            float _GlitterSpread;
            float _GlitterSpeed;
            half  _SunStreak;
            float _SunStreakPower;
            half  _Whitecaps;
            half  _WhitecapThreshold;
            half  _WhitecapSoftness;
            half  _FoamStreaks;
            half4 _LagoonColor;
            float _LagoonDepth;
            half  _LagoonStrength;
            half  _Surf;
            float _SurfDepth;
            float _SurfPeriod;
            float _SurfBreakDepth;
            float _SurfCrestWidth;
            float _SurfTrail;
            float _SurfLaceScale;
            half  _SurfLace;
            half4 _SurfFaceColor;
            half  _SurfFaceStrength;
        CBUFFER_END

        // Object space -> world space -> Gerstner displacement in world space.
        float3 GR_OceanDisplacedPositionWS(float3 positionOS, out float2 baseXZ)
        {
            float3 positionWS = TransformObjectToWorld(positionOS);
            baseXZ = positionWS.xz;
            return positionWS + GR_GerstnerDisplacement(positionWS);
        }
        ENDHLSL

        // -------------------------------------------------------------------
        // Pass 1: toon water
        // -------------------------------------------------------------------
        Pass
        {
            Name "ForwardOcean"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex OceanVert
            #pragma fragment OceanFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0; // displaced
                float2 baseXZ     : TEXCOORD1; // undisplaced world xz (wave parameter)
                float  eyeDepth   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Eye-space depth of the opaque scene behind this pixel (perspective or orthographic).
            float GR_SceneEyeDepth(float rawDepth)
            {
                if (unity_OrthoParams.w > 0.5)
                {
                #if UNITY_REVERSED_Z
                    rawDepth = 1.0 - rawDepth;
                #endif
                    return lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
                }
                return LinearEyeDepth(rawDepth, _ZBufferParams);
            }

            Varyings OceanVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float2 baseXZ;
                float3 positionWS = GR_OceanDisplacedPositionWS(input.positionOS.xyz, baseXZ);
                output.positionWS = positionWS;
                output.baseXZ = baseXZ;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 OceanFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 positionWS = input.positionWS;
                // Per-pixel analytic normal / crest data from the undisplaced position.
                GRWaveSample wave = GR_SampleWaves(float3(input.baseXZ.x, 0.0, input.baseXZ.y));
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                // ---- Small wind-driven chop (normals only; the CPU wave model is untouched) ----
                // World size of one pixel, used to fade detail that would only shimmer.
                float2 baseXZ = input.baseXZ;
                float fpX = length(ddx(baseXZ));
                float fpY = length(ddy(baseXZ));
                float footprint = sqrt(max(fpX * fpY, 1e-10));
                float2 windV = GR_WindVector();
                float windLen = length(windV);
                float2 windDir = (windLen > 1e-4) ? windV / windLen : float2(0.70710678, 0.70710678);
                float windStrength = saturate(GR_WindStrength());
                GRDetailSample detail = GR_SampleDetailWaves(baseXZ, _Time.y, windDir, _DetailScale, _DetailSpeed,
                                                             _DetailChop, _DetailWindStretch, footprint);
                float detailAmt = _DetailStrength * lerp(0.75, 1.25, windStrength);
                float3 nG = wave.normal;
                float3 nDetail = normalize(nG + float3(-detail.slope.x, 0.0, -detail.slope.y) * detailAmt);
                // Full detail for glints / reflection / refraction, a softened version for the toon light bands.
                half3 normalWS = half3(nDetail);
                half3 normalDiffuse = half3(normalize(lerp(nG, nDetail, (float)_DiffuseDetail)));

                // ---- Depth difference (water thickness along the view ray) ----
                float sceneEye = GR_SceneEyeDepth(SampleSceneDepth(screenUV));
                float depthDiff = sceneEye - input.eyeDepth;
                // Negative = no valid scene depth (e.g. depth texture missing on a non-reversed-Z API): treat as open sea.
                if (depthDiff < 0.0)
                {
                    depthDiff = 1e4;
                }
                // Vertical water depth below the resting surface (the seabed under this pixel). Unlike the
                // view-ray thickness it doesn't grow at grazing angles, so the surf hugs the depth contours.
                float floorDepth = 1e4;
                if (depthDiff < 1e3)
                {
                    float3 sceneWS;
                    if (unity_OrthoParams.w > 0.5)
                    {
                        float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                        sceneWS = positionWS + camFwd * depthDiff;
                    }
                    else
                    {
                        sceneWS = _WorldSpaceCameraPos + (positionWS - _WorldSpaceCameraPos) * (sceneEye / max(input.eyeDepth, 1e-4));
                    }
                    floorDepth = max((positionWS.y - wave.displacement.y) - sceneWS.y, 0.0);
                }

                half depth01 = (half)saturate(depthDiff / max(_DepthFade, 1e-3));
                // Ease the shallow-to-deep blend so the lagoon colour hugs the coast instead of a hard ring.
                depth01 = depth01 * depth01 * (3.0h - 2.0h * depth01);
                half3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depth01);
                // Broad, slow colour drift on the open sea (painted, never one flat blue).
                float drift = GR_FBM(input.baseXZ * 0.012 + _Time.y * 0.004);
                waterCol *= 0.9h + (half)drift * 0.2h;
                // Lagoon: bright turquoise over shallow sand, by true vertical depth.
                half lagoon = (half)(1.0 - smoothstep(0.0, max(_LagoonDepth, 0.01), floorDepth)) * _LagoonStrength;
                waterCol = lerp(waterCol, _LagoonColor.rgb, lagoon);
                // Light passing through the thin tops of the waves.
                waterCol = lerp(waterCol, _ShallowColor.rgb * 1.05h, (half)(saturate(wave.height01 - 0.55) * 0.55));

                // ---- Main light, banded ----
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord, positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                // Cloud shadows only dim the water gently (as a band they turned into dark "reefs").
                half cloud = lerp(1.0h, GR_CloudShadowAt(positionWS), 0.45h);
                half sunAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half ndl = saturate(dot(normalDiffuse, mainLight.direction));
                half lightAmount = ndl * sunAtten;
                half band = GR_Band(lightAmount, _BandThreshold, _BandSoftness);
                half3 lightTint = lerp(_ShadowTint.rgb, mainLight.color, band);

                half3 color = waterCol * lightTint * cloud;
                color += waterCol * SampleSH(normalDiffuse) * _AmbientStrength;

                // ---- Subsurface: sunlight glowing through the thin backs of the waves ----
                {
                    half3 L = mainLight.direction;
                    // Translucency (looking towards the sun through a wave), bent by the surface normal.
                    half3 transDir = SafeNormalize(float3(L) + float3(normalWS) * 0.5);
                    half trans = PositivePow(saturate(dot(viewDirWS, -transDir)), 4.0h);
                    // Wave faces turned towards the sun pick up a little of it too.
                    half2 Lxz = L.xz / max(length(L.xz), 1e-3h);
                    half facing = saturate(dot(normalWS.xz, Lxz) * 3.0h) * 0.35h;
                    half raised = (half)saturate(wave.height01 * 1.8 - 0.55 + (detail.height01 - 0.5) * 0.6);
                    half sss = (trans + facing) * raised * _SSSStrength * sunAtten * cloud;
                    color += _SSSColor.rgb * mainLight.color * sss;
                }

                // ---- Fresnel reflection of the sky ----
                half fresnel = (0.02h + 0.98h * PositivePow(1.0h - saturate(dot(normalWS, viewDirWS)), _FresnelPower)) * _HorizonStrength;
                float3 reflDir = reflect(-float3(viewDirWS), float3(normalWS));
                reflDir.y = abs(reflDir.y); // ripples facing away mirror the sky above, never the sea floor
                reflDir = normalize(reflDir);
                // Analytic sky: horizon haze to zenith blue (same curve as the sky shader), plus the sun's glow.
                half zenithW = (half)(1.0 - pow(1.0 - saturate(reflDir.y), 5.0));
                half3 skyRefl = lerp(_HorizonColor.rgb, _SkyZenithColor.rgb, zenithW);
                skyRefl += mainLight.color * (half)(pow(saturate(dot(reflDir, float3(mainLight.direction))), 8.0) * 0.25) * cloud;
                // Blend in the real skybox (reflection probe) when one exists; a black / unbaked probe is ignored.
                if (_EnvReflection > 0.001h)
                {
                    half3 env = GlossyEnvironmentReflection(half3(reflDir), 0.12h, 1.0h);
                    half envLum = dot(env, half3(0.2126h, 0.7152h, 0.0722h));
                    skyRefl = lerp(skyRefl, env, _EnvReflection * saturate(envLum * 8.0h));
                }
                color = lerp(color, skyRefl * lerp(_ShadowTint.rgb, half3(1.0h, 1.0h, 1.0h), max(band, 0.35h)), saturate(fresnel));

                // ---- Clear shallows: see the (refracted) sea floor through thin water ----
                if (_Refraction > 0.001h && depthDiff < 30.0)
                {
                    float2 offset = normalWS.xz * _RefractionDistortion * saturate(depthDiff * 0.5);
                    float2 refrUV = screenUV + offset;
                    // Don't refract things in front of the water into it (e.g. a leg standing in the shallows).
                    float refrDiff = GR_SceneEyeDepth(SampleSceneDepth(refrUV)) - input.eyeDepth;
                    if (refrDiff < 0.0) { refrUV = screenUV; refrDiff = depthDiff; }
                    half3 floorCol = SampleSceneColor(refrUV) * lerp(half3(1.0h, 1.0h, 1.0h), _ShallowColor.rgb * 1.25h, (half)saturate(refrDiff / 1.5));
                    half clarity = (half)exp(-max(refrDiff, 0.0) / max(_Clarity, 0.05)) * _Refraction;
                    clarity *= (half)(1.0 - saturate(fresnel) * 0.7); // grazing views mirror the sky instead
                    color = lerp(color, floorCol, clarity);
                }

                // ---- Sun: a soft path of light plus sharp twinkling glitter ----
                float3 halfDir = SafeNormalize(float3(mainLight.direction) + float3(viewDirWS));
                float ndh = saturate(dot(nDetail, halfDir));
                // Sun path (Blinn-Phong); it widens where the chop was filtered away so the far sea still
                // carries a road of light instead of a single mirror dot.
                float streakPow = max(_SunStreakPower * lerp(1.0, 0.12, detail.lost), 4.0);
                half streak = (half)(pow(ndh, streakPow) * _SunStreak);
                // Glitter: random facets on top of the chop; threshold / softness reuse the highlight settings.
                half glitter = (half)GR_SunGlitter(baseXZ, _Time.y, nDetail, halfDir, _GlitterScale, _GlitterSpread,
                                                   _GlitterSpeed, 1.0 - _SpecSize, _SpecSoftness, footprint);
                half spec = (streak + glitter * _GlitterStrength) * sunAtten * cloud;
                color += _SpecColor.rgb * mainLight.color * spec;

                // ---- Foam ----
                float t = _Time.y * _FoamSpeed;
                float2 foamUV = input.baseXZ * _FoamScale;
                // Swirl: warp the cell lattice with slow value noise so the cells curl like hand-drawn foam.
                float2 warp = float2(GR_ValueNoise(foamUV * 0.35 + float2(t * 0.11, 0.0)),
                                     GR_ValueNoise(foamUV * 0.35 + float2(5.2, 1.3 - t * 0.09))) - 0.5;
                float2 vor = GR_Voronoi(foamUV + warp * _FoamDistortion, t);
                // 0 on cell borders, 1 in cell centres.
                float pattern = saturate(vor.y * 2.0);
                float aa = max(fwidth(pattern), 1e-4);
                // Far away the cells shrink below a pixel and turn into grey noise: fade the foam out.
                float distFade = 1.0 - saturate((input.eyeDepth - 90.0) / 160.0);

                // Shore: a solid lip right at the waterline, then bands that wash in towards the beach.
                float shoreW = max(_ShoreFoamWidth, 1e-3);
                float shore01 = saturate(depthDiff / shoreW);              // 0 at the waterline, 1 at the outer edge
                float lip = 1.0 - smoothstep(0.08, 0.2, shore01);
                float wobble = GR_ValueNoise(input.baseXZ * 0.45 + t * 0.15) * 0.35;
                float wash = frac(shore01 * 2.2 + t * 0.35 + wobble);       // travels towards the shore
                float lineW = 0.16 * (1.0 - shore01);                        // bands thin out offshore
                float bands = (1.0 - smoothstep(lineW, lineW + 0.06, wash)) * (1.0 - smoothstep(0.55, 1.0, shore01));
                bands *= 1.0 - (float)_Surf * 0.85; // the breaking surf below replaces these simple bands
                float shoreFoam = saturate(max(lip, bands * (0.35 + 0.65 * pattern)));

                // Crests: only the sharpest crests, and only in drifting patches, so open water stays clean.
                float crestMetric = max(wave.height01 * 0.85, saturate(1.0 - wave.jacobian));
                float patch = smoothstep(0.45, 0.75, GR_FBM(input.baseXZ * 0.035 + float2(t * 0.03, -t * 0.02)));
                float crestAmount = GR_Band((half)crestMetric, _CrestFoamThreshold, _CrestFoamSoftness) * _CrestFoamCoverage * patch;
                // Crest foam: small flecks from a finer cell pattern (cell centres, not borders, which read
                // as cracks). Coverage is capped so a fleck never grows into a big white blob up close.
                float2 vorC = GR_Voronoi(foamUV * 2.4 + warp * _FoamDistortion * 2.0, t * 1.3);
                float blob = 1.0 - saturate(vorC.x * 1.7);
                float baa = max(fwidth(blob), 1e-4);
                float fleck = min(crestAmount, 0.42);
                float crestFoam = smoothstep(1.0 - fleck - baa, 1.0 - fleck + baa, blob) * saturate(crestAmount * 20.0);

                // Whitecaps: breaking crests, more of them in a stronger wind. The small chop lifts some
                // crests over the threshold so the caps have ragged, living edges. As the cap grows, more
                // of a bubbly / streaky breakup pattern turns white (solid core, torn edges).
                float2 windAcross = float2(-windDir.y, windDir.x);
                float2 sp = float2(dot(baseXZ, windDir), dot(baseXZ, windAcross));
                float capPatch = smoothstep(0.3, 0.7, GR_FBM(baseXZ * 0.05 + float2(t * 0.021, -t * 0.013) + 23.0));
                float capMetric = crestMetric + (detail.height01 - 0.5) * 0.25;
                // height01 is normalised, so scale by the real wave size: calm (or flat) seas get no caps.
                float seaState = saturate(wave.amplitudeSum * 1.25) * _Whitecaps * lerp(0.4, 1.0, windStrength);
                float capBase = GR_Band((half)capMetric, _WhitecapThreshold, _WhitecapSoftness)
                              * seaState * lerp(0.35, 1.0, capPatch);
                // Streaks lie along the wind (slow along it, fast across it) and drift downwind.
                float streakN = GR_ValueNoise(float2(sp.x * 0.12 - t * 0.12, sp.y * 1.6));
                // Far away the foam cells are sub-pixel noise: let the low-frequency streaks shape the caps there.
                float capPattern = lerp(0.55, pattern, distFade);
                float breakup = saturate(capPattern * 0.55 + streakN * 0.45);
                float capAA = max(fwidth(breakup), 1e-3);
                float whitecap = smoothstep(1.02 - capBase - capAA, 1.2 - capBase + capAA, breakup);
                // Wind streaks: thin trails of old foam left behind the caps.
                float streakFine = GR_ValueNoise(float2(sp.x * 0.25 - t * 0.12, sp.y * 4.0) + 41.0);
                float streakAA = 1.0 - smoothstep(0.15, 0.5, footprint * 4.0);
                float trail = smoothstep(0.58, 0.85, streakFine) * (0.5 + 0.5 * capPattern)
                            * GR_Band((half)capMetric, _WhitecapThreshold - 0.2h, 0.15h) * capPatch
                            * _FoamStreaks * saturate(wave.amplitudeSum * 1.25) * lerp(0.4, 1.0, windStrength) * 0.6 * streakAA;
                float capFade = 1.0 - saturate((input.eyeDepth - 140.0) / 260.0);
                float caps = max(whitecap, trail) * capFade;

                // ---- Breaking surf: white lines rolling up the beach, breaking, washing up and sliding
                // back, leaving a lace of bubbles. Driven by vertical depth and a travelling phase.
                float surfFoam = 0.0;
                if (_Surf > 0.001h && floorDepth < _SurfDepth * 1.35)
                {
                    float sN = floorDepth / max(_SurfDepth, 0.05);
                    float4 surf = GR_ShoreSurf(sN, baseXZ, _Time.y, _SurfPeriod, _SurfCrestWidth, _SurfTrail, _SurfBreakDepth);
                    float surfFade = (float)_Surf * (1.0 - saturate((input.eyeDepth - 120.0) / 220.0));
                    // Lace: a net of bubble lines; thick and filled when fresh, thin threads as it ages.
                    float2 vorL = GR_Voronoi(baseXZ * _SurfLaceScale + warp * _FoamDistortion, t * 0.6);
                    float laceW = lerp(0.55, 0.09, surf.w);
                    // Analytic AA (no derivatives inside this branch): F2-F1 changes ~1 per cell.
                    float laceAA = max(footprint * _SurfLaceScale * 1.5, 1e-3);
                    float laceNet = 1.0 - smoothstep(laceW - laceAA, laceW + laceAA, vorL.y);
                    float lingering = (float)_SurfLace * 0.32 * smoothstep(_SurfBreakDepth, 0.12, sN);
                    float washAmt = max(surf.y, lingering);
                    float washAge = surf.y >= lingering ? surf.w : 1.0;
                    float lace = washAmt * lerp(laceNet, 1.0, (1.0 - washAge) * 0.6);
                    lace = lerp(washAmt * 0.45, lace, distFade); // cells below a pixel: their average density
                    float crest = surf.x * (0.82 + 0.18 * pattern);
                    surfFoam = saturate(max(crest, lace)) * surfFade;
                    // The unbroken wave face glows bright turquoise as it steepens over the sand.
                    half faceAmt = (half)(surf.z * surfFade) * _SurfFaceStrength;
                    color = lerp(color, _SurfFaceColor.rgb * lerp(_ShadowTint.rgb, mainLight.color, max(band, 0.5h)), faceAmt);
                }

                // A swimmer's body just under the surface is not a shoreline: no shore foam / surf painted over him.
                if (_GR_SwimmerPos.w > 0.001)
                {
                    float swimFade = smoothstep(_GR_SwimmerPos.w * 0.55, _GR_SwimmerPos.w, distance(positionWS.xz, _GR_SwimmerPos.xz));
                    shoreFoam *= swimFade;
                    surfFoam *= swimFade;
                }
                float foam = max(max(shoreFoam, crestFoam) * distFade, caps);
                foam = max(foam, surfFoam);
                half3 foamCol = _FoamColor.rgb * lerp(_ShadowTint.rgb, mainLight.color, max(band, 0.5h));
                color = lerp(color, foamCol, (half)foam * _FoamColor.a);

                // ---- Fog, then the silence mechanic ----
                color = GR_MixFog(color, input.fogFactor, positionWS);
                color = GR_ApplySilence(color);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 2: depth only (used only if the material is moved into the opaque queue range)
        // -------------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex OceanDepthVert
            #pragma fragment OceanDepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings OceanDepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float2 baseXZ;
                float3 positionWS = GR_OceanDisplacedPositionWS(input.positionOS.xyz, baseXZ);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half OceanDepthFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 3: depth + normals (same caveat as DepthOnly)
        // -------------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex OceanDepthNormalsVert
            #pragma fragment OceanDepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 baseXZ     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings OceanDepthNormalsVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float2 baseXZ;
                float3 positionWS = GR_OceanDisplacedPositionWS(input.positionOS.xyz, baseXZ);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.baseXZ = baseXZ;
                return output;
            }

            half4 OceanDepthNormalsFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 normalWS = GR_SampleWaves(float3(input.baseXZ.x, 0.0, input.baseXZ.y)).normal;
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                half3 packedNormalWS = half3(PackFloat2To888(remappedOctNormalWS));
                return half4(packedNormalWS, 0.0h);
            #else
                return half4(half3(normalWS), 0.0h);
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
