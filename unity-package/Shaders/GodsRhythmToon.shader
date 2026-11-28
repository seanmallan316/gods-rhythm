// God's Rhythm - cel-shaded storybook surface shader with inverted-hull outline.
// Unity 6 / URP 17, Forward and Forward+. SRP-Batcher compatible.
Shader "GodsRhythm/Toon"
{
    Properties
    {
        [Header(Base)]
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Colour (lit band)", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Colour (shadowed band)", Color) = (0.55, 0.58, 0.82, 1)
        _BandThreshold ("Band Threshold", Range(0, 1)) = 0.5
        _BandSoftness ("Band Softness", Range(0.001, 0.5)) = 0.03
        _AmbientStrength ("Ambient (SH) Strength", Range(0, 2)) = 0.4
        [ToggleUI] _UseVertexColor ("Use Vertex Colour (tints base + shade)", Float) = 0
        _PaintStrength ("Painted Variation Strength", Range(0, 0.5)) = 0
        _PaintScale ("Painted Variation Scale (per m)", Float) = 0.15

        [Header(Nature)]
        _WindAmount ("Wind Sway (m, scaled by vertex alpha)", Range(0, 1)) = 0
        _WindSpeed ("Wind Sway Speed", Range(0.1, 6)) = 1.8
        [ToggleUI] _Caustics ("Caustics Below Sea Level", Float) = 0

        [Header(Optional Mid Band)]
        [ToggleUI] _UseSecondBand ("Use Second Band", Float) = 0
        _SecondBandThreshold ("Second Band Threshold", Range(0, 1)) = 0.2
        _SecondBandColor ("Second Band Colour", Color) = (0.8, 0.78, 0.9, 1)

        [Header(Stepped Specular)]
        _SpecColor ("Specular Colour", Color) = (1, 1, 1, 1)
        _SpecSize ("Specular Size", Range(0, 1)) = 0.03
        _SpecSoftness ("Specular Softness", Range(0.001, 0.2)) = 0.01

        [Header(Rim (lit side only))]
        _RimColor ("Rim Colour", Color) = (1, 0.97, 0.9, 1)
        _RimPower ("Rim Power", Range(0.5, 16)) = 4
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.35
        _SkyRim ("Sky Rim on Shade Side", Range(0, 1)) = 0
        _Strokes ("Brush Strokes on Flat Ground", Range(0, 0.5)) = 0

        [Header(Realistic Rock (world space))]
        _Strata ("Rock Layer Strength", Range(0, 1)) = 0
        _StrataHeight ("Strata Band Height (m)", Range(0.1, 8)) = 1.6
        _StrataWarp ("Strata Warp", Range(0, 3)) = 0.8
        _StrataColorA ("Strata Tone A (light)", Color) = (1, 0.96, 0.88, 1)
        _StrataColorB ("Strata Tone B (dark)", Color) = (0.62, 0.6, 0.64, 1)
        _CrackStrength ("Crevice Strength", Range(0, 1)) = 0.6
        _CrackScale ("Crevice Scale (cells per m)", Range(0.02, 4)) = 0.3
        _CavityStrength ("Cavity / Overhang / Wet-line Darkening", Range(0, 1)) = 0.5
        _MossColor ("Moss Colour", Color) = (0.34, 0.52, 0.2, 1)
        _MossAmount ("Moss Amount (0 = off)", Range(0, 1)) = 0
        _MossThreshold ("Moss Threshold (normal.y)", Range(0, 1)) = 0.6

        [Header(Emission)]
        _EmissionMap ("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Colour", Color) = (0, 0, 0, 1)

        [Header(Shading Style)]
        _ShadingStyle ("Shading Style (0 = banded toon, 1 = soft realistic; blends between)", Range(0, 1)) = 0
        _Wrap ("Soft: Wrap Lighting (0 = Lambert, 1 = half-Lambert squared)", Range(0, 1)) = 0.5
        _TerminatorColor ("Soft: Terminator / Penumbra Warmth Colour", Color) = (1, 0.55, 0.38, 1)
        _TerminatorStrength ("Soft: Terminator Warmth", Range(0, 1)) = 0.25
        _ShadowSoftness ("Soft: Shadow Edge (0 = crisp, 1 = full PCF penumbra)", Range(0, 1)) = 0.6
        _SoftAmbient ("Soft: Ambient (sky / ground + SH) Strength", Range(0, 2)) = 1
        _GroundBounceColor ("Soft: Ground Bounce Tint", Color) = (1, 0.86, 0.68, 1)
        _AOStrength ("Soft: SSAO Strength", Range(0, 1)) = 1
        _CavityAO ("Soft: Procedural Cavity AO (creases, undersides)", Range(0, 1)) = 0.35
        _Smoothness ("Soft: Smoothness (GGX)", Range(0, 1)) = 0.25
        _Specular ("Soft: Specular Strength (x 4% F0)", Range(0, 2)) = 1
        _FresnelSky ("Soft: Fresnel Sky Reflection", Range(0, 1)) = 0.35
        _Translucency ("Soft: Translucency (back-lit leaves)", Range(0, 1)) = 0
        _TranslucencyColor ("Soft: Translucency Colour", Color) = (1, 0.9, 0.45, 1)
        _SoftRim ("Soft: Rim Strength (uses Rim Colour / Power)", Range(0, 1)) = 0.15

        [Header(Grading)]
        _Saturation ("Saturation", Range(0, 2)) = 1

        [Header(Outline)]
        [ToggleUI] _OutlineEnabled ("Outline Enabled", Float) = 1
        _OutlineColor ("Outline Colour", Color) = (0.12, 0.09, 0.11, 1)
        _OutlineWidth ("Outline Width (px at 1080p)", Range(0, 10)) = 1.5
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

        // Some URP 17.x versions define these as 0/1, newer ones renamed Forward+ to the
        // "cluster light loop". Give both a defined value so #if is always well-formed.
        #ifndef USE_FORWARD_PLUS
            #define USE_FORWARD_PLUS 0
        #endif
        #ifndef USE_CLUSTER_LIGHT_LOOP
            #define USE_CLUSTER_LIGHT_LOOP 0
        #endif

        TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);    SAMPLER(sampler_EmissionMap);

        // Every material property, identical in every pass (SRP Batcher requirement).
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _EmissionMap_ST;
            half4  _BaseColor;
            half4  _ShadeColor;
            half   _BandThreshold;
            half   _BandSoftness;
            half   _AmbientStrength;
            half   _UseVertexColor;
            half   _PaintStrength;
            float  _PaintScale;
            half   _WindAmount;
            float  _WindSpeed;
            half   _Caustics;
            half   _UseSecondBand;
            half   _SecondBandThreshold;
            half4  _SecondBandColor;
            half4  _SpecColor;
            half   _SpecSize;
            half   _SpecSoftness;
            half4  _RimColor;
            half   _RimPower;
            half   _RimStrength;
            half   _SkyRim;
            half   _Strokes;
            half   _Strata;
            float  _StrataHeight;
            half   _StrataWarp;
            half4  _StrataColorA;
            half4  _StrataColorB;
            half   _CrackStrength;
            float  _CrackScale;
            half   _CavityStrength;
            half4  _MossColor;
            half   _MossAmount;
            half   _MossThreshold;
            half4  _EmissionColor;
            half   _ShadingStyle;
            half   _Wrap;
            half4  _TerminatorColor;
            half   _TerminatorStrength;
            half   _ShadowSoftness;
            half   _SoftAmbient;
            half4  _GroundBounceColor;
            half   _AOStrength;
            half   _CavityAO;
            half   _Smoothness;
            half   _Specular;
            half   _FresnelSky;
            half   _Translucency;
            half4  _TranslucencyColor;
            half   _SoftRim;
            half   _Saturation;
            half   _OutlineEnabled;
            half4  _OutlineColor;
            float  _OutlineWidth;
        CBUFFER_END

        // World position after wind sway. Every pass uses it, so outlines, shadows and depth move with the leaves.
        float3 GR_ToonPositionWS(float3 positionOS, half sway)
        {
            return GR_ApplyWind(TransformObjectToWorld(positionOS), sway, _WindAmount, _WindSpeed);
        }
        ENDHLSL

        // -------------------------------------------------------------------
        // Pass 1: lit toon surface
        // -------------------------------------------------------------------
        Pass
        {
            Name "ForwardToon"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ToonVert
            #pragma fragment ToonFrag

            // URP lighting keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR; // Unity supplies white when the mesh has no vertex colours
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                half4  vertexColor  : COLOR;
                float2 uv           : TEXCOORD0;
                float3 positionWS   : TEXCOORD1;
                float3 normalWS     : TEXCOORD2;
                float  fogFactor    : TEXCOORD3;
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3  vertexLight  : TEXCOORD4;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 GR_ShadowCoord(float3 positionWS, float4 positionCS)
            {
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
                // Screen-space shadow texture is sampled with xy / w.
                return float4(GetNormalizedScreenSpaceUV(positionCS), 0.0, 1.0);
            #else
                return TransformWorldToShadowCoord(positionWS);
            #endif
            }

            // Banded contribution of one light (diffuse + stepped Blinn-Phong highlight).
            half3 GR_ToonAdditionalLight(Light light, half3 albedo, half3 normalWS, half3 viewDirWS)
            {
                half ndl = saturate(dot(normalWS, light.direction));
                half band = GR_Band(ndl * light.shadowAttenuation, _BandThreshold, _BandSoftness);
                // Quantise distance attenuation into rings (it can exceed 1 near the light).
                half atten = min(floor(light.distanceAttenuation * 4.0h + 0.5h) * 0.25h, 2.0h);
                half3 halfDir = SafeNormalize(float3(light.direction) + float3(viewDirWS));
                half ndh = saturate(dot(normalWS, halfDir));
                half spec = GR_Band(ndh, 1.0h - _SpecSize, _SpecSoftness) * band;
                return light.color * atten * (albedo * band + _SpecColor.rgb * spec);
            }

            // Soft contribution of one additional light: wrapped diffuse, smooth fall-off, GGX highlight.
            half3 GR_SoftAdditionalLight(Light light, half3 albedo, half3 normalWS, half3 viewDirWS)
            {
                half ndl = dot(normalWS, light.direction);
                half shadow = GR_SoftShadow(light.shadowAttenuation, _ShadowSoftness);
                half3 radiance = light.color * (light.distanceAttenuation * shadow);
                half3 c = albedo * radiance * GR_WrapDiffuse(ndl, _Wrap);
                c += radiance * GR_GGXSpecular(normalWS, light.direction, viewDirWS, _Smoothness, 0.04h * _Specular);
                return c;
            }

            // Additional light in the material's shading style (0 = toon, 1 = soft, blends in between).
            half3 GR_StyledAdditionalLight(Light light, half3 albedo, half3 normalWS, half3 viewDirWS, half style)
            {
                half3 toon = half3(0.0h, 0.0h, 0.0h);
                half3 soft = half3(0.0h, 0.0h, 0.0h);
                if (style < 0.999h) toon = GR_ToonAdditionalLight(light, albedo, normalWS, viewDirWS);
                if (style > 0.001h) soft = GR_SoftAdditionalLight(light, albedo, normalWS, viewDirWS);
                return lerp(toon, soft, style);
            }

            Varyings ToonVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = (VertexPositionInputs)0;
                posInputs.positionWS = GR_ToonPositionWS(input.positionOS.xyz, input.color.a);
                posInputs.positionCS = TransformWorldToHClip(posInputs.positionWS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.vertexColor = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);

            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3 vLight = half3(0.0h, 0.0h, 0.0h);
                uint vCount = GetAdditionalLightsCount();
                for (uint vi = 0u; vi < vCount; ++vi)
                {
                    Light vl = GetAdditionalLight(vi, posInputs.positionWS);
                    half vndlRaw = dot(half3(normInputs.normalWS), vl.direction);
                    half vband = GR_Band(saturate(vndlRaw), _BandThreshold, _BandSoftness);
                    half vsoft = GR_WrapDiffuse(vndlRaw, _Wrap);
                    vLight += vl.color * (vl.distanceAttenuation * lerp(vband, vsoft, saturate(_ShadingStyle)));
                }
                output.vertexLight = vLight;
            #endif
                return output;
            }

            half4 ToonFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                // Optional vertex-colour tint (procedural island grass/sand/rock bands).
                half3 vertexTint = lerp(half3(1.0h, 1.0h, 1.0h), input.vertexColor.rgb, saturate(_UseVertexColor));
                float3 positionWS = input.positionWS;
                // Painted value variation (world space, so it never stretches or tiles visibly).
                if (_PaintStrength > 0.001h)
                {
                    half paint = GR_PaintVariation(positionWS, _PaintScale);
                    // Slightly warmer where lighter, cooler where darker, like layered paint.
                    vertexTint *= 1.0h + paint * _PaintStrength * half3(1.0h, 0.92h, 0.78h);
                }
                half3 normalWS = half3(NormalizeNormalPerPixel(input.normalWS));
                // Screen-space derivatives for the soft style's cavity term (taken here, outside any branch).
                float3 cavDpdx = ddx(positionWS);
                float3 cavDpdy = ddy(positionWS);
                float3 cavDndx = ddx(input.normalWS);
                float3 cavDndy = ddy(input.normalWS);
                // Painterly brush strokes on flat ground: long streaks laid in one direction, like grass painted
                // with a broad brush. Fades out on slopes and with distance (where it would just shimmer).
                if (_Strokes > 0.001h)
                {
                    float2 q = float2(positionWS.x * 0.83 + positionWS.z * 0.56, -positionWS.x * 0.56 + positionWS.z * 0.83);
                    half stroke = (half)(GR_ValueNoise(float2(q.x * 0.55, q.y * 4.5)) * 0.65 + GR_ValueNoise(float2(q.x * 1.3, q.y * 11.0)) * 0.35);
                    half flat = (half)smoothstep(0.75, 0.95, normalWS.y);
                    half near = (half)(1.0 - saturate(distance(positionWS, GetCameraPositionWS()) / 70.0));
                    vertexTint *= 1.0h + (stroke - 0.5h) * 2.0h * _Strokes * flat * near;
                }
                half3 albedo = baseTex.rgb * _BaseColor.rgb * vertexTint;
                // Shade-band surface colour. The optional rock layer below edits it together with the albedo.
                half3 shadeAlbedo = baseTex.rgb * _ShadeColor.rgb * vertexTint;

                // ---- Optional realistic rock: strata, crevices, cavities (tints the surface before lighting) ----
                if (_Strata > 0.001h)
                {
                    // Size of one screen pixel in metres at this point (analytic, so no derivatives in the branch),
                    // grown at grazing angles. Used to fade fine detail with distance instead of letting it shimmer.
                    float pixelWS = distance(positionWS, GetCameraPositionWS()) * 2.0
                        / (max(abs(UNITY_MATRIX_P._m11), 1e-4) * max(_ScreenParams.y, 1.0));
                    pixelWS /= max(abs(dot((float3)normalWS, (float3)GetWorldSpaceNormalizeViewDir(positionWS))), 0.3);
                    half3 rockTone = GR_RockTone(positionWS, normalWS, pixelWS, _StrataHeight, _StrataWarp,
                        _StrataColorA.rgb, _StrataColorB.rgb, _CrackStrength, _CrackScale, _CavityStrength);
                    rockTone = lerp(half3(1.0h, 1.0h, 1.0h), rockTone, _Strata);
                    albedo *= rockTone;
                    shadeAlbedo *= rockTone;
                }
                // ---- Optional moss / grass on upward-facing surfaces ----
                if (_MossAmount > 0.001h)
                {
                    half3 mossCol = _MossColor.rgb;
                    half moss = GR_MossMask(positionWS, normalWS, _MossAmount, _MossThreshold, mossCol);
                    albedo = lerp(albedo, baseTex.rgb * mossCol, moss);
                    shadeAlbedo = lerp(shadeAlbedo, baseTex.rgb * mossCol * _ShadeColor.rgb, moss);
                }

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);

                // InputData is required by the Forward+ LIGHT_LOOP_BEGIN macro (name must be inputData).
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = GR_ShadowCoord(positionWS, input.positionCS);
                inputData.fogCoord = input.fogFactor;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                Light mainLight = GetMainLight(inputData.shadowCoord, positionWS, shadowMask);

                half directAO = 1.0h;
                half indirectAO = 1.0h;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                directAO = aoFactor.directAmbientOcclusion;
                indirectAO = aoFactor.indirectAmbientOcclusion;
            #endif

                // Drifting cloud shadows dim the sun in both styles.
                mainLight.shadowAttenuation *= GR_CloudShadowAt(positionWS);
                half style = saturate(_ShadingStyle);
                half3 color = half3(0.0h, 0.0h, 0.0h);

                // ===== Style 0: banded toon (the original look, unchanged) =====
                if (style < 0.999h)
                {
                    half ndl = saturate(dot(normalWS, mainLight.direction));
                    half lightAmount = ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation * directAO;

                    half3 shadeCol = shadeAlbedo;
                    half3 litCol = albedo * mainLight.color;
                    half litBand = GR_Band(lightAmount, _BandThreshold, _BandSoftness);
                    half3 toon;
                    if (_UseSecondBand > 0.5h)
                    {
                        // shade below the lower threshold, mid band between, lit above the higher one
                        half lo = min(_BandThreshold, _SecondBandThreshold);
                        half hi = max(_BandThreshold, _SecondBandThreshold);
                        half bandLo = GR_Band(lightAmount, lo, _BandSoftness);
                        litBand = GR_Band(lightAmount, hi, _BandSoftness);
                        half3 midCol = albedo * _SecondBandColor.rgb * mainLight.color;
                        toon = lerp(lerp(shadeCol, midCol, bandLo), litCol, litBand);
                    }
                    else
                    {
                        toon = lerp(shadeCol, litCol, litBand);
                    }

                    // ---- Stepped Blinn-Phong highlight (lit band only) ----
                    half3 halfDir = SafeNormalize(float3(mainLight.direction) + float3(viewDirWS));
                    half ndh = saturate(dot(normalWS, halfDir));
                    half specMask = GR_Band(ndh, 1.0h - _SpecSize, _SpecSoftness) * litBand;
                    toon += _SpecColor.rgb * mainLight.color * specMask;

                    // ---- Rim light, lit side only ----
                    half fresnel = 1.0h - saturate(dot(normalWS, viewDirWS));
                    half rim = GR_Band(PositivePow(fresnel, _RimPower), 0.5h, 0.05h) * _RimStrength * litBand;
                    toon += _RimColor.rgb * mainLight.color * rim;
                    // Sky fill on the shade side: a cool rim of skylight keeps dark sides from going flat.
                    half skyRim = GR_Band(PositivePow(fresnel, 3.0h), 0.45h, 0.08h) * _SkyRim * (1.0h - litBand);
                    toon += albedo * SampleSH(half3(0.0h, 1.0h, 0.0h)) * skyRim;

                    // ---- Ambient (spherical harmonics) ----
                    toon += albedo * SampleSH(normalWS) * (_AmbientStrength * indirectAO);
                    color += toon * (1.0h - style);
                }

                // ===== Style 1: soft, semi-realistic (wrapped diffuse, GGX, hemispheric ambient, AO) =====
                if (style > 0.001h)
                {
                    half ndlRaw = dot(normalWS, mainLight.direction);
                    half ndv = saturate(dot(normalWS, viewDirWS));
                    half aoDirect = lerp(1.0h, directAO, _AOStrength);
                    half cavity = 1.0h - _CavityAO * GR_CavityOcclusion(cavDpdx, cavDpdy, cavDndx, cavDndy, normalWS,
                        distance(positionWS, GetCameraPositionWS()));
                    half aoIndirect = lerp(1.0h, indirectAO, _AOStrength) * cavity;
                    half shadow = GR_SoftShadow(mainLight.shadowAttenuation, _ShadowSoftness);
                    half3 radiance = mainLight.color * mainLight.distanceAttenuation;
                    half f0 = 0.04h * _Specular;

                    // ---- Direct sun: wrapped diffuse with a warm terminator, soft-edged shadows ----
                    half3 tint = GR_TerminatorTint(ndlRaw, _Wrap, shadow, _TerminatorColor.rgb, _TerminatorStrength);
                    half3 soft = albedo * radiance * (GR_WrapDiffuse(ndlRaw, _Wrap) * shadow * aoDirect) * tint;
                    // ---- Soft GGX highlight ----
                    soft += radiance * (GR_GGXSpecular(normalWS, mainLight.direction, viewDirWS, _Smoothness, f0) * shadow * aoDirect);

                    // ---- Translucency: sun glowing through thin leaves when they are back-lit ----
                    if (_Translucency > 0.001h)
                    {
                        float3 scatterDir = -(float3(mainLight.direction) + float3(normalWS) * 0.35);
                        half back = (half)pow(saturate(dot(float3(viewDirWS), SafeNormalize(scatterDir))), 4.0);
                        half thin = saturate(-ndlRaw * 0.5h + 0.5h) * 0.35h;
                        half transShadow = lerp(mainLight.shadowAttenuation, 1.0h, 0.25h);
                        soft += albedo * _TranslucencyColor.rgb * radiance * ((back + thin) * _Translucency * transShadow);
                    }

                    // ---- Sky / ground hemispheric ambient + SH, with SSAO and cavity occlusion ----
                    half3 ambient = GR_HemiAmbient(normalWS, _GroundBounceColor.rgb);
                    soft += albedo * ambient * (_SoftAmbient * aoIndirect);

                    // ---- Fresnel sky reflection: grazing surfaces pick up the sky colour ----
                    float pr = 1.0 - (float)_Smoothness;
                    half surfaceReduction = (half)(1.0 / (pr * pr * pr * pr + 1.0));
                    half3 skyRefl = SampleSH(reflect(-viewDirWS, normalWS));
                    soft += skyRefl * (GR_FresnelSchlick(ndv, f0) * surfaceReduction * _FresnelSky * aoIndirect);

                    // ---- Soft rim: a gentle sky / sun sheen on silhouettes ----
                    half rimF = PositivePow(1.0h - ndv, _RimPower) * _SoftRim;
                    half3 rimLight = SampleSH(half3(0.0h, 1.0h, 0.0h)) * 0.6h + radiance * (saturate(ndlRaw + 0.3h) * shadow * 0.4h);
                    soft += (albedo * 0.5h + 0.5h) * _RimColor.rgb * rimLight * rimF;

                    color += soft * style;
                }

                // ---- Additional lights ----
            #if defined(_ADDITIONAL_LIGHTS) || USE_FORWARD_PLUS || USE_CLUSTER_LIGHT_LOOP
                uint pixelLightCount = GetAdditionalLightsCount();

                #if (USE_FORWARD_PLUS || USE_CLUSTER_LIGHT_LOOP) && defined(URP_FP_DIRECTIONAL_LIGHTS_COUNT)
                // Forward+: directional additional lights are not in the clusters.
                for (uint dirIndex = 0u; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                {
                    Light dirLight = GetAdditionalLight(dirIndex, positionWS, shadowMask);
                    color += GR_StyledAdditionalLight(dirLight, albedo, normalWS, viewDirWS, style);
                }
                #endif

                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, positionWS, shadowMask);
                    color += GR_StyledAdditionalLight(addLight, albedo, normalWS, viewDirWS, style);
                LIGHT_LOOP_END
            #endif

            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                color += albedo * input.vertexLight;
            #endif

                // ---- Emission ----
                // Emission shares the Base Map tiling/offset (input.uv is already transformed).
                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;

                // ---- Caustics: sunlight rippling over the sea floor ----
                if (_Caustics > 0.5h && positionWS.y < 0.0)
                    color += albedo * mainLight.color * (GR_Caustics(positionWS) * 0.9h * mainLight.shadowAttenuation);

                // ---- Fog (glowing towards the sun), then grading: material saturation, then global silence ----
                color = GR_MixFog(color, inputData.fogCoord, positionWS);
                color = GR_ApplySaturation(color, _Saturation);
                color = GR_ApplySilence(color);

                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 2: inverted-hull outline (constant pixel width)
        // -------------------------------------------------------------------
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float  fogFactor  : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings OutlineVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = GR_ToonPositionWS(input.positionOS.xyz, input.color.a);
                float4 positionCS = TransformWorldToHClip(output.positionWS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 normalCS = TransformWorldToHClipDir(normalWS);

                // Direction in pixel space so the outline is equally thick horizontally and vertically.
                float2 screenSize = _ScreenParams.xy;
                float2 dirPx = normalCS.xy * screenSize;
                float dirLen = length(dirPx);
                dirPx = (dirLen > 1e-5) ? (dirPx / dirLen) : float2(0.0, 0.0);

                // Width in pixels, authored at 1080p and scaled with resolution.
                float widthPx = _OutlineWidth * (screenSize.y / 1080.0);
                // pixels -> NDC (2 units span the screen), then * w to undo the perspective divide.
                positionCS.xy += dirPx * (widthPx * 2.0 / screenSize) * positionCS.w;

                if (_OutlineEnabled < 0.5)
                {
                    // Collapse: every vertex lands on one point outside the clip volume -> nothing rasterised.
                    positionCS = float4(0.0, 0.0, -10.0, 1.0);
                }

                output.positionCS = positionCS;
                output.fogFactor = ComputeFogFactor(positionCS.z);
                return output;
            }

            half4 OutlineFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                clip(_OutlineEnabled - 0.5);

                half3 color = _OutlineColor.rgb;
                color = GR_MixFog(color, input.fogFactor, input.positionWS);
                color = GR_ApplySaturation(color, _Saturation);
                color = GR_ApplySilence(color);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 3: shadow caster (self-contained version of URP ShadowCasterPass.hlsl)
        // -------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            // Set by URP's shadow caster pass for the light being rendered.
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = GR_ToonPositionWS(input.positionOS.xyz, input.color.a);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return 0;
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 4: depth only (camera depth texture / depth prepass)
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformWorldToHClip(GR_ToonPositionWS(input.positionOS.xyz, input.color.a));
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // -------------------------------------------------------------------
        // Pass 5: depth + normals (SSAO, camera normals texture)
        // -------------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformWorldToHClip(GR_ToonPositionWS(input.positionOS.xyz, input.color.a));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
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

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
