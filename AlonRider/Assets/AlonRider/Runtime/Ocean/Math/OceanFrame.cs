using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace AlonRider.Ocean
{
    /// <summary>
    /// A complete snapshot of the ocean at one instant, stored as 31 float4 in a persistent NativeArray.
    /// The SAME layout is uploaded to the GPU (Shader.SetGlobalVectorArray) and read by the CPU sampler
    /// (<see cref="OceanMath"/>), which is what guarantees CPU/GPU parity. Layout and meaning of every
    /// row is documented in Shaders/AROcean.hlsl.
    ///
    /// Three frames exist at runtime (all owned by WaveManager):
    ///   Physics = state after the latest FixedUpdate (read by 90 Hz gameplay),
    ///   Prev    = state one fixed step earlier,
    ///   Render  = lerp(Prev, Physics, alpha) built at the start of each Update (read by camera, visuals, GPU).
    /// </summary>
    public sealed unsafe class OceanFrame : IDisposable
    {
        public const int MaxSwells = 8;
        public const int MaxWaves = 3;
        public const int ParamCount = 9;

        // Row indices of the parameter block.
        public const int PTime = 0;
        public const int PBend = 1;
        public const int PBroken = 2;
        public const int PPocket = 3;
        public const int PHeightVar = 4;
        public const int PRipple = 5;
        public const int PRippleFreq = 6;
        public const int PSolver0 = 7;
        public const int PSolver1 = 8;

        public const int SwellA = ParamCount;                 // 9..16
        public const int SwellB = SwellA + MaxSwells;         // 17..24
        public const int WaveA = SwellB + MaxSwells;          // 25..27
        public const int WaveB = WaveA + MaxWaves;            // 28..30
        public const int VectorCount = WaveB + MaxWaves;      // 31

        public NativeArray<float4> Data;

        public OceanFrame()
        {
            Data = new NativeArray<float4>(VectorCount, Allocator.Persistent, NativeArrayOptions.ClearMemory);
        }

        public bool IsCreated { get { return Data.IsCreated; } }

        /// <summary>Read-only pointer to the first row. Valid until Dispose. Only use on the main thread while no job uses this frame.</summary>
        public float4* ReadPtr
        {
            get { return (float4*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(Data); }
        }

        public float Time { get { return Data[PTime].x; } }

        public void SetTime(float t)
        {
            float4 p = Data[PTime];
            p.x = t;
            Data[PTime] = p;
        }

        /// <summary>Writes everything that comes from OceanConfig (all constants and the swells). Time is left untouched.</summary>
        public void WriteStatic(OceanConfig c)
        {
            int n = c.swells == null ? 0 : math.min(c.swells.Length, MaxSwells);
            for (int i = 0; i < MaxSwells; i++)
            {
                if (i < n)
                {
                    SwellEntry s = c.swells[i];
                    float2 dir = math.normalizesafe(new float2(s.direction.x, s.direction.y), new float2(0f, 1f));
                    float k = 2f * math.PI / math.max(s.length, 0.01f);
                    float w = math.sqrt(c.gravity * k);
                    float qa = s.steepness * s.height;
                    Data[SwellA + i] = new float4(dir.x, dir.y, k, w);
                    Data[SwellB + i] = new float4(s.phase, s.height, dir.x * qa, dir.y * qa);
                }
                else
                {
                    Data[SwellA + i] = float4.zero;
                    Data[SwellB + i] = float4.zero;
                }
            }

            float time = Data[PTime].x;
            Data[PTime] = new float4(time, n, MaxWaves, c.normalEpsilon);
            Data[PBend] = new float4(c.bendAmplitude1, c.bendFrequency1, c.bendAmplitude2, c.bendFrequency2);
            Data[PBroken] = new float4(c.bendPhase2, c.brokenStart, c.brokenEnd, c.brokenHeightLoss);
            Data[PPocket] = new float4(c.pocketCenter, c.pocketWidth, c.pocketLean, c.leanBrokenReduction);
            Data[PHeightVar] = new float4(c.heightVariationBase, c.heightVariationAmplitude, c.heightVariationFrequency, c.rippleBrokenThreshold);
            Data[PRipple] = new float4(c.rippleCenter, c.rippleWidth, c.rippleAmplitude, c.rippleOffset);
            Data[PRippleFreq] = new float4(c.rippleFrequencyU, c.rippleTimeU, c.rippleFrequencyV, c.rippleTimeV);
            Data[PSolver0] = new float4(c.relaxIterations, c.relaxU, c.relaxV, c.solverTolerance);
            Data[PSolver1] = new float4(c.newtonSteps, c.newtonEpsilon, c.newtonDeterminantMin, c.newtonStepClamp);
        }

        public void SetWave(int slot, float crestZ, float peelX, float amplitude, float uShift,
                            float height, float frontWidth, float backWidth, float lean)
        {
            Data[WaveA + slot] = new float4(crestZ, peelX, amplitude, uShift);
            Data[WaveB + slot] = new float4(height, frontWidth, backWidth, lean);
        }

        public void ClearWave(int slot)
        {
            Data[WaveA + slot] = new float4(0f, 0f, 0f, 0f);
            Data[WaveB + slot] = new float4(0f, 1f, 1f, 0f);
        }

        public void CopyWave(OceanFrame src, int slot)
        {
            Data[WaveA + slot] = src.Data[WaveA + slot];
            Data[WaveB + slot] = src.Data[WaveB + slot];
        }

        public void CopyFrom(OceanFrame other)
        {
            Data.CopyFrom(other.Data);
        }

        /// <summary>dst = lerp(a, b, t) for every row. Constant rows are identical in a and b so they pass through unchanged.</summary>
        public static void Lerp(OceanFrame a, OceanFrame b, float t, OceanFrame dst)
        {
            for (int i = 0; i < VectorCount; i++)
                dst.Data[i] = math.lerp(a.Data[i], b.Data[i], t);
        }

        public void Dispose()
        {
            if (Data.IsCreated) Data.Dispose();
        }
    }
}
