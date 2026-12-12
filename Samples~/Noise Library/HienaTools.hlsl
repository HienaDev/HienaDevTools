// HienaTools.hlsl - HienaDev Noise Library, "Tools" set
// -----------------------------------------------------------------------------
// Shader Graph helpers that other tools have built in (Unreal, Blender,
// Substance, Material Maker) and Unity doesn't: no-tile texture sampling,
// height blending, slope / height masks, colour ramps, SDF shapes and a tile
// sampler. Every entry point is HT_<Name>_float for Custom Function nodes.
// -----------------------------------------------------------------------------
#ifndef HIENA_TOOLS_INCLUDED
#define HIENA_TOOLS_INCLUDED

#include "HienaNoise.hlsl"

float2 HT_Rotate(float2 p, float angleDeg)
{
    float a = radians(angleDeg);
    float s = sin(a), c = cos(a);
    return float2(c * p.x - s * p.y, s * p.x + c * p.y);
}

// ------------------------------------------------------------- No-Tile --------
// Samples a tiling texture so the repeat disappears: a low-frequency noise picks
// one of many random offsets per area and blends between two of them. Two
// samples, correct mip-maps. Variation 0 = plain sampling.
void HT_NoTileSample_float(UnityTexture2D Texture, float2 UV, float Tiling, float Variation, float PatchSize, float Seed, out float4 Out)
{
    float2 uv = UV * Tiling;
    float2 dx = ddx(uv), dy = ddy(uv);
    float k = HN_ValueRaw2(uv / max(PatchSize, 0.01) + HN_SeedOffset2(Seed));
    float l = k * 8.0;
    float ia = floor(l);
    float f = l - ia;
    float2 offA = HN_Hash22(float2(ia, 3.0 + Seed)) * Variation;
    float2 offB = HN_Hash22(float2(ia + 1.0, 3.0 + Seed)) * Variation;
    float4 a = SAMPLE_TEXTURE2D_GRAD(Texture.tex, Texture.samplerstate, uv + offA, dx, dy);
    float4 b = SAMPLE_TEXTURE2D_GRAD(Texture.tex, Texture.samplerstate, uv + offB, dx, dy);
    float4 d = a - b;
    float t = smoothstep(0.2, 0.8, f - 0.1 * (d.x + d.y + d.z));
    Out = lerp(a, b, t);
}

// ---------------------------------------------------------- Height Blend ------
// Blends B over A using both heights, like Unreal's HeightLerp: B fills the
// low parts of A first (sand between stones, snow in the cracks), with a sharp
// edge. Mask 0 = all A, 1 = all B. Transition = how soft the edge is.
// BlendMask is the final mix, to blend normals / smoothness the same way.
void HT_HeightBlend_float(float4 A, float HeightA, float4 B, float HeightB, float Mask, float Transition,
                          out float4 Out, out float BlendMask, out float Height)
{
    float ha = HeightA + (1.0 - Mask) * 1.0;
    float hb = HeightB + Mask * 1.0;
    float t = max(Transition, 0.001);
    float top = max(ha, hb) - t;
    float wa = max(ha - top, 0.0);
    float wb = max(hb - top, 0.0);
    BlendMask = wb / max(wa + wb, 0.0001);
    Out = lerp(A, B, BlendMask);
    Height = lerp(HeightA, HeightB, BlendMask);
}

// ------------------------------------------------------- slope / height -------
// Slope Mask: 1 where the surface faces Direction (up = snow / moss on top),
// fading out past Angle degrees. Breakup roughens the edge with noise.
void HT_SlopeMask_float(float3 Normal, float3 Position, float3 Direction, float Angle, float Softness, float Breakup, out float Out)
{
    float c = dot(normalize(Normal), normalize(Direction));
    float deg = degrees(acos(clamp(c, -1.0, 1.0)));
    float n = (HN_PerlinRaw3(Position * 2.0) * 0.5 + 0.5 - 0.5) * Breakup * 30.0;
    Out = 1.0 - smoothstep(Angle - Softness, Angle + Softness, deg + n);
}

// Height Mask: 0 below Height, 1 above (world Y), with a noisy soft edge.
void HT_HeightMask_float(float3 Position, float Height, float Softness, float Breakup, float NoiseScale, out float Out)
{
    float n = HN_PerlinRaw3(Position * NoiseScale) * Breakup;
    Out = smoothstep(Height - Softness, Height + Softness, Position.y + n);
}

// Sphere Mask (Unreal): 1 inside Radius around Center, fading to 0. Hardness 0..1.
void HT_SphereMask_float(float3 Position, float3 Center, float Radius, float Hardness, out float Out)
{
    float d = length(Position - Center) / max(Radius, 0.0001);
    float h = saturate(Hardness);
    Out = 1.0 - saturate((d - h) / max(1.0 - h, 0.0001));
}

// ------------------------------------------------------------ colour ramp -----
// Like Blender's Color Ramp. Mode 0 = linear, 1 = constant (hard steps), 2 = smooth.
float HT_RampT(float t, float a, float b, float mode)
{
    float x = saturate((t - a) / max(b - a, 0.00001));
    if (mode > 1.5) return smoothstep(0.0, 1.0, x);
    if (mode > 0.5) return step(1.0, x);
    return x;
}
void HT_ColorRamp3_float(float T, float4 Color1, float Position1, float4 Color2, float Position2, float4 Color3, float Position3,
                         float Mode, out float4 Out)
{
    Out = Color1;
    Out = lerp(Out, Color2, HT_RampT(T, Position1, Position2, Mode));
    Out = lerp(Out, Color3, HT_RampT(T, Position2, Position3, Mode));
}
void HT_ColorRamp5_float(float T, float4 Color1, float Position1, float4 Color2, float Position2, float4 Color3, float Position3,
                         float4 Color4, float Position4, float4 Color5, float Position5, float Mode, out float4 Out)
{
    Out = Color1;
    Out = lerp(Out, Color2, HT_RampT(T, Position1, Position2, Mode));
    Out = lerp(Out, Color3, HT_RampT(T, Position2, Position3, Mode));
    Out = lerp(Out, Color4, HT_RampT(T, Position3, Position4, Mode));
    Out = lerp(Out, Color5, HT_RampT(T, Position4, Position5, Mode));
}

// ------------------------------------------------------------- SDF shapes -----
// Every shape: UV, Center, Size, Rotation (degrees), Softness, Outline width.
// Fill = inside, Outline = a line along the edge, Distance = signed distance
// (negative inside), in UV units, for SDF Combine or your own effects.
float2 HT_ShapeSpace(float2 uv, float2 center, float rotation) { return HT_Rotate(uv - center, -rotation); }

void HT_SdfFinish(float d, float softness, float outline, out float fill, out float line_)
{
    float s = max(softness, 0.0001);
    fill = 1.0 - smoothstep(-s, s, d);
    line_ = 1.0 - smoothstep(outline * 0.5 - s, outline * 0.5 + s, abs(d));
}

float HT_SdCircle(float2 p, float r) { return length(p) - r; }
float HT_SdBox(float2 p, float2 b, float r)
{
    r = min(r, min(b.x, b.y));
    float2 q = abs(p) - b + r;
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}
// Regular polygon and star: Inigo Quilez's exact 2D SDFs (MIT).
float HT_SdPolygon(float2 p, float r, float n)
{
    n = max(3.0, floor(n));
    float an = 3.14159265 / n;
    float a = atan2(p.x, p.y);
    float bn = a - 2.0 * an * floor(a / (2.0 * an)) - an;
    p = length(p) * float2(cos(bn), abs(sin(bn)));
    p -= r * float2(cos(an), sin(an));
    p.y += clamp(-p.y, 0.0, r * sin(an));
    return length(p) * sign(p.x);
}
float HT_SdStar(float2 p, float r, float n, float inner)
{
    n = max(3.0, floor(n));
    float m = lerp(2.0, n, saturate(1.0 - inner)); // inner 0 = thin spikes, 1 = almost a polygon
    float an = 3.14159265 / n;
    float en = 3.14159265 / m;
    float2 acs = float2(cos(an), sin(an));
    float2 ecs = float2(cos(en), sin(en));
    float a = atan2(p.x, p.y);
    float bn = a - 2.0 * an * floor(a / (2.0 * an)) - an;
    p = length(p) * float2(cos(bn), abs(sin(bn)));
    p -= r * acs;
    p += ecs * clamp(-dot(p, ecs), 0.0, r * acs.y / ecs.y);
    return length(p) * sign(p.x);
}
float HT_Dot2(float2 v) { return dot(v, v); }
float HT_SdHeart(float2 p, float r)
{
    float2 q = p / max(r, 0.0001) * 0.6 + float2(0.0, 0.5);
    q.x = abs(q.x);
    float d;
    if (q.y + q.x > 1.0) d = sqrt(HT_Dot2(q - float2(0.25, 0.75))) - sqrt(2.0) / 4.0;
    else d = sqrt(min(HT_Dot2(q - float2(0.0, 1.0)), HT_Dot2(q - 0.5 * max(q.x + q.y, 0.0)))) * sign(q.x - q.y);
    return d * r / 0.6;
}

void HT_ShapeCircle_float(float2 UV, float2 Center, float Size, float Softness, float Outline, out float Fill, out float OutlineMask, out float Distance)
{
    Distance = HT_SdCircle(UV - Center, Size * 0.5);
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}
void HT_ShapeBox_float(float2 UV, float2 Center, float2 Size, float Rotation, float Roundness, float Softness, float Outline,
                       out float Fill, out float OutlineMask, out float Distance)
{
    Distance = HT_SdBox(HT_ShapeSpace(UV, Center, Rotation), Size * 0.5, Roundness * 0.5 * min(Size.x, Size.y));
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}
void HT_ShapePolygon_float(float2 UV, float2 Center, float Size, float Rotation, float Sides, float Softness, float Outline,
                           out float Fill, out float OutlineMask, out float Distance)
{
    Distance = HT_SdPolygon(HT_ShapeSpace(UV, Center, Rotation), Size * 0.5, Sides);
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}
void HT_ShapeStar_float(float2 UV, float2 Center, float Size, float Rotation, float Points, float Inner, float Softness, float Outline,
                        out float Fill, out float OutlineMask, out float Distance)
{
    Distance = HT_SdStar(HT_ShapeSpace(UV, Center, Rotation), Size * 0.5, Points, Inner);
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}
void HT_ShapeRing_float(float2 UV, float2 Center, float Size, float Thickness, float Softness, float Outline,
                        out float Fill, out float OutlineMask, out float Distance)
{
    Distance = abs(length(UV - Center) - Size * 0.5) - Thickness * 0.5;
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}
void HT_ShapeCross_float(float2 UV, float2 Center, float Size, float Rotation, float Thickness, float Softness, float Outline,
                         out float Fill, out float OutlineMask, out float Distance)
{
    float2 p = HT_ShapeSpace(UV, Center, Rotation);
    float h = Size * 0.5, t = Thickness * 0.5;
    Distance = min(HT_SdBox(p, float2(h, t), 0.0), HT_SdBox(p, float2(t, h), 0.0));
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}
void HT_ShapeHeart_float(float2 UV, float2 Center, float Size, float Rotation, float Softness, float Outline,
                         out float Fill, out float OutlineMask, out float Distance)
{
    Distance = HT_SdHeart(HT_ShapeSpace(UV, Center, Rotation), Size * 0.5);
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}

// Combine two SDF distances. Smoothness > 0 melts them together (metaballs).
void HT_SdfCombine_float(float A, float B, float Smoothness, out float Union, out float Subtract, out float Intersect)
{
    float k = max(Smoothness, 0.00001);
    float h = saturate(0.5 + 0.5 * (B - A) / k);
    Union = lerp(B, A, h) - k * h * (1.0 - h);
    h = saturate(0.5 - 0.5 * (A + B) / k);
    Subtract = lerp(A, -B, h) + k * h * (1.0 - h);
    h = saturate(0.5 - 0.5 * (B - A) / k);
    Intersect = lerp(B, A, h) + k * h * (1.0 - h);
}

// Turn any distance into a fill and an outline.
void HT_SdfToMask_float(float Distance, float Softness, float Outline, out float Fill, out float OutlineMask)
{
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}

// ------------------------------------------------------------ tile sampler ----
// Scatters shapes on a grid (Material Maker / Substance "Tile Sampler"):
// Shape 0 circle, 1 rounded square, 2 hexagon, 3 star, 4 diamond.
// Mask = the shapes, Value = random 0..1 per shape (colour it), TileUV = 0..1
// inside each shape, turned with it (sample a texture there), Distance = SDF.
float HT_TileShape(float2 p, float shape)
{
    if (shape < 0.5) return HT_SdCircle(p, 0.5);
    if (shape < 1.5) return HT_SdBox(p, float2(0.5, 0.5), 0.15);
    if (shape < 2.5) return HT_SdPolygon(p, 0.5, 6.0);
    if (shape < 3.5) return HT_SdStar(p, 0.5, 5.0, 0.5);
    return HT_SdPolygon(p, 0.5, 4.0);
}

void HT_TileSampler_float(float2 UV, float2 Tiles, float Shape, float Size, float SizeRandom, float RotationRandom,
                          float OffsetRandom, float RowOffset, float Density, float Softness, float Seed,
                          out float Mask, out float Value, out float2 TileUV, out float Distance)
{
    float2 p = UV * Tiles;
    float row = floor(p.y);
    p.x += RowOffset * row;
    float2 n = floor(p);
    float2 f = p - n;
    Distance = 8.0;
    Value = 0.0;
    TileUV = float2(0.0, 0.0);
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 cell = n + g;
        float4 h = float4(HN_Hash33(float3(cell, Seed * 13.0 + 1.0)), HN_Hash13(float3(cell, Seed * 13.0 + 2.0)));
        if (h.w > Density) continue;
        float size = Size * lerp(1.0, h.x * 0.8 + 0.2, saturate(SizeRandom));
        float2 centre = g + 0.5 + (h.yz - 0.5) * OffsetRandom;
        float2 local = HT_Rotate(f - centre, h.x * 360.0 * RotationRandom) / max(size, 0.001);
        float d = HT_TileShape(local, Shape) * size;
        if (d < Distance)
        {
            Distance = d;
            Value = h.y;
            TileUV = local + 0.5;
        }
    }
    float s = max(Softness, 0.0001);
    Mask = 1.0 - smoothstep(-s, s, Distance);
}

// ------------------------------------------------------------ depth fade ------
// Used by the Depth Fade sub-graph (Scene Depth node, Eye mode, feeds SceneEyeDepth).
void HT_DepthFade_float(float SceneEyeDepth, float4 ScreenPositionRaw, float Distance, out float Fade, out float Intersection)
{
    float eye = ScreenPositionRaw.w;
    float diff = SceneEyeDepth - eye;
    Fade = saturate(diff / max(Distance, 0.0001));
    Intersection = 1.0 - Fade;
}

#endif // HIENA_TOOLS_INCLUDED
