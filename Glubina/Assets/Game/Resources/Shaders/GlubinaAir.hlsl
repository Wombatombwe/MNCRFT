#ifndef GLUBINA_AIR_INCLUDED
#define GLUBINA_AIR_INCLUDED

float4 _GlubinaFog;         // rgb colour, a density
float4 _GlubinaSunWay;      // xyz towards the sun or the moon
float4 _GlubinaSunColour;   // rgb light, a above 0 when there is any
float4 _GlubinaHaze;        // rgb what the sun adds to the air around it
float4 _GlubinaTop;         // rgb the sky overhead, a how much of the sky there is to see
float4 _GlubinaClouds;      // xy how far they have drifted, z height of their lower side, w what is thicker than this is a cloud
float4 _GlubinaCloudLit;    // rgb their bright side, a how dark their shadows are
float4 _GlubinaCloudDark;   // rgb their dark side
TEXTURE2D(_GlubinaCloudMap);    // how thick they are, one square for each block of cloud
SAMPLER(sampler_GlubinaCloudMap);

#define CLOUD_BLOCK 10.0    // metres
#define CLOUD_MAP 256

/// The colour of thick air in this direction. The sky ends in the same colour, so the land melts into it.
half3 GlubinaAir(float3 way)
{
    half near = saturate(dot(way, _GlubinaSunWay.xyz) * 0.5 + 0.5);
    near *= near;
    near *= near;
    return _GlubinaFog.rgb + _GlubinaHaze.rgb * (near * near * 0.6 + near * 0.25);
}

/// The sky without its clouds.
half3 GlubinaHeaven(float3 way)
{
    half3 air = GlubinaAir(way);
    return lerp(air, _GlubinaTop.rgb + (air - _GlubinaFog.rgb) * 0.5, smoothstep(0.0, 1.0, pow(saturate(way.y), 0.6)));
}

/// 0 between the clouds, 1 below the middle of one. Softer than they are drawn.
half GlubinaCloudOver(float2 place)
{
    float thick = SAMPLE_TEXTURE2D_LOD(_GlubinaCloudMap, sampler_GlubinaCloudMap, (place + _GlubinaClouds.xy) / (CLOUD_BLOCK * CLOUD_MAP), 0).r;
    return smoothstep(_GlubinaClouds.w - 0.05, _GlubinaClouds.w + 0.09, thick);
}

/// How much sun is left below the clouds.
half GlubinaCloudShade(float3 position)
{
    float up = max(_GlubinaClouds.z - position.y, 0.0) / max(_GlubinaSunWay.y, 0.12);
    return 1.0 - _GlubinaCloudLit.a * GlubinaCloudOver(position.xz + _GlubinaSunWay.xz * up);
}

/// The sky as a mirror shows it.
half3 GlubinaMirrored(float3 position, float3 way)
{
    way.y = max(way.y, 0.02);
    half3 sky = GlubinaHeaven(way);
    float far = max(_GlubinaClouds.z + 6.0 - position.y, 0.0) / way.y;
    half cloud = GlubinaCloudOver(position.xz + way.xz * far) * saturate(1.3 - far / 1500.0) * _GlubinaTop.a;
    return lerp(sky, lerp(_GlubinaCloudDark.rgb, _GlubinaCloudLit.rgb, 0.45), cloud * 0.85);
}

half3 GlubinaFog(half3 colour, float3 positionWS)
{
    float3 way = positionWS - _WorldSpaceCameraPos;
    float away = length(way), thick = away * _GlubinaFog.a;
    // Clear close by, and closing in quicker further away.
    return lerp(GlubinaAir(way / max(away, 0.001)), colour, exp(-thick * lerp(0.55, 1.15, saturate(thick * 0.8))));
}

#endif
