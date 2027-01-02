// Meadow with paths painted into it. The path map stores the distance to the edge of the nearest path instead of a picture,
// so edges stay sharp close up and all paths flow into each other.
Shader "Laboratory/Ground"
{
    Properties
    {
        _GrassMap ("Grass", 2D) = "white" {}
        _GrassColor ("Grass colour", Color) = (0.55, 0.73, 0.33, 1)
        _GrassSize ("Grass size (m)", Float) = 3
        _GravelMap ("Gravel", 2D) = "white" {}
        [Normal] _GravelRelief ("Gravel relief", 2D) = "bump" {}
        _GravelColor ("Gravel colour", Color) = (0.82, 0.73, 0.55, 1)
        _RutColor ("Colour of the ruts", Color) = (0.7, 0.6, 0.43, 1)
        _GravelSize ("Gravel size (m)", Float) = 1.6
        [NoScaleOffset] _PathMap ("Paths: R distance to the edge, G ruts", 2D) = "black" {}
        _PathArea ("Area of the path map: x, z, width, length", Vector) = (0, 0, 1, 1)
        _PathRange ("Largest stored distance (m)", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "NaturalSurface.hlsl"

        TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
        TEXTURE2D(_GravelMap); SAMPLER(sampler_GravelMap);
        TEXTURE2D(_GravelRelief); SAMPLER(sampler_GravelRelief);
        TEXTURE2D(_PathMap); SAMPLER(sampler_PathMap);

        CBUFFER_START(UnityPerMaterial)
            half4 _GrassColor;
            half4 _GravelColor;
            half4 _RutColor;
            float4 _PathArea;
            float _GrassSize;
            float _GravelSize;
            float _PathRange;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            half4 Fragment(Varyings input) : SV_Target
            {
                float3 position = input.positionWS;
                float3 normal = normalize(input.normalWS);
                float3 weights = SideWeights(normal);

                // A second, larger and turned layer hides that the texture repeats.
                half3 grass = SampleSides(TEXTURE2D_ARGS(_GrassMap, sampler_GrassMap), position / _GrassSize, weights);
                float3 turned = float3(position.x * 0.8 - position.z * 0.6, position.y, position.x * 0.6 + position.z * 0.8);
                grass = lerp(grass, SampleSides(TEXTURE2D_ARGS(_GrassMap, sampler_GrassMap), turned / (_GrassSize * 2.7), weights), 0.4);
                half broad = Noise(position.xz * 0.07) * 0.6 + Noise(position.xz * 0.23) * 0.4;
                half3 albedo = grass * _GrassColor.rgb * lerp(half3(0.84, 0.9, 0.86), half3(1.12, 1.06, 0.98), broad);

                float2 map = (position.xz - _PathArea.xy) / _PathArea.zw;
                half2 path = all(map > 0 && map < 1) ? SAMPLE_TEXTURE2D(_PathMap, sampler_PathMap, map).rg : half2(0, 0);
                // Positive on the path. Noise frays the edge a little.
                float inside = (path.r - 0.5) * 2 * _PathRange + (Noise(position.xz * 2.3) - 0.5) * 0.22 + (Noise(position.xz * 9) - 0.5) * 0.09;
                half gravel = smoothstep(-0.05, 0.05, inside);
                // Trodden grass next to the path.
                albedo *= lerp(half3(1, 1, 1), half3(0.96, 0.87, 0.74), smoothstep(-0.5, 0, inside) * 0.6);
                if (gravel > 0)
                {
                    half3 stones = SAMPLE_TEXTURE2D(_GravelMap, sampler_GravelMap, position.xz / _GravelSize).rgb;
                    half3 tone = lerp(_GravelColor.rgb, _RutColor.rgb, path.g * 0.85) * lerp(0.9, 1.06, Noise(position.xz * 0.6));
                    // The rim is a bit darker, as if the path lay lower than the grass.
                    tone *= lerp(0.8, 1, smoothstep(0, 0.3, inside));
                    albedo = lerp(albedo, stones * tone, gravel);
                    half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_GravelRelief, sampler_GravelRelief, position.xz / _GravelSize), 0.7 * gravel);
                    normal = normalize(normal + float3(bump.x, 0, bump.y));
                }

                return Shade(albedo, normal, input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            ENDHLSL
        }
    }
}
