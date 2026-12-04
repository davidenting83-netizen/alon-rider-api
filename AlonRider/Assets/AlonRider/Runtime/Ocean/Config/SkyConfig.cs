using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Sky gradient, sun, clouds, light, ambient and fog. Defaults are the HTML prototype's values.
    /// Colours are display-space values (see OceanLookConfig for why they are Vector4).
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Ocean/Sky Config", fileName = "SkyConfig")]
    public sealed class SkyConfig : ScriptableObject
    {
        [Header("Sun")]
        [Tooltip("Direction TOWARD the sun (prototype SUN = 0.72, 0.30, -0.50). Normalised at runtime.")]
        public Vector3 sunDirection = new Vector3(0.72f, 0.30f, -0.50f);
        [Tooltip("Directional light colour (prototype 0xffe9c4).")]
        public Color sunLightColor = new Color(1f, 0.914f, 0.769f, 1f);
        [Tooltip("Directional light intensity (prototype 1.15).")]
        public float sunLightIntensity = 1.15f;
        [Tooltip("Sun glow colour added around the sun.")]
        public Vector4 sunGlowColor = new Vector4(1f, 0.78f, 0.48f, 1f);
        [Tooltip("Sun disc colour.")]
        public Vector4 sunDiscColor = new Vector4(1f, 0.93f, 0.78f, 1f);
        [Tooltip("x = glow power (8), y = glow gain (0.28), z = disc power (900), w = disc gain (3).")]
        public Vector4 sunParams = new Vector4(8f, 0.28f, 900f, 3f);

        [Header("Sky gradient (display-space rgb)")]
        public Vector4 horizon = new Vector4(0.74f, 0.84f, 0.86f, 1f);
        public Vector4 mid = new Vector4(0.36f, 0.64f, 0.84f, 1f);
        public Vector4 zenith = new Vector4(0.08f, 0.30f, 0.58f, 1f);
        [Tooltip("x = horizon->mid ends at this height (0.22), y = mid->zenith starts (0.18), z = ends (0.85).")]
        public Vector4 gradientEdges = new Vector4(0.22f, 0.18f, 0.85f, 0f);

        [Header("Clouds")]
        public Vector4 cloudColor = new Vector4(0.95f, 0.96f, 0.97f, 1f);
        [Tooltip("Added to the cloud colour near the sun (warm tint).")]
        public Vector4 cloudSunTint = new Vector4(0.1f, 0.04f, 0f, 1f);
        [Tooltip("x = noise scale (1.15), y = drift speed (0.006), z = coverage edge0 (0.52), w = edge1 (0.82).")]
        public Vector4 cloudParams0 = new Vector4(1.15f, 0.006f, 0.52f, 0.82f);
        [Tooltip("x = opacity (0.8), y = minimum view height (0.01), z = fade-in height (0.2), w = horizon bias (0.12).")]
        public Vector4 cloudParams1 = new Vector4(0.8f, 0.01f, 0.2f, 0.12f);

        [Header("Ambient (hemisphere light of the prototype)")]
        public Color ambientSky = new Color(0.812f, 0.918f, 1f, 1f);
        public Color ambientGround = new Color(0.043f, 0.29f, 0.333f, 1f);
        [Tooltip("Prototype 0.85.")]
        public float ambientIntensity = 0.85f;

        [Header("Fog / haze")]
        [Tooltip("Distance (m) where the haze reaches ~63 %. fog = 1 - exp(-(dist/D)^2). Prototype 260. Used by the water shader AND by Unity's fog (exp2 density = 1/D) for the rider and board.")]
        [Min(10f)] public float fogDistance = 260f;
        [Tooltip("Height component of the direction used to look up the fog colour (prototype 0.002).")]
        public float fogHorizonY = 0.002f;

        public int Revision { get; private set; }

        private void OnValidate() { Revision++; }
    }
}
