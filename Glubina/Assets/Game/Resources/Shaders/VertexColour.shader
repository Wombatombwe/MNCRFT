// Hand-held models, creatures, torches and debris: colour comes from the mesh, light from _Local.
Shader "Glubina/VertexColour"
{
    Properties
    {
        _Skin ("Painted faces", 2D) = "white" {}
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
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ GLUBINA_PLAIN
            #include "GlubinaLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Local;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 colour : COLOR;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_Skin);
            SAMPLER(sampler_Skin);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 place : TEXCOORD2;
                half4 colour : COLOR;
                float2 uv : TEXCOORD3;
            };

            // Texels with sharp sides, but no crawling: they mix over one pixel of the screen only.
            half4 Painted(float2 uv)
            {
                float2 size;
                _Skin.GetDimensions(size.x, size.y);
                float2 at = uv * size, wide = max(fwidth(at), 0.0001), seam = floor(at + 0.5);
                at = seam + clamp((at - seam) / wide, -0.5, 0.5);
                // Faces lie close together in the picture, so only the first smaller copies are clean.
                return SAMPLE_TEXTURE2D_LOD(_Skin, sampler_Skin, at / size, clamp(log2(max(wide.x, wide.y)), 0.0, 2.0));
            }

            Varyings Vertex(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // Metres on the model itself, whatever units its file has: the grain moves together with it.
                o.place = v.positionOS.xyz * float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                // Mesh colours are stored as sRGB. Alpha is 1 for dull things and lower for shining ones.
                o.colour = half4(SRGBToLinear(v.colour.rgb), v.colour.a);
                o.uv = v.uv;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float3 toEye = normalize(_WorldSpaceCameraPos - i.positionWS);
                float3 face = normalize(i.normalWS);
                half gloss = saturate(1.0 - i.colour.a);
                half bright = smoothstep(0.55, 0.95, i.colour.r) * saturate(_Local.z);
                half4 painted = Painted(i.uv);
                // Debris and other plain things have no skin; their place in the picture is nought.
                bool skinned = i.uv.x + i.uv.y > 0.0;
                if (skinned)
                {
                    // Alpha: 0 glows, 0.45 is a gem, 0.7 is metal, 1 is dull.
                    bright = (1.0 - smoothstep(0.1, 0.3, painted.a)) * saturate(_Local.z);
                    gloss = painted.a < 0.3 ? 0.0 : saturate((1.0 - painted.a) * 1.5);
                }
#if defined(GLUBINA_PLAIN)
                float grain = 0.5;
#else
                float grain = GlubinaNoise(i.place * 90.0) * 0.6 + GlubinaNoise(i.place * float3(260.0, 260.0, 60.0)) * 0.4;
#endif
                if (skinned) grain = 0.5;
                half3 colour = (skinned ? painted.rgb : i.colour.rgb) * lerp(1.0, lerp(0.78, 1.2, grain), 1.0 - bright);
                colour = lerp(colour, half3(0.25, 0.6, 1.0) * (0.35 + dot(colour, half3(0.3, 0.5, 0.2))), _Local.w);

                Surface s;
                s.position = i.positionWS;
                s.face = face;
                s.normal = normalize(face + (grain - 0.5) * 0.22 * cross(face, normalize(toEye + 0.01)));
                s.colour = colour;
                s.gloss = max(0.18 + gloss * 0.62, _Local.w * 0.8);
                s.sky = _Local.x;
                s.lamp = _Local.y;
                s.occlusion = 1;
                s.through = 0;
                half3 light = GlubinaLight(s, i.positionCS);
                // A soft rim keeps dark creatures apart from the dark behind them.
                half rim = pow(1.0 - saturate(dot(face, toEye)), 3.0);
                light += rim * (0.25 + colour) * (_GlubinaSkyLight.rgb * _Local.x * _Local.x * 0.45 + half3(0.5, 0.28, 0.13) * _Local.y * _Local.y * 0.45 + 0.012);
                light += colour * (_Local.z * bright * 1.6);
                return half4(GlubinaFog(light, i.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment NothingFragment
            #include "GlubinaPasses.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Local;
            CBUFFER_END
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex SolidVertex
            #pragma fragment NothingFragment
            #include "GlubinaPasses.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Local;
            CBUFFER_END
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex SolidVertex
            #pragma fragment NormalsFragment
            #include "GlubinaPasses.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Local;
            CBUFFER_END
            ENDHLSL
        }
    }
}
