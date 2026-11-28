// God's Rhythm - procedural toon grass blades for GrassField (Graphics.RenderMeshPrimitives).
// Unity 6 / URP 17, Forward and Forward+.
//
// Every blade is one instance of a tiny strip mesh (x = -0.5..0.5 across, y = 0..1 up). Per-blade data
// (root, height, facing, random rank, ground colour, lean) comes from the StructuredBuffer _GR_Blades,
// indexed by _GR_BladeOffset + SV_InstanceID. _GR_BladeOffset and _GR_DensityScale are set per draw
// through a MaterialPropertyBlock, so they are deliberately NOT in UnityPerMaterial.
//
// Globals read: _GR_Wind / _GR_CloudShadow / _GR_Silence (GodsRhythmCommon.hlsl) and _GR_PlayerPos
// (xyz = Asa's feet, w = push radius in metres; w = 0 turns pushing off), set by GrassField.
Shader "GodsRhythm/Grass"
{
    Properties
    {
        [Header(Colour)]
        _TipColor ("Sunlit Tip Colour", Color) = (0.86, 0.93, 0.50, 1)
        _TipBlend ("Tip Towards Tip Colour", Range(0, 1)) = 0.28
        _TipBrightness ("Tip Brightness", Range(0.5, 2)) = 1.22
        _RootDarken ("Root Darkening (fake AO)", Range(0, 1)) = 0.3
        _ColorJitter ("Per-blade Colour Jitter", Range(0, 0.3)) = 0.07
        _PaintStrength ("Painted Variation (match island)", Range(0, 0.5)) = 0.14
        _PaintScale ("Painted Variation Scale (per m)", Float) = 0.05
        _Saturation ("Saturation", Range(0, 2)) = 1

        [Header(Toon Lighting)]
        _ShadeColor ("Shade Tint", Color) = (0.70, 0.70, 0.82, 1)
        _BandThreshold ("Band Threshold", Range(0, 1)) = 0.42
        _BandSoftness ("Band Softness", Range(0.001, 0.5)) = 0.16
        _AmbientStrength ("Ambient (SH) Strength", Range(0, 2)) = 0.22
        _Translucency ("Back-lit Tip Glow", Range(0, 1)) = 0.35
        _NormalUp ("Normal Towards Up (shade like the ground)", Range(0, 1)) = 0.72

        [Header(Shading Style (match GodsRhythm Toon))]
        _ShadingStyle ("Shading Style (0 = banded toon, 1 = soft realistic)", Range(0, 1)) = 0
        _Wrap ("Soft: Wrap Lighting", Range(0, 1)) = 0.5
        _ShadowSoftness ("Soft: Shadow Edge (0 = crisp, 1 = full PCF)", Range(0, 1)) = 0.6
        _SoftAmbient ("Soft: Ambient Strength", Range(0, 2)) = 1
        _GroundBounceColor ("Soft: Ground Bounce Tint", Color) = (1, 0.86, 0.68, 1)
        _AOStrength ("Soft: SSAO Strength", Range(0, 1)) = 1
        _Smoothness ("Soft: Blade Sheen Smoothness", Range(0, 1)) = 0.35
        _Specular ("Soft: Blade Sheen Strength (x 4% F0)", Range(0, 2)) = 0.8

        [Header(Shape)]
        _BladeWidth ("Blade Width (m)", Range(0.01, 0.2)) = 0.055

        [Header(Wind)]
        _WindBend ("Wind Bend (fraction of height)", Range(0, 1.5)) = 0.38
        _WindSpeed ("Flutter Speed", Range(0.1, 8)) = 2.6
        _GustScale ("Gust Wave Frequency (per m)", Range(0.01, 1)) = 0.13
        _GustSpeed ("Gust Wave Speed", Range(0, 6)) = 0.95
        _GustStrength ("Gust Strength", Range(0, 2)) = 0.75
        _GustSheen ("Gust Sheen (tips brighten in gusts)", Range(0, 1)) = 0.3

        [Header(Player)]
        _PushStrength ("Push Bend Away From Asa", Range(0, 2)) = 1.15

        [Header(Distance (GrassField copies its own values here))]
        _FullDensityDistance ("Full Density Distance (m)", Float) = 12
        _FadeEndDistance ("Fade End Distance (m)", Float) = 55
        _FarDensity ("Density At Fade End", Range(0, 1)) = 0.1
        _FarWidening ("Blade Widening At Distance", Range(1, 4)) = 1.9
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "GodsRhythmCommon.hlsl"

        #ifndef USE_FORWARD_PLUS
            #define USE_FORWARD_PLUS 0
        #endif
        #ifndef USE_CLUSTER_LIGHT_LOOP
            #define USE_CLUSTER_LIGHT_LOOP 0
        #endif

        // Every material property, identical in every pass (SRP Batcher layout rule).
        CBUFFER_START(UnityPerMaterial)
            half4  _TipColor;
            half   _TipBlend;
            half   _TipBrightness;
            half   _RootDarken;
            half   _ColorJitter;
            half   _PaintStrength;
            float  _PaintScale;
            half   _Saturation;
            half4  _ShadeColor;
            half   _BandThreshold;
            half   _BandSoftness;
            half   _AmbientStrength;
            half   _Translucency;
            half   _NormalUp;
            half   _ShadingStyle;
            half   _Wrap;
            half   _ShadowSoftness;
            half   _SoftAmbient;
            half4  _GroundBounceColor;
            half   _AOStrength;
            half   _Smoothness;
            half   _Specular;
            float  _BladeWidth;
            float  _WindBend;
            float  _WindSpeed;
            float  _GustScale;
            float  _GustSpeed;
            float  _GustStrength;
            half   _GustSheen;
            float  _PushStrength;
            float  _FullDensityDistance;
            float  _FadeEndDistance;
            float  _FarDensity;
            float  _FarWidening;
        CBUFFER_END

        // Must match GrassField.Blade (32 bytes).
        struct GRBlade
        {
            float3 position; // root, world space
            float  height;   // metres
            float  facing;   // radians
            float  rank;     // 0..1, random order within its chunk (drawn first = lowest rank)
            uint   color;    // ground colour at the root, RGBA8 (raw vertex-colour values, like the island)
            float  lean;     // resting lean, fraction of height
        };

        StructuredBuffer<GRBlade> _GR_Blades;
        float _GR_BladeOffset;   // per draw (MaterialPropertyBlock)
        float _GR_DensityScale;  // per draw: < 1 when the visible-blade cap thins everything
        float4 _GR_PlayerPos;    // global

        // Fraction of blades kept at a distance (same curve as GrassField.DensityAt on the CPU).
        float GR_GrassDensityAt(float dist)
        {
            float x = saturate((dist - _FullDensityDistance) / max(_FadeEndDistance - _FullDensityDistance, 0.01));
            float e = 1.0 - (1.0 - x) * (1.0 - x); // thins quickly past the near field, then levels off
            return lerp(1.0, _FarDensity, e);
        }

        half3 GR_UnpackBladeColor(uint c)
        {
            return half3((half)(c & 255u), (half)((c >> 8) & 255u), (half)((c >> 16) & 255u)) * (1.0h / 255.0h);
        }

        struct GRGrassVertex
        {
            float3 positionWS;
            float3 normalWS;
            float  t;        // 0 at the root, 1 at the tip
            half3  albedo;
            half   sheen;    // 0..1, how much a gust is passing over this blade
        };

        GRGrassVertex GR_GrassVertex(float3 positionOS, uint instanceID)
        {
            GRGrassVertex o = (GRGrassVertex)0;
            GRBlade b = _GR_Blades[(uint)_GR_BladeOffset + instanceID];
            float3 root = b.position;
            float dist = distance(root, GetCameraPositionWS());

            // ---- Distance LOD: blades whose rank is above the density at their distance shrink into the
            // ground (a smooth grow/shrink band instead of popping); everything fades out at the far end.
            float dens = GR_GrassDensityAt(dist) * _GR_DensityScale;
            float band = max(0.06 * dens, 0.004);
            float keep = saturate((dens - b.rank) / band);
            keep *= 1.0 - smoothstep(_FadeEndDistance - 8.0, _FadeEndDistance, dist);
            keep = keep * keep * (3.0 - 2.0 * keep);

            float far01 = saturate((dist - _FullDensityDistance) / max(_FadeEndDistance - _FullDensityDistance, 0.01));
            float h = b.height * keep;
            // Thinned-out far grass gets wider blades so the meadow keeps its coverage.
            float width = _BladeWidth * lerp(1.0, _FarWidening, far01) * keep * (0.8 + 0.4 * frac(b.rank * 97.13));

            float t = saturate(positionOS.y);
            float2 facing = float2(sin(b.facing), cos(b.facing));
            float3 side = float3(facing.y, 0.0, -facing.x);

            // ---- Wind: the island-wide slow gust (same as the trees), rolling gust waves, and flutter.
            float2 wv = GR_WindVector();
            float ws = GR_WindStrength();
            float wt = GR_WindTime();
            float2 dir = wv / max(length(wv), 1e-4);
            float2 perp = float2(-dir.y, dir.x);
            float slowGust = 0.55 + 0.45 * sin(wt * 0.6 - dot(root.xz, dir) * 0.05);
            float along = dot(root.xz, dir) + sin(dot(root.xz, perp) * 0.045) * 6.0; // wavy wave fronts
            float wave = 0.5 + 0.5 * sin(along * _GustScale - wt * _GustSpeed);
            wave = wave * wave * wave;
            float gust = (0.35 + _GustStrength * wave) * slowGust;
            float phase = wt * _WindSpeed + b.facing * 3.1 + dot(root.xz, float2(0.71, 0.43));
            float flutter = sin(phase) * 0.6 + sin(phase * 2.3 + 1.7) * 0.4;
            float2 bend = dir * (_WindBend * ws * gust) + (perp * 0.10 + dir * 0.06) * (flutter * ws);
            bend += facing * b.lean;

            // ---- Bend away from Asa.
            if (_GR_PlayerPos.w > 0.001)
            {
                float2 d = root.xz - _GR_PlayerPos.xz;
                float dl = length(d);
                float k = saturate(1.0 - dl / _GR_PlayerPos.w);
                k = k * k * (3.0 - 2.0 * k);
                k *= 1.0 - smoothstep(1.0, 2.0, abs(root.y - _GR_PlayerPos.y + 0.3));
                bend += (d / max(dl, 1e-3)) * (k * _PushStrength);
            }
            float bl = length(bend);
            bend *= min(1.0, 1.4 / max(bl, 1e-4));
            bl = min(bl, 1.4);
            float flatten = saturate(bl * bl * 0.45);
            float up = h * (1.0 - flatten * 0.7); // a strongly bent blade also lies lower

            // Quadratic curve: the root stays put, the tip carries the whole bend.
            float3 offset = float3(bend.x * h * t * t, up * t, bend.y * h * t * t);
            o.positionWS = root + side * (positionOS.x * width * (1.0 - 0.75 * t)) + offset;

            float3 tangent = normalize(float3(bend.x * h * 2.0 * t, max(up, 1e-4), bend.y * h * 2.0 * t));
            float3 bladeN = normalize(cross(side, tangent));
            o.normalWS = normalize(lerp(bladeN, float3(0.0, 1.0, 0.0), _NormalUp));
            o.t = t;
            o.sheen = (half)saturate(wave * slowGust * ws);

            // ---- Colour: island ground colour at the root, lighter sunlit tip (dead code in depth passes).
            half3 rootCol = GR_UnpackBladeColor(b.color);
            half jitter = (half)(GR_Hash12(root.xz * 13.7) - 0.5) * 2.0h;
            rootCol *= 1.0h + jitter * _ColorJitter;
            if (_PaintStrength > 0.001h)
            {
                half paint = GR_PaintVariation(root, _PaintScale);
                rootCol *= 1.0h + paint * _PaintStrength * half3(1.0h, 0.92h, 0.78h);
            }
            half3 tipCol = lerp(rootCol * _TipBrightness, _TipColor.rgb, _TipBlend);
            tipCol += o.sheen * _GustSheen * half3(0.22h, 0.22h, 0.12h);
            half tt = (half)smoothstep(0.05, 1.0, t);
            half ao = lerp(1.0h - _RootDarken, 1.0h, (half)saturate(t * 2.2));
            o.albedo = max(lerp(rootCol, tipCol, tt) * ao, 0.0h);
            return o;
        }
        ENDHLSL

        // -------------------------------------------------------------------
        // Pass 1: lit toon blades
        // -------------------------------------------------------------------
        Pass
        {
            Name "ForwardGrass"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassVert
            #pragma fragment GrassFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                uint   instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half3  albedo     : TEXCOORD2;
                half4  extra      : TEXCOORD3; // x = t, y = sheen, z = cloud shadow
                half3  ambient    : TEXCOORD4;
                float  fogFactor  : TEXCOORD5;
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3  vertexLight : TEXCOORD6;
            #endif
            };

            float4 GR_GrassShadowCoord(float3 positionWS, float4 positionCS)
            {
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
                return float4(GetNormalizedScreenSpaceUV(positionCS), 0.0, 1.0);
            #else
                return TransformWorldToShadowCoord(positionWS);
            #endif
            }

            half3 GR_GrassAdditionalLight(Light light, half3 albedo, half3 normalWS)
            {
                half style = saturate(_ShadingStyle);
                half ndlRaw = dot(normalWS, light.direction);
                half band = GR_Band(saturate(ndlRaw) * light.shadowAttenuation, _BandThreshold, _BandSoftness);
                half atten = min(floor(light.distanceAttenuation * 4.0h + 0.5h) * 0.25h, 2.0h);
                half3 toon = light.color * (atten * band) * albedo;
                half3 soft = light.color * (light.distanceAttenuation * GR_WrapDiffuse(ndlRaw, _Wrap)
                    * GR_SoftShadow(light.shadowAttenuation, _ShadowSoftness)) * albedo;
                return lerp(toon, soft, style);
            }

            Varyings GrassVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                GRGrassVertex g = GR_GrassVertex(input.positionOS.xyz, input.instanceID);
                output.positionCS = TransformWorldToHClip(g.positionWS);
                output.positionWS = g.positionWS;
                output.normalWS = (half3)g.normalWS;
                output.albedo = g.albedo;
                // Cloud shadows and ambient vary slowly: per vertex is plenty.
                output.extra = half4((half)g.t, g.sheen, GR_CloudShadowAt(g.positionWS), 0.0h);
                // Toon: plain SH. Soft: sky / ground hemisphere + SH (GodsRhythmCommon), like the island.
                half3 shAmb = SampleSH(half3(g.normalWS));
                output.ambient = _ShadingStyle > 0.001h
                    ? lerp(shAmb, GR_HemiAmbient(half3(g.normalWS), _GroundBounceColor.rgb), saturate(_ShadingStyle))
                    : shAmb;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3 vLight = half3(0.0h, 0.0h, 0.0h);
                uint vCount = GetAdditionalLightsCount();
                for (uint vi = 0u; vi < vCount; ++vi)
                {
                    Light vl = GetAdditionalLight(vi, g.positionWS);
                    half vndl = saturate(dot(half3(g.normalWS), vl.direction));
                    half vsoft = GR_WrapDiffuse(dot(half3(g.normalWS), vl.direction), _Wrap);
                    vLight += vl.color * (vl.distanceAttenuation * lerp(GR_Band(vndl, _BandThreshold, _BandSoftness), vsoft, saturate(_ShadingStyle)));
                }
                output.vertexLight = vLight;
            #endif
                return output;
            }

            half4 GrassFrag(Varyings input) : SV_Target
            {
                float3 positionWS = input.positionWS;
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);
                half3 albedo = input.albedo;
                half t = input.extra.x;

                // InputData is required by the Forward+ LIGHT_LOOP_BEGIN macro (name must be inputData).
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = GR_GrassShadowCoord(positionWS, input.positionCS);
                inputData.fogCoord = input.fogFactor;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                Light mainLight = GetMainLight(inputData.shadowCoord, positionWS, shadowMask);
                half shadow = mainLight.shadowAttenuation * input.extra.z;

                half style = saturate(_ShadingStyle);
                half3 color = half3(0.0h, 0.0h, 0.0h);

                // ---- Main light, style 0: banded diffuse, like the island under it.
                if (style < 0.999h)
                {
                    half ndl = saturate(dot(normalWS, mainLight.direction));
                    half lightAmount = ndl * shadow * mainLight.distanceAttenuation;
                    half litBand = GR_Band(lightAmount, _BandThreshold, _BandSoftness);
                    half3 toon = lerp(albedo * _ShadeColor.rgb, albedo * mainLight.color, litBand);
                    toon += albedo * input.ambient * _AmbientStrength;
                    color += toon * (1.0h - style);
                }

                // ---- Main light, style 1: wrapped diffuse, soft shadow edge, blade sheen, hemispheric ambient + SSAO.
                if (style > 0.001h)
                {
                    half directAO = 1.0h;
                    half indirectAO = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                    directAO = lerp(1.0h, aoFactor.directAmbientOcclusion, _AOStrength);
                    indirectAO = lerp(1.0h, aoFactor.indirectAmbientOcclusion, _AOStrength);
                #endif
                    half softShadow = GR_SoftShadow(mainLight.shadowAttenuation, _ShadowSoftness) * input.extra.z;
                    half3 radiance = mainLight.color * mainLight.distanceAttenuation;
                    half ndlRaw = dot(normalWS, mainLight.direction);
                    half3 soft = albedo * radiance * (GR_WrapDiffuse(ndlRaw, _Wrap) * softShadow * directAO);
                    soft += radiance * (GR_GGXSpecular(normalWS, mainLight.direction, viewDirWS, _Smoothness, 0.04h * _Specular)
                        * softShadow * directAO * t);
                    soft += albedo * input.ambient * (_SoftAmbient * indirectAO);
                    color += soft * style;
                }

                // ---- Sun shining through the tips when looking towards it (both styles).
                half back = (half)pow(saturate(dot(-viewDirWS, mainLight.direction)), 4.0);
                color += albedo * mainLight.color * (back * t * _Translucency * shadow * 0.6h);

                // ---- Additional lights (lanterns at night).
            #if defined(_ADDITIONAL_LIGHTS) || USE_FORWARD_PLUS || USE_CLUSTER_LIGHT_LOOP
                uint pixelLightCount = GetAdditionalLightsCount();
                #if (USE_FORWARD_PLUS || USE_CLUSTER_LIGHT_LOOP) && defined(URP_FP_DIRECTIONAL_LIGHTS_COUNT)
                for (uint dirIndex = 0u; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                {
                    Light dirLight = GetAdditionalLight(dirIndex, positionWS, shadowMask);
                    color += GR_GrassAdditionalLight(dirLight, albedo, normalWS);
                }
                #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, positionWS, shadowMask);
                    color += GR_GrassAdditionalLight(addLight, albedo, normalWS);
                LIGHT_LOOP_END
            #endif
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                color += albedo * input.vertexLight;
            #endif

                color = GR_MixFog(color, inputData.fogCoord, positionWS);
                color = GR_ApplySaturation(color, _Saturation);
                color = GR_ApplySilence(color);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 2: shadow caster (only used when GrassField.castShadows is on)
        // -------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassShadowVert
            #pragma fragment GrassShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                uint   instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings GrassShadowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                GRGrassVertex g = GR_GrassVertex(input.positionOS.xyz, input.instanceID);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - g.positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(g.positionWS, g.normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 GrassShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 3: depth only (depth prepass / depth priming needs identical positions)
        // -------------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassDepthVert
            #pragma fragment GrassDepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                uint   instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings GrassDepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                GRGrassVertex g = GR_GrassVertex(input.positionOS.xyz, input.instanceID);
                output.positionCS = TransformWorldToHClip(g.positionWS);
                return output;
            }

            half GrassDepthFrag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 4: depth + normals (SSAO, camera normals texture)
        // -------------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassDepthNormalsVert
            #pragma fragment GrassDepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes
            {
                float4 positionOS : POSITION;
                uint   instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings GrassDepthNormalsVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                GRGrassVertex g = GR_GrassVertex(input.positionOS.xyz, input.instanceID);
                output.positionCS = TransformWorldToHClip(g.positionWS);
                output.normalWS = g.normalWS;
                return output;
            }

            half4 GrassDepthNormalsFrag(Varyings input) : SV_Target
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 normalWS = normalize(input.normalWS);
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                half3 packedNormalWS = half3(PackFloat2To888(remappedOctNormalWS));
                return half4(packedNormalWS, 0.0h);
            #else
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                return half4(half3(normalWS), 0.0h);
            #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
