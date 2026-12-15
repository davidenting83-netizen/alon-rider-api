using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AlonRider.Rider
{
    /// <summary>
    /// Handles Part 5 underwater visual &amp; audio transitions:
    /// - Smooth URP Volume post-processing blend to deep underwater blue (ColorAdjustments, Vignette, ChromaticAberration, LensDistortion)
    /// - Pooled zero-GC bubble ParticleSystem
    /// - AudioLowPassFilter + optional AudioMixerSnapshot transitions, plus splash/underwater/gasp audio cues
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RecoveryUnderwaterFx : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RecoveryConfig config;
        [SerializeField] private Volume underwaterVolume;
        [SerializeField] private ParticleSystem bubbleParticles;
        [SerializeField] private AudioLowPassFilter lowPassFilter;
        [SerializeField] private AudioSource sfxSource;

        [Header("Optional Part 8 Audio Mixer Snapshots & Clips")]
        [SerializeField] private AudioMixerSnapshot aboveWaterSnapshot;
        [SerializeField] private AudioMixerSnapshot underwaterSnapshot;
        [SerializeField] private AudioClip splashClip;
        [SerializeField] private AudioClip gaspClip;
        [SerializeField] private AudioClip underwaterLoopClip;

        private float _weight;
        private float _targetWeight;
        private bool _wasUnderwater;
        private AudioClip _procSplash;
        private AudioClip _procGasp;
        private AudioSource _loopSource;

        public float UnderwaterWeight { get { return _weight; } }
        public event Action<float> OnUnderwaterWeightChanged;
        public event Action<Vector3, float> OnSplashTriggered;
        public event Action OnGaspTriggered;

        public void Bind(RecoveryConfig recoveryConfig, Volume volume, ParticleSystem bubbles, AudioLowPassFilter filter)
        {
            config = recoveryConfig;
            underwaterVolume = volume;
            bubbleParticles = bubbles;
            lowPassFilter = filter;
            EnsureSetup();
        }

        private void Awake()
        {
            EnsureSetup();
        }

        private void OnDestroy()
        {
            if (_procSplash != null) Destroy(_procSplash);
            if (_procGasp != null) Destroy(_procGasp);
        }

        private void EnsureSetup()
        {
            if (underwaterVolume != null)
                underwaterVolume.weight = 0f;

            if (lowPassFilter == null && Camera.main != null)
                lowPassFilter = Camera.main.GetComponent<AudioLowPassFilter>();

            if (sfxSource == null)
            {
                sfxSource = GetComponent<AudioSource>();
                if (sfxSource == null)
                {
                    sfxSource = gameObject.AddComponent<AudioSource>();
                    sfxSource.playOnAwake = false;
                    sfxSource.spatialBlend = 0f;
                    sfxSource.volume = 0.65f;
                }
            }

            if (bubbleParticles == null)
                bubbleParticles = BuildPooledBubbles();

            if (splashClip == null && _procSplash == null) _procSplash = BuildProceduralNoiseBurst(0.28f, 950f, true);
            if (gaspClip == null && _procGasp == null) _procGasp = BuildProceduralNoiseBurst(0.32f, 1650f, false);
        }

        private ParticleSystem BuildPooledBubbles()
        {
            var go = new GameObject("UnderwaterBubbles");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.085f);
            main.gravityModifier = -0.35f; // bubbles rise
            main.startColor = new Color(0.84f, 0.96f, 1f, 0.72f);

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (s != null)
                {
                    var m = new Material(s) { name = "AR_Bubbles_Runtime" };
                    m.SetColor("_BaseColor", new Color(0.85f, 0.97f, 1f, 0.75f));
                    renderer.sharedMaterial = m;
                }
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return ps;
        }

        public void SetUnderwaterTarget(float targetWeight)
        {
            _targetWeight = Mathf.Clamp01(targetWeight);
            bool nowSub = _targetWeight > 0.5f;
            if (nowSub != _wasUnderwater)
            {
                _wasUnderwater = nowSub;
                float snapTime = config != null ? config.audioSnapshotBlendTime : 0.28f;
                if (nowSub && underwaterSnapshot != null) underwaterSnapshot.TransitionTo(snapTime);
                else if (!nowSub && aboveWaterSnapshot != null) aboveWaterSnapshot.TransitionTo(snapTime);

                if (underwaterLoopClip != null)
                {
                    EnsureLoopSource();
                    if (nowSub) _loopSource.Play();
                    else _loopSource.Stop();
                }
            }
        }

        public void EmitBubbles(Vector3 worldPos, int count)
        {
            if (bubbleParticles == null || count <= 0) return;
            bubbleParticles.transform.position = worldPos;
            bubbleParticles.Emit(count);
        }

        public void TriggerSplash(Vector3 worldPos, float strength)
        {
            EmitBubbles(worldPos, Mathf.RoundToInt(Mathf.Lerp(4f, 14f, strength)));
            if (sfxSource != null && AudioListener.volume > 0.01f)
            {
                AudioClip c = splashClip != null ? splashClip : _procSplash;
                if (c != null) sfxSource.PlayOneShot(c, Mathf.Clamp01(0.35f + strength * 0.5f));
            }
            if (OnSplashTriggered != null) OnSplashTriggered(worldPos, strength);
        }

        public void TriggerGasp()
        {
            if (sfxSource != null && AudioListener.volume > 0.01f)
            {
                AudioClip c = gaspClip != null ? gaspClip : _procGasp;
                if (c != null) sfxSource.PlayOneShot(c, 0.75f);
            }
            if (OnGaspTriggered != null) OnGaspTriggered();
        }

        private void EnsureLoopSource()
        {
            if (_loopSource != null) return;
            _loopSource = gameObject.AddComponent<AudioSource>();
            _loopSource.playOnAwake = false;
            _loopSource.loop = true;
            _loopSource.clip = underwaterLoopClip;
            _loopSource.volume = 0.45f;
        }

        private void Update()
        {
            float rate = config != null ? config.underwaterFxBlendRate : 7.5f;
            float dt = Time.deltaTime;
            float next = dt > 0f ? _weight + (_targetWeight - _weight) * (1f - Mathf.Exp(-rate * dt)) : _targetWeight;
            if (Mathf.Abs(next - _weight) > 1e-4f || (_targetWeight == 0f && _weight > 0f && next < 0.002f))
            {
                _weight = next < 0.002f && _targetWeight <= 0f ? 0f : next;
                if (underwaterVolume != null) underwaterVolume.weight = _weight;

                if (lowPassFilter != null)
                {
                    float hi = config != null ? config.aboveWaterLowPassHz : 22000f;
                    float lo = config != null ? config.underwaterLowPassHz : 420f;
                    // Logarithmic frequency interpolation sounds smooth to human ears
                    lowPassFilter.cutoffFrequency = hi * Mathf.Pow(lo / Mathf.Max(20f, hi), _weight);
                }
                if (OnUnderwaterWeightChanged != null) OnUnderwaterWeightChanged(_weight);
            }
        }

        /// <summary>Generates a tiny filtered noise clip once in Awake when no custom clip is provided.</summary>
        private static AudioClip BuildProceduralNoiseBurst(float seconds, float centerHz, bool decay)
        {
            const int sr = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(seconds * sr));
            var data = new float[samples];
            uint rng = (uint)(seconds * 10000f) | 1u;
            float lp = 0f;
            float alpha = Mathf.Clamp01(2f * Mathf.PI * centerHz / sr);
            for (int i = 0; i < samples; i++)
            {
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float n = ((rng & 0xFFFF) / 32768f) - 1f;
                lp += (n - lp) * alpha;
                float t = (float)i / samples;
                float env = decay ? Mathf.Pow(1f - t, 1.8f) : Mathf.Sin(t * Mathf.PI) * (0.4f + 0.6f * t);
                data[i] = lp * env * 0.35f;
            }
            var clip = AudioClip.Create("AR_ProcSfx", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
