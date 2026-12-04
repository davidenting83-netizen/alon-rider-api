using NUnit.Framework;
using UnityEngine;
using AlonRider.Ocean;

namespace AlonRider.Tests
{
    public sealed class WaveSchedulerTests
    {
        private WaveSpawnConfig _cfg;

        [SetUp]
        public void SetUp()
        {
            _cfg = ScriptableObject.CreateInstance<WaveSpawnConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_cfg);
        }

        [Test]
        public void NeverTwoLargeBackToBack()
        {
            var s = new WaveScheduler(_cfg, 42u);
            WaveSizeClass prev = WaveSizeClass.Medium;
            for (int i = 0; i < 20000; i++)
            {
                PlannedWave w = s.Next();
                Assert.IsFalse(prev == WaveSizeClass.Large && w.size == WaveSizeClass.Large, "two Large in a row at index " + i);
                prev = w.size;
            }
        }

        [Test]
        public void GapsStayInsideConfiguredRange_AndLullsAreLongerThanInSetGaps()
        {
            var s = new WaveScheduler(_cfg, 7u);
            float inSetMax = Mathf.Lerp(_cfg.gapMinSeconds, _cfg.gapMaxSeconds, _cfg.inSetGapSpan);
            float lullMin = Mathf.Lerp(_cfg.gapMinSeconds, _cfg.gapMaxSeconds, _cfg.betweenSetGapStart);
            for (int i = 0; i < 20000; i++)
            {
                PlannedWave w = s.Next();
                Assert.GreaterOrEqual(w.gapSeconds, _cfg.gapMinSeconds - 1e-4f);
                Assert.LessOrEqual(w.gapSeconds, _cfg.gapMaxSeconds + 1e-4f);
                if (w.startsSet) Assert.GreaterOrEqual(w.gapSeconds, lullMin - 1e-4f);
                else Assert.LessOrEqual(w.gapSeconds, inSetMax + 1e-4f);
            }
        }

        [Test]
        public void SameSeedGivesSameSequence()
        {
            var a = new WaveScheduler(_cfg, 99u);
            var b = new WaveScheduler(_cfg, 99u);
            for (int i = 0; i < 200; i++)
            {
                PlannedWave x = a.Next();
                PlannedWave y = b.Next();
                Assert.AreEqual(x.size, y.size);
                Assert.AreEqual(x.gapSeconds, y.gapSeconds, 1e-6f);
            }
        }

        [Test]
        public void MinimumGapInMetresIsNeverTight()
        {
            // 14 s * 6 m/s = 84 m, which is far more than front + back widths (~12-15 m) of any size class.
            Assert.GreaterOrEqual(_cfg.gapMinSeconds * 6f, 80f);
        }
    }
}
