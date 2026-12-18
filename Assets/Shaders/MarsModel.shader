// Units, buildings and rocks. Colour is stored in the vertices,
// uv0 = (smoothness, metal, glow, dust susceptibility).
Shader "Mars/Model"
{
    Properties
    {
        _DustColor ("Dust colour", Color) = (0.6, 0.29, 0.14, 1)
        _DustHeight ("Dust height", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _DustColor;
            float _DustHeight;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define MARS_FORWARD_PASS
            #include "MarsCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 surface : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 surface : TEXCOORD2;
                float heightOS : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.surface = input.surface;
                output.heightOS = input.positionOS.y;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float grime = MarsFbm(input.positionWS.xz * 1.9 + input.positionWS.y * 1.3);
                float low = saturate(1.0 - input.heightOS / max(_DustHeight, 0.01));
                float dust = saturate(low * 0.75 + saturate(n.y) * 0.3 + (grime - 0.5) * 0.7) * input.surface.w;

                half3 albedo = lerp(input.color.rgb, _DustColor.rgb, dust * 0.75);
                half smoothness = input.surface.x * (1.0 - dust * 0.8);
                half3 emission = input.color.rgb * input.surface.z * (1.0 - dust * 0.5);
                return MarsLitColor(input.positionWS, input.positionCS, n, albedo, input.surface.y, smoothness, 1, emission);
            }
            ENDHLSL
        }

Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarsShadowVertex
            #pragma fragment MarsShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define MARS_SHADOW_PASS
            #include "MarsCommon.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarsDepthVertex
            #pragma fragment MarsDepthFragment
            #define MARS_DEPTH_PASS
            #include "MarsCommon.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarsDepthVertex
            #pragma fragment MarsDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #define MARS_DEPTH_PASS
            #include "MarsCommon.hlsl"
            ENDHLSL
        }
    }
}
