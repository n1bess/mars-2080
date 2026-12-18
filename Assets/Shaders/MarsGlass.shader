// Panes: almost clear in the middle, the sky reflects at the edge.
Shader "Mars/Glass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.55, 0.8, 0.88, 0.10)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define MARS_FORWARD_PASS
            #include "MarsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 n = normalize(input.normalWS);
                n *= dot(n, view) < 0.0 ? -1.0 : 1.0;
                half fresnel = 0.06 + 0.8 * pow(1.0 - saturate(dot(n, view)), 4.0);
                Light sun = GetMainLight();
                half glint = pow(saturate(dot(n, normalize(view + sun.direction))), 320.0);

                half alpha = saturate(_Tint.a + fresnel);
                half3 color = _Tint.rgb * _Tint.a * 0.6 + MarsSky(reflect(-view, n)) * fresnel;
                color = BlendDistanceFog(color / alpha, input.positionCS) * alpha + sun.color * glint * 0.35;
                return half4(ClampExposed(GetPreExposureMultiplier() * color), alpha);
            }
            ENDHLSL
        }
    }
}
