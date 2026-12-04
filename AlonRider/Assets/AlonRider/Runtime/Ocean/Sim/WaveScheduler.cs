using Unity.Mathematics;

namespace AlonRider.Ocean
{
    public struct PlannedWave
    {
        public WaveSizeClass size;
        /// <summary>Crest-to-crest time (seconds of wave travel) between the previous wave and this one.</summary>
        public float gapSeconds;
        /// <summary>True when this wave is the first of a new set (the gap before it is a lull).</summary>
        public bool startsSet;
    }

    /// <summary>
    /// Decides the order and spacing of waves: weighted set patterns (e.g. Small, Small, Large), never two Large
    /// in a row, gaps inside [gapMin, gapMax] seconds with shorter gaps inside a set and longer gaps between sets.
    /// Pure C# (no Unity objects besides the config) so it can be unit tested.
    /// </summary>
    public sealed class WaveScheduler
    {
        private readonly WaveSpawnConfig _cfg;
        private Random _rng;
        private int _pattern = -1;
        private int _pos;
        private WaveSizeClass _last = WaveSizeClass.Medium;
        private bool _hasLast;

        public WaveScheduler(WaveSpawnConfig cfg, uint seed)
        {
            _cfg = cfg;
            _rng = new Random(seed == 0u ? 1u : seed);
        }

        public PlannedWave Next()
        {
            bool startsSet = false;
            WaveSetPattern[] patterns = _cfg.patterns;

            if (_pattern < 0 || patterns == null || _pattern >= patterns.Length || !IsValid(patterns[_pattern])
                || _pos >= patterns[_pattern].sequence.Length)
            {
                _pattern = PickPattern();
                _pos = 0;
                startsSet = true;
            }

            WaveSizeClass size = WaveSizeClass.Medium;
            if (_pattern >= 0) size = patterns[_pattern].sequence[_pos++];

            // Never two Large back to back (also across set borders).
            if (size == WaveSizeClass.Large && _hasLast && _last == WaveSizeClass.Large)
                size = WaveSizeClass.Medium;
            _last = size;
            _hasLast = true;

            float r = _rng.NextFloat();
            float gmin = _cfg.gapMinSeconds;
            float gmax = _cfg.gapMaxSeconds;
            float gap = startsSet
                ? math.lerp(gmin, gmax, math.lerp(_cfg.betweenSetGapStart, 1f, r))
                : math.lerp(gmin, gmax, r * _cfg.inSetGapSpan);

            return new PlannedWave { size = size, gapSeconds = gap, startsSet = startsSet };
        }

        private static bool IsValid(WaveSetPattern p)
        {
            return p != null && p.sequence != null && p.sequence.Length > 0;
        }

        private int PickPattern()
        {
            WaveSetPattern[] ps = _cfg.patterns;
            if (ps == null) return -1;
            float total = 0f;
            int lastValid = -1;
            for (int i = 0; i < ps.Length; i++)
            {
                if (!IsValid(ps[i])) continue;
                total += math.max(0f, ps[i].weight);
                lastValid = i;
            }
            if (lastValid < 0) return -1;
            if (total <= 0f) return lastValid;

            float pick = _rng.NextFloat() * total;
            float acc = 0f;
            for (int i = 0; i < ps.Length; i++)
            {
                if (!IsValid(ps[i])) continue;
                acc += math.max(0f, ps[i].weight);
                if (pick <= acc) return i;
            }
            return lastValid;
        }

        /// <summary>Uniform 0..1 from the same deterministic stream (used for per-wave variation).</summary>
        public float NextFloat()
        {
            return _rng.NextFloat();
        }
    }
}
