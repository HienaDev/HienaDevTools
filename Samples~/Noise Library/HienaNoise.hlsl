// HienaNoise.hlsl - HienaDev Noise Library
// -----------------------------------------------------------------------------
// Procedural noises for Shader Graph (Custom Function node, "File" mode) and for
// hand-written shaders (#include this file and call the HN_* functions).
//
// Every Shader Graph entry point is HN_<Name>_float(inputs..., out outputs...).
// Scalar outputs are in 0..1 unless the name says otherwise (Curl gives a
// signed direction, Warp gives a signed offset).
//
// Inputs used everywhere:
//   UV / Position  where to sample (2D noises take a float2, 3D take a float3)
//   Scale          how many noise cells fit in one unit of UV / one metre
//   Seed           any number; a different seed gives a different pattern
//
// Simplex noise is based on "webgl-noise" by Ashima Arts / Stefan Gustavson
// (MIT License, https://github.com/stegu/webgl-noise). Hashes are PCG3D
// (Jarzynski & Olano, "Hash Functions for GPU Rendering", 2020).
// -----------------------------------------------------------------------------
#ifndef HIENA_NOISE_INCLUDED
#define HIENA_NOISE_INCLUDED

#define HN_MAX_OCTAVES 10

// ---------------------------------------------------------------- hashes ----
// Integer PCG hashes (Jarzynski & Olano 2020): no patterns, same on every GPU.
// Inputs are cell coordinates (whole numbers stored in floats).
uint3 HN_Pcg3(uint3 v)
{
    v = v * 1664525u + 1013904223u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    v ^= v >> 16u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    return v;
}

uint3 HN_Cell3(float3 c) { return (uint3)((int3)floor(c + 0.5)); }

float3 HN_Hash33(float3 c) { return float3(HN_Pcg3(HN_Cell3(c)) >> 8u) * (1.0 / 16777216.0); }
float  HN_Hash13(float3 c) { return HN_Hash33(c).x; }
float2 HN_Hash22(float2 c) { return HN_Hash33(float3(c, 0.0)).xy; }
float  HN_Hash12(float2 c) { return HN_Hash33(float3(c, 0.0)).x; }

// A seed becomes an offset of the sample point (kept small enough to stay exact).
// Any seed (even 0.5 or 1234) moves the pattern somewhere else entirely.
float3 HN_SeedOffset3(float seed)
{
    float3 h = HN_Hash33(float3(floor(seed), 1013.0, 2027.0));
    float3 g = HN_Hash33(float3(floor(seed) + 1.0, 1013.0, 2027.0));
    return floor(lerp(h, g, frac(seed)) * 1024.0) + frac(seed) * float3(0.37, 0.61, 0.83);
}
float2 HN_SeedOffset2(float seed) { return HN_SeedOffset3(seed).xy; }

float2 HN_Fade(float2 t) { return t * t * t * (t * (t * 6.0 - 15.0) + 10.0); }
float3 HN_Fade(float3 t) { return t * t * t * (t * (t * 6.0 - 15.0) + 10.0); }

// ------------------------------------------------------- value noise --------
// Raw: 0..1
float HN_ValueRaw2(float2 p)
{
    float2 i = floor(p);
    float2 f = HN_Fade(p - i);
    float a = HN_Hash12(i);
    float b = HN_Hash12(i + float2(1, 0));
    float c = HN_Hash12(i + float2(0, 1));
    float d = HN_Hash12(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float HN_ValueRaw3(float3 p)
{
    float3 i = floor(p);
    float3 f = HN_Fade(p - i);
    float n000 = HN_Hash13(i);
    float n100 = HN_Hash13(i + float3(1, 0, 0));
    float n010 = HN_Hash13(i + float3(0, 1, 0));
    float n110 = HN_Hash13(i + float3(1, 1, 0));
    float n001 = HN_Hash13(i + float3(0, 0, 1));
    float n101 = HN_Hash13(i + float3(1, 0, 1));
    float n011 = HN_Hash13(i + float3(0, 1, 1));
    float n111 = HN_Hash13(i + float3(1, 1, 1));
    float x00 = lerp(n000, n100, f.x);
    float x10 = lerp(n010, n110, f.x);
    float x01 = lerp(n001, n101, f.x);
    float x11 = lerp(n011, n111, f.x);
    return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
}

// ------------------------------------------- gradient (Perlin) noise --------
// Raw: about -1..1. The optional period makes the noise tile (0 = no tiling).
float2 HN_Grad2(float2 cell)
{
    float a = HN_Hash12(cell) * 6.2831853;
    return float2(cos(a), sin(a));
}

float3 HN_Grad3(float3 cell)
{
    // Uniform direction on the sphere.
    float3 h = HN_Hash33(cell);
    float z = h.x * 2.0 - 1.0;
    float a = h.y * 6.2831853;
    float r = sqrt(saturate(1.0 - z * z));
    return float3(r * cos(a), r * sin(a), z);
}

float2 HN_WrapCell(float2 c, float2 period)
{
    return (period.x > 0.0) ? c - period * floor(c / max(period, 1.0)) : c; // period is >= 1 when used
}

float HN_PerlinRawTiled2(float2 p, float2 period)
{
    float2 i = floor(p);
    float2 f = p - i; // same p for both, so cell and offset always agree
    float2 u = HN_Fade(f);
    float a = dot(HN_Grad2(HN_WrapCell(i, period)), f);
    float b = dot(HN_Grad2(HN_WrapCell(i + float2(1, 0), period)), f - float2(1, 0));
    float c = dot(HN_Grad2(HN_WrapCell(i + float2(0, 1), period)), f - float2(0, 1));
    float d = dot(HN_Grad2(HN_WrapCell(i + float2(1, 1), period)), f - float2(1, 1));
    return clamp(lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y) * 1.6, -1.0, 1.0);
}

float HN_PerlinRaw2(float2 p) { return HN_PerlinRawTiled2(p, float2(0, 0)); }

float HN_PerlinRaw3(float3 p)
{
    float3 i = floor(p);
    float3 f = p - i; // same p for both, so cell and offset always agree
    float3 u = HN_Fade(f);
    float n000 = dot(HN_Grad3(i), f);
    float n100 = dot(HN_Grad3(i + float3(1, 0, 0)), f - float3(1, 0, 0));
    float n010 = dot(HN_Grad3(i + float3(0, 1, 0)), f - float3(0, 1, 0));
    float n110 = dot(HN_Grad3(i + float3(1, 1, 0)), f - float3(1, 1, 0));
    float n001 = dot(HN_Grad3(i + float3(0, 0, 1)), f - float3(0, 0, 1));
    float n101 = dot(HN_Grad3(i + float3(1, 0, 1)), f - float3(1, 0, 1));
    float n011 = dot(HN_Grad3(i + float3(0, 1, 1)), f - float3(0, 1, 1));
    float n111 = dot(HN_Grad3(i + float3(1, 1, 1)), f - float3(1, 1, 1));
    float x00 = lerp(n000, n100, u.x);
    float x10 = lerp(n010, n110, u.x);
    float x01 = lerp(n001, n101, u.x);
    float x11 = lerp(n011, n111, u.x);
    return clamp(lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z) * 2.1, -1.0, 1.0);
}

// --------------------------------------------------------- simplex ----------
// Raw: about -1..1 (Ashima Arts / Stefan Gustavson, MIT)
float3 HN_Mod289(float3 x) { return x - floor(x * (1.0 / 289.0)) * 289.0; }
float4 HN_Mod289(float4 x) { return x - floor(x * (1.0 / 289.0)) * 289.0; }
float2 HN_Mod289(float2 x) { return x - floor(x * (1.0 / 289.0)) * 289.0; }
float3 HN_Permute(float3 x) { return HN_Mod289(((x * 34.0) + 10.0) * x); }
float4 HN_Permute(float4 x) { return HN_Mod289(((x * 34.0) + 10.0) * x); }
float4 HN_TaylorInvSqrt(float4 r) { return 1.79284291400159 - 0.85373472095314 * r; }

float HN_SimplexRaw2(float2 v)
{
    const float4 C = float4(0.211324865405187, 0.366025403784439, -0.577350269189626, 0.024390243902439);
    float2 i = floor(v + dot(v, C.yy));
    float2 x0 = v - i + dot(i, C.xx);
    float2 i1 = (x0.x > x0.y) ? float2(1.0, 0.0) : float2(0.0, 1.0);
    float4 x12 = x0.xyxy + C.xxzz;
    x12.xy -= i1;
    i = HN_Mod289(i);
    float3 p = HN_Permute(HN_Permute(i.y + float3(0.0, i1.y, 1.0)) + i.x + float3(0.0, i1.x, 1.0));
    float3 m = max(0.5 - float3(dot(x0, x0), dot(x12.xy, x12.xy), dot(x12.zw, x12.zw)), 0.0);
    m = m * m;
    m = m * m;
    float3 x = 2.0 * frac(p * C.www) - 1.0;
    float3 h = abs(x) - 0.5;
    float3 ox = floor(x + 0.5);
    float3 a0 = x - ox;
    m *= 1.79284291400159 - 0.85373472095314 * (a0 * a0 + h * h);
    float3 g;
    g.x = a0.x * x0.x + h.x * x0.y;
    g.yz = a0.yz * x12.xz + h.yz * x12.yw;
    return 130.0 * dot(m, g);
}

float HN_SimplexRaw3(float3 v)
{
    const float2 C = float2(1.0 / 6.0, 1.0 / 3.0);
    const float4 D = float4(0.0, 0.5, 1.0, 2.0);
    float3 i = floor(v + dot(v, C.yyy));
    float3 x0 = v - i + dot(i, C.xxx);
    float3 g = step(x0.yzx, x0.xyz);
    float3 l = 1.0 - g;
    float3 i1 = min(g.xyz, l.zxy);
    float3 i2 = max(g.xyz, l.zxy);
    float3 x1 = x0 - i1 + C.xxx;
    float3 x2 = x0 - i2 + C.yyy;
    float3 x3 = x0 - D.yyy;
    i = HN_Mod289(i);
    float4 p = HN_Permute(HN_Permute(HN_Permute(
                 i.z + float4(0.0, i1.z, i2.z, 1.0))
               + i.y + float4(0.0, i1.y, i2.y, 1.0))
               + i.x + float4(0.0, i1.x, i2.x, 1.0));
    float n_ = 0.142857142857;
    float3 ns = n_ * D.wyz - D.xzx;
    float4 j = p - 49.0 * floor(p * ns.z * ns.z);
    float4 x_ = floor(j * ns.z);
    float4 y_ = floor(j - 7.0 * x_);
    float4 x = x_ * ns.x + ns.yyyy;
    float4 y = y_ * ns.x + ns.yyyy;
    float4 h = 1.0 - abs(x) - abs(y);
    float4 b0 = float4(x.xy, y.xy);
    float4 b1 = float4(x.zw, y.zw);
    float4 s0 = floor(b0) * 2.0 + 1.0;
    float4 s1 = floor(b1) * 2.0 + 1.0;
    float4 sh = -step(h, float4(0, 0, 0, 0));
    float4 a0 = b0.xzyw + s0.xzyw * sh.xxyy;
    float4 a1 = b1.xzyw + s1.xzyw * sh.zzww;
    float3 p0 = float3(a0.xy, h.x);
    float3 p1 = float3(a0.zw, h.y);
    float3 p2 = float3(a1.xy, h.z);
    float3 p3 = float3(a1.zw, h.w);
    float4 norm = HN_TaylorInvSqrt(float4(dot(p0, p0), dot(p1, p1), dot(p2, p2), dot(p3, p3)));
    p0 *= norm.x;
    p1 *= norm.y;
    p2 *= norm.z;
    p3 *= norm.w;
    float4 m = max(0.5 - float4(dot(x0, x0), dot(x1, x1), dot(x2, x2), dot(x3, x3)), 0.0);
    m = m * m;
    return 105.0 * dot(m * m, float4(dot(p0, x0), dot(p1, x1), dot(p2, x2), dot(p3, x3)));
}

// --------------------------------------------------------- voronoi ----------
// F1 = distance to the nearest point, F2 = to the second nearest,
// Border = distance to the nearest cell wall, Cell = a random 0..1 per cell.
void HN_VoronoiRaw2(float2 p, float jitter, out float f1, out float f2, out float border, out float cell)
{
    float2 n = floor(p);
    float2 f = p - n; // same p for both, so cell and offset always agree
    f1 = 8.0;
    f2 = 8.0;
    float2 nearestOffset = float2(0, 0);
    float2 nearestCell = float2(0, 0);
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 o = HN_Hash22(n + g) * jitter;
        float2 r = g + o - f;
        float d = dot(r, r);
        if (d < f1)
        {
            f2 = f1;
            f1 = d;
            nearestOffset = r;
            nearestCell = n + g;
        }
        else if (d < f2)
        {
            f2 = d;
        }
    }
    // Second pass: exact distance to the borders (Inigo Quilez).
    border = 8.0;
    [unroll] for (int y2 = -2; y2 <= 2; y2++)
    [unroll] for (int x2 = -2; x2 <= 2; x2++)
    {
        float2 g = (nearestCell - n) + float2(x2, y2);
        float2 o = HN_Hash22(n + g) * jitter;
        float2 r = g + o - f;
        float2 diff = r - nearestOffset;
        if (dot(diff, diff) > 0.00001)
            border = min(border, dot(0.5 * (nearestOffset + r), normalize(diff)));
    }
    f1 = sqrt(f1);
    f2 = sqrt(f2);
    cell = HN_Hash13(float3(nearestCell, 8191.0));
}

void HN_VoronoiRaw3(float3 p, float jitter, out float f1, out float f2, out float border, out float cell)
{
    float3 n = floor(p);
    float3 f = p - n; // same p for both, so cell and offset always agree
    f1 = 8.0;
    f2 = 8.0;
    float3 nearestOffset = float3(0, 0, 0);
    float3 nearestCell = float3(0, 0, 0);
    for (int z = -1; z <= 1; z++)
    for (int y = -1; y <= 1; y++)
    for (int x = -1; x <= 1; x++)
    {
        float3 g = float3(x, y, z);
        float3 o = HN_Hash33(n + g) * jitter;
        float3 r = g + o - f;
        float d = dot(r, r);
        if (d < f1)
        {
            f2 = f1;
            f1 = d;
            nearestOffset = r;
            nearestCell = n + g;
        }
        else if (d < f2)
        {
            f2 = d;
        }
    }
    border = 8.0;
    [loop] for (int z2 = -2; z2 <= 2; z2++)
    [loop] for (int y2 = -2; y2 <= 2; y2++)
    [loop] for (int x2 = -2; x2 <= 2; x2++)
    {
        float3 g = (nearestCell - n) + float3(x2, y2, z2);
        float3 o = HN_Hash33(n + g) * jitter;
        float3 r = g + o - f;
        float3 diff = r - nearestOffset;
        if (dot(diff, diff) > 0.00001)
            border = min(border, dot(0.5 * (nearestOffset + r), normalize(diff)));
    }
    f1 = sqrt(f1);
    f2 = sqrt(f2);
    cell = HN_Hash33(nearestCell + float3(0.0, 0.0, 8191.0)).y;
}

// ----------------------------------------------------------- fractals -------
// kind: 0 = fbm (smooth clouds), 1 = ridged (sharp crests, mountains),
//       2 = billow (puffy rounded clouds with creases between them)
// Octaves can be fractional: the last octave fades in. Returns 0..1.
float HN_OctaveShape(float n, int kind)
{
    if (kind == 1) return 1.0 - abs(n);              // 0..1, crest at 1
    if (kind == 2) return sqrt(n * n + 0.01) * 2.0 - 1.0; // folded, -1..1
    return n;                                         // -1..1
}

float HN_FractalFinish(float sum, float sumSq, float norm, int kind)
{
    if (kind == 1) return saturate(sum / max(norm, 0.0001) * 1.3);
    // Divide by the RMS of the amplitudes so more octaves keep the same contrast.
    float v = sum / max(sqrt(sumSq), 0.0001);
    if (kind == 0) return saturate(v * 0.5 + 0.5);
    return saturate(v * 0.5 + 0.75);
}

float HN_Fractal2(float2 p, float octaves, float lacunarity, float gain, int kind)
{
    float sum = 0.0, sumSq = 0.0, norm = 0.0;
    float amp = 1.0;
    float prev = 1.0;
    int count = (int)clamp(ceil(octaves), 1.0, (float)HN_MAX_OCTAVES);
    float last = saturate(octaves - floor(octaves - 0.0001));
    [loop] for (int o = 0; o < count; o++)
    {
        float a = amp * ((o == count - 1) ? last : 1.0);
        float s = HN_OctaveShape(HN_PerlinRaw2(p), kind);
        if (kind == 1) { s = s * s * prev; prev = saturate(s * 1.5); }
        sum += s * a;
        sumSq += a * a;
        norm += a;
        amp *= gain;
        p = p * lacunarity + float2(17.31, -9.77);
    }
    return HN_FractalFinish(sum, sumSq, norm, kind);
}

float HN_Fractal3(float3 p, float octaves, float lacunarity, float gain, int kind)
{
    float sum = 0.0, sumSq = 0.0, norm = 0.0;
    float amp = 1.0;
    float prev = 1.0;
    int count = (int)clamp(ceil(octaves), 1.0, (float)HN_MAX_OCTAVES);
    float last = saturate(octaves - floor(octaves - 0.0001));
    [loop] for (int o = 0; o < count; o++)
    {
        float a = amp * ((o == count - 1) ? last : 1.0);
        float s = HN_OctaveShape(HN_PerlinRaw3(p), kind);
        if (kind == 1) { s = s * s * prev; prev = saturate(s * 1.5); }
        sum += s * a;
        sumSq += a * a;
        norm += a;
        amp *= gain;
        p = p * lacunarity + float3(17.31, -9.77, 5.43);
    }
    return HN_FractalFinish(sum, sumSq, norm, kind);
}

// Seamless fbm on 0..1 UVs: period doubles with every octave.
float HN_FractalTiled2(float2 uv, float period, float octaves, float gain)
{
    float sum = 0.0, sumSq = 0.0;
    float amp = 1.0;
    float per = max(1.0, round(period));
    int count = (int)clamp(ceil(octaves), 1.0, (float)HN_MAX_OCTAVES);
    float last = saturate(octaves - floor(octaves - 0.0001));
    [loop] for (int o = 0; o < count; o++)
    {
        float w = (o == count - 1) ? last : 1.0;
        sum += HN_PerlinRawTiled2(uv * per, float2(per, per)) * amp * w;
        sumSq += amp * w * amp * w;
        amp *= gain;
        per *= 2.0;
    }
    return saturate(sum / max(sqrt(sumSq), 0.0001) * 0.5 + 0.5);
}

// ======================================================================
// Shader Graph entry points (Custom Function node, File mode, name without
// the _float suffix, for example "HN_Perlin2D").
// ======================================================================

// White noise: one random value per cell.
void HN_White2D_float(float2 UV, float Scale, float Seed, out float Out)
{
    Out = HN_Hash12(floor(UV * Scale + HN_SeedOffset2(Seed)));
}
void HN_White3D_float(float3 Position, float Scale, float Seed, out float Out)
{
    Out = HN_Hash13(floor(Position * Scale + HN_SeedOffset3(Seed)));
}

// Value noise: soft blobs, a bit blocky. Cheapest.
void HN_Value2D_float(float2 UV, float Scale, float Seed, out float Out)
{
    Out = HN_ValueRaw2(UV * Scale + HN_SeedOffset2(Seed));
}
void HN_Value3D_float(float3 Position, float Scale, float Seed, out float Out)
{
    Out = HN_ValueRaw3(Position * Scale + HN_SeedOffset3(Seed));
}

// Perlin (gradient) noise: the classic smooth noise.
void HN_Perlin2D_float(float2 UV, float Scale, float Seed, out float Out)
{
    Out = saturate(HN_PerlinRaw2(UV * Scale + HN_SeedOffset2(Seed)) * 0.5 + 0.5);
}
void HN_Perlin3D_float(float3 Position, float Scale, float Seed, out float Out)
{
    Out = saturate(HN_PerlinRaw3(Position * Scale + HN_SeedOffset3(Seed)) * 0.5 + 0.5);
}

// Simplex noise: like Perlin, fewer grid lines, cheaper in 3D.
void HN_Simplex2D_float(float2 UV, float Scale, float Seed, out float Out)
{
    Out = saturate(HN_SimplexRaw2(UV * Scale + HN_SeedOffset2(Seed)) * 0.5 + 0.5);
}
void HN_Simplex3D_float(float3 Position, float Scale, float Seed, out float Out)
{
    Out = saturate(HN_SimplexRaw3(Position * Scale + HN_SeedOffset3(Seed)) * 0.5 + 0.5);
}

// Voronoi / Worley: cells. F1 = spots, F2 - F1 or Border = cracks, Cell = flat colour per cell.
void HN_Voronoi2D_float(float2 UV, float Scale, float Jitter, float Seed,
                        out float F1, out float F2, out float Border, out float Cell)
{
    HN_VoronoiRaw2(UV * Scale + HN_SeedOffset2(Seed), saturate(Jitter), F1, F2, Border, Cell);
}
void HN_Voronoi3D_float(float3 Position, float Scale, float Jitter, float Seed,
                        out float F1, out float F2, out float Border, out float Cell)
{
    HN_VoronoiRaw3(Position * Scale + HN_SeedOffset3(Seed), saturate(Jitter), F1, F2, Border, Cell);
}

// Fractals (layers of Perlin). Octaves can be fractional (fades the last one in).
void HN_FBM2D_float(float2 UV, float Scale, float Octaves, float Lacunarity, float Gain, float Seed, out float Out)
{ Out = HN_Fractal2(UV * Scale + HN_SeedOffset2(Seed), Octaves, Lacunarity, Gain, 0); }
void HN_FBM3D_float(float3 Position, float Scale, float Octaves, float Lacunarity, float Gain, float Seed, out float Out)
{ Out = HN_Fractal3(Position * Scale + HN_SeedOffset3(Seed), Octaves, Lacunarity, Gain, 0); }

void HN_Ridged2D_float(float2 UV, float Scale, float Octaves, float Lacunarity, float Gain, float Seed, out float Out)
{ Out = HN_Fractal2(UV * Scale + HN_SeedOffset2(Seed), Octaves, Lacunarity, Gain, 1); }
void HN_Ridged3D_float(float3 Position, float Scale, float Octaves, float Lacunarity, float Gain, float Seed, out float Out)
{ Out = HN_Fractal3(Position * Scale + HN_SeedOffset3(Seed), Octaves, Lacunarity, Gain, 1); }

void HN_Billow2D_float(float2 UV, float Scale, float Octaves, float Lacunarity, float Gain, float Seed, out float Out)
{ Out = HN_Fractal2(UV * Scale + HN_SeedOffset2(Seed), Octaves, Lacunarity, Gain, 2); }
void HN_Billow3D_float(float3 Position, float Scale, float Octaves, float Lacunarity, float Gain, float Seed, out float Out)
{ Out = HN_Fractal3(Position * Scale + HN_SeedOffset3(Seed), Octaves, Lacunarity, Gain, 2); }

// Domain warp: fbm pushed around by more fbm (smoke, marble, alien terrain).
// Warp is the offset that was applied, signed (handy to distort a texture's UVs).
void HN_DomainWarp2D_float(float2 UV, float Scale, float Strength, float Octaves, float Seed, out float Out, out float2 Warp)
{
    float2 p = UV * Scale + HN_SeedOffset2(Seed);
    float2 q = float2(HN_Fractal2(p, Octaves, 2.0, 0.5, 0),
                      HN_Fractal2(p + float2(5.2, 1.3), Octaves, 2.0, 0.5, 0)) * 2.0 - 1.0;
    float2 r = float2(HN_Fractal2(p + 2.0 * Strength * q + float2(1.7, 9.2), Octaves, 2.0, 0.5, 0),
                      HN_Fractal2(p + 2.0 * Strength * q + float2(8.3, 2.8), Octaves, 2.0, 0.5, 0)) * 2.0 - 1.0;
    Warp = r * Strength;
    Out = HN_Fractal2(p + 2.0 * Strength * r, Octaves, 2.0, 0.5, 0);
}
void HN_DomainWarp3D_float(float3 Position, float Scale, float Strength, float Octaves, float Seed, out float Out, out float3 Warp)
{
    float3 p = Position * Scale + HN_SeedOffset3(Seed);
    float3 q = float3(HN_Fractal3(p, Octaves, 2.0, 0.5, 0),
                      HN_Fractal3(p + float3(5.2, 1.3, 2.9), Octaves, 2.0, 0.5, 0),
                      HN_Fractal3(p + float3(3.1, 7.7, 4.6), Octaves, 2.0, 0.5, 0)) * 2.0 - 1.0;
    Warp = q * Strength;
    Out = HN_Fractal3(p + 2.0 * Strength * q, Octaves, 2.0, 0.5, 0);
}

// Curl noise: a swirling direction with no sinks or sources (smoke, particles,
// flow maps, wind). Out is signed, about -1..1 per axis.
void HN_Curl2D_float(float2 UV, float Scale, float Seed, out float2 Out)
{
    float2 p = UV * Scale + HN_SeedOffset2(Seed);
    const float e = 0.01;
    float dx = HN_SimplexRaw2(p + float2(e, 0)) - HN_SimplexRaw2(p - float2(e, 0));
    float dy = HN_SimplexRaw2(p + float2(0, e)) - HN_SimplexRaw2(p - float2(0, e));
    Out = clamp(float2(dy, -dx) / (2.0 * e) * 0.15, -1.0, 1.0);
}
void HN_Curl3D_float(float3 Position, float Scale, float Seed, out float3 Out)
{
    float3 p = Position * Scale + HN_SeedOffset3(Seed);
    const float e = 0.01;
    const float3 o1 = float3(0, 0, 0);
    const float3 o2 = float3(31.416, -47.853, 12.793);
    const float3 o3 = float3(-233.145, -113.408, -185.31);
    float3 dx = float3(e, 0, 0), dy = float3(0, e, 0), dz = float3(0, 0, e);
    // Three noise fields (A, B, C); curl = (dC/dy - dB/dz, dA/dz - dC/dx, dB/dx - dA/dy)
    float dA_dy = HN_SimplexRaw3(p + o1 + dy) - HN_SimplexRaw3(p + o1 - dy);
    float dA_dz = HN_SimplexRaw3(p + o1 + dz) - HN_SimplexRaw3(p + o1 - dz);
    float dB_dx = HN_SimplexRaw3(p + o2 + dx) - HN_SimplexRaw3(p + o2 - dx);
    float dB_dz = HN_SimplexRaw3(p + o2 + dz) - HN_SimplexRaw3(p + o2 - dz);
    float dC_dx = HN_SimplexRaw3(p + o3 + dx) - HN_SimplexRaw3(p + o3 - dx);
    float dC_dy = HN_SimplexRaw3(p + o3 + dy) - HN_SimplexRaw3(p + o3 - dy);
    Out = clamp(float3(dC_dy - dB_dz, dA_dz - dC_dx, dB_dx - dA_dy) / (2.0 * e) * 0.12, -1.0, 1.0);
}

// Seamless noises: tile perfectly on 0..1 UVs (Period = cells across, whole number).
void HN_TilePerlin2D_float(float2 UV, float Period, float Seed, out float Out)
{
    float per = max(1.0, round(Period));
    float2 shift = floor(HN_SeedOffset2(Seed));
    Out = saturate(HN_PerlinRawTiled2(UV * per + shift, float2(per, per)) * 0.5 + 0.5);
}
void HN_TileFBM2D_float(float2 UV, float Period, float Octaves, float Gain, float Seed, out float Out)
{
    float2 shift = floor(HN_SeedOffset2(Seed)) / max(1.0, round(Period)); // whole cells, keeps it seamless
    Out = HN_FractalTiled2(UV + shift, Period, Octaves, Gain);
}

// Seamless Voronoi on 0..1 UVs.
void HN_TileVoronoi2D_float(float2 UV, float Period, float Jitter, float Seed,
                            out float F1, out float Border, out float Cell)
{
    float per = max(1.0, round(Period));
    float2 p = UV * per;
    float2 n = floor(p);
    float2 f = p - n; // same p for both, so cell and offset always agree
    float2 seedShift = floor(HN_SeedOffset2(Seed));
    float best = 8.0;
    float2 nearestOffset = float2(0, 0);
    float2 nearestCell = float2(0, 0);
    float2 nearestLocal = float2(0, 0);
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 c = HN_WrapCell(n + g, float2(per, per));
        float2 r = g + HN_Hash22(c + seedShift) * saturate(Jitter) - f;
        float d = dot(r, r);
        if (d < best) { best = d; nearestOffset = r; nearestCell = c; nearestLocal = g; }
    }
    Border = 8.0;
    [unroll] for (int y2 = -2; y2 <= 2; y2++)
    [unroll] for (int x2 = -2; x2 <= 2; x2++)
    {
        float2 g = nearestLocal + float2(x2, y2);
        float2 c = HN_WrapCell(n + g, float2(per, per));
        float2 r = g + HN_Hash22(c + seedShift) * saturate(Jitter) - f;
        float2 diff = r - nearestOffset;
        if (dot(diff, diff) > 0.00001)
            Border = min(Border, dot(0.5 * (nearestOffset + r), normalize(diff)));
    }
    F1 = sqrt(best);
    Cell = HN_Hash13(float3(nearestCell + seedShift, 8191.0));
}


// ======================================================================
// Round 2: patterns and animated noises
// ======================================================================

// Time used by the animated noises (Flow, Caustics, Ripples, Stars twinkle).
// Shader Graph and URP shaders have _TimeParameters; define HN_TIME yourself
// before including this file to drive them with your own clock.
#ifndef HN_TIME
    #define HN_TIME (_TimeParameters.x)
#endif

float2 HN_Rot2(float2 v, float a) { float s = sin(a), c = cos(a); return float2(c * v.x - s * v.y, s * v.x + c * v.y); }

// Smooth Voronoi: F1 with soft, rounded joins (pebbles, scales, blobs).
float HN_SmoothVoronoiRaw2(float2 p, float smoothness)
{
    float2 n = floor(p);
    float2 f = p - n; // same p for both, so cell and offset always agree
    float k = max(smoothness, 0.001) * 0.6;
    float res = 0.0;
    float d = 8.0;
    [unroll] for (int y = -2; y <= 2; y++)
    [unroll] for (int x = -2; x <= 2; x++)
    {
        float2 g = float2(x, y);
        float2 r = g + HN_Hash22(n + g) - f;
        float dist = length(r);
        float h = saturate(0.5 + 0.5 * (d - dist) / k);
        d = lerp(d, dist, h) - h * (1.0 - h) * k;
    }
    return d;
}

float HN_SmoothVoronoiRaw3(float3 p, float smoothness)
{
    float3 n = floor(p);
    float3 f = p - n; // same p for both, so cell and offset always agree
    float k = max(smoothness, 0.001) * 0.6;
    float d = 8.0;
    [loop] for (int z = -1; z <= 1; z++)
    [loop] for (int y = -1; y <= 1; y++)
    [loop] for (int x = -1; x <= 1; x++)
    {
        float3 g = float3(x, y, z);
        float3 r = g + HN_Hash33(n + g) - f;
        float dist = length(r);
        float h = saturate(0.5 + 0.5 * (d - dist) / k);
        d = lerp(d, dist, h) - h * (1.0 - h) * k;
    }
    return d;
}

void HN_SmoothVoronoi2D_float(float2 UV, float Scale, float Smoothness, float Seed, out float Out)
{
    Out = saturate(HN_SmoothVoronoiRaw2(UV * Scale + HN_SeedOffset2(Seed), Smoothness) + Smoothness * 0.1);
}
void HN_SmoothVoronoi3D_float(float3 Position, float Scale, float Smoothness, float Seed, out float Out)
{
    Out = saturate(HN_SmoothVoronoiRaw3(Position * Scale + HN_SeedOffset3(Seed), Smoothness) + Smoothness * 0.1);
}

// Flow noise: Perlin whose gradients spin over time, so it churns in place
// instead of sliding (water, lava, plasma, magic). Speed 0 = still.
float HN_FlowRaw2(float2 p, float t)
{
    float2 i = floor(p);
    float2 f = p - i; // same p for both, so cell and offset always agree
    float2 u = HN_Fade(f);
    float4 h = float4(HN_Hash12(i), HN_Hash12(i + float2(1, 0)), HN_Hash12(i + float2(0, 1)), HN_Hash12(i + float2(1, 1)));
    float4 spin = (h > 0.5) ? 1.0 : -1.0;
    float4 a = h * 6.2831853 + t * spin * (0.5 + h);
    float n00 = dot(float2(cos(a.x), sin(a.x)), f);
    float n10 = dot(float2(cos(a.y), sin(a.y)), f - float2(1, 0));
    float n01 = dot(float2(cos(a.z), sin(a.z)), f - float2(0, 1));
    float n11 = dot(float2(cos(a.w), sin(a.w)), f - float2(1, 1));
    return clamp(lerp(lerp(n00, n10, u.x), lerp(n01, n11, u.x), u.y) * 1.6, -1.0, 1.0);
}

void HN_Flow2D_float(float2 UV, float Scale, float Speed, float Octaves, float Seed, out float Out)
{
    float2 p = UV * Scale + HN_SeedOffset2(Seed);
    float t = HN_TIME * Speed;
    float sum = 0.0, sumSq = 0.0, amp = 1.0;
    int count = (int)clamp(ceil(Octaves), 1.0, (float)HN_MAX_OCTAVES);
    [loop] for (int o = 0; o < count; o++)
    {
        float n = HN_FlowRaw2(p, t);
        sum += n * amp;
        sumSq += amp * amp;
        p = HN_Rot2(p, 0.6) * 2.0 + float2(17.31, -9.77) + n * 0.4; // each layer is pushed by the last
        t *= 1.6;
        amp *= 0.5;
    }
    Out = saturate(sum / sqrt(sumSq) * 0.5 + 0.5);
}

// Caustics: the bright web of light under water. Animated.
void HN_Caustics2D_float(float2 UV, float Scale, float Speed, float Sharpness, float Seed, out float Out)
{
    float2 p = UV * Scale + HN_SeedOffset2(Seed);
    float t = HN_TIME * Speed;
    float f1, f2, b, c;
    float sum = 0.0;
    [unroll] for (int i = 0; i < 2; i++)
    {
        float2 q = HN_Rot2(p, i * 1.7) * (1.0 + i * 0.4) + float2(HN_PerlinRaw2(p * 0.5 + t * 0.2), HN_PerlinRaw2(p * 0.5 + 7.3 - t * 0.2)) * 0.35;
        HN_VoronoiRaw3(float3(q, t * (0.6 + i * 0.3) + i * 13.0), 1.0, f1, f2, b, c);
        sum += pow(saturate(1.0 - (f2 - f1)), max(Sharpness, 0.1) * 10.0);
    }
    Out = saturate(sum * 0.8);
}

// Marble: veins along X bent by fbm. Turbulence = how wild the veins get.
void HN_Marble3D_float(float3 Position, float Scale, float Veins, float Turbulence, float Seed, out float Out)
{
    float3 p = Position * Scale + HN_SeedOffset3(Seed);
    float n = HN_Fractal3(p, 5.0, 2.0, 0.5, 0) * 2.0 - 1.0;
    float s = sin((p.x * Veins * 3.14159 + n * Turbulence * 4.0));
    Out = pow(abs(s), 0.35); // 1 = stone, 0 = vein
}

// Wood: rings around the Y axis with grain. Out = rings 0..1, Grain = fine streaks.
void HN_Wood3D_float(float3 Position, float Scale, float Rings, float Wobble, float Seed, out float Out, out float Grain)
{
    float3 p = Position * Scale + HN_SeedOffset3(Seed);
    float n = HN_PerlinRaw3(p * float3(1.0, 0.15, 1.0)) * Wobble;
    float r = length(p.xz) * Rings + n;
    float ring = frac(r);
    Out = smoothstep(0.0, 0.85, ring) * smoothstep(1.0, 0.85, ring);
    Grain = saturate(HN_PerlinRaw3(p * float3(18.0, 0.6, 18.0)) * 0.5 + 0.5);
}

// Hex cells. Edge: 0 on the border, 1 in the centre. Cell: random 0..1 per hex.
// Center: the hex centre in noise space (to sample other noises per hex).
void HN_HexCells2D_float(float2 UV, float Scale, float Seed, out float Edge, out float Cell, out float2 Center)
{
    float2 p = UV * Scale;
    const float2 s = float2(1.0, 1.7320508);
    float4 hc = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
    float4 h = float4(p - hc.xy * s, p - (hc.zw + 0.5) * s);
    bool first = dot(h.xy, h.xy) < dot(h.zw, h.zw);
    float2 local = first ? h.xy : h.zw;
    float2 id = first ? hc.xy : hc.zw + 0.5;
    float2 a = abs(local);
    float d = max(dot(a, s * 0.5), a.x); // 0.5 on the border
    Edge = saturate(1.0 - d * 2.0);
    float3 seedCell = float3(floor(id * 2.0), floor(Seed) * 7.0 + 3.0);
    Cell = HN_Hash13(seedCell);
    Center = id * s;
}

// Bricks with a random value per brick. Mask: 1 on bricks, 0 in the mortar.
// BrickUV: 0..1 inside each brick (put a texture or noise on every brick).
void HN_Bricks2D_float(float2 UV, float Columns, float Rows, float Mortar, float Seed,
                       out float Mask, out float Cell, out float2 BrickUV)
{
    float2 p = UV * float2(Columns, Rows);
    float row = floor(p.y);
    p.x += (fmod(abs(row), 2.0) >= 1.0) ? 0.5 : 0.0;
    float2 id = floor(p);
    float2 f = p - id; // same p for both, so cell and offset always agree
    // distance to the nearest brick side, measured in brick heights
    float edge = min(min(f.x, 1.0 - f.x) * Rows / max(Columns, 0.001), min(f.y, 1.0 - f.y));
    Mask = smoothstep(Mortar * 0.5, Mortar * 0.5 + 0.03, edge);
    Cell = HN_Hash13(float3(id, floor(Seed) + 11.0));
    BrickUV = f;
}

// Spots: round dots scattered at random. Size 0..1, Randomness varies the sizes,
// Density 0..1 = how many cells get a dot. Out is a soft dot, Cell random per dot.
void HN_Spots2D_float(float2 UV, float Scale, float Size, float Randomness, float Density, float Seed,
                      out float Out, out float Cell)
{
    float2 p = UV * Scale + HN_SeedOffset2(Seed);
    float2 n = floor(p);
    float2 f = p - n; // same p for both, so cell and offset always agree
    Out = 0.0;
    Cell = 0.0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float3 h = HN_Hash33(float3(n + g, 5.0));
        if (h.z > Density) continue;
        float radius = Size * 0.5 * lerp(1.0, h.x * 0.8 + 0.2, saturate(Randomness));
        float2 centre = g + 0.5 + (h.xy - 0.5) * (1.0 - radius * 2.0) - f;
        float d = length(centre);
        float dot_ = 1.0 - smoothstep(radius * 0.85, radius, d);
        if (dot_ > Out) { Out = dot_; Cell = h.y; }
    }
}

// Ripples: rain drops hitting water, rings growing and fading. Animated.
// Out is a height (0.5 = flat): plug into Normal From Height for real ripples.
void HN_Ripples2D_float(float2 UV, float Scale, float Speed, float Seed, out float Out)
{
    float2 p = UV * Scale + HN_SeedOffset2(Seed);
    float2 n = floor(p);
    float2 f = p - n; // same p for both, so cell and offset always agree
    float h = 0.0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float3 r = HN_Hash33(float3(n + g, 9.0));
        float t = frac(HN_TIME * Speed * (0.7 + r.z * 0.6) + r.z);
        float d = length(g + r.xy - f);
        float ring = d - t * 1.2;
        float wave = sin(ring * 31.4) * smoothstep(-0.25, 0.0, ring) * smoothstep(0.1, 0.0, ring);
        h += wave * (1.0 - t) * (1.0 - t);
    }
    Out = saturate(h * 0.5 + 0.5);
}

// Stars: sharp points of light that twinkle. Density 0..1. 3D takes a direction
// (Position = normalised view direction or object position) for skyboxes.
float HN_StarsCell(float3 cellPos, float3 local, float size, float density, float twinkle)
{
    float4 h = float4(HN_Hash33(cellPos), HN_Hash13(cellPos + 71.0));
    if (h.w > density) return 0.0;
    float3 offset = h.xyz - local;
    float d = length(offset) / max(size, 0.0001);
    float b = saturate(1.0 - d);
    b = b * b * b;
    float tw = lerp(1.0, 0.5 + 0.5 * sin(HN_TIME * (2.0 + h.x * 5.0) + h.y * 6.28), saturate(twinkle));
    return b * tw * (0.4 + 0.6 * h.z);
}
void HN_Stars2D_float(float2 UV, float Scale, float Density, float Size, float Twinkle, float Seed, out float Out)
{
    float2 p = UV * Scale + HN_SeedOffset2(Seed);
    float2 n = floor(p);
    float2 f = p - n; // same p for both, so cell and offset always agree
    Out = 0.0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        Out = max(Out, HN_StarsCell(float3(n + g, 0.0), float3(f - g, HN_Hash13(float3(n + g, 0.0))), Size, Density, Twinkle));
    }
}
void HN_Stars3D_float(float3 Position, float Scale, float Density, float Size, float Twinkle, float Seed, out float Out)
{
    float3 p = Position * Scale + HN_SeedOffset3(Seed);
    float3 n = floor(p);
    float3 f = p - n; // same p for both, so cell and offset always agree
    Out = 0.0;
    [loop] for (int z = -1; z <= 1; z++)
    [loop] for (int y = -1; y <= 1; y++)
    [loop] for (int x = -1; x <= 1; x++)
    {
        float3 g = float3(x, y, z);
        Out = max(Out, HN_StarsCell(n + g, f - g, Size, Density, Twinkle));
    }
}

// Dither: interleaved gradient noise per screen pixel (Jimenez 2014). Use it to
// break up banding or fade things out with Alpha Clip (PSX-style dissolves).
// Screen UV = Screen Position (Default) node, 0..1.
void HN_Dither_float(float2 ScreenUV, float PixelSize, float Seed, out float Out)
{
    float2 px = floor(ScreenUV * _ScreenParams.xy / max(PixelSize, 1.0));
    px += floor(frac(Seed * 0.618034) * 64.0);
    Out = frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715))));
}

// FBM as a normal map: Height plus a tangent-space Normal, no texture needed.
void HN_FBMNormal2D_float(float2 UV, float Scale, float Octaves, float Strength, float Seed, out float3 Normal, out float Height)
{
    float2 p = UV * Scale + HN_SeedOffset2(Seed);
    const float e = 0.02;
    Height = HN_Fractal2(p, Octaves, 2.0, 0.5, 0);
    float hx = HN_Fractal2(p + float2(e, 0), Octaves, 2.0, 0.5, 0);
    float hy = HN_Fractal2(p + float2(0, e), Octaves, 2.0, 0.5, 0);
    Normal = normalize(float3((Height - hx) / e * Strength * 0.1, (Height - hy) / e * Strength * 0.1, 1.0));
}

#endif // HIENA_NOISE_INCLUDED
