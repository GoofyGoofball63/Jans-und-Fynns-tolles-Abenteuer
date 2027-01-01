Shader "Slime/Jelly"
{
    Properties
    {
        [Header(Gel Colours)]
        _BodyColor ("Body", Color) = (0.06, 0.80, 0.55, 1)
        _DeepColor ("Deep (base and core shade)", Color) = (0.01, 0.32, 0.78, 1)
        _GlowColor ("Glow (tip, rim, scattering)", Color) = (0.62, 1.0, 0.45, 1)

        [Header(Gel Look)]
        _Opacity ("Opacity (High and Medium)", Range(0.3, 1)) = 0.7
        _Roughness ("Highlight Roughness", Range(0.08, 0.6)) = 0.17
        _Scatter ("Soft Light Wrap", Range(0, 1)) = 0.5
        _Translucency ("Translucency", Range(0, 2)) = 1
        _RimStrength ("Rim Strength", Range(0, 2)) = 1
        _StudioReflection ("Studio Reflection", Range(0, 2)) = 0.8

        _HueProtection ("Keep Hue in Coloured Light", Range(0, 1)) = 0.6
        _Vibrance ("Vibrance", Range(0.5, 1.8)) = 1.25

        [Header(Face)]
        _EyeColor ("Eyes and Mouth", Color) = (0.045, 0.022, 0.085, 1)
        _BlushColor ("Blush", Color) = (1.0, 0.36, 0.46, 1)
        _FaceLayout ("Eye X, Eye Y, Mouth Y, Cheek Y", Vector) = (0.185, 0.50, 0.435, 0.415)

        [Header(Quality)]
        [KeywordEnum(High, Medium, Low)] _Slime ("Quality", Float) = 0

        // One draws opaque, OneMinusSrcAlpha lets the background through.
        [Enum(Opaque, 0, Transparent, 10)] _DstBlend ("Blending", Float) = 0

        // Entry in the buffer of SlimeWorld.
        [HideInInspector] _SlimeIndex ("Index", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #pragma target 4.5
        #pragma shader_feature_local _SLIME_HIGH _SLIME_MEDIUM _SLIME_LOW
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BodyColor;
            half4 _DeepColor;
            half4 _GlowColor;
            half4 _EyeColor;
            half4 _BlushColor;
            float4 _FaceLayout;
            half _Opacity;
            half _Roughness;
            half _Scatter;
            half _Translucency;
            half _RimStrength;
            half _StudioReflection;
            half _HueProtection;
            half _Vibrance;
        CBUFFER_END

        #include "SlimeDeformation.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One [_DstBlend]
            ZWrite On

            HLSLPROGRAM
            #pragma vertex SlimeVertex
            #pragma fragment SlimeFragment
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SlimeSurface.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex SlimeDepthVertex
            #pragma fragment SlimeDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define SLIME_SHADOW_PASS
            #include "SlimeDepthPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex SlimeDepthVertex
            #pragma fragment SlimeDepthFragment
            #include "SlimeDepthPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }

            HLSLPROGRAM
            #pragma vertex SlimeDepthVertex
            #pragma fragment SlimeDepthFragment
            #define SLIME_NORMALS_PASS
            #include "SlimeDepthPasses.hlsl"
            ENDHLSL
        }
    }
}
