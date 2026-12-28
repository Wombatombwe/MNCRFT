// Hand-held models, torches and debris: colour comes from the mesh, light from _Local.
Shader "Glubina/VertexColour"
{
    Properties
    {
        _Local ("Sky, lamp, glow, frost", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "GlubinaLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Local;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 colour : COLOR;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // Mesh colours are stored as sRGB.
                o.colour = half4(SRGBToLinear(v.colour.rgb), v.colour.a);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half3 light = GlubinaLight(i.positionWS, normalize(i.normalWS), _Local.x, _Local.y, 1);
                half3 colour = lerp(i.colour.rgb, half3(0.25, 0.6, 1.0) * (0.35 + dot(i.colour.rgb, half3(0.3, 0.5, 0.2))), _Local.w);
                half bright = smoothstep(0.55, 0.95, i.colour.r);
                return half4(GlubinaFog(colour * (light + _Local.z * bright), i.positionWS), 1);
            }
            ENDHLSL
        }
    }
}
