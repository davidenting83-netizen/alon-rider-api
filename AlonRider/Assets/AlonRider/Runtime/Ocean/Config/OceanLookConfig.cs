using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Look of the water. Every number comes from the HTML prototype's fragment shader.
    /// Colours are DISPLAY-space values exactly as in the prototype (the shader converts to the
    /// working colour space at the very end) - that is why they are Vector4 and not Color: a Color
    /// field would be gamma-converted by Unity and the look would change.
    /// The prototype had no seabed, so "depth" is faked from wave height / thickness (body mix and thin-crest glow).
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Ocean/Ocean Look Config", fileName = "OceanLookConfig")]
    public sealed class OceanLookConfig : ScriptableObject
    {
        [Header("Colours (rgb, display space)")]
        [Tooltip("Water body in shadow / facing away from the sun.")]
        public Vector4 bodyDeep = new Vector4(0.008f, 0.115f, 0.165f, 1f);
        [Tooltip("Water body facing the sun.")]
        public Vector4 bodyShallow = new Vector4(0.015f, 0.23f, 0.28f, 1f);
        [Tooltip("Colour of light shining through the thin crest.")]
        public Vector4 thinTint = new Vector4(0.03f, 0.55f, 0.47f, 1f);
        [Tooltip("Extra additive glow of the thin crest when looking toward the sun.")]
        public Vector4 thinGlow = new Vector4(0.08f, 0.34f, 0.2f, 1f);
        [Tooltip("Foam in shade.")]
        public Vector4 foamShade = new Vector4(0.56f, 0.72f, 0.76f, 1f);
        [Tooltip("Foam in sun.")]
        public Vector4 foamLit = new Vector4(0.98f, 0.99f, 0.98f, 1f);
        [Tooltip("Colour of the sun glitter.")]
        public Vector4 glitterColor = new Vector4(1f, 0.9f, 0.68f, 1f);

        [Header("Fresnel and glitter")]
        [Tooltip("x = reflectance at normal incidence F0 (0.025), y = Schlick power (5).")]
        public Vector4 fresnel = new Vector4(0.025f, 5f, 0f, 0f);
        [Tooltip("x = tight glitter exponent (420), y = its gain (4.5), z = broad exponent (60), w = its gain (0.12).")]
        public Vector4 glitter = new Vector4(420f, 4.5f, 60f, 0.12f);

        [Header("Thin crest (subsurface glow)")]
        [Tooltip("x = height where glow starts (0.5), y = height where it is full (3.4), z = distance-from-crest centre (0.8), w = width (3.4).")]
        public Vector4 thinShape = new Vector4(0.5f, 3.4f, 0.8f, 3.4f);
        [Tooltip("x = how much thinTint replaces the body (0.85), y = glow power (3).")]
        public Vector4 thinMix = new Vector4(0.85f, 3f, 0f, 0f);

        [Header("Ripples (scrolling baked-noise normal detail)")]
        [Tooltip("x = layer 1 scale (1.35), y = layer 2 scale (3.6), z = distance fade (0.045).")]
        public Vector4 ripple = new Vector4(1.35f, 3.6f, 0.045f, 0f);
        [Tooltip("Scroll per second: x,y layer 1 (0.55, 0.9); z,w layer 2 (-1.1, 0.4).")]
        public Vector4 rippleScroll = new Vector4(0.55f, 0.9f, -1.1f, 0.4f);
        [Tooltip("x = layer 1 strength (0.1875 = prototype 0.15*1.25), y = layer 2 strength (0.14 = 0.2*0.7), z = back-face bias (0.02).")]
        public Vector4 rippleGain = new Vector4(0.1875f, 0.14f, 0.02f, 0f);

        [Header("Foam (see the prototype's white / trail / lip / feather / streak / swellFoam)")]
        [Tooltip("whiteCenter 1.8, whiteWidth 3.3, trailGain 0.62, trailDecay 14")]
        public Vector4 foamA = new Vector4(1.8f, 3.3f, 0.62f, 14f);
        [Tooltip("trailEdge0 3, trailEdge1 -1, lipCenter 0.55, lipWidth 0.55")]
        public Vector4 foamB = new Vector4(3f, -1f, 0.55f, 0.55f);
        [Tooltip("lipRelCenter 3, lipRelWidth 9, lipGain 1.15, featherGain 0.34")]
        public Vector4 foamC = new Vector4(3f, 9f, 1.15f, 0.34f);
        [Tooltip("featherCenter 0.9, featherWidth 0.45, streakCenter 3, streakWidth 2.2")]
        public Vector4 foamD = new Vector4(0.9f, 0.45f, 3f, 2.2f);
        [Tooltip("streakGain 0.22, swellFoamGain 0.35, laceScale1 1.7, laceScale2 4.3")]
        public Vector4 foamE = new Vector4(0.22f, 0.35f, 1.7f, 4.3f);
        [Tooltip("laceSpeed1 0.8, laceSpeed2x 0.5, laceSpeed2y 0.2, streakScaleX 1.5")]
        public Vector4 foamF = new Vector4(0.8f, 0.5f, 0.2f, 1.5f);
        [Tooltip("streakScaleD 0.32, streakSpeed 0.6, rangeBack 60 (m behind crest where foam is evaluated), rangeFront 25")]
        public Vector4 foamG = new Vector4(0.32f, 0.6f, 60f, 25f);
        [Tooltip("foam shade mix by sun 0.55, by lace 0.7")]
        public Vector4 foamH = new Vector4(0.55f, 0.7f, 0f, 0f);
        [Tooltip("streakNoiseLo 0.55, Hi 0.85, streakMaskLo 0.45, Hi 0.75")]
        public Vector4 foamI = new Vector4(0.55f, 0.85f, 0.45f, 0.75f);
        [Tooltip("swell foam height window: lo0 0.34, hi0 0.56, lo1 0.6, hi1 1.1")]
        public Vector4 foamJ = new Vector4(0.34f, 0.56f, 0.6f, 1.1f);
        [Tooltip("swellMaskLo 0.66, Hi 0.8, whiteSolidLo 0.75, Hi 1.0")]
        public Vector4 foamK = new Vector4(0.66f, 0.8f, 0.75f, 1f);
        [Tooltip("foam threshold: hi 1.3, amt 0.7, laceWeight1 0.65, laceWeight2 0.5")]
        public Vector4 foamL = new Vector4(1.3f, 0.7f, 0.65f, 0.5f);

        [Header("Part 8: Water Polish (scrolling foam detail, lip shading, caustics, shoreline)")]
        [Tooltip("x = scrollU (0.35), y = scrollV (-0.55), z = detailGain (0.24), w = soft shoreline foam gain (0.45)")]
        public Vector4 foamDetail = new Vector4(0.35f, -0.55f, 0.24f, 0.45f);
        [Tooltip("x = under-lip shade (0.28), y = crest curl rim gain (0.34), z = rim Fresnel pow (4.5), w = lip translucency gain (0.30)")]
        public Vector4 lipPolish = new Vector4(0.28f, 0.34f, 4.5f, 0.30f);
        [Tooltip("High-tier caustics: x = scale (0.42), y = scroll speed (0.72), z = strength (0.16), w = dist fade (0.03)")]
        public Vector4 causticsParams = new Vector4(0.42f, 0.72f, 0.16f, 0.03f);

        public int Revision { get; private set; }

        private void OnValidate() { Revision++; }

        private static readonly int IdBodyDeep = Shader.PropertyToID("_BodyDeep");
        private static readonly int IdBodyShallow = Shader.PropertyToID("_BodyShallow");
        private static readonly int IdThinTint = Shader.PropertyToID("_ThinTint");
        private static readonly int IdThinGlow = Shader.PropertyToID("_ThinGlow");
        private static readonly int IdFoamShade = Shader.PropertyToID("_FoamShade");
        private static readonly int IdFoamLit = Shader.PropertyToID("_FoamLit");
        private static readonly int IdGlitterColor = Shader.PropertyToID("_GlitterColor");
        private static readonly int IdFresnel = Shader.PropertyToID("_Fresnel");
        private static readonly int IdGlitter = Shader.PropertyToID("_Glitter");
        private static readonly int IdThinShape = Shader.PropertyToID("_ThinShape");
        private static readonly int IdThinMix = Shader.PropertyToID("_ThinMix");
        private static readonly int IdRipple = Shader.PropertyToID("_Ripple");
        private static readonly int IdRippleScroll = Shader.PropertyToID("_RippleScroll");
        private static readonly int IdRippleGain = Shader.PropertyToID("_RippleGain");
        private static readonly int IdFoamA = Shader.PropertyToID("_FoamA");
        private static readonly int IdFoamB = Shader.PropertyToID("_FoamB");
        private static readonly int IdFoamC = Shader.PropertyToID("_FoamC");
        private static readonly int IdFoamD = Shader.PropertyToID("_FoamD");
        private static readonly int IdFoamE = Shader.PropertyToID("_FoamE");
        private static readonly int IdFoamF = Shader.PropertyToID("_FoamF");
        private static readonly int IdFoamG = Shader.PropertyToID("_FoamG");
        private static readonly int IdFoamH = Shader.PropertyToID("_FoamH");
        private static readonly int IdFoamI = Shader.PropertyToID("_FoamI");
        private static readonly int IdFoamJ = Shader.PropertyToID("_FoamJ");
        private static readonly int IdFoamK = Shader.PropertyToID("_FoamK");
        private static readonly int IdFoamL = Shader.PropertyToID("_FoamL");
        private static readonly int IdFoamDetail = Shader.PropertyToID("_FoamDetail");
        private static readonly int IdLipPolish = Shader.PropertyToID("_LipPolish");
        private static readonly int IdCausticsParams = Shader.PropertyToID("_CausticsParams");

        /// <summary>Pushes every value into a water material. SetVector is used on purpose (no colour-space conversion).</summary>
        public void ApplyTo(Material m)
        {
            if (m == null) return;
            m.SetVector(IdBodyDeep, bodyDeep);
            m.SetVector(IdBodyShallow, bodyShallow);
            m.SetVector(IdThinTint, thinTint);
            m.SetVector(IdThinGlow, thinGlow);
            m.SetVector(IdFoamShade, foamShade);
            m.SetVector(IdFoamLit, foamLit);
            m.SetVector(IdGlitterColor, glitterColor);
            m.SetVector(IdFresnel, fresnel);
            m.SetVector(IdGlitter, glitter);
            m.SetVector(IdThinShape, thinShape);
            m.SetVector(IdThinMix, thinMix);
            m.SetVector(IdRipple, ripple);
            m.SetVector(IdRippleScroll, rippleScroll);
            m.SetVector(IdRippleGain, rippleGain);
            m.SetVector(IdFoamA, foamA);
            m.SetVector(IdFoamB, foamB);
            m.SetVector(IdFoamC, foamC);
            m.SetVector(IdFoamD, foamD);
            m.SetVector(IdFoamE, foamE);
            m.SetVector(IdFoamF, foamF);
            m.SetVector(IdFoamG, foamG);
            m.SetVector(IdFoamH, foamH);
            m.SetVector(IdFoamI, foamI);
            m.SetVector(IdFoamJ, foamJ);
            m.SetVector(IdFoamK, foamK);
            m.SetVector(IdFoamL, foamL);
            m.SetVector(IdFoamDetail, foamDetail);
            m.SetVector(IdLipPolish, lipPolish);
            m.SetVector(IdCausticsParams, causticsParams);
        }
    }
}
