// What is not there yet: see-through blocks with bright edges, as on a drawing.
Shader "Glubina/Ghost"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        // First only the depth is drawn, so that of all the faces behind each other just the nearest is seen.
        _Mask ("Colour mask", Float) = 15
        _Depth ("Write depth", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask [_Mask]
            ZWrite [_Depth]
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Mask, _Depth;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 colour : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vertex(float4 positionOS : POSITION, float4 colour : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.colour = half4(_Tint.rgb * colour.rgb, _Tint.a * colour.a);
                o.uv = uv;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float2 edge = min(i.uv, 1.0 - i.uv), wide = max(fwidth(i.uv), 0.0001);
                // Far away the lines grow together, so there they fade.
                half shown = saturate(1.5 - max(wide.x, wide.y) * 6.0);
                half on = (1.0 - smoothstep(0.03, 0.03 + max(wide.x, wide.y), min(edge.x, edge.y))) * shown;
                return half4(i.colour.rgb + on * 0.35, saturate(i.colour.a + on * 0.35));
            }
            ENDHLSL
        }
    }
}
