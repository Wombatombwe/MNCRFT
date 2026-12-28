#include "GlubinaLight.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
CBUFFER_END
float4 _GlubinaPlants;  // x how far they are seen, y strength of the wind
float3 _LightDirection;

struct PlantIn
{
    float4 positionOS : POSITION;   // where it grows
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float4 reach : TEXCOORD1;       // from there to this corner, and how much this corner sways
    float4 shade : TEXCOORD2;       // sky, lamp, own light, whether it is as green as the land
    float4 colour : COLOR;
};

struct PlantOut
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float2 uv : TEXCOORD2;
    half4 shade : TEXCOORD3;
    half3 colour : COLOR;
};

float3 PlantPlace(PlantIn v, out float size)
{
    float3 root = TransformObjectToWorld(v.positionOS.xyz);
    float seen = v.reach.w < 0.0 ? _GlubinaPlants.x * 1.9 : _GlubinaPlants.x;
    size = saturate((seen - distance(root, _WorldSpaceCameraPos)) / (seen * 0.3 + 0.01));
    float3 place = root + v.reach.xyz * size;
    float gust = sin(_Time.y * 1.3 + root.x * 0.35 + root.z * 0.21) + 0.45 * sin(_Time.y * 3.1 + root.x * 1.7 + root.z * 1.3);
    place.xz += float2(0.055, 0.035) * (gust * abs(v.reach.w) * _GlubinaPlants.y * size);
    return place;
}

PlantOut PlantVertex(PlantIn v)
{
    PlantOut o;
    float size;
    o.positionWS = PlantPlace(v, size);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = v.normalOS;
    o.uv = v.uv;
    // Below zero: it hangs from its root, which is in the light.
    o.shade = half4(v.shade.xy, v.shade.z < 0.0 ? 1.0 : v.uv.y, max(v.shade.z, 0.0));
    o.colour = SRGBToLinear(v.colour.rgb);
    if (v.shade.w > 0.5) o.colour *= GlubinaGreen(TransformObjectToWorld(v.positionOS.xyz));
    return o;
}

PlantOut PlantShadowVertex(PlantIn v)
{
    PlantOut o = PlantVertex(v);
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, float3(0, 1, 0), _LightDirection)));
    return o;
}

half PlantAlpha(float2 uv) { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a; }

half4 PlantNothing(PlantOut i) : SV_Target
{
    clip(PlantAlpha(i.uv) - 0.4);
    return 0;
}

half4 PlantNormals(PlantOut i) : SV_Target
{
    clip(PlantAlpha(i.uv) - 0.4);
    return half4(normalize(i.normalWS), 0);
}

half4 PlantFragment(PlantOut i) : SV_Target
{
    half4 colour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
    // An edge one pixel wide, for the smoothing to work with.
    colour.a = saturate((colour.a - 0.4) / max(fwidth(colour.a), 0.0001) + 0.5);
    clip(colour.a - 0.05);
    colour.rgb *= i.colour * lerp(half3(1.0, 1.0, 1.0), half3(1.14, 1.02, 0.78), saturate(GlubinaNoise(i.positionWS * 0.08 + 7.0) * 1.6 - 0.5));
    Surface s;
    s.position = i.positionWS;
    s.normal = normalize(i.normalWS);
    s.face = float3(0, 1, 0);
    s.colour = colour.rgb;
    s.gloss = 0.2;
    s.sky = i.shade.x;
    s.lamp = i.shade.y;
    s.occlusion = lerp(0.35, 1.0, saturate(i.shade.z * 1.6));
    s.through = 0.6;
    // Only what is bright shines: heads and not stalks.
    half3 light = GlubinaLight(s, i.positionCS) + colour.rgb * (i.shade.w * smoothstep(0.25, 0.7, max(colour.r, max(colour.g, colour.b))) * 1.6);
    return half4(GlubinaFog(light, i.positionWS), colour.a);
}
