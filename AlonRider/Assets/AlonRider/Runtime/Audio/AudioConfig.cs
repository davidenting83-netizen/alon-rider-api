using System;
using UnityEngine;
using UnityEngine.Audio;

namespace AlonRider.Audio
{
    [Serializable]
    public struct WaveRoarMix
    {
        public float totalVolume;
        public float smallWeight;
        public float largeWeight;
        public float pitch;
        public float tubeVolume;
    }

    [Serializable]
    public struct CarveSprayMix
    {
        public float volume;
        public float pitch;
    }

    /// <summary>
    /// Part 8 centralized audio configuration: AudioMixer routing, 3 AudioMixerSnapshots
    /// (AboveWater, Underwater, Paused), phone-speaker/headphone-balanced mix levels,
    /// optional commercial AudioClip overrides (procedural fallbacks play whenever empty),
    /// and wave/carve modulation math.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Audio/Audio Config", fileName = "AudioConfig")]
    public sealed class AudioConfig : ScriptableObject
    {
        [Header("AudioMixer & Snapshots")]
        public AudioMixer mixer;
        public AudioMixerGroup masterGroup;
        public AudioMixerGroup oceanGroup;
        public AudioMixerGroup sfxGroup;
        public AudioMixerGroup ambienceGroup;
        public AudioMixerGroup uiGroup;
        public AudioMixerGroup chillMusicGroup;

        [Space]
        public AudioMixerSnapshot aboveWaterSnapshot;
        public AudioMixerSnapshot underwaterSnapshot;
        public AudioMixerSnapshot pausedSnapshot;
        [Range(0.05f, 1.0f)] public float underwaterBlendSeconds = 0.26f;
        [Range(0.05f, 0.8f)] public float pauseBlendSeconds = 0.16f;

        [Header("Balanced Mobile Mix Levels (0..1)")]
        [Range(0f, 1f)] public float oceanBaseVolume = 0.24f;
        [Range(0f, 1f)] public float oceanPeakRoarVolume = 0.68f;
        [Range(0f, 1f)] public float carveSprayVolume = 0.56f;
        [Range(0f, 1f)] public float tubeRoarVolume = 0.62f;
        [Range(0f, 1f)] public float windAmbienceVolume = 0.22f;
        [Range(0f, 1f)] public float seagullVolume = 0.28f;
        [Range(0f, 1f)] public float sfxMasterVolume = 0.82f;
        [Range(0f, 1f)] public float uiVolume = 0.64f;
        [Range(0f, 1f)] public float chillMusicVolume = 0.34f;
        [Range(0.05f, 1f)] public float pausedGameplayMultiplier = 0.25f;

        [Header("Dynamic Modulation Tuning")]
        [Tooltip("Distance (m) at which breaking wave roar fades back to base ocean bed.")]
        public float waveRoarHearDistance = 42f;
        [Tooltip("Minimum speed (m/s) for board carve spray loop.")]
        public float carveMinSpeed = 2.2f;
        [Tooltip("Speed (m/s) for full carve spray loudness.")]
        public float carveMaxSpeed = 13.5f;
        [Tooltip("Seconds between distant ambient seagull calls.")]
        public Vector2 seagullIntervalRange = new Vector2(11f, 24f);

        [Header("Custom Loop Clips (Optional — procedural placeholders used when null)")]
        public AudioClip oceanRoarSmallLoop;
        public AudioClip oceanRoarLargeLoop;
        public AudioClip carveSprayLoop;
        public AudioClip tubeBarrelLoop;
        public AudioClip windAmbienceLoop;
        public AudioClip chillMusicLoop;

        [Header("Custom One-Shot SFX Clips (Optional — procedural placeholders used when null)")]
        public AudioClip seagullClip;
        public AudioClip splashClip;
        public AudioClip landingCleanClip;
        public AudioClip landingSketchyClip;
        public AudioClip takeoffClip;
        public AudioClip trickChimeClip;
        public AudioClip paddleStrokeClip;
        public AudioClip leashPullClip;
        public AudioClip gaspClip;
        public AudioClip uiClickClip;
        public AudioClip goalCompleteClip;
        public AudioClip newBestClip;
        public AudioClip gameOverClip;
        public AudioClip comboBankClip;

        /// <summary>
        /// Pure mix math for wave roar loudness, size crossfade (small vs deep large), pitch, and barrel tube volume.
        /// WaveSizeIndex: 0 = Small, 1 = Medium, 2 = Large.
        /// </summary>
        public WaveRoarMix ComputeWaveRoarParams(int waveSizeIndex, float waveAmplitude, float distanceMeters, float tubeDepth01)
        {
            WaveRoarMix mix = default;
            float sizeNorm = Mathf.Clamp01(waveSizeIndex * 0.5f);
            float distProx = 1f - Mathf.Clamp01(Mathf.Abs(distanceMeters) / Mathf.Max(4f, waveRoarHearDistance));
            float crestEnergy = distProx * Mathf.Clamp01(waveAmplitude);
            float sizeBoost = Mathf.Lerp(0.55f, 1.0f, sizeNorm);

            mix.totalVolume = Mathf.Clamp01(Mathf.Lerp(oceanBaseVolume, oceanPeakRoarVolume, crestEnergy * sizeBoost));
            mix.largeWeight = sizeNorm;
            mix.smallWeight = 1f - sizeNorm * 0.65f;
            mix.pitch = Mathf.Lerp(1.06f, 0.84f, sizeNorm) + crestEnergy * 0.05f;
            mix.tubeVolume = Mathf.Clamp01(tubeDepth01) * tubeRoarVolume;
            return mix;
        }

        /// <summary>
        /// Pure mix math for continuous board carve/spray loop driven by speed and rail lean.
        /// </summary>
        public CarveSprayMix ComputeCarveSprayParams(float speed, float absLean, bool airborne, bool recovering)
        {
            CarveSprayMix mix = default;
            if (airborne || recovering)
            {
                mix.volume = 0f;
                mix.pitch = 1f;
                return mix;
            }
            float spd01 = Mathf.Clamp01((speed - carveMinSpeed) / Mathf.Max(0.5f, carveMaxSpeed - carveMinSpeed));
            float carve01 = Mathf.Clamp01(absLean);
            float intensity = spd01 * (0.28f + 0.72f * carve01);
            mix.volume = Mathf.Clamp01(intensity * carveSprayVolume);
            mix.pitch = Mathf.Lerp(0.82f, 1.24f, 0.55f * spd01 + 0.45f * carve01);
            return mix;
        }

        private void OnValidate()
        {
            waveRoarHearDistance = Mathf.Max(5f, waveRoarHearDistance);
            carveMaxSpeed = Mathf.Max(carveMinSpeed + 1f, carveMaxSpeed);
            seagullIntervalRange.x = Mathf.Max(3f, seagullIntervalRange.x);
            seagullIntervalRange.y = Mathf.Max(seagullIntervalRange.x + 1f, seagullIntervalRange.y);
        }
    }
}
