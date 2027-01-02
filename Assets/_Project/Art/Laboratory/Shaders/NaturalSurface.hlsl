#ifndef LABORATORY_NATURAL_SURFACE_INCLUDED
#define LABORATORY_NATURAL_SURFACE_INCLUDED

// Shared by ground and rocks: textures are projected from three sides in world space, so slopes do not stretch them.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "AmbientLight.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    half fog : TEXCOORD2;
};

float3 _LightDirection;

float Hash(float2 cell)
{
    return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
}

// Smooth noise from 0 to 1.
float Noise(float2 p)
{
    float2 cell = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x), lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
}

float3 SideWeights(float3 normal)
{
    float3 weights = pow(abs(normal), 5);
    return weights / (weights.x + weights.y + weights.z);
}

half3 SampleSides(TEXTURE2D_PARAM(map, mapSampler), float3 position, float3 weights)
{
    return SAMPLE_TEXTURE2D(map, mapSampler, position.zy).rgb * weights.x
        + SAMPLE_TEXTURE2D(map, mapSampler, position.xz).rgb * weights.y
        + SAMPLE_TEXTURE2D(map, mapSampler, position.xy).rgb * weights.z;
}

// Bends the normal with a relief that is projected from three sides as well.
float3 BendBySides(TEXTURE2D_PARAM(map, mapSampler), float3 position, float3 weights, float3 normal, half strength)
{
    half3 x = UnpackNormalScale(SAMPLE_TEXTURE2D(map, mapSampler, position.zy), strength);
    half3 y = UnpackNormalScale(SAMPLE_TEXTURE2D(map, mapSampler, position.xz), strength);
    half3 z = UnpackNormalScale(SAMPLE_TEXTURE2D(map, mapSampler, position.xy), strength);
    return normalize(normal + float3(0, x.y, x.x) * weights.x + float3(y.x, 0, y.y) * weights.y + float3(z.x, z.y, 0) * weights.z);
}

half4 Shade(half3 albedo, float3 normal, Varyings input)
{
    half ambientOcclusion = 1, directOcclusion = 1;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        AmbientOcclusionFactor occlusion = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
        ambientOcclusion = occlusion.indirectAmbientOcclusion;
        directOcclusion = occlusion.directAmbientOcclusion;
    #endif
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
    #else
        float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    #endif
    Light sun = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
    half3 light = AmbientLight(normal) * ambientOcclusion + sun.color * (saturate(dot(normal, sun.direction)) * sun.shadowAttenuation * directOcclusion);
    return half4(MixFog(albedo * light, input.fog), 1);
}

Varyings SurfaceVertex(Attributes input)
{
    Varyings output;
    UNITY_SETUP_INSTANCE_ID(input);
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.fog = ComputeFogFactor(output.positionCS.z);
    return output;
}

float4 ShadowVertex(Attributes input) : SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(input);
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, TransformObjectToWorldNormal(input.normalOS), _LightDirection)));
}

half4 ShadowFragment() : SV_Target
{
    return 0;
}

half4 DepthFragment(Varyings input) : SV_Target
{
    return input.positionCS.z;
}

half4 NormalsFragment(Varyings input) : SV_Target
{
    return half4(NormalizeNormalPerPixel(input.normalWS), 0);
}
#endif
