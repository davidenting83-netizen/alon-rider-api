using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace AlonRider.Ocean
{
    /// <summary>
    /// CPU twin of Shaders/AROcean.hlsl. Pure functions over a raw pointer to an OceanFrame's rows so the very
    /// same code runs from managed code and from Burst jobs, with zero allocations.
    /// Every formula is the HTML prototype's displace() / surface(); keep this file and AROcean.hlsl in lock-step.
    /// </summary>
    public static unsafe class OceanMath
    {
        /// <summary>Prototype bend(x).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Bend(float4* f, float x)
        {
            float4 b = f[OceanFrame.PBend];
            return b.x * math.sin(x * b.y) + b.z * math.sin(x * b.w + f[OceanFrame.PBroken].x);
        }

        /// <summary>Prototype displace(u,v): parameter point -> world position.</summary>
        public static float3 Displace(float4* f, float u, float v)
        {
            float4 p0 = f[OceanFrame.PTime];
            float t = p0.x;
            int swellCount = (int)(p0.y + 0.5f);
            int waveCount = (int)(p0.z + 0.5f);

            float x = u;
            float y = 0f;
            float z = v;

            // --- Gerstner swells ---
            for (int i = 0; i < swellCount; i++)
            {
                float4 a = f[OceanFrame.SwellA + i];   // dirX, dirZ, k, w
                float4 b = f[OceanFrame.SwellB + i];   // phase, A, dirX*Q*A, dirZ*Q*A
                float th = a.z * (a.x * u + a.y * v) - a.w * t + b.x;
                float s, c;
                math.sincos(th, out s, out c);
                x += b.z * c;
                z += b.w * c;
                y += b.y * s;
            }

            // --- Breaking waves ---
            float4 bendP = f[OceanFrame.PBend];
            float4 brk = f[OceanFrame.PBroken];
            float4 pk = f[OceanFrame.PPocket];
            float4 hv = f[OceanFrame.PHeightVar];
            float4 rp = f[OceanFrame.PRipple];
            float4 rf = f[OceanFrame.PRippleFreq];

            for (int j = 0; j < waveCount; j++)
            {
                float4 wa = f[OceanFrame.WaveA + j];   // crestZ, peelX, amplitude, uShift
                float4 wb = f[OceanFrame.WaveB + j];   // height, front, back, lean
                float amp = wa.z;
                if (amp <= 0f) continue;

                float us = u + wa.w;
                float d = v - wa.x - (bendP.x * math.sin(us * bendP.y) + bendP.z * math.sin(us * bendP.w + brk.x));
                float rel = u - wa.y;
                float broken = 1f - math.smoothstep(brk.y, brk.z, rel);
                float qp = (rel - pk.x) / pk.y;
                float pocket = math.exp(-qp * qp);
                float w = d > 0f ? wb.y : wb.z;
                float shape = math.exp(-(d * d) / (w * w));
                float H = wb.x * (1f - brk.w * broken) * (hv.x + hv.y * math.sin(us * hv.z));
                y += amp * H * shape;
                z += amp * (wb.w + pk.z * pocket) * (1f - pk.w * broken) * shape * shape * shape;
                if (broken > hv.w)
                {
                    float qe = (d - rp.x) / rp.y;
                    float e = math.exp(-qe * qe);
                    y += amp * broken * e * (rp.z * math.sin(u * rf.x + t * rf.y) * math.sin(v * rf.z - t * rf.w) + rp.w);
                }
            }
            return new float3(x, y, z);
        }

        /// <summary>
        /// Inverse displacement: finds the parameter point (u,v) whose displaced position lies above/below world (x,z).
        /// Stage 1 = the prototype's relaxation (u += ex*0.85, v += ez*0.8).
        /// Stage 2 = guarded Newton polish (skipped where the surface is folded). Returns the remaining horizontal error in metres.
        /// </summary>
        public static float Solve(float4* f, float x, float z, out float u, out float v, out float3 p)
        {
            float4 s0 = f[OceanFrame.PSolver0];   // relaxIterations, relaxU, relaxV, tolerance
            float4 s1 = f[OceanFrame.PSolver1];   // newtonSteps, eps, detMin, stepClamp
            int relax = (int)(s0.x + 0.5f);
            float ru = s0.y;
            float rv = s0.z;
            float tol2 = s0.w * s0.w;

            u = x;
            v = z;
            p = new float3(x, 0f, z);

            for (int i = 0; i < relax; i++)
            {
                p = Displace(f, u, v);
                float ex = x - p.x;
                float ez = z - p.z;
                if (ex * ex + ez * ez <= tol2) break;
                u += ex * ru;
                v += ez * rv;
            }

            int newton = (int)(s1.x + 0.5f);
            float eps = s1.y;
            float detMin = s1.z;
            float clampStep = s1.w;
            for (int k = 0; k < newton; k++)
            {
                p = Displace(f, u, v);
                float ex = x - p.x;
                float ez = z - p.z;
                if (ex * ex + ez * ez <= tol2) break;

                float3 pu = Displace(f, u + eps, v);
                float3 pv = Displace(f, u, v + eps);
                float a = (pu.x - p.x) / eps;
                float b = (pv.x - p.x) / eps;
                float c = (pu.z - p.z) / eps;
                float d = (pv.z - p.z) / eps;
                float det = a * d - b * c;
                if (det < detMin) break;

                float du = (d * ex - b * ez) / det;
                float dv = (-c * ex + a * ez) / det;
                u += math.clamp(du, -clampStep, clampStep);
                v += math.clamp(dv, -clampStep, clampStep);
            }

            p = Displace(f, u, v);
            float rx = x - p.x;
            float rz = z - p.z;
            return math.sqrt(rx * rx + rz * rz);
        }

        /// <summary>
        /// Prototype surface(): height and unit normal of the water at world (x,z). Normal = cross(b, a) of the two
        /// finite-difference tangents (eps = normalEpsilon), exactly as the prototype.
        /// </summary>
        public static float Surface(float4* f, float x, float z, out float3 normal, out float residual)
        {
            float u, v;
            float3 p;
            residual = Solve(f, x, z, out u, out v, out p);
            float e = f[OceanFrame.PTime].w;
            float3 pa = Displace(f, u + e, v);
            float3 pb = Displace(f, u, v + e);
            float3 a = pa - p;
            float3 b = pb - p;
            normal = math.normalizesafe(math.cross(b, a), new float3(0f, 1f, 0f));
            return p.y;
        }

        /// <summary>Height only (skips the two extra Displace calls of the normal).</summary>
        public static float Height(float4* f, float x, float z, out float residual)
        {
            float u, v;
            float3 p;
            residual = Solve(f, x, z, out u, out v, out p);
            return p.y;
        }
    }
}
