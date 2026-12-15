using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// All tunables for Part 5 wipeout ragdoll, underwater effects, Verlet leash, floating board,
    /// hand-over-hand leash pull, mount, paddle, duck-dive, wave catch, and pop-up recovery.
    /// Zero magic numbers in runtime recovery code.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Rider/Recovery Config", fileName = "RecoveryConfig")]
    public sealed class RecoveryConfig : ScriptableObject
    {
        [Header("Total Budget & Skip / Speed-Up")]
        [Tooltip("Maximum normal total recovery time before wave assist accelerates catch (s). Keeps normal cycle <= 12 s.")]
        public float maxRecoverySeconds = 11.2f;
        [Tooltip("How much tapping/pressing speeds up time-based recovery steps (multiplier pulse).")]
        public float tapSpeedBoost = 1.65f;
        [Tooltip("How quickly tap speed boost decays back to 1.0 (1/s).")]
        public float tapBoostDecayRate = 2.4f;
        [Tooltip("Short surface delay before Score Game Over triggers when lives reach 0 (s).")]
        public float gameOverSurfaceDelay = 0.85f;

        [Header("1. Wipeout Ragdoll (Configurable Joints + Water Buoyancy)")]
        [Tooltip("Minimum initial wipeout flight/impact time before underwater phase begins (s).")]
        public float wipeoutMinDuration = 0.45f;
        [Tooltip("Maximum wipeout flight time before forcing underwater even on huge air slams (s).")]
        public float wipeoutMaxDuration = 1.15f;
        [Tooltip("Fraction of horizontal rider velocity inherited by the ragdoll at wipeout.")]
        public float wipeoutVelKeep = 0.78f;
        [Tooltip("Initial upward/outward pop velocity on wipeout (m/s).")]
        public float wipeoutUpImpulse = 2.4f;
        [Tooltip("Random tumble angular velocity amplitude applied on wipeout (rad/s).")]
        public float wipeoutTumbleSpin = 7.5f;
        [Tooltip("Total mass distributed across ragdoll segments (kg).")]
        public float ragdollMassTotal = 74f;
        [Tooltip("Upward buoyancy force multiplier when ragdoll segments sit under OceanSurface.")]
        public float ragdollWaterBuoyancy = 16.5f;
        [Tooltip("Linear drag applied to submerged ragdoll segments.")]
        public float ragdollWaterDrag = 4.2f;
        [Tooltip("Angular drag applied to submerged ragdoll segments.")]
        public float ragdollAngularDrag = 3.5f;
        [Tooltip("ConfigurableJoint spring holding natural limb posture resistance in water.")]
        public float ragdollJointSpring = 28f;
        [Tooltip("ConfigurableJoint angular damper smoothing ragdoll motion.")]
        public float ragdollJointDamper = 9f;
        [Tooltip("Downward speed threshold (m/s) for a ragdoll segment entering water to emit a splash VFX event.")]
        public float ragdollSplashMinSpeed = 2.2f;
        [Tooltip("Seconds to blend ragdoll pose smoothly into animated swim/pull rig without snapping.")]
        public float ragdollBlendOutTime = 0.35f;

        [Header("1B. Diskarsya Violent Crash Override (Part 6)")]
        [Tooltip("Extra underwater hold added when crashing on a failed backflip (s).")]
        public float diskarsyaExtraUnderwater = 0.65f;
        [Tooltip("Extra separation velocity impulse applied to ragdoll on Diskarsya crash (m/s).")]
        public float diskarsyaRagdollExtraImpulse = 8.5f;
        [Tooltip("Stronger upward/away pop speed kicking the board away from the surfer on Diskarsya (m/s).")]
        public float diskarsyaBoardPopSpeed = 4.2f;
        [Tooltip("Multiplier on ragdoll tumble angular velocity for violent Diskarsya crashes.")]
        public float diskarsyaTumbleMultiplier = 1.85f;
        [Tooltip("Splash VFX intensity for a violent Diskarsya crash (0..1).")]
        [Range(0.5f, 1.5f)] public float diskarsyaSplashStrength = 1.0f;

        [Header("2. Underwater (0.8 - 1.6 s) & URP Volume / Low-Pass")]
        [Tooltip("Minimum underwater duration on gentle falls (s).")]
        public float underwaterMinDuration = 0.8f;
        [Tooltip("Maximum underwater duration on hard slam / foam wipeouts (s).")]
        public float underwaterMaxDuration = 1.6f;
        [Tooltip("Impact speed reference (m/s) that maps toward underwaterMaxDuration.")]
        public float underwaterImpactSpeedRef = 13f;
        [Tooltip("Target depth beneath the water surface during underwater hold (m).")]
        public float underwaterTargetDepth = 1.15f;
        [Tooltip("Buoyant depth spring holding the submerged ragdoll smoothly at underwaterTargetDepth.")]
        public float underwaterDepthSpring = 18f;
        [Tooltip("URP ColorAdjustments filter tint when submerged.")]
        public Color underwaterColorFilter = new Color(0.14f, 0.45f, 0.72f, 1f);
        [Tooltip("URP PostExposure shift when submerged (slightly darker deep blue).")]
        public float underwaterPostExposure = -0.65f;
        [Tooltip("URP Vignette intensity when submerged.")]
        [Range(0f, 1f)] public float underwaterVignette = 0.42f;
        [Tooltip("URP ChromaticAberration intensity when submerged.")]
        [Range(0f, 1f)] public float underwaterChromaticAberration = 0.24f;
        [Tooltip("URP LensDistortion intensity when submerged.")]
        [Range(-0.6f, 0.6f)] public float underwaterLensDistortion = -0.22f;
        [Tooltip("Rate at which underwater URP Volume and audio filter blend in/out (1/s).")]
        public float underwaterFxBlendRate = 7.5f;
        [Tooltip("Low-pass cutoff frequency above water (Hz).")]
        public float aboveWaterLowPassHz = 22000f;
        [Tooltip("Low-pass cutoff frequency underwater (Hz).")]
        public float underwaterLowPassHz = 420f;
        [Tooltip("AudioMixer snapshot blend time (s).")]
        public float audioSnapshotBlendTime = 0.28f;

        [Header("3. Surface & Floating Board Physics")]
        [Tooltip("Time for the surfer to rise until head breaks water surface (s).")]
        public float surfaceRiseDuration = 0.55f;
        [Tooltip("Pause after breaking the surface for gasp animation & breath sound (s).")]
        public float surfaceGaspHold = 0.45f;
        [Tooltip("Floating board vertical buoyancy spring stiffness (1/s^2).")]
        public float boardBuoyancySpring = 28f;
        [Tooltip("Floating board vertical damping (1/s).")]
        public float boardBuoyancyDamping = 5.4f;
        [Tooltip("Rate at which floating board aligns to OceanSurface normal (1/s).")]
        public float boardNormalAlignRate = 6.5f;
        [Tooltip("Horizontal drift factor carrying the floating board shoreward with passing waves.")]
        public float boardWaveDriftFactor = 0.42f;
        [Tooltip("Floating board horizontal water drag (1/s).")]
        public float boardWaterDrag = 1.8f;

        [Header("4. Verlet Leash Rope")]
        [Tooltip("Number of Verlet rope nodes between leash plug and rear ankle (12..16).")]
        [Range(12, 16)] public int leashNodes = 14;
        [Tooltip("Maximum physical leash length in metres (prototype = 3.4).")]
        public float leashMaxLength = 3.4f;
        [Tooltip("Number of distance constraint solver passes per step.")]
        [Range(1, 8)] public int leashConstraintIterations = 4;
        [Tooltip("Velocity retention per Verlet step (0..1).")]
        [Range(0.8f, 0.999f)] public float leashVerletDamping = 0.955f;
        [Tooltip("Gravity applied to rope nodes (m/s^2).")]
        public float leashGravity = 9.81f;
        [Tooltip("Upward buoyancy push when rope nodes touch water.")]
        public float leashWaterBuoyancy = 11.2f;
        [Tooltip("Water contact clearance above surface when resting on water (m).")]
        public float leashWaterClearance = 0.025f;
        [Tooltip("Midpoint slack multiplier when distance < maxLength.")]
        [Range(0.95f, 1.15f)] public float leashSlackFactor = 1.03f;

        [Header("5. Leash Pull & 6. Mount")]
        [Tooltip("Auto-pull speed drawing rider and board together (m/s).")]
        public float leashPullBaseSpeed = 1.65f;
        [Tooltip("Extra pull speed boost when tapping during LeashPull (m/s).")]
        public float leashPullTapSpeed = 1.9f;
        [Tooltip("Delay before automatic leash pull takes over if player doesn't tap (s).")]
        public float leashPullAutoDelay = 0.35f;
        [Tooltip("Distance between rider and board plug at which Mount begins (m).")]
        public float leashPullReachDist = 0.92f;
        [Tooltip("Hand-over-hand IK cycle speed (rad/s) during LeashPull.")]
        public float leashPullStrokeSpeed = 7.5f;
        [Tooltip("Duration of climbing onto the board prone and settling in (s).")]
        public float mountDuration = 0.52f;
        [Tooltip("Vertical offset of pelvis/chest above deck while prone paddling (m).")]
        public float proneHeightAboveDeck = 0.16f;

        [Header("7. Paddle & Optional Stamina Rhythm")]
        [Tooltip("Base paddle forward speed without PUMP (m/s).")]
        public float paddleBaseSpeed = 2.0f;
        [Tooltip("Maximum paddle speed while holding PUMP (m/s).")]
        public float paddlePumpSpeed = 4.6f;
        [Tooltip("Yaw turning rate while paddling prone (rad/s).")]
        public float paddleTurnRate = 2.3f;
        [Tooltip("Water drag decelerating paddle momentum (1/s).")]
        public float paddleWaterDrag = 2.6f;
        [Tooltip("Paddle arm stroke rate at base speed (rad/s).")]
        public float paddleStrokeRateBase = 5.5f;
        [Tooltip("Paddle arm stroke rate while pumping (rad/s).")]
        public float paddleStrokeRatePump = 9.2f;
        [Tooltip("Enable gentle stamina rhythm (lowers PUMP bonus slightly rather than locking out).")]
        public bool enableStaminaRhythm = true;
        [Tooltip("Stamina drain rate per second while sprinting with PUMP.")]
        public float staminaDrainRate = 0.28f;
        [Tooltip("Stamina recovery rate per second when gliding or stroking calmly.")]
        public float staminaRegenRate = 0.42f;
        [Tooltip("Minimum speed factor when stamina dips low (keeps paddling responsive, never frustrating).")]
        [Range(0.5f, 1f)] public float staminaMinFactor = 0.72f;
        [Tooltip("Auto-paddle steering rate toward shore/wave when Assist is enabled (1/s).")]
        public float autoPaddleSteerRate = 4.2f;

        [Header("8. Wave Catch, Duck-Dive & 9. Pop-Up")]
        [Tooltip("Minimum d (riderZ - crestZ) where an incoming wave can pick up the paddling surfer (m).")]
        public float catchCrestMinD = -1.6f;
        [Tooltip("Maximum d (riderZ - crestZ) where an incoming wave can pick up the paddling surfer (m).")]
        public float catchCrestMaxD = 7.5f;
        [Tooltip("Minimum cos(yaw) alignment toward shore (+Z) required to catch a wave.")]
        [Range(0f, 0.95f)] public float catchMinHeadingCos = 0.35f;
        [Tooltip("Minimum forward paddle speed (m/s) required to catch a wave cleanly.")]
        public float catchMinSpeed = 1.45f;
        [Tooltip("Maximum distance behind rider to request an incoming recovery wave so total recovery stays <= 12 s (m).")]
        public float recoveryWaveMaxWaitDist = 30f;
        [Tooltip("Minimum wave amplitude required for a catchable recovery wave.")]
        [Range(0.1f, 1f)] public float recoveryWaveMinAmp = 0.4f;
        [Tooltip("Duration of Catch acceleration glide before PopUp starts (s).")]
        public float catchDuration = 0.28f;
        [Tooltip("Duration of PopUp prone-to-stance transition (spec: 0.4 - 0.6 s).")]
        [Range(0.4f, 0.6f)] public float popUpDuration = 0.48f;
        [Tooltip("Target forward surf speed at the end of Catch/PopUp handoff to RiderController (m/s).")]
        public float catchHandoffSpeed = 7.6f;
        [Tooltip("Submerge depth when duck-diving an uncatchable passing wave (m).")]
        public float duckDiveDepth = 0.48f;
        [Tooltip("Duck-dive push-down duration (s).")]
        public float duckDiveDuration = 0.55f;

        [Header("Recovery Camera Framing (Paddle pulls back & lower)")]
        [Tooltip("Camera follow distance during Wipeout / Underwater / Surface / LeashPull (m).")]
        public float wipeCameraDistance = 5.4f;
        [Tooltip("Camera height above water during Wipeout / LeashPull (m).")]
        public float wipeCameraHeight = 1.85f;
        [Tooltip("Pulled-back camera distance during Paddle so incoming waves are clearly framed (m).")]
        public float paddleCameraDistance = 7.8f;
        [Tooltip("Lower camera height during Paddle so wave horizon/crest looms behind rider (m).")]
        public float paddleCameraHeight = 1.75f;
        [Tooltip("Side offset during Paddle camera framing (m).")]
        public float paddleCameraSideOffset = 2.8f;
        [Tooltip("Look-behind bias toward incoming waves during Paddle (m toward -Z).")]
        public float paddleCameraWaveLookBack = 3.2f;

        private void OnValidate()
        {
            maxRecoverySeconds = Mathf.Max(6f, maxRecoverySeconds);
            wipeoutMinDuration = Mathf.Max(0.1f, wipeoutMinDuration);
            wipeoutMaxDuration = Mathf.Max(wipeoutMinDuration, wipeoutMaxDuration);
            underwaterMinDuration = Mathf.Clamp(underwaterMinDuration, 0.4f, 2.5f);
            underwaterMaxDuration = Mathf.Clamp(underwaterMaxDuration, underwaterMinDuration, 3f);
            leashNodes = Mathf.Clamp(leashNodes, 12, 16);
            leashMaxLength = Mathf.Max(1.5f, leashMaxLength);
            leashConstraintIterations = Mathf.Clamp(leashConstraintIterations, 1, 8);
            popUpDuration = Mathf.Clamp(popUpDuration, 0.4f, 0.6f);
            catchDuration = Mathf.Max(0.1f, catchDuration);
            mountDuration = Mathf.Max(0.2f, mountDuration);
            paddleBaseSpeed = Mathf.Max(0.5f, paddleBaseSpeed);
            paddlePumpSpeed = Mathf.Max(paddleBaseSpeed, paddlePumpSpeed);
            diskarsyaExtraUnderwater = Mathf.Clamp(diskarsyaExtraUnderwater, 0f, 1.5f);
            diskarsyaRagdollExtraImpulse = Mathf.Max(0f, diskarsyaRagdollExtraImpulse);
            diskarsyaBoardPopSpeed = Mathf.Max(0f, diskarsyaBoardPopSpeed);
            diskarsyaTumbleMultiplier = Mathf.Max(1f, diskarsyaTumbleMultiplier);
        }
    }
}
