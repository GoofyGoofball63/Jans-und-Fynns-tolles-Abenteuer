Shader "Slime/Smear"
{
    // Draws an object again with the slime of SlimeSmears.cs on it. Shows nothing away from the smears.
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 0.82
        _Roughness ("Highlight Roughness", Range(0.08, 0.6)) = 0.16
        _StudioReflection ("Studio Reflection", Range(0, 2)) = 0.26
        _Thickness ("Visible Thickness (m)", Range(0, 0.15)) = 0.035
        _Edge ("Drying Edge", Range(0.02, 0.5)) = 0.14
    }

    SubShader
    {
        // Before the transparent slimes, like the film on the floor.
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-50"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Smear"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SmearVertex
            #pragma fragment SmearFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "SlimeGloss.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Opacity;
                half _Roughness;
                half _StudioReflection;
                half _Thickness;
                half _Edge;
            CBUFFER_END

            // Same number as in SlimeSmears.cs.
            #define MAX_SMEARS 16
            float4 _SmearPlaces[MAX_SMEARS]; // xyz: middle, w: radius
            float4 _SmearNormals[MAX_SMEARS]; // xyz: away from the surface, w: random number
            float4 _SmearColors[MAX_SMEARS]; // a: 1 wet, 0 dry
            float _SmearAges[MAX_SMEARS];
            int _SmearCount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings SmearVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float Hash(float3 cell)
            {
                cell = frac(cell * float3(0.1031, 0.1030, 0.0973));
                cell += dot(cell, cell.yzx + 33.33);
                return frac((cell.x + cell.y) * cell.z);
            }

            // Smooth noise in space from -1 to 1, so it fits around corners.
            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = p - cell;
                f = f * f * (3.0 - 2.0 * f);
                float4 low = float4(Hash(cell), Hash(cell + float3(1, 0, 0)), Hash(cell + float3(0, 1, 0)), Hash(cell + float3(1, 1, 0)));
                float4 high = float4(Hash(cell + float3(0, 0, 1)), Hash(cell + float3(1, 0, 1)), Hash(cell + float3(0, 1, 1)), Hash(cell + float3(1, 1, 1)));
                float4 x = lerp(low, high, f.z);
                float2 y = lerp(x.xy, x.zw, f.y);
                return lerp(y.x, y.y, f.x) * 2.0 - 1.0;
            }

            // Drops that run down an upright side. Lengths in metres, seen from the middle of the smear.
            float Runs(float3 offset, float3 normal, float radius, float seed, float age)
            {
                const float spacing = 0.085;
                float across = dot(offset, normalize(cross(normal, float3(0, 1, 0))));
                float cell = floor(across / spacing);
                float3 random = float3(Hash(float3(cell, seed, 1.0)), Hash(float3(cell, seed, 2.0)), Hash(float3(cell, seed, 3.0)));
                float middle = (cell + 0.35 + 0.3 * random.x) * spacing;
                float inside = 1.0 - middle * middle / (radius * radius * 0.7);
                if (inside <= 0.0 || random.z < 0.35)
                {
                    return 0.0;
                }

                float end = radius * sqrt(inside) * (0.5 + (0.35 + 1.1 * random.y) * (1.0 - exp(-age * 0.45)));
                float down = -offset.y;
                float width = lerp(0.011, 0.02, random.x) * (1.0 + 0.55 * smoothstep(end * 0.6, end, down));
                float2 away = float2(across - middle, max(down - end, 0.0)) / width;
                return down > 0.0 ? 0.75 * saturate(1.0 - dot(away, away)) : 0.0;
            }

            // Height of the slime at a place. Also mixes the colours of smears that overlap.
            float Slime(float3 position, float3 normal, out half3 color)
            {
                float highest = 0.0, weights = 1e-4;
                half3 sum = 0.0;
                for (int i = 0; i < _SmearCount; i++)
                {
                    float radius = _SmearPlaces[i].w;
                    float3 offset = position - _SmearPlaces[i].xyz;
                    if (dot(offset, offset) > radius * radius * 4.84)
                    {
                        continue;
                    }

                    float3 towards = _SmearNormals[i].xyz;
                    float seed = _SmearNormals[i].w;
                    // Colliders are often a bit larger than what is visible, so depth counts less.
                    float depth = dot(offset, towards);
                    float3 flat = offset - towards * depth;
                    float away = sqrt(dot(flat, flat) + depth * depth * 0.4) / radius;
                    float age = _SmearAges[i];
                    float lumps = Noise(position * (2.1 / radius) + seed) * 0.3 + Noise(position * (5.3 / radius) - seed) * 0.14;
                    float height = saturate(1.1 - away * (1.25 - 0.25 * saturate(age * 8.0)) + lumps);
                    // Little splashes around it.
                    height = max(height, saturate((Noise(position * (7.0 / radius) + seed * 2.0) - 0.42) * 2.2) * step(away, 1.45));
                    if (abs(towards.y) < 0.75 && abs(depth) < radius)
                    {
                        height = max(height, Runs(offset, towards, radius, seed, age));
                    }

                    // Not through to the other side.
                    height *= _SmearColors[i].a * smoothstep(-0.35, 0.1, dot(normal, towards));
                    highest = max(highest, height);
                    float weight = height * height;
                    weights += weight;
                    sum += _SmearColors[i].rgb * weight;
                }

                color = sum / weights;
                return highest;
            }

            // Round shoulder at the edge like a drop held by surface tension, nearly flat further in.
            float Bulge(float wet)
            {
                float t = saturate((wet - _Edge) / 0.42);
                return sqrt(t * (2.0 - t));
            }

            half4 SmearFragment(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                half3 slime, unused;
                float wet = Slime(input.positionWS, normal, slime);
                float width = max(fwidth(wet), 0.004);
                half cover = smoothstep(_Edge, _Edge + width * 1.5, wet);
                clip(cover - 0.004);

                const float e = 0.008;
                float3 side = normalize(cross(normal, abs(normal.y) > 0.9 ? float3(1, 0, 0) : float3(0, 1, 0)));
                float3 along = cross(normal, side);
                float bulge = Bulge(wet);
                float height = bulge + wet * 0.5;
                float wetSide = Slime(input.positionWS + side * e, normal, unused);
                float wetAlong = Slime(input.positionWS + along * e, normal, unused);
                float2 slope = clamp((float2(Bulge(wetSide) + wetSide * 0.5, Bulge(wetAlong) + wetAlong * 0.5) - height) * (_Thickness / e), -1.4, 1.4);
                float3 normalWS = normalize(normal - side * slope.x - along * slope.y);

                // Thick gel swallows more light and turns deeper, thin gel glows.
                half3 gel = lerp(slime * 1.12 + 0.05, slime * lerp(slime, 1.0, 0.55), bulge * 0.75);
                half3 diffuse, gloss;
                ShadeWetGel(input.positionWS, normalWS, input.positionCS, _Roughness, _StudioReflection, diffuse, gloss);
                half alpha = cover * _Opacity * lerp(0.55, 1.0, bulge);
                half3 color = BlendDistanceFog(gel * diffuse, input.positionCS) * alpha + gloss * cover;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
