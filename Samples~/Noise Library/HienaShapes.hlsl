// HienaShapes.hlsl - HienaDev Noise Library, "Shapes" set
// -----------------------------------------------------------------------------
// More 2D signed-distance shapes, modifiers that work on any shape's Distance,
// and UV tools (repeat, mirror, transform, twist) for building complex shapes
// out of simple ones. Every shape returns Fill, OutlineMask and Distance
// (negative inside), like the shapes in HienaTools.hlsl.
// Shape formulas after Inigo Quilez (iquilezles.org/articles/distfunctions2d, MIT)
// and the hg_sdf library by Mercury (MIT).
// -----------------------------------------------------------------------------
#ifndef HIENA_SHAPES_INCLUDED
#define HIENA_SHAPES_INCLUDED

#include "HienaTools.hlsl"

#define HT_PI 3.14159265

float HT_Mod(float x, float y) { return x - y * floor(x / y); }

// ------------------------------------------------------------ distances -------
float HT_SdSegment(float2 p, float2 a, float2 b)
{
    float2 pa = p - a, ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-8));
    return length(pa - ba * h);
}

float HT_SdBezier(float2 pos, float2 A, float2 B, float2 C)
{
    float2 a = B - A;
    float2 b = A - 2.0 * B + C;
    if (dot(b, b) < 1e-7) return HT_SdSegment(pos, A, C); // control point on the line: straight
    float2 c = a * 2.0;
    float2 d = A - pos;
    float kk = 1.0 / dot(b, b);
    float kx = kk * dot(a, b);
    float ky = kk * (2.0 * dot(a, a) + dot(d, b)) / 3.0;
    float kz = kk * dot(d, a);
    float res;
    float p = ky - kx * kx;
    float p3 = p * p * p;
    float q = kx * (2.0 * kx * kx - 3.0 * ky) + kz;
    float h = q * q + 4.0 * p3;
    if (h >= 0.0)
    {
        h = sqrt(h);
        float2 x = (float2(h, -h) - q) / 2.0;
        float2 uv = sign(x) * pow(abs(x), 1.0 / 3.0);
        float t = saturate(uv.x + uv.y - kx);
        res = HT_Dot2(d + (c + b * t) * t);
    }
    else
    {
        float z = sqrt(-p);
        float v = acos(clamp(q / (p * z * 2.0), -1.0, 1.0)) / 3.0;
        float m = cos(v);
        float n = sin(v) * 1.732050808;
        float3 t = saturate(float3(m + m, -n - m, n - m) * z - kx);
        res = min(HT_Dot2(d + (c + b * t.x) * t.x), HT_Dot2(d + (c + b * t.y) * t.y));
    }
    return sqrt(res);
}

// Arc around +Y, half-aperture angle given by sc = (sin, cos).
float HT_SdArc(float2 p, float2 sc, float ra, float rb)
{
    p.x = abs(p.x);
    return ((sc.y * p.x > sc.x * p.y) ? length(p - sc * ra) : abs(length(p) - ra)) - rb;
}

float HT_SdPie(float2 p, float2 c, float r)
{
    p.x = abs(p.x);
    float l = length(p) - r;
    float m = length(p - c * clamp(dot(p, c), 0.0, r));
    return max(l, m * sign(c.y * p.x - c.x * p.y));
}

float HT_SdTriangle(float2 p, float r) // equilateral, r = half the side
{
    const float k = 1.732050808;
    p.x = abs(p.x) - r;
    p.y = p.y + r / k;
    if (p.x + k * p.y > 0.0) p = float2(p.x - k * p.y, -k * p.x - p.y) / 2.0;
    p.x -= clamp(p.x, -2.0 * r, 0.0);
    return -length(p) * sign(p.y);
}

float HT_SdEllipse(float2 p, float2 ab) // close approximation, exact on the axes
{
    ab = max(ab, 1e-4);
    float k0 = length(p / ab);
    float k1 = length(p / (ab * ab));
    return k0 * (k0 - 1.0) / max(k1, 1e-6);
}

float HT_SdMoon(float2 p, float d, float ra, float rb)
{
    p.y = abs(p.y);
    d = max(d, 1e-4);
    float a = (ra * ra - rb * rb + d * d) / (2.0 * d);
    float b = sqrt(max(ra * ra - a * a, 0.0));
    if (d * (p.x * b - p.y * a) > d * d * max(b - p.y, 0.0)) return length(p - float2(a, b));
    return max(length(p) - ra, -(length(p - float2(d, 0)) - rb));
}

// ---------------------------------------------------------------- shapes ------
void HT_ShapeSegment_float(float2 UV, float2 A, float2 B, float Thickness, float Softness, float Outline,
                           out float Fill, out float OutlineMask, out float Distance)
{
    Distance = HT_SdSegment(UV, A, B) - Thickness * 0.5;
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}

void HT_ShapeBezier_float(float2 UV, float2 A, float2 Control, float2 B, float Thickness, float Softness, float Outline,
                          out float Fill, out float OutlineMask, out float Distance)
{
    Distance = HT_SdBezier(UV, A, Control, B) - Thickness * 0.5;
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}

// Amount 0..1 of a full circle, starting at Rotation (0 = top) and going clockwise.
// Mode 0 = arc (a bent line with round ends), 1 = pie slice.
void HT_ShapeArc_float(float2 UV, float2 Center, float Size, float Thickness, float Amount, float Rotation, float Mode,
                       float Softness, float Outline, out float Fill, out float OutlineMask, out float Distance)
{
    float amt = saturate(Amount);
    float half_ = amt * HT_PI;
    float2 sc = float2(sin(half_), cos(half_));
    float2 p = HT_Rotate(UV - Center, Rotation + amt * 180.0);
    float r = Size * 0.5;
    if (Mode > 0.5) Distance = HT_SdPie(p, sc, r);
    else Distance = HT_SdArc(p, sc, r, Thickness * 0.5);
    if (amt <= 0.0) Distance = 1.0;
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}

void HT_ShapeTriangle_float(float2 UV, float2 Center, float Size, float Rotation, float Roundness, float Softness, float Outline,
                            out float Fill, out float OutlineMask, out float Distance)
{
    float r = Size * 0.5;
    float rr = saturate(Roundness) * r / 1.732050808 * 0.95;
    Distance = HT_SdTriangle(HT_ShapeSpace(UV, Center, Rotation), r - rr * 1.732050808) - rr;
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}

void HT_ShapeEllipse_float(float2 UV, float2 Center, float2 Size, float Rotation, float Softness, float Outline,
                           out float Fill, out float OutlineMask, out float Distance)
{
    Distance = HT_SdEllipse(HT_ShapeSpace(UV, Center, Rotation), Size * 0.5);
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}

// Offset 0..1: how far the cut-out circle moves (0 = nothing left, 1 = thin crescent... to full).
void HT_ShapeMoon_float(float2 UV, float2 Center, float Size, float Rotation, float Offset, float InnerSize, float Softness, float Outline,
                        out float Fill, out float OutlineMask, out float Distance)
{
    float ra = Size * 0.5;
    Distance = HT_SdMoon(HT_ShapeSpace(UV, Center, Rotation), Offset * ra, ra, InnerSize * ra);
    HT_SdfFinish(Distance, Softness, Outline, Fill, OutlineMask);
}

// ------------------------------------------------------------- modifiers ------
// Expand > 0 grows the shape and rounds its corners (< 0 shrinks it).
// Onion: a hollow shell of the shape, Thickness wide. Rings > 1 repeats the shell inwards and outwards.
void HT_SdfModify_float(float Distance, float Expand, float OnionThickness, float Rings, float RingSpacing,
                        out float Out, out float Onion)
{
    Out = Distance - Expand;
    float t = OnionThickness * 0.5;
    float n = max(floor(Rings), 1.0);
    float sp = max(RingSpacing, 1e-4);
    float d = Out;
    // nearest ring centre among n rings at 0, -sp, -2sp... (inside the shape) and 0 outside
    float k = clamp(round(-d / sp), 0.0, n - 1.0);
    Onion = abs(d + k * sp) - t;
}

void HT_SdfMorph_float(float A, float B, float T, out float Out)
{
    Out = lerp(A, B, saturate(T));
}

// Mode 0 = smooth (round fillet), 1 = chamfer (45 degree cut), 2 = stairs (Steps steps).
float HT_UnionStairs(float a, float b, float r, float n)
{
    float s = r / n;
    float u = b - r;
    return min(min(a, b), 0.5 * (u + a + abs(HT_Mod(u - a + s, 2.0 * s) - s)));
}
void HT_SdfJoin_float(float A, float B, float Radius, float Mode, float Steps,
                      out float Union, out float Subtract, out float Intersect)
{
    float r = max(Radius, 1e-5);
    if (Mode < 0.5)
    {
        HT_SdfCombine_float(A, B, r, Union, Subtract, Intersect);
    }
    else if (Mode < 1.5)
    {
        const float SQ = 0.70710678;
        Union = min(min(A, B), (A - r + B) * SQ);
        Intersect = max(max(A, B), (A + r + B) * SQ);
        Subtract = max(max(A, -B), (A + r - B) * SQ);
    }
    else
    {
        float n = max(round(Steps), 1.0);
        Union = HT_UnionStairs(A, B, r, n);
        Intersect = -HT_UnionStairs(-A, -B, r, n);
        Subtract = -HT_UnionStairs(-A, B, r, n);
    }
}

// Outer: a glow around the shape (1 inside). Inner: a glow along the inside edge.
void HT_SdfGlow_float(float Distance, float Radius, float Falloff, out float Outer, out float Inner)
{
    float r = max(Radius, 1e-5);
    float f = max(Falloff, 0.01);
    Outer = Distance <= 0.0 ? 1.0 : pow(saturate(1.0 - Distance / r), f);
    Inner = Distance > 0.0 ? 0.0 : pow(saturate(1.0 + Distance / r), f);
}

// Turns a shape into a raised height (0 outside, 1 on the plateau) and a tangent-space normal.
// Width: how wide the bevel is (UV units). Profile 0 = flat slope, 1 = round, 2 = smooth (S curve).
// Depth: how strong the normal is. Fragment stage only (uses screen-space derivatives).
void HT_SdfBevel_float(float Distance, float2 UV, float Width, float Profile, float Depth,
                       out float Height, out float3 Normal)
{
    float w = max(Width, 1e-5);
    float h = saturate(-Distance / w);
    float slope;
    if (Profile < 0.5)      { Height = h;                                   slope = 1.0; }
    else if (Profile < 1.5) { float q = 1.0 - h; Height = sqrt(saturate(1.0 - q * q)); slope = q / max(Height, 0.08); }
    else                    { Height = h * h * (3.0 - 2.0 * h);             slope = 6.0 * h * (1.0 - h); }
    if (Distance >= 0.0 || h >= 1.0) slope = 0.0;

    // gradient of Distance in UV space from screen-space derivatives
    float2 dUx = ddx(UV), dUy = ddy(UV);
    float dDx = ddx(Distance), dDy = ddy(Distance);
    float det = dUx.x * dUy.y - dUx.y * dUy.x;
    float2 g = abs(det) > 1e-12 ? float2(dDx * dUy.y - dDy * dUx.y, dUx.x * dDy - dUy.x * dDx) / det : float2(0, 0);
    g = g / max(length(g), 1e-6); // a distance field has a gradient of length 1
    float2 gh = -g * slope / w;   // height gradient
    Normal = normalize(float3(-gh * Depth, 1.0));
}


// Crisp edges at any zoom: the softness is one screen pixel (fwidth). Fragment stage only.
void HT_SdfCrispMask_float(float Distance, float Outline, out float Fill, out float OutlineMask)
{
    float s = max(fwidth(Distance) * 0.5, 1e-6);
    Fill = 1.0 - smoothstep(-s, s, Distance);
    OutlineMask = 1.0 - smoothstep(Outline * 0.5 - s, Outline * 0.5 + s, abs(Distance));
}

// ------------------------------------------------------------- UV tools -------
// Cells across and down. CellUV is 0..1 inside each cell (centre 0.5, 0.5), so any shape repeats per cell.
void HT_GridRepeat_float(float2 UV, float2 Cells, float RowOffset, float Seed,
                         out float2 CellUV, out float Random, out float2 CellID)
{
    float2 p = UV * Cells;
    float row = floor(p.y);
    p.x += RowOffset * HT_Mod(row, 2.0);
    float2 id = floor(p);
    CellUV = p - id;
    CellID = id;
    Random = HN_Hash12(id + Seed * 17.31);
}

// Count copies around Center. Draw a shape at Center + (0, distance) in the output UV and it is repeated.
// Mirror 1 makes each copy symmetric (kaleidoscope). Index: 0..1 per copy.
void HT_RadialRepeat_float(float2 UV, float2 Center, float Count, float Rotation, float Mirror,
                           out float2 Out, out float Index, out float Angle)
{
    float n = max(round(Count), 1.0);
    float2 p = UV - Center;
    float a = atan2(p.x, p.y) + radians(Rotation);
    float sector = 2.0 * HT_PI / n;
    float i = round(a / sector);
    float la = a - i * sector;
    if (Mirror > 0.5) la = abs(la);
    float r = length(p);
    Out = Center + r * float2(sin(la), cos(la));
    Index = HT_Mod(i, n) / n;
    Angle = HT_Mod(degrees(a), 360.0);
}

void HT_MirrorUV_float(float2 UV, float2 Center, float MirrorX, float MirrorY, float Rotation, out float2 Out)
{
    float2 p = HT_Rotate(UV - Center, -Rotation);
    if (MirrorX > 0.5) p.x = abs(p.x);
    if (MirrorY > 0.5) p.y = abs(p.y);
    Out = HT_Rotate(p, Rotation) + Center;
}

// Moves, turns and scales what you draw with the output UV (Scale 2 = twice as big).
void HT_Transform2D_float(float2 UV, float2 Offset, float Rotation, float2 Scale, float2 Pivot, out float2 Out)
{
    float2 s = sign(Scale) * max(abs(Scale), 1e-4);
    Out = HT_Rotate(UV - Pivot - Offset, -Rotation) / s + Pivot;
}

// Twist: degrees of turn at the edge (radius 0.5). Wave: sideways wobble, animated by WaveSpeed.
void HT_TwistWaveUV_float(float2 UV, float2 Center, float Twist, float WaveAmount, float WaveFrequency, float WaveSpeed, out float2 Out)
{
    float2 p = UV - Center;
    p = HT_Rotate(p, Twist * length(p) * 2.0);
    p.x += WaveAmount * sin((p.y * WaveFrequency + HN_TIME * WaveSpeed) * 2.0 * HT_PI);
    Out = p + Center;
}

#endif // HIENA_SHAPES_INCLUDED
