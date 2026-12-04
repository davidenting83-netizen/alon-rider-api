using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Static CPU access to the water. THE function gameplay, camera, floaters and particles call.
    ///
    /// Which frame is used by the parameterless overloads is automatic:
    ///   inside FixedUpdate  -> the Physics frame (state after the latest fixed step),
    ///   anywhere else       -> the Render frame (interpolated, identical to what the GPU draws this frame).
    /// Pass a frame explicitly to override.
    ///
    /// Zero allocations. Single samples run as plain (IL2CPP-compiled) C#; the batch methods run as Burst jobs.
    /// </summary>
    public static unsafe class OceanSurface
    {
        public static OceanFrame Physics { get; private set; }
        public static OceanFrame Render { get; private set; }

        public static bool IsReady
        {
            get { return Render != null && Render.IsCreated && Physics != null && Physics.IsCreated; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Physics = null;
            Render = null;
        }

        public static void Bind(OceanFrame physics, OceanFrame render)
        {
            Physics = physics;
            Render = render;
        }

        public static void Unbind(OceanFrame physics)
        {
            if (Physics == physics)
            {
                Physics = null;
                Render = null;
            }
        }

        /// <summary>Frame chosen automatically by Unity's current loop phase.</summary>
        public static OceanFrame Active
        {
            get { return Time.inFixedTimeStep ? Physics : Render; }
        }

        // ------------------------------------------------------------------ single samples
        public static float3 Displace(float u, float v)
        {
            return Displace(Active, u, v);
        }

        public static float3 Displace(OceanFrame frame, float u, float v)
        {
            if (frame == null || !frame.IsCreated) return new float3(u, 0f, v);
            return OceanMath.Displace(frame.ReadPtr, u, v);
        }

        public static float Bend(OceanFrame frame, float x)
        {
            if (frame == null || !frame.IsCreated) return 0f;
            return OceanMath.Bend(frame.ReadPtr, x);
        }

        /// <summary>Water height (m) at world (x,z).</summary>
        public static float GetHeight(float x, float z)
        {
            return GetHeight(Active, x, z);
        }

        public static float GetHeight(OceanFrame frame, float x, float z)
        {
            if (frame == null || !frame.IsCreated) return 0f;
            float residual;
            return OceanMath.Height(frame.ReadPtr, x, z, out residual);
        }

        /// <summary>Water height (m) and unit normal at world (x,z).</summary>
        public static float GetSurface(float x, float z, out float3 normal)
        {
            return GetSurface(Active, x, z, out normal);
        }

        public static float GetSurface(OceanFrame frame, float x, float z, out float3 normal)
        {
            if (frame == null || !frame.IsCreated)
            {
                normal = new float3(0f, 1f, 0f);
                return 0f;
            }
            float residual;
            return OceanMath.Surface(frame.ReadPtr, x, z, out normal, out residual);
        }

        /// <summary>Same as GetSurface but also returns the solver's remaining horizontal error (m). Used by tests and the compare tool.</summary>
        public static float GetSurface(OceanFrame frame, float x, float z, out float3 normal, out float residual)
        {
            if (frame == null || !frame.IsCreated)
            {
                normal = new float3(0f, 1f, 0f);
                residual = 0f;
                return 0f;
            }
            return OceanMath.Surface(frame.ReadPtr, x, z, out normal, out residual);
        }

        // ------------------------------------------------------------------ batches (Burst)
        /// <summary>
        /// Heights + normals for many points. results[i] = (nx, ny, nz, height). Runs as a Burst job and completes
        /// before returning. All arrays must be created by the caller (Persistent/TempJob) so nothing is allocated here.
        /// </summary>
        public static void SampleSurfaceBatch(OceanFrame frame, NativeArray<float2> xz, NativeArray<float4> results, int innerBatch = 32)
        {
            if (frame == null || !frame.IsCreated || xz.Length == 0) return;
            var job = new OceanSurfaceJob { Frame = frame.Data, XZ = xz, Result = results };
            if (xz.Length <= innerBatch) job.Run(xz.Length);
            else job.Schedule(xz.Length, innerBatch).Complete();
        }

        public static void SampleSurfaceBatch(NativeArray<float2> xz, NativeArray<float4> results, int innerBatch = 32)
        {
            SampleSurfaceBatch(Active, xz, results, innerBatch);
        }

        /// <summary>Heights only for many points. Completes before returning.</summary>
        public static void SampleHeightBatch(OceanFrame frame, NativeArray<float2> xz, NativeArray<float> heights, int innerBatch = 32)
        {
            if (frame == null || !frame.IsCreated || xz.Length == 0) return;
            var job = new OceanHeightJob { Frame = frame.Data, XZ = xz, Result = heights };
            if (xz.Length <= innerBatch) job.Run(xz.Length);
            else job.Schedule(xz.Length, innerBatch).Complete();
        }

        public static void SampleHeightBatch(NativeArray<float2> xz, NativeArray<float> heights, int innerBatch = 32)
        {
            SampleHeightBatch(Active, xz, heights, innerBatch);
        }

        /// <summary>
        /// Schedules a height batch without completing it. The caller MUST Complete the returned handle before the next
        /// FixedUpdate / Update modifies the frame (the frame's NativeArray is read by the job).
        /// </summary>
        public static JobHandle ScheduleHeightBatch(OceanFrame frame, NativeArray<float2> xz, NativeArray<float> heights,
                                                    JobHandle dependency = default, int innerBatch = 32)
        {
            var job = new OceanHeightJob { Frame = frame.Data, XZ = xz, Result = heights };
            return job.Schedule(xz.Length, innerBatch, dependency);
        }
    }
}
