// Sun, moon, stars and rain: plain colour from the mesh, no light and no haze.
Shader "Glubina/Sky"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 colour : COLOR;
            };

            Varyings Vertex(float4 positionOS : POSITION, float4 colour : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.colour = half4(SRGBToLinear(colour.rgb) * _Tint.rgb, colour.a * _Tint.a);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target { return i.colour; }
            ENDHLSL
        }
    }
}
