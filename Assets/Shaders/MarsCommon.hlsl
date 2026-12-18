// Shared lighting and helper passes for all Mars shaders (URP 17.7).
#ifndef MARS_COMMON_INCLUDED
#define MARS_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float MarsHash(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float MarsNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = MarsHash(i);
    float b = MarsHash(i + float2(1, 0));
    float c = MarsHash(i + float2(0, 1));
    float d = MarsHash(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float MarsFbm(float2 p)
{
    float sum = 0.0;
    float amplitude = 0.5;
    for (int n = 0; n < 4; n++)
    {
        sum += MarsNoise(p) * amplitude;
        p = p * 2.03 + 17.1;
        amplitude *= 0.5;
    }
    return sum / 0.9375;
}

// An imagined Martian sky, so visors, glass and metal have something to reflect
half3 MarsSky(float3 direction)
{
    half3 ground = half3(0.20, 0.085, 0.04);
    half3 horizon = half3(1.0, 0.66, 0.42);
    half3 zenith = half3(0.50, 0.40, 0.40);
    half3 sky = lerp(horizon, zenith, sqrt(saturate(direction.y)));
    return lerp(ground, sky, smoothstep(-0.06, 0.05, direction.y));
}

#ifdef MARS_FORWARD_PASS

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

// Fog of war (FogOfWarView): red = seen now, green = seen before
TEXTURE2D(_MarsFogOfWar);
SAMPLER(sampler_MarsFogOfWar);
float4 _MarsFogRect;
float _MarsFogOn;

half3 MarsFogOfWar(half3 color, float3 positionWS)
{
    if (_MarsFogOn < 0.5) return color;
    half2 fog = SAMPLE_TEXTURE2D(_MarsFogOfWar, sampler_MarsFogOfWar, (positionWS.xz - _MarsFogRect.xy) * _MarsFogRect.zw).rg;
    // Never seen: darker under a thin sand veil; seen before: slightly darker; seen now: clear
    half shade = lerp(lerp(0.5, 0.78, fog.g), 1.0, fog.r);
    half veil = (1.0 - max(fog.g, fog.r)) * 0.28;
    return lerp(color * shade, half3(0.30, 0.18, 0.12), veil);
}

half4 MarsLitColor(float3 positionWS, float4 positionCS, half3 normalWS, half3 albedo, half metallic,
    half smoothness, half occlusion, half3 emission)
{
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.positionCS = positionCS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    inputData.shadowCoord = MainLightShadowsAvailable() ? TransformWorldToShadowCoord(positionWS, false) : float4(0, 0, 0, 0);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    inputData.bakedGI = SampleSH(normalWS);
    inputData.shadowMask = half4(1, 1, 1, 1);
    inputData.preExposureMultiplier = GetPreExposureMultiplier();

    SurfaceData surfaceData = (SurfaceData)0;
    surfaceData.albedo = albedo;
    surfaceData.metallic = metallic;
    surfaceData.smoothness = smoothness;
    surfaceData.normalTS = half3(0, 0, 1);
    surfaceData.occlusion = occlusion;
    surfaceData.emission = emission;
    surfaceData.alpha = 1;

    half4 color = UniversalFragmentPBR(inputData, surfaceData, false, true, false, false, true, false, true);
    color.rgb = MarsFogOfWar(color.rgb, positionWS);
    color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, positionCS));
    color.a = 1;
    return color;
}

#endif // MARS_FORWARD_PASS

#ifdef MARS_SHADOW_PASS

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct MarsShadowAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
};

struct MarsShadowVaryings
{
    float4 positionCS : SV_POSITION;
    float heightWS : TEXCOORD0;
};

MarsShadowVaryings MarsShadowVertex(MarsShadowAttributes input)
{
    MarsShadowVaryings output;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
    output.heightWS = positionWS.y;
    return output;
}

half4 MarsShadowFragment(MarsShadowVaryings input) : SV_Target
{
#ifdef MARS_CUT
    clip(_Cut - input.heightWS);
#endif
    return 0;
}

#endif // MARS_SHADOW_PASS

#ifdef MARS_DEPTH_PASS

struct MarsDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
};

struct MarsDepthVaryings
{
    float4 positionCS : SV_POSITION;
    half3 normalWS : TEXCOORD0;
    float heightWS : TEXCOORD1;
};

MarsDepthVaryings MarsDepthVertex(MarsDepthAttributes input)
{
    MarsDepthVaryings output;
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.heightWS = TransformObjectToWorld(input.positionOS.xyz).y;
    return output;
}

void MarsCut(MarsDepthVaryings input)
{
#ifdef MARS_CUT
    clip(_Cut - input.heightWS);
#endif
}

half4 MarsDepthFragment(MarsDepthVaryings input) : SV_Target
{
    MarsCut(input);
    return input.positionCS.z;
}

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

half4 MarsDepthNormalsFragment(MarsDepthVaryings input) : SV_Target
{
    MarsCut(input);
    return half4(PackNormalWSToTexture(normalize(input.normalWS)), 0);
}

#endif // MARS_DEPTH_PASS

#endif
