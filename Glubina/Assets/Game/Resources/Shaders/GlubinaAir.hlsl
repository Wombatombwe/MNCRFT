#ifndef GLUBINA_AIR_INCLUDED
#define GLUBINA_AIR_INCLUDED

float4 _GlubinaFog;         // rgb colour, a density
float4 _GlubinaSunWay;      // xyz towards the sun or the moon
float4 _GlubinaSunColour;   // rgb light, a above 0 when there is any
float4 _GlubinaHaze;        // rgb what the sun adds to the air around it

/// The colour of thick air in this direction. The sky ends in the same colour, so the land melts into it.
half3 GlubinaAir(float3 way)
{
    half near = saturate(dot(way, _GlubinaSunWay.xyz) * 0.5 + 0.5);
    near *= near;
    near *= near;
    return _GlubinaFog.rgb + _GlubinaHaze.rgb * (near * near * 0.6 + near * 0.25);
}

half3 GlubinaFog(half3 colour, float3 positionWS)
{
    float3 way = positionWS - _WorldSpaceCameraPos;
    float away = length(way);
    return lerp(GlubinaAir(way / max(away, 0.001)), colour, exp(-away * _GlubinaFog.a));
}

#endif
