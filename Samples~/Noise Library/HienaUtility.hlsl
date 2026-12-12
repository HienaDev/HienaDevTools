// HienaUtility.hlsl - HienaDev Noise Library, "Utility" set
// -----------------------------------------------------------------------------
// Small everyday nodes Shader Graph doesn't ship: value helpers (Linear Step,
// Remap Clamped, Bias / Gain, Levels, Cheap Contrast, Luminance), UV helpers
// (Panner, Rotator, Pixelate, World-Scale UV, Bounds UVW, Matcap UV, Flow Map),
// vertex helpers (Billboard, Simple Wind) and Camera Distance Fade, Rim Light.
// -----------------------------------------------------------------------------
#ifndef HIENA_UTILITY_INCLUDED
#define HIENA_UTILITY_INCLUDED

#include "HienaNoise.hlsl"

// ------------------------------------------------------------ values ----------
void HT_LinearStep_float(float Min, float Max, float In, out float Out)
{
    Out = saturate((In - Min) / max(Max - Min, 1e-6));
}

void HT_RemapClamped_float(float In, float InMin, float InMax, float OutMin, float OutMax, out float Out)
{
    float t = saturate((In - InMin) / max(InMax - InMin, 1e-6));
    Out = lerp(OutMin, OutMax, t);
}

// Schlick's bias and gain. Bias 0.5 / Gain 0.5 = unchanged.
float HT_Bias(float x, float b) { b = clamp(b, 0.001, 0.999); return x / ((1.0 / b - 2.0) * (1.0 - x) + 1.0); }
void HT_BiasGain_float(float In, float Bias, float Gain, out float Out)
{
    float x = HT_Bias(saturate(In), Bias);
    float g = 1.0 - clamp(Gain, 0.001, 0.999); // Gain > 0.5 = more contrast
    Out = x < 0.5 ? HT_Bias(x * 2.0, g) * 0.5 : 1.0 - HT_Bias(2.0 - 2.0 * x, g) * 0.5;
}

// Photoshop-style Levels on RGB (alpha kept).
void HT_Levels_float(float4 In, float InBlack, float InWhite, float Gamma, float OutBlack, float OutWhite, out float4 Out)
{
    float3 c = saturate((In.rgb - InBlack) / max(InWhite - InBlack, 1e-5));
    c = pow(c, 1.0 / max(Gamma, 0.01));
    Out = float4(lerp(OutBlack.xxx, OutWhite.xxx, c), In.a);
}

// Unreal's CheapContrast: 0 = unchanged, 1 = a lot more contrast.
void HT_CheapContrast_float(float4 In, float Contrast, out float4 Out)
{
    Out = float4(saturate(lerp(-Contrast.xxx, 1.0 + Contrast, In.rgb)), In.a);
}

void HT_Luminance_float(float3 In, out float Out)
{
    Out = dot(In, float3(0.2126, 0.7152, 0.0722));
}

// ------------------------------------------------------------ UVs -------------
// Scrolls UV by Speed per second (Time built in).
void HT_Panner_float(float2 UV, float2 Speed, float TimeOffset, out float2 Out)
{
    Out = UV + Speed * (HN_TIME + TimeOffset);
}

// Spins UV around Center at Speed degrees per second, plus a fixed Angle.
void HT_Rotator_float(float2 UV, float2 Center, float Speed, float Angle, out float2 Out)
{
    float a = radians(Angle + Speed * HN_TIME);
    float s = sin(a), c = cos(a);
    float2 p = UV - Center;
    Out = float2(c * p.x - s * p.y, s * p.x + c * p.y) + Center;
}

void HT_PixelateUV_float(float2 UV, float2 Pixels, out float2 Out)
{
    float2 px = max(Pixels, 1.0);
    Out = (floor(UV * px) + 0.5) / px;
}

// Multiplies UV by the object's scale so a texture keeps its size however the object is scaled.
// Axes 0 = X and Y (quads, walls), 1 = X and Z (planes, floors).
void HT_WorldScaleUV_float(float2 UV, float Tiling, float Axes, out float2 Out)
{
    float4x4 m = GetObjectToWorldMatrix();
    float sx = length(float3(m[0].x, m[1].x, m[2].x));
    float sy = length(float3(m[0].y, m[1].y, m[2].y));
    float sz = length(float3(m[0].z, m[1].z, m[2].z));
    Out = UV * (Axes > 0.5 ? float2(sx, sz) : float2(sx, sy)) * Tiling;
}

// 0..1 across the renderer's world bounding box (Unreal's BoundingBoxBased_0-1_UVW).
void HT_BoundsUVW_float(float3 Position, out float3 Out)
{
#if defined(SHADERGRAPH_PREVIEW)
    Out = saturate(Position * 0.5 + 0.5);
#else
    float3 mn = unity_RendererBounds_Min.xyz, mx = unity_RendererBounds_Max.xyz;
    Out = saturate((Position - mn) / max(mx - mn, 1e-5));
#endif
}

// UV for a matcap texture (a picture of a lit sphere) from the world normal.
void HT_MatcapUV_float(float3 Normal, out float2 Out)
{
    float3 vn = normalize(mul((float3x3)UNITY_MATRIX_V, Normal));
    Out = vn.xy * 0.49 + 0.5;
}

// Moves a texture along a flow direction without stretching (two phases blended).
// Flow: -1..1 direction per pixel (from a flow map: tex.rg * 2 - 1).
void HT_FlowMapSample_float(UnityTexture2D Texture, float2 UV, float2 Flow, float Strength, float Speed, out float4 Out)
{
    float t = HN_TIME * Speed;
    float p0 = frac(t), p1 = frac(t + 0.5);
    float w = abs(p0 * 2.0 - 1.0); // 1 when phase 0 resets -> show phase 1
    float2 f = Flow * Strength;
    float4 a = SAMPLE_TEXTURE2D(Texture.tex, Texture.samplerstate, UV - f * p0);
    float4 b = SAMPLE_TEXTURE2D(Texture.tex, Texture.samplerstate, UV - f * p1 + 0.5);
    Out = lerp(a, b, w);
}

// ------------------------------------------------------------ masks -----------
// 1 at a comfortable distance; fades out closer than NearEnd (to NearStart) and farther than FarStart (to FarEnd).
void HT_CameraDistanceFade_float(float3 Position, float NearStart, float NearEnd, float FarStart, float FarEnd, out float Out, out float Distance)
{
    Distance = distance(_WorldSpaceCameraPos, Position);
    float n = smoothstep(NearStart, max(NearEnd, NearStart + 1e-4), Distance);
    float f = 1.0 - smoothstep(FarStart, max(FarEnd, FarStart + 1e-4), Distance);
    Out = n * f;
}

// Fresnel rim, ready to add to Emission. Width 0..1, Sharpness 0 = soft, 1 = hard edge.
void HT_RimLight_float(float3 Normal, float3 Position, float4 Color, float Width, float Sharpness, out float3 Out, out float Mask)
{
    float3 v = normalize(_WorldSpaceCameraPos - Position);
    float rim = 1.0 - saturate(dot(normalize(Normal), v));
    float edge = 1.0 - saturate(Width);
    float soft = lerp(0.5, 0.01, saturate(Sharpness));
    Mask = smoothstep(edge - soft * 0.5, edge + soft * 0.5, rim);
    Out = Color.rgb * Mask;
}

// ------------------------------------------------------------ vertex ----------
// Turns a quad (or any mesh, around its pivot) to face the camera. Plug into the vertex Position block.
// Mode 0 = faces the camera fully, 1 = turns around Y only (trees, grass, characters).
void HT_Billboard_float(float3 Position, float Mode, out float3 Out)
{
    float4x4 m = GetObjectToWorldMatrix();
    float3 pivot = float3(m[0].w, m[1].w, m[2].w);
    float sx = length(float3(m[0].x, m[1].x, m[2].x));
    float sy = length(float3(m[0].y, m[1].y, m[2].y));
    float3 right = UNITY_MATRIX_V[0].xyz;
    float3 up = UNITY_MATRIX_V[1].xyz;
    if (Mode > 0.5)
    {
        up = float3(0, 1, 0);
        float3 toCam = _WorldSpaceCameraPos - pivot; toCam.y = 0;
        float3 fwd = normalize(toCam + float3(0, 0, 1e-5));
        right = normalize(cross(up, fwd));
    }
    float3 ws = pivot + right * Position.x * sx + up * Position.y * sy;
    Out = TransformWorldToObject(ws);
}

// Sways the top of a mesh (grass, plants, flags) in the wind, with gusts. Plug into the vertex Position block.
// Height: the object-space height that moves fully (the bottom stays still).
void HT_SimpleWind_float(float3 Position, float3 Direction, float Strength, float Speed, float Gusts, float Height, out float3 Out)
{
    float3 ws = TransformObjectToWorld(Position);
    float t = HN_TIME * Speed;
    float phase = dot(ws, float3(0.37, 0.0, 0.29));
    float sway = sin(t * 2.0 + phase) * 0.6 + sin(t * 3.7 + phase * 1.7) * 0.25;
    float gust = (HN_ValueRaw2(ws.xz * 0.15 - normalize(Direction.xz + 1e-5) * t * 0.8) - 0.3) * Gusts;
    float w = saturate(Position.y / max(Height, 1e-4)); w *= w;
    float3 dir = normalize(Direction + 1e-5);
    ws += dir * (sway * 0.4 + gust + 0.3) * Strength * w;
    Out = TransformWorldToObject(ws);
}

#endif // HIENA_UTILITY_INCLUDED
