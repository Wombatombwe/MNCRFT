// Water: clear where it is shallow, dark where it is deep, with ripples laid out in the same small squares as the blocks.
Shader "Glubina/Water"
{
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
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ GLUBINA_PLAIN
            #include "GlubinaLight.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 shade : TEXCOORD0;   // sky, lamp, depth, shore
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 shade : TEXCOORD2;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = v.normalOS;
                o.shade = v.shade;
                return o;
            }

            // Two sheets of ripples that pass through each other.
            float Ripple(float2 at)
            {
                float t = _Time.y;
                return GlubinaNoise(float3(at * 1.7 + float2(t * 0.22, t * 0.13), t * 0.35)) * 0.6
                     + GlubinaNoise(float3(at * 3.9 - float2(t * 0.31, -t * 0.24), t * 0.5 + 9.0)) * 0.4;
            }

            half4 Fragment(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 face = normalize(i.normalWS);
                bool top = face.y > 0.4;
                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float away = length(toEye);
                toEye /= max(away, 0.001);

                // On a slope and on a fall the picture runs down with the water.
                float2 at = top ? i.positionWS.xz : float2(i.positionWS.x + i.positionWS.z, i.positionWS.y + _Time.y * 2.6);
                if (top) at -= face.xz * (_Time.y * 1.6);
                float2 squares = (floor(at * 16.0) + 0.5) / 16.0;
                float calm = saturate(1.4 - away / 30.0);
                float here = Ripple(squares);
                float2 bend = float2(Ripple(squares + float2(0.06, 0)) - here, Ripple(squares + float2(0, 0.06)) - here) * (2.6 * calm);

                float3 normal = top ? normalize(face + float3(-bend.x, 0, -bend.y)) : normalize(face + float3(bend.x, bend.y, bend.x) * 0.4);
                if (!front) normal = -normal;
                half depth = i.shade.z;

                Surface s;
                s.position = i.positionWS;
                s.face = front ? face : -face;
                s.normal = normal;
                s.colour = lerp(half3(0.075, 0.27, 0.30), half3(0.012, 0.075, 0.135), saturate(depth * 1.5));
                s.colour *= 0.82 + 0.4 * here;
                s.gloss = 0.86;
                s.sky = i.shade.x;
                s.lamp = i.shade.y;
                s.occlusion = 1.0;
                s.through = 0.35;
                half3 light = GlubinaLight(s, i.positionCS);

                // Crests and the seam along a shore catch the light.
                half crest = smoothstep(0.66, 0.74, here) * calm;
                half shore = smoothstep(0.62, 0.95, i.shade.w + (here - 0.5) * 0.7) * calm;
                half falling = top ? saturate((0.93 - face.y) * 6.0) : 0.7;
                half foam = saturate(crest * 0.18 + shore * 0.38 + falling * smoothstep(0.45, 0.62, here) * 0.75);
                s.colour = half3(0.62, 0.80, 0.82);
                s.gloss = 0.1;
                light = lerp(light, GlubinaLight(s, i.positionCS), foam);

                // At a low angle water is a mirror of the sky; under the rock there is nothing to mirror.
                half edge = pow(1.0 - saturate(abs(dot(normal, toEye))), 4.0);
                half3 mirrored = (GlubinaAir(reflect(-toEye, normal)) * 0.7 + _GlubinaSkyLight.rgb * 0.45) * (i.shade.x * i.shade.x);
                light += mirrored * edge * (front ? 0.9 : 0.2);

                half alpha = lerp(0.46, 0.93, saturate(depth * 1.7));
                if (!top) alpha = max(alpha, 0.62);
                if (!front) alpha = 0.5;
                alpha = saturate(alpha + foam * 0.4 + edge * 0.35);
                return half4(GlubinaFog(light, i.positionWS), alpha);
            }
            ENDHLSL
        }
    }
}
