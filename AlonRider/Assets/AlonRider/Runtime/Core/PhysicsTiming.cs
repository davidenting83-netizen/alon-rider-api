using UnityEngine;

namespace AlonRider.Core
{
    /// <summary>
    /// Single source of truth for the fixed physics timestep (90 Hz). The rider's custom
    /// kinematic controller and the wave simulation both advance in FixedUpdate at this rate.
    /// The Editor setup tool writes the same value into ProjectSettings/TimeManager; this
    /// bootstrap re-applies it at runtime so a wrong project setting can never slip into a build.
    /// </summary>
    public static class PhysicsTiming
    {
        public const int StepsPerSecond = 90;
        public const float FixedDelta = 1f / StepsPerSecond;

        /// <summary>
        /// Longest frame the engine will try to catch up on. 0.05 s = ~4 physics steps, which
        /// prevents the "spiral of death" after a hitch on a slow phone.
        /// </summary>
        public const float MaxFrameDelta = 0.05f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            Time.fixedDeltaTime = FixedDelta;
            Time.maximumDeltaTime = MaxFrameDelta;
        }
    }
}
