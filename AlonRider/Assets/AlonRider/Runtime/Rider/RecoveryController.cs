using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using AlonRider.Ocean;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace AlonRider.Rider
{
    public enum RecoveryPhase : byte
    {
        Ride = 0,
        Wipeout = 1,
        Underwater = 2,
        Surface = 3,
        LeashPull = 4,
        Mount = 5,
        Paddle = 6,
        Catch = 7,
        PopUp = 8
    }

    /// <summary>
    /// Part 5 complete recovery cycle used in BOTH Chill and Score modes:
    /// Ride -> Wipeout (ragdoll) -> Underwater (URP volume + bubbles + audio low-pass) -> Surface (gasp)
    /// -> LeashPull (Verlet rope hand-over-hand IK) -> Mount (prone onto board) -> Paddle (alternating strokes + Assist auto-paddle)
    /// -> Catch ("Huli mo!" wave pickup or duck-dive) -> PopUp (0.4-0.6 s transition) -> Ride (seamless handoff).
    /// Runs at execution order -25 (before RiderView -20, RiderAnimator -15, RiderRagdoll -12, RiderLeash -5, RiderTestCamera +100).
    /// Zero per-frame GC allocations.
    /// </summary>
    [DefaultExecutionOrder(-25)]
    [DisallowMultipleComponent]
    public sealed class RecoveryController : MonoBehaviour
    {
        [Header("References (auto-found if empty)")]
        [SerializeField] private RecoveryConfig config;
        [SerializeField] private RiderController rider;
        [SerializeField] private RiderView view;
        [SerializeField] private WaveManager waves;
        [SerializeField] private RiderAnimator riderAnimator;
        [SerializeField] private RiderRagdoll ragdoll;
        [SerializeField] private RiderLeash leash;
        [SerializeField] private RecoveryUnderwaterFx underwaterFx;

        [Header("State (Read Only)")]
        [SerializeField] private RecoveryPhase _phase = RecoveryPhase.Ride;

        private RecoveryPhase _prevPhase = RecoveryPhase.Ride;
        private RiderFallState _fallKind;
        private bool _gameOverDue;
        private bool _gameOverSignaled;

        private float _phaseTimer;
        private float _elapsedTotal;
        private float _underwaterDuration = 1.0f;
        private float _tapBoost = 1f;
        private bool _gasped;
        private float _pullCycle;
        private float _paddlePhase;
        private float _stamina01 = 1f;
        private float _duckDiveTimer;
        private int _catchWaveSlot = -1;
        private float _catchGlideSpeed;

        // Floating surfboard physics
        private Vector3 _boardPos;
        private Vector3 _boardVel;
        private Quaternion _boardRot = Quaternion.identity;
        private float _boardYaw;
        private float _boardRoll;
        private float _boardPitch;
        private float _boardTumbleSpinRoll;
        private float _boardTumbleSpinPitch;

        // Surfer swim / mount / popup kinematics
        private Vector3 _surferPos;
        private Quaternion _surferRot = Quaternion.identity;
        private float _surferYaw;
        private Vector3 _mountStartLocalPos;
        private Quaternion _mountStartLocalRot = Quaternion.identity;
        private uint _rngState = 0x9E3779B9u;
        private bool _subscribedSplash;
        private bool _subscribedStandalone;
        private bool _drivenByGameManager;
        private bool _ownsRuntimeConfig;

        // ---- Public read-only state
        public RecoveryPhase Phase { get { return _phase; } }
        public bool IsRecovering { get { return _phase != RecoveryPhase.Ride; } }
        public float PhaseTimer { get { return _phaseTimer; } }
        public float ElapsedTotal { get { return _elapsedTotal; } }
        public float Stamina01 { get { return _stamina01; } }
        public RecoveryConfig Config { get { return config; } }
        public Vector3 BoardWorldPosition { get { return _boardPos; } }
        public Vector3 RiderWorldPosition { get { return ragdoll != null && ragdoll.IsActive ? ragdoll.HipsWorldPosition : _surferPos; } }
        public bool AutoPaddleActive { get { return _phase == RecoveryPhase.Paddle && rider != null && rider.Assist; } }
        public bool TapSpeedBoostActive { get { return _tapBoost > 1.08f; } }

        /// <summary>0..1 blend weight for Wipeout/Underwater/Surface/LeashPull camera framing.</summary>
        public float CameraWipeWeight { get; private set; }
        /// <summary>0..1 blend weight for pulled-back &amp; low Paddle camera framing showing incoming waves.</summary>
        public float CameraPaddleWeight { get; private set; }

        public event Action<RecoveryPhase, RecoveryPhase> PhaseChanged;
        public event Action OnGameOverDue;
        public event Action OnWaveCaught;
        public event Action OnRecoveryComplete;
        public event Action<Vector3, float> OnSplash;

        /// <summary>Pure helper mapping impact speed (m/s) into [underwaterMinDuration, underwaterMaxDuration].</summary>
        public static float ComputeUnderwaterDuration(float impactSpeed, RecoveryConfig cfg)
        {
            float minD = cfg != null ? cfg.underwaterMinDuration : 0.8f;
            float maxD = cfg != null ? cfg.underwaterMaxDuration : 1.6f;
            float refSpd = cfg != null ? Mathf.Max(1f, cfg.underwaterImpactSpeedRef) : 13f;
            float t = Mathf.Clamp01((impactSpeed - 3f) / Mathf.Max(1f, refSpd - 3f));
            return Mathf.Lerp(minD, maxD, t);
        }

        public void BindReferences(
            RecoveryConfig recoveryConfig,
            RiderController riderCtrl,
            RiderView riderView,
            WaveManager waveMgr,
            RiderAnimator anim,
            RiderRagdoll riderRagdoll,
            RiderLeash riderLeash,
            RecoveryUnderwaterFx fx)
        {
            config = recoveryConfig;
            rider = riderCtrl;
            view = riderView;
            waves = waveMgr;
            riderAnimator = anim;
            ragdoll = riderRagdoll;
            leash = riderLeash;
            underwaterFx = fx;
            EnsureInitialized();
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<RecoveryConfig>();
                _ownsRuntimeConfig = true;
            }
            if (rider == null) rider = RiderFind.First<RiderController>();
            if (view == null) view = RiderFind.First<RiderView>();
            if (waves == null) waves = RiderFind.First<WaveManager>();
            if (riderAnimator == null && view != null) riderAnimator = view.CharacterAnimator;
            if (riderAnimator == null) riderAnimator = RiderFind.First<RiderAnimator>();
            if (ragdoll == null && riderAnimator != null) ragdoll = riderAnimator.GetComponentInChildren<RiderRagdoll>(true);
            if (ragdoll == null) ragdoll = RiderFind.First<RiderRagdoll>();
            if (leash == null && riderAnimator != null) leash = riderAnimator.Leash;
            if (leash == null) leash = RiderFind.First<RiderLeash>();
            if (underwaterFx == null) underwaterFx = GetComponent<RecoveryUnderwaterFx>();
            if (underwaterFx == null) underwaterFx = RiderFind.First<RecoveryUnderwaterFx>();

            if (ragdoll != null) ragdoll.SetConfig(config);
            if (leash != null) leash.SetRecoveryConfig(config);
        }

        public void MarkDrivenByGameManager()
        {
            _drivenByGameManager = true;
            if (_subscribedStandalone && rider != null)
            {
                rider.OnWipeout -= HandleStandaloneWipeout;
                _subscribedStandalone = false;
            }
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (riderAnimator != null) riderAnimator.ExternalWipeControl = true;
            if (ragdoll != null && !_subscribedSplash)
            {
                ragdoll.OnWaterSplash += HandleRagdollSplash;
                _subscribedSplash = true;
            }
            if (!_drivenByGameManager && rider != null && !_subscribedStandalone)
            {
                rider.OnWipeout += HandleStandaloneWipeout;
                _subscribedStandalone = true;
            }
        }

        private void OnDisable()
        {
            if (riderAnimator != null) riderAnimator.ExternalWipeControl = false;
            if (ragdoll != null && _subscribedSplash)
            {
                ragdoll.OnWaterSplash -= HandleRagdollSplash;
                _subscribedSplash = false;
            }
            if (_subscribedStandalone && rider != null)
            {
                rider.OnWipeout -= HandleStandaloneWipeout;
                _subscribedStandalone = false;
            }
        }

        private void HandleStandaloneWipeout(RiderFallState fall)
        {
            if (_drivenByGameManager || _phase != RecoveryPhase.Ride) return;
            if (rider != null && rider.Mode == RiderRunMode.Demo) return;
            BeginRecovery(fall, false, rider != null && rider.State.lastLandDiskarsya);
        }

        private void OnDestroy()
        {
            if (_ownsRuntimeConfig && config != null) Destroy(config);
        }

        private void HandleRagdollSplash(Vector3 pos, float strength)
        {
            if (underwaterFx != null) underwaterFx.TriggerSplash(pos, strength);
            if (OnSplash != null) OnSplash(pos, strength);
        }

        // ------------------------------------------------------------------ Public Cycle Control
        /// <summary>
        /// Starts the full Part 5 wipeout-to-ride recovery cycle.
        /// Used by GameManager (and standalone in Part 5/6 test scenes when GameManager isn't present).
        /// </summary>
        public void BeginRecovery(RiderFallState fall, bool gameOverAfterSurface)
        {
            BeginRecovery(fall, gameOverAfterSurface, rider != null && rider.State.lastLandDiskarsya);
        }

        /// <summary>
        /// Starts the recovery cycle with an explicit Diskarsya violent backflip-crash override
        /// (rider &amp; board separate with strong ragdoll impulse, big splash, longer underwater hold).
        /// </summary>
        public void BeginRecovery(RiderFallState fall, bool gameOverAfterSurface, bool isDiskarsya)
        {
            EnsureInitialized();
            if (rider == null || !rider.IsReady) return;

            _fallKind = fall;
            _gameOverDue = gameOverAfterSurface;
            _gameOverSignaled = false;
            _elapsedTotal = 0f;
            _phaseTimer = 0f;
            _tapBoost = 1f;
            _gasped = false;
            _pullCycle = 0f;
            _paddlePhase = 0f;
            _stamina01 = 1f;
            _duckDiveTimer = 0f;
            _catchWaveSlot = -1;

            RiderState s = rider.State;
            rider.SimSuspended = true;

            float waveSpd = rider.LastWave.valid ? rider.LastWave.speed : 6f;
            Vector3 riderVel = new Vector3(s.u, s.vy, s.w + s.carry * waveSpd);
            float impactBoost = fall == RiderFallState.Slam ? 4.2f : (fall == RiderFallState.Foam ? 2.6f : 0.8f);
            if (isDiskarsya) impactBoost += 4.5f;
            _underwaterDuration = ComputeUnderwaterDuration(riderVel.magnitude + impactBoost, config);
            if (isDiskarsya)
                _underwaterDuration = Mathf.Min(2.4f, _underwaterDuration + config.diskarsyaExtraUnderwater);

            // Board starting state at wipeout moment
            _boardPos = view != null && view.Board != null ? view.Board.position : new Vector3(s.x, s.y, s.z);
            _boardYaw = view != null ? view.VisualYaw : s.yaw;
            _boardRot = view != null && view.Board != null ? view.Board.rotation : Quaternion.Euler(0f, _boardYaw * Mathf.Rad2Deg, 0f);
            float r1 = NextRand() - 0.5f;
            float r2 = NextRand() - 0.5f;
            float popSide = r1 >= 0f ? 1f : -1f;
            if (isDiskarsya)
            {
                _boardVel = new Vector3(
                    riderVel.x * 0.45f - popSide * config.diskarsyaBoardPopSpeed,
                    Mathf.Max(2.2f, config.diskarsyaBoardPopSpeed),
                    riderVel.z * 0.45f - 2.2f);
                _boardTumbleSpinRoll = -popSide * 8.5f;
                _boardTumbleSpinPitch = 5.4f;
            }
            else
            {
                _boardVel = new Vector3(riderVel.x * 0.65f + r1 * 2.4f, 1.8f, riderVel.z * 0.65f + r2 * 1.8f);
                _boardTumbleSpinRoll = popSide * 4.5f;
                _boardTumbleSpinPitch = 2.6f;
            }
            _boardRoll = 0f;
            _boardPitch = 0f;

            // Character root + ragdoll activation
            Transform charRoot = riderAnimator != null ? riderAnimator.CharacterRoot : (ragdoll != null ? ragdoll.transform : null);
            Vector3 spawnPos = charRoot != null ? charRoot.position : (_boardPos + Vector3.up * 0.75f);
            if (charRoot != null && view != null && charRoot.parent == view.Deck)
                charRoot.SetParent(null, true);

            _surferPos = spawnPos;
            _surferYaw = _boardYaw;
            _surferRot = charRoot != null ? charRoot.rotation : Quaternion.Euler(0f, _surferYaw * Mathf.Rad2Deg, 0f);

            if (riderAnimator != null)
            {
                riderAnimator.ExternalWipeControl = true;
                riderAnimator.SetWetnessOverride(1f);
                riderAnimator.SetPoseOverride(RiderPoseOverride.Swim, true);
                riderAnimator.SetBackflipState(false, 0f);
            }

            if (ragdoll != null)
            {
                Vector3 ragVel = new Vector3(
                    riderVel.x * config.wipeoutVelKeep + r2 * 1.8f,
                    Mathf.Max(riderVel.y, 0f) * 0.5f + config.wipeoutUpImpulse,
                    riderVel.z * config.wipeoutVelKeep + 0.8f);
                Vector3 tumble = new Vector3(
                    (NextRand() * 0.6f + 0.4f) * config.wipeoutTumbleSpin,
                    (NextRand() - 0.5f) * config.wipeoutTumbleSpin,
                    (NextRand() - 0.5f) * config.wipeoutTumbleSpin);
                if (isDiskarsya)
                {
                    ragVel += new Vector3(
                        popSide * config.diskarsyaRagdollExtraImpulse * 0.48f,
                        config.diskarsyaRagdollExtraImpulse * 0.52f,
                        config.diskarsyaRagdollExtraImpulse * 0.58f);
                    tumble *= config.diskarsyaTumbleMultiplier;
                }
                ragdoll.Activate(ragVel, tumble);
            }

            if (leash != null)
            {
                leash.SetWiping(true);
                leash.SnapToEndpoints();
            }

            if (underwaterFx != null)
            {
                underwaterFx.SetUnderwaterTarget(0f);
                underwaterFx.TriggerSplash(_boardPos, isDiskarsya ? config.diskarsyaSplashStrength : 0.75f);
            }

            SetPhase(RecoveryPhase.Wipeout);
        }

        /// <summary>Aborts recovery cleanly (Restart, StartGame, EnterDemo).</summary>
        public void CancelRecoveryImmediate()
        {
            if (_phase == RecoveryPhase.Ride && (ragdoll == null || (!ragdoll.IsActive && !ragdoll.IsBlendingOut)))
                return;

            _phase = RecoveryPhase.Ride;
            _prevPhase = RecoveryPhase.Ride;
            _gameOverDue = false;
            _gameOverSignaled = false;
            CameraWipeWeight = 0f;
            CameraPaddleWeight = 0f;

            if (ragdoll != null) ragdoll.ForceOffImmediate();
            if (underwaterFx != null) underwaterFx.SetUnderwaterTarget(0f);
            if (view != null) view.ClearRecoveryBoardPose();

            if (riderAnimator != null)
            {
                riderAnimator.SetExternalHandTargets(false, Vector3.zero, 0f, Vector3.zero, 0f);
                riderAnimator.SetPaddleMotion(0f, 0f);
                riderAnimator.SetFootIkWeightOverride(null);
                riderAnimator.SetPoseOverride(RiderPoseOverride.None, false);
                riderAnimator.SetWetnessOverride(null);
                if (riderAnimator.CharacterRoot != null && view != null && view.Deck != null)
                {
                    riderAnimator.CharacterRoot.SetParent(view.Deck, false);
                    riderAnimator.CharacterRoot.localPosition = Vector3.zero;
                    riderAnimator.CharacterRoot.localRotation = Quaternion.identity;
                }
            }
            if (leash != null) leash.SetWiping(false);
            if (rider != null) rider.SimSuspended = false;
        }

        // ------------------------------------------------------------------ Fixed Physics Step (90 Hz)
        private void FixedUpdate()
        {
            if (_phase == RecoveryPhase.Ride) return;

            float dt = Time.fixedDeltaTime;
            RiderInput inp = default;
            if (rider != null && rider.InputProvider != null)
                inp = rider.InputProvider.SampleFixed(dt);

            StepFixed(dt, in inp);
        }

        /// <summary>Deterministic 1/90s recovery physics step (also callable directly in EditMode tests).</summary>
        public void StepFixed(float dt, in RiderInput inp)
        {
            if (_phase == RecoveryPhase.Ride || !OceanSurface.IsReady) return;

            _tapBoost = Mathf.MoveTowards(_tapBoost, 1f, config.tapBoostDecayRate * dt);
            float effectiveDt = dt * _tapBoost;
            _elapsedTotal += dt;
            _phaseTimer += effectiveDt;

            // Always step floating board physics during Wipeout..Mount
            if (_phase <= RecoveryPhase.Mount)
                StepFloatingBoard(dt);

            switch (_phase)
            {
                case RecoveryPhase.Wipeout:
                    StepWipeoutPhase();
                    break;
                case RecoveryPhase.Underwater:
                    StepUnderwaterPhase(effectiveDt);
                    break;
                case RecoveryPhase.Surface:
                    StepSurfacePhase(effectiveDt);
                    break;
                case RecoveryPhase.LeashPull:
                    StepLeashPullPhase(dt, effectiveDt);
                    break;
                case RecoveryPhase.Mount:
                    StepMountPhase(dt);
                    break;
                case RecoveryPhase.Paddle:
                    StepPaddlePhase(dt, in inp);
                    break;
                case RecoveryPhase.Catch:
                    StepCatchPhase(dt);
                    break;
                case RecoveryPhase.PopUp:
                    StepPopUpPhase(dt);
                    break;
            }

            if (rider != null)
                rider.SetExternalFocus(RiderWorldPosition);
        }

        private void StepFloatingBoard(float dt)
        {
            OceanFrame water = OceanSurface.Physics;
            float3 n;
            float wy = OceanSurface.GetSurface(water, _boardPos.x, _boardPos.z, out n);

            float targetY = wy + 0.04f;
            float depth = targetY - _boardPos.y;
            if (depth > -0.05f)
            {
                _boardVel.y += (depth * config.boardBuoyancySpring - _boardVel.y * config.boardBuoyancyDamping) * dt;
                float waveZPush = EstimateLocalWaveSpeed(_boardPos.x, _boardPos.z) * config.boardWaveDriftFactor;
                float drag = Mathf.Exp(-config.boardWaterDrag * dt);
                _boardVel.x *= drag;
                _boardVel.z = Mathf.Lerp(_boardVel.z, waveZPush, 1f - Mathf.Exp(-1.6f * dt));
                _boardTumbleSpinRoll *= Mathf.Exp(-3.2f * dt);
                _boardTumbleSpinPitch *= Mathf.Exp(-3.2f * dt);
            }
            else
            {
                _boardVel.y -= 9.81f * dt;
            }
            _boardPos += _boardVel * dt;

            // Keep leash constraint between floating board and rider hips
            Vector3 riderAnchor = RiderWorldPosition;
            Vector3 delta = _boardPos - riderAnchor;
            float dist = delta.magnitude;
            if (dist > config.leashMaxLength && dist > 1e-4f)
            {
                Vector3 dir = delta / dist;
                float excess = dist - config.leashMaxLength;
                _boardPos -= dir * (excess * 0.65f);
                _boardVel -= dir * Mathf.Max(0f, Vector3.Dot(_boardVel, dir) * 0.85f);
            }

            Vector3 fwd = new Vector3(Mathf.Sin(_boardYaw), 0f, Mathf.Cos(_boardYaw));
            Vector3 normal = new Vector3(n.x, n.y, n.z).normalized;
            Vector3 projFwd = Vector3.ProjectOnPlane(fwd, normal);
            if (projFwd.sqrMagnitude < 1e-4f) projFwd = Vector3.forward;
            Quaternion surfRot = Quaternion.LookRotation(projFwd.normalized, normal);
            _boardRot = Quaternion.Slerp(_boardRot, surfRot, 1f - Mathf.Exp(-config.boardNormalAlignRate * dt));
            _boardRoll += _boardTumbleSpinRoll * dt;
            _boardPitch += _boardTumbleSpinPitch * dt;
            _boardRoll *= Mathf.Exp(-2.4f * dt);
            _boardPitch *= Mathf.Exp(-2.4f * dt);
        }

        private void StepWipeoutPhase()
        {
            if (ragdoll != null && ragdoll.IsActive)
            {
                _surferPos = ragdoll.HipsWorldPosition;
                Vector3 headPos = ragdoll.HeadWorldPosition;
                float3 unused;
                float wy = OceanSurface.GetSurface(OceanSurface.Physics, headPos.x, headPos.z, out unused);
                bool submerged = headPos.y < wy - 0.1f;

                if ((submerged && _phaseTimer >= config.wipeoutMinDuration) || _phaseTimer >= config.wipeoutMaxDuration)
                    EnterUnderwater();
            }
            else if (_phaseTimer >= config.wipeoutMinDuration)
            {
                EnterUnderwater();
            }
        }

        private void EnterUnderwater()
        {
            if (underwaterFx != null)
            {
                underwaterFx.SetUnderwaterTarget(1f);
                underwaterFx.EmitBubbles(ragdoll != null ? ragdoll.HeadWorldPosition : _surferPos, 12);
            }
            SetPhase(RecoveryPhase.Underwater);
        }

        private void StepUnderwaterPhase(float effectiveDt)
        {
            if (ragdoll != null && ragdoll.IsActive)
            {
                _surferPos = ragdoll.HipsWorldPosition;
                Vector3 plug = GetBoardPlugWorldPos();
                ragdoll.ApplyRecoveryTether(
                    plug, config.leashMaxLength, config.underwaterTargetDepth, config.underwaterDepthSpring, 0f, 0f);

                if (underwaterFx != null && NextRand() < effectiveDt * 6f)
                    underwaterFx.EmitBubbles(ragdoll.HeadWorldPosition, 2);
            }

            if (_phaseTimer >= _underwaterDuration)
            {
                if (underwaterFx != null)
                {
                    underwaterFx.SetUnderwaterTarget(0f);
                    underwaterFx.EmitBubbles(_surferPos, 10);
                }
                SetPhase(RecoveryPhase.Surface);
            }
        }

        private void StepSurfacePhase(float effectiveDt)
        {
            if (ragdoll != null && ragdoll.IsActive)
            {
                _surferPos = ragdoll.HipsWorldPosition;
                Vector3 plug = GetBoardPlugWorldPos();
                ragdoll.ApplyRecoveryTether(
                    plug, config.leashMaxLength, -0.15f, config.underwaterDepthSpring * 1.15f, 0f, 0f);

                Vector3 headPos = ragdoll.HeadWorldPosition;
                float3 unused;
                float wy = OceanSurface.GetSurface(OceanSurface.Physics, headPos.x, headPos.z, out unused);
                bool headAbove = headPos.y >= wy - 0.02f;

                if (!_gasped && (headAbove || _phaseTimer >= config.surfaceRiseDuration))
                {
                    TriggerSurfaceGaspAndBlendOut(wy);
                }
            }
            else if (!_gasped)
            {
                float3 unused;
                float wy = OceanSurface.GetSurface(OceanSurface.Physics, _surferPos.x, _surferPos.z, out unused);
                TriggerSurfaceGaspAndBlendOut(wy);
            }

            if (_gasped)
            {
                FloatSurferInWater(Time.fixedDeltaTime, _boardPos);
                if (_gameOverDue)
                {
                    if (!_gameOverSignaled && _phaseTimer >= config.gameOverSurfaceDelay)
                    {
                        _gameOverSignaled = true;
                        if (OnGameOverDue != null) OnGameOverDue();
                    }
                    return;
                }

                if (_phaseTimer >= config.surfaceGaspHold)
                    SetPhase(RecoveryPhase.LeashPull);
            }
        }

        private void TriggerSurfaceGaspAndBlendOut(float waterY)
        {
            _gasped = true;
            _phaseTimer = 0f;
            if (underwaterFx != null)
            {
                underwaterFx.SetUnderwaterTarget(0f);
                underwaterFx.TriggerGasp();
            }
            if (ragdoll != null && ragdoll.IsActive)
            {
                _surferPos = ragdoll.HipsWorldPosition;
                ragdoll.DeactivateWithBlend();
            }
            if (riderAnimator != null)
                riderAnimator.SetPoseOverride(RiderPoseOverride.Swim, true);
            _surferPos.y = waterY - 0.48f;
        }

        private void StepLeashPullPhase(float dt, float effectiveDt)
        {
            _pullCycle += effectiveDt * config.leashPullStrokeSpeed;

            Vector3 toBoard = _boardPos - _surferPos;
            toBoard.y = 0f;
            float dist = toBoard.magnitude;
            Vector3 dir = dist > 1e-4f ? (toBoard / dist) : Vector3.forward;

            // Turn toward the floating surfboard
            float targetYaw = Mathf.Atan2(dir.x, dir.z);
            _surferYaw = SmoothAngle(_surferYaw, targetYaw, 6.5f, dt);

            float autoActive = _phaseTimer >= config.leashPullAutoDelay ? 1f : 0.35f;
            float tapExtra = (_tapBoost - 1f) / Mathf.Max(0.1f, config.tapSpeedBoost - 1f);
            float pullSpeed = config.leashPullBaseSpeed * autoActive + config.leashPullTapSpeed * tapExtra;

            // Move surfer toward board & reel board partway toward surfer smoothly
            float step = pullSpeed * dt;
            _surferPos += dir * (step * 0.68f);
            _boardPos -= dir * (step * 0.32f);

            FloatSurferInWater(dt, _boardPos);

            if (dist <= config.leashPullReachDist || _phaseTimer >= 2.1f)
            {
                if (riderAnimator != null)
                    riderAnimator.SetExternalHandTargets(false, Vector3.zero, 0f, Vector3.zero, 0f);

                if (riderAnimator != null && riderAnimator.CharacterRoot != null && view != null && view.Deck != null)
                {
                    Transform cr = riderAnimator.CharacterRoot;
                    cr.SetParent(view.Deck, true);
                    _mountStartLocalPos = cr.localPosition;
                    _mountStartLocalRot = cr.localRotation;
                }
                else
                {
                    _mountStartLocalPos = new Vector3(-0.35f, -0.25f, 0f);
                    _mountStartLocalRot = Quaternion.identity;
                }

                if (waves != null)
                    waves.EnsureIncomingRecoveryWave(_boardPos.x, _boardPos.z, config.recoveryWaveMaxWaitDist, config.recoveryWaveMinAmp);

                SetPhase(RecoveryPhase.Mount);
            }
        }

        private void StepMountPhase(float dt)
        {
            // Gently align board toward shore (+Z) while climbing on prone
            _boardYaw = SmoothAngle(_boardYaw, 0f, 3.8f, dt);

            float3 n;
            float wy = OceanSurface.GetSurface(OceanSurface.Physics, _boardPos.x, _boardPos.z, out n);
            _boardPos.y = Mathf.Lerp(_boardPos.y, wy + 0.04f, 1f - Mathf.Exp(-10f * dt));
            _surferPos = _boardPos + Vector3.up * config.proneHeightAboveDeck;
            _surferYaw = _boardYaw;

            if (_phaseTimer >= config.mountDuration)
            {
                if (riderAnimator != null)
                {
                    riderAnimator.SetExternalHandTargets(false, Vector3.zero, 0f, Vector3.zero, 0f);
                    riderAnimator.SetPoseOverride(RiderPoseOverride.PronePaddle, true);
                    riderAnimator.SetFootIkWeightOverride(0f);
                    if (riderAnimator.CharacterRoot != null)
                    {
                        riderAnimator.CharacterRoot.localPosition = new Vector3(0f, config.proneHeightAboveDeck, 0f);
                        riderAnimator.CharacterRoot.localRotation = Quaternion.identity;
                    }
                }
                if (leash != null) leash.SetWiping(false);
                SetPhase(RecoveryPhase.Paddle);
            }
        }

        private void StepPaddlePhase(float dt, in RiderInput inp)
        {
            // Periodically ensure an incoming wave is on the way so recovery stays <= 12 s
            if (waves != null)
                waves.EnsureIncomingRecoveryWave(_boardPos.x, _boardPos.z, config.recoveryWaveMaxWaitDist, config.recoveryWaveMinAmp);

            // Stamina rhythm (gentle, never frustrating)
            bool pumping = inp.pump || (rider != null && rider.Assist) || _elapsedTotal >= config.maxRecoverySeconds * 0.72f;
            if (config.enableStaminaRhythm)
            {
                if (pumping) _stamina01 = Mathf.Max(0f, _stamina01 - config.staminaDrainRate * dt);
                else _stamina01 = Mathf.Min(1f, _stamina01 + config.staminaRegenRate * dt);
            }
            else
            {
                _stamina01 = 1f;
            }
            float staminaFactor = config.enableStaminaRhythm
                ? Mathf.Lerp(config.staminaMinFactor, 1f, _stamina01)
                : 1f;

            // Steering (manual turn or Assist auto-paddle alignment toward shore +Z)
            float turn = inp.turn;
            if (Mathf.Abs(turn) < 0.05f && ((rider != null && rider.Assist) || _elapsedTotal >= config.maxRecoverySeconds * 0.78f))
            {
                float err = WrapAngle(0f - _boardYaw);
                turn = Mathf.Clamp(err * config.autoPaddleSteerRate, -1f, 1f);
            }
            _boardYaw = WrapAngle(_boardYaw + turn * config.paddleTurnRate * dt);

            float tapExtra = (_tapBoost - 1f) / Mathf.Max(0.1f, config.tapSpeedBoost - 1f);
            float targetSpeed = (pumping ? config.paddlePumpSpeed : config.paddleBaseSpeed) * staminaFactor + tapExtra * 1.4f;
            Vector3 fwd = new Vector3(Mathf.Sin(_boardYaw), 0f, Mathf.Cos(_boardYaw));
            Vector3 desiredVel = fwd * targetSpeed;
            _boardVel.x = Mathf.Lerp(_boardVel.x, desiredVel.x, 1f - Mathf.Exp(-config.paddleWaterDrag * dt));
            _boardVel.z = Mathf.Lerp(_boardVel.z, desiredVel.z, 1f - Mathf.Exp(-config.paddleWaterDrag * dt));
            _boardPos.x += _boardVel.x * dt;
            _boardPos.z += _boardVel.z * dt;

            float strokeRate = Mathf.Lerp(config.paddleStrokeRateBase, config.paddleStrokeRatePump, pumping ? 1f : 0f);
            _paddlePhase += strokeRate * dt;

            // Wave detection: catch vs duck-dive
            WaveInfo candidate;
            float candidateD;
            bool hasWave = FindCatchOrDuckDiveWave(out candidate, out candidateD);

            if (_duckDiveTimer > 0f) _duckDiveTimer = Mathf.Max(0f, _duckDiveTimer - dt);

            bool forceTimeoutAssist = _elapsedTotal >= config.maxRecoverySeconds && hasWave;
            if (hasWave && (candidateD >= config.catchCrestMinD && candidateD <= config.catchCrestMaxD))
            {
                float fwdSpeed = Vector3.Dot(new Vector3(_boardVel.x, 0f, _boardVel.z), Vector3.forward);
                float headingCos = Mathf.Cos(_boardYaw);
                bool alignedShore = headingCos >= config.catchMinHeadingCos;
                bool fastEnough = fwdSpeed >= config.catchMinSpeed;

                if (forceTimeoutAssist || (alignedShore && fastEnough && !inp.stallGrab && _duckDiveTimer <= 0f))
                {
                    _catchWaveSlot = candidate.slot;
                    _catchGlideSpeed = Mathf.Max(fwdSpeed, candidate.speed * 0.72f);
                    if (underwaterFx != null) underwaterFx.TriggerSplash(_boardPos, 0.55f);
                    if (OnWaveCaught != null) OnWaveCaught();
                    SetPhase(RecoveryPhase.Catch);
                    return;
                }

                // Uncatchable crest passing or duck-dive pressed: push nose under crest smoothly
                if (candidateD > -1.2f && candidateD < 2.0f && _duckDiveTimer <= 0f)
                {
                    _duckDiveTimer = config.duckDiveDuration;
                    if (underwaterFx != null) underwaterFx.EmitBubbles(_boardPos, 6);
                }
            }

            float3 n;
            float wy = OceanSurface.GetSurface(OceanSurface.Physics, _boardPos.x, _boardPos.z, out n);
            float duckOffset = _duckDiveTimer > 0f
                ? -Mathf.Sin((_duckDiveTimer / Mathf.Max(0.05f, config.duckDiveDuration)) * Mathf.PI) * config.duckDiveDepth
                : 0f;
            _boardPos.y = wy + 0.04f + duckOffset;

            Vector3 normal = new Vector3(n.x, n.y, n.z).normalized;
            Vector3 projFwd = Vector3.ProjectOnPlane(fwd, normal);
            if (projFwd.sqrMagnitude < 1e-4f) projFwd = fwd;
            _boardRot = Quaternion.Slerp(_boardRot, Quaternion.LookRotation(projFwd.normalized, normal), 1f - Mathf.Exp(-10f * dt));
            _boardPitch = duckOffset * 0.45f;
            _boardRoll = -turn * 0.14f;
            _surferPos = _boardPos + Vector3.up * config.proneHeightAboveDeck;
            _surferYaw = _boardYaw;
        }

        private void StepCatchPhase(float dt)
        {
            StepWaveGlide(dt, Mathf.Clamp01(_phaseTimer / Mathf.Max(0.05f, config.catchDuration)), true);
            if (_phaseTimer >= config.catchDuration)
            {
                if (riderAnimator != null)
                    riderAnimator.SetPoseOverride(RiderPoseOverride.PopUp, true);
                SetPhase(RecoveryPhase.PopUp);
            }
        }

        private void StepPopUpPhase(float dt)
        {
            float t = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.1f, config.popUpDuration));
            StepWaveGlide(dt, t, false);

            if (riderAnimator != null)
            {
                riderAnimator.SetFootIkWeightOverride(t * t * (3f - 2f * t));
                if (riderAnimator.CharacterRoot != null)
                {
                    float y = Mathf.Lerp(config.proneHeightAboveDeck, 0f, t * t);
                    riderAnimator.CharacterRoot.localPosition = new Vector3(0f, y, 0f);
                }
            }

            if (_phaseTimer >= config.popUpDuration)
                CompleteHandoffToRide();
        }

        private void StepWaveGlide(float dt, float subT, bool isCatch)
        {
            WaveInfo info = default;
            bool validWave = waves != null && _catchWaveSlot >= 0 && waves.TryGetWave(_catchWaveSlot, out info);
            float waveSpeed = validWave ? info.speed : 6f;

            // Gently turn onto wave face angle (~0.25 rad) & accelerate up to RiderSim surfing velocity
            float targetYaw = 0.22f;
            _boardYaw = SmoothAngle(_boardYaw, targetYaw, 5f, dt);

            float targetFwd = isCatch
                ? Mathf.Lerp(_catchGlideSpeed, config.catchHandoffSpeed, subT)
                : Mathf.Lerp(config.catchHandoffSpeed, Mathf.Max(config.catchHandoffSpeed, waveSpeed + 2.2f), subT);

            Vector3 fwd = new Vector3(Mathf.Sin(_boardYaw), 0f, Mathf.Cos(_boardYaw));
            _boardPos.x += fwd.x * targetFwd * dt;
            _boardPos.z += fwd.z * targetFwd * dt;

            // Keep distance ahead of crest in a comfortable rideable pocket (~2.5 m)
            if (validWave)
            {
                float crestZ = waves.GetCrestZ(_catchWaveSlot, _boardPos.x);
                float d = _boardPos.z - crestZ;
                float wantD = isCatch ? Mathf.Lerp(d, 2.4f, 0.25f) : 2.6f;
                _boardPos.z = Mathf.Lerp(_boardPos.z, crestZ + wantD, 1f - Mathf.Exp(-6f * dt));
            }

            float3 n;
            float wy = OceanSurface.GetSurface(OceanSurface.Physics, _boardPos.x, _boardPos.z, out n);
            _boardPos.y = wy + 0.03f;
            Vector3 normal = new Vector3(n.x, n.y, n.z).normalized;
            Vector3 projFwd = Vector3.ProjectOnPlane(fwd, normal);
            if (projFwd.sqrMagnitude < 1e-4f) projFwd = fwd;
            _boardRot = Quaternion.Slerp(_boardRot, Quaternion.LookRotation(projFwd.normalized, normal), 1f - Mathf.Exp(-14f * dt));
            _boardRoll = 0f;
            _boardPitch = 0f;
            _surferPos = _boardPos;
            _surferYaw = _boardYaw;
        }

        private void CompleteHandoffToRide()
        {
            WaveInfo info = default;
            bool validWave = waves != null && _catchWaveSlot >= 0 && waves.TryGetWave(_catchWaveSlot, out info);
            float waveSpeed = validWave ? info.speed : 6f;

            float spd = Mathf.Max(config.catchHandoffSpeed, waveSpeed + 1.8f);
            float u = Mathf.Sin(_boardYaw) * spd;
            float w = Mathf.Cos(_boardYaw) * spd - waveSpeed;

            if (view != null) view.ClearRecoveryBoardPose();
            if (leash != null) leash.SetWiping(false);

            if (riderAnimator != null)
            {
                riderAnimator.SetExternalHandTargets(false, Vector3.zero, 0f, Vector3.zero, 0f);
                riderAnimator.SetPaddleMotion(0f, 0f);
                riderAnimator.SetFootIkWeightOverride(null);
                riderAnimator.SetPoseOverride(RiderPoseOverride.None, false);
                riderAnimator.SetWetnessOverride(null);
                if (riderAnimator.CharacterRoot != null && view != null && view.Deck != null)
                {
                    riderAnimator.CharacterRoot.SetParent(view.Deck, false);
                    riderAnimator.CharacterRoot.localPosition = Vector3.zero;
                    riderAnimator.CharacterRoot.localRotation = Quaternion.identity;
                }
            }

            SetPhase(RecoveryPhase.Ride);

            if (rider != null)
                rider.HandOffFromRecovery(_boardPos.x, _boardPos.y, _boardPos.z, _boardYaw, u, w, _catchWaveSlot);

            if (OnRecoveryComplete != null) OnRecoveryComplete();
        }

        // ------------------------------------------------------------------ Visual Frame Update (-25)
        private void Update()
        {
            float dt = Time.deltaTime;
            bool isPaddleLike = _phase == RecoveryPhase.Mount || _phase == RecoveryPhase.Paddle || _phase == RecoveryPhase.Catch || _phase == RecoveryPhase.PopUp;
            bool isWipeLike = _phase == RecoveryPhase.Wipeout || _phase == RecoveryPhase.Underwater || _phase == RecoveryPhase.Surface || _phase == RecoveryPhase.LeashPull;

            CameraWipeWeight = MoveExp(CameraWipeWeight, isWipeLike ? 1f : 0f, 5.5f, dt);
            CameraPaddleWeight = MoveExp(CameraPaddleWeight, isPaddleLike ? 1f : 0f, 4.5f, dt);

            if (_phase == RecoveryPhase.Ride) return;

            CheckTapSpeedUp();

            // Drive RiderView with floating/paddling board pose
            if (view != null)
            {
                Quaternion deckLocal = Quaternion.Euler(_boardPitch * Mathf.Rad2Deg, 0f, _boardRoll * Mathf.Rad2Deg);
                view.SetRecoveryBoardPose(_boardPos, _boardRot, deckLocal, _boardYaw);
            }

            if (riderAnimator == null) return;

            switch (_phase)
            {
                case RecoveryPhase.Wipeout:
                case RecoveryPhase.Underwater:
                    riderAnimator.SetPoseOverride(RiderPoseOverride.Swim, true);
                    riderAnimator.SetWetnessOverride(1f);
                    break;

                case RecoveryPhase.Surface:
                    if (_gasped)
                    {
                        SyncCharacterToSwimTransform();
                        riderAnimator.SetPoseOverride(RiderPoseOverride.Swim, true);
                    }
                    break;

                case RecoveryPhase.LeashPull:
                    SyncCharacterToSwimTransform();
                    riderAnimator.SetPoseOverride(RiderPoseOverride.LeashPull, true);
                    // Alternating hand-over-hand Verlet leash IK
                    if (leash != null)
                    {
                        float s = Mathf.Sin(_pullCycle);
                        float lProg = Mathf.Lerp(0.68f, 0.90f, 0.5f + 0.5f * s);
                        float rProg = Mathf.Lerp(0.68f, 0.90f, 0.5f - 0.5f * s);
                        Vector3 lPos = leash.SampleAlongRope(lProg) + Vector3.up * Mathf.Max(0f, s) * 0.08f;
                        Vector3 rPos = leash.SampleAlongRope(rProg) + Vector3.up * Mathf.Max(0f, -s) * 0.08f;
                        riderAnimator.SetExternalHandTargets(true, lPos, 0.9f, rPos, 0.9f);
                    }
                    break;

                case RecoveryPhase.Mount:
                    riderAnimator.SetPoseOverride(RiderPoseOverride.MountProne, true);
                    riderAnimator.SetFootIkWeightOverride(0f);
                    if (riderAnimator.CharacterRoot != null)
                    {
                        float t = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.05f, config.mountDuration));
                        float smooth = t * t * (3f - 2f * t);
                        riderAnimator.CharacterRoot.localPosition = Vector3.Lerp(_mountStartLocalPos, new Vector3(0f, config.proneHeightAboveDeck, 0f), smooth);
                        riderAnimator.CharacterRoot.localRotation = Quaternion.Slerp(_mountStartLocalRot, Quaternion.identity, smooth);
                    }
                    if (riderAnimator.BoardAnchors != null)
                    {
                        Transform lRail = riderAnimator.BoardAnchors.grabRailLeft;
                        Transform rRail = riderAnimator.BoardAnchors.grabRailRight;
                        if (lRail != null && rRail != null)
                            riderAnimator.SetExternalHandTargets(true, lRail.position, 0.85f, rRail.position, 0.85f);
                    }
                    break;

                case RecoveryPhase.Paddle:
                    riderAnimator.SetPoseOverride(RiderPoseOverride.PronePaddle, true);
                    riderAnimator.SetFootIkWeightOverride(0f);
                    riderAnimator.SetExternalHandTargets(false, Vector3.zero, 0f, Vector3.zero, 0f);
                    riderAnimator.SetPaddleMotion(_paddlePhase, Mathf.Clamp01(_boardVel.magnitude / config.paddlePumpSpeed));
                    break;

                case RecoveryPhase.Catch:
                    riderAnimator.SetPoseOverride(RiderPoseOverride.PronePaddle, true);
                    riderAnimator.SetPaddleMotion(_paddlePhase, 0.25f);
                    break;

                case RecoveryPhase.PopUp:
                    riderAnimator.SetPoseOverride(RiderPoseOverride.PopUp, true);
                    riderAnimator.SetPaddleMotion(0f, 0f);
                    break;
            }
        }

        private void CheckTapSpeedUp()
        {
            if (Time.timeScale <= 0f) return;
            bool tapped = false;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) tapped = true;

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) tapped = true;

            if (EnhancedTouchSupport.enabled)
            {
                var touches = Touch.activeTouches;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (touches[i].phase == TouchPhase.Began) { tapped = true; break; }
                }
            }

            if (tapped) _tapBoost = config.tapSpeedBoost;
        }

        private void SyncCharacterToSwimTransform()
        {
            if (riderAnimator == null || riderAnimator.CharacterRoot == null) return;
            riderAnimator.CharacterRoot.SetPositionAndRotation(_surferPos, _surferRot);
        }

        private void FloatSurferInWater(float dt, Vector3 targetLookPos)
        {
            float3 unused;
            float wy = OceanSurface.GetSurface(OceanSurface.Physics, _surferPos.x, _surferPos.z, out unused);
            float wantY = wy - 0.52f;
            _surferPos.y = Mathf.Lerp(_surferPos.y, wantY, 1f - Mathf.Exp(-7.5f * dt));

            Vector3 look = targetLookPos - _surferPos;
            look.y = 0f;
            if (look.sqrMagnitude > 1e-4f)
                _surferYaw = SmoothAngle(_surferYaw, Mathf.Atan2(look.x, look.z), 6.5f, dt);

            Quaternion wantRot = Quaternion.Euler(0f, _surferYaw * Mathf.Rad2Deg, 0f);
            _surferRot = Quaternion.Slerp(_surferRot, wantRot, 1f - Mathf.Exp(-7f * dt));
        }

        private bool FindCatchOrDuckDiveWave(out WaveInfo best, out float bestD)
        {
            best = default;
            bestD = 0f;
            if (waves == null) return false;

            float bestAbs = float.MaxValue;
            int n = waves.SlotCount;
            for (int i = 0; i < n; i++)
            {
                WaveInfo w;
                if (!waves.TryGetWave(i, out w)) continue;
                float crest = waves.GetCrestZ(i, _boardPos.x);
                float d = _boardPos.z - crest;
                if (d >= config.catchCrestMinD && d <= config.catchCrestMaxD && w.amplitude >= config.recoveryWaveMinAmp * 0.65f)
                {
                    float a = Mathf.Abs(d - 2.2f);
                    if (a < bestAbs) { bestAbs = a; best = w; bestD = d; }
                }
            }
            return best.valid;
        }

        private float EstimateLocalWaveSpeed(float x, float z)
        {
            if (waves == null) return 4f;
            int n = waves.SlotCount;
            for (int i = 0; i < n; i++)
            {
                WaveInfo w;
                if (!waves.TryGetWave(i, out w)) continue;
                float crest = waves.GetCrestZ(i, x);
                if (Mathf.Abs(z - crest) < 9f) return w.speed;
            }
            return 3f;
        }

        private Vector3 GetBoardPlugWorldPos()
        {
            if (riderAnimator != null && riderAnimator.BoardAnchors != null && riderAnimator.BoardAnchors.leashPlug != null)
                return riderAnimator.BoardAnchors.leashPlug.position;
            return _boardPos;
        }

        private void SetPhase(RecoveryPhase next)
        {
            _prevPhase = _phase;
            _phase = next;
            _phaseTimer = 0f;
            if (_prevPhase != _phase && PhaseChanged != null)
                PhaseChanged(_prevPhase, _phase);
        }

        private float NextRand()
        {
            _rngState ^= _rngState << 13;
            _rngState ^= _rngState >> 17;
            _rngState ^= _rngState << 5;
            return (_rngState & 0xFFFFFFu) / (float)0x1000000;
        }

        private static float WrapAngle(float a)
        {
            while (a > Mathf.PI) a -= 2f * Mathf.PI;
            while (a < -Mathf.PI) a += 2f * Mathf.PI;
            return a;
        }

        private static float SmoothAngle(float cur, float target, float rate, float dt)
        {
            float diff = WrapAngle(target - cur);
            return WrapAngle(cur + diff * (1f - Mathf.Exp(-rate * dt)));
        }

        private static float MoveExp(float cur, float target, float rate, float dt)
        {
            if (dt <= 0f) return target;
            return cur + (target - cur) * (1f - Mathf.Exp(-rate * dt));
        }
    }
}
