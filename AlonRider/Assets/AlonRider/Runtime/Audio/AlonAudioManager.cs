using UnityEngine;
using UnityEngine.Audio;
using AlonRider.Core;

namespace AlonRider.Audio
{
    public enum AudioEnvironmentState : byte
    {
        AboveWater = 0,
        Underwater = 1,
        Paused = 2
    }

    /// <summary>
    /// Part 8 master audio controller (mobile-safe, zero runtime GC allocations).
    /// Manages:
    /// - AudioMixer routing across Ocean / SFX / Ambience / UI / ChillMusic groups
    /// - AudioMixerSnapshot transitions (AboveWater / Underwater / Paused) + software fallback filter
    /// - Continuous wave roar scaling by wave size &amp; distance + barrel tube roar
    /// - Board carve/spray loop modulated by speed &amp; lean
    /// - Ambient coastal wind + intermittent distant seagulls
    /// - Chill mode relaxing island music crossfade
    /// - Pooled round-robin SFX voices for splashes, landings, tricks, paddles, leash pull, gasps, and UI
    /// </summary>
    [DefaultExecutionOrder(20)]
    [DisallowMultipleComponent]
    public sealed class AlonAudioManager : MonoBehaviour
    {
        private const int SfxPoolSize = 6;

        [Header("Configuration")]
        [SerializeField] private AudioConfig config;

        [Header("Optional Low-Pass Fallback (auto-found on Camera if empty)")]
        [SerializeField] private AudioLowPassFilter cameraLowPass;

        private ProceduralAudioBank _bank;
        private bool _ownsConfig;
        private bool _soundOn = true;
        private bool _musicEnabled = true;
        private bool _inChillMode;
        private AudioEnvironmentState _env = AudioEnvironmentState.AboveWater;

        // Continuous loop sources
        private AudioSource _oceanSmallSrc;
        private AudioSource _oceanLargeSrc;
        private AudioSource _carveSrc;
        private AudioSource _tubeSrc;
        private AudioSource _windSrc;
        private AudioSource _musicSrc;
        private AudioSource _uiSrc;
        private readonly AudioSource[] _sfxPool = new AudioSource[SfxPoolSize];
        private int _sfxCursor;

        // Smoothed runtime mix targets
        private float _targetSmallVol;
        private float _targetLargeVol;
        private float _targetOceanPitch = 1f;
        private float _targetCarveVol;
        private float _targetCarvePitch = 1f;
        private float _targetTubeVol;
        private float _musicWeight;
        private float _underwaterWeight;
        private float _gullTimer = 9f;
        private uint _rng = 0x13572468u;

        public AudioConfig Config { get { return config; } }
        public AudioMixerGroup SfxMixerGroup { get { return config != null ? config.sfxGroup : null; } }
        public AudioEnvironmentState EnvironmentState { get { return _env; } }

        public void BindConfig(AudioConfig audioConfig)
        {
            config = audioConfig;
            EnsureInitialized();
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<AudioConfig>();
                _ownsConfig = true;
            }
            if (_bank == null)
            {
                _bank = new ProceduralAudioBank();
                _bank.EnsureBuilt(config);
            }
            if (cameraLowPass == null && Camera.main != null)
                cameraLowPass = Camera.main.GetComponent<AudioLowPassFilter>();

            BuildSources();
            ApplyClipsAndGroups();
        }

        private void OnDestroy()
        {
            _bank?.Dispose();
            _bank = null;
            if (_ownsConfig && config != null) Destroy(config);
        }

        private void BuildSources()
        {
            if (_oceanSmallSrc != null) return;
            _oceanSmallSrc = CreateLoopSource("Audio_OceanSmall");
            _oceanLargeSrc = CreateLoopSource("Audio_OceanLarge");
            _carveSrc = CreateLoopSource("Audio_CarveSpray");
            _tubeSrc = CreateLoopSource("Audio_TubeBarrel");
            _windSrc = CreateLoopSource("Audio_CoastalWind");
            _musicSrc = CreateLoopSource("Audio_ChillMusic");
            _musicSrc.ignoreListenerPause = false;

            _uiSrc = CreateOneShotSource("Audio_UI");
            _uiSrc.ignoreListenerPause = true;

            for (int i = 0; i < SfxPoolSize; i++)
                _sfxPool[i] = CreateOneShotSource("Audio_SFX_" + i);
        }

        private AudioSource CreateLoopSource(string objName)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        private AudioSource CreateOneShotSource(string objName)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.volume = 1f;
            return src;
        }

        private void ApplyClipsAndGroups()
        {
            if (config == null || _bank == null) return;

            AssignLoop(_oceanSmallSrc, Clip(config.oceanRoarSmallLoop, _bank.OceanSmallLoop), config.oceanGroup);
            AssignLoop(_oceanLargeSrc, Clip(config.oceanRoarLargeLoop, _bank.OceanLargeLoop), config.oceanGroup);
            AssignLoop(_carveSrc, Clip(config.carveSprayLoop, _bank.CarveSprayLoop), config.sfxGroup);
            AssignLoop(_tubeSrc, Clip(config.tubeBarrelLoop, _bank.TubeLoop), config.oceanGroup);
            AssignLoop(_windSrc, Clip(config.windAmbienceLoop, _bank.WindLoop), config.ambienceGroup);
            AssignLoop(_musicSrc, Clip(config.chillMusicLoop, _bank.ChillMusicLoop), config.chillMusicGroup);

            if (_uiSrc != null) _uiSrc.outputAudioMixerGroup = config.uiGroup;
            for (int i = 0; i < SfxPoolSize; i++)
                if (_sfxPool[i] != null) _sfxPool[i].outputAudioMixerGroup = config.sfxGroup;

            // Ensure AudioSources start cleanly at zero volume and spin silently only when needed
            StartIfClip(_oceanSmallSrc);
            StartIfClip(_oceanLargeSrc);
            StartIfClip(_carveSrc);
            StartIfClip(_tubeSrc);
            StartIfClip(_windSrc);
        }

        private static void AssignLoop(AudioSource src, AudioClip clip, AudioMixerGroup group)
        {
            if (src == null) return;
            src.clip = clip;
            src.outputAudioMixerGroup = group;
        }

        private static void StartIfClip(AudioSource src)
        {
            if (src != null && src.clip != null && !src.isPlaying)
                src.Play();
        }

        private static AudioClip Clip(AudioClip custom, AudioClip fallback)
        {
            return custom != null ? custom : fallback;
        }

        // ------------------------------------------------------------------ Public Controls
        public void SetSoundEnabled(bool enabled)
        {
            _soundOn = enabled;
            AudioListener.volume = enabled ? 1f : 0f;
        }

        public void SetChillMusicState(bool inChillMode, bool musicSettingOn)
        {
            _inChillMode = inChillMode;
            _musicEnabled = musicSettingOn;
            if (_musicSrc != null && _musicSrc.clip != null && _inChillMode && _musicEnabled && !_musicSrc.isPlaying)
                _musicSrc.Play();
        }

        public void SetEnvironmentState(AudioEnvironmentState state)
        {
            if (_env == state) return;
            _env = state;
            if (config == null) return;

            float time = state == AudioEnvironmentState.Paused ? config.pauseBlendSeconds : config.underwaterBlendSeconds;
            AudioMixerSnapshot snap = config.aboveWaterSnapshot;
            if (state == AudioEnvironmentState.Underwater) snap = config.underwaterSnapshot;
            else if (state == AudioEnvironmentState.Paused) snap = config.pausedSnapshot;
            if (snap != null) snap.TransitionTo(time);
        }

        public void SetUnderwaterBlend(float weight01)
        {
            _underwaterWeight = Mathf.Clamp01(weight01);
        }

        /// <summary>Updates wave roar &amp; carve spray mix targets each frame (zero GC).</summary>
        public void UpdateRideMix(
            int waveSizeIndex,
            float waveAmplitude,
            float waveDistanceMeters,
            float speed,
            float absLean,
            float tubeDepth01,
            bool airborne,
            bool recovering)
        {
            if (config == null) return;

            WaveRoarMix roar = config.ComputeWaveRoarParams(waveSizeIndex, waveAmplitude, waveDistanceMeters, tubeDepth01);
            _targetSmallVol = roar.totalVolume * roar.smallWeight;
            _targetLargeVol = roar.totalVolume * roar.largeWeight;
            _targetOceanPitch = roar.pitch;
            _targetTubeVol = roar.tubeVolume;

            CarveSprayMix carve = config.ComputeCarveSprayParams(speed, absLean, airborne, recovering);
            _targetCarveVol = carve.volume;
            _targetCarvePitch = carve.pitch;
        }

        // ------------------------------------------------------------------ SFX Triggers
        public void PlaySplash(float strength01)
        {
            PlaySfx(Clip(config.splashClip, _bank.Splash), Mathf.Lerp(0.35f, 0.92f, Mathf.Clamp01(strength01)), RandRange(0.92f, 1.08f));
        }

        public void PlayLanding(bool clean, bool bigAir)
        {
            AudioClip c = clean ? Clip(config.landingCleanClip, _bank.LandingClean) : Clip(config.landingSketchyClip, _bank.LandingSketchy);
            PlaySfx(c, bigAir ? 0.85f : 0.62f, clean ? RandRange(0.95f, 1.06f) : 0.93f);
        }

        public void PlayTakeoff(bool bigAir)
        {
            PlaySfx(Clip(config.takeoffClip, _bank.Takeoff), bigAir ? 0.68f : 0.42f, bigAir ? 1.05f : 0.94f);
        }

        public void PlayTrickChime()
        {
            PlaySfx(Clip(config.trickChimeClip, _bank.TrickChime), 0.48f, RandRange(0.98f, 1.08f));
        }

        public void PlayPaddleStroke()
        {
            PlaySfx(Clip(config.paddleStrokeClip, _bank.PaddleStroke), 0.34f, RandRange(0.92f, 1.08f));
        }

        public void PlayLeashPull()
        {
            PlaySfx(Clip(config.leashPullClip, _bank.LeashPull), 0.44f, RandRange(0.95f, 1.08f));
        }

        public void PlayGasp()
        {
            PlaySfx(Clip(config.gaspClip, _bank.Gasp), 0.72f, 1.0f);
        }

        public void PlayUiClick()
        {
            PlayUi(Clip(config.uiClickClip, _bank.UiClick), 0.65f, RandRange(0.97f, 1.03f));
        }

        public void PlayGoalComplete()
        {
            PlayUi(Clip(config.goalCompleteClip, _bank.GoalComplete), 0.85f, 1.0f);
        }

        public void PlayNewBest()
        {
            PlayUi(Clip(config.newBestClip, _bank.NewBest), 0.90f, 1.0f);
        }

        public void PlayGameOver()
        {
            PlayUi(Clip(config.gameOverClip, _bank.GameOver), 0.78f, 1.0f);
        }

        public void PlayComboBank()
        {
            PlayUi(Clip(config.comboBankClip, _bank.ComboBank), 0.58f, 1.0f);
        }

        private void PlaySfx(AudioClip clip, float relVol, float pitch)
        {
            if (!_soundOn || clip == null || config == null) return;
            AudioSource src = _sfxPool[_sfxCursor];
            _sfxCursor = (_sfxCursor + 1) % SfxPoolSize;
            if (src == null) return;
            src.pitch = pitch;
            src.PlayOneShot(clip, Mathf.Clamp01(relVol * config.sfxMasterVolume));
        }

        private void PlayUi(AudioClip clip, float relVol, float pitch)
        {
            if (!_soundOn || clip == null || _uiSrc == null || config == null) return;
            _uiSrc.pitch = pitch;
            _uiSrc.PlayOneShot(clip, Mathf.Clamp01(relVol * config.uiVolume));
        }

        // ------------------------------------------------------------------ Frame Smoothing & Ambience
        private void Update()
        {
            if (config == null) return;
            float dt = Time.unscaledDeltaTime;
            float smooth = 1f - Mathf.Exp(-8f * dt);

            float gameplayMult = _env == AudioEnvironmentState.Paused ? config.pausedGameplayMultiplier : 1f;
            float subMult = Mathf.Lerp(1f, 0.42f, _underwaterWeight); // extra damping when no mixer is active
            float envGain = (_soundOn ? 1f : 0f) * gameplayMult * subMult;

            SmoothLoop(_oceanSmallSrc, _targetSmallVol * envGain, _targetOceanPitch, smooth);
            SmoothLoop(_oceanLargeSrc, _targetLargeVol * envGain, _targetOceanPitch, smooth);
            SmoothLoop(_carveSrc, _targetCarveVol * envGain, _targetCarvePitch, smooth);
            SmoothLoop(_tubeSrc, _targetTubeVol * envGain, 1.0f, smooth);
            SmoothLoop(_windSrc, config.windAmbienceVolume * envGain, 1.0f, smooth);

            // Chill mode music fade
            bool wantMusic = _soundOn && _inChillMode && _musicEnabled;
            _musicWeight = Mathf.MoveTowards(_musicWeight, wantMusic ? 1f : 0f, dt * 1.4f);
            if (_musicSrc != null)
            {
                float musicVol = _musicWeight * config.chillMusicVolume * (_env == AudioEnvironmentState.Paused ? 0.45f : 1f) * Mathf.Lerp(1f, 0.55f, _underwaterWeight);
                _musicSrc.volume = musicVol;
                if (musicVol <= 0.002f && !wantMusic && _musicSrc.isPlaying) _musicSrc.Pause();
                else if (wantMusic && _musicSrc.clip != null && !_musicSrc.isPlaying) _musicSrc.Play();
            }

            // Software low-pass fallback (complements AudioMixer Underwater snapshot cleanly)
            if (cameraLowPass != null && config.underwaterSnapshot == null)
            {
                float cutoff = 22000f * Mathf.Pow(440f / 22000f, _underwaterWeight);
                cameraLowPass.cutoffFrequency = cutoff;
            }

            // Distant coastal seagull calls above water
            if (_env == AudioEnvironmentState.AboveWater && _soundOn && _underwaterWeight < 0.25f)
            {
                _gullTimer -= dt;
                if (_gullTimer <= 0f)
                {
                    _gullTimer = RandRange(config.seagullIntervalRange.x, config.seagullIntervalRange.y);
                    PlaySfx(Clip(config.seagullClip, _bank.Seagull), config.seagullVolume, RandRange(0.92f, 1.10f));
                }
            }
        }

        private static void SmoothLoop(AudioSource src, float targetVol, float targetPitch, float k)
        {
            if (src == null) return;
            src.volume = Mathf.Lerp(src.volume, Mathf.Clamp01(targetVol), k);
            src.pitch = Mathf.Lerp(src.pitch, Mathf.Clamp(targetPitch, 0.6f, 1.5f), k);
        }

        private float Rand01()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return (_rng & 0xFFFFu) / 65536f;
        }

        private float RandRange(float min, float max)
        {
            return min + (max - min) * Rand01();
        }
    }
}
