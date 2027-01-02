Shader "Hidden/Slime/FilmStamp"
{
    // Writes into the height map of SlimeFilm.cs. rgb: gel colour, a: height 0..1.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Stamp
        {
            float2 center; // 0..1 across the map
            float radius;
            float height;
            float4 color;
        };

        StructuredBuffer<Stamp> _Stamps;

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 local      : TEXCOORD0;
            nointerpolation float4 color : TEXCOORD1; // a: height
        };

        Varyings StampVertex(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
        {
            static const float2 corners[6] = { float2(-1, -1), float2(1, -1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(-1, 1) };
            Stamp stamp = _Stamps[instanceID];
            Varyings output;
            output.local = corners[vertexID];
            float2 corner = (stamp.center + output.local * stamp.radius) * 2.0 - 1.0;
        #if UNITY_UV_STARTS_AT_TOP
            corner.y = -corner.y;
        #endif
            output.positionCS = float4(corner, 0.5, 1.0);
            output.color = float4(stamp.color.rgb, stamp.height);
            return output;
        }

        // Full height over most of the disc, then a soft drop to zero.
        float Profile(float2 local)
        {
            float r = dot(local, local);
            return saturate(1.0 - r * r);
        }
        ENDHLSL

        Pass
        {
            Name "Colour"
            ColorMask RGB
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex StampVertex
            #pragma fragment ColorFragment

            float4 ColorFragment(Varyings input) : SV_Target
            {
                // Fully replaced before the film becomes visible, so edges never pick up the old colour.
                return float4(input.color.rgb, smoothstep(0.0, 0.12, Profile(input.local) * input.color.a));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Height"
            ColorMask A
            BlendOp Max
            Blend One One

            HLSLPROGRAM
            #pragma vertex StampVertex
            #pragma fragment HeightFragment

            float4 HeightFragment(Varyings input) : SV_Target
            {
                return Profile(input.local) * input.color.a;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Dry"

            HLSLPROGRAM
            #pragma vertex DryVertex
            #pragma fragment DryFragment

            TEXTURE2D(_Source);
            float4 _Drying; // x: height lost in this step, y: share exchanged with the neighbours, z: 1 if the area moves
            float4 _WindowMove; // middle of a moving area before and after this step, in lengths of the map

            float4 DryVertex(uint vertexID : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(vertexID);
            }

            float4 DryFragment(float4 positionCS : SV_POSITION) : SV_Target
            {
                uint width, height;
                _Source.GetDimensions(width, height);
                // Wraps around, because the film of a conveyor is endless.
                uint2 size = uint2(width, height);
                uint2 pixel = uint2(positionCS.xy);
                if (_Drying.z > 0.5)
                {
                    // Place this pixel stands for now. If it was outside before, its content belongs somewhere else.
                    float2 place = _WindowMove.zw + frac((pixel + 0.5) / size - _WindowMove.zw + 0.5) - 0.5;
                    float2 before = abs(place - _WindowMove.xy);
                    if (max(before.x, before.y) > 0.5)
                        return 0;
                }

                float4 center = LOAD_TEXTURE2D(_Source, pixel);
                float4 a = LOAD_TEXTURE2D(_Source, (pixel + uint2(2, 0)) % size);
                float4 b = LOAD_TEXTURE2D(_Source, (pixel + size - uint2(2, 0)) % size);
                float4 c = LOAD_TEXTURE2D(_Source, (pixel + uint2(0, 2)) % size);
                float4 d = LOAD_TEXTURE2D(_Source, (pixel + size - uint2(0, 2)) % size);

                // Gel flows towards thinner places and takes its colour along.
                float k = _Drying.y * 0.25;
                float4 weight = float4(a.a, b.a, c.a, d.a) * k;
                float own = center.a * (1.0 - _Drying.y);
                float sum = own + dot(weight, 1.0);
                float3 color = center.rgb;
                if (sum > 1e-4)
                    color = (center.rgb * own + a.rgb * weight.x + b.rgb * weight.y + c.rgb * weight.z + d.rgb * weight.w) / sum;
                return float4(color, max(sum - _Drying.x, 0.0));
            }
            ENDHLSL
        }
    }
}
