using System.Text;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>
    /// CPU vs GPU parity test. Runs the shared AROcean.hlsl code (CSDisplace / CSHeight kernels) and the C# OceanMath
    /// on the same random points of the CURRENT render frame and reports the largest differences.
    /// Debug only: allocates and blocks on a GPU readback. Use via the menu "Alon Rider > Debug > CPU vs GPU Compare"
    /// or the context menu on this component, in Play mode.
    /// </summary>
    public sealed class OceanDebugCompare : MonoBehaviour
    {
        public struct Result
        {
            public bool valid;
            public bool pass;
            public int count;
            public float maxDisplaceError;
            public float maxHeightError;
            public float maxCpuResidual;
            public float maxGpuResidual;
            public int unconverged;
            public Vector2 worstHeightPoint;
            public string summary;
        }

        [SerializeField, Tooltip("OceanCompare.compute")] private ComputeShader compute;
        [SerializeField, Tooltip("Used to bias half of the samples onto the wave faces and lips.")] private WaveManager waves;
        [SerializeField, Range(256, 65536), Tooltip("Number of sample points.")] private int sampleCount = 8192;
        [SerializeField, Tooltip("Random points are spread within this radius (m) around the focus.")] private float areaRadius = 150f;
        [SerializeField, Tooltip("PASS if the largest Displace(u,v) difference is below this many metres. (float precision, expect ~1e-4)")] private float displaceTolerance = 0.002f;
        [SerializeField, Tooltip("PASS if the largest height difference (converged points) is below this many metres.")] private float heightTolerance = 0.003f;
        [SerializeField, Tooltip("A sample counts as unconverged if either side's horizontal error exceeds this (m). Such points are excluded from the height check and counted.")] private float convergedResidual = 0.002f;

        public Result LastResult { get; private set; }

        [ContextMenu("Run Compare")]
        public void Run()
        {
            LastResult = Execute();
            Debug.Log(LastResult.summary, this);
        }

        private Result Execute()
        {
            var r = new Result();
            if (!Application.isPlaying) { r.summary = "[OceanCompare] Enter Play mode first."; return r; }
            if (compute == null) { r.summary = "[OceanCompare] Assign OceanCompare.compute."; return r; }
            if (!SystemInfo.supportsComputeShaders) { r.summary = "[OceanCompare] This device/API has no compute shader support."; return r; }
            if (!OceanSurface.IsReady) { r.summary = "[OceanCompare] Ocean not ready (no WaveManager running)."; return r; }

            OceanFrame frame = OceanSurface.Render;
            int n = sampleCount;
            var rng = new Unity.Mathematics.Random(0x9E3779B9u);

            float cx = 0f, cz = 0f;
            if (waves != null && waves.Focus != null) { Vector3 f = waves.Focus.position; cx = f.x; cz = f.z; }

            var pts = new NativeArray<float2>(n, Allocator.TempJob);
            for (int i = 0; i < n; i++)
            {
                float x = cx + (rng.NextFloat() * 2f - 1f) * areaRadius;
                float z = cz + (rng.NextFloat() * 2f - 1f) * areaRadius;
                bool onWave = waves != null && (i & 1) == 0;
                if (onWave)
                {
                    int slot = rng.NextInt(0, OceanFrame.MaxWaves);
                    WaveInfo info;
                    if (waves.TryGetWave(slot, out info))
                        z = waves.GetCrestZ(slot, x) + (rng.NextFloat() * 32f - 12f);   // crest-12 m .. crest+20 m
                }
                pts[i] = new float2(x, z);
            }

            // ---------------- CPU
            var cpuDisp = new NativeArray<float3>(n, Allocator.TempJob);
            new OceanDisplaceJob { Frame = frame.Data, UV = pts, Result = cpuDisp }.Schedule(n, 64).Complete();

            var cpuHeight = new float[n];
            var cpuRes = new float[n];
            for (int i = 0; i < n; i++)
            {
                float3 normal;
                float res;
                cpuHeight[i] = OceanSurface.GetSurface(frame, pts[i].x, pts[i].y, out normal, out res);
                cpuRes[i] = res;
            }

            // ---------------- GPU
            var inBuf = new ComputeBuffer(n, sizeof(float) * 2);
            var outBuf = new ComputeBuffer(n, sizeof(float) * 4);
            var gpuDisp = new Vector4[n];
            var gpuHeight = new Vector4[n];
            try
            {
                inBuf.SetData(pts);
                OceanRenderer.UploadTo(compute, frame);
                compute.SetInt("_Count", n);
                int groups = (n + 63) / 64;

                int k0 = compute.FindKernel("CSDisplace");
                compute.SetBuffer(k0, "_InPoints", inBuf);
                compute.SetBuffer(k0, "_OutData", outBuf);
                compute.Dispatch(k0, groups, 1, 1);
                outBuf.GetData(gpuDisp);

                int k1 = compute.FindKernel("CSHeight");
                compute.SetBuffer(k1, "_InPoints", inBuf);
                compute.SetBuffer(k1, "_OutData", outBuf);
                compute.Dispatch(k1, groups, 1, 1);
                outBuf.GetData(gpuHeight);
            }
            finally
            {
                inBuf.Release();
                outBuf.Release();
            }

            // ---------------- compare
            float maxD = 0f, maxH = 0f, maxCpuRes = 0f, maxGpuRes = 0f;
            int unconverged = 0;
            Vector2 worst = Vector2.zero;
            for (int i = 0; i < n; i++)
            {
                float3 c = cpuDisp[i];
                Vector4 g = gpuDisp[i];
                float dd = math.length(new float3(g.x - c.x, g.y - c.y, g.z - c.z));
                if (dd > maxD) maxD = dd;

                float gpuRes = gpuHeight[i].y;
                if (cpuRes[i] > maxCpuRes) maxCpuRes = cpuRes[i];
                if (gpuRes > maxGpuRes) maxGpuRes = gpuRes;
                if (cpuRes[i] > convergedResidual || gpuRes > convergedResidual) { unconverged++; continue; }

                float dh = Mathf.Abs(gpuHeight[i].x - cpuHeight[i]);
                if (dh > maxH) { maxH = dh; worst = new Vector2(pts[i].x, pts[i].y); }
            }

            pts.Dispose();
            cpuDisp.Dispose();

            r.valid = true;
            r.count = n;
            r.maxDisplaceError = maxD;
            r.maxHeightError = maxH;
            r.maxCpuResidual = maxCpuRes;
            r.maxGpuResidual = maxGpuRes;
            r.unconverged = unconverged;
            r.worstHeightPoint = worst;
            r.pass = maxD <= displaceTolerance && maxH <= heightTolerance;

            var sb = new StringBuilder(256);
            sb.Append("[OceanCompare] ").Append(r.pass ? "PASS" : "FAIL").Append("  samples=").Append(n)
              .Append("\n  max |Displace(u,v)| CPU-GPU = ").Append((maxD * 1000f).ToString("0.000")).Append(" mm (limit ").Append((displaceTolerance * 1000f).ToString("0.0")).Append(")")
              .Append("\n  max |height(x,z)|   CPU-GPU = ").Append((maxH * 1000f).ToString("0.000")).Append(" mm (limit ").Append((heightTolerance * 1000f).ToString("0.0")).Append(") worst at x=")
              .Append(worst.x.ToString("0.0")).Append(" z=").Append(worst.y.ToString("0.0"))
              .Append("\n  max solver residual: CPU ").Append((maxCpuRes * 1000f).ToString("0.000")).Append(" mm, GPU ").Append((maxGpuRes * 1000f).ToString("0.000"))
              .Append(" mm   unconverged samples excluded: ").Append(unconverged);
            r.summary = sb.ToString();
            return r;
        }
    }
}
