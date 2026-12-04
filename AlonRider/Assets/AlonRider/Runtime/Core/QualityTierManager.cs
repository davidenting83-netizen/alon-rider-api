using System;
using UnityEngine;

namespace AlonRider.Core
{
    /// <summary>
    /// Picks the quality tier once at boot (saved choice > forced tier > auto-detect),
    /// switches the Unity quality level (which swaps the URP asset) and exposes
    /// <see cref="Current"/> to systems that scale themselves (ocean mesh, shaders...).
    /// Put one instance in the first scene. Survives scene loads.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class QualityTierManager : MonoBehaviour
    {
        private const string PrefKey = "ar_quality_tier";

        [SerializeField, Tooltip("Per-tier tunables.")]
        private QualityTierConfig config;

        [SerializeField, Tooltip("Ignore the saved choice and auto-detect, and use the tier below. For testing in the Editor.")]
        private bool forceTier;

        [SerializeField, Tooltip("Tier used when 'Force Tier' is ticked.")]
        private QualityTier forcedTier = QualityTier.Medium;

        public static QualityTier Current { get; private set; } = QualityTier.Medium;
        public static QualityTierConfig Config { get; private set; }
        public static bool HasInstance { get; private set; }
        public static event Action<QualityTier> TierChanged;

        private static QualityTierManager _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            HasInstance = false;
            Current = QualityTier.Medium;
            Config = null;
            TierChanged = null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            HasInstance = true;
            DontDestroyOnLoad(gameObject);

            if (config == null)
            {
                Debug.LogError("[QualityTierManager] Assign a QualityTierConfig.", this);
                return;
            }
            Config = config;

            QualityTier tier;
            if (forceTier) tier = forcedTier;
            else if (PlayerPrefs.HasKey(PrefKey)) tier = (QualityTier)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey), 0, 2);
            else tier = config.AutoDetect();

            Apply(tier, false);
        }

        /// <summary>Change tier at runtime (settings screen, Adaptive Performance).</summary>
        public static void SetTier(QualityTier tier, bool save = true)
        {
            if (_instance == null) return;
            _instance.Apply(tier, save);
        }

        private void Apply(QualityTier tier, bool save)
        {
            Current = tier;
            int levelCount = QualitySettings.names.Length;
            if (levelCount > 0) QualitySettings.SetQualityLevel(Mathf.Min((int)tier, levelCount - 1), true);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = config.Get(tier).targetFrameRate;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (save)
            {
                PlayerPrefs.SetInt(PrefKey, (int)tier);
                PlayerPrefs.Save();
            }
            TierChanged?.Invoke(tier);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                HasInstance = false;
            }
        }
    }
}
