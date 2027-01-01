#ifndef SLIME_DEPTH_PASSES_INCLUDED
#define SLIME_DEPTH_PASSES_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS   : TEXCOORD0;
};

DepthVaryings SlimeDepthVertex(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);

    float3 positionOS = input.positionOS.xyz;
    float3 normalOS = input.normalOS;
#if defined(SLIME_NORMALS_PASS)
    uint partner;
    float share, hole;
    ApplySlimeDeformation(SLIME_INDEX, positionOS, normalOS, partner, share, hole);
#elif defined(SLIME_SHADOW_PASS)
    ApplySlimeDeformation(SLIME_INDEX, positionOS, normalOS, false);
#else
    // Has to match the visible surface exactly.
    ApplySlimeDeformation(SLIME_INDEX, positionOS, normalOS, true);
#endif
    float3 positionWS = TransformObjectToWorld(positionOS);
    output.normalWS = TransformObjectToWorldNormal(normalOS);

#if defined(SLIME_SHADOW_PASS)
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirection = normalize(_LightPosition - positionWS);
    #else
    float3 lightDirection = _LightDirection;
    #endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, output.normalWS, lightDirection)));
#else
    output.positionCS = TransformWorldToHClip(positionWS);
#endif
    return output;
}

half4 SlimeDepthFragment(DepthVaryings input) : SV_Target
{
#if defined(SLIME_NORMALS_PASS)
    return half4(PackNormalWSToTexture(normalize(input.normalWS)), 0.0);
#else
    return input.positionCS.z;
#endif
}

#endif
