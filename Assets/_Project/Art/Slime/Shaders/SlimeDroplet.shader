Shader "Slime/Droplet"
{
    // Flying drops of SlimeFilm.cs, one instance of a sphere each.
    Properties
    {
        _Roughness ("Highlight Roughness", Range(0.08, 0.6)) = 0.18
        _StudioReflection ("Studio Reflection", Range(0, 2)) = 0.6
        _Tail ("Tail per m/s", Range(0, 0.6)) = 0.28
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Droplet"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DropletVertex
            #pragma fragment DropletFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "SlimeGloss.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Roughness;
                half _StudioReflection;
                half _Tail;
            CBUFFER_END

            struct Droplet
            {
                float3 position;
                float radius;
                float3 velocity;
                float floorHeight;
                float4 color;
            };

            StructuredBuffer<Droplet> _Droplets;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                nointerpolation half3 color : TEXCOORD2;
            };

            Varyings DropletVertex(float3 normalOS : NORMAL, uint instanceID : SV_InstanceID)
            {
                Droplet droplet = _Droplets[instanceID];
                float speed = length(droplet.velocity);
                float3 forward = droplet.velocity / max(speed, 1e-3);
                float3 n = normalize(normalOS);

                // Round in front, drawn out to a thin tail behind.
                float behind = saturate(-dot(n, forward));
                float tail = min(speed * _Tail, 1.8);
                float3 across = n - forward * dot(n, forward);
                float3 offset = n - across * (behind * 0.45 * saturate(tail)) - forward * (behind * behind * tail);

                Varyings output;
                output.positionWS = droplet.position + offset * droplet.radius;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = normalize(n + across * (behind * tail * 0.6));
                output.color = droplet.color.rgb;
                return output;
            }

            half4 DropletFragment(Varyings input) : SV_Target
            {
                half3 diffuse, gloss;
                ShadeWetGel(input.positionWS, normalize(input.normalWS), input.positionCS, _Roughness, _StudioReflection, diffuse, gloss);
                // Light passing through the drop keeps the shaded side bright.
                half3 color = (input.color * 1.15 + 0.06) * (diffuse + 0.15) + gloss;
                return half4(BlendDistanceFog(color, input.positionCS), 1.0);
            }
            ENDHLSL
        }
    }
}
