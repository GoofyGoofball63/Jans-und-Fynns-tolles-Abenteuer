Shader "Slime/Film"
{
    // Draws the slime height map of SlimeFilm.cs as a wet layer on top of the floor meshes.
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 0.78
        _Roughness ("Highlight Roughness", Range(0.08, 0.6)) = 0.16
        _StudioReflection ("Studio Reflection", Range(0, 2)) = 0.26
        _Thickness ("Visible Thickness (m)", Range(0, 0.15)) = 0.05
        _Lumpiness ("Lumpiness", Range(0, 0.4)) = 0.15
        _Waviness ("Surface Waves", Range(0, 0.6)) = 0.24
        _Flow ("Flow Speed", Range(0, 0.5)) = 0.07
        _Edge ("Drying Edge", Range(0.02, 0.5)) = 0.14
        [HideInInspector] _FilmMap ("Film", 2D) = "black" {}
        [HideInInspector] _FilmScroll ("Scroll", Vector) = (0, 0, 0, 0)
        [HideInInspector] _FilmArea ("Area", Vector) = (0, 0, 1, 0)
        [HideInInspector] _FilmWindow ("Window", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        // Drawn before the transparent slimes, so the film shows through them.
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-50"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Film"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FilmVertex
            #pragma fragment FilmFragment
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
                float4 _FilmArea; // xy: corner with the smallest world XZ, z: 1 / size
                float4 _FilmScroll; // xy: how far a belt has carried the film, in metres
                float4 _FilmWindow; // xy: middle of a moving area, z: half its size, 0 if the area stays in place
                half _Opacity;
                half _Roughness;
                half _StudioReflection;
                half _Thickness;
                half _Lumpiness;
                half _Waviness;
                half _Flow;
                half _Edge;
            CBUFFER_END

            TEXTURE2D(_FilmMap); // rgb: gel colour, a: height 0..1
            SAMPLER(sampler_FilmMap);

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

            Varyings FilmVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float2 Hash(float2 cell)
            {
                float3 q = frac(float3(cell.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = p - cell;
                f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = Hash(cell).x;
                float b = Hash(cell + float2(1, 0)).x;
                float c = Hash(cell + float2(0, 1)).x;
                float d = Hash(cell + float2(1, 1)).x;
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y) * 2.0 - 1.0;
            }

            float4 SampleFilm(float2 p)
            {
                return SAMPLE_TEXTURE2D_LOD(_FilmMap, sampler_FilmMap, (p - _FilmArea.xy) * _FilmArea.z, 0);
            }

            // Lumps move slowly through the gel. They also make the outline irregular.
            float Lumps(float2 p)
            {
                float2 drift = float2(_Time.y, -_Time.y * 0.7) * _Flow;
                return (Noise(p * 3.3 + drift) + Noise(p * 8.1 - drift * 2.3) * 0.38) * _Lumpiness;
            }

            // Round shoulder at the edge like a drop held by surface tension, nearly flat further in.
            float Bulge(float wet)
            {
                float t = saturate((wet - _Edge) / 0.42);
                return sqrt(t * (2.0 - t));
            }

            half4 FilmFragment(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz - _FilmScroll.xy;
                if (_FilmWindow.z > 0)
                {
                    // The map repeats, beyond the window it shows slime from the other side.
                    float2 inside = _FilmWindow.z - abs(p - _FilmWindow.xy);
                    clip(min(inside.x, inside.y) - 0.1);
                }

                float4 film = SampleFilm(p);
                clip(film.a - 0.01);

                const float e = 0.018;
                float lumps = Lumps(p);
                float wet = film.a + lumps * saturate(film.a * 3.0);
                float2 aside = float2(SampleFilm(p + float2(e, 0)).a, SampleFilm(p + float2(0, e)).a);
                aside += float2(Lumps(p + float2(e, 0)), Lumps(p + float2(0, e))) * saturate(aside * 3.0);

                float width = max(fwidth(wet), 0.004);
                half upright = smoothstep(0.55, 0.8, normalize(input.normalWS).y);
                half cover = smoothstep(_Edge, _Edge + width * 1.5, wet) * upright;
                clip(cover - 0.004);

                float bulge = Bulge(wet);
                float height = bulge + wet * 0.9;
                float2 heightAside = float2(Bulge(aside.x), Bulge(aside.y)) + aside * 0.9;
                float2 slope = clamp((heightAside - height) * (_Thickness / e), -1.6, 1.6);
                // Slow swells keep wide puddles from looking like flat paint. They only tilt the surface.
                float2 swell = p * 2.3 + float2(_Time.y, _Time.y * 0.6) * _Flow;
                slope += float2(Noise(swell) + Noise(p * 6.7 - swell) * 0.5, Noise(swell + 41.0) + Noise(p * 6.7 - swell + 73.0) * 0.5) * (_Waviness * bulge);
                float3 normalWS = normalize(float3(-slope.x, 1.0, -slope.y));

                // A few trapped bubbles.
                float2 cell = floor(p * 5.5);
                float2 random = Hash(cell);
                float2 toBubble = (p * 5.5 - cell) - (0.25 + 0.5 * Hash(cell + 17.0));
                float ring = length(toBubble) / lerp(0.05, 0.16, random.y);
                float bubble = step(random.x, 0.42) * smoothstep(0.75, 0.95, bulge) * smoothstep(1.0, 0.86, ring);

                // Thick gel swallows more light and turns deeper, thin gel glows.
                half3 gel = lerp(film.rgb * 1.12 + 0.05, film.rgb * lerp(film.rgb, 1.0, 0.55), bulge * 0.75);
                // The shoulder bundles light on the side facing away from the sun and stays darker on the other.
                float2 toLight = _MainLightPosition.xz * rsqrt(max(dot(_MainLightPosition.xz, _MainLightPosition.xz), 1e-4));
                gel *= 1.0 + clamp(dot(slope, toLight), -0.8, 1.0) * 0.32;
                gel *= 1.0 + bubble * (ring * ring * 0.55 - 0.08);

                half3 diffuse, gloss;
                ShadeWetGel(input.positionWS, normalWS, input.positionCS, _Roughness, _StudioReflection, diffuse, gloss);
                half alpha = cover * _Opacity * lerp(0.55, 1.0, bulge);
                half3 color = BlendDistanceFog(gel * diffuse, input.positionCS) * alpha + gloss * cover;
                color += bubble * smoothstep(0.35, 0.1, length(toBubble / lerp(0.05, 0.16, random.y) - float2(-0.35, 0.4))) * 0.35 * diffuse;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
