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
float4 _GlubinaWet;             // x how wet the open land is, y height of the water over the eyes, or far below when they are dry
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

float GlubinaNoise(float3 p);

/// The bright net that ripples throw on what lies below them.
half GlubinaNet(float2 at)
{
    at = (floor(at * 16.0) + 0.5) / 16.0;
    float t = _Time.y * 0.55;
    float a = GlubinaNoise(float3(at * 1.15 + float2(t * 0.5, 0.0), t)), b = GlubinaNoise(float3(at * 1.7 - float2(0.0, t * 0.4), t + 5.0));
    half net = saturate(1.0 - abs(a - b) * 5.0);
    return net * net;
}

half3 GlubinaLight(Surface s, float4 positionCS)
{
    float3 toEye = normalize(_WorldSpaceCameraPos - s.position);
#if defined(GLUBINA_PLAIN)
    s.gloss = 0.0;
#else
    // Rain darkens what lies open and leaves puddles that mirror the sky. What they lie on is still seen, and the walls of its hollows stay dry.
    half puddle = 0.0;
    UNITY_BRANCH
    if (_GlubinaWet.x > 0.01 && s.sky > 0.85 && s.through < 0.1)
    {
        half wet = _GlubinaWet.x * saturate(s.sky * 8.0 - 7.0);
        half level = saturate(dot(s.normal, s.face) * 2.0 - 1.0);
        puddle = wet * level * saturate(s.face.y * 4.0 - 3.0) * smoothstep(0.56, 0.62, GlubinaNoise(s.position * float3(0.45, 0.45, 0.45)) * 0.7 + GlubinaNoise(s.position * 1.9) * 0.3) * saturate(1.25 - s.occlusion * 0.25);
        s.colour *= 1.0 - 0.42 * wet - 0.33 * puddle;
        s.gloss = lerp(max(s.gloss, 0.55 * wet * level), 0.92, puddle);
        s.normal = normalize(lerp(s.normal, s.face, puddle * 0.6));
    }
#endif
    half closed = 1.0;
    // The plain picture has none, but the build may leave only the shader that asks for it: then everything in the shade was black.
#if defined(_SCREEN_SPACE_OCCLUSION) && !defined(GLUBINA_PLAIN)
    closed = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(positionCS));
#endif
    half corner = lerp(0.4, 1.0, s.occlusion) * closed;
    half cornerLight = lerp(0.75, 1.0, s.occlusion) * lerp(0.6, 1.0, closed);

    // The sky above, the ground below, and never quite dark.
    half facing = 0.8 + 0.2 * s.normal.y - 0.06 * abs(s.face.x);
    half3 wide = half3(0.020, 0.022, 0.030) + _GlubinaSkyLight.rgb * (s.sky * s.sky * facing) + _GlubinaDeep.rgb * ((1.0 - s.sky) * (0.86 + 0.14 * s.normal.y));

    // What the sunlit land throws back up.
    if (_GlubinaSunColour.a > 0.0) wide += _GlubinaSunColour.rgb * half3(0.085, 0.082, 0.055) * (s.sky * s.sky * (0.75 - 0.45 * s.normal.y));

    half3 colour = s.colour * wide * corner;
#if !defined(GLUBINA_PLAIN)
    if (puddle > 0.0)
    {
        half edge = pow(1.0 - saturate(dot(s.normal, toEye)), 3.0);
        colour += GlubinaMirrored(s.position, reflect(-toEye, s.normal)) * (puddle * (0.1 + 0.9 * edge) * corner * corner);
    }
#endif

    // Sun or moon.
    UNITY_BRANCH
    if (_GlubinaSunColour.a > 0.0 && s.sky > 0.0)
    {
        half facingSun = dot(s.normal, _GlubinaSunWay.xyz);
        half fall = saturate(facingSun) * (1.0 - s.through) + s.through * (0.55 + 0.35 * abs(facingSun));
        half3 sun = _GlubinaSunColour.rgb * SunReach(s.position, s.face, s.sky) * cornerLight;
        sun *= GlubinaCloudShade(s.position);
#if !defined(GLUBINA_PLAIN)
        if (s.position.y < _GlubinaWet.y) sun *= 0.55 + 2.2 * GlubinaNet(s.position.xz + _GlubinaSunWay.xz * (_GlubinaWet.y - s.position.y));
#endif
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
