// The land beyond the last blocks: coarse steps that melt into the air. Gives way wherever the blocks themselves are drawn.
Shader "Glubina/Horizon"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+50" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 4.5
            #include "GlubinaLight.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                nointerpolation half3 normalWS : TEXCOORD1;
                nointerpolation half3 colour : COLOR;
            };

            Varyings Vertex(float4 positionOS : POSITION, float3 normal : NORMAL, float4 colour : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = normal;
                o.colour = SRGBToLinear(colour.rgb);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float2 aside = abs(i.positionWS.xz - _WorldSpaceCameraPos.xz);
                // A step inwards, so that a wall belongs to its own square and not to the next one.
                float3 inside = i.positionWS - i.normalWS * 0.05;
                if (max(aside.x, aside.y) < 246.0 && LOAD_TEXTURE2D(_GlubinaLand, int2(floor(inside.xz * 0.25)) & 127).a > 0.5) discard;
                float patch = GlubinaNoise(i.positionWS * 0.11) * 0.6 + GlubinaNoise(i.positionWS * 0.37) * 0.4;
                half3 colour = i.colour * lerp(0.8, 1.15, patch);
                half facing = 0.8 + 0.2 * i.normalWS.y - 0.06 * abs(i.normalWS.x);
                half3 light = colour * (_GlubinaSkyLight.rgb * facing * 0.92 + half3(0.02, 0.022, 0.03));
                if (_GlubinaSunColour.a > 0.0) light += colour * _GlubinaSunColour.rgb * (saturate(dot(i.normalWS, _GlubinaSunWay.xyz)) * 0.95 * GlubinaCloudShade(i.positionWS) + 0.045);
                return half4(GlubinaFog(light, i.positionWS), 1);
            }
            ENDHLSL
        }
    }
}
