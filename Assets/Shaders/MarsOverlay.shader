// Unlit, translucent surfaces: selection rings, target markers and dust.
Shader "Mars/Overlay"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        [Toggle] _Soft ("Soft disc (dust)", Float) = 0
        _ZOffset ("Depth offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset [_ZOffset], [_ZOffset]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define MARS_FORWARD_PASS
            #include "MarsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Soft;
                float _ZOffset;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = input.color * _Color;
                if (_Soft > 0.5)
                {
                    float2 d = input.uv * 2.0 - 1.0;
                    float falloff = saturate(1.0 - dot(d, d));
                    color.a *= falloff * falloff * (0.55 + 0.45 * MarsNoise(input.uv * 5.0 + input.color.a * 7.0));
                }
                color.rgb = ClampExposed(GetPreExposureMultiplier() * BlendDistanceFog(color.rgb, input.positionCS));
                return color;
            }
            ENDHLSL
        }
    }
}
