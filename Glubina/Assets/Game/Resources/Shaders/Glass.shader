// Panes and clear crystal. The mesh is that of Blocks.shader; how much of a pane is seen stands in the height of its relief.
Shader "Glubina/Glass"
{
    Properties
    {
        _Colours ("Colours", 2DArray) = "" {}
        _Reliefs ("Relief", 2DArray) = "" {}
        _Held ("One block in the hand", Float) = 0
        _Local ("Sky and lamp of what is in the hand", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ GLUBINA_PLAIN
            #include "GlubinaLight.hlsl"

            #define PANE 108

            TEXTURE2D_ARRAY(_Colours);
            SAMPLER(sampler_Colours);
            TEXTURE2D_ARRAY(_Reliefs);
            SAMPLER(sampler_Reliefs);
            CBUFFER_START(UnityPerMaterial)
            float _Held;
            float4 _Local;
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
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                nointerpolation float tile : TEXCOORD3;
                half4 shade : TEXCOORD4;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = _Held > 0.5 ? TransformObjectToWorldNormal(v.normalOS) : v.normalOS;
                o.uv = v.uv.xy;
                o.tile = fmod(v.uv.z, 128.0);
                o.shade = v.shade;
                if (_Held > 0.5) o.shade.xy = _Local.xy;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float3 face = normalize(i.normalWS);
                float tile = round(i.tile);
                half4 colour = SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, i.uv, tile);
                half4 relief = SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, i.uv, tile);
                bool pane = tile == PANE;
                float3 toEye = normalize(_WorldSpaceCameraPos - i.positionWS);

                Surface s;
                s.position = i.positionWS;
                s.face = face;
                s.normal = face;
                s.colour = colour.rgb;
                s.gloss = 0.92;
                s.sky = i.shade.x;
                s.lamp = i.shade.y;
                s.occlusion = lerp(0.6, 1.0, i.shade.z);
                s.through = 0.6;
                half3 light = GlubinaLight(s, i.positionCS);
                light += colour.rgb * (1.0 - colour.a) * (pane ? 0.0 : 0.8);

                // Seen from the side it mirrors the sky.
                half edge = pow(1.0 - saturate(dot(face, toEye)), 4.0);
                half3 mirrored = (GlubinaAir(reflect(-toEye, face)) * 0.7 + _GlubinaSkyLight.rgb * 0.4) * (i.shade.x * i.shade.x);
                light += mirrored * edge * 0.8;
                half alpha = pane ? lerp(0.13, 0.55, relief.a) : 0.72;
                return half4(GlubinaFog(light, i.positionWS), saturate(alpha + edge * 0.4));
            }
            ENDHLSL
        }
    }
}
