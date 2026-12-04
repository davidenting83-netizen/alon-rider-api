// =============================================================================
//  AROcean.hlsl  -  GPU twin of AlonRider.Ocean.OceanMath (C#).
//
//  RULE: every formula here MUST stay identical to OceanMath.Displace / Solve.
//  Source of truth = the HTML prototype's displace() and surface().
//  Pure HLSL math only: no URP includes, so a compute shader can include it.
//
//  Data layout (identical on CPU and GPU, see OceanFrame.cs):
//   _AR_Params[0] = (time, swellCount, waveCount, normalEps)
//   _AR_Params[1] = (bendAmp1, bendFreq1, bendAmp2, bendFreq2)
//   _AR_Params[2] = (bendPhase2, brokenStart, brokenEnd, brokenHeightLoss)
//   _AR_Params[3] = (pocketCenter, pocketWidth, pocketLean, leanBrokenReduction)
//   _AR_Params[4] = (heightBase, heightAmp, heightFreq, rippleBrokenThreshold)
//   _AR_Params[5] = (rippleCenter, rippleWidth, rippleAmp, rippleOffset)
//   _AR_Params[6] = (rippleFreqU, rippleTimeU, rippleFreqV, rippleTimeV)
//   _AR_Params[7] = (relaxIterations, relaxU, relaxV, tolerance)
//   _AR_Params[8] = (newtonSteps, newtonEps, newtonDetMin, newtonStepClamp)
//   _AR_SwellA[i] = (dirX, dirZ, k, w)
//   _AR_SwellB[i] = (phase, A, dirX*Q*A, dirZ*Q*A)
//   _AR_WaveA[j]  = (crestZ, peelX, amplitude, uShift)
//   _AR_WaveB[j]  = (height, frontWidth, backWidth, lean)
// =============================================================================
#ifndef AR_OCEAN_HLSL
#define AR_OCEAN_HLSL

#define AR_MAX_SWELLS 8
#define AR_MAX_WAVES  3

float4 _AR_Params[9];
float4 _AR_SwellA[AR_MAX_SWELLS];
float4 _AR_SwellB[AR_MAX_SWELLS];
float4 _AR_WaveA[AR_MAX_WAVES];
float4 _AR_WaveB[AR_MAX_WAVES];

// Prototype: bend = x => 1.3*sin(x*0.035) + 0.6*sin(x*0.011+1.3)
float AR_Bend(float x)
{
    float4 b = _AR_Params[1];
    return b.x * sin(x * b.y) + b.z * sin(x * b.w + _AR_Params[2].x);
}

// Prototype displace(u,v): parameter point (u,v) -> world position.
float3 AR_Displace(float2 q)
{
    float u = q.x;
    float v = q.y;
    float4 p0 = _AR_Params[0];
    float t = p0.x;
    int swellCount = (int)(p0.y + 0.5);
    int waveCount  = (int)(p0.z + 0.5);

    float x = u;
    float y = 0.0;
    float z = v;

    // --- Gerstner swells ---
    [loop]
    for (int i = 0; i < swellCount; i++)
    {
        float4 a = _AR_SwellA[i];
        float4 b = _AR_SwellB[i];
        float th = a.z * (a.x * u + a.y * v) - a.w * t + b.x;
        float s, c;
        sincos(th, s, c);
        x += b.z * c;
        z += b.w * c;
        y += b.y * s;
    }

    // --- Breaking waves ---
    float4 bendP   = _AR_Params[1];
    float4 brk     = _AR_Params[2];
    float4 pk      = _AR_Params[3];
    float4 hv      = _AR_Params[4];
    float4 rp      = _AR_Params[5];
    float4 rf      = _AR_Params[6];

    [loop]
    for (int j = 0; j < waveCount; j++)
    {
        float4 wa = _AR_WaveA[j];
        float4 wb = _AR_WaveB[j];
        float amp = wa.z;
        if (amp <= 0.0) continue;

        float us  = u + wa.w;
        float d   = v - wa.x - (bendP.x * sin(us * bendP.y) + bendP.z * sin(us * bendP.w + brk.x));
        float rel = u - wa.y;
        float broken = 1.0 - smoothstep(brk.y, brk.z, rel);
        float qp = (rel - pk.x) / pk.y;
        float pocket = exp(-qp * qp);
        float w = d > 0.0 ? wb.y : wb.z;
        float shape = exp(-(d * d) / (w * w));
        float H = wb.x * (1.0 - brk.w * broken) * (hv.x + hv.y * sin(us * hv.z));
        y += amp * H * shape;
        z += amp * (wb.w + pk.z * pocket) * (1.0 - pk.w * broken) * shape * shape * shape;
        if (broken > hv.w)
        {
            float qe = (d - rp.x) / rp.y;
            float e = exp(-qe * qe);
            y += amp * broken * e * (rp.z * sin(u * rf.x + t * rf.y) * sin(v * rf.z - t * rf.w) + rp.w);
        }
    }
    return float3(x, y, z);
}

// Vertex-shader normal: same finite difference as OceanMath.Surface (cross(b,a)).
float3 AR_DisplaceWithNormal(float2 q, out float3 normalWS)
{
    float e = _AR_Params[0].w;
    float3 p  = AR_Displace(q);
    float3 pa = AR_Displace(q + float2(e, 0.0));
    float3 pb = AR_Displace(q + float2(0.0, e));
    float3 n = cross(pb - p, pa - p);
    float l = length(n);
    normalWS = l > 1e-8 ? n / l : float3(0.0, 1.0, 0.0);
    return p;
}

#ifdef AR_WITH_SOLVER
// Inverse displacement (world xz -> parameter uv). Used ONLY by the CPU/GPU compare tool.
// Mirrors OceanMath.Solve: prototype relaxation, then guarded Newton polish.
float AR_Solve(float2 xz, out float2 uv, out float3 p)
{
    float4 s0 = _AR_Params[7];
    float4 s1 = _AR_Params[8];
    int relax = (int)(s0.x + 0.5);
    float2 relaxK = s0.yz;
    float tol2 = s0.w * s0.w;
    uv = xz;
    p = float3(xz.x, 0.0, xz.y);

    [loop]
    for (int i = 0; i < relax; i++)
    {
        p = AR_Displace(uv);
        float2 err = xz - p.xz;
        if (dot(err, err) <= tol2) break;
        uv += err * relaxK;
    }

    int newton = (int)(s1.x + 0.5);
    float eps = s1.y;
    [loop]
    for (int k = 0; k < newton; k++)
    {
        p = AR_Displace(uv);
        float2 err = xz - p.xz;
        if (dot(err, err) <= tol2) break;
        float3 pu = AR_Displace(uv + float2(eps, 0.0));
        float3 pv = AR_Displace(uv + float2(0.0, eps));
        float a = (pu.x - p.x) / eps;
        float b = (pv.x - p.x) / eps;
        float c = (pu.z - p.z) / eps;
        float d = (pv.z - p.z) / eps;
        float det = a * d - b * c;
        if (det < s1.z) break;
        float2 du = float2(d * err.x - b * err.y, -c * err.x + a * err.y) / det;
        uv += clamp(du, -s1.w, s1.w);
    }
    p = AR_Displace(uv);
    return length(xz - p.xz);
}
#endif // AR_WITH_SOLVER

#endif // AR_OCEAN_HLSL
