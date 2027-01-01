// Trees: bark without wind, leaves that sway by the red of their corners, sprigs with holes, resin and fruit that glow.
// The light is that of the whole game: sky, sun with shadows, torches and lanterns through the cells, the lamp in the hand, fog.
Shader "VoxelSouls/URP_VoxelWindLit"
{
    Properties
    {
        _BaseMap ("Picture", 2D) = "white" {}
        _EmissionMap ("What glows", 2D) = "black" {}
        _WindWay ("Wind: way x, way z, sway in metres, flutter in metres", Vector) = (0.83, 0.56, 0.16, 0.03)
        _Glow ("Strength of the glow", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex TreeVertex
            #pragma fragment TreeFragment
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ GLUBINA_PLAIN
            #include "VoxelTrees.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex TreeShadowVertex
            #pragma fragment TreeNothing
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "VoxelTrees.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex TreeVertex
            #pragma fragment TreeNothing
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "VoxelTrees.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex TreeVertex
            #pragma fragment TreeNormals
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "VoxelTrees.hlsl"
            ENDHLSL
        }
    }
}
