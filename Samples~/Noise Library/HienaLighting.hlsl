// HienaLighting.hlsl - HienaDev Noise Library, "Lighting" set (URP)
// -----------------------------------------------------------------------------
// Main Light (direction, colour, shadow) and Toon Lighting for Shader Graph.
// Works in Lit and Unlit graphs. The pragmas below turn on main-light shadows
// (they only apply to graphs that use these nodes; keep "Use Pragmas" on).
// -----------------------------------------------------------------------------
#ifndef HIENA_LIGHTING_INCLUDED
#define HIENA_LIGHTING_INCLUDED

#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

#include "HienaNoise.hlsl"
#if !defined(SHADERGRAPH_PREVIEW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#endif

void HT_GetMainLight(float3 positionWS, out float3 dir, out float3 col, out float shadow)
{
#if defined(SHADERGRAPH_PREVIEW)
    dir = normalize(float3(0.5, 0.6, -0.4)); col = float3(1, 1, 1); shadow = 1.0;
#else
    float4 sc = TransformWorldToShadowCoord(positionWS);
    Light l = GetMainLight(sc);
    dir = l.direction; col = l.color; shadow = l.shadowAttenuation * l.distanceAttenuation;
#endif
}

// Position unplugged = world position.
void HT_MainLight_float(float3 Position, out float3 Direction, out float3 Color, out float ShadowAtten)
{
    HT_GetMainLight(Position, Direction, Color, ShadowAtten);
}

// Banded (cel) lighting from the main light and its shadows, plus ambient.
// Bands: how many light steps (1 = two-tone). Softness: blur between bands.
// Out = colour lit by the light; Light = the 0..1 banded light amount.
void HT_ToonLighting_float(float3 Normal, float3 Position, float4 Albedo, float4 ShadowColor, float Bands, float Softness, float Ambient,
                           out float3 Out, out float Light)
{
    float3 L, C; float sh;
    HT_GetMainLight(Position, L, C, sh);
    float ndl = saturate(dot(normalize(Normal), L)) * sh;
    float n = max(round(Bands), 1.0);
    float x = ndl * n;
    float s = max(Softness, 1e-3) * 0.5;
    float band = floor(x) + smoothstep(0.0, s * 2.0, frac(x)); // like ceil(x), with a soft step
    Light = saturate(band / n);
    float3 shade = lerp(ShadowColor.rgb * Albedo.rgb, Albedo.rgb * C, Light);
    Out = shade + Albedo.rgb * Ambient;
}

#endif // HIENA_LIGHTING_INCLUDED
