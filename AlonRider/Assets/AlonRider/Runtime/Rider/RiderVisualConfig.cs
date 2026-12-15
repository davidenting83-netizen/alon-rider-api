using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// All tunables for the Part 4 character, surfboard, animation smoothing, IK targets, secondary motion,
    /// wetness, leash, and Low-tier blob shadow. No magic numbers in runtime scripts.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Rider/Rider Visual Config", fileName = "RiderVisualConfig")]
    public sealed class RiderVisualConfig : ScriptableObject
    {
        [Header("Character Proportions & Stance")]
        [Tooltip("Target character height in metres (~7.5 head proportions).")]
        public float characterHeight = 1.76f;
        [Tooltip("Front foot position in Deck space (Regular stance: left foot forward).")]
        public Vector3 frontFootLocalPos = new Vector3(0.012f, 0.082f, 0.25f);
        [Tooltip("Rear foot position in Deck space (Regular stance: right foot back on traction pad).")]
        public Vector3 rearFootLocalPos = new Vector3(0.005f, 0.088f, -0.68f);
        [Tooltip("Front foot yaw angle (degrees) in Regular stance (toes angled forward-right toward crest).")]
        public float frontFootYawDeg = 28f;
        [Tooltip("Rear foot yaw angle (degrees) in Regular stance (nearly perpendicular to stringer).")]
        public float rearFootYawDeg = 78f;
        [Tooltip("Vertical offset from the deck surface to the ankle joint centre (m).")]
        public float ankleHeightAboveDeck = 0.072f;
        [Tooltip("Pelvis lateral offset toward the outside edge in neutral surf stance (m).")]
        public float pelvisNeutralLateral = -0.055f;
        [Tooltip("Pelvis longitudinal offset toward the tail in neutral surf stance (m).")]
        public float pelvisNeutralLongitudinal = -0.22f;
        [Tooltip("Pelvis height above ankle level when standing tall (crouch = 0).")]
        public float pelvisStandHeight = 0.84f;
        [Tooltip("Pelvis height drop at full crouch (crouch = 1).")]
        public float pelvisCrouchDrop = 0.31f;

        [Header("Surfboard Geometry (prototype L = 2.25 * 1.15)")]
        [Tooltip("Total surfboard length in metres (prototype 2.25 * 1.15 = 2.5875).")]
        public float boardLength = 2.5875f;
        [Tooltip("Half-width at the widest point in metres (prototype 0.31 * 1.15 = 0.3565).")]
        public float boardHalfWidth = 0.3565f;
        [Tooltip("Nose rocker lift in metres (prototype 0.17 * 1.15).")]
        public float noseRocker = 0.1955f;
        [Tooltip("Tail rocker lift in metres (prototype 0.06 * 1.15).")]
        public float tailRocker = 0.069f;
        [Tooltip("Deck thickness at center stringer in metres.")]
        public float deckThickness = 0.056f;
        [Tooltip("Deck lift offset in board local space (m).")]
        public float deckOffsetY = 0.032f;
        [Tooltip("Width of the center stringer strip as fraction of half-width.")]
        public float stringerWidthFraction = 0.075f;
        [Tooltip("Traction pad width (m).")]
        public float tractionPadWidth = 0.34f;
        [Tooltip("Traction pad length (m).")]
        public float tractionPadLength = 0.45f;
        [Tooltip("Traction pad center Z offset (m).")]
        public float tractionPadCenterZ = -0.84f;
        [Tooltip("Thruster fin height (m).")]
        public float finHeight = 0.135f;
        [Tooltip("Thruster fin base chord length (m).")]
        public float finLength = 0.18f;
        [Tooltip("Leash plug Z offset near the tail (m).")]
        public float leashPlugZ = -1.16f;
        [Tooltip("Mesh resolution along board length.")]
        [Range(24, 72)] public int boardLengthSegments = 52;
        [Tooltip("Mesh resolution around board cross-section ring.")]
        [Range(16, 48)] public int boardRingSegments = 28;

        [Header("Animator Smoothing & State Timing")]
        [Tooltip("Exponential smoothing rate for Animator Crouch parameter (1/s).")]
        public float crouchSmoothRate = 10f;
        [Tooltip("Exponential smoothing rate for Animator Lean parameter (1/s).")]
        public float leanSmoothRate = 10f;
        [Tooltip("Speed reference (m/s) that maps to normalized Speed = 1 in Animator.")]
        public float speedNormalizeRef = 16f;
        [Tooltip("Smoothing rate for normalized Speed parameter (1/s).")]
        public float speedSmoothRate = 8f;
        [Tooltip("Smoothing rate for TubeCrouch blend weight (1/s).")]
        public float tubeBlendRate = 7f;
        [Tooltip("Smoothing rate for Grab hand/pose weight (1/s).")]
        public float grabBlendRate = 12f;
        [Tooltip("Delay after takeoff before AirTuck engages (s, prototype 0.12).")]
        public float airTuckDelay = 0.12f;
        [Tooltip("Duration of the AbsorbLanding compression impulse (s).")]
        public float absorbLandingDuration = 0.34f;
        [Tooltip("Smoothing rate for SketchyStumble weight (1/s).")]
        public float stumbleBlendRate = 6f;
        [Tooltip("Duration of SketchyStumble after a sketchy landing (s).")]
        public float sketchyStumbleDuration = 0.75f;
        [Tooltip("Blend rate for Part 5/6 PoseOverride transitions (1/s).")]
        public float poseOverrideBlendRate = 8f;

        [Header("Procedural Pose & IK")]
        [Tooltip("Foot Two-Bone IK weight while on the board.")]
        [Range(0f, 1f)] public float footIkWeightGrounded = 1f;
        [Tooltip("Foot Two-Bone IK weight while airborne (stays planted during airs/flips).")]
        [Range(0f, 1f)] public float footIkWeightAir = 0.94f;
        [Tooltip("Foot Two-Bone IK weight during wipeout bail.")]
        [Range(0f, 1f)] public float footIkWeightBail = 0f;
        [Tooltip("Hand Two-Bone IK weight for balance/turns.")]
        [Range(0f, 1f)] public float handBalanceWeight = 0.72f;
        [Tooltip("Hand Two-Bone IK weight during rail grab.")]
        [Range(0f, 1f)] public float handGrabWeight = 1f;
        [Tooltip("Hand Two-Bone IK weight for trailing hand dragging in tube.")]
        [Range(0f, 1f)] public float handTubeDragWeight = 0.9f;
        [Tooltip("Head Multi-Aim look weight.")]
        [Range(0f, 1f)] public float headLookWeight = 0.85f;
        [Tooltip("Distance ahead along travel direction for the head Look-At target (m).")]
        public float headLookAheadDistance = 7.5f;
        [Tooltip("Maximum spine twist angle (degrees) following rail lean.")]
        public float spineTwistMaxDeg = 32f;
        [Tooltip("Multi-Rotation weight on spine/chest twist.")]
        [Range(0f, 1f)] public float spineTwistWeight = 0.78f;
        [Tooltip("Extra arm spread distance outward during hard turns (m).")]
        public float hardTurnArmOpen = 0.24f;
        [Tooltip("Extra crouch compression added during high-load bottom turns.")]
        public float bottomTurnCompression = 0.22f;
        [Tooltip("Pump compression sine amplitude.")]
        public float pumpCompressionAmp = 0.24f;
        [Tooltip("Pump compression sine frequency (rad/s, prototype 7.5).")]
        public float pumpCompressionFreq = 7.5f;
        [Tooltip("Idle breathing vertical hip amplitude (m).")]
        public float breathingAmplitude = 0.012f;
        [Tooltip("Idle breathing frequency (rad/s, prototype 2.3).")]
        public float breathingFrequency = 2.3f;
        [Tooltip("Idle sway lateral amplitude (m).")]
        public float idleSwayAmplitude = 0.025f;
        [Tooltip("Idle sway frequency (rad/s).")]
        public float idleSwayFrequency = 1.4f;
        [Tooltip("Arm windmill angular frequency (rad/s) when unbalanced/sketchy.")]
        public float windmillSpeed = 9.5f;
        [Tooltip("Arm windmill circle radius (m).")]
        public float windmillAmplitude = 0.34f;
        [Tooltip("Yaw error (degrees) in air or foam instability that starts windmill balance.")]
        public float windmillYawErrorDeg = 38f;
        [Tooltip("Lead hand neutral offset in rider/chest space (Regular stance).")]
        public Vector3 leadHandNeutral = new Vector3(0.22f, 0.92f, 0.36f);
        [Tooltip("Trailing hand neutral offset in rider/chest space (Regular stance).")]
        public Vector3 trailHandNeutral = new Vector3(-0.24f, 0.94f, -0.34f);
        [Tooltip("Grab target offset on the board rail (Regular stance frontside/melon).")]
        public Vector3 grabRailLocalOffset = new Vector3(0.28f, 0.08f, 0.02f);
        [Tooltip("Tube trailing hand offset reaching toward the wave wall (m).")]
        public Vector3 tubeDragLocalOffset = new Vector3(0.46f, 0.42f, -0.18f);

        [Header("Wetness & Low-Tier Blob Shadow")]
        [Tooltip("Baseline wetness while skimming on water (0..1).")]
        [Range(0f, 1f)] public float wetBaselineRide = 0.42f;
        [Tooltip("Rate wetness rises when carving / foam / spray hits (1/s).")]
        public float wetGainInWater = 0.75f;
        [Tooltip("Rate wetness rises in the tube (1/s).")]
        public float wetGainInTube = 1.5f;
        [Tooltip("Rate wetness rises when submerged on a wipeout (1/s).")]
        public float wetGainOnWipeout = 3.2f;
        [Tooltip("Rate wetness dries while cruising cleanly (1/s).")]
        public float wetDryRateRide = 0.03f;
        [Tooltip("Rate wetness dries while airborne (1/s).")]
        public float wetDryRateAir = 0.08f;
        [Tooltip("Minimum wetness floor after first entering the water.")]
        [Range(0f, 1f)] public float wetMinimum = 0.25f;
        [Tooltip("Low-tier blob shadow base radius (m).")]
        public float blobShadowBaseRadius = 0.92f;
        [Tooltip("Height above water where blob shadow reaches minimum alpha (m).")]
        public float blobShadowMaxHeight = 5.5f;
        [Tooltip("Blob shadow opacity when close to water.")]
        [Range(0f, 1f)] public float blobShadowMaxAlpha = 0.45f;
        [Tooltip("Blob shadow opacity at max height.")]
        [Range(0f, 1f)] public float blobShadowMinAlpha = 0.06f;

        [Header("Secondary Motion (Spring Bones)")]
        [Tooltip("Hair spring restoration stiffness.")]
        public float hairStiffness = 260f;
        [Tooltip("Hair velocity damping.")]
        public float hairDamping = 14f;
        [Tooltip("Hair gravity downward acceleration factor.")]
        public float hairGravity = 6.5f;
        [Tooltip("Hair wind drag response to rider speed.")]
        public float hairWindDrag = 0.28f;
        [Tooltip("Maximum angle deviation from bind pose for hair bones (deg).")]
        public float hairMaxAngleDeg = 46f;
        [Tooltip("Boardshorts hem/drawstring spring stiffness.")]
        public float shortsStiffness = 320f;
        [Tooltip("Boardshorts damping.")]
        public float shortsDamping = 18f;
        [Tooltip("Boardshorts wind drag response.")]
        public float shortsWindDrag = 0.18f;
        [Tooltip("Maximum angle deviation for boardshorts bones (deg).")]
        public float shortsMaxAngleDeg = 26f;

        [Header("Surfboard Leash")]
        [Tooltip("Number of segments along the LineRenderer leash.")]
        [Range(6, 24)] public int leashSegments = 14;
        [Tooltip("Midpoint sag (m) while riding (prototype 0.09).")]
        public float leashSagRide = 0.09f;
        [Tooltip("Midpoint sag (m) during wipeout (prototype 0.35).")]
        public float leashSagWipeout = 0.35f;
        [Tooltip("Leash cord thickness (m).")]
        public float leashWidth = 0.011f;
        [Tooltip("Water clearance above surface for leash points (m).")]
        public float leashWaterClearance = 0.03f;

        [Header("Wipeout Physics (detach & tumble)")]
        [Tooltip("Initial upward impulse when flung on wipeout (m/s, prototype 3.4).")]
        public float wipeoutUpSpeed = 3.4f;
        [Tooltip("Horizontal velocity fraction retained on wipeout (prototype 0.75).")]
        public float wipeoutVelKeep = 0.75f;
        [Tooltip("Water buoyancy spring stiffness when floating (1/s^2).")]
        public float wipeoutBuoyancySpring = 30f;
        [Tooltip("Vertical water damping (1/s).")]
        public float wipeoutVerticalDamp = 3.5f;
        [Tooltip("Horizontal water drag (1/s).")]
        public float wipeoutWaterDrag = 2.2f;
        [Tooltip("Max leash tether distance during wipeout (m, prototype 3.4).")]
        public float wipeoutMaxLeashDist = 3.4f;

        private void OnValidate()
        {
            characterHeight = Mathf.Max(1.0f, characterHeight);
            boardLength = Mathf.Max(1.2f, boardLength);
            boardHalfWidth = Mathf.Max(0.15f, boardHalfWidth);
            boardLengthSegments = Mathf.Clamp(boardLengthSegments, 24, 72);
            boardRingSegments = Mathf.Clamp(boardRingSegments, 16, 48);
            speedNormalizeRef = Mathf.Max(1f, speedNormalizeRef);
            absorbLandingDuration = Mathf.Max(0.05f, absorbLandingDuration);
            sketchyStumbleDuration = Mathf.Max(0.05f, sketchyStumbleDuration);
            leashSegments = Mathf.Clamp(leashSegments, 6, 24);
            leashWidth = Mathf.Max(0.004f, leashWidth);
            blobShadowMaxHeight = Mathf.Max(0.5f, blobShadowMaxHeight);
        }
    }
}
