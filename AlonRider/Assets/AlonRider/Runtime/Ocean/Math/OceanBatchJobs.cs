using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace AlonRider.Ocean
{
    /// <summary>Burst job: height + normal for many world (x,z) points. result = (nx, ny, nz, height).</summary>
    [BurstCompile(FloatPrecision.Standard, FloatMode.Default)]
    public unsafe struct OceanSurfaceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float4> Frame;
        [ReadOnly] public NativeArray<float2> XZ;
        [WriteOnly] public NativeArray<float4> Result;

        public void Execute(int index)
        {
            float4* f = (float4*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(Frame);
            float2 p = XZ[index];
            float3 n;
            float residual;
            float h = OceanMath.Surface(f, p.x, p.y, out n, out residual);
            Result[index] = new float4(n, h);
        }
    }

    /// <summary>Burst job: heights only (cheaper). Use for particles, trails, leash points.</summary>
    [BurstCompile(FloatPrecision.Standard, FloatMode.Default)]
    public unsafe struct OceanHeightJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float4> Frame;
        [ReadOnly] public NativeArray<float2> XZ;
        [WriteOnly] public NativeArray<float> Result;

        public void Execute(int index)
        {
            float4* f = (float4*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(Frame);
            float2 p = XZ[index];
            float residual;
            Result[index] = OceanMath.Height(f, p.x, p.y, out residual);
        }
    }

    /// <summary>Burst job: raw Displace(u,v) for many parameter points (used by the CPU/GPU compare tool).</summary>
    [BurstCompile(FloatPrecision.Standard, FloatMode.Default)]
    public unsafe struct OceanDisplaceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float4> Frame;
        [ReadOnly] public NativeArray<float2> UV;
        [WriteOnly] public NativeArray<float3> Result;

        public void Execute(int index)
        {
            float4* f = (float4*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(Frame);
            float2 q = UV[index];
            Result[index] = OceanMath.Displace(f, q.x, q.y);
        }
    }
}
