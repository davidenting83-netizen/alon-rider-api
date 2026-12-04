// =============================================================================
//  AROceanShading.hlsl - water colour. Port of the prototype's fragment shader.
//  Define AR_LOW (cheaper variant) and/or AR_LITE_DETAIL (Medium) BEFORE including.
//  All maths in display space; caller applies AR_ToWorking().
// =============================================================================
#ifndef AR_OCEAN_SHADING_HLSL
#define AR_OCEAN_SHADING_HLSL

#include "ARCommon.hlsl"
#include "AROceanProps.hlsl"

float3 AR_ShadeOcean(float3 wp, float2 q, float3 nrm)
{
    float t = _AR_Params[0].x;
    float3 sun = _AR_SunDir.xyz;
    float3 toCam = _WorldSpaceCameraPos - wp;
    float dist = length(toCam);
    float3 V = toCam / max(dist, 1e-4);
    float3 n = normalize(nrm);

    // ---- small ripples (scrolling baked noise gradients) ----
#if !defined(AR_LOW)
    float fade = 1.0 / (1.0 + dist * _Ripple.z);
    float2 g = AR_NoiseGrad(wp.xz * _Ripple.x + t * _RippleScroll.xy) * _RippleGain.x;
  #if !defined(AR_LITE_DETAIL)
    g += AR_NoiseGrad(wp.xz * _Ripple.y + t * _RippleScroll.zw) * _RippleGain.y;
  #endif
    n = normalize(n + float3(-g.x, 0.0, -g.y) * fade);
#endif
    float ndv0 = dot(n, V);
    if (ndv0 < 0.0) n = normalize(n + V * (-ndv0 + _RippleGain.z));

    // ---- per-wave masks (same terms as the prototype, max-combined over waves) ----
    float y = wp.y;
    float thinD = 0.0, white = 0.0, trail = 0.0, lip = 0.0, feather = 0.0, streak = 0.0;
    int waveCount = (int)(_AR_Params[0].z + 0.5);
    float4 brk = _AR_Params[2];
    [loop]
    for (int j = 0; j < waveCount; j++)
    {
        float4 wa = _AR_WaveA[j];
        float amp = wa.z;
        if (amp <= 0.001) continue;
        float d = q.y - wa.x - AR_Bend(q.x + wa.w);
        if (d < -_FoamG.z || d > _FoamG.w) continue;
        float rel = q.x - wa.y;
        float broken = 1.0 - smoothstep(brk.y, brk.z, rel);
        thinD   = max(thinD,   amp * exp(-AR_Sq((d - _ThinShape.z) / _ThinShape.w)));
        white   = max(white,   amp * broken * exp(-AR_Sq((d - _FoamA.x) / _FoamA.y)));
        trail   = max(trail,   amp * broken * smoothstep(_FoamB.x, _FoamB.y, d) * exp(min(d, 0.0) / _FoamA.w) * _FoamA.z);
        lip     = max(lip,     amp * exp(-AR_Sq((d - _FoamB.z) / _FoamB.w)) * exp(-AR_Sq((rel - _FoamC.x) / _FoamC.y)) * _FoamC.z);
        feather = max(feather, amp * exp(-AR_Sq((d - _FoamD.x) / _FoamD.y)) * _FoamC.w);
#if !defined(AR_LOW)
        float sn = smoothstep(_FoamI.x, _FoamI.y, AR_FbmR(float2(q.x * _FoamF.w, d * _FoamG.x + t * _FoamG.y)));
        streak  = max(streak,  amp * sn * exp(-AR_Sq((d - _FoamD.z) / _FoamD.w)) * _FoamE.x);
#endif
    }

    // ---- body colour + light through thin crest ----
    float thin = smoothstep(_ThinShape.x, _ThinShape.y, y) * thinD;
    float3 body = lerp(_BodyDeep.rgb, _BodyShallow.rgb, saturate(n.y * 0.5 + dot(n, sun) * 0.5));
    body = lerp(body, _ThinTint.rgb, thin * _ThinMix.x);
    body += _ThinGlow.rgb * thin * pow(max(dot(-V, sun) * 0.5 + 0.5, 0.0), _ThinMix.y);

    // ---- sky reflection + glitter ----
    float3 R = reflect(-V, n);
    R.y = abs(R.y);
    float fres = _Fresnel.x + (1.0 - _Fresnel.x) * pow(1.0 - max(dot(n, V), 0.0), _Fresnel.y);
#if defined(AR_LOW)
    float3 sky = AR_SkyColorLite(R);
#else
    float3 sky = AR_SkyColor(R);
#endif
    float3 col = lerp(body, sky, saturate(fres));
    float sp = max(dot(R, sun), 0.0);
    col += _GlitterColor.rgb * (pow(sp, _Glitter.x) * _Glitter.y + pow(sp, _Glitter.z) * _Glitter.w);

    // ---- foam ----
    float lace = AR_FbmR(wp.xz * _FoamE.z + float2(0.0, -t * _FoamF.x));
#if defined(AR_LOW)
    float lace2 = lace;
#else
    float lace2 = AR_FbmA(wp.xz * _FoamE.w + float2(t * _FoamF.y, t * _FoamF.z));
#endif
    float amt = max(max(white, trail), max(lip, feather));
    float foam = smoothstep(1.0 - amt, _FoamL.x - amt * _FoamL.y, lace * _FoamL.z + lace2 * _FoamL.w) * step(0.001, amt);
    float swellFoam = 0.0;
#if !defined(AR_LOW) && !defined(AR_LITE_DETAIL)
    swellFoam = smoothstep(_FoamJ.x, _FoamJ.y, y) * (1.0 - smoothstep(_FoamJ.z, _FoamJ.w, y))
              * smoothstep(_FoamK.x, _FoamK.y, lace2) * _FoamE.y;
#endif
    foam = saturate(max(foam, smoothstep(_FoamK.z, _FoamK.w, white))
                    + streak * smoothstep(_FoamI.z, _FoamI.w, lace2) + swellFoam);
    float3 foamCol = lerp(_FoamShade.rgb, _FoamLit.rgb, saturate(dot(n, sun) * _FoamH.x + lace2 * _FoamH.y));
    col = lerp(col, foamCol, foam);

    // ---- distance haze ----
    float fog = 1.0 - exp(-AR_Sq(dist / _AR_Fog.x));
    float3 fogDir = normalize(float3(-V.x, _AR_Fog.y, -V.z));
#if defined(AR_LOW)
    float3 fogCol = AR_SkyColorLite(fogDir);
#else
    float3 fogCol = AR_SkyColor(fogDir);
#endif
    return lerp(col, fogCol, fog);
}

#endif // AR_OCEAN_SHADING_HLSL
