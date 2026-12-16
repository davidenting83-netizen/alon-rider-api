using UnityEngine;

namespace AlonRider.Audio
{
    /// <summary>
    /// Generates balanced, zero-click procedural AudioClip placeholders once on demand
    /// when custom commercial recordings are not yet assigned in AudioConfig.
    /// Zero allocations during gameplay.
    /// </summary>
    internal sealed class ProceduralAudioBank
    {
        private const int SampleRate = 22050;

        public AudioClip OceanSmallLoop { get; private set; }
        public AudioClip OceanLargeLoop { get; private set; }
        public AudioClip CarveSprayLoop { get; private set; }
        public AudioClip TubeLoop { get; private set; }
        public AudioClip WindLoop { get; private set; }
        public AudioClip ChillMusicLoop { get; private set; }

        public AudioClip Seagull { get; private set; }
        public AudioClip Splash { get; private set; }
        public AudioClip LandingClean { get; private set; }
        public AudioClip LandingSketchy { get; private set; }
        public AudioClip Takeoff { get; private set; }
        public AudioClip TrickChime { get; private set; }
        public AudioClip PaddleStroke { get; private set; }
        public AudioClip LeashPull { get; private set; }
        public AudioClip Gasp { get; private set; }
        public AudioClip UiClick { get; private set; }
        public AudioClip GoalComplete { get; private set; }
        public AudioClip NewBest { get; private set; }
        public AudioClip GameOver { get; private set; }
        public AudioClip ComboBank { get; private set; }

        public void EnsureBuilt(AudioConfig cfg)
        {
            if (OceanSmallLoop == null && (cfg == null || cfg.oceanRoarSmallLoop == null))
                OceanSmallLoop = BuildOceanLoop("AR_OceanSmall", 3.5f, 620f, 0.25f, 0x10293847u);
            if (OceanLargeLoop == null && (cfg == null || cfg.oceanRoarLargeLoop == null))
                OceanLargeLoop = BuildOceanLoop("AR_OceanLarge", 4.0f, 290f, 0.36f, 0x771199AAu);
            if (CarveSprayLoop == null && (cfg == null || cfg.carveSprayLoop == null))
                CarveSprayLoop = BuildCarveLoop("AR_CarveSpray", 2.5f);
            if (TubeLoop == null && (cfg == null || cfg.tubeBarrelLoop == null))
                TubeLoop = BuildOceanLoop("AR_TubeBarrel", 3.0f, 440f, 0.40f, 0x55AA3311u);
            if (WindLoop == null && (cfg == null || cfg.windAmbienceLoop == null))
                WindLoop = BuildWindLoop("AR_CoastalWind", 4.0f);
            if (ChillMusicLoop == null && (cfg == null || cfg.chillMusicLoop == null))
                ChillMusicLoop = BuildChillIslandLoop("AR_ChillMusic");

            if (Seagull == null && (cfg == null || cfg.seagullClip == null))
                Seagull = BuildSeagull("AR_Seagull");
            if (Splash == null && (cfg == null || cfg.splashClip == null))
                Splash = BuildSplash("AR_Splash", 0.42f, 920f, 0x62819111u);
            if (LandingClean == null && (cfg == null || cfg.landingCleanClip == null))
                LandingClean = BuildSplash("AR_LandClean", 0.24f, 1150f, 0x33128899u);
            if (LandingSketchy == null && (cfg == null || cfg.landingSketchyClip == null))
                LandingSketchy = BuildSplash("AR_LandSketchy", 0.34f, 680f, 0x99881122u);
            if (Takeoff == null && (cfg == null || cfg.takeoffClip == null))
                Takeoff = BuildWhoosh("AR_Takeoff", 0.22f, 380f, 1280f);
            if (TrickChime == null && (cfg == null || cfg.trickChimeClip == null))
                TrickChime = BuildChime("AR_TrickChime", new float[] { 659.25f, 880f }, 0.20f);
            if (PaddleStroke == null && (cfg == null || cfg.paddleStrokeClip == null))
                PaddleStroke = BuildSplash("AR_Paddle", 0.18f, 760f, 0x45671239u);
            if (LeashPull == null && (cfg == null || cfg.leashPullClip == null))
                LeashPull = BuildSplash("AR_LeashPull", 0.16f, 520f, 0x71239845u);
            if (Gasp == null && (cfg == null || cfg.gaspClip == null))
                Gasp = BuildGasp("AR_Gasp", 0.34f);
            if (UiClick == null && (cfg == null || cfg.uiClickClip == null))
                UiClick = BuildUiClick("AR_UiClick");
            if (GoalComplete == null && (cfg == null || cfg.goalCompleteClip == null))
                GoalComplete = BuildChime("AR_GoalDone", new float[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.46f);
            if (NewBest == null && (cfg == null || cfg.newBestClip == null))
                NewBest = BuildChime("AR_NewBest", new float[] { 587.33f, 739.99f, 880f, 1174.66f }, 0.55f);
            if (GameOver == null && (cfg == null || cfg.gameOverClip == null))
                GameOver = BuildChime("AR_GameOver", new float[] { 392f, 329.63f, 261.63f }, 0.55f);
            if (ComboBank == null && (cfg == null || cfg.comboBankClip == null))
                ComboBank = BuildChime("AR_ComboBank", new float[] { 523.25f, 783.99f }, 0.24f);
        }

        public void Dispose()
        {
            DestroyClip(OceanSmallLoop); OceanSmallLoop = null;
            DestroyClip(OceanLargeLoop); OceanLargeLoop = null;
            DestroyClip(CarveSprayLoop); CarveSprayLoop = null;
            DestroyClip(TubeLoop); TubeLoop = null;
            DestroyClip(WindLoop); WindLoop = null;
            DestroyClip(ChillMusicLoop); ChillMusicLoop = null;
            DestroyClip(Seagull); Seagull = null;
            DestroyClip(Splash); Splash = null;
            DestroyClip(LandingClean); LandingClean = null;
            DestroyClip(LandingSketchy); LandingSketchy = null;
            DestroyClip(Takeoff); Takeoff = null;
            DestroyClip(TrickChime); TrickChime = null;
            DestroyClip(PaddleStroke); PaddleStroke = null;
            DestroyClip(LeashPull); LeashPull = null;
            DestroyClip(Gasp); Gasp = null;
            DestroyClip(UiClick); UiClick = null;
            DestroyClip(GoalComplete); GoalComplete = null;
            DestroyClip(NewBest); NewBest = null;
            DestroyClip(GameOver); GameOver = null;
            DestroyClip(ComboBank); ComboBank = null;
        }

        private static void DestroyClip(AudioClip c)
        {
            if (c == null) return;
            if (Application.isPlaying) Object.Destroy(c);
            else Object.DestroyImmediate(c);
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            c.SetData(data, 0);
            return c;
        }

        private static float NextNoise(ref uint rng)
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return ((rng & 0xFFFFu) / 32768f) - 1f;
        }

        private static void CrossfadeLoopSeam(float[] data, int seamSamples)
        {
            int n = data.Length;
            int half = Mathf.Min(seamSamples, n / 6);
            for (int i = 0; i < half; i++)
            {
                float t = (float)i / half;
                float a = data[i];
                float b = data[n - half + i];
                data[i] = Mathf.Lerp(b, a, t);
                data[n - half + i] = Mathf.Lerp(a, b, 1f - t);
            }
        }

        private static AudioClip BuildOceanLoop(string name, float seconds, float cutoffHz, float gain, uint seed)
        {
            int n = Mathf.RoundToInt(seconds * SampleRate);
            var data = new float[n];
            uint rng = seed;
            float lp1 = 0f, lp2 = 0f;
            float alpha = Mathf.Clamp01(2f * Mathf.PI * cutoffHz / SampleRate);
            float subAlpha = Mathf.Clamp01(2f * Mathf.PI * 110f / SampleRate);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / n;
                float swell = 0.72f + 0.28f * Mathf.Sin(u * Mathf.PI * 2f);
                float noise = NextNoise(ref rng);
                lp1 += (noise - lp1) * alpha;
                lp2 += (noise - lp2) * subAlpha;
                float body = lp1 * 0.58f + lp2 * 0.65f + Mathf.Sin(t * 2f * Mathf.PI * 46f) * 0.04f;
                data[i] = Mathf.Clamp(body * swell * gain, -0.9f, 0.9f);
            }
            CrossfadeLoopSeam(data, SampleRate / 4);
            return MakeClip(name, data);
        }

        private static AudioClip BuildCarveLoop(string name, float seconds)
        {
            int n = Mathf.RoundToInt(seconds * SampleRate);
            var data = new float[n];
            uint rng = 0xCA77E5A1u;
            float lp = 0f, prev = 0f;
            float alpha = Mathf.Clamp01(2f * Mathf.PI * 2600f / SampleRate);
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float noise = NextNoise(ref rng);
                lp += (noise - lp) * alpha;
                float bp = lp - prev * 0.72f;
                prev = lp;
                float shimmer = 0.86f + 0.14f * Mathf.Sin(u * Mathf.PI * 6f);
                data[i] = Mathf.Clamp(bp * shimmer * 0.42f, -0.85f, 0.85f);
            }
            CrossfadeLoopSeam(data, SampleRate / 5);
            return MakeClip(name, data);
        }

        private static AudioClip BuildWindLoop(string name, float seconds)
        {
            int n = Mathf.RoundToInt(seconds * SampleRate);
            var data = new float[n];
            uint rng = 0xBEEF4421u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float cutoff = Mathf.Lerp(320f, 680f, 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f));
                float alpha = Mathf.Clamp01(2f * Mathf.PI * cutoff / SampleRate);
                float noise = NextNoise(ref rng);
                lp += (noise - lp) * alpha;
                data[i] = Mathf.Clamp(lp * 0.24f, -0.6f, 0.6f);
            }
            CrossfadeLoopSeam(data, SampleRate / 4);
            return MakeClip(name, data);
        }

        /// <summary>Warm acoustic tropical C-major pentatonic island groove (seamless 4-bar loop @ 84 BPM).</summary>
        private static AudioClip BuildChillIslandLoop(string name)
        {
            float beatSec = 60f / 84f;
            float totalSec = beatSec * 16f; // 4 bars of 4/4 (~11.43s)
            int n = Mathf.RoundToInt(totalSec * SampleRate);
            var data = new float[n];

            // Chord roots: Cmaj7 -> Fmaj7 -> Am7 -> G6
            float[] roots = { 130.81f, 174.61f, 220.00f, 196.00f };
            float[] thirds = { 329.63f, 440.00f, 261.63f, 246.94f };
            float[] fifths = { 392.00f, 261.63f, 329.63f, 293.66f };
            float[] melody = { 523.25f, 659.25f, 587.33f, 523.25f, 659.25f, 783.99f, 659.25f, 587.33f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                int bar = Mathf.Clamp((int)(t / (beatSec * 4f)), 0, 3);
                float barT = t - bar * (beatSec * 4f);
                float barEnv = Mathf.Sin(Mathf.Clamp01(barT / (beatSec * 4f)) * Mathf.PI);

                // Warm pad chords
                float pad = (Mathf.Sin(2f * Mathf.PI * roots[bar] * t) * 0.35f
                           + Mathf.Sin(2f * Mathf.PI * thirds[bar] * t) * 0.20f
                           + Mathf.Sin(2f * Mathf.PI * fifths[bar] * t) * 0.20f) * (0.35f + 0.65f * barEnv);

                // Gentle plucked marimba/ukulele melody every 2 beats
                int step = Mathf.FloorToInt(t / (beatSec * 2f));
                float stepT = t - step * (beatSec * 2f);
                float noteFreq = melody[step % melody.Length];
                float pluckEnv = Mathf.Exp(-stepT * 5.2f) * Mathf.Clamp01(stepT * 80f);
                float pluck = (Mathf.Sin(2f * Mathf.PI * noteFreq * stepT)
                             + Mathf.Sin(4f * Mathf.PI * noteFreq * stepT) * 0.22f) * pluckEnv * 0.28f;

                data[i] = Mathf.Clamp((pad * 0.22f + pluck) * 0.55f, -0.7f, 0.7f);
            }
            CrossfadeLoopSeam(data, SampleRate / 6);
            return MakeClip(name, data);
        }

        private static AudioClip BuildSeagull(string name)
        {
            const float sec = 0.68f;
            int n = Mathf.RoundToInt(sec * SampleRate);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float call1 = t < 0.26f ? Mathf.Sin((t / 0.26f) * Mathf.PI) : 0f;
                float call2 = t > 0.34f ? Mathf.Sin(((t - 0.34f) / 0.34f) * Mathf.PI) : 0f;
                float f = t < 0.30f ? Mathf.Lerp(1750f, 1280f, t / 0.26f) : Mathf.Lerp(1820f, 1180f, (t - 0.34f) / 0.34f);
                phase += 2f * Mathf.PI * f / SampleRate;
                float cry = (Mathf.Sin(phase) + Mathf.Sin(phase * 2f) * 0.25f) * (call1 + call2 * 0.8f);
                data[i] = cry * 0.22f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip BuildSplash(string name, float seconds, float cutoffHz, uint seed)
        {
            int n = Mathf.RoundToInt(seconds * SampleRate);
            var data = new float[n];
            uint rng = seed;
            float lp = 0f;
            float alpha = Mathf.Clamp01(2f * Mathf.PI * cutoffHz / SampleRate);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / n;
                float noise = NextNoise(ref rng);
                lp += (noise - lp) * alpha;
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 55f, Mathf.Clamp01(t * 10f)) * t) * Mathf.Exp(-t * 18f);
                float env = Mathf.Clamp01(u * 25f) * Mathf.Exp(-u * 4.2f);
                data[i] = Mathf.Clamp((lp * 0.55f + thump * 0.45f) * env, -0.9f, 0.9f);
            }
            return MakeClip(name, data);
        }

        private static AudioClip BuildWhoosh(string name, float seconds, float f0, float f1)
        {
            int n = Mathf.RoundToInt(seconds * SampleRate);
            var data = new float[n];
            uint rng = 0x51A79911u;
            float lp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float noise = NextNoise(ref rng);
                float freq = Mathf.Lerp(f0, f1, u);
                float alpha = Mathf.Clamp01(2f * Mathf.PI * freq / SampleRate);
                lp += (noise - lp) * alpha;
                float hp = lp - prev * 0.55f;
                prev = lp;
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = hp * env * 0.42f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip BuildGasp(string name, float seconds)
        {
            int n = Mathf.RoundToInt(seconds * SampleRate);
            var data = new float[n];
            uint rng = 0x6A590011u;
            float lp = 0f;
            float alpha = Mathf.Clamp01(2f * Mathf.PI * 1650f / SampleRate);
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float noise = NextNoise(ref rng);
                lp += (noise - lp) * alpha;
                float env = Mathf.Sin(u * Mathf.PI) * (0.35f + 0.65f * u);
                data[i] = lp * env * 0.36f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip BuildUiClick(string name)
        {
            const float sec = 0.065f;
            int n = Mathf.RoundToInt(sec * SampleRate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 58f) * Mathf.Clamp01(t * 450f);
                float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(620f, 980f, Mathf.Clamp01(t * 25f)) * t);
                data[i] = tone * env * 0.34f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip BuildChime(string name, float[] notes, float totalSec)
        {
            int n = Mathf.RoundToInt(totalSec * SampleRate);
            var data = new float[n];
            float step = totalSec / Mathf.Max(1, notes.Length);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float sum = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    float start = k * step * 0.72f;
                    if (t < start) continue;
                    float nt = t - start;
                    float env = Mathf.Exp(-nt * 10f) * Mathf.Clamp01(nt * 120f);
                    sum += (Mathf.Sin(2f * Mathf.PI * notes[k] * nt) + Mathf.Sin(4f * Mathf.PI * notes[k] * nt) * 0.18f) * env;
                }
                data[i] = Mathf.Clamp(sum * 0.24f, -0.85f, 0.85f);
            }
            return MakeClip(name, data);
        }
    }
}
