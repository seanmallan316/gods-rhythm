// God's Rhythm - additive emissive glow for the DNA-helix keyboard and note particles.
// Deliberately NOT affected by _GR_Silence: the Helix always keeps its colour.
Shader "GodsRhythm/HelixGlow"
{
    Properties
    {
        _BaseMap ("Glow Mask (optional)", 2D) = "white" {}
        [HDR] _Color ("Colour", Color) = (0.35, 0.85, 1.0, 1)
        _Intensity ("Intensity", Range(0, 20)) = 2
        _PulseSpeed ("Pulse Speed (rad/s)", Float) = 4
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.3
        _PulseSpread ("Pulse Spread (phase per world-Y metre)", Float) = 1.5
        [HDR] _FresnelColor ("Edge Glow Colour", Color) = (0.8, 0.95, 1.0, 1)
        _FresnelPower ("Edge Glow Power", Range(0.5, 8)) = 2.5
        _FresnelStrength ("Edge Glow Strength", Range(0, 4)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Sphere"
        }

        Pass
        {
            Name "HelixGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GlowVert
            #pragma fragment GlowFrag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _Color;
                half   _Intensity;
                float  _PulseSpeed;
                half   _PulseAmount;
                float  _PulseSpread;
                half4  _FresnelColor;
                half   _FresnelPower;
                half   _FresnelStrength;
                half   _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half4  color      : COLOR;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings GlowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS, false); // may be zero for some particle meshes
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 GlowFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 baseCol = tex.rgb * _Color.rgb * input.color.rgb;
                half alpha = tex.a * _Color.a * input.color.a;

                // Pulse travels up the helix (phase offset by world height).
                float phase = _Time.y * _PulseSpeed + input.positionWS.y * _PulseSpread;
                half pulse = 1.0h + _PulseAmount * (half)sin(phase);

                // Soft fresnel edge glow; skipped when the mesh has no usable normals.
                half fresnel = 0.0h;
                float nLen = length(input.normalWS);
                if (nLen > 0.01)
                {
                    half3 normalWS = half3(input.normalWS / nLen);
                    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    fresnel = PositivePow(1.0h - abs(dot(normalWS, viewDirWS)), _FresnelPower) * _FresnelStrength;
                }

                half3 color = (baseCol * pulse + _FresnelColor.rgb * input.color.rgb * fresnel) * (_Intensity * alpha);

                // Additive: fog fades the glow out (towards black) instead of tinting it.
                color = MixFogColor(color, half3(0.0h, 0.0h, 0.0h), input.fogFactor);
                return half4(color, 0.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
