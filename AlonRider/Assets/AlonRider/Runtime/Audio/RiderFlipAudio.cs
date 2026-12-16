using UnityEngine;

namespace AlonRider.Audio
{
    /// <summary>
    /// Part 6 backflip audio cues: whoosh on launch / speed-up, clean water slap,
    /// sketchy scrape, violent Diskarsya slam splash, and red "Mababa pa!" tap feedback.
    /// Ships with zero-GC procedural AudioClips generated once in Awake and supports custom Part 8 AudioClip overrides.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RiderFlipAudio : MonoBehaviour
    {
        [Header("Optional Custom Clips (Procedural fallback used when empty)")]
        [SerializeField] private AudioClip whooshClip;
        [SerializeField] private AudioClip cleanSlapClip;
        [SerializeField] private AudioClip sketchyScrapeClip;
        [SerializeField] private AudioClip diskarsyaCrashClip;
        [SerializeField] private AudioClip deniedClip;

        [Header("Mixer / Volumes")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.85f;
        [SerializeField] private AudioSource oneShotSource;

        private AudioClip _procWhoosh;
        private AudioClip _procSlap;
        private AudioClip _procSketchy;
        private AudioClip _procCrash;
        private AudioClip _procDenied;

        private void Awake()
        {
            if (oneShotSource == null)
            {
                oneShotSource = GetComponent<AudioSource>();
                if (oneShotSource == null)
                {
                    oneShotSource = gameObject.AddComponent<AudioSource>();
                    oneShotSource.playOnAwake = false;
                    oneShotSource.spatialBlend = 0f;
                }
            }

            if (whooshClip == null) _procWhoosh = BuildWhoosh(0.42f);
            if (cleanSlapClip == null) _procSlap = BuildSlap(0.26f);
            if (sketchyScrapeClip == null) _procSketchy = BuildSketchy(0.32f);
            if (diskarsyaCrashClip == null) _procCrash = BuildCrash(0.55f);
            if (deniedClip == null) _procDenied = BuildDenied(0.14f);
        }

        private void Start()
        {
#if UNITY_6000_0_OR_NEWER
            AlonAudioManager mgr = FindFirstObjectByType<AlonAudioManager>();
#else
            AlonAudioManager mgr = FindObjectOfType<AlonAudioManager>();
#endif
            if (mgr != null && mgr.SfxMixerGroup != null)
                AttachMixerGroup(mgr.SfxMixerGroup);
        }

        public void AttachMixerGroup(UnityEngine.Audio.AudioMixerGroup sfxGroup)
        {
            if (oneShotSource != null && sfxGroup != null)
                oneShotSource.outputAudioMixerGroup = sfxGroup;
        }

        private void OnDestroy()
        {
            if (_procWhoosh != null) Destroy(_procWhoosh);
            if (_procSlap != null) Destroy(_procSlap);
            if (_procSketchy != null) Destroy(_procSketchy);
            if (_procCrash != null) Destroy(_procCrash);
            if (_procDenied != null) Destroy(_procDenied);
        }

        public void PlayWhoosh(float rateMultiplier = 1f)
        {
            Play(whooshClip != null ? whooshClip : _procWhoosh, 0.72f, Mathf.Clamp(0.92f + (rateMultiplier - 1f) * 0.35f, 0.85f, 1.45f));
        }

        public void PlayCleanSlap()
        {
            Play(cleanSlapClip != null ? cleanSlapClip : _procSlap, 0.88f, 1.0f);
        }

        public void PlaySketchyScrape()
        {
            Play(sketchyScrapeClip != null ? sketchyScrapeClip : _procSketchy, 0.82f, 0.96f);
        }

        public void PlayDiskarsyaCrash()
        {
            Play(diskarsyaCrashClip != null ? diskarsyaCrashClip : _procCrash, 1.0f, 0.92f);
        }

        public void PlayDenied()
        {
            Play(deniedClip != null ? deniedClip : _procDenied, 0.55f, 1.0f);
        }

        private void Play(AudioClip clip, float relVol, float pitch)
        {
            if (clip == null || oneShotSource == null || AudioListener.volume <= 0.01f) return;
            oneShotSource.pitch = pitch;
            oneShotSource.PlayOneShot(clip, Mathf.Clamp01(masterVolume * relVol));
        }

        // ---- Procedural fallback sound synthesis (run once in Awake, zero runtime GC)
        private static AudioClip BuildWhoosh(float seconds)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(seconds * sr);
            var data = new float[n];
            uint rng = 0x51A7F00Du;
            float lp = 0f;
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                float freq = Mathf.Lerp(260f, 1400f, Mathf.Sin(u * Mathf.PI));
                float a = Mathf.Clamp01(2f * Mathf.PI * freq / sr);
                lp += (noise - lp) * a;
                float hp = lp - prev * 0.65f;
                prev = lp;
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = hp * env * env * 0.45f;
            }
            var c = AudioClip.Create("AR_FlipWhoosh", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildSlap(float seconds)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(seconds * sr);
            var data = new float[n];
            uint rng = 0x8923AB11u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                lp += (noise - lp) * 0.28f;
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 65f, Mathf.Clamp01(t * 14f)) * t) * Mathf.Exp(-t * 28f);
                float crisp = lp * Mathf.Exp(-t * 18f);
                data[i] = Mathf.Clamp((thump * 0.55f + crisp * 0.45f) * (1f - u * 0.4f), -0.95f, 0.95f);
            }
            var c = AudioClip.Create("AR_FlipCleanSlap", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildSketchy(float seconds)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(seconds * sr);
            var data = new float[n];
            uint rng = 0x4412CAFEu;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                lp += (noise - lp) * 0.16f;
                float wobble = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 24f * t);
                data[i] = lp * wobble * Mathf.Exp(-t * 8f) * 0.52f;
            }
            var c = AudioClip.Create("AR_FlipSketchy", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildCrash(float seconds)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(seconds * sr);
            var data = new float[n];
            uint rng = 0xD15CA45Au;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                lp += (noise - lp) * 0.22f;
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 38f, Mathf.Clamp01(t * 7f)) * t) * Mathf.Exp(-t * 7f);
                float splash = lp * Mathf.Exp(-t * 4.5f);
                data[i] = Mathf.Clamp(sub * 0.65f + splash * 0.58f, -0.95f, 0.95f);
            }
            var c = AudioClip.Create("AR_DiskarsyaCrash", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildDenied(float seconds)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(seconds * sr);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 26f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 165f * t) * env * 0.35f;
            }
            var c = AudioClip.Create("AR_FlipDenied", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
