using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using AlonRider.Ocean;

namespace AlonRider.Tests
{
    public sealed class OceanMathTests
    {
        private OceanConfig _ocean;

        [SetUp]
        public void SetUp()
        {
            _ocean = ScriptableObject.CreateInstance<OceanConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_ocean);
        }

        private OceanFrame MakeFrame(WaveSizeClass size, float height, float peelX, float time)
        {
            var sz = ScriptableObject.CreateInstance<WaveSizeConfig>();
            sz.ApplyDefaults(size);
            var f = new OceanFrame();
            f.WriteStatic(_ocean);
            f.SetTime(time);
            f.SetWave(0, 0f, peelX, 1f, 0f, height, sz.frontWidth, sz.backWidth, sz.lean);
            f.ClearWave(1);
            f.ClearWave(2);
            Object.DestroyImmediate(sz);
            return f;
        }

        [TestCase(WaveSizeClass.Small, 2.0f)]
        [TestCase(WaveSizeClass.Medium, 3.1f)]
        [TestCase(WaveSizeClass.Medium, 3.2f)]
        [TestCase(WaveSizeClass.Large, 5.0f)]
        public void InverseSolver_ResidualBelowOnePointFiveMillimetres(WaveSizeClass size, float height)
        {
            float[] peels = { -30f, 0f, 40f };
            float[] times = { 0.7f, 5.1f, 123.4f };
            var rng = new Unity.Mathematics.Random(12345u);
            float worst = 0f;
            for (int a = 0; a < peels.Length; a++)
            {
                for (int b = 0; b < times.Length; b++)
                {
                    using (var f = MakeFrame(size, height, peels[a], times[b]))
                    {
                        for (int i = 0; i < 4000; i++)
                        {
                            float x = rng.NextFloat(-70f, 90f);
                            float z = rng.NextFloat(-25f, 45f);
                            float3 n;
                            float residual;
                            OceanSurface.GetSurface(f, x, z, out n, out residual);
                            if (residual > worst) worst = residual;
                        }
                    }
                }
            }
            Assert.Less(worst, 0.0015f, "worst horizontal residual (m) for " + size + " H=" + height);
        }

        [Test]
        public void Normal_IsUnitLengthAndPointsUp()
        {
            using (var f = MakeFrame(WaveSizeClass.Medium, 3.1f, 0f, 2.2f))
            {
                var rng = new Unity.Mathematics.Random(777u);
                for (int i = 0; i < 2000; i++)
                {
                    float3 n;
                    OceanSurface.GetSurface(f, rng.NextFloat(-60f, 80f), rng.NextFloat(-25f, 40f), out n);
                    Assert.AreEqual(1f, math.length(n), 1e-3f);
                    Assert.Greater(n.y, 0f, "surface must never face down for the Medium wave");
                }
            }
        }

        [Test]
        public void FlatWater_HasNoWaves_WhenAllAmplitudesAreZero()
        {
            using (var f = MakeFrame(WaveSizeClass.Medium, 3.1f, 0f, 1f))
            {
                f.ClearWave(0);
                // Only the small background swells remain: height must stay within the sum of their amplitudes.
                float maxA = 0f;
                foreach (var s in _ocean.swells) maxA += s.height;
                var rng = new Unity.Mathematics.Random(5u);
                for (int i = 0; i < 500; i++)
                {
                    float h = OceanSurface.GetHeight(f, rng.NextFloat(-100f, 100f), rng.NextFloat(-100f, 100f));
                    Assert.LessOrEqual(math.abs(h), maxA + 1e-3f);
                }
            }
        }

        [Test]
        public void Displace_SingleSwell_MatchesPrototypeFormula()
        {
            _ocean.swells = new[] { new SwellEntry(0.25f, 0.97f, 41f, 0.26f, 0.5f, 0f) };
            var f = new OceanFrame();
            f.WriteStatic(_ocean);
            f.SetTime(3.0f);
            for (int i = 0; i < OceanFrame.MaxWaves; i++) f.ClearWave(i);

            float u = 12.5f, v = -7.25f;
            float n = Mathf.Sqrt(0.25f * 0.25f + 0.97f * 0.97f);
            float dx = 0.25f / n, dz = 0.97f / n;
            float k = 2f * Mathf.PI / 41f;
            float w = Mathf.Sqrt(9.81f * k);
            float th = k * (dx * u + dz * v) - w * 3.0f + 0f;
            float expectedX = u + dx * 0.5f * 0.26f * Mathf.Cos(th);
            float expectedY = 0.26f * Mathf.Sin(th);
            float expectedZ = v + dz * 0.5f * 0.26f * Mathf.Cos(th);

            float3 p = OceanSurface.Displace(f, u, v);
            Assert.AreEqual(expectedX, p.x, 1e-4f);
            Assert.AreEqual(expectedY, p.y, 1e-4f);
            Assert.AreEqual(expectedZ, p.z, 1e-4f);
            f.Dispose();
        }

        [Test]
        public void MediumWave_PeakHeightMatchesPrototype()
        {
            // Prototype wave (H = 3.1, no swells): crest height at d = 0, far right of the peel (not broken), u chosen so sin(u*0.07) = 1.
            _ocean.swells = new SwellEntry[0];
            using (var f = new OceanFrame())
            {
                f.WriteStatic(_ocean);
                f.SetTime(0f);
                f.SetWave(0, 0f, -500f, 1f, 0f, 3.1f, 3.8f, 8.5f, 1.5f);
                float u = Mathf.PI / 2f / 0.07f;
                float crestZ = OceanSurface.Bend(f, u);
                float3 p = OceanSurface.Displace(f, u, crestZ);
                Assert.AreEqual(3.1f, p.y, 1e-3f);
            }
        }

        [Test]
        public void FrameLerp_EndpointsAreExact()
        {
            using (var a = MakeFrame(WaveSizeClass.Small, 1.5f, 0f, 1f))
            using (var b = MakeFrame(WaveSizeClass.Large, 4.5f, 10f, 2f))
            using (var d = new OceanFrame())
            {
                OceanFrame.Lerp(a, b, 0f, d);
                Assert.AreEqual(a.Data[OceanFrame.WaveB].x, d.Data[OceanFrame.WaveB].x, 1e-6f);
                OceanFrame.Lerp(a, b, 1f, d);
                Assert.AreEqual(b.Data[OceanFrame.WaveB].x, d.Data[OceanFrame.WaveB].x, 1e-6f);
                OceanFrame.Lerp(a, b, 0.5f, d);
                Assert.AreEqual(1.5f, d.Time, 1e-6f);
            }
        }
    }
}
