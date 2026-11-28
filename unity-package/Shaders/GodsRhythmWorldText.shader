// God's Rhythm - world-space sign text (TextMesh) that is hidden by terrain and fades with distance.
// The stock font material draws on top of everything, so signs showed through hills.
Shader "GodsRhythm/WorldText"
{
    Properties
    {
        [MainTexture] _MainTex ("Font Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _ShadowColor ("Drop Shadow Colour", Color) = (0.1, 0.08, 0.14, 0.75)
        _ShadowOffset ("Drop Shadow Offset (texels)", Float) = 1.5
        _FadeStart ("Fade Start (m)", Float) = 18
        _FadeEnd ("Fade End (m)", Float) = 34
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "WorldText"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _ShadowColor;
                float _ShadowOffset;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float fade : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = input.color * _Color;
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                float dist = distance(positionWS, GetCameraPositionWS());
                o.fade = 1.0 - saturate((dist - _FadeStart) / max(_FadeEnd - _FadeStart, 0.01));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                // Font atlases pack glyphs tightly, so the shadow is a small offset sample (no neighbour bleed at this size).
                float2 off = _MainTex_TexelSize.xy * _ShadowOffset * float2(1.0, -1.0);
                half sh = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - off).a * _ShadowColor.a;
                half outA = a + sh * (1.0h - a);
                half3 rgb = lerp(_ShadowColor.rgb, input.color.rgb, a / max(outA, 1e-3h));
                return half4(rgb, outA * input.color.a * input.fade);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
