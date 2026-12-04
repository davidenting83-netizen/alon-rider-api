// =============================================================================
//  ARCommon.hlsl - sky, sun, noise helpers shared by the water and sky shaders.
//  Colours below are authored in DISPLAY space exactly like the HTML prototype
//  (its ShaderMaterial wrote straight to the canvas). All shading happens in that
//  space and AR_ToWorking() converts once at the very end, so the look is identical
//  in Gamma and Linear colour space.
//
//  Requires URP Core.hlsl to be included first (TEXTURE2D / SAMPLE_TEXTURE2D).
// =============================================================================
#ifndef AR_COMMON_HLSL
#define AR_COMMON_HLSL

#include "AROcean.hlsl"   // wave clock lives in _AR_Params[0].x

// Must equal OceanNoiseTexture.PeriodCells / FbmScale / GradientRange (C#).
#define AR_NOISE_PERIOD   32.0
#define AR_FBM_SCALE      0.9375
#define AR_GRAD_RANGE     3.0

TEXTURE2D(_AR_NoiseTex);
SAMPLER(sampler_AR_NoiseTex);

// ---- Sky / sun globals (set by SkyController) ----
float4 _AR_SunDir;        // xyz = unit vector TOWARD the sun
float4 _AR_Fog;           // x fogDistance (m), y horizonY
float4 _AR_SkyHorizon;    // rgb
float4 _AR_SkyMid;        // rgb
float4 _AR_SkyZenith;     // rgb
float4 _AR_SkyParams0;    // x midEdge1, y zenithEdge0, z zenithEdge1, w unused
float4 _AR_SunGlowColor;  // rgb
float4 _AR_SunDiscColor;  // rgb
float4 _AR_SunParams;     // x glowPower, y glowGain, z discPower, w discGain
float4 _AR_CloudColor;    // rgb
float4 _AR_CloudSunTint;  // rgb (added near the sun)
float4 _AR_CloudParams0;  // x scale, y drift, z edge0, w edge1
float4 _AR_CloudParams1;  // x opacity, y minY, z fadeY, w horizonBias

float AR_Sq(float x) { return x * x; }

float3 AR_ToWorking(float3 c)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    return c;
#else
    c = saturate(c);
    // same polynomial as URP FastSRGBToLinear
    return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
#endif
}

// Baked 4-octave tileable value-noise fbm (prototype fbm()), R channel.
float AR_FbmR(float2 p)
{
    return SAMPLE_TEXTURE2D(_AR_NoiseTex, sampler_AR_NoiseTex, p * (1.0 / AR_NOISE_PERIOD)).r * AR_FBM_SCALE;
}
// Second, decorrelated fbm, A channel.
float AR_FbmA(float2 p)
{
    return SAMPLE_TEXTURE2D(_AR_NoiseTex, sampler_AR_NoiseTex, p * (1.0 / AR_NOISE_PERIOD)).a * AR_FBM_SCALE;
}
// Gradient of a low-frequency value noise (GB channels), range roughly -1.5..1.5 per cell.
float2 AR_NoiseGrad(float2 p)
{
    float2 g = SAMPLE_TEXTURE2D(_AR_NoiseTex, sampler_AR_NoiseTex, p * (1.0 / AR_NOISE_PERIOD)).gb;
    return (g - 0.5) * AR_GRAD_RANGE;
}

// Prototype skyColor(d). Display-space result.
float3 AR_SkyColor(float3 d)
{
    float3 sun = _AR_SunDir.xyz;
    float h = saturate(d.y);
    float3 c = lerp(_AR_SkyHorizon.rgb, _AR_SkyMid.rgb, smoothstep(0.0, _AR_SkyParams0.x, h));
    c = lerp(c, _AR_SkyZenith.rgb, smoothstep(_AR_SkyParams0.y, _AR_SkyParams0.z, h));
    float s = max(dot(d, sun), 0.0);
    c += _AR_SunGlowColor.rgb * (pow(s, _AR_SunParams.x) * _AR_SunParams.y)
       + _AR_SunDiscColor.rgb * (pow(s, _AR_SunParams.z) * _AR_SunParams.w);
    if (d.y > _AR_CloudParams1.y)
    {
        float2 q = d.xz / (d.y + _AR_CloudParams1.w);
        float cl = smoothstep(_AR_CloudParams0.z, _AR_CloudParams0.w,
                              AR_FbmR(q * _AR_CloudParams0.x + float2(_AR_Params[0].x * _AR_CloudParams0.y, 0.0)));
        float3 cc = _AR_CloudColor.rgb + _AR_CloudSunTint.rgb * pow(s, 4.0);
        c = lerp(c, cc, cl * smoothstep(_AR_CloudParams1.y, _AR_CloudParams1.z, d.y) * _AR_CloudParams1.x);
    }
    return c;
}

// Cheap sky for the Low water variant: no clouds, no noise fetch.
float3 AR_SkyColorLite(float3 d)
{
    float3 sun = _AR_SunDir.xyz;
    float h = saturate(d.y);
    float3 c = lerp(_AR_SkyHorizon.rgb, _AR_SkyMid.rgb, smoothstep(0.0, _AR_SkyParams0.x, h));
    c = lerp(c, _AR_SkyZenith.rgb, smoothstep(_AR_SkyParams0.y, _AR_SkyParams0.z, h));
    float s = max(dot(d, sun), 0.0);
    c += _AR_SunGlowColor.rgb * (pow(s, _AR_SunParams.x) * _AR_SunParams.y);
    return c;
}

#endif // AR_COMMON_HLSL
