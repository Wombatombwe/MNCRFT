#ifndef GLUBINA_LIGHT_INCLUDED
#define GLUBINA_LIGHT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "GlubinaAir.hlsl"

#define FIRES 12

// Set once per frame by WorldView and SkyView.
float4 _GlubinaLamp;            // xyz position, w strength 0..1
float4 _GlubinaFlame;           // rgb colour of the flame in the lamp, usually white
float4 _GlubinaSkyLight;        // rgb light that comes from the whole sky
float4 _GlubinaFires[FIRES];    // xyz position, w strength; torches and the Hearth near the eyes
float _GlubinaFlicker;          // about 1
float4 _GlubinaDeep;            // rgb light that fills a great cavern
float4 _GlubinaGlow;            // rgb colour of the light of cells: warm by torches, that of the plants in a cavern
TEXTURE2D(_GlubinaLand);        // rgb half of what green is multiplied with, a whether the blocks are drawn there
SAMPLER(sampler_GlubinaLand);

/// The green of the land at this place.
half3 GlubinaGreen(float3 positionWS) { return SAMPLE_TEXTURE2D_LOD(_GlubinaLand, sampler_GlubinaLand, positionWS.xz / 512.0, 0).rgb * 1.99219; }

struct Surface
{
    float3 position;
    float3 normal;      // with relief
    float3 face;        // without
    half3 colour;
    half gloss;
    half sky, lamp, occlusion;
    half through;       // light that shines through a leaf
};

half Shine(float3 normal, float3 toLight, float3 toEye, half gloss)
{
#if defined(GLUBINA_PLAIN)
    return 0.0;
#else
    float3 middle = normalize(toLight + toEye);
    half power = exp2(2.0 + 8.0 * gloss);
    return pow(saturate(dot(normal, middle)), power) * gloss * gloss * (0.4 + power * 0.03) * saturate(dot(normal, toLight) * 4.0);
#endif
}

/// How much of the sun or the moon gets here: the shadow map near, the light of the cell further away.
half SunReach(float3 position, float3 face, half sky)
{
    half rough = saturate(sky * 7.0 - 6.0);
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    half drawn = MainLightRealtimeShadow(TransformWorldToShadowCoord(position + face * 0.02)) * saturate(sky * 4.0 - 0.6);
    return lerp(drawn, rough, GetMainLightShadowFade(position));
#else
    return rough;
#endif
}

half3 GlubinaLight(Surface s, float4 positionCS)
{
    float3 toEye = normalize(_WorldSpaceCameraPos - s.position);
#if defined(GLUBINA_PLAIN)
    s.gloss = 0.0;
#endif
    half closed = 1.0;
#if defined(_SCREEN_SPACE_OCCLUSION)
    closed = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(positionCS));
#endif
    half corner = lerp(0.4, 1.0, s.occlusion) * closed;
    half cornerLight = lerp(0.75, 1.0, s.occlusion) * lerp(0.6, 1.0, closed);

    // The sky above, the ground below, and never quite dark.
    half facing = 0.8 + 0.2 * s.normal.y - 0.06 * abs(s.face.x);
    half3 wide = half3(0.020, 0.022, 0.030) + _GlubinaSkyLight.rgb * (s.sky * s.sky * facing) + _GlubinaDeep.rgb * ((1.0 - s.sky) * (0.86 + 0.14 * s.normal.y));

    half3 colour = s.colour * wide * corner;

    // Sun or moon.
    UNITY_BRANCH
    if (_GlubinaSunColour.a > 0.0 && s.sky > 0.0)
    {
        half facingSun = dot(s.normal, _GlubinaSunWay.xyz);
        half fall = saturate(facingSun) * (1.0 - s.through) + s.through * (0.55 + 0.35 * abs(facingSun));
        half3 sun = _GlubinaSunColour.rgb * SunReach(s.position, s.face, s.sky) * cornerLight;
        colour += sun * (s.colour * fall + Shine(s.normal, _GlubinaSunWay.xyz, toEye, s.gloss));
    }

    // Torches. The cells know how much of their light gets here, the nearest flames tell from where.
    UNITY_BRANCH
    if (s.lamp > 0.0)
    {
        half strong = s.lamp * s.lamp * _GlubinaFlicker;
#if defined(GLUBINA_PLAIN)
        half3 fire = _GlubinaGlow.rgb * strong;
        colour += s.colour * fire * (cornerLight * (0.8 + 0.15 * s.normal.y));
#else
        float3 from = 0;
        float sum = 0.0001;
        for (int n = 0; n < FIRES; n++)
        {
            float3 to = _GlubinaFires[n].xyz - s.position;
            float weight = _GlubinaFires[n].w / (0.4 + dot(to, to));
            weight *= weight;
            from += to * (weight / max(length(to), 0.01));
            sum += weight;
        }
        from /= sum;
        // Close to a flame its own colour wins over that of the cavern.
        half3 fire = lerp(_GlubinaGlow.rgb, half3(1.45, 0.82, 0.38), saturate(sum * 1500.0)) * strong;
        half sure = saturate(length(from));
        float3 way = from / max(length(from), 0.01);
        half fall = lerp(0.8, 0.42 + 0.85 * saturate(dot(s.normal, way)), sure);
        colour += fire * cornerLight * (s.colour * fall + Shine(s.normal, way, toEye, s.gloss) * sure);
#endif
    }

    // The lamp in the hand.
    float3 toLamp = _GlubinaLamp.xyz - s.position;
    float away = length(toLamp);
    half reach = saturate(1.0 - away / 13.0);
    UNITY_BRANCH
    if (reach * _GlubinaLamp.w > 0.0)
    {
        toLamp /= max(away, 0.001);
        half fall = 0.16 + 0.95 * saturate(dot(s.normal, toLamp)) + 0.3 * s.through;
        colour += half3(1.75, 1.28, 0.82) * _GlubinaFlame.rgb * (reach * reach * _GlubinaLamp.w) * cornerLight * (s.colour * fall + Shine(s.normal, toLamp, toEye, s.gloss) * 0.7);
    }
    return colour;
}

float GlubinaHash(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

float GlubinaNoise(float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    float4 low = float4(GlubinaHash(i), GlubinaHash(i + float3(1, 0, 0)), GlubinaHash(i + float3(0, 1, 0)), GlubinaHash(i + float3(1, 1, 0)));
    float4 high = float4(GlubinaHash(i + float3(0, 0, 1)), GlubinaHash(i + float3(1, 0, 1)), GlubinaHash(i + float3(0, 1, 1)), GlubinaHash(i + float3(1, 1, 1)));
    float4 a = lerp(low, high, f.z);
    float2 b = lerp(a.xz, a.yw, f.x);
    return lerp(b.x, b.y, f.y);
}

#endif
