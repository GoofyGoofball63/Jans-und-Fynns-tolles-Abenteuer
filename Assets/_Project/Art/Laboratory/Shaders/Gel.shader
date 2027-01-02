// Living jelly behind glass: bright at the rim, deep in the middle, with soft highlights. It breathes with the clock of the
// wind, so it rests when the quality is low. For slimes that are only scenery, real ones use the slime shaders.
Shader "Laboratory/Gel"
{
    Properties
    {
        _DeepColor ("Colour in the middle", Color) = (0.05, 0.36, 0.42, 0.9)
        _BodyColor ("Body colour", Color) = (0.2, 0.75, 0.78, 0.82)
        _RimColor ("Colour at the rim", Color) = (0.75, 1, 0.97, 0.95)
        _Breath ("Breathing (m)", Range(0, 0.3)) = 0.09
    }

    SubShader
    {
        // Before all glass, because it is always behind some.
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _BodyColor;
                half4 _RimColor;
                float _Breath;
            CBUFFER_END

            float4 _MapWind;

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
                float3 positionOS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float clock = _MapWind.w;
                float3 position = input.positionOS.xyz;
                float wave = sin(clock * 1.1 + position.y * 1.4) + 0.6 * sin(clock * 1.7 + position.x * 1.3 - position.z * 1.1);
                position += input.normalOS * wave * _Breath;
                position.y += sin(clock * 0.6) * _Breath * 1.5;
                output.positionOS = position;
                output.positionWS = TransformObjectToWorld(position);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(normal, view));
                // Looking through a lot of gel is darker than looking through its edge.
                half4 color = lerp(_BodyColor, _DeepColor, smoothstep(0.35, 1, facing) * 0.75);
                color = lerp(color, _RimColor, pow(1 - facing, 3) * 0.9);
                // Light from above gathers at the bottom, as in real jelly.
                color.rgb += _BodyColor.rgb * (0.3 * saturate(-normal.y) + 0.16 * saturate(normal.y));
                half3 lamp = normalize(half3(0.35, 0.85, -0.4));
                color.rgb += pow(saturate(dot(normal, normalize(lamp + view))), 90) * 0.9;
                color.rgb += pow(saturate(dot(normal, normalize(half3(-0.6, 0.35, -0.7) + view))), 30) * 0.14;
                return half4(MixFog(color.rgb, input.fog), color.a);
            }
            ENDHLSL
        }
    }
}
