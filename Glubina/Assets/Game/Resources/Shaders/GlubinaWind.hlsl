// The wind in the leaves of trees.
#ifndef GLUBINA_WIND_INCLUDED
#define GLUBINA_WIND_INCLUDED

// How far a leaf is blown away. Below zero the last number of a normal says how freely it moves; other meshes have none, which counts as one.
float3 GlubinaStir(float3 positionWS, float free)
{
    free = saturate(-free);
    if (free <= 0.0) return positionWS;
    float gust = 0.6 + 0.4 * sin(_Time.y * 0.9 + positionWS.x * 0.23 + positionWS.z * 0.17);
    float3 way = float3(sin(_Time.y * 2.3 + positionWS.x * 2.1 + positionWS.y * 1.3), sin(_Time.y * 2.9 + positionWS.z * 2.7 + positionWS.x * 1.1) * 0.6, sin(_Time.y * 2.0 + positionWS.z * 2.3 + positionWS.y * 1.7));
    return positionWS + way * (0.022 * gust * free);
}

#endif
