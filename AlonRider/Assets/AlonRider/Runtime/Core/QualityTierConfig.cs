using System;
using UnityEngine;

namespace AlonRider.Core
{
    public enum QualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    public enum WaterShaderLevel
    {
        Low = 0,     // AlonRider/Ocean Low
        Medium = 1,  // AlonRider/Ocean with AR_LITE_DETAIL
        Full = 2     // AlonRider/Ocean
    }

    /// <summary>
    /// Per-tier tunables that are NOT part of the URP asset (URP assets carry MSAA, HDR,
    /// render scale and shadows). One asset holds all three tiers. Quality level index in
    /// ProjectSettings == (int)QualityTier.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Core/Quality Tier Config", fileName = "QualityTierConfig")]
    public sealed class QualityTierConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Label shown in debug UI.")]
            public string name = "Medium";

            [Tooltip("Number of quads per side of the ocean mesh. Vertex count = (N+1)^2 and must stay <= 65535 (N <= 254).")]
            [Range(32, 254)] public int oceanGridResolution = 170;

            [Tooltip("Metres covered by the dense inner part of the ocean mesh (prototype: 26).")]
            public float oceanInnerExtent = 24f;

            [Tooltip("Extra metres added by the cubic outer stretch (prototype: 374). Total reach = inner + outer.")]
            public float oceanOuterExtent = 316f;

            [Tooltip("Which water shader/detail level to use.")]
            public WaterShaderLevel waterShader = WaterShaderLevel.Medium;

            [Tooltip("Baked noise texture size (power of two). 128 is enough for Low.")]
            public int noiseTextureSize = 256;

            [Tooltip("Application.targetFrameRate for this tier.")]
            public int targetFrameRate = 60;
        }

        public Entry low = new Entry
        {
            name = "Low", oceanGridResolution = 120, oceanInnerExtent = 18f, oceanOuterExtent = 222f,
            waterShader = WaterShaderLevel.Low, noiseTextureSize = 128, targetFrameRate = 30
        };

        public Entry medium = new Entry
        {
            name = "Medium", oceanGridResolution = 170, oceanInnerExtent = 24f, oceanOuterExtent = 316f,
            waterShader = WaterShaderLevel.Medium, noiseTextureSize = 256, targetFrameRate = 60
        };

        public Entry high = new Entry
        {
            name = "High", oceanGridResolution = 240, oceanInnerExtent = 26f, oceanOuterExtent = 374f,
            waterShader = WaterShaderLevel.Full, noiseTextureSize = 256, targetFrameRate = 60
        };

        [Header("Automatic tier detection (first launch)")]
        [Tooltip("Device RAM (MB) at or above which High may be chosen (also needs the CPU core minimum).")]
        public int highMinMemoryMb = 5500;
        [Tooltip("CPU cores needed for High.")]
        public int highMinCpuCores = 8;
        [Tooltip("Device RAM (MB) at or above which Medium is chosen.")]
        public int mediumMinMemoryMb = 3500;
        [Tooltip("CPU cores needed for Medium.")]
        public int mediumMinCpuCores = 6;

        public Entry Get(QualityTier tier)
        {
            switch (tier)
            {
                case QualityTier.Low: return low;
                case QualityTier.High: return high;
                default: return medium;
            }
        }

        public QualityTier AutoDetect()
        {
            int ram = SystemInfo.systemMemorySize;
            int cores = SystemInfo.processorCount;
            if (ram >= highMinMemoryMb && cores >= highMinCpuCores) return QualityTier.High;
            if (ram >= mediumMinMemoryMb && cores >= mediumMinCpuCores) return QualityTier.Medium;
            return QualityTier.Low;
        }

        private void OnValidate()
        {
            Clamp(low); Clamp(medium); Clamp(high);
        }

        private static void Clamp(Entry e)
        {
            if (e == null) return;
            e.oceanGridResolution = Mathf.Clamp(e.oceanGridResolution, 32, 254);
            e.noiseTextureSize = Mathf.ClosestPowerOfTwo(Mathf.Clamp(e.noiseTextureSize, 64, 1024));
            e.targetFrameRate = Mathf.Clamp(e.targetFrameRate, 24, 120);
        }
    }
}
