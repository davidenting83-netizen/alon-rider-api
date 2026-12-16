using System;
using UnityEngine;
using AlonRider.Core;

namespace AlonRider.Rider
{
    [Serializable]
    public struct VfxTierBudget
    {
        public float rateScale;
        public float capScale;
        public bool enableLipMist;
        public bool enableDragHandSpray;
        public bool enableTubeSpray;
        public bool enableRailSpray;
    }

    /// <summary>
    /// Part 8 VFX tuning & quality-tier particle budgets.
    /// Zero allocations; all pooled ParticleSystem capacities & emission rates scale automatically with QualityTier.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Rider/VFX Config", fileName = "VfxConfig")]
    public sealed class VfxConfig : ScriptableObject
    {
        [Header("Quality Tier Multipliers")]
        [Range(0.15f, 1f)] public float lowRateScale = 0.35f;
        [Range(0.15f, 1f)] public float lowCapScale = 0.35f;
        [Range(0.30f, 1f)] public float mediumRateScale = 0.70f;
        [Range(0.30f, 1f)] public float mediumCapScale = 0.70f;
        [Range(0.50f, 1.5f)] public float highRateScale = 1.00f;
        [Range(0.50f, 1.5f)] public float highCapScale = 1.00f;

        [Header("Pool Capacities (at High Tier = 1.0)")]
        [Range(16, 256)] public int tailSprayCap = 128;
        [Range(16, 256)] public int railSprayCap = 96;
        [Range(16, 256)] public int wakeTrailCap = 96;
        [Range(16, 256)] public int lipMistCap = 96;
        [Range(16, 256)] public int splashBurstCap = 120;
        [Range(16, 256)] public int tubeSprayCap = 80;
        [Range(16, 128)] public int dragHandCap = 48;
        [Range(16, 160)] public int bubbleCap = 72;

        [Header("Continuous Emission Tuning")]
        [Tooltip("Maximum rail carve spray particles/sec at full lean & top speed.")]
        public float railSprayMaxRate = 78f;
        [Tooltip("Minimum speed (m/s) before continuous rail spray and wake appear.")]
        public float minSpraySpeed = 2.6f;
        [Tooltip("Minimum absolute lean (0..1) before side rail carve spray activates.")]
        public float railLeanThreshold = 0.22f;
        [Tooltip("Wake foam trail particles/sec at cruising speed.")]
        public float wakeTrailRate = 34f;
        [Tooltip("Breaking wave lip mist particles/sec when peel is active.")]
        public float waveLipMistRate = 42f;
        [Tooltip("Barrel / tube spray particles/sec at full tube depth.")]
        public float tubeSprayRate = 58f;
        [Tooltip("Trailing hand water-drag spray particles/sec inside tube.")]
        public float dragHandSprayRate = 36f;

        [Header("Burst Multipliers")]
        [Range(0.4f, 2f)] public float takeoffBurstScale = 1.0f;
        [Range(0.4f, 2f)] public float landingBurstScale = 1.15f;
        [Range(0.5f, 2.5f)] public float wipeoutBurstScale = 1.35f;
        [Range(0.5f, 2.5f)] public float diskarsyaBurstMult = 1.55f;

        [Header("Spray Colors")]
        public Color sprayTint = new Color(0.95f, 0.99f, 1.00f, 0.85f);
        public Color foamWakeTint = new Color(0.92f, 0.97f, 1.00f, 0.72f);
        public Color lipMistTint = new Color(0.94f, 0.99f, 1.00f, 0.62f);
        public Color bubbleTint = new Color(0.84f, 0.96f, 1.00f, 0.76f);

        public VfxTierBudget ComputeTierBudget(QualityTier tier)
        {
            VfxTierBudget b = default;
            switch (tier)
            {
                case QualityTier.Low:
                    b.rateScale = Mathf.Clamp(lowRateScale, 0.1f, 1f);
                    b.capScale = Mathf.Clamp(lowCapScale, 0.1f, 1f);
                    b.enableLipMist = false;
                    b.enableDragHandSpray = false;
                    b.enableTubeSpray = true;
                    b.enableRailSpray = true;
                    break;
                case QualityTier.High:
                    b.rateScale = Mathf.Clamp(highRateScale, 0.5f, 1.5f);
                    b.capScale = Mathf.Clamp(highCapScale, 0.5f, 1.5f);
                    b.enableLipMist = true;
                    b.enableDragHandSpray = true;
                    b.enableTubeSpray = true;
                    b.enableRailSpray = true;
                    break;
                default:
                    b.rateScale = Mathf.Clamp(mediumRateScale, 0.2f, 1f);
                    b.capScale = Mathf.Clamp(mediumCapScale, 0.2f, 1f);
                    b.enableLipMist = true;
                    b.enableDragHandSpray = true;
                    b.enableTubeSpray = true;
                    b.enableRailSpray = true;
                    break;
            }
            return b;
        }

        public int ScaleCap(int baseCap, QualityTier tier)
        {
            VfxTierBudget b = ComputeTierBudget(tier);
            return Mathf.Clamp(Mathf.RoundToInt(baseCap * b.capScale), 8, 512);
        }

        private void OnValidate()
        {
            lowRateScale = Mathf.Clamp(lowRateScale, 0.15f, 1f);
            lowCapScale = Mathf.Clamp(lowCapScale, 0.15f, 1f);
            mediumRateScale = Mathf.Clamp(mediumRateScale, 0.25f, 1f);
            mediumCapScale = Mathf.Clamp(mediumCapScale, 0.25f, 1f);
            highRateScale = Mathf.Clamp(highRateScale, 0.5f, 1.5f);
            highCapScale = Mathf.Clamp(highCapScale, 0.5f, 1.5f);
        }
    }
}
