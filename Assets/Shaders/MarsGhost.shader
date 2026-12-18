// Hologram for blueprints: the rim glows, fine lines run upwards. Below _Cut the real building already stands.
Shader "Mars/Ghost"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.25, 0.95, 1.3, 0.35)
        _Cut ("Build height", Float) = -100000
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Cut;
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
        ENDHLSL

        // Depth only first, so one does not see through all the inner parts
        Pass
        {
            Name "GhostDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                clip(input.positionWS.y - _Cut);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Ghost"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                clip(input.positionWS.y - _Cut);
                float3 n = normalize(input.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half rim = pow(1.0 - saturate(abs(dot(n, view))), 2.0);
                half lines = smoothstep(0.55, 1.0, sin(input.positionWS.y * 26.0 - _Time.y * 5.0) * 0.5 + 0.5);
                half shade = 0.55 + 0.45 * saturate(n.y);
                half alpha = saturate(_Color.a * (0.4 + rim * 1.1 + lines * 0.25));
                return half4(_Color.rgb * (shade + rim * 0.8), alpha);
            }
            ENDHLSL
        }
    }
}
