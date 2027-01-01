#ifndef SLIME_GLOSS_INCLUDED
#define SLIME_GLOSS_INCLUDED

// Highlights shared by the slimes, their film on the floor and flying droplets.
// Needs URP's Lighting.hlsl to be included first.

half SpecularLobe(half nDotH, half lDotH, half roughness)
{
    // Same GGX approximation as URP's DirectBRDFSpecular.
    float a2 = roughness * roughness * roughness * roughness;
    float d = nDotH * nDotH * (a2 - 1.0) + 1.00001;
    return a2 / (d * d * max(0.1, lDotH * lDotH) * (roughness * roughness * 4.0 + 2.0));
}

// Soft studio windows fixed to the camera. They keep the slime glossy where the scene has nothing to reflect.
half StudioReflection(float3 reflectedVS)
{
    float2 q = reflectedVS.xy / max(1.0 + reflectedVS.z, 0.15);
    float2 key = q - float2(-0.52, 0.72);
    key = float2(key.x * 0.86 + key.y * 0.50, key.y * 0.86 - key.x * 0.50);
    float2 box = abs(key) - float2(0.17, 0.075);
    float keyDistance = length(max(box, 0.0)) + min(max(box.x, box.y), 0.0) - 0.075;
    float2 fill = q - float2(0.80, 0.30);
    float fillDistance = length(fill / float2(0.075, 0.20)) - 1.0;
    float under = smoothstep(0.65, 1.15, length(q)) * smoothstep(-0.25, -0.95, q.y);
    return smoothstep(0.045, -0.035, keyDistance) + smoothstep(0.35, -0.45, fillDistance) * 0.32 + under * 0.16;
}

void AddWetLight(Light light, float3 normalWS, float3 viewWS, half roughness, inout half3 diffuse, inout half3 gloss)
{
    half nDotL = dot(normalWS, light.direction);
    half wrapped = saturate(nDotL * 0.7 + 0.3);
    float3 h = normalize(light.direction + viewWS);
    half specular = SpecularLobe(saturate(dot(normalWS, h)), saturate(dot(light.direction, h)), roughness) * 0.045;
    diffuse += light.color * (light.distanceAttenuation * wrapped * lerp(0.2, 1.0, light.shadowAttenuation));
    gloss += light.color * (light.distanceAttenuation * light.shadowAttenuation * min(specular, 5.0) * saturate(nDotL * 4.0));
}

// Lighting of gel without the interior of a whole slime.
// diffuse: light to multiply with the gel colour. gloss: reflections to add on top.
void ShadeWetGel(float3 positionWS, float3 normalWS, float4 positionCS, half roughness, half studio, out half3 diffuse, out half3 gloss)
{
    float3 viewWS = GetWorldSpaceNormalizeViewDir(positionWS);
    InputData inputData = (InputData)0; // read by the URP light loop macros
    inputData.positionWS = positionWS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = viewWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);

    half3 ambient = SampleSH(normalWS);
    diffuse = ambient;
    gloss = 0.0;

    Light mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS, true));
    AddWetLight(mainLight, normalWS, viewWS, roughness, diffuse, gloss);

#if defined(_ADDITIONAL_LIGHTS)
    #if USE_CLUSTER_LIGHT_LOOP
    for (uint directionalIndex = 0u; directionalIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); directionalIndex++)
        AddWetLight(GetAdditionalLight(directionalIndex, positionWS), normalWS, viewWS, roughness, diffuse, gloss);
    #endif
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        AddWetLight(GetAdditionalLight(lightIndex, positionWS), normalWS, viewWS, roughness, diffuse, gloss);
    LIGHT_LOOP_END
#endif

    half fresnel = pow(1.0 - saturate(dot(normalWS, viewWS)), 4.0);
    half sceneLight = Luminance(ambient) * 1.1 + Luminance(mainLight.color) * (0.25 + 0.35 * mainLight.shadowAttenuation);
    float3 reflected = reflect(-viewWS, normalWS);
    gloss += SampleSH(reflected) * (0.04 + 0.35 * fresnel);
    gloss += StudioReflection(TransformWorldToViewDir(reflected)) * studio * clamp(sceneLight, 0.22, 1.25);
}

#endif
