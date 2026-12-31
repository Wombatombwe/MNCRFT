// Depth, normals and shadow of a mesh without holes.
#ifndef GLUBINA_PASSES_INCLUDED
#define GLUBINA_PASSES_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

#include "GlubinaWind.hlsl"

float3 _LightDirection;

float4 ShadowPlace(float3 positionWS, float3 normalWS)
{
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
}

struct SolidIn
{
    float4 positionOS : POSITION;
    float4 normalOS : NORMAL;
};

struct SolidOut
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

SolidOut SolidVertex(SolidIn v)
{
    SolidOut o;
    o.positionCS = TransformWorldToHClip(GlubinaStir(TransformObjectToWorld(v.positionOS.xyz), v.normalOS.w));
    o.normalWS = TransformObjectToWorldNormal(v.normalOS.xyz);
    return o;
}

SolidOut ShadowVertex(SolidIn v)
{
    SolidOut o;
    o.normalWS = TransformObjectToWorldNormal(v.normalOS.xyz);
    o.positionCS = ShadowPlace(GlubinaStir(TransformObjectToWorld(v.positionOS.xyz), v.normalOS.w), o.normalWS);
    return o;
}

half4 NormalsFragment(SolidOut i) : SV_Target { return half4(normalize(i.normalWS), 0); }
half4 NothingFragment(SolidOut i) : SV_Target { return 0; }

#endif
