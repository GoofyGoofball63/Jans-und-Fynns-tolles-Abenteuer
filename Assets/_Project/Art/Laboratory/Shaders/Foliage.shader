// Plants that sway in the wind. The further a vertex is from the origin of its plant, the more it moves.
// The component Wind sets _MapWind, GraphicsQuality decides how far the movement reaches.
Shader "Laboratory/Foliage"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (0.4, 0.65, 0.3, 1)
        _TipColor ("Colour at the tips", Color) = (0.7, 0.85, 0.4, 1)
        _TipHeight ("Height of the tips (m)", Float) = 0.4
        _Sway ("Sway (m)", Range(0, 1)) = 0.15
        _Flutter ("Flutter (m)", Range(0, 0.2)) = 0.02
        _Glow ("Light shining through", Range(0, 1)) = 0.35
        _Wrap ("Light on the shaded side", Range(0, 0.5)) = 0.2
        [Toggle] _Shrinks ("Shrinks with distance", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "AmbientLight.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _TipColor;
            float _TipHeight;
            float _Sway;
            float _Flutter;
            half _Glow;
            half _Wrap;
            float _Shrinks;
        CBUFFER_END

        // Direction in x and z, strength, clock.
        float4 _MapWind;
        float _MapWindReach;
        float _MapGrassReach;

        // Spots where something stands on the grass: position and radius. GrassPresser sets them.
        #define GRASS_SPOTS 32
        float4 _GrassSpots[GRASS_SPOTS];
        float _GrassSpotStrengths[GRASS_SPOTS];
        int _GrassSpotCount;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Slime on the ground, shared by SlimeFilm. xy: middle of its area, z: half the size, w: 1 / size or 0 without slime.
        TEXTURE2D(_SlimeFilmMap);
        SAMPLER(sampler_SlimeFilmMap);
        float4 _SlimeFilmWindow;

        // Colour and height of the slime at this place.
        float4 SlimeAt(float2 place)
        {
            float2 away = abs(place - _SlimeFilmWindow.xy);
            if (_SlimeFilmWindow.w <= 0 || max(away.x, away.y) > _SlimeFilmWindow.z - 0.1)
            {
                return 0;
            }

            return SAMPLE_TEXTURE2D_LOD(_SlimeFilmMap, sampler_SlimeFilmMap, place * _SlimeFilmWindow.w, 0);
        }

        // Lays a blade down, away from whatever stands on it. Returns how much it is pressed, from 0 to 1.
        float PressDown(float3 root, inout float3 positionWS)
        {
            float pressed = 0;
            float2 away = 0;
            for (int i = 0; i < _GrassSpotCount; i++)
            {
                float2 offset = root.xz - _GrassSpots[i].xz;
                float near = 1 - smoothstep(0.9, 1.65, length(offset) / _GrassSpots[i].w);
                // Nothing happens below a slime that lies higher up, for example on a wall.
                near *= _GrassSpotStrengths[i] * saturate(1.6 - abs(root.y - _GrassSpots[i].y) * 3);
                if (near > pressed)
                {
                    pressed = near;
                    away = offset;
                }
            }

            // Slime left behind is heavy and sticky. It keeps the blades flat until it is almost dry.
            float stuck = smoothstep(0.03, 0.16, SlimeAt(root.xz).a);
            if (stuck > pressed)
            {
                pressed = stuck;
                float turn = frac(sin(dot(root.xz, float2(12.9898, 78.233))) * 43758.5453) * 6.2832;
                away = float2(cos(turn), sin(turn));
            }
            if (pressed > 0)
            {
                // Measured along the slope, so that blades neither float nor sink into a hill.
                float3 up = TransformObjectToWorldDir(float3(0, 1, 0));
                float height = dot(positionWS - root, up);
                float3 side = float3(away.x, 0, away.y) / max(length(away), 0.01);
                side -= up * dot(side, up);
                positionWS += (side * 0.75 - up * 0.9) * height * pressed;
            }

            return pressed;
        }

        // World position after shrinking, lying down and swaying. tip runs from 0 at the root to 1.
        float3 Place(float3 positionOS, out half tip)
        {
            float height = abs(positionOS.y);
            tip = saturate(height / _TipHeight);
            float3 positionWS = TransformObjectToWorld(positionOS);
            float away = distance(positionWS, _WorldSpaceCameraPos);
            float standing = 1;
            if (_Shrinks > 0.5)
            {
                float3 root = TransformObjectToWorld(float3(positionOS.x, 0, positionOS.z));
                positionWS = lerp(root, positionWS, saturate((_MapGrassReach - away) * 0.12));
                standing = 1 - PressDown(root, positionWS);
            }

            float reach = saturate((_MapWindReach - away) * 0.1);
            if (reach <= 0 || tip <= 0)
            {
                return positionWS;
            }

            float along = dot(positionWS.xz, _MapWind.xy);
            float across = dot(positionWS.xz, float2(-_MapWind.y, _MapWind.x));
            // Waves that run over the meadow with the wind.
            float wave = 0.5 + 0.5 * sin(along * 0.33 - _MapWind.w * 2.1 + sin(across * 0.21 + _MapWind.w * 0.3) * 1.4);
            float lean = _MapWind.z * (0.25 + 0.95 * wave) * tip * tip * _Sway;
            float flutter = sin(_MapWind.w * 7 + along * 5 + across * 3) * _MapWind.z * tip * _Flutter;
            float3 offset = float3(_MapWind.x, 0, _MapWind.y) * (lean + flutter);
            offset.xz += float2(-_MapWind.y, _MapWind.x) * flutter * 0.6;
            // Leaning blades come down a little instead of getting longer.
            offset.y = -lean * lean / max(_TipHeight, 0.1) * 0.5;
            return positionWS + offset * (reach * standing);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 uvAndFog : TEXCOORD2;
                half tip : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = Place(input.positionOS.xyz, output.tip);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uvAndFog = float3(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 normal = normalize(input.normalWS);
                // Broad patches of lighter and darker green, so large meadows do not look painted.
                half patch = 0.5 + 0.25 * sin(input.positionWS.x * 0.19 + sin(input.positionWS.z * 0.13) * 2.0) + 0.25 * sin(input.positionWS.z * 0.23 + 1.7);
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, input.tip) * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvAndFog.xy).rgb * lerp(0.86, 1.08, patch);

                half wet = 0;
                if (_Shrinks > 0.5)
                {
                    float4 slime = SlimeAt(input.positionWS.xz);
                    wet = smoothstep(0.08, 0.4, slime.a);
                    albedo = lerp(albedo, slime.rgb * 0.95 + 0.03, wet * 0.8);
                }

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
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = dot(normal, sun.direction);
                half lit = saturate(facing * (1 - _Wrap) + _Wrap);
                half through = pow(saturate(dot(-view, sun.direction)), 3) * _Glow * (0.3 + 0.7 * input.tip) * saturate(facing * 3 + _Wrap);
                half3 color = albedo * (AmbientLight(normal) * ambientOcclusion + sun.color * sun.shadowAttenuation * directOcclusion * (lit + through));
                color += sun.color * (sun.shadowAttenuation * wet * 0.6 * pow(saturate(dot(normal, normalize(sun.direction + view))), 50));
                return half4(MixFog(color, input.uvAndFog.z), 1);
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
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            float3 _LightDirection;

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half tip;
                float3 positionWS = Place(input.positionOS.xyz, tip);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, TransformObjectToWorldNormal(input.normalOS), _LightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 Fragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half tip;
                return TransformWorldToHClip(Place(input.positionOS.xyz, tip));
            }

            half4 Fragment(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                half tip;
                output.positionCS = TransformWorldToHClip(Place(input.positionOS.xyz, tip));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
