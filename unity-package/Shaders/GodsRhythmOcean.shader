// God's Rhythm - stylized toon ocean with Gerstner waves (shared with C# buoyancy).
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
                half3 normalWS = half3(wave.normal);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                // ---- Depth difference (water thickness along the view ray) ----
                float sceneEye = GR_SceneEyeDepth(SampleSceneDepth(screenUV));
                float depthDiff = sceneEye - input.eyeDepth;
                // Negative = no valid scene depth (e.g. depth texture missing on a non-reversed-Z API): treat as open sea.
                if (depthDiff < 0.0)
                {
                    depthDiff = 1e4;
                }
                half depth01 = (half)saturate(depthDiff / max(_DepthFade, 1e-3));
                // Ease the shallow-to-deep blend so the lagoon colour hugs the coast instead of a hard ring.
                depth01 = depth01 * depth01 * (3.0h - 2.0h * depth01);
                half3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depth01);
                // Broad, slow colour drift on the open sea (painted, never one flat blue).
                float drift = GR_FBM(input.baseXZ * 0.012 + _Time.y * 0.004);
                waterCol *= 0.9h + (half)drift * 0.2h;
                // Light passing through the thin tops of the waves.
                waterCol = lerp(waterCol, _ShallowColor.rgb * 1.05h, (half)(saturate(wave.height01 - 0.55) * 0.55));

                // ---- Main light, banded ----
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord, positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                // Cloud shadows only dim the water gently (as a band they turned into dark "reefs").
                half cloud = lerp(1.0h, GR_CloudShadowAt(positionWS), 0.45h);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half lightAmount = ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half band = GR_Band(lightAmount, _BandThreshold, _BandSoftness);
                half3 lightTint = lerp(_ShadowTint.rgb, mainLight.color, band);

                half3 color = waterCol * lightTint * cloud;
                color += waterCol * SampleSH(normalWS) * _AmbientStrength;

                // ---- Fresnel sky tint ----
                half fresnel = PositivePow(1.0h - saturate(dot(normalWS, viewDirWS)), _FresnelPower) * _HorizonStrength;
                color = lerp(color, _HorizonColor.rgb * lerp(_ShadowTint.rgb, half3(1.0h, 1.0h, 1.0h), band), saturate(fresnel));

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

                // ---- Stepped sun highlight ----
                half3 halfDir = SafeNormalize(float3(mainLight.direction) + float3(viewDirWS));
                half ndh = saturate(dot(normalWS, halfDir));
                half spec = GR_Band(ndh, 1.0h - _SpecSize, _SpecSoftness) * mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                // Break the stepped glint into glitter: on its own the toon highlight forms large, flat
                // white shapes (they read as foam blobs) wherever the waves face the sun's reflection.
                float sparkle = GR_ValueNoise(input.baseXZ * 9.0 + float2(_Time.y * 1.6, -_Time.y * 1.1));
                sparkle *= GR_ValueNoise(input.baseXZ * 3.7 - float2(_Time.y * 0.7, _Time.y * 1.2));
                spec *= (half)smoothstep(0.32, 0.5, sparkle);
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

                float foam = max(shoreFoam, crestFoam) * distFade;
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
