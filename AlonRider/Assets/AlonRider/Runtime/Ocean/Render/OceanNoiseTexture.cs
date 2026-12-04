using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Generates the tileable noise texture used for foam, ripples and clouds at startup (no art asset needed).
    ///   R = 4-octave value-noise fbm (prototype fbm), stored as value / FbmScale
    ///   G,B = gradient of single-octave value noise, stored as grad / GradientRange + 0.5
    ///   A = a second, decorrelated fbm
    /// The texture covers PeriodCells noise cells, so shader sampling uses uv = p / PeriodCells.
    /// Constants here MUST equal AR_NOISE_PERIOD, AR_FBM_SCALE, AR_GRAD_RANGE in ARCommon.hlsl.
    /// </summary>
    public static class OceanNoiseTexture
    {
        public const int PeriodCells = 32;
        public const float FbmScale = 0.9375f;
        public const float GradientRange = 3f;

        private static Texture2D _texture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _texture = null;
        }

        public static Texture2D GetOrCreate(int size)
        {
            size = Mathf.Clamp(Mathf.ClosestPowerOfTwo(size), 64, 1024);
            if (_texture != null && _texture.width == size)
            {
                Shader.SetGlobalTexture(OceanShaderIds.NoiseTex, _texture);
                return _texture;
            }
            if (_texture != null) Object.Destroy(_texture);

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "AR_NoiseTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new NativeArray<Color32>(size * size, Allocator.TempJob);
            var job = new NoiseJob { Size = size, Pixels = pixels };
            job.Schedule(size * size, 256).Complete();
            tex.SetPixelData(pixels, 0);
            tex.Apply(true, true);
            pixels.Dispose();

            _texture = tex;
            Shader.SetGlobalTexture(OceanShaderIds.NoiseTex, tex);
            return tex;
        }

        [BurstCompile]
        private struct NoiseJob : IJobParallelFor
        {
            public int Size;
            [WriteOnly] public NativeArray<Color32> Pixels;

            public void Execute(int index)
            {
                int px = index % Size;
                int py = index / Size;
                float cellsPerTexel = PeriodCells / (float)Size;
                float2 p = new float2(px + 0.5f, py + 0.5f) * cellsPerTexel;

                float fbm1 = Fbm(p, 11u);
                float fbm2 = Fbm(p, 71u);

                float h = cellsPerTexel;
                float gx = (Noise(p + new float2(h, 0f), PeriodCells, 5u) - Noise(p - new float2(h, 0f), PeriodCells, 5u)) / (2f * h);
                float gy = (Noise(p + new float2(0f, h), PeriodCells, 5u) - Noise(p - new float2(0f, h), PeriodCells, 5u)) / (2f * h);

                Pixels[index] = new Color32(
                    ToByte(fbm1 / FbmScale),
                    ToByte(gx / GradientRange + 0.5f),
                    ToByte(gy / GradientRange + 0.5f),
                    ToByte(fbm2 / FbmScale));
            }

            private static byte ToByte(float v)
            {
                return (byte)math.clamp((int)(v * 255f + 0.5f), 0, 255);
            }

            private static float Lattice(int ix, int iy, int period, uint seed)
            {
                ix = ((ix % period) + period) % period;
                iy = ((iy % period) + period) % period;
                uint h = (uint)ix * 374761393u + (uint)iy * 668265263u + seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) * (1f / 16777216f);
            }

            private static float Noise(float2 p, int period, uint seed)
            {
                float2 fl = math.floor(p);
                int ix = (int)fl.x;
                int iy = (int)fl.y;
                float2 f = p - fl;
                f = f * f * (3f - 2f * f);
                float a = Lattice(ix, iy, period, seed);
                float b = Lattice(ix + 1, iy, period, seed);
                float c = Lattice(ix, iy + 1, period, seed);
                float d = Lattice(ix + 1, iy + 1, period, seed);
                return math.lerp(math.lerp(a, b, f.x), math.lerp(c, d, f.x), f.y);
            }

            private static float Fbm(float2 p, uint seed)
            {
                float sum = 0f;
                float amp = 0.5f;
                int period = PeriodCells;
                float2 q = p;
                for (int o = 0; o < 4; o++)
                {
                    sum += amp * Noise(q, period, seed + (uint)(o * 17));
                    q *= 2f;
                    period *= 2;
                    amp *= 0.5f;
                }
                return sum;
            }
        }
    }
}
