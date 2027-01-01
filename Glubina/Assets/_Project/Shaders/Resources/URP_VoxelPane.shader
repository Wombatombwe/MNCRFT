// Panes of greenhouses: seen through by the alpha of their picture, and from the side they mirror the sky. Drawn many at once like trees.
Shader "VoxelSouls/URP_VoxelPane"
{
    Properties
    {
        _BaseMap ("Picture", 2D) = "white" {}
        _EmissionMap ("What glows", 2D) = "black" {}
        _WindWay ("Wind, which glass does not feel", Vector) = (0, 0, 0, 0)
        _Glow ("Strength of the glow", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex TreeVertex
            #pragma fragment PaneFragment
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ GLUBINA_PLAIN
            #include "VoxelTrees.hlsl"

            half4 PaneFragment(TreeOut i) : SV_Target
            {
                half4 colour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float3 toEye = normalize(_WorldSpaceCameraPos - i.positionWS), face = normalize(i.normalWS);
                face *= dot(face, toEye) < 0.0 ? -1.0 : 1.0;
                Surface s;
                s.position = i.positionWS;
                s.normal = s.face = face;
                s.colour = colour.rgb;
                s.gloss = 0.92;
                s.sky = i.cell.x;
                s.lamp = i.cell.y;
                s.occlusion = 1.0;
                s.through = 0.6;
                half3 light = GlubinaLight(s, i.positionCS);
                half edge = pow(1.0 - saturate(dot(face, toEye)), 4.0);
                light += (GlubinaAir(reflect(-toEye, face)) * 0.7 + _GlubinaSkyLight.rgb * 0.4) * (i.cell.x * i.cell.x * edge * 0.8);
                return half4(GlubinaFog(light, i.positionWS), saturate(colour.a + edge * 0.4));
            }
            ENDHLSL
        }
    }
}
