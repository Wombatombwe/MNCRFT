// The sky: its colour from the land up, and over it clouds built of great blocks. Two materials, because the sun hangs between them.
Shader "Glubina/Dome"
{
    Properties
    {
        _Clouds ("Draw clouds and not the sky", Float) = 0
        _Open ("How much of the sky is seen", Float) = 1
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
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GlubinaAir.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Clouds, _Open;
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

#if defined(GLUBINA_PLAIN)
            #define STEPS 18
#else
            #define STEPS 44
#endif
            #define TALL 26.0

            float Thick(int2 cell) { return LOAD_TEXTURE2D(_GlubinaCloudMap, cell & (CLOUD_MAP - 1)).r; }

            // Walks from block to block through the layer of clouds.
            half4 Fragment(Varyings i) : SV_Target
            {
                float3 way = normalize(i.way);
                if (_Clouds < 0.5)
                {
                    half near = saturate(dot(way, _GlubinaSunWay.xyz));
                    half halo = pow(near, 500.0) * 0.55 + pow(near, 40.0) * 0.1;
                    return half4(GlubinaHeaven(way) + _GlubinaSunColour.rgb * (halo * _GlubinaSunColour.a), _Open);
                }
                if (way.y < 0.025) return 0;

                float3 eye = _WorldSpaceCameraPos;
                float low = max(_GlubinaClouds.z - eye.y, 1.0), from = low / way.y, to = (low + TALL) / way.y, edge = _GlubinaClouds.w;
                if (from > 2600.0) return 0;
                float2 start = (eye.xz + _GlubinaClouds.xy) / CLOUD_BLOCK, along = way.xz / CLOUD_BLOCK;
                along += (abs(along) < 0.00001) * 0.00001;
                float2 at = start + along * from;
                int2 cell = int2(floor(at)), turn = int2(sign(along));
                float2 next = from + ((float2(cell) + (along > 0.0)) - at) / along, each = abs(1.0 / along);
                float3 normal = float3(0, -1, 0);
                float now = from;
                for (int n = 0; n < STEPS && now < to; n++)
                {
                    float leave = min(min(next.x, next.y), to), thick = Thick(cell);
                    if (thick > edge)
                    {
                        // Thicker in the middle, in steps.
                        float much = saturate((thick - edge) / max(0.32, 1.0 - edge));
                        float bottom = low + (much < 0.16 ? 5.0 : 0.0), top = low + 9.0 + floor(much * 4.99) * 4.0;
                        float enter = way.y * now, hit = -1.0;
                        if (enter >= bottom && enter <= top) hit = now;
                        else if (enter < bottom && way.y * leave > bottom)
                        {
                            hit = bottom / way.y;
                            normal = float3(0, -1, 0);
                        }
                        if (hit > 0.0)
                        {
                            float2 place = (start + along * hit) * CLOUD_BLOCK - _GlubinaClouds.xy;
                            half high = saturate((way.y * hit - low) / TALL), behind = GlubinaCloudOver(place + normalize(_GlubinaSunWay.xz + 0.0001) * 16.0);
                            half lit = normal.y < -0.5 ? 0.3 - 0.3 * much + 0.16 * (1.0 - _GlubinaSunWay.y) : 0.46 + 0.46 * dot(normal, _GlubinaSunWay.xyz) + 0.3 * high - 0.22 * behind;
                            // Thin ones let the sun through.
                            half through = pow(saturate(dot(way, _GlubinaSunWay.xyz)), 12.0) * (1.0 - much);
                            half3 colour = lerp(_GlubinaCloudDark.rgb, _GlubinaCloudLit.rgb, saturate(lit)) + _GlubinaSunColour.rgb * (through * 0.55);
                            half clear = exp(-hit * (0.0003 + _GlubinaFog.a * 0.2));
                            return half4(lerp(GlubinaHeaven(way), colour, clear), (1.0 - smoothstep(1500.0, 2600.0, hit)) * _Open * 0.96);
                        }
                    }
                    now = leave;
                    if (next.x < next.y)
                    {
                        cell.x += turn.x;
                        next.x += each.x;
                        normal = float3(-turn.x, 0, 0);
                    }
                    else
                    {
                        cell.y += turn.y;
                        next.y += each.y;
                        normal = float3(0, 0, -turn.y);
                    }
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
