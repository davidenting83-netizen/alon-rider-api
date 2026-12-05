using NUnit.Framework;
using UnityEngine;
using AlonRider.Rider;

namespace AlonRider.Tests
{
    public sealed class RiderInterpolationTests
    {
        private const float Fdt = 1f / 90f;

        [Test]
        public void Alpha_IsClampedAndIndependentOfTimeScale()
        {
            Assert.AreEqual(0f, RiderInterpolation.Alpha(1.0f, 1.0f, Fdt));
            Assert.AreEqual(0.5f, RiderInterpolation.Alpha(1.0f + Fdt * 0.5f, 1.0f, Fdt), 1e-5f);
            Assert.AreEqual(1f, RiderInterpolation.Alpha(5f, 1f, Fdt));
            Assert.AreEqual(0f, RiderInterpolation.Alpha(0.5f, 1f, Fdt));
            Assert.AreEqual(1f, RiderInterpolation.Alpha(1f, 1f, 0f), "degenerate step");
        }

        // Models Unity's loop: scaled time advances by unscaledDelta * timeScale, fixed steps run while fixedTime + dt <= time.
        private static float RunDisplay(float hz, bool slowMo, bool interpolate, out float maxPathErrorMm)
        {
            System.Func<float, Vector2> P = t => new Vector2(8f * t + 0.6f * Mathf.Sin(1.7f * t), 3f * Mathf.Sin(0.9f * t) + 0.3f * t);
            uint seed = 7;
            System.Func<float> rnd = () => { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; };

            double time = 0, fixedTime = 0, realT = 0;
            Vector2 prev = P(0), cur = P(0), last = Vector2.zero;
            bool haveLast = false;
            float scale = 1f, vel = 0f;
            float min = 9f, max = 0f, sum = 0f, sumSq = 0f; int n = 0;
            maxPathErrorMm = 0f;

            while (realT < 12.0)
            {
                float raw = (1f / hz) * (1f + (rnd() * 2f - 1f) * 0.15f);       // +-15 % frame time noise
                realT += raw;
                float target = slowMo && realT > 4.0 && realT < 7.0 ? 0.55f : 1f;
                scale = Mathf.SmoothDamp(scale, target, ref vel, 0.15f, Mathf.Infinity, raw);
                time += raw * scale;
                while (fixedTime + Fdt <= time + 1e-12) { fixedTime += Fdt; prev = cur; cur = P((float)fixedTime); }

                float alpha = RiderInterpolation.Alpha(time, fixedTime, Fdt);
                Vector2 vis = interpolate ? Vector2.Lerp(prev, cur, alpha) : cur;
                if (interpolate && realT > 0.2)
                {
                    Vector2 ideal = P((float)time - Fdt);                       // the view lags by exactly one fixed step
                    maxPathErrorMm = Mathf.Max(maxPathErrorMm, (vis - ideal).magnitude * 1000f);
                }
                float dtScaled = raw * scale;
                if (haveLast && dtScaled > 1e-5f && realT > 0.3)
                {
                    float h = 1e-3f; Vector2 a = P((float)time - Fdt - h), b = P((float)time - Fdt + h);
                    float trueSpeed = (b - a).magnitude / (2f * h);
                    float ratio = (vis - last).magnitude / (trueSpeed * dtScaled);
                    min = Mathf.Min(min, ratio); max = Mathf.Max(max, ratio); sum += ratio; sumSq += ratio * ratio; n++;
                }
                last = vis; haveLast = true;
            }
            float mean = sum / n;
            lastMin = min; lastMax = max;
            return Mathf.Sqrt(Mathf.Max(0f, sumSq / n - mean * mean));         // sigma of visual speed / true speed
        }
        private static float lastMin, lastMax;

        [TestCase(60f)] [TestCase(90f)] [TestCase(120f)] [TestCase(144f)]
        public void Interpolation_GivesSmoothVisualSpeed_AtEveryDisplayRate_AndThroughSlowMotion(float hz)
        {
            foreach (bool slow in new[] { false, true })
            {
                float err;
                float sigma = RunDisplay(hz, slow, true, out err);
                Assert.Less(sigma, 0.01f, hz + " Hz slowMo=" + slow + ": visual speed sigma " + sigma);
                Assert.Greater(lastMin, 0.98f); Assert.Less(lastMax, 1.02f);
                Assert.Less(err, 0.5f, "path error vs the ideal curve (mm)");
            }
        }

        [TestCase(60f)] [TestCase(120f)]
        public void WithoutInterpolation_TheSameLoopVisiblyJitters(float hz)
        {
            float err;
            float sigma = RunDisplay(hz, false, false, out err);
            Assert.Greater(sigma, 0.1f, "this is why RiderView interpolates (sigma " + sigma + ")");
        }

        [Test]
        public void AngularSpring_ConvergesWithSmallOvershoot_AndIsStableAtLargeSteps()
        {
            var target = Quaternion.Euler(30f, 40f, 0f);
            var sp = new AngularSpring();
            sp.Snap(Quaternion.identity);
            float maxOver = 0f;
            for (int i = 0; i < 240; i++)
            {
                sp.Step(target, 1f / 60f, 4.5f, 0.62f);
                float ang = Quaternion.Angle(sp.rotation, target);
                float total = Quaternion.Angle(Quaternion.identity, target);
                // overshoot = how far past the target along the path (angle from the start exceeds the total)
                float fromStart = Quaternion.Angle(Quaternion.identity, sp.rotation);
                maxOver = Mathf.Max(maxOver, fromStart - total);
                Assert.IsFalse(float.IsNaN(ang));
            }
            Assert.Less(Quaternion.Angle(sp.rotation, target), 0.05f, "settles on the target");
            float totalDeg = Quaternion.Angle(Quaternion.identity, target);
            Assert.Greater(maxOver, 0f, "a little overshoot is intended");
            Assert.Less(maxOver, totalDeg * 0.2f, "but only a little");

            var big = new AngularSpring(); big.Snap(Quaternion.identity);
            for (int i = 0; i < 100; i++) big.Step(target, 0.05f, 4.5f, 0.62f);      // a 20 fps hitch
            Assert.Less(Quaternion.Angle(big.rotation, target), 1f, "stable with large frame times");
        }
    }
}
