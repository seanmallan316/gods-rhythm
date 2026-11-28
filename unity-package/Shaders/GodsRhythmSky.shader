// God's Rhythm - stylized storybook skybox: 3-colour gradient, toon sun, procedural cloud bands.
// Assign a material using this shader to Lighting > Environment > Skybox Material.
Shader "GodsRhythm/SkyGradient"
{
    Properties
    {
        [Header(Gradient)]
        _TopColor ("Top Colour", Color) = (0.22, 0.52, 0.95, 1)
        _HorizonColor ("Horizon Colour", Color) = (0.86, 0.94, 1.0, 1)
        _BottomColor ("Bottom Colour", Color) = (0.50, 0.72, 0.90, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(1, 30)) = 5

        [Header(Sun)]
        [HDR] _SunColor ("Sun Colour", Color) = (1.6, 1.45, 1.1, 1)
        _SunSize ("Sun Disc Size", Range(0.0001, 0.05)) = 0.0025
        _SunSoftness ("Sun Disc Edge Softness", Range(0.00001, 0.01)) = 0.0003
        _SunHaloSize ("Sun Halo Size", Range(0.001, 0.5)) = 0.06
        _SunHaloStrength ("Sun Halo Strength", Range(0, 1)) = 0.35
        [ToggleUI] _UseCustomSunDirection ("Use Custom Sun Direction", Float) = 0
        _SunDirection ("Custom Sun Direction (towards sun)", Vector) = (0.3, 0.45, 0.6, 0)

        [Header(Clouds)]
        _CloudColor ("Cloud Colour", Color) = (1, 1, 1, 1)
        _CloudShadeColor ("Cloud Shade Colour", Color) = (0.78, 0.84, 0.96, 1)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.42
        _CloudSoftness ("Cloud Edge Softness", Range(0.001, 0.2)) = 0.015
        _CloudScale ("Cloud Scale", Range(0.1, 10)) = 1.6
        _CloudSpeed ("Cloud Speed", Range(0, 1)) = 0.012
        _CloudStretch ("Cloud Horizontal Stretch", Range(1, 6)) = 2.5
        _CloudPuff ("Cloud Puffiness (domain warp)", Range(0, 2)) = 0.9
        _CloudLining ("Silver Lining Strength", Range(0, 2)) = 0.6

        [Header(Horizon Cloud Bank)]
        _BankHeight ("Bank Height", Range(0, 0.3)) = 0.09
        _BankStrength ("Bank Opacity", Range(0, 1)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Sky"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SkyVert
            #pragma fragment SkyFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GodsRhythmCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4  _TopColor;
                half4  _HorizonColor;
                half4  _BottomColor;
                half   _HorizonSharpness;
                half4  _SunColor;
                float  _SunSize;
                float  _SunSoftness;
                float  _SunHaloSize;
                half   _SunHaloStrength;
                half   _UseCustomSunDirection;
                float4 _SunDirection;
                half4  _CloudColor;
                half4  _CloudShadeColor;
                half   _CloudCoverage;
                half   _CloudSoftness;
                float  _CloudScale;
                float  _CloudSpeed;
                float  _CloudStretch;
                float  _CloudPuff;
                half   _CloudLining;
                float  _BankHeight;
                half   _BankStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS      : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SkyVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // The skybox mesh is centred on the camera, so its object-space position is a view direction.
                output.dirWS = TransformObjectToWorldDir(input.positionOS.xyz, false);
                return output;
            }

            float3 GR_SunDirection()
            {
                // _MainLightPosition (URP global) holds the direction TOWARDS a directional main light.
                float3 mainDir = _MainLightPosition.xyz;
                float3 customDir = _SunDirection.xyz;
                bool useCustom = (_UseCustomSunDirection > 0.5) || (dot(mainDir, mainDir) < 1e-6);
                float3 d = useCustom ? customDir : mainDir;
                return (dot(d, d) > 1e-8) ? normalize(d) : float3(0.0, 1.0, 0.0);
            }

            half4 SkyFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 dir = normalize(input.dirWS);
                float y = dir.y;

                // ---- Three-colour gradient ----
                half up = (half)saturate(y);
                half down = (half)saturate(-y);
                half topW = 1.0h - pow(1.0h - up, _HorizonSharpness);
                half botW = 1.0h - pow(1.0h - down, _HorizonSharpness);
                half3 color = lerp(_HorizonColor.rgb, _TopColor.rgb, topW);
                color = lerp(color, _BottomColor.rgb, botW);

                // ---- Sun: toon halo rings + hard disc ----
                float3 sunDir = GR_SunDirection();
                float sd = dot(dir, sunDir);              // 1 at the sun centre
                float distFromSun = 1.0 - sd;              // 0 at the centre
                // Soft, natural glow: a tight bright core plus a wide gentle bloom (hard toon rings read as a target).
                float haloRaw = saturate(1.0 - distFromSun / max(_SunHaloSize, 1e-4));
                half halo = (half)(pow(haloRaw, 6.0) * 0.8 + pow(haloRaw, 2.0) * 0.25);
                float discEdge = max(_SunSoftness, 1e-5);
                half disc = (half)(1.0 - smoothstep(_SunSize - discEdge, _SunSize + discEdge, distFromSun));
                half aboveHorizon = (half)saturate(y * 40.0 + 1.0); // hide the disc below the horizon line

                // ---- Puffy cumulus layer ----
                // Domain-warped FBM gives rounded, billowing shapes; a second sample offset towards the sun
                // tells which side of each puff faces the light (density falling towards the sun = lit),
                // which gives two-tone toon volume: bright tops, cool shaded undersides, silver linings.
                half cloudMask = 0.0h;
                half3 cloudCol = _CloudColor.rgb;
                if (y > 0.0)
                {
                    // Project onto a virtual cloud plane; +0.1 keeps the horizon from exploding.
                    float2 uv = dir.xz / (y + 0.1) * _CloudScale * 0.22;
                    uv.y *= _CloudStretch * 0.6;
                    uv += float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.3);
                    float2 warp = float2(GR_FBM(uv * 0.5 + 3.1), GR_FBM(uv * 0.5 - 7.7)) - 0.5;
                    float2 wuv = uv + warp * _CloudPuff;
                    float n = GR_FBM(wuv) + (GR_ValueNoise(wuv * 4.3) - 0.5) * 0.07; // small billows on the edges
                    half threshold = 1.0h - _CloudCoverage;
                    cloudMask = GR_Band((half)n, threshold, _CloudSoftness);

                    float2 toSun = sunDir.xz / max(length(sunDir.xz), 1e-3);
                    float nSun = GR_FBM(wuv + toSun * 0.07);
                    half lit = GR_Band((half)(n - nSun), -0.005h, 0.012h);
                    half depth = GR_Band((half)n, threshold + 0.12h, 0.04h);       // thick cores are darker below
                    half3 shade = lerp(_CloudShadeColor.rgb, _CloudShadeColor.rgb * 0.88h, depth);
                    cloudCol = lerp(shade, _CloudColor.rgb, lit);
                    // Silver lining: the thin rims of puffs glow when they sit near the sun.
                    half rim = cloudMask * (1.0h - GR_Band((half)n, threshold + 0.03h, _CloudSoftness));
                    cloudCol += _SunColor.rgb * rim * _CloudLining * (half)pow(saturate(sd), 12.0);
                    cloudMask *= (half)saturate(y * 7.0);   // fade into the haze towards the horizon
                }

                // ---- Distant cloud bank sitting on the horizon ----
                {
                    // Noise sampled around a circle (not on the raw angle) so the bank has no seam where
                    // the angle wraps from +180 to -180 degrees.
                    float2 ring = normalize(dir.xz + 1e-5);
                    float ridge = GR_FBM(ring * 2.2 + 11.0) * 0.75 + GR_FBM(ring * 7.0 + 4.1) * 0.25;
                    float top = _BankHeight * smoothstep(0.32, 0.7, ridge);
                    // The base melts into the haze (a hard cut showed as a straight line from high viewpoints).
                    half bank = GR_Band((half)(top - y), 0.0h, 0.002h) * (half)smoothstep(-0.04, 0.012, y) * (half)(top > 0.004);
                    half bankLit = (half)saturate(y / max(top, 1e-3));       // lit crowns, hazy bases
                    half3 bankCol = lerp(lerp(_HorizonColor.rgb, _CloudShadeColor.rgb, 0.6h), _CloudColor.rgb, bankLit * bankLit);
                    bankCol += _SunColor.rgb * 0.15h * (half)pow(saturate(sd), 6.0);
                    color = lerp(color, bankCol, bank * _BankStrength);
                }

                color += _SunColor.rgb * halo * _SunHaloStrength * aboveHorizon * (1.0h - cloudMask * 0.6h);
                color = lerp(color, _SunColor.rgb, disc * aboveHorizon * (1.0h - cloudMask));
                color = lerp(color, cloudCol, cloudMask);

                color = GR_ApplySilence(color);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
