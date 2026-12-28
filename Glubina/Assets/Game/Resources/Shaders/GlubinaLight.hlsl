#ifndef GLUBINA_LIGHT_INCLUDED
#define GLUBINA_LIGHT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// Set once per frame by WorldView.
float4 _GlubinaLamp;      // xyz position, w strength 0..1
float4 _GlubinaFog;       // rgb colour, a density
float _GlubinaSun;        // 1 at noon, low at night

half3 GlubinaLight(float3 positionWS, float3 normalWS, half sky, half lamp, half occlusion)
{
    half facing = 0.82 + 0.18 * normalWS.y - 0.08 * abs(normalWS.x);
    half3 light = half3(0.022, 0.024, 0.032);
    light += lerp(half3(0.35, 0.55, 1.0), half3(0.92, 0.97, 1.0), _GlubinaSun) * (sky * sky * facing * _GlubinaSun);
    light += half3(1.25, 0.78, 0.42) * lamp * lamp * facing;

    float3 toLamp = _GlubinaLamp.xyz - positionWS;
    float distanceToLamp = length(toLamp);
    half reach = saturate(1.0 - distanceToLamp / 13.0);
    half angle = 0.3 + 0.7 * saturate(dot(normalWS, toLamp / max(distanceToLamp, 0.001)));
    light += half3(1.7, 1.3, 0.9) * (reach * reach * angle * _GlubinaLamp.w);
    return light * lerp(0.45, 1.0, occlusion);
}

half3 GlubinaFog(half3 colour, float3 positionWS)
{
    float away = distance(positionWS, _WorldSpaceCameraPos);
    return lerp(_GlubinaFog.rgb, colour, exp(-away * _GlubinaFog.a));
}

#endif
