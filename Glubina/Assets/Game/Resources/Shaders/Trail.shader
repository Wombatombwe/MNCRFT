// What a person leaves behind: leaves, sparks, hearts. Small pictures with hard sides, lit already.
Shader "Glubina/Trail"
{
    Properties
    {
        _Shape ("Shape", 2D) = "white" {}
        _Plain ("Without haze", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "GlubinaAir.hlsl"

            TEXTURE2D(_Shape);
            SAMPLER(sampler_Shape);
            CBUFFER_START(UnityPerMaterial)
            float _Plain;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 colour : COLOR;
            };

            Varyings Vertex(float4 positionOS : POSITION, float2 uv : TEXCOORD0, float4 colour : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = uv;
                // Alpha is how much brighter than white it shines.
                o.colour = half4(SRGBToLinear(colour.rgb) * (1.0 + colour.a * 3.0), 1);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half4 shape = SAMPLE_TEXTURE2D(_Shape, sampler_Shape, i.uv);
                clip(shape.a - 0.5);
                half3 colour = shape.rgb * i.colour.rgb;
                return half4(_Plain > 0.5 ? colour : GlubinaFog(colour, i.positionWS), 1);
            }
            ENDHLSL
        }
    }
}
