// A person on a small stage, for the editor and the bag: a light of its own that never changes, and a real shadow.
Shader "Glubina/Portrait"
{
    Properties
    {
        _Skin ("Painted faces", 2D) = "white" {}
        _Dark ("Shadow", 2D) = "white" {}
        _Rim ("Light from behind", Color) = (0.5, 0.6, 0.8, 1)
        _Shaded ("With a shadow", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Skin);
        SAMPLER(sampler_Skin);
        TEXTURE2D(_Dark);
        SAMPLER(sampler_Dark);
        float4x4 _Sun;
        float4 _Eye;
        CBUFFER_START(UnityPerMaterial)
        float4 _Rim;
        float _Shaded;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
        };

        Varyings Vertex(Attributes v)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = normalize(mul((float3x3)unity_ObjectToWorld, v.normalOS));
            o.uv = v.uv;
            return o;
        }
        ENDHLSL

        // 0: the person and the stage.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 4.5

            half4 Painted(float2 uv)
            {
                float2 size;
                _Skin.GetDimensions(size.x, size.y);
                float2 at = uv * size, wide = max(fwidth(at), 0.0001), seam = floor(at + 0.5);
                at = seam + clamp((at - seam) / wide, -0.5, 0.5);
                return SAMPLE_TEXTURE2D_LOD(_Skin, sampler_Skin, at / size, clamp(log2(max(wide.x, wide.y)), 0.0, 2.0));
            }

            half Open(float3 at, float3 face)
            {
                if (_Shaded < 0.5) return 1.0;
                float4 there = mul(_Sun, float4(at + face * 0.012, 1.0));
                float2 uv = there.xy * 0.5 + 0.5;
                half open = 0.0;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                        open += SAMPLE_TEXTURE2D_LOD(_Dark, sampler_Dark, uv + float2(i, j) * 0.0011, 0).r > there.z - 0.004 ? 1.0 : 0.0;
                return open / 9.0;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half4 painted = Painted(i.uv);
                float3 face = normalize(i.normalWS), toEye = normalize(_Eye.xyz - i.positionWS);
                const float3 key = normalize(float3(-0.55, 0.85, -0.75)), fill = normalize(float3(0.9, 0.1, -0.5));
                half glow = 1.0 - smoothstep(0.1, 0.3, painted.a), gloss = painted.a < 0.3 ? 0.0 : saturate((1.0 - painted.a) * 1.5);
                half sun = saturate(dot(face, key)) * Open(i.positionWS, face);
                half3 light = lerp(half3(0.30, 0.27, 0.27), half3(0.46, 0.49, 0.56), face.y * 0.5 + 0.5);
                light += half3(1.18, 1.05, 0.88) * sun + half3(0.16, 0.19, 0.26) * saturate(dot(face, fill));
                half3 colour = painted.rgb * light;
                float power = exp2(3.0 + 5.0 * gloss);
                colour += pow(saturate(dot(face, normalize(key + toEye))), power) * gloss * lerp(0.35, 1.0, sun) * lerp(half3(1, 1, 1), painted.rgb, 0.4);
                half rim = pow(1.0 - saturate(dot(face, toEye)), 3.0);
                colour += rim * _Rim.rgb * (0.15 + painted.rgb) * 0.9;
                colour = lerp(colour, painted.rgb * 1.7, glow);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        // 1: how far each place is from the light.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Varyings i) : SV_Target { return mul(_Sun, float4(i.positionWS, 1.0)).z; }
            ENDHLSL
        }

        // 2: the wall behind, drawn as it is.
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Wall
            #pragma fragment Fragment

            Varyings Wall(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.uv = v.uv;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half2 away = i.uv - 0.5;
                return half4(SAMPLE_TEXTURE2D(_Skin, sampler_Skin, i.uv).rgb * (1.0 - dot(away, away) * 0.9), 1);
            }
            ENDHLSL
        }
    }
}
