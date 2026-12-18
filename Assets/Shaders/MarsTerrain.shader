// Martian ground: sand, dune ripples, layered rock walls and frost, fully procedural.
// Vertex colour: r = shading in hollows, g = frost, b = paved ground.
Shader "Mars/Terrain"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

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

            // Power supply range, only visible while building (set by BuildPlacer)
            float4 _PowerCircles[64];
            float4 _PowerPreview;
            float _PowerCircleCount;
            float _PowerOverlay;

            // Reach of a turret or Sensor Mast: selected or being placed (set by BuildPlacer)
            float4 _RangeCircle;

            half3 RangeOverlay(float2 p)
            {
                if (_RangeCircle.w <= 0.001) return 0;
                float edge = distance(p, _RangeCircle.xy) - _RangeCircle.z;
                half fill = step(edge, 0.0) * 0.05;
                half rim = 1.0 - smoothstep(0.0, 0.3, abs(edge));
                return half3(1.0, 0.5, 0.18) * (fill + rim * 0.9) * _RangeCircle.w;
            }

            half3 PowerOverlay(float2 p)
            {
                if (_PowerOverlay <= 0.001) return 0;
                float edge = 1000.0;
                int count = (int)_PowerCircleCount;
                for (int i = 0; i < count; i++) edge = min(edge, distance(p, _PowerCircles[i].xy) - _PowerCircles[i].z);
                half fill = step(edge, 0.0) * (0.045 + 0.03 * step(0.5, frac((p.x + p.y) * 0.25)));
                half rim = 1.0 - smoothstep(0.0, 0.22, abs(edge));
                half3 glow = half3(0.18, 0.75, 1.0) * (fill + rim * 0.75);
                float next = distance(p, _PowerPreview.xy) - _PowerPreview.z;
                float2 around = p - _PowerPreview.xy;
                half dashes = step(0.45, frac(atan2(around.y, around.x) * 9.0 + _Time.y * 0.6));
                glow += step(0.1, _PowerPreview.z) * (1.0 - smoothstep(0.0, 0.2, abs(next))) * dashes * half3(0.35, 1.0, 0.7);
                return glow * _PowerOverlay;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                return output;
            }

            // Wind ripples in the sand, plus fine grain
            float SandHeight(float2 p)
            {
                float warp = MarsNoise(p * 0.09) * 9.0 + MarsNoise(p * 0.35) * 1.6;
                float ripples = sin(dot(p, float2(1.1, 2.3)) + warp) * 0.5 + 0.5;
                return ripples * 0.075 + MarsNoise(p * 2.7) * 0.05;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float viewDistance = distance(_WorldSpaceCameraPos, p);

                float slope = 1.0 - n.y;
                float breakup = MarsFbm(p.xz * 0.22);
                float rockMask = smoothstep(0.13, 0.27, slope + (breakup - 0.5) * 0.12);

                // Sand colours
                float large = MarsFbm(p.xz * 0.018);
                float medium = MarsFbm(p.xz * 0.075 + 40.0);
                half3 sand = lerp(half3(0.36, 0.125, 0.052), half3(0.56, 0.235, 0.098), smoothstep(0.28, 0.72, large));
                sand = lerp(sand, half3(0.68, 0.36, 0.175), smoothstep(0.5, 0.82, medium) * 0.65);
                sand = lerp(sand, half3(0.24, 0.085, 0.045), smoothstep(0.62, 0.8, MarsFbm(p.xz * 0.04 + 90.0)) * 0.5);

                // Pebble patches
                float pebble = smoothstep(0.8, 0.9, MarsNoise(p.xz * 3.1)) * smoothstep(0.45, 0.7, breakup);
                sand *= 1.0 - pebble * 0.22;

                // Rock layers on the slopes
                float layerY = p.y * 1.15 + MarsNoise(p.xz * 0.12) * 1.3;
                float bands = MarsNoise(float2(layerY * 1.7, 3.0)) * 0.65 + MarsNoise(float2(layerY * 5.1, 8.0)) * 0.35;
                half3 rock = lerp(half3(0.15, 0.05, 0.032), half3(0.43, 0.175, 0.085), bands);
                rock *= 0.75 + 0.5 * MarsNoise(float2(dot(p.xz, float2(0.8, 0.6)) * 1.3, p.y * 1.6));

                // Relief details, faded out in the distance against flicker
                float detail = saturate(1.0 - (viewDistance - 35.0) / 75.0);
                const float e = 0.12;
                float h0 = SandHeight(p.xz);
                float2 gradient = float2(SandHeight(p.xz + float2(e, 0)) - h0, SandHeight(p.xz + float2(0, e)) - h0) / e;
                float3 sandNormal = normalize(n - float3(gradient.x, 0, gradient.y) * 0.62 * detail * (1.0 - input.color.b));
                float rockBump = MarsNoise(float2(layerY * 5.1 + 0.15, 8.0)) - MarsNoise(float2(layerY * 5.1 - 0.15, 8.0));
                float3 rockNormal = normalize(n + float3(0, rockBump * 0.9 * detail, 0));

                half3 albedo = lerp(sand, rock, rockMask);
                float3 normalWS = normalize(lerp(sandNormal, rockNormal, rockMask));

                // Paved ground around the base
                half3 packed = half3(0.25, 0.115, 0.07) * (0.85 + 0.3 * MarsNoise(p.xz * 1.4));
                float packedMask = smoothstep(0.35, 0.65, input.color.b + (breakup - 0.5) * 0.5);
                albedo = lerp(albedo, packed, packedMask * (1.0 - rockMask) * 0.8);

                // Frost an Eisvorkommen
                float frost = smoothstep(0.35, 0.75, input.color.g + (MarsFbm(p.xz * 0.6) - 0.5) * 0.7);
                albedo = lerp(albedo, half3(0.62, 0.72, 0.78), frost * 0.75);

                half occlusion = lerp(0.45, 1.0, input.color.r);
                albedo *= lerp(0.72, 1.0, input.color.r);
                return MarsLitColor(p, input.positionCS, normalWS, albedo, 0, lerp(0.08, 0.5, frost), occlusion, PowerOverlay(p.xz) + RangeOverlay(p.xz));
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
