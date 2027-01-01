#ifndef GLUBINA_TREES_INCLUDED
#define GLUBINA_TREES_INCLUDED

#include "Assets/Game/Resources/Shaders/GlubinaLight.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_EmissionMap);

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _WindWay;
float _Glow;
CBUFFER_END

// One for each tree.
UNITY_INSTANCING_BUFFER_START(Trees)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Cells)     // sky and lamp at the foot, sky and lamp in the crown
    UNITY_DEFINE_INSTANCED_PROP(float4, _Stand)     // height of the foot, height of the tree, its own beat of the wind, how much the wind moves it
UNITY_INSTANCING_BUFFER_END(Trees)

float3 _LightDirection;
float3 _LightPosition;

struct TreeIn
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    half4 colour : COLOR;   // red wind, green light, blue leaves; numbers and no colours
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct TreeOut
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    // At edges smoothed by MSAA a place outside of the triangle would be taken, and there the picture has its neighbour: glowing dots in the air.
    centroid float2 uv : TEXCOORD2;
    half4 cell : TEXCOORD3;     // sky, lamp, light, leaves
};

float3 Blown(float3 place, half free, float4 stand)
{
    float t = _Time.y, much = free * stand.w;
    float gust = 0.55 + 0.3 * sin(t * 0.8 + stand.z) + 0.15 * sin(t * 2.1 + stand.z * 1.7 + place.y * 0.4);
    place.xz += _WindWay.xy * (_WindWay.z * gust * much * free);
    place += float3(sin(t * 2.6 + place.x * 1.9 + place.y * 1.3), sin(t * 3.1 + place.z * 2.3 + place.x) * 0.6, sin(t * 2.3 + place.z * 2.1 + place.y * 1.7)) * (_WindWay.w * much);
    return place;
}

TreeOut TreeVertex(TreeIn v)
{
    TreeOut o;
    UNITY_SETUP_INSTANCE_ID(v);
    float4 stand = UNITY_ACCESS_INSTANCED_PROP(Trees, _Stand), cells = UNITY_ACCESS_INSTANCED_PROP(Trees, _Cells);
    o.positionWS = Blown(TransformObjectToWorld(v.positionOS.xyz), v.colour.r, stand);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.uv = v.uv;
    half high = saturate((o.positionWS.y - stand.x - 1.0) / max(1.0, stand.y * 0.6 - 1.0));
    o.cell = half4(lerp(cells.xy, cells.zw, high), v.colour.g, v.colour.b);
    return o;
}

TreeOut TreeShadowVertex(TreeIn v)
{
    TreeOut o = TreeVertex(v);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 toLight = normalize(_LightPosition - o.positionWS);
#else
    float3 toLight = _LightDirection;
#endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, toLight)));
    return o;
}

void Holes(float2 uv) { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - 0.5); }

// Leaves right before the eyes thin out dot by dot, or nothing is seen under a willow. Their shadows stay whole.
void Thin(TreeOut i)
{
    float2 dot32 = floor(i.uv * 128.0);
    float chance = frac(sin(dot(dot32, float2(12.9898, 78.233))) * 43758.5453);
    float near = (distance(i.positionWS, _WorldSpaceCameraPos) - 0.7) / 1.8;
    clip(i.cell.w > 0.5 ? near - chance * 0.98 - 0.01 : 1.0);
}

half4 TreeShadow(TreeOut i) : SV_Target
{
    Holes(i.uv);
    return 0;
}

half4 TreeNothing(TreeOut i) : SV_Target
{
    Holes(i.uv);
    Thin(i);
    return 0;
}

half4 TreeNormals(TreeOut i, bool front : SV_IsFrontFace) : SV_Target
{
    Holes(i.uv);
    Thin(i);
    return half4(normalize(i.normalWS) * (front ? 1.0 : -1.0), 0);
}

half4 TreeFragment(TreeOut i, bool front : SV_IsFrontFace) : SV_Target
{
    half4 colour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
    clip(colour.a - 0.5);
    Thin(i);
    Surface s;
    s.position = i.positionWS;
    s.normal = s.face = normalize(i.normalWS) * (front ? 1.0 : -1.0);
    s.colour = colour.rgb * i.cell.z;
    s.gloss = 0.12;
    s.sky = i.cell.x;
    s.lamp = i.cell.y;
    s.occlusion = saturate(i.cell.z);
    // Light comes through leaves, but not so much that the facets are lost.
    s.through = 0.3 * i.cell.w;
    half3 light = GlubinaLight(s, i.positionCS);
    light += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, i.uv).rgb * _Glow;
    return half4(GlubinaFog(light, i.positionWS), 1);
}

#endif
