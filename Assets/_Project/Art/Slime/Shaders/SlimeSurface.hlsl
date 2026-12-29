#ifndef SLIME_SURFACE_INCLUDED
#define SLIME_SURFACE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
#include "SlimeGloss.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 baked      : COLOR; // r: thickness, g: ambient occlusion
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    float3 restOS     : TEXCOORD2; // undeformed position: face, bubbles and gradients stick to the body
    float3 restNormal : TEXCOORD3;
    float3 baked      : TEXCOORD4; // r: thickness, g: occlusion, b: height for the colour gradient
    // Look of the gel, already mixed with that of a slime it is stuck to.
    half4 body        : TEXCOORD5; // a: clarity
    half4 deep        : TEXCOORD6; // a: share of the other slime, 0.5 where they meet
    half4 glow        : TEXCOORD7; // a: above 0 inside the joined body
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

Varyings SlimeVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);

    float3 positionOS = input.positionOS.xyz;
    float3 normalOS = input.normalOS;
    output.restOS = positionOS;
    output.restNormal = normalOS;
    uint partner;
    float share, hole;
    ApplySlimeDeformation(SLIME_INDEX, positionOS, normalOS, partner, share, hole);
    SlimeColors own = LoadSlimeColors(SLIME_INDEX);
    SlimeColors other = LoadSlimeColors(partner);
    output.body = half4(lerp(own.body, other.body, share), lerp(own.clarity, other.clarity, share));
    output.deep = half4(lerp(own.deep, other.deep, share), share);
    output.glow = half4(lerp(own.glow, other.glow, share), hole);

    output.positionWS = TransformObjectToWorld(positionOS);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(normalOS);
    // At the seam both sides have to agree, so there they use the same height and neutral baked values.
    float scale = _SlimeInstances[SLIME_INDEX].grabPull.w;
    float seamHeight = positionOS.y * scale / max(lerp(scale, _SlimeInstances[partner].grabPull.w, 0.5), 1e-3);
    float joined = share * 2.0;
    output.baked = float3(lerp(input.baked.rg, float2(0.6, 0.92), joined), lerp(input.positionOS.y, seamHeight, joined));

    // Drawn out to a strand, both lobes are coloured like the two slimes they are about to become.
    SlimeInstance slime = _SlimeInstances[SLIME_INDEX];
    if (slime.lobes.x > 0.001)
    {
        float3 ball;
        StrandSlime(input.positionOS.xyz, slime, ball);
        output.restOS = lerp(output.restOS, ball, slime.lobes.x);
        output.restNormal = lerp(output.restNormal, normalize(ball - SlimeCenter), slime.lobes.x);
        output.baked = lerp(output.baked, float3(0.6, 0.92, ball.y), slime.lobes.x);
    }

    return output;
}

// ------------------------------------------------------------------ face

float FillMask(float signedDistance)
{
    float width = max(fwidth(signedDistance), 1e-5);
    return saturate(0.5 - signedDistance / width);
}

float EllipseDistance(float2 p, float2 radius)
{
    float k0 = length(p / radius);
    float k1 = length(p / (radius * radius));
    return k0 * (k0 - 1.0) / max(k1, 1e-4);
}

struct SlimeFaceSurface
{
    half3 color;
    half mask;     // 1 where the opaque face covers the gel
    half blush;
    half emission; // painted eye highlights keep some brightness in the dark
    float2 dome;   // extra normal tilt that makes the eyes read as glossy beads
};

SlimeFaceSurface EvaluateSlimeFace(float3 rest, uint index)
{
    SlimeFaceSurface face = (SlimeFaceSurface)0;
    float4 mood = _SlimeInstances[index].mood;
    if (rest.z < 0.12 || mood.z < 0.5)
        return face;

    float4 controls = _SlimeInstances[index].face;
    float4 expression = _SlimeInstances[index].expression;
    float2 look = controls.zw;

    // Face coordinates run left to right as the viewer sees them.
    float2 p = float2(-rest.x, rest.y) - look * float2(0.030, 0.022);
    float side = p.x < 0.0 ? -1.0 : 1.0;
    float2 eye = p - float2(side * _FaceLayout.x, _FaceLayout.y);
    float happy = max(mood.x, step(1.5, expression.w) * step(0.0, p.x));
    float closed = saturate(max(controls.x, happy));

    // Closing flattens the eye into a curved lash line: down for a blink, up for a happy squint.
    float2 eyeRadius = float2(0.062, lerp(0.086, 0.0115, closed)) * lerp(expression.y, 1.0, closed);
    float bow = lerp(6.5, -8.5, happy) * closed;
    float2 bent = eye - float2(0.0, bow * (eye.x * eye.x - 0.0016));
    bent.x *= lerp(1.0, 0.85, closed);
    float eyeDistance = EllipseDistance(bent, eyeRadius);
    float eyeMask = FillMask(eyeDistance);
    // Upper lid: level when sleepy, down towards the nose when angry, towards the cheek when sad.
    float lid = lerp(0.12, 0.0, expression.z) - abs(mood.w) * 0.055 + side * eye.x * mood.w * 0.75;
    eyeMask *= lerp(FillMask(eye.y - lid), 1.0, closed);

    float eyeHeight = saturate(eye.y / 0.086 * 0.5 + 0.5);
    half3 eyeColor = lerp(_EyeColor.rgb * 2.6 + _SlimeInstances[index].body.rgb * 0.16, _EyeColor.rgb, smoothstep(0.02, 0.62, eyeHeight));
    float2 glint = eye - look * float2(0.010, 0.008);
    float sparkle = FillMask(EllipseDistance(glint - float2(-0.019, 0.034), float2(0.0215, 0.0255)));
    sparkle = max(sparkle, 0.75 * FillMask(EllipseDistance(glint - float2(0.020, -0.036), float2(0.0105, 0.0115))));
    sparkle *= 1.0 - smoothstep(0.15, 0.5, closed);
    eyeColor = lerp(eyeColor, half3(1.0, 1.0, 1.0), sparkle);

    float2 mouth = p - float2(0.0, _FaceLayout.z);
    float open = saturate(controls.y);
    float halfWidth = lerp(0.046, 0.054, open);
    float across = mouth.x / halfWidth;
    float smile = expression.x;
    mouth.y += min(smile, 0.0) * 0.016;
    float upper = lerp(9.0, 2.0, open) * smile * mouth.x * mouth.x;
    float lower = 9.0 * smile * mouth.x * mouth.x - open * 0.082 * saturate(1.0 - across * across);
    float mouthDistance = max(max(mouth.y - upper, lower - mouth.y), abs(mouth.x) - halfWidth) - 0.0085;
    float mouthMask = FillMask(mouthDistance);
    float tongue = FillMask(EllipseDistance(mouth - float2(0.0, -0.078), float2(0.036, 0.034))) * smoothstep(0.35, 0.7, open);
    half3 mouthColor = lerp(_EyeColor.rgb * 1.6, half3(0.95, 0.30, 0.36), tongue);

    float2 cheek = (p - float2(side * (_FaceLayout.x + 0.128), _FaceLayout.w)) / float2(0.072, 0.044);

    face.mask = max(eyeMask, mouthMask);
    face.color = lerp(mouthColor, eyeColor, eyeMask);
    face.emission = sparkle * eyeMask;
    face.dome = eyeMask * (1.0 - closed) * float2(eye.x / 0.062, eye.y / 0.086);
    face.blush = exp(-dot(cheek, cheek) * 1.3) * mood.y;
    return face;
}

// ------------------------------------------------------------------ gel interior

static const float4 SlimeBubbles[8] =
{
    float4(-0.28, 0.30,  0.24, 0.040),
    float4( 0.33, 0.58,  0.10, 0.030),
    float4( 0.10, 0.80,  0.12, 0.024),
    float4( 0.36, 0.22,  0.22, 0.026),
    float4(-0.34, 0.62, -0.06, 0.034),
    float4(-0.14, 0.74,  0.18, 0.018),
    float4( 0.05, 0.24, -0.30, 0.044),
    float4(-0.16, 0.24,  0.30, 0.020)
};

// Follows the refracted view ray through the undeformed body. This gives real parallax without
// transparency, so stacked slimes never run into sorting problems.
half3 EvaluateInterior(float3 origin, float3 direction, float3 lightDirection, half3 glow, float phase, out float core, out float pool)
{
    float3 toCenter = SlimeCenter - origin;
    float closest = max(dot(toCenter, direction), 0.0);
    float3 offset = (origin + direction * closest - SlimeCenter) / float3(0.42, 0.34, 0.42);
    core = exp(-dot(offset, offset) * 1.5);

    // The body works like a lens and gathers the main light on the far side.
    float3 focus = SlimeCenter + float3(0.0, -0.06, 0.0) - lightDirection * float3(0.30, 0.20, 0.30);
    float3 toFocus = focus - origin;
    float3 focusMiss = toFocus - direction * max(dot(toFocus, direction), 0.0);
    pool = exp(-dot(focusMiss, focusMiss) * 15.0);

    half3 bubbles = 0.0;
    for (int i = 0; i < 8; i++)
    {
        float4 bubble = SlimeBubbles[i];
        float drift = phase * 0.60 + i * 1.9;
        float3 center = bubble.xyz + float3(sin(drift), sin(drift * 2.0 + i), cos(drift)) * float3(0.012, 0.020, 0.012);
        float3 toBubble = center - origin;
        float t = dot(toBubble, direction);
        float3 miss = direction * t - toBubble;
        float r = length(miss) / bubble.w;
        float edge = max(fwidth(r), 0.02);
        float inside = smoothstep(1.0, 1.0 - edge * 1.5, r) * step(0.0, t);
        float rim = inside * r * r * r;
        float glint = smoothstep(0.34, 0.12, length(miss / bubble.w - float3(-0.32, 0.42, 0.0)));
        bubbles += (glow * (rim * 0.75 + inside * 0.10) + glint * inside * 0.75) * exp(-t * 2.4);
    }
    return bubbles;
}

// ------------------------------------------------------------------ lighting

struct SlimeSurfaceData
{
    half3 albedo;
    half3 scatter;
    half thickness;
    half face;
    half gloss;
};

half3 ShadeLight(Light light, float3 normalWS, float3 glossNormalWS, float3 viewWS, SlimeSurfaceData surface)
{
    float3 l = light.direction;
    half nDotL = dot(normalWS, l);

    // Gel lets light bleed around the terminator and through its own shadow.
    half wrapped = saturate((nDotL + _Scatter) / (1.0 + _Scatter));
    wrapped *= wrapped;
    half solidLight = saturate(nDotL);
    half shadow = light.shadowAttenuation;
    half3 diffuse = surface.albedo * lerp(wrapped, solidLight, surface.face) * lerp(shadow, 1.0, 0.18 * (1.0 - surface.face));

    half thin = 1.0 - surface.thickness;
    half through = pow(saturate(dot(viewWS, -normalize(l + normalWS * 0.45))), 3.0) * (0.35 + thin);
    half focus = saturate(-nDotL * 0.75 + 0.25); // light gathered on the far side, like a lit gummy bear
    half3 transmitted = surface.scatter * (through * 1.1 + focus * focus * 0.55) * _Translucency * lerp(shadow, 1.0, 0.45) * (1.0 - surface.face);

    float3 h = normalize(l + viewWS);
    half nDotH = saturate(dot(glossNormalWS, h));
    half lDotH = saturate(dot(l, h));
    half specular = SpecularLobe(nDotH, lDotH, _Roughness) * 0.045;
#if !defined(_SLIME_LOW)
    specular += SpecularLobe(nDotH, lDotH, 0.42) * 0.022;
#endif
    specular = min(specular, 6.0) * saturate(dot(glossNormalWS, l) * 4.0) * shadow * surface.gloss;

    // Strongly coloured light keeps its tint in the highlights but must not swallow the colour of the gel.
    half3 bodyLight = lerp(light.color, Luminance(light.color).xxx, _HueProtection * (1.0 - surface.face));
    return ((diffuse + transmitted) * bodyLight + specular * light.color) * light.distanceAttenuation;
}

#if defined(_SLIME_LOW)
static const bool SlimeIsTransparent = false;
#else
static const bool SlimeIsTransparent = true;
#endif

half4 SlimeFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
#if !defined(_SLIME_LOW)
    clip(0.06 - input.glow.a);
#endif

    float3 normalWS = normalize(input.normalWS);
    float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half nDotV = saturate(dot(normalWS, viewWS));
    half fresnel = pow(1.0 - nDotV, 4.0);

    uint index = SLIME_INDEX;
    half3 body = input.body.rgb;
    half3 deep = input.deep.rgb;
    half3 glow = input.glow.rgb;
    half clarity = input.body.a;
    float phase = _SlimeInstances[index].wave.w;
    // No rim light inside the bridge between two slimes.
    fresnel *= 1.0 - input.deep.a * 1.6;
    float3 rest = input.restOS;
    float height = saturate(input.baked.b / SlimeHeight);
    half apart = saturate(1.0 - input.deep.a * 2.0);
    half thickness = input.baked.r;
    half occlusion = input.baked.g;

    // Vertical gradient, broken up by slow large-scale colour drift.
    float variation = 0.0;
#if !defined(_SLIME_LOW)
    variation = sin(rest.x * 3.7 + rest.y * 2.3 + 0.8) * sin(rest.z * 3.1 - rest.y * 4.1 + 2.1) * 0.11 * apart;
#endif
    float gradient = height + variation;
    half3 gel = lerp(deep, body, smoothstep(-0.12, 0.46, gradient));
    gel = lerp(gel, glow, smoothstep(0.55, 1.12, gradient) * 0.62);

    SlimeFaceSurface face = EvaluateSlimeFace(rest, index);
    half3 inner = 0.0;

#if defined(_SLIME_HIGH)
    float3 viewOS = normalize(TransformWorldToObjectDir(viewWS));
    // Refract through a smoothed-out body, otherwise folds and arms smear the bubbles.
    float3 restNormal = normalize(input.restNormal + normalize(rest - SlimeCenter) * 1.5);
    float3 inside = refract(-viewOS, restNormal, 0.78);
    float3 lightOS = normalize(TransformWorldToObjectDir(_MainLightPosition.xyz));
    float core, pool;
    inner = EvaluateInterior(rest, inside, lightOS, glow, phase, core, pool);
    core *= apart;
    inner *= clarity;
    inner += lerp(glow, body, 0.35) * pool * 0.55 * _Translucency;
    inner *= apart;
    gel = lerp(gel, glow, core * 0.16);
    gel = lerp(gel, deep, saturate(thickness * nDotV - core * 0.5) * 0.35);
#elif defined(_SLIME_MEDIUM)
    gel = lerp(gel, glow, nDotV * nDotV * 0.16);
#endif
    // Thin gel at the silhouette picks up more light and looks see-through.
    gel = lerp(gel, glow, fresnel * 0.38 * _RimStrength);

    half blush = face.blush * (1.0 - face.mask);
    gel = lerp(gel, _BlushColor.rgb, blush * 0.62);

    SlimeSurfaceData surface;
    surface.albedo = lerp(gel, face.color, face.mask);
    surface.scatter = lerp(glow, gel, 0.4);
    surface.thickness = thickness;
    surface.face = face.mask;
    // Foam scatters light in countless tiny bubbles: whiter, softer, hardly any mirror.
    half foam = (1.0 - clarity) * (1.0 - face.mask);
    surface.albedo = lerp(surface.albedo, lerp(surface.albedo, half3(1.0, 1.0, 1.0), 0.22), foam);
    surface.gloss = lerp(1.0, 0.45, foam);

    float3 glossNormal = normalWS;
#if !defined(_SLIME_LOW)
    float3 rightWS = -TransformObjectToWorldDir(float3(1.0, 0.0, 0.0));
    float3 upWS = TransformObjectToWorldDir(float3(0.0, 1.0, 0.0));
    glossNormal = normalize(normalWS + (rightWS * face.dome.x + upWS * face.dome.y) * 0.35);
#endif

    InputData inputData = (InputData)0; // read by the URP light loop macros
    inputData.positionWS = input.positionWS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = viewWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData.normalizedScreenSpaceUV, occlusion, SlimeIsTransparent);
    half4 shadowMask = half4(1.0, 1.0, 1.0, 1.0);
    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS, SlimeIsTransparent);
    uint renderingLayers = GetMeshRenderingLayer();

    Light mainLight = GetMainLight(shadowCoord, input.positionWS, shadowMask, true, SlimeIsTransparent);
    half3 color = 0.0;
    if (IsMatchingLightLayer(mainLight, renderingLayers))
        color += ShadeLight(mainLight, normalWS, glossNormal, viewWS, surface);

#if defined(_ADDITIONAL_LIGHTS)
    #if USE_CLUSTER_LIGHT_LOOP
    // Additional directional lights are stored in front of the clustered punctual lights.
    for (uint directionalIndex = 0u; directionalIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); directionalIndex++)
    {
        Light directional = GetAdditionalLight(directionalIndex, input.positionWS, shadowMask, true);
        if (IsMatchingLightLayer(directional, renderingLayers))
            color += ShadeLight(directional, normalWS, glossNormal, viewWS, surface);
    }
    #endif
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask, true);
        if (IsMatchingLightLayer(light, renderingLayers))
            color += ShadeLight(light, normalWS, glossNormal, viewWS, surface);
    LIGHT_LOOP_END
#endif

    // Coloured ambient light would grey out complementary gel colours, so part of it counts as white.
    half3 ambient = SampleSH(normalWS);
    ambient = lerp(ambient, Luminance(ambient).xxx, _HueProtection);
    half3 ambientThrough = SampleSH(-normalWS);
    half indirect = ao.indirectAmbientOcclusion;
    color += surface.albedo * ambient * indirect;
    color += surface.scatter * (ambient + ambientThrough) * (0.16 * _Translucency) * (1.0 - surface.face) * lerp(indirect, 1.0, 0.5);
    color = max(lerp(Luminance(color).xxx, color, lerp(_Vibrance, 1.0, surface.face)), 0.0);

    // Premultiplied blending: the gel lets the background through, reflections and glow stay at full strength.
    half alpha = 1.0;
#if !defined(_SLIME_LOW)
    alpha = _Opacity + (1.0 - _Opacity) * saturate(thickness * nDotV * 0.5 + fresnel * 0.35);
    alpha = lerp(alpha, 1.0, saturate(face.mask + blush * 0.4 + foam + _SlimeInstances[index].top.y));
    color *= alpha;
#endif

    // Everything below is a reflection or glow, so it follows how bright the scene is.
    half sceneLight = Luminance(ambient) * 1.1 + Luminance(mainLight.color) * (0.25 + 0.35 * mainLight.shadowAttenuation);
    half studioLight = clamp(sceneLight, 0.22, 1.25);

    color += inner * studioLight * (1.0 - surface.face) * (1.0 - fresnel);
    color += glow * fresnel * _RimStrength * studioLight * 0.38 * (1.0 - surface.face) * lerp(indirect, 1.0, 0.3);
    color += face.emission * studioLight * 0.45;

    float3 reflected = reflect(-viewWS, glossNormal);
    half reflectance = surface.gloss * (0.045 + 0.75 * fresnel) * lerp(indirect, 1.0, 0.25);
#if defined(_SLIME_LOW)
    color += SampleSH(reflected) * reflectance * 0.6;
#else
    color += GlossyEnvironmentReflection(reflected, input.positionWS, 0.16, 1.0, inputData.normalizedScreenSpaceUV, true) * reflectance;
#endif
    float3 reflectedVS = TransformWorldToViewDir(reflected);
    color += StudioReflection(reflectedVS) * surface.gloss * _StudioReflection * studioLight * lerp(half3(1.0, 1.0, 1.0), glow, 0.12);

    color = BlendDistanceFog(color / alpha, input.positionCS) * alpha;
    return half4(color, alpha);
}

#endif
