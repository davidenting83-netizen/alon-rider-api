using System;
using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>One "set" of waves, e.g. Small, Small, Large.</summary>
    [Serializable]
    public sealed class WaveSetPattern
    {
        [Tooltip("Label for the inspector only.")]
        public string name = "Set";

        [Tooltip("Sizes in the order they arrive.")]
        public WaveSizeClass[] sequence = { WaveSizeClass.Small };

        [Tooltip("Relative chance of this pattern being picked next.")]
        [Min(0f)] public float weight = 1f;
    }

    /// <summary>
    /// Scheduling, spacing, pooling and selection rules for the wave train.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Ocean/Wave Spawn Config", fileName = "WaveSpawnConfig")]
    public sealed class WaveSpawnConfig : ScriptableObject
    {
        [Header("Size classes")]
        public WaveSizeConfig small;
        public WaveSizeConfig medium;
        public WaveSizeConfig large;

        [Header("Spacing (crest to crest, in seconds of wave travel)")]
        [Tooltip("WaveGapMin. Gap in metres = seconds * wave speed. 14 s * 6 m/s = 84 m of calm water.")]
        [Min(1f)] public float gapMinSeconds = 14f;

        [Tooltip("WaveGapMax.")]
        [Min(1f)] public float gapMaxSeconds = 24f;

        [Tooltip("Gaps INSIDE a set are drawn from the first part of [min,max]. 0.6 = lower 60 % (shorter gaps, waves bunch as a set).")]
        [Range(0.05f, 1f)] public float inSetGapSpan = 0.6f;

        [Tooltip("Gaps BETWEEN sets are drawn from [lerp(min,max,this), max] (the lull between sets).")]
        [Range(0f, 0.95f)] public float betweenSetGapStart = 0.6f;

        [Tooltip("Hard safety: two crests are never closer than this many metres, even if speedScales differ.")]
        [Min(10f)] public float minSeparationMeters = 60f;

        [Header("Set patterns")]
        [Tooltip("Patterns are picked by weight. A Large never follows a Large (it is downgraded to Medium), also across set borders.")]
        public WaveSetPattern[] patterns =
        {
            new WaveSetPattern { name = "Small Small Large",  sequence = new[] { WaveSizeClass.Small,  WaveSizeClass.Small,  WaveSizeClass.Large  }, weight = 2f },
            new WaveSetPattern { name = "Small Medium Large", sequence = new[] { WaveSizeClass.Small,  WaveSizeClass.Medium, WaveSizeClass.Large  }, weight = 2f },
            new WaveSetPattern { name = "Medium Medium Large",sequence = new[] { WaveSizeClass.Medium, WaveSizeClass.Medium, WaveSizeClass.Large  }, weight = 1f },
            new WaveSetPattern { name = "Small Small Medium", sequence = new[] { WaveSizeClass.Small,  WaveSizeClass.Small,  WaveSizeClass.Medium }, weight = 2f },
            new WaveSetPattern { name = "Medium Small Medium",sequence = new[] { WaveSizeClass.Medium, WaveSizeClass.Small,  WaveSizeClass.Medium }, weight = 1f },
            new WaveSetPattern { name = "Small Medium Medium Large", sequence = new[] { WaveSizeClass.Small, WaveSizeClass.Medium, WaveSizeClass.Medium, WaveSizeClass.Large }, weight = 1f },
        };

        [Tooltip("0 = random every session. Any other number = repeatable wave order (for testing).")]
        public int seed;

        [Header("First wave")]
        [Tooltip("Force the size of the very first wave of a session.")]
        public bool forceFirstWaveSize = true;
        public WaveSizeClass firstWaveSize = WaveSizeClass.Medium;
        [Tooltip("How far (m) behind the focus the first wave starts. 70 m = about 12 s until it arrives.")]
        [Min(10f)] public float firstWaveDistance = 70f;

        [Header("Pool, spawn and recycle (distances are along Z relative to the focus)")]
        [Tooltip("A new wave is placed this far BEHIND the focus at most (it is also fogged and faded in).")]
        [Min(50f)] public float spawnDistance = 300f;

        [Tooltip("Seconds a new wave takes to grow from flat to full height. Prevents any pop.")]
        [Min(0f)] public float fadeInSeconds = 6f;

        [Tooltip("A wave that is this far AHEAD of the focus (already passed) is removed.")]
        [Min(50f)] public float recycleDistance = 200f;

        [Tooltip("Metres before the recycle distance over which the wave sinks back into the swell.")]
        [Min(5f)] public float recycleFadeDistance = 40f;

        [Tooltip("Randomise where along X the bend of each crest line starts, so waves are not identical. Range in metres. 0 = prototype exact.")]
        [Min(0f)] public float crestShiftRange = 300f;

        [Header("Peel behaviour")]
        [Tooltip("While a wave has not reached the focus yet, its peel line follows the focus X so a rideable shoulder is always waiting. Turn off to let peels run freely.")]
        public bool peelFollowsFocus = true;

        [Tooltip("Peel stops following and starts running once the crest is this close (m, d = focusZ - crestZ).")]
        public float peelReleaseDistance = 5f;

        [Tooltip("Maximum speed (m/s) at which an approaching peel may slide to follow the focus (keeps the motion smooth).")]
        [Min(1f)] public float peelFollowMaxSpeed = 30f;

        [Header("Current-wave selector")]
        [Tooltip("A wave can be ridden while d >= -this. Prototype 'Naiwan ka ng alon' threshold: 10.")]
        public float rideWindowBack = 10f;

        [Tooltip("A wave can be ridden while d <= this. Prototype 'Lumayo ka sa alon' threshold: 17.")]
        public float rideWindowFront = 17f;

        [Tooltip("Preferred distance from the crest (the pocket).")]
        public float pocketDistance = 2.5f;

        [Tooltip("The selector only switches waves when the new one is better by this many metres, and keeps the current wave this far outside the ride window. Prevents flicker.")]
        [Min(0f)] public float selectHysteresis = 4f;

        [Tooltip("Waves fainter than this amplitude (0..1) are ignored by the selector.")]
        [Range(0f, 1f)] public float selectMinAmplitude = 0.6f;

        public WaveSizeConfig GetSize(WaveSizeClass c)
        {
            switch (c)
            {
                case WaveSizeClass.Small: return small;
                case WaveSizeClass.Large: return large;
                default: return medium;
            }
        }

        [ContextMenu("Apply Part 8 Balance Pass")]
        public void ApplyPart8Balance()
        {
            gapMinSeconds = 15f;
            gapMaxSeconds = 25f;
            inSetGapSpan = 0.55f;
            betweenSetGapStart = 0.65f;
            minSeparationMeters = 64f;
            firstWaveDistance = 64f;
            selectHysteresis = 4.2f;
            OnValidate();
        }

        private void OnValidate()
        {
            if (gapMaxSeconds < gapMinSeconds) gapMaxSeconds = gapMinSeconds;
            if (recycleFadeDistance > recycleDistance - 10f) recycleFadeDistance = Mathf.Max(5f, recycleDistance - 10f);
        }
    }
}
