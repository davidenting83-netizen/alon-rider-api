using System;
using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>
    /// One Gerstner-style swell of the background ocean (prototype SWELLS entry).
    /// </summary>
    [Serializable]
    public sealed class SwellEntry
    {
        [Tooltip("Travel direction in the XZ plane (x = dirX, y = dirZ). Normalised at runtime.")]
        public Vector2 direction = new Vector2(0f, 1f);

        [Tooltip("Wavelength in metres. k = 2*PI/length and w = sqrt(gravity*k).")]
        [Min(0.5f)] public float length = 10f;

        [Tooltip("Amplitude A in metres (the prototype's 'taas').")]
        [Min(0f)] public float height = 0.1f;

        [Tooltip("Steepness Q (the prototype's 'tulis'). Horizontal displacement = dir * Q * A * cos(theta).")]
        [Range(0f, 1f)] public float steepness = 0.5f;

        [Tooltip("Phase offset in radians.")]
        public float phase;

        public SwellEntry() { }

        public SwellEntry(float dirX, float dirZ, float length, float height, float steepness, float phase)
        {
            direction = new Vector2(dirX, dirZ);
            this.length = length;
            this.height = height;
            this.steepness = steepness;
            this.phase = phase;
        }
    }

    /// <summary>
    /// All global ocean maths constants ported 1:1 from the HTML prototype (displace(), bend(),
    /// surface(), peel logic). Values here are written into <see cref="OceanFrame"/> and from there
    /// to BOTH the CPU sampler and the water shader, so they can never disagree.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Ocean/Ocean Config", fileName = "OceanConfig")]
    public sealed class OceanConfig : ScriptableObject
    {
        // ------------------------------------------------------------------ physics
        [Header("World")]
        [Tooltip("Gravity used for the swell dispersion w = sqrt(g*k). Prototype: 9.81.")]
        public float gravity = 9.81f;

        [Tooltip("Base crest travel speed in m/s along +Z (prototype WAVE.speed = 6.0). Each size class multiplies it by its own speedScale.")]
        public float waveSpeed = 6.0f;

        // ------------------------------------------------------------------ swells
        [Header("Background swells (max 8)")]
        [Tooltip("Prototype SWELLS array. Order does not matter. More than 8 entries are ignored.")]
        public SwellEntry[] swells =
        {
            new SwellEntry( 0.25f,  0.97f, 41f,   0.26f,  0.5f, 0.0f),
            new SwellEntry(-0.55f,  0.83f, 23f,   0.14f,  0.6f, 1.7f),
            new SwellEntry( 0.80f,  0.60f, 13f,   0.085f, 0.6f, 4.1f),
            new SwellEntry(-0.15f,  0.99f,  7.3f, 0.045f, 0.7f, 2.3f),
            new SwellEntry( 0.96f, -0.28f,  4.4f, 0.026f, 0.7f, 5.2f),
        };

        // ------------------------------------------------------------------ crest line
        [Header("Crest line wobble: bend(x) = a1*sin(x*f1) + a2*sin(x*f2 + phase2)")]
        [Tooltip("Prototype 1.3")] public float bendAmplitude1 = 1.3f;
        [Tooltip("Prototype 0.035")] public float bendFrequency1 = 0.035f;
        [Tooltip("Prototype 0.6")] public float bendAmplitude2 = 0.6f;
        [Tooltip("Prototype 0.011")] public float bendFrequency2 = 0.011f;
        [Tooltip("Prototype 1.3")] public float bendPhase2 = 1.3f;

        // ------------------------------------------------------------------ broken / pocket
        [Header("Broken (white-water) and pocket logic, relative to the peel line (rel = u - peel)")]
        [Tooltip("broken = 1 - smoothstep(start, end, rel). Prototype start = -7.")]
        public float brokenStart = -7f;
        [Tooltip("Prototype end = 2.")]
        public float brokenEnd = 2f;
        [Tooltip("How much a fully broken wave loses height (prototype 0.42).")]
        [Range(0f, 1f)] public float brokenHeightLoss = 0.42f;
        [Tooltip("pocket = exp(-((rel-center)/width)^2). Prototype center 2.")]
        public float pocketCenter = 2f;
        [Tooltip("Prototype width 7.")]
        public float pocketWidth = 7f;
        [Tooltip("Extra lip lean inside the pocket (prototype 0.45).")]
        public float pocketLean = 0.45f;
        [Tooltip("Lean removed when broken (prototype 0.8).")]
        [Range(0f, 1f)] public float leanBrokenReduction = 0.8f;

        [Header("Height variation along the crest: H * (base + amp*sin(u*freq))")]
        [Tooltip("Prototype 0.92")] public float heightVariationBase = 0.92f;
        [Tooltip("Prototype 0.08")] public float heightVariationAmplitude = 0.08f;
        [Tooltip("Prototype 0.07")] public float heightVariationFrequency = 0.07f;

        [Header("Choppy surface of the broken part")]
        [Tooltip("Ripple term only evaluated when broken exceeds this (prototype 0.001).")]
        public float rippleBrokenThreshold = 0.001f;
        [Tooltip("exp(-((d-center)/width)^2). Prototype center 2.")]
        public float rippleCenter = 2f;
        [Tooltip("Prototype width 2.6.")]
        public float rippleWidth = 2.6f;
        [Tooltip("Prototype 0.34.")]
        public float rippleAmplitude = 0.34f;
        [Tooltip("Constant lift of the foam pile (prototype 0.28).")]
        public float rippleOffset = 0.28f;
        [Tooltip("sin(u*freqU + t*timeU). Prototype 2.1.")] public float rippleFrequencyU = 2.1f;
        [Tooltip("Prototype 7.0.")] public float rippleTimeU = 7.0f;
        [Tooltip("sin(v*freqV - t*timeV). Prototype 1.7.")] public float rippleFrequencyV = 1.7f;
        [Tooltip("Prototype 5.0.")] public float rippleTimeV = 5.0f;

        // ------------------------------------------------------------------ peel
        [Header("Peel line (the point where the wave is breaking, travels along +X)")]
        [Tooltip("Peel speed wobble amplitude: peelSpeed + amp*sin(t*freq). Prototype 0.9.")]
        public float peelWobbleAmplitude = 0.9f;
        [Tooltip("Prototype 0.23.")]
        public float peelWobbleFrequency = 0.23f;
        [Tooltip("Where a fresh peel starts relative to the focus X (prototype: peel -14 while rider at 0).")]
        public float peelStartOffset = -14f;
        [Tooltip("If the focus gets more than this far ahead of the current wave's peel, the peel is pulled up to this lag (prototype 42).")]
        public float peelMaxLag = 42f;

        // ------------------------------------------------------------------ solver
        [Header("CPU inverse solver (world xz -> parameter uv)")]
        [Tooltip("Prototype relaxation iterations were 10. 8 relaxation + Newton polish gives < 0.3 mm error on all size classes.")]
        [Range(1, 32)] public int relaxIterations = 8;
        [Tooltip("Prototype u relaxation 0.85.")] public float relaxU = 0.85f;
        [Tooltip("Prototype v relaxation 0.8.")] public float relaxV = 0.8f;
        [Tooltip("Stop when the horizontal error is below this many metres.")]
        public float solverTolerance = 0.0003f;
        [Tooltip("Guarded Newton polish steps after the relaxation (0 = pure prototype behaviour).")]
        [Range(0, 6)] public int newtonSteps = 3;
        [Tooltip("Finite-difference step for the Newton Jacobian (parameter units).")]
        public float newtonEpsilon = 0.02f;
        [Tooltip("Newton step is skipped when the Jacobian determinant is below this (surface folded or nearly so).")]
        public float newtonDeterminantMin = 0.12f;
        [Tooltip("Maximum parameter change per Newton step.")]
        public float newtonStepClamp = 1.0f;
        [Tooltip("Finite-difference step for surface normals (prototype 0.12). The water shader uses the same value.")]
        public float normalEpsilon = 0.12f;

        /// <summary>Incremented on every edit so runtime systems can re-upload.</summary>
        public int Revision { get; private set; }

        private void OnValidate()
        {
            gravity = Mathf.Max(0.1f, gravity);
            waveSpeed = Mathf.Max(0.1f, waveSpeed);
            if (swells != null && swells.Length > OceanFrame.MaxSwells)
                Array.Resize(ref swells, OceanFrame.MaxSwells);
            newtonEpsilon = Mathf.Max(0.0005f, newtonEpsilon);
            normalEpsilon = Mathf.Max(0.001f, normalEpsilon);
            solverTolerance = Mathf.Max(0.00001f, solverTolerance);
            Revision++;
        }
    }
}
