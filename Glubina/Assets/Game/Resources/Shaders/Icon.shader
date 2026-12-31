// The picture of a thing for the bag: the same mesh as in the world, in a light that never changes.
Shader "Glubina/Icon"
{
    Properties
    {
        _Colours ("Colours", 2DArray) = "" {}
        _Reliefs ("Relief", 2DArray) = "" {}
        _Glass ("Seen through", Float) = 0
        _Turf ("As in Blocks.shader", Vector) = (0, 0, 0, 0)
        _Leaves ("As in Blocks.shader", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Cull Off
            ZTest LEqual
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define PANE 108

            TEXTURE2D_ARRAY(_Colours);
            SAMPLER(sampler_Colours);
            TEXTURE2D_ARRAY(_Reliefs);
            SAMPLER(sampler_Reliefs);
            CBUFFER_START(UnityPerMaterial)
            float _Glass;
            float4 _Turf;
            float4 _Leaves;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;
                float4 shade : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normal : TEXCOORD0;
                float2 uv : TEXCOORD1;
                nointerpolation float tile : TEXCOORD2;
                half shade : TEXCOORD3;
                nointerpolation float axis : TEXCOORD4;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.normal = v.normalOS;
                o.uv = v.uv.xy;
                o.tile = fmod(v.uv.z, 512.0);
                o.axis = floor(v.uv.z / 512.0 + 0.001);
                o.shade = v.shade.z;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float tile = round(i.tile);
                half4 colour = SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, i.uv, tile);
                float3 face = normalize(i.normal);
                // What is put together from parts has their slopes in its pictures only.
                if (tile > 127.5)
                {
                    float2 bend = SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, i.uv, tile).xy * 2.0 - 1.0;
                    float3 right = i.axis < 0.5 ? float3(0, 0, 1) : float3(1, 0, 0), up = i.axis > 0.5 && i.axis < 1.5 ? float3(0, 0, 1) : float3(0, 1, 0);
                    face = normalize(right * bend.x + up * bend.y + face * sqrt(saturate(1.0 - dot(bend, bend))));
                    if (tile >= _Turf.x && tile < _Turf.y || tile >= _Leaves.x && tile < _Leaves.y) colour.a = 1.0;
                }
                half sun = saturate(dot(face, normalize(float3(-0.75, 1.0, -0.25))));
                half3 light = colour.rgb * (half3(0.42, 0.47, 0.56) + half3(1.05, 0.98, 0.84) * sun) * lerp(0.6, 1.0, i.shade);
                light = lerp(colour.rgb * 1.5, light, colour.a);
                half alpha = _Glass < 0.5 ? 1.0 : tile == PANE ? lerp(0.3, 0.75, SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, i.uv, tile).a) : 0.75;
                return half4(light, alpha);
            }
            ENDHLSL
        }
    }
}
