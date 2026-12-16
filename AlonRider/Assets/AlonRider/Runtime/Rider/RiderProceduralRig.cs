using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace AlonRider.Rider
{
    /// <summary>
    /// Drives Animation Rigging constraints (TwoBoneIK for feet &amp; hands, MultiAim for head/eyes,
    /// MultiRotation for spine twist) plus procedural surf body mechanics (knee compression, pump weight shift,
    /// hard-turn arm open, sketchy windmill, breathing &amp; sway).
    /// Runs in Update at execution order -14 (after RiderAnimator at -15, BEFORE Animator + RigBuilder evaluate)
    /// so feet stay planted on the surfboard with zero 1-frame lag.
    /// </summary>
    [DefaultExecutionOrder(-14)]
    public sealed class RiderProceduralRig : MonoBehaviour
    {
        [Header("Animation Rigging Constraints")]
        [SerializeField] private RigBuilder rigBuilder;
        [SerializeField] private Rig mainRig;
        [SerializeField] private TwoBoneIKConstraint leftFootIK;
        [SerializeField] private TwoBoneIKConstraint rightFootIK;
        [SerializeField] private TwoBoneIKConstraint leftHandIK;
        [SerializeField] private TwoBoneIKConstraint rightHandIK;
        [SerializeField] private MultiAimConstraint headAim;
        [SerializeField] private MultiAimConstraint eyeAim;
        [SerializeField] private MultiRotationConstraint spineTwist;

        [Header("IK Target Transforms")]
        [SerializeField] private Transform leftFootTarget;
        [SerializeField] private Transform rightFootTarget;
        [SerializeField] private Transform leftFootHint;
        [SerializeField] private Transform rightFootHint;
        [SerializeField] private Transform leftHandTarget;
        [SerializeField] private Transform rightHandTarget;
        [SerializeField] private Transform headLookTarget;
        [SerializeField] private Transform spineTwistTarget;

        [Header("Board & References")]
        [SerializeField] private Transform characterRoot;
        [SerializeField] private SurfboardAnchors boardAnchors;
        [SerializeField] private RiderVisualConfig config;

        private bool _goofy;
        private float _rigWeight = 1f;
        private float _footWeight = 1f;
        private float _leftHandWeight;
        private float _rightHandWeight;
        private float _headWeight = 0.85f;
        private float _spineWeight = 0.78f;

        private Vector3 _leftHandPosWS;
        private Vector3 _rightHandPosWS;
        private bool _handsInit;
        private bool _externalLeftHand;
        private Vector3 _externalLeftHandPosWS;
        private float _externalLeftHandWeight = 1f;
        private bool _externalRightHand;
        private Vector3 _externalRightHandPosWS;
        private float _externalRightHandWeight = 1f;
        private float _paddlePhase;
        private float _paddleIntensity;
        private float? _footWeightOverride;
        private float _tubeDragWeight01;

        public bool Goofy { get { return _goofy; } }
        public Vector3 TrailHandWorldPos { get { return _goofy ? _leftHandPosWS : _rightHandPosWS; } }
        public float TubeDragActive01 { get { return _tubeDragWeight01; } }
        public float PaddleStrokePhase { get { return _paddlePhase; } }
        public float PaddleIntensity { get { return _paddleIntensity; } }

        public void BindRigReferences(
            RigBuilder builder,
            Rig rig,
            TwoBoneIKConstraint lFoot,
            TwoBoneIKConstraint rFoot,
            TwoBoneIKConstraint lHand,
            TwoBoneIKConstraint rHand,
            MultiAimConstraint head,
            MultiAimConstraint eyes,
            MultiRotationConstraint spine,
            Transform lFootT,
            Transform rFootT,
            Transform lFootH,
            Transform rFootH,
            Transform lHandT,
            Transform rHandT,
            Transform lookT,
            Transform spineT,
            Transform charRoot,
            SurfboardAnchors anchors,
            RiderVisualConfig visualConfig)
        {
            rigBuilder = builder;
            mainRig = rig;
            leftFootIK = lFoot;
            rightFootIK = rFoot;
            leftHandIK = lHand;
            rightHandIK = rHand;
            headAim = head;
            eyeAim = eyes;
            spineTwist = spine;
            leftFootTarget = lFootT;
            rightFootTarget = rFootT;
            leftFootHint = lFootH;
            rightFootHint = rFootH;
            leftHandTarget = lHandT;
            rightHandTarget = rHandT;
            headLookTarget = lookT;
            spineTwistTarget = spineT;
            characterRoot = charRoot;
            boardAnchors = anchors;
            config = visualConfig;
        }

        public void SetStance(bool goofy)
        {
            _goofy = goofy;
        }

        public void SetExternalLeftHandTarget(Vector3 worldPos, bool active)
        {
            _externalLeftHand = active;
            _externalLeftHandPosWS = worldPos;
            _externalLeftHandWeight = 1f;
        }

        /// <summary>Part 5 hook: drives both hands independently (used for hand-over-hand Verlet leash pull and mount).</summary>
        public void SetExternalHandTargets(bool active, Vector3 leftWorldPos, float leftWeight, Vector3 rightWorldPos, float rightWeight)
        {
            _externalLeftHand = active;
            _externalLeftHandPosWS = leftWorldPos;
            _externalLeftHandWeight = Mathf.Clamp01(leftWeight);
            _externalRightHand = active;
            _externalRightHandPosWS = rightWorldPos;
            _externalRightHandWeight = Mathf.Clamp01(rightWeight);
        }

        /// <summary>Part 5 hook: animates alternating prone paddle strokes along the surfboard rails.</summary>
        public void SetPaddleMotion(float phaseRad, float intensity)
        {
            _paddlePhase = phaseRad;
            _paddleIntensity = Mathf.Clamp01(intensity);
        }

        /// <summary>Part 5 hook: overrides foot IK weight (e.g. smooth 0..1 ramp during PopUp).</summary>
        public void SetFootIkWeightOverride(float? weight)
        {
            _footWeightOverride = weight.HasValue ? Mathf.Clamp01(weight.Value) : (float?)null;
        }

        public void SnapHands()
        {
            _handsInit = false;
        }

        /// <summary>
        /// Called by RiderAnimator in Update (-15) so all targets are up to date before Animator/RigBuilder runs.
        /// Zero GC allocations.
        /// </summary>
        public void EvaluatePose(
            float dt,
            float simTime,
            float crouch,
            float lean,
            float speed,
            float yawRad,
            bool airborne,
            bool grabbing,
            float tubeWeight,
            float stumbleWeight,
            bool fallen,
            RiderPoseOverride poseOverride,
            Transform deckTransform,
            bool flipActive = false)
        {
            if (config == null || deckTransform == null) return;

            bool onBoard = !fallen &&
                           poseOverride != RiderPoseOverride.Swim &&
                           poseOverride != RiderPoseOverride.LeashPull;

            // ---- 1. Foot IK locked onto board foot sockets (Regular vs Goofy)
            float airFootW = flipActive ? Mathf.Max(0.95f, config.footIkWeightAir) : config.footIkWeightAir;
            float targetFootW = fallen ? config.footIkWeightBail
                : (!onBoard ? 0f
                : (airborne ? airFootW : config.footIkWeightGrounded));

            if (poseOverride == RiderPoseOverride.PronePaddle || poseOverride == RiderPoseOverride.MountProne) targetFootW = 0f;
            if (_footWeightOverride.HasValue) targetFootW = _footWeightOverride.Value;

            _footWeight = MoveWeight(_footWeight, targetFootW, 12f, dt);

            if (boardAnchors != null && leftFootTarget != null && rightFootTarget != null)
            {
                Transform frontT = _goofy ? boardAnchors.frontFootGoofy : boardAnchors.frontFootRegular;
                Transform rearT = _goofy ? boardAnchors.rearFootGoofy : boardAnchors.rearFootRegular;

                // Regular = Left foot front, Right foot rear. Goofy = Right foot front, Left foot rear.
                Transform leftSrc = _goofy ? rearT : frontT;
                Transform rightSrc = _goofy ? frontT : rearT;

                Vector3 ankleUp = deckTransform.up * config.ankleHeightAboveDeck;
                Vector3 kneePoleOffset = deckTransform.up * 0.42f + deckTransform.forward * 0.34f;
                if (leftSrc != null)
                {
                    Vector3 lPos = leftSrc.position + ankleUp;
                    leftFootTarget.SetPositionAndRotation(lPos, leftSrc.rotation);
                    if (leftFootHint != null) leftFootHint.position = lPos + kneePoleOffset;
                }
                if (rightSrc != null)
                {
                    Vector3 rPos = rightSrc.position + ankleUp;
                    rightFootTarget.SetPositionAndRotation(rPos, rightSrc.rotation);
                    if (rightFootHint != null) rightFootHint.position = rPos + kneePoleOffset;
                }
            }

            SetConstraintWeight(leftFootIK, _footWeight);
            SetConstraintWeight(rightFootIK, _footWeight);

            // ---- 2. Spine twist following rail lean
            float stanceSign = _goofy ? -1f : 1f;
            float targetSpineW = (fallen || poseOverride != RiderPoseOverride.None) ? 0f : config.spineTwistWeight;
            _spineWeight = MoveWeight(_spineWeight, targetSpineW, 10f, dt);
            if (spineTwistTarget != null && characterRoot != null)
            {
                float twistDeg = Mathf.Clamp(-lean * config.spineTwistMaxDeg + stanceSign * 14f, -45f, 45f);
                spineTwistTarget.localRotation = Quaternion.Euler(0f, twistDeg, lean * 8f);
            }
            SetConstraintWeight(spineTwist, _spineWeight);

            // ---- 3. Head / Eyes Look-At ahead of travel direction (or deck-space up/forward during backflip)
            float targetHeadW = fallen ? 0f : (flipActive ? config.headLookWeight * 0.45f : config.headLookWeight);
            _headWeight = MoveWeight(_headWeight, targetHeadW, 8f, dt);
            if (headLookTarget != null && characterRoot != null)
            {
                if (flipActive)
                {
                    Vector3 headOrigin = deckTransform.position + deckTransform.up * 1.35f;
                    headLookTarget.position = headOrigin + deckTransform.forward * (config.headLookAheadDistance * 0.5f) - deckTransform.up * 0.6f;
                }
                else
                {
                    Vector3 fwdXZ = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
                    Vector3 turnLook = deckTransform.right * (lean * 2.4f);
                    Vector3 headOrigin = characterRoot.position + characterRoot.up * 1.45f;
                    Vector3 aimPos = headOrigin + fwdXZ * config.headLookAheadDistance + turnLook;
                    if (airborne) aimPos.y -= 1.2f; // glance toward landing face
                    headLookTarget.position = aimPos;
                }
            }
            SetConstraintWeight(headAim, _headWeight);
            SetConstraintWeight(eyeAim, _headWeight);

            // ---- 4. Hand IK: balance, hard turn open, windmill, grab rail, drag in tube, or leash pull
            float hard = Mathf.Abs(lean);
            float breath = Mathf.Sin(simTime * config.breathingFrequency) * config.breathingAmplitude;
            float sway = Mathf.Sin(simTime * config.idleSwayFrequency) * config.idleSwayAmplitude * (1f - Mathf.Clamp01(speed / 8f));

            Vector3 leadNeutral = config.leadHandNeutral;
            Vector3 trailNeutral = config.trailHandNeutral;
            if (_goofy)
            {
                leadNeutral.x = -leadNeutral.x;
                trailNeutral.x = -trailNeutral.x;
            }

            // Balance offsets in deck local space
            float openOut = hard * config.hardTurnArmOpen;
            Vector3 leadLocal = leadNeutral + new Vector3(
                stanceSign * openOut + sway,
                -crouch * 0.22f + breath + (lean * stanceSign > 0f ? 0.14f * hard : -0.1f * hard),
                -crouch * 0.06f);
            Vector3 trailLocal = trailNeutral + new Vector3(
                -stanceSign * openOut - sway,
                -crouch * 0.20f - breath + (lean * stanceSign < 0f ? 0.16f * hard : -0.14f * hard),
                -crouch * 0.04f);

            // Windmill when sketchy / unbalanced
            if (stumbleWeight > 0.01f && !fallen)
            {
                float wt = simTime * config.windmillSpeed;
                float amp = config.windmillAmplitude * stumbleWeight;
                leadLocal += new Vector3(Mathf.Cos(wt) * amp * 0.5f, Mathf.Sin(wt) * amp, Mathf.Cos(wt) * amp * 0.6f);
                trailLocal += new Vector3(-Mathf.Cos(wt) * amp * 0.5f, -Mathf.Sin(wt) * amp, -Mathf.Cos(wt) * amp * 0.6f);
            }

            Vector3 wantLeftWS = deckTransform.TransformPoint(_goofy ? trailLocal : leadLocal);
            Vector3 wantRightWS = deckTransform.TransformPoint(_goofy ? leadLocal : trailLocal);
            float targetLW = flipActive ? 0.35f : config.handBalanceWeight;
            float targetRW = flipActive ? 0.35f : config.handBalanceWeight;

            // Tube trailing hand drag against wave wall (inside turn / crest side = +X in regular, -X in goofy)
            _tubeDragWeight01 = (!fallen && onBoard) ? Mathf.Clamp01(tubeWeight) : 0f;
            if (_tubeDragWeight01 > 0.02f)
            {
                Vector3 dragOff = config.tubeDragLocalOffset;
                if (_goofy) dragOff.x = -dragOff.x;
                Vector3 dragWS = deckTransform.TransformPoint(dragOff);
                if (_goofy)
                {
                    wantLeftWS = Vector3.Lerp(wantLeftWS, dragWS, _tubeDragWeight01);
                    targetLW = Mathf.Lerp(targetLW, config.handTubeDragWeight, _tubeDragWeight01);
                }
                else
                {
                    wantRightWS = Vector3.Lerp(wantRightWS, dragWS, _tubeDragWeight01);
                    targetRW = Mathf.Lerp(targetRW, config.handTubeDragWeight, _tubeDragWeight01);
                }
            }

            // Rail grab (front/inside hand grabs rail)
            if (grabbing && boardAnchors != null && !fallen)
            {
                Transform railT = _goofy ? boardAnchors.grabRailLeft : boardAnchors.grabRailRight;
                if (railT != null)
                {
                    if (_goofy)
                    {
                        wantLeftWS = railT.position;
                        targetLW = config.handGrabWeight;
                    }
                    else
                    {
                        wantRightWS = railT.position;
                        targetRW = config.handGrabWeight;
                    }
                }
            }

            // Alternating prone paddle arm strokes (Part 5)
            if (poseOverride == RiderPoseOverride.PronePaddle && !_externalLeftHand && !_externalRightHand)
            {
                float amp = Mathf.Lerp(0.18f, 0.34f, _paddleIntensity);
                float lAng = _paddlePhase;
                float rAng = _paddlePhase + Mathf.PI;
                // Orbit hands beside rails: reach forward (+Z), dip into water (-Y), pull back (-Z)
                Vector3 lLocal = new Vector3(-0.44f, 0.04f + Mathf.Sin(lAng) * 0.24f, 0.25f + Mathf.Cos(lAng) * amp);
                Vector3 rLocal = new Vector3(0.44f, 0.04f + Mathf.Sin(rAng) * 0.24f, 0.25f + Mathf.Cos(rAng) * amp);
                wantLeftWS = deckTransform.TransformPoint(lLocal);
                wantRightWS = deckTransform.TransformPoint(rLocal);
                targetLW = 0.92f;
                targetRW = 0.92f;
            }
            else
            {
                // External leash pull / mount hand overrides (Part 5)
                if (_externalLeftHand)
                {
                    wantLeftWS = _externalLeftHandPosWS;
                    targetLW = _externalLeftHandWeight;
                }
                if (_externalRightHand)
                {
                    wantRightWS = _externalRightHandPosWS;
                    targetRW = _externalRightHandWeight;
                }
                if (!_externalLeftHand && !_externalRightHand &&
                    (fallen || poseOverride == RiderPoseOverride.Swim || poseOverride == RiderPoseOverride.PopUp))
                {
                    // Let Animator clips control arms directly during bail / swim / pop-up
                    targetLW = 0f;
                    targetRW = 0f;
                }
            }

            _leftHandWeight = MoveWeight(_leftHandWeight, targetLW, config.grabBlendRate, dt);
            _rightHandWeight = MoveWeight(_rightHandWeight, targetRW, config.grabBlendRate, dt);

            if (!_handsInit)
            {
                _leftHandPosWS = wantLeftWS;
                _rightHandPosWS = wantRightWS;
                _handsInit = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-14f * dt);
                _leftHandPosWS = Vector3.Lerp(_leftHandPosWS, wantLeftWS, k);
                _rightHandPosWS = Vector3.Lerp(_rightHandPosWS, wantRightWS, k);
            }

            if (leftHandTarget != null) leftHandTarget.position = _leftHandPosWS;
            if (rightHandTarget != null) rightHandTarget.position = _rightHandPosWS;

            SetConstraintWeight(leftHandIK, _leftHandWeight);
            SetConstraintWeight(rightHandIK, _rightHandWeight);

            if (mainRig != null)
            {
                float wantRig = fallen ? 0f : 1f;
                _rigWeight = MoveWeight(_rigWeight, wantRig, 12f, dt);
                mainRig.weight = _rigWeight;
            }
        }

        private static float MoveWeight(float cur, float target, float rate, float dt)
        {
            if (dt <= 0f) return target;
            return cur + (target - cur) * (1f - Mathf.Exp(-rate * dt));
        }

        private static void SetConstraintWeight(IRigConstraint c, float w)
        {
            if (c != null) c.weight = Mathf.Clamp01(w);
        }
    }
}
