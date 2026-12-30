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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            float _GlubinaMirror;   // steps to look for what the water mirrors; below 0 there is no picture of what lies behind it either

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

            half3 Behind(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb; }
            float Far(float2 uv) { return LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r, _ZBufferParams); }
            float2 OnScreen(float4 clip) { return float2(clip.x, clip.y * _ProjectionParams.x) / clip.w * 0.5 + 0.5; }

            // Follows a mirrored look over the picture until it meets something. a is how sure it is.
            half4 Meet(float3 from, float3 way)
            {
                float pace = 0.3;
                float3 at = from + way * 0.05;
                [loop] for (int n = 0; n < (int)_GlubinaMirror; n++)
                {
                    float3 before = at;
                    at += way * pace;
                    float4 seen = TransformWorldToHClip(at);
                    float2 uv = OnScreen(seen);
                    if (seen.w < 0.1 || any(uv < 0.0) || any(uv > 1.0)) break;
                    float there = Far(uv), over = seen.w - there;
                    // What the hands hold is not out there.
                    if (over > 0.0 && over < pace * 1.6 + 0.4 && there > 1.6)
                    {
                        [loop] for (int k = 0; k < 5; k++)
                        {
                            float3 middle = (before + at) * 0.5;
                            float4 mid = TransformWorldToHClip(middle);
                            float2 place = OnScreen(mid);
                            if (mid.w > Far(place)) { at = middle; uv = place; }
                            else before = middle;
                        }
                        float2 rim = saturate(min(uv, 1.0 - uv) * float2(8.0, 7.0));
                        return half4(Behind(uv), rim.x * rim.y);
                    }
                    pace *= 1.17;
                }
                return 0;
            }

            // The colour of clear water: what lies behind it, bent and tinted by its depth, and the mirror on top.
            half3 Clear(Varyings i, float3 normal, float2 bend, float3 toEye, float away, half foam, half3 foamLight)
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float here = TransformWorldToHClip(i.positionWS).w, slant = away / max(here, 0.01);
                float behind = Far(uv);
                float2 bent = uv + bend * (0.045 * saturate((behind - here) * 0.7) / (1.0 + here * 0.12));
                float other = Far(bent);
                if (other > here) behind = other;
                else bent = uv;
                float through = max(behind - here, 0.0) * slant;
                half3 ground = Behind(bent);
                half3 left = exp(-through * half3(0.36, 0.105, 0.085));
                half reach = SunReach(i.positionWS, float3(0, 1, 0), i.shade.x) * GlubinaCloudShade(i.positionWS) * _GlubinaSunColour.a;
                // The sun draws its net on the ground.
                float3 bed = i.positionWS - toEye * through;
                half down = max(i.positionWS.y - bed.y, 0.0);
                ground *= 1.0 + (GlubinaNet(bed.xz + _GlubinaSunWay.xz * down) * 1.5 - 0.3) * reach * saturate(down * 3.0) * exp(-down * 0.35) * saturate(_GlubinaSunColour.g) * saturate(1.5 - away / 30.0);
                half sky = i.shade.x * i.shade.x;
                half3 own = half3(0.012, 0.082, 0.118) * (_GlubinaSkyLight.rgb * sky * 1.5 + _GlubinaSunColour.rgb * (reach * 0.55) + _GlubinaDeep.rgb * (1.0 - i.shade.x) + _GlubinaGlow.rgb * (i.shade.y * i.shade.y * 0.6) + 0.02);
                half3 light = ground * left + own * (1.0 - left);

                half3 way = reflect(-toEye, normal);
                way.y = abs(way.y);
                way = normalize(way);
                half3 mirror = GlubinaMirrored(i.positionWS, way) * sky;
                if (_GlubinaMirror > 0.5)
                {
                    half4 met = Meet(i.positionWS, way);
                    mirror = lerp(mirror, met.rgb, met.a);
                }
                half edge = 0.025 + 0.9 * pow(1.0 - saturate(dot(normal, toEye)), 5.0);
                light = lerp(light, mirror, edge);
                // The path of the sun over the water.
                light += _GlubinaSunColour.rgb * (reach * pow(saturate(dot(normalize(_GlubinaSunWay.xyz + toEye), normal)), 420.0) * 7.0);
                return lerp(light, foamLight, foam);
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
                half3 foamLight = GlubinaLight(s, i.positionCS);
#if !defined(GLUBINA_PLAIN)
                UNITY_BRANCH
                if (_GlubinaMirror >= 0.0 && front)
                {
                    // Close to level the mirror must not break up into sand.
                    float3 still = top ? normalize(lerp(normal, face, 0.45 + 0.4 * saturate(away / 40.0))) : normal;
                    return half4(GlubinaFog(Clear(i, still, bend, toEye, away, saturate(foam - crest * 0.16) * 0.85, foamLight), i.positionWS), 1);
                }
#endif
                light = lerp(light, foamLight, foam);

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
