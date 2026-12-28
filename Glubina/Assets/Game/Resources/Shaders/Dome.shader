// The sky: its colour from the land up, and over it clouds that catch the sun. Two materials, because the sun hangs between them.
Shader "Glubina/Dome"
{
    Properties
    {
        _Clouds ("Draw clouds and not the sky", Float) = 0
        _Open ("How much of the sky is seen", Float) = 1
        _Cover ("How cloudy", Float) = 0.4
        _Top ("Colour overhead", Color) = (0.1, 0.3, 0.7, 1)
        _Lit ("Bright side of a cloud", Color) = (1, 1, 1, 1)
        _Dark ("Dark side of a cloud", Color) = (0.5, 0.5, 0.6, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fragment _ GLUBINA_PLAIN
#if defined(GLUBINA_PLAIN)
            #define OCTAVES 3
#else
            #define OCTAVES 5
#endif
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GlubinaAir.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Top, _Lit, _Dark;
            float _Clouds, _Open, _Cover;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 way : TEXCOORD0;
            };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 place = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(place);
                o.way = place - _WorldSpaceCameraPos;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = p - i;
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Heap(float2 p)
            {
                float sum = 0.0, size = 0.5;
                for (int n = 0; n < OCTAVES; n++)
                {
                    sum += Noise(p) * size;
                    p = float2(p.x * 1.6 + p.y * 1.2, p.y * 1.6 - p.x * 1.2) + 3.7;
                    size *= 0.5;
                }
                return sum;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float3 way = normalize(i.way);
                float high = saturate(way.y);
                half3 air = GlubinaAir(way);
                if (_Clouds < 0.5) return half4(lerp(air, _Top.rgb + (air - _GlubinaFog.rgb) * 0.5, smoothstep(0.0, 1.0, pow(high, 0.6))), _Open);

                if (way.y < 0.015) return 0;
                float2 place = way.xz / (way.y + 0.28) * 2.6 + _Time.y * float2(0.006, 0.0035);
                float thick = Heap(place);
                float edge = 1.0 - _Cover;
                float body = smoothstep(edge, edge + 0.2, thick);
                // Thinner towards the sun means a lit side.
#if defined(GLUBINA_PLAIN)
                float toSun = 0.5;
#else
                float toSun = Heap(place + normalize(_GlubinaSunWay.xz + 0.001) * 0.16);
#endif
                float lit = saturate(0.55 + (thick - toSun) * 3.2 - (thick - edge) * 0.7);
                half3 colour = lerp(_Dark.rgb, _Lit.rgb, lit) + (air - _GlubinaFog.rgb) * (1.0 - body * 0.6);
                float far = smoothstep(0.015, 0.22, way.y);
                return half4(lerp(air, colour, far), body * far * _Open * 0.94);
            }
            ENDHLSL
        }
    }
}
