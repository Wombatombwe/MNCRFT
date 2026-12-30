// Sunlight hanging in the air: how much of the way to each point lies in the sun and how much in shadow. Drawn small, then laid over the picture.
Shader "Glubina/Shafts"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "GlubinaAir.hlsl"
        ENDHLSL

        Pass
        {
            Name "Gather"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Gather
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            float4 _Shafts;     // x strength, y steps, z how far

            half4 Gather(Varyings i) : SV_Target
            {
                float depth = SampleSceneDepth(i.texcoord);
                float3 to = ComputeWorldSpacePosition(i.texcoord, depth, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                float away = length(to), far = min(away, _Shafts.z);
                float3 way = to / max(away, 0.001);
                half facing = dot(way, _GlubinaSunWay.xyz);
                // Air throws light mostly onwards, so the shafts show when looking towards the sun.
                half much = 0.016 + 0.26 * pow(saturate(facing * 0.5 + 0.5), 6.0);
                float grain = InterleavedGradientNoise(i.positionCS.xy, 0);
                int steps = (int)_Shafts.y;
                float sum = 0.0, all = 0.0;
                for (int n = 0; n < steps; n++)
                {
                    float part = (n + grain) / steps;
                    // More of them close by.
                    float at = far * part * (0.35 + 0.65 * part);
                    float weight = (0.35 + 1.3 * part) * exp(-at * 0.012);
                    float3 place = _WorldSpaceCameraPos + way * at;
                    sum += MainLightRealtimeShadow(TransformWorldToShadowCoord(place)) * GlubinaCloudShade(place) * weight;
                    all += weight;
                }
                half reach = sum / max(all, 0.001);
                return half4(_GlubinaSunColour.rgb * (reach * much * _Shafts.x * (1.0 - exp(-far * 0.028))), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lay over"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Lay

            half4 Lay(Varyings i) : SV_Target
            {
                float here = LinearEyeDepth(SampleSceneDepth(i.texcoord), _ZBufferParams);
                half3 sum = 0;
                float all = 0.0001;
                // Smooths the grain, but not across an edge.
                for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                {
                    float2 uv = i.texcoord + float2(x, y) * _BlitTexture_TexelSize.xy;
                    float there = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float weight = 1.0 / (0.05 + abs(there - here) / max(here, 0.5));
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).rgb * weight;
                    all += weight;
                }
                return half4(sum / all, 0);
            }
            ENDHLSL
        }
    }
}
