// Tyre tracks and footprints that slowly blow away.
// uv = (across, along, creation time, kind); colour.a = strength
Shader "Mars/GroundMark"
{
    Properties
    {
        _Color ("Colour", Color) = (0.20, 0.085, 0.045, 1)
        _Lifetime ("Lifetime", Float) = 45
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }

        Pass
        {
            Name "Mark"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -3, -3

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
                float _Lifetime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 mark : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 mark : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.mark = input.mark;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = input.mark.x;
                float v = input.mark.y;
                float age = saturate((_Time.y - input.mark.z) / _Lifetime);
                float shape;
                if (input.mark.w < 0.5)
                {
                    // Tread: slanted stripes left and right of the centre
                    float side = abs(u);
                    float tread = smoothstep(0.25, 0.6, abs(frac(v * 3.2 + side * 0.45 + (u > 0 ? 0.5 : 0.0)) * 2.0 - 1.0));
                    shape = smoothstep(1.0, 0.82, side) * (0.4 + 0.6 * tread);
                }
                else
                {
                    // Sole of ball and heel with cross grooves
                    float ball = 1.0 - smoothstep(0.75, 1.0, length(float2(u / 0.8, (v - 0.35) / 0.62)));
                    float heel = 1.0 - smoothstep(0.75, 1.0, length(float2(u / 0.62, (v + 0.6) / 0.38)));
                    shape = max(ball, heel) * (0.55 + 0.45 * step(0.35, frac(v * 4.0)));
                }
                half alpha = _Color.a * shape * (1.0 - age) * (1.0 - age) * 0.45;
                half3 color = ClampExposed(GetPreExposureMultiplier() * BlendDistanceFog(_Color.rgb, input.positionCS));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
