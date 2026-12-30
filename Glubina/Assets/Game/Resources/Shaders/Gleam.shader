// The arc behind a blade: only adds light, and is as bright as its corners say.
Shader "Glubina/Gleam"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 colour : COLOR;
            };

            Varyings Vertex(float4 positionOS : POSITION, float4 colour : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.colour = half4(SRGBToLinear(colour.rgb), colour.a);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                // In two steps, like everything else made of squares.
                half a = i.colour.a;
                return half4(i.colour.rgb, a * a * 1.6 + step(0.3, a) * 0.12);
            }
            ENDHLSL
        }
    }
}
