// Models from Blender. The surface is stored in the vertices:
// Colour | uv0 = smoothness, metal | uv1 = glow, dust | uv2 = shading, team colour
Shader "Mars/Art"
{
    Properties
    {
        _TeamColor ("Team colour", Color) = (0.1, 0.36, 0.85, 1)
        _SkinTint ("Faction paint tint", Color) = (1, 1, 1, 1)
        _SkinGloss ("Faction paint gloss", Float) = 1
        _DustColor ("Dust colour", Color) = (0.6, 0.29, 0.14, 1)
        _WorldGrime ("Grime by world position", Range(0, 1)) = 0
        _Glow ("Glow strength", Float) = 1
        _Cut ("Build height", Float) = 100000
        _Char ("Charred", Range(0, 1)) = 0
        [HDR] _CutColor ("Colour of the build edge", Color) = (2.4, 0.95, 0.22, 1)
        [Enum(Off, 0, Back, 2)] _Cull ("Back faces", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _TeamColor;
            half4 _SkinTint;
            half4 _DustColor;
            half4 _CutColor;
            float _WorldGrime;
            float _Glow;
            float _Cut;
            float _Char;
            float _Cull;
            float _SkinGloss;
        CBUFFER_END
        #define MARS_CUT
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
                float2 gloss : TEXCOORD0;
                float2 glow : TEXCOORD1;
                float2 shade : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 surface : TEXCOORD2;
                float2 shade : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.surface = float4(input.gloss, input.glow);
                output.shade = input.shade;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float toCut = _Cut - input.positionWS.y;
                clip(toCut);

                float3 n = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                float occlusion = saturate(input.shade.x) * (front ? 1.0 : 0.45);

                float grime = lerp(0.5, MarsFbm(input.positionWS.xz * 1.7 + input.positionWS.y * 1.3), _WorldGrime);
                float dust = saturate(input.surface.w * (0.62 + 0.45 * saturate(n.y) + (grime - 0.5) * 1.5));

                half3 paint = lerp(input.color.rgb, _TeamColor.rgb, saturate(input.shade.y));
                // Faction skin: only the light hull paint takes the tint, never lamps or the team stripe
                half luma = dot(input.color.rgb, half3(0.3, 0.55, 0.15));
                half skin = saturate((luma - 0.42) * 3.0) * (1.0 - saturate(input.surface.z * 4.0)) * (1.0 - saturate(input.shade.y));
                paint = lerp(paint, paint * _SkinTint.rgb, skin);
                half3 albedo = lerp(paint, _DustColor.rgb, dust * 0.7) * lerp(0.55, 1.0, occlusion);
                half metallic = input.surface.y * (1.0 - dust);
                half smoothness = saturate(input.surface.x * lerp(1.0, _SkinGloss, skin)) * (1.0 - dust * 0.8);

                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 f0 = lerp(0.04, albedo, metallic);
                half rim = pow(1.0 - saturate(dot(n, view)), 5.0);
                half3 mirror = MarsSky(reflect(-view, n)) * (f0 + (max(smoothness, f0) - f0) * rim);
                half3 emission = paint * input.surface.z * _Glow + mirror * smoothness * smoothness * occlusion;
                // Burnt-out wrecks: colour to soot, no more glow
                albedo = lerp(albedo, half3(0.045, 0.04, 0.036), _Char);
                emission *= 1.0 - _Char;
                smoothness *= 1.0 - _Char * 0.7;
                // A freshly built edge glows
                half edge = saturate(1.0 - toCut / 0.13);
                emission += _CutColor.rgb * edge * edge;

                return MarsLitColor(input.positionWS, input.positionCS, n, albedo, metallic, smoothness, occlusion, emission);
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
