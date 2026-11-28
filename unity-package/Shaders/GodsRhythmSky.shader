// God's Rhythm - storybook skybox: 3-colour gradient, sun disc and glow, volumetric-looking procedural
// cumulus (2D density field with sun-marched self-shadowing, no 3D raymarch), horizon cloud bank,
// sunset glow, night stars and moon, storm darkening and lightning (driven by DayNightCycle / Weather).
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

        [Header(Volumetric Cumulus)]
        _CloudBillow ("Cumulus Billows (cauliflower detail)", Range(0, 2)) = 0.8
        _CloudEdgeWisp ("Edge Wisps (extra edge softness)", Range(0, 0.2)) = 0.035
        _CloudSelfShadow ("Self-Shadow Density", Range(0, 4)) = 1.6
        _CloudLightStep ("Self-Shadow Reach", Range(0.005, 0.2)) = 0.05
        _CloudUnderside ("Underside Darkening", Range(0, 1)) = 0.3
        _CloudHaze ("Distant Cloud Haze", Range(0, 1)) = 0.45
        _CloudEvolve ("Shape Evolution Speed", Range(0, 2)) = 0.4

        [Header(Horizon Cloud Bank)]
        _BankHeight ("Bank Height", Range(0, 0.3)) = 0.09
        _BankStrength ("Bank Opacity", Range(0, 1)) = 0.85

        // Driven at runtime by DayNightCycle (time of day) and Weather (squalls, lightning).
        [Header(Sunset)]
        [HDR] _SunsetColor ("Sunset Glow Colour", Color) = (1.5, 0.55, 0.3, 1)
        _SunsetStrength ("Sunset Glow Strength", Range(0, 1)) = 0

        [Header(Night)]
        _NightAmount ("Night Amount", Range(0, 1)) = 0
        [HDR] _StarColor ("Star Colour", Color) = (1.8, 1.8, 2.0, 1)
        _StarDensity ("Star Cells", Range(20, 300)) = 110
        _StarCoverage ("Star Coverage", Range(0, 1)) = 0.2
        _StarRotation ("Star Field Rotation (radians)", Float) = 0
        _MoonDirection ("Moon Direction (towards moon)", Vector) = (-0.3, 0.6, 0.5, 0)
        [HDR] _MoonColor ("Moon Colour", Color) = (1.6, 1.65, 1.8, 1)
        _MoonSize ("Moon Disc Size", Range(0.0001, 0.02)) = 0.0011
        _MoonHaloStrength ("Moon Halo Strength", Range(0, 1)) = 0.3

        [Header(Storm)]
        _StormAmount ("Storm Darkening", Range(0, 1)) = 0
        _StormTint ("Storm Tint", Color) = (0.62, 0.66, 0.72, 1)
        _LightningFlash ("Lightning Flash", Range(0, 1)) = 0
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
                float  _CloudBillow;
                half   _CloudEdgeWisp;
                float  _CloudSelfShadow;
                float  _CloudLightStep;
                half   _CloudUnderside;
                half   _CloudHaze;
                float  _CloudEvolve;
                float  _BankHeight;
                half   _BankStrength;
                half4  _SunsetColor;
                half   _SunsetStrength;
                half   _NightAmount;
                half4  _StarColor;
                float  _StarDensity;
                half   _StarCoverage;
                float  _StarRotation;
                float4 _MoonDirection;
                half4  _MoonColor;
                float  _MoonSize;
                half   _MoonHaloStrength;
                half   _StormAmount;
                half4  _StormTint;
                half   _LightningFlash;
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

            // Static Worley F1 (distance to the nearest jittered point), 3x3 cells. Inverted, it gives
            // round heaps: the cauliflower bulges of a cumulus.
            float GR_SkyWorley(float2 p)
            {
                float2 cell = floor(p);
                float2 f = p - cell;
                float f1 = 8.0;
                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2((float)x, (float)y);
                        float2 r = g + GR_Hash22(cell + g) - f;
                        f1 = min(f1, dot(r, r));
                    }
                }
                return sqrt(f1);
            }

            // 3D hash (Dave Hoskins, hash without sine) for the star field.
            float3 GR_SkyHash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Night layer: twinkling stars (one jittered point per 3D cell of the view direction), a faint
            // milky band, and the moon (soft maria, limb darkening, halo). Added under the clouds.
            float3 GR_NightSky(float3 dir, float y)
            {
                float3 result = float3(0.0, 0.0, 0.0);
                float horizonFade = saturate(y * 6.0);

                // ---- Stars: the field wheels slowly overhead (rotation about the east-west axis).
                float cr = cos(_StarRotation);
                float sr = sin(_StarRotation);
                float3 sdir = float3(dir.x, dir.y * cr - dir.z * sr, dir.y * sr + dir.z * cr);
                float3 p = sdir * _StarDensity;
                float3 cell = floor(p);
                float3 f = p - cell;
                float3 h = GR_SkyHash33(cell);
                float pick = GR_SkyHash33(cell + 17.0).x;
                float cover = max((float)_StarCoverage, 1e-3);
                float present = step(1.0 - cover, pick);
                float bright = saturate((pick - (1.0 - cover)) / cover);
                float d = length(f - (0.2 + 0.6 * h));
                float radius = lerp(0.07, 0.17, bright * bright);
                float star = present * (1.0 - smoothstep(radius * 0.35, radius, d));
                float twinkle = 0.65 + 0.35 * sin(_Time.y * (1.3 + 4.0 * h.z) + h.x * 50.0);
                float3 tint = lerp(float3(0.75, 0.85, 1.1), float3(1.1, 0.95, 0.8), h.y);
                result += _StarColor.rgb * tint * (star * twinkle * lerp(0.3, 1.0, bright));
                // A faint, cloudy band of distant stars across the sky.
                float bandN = GR_FBM(sdir.yz * 3.0 + 2.0);
                float band = exp(-sdir.x * sdir.x * 12.0) * smoothstep(0.35, 0.75, bandN);
                result += _StarColor.rgb * float3(0.75, 0.8, 1.0) * (band * 0.035);
                result *= horizonFade;

                // ---- Moon
                float3 md3 = _MoonDirection.xyz;
                float3 moonDir = dot(md3, md3) > 1e-8 ? normalize(md3) : float3(0.0, 1.0, 0.0);
                float md = dot(dir, moonDir);
                float distM = 1.0 - md;
                float mEdge = _MoonSize * 0.1 + 1e-5;
                float mDisc = 1.0 - smoothstep(_MoonSize - mEdge, _MoonSize + mEdge, distM);
                float3 refUp = abs(moonDir.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 mRight = normalize(cross(refUp, moonDir));
                float3 mUp = cross(moonDir, mRight);
                float discR = sqrt(2.0 * max(_MoonSize, 1e-5)); // angular radius of the disc
                float2 muv = float2(dot(dir, mRight), dot(dir, mUp)) / discR;
                float maria = GR_FBM(muv * 1.8 + 4.0);
                float surface = lerp(1.0, 0.7, smoothstep(0.45, 0.7, maria));
                surface *= 1.0 - 0.22 * saturate(dot(muv, muv));
                float mHalo = pow(saturate(1.0 - distM / 0.03), 3.0) + pow(saturate(1.0 - distM / 0.3), 4.0) * 0.25;
                float mAbove = saturate(y * 40.0 + 1.0) * saturate(moonDir.y * 10.0 + 0.5);
                // Stars fade out behind the moon's glow.
                result *= 1.0 - saturate(mHalo * 2.0);
                result += _MoonColor.rgb * (mHalo * _MoonHaloStrength * 0.35 * mAbove);
                result = lerp(result, _MoonColor.rgb * surface, mDisc * mAbove);
                return result * _NightAmount;
            }

            // Cloud density field (~[0,1], compared against 1 - coverage). Coarse = body + big billows
            // (used for the light taps), fine = coarse + small billows + wisps (used for the visible shape).
            float GR_CloudFieldCoarse(float2 p, float billow)
            {
                float n = GR_FBM(p);
                n += (0.5 - GR_SkyWorley(p * 2.7 + 5.3)) * 0.16 * billow;
                return n;
            }

            float GR_CloudFieldFine(float2 p, float billow)
            {
                float n = GR_CloudFieldCoarse(p, billow);
                n += (0.5 - GR_SkyWorley(p * 6.1 - 2.9)) * 0.07 * billow;
                n += (GR_ValueNoise(p * 13.0) - 0.5) * 0.03;
                return n;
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

                // ---- Sunset: a warm glow low in the sky, strongest under the sun's bearing ----
                [branch]
                if (_SunsetStrength > 0.001h)
                {
                    float2 viewXZ = dir.xz / max(length(dir.xz), 1e-4);
                    float2 sunXZ = sunDir.xz / max(length(sunDir.xz), 1e-4);
                    float azim = dot(viewXZ, sunXZ) * 0.5 + 0.5;
                    float lowSky = exp(-max(y, 0.0) * 4.0) * smoothstep(-0.15, 0.0, y);
                    float glow = lowSky * (0.25 + 0.75 * pow(azim, 3.0));
                    color = lerp(color, _SunsetColor.rgb, (half)saturate(glow * (float)_SunsetStrength));
                }

                // ---- Night: stars, milky band and the moon (clouds and the horizon bank cover them) ----
                [branch]
                if (_NightAmount > 0.001h)
                    color += (half3)GR_NightSky(dir, y);

                // ---- Volumetric-looking cumulus layer ----
                // A 2D density field on a virtual cloud plane (domain-warped FBM body + inverted Worley
                // billows), lit like a volume: three density taps marched towards the sun give soft
                // self-shadowing (Beer's law), thick cores go grey-blue underneath, thin rims glow with a
                // silver lining when backlit, and distant clouds melt into the horizon haze.
                half cloudMask = 0.0h;
                half3 cloudCol = _CloudColor.rgb;
                [branch]
                if (y > 0.0)
                {
                    // Project onto a virtual cloud plane; +0.1 keeps the horizon from exploding.
                    float2 uv = dir.xz / (y + 0.1) * _CloudScale * 0.22;
                    float stretchY = _CloudStretch * 0.6;
                    uv.y *= stretchY;
                    float tc = _Time.y * _CloudSpeed;
                    uv += float2(tc, tc * 0.3);
                    // The warp drifts at its own pace so the heaps slowly re-form while they travel.
                    float evolve = tc * _CloudEvolve;
                    float2 warp = float2(GR_FBM(uv * 0.5 + float2(3.1 + evolve, 3.1)),
                                         GR_FBM(uv * 0.5 - float2(7.7, 7.7 + evolve))) - 0.5;
                    float2 wuv = uv + warp * _CloudPuff;
                    float billow = _CloudBillow * saturate(y * 5.0); // no sub-pixel billows at the horizon
                    float threshold = 1.0 - _CloudCoverage;
                    float n = GR_CloudFieldFine(wuv, billow);
                    float soft = max((float)_CloudSoftness + (float)_CloudEdgeWisp, 1e-3);
                    float alpha = smoothstep(threshold - soft * 0.5, threshold + soft, n);

                    [branch]
                    if (alpha > 0.001)
                    {
                        float invThick = 1.0 / 0.3;
                        float dens = saturate((n - threshold) * invThick);

                        // March towards the sun across the cloud plane: horizontal travel per unit climb is
                        // cot(sun elevation), so a low sun throws long self-shadows, a high one short ones.
                        float2 sunPlane = sunDir.xz / max(sunDir.y, 0.15);
                        sunPlane.y *= stretchY;
                        float2 stepUV = sunPlane * _CloudLightStep;
                        stepUV *= min(1.0, 0.12 / max(length(stepUV), 1e-4));
                        float d1 = saturate((GR_CloudFieldCoarse(wuv + stepUV, billow) - threshold) * invThick);
                        float d2 = saturate((GR_CloudFieldCoarse(wuv + stepUV * 2.2, billow) - threshold) * invThick);
                        float d3 = saturate((GR_CloudFieldCoarse(wuv + stepUV * 3.6, billow) - threshold) * invThick);
                        float optical = dens * 0.6 + d1 * 0.55 + d2 * 0.4 + d3 * 0.3;

                        float sd01 = saturate(sd);
                        // Backlit, the thick cores block the sun and darken (bright rims, dark hearts).
                        float sunLit = exp(-optical * _CloudSelfShadow) * (1.0 - 0.45 * pow(sd01, 4.0) * dens);

                        // Low in the sky we see the sunny flanks of the heaps; overhead we look up at their bases.
                        float overhead = saturate(y * 1.5);
                        half3 shade = _CloudShadeColor.rgb * (half)(1.0 - (float)_CloudUnderside * dens * overhead);
                        float3 sunHue = _SunColor.rgb / max(max(_SunColor.r, _SunColor.g), max(_SunColor.b, 1e-3));
                        half3 lit = _CloudColor.rgb * (half3)lerp(float3(1.0, 1.0, 1.0), sunHue, 0.3);
                        cloudCol = lerp(shade, lit, (half)sunLit);

                        // Silver lining: thin edges glow when the sun is behind them (forward scattering).
                        float thin = 1.0 - saturate((n - threshold) / 0.07);
                        float phase = pow(sd01, 12.0) + pow(sd01, 3.0) * 0.2;
                        cloudCol += _SunColor.rgb * (half)(thin * phase) * _CloudLining;

                        // Aerial perspective: far clouds fade towards the horizon haze.
                        half haze = (half)(1.0 - saturate(y * 3.5)) * _CloudHaze;
                        cloudCol = lerp(cloudCol, _HorizonColor.rgb, haze);
                    }
                    cloudMask = (half)alpha * (half)saturate(y * 7.0);   // fade into the haze towards the horizon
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

                // ---- Storm: greyer, darker sky; lightning lights up the clouds from inside ----
                half stormL = GR_Luminance(color);
                color = lerp(color, stormL * _StormTint.rgb, _StormAmount * 0.65h) * (1.0h - _StormAmount * 0.35h);
                color += half3(0.75h, 0.8h, 1.0h) * (_LightningFlash * (0.4h + cloudMask * 0.9h));

                color = GR_ApplySilence(color);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
