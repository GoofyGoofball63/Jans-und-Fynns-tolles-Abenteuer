// Rocks with moss on everything that points upwards.
Shader "Laboratory/Rock"
{
    Properties
    {
        _BaseMap ("Stone", 2D) = "white" {}
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _BaseColor ("Stone colour", Color) = (0.66, 0.63, 0.57, 1)
        _Size ("Size of the texture (m)", Float) = 3
        _MossMap ("Moss", 2D) = "white" {}
        _MossColor ("Moss colour", Color) = (0.48, 0.64, 0.28, 1)
        _Moss ("Amount of moss", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "NaturalSurface.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MossMap); SAMPLER(sampler_MossMap);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _MossColor;
            float _Size;
            half _Moss;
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
                float3 normal = normalize(input.normalWS);
                float3 weights = SideWeights(normal);
                float3 position = input.positionWS / _Size;
                half3 albedo = SampleSides(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), position, weights) * _BaseColor.rgb;
                float3 bent = BendBySides(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), position, weights, normal, 0.8);

                float patches = Noise(input.positionWS.xz * 0.9) * 0.5 + Noise(input.positionWS.xz * 3.7 + input.positionWS.y) * 0.3;
                half moss = smoothstep(0.02, 0.14, normal.y + patches * 0.55 - lerp(1.35, 0.75, _Moss));
                half3 green = SampleSides(TEXTURE2D_ARGS(_MossMap, sampler_MossMap), input.positionWS * 0.5, weights) * _MossColor.rgb;
                return Shade(lerp(albedo, green, moss), lerp(bent, normal, moss), input);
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
