using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Every tuning number of the rider, ported 1:1 from the HTML prototype (groundStep / takeoff / airStep / land / step).
    /// Defaults ARE the prototype values; each tooltip says which prototype constant it is.
    /// Changes made in Play mode are picked up on the next fixed step.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Rider/Rider Config", fileName = "RiderConfig")]
    public sealed class RiderConfig : ScriptableObject
    {
        // ------------------------------------------------------------------ world
        [Header("World")]
        [Tooltip("Prototype G = 9.81.")] public float gravity = 9.81f;
        [Tooltip("In the air gravity is G * this (prototype GA = G * 0.85).")] public float airGravityScale = 0.85f;

        // ------------------------------------------------------------------ respawn
        [Header("Respawn / start (prototype reset())")]
        [Tooltip("Metres in front of the crest line (prototype 4.2).")] public float respawnDistance = 4.2f;
        [Tooltip("Heading after a reset, radians (prototype 1.3).")] public float respawnYaw = 1.3f;
        [Tooltip("Speed after a reset, m/s (prototype 8.5).")] public float respawnSpeed = 8.5f;
        [Tooltip("The peel line is put this many metres behind the rider (prototype 14).")] public float respawnPeelBehind = 14f;

        // ------------------------------------------------------------------ face / gradient
        [Header("Wave face")]
        [Tooltip("face = exp(-((d - center) / width)^2). Prototype center 3.")] public float faceCenter = 3f;
        [Tooltip("Prototype width 4.")] public float faceWidth = 4f;
        [Tooltip("When rel (x - peel) is below this the face is weaker (prototype -3).")] public float faceBehindPeelRel = -3f;
        [Tooltip("Face factor behind the peel (prototype 0.3).")] public float faceBehindPeelFactor = 0.3f;
        [Tooltip("Surface-gradient acceleration multiplier (prototype 1.1).")] public float gradientAccelScale = 1.1f;
        [Tooltip("Extra acceleration from the face (prototype 1.4).")] public float faceAccel = 1.4f;

        // ------------------------------------------------------------------ carry / broken
        [Header("Carry and foam factor")]
        [Tooltip("carry = smoothstep(a, b, d) * (1 - smoothstep(c, e, d)). Prototype -11, -4, 11, 18.")]
        public float carryBackStart = -11f;
        public float carryBackEnd = -4f;
        public float carryFrontStart = 11f;
        public float carryFrontEnd = 18f;
        [Tooltip("broken = (1 - smoothstep(start, end, rel)) * ... Prototype -6 .. 1.")] public float brokenRelStart = -6f;
        public float brokenRelEnd = 1f;
        [Tooltip("For d > pocket center: 1 - amount * smoothstep(start, end, d). Prototype 5, 14, 0.5.")] public float brokenFaceFadeStart = 5f;
        public float brokenFaceFadeEnd = 14f;
        public float brokenFaceFadeAmount = 0.5f;
        [Tooltip("For d <= center: exp(-((d - center) / width)^2). Prototype 2 and 3.6.")] public float brokenPocketCenter = 2f;
        public float brokenPocketWidth = 3.6f;

        // ------------------------------------------------------------------ rail
        [Header("Rail / steering")]
        [Tooltip("Lean rate with no steering (prototype 6.5).")] public float railCenterRate = 6.5f;
        [Tooltip("Lean rate when reversing direction (prototype 9).")] public float railSwitchRate = 9f;
        [Tooltip("Lean rate while holding / building a turn (prototype 4.2).")] public float railHoldRate = 4.2f;
        [Tooltip("Snap needs stall + lean above this (prototype 0.55).")] public float snapMinLean = 0.55f;
        [Tooltip("and speed above this (prototype 6.5).")] public float snapMinSpeed = 6.5f;
        [Tooltip("Cap of the yaw rate, rad/s (prototype 2.7).")] public float turnRateMax = 2.7f;
        [Tooltip("yaw rate cap = budget / max(speed, floor). Prototype 19 and 5.")] public float turnSpeedBudget = 19f;
        public float turnSpeedFloor = 5f;
        [Tooltip("Turn rate is scaled by clamp(speed / ref, min, 1). Prototype 3.5 and 0.4.")] public float turnLowSpeedRef = 3.5f;
        public float turnLowSpeedMin = 0.4f;
        [Tooltip("yaw rate ~ lean^exponent (prototype 1.25).")] public float leanExponent = 1.25f;
        [Tooltip("Snap turns this much faster (prototype 1.65).")] public float snapTurnMultiplier = 1.65f;
        [Tooltip("Share of the turn the momentum follows (prototype 0.9, 0.5 while snapping).")] public float momentumFollow = 0.9f;
        public float snapMomentumFollow = 0.5f;
        [Tooltip("Sideways velocity damping: base + perLean * lean (prototype 3.4 + 3 * hard, 1.7 while snapping).")] public float sidewaysDamping = 3.4f;
        public float sidewaysDampingPerLean = 3f;
        public float sidewaysDampingSnap = 1.7f;

        // ------------------------------------------------------------------ speed
        [Header("Speed, pump, drag")]
        [Tooltip("Prototype clamp(vf, -2.5, 19).")] public float minForwardSpeed = -2.5f;
        public float maxForwardSpeed = 19f;
        [Tooltip("PUMP: base + faceBonus * face (prototype 1.2 + 2.2 * face).")] public float pumpAccel = 1.2f;
        public float pumpFaceAccel = 2.2f;
        [Tooltip("Stall brakes when forward speed is above this (prototype 2) by 5.5 (3 while snapping).")] public float stallBrakeMinSpeed = 2f;
        public float stallBrake = 5.5f;
        public float stallBrakeSnap = 3f;
        [Tooltip("Drag = linear * v + quadratic * v|v| + turn * lean * v (prototype 0.12, 0.021, 0.035).")] public float dragLinear = 0.12f;
        public float dragQuadratic = 0.021f;
        public float dragTurn = 0.035f;
        [Tooltip("Foam drag: broken * v * this (prototype 1.7).")] public float foamDrag = 1.7f;
        [Tooltip("Extra drag while slammed (prototype 2).")] public float slamDrag = 2f;

        // ------------------------------------------------------------------ tricks
        [Header("Ground tricks")]
        [Tooltip("Bottom turn: nose going up, d above, speed above, lean above; accel while held; trigger time; points. Prototype 3.4 / 6.5 / 0.5 / 2.8 / 0.25 / 100.")]
        public float bottomTurnMinD = 3.4f;
        public float bottomTurnMinSpeed = 6.5f;
        public float bottomTurnMinLean = 0.5f;
        public float bottomTurnAccel = 2.8f;
        public float bottomTurnTime = 0.25f;
        public int bottomTurnPoints = 100;
        [Tooltip("Top turn / snap: nose going down, d below, speed above, lean above, accel, trigger time. Prototype 2.2 / 6 / 0.5 / 1.3 / 0.16, 150 points (250 for Snap).")]
        public float topTurnMaxD = 2.2f;
        public float topTurnMinSpeed = 6f;
        public float topTurnMinLean = 0.5f;
        public float topTurnAccel = 1.3f;
        public float topTurnTime = 0.16f;
        public int topTurnPoints = 150;
        public int snapPoints = 250;
        [Tooltip("Cutback: heading sin below threshold and speed above arms it for 'window' seconds; returning with sin above and rel above gives a boost. Prototype -0.35 / 4 / 4 s / 0.5 / -4 / +1.8 / 300 points.")]
        public float cutbackSinThreshold = -0.35f;
        public float cutbackMinSpeed = 4f;
        public float cutbackWindow = 4f;
        public float cutbackReturnSin = 0.5f;
        public float cutbackMinRel = -4f;
        public float cutbackBoost = 1.8f;
        public int cutbackPoints = 300;
        [Tooltip("Pump rhythm: alternating sides within the window on the face gives a boost. Prototype lean 0.35 / 1.3 s / face 0.45 / +0.9.")]
        public float rhythmLean = 0.35f;
        public float rhythmWindow = 1.3f;
        public float rhythmMinFace = 0.45f;
        public float rhythmBoost = 0.9f;

        // ------------------------------------------------------------------ falls
        [Header("Falls")]
        [Tooltip("Behind the crest: Back below this d (prototype -10).")] public float fallBackD = -10f;
        [Tooltip("In front: Front above this d (prototype 17).")] public float fallFrontD = 17f;
        [Tooltip("Foam: rel below this and d above fallFoamMinD (prototype -9 and -4).")] public float fallFoamRel = -9f;
        public float fallFoamMinD = -4f;
        [Tooltip("Seconds before a respawn after a fall (prototype 2.2, 3.1 for Slam and Foam).")] public float holdTime = 2.2f;
        public float holdTimeHard = 3.1f;
        [Tooltip("Chill mode: |d| above this respawns on the wave (prototype 70).")] public float chillLostDistance = 70f;

        // ------------------------------------------------------------------ launch
        [Header("Launch / jump")]
        [Tooltip("canLaunch: d below, above; w below; speed above; broken below. Prototype 3.0 / -2.5 / -1.0 / 5.8 / 0.35.")]
        public float launchMaxD = 3f;
        public float launchMinD = -2.5f;
        public float launchMaxW = -1f;
        public float launchMinSpeed = 5.8f;
        public float launchMaxBroken = 0.35f;
        [Tooltip("Prototype 0.18 s: a press shortly before the launch zone still launches.")] public float jumpBuffer = 0.18f;
        [Tooltip("NEW (not in the prototype): a press up to this long AFTER the launch conditions lapsed still counts. 0 = exact prototype.")]
        public float coyoteTime = 0.10f;

        // ------------------------------------------------------------------ air
        [Header("Air (takeoff, airStep, land)")]
        [Tooltip("Small hop vertical speed (prototype 2.7).")] public float smallHopVy = 2.7f;
        [Tooltip("Big air vy = clamp(base + (-w) * perW, min, max). Prototype 3.4, 0.4, 4.2, 7.")] public float bigVyBase = 3.4f;
        public float bigVyPerW = 0.4f;
        public float bigVyMin = 4.2f;
        public float bigVyMax = 7f;
        [Tooltip("Big air keeps the lateral speed: u = max(|u| * keep, minU) when assist is on or u > threshold. Prototype 0.95 / 7.8 / -2.5.")]
        public float bigSpeedKeep = 0.95f;
        public float bigMinU = 7.8f;
        public float bigKeepUThreshold = -2.5f;
        [Tooltip("Landing prediction: aim at d = target after T seconds, T initial and iterations. Prototype 2.5 / 1.1 / 3.")]
        public float landTargetD = 2.5f;
        public float landInitialT = 1.1f;
        [Range(1, 8)] public int landIterations = 3;
        [Tooltip("Prototype behaviour = true: the water is sampled at crest + waveSpeed * T + 2.5 on the CURRENT water (so about d = 2.5 + 6T). " +
                 "False samples at d = 2.5 which is what the rider will really meet. Left on for exact parity.")]
        public bool landPredictAddsWaveTravel = true;
        [Tooltip("Spin speed from steering in the air, rad/s (prototype 5.4).")] public float spinRate = 5.4f;
        [Tooltip("Lean in the air follows spin * this at this rate (prototype 0.45, 5).")] public float airLeanFromSpin = 0.45f;
        public float airLeanRate = 5f;
        [Tooltip("Assist re-aligns a big air with its travel direction at this rate (prototype 5).")] public float airAlignRate = 5f;
        [Tooltip("Grab starts after this many seconds in the air (prototype 0.12) and counts as a grab trick above 0.35 s.")]
        public float grabMinAirT = 0.12f;
        public float grabTrickMin = 0.35f;
        [Tooltip("Landing yaw error (rad): above sketchy = wobbly landing (speed x penalty), above slam = wipeout. Prototype 0.95 / 1.4 / 0.6 / clean 0.94.")]
        public float sketchyYawError = 0.95f;
        public float slamYawError = 1.4f;
        public float sketchyPenalty = 0.6f;
        public float cleanPenalty = 0.94f;
        [Tooltip("Spin above this (rad) counts as 360s (prototype 5).")] public float spinMinForTurn = 5f;
        [Tooltip("Air points = base + airTime * perSecond + 360s * spin + grabSeconds * grab. Prototype 300 / 250 / 500 / 180. Mini grab 80.")]
        public int airPoints = 300;
        public int airPointsPerSecond = 250;
        public int spinPoints = 500;
        public int grabPointsPerSecond = 180;
        public int miniGrabPoints = 80;

        // ------------------------------------------------------------------ tube
        [Header("Tube")]
        [Tooltip("In the tube: rel between, d between, speed above. Prototype 1.2..9.5, 0.7..3.2, 6.5.")]
        public float tubeMinRel = 1.2f;
        public float tubeMaxRel = 9.5f;
        public float tubeMinD = 0.7f;
        public float tubeMaxD = 3.2f;
        public float tubeMinSpeed = 6.5f;
        [Tooltip("Time credit starts after this many seconds (prototype 0.5).")] public float tubeCreditAfter = 0.5f;
        [Tooltip("A Tube trick is reported on exit when the time is above this (prototype 1.2), points = seconds * perSecond (160).")]
        public float tubeTrickAfter = 1.2f;
        public int tubePointsPerSecond = 160;
        [Tooltip("Prototype: any wave. Part 1 marks only Large waves as tube capable; turn this on to follow that.")]
        public bool tubeNeedsCapableWave = false;
        [Tooltip("Rate of the smoothed tube amount used by camera / audio effects (prototype 5).")] public float tubeBlendRate = 5f;

        // ------------------------------------------------------------------ assist / autopilot
        [Header("Assist and autopilot")]
        [Tooltip("assistYaw = base + clamp((d - center) * gain, min, max). Prototype PI/2, 3.4, 0.2, -0.55, 0.65.")]
        public float assistYawBase = 1.5707964f;
        public float assistYawCenter = 3.4f;
        public float assistYawGain = 0.2f;
        public float assistYawMin = -0.55f;
        public float assistYawMax = 0.65f;
        [Tooltip("While not steering, yaw is pulled toward assistYaw at this rate when the error is below maxError (prototype 0.9 / 1.25).")]
        public float assistRate = 0.9f;
        public float assistMaxError = 1.25f;
        [Tooltip("Anti-foam: when d is below and the board points back (cos below), pull toward +-target yaw. Prototype 0.9 / -0.15 / 0.8 / rate 3.")]
        public float assistFoamD = 0.9f;
        public float assistFoamCos = -0.15f;
        public float assistFoamYaw = 0.8f;
        public float assistFoamRate = 3f;
        [Tooltip("Autopilot: turn = clamp(error * gain), pump while rel below, stall while rel above. Prototype 1.8 / 13 / 26.")]
        public float autopilotGain = 1.8f;
        public float autopilotPumpBelowRel = 13f;
        public float autopilotStallAboveRel = 26f;

        // ------------------------------------------------------------------ chill
        [Header("Chill mode (prototype CHILL)")]
        public float chillPump = 7.5f;
        public float chillDragLinear = 0.08f;
        public float chillDragQuadratic = 0.009f;
        public float chillDragTurn = 0.02f;
        public float chillMaxSpeed = 28f;
        public float chillFoamDrag = 0.4f;
        public float chillRampTime = 0.8f;
        public float chillTurnSpeed = 30f;

        // ------------------------------------------------------------------ slow motion
        [Header("Big-air slow motion (prototype loop())")]
        [Tooltip("Time scale at the top of a big air (prototype 0.55).")] [Range(0.1f, 1f)] public float slowMoScale = 0.55f;
        [Tooltip("Starts after this many seconds in the air (prototype 0.22) and ends when vy falls below the value (prototype -3.2).")]
        public float slowMoMinAirT = 0.22f;
        public float slowMoMaxFallVy = -3.2f;
        [Tooltip("Critically damped transition time (s). Gives an ease in AND ease out.")] public float slowMoSmoothTime = 0.15f;

        // ------------------------------------------------------------------ visuals
        [Header("Board / visual smoothing")]
        [Tooltip("Board follows the water with a damped spring. Natural frequency in Hz.")] public float boardSpringFrequency = 4.5f;
        [Tooltip("Damping ratio. 1 = no overshoot, 0.6 = about 9% overshoot.")] [Range(0.2f, 1.5f)] public float boardSpringDamping = 0.62f;
        [Tooltip("Roll from lean, radians per unit lean (prototype tilt.rotation.z = -lean * 0.68).")] public float railRoll = 0.68f;
        [Tooltip("Rate of the roll smoothing (prototype 10).")] public float railRollRate = 10f;
        [Tooltip("Water-contact bob (prototype 0.012 at 13 rad/s; foam shake 0.08 at 37 rad/s).")] public float rideBobAmplitude = 0.012f;
        public float rideBobFrequency = 13f;
        public float foamShakeAmplitude = 0.08f;
        public float foamShakeFrequency = 37f;
        [Tooltip("Board sits this far above the water (prototype 0.01).")] public float boardLift = 0.01f;
        [Tooltip("Distance of the two samples used for board pitch (prototype 0.75).")] public float boardPitchSample = 0.75f;
        [Tooltip("In the air the nose follows vy: pitch = clamp(vy * k, -max, max). Prototype 0.075 / 0.5.")] public float airPitchPerVy = 0.075f;
        public float airPitchMax = 0.5f;

        // ------------------------------------------------------------------ input
        [Header("Input")]
        [Tooltip("Analog values below this are 0.")] [Range(0f, 0.5f)] public float analogDeadzone = 0.08f;
        [Tooltip("Shapes |analog| after the deadzone (x 0..1, y 0..1). Default is linear.")] public AnimationCurve analogCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [Tooltip("Seconds for the analog steer to build up (critically damped). 0 = instant.")] public float analogAttack = 0.05f;
        [Tooltip("Seconds for the analog steer to return toward 0 / reverse. 0 = instant.")] public float analogRelease = 0.08f;
        [Tooltip("Smooth keyboard / pad buttons too. Off = exact prototype (keys are instant, the rail lean already smooths them).")]
        public bool smoothDigitalSteer = false;
        [Tooltip("Drag-to-steer: finger travel for full lock, centimetres (prototype 80 CSS px about 2.1 cm).")] public float dragRangeCm = 2.1f;
        [Tooltip("Fraction of the range that is ignored at the start of a drag.")] [Range(0f, 0.5f)] public float dragDeadzone = 0.06f;
        [Tooltip("Multiplier on the drag (1 = prototype).")] public float dragSensitivity = 1f;
        [Tooltip("Shapes normalised drag input [0..1] for finer center precision without losing full lock.")]
        public AnimationCurve dragCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [Header("Touch layout (dp, like the prototype's CSS px)")]
        public float padWidthDp = 70f;
        public float padHeightDp = 62f;
        public float padGapDp = 10f;
        public float padMarginDp = 16f;
        [Tooltip("Scale of every pad (1 = prototype size).")] public float padScale = 1f;

        // ------------------------------------------------------------------ Part 6: Backflip & landing risk
        [Header("Part 6: Backflip & Landing Risk")]
        [Tooltip("Base backflip pitch rate around rider local X axis (rad/s, spec ~6.5-8).")]
        public float flipBaseRate = 6.5f;
        [Tooltip("Extra rotation speed multiplier added each time FLIP is pressed again mid-flip.")]
        public float flipBoostPerPress = 0.28f;
        [Tooltip("Maximum speed multiplier achievable by tapping FLIP repeatedly.")]
        public float flipMaxSpeedBoost = 1.65f;
        [Tooltip("Extra airtime margin (s) beyond completing 360 deg required to arm the FLIP pad.")]
        public float flipMinSafetyMargin = 0.16f;
        [Tooltip("Disable backflip availability on Small waves (bigger waves allow flips).")]
        public bool flipBlockSmallWaves = true;
        [Tooltip("Maximum pitch error (degrees vs surface normal) for CLEAN landing when Assist is OFF.")]
        public float flipCleanPitchStrictDeg = 25f;
        [Tooltip("Maximum pitch error (degrees vs surface normal) for CLEAN landing when Assist is ON.")]
        public float flipCleanPitchAssistDeg = 35f;
        [Tooltip("Maximum pitch error (degrees vs surface normal) for SKETCHY landing ('Muntik na!'). Above this = Diskarsya.")]
        public float flipSketchyPitchDeg = 55f;
        [Tooltip("Gentle rotation speed multiplier in the final 25% of a rotation when Assist is ON.")]
        [Range(0.15f, 1f)] public float flipAssistLast25Scale = 0.45f;
        [Tooltip("Gentle upright settle multiplier just past 360 deg when Assist is ON (helps stick clean landings).")]
        [Range(0.1f, 1f)] public float flipAssistUprightScale = 0.24f;
        [Tooltip("Base points for a clean backflip (multiplied by combo x wave size multiplier).")]
        public int flipBasePoints = 1500;
        [Tooltip("Extra base points added when a grab is performed during the backflip.")]
        public int flipGrabBonusPoints = 400;
        [Tooltip("Forward speed boost (m/s) awarded on a CLEAN backflip landing.")]
        public float flipCleanSpeedBoost = 2.2f;
        [Tooltip("Speed multiplier applied on a SKETCHY backflip landing ('Muntik na!').")]
        [Range(0.25f, 1f)] public float flipSketchySpeedPenalty = 0.58f;
        [Tooltip("Fraction of current combo chain retained after a SKETCHY backflip landing (1 = no drop, 0.5 = half).")]
        [Range(0f, 1f)] public float flipSketchyChainKeep = 0.5f;
        [Tooltip("Mild slow-motion time scale while flipping (1 = normal time).")]
        [Range(0.2f, 1f)] public float flipSlowMoScale = 0.48f;
        [Tooltip("Extra ragdoll separation impulse (m/s) on a violent Diskarsya crash.")]
        public float flipCrashRagdollImpulse = 10.5f;
        [Tooltip("Extra board pop speed (m/s) on Diskarsya so rider and board separate visibly.")]
        public float flipCrashBoardPopSpeed = 4.2f;
        [Tooltip("Extra underwater hold duration (s) added on a violent Diskarsya wipeout.")]
        public float flipCrashExtraUnderwater = 0.65f;
        [Tooltip("Allow optional downward swipe gesture in air to trigger/speed up backflip.")]
        public bool flipSwipeEnabled = true;
        [Tooltip("Downward swipe distance (cm) required to trigger a backflip gesture.")]
        public float flipSwipeThresholdCm = 1.15f;

        [ContextMenu("Apply Part 7 Input Feel Tuning")]
        public void ApplyPart7InputFeelTuning()
        {
            analogDeadzone = 0.08f;
            analogCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0.55f, 0.55f),
                new Keyframe(0.45f, 0.34f, 1.0f, 1.0f),
                new Keyframe(1f, 1f, 1.35f, 1.35f));
            dragDeadzone = 0.06f;
            dragRangeCm = 2.1f;
            dragCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0.6f, 0.6f),
                new Keyframe(0.40f, 0.30f, 0.95f, 0.95f),
                new Keyframe(0.75f, 0.72f, 1.25f, 1.25f),
                new Keyframe(1f, 1f, 1.1f, 1.1f));
            analogAttack = 0.045f;
            analogRelease = 0.075f;
            jumpBuffer = 0.18f;
            coyoteTime = 0.11f;
        }

        [ContextMenu("Apply Part 8 Balance Pass")]
        public void ApplyPart8Balance()
        {
            ApplyPart7InputFeelTuning();
            flipBaseRate = 6.75f;
            flipBoostPerPress = 0.30f;
            flipMaxSpeedBoost = 1.70f;
            flipMinSafetyMargin = 0.15f;
            flipCleanPitchStrictDeg = 25f;
            flipCleanPitchAssistDeg = 35f;
            flipSketchyPitchDeg = 55f;
            flipBasePoints = 1500;
            flipGrabBonusPoints = 400;
            flipCleanSpeedBoost = 2.4f;
            flipSlowMoScale = 0.50f;
            OnValidate();
        }

        [ContextMenu("Reset To Prototype Values")]
        public void ResetToPrototypeValues()
        {
            var fresh = CreateInstance<RiderConfig>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(fresh), this);
            analogCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            dragCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            DestroyImmediate(fresh);
        }

        private void OnValidate()
        {
            gravity = Mathf.Max(0.1f, gravity);
            airGravityScale = Mathf.Max(0.05f, airGravityScale);
            jumpBuffer = Mathf.Max(0f, jumpBuffer);
            coyoteTime = Mathf.Max(0f, coyoteTime);
            landIterations = Mathf.Clamp(landIterations, 1, 8);
            flipBaseRate = Mathf.Clamp(flipBaseRate, 3f, 14f);
            flipBoostPerPress = Mathf.Max(0f, flipBoostPerPress);
            flipMaxSpeedBoost = Mathf.Max(1f, flipMaxSpeedBoost);
            flipMinSafetyMargin = Mathf.Max(0f, flipMinSafetyMargin);
            flipCleanPitchStrictDeg = Mathf.Clamp(flipCleanPitchStrictDeg, 5f, 45f);
            flipCleanPitchAssistDeg = Mathf.Clamp(flipCleanPitchAssistDeg, flipCleanPitchStrictDeg, 50f);
            flipSketchyPitchDeg = Mathf.Clamp(flipSketchyPitchDeg, flipCleanPitchAssistDeg + 5f, 89f);
            flipSwipeThresholdCm = Mathf.Max(0.3f, flipSwipeThresholdCm);
            if (analogCurve == null) analogCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            if (dragCurve == null) dragCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        }
    }
}
