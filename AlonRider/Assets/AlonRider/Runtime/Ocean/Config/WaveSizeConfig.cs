using UnityEngine;

namespace AlonRider.Ocean
{
    public enum WaveSizeClass
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    /// <summary>
    /// Shape and gameplay data of one wave size class. Create one asset each for Small, Medium, Large.
    /// Medium with H=3.1 reproduces the HTML prototype's single wave exactly.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Ocean/Wave Size Config", fileName = "WaveSize")]
    public sealed class WaveSizeConfig : ScriptableObject
    {
        [Tooltip("Which class this asset describes.")]
        public WaveSizeClass sizeClass = WaveSizeClass.Medium;

        [Header("Shape")]
        [Tooltip("Crest height range in metres (x = min, y = max). A random value in the range is picked per wave. Prototype wave: 3.1.")]
        public Vector2 heightRange = new Vector2(2.4f, 3.2f);

        [Tooltip("Width (m) of the steep face (shape = exp(-(d/w)^2), d > 0). Prototype 3.8.")]
        [Min(0.5f)] public float frontWidth = 3.8f;

        [Tooltip("Width (m) of the long back slope (d < 0). Prototype 8.5.")]
        [Min(0.5f)] public float backWidth = 8.5f;

        [Tooltip("Forward lean of the crest in metres - makes the lip overhang. Prototype 1.5. Keep lean/frontWidth low enough that the surface never folds (see warning below).")]
        [Min(0f)] public float lean = 1.5f;

        [Header("Motion")]
        [Tooltip("Multiplier on OceanConfig.waveSpeed. Keep 1.0 unless you want waves of different speeds (the manager then enforces a minimum separation).")]
        [Min(0.1f)] public float speedScale = 1.0f;

        [Tooltip("How fast the peel line travels along +X in m/s. Prototype 6.1. Small = slow, Large = fast.")]
        [Min(0.5f)] public float peelSpeed = 6.1f;

        [Header("Gameplay data (read by later parts)")]
        [Tooltip("Can the rider get a tube on this wave?")]
        public bool tubeCapable;

        [Tooltip("Score multiplier while riding this wave class.")]
        [Min(0f)] public float scoreMultiplier = 1.25f;

        [Header("Validation (read-only estimate)")]
        [Tooltip("Estimated smallest dz'/dv of the surface map. Must stay > 0.15 or the water folds over itself and the inverse solver loses accuracy.")]
        [SerializeField] private float estimatedMinJacobian;

        public float PickHeight(float random01)
        {
            return Mathf.Lerp(heightRange.x, heightRange.y, Mathf.Clamp01(random01));
        }

        /// <summary>Applies the shipped defaults for a class (used by the setup tool and 'Reset').</summary>
        public void ApplyDefaults(WaveSizeClass c)
        {
            sizeClass = c;
            speedScale = 1f;
            switch (c)
            {
                case WaveSizeClass.Small:
                    heightRange = new Vector2(1.4f, 2.0f);
                    frontWidth = 3.0f; backWidth = 7.0f; lean = 0.6f;
                    peelSpeed = 4.5f; tubeCapable = false; scoreMultiplier = 1.0f;
                    break;
                case WaveSizeClass.Large:
                    heightRange = new Vector2(3.8f, 5.0f);
                    frontWidth = 4.6f; backWidth = 10.5f; lean = 1.9f;
                    peelSpeed = 7.4f; tubeCapable = true; scoreMultiplier = 1.6f;
                    break;
                default:
                    heightRange = new Vector2(2.4f, 3.2f);
                    frontWidth = 3.8f; backWidth = 8.5f; lean = 1.5f;
                    peelSpeed = 6.1f; tubeCapable = false; scoreMultiplier = 1.25f;
                    break;
            }
            Validate();
        }

        [ContextMenu("Apply Part 8 Balance Pass")]
        public void ApplyPart8Balance()
        {
            ApplyPart8Balance(sizeClass);
        }

        public void ApplyPart8Balance(WaveSizeClass c)
        {
            sizeClass = c;
            speedScale = 1f;
            switch (c)
            {
                case WaveSizeClass.Small:
                    heightRange = new Vector2(1.50f, 2.15f);
                    frontWidth = 3.10f; backWidth = 7.20f; lean = 0.65f;
                    peelSpeed = 4.80f; tubeCapable = false; scoreMultiplier = 1.00f;
                    break;
                case WaveSizeClass.Large:
                    heightRange = new Vector2(3.85f, 5.15f);
                    frontWidth = 4.65f; backWidth = 10.60f; lean = 1.88f;
                    peelSpeed = 7.50f; tubeCapable = true; scoreMultiplier = 1.75f;
                    break;
                default:
                    heightRange = new Vector2(2.50f, 3.35f);
                    frontWidth = 3.85f; backWidth = 8.60f; lean = 1.48f;
                    peelSpeed = 6.20f; tubeCapable = false; scoreMultiplier = 1.30f;
                    break;
            }
            Validate();
        }

        private void Reset()
        {
            ApplyDefaults(sizeClass);
        }

        private void OnValidate()
        {
            if (heightRange.y < heightRange.x) heightRange.y = heightRange.x;
            Validate();
        }

        private void Validate()
        {
            // Peak steepness of d(lean*shape^3)/dv is ~1.486*lean/front. The pocket adds 0.45 m lean.
            float peakLean = lean + 0.45f;
            estimatedMinJacobian = 1f - 1.486f * peakLean / Mathf.Max(0.5f, frontWidth);
            if (estimatedMinJacobian < 0.15f)
                Debug.LogWarning($"[WaveSizeConfig] '{name}': lean {lean} with front width {frontWidth} makes the surface fold (estimate {estimatedMinJacobian:0.00}). Lower the lean or widen the front.", this);
        }
    }
}
