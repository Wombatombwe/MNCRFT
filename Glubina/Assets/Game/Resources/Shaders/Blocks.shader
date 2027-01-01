Shader "Glubina/Blocks"
{
    Properties
    {
        _Colours ("Colours", 2DArray) = "" {}
        _Reliefs ("Relief", 2DArray) = "" {}
        _Depth ("Depth of the relief", Float) = 0.05
        _Turf ("First tile with grass on parts, and the first after it", Vector) = (0, 0, 0, 0)
        _Leaves ("First tile with leaves on parts, the first after them, and after those as green as the land", Vector) = (0, 0, 0, 0)
        _Sculpted ("Blocks with a shape of their own", Float) = 0
        _Held ("One block in the hand", Float) = 0
        _Local ("Sky and lamp of what is in the hand", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ GLUBINA_PLAIN
            #include "GlubinaLight.hlsl"
            #include "GlubinaWind.hlsl"

            #define DIRT 2
            #define SIDE_OF_GRASS 63
            #define SEEN_DEEP 14.0
            // WorldView.TilesAtMost
            #define TILES 512.0
            // Mesher.SolidTiles
            #define SOLID_TILES 128.0
            // How deep the lowest places of a relief lie, in metres, as cube_blocks_to_game.py counts them.
            #define HOLLOW 0.12
            #define TILE_TEXELS 512.0

            // Tiles with blocks in the cube style, the first and the first after them. Their texels have hard edges.
            float4 _GlubinaCubes[8];

            TEXTURE2D_ARRAY(_Colours);
            SAMPLER(sampler_Colours);
            TEXTURE2D_ARRAY(_Reliefs);
            SAMPLER(sampler_Reliefs);
            CBUFFER_START(UnityPerMaterial)
            float _Depth;
            float4 _Turf;
            float4 _Leaves;
            float _Sculpted;
            float _Held;
            float4 _Local;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 normalOS : NORMAL;
                float4 uv : TEXCOORD0;      // along the face, tile, tiles per metre; 2 more: each block takes one of the four in its picture; 4 more: a gem; 8 more: too thin for hollows; 16 more: the picture lies on its side
                float4 shade : TEXCOORD1;   // sky, lamp, occlusion, height within the block
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                nointerpolation float2 kind : TEXCOORD3;
                half4 shade : TEXCOORD4;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o;
                o.positionWS = GlubinaStir(TransformObjectToWorld(v.positionOS.xyz), v.normalOS.w);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = _Held > 0.5 ? TransformObjectToWorldNormal(v.normalOS.xyz) : v.normalOS.xyz;
                o.uv = v.uv.xy;
                o.kind = v.uv.zw;
                o.shade = v.shade;
                if (_Held > 0.5) o.shade.xy = _Local.xy;
                return o;
            }

            // One of the four blocks in a picture, by its place on the face. Sculpted.Pick does the same.
            float2 Pick(float2 uv, float axis, bool cells)
            {
                if (!cells) return uv;
                int2 at = int2(floor(uv * 2.0));
                uint h = (uint)at.x * 374761393u + (uint)at.y * 668265263u + (uint)axis * 97531u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (float2(h & 1u, (h >> 1) & 1u) + frac(uv * 2.0)) * 0.5;
            }

            // Follows the look into the hollows of the relief.
            float2 Sink(float2 uv, float tile, float3 look, float2 dx, float2 dy, float perMetre, float strength, float axis, bool cells, float2 low, float2 high)
            {
                int steps = _Sculpted > 0.5 ? 22 : 14;
                float2 shift = -look.xy / max(look.z, 0.25) * (_Depth * strength * perMetre / steps);
                float level = 1.0, before = 1.0, ground = 1.0, groundBefore = 1.0;
                for (int n = 0; n < steps; n++)
                {
                    ground = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Reliefs, sampler_Reliefs, Pick(clamp(uv, low, high), axis, cells), tile, dx, dy).a;
                    if (ground >= level) break;
                    before = level;
                    groundBefore = ground;
                    level -= 1.0 / steps;
                    uv += shift;
                }
                float over = before - groundBefore, under = ground - level;
                return clamp(uv - shift * saturate(under / max(over + under, 0.0001)), low, high);
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float3 face = normalize(i.normalWS);
                float axis = floor(i.kind.x / TILES + 0.001);
                // Relief is drawn along these two directions of the world.
                float3 right = axis < 0.5 ? float3(0, 0, 1) : float3(1, 0, 0);
                float3 up = axis > 0.5 && axis < 1.5 ? float3(0, 0, 1) : float3(0, 1, 0);
                float tile = round(i.kind.x - axis * TILES), perMetre = i.kind.y;
                bool turned = perMetre > 15.9;
                if (turned)
                {
                    perMetre -= 16.0;
                    float3 other = right;
                    right = up;
                    up = other;
                }
                bool thin = perMetre > 7.9;
                if (thin) perMetre -= 8.0;
                bool gem = perMetre > 3.9;
                if (gem) perMetre -= 4.0;
                bool cells = perMetre > 1.9;
                if (cells) perMetre -= 2.0;
                bool side = tile == SIDE_OF_GRASS;
                if (_Held > 0.5)
                {
                    right = TransformObjectToWorldDir(right);
                    up = TransformObjectToWorldDir(up);
                }
                bool cut = side && _Sculpted > 0.5;
                float base = side && !cut ? DIRT : tile;
                // Around a rounded edge the picture follows the surface.
                // The wall of a hollow may stand along one of them: then that one is nothing, for there is no way to follow.
                right -= face * dot(right, face);
                up -= face * dot(up, face);
                right *= rsqrt(max(dot(right, right), 0.0001));
                up *= rsqrt(max(dot(up, up), 0.0001));
                float2 uv = i.uv, dx = ddx(uv), dy = ddy(uv);
                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float away = length(toEye);
                float2 lawn = i.positionWS.xz * perMetre, lawnX = ddx(lawn), lawnY = ddy(lawn);

#if !defined(GLUBINA_PLAIN)
                UNITY_BRANCH
                if (_Depth > 0.0 && away < SEEN_DEEP && !gem && !thin)
                {
                    // The cut through a meadow has an upper and a lower end.
                    float row = floor(uv.y * 2.0) * 0.5;
                    float2 low = cut ? float2(-1000.0, row + 0.004) : -1000.0, high = cut ? float2(1000.0, row + 0.496) : 1000.0;
                    float3 look = toEye / away;
                    uv = Sink(uv, base, float3(dot(look, right), dot(look, up), dot(look, face)), dx, dy, perMetre, saturate(2.0 - 2.0 * away / SEEN_DEEP) * (_Sculpted > 0.5 ? saturate(dot(look, face) * 2.8) : 1.0), axis, cells, low, high);
                }
#endif
                uv = Pick(uv, axis, cells);

                bool cube = false;
                // Four sides of a block of parts share a tile. From afar they must not run into one another.
                if (tile >= SOLID_TILES)
                {
                    float wide = max(max(length(dx), length(dy)), 0.0001), fit = min(1.0, 0.05 / wide);
                    dx *= fit;
                    dy *= fit;
                    wide *= fit;
                    float2 low = floor(uv * 2.0) * 0.5;
                    uv = clamp(uv, low + wide, low + 0.5 - wide);
                    // Close by, a texel of the picture is blended with the next only where the two meet within one point of the screen.
                    for (int n = 0; n < 8; n++) cube = cube || tile >= _GlubinaCubes[n].x && tile < _GlubinaCubes[n].y;
                    if (cube)
                    {
                        float2 texel = uv * TILE_TEXELS, seam = floor(texel + 0.5);
                        uv = (seam + clamp((texel - seam) / clamp((abs(dx) + abs(dy)) * TILE_TEXELS, 0.001, 1.0), -0.5, 0.5)) / TILE_TEXELS;
                    }
                }

                half4 colour = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Colours, sampler_Colours, uv, base, dx, dy);
                half4 relief = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Reliefs, sampler_Reliefs, uv, base, dx, dy);
                half glow = 1.0 - colour.a, hanging = 0.0;
                UNITY_BRANCH
                if (side)
                {
                    float2 hang = float2(i.uv.x, clamp(i.shade.w, 0.02, 0.985) * 0.5);
                    half4 blades = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Colours, sampler_Colours, hang, tile, dx, dy);
                    half4 bent = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Reliefs, sampler_Reliefs, hang, tile, dx, dy);
                    // The blades throw a little shade on the earth below them.
                    half shade = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Colours, sampler_Colours, hang + float2(0, 0.02), tile, dx, dy).a;
                    half there = cut ? colour.a : blades.a;
                    if (!cut)
                    {
                        colour.rgb = lerp(colour.rgb * lerp(1.0, 0.55, shade), blades.rgb, there);
                        relief = lerp(relief, bent, there);
                    }
                    // Grass grows on over the rounded brow and at the foot, so a step never looks like a dark crack.
                    half4 turf = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Colours, sampler_Colours, lawn, 1.0, lawnX, lawnY);
                    half4 turfBent = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Reliefs, sampler_Reliefs, lawn, 1.0, lawnX, lawnY);
                    half over = saturate((face.y - 0.34 + turfBent.a * 0.24) * 5.0);
                    // From above and nearly edge-on the hanging blades hide the earth.
                    float3 seen = toEye / away;
                    over = max(over, saturate(1.5 - dot(seen, face) * 4.0) * saturate(seen.y * 4.0 - 1.0));
                    colour.rgb = lerp(colour.rgb, turf.rgb, over);
                    relief = lerp(relief, turfBent, over);
                    glow = 0.0;
                    hanging = max(there, over);
                }

                // Such a tile says where it is grass, not where it glows.
                bool leaves = tile >= _Leaves.x && tile < _Leaves.y;
                bool turf = tile >= _Turf.x && tile < _Turf.y || leaves && tile < _Leaves.z;
                if (turf)
                {
                    hanging = glow;
                    glow = 0.0;
                }

                // Large patches, so that the land does not look like wallpaper.
#if defined(GLUBINA_PLAIN)
                float patch = 0.5;
#else
                // A block in the hand must not change its colour on the way.
                float patch = _Held > 0.5 ? 0.5 : GlubinaNoise(i.positionWS * 0.21) * 0.6 + GlubinaNoise(i.positionWS * 0.9) * 0.4;
                colour.rgb *= lerp(0.8, 1.18, patch);
                bool green = tile == 1.0 || side || tile == 17.0;
                if (green) colour.rgb *= lerp(half3(1.0, 1.0, 1.0), half3(1.14, 1.02, 0.78), saturate(GlubinaNoise(i.positionWS * 0.08 + 7.0) * 1.6 - 0.5));
#endif
                if (tile == 1.0 || tile == 17.0) colour.rgb *= GlubinaGreen(i.positionWS);
                else if (side || turf) colour.rgb *= lerp(half3(1.0, 1.0, 1.0), GlubinaGreen(i.positionWS), hanging);
                // Blocks stay countable: a hint of a line where two of them meet.
                if (perMetre < 0.9 && _Sculpted < 0.5)
                {
                    float2 place = abs(frac(i.uv / perMetre) - 0.5);
                    float wide = 0.012 + away * 0.0012;
                    colour.rgb *= 1.0 - 0.07 * smoothstep(0.5 - wide, 0.5, max(place.x, place.y)) * saturate(1.5 - away / 24.0);
                }

                float2 bend = gem ? 0.0 : relief.xy * 2.0 - 1.0;
                float straight = sqrt(saturate(1.0 - dot(bend, bend)));
                Surface s;
                s.position = i.positionWS;
                s.face = face;
                s.normal = normalize(right * bend.x + up * bend.y + face * straight);
                s.colour = colour.rgb;
                s.gloss = relief.z;
                s.sky = i.shade.x;
                s.lamp = i.shade.y;
                half low = lerp(0.72, 1.0, relief.a);
#if !defined(GLUBINA_PLAIN)
                // From afar such a block is a flat picture. One would see the wall behind a hollow there, so it is drawn, or it would spring up when one comes near.
                UNITY_BRANCH
                if (cube && perMetre < 0.6 && relief.a < 0.97)
                {
                    float3 look = toEye / away;
                    float2 sight = float2(dot(look, right), dot(look, up));
                    float2 quarter = floor(uv * 2.0) * 0.5;
                    float2 behind = clamp(uv - sight * ((1.0 - relief.a) * HOLLOW * 0.5 / max(dot(look, face), 0.15)), quarter + 0.008, quarter + 0.492);
                    half wall = saturate((SAMPLE_TEXTURE2D_ARRAY_GRAD(_Reliefs, sampler_Reliefs, behind, base, dx, dy).a - relief.a) * 12.0);
                    float3 outward = abs(sight.x) > abs(sight.y) ? right * sign(sight.x) : up * sign(sight.y);
                    s.normal = normalize(lerp(s.normal, outward, wall));
                    low *= 1.0 - 0.5 * wall;
                }
#endif
                s.occlusion = i.shade.z * low;
                s.through = leaves ? 0.35 : 0.0;
                half3 light = GlubinaLight(s, i.positionCS);
                light += colour.rgb * (glow * 2.4 * (0.85 + 0.15 * sin(_Time.y * 1.7 + patch * 9.0)));
                return half4(GlubinaFog(light, i.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment NothingFragment
            #include "GlubinaPasses.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Depth;
            float4 _Turf;
            float4 _Leaves;
            float _Sculpted;
            float _Held;
            float4 _Local;
            CBUFFER_END
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex SolidVertex
            #pragma fragment NothingFragment
            #include "GlubinaPasses.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Depth;
            float4 _Turf;
            float4 _Leaves;
            float _Sculpted;
            float _Held;
            float4 _Local;
            CBUFFER_END
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex SolidVertex
            #pragma fragment NormalsFragment
            #include "GlubinaPasses.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Depth;
            float4 _Turf;
            float4 _Leaves;
            float _Sculpted;
            float _Held;
            float4 _Local;
            CBUFFER_END
            ENDHLSL
        }
    }
}
