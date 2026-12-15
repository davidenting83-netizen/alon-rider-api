using UnityEngine;
using Unity.Cinemachine;
using Unity.Mathematics;
using AlonRider.Core;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// Part 7 Cinemachine rig: manages 6 virtual cameras (Follow/Sunod, Side/Tabi, Close/Malapit,
    /// Paddle/Recovery, AirFlip cinematic, Wipeout), custom smooth blends, critically damped 2-axis
    /// springs, velocity look-ahead, fast bottom-turn dip, wave-carry compensation, portrait aspect
    /// adaptation, OceanSurface anti-clip safety, speed FOV, trauma shake, and Reduce Motion support.
    ///
    /// Runs at execution order -5 (LateUpdate, after RiderView -20 / RiderProceduralRig -14 and right
    /// before CinemachineBrain 0, RiderCameraPostStage +90, and OceanRenderer +100). Zero per-frame GC.
    /// </summary>
    [DefaultExecutionOrder(-5)]
    [DisallowMultipleComponent]
    public sealed class RiderCameraRig : MonoBehaviour
    {
        public enum VirtualCamSlot
        {
            Follow = 0,
            Side = 1,
            Close = 2,
            Paddle = 3,
            AirFlip = 4,
            Wipeout = 5
        }

        [Header("Config & References")]
        [SerializeField] private CameraConfig config;
        [SerializeField] private RiderView view;
        [SerializeField] private RecoveryController recovery;
        [SerializeField] private Camera outputCamera;
        [SerializeField] private CinemachineBrain brain;
        [SerializeField] private RiderCameraPostStage postStage;

        [Header("Virtual Cameras (6)")]
        [SerializeField] private CinemachineCamera vcamFollow;
        [SerializeField] private CinemachineCamera vcamSide;
        [SerializeField] private CinemachineCamera vcamClose;
        [SerializeField] private CinemachineCamera vcamPaddle;
        [SerializeField] private CinemachineCamera vcamAirFlip;
        [SerializeField] private CinemachineCamera vcamWipeout;

        [SerializeField] private CinemachineBlenderSettings customBlends;

        private const int InactivePriority = 10;
        private const int ActiveBasePriority = 20;
        private const int ActiveAirPriority = 30;
        private const int ActivePaddlePriority = 35;
        private const int ActiveWipePriority = 40;

        private int _mode;
        private bool _reduceMotion;
        private bool _init;
        private int _teleports = -1;
        private VirtualCamSlot _activeSlot = VirtualCamSlot.Follow;

        // Critically damped spring states (separate follow/side/close/paddle/air/wipeout targets stay warm for clean blends)
        private Vector3 _followPos, _followPosVel, _followLook, _followLookVel;
        private Vector3 _sidePos, _sidePosVel, _sideLook, _sideLookVel;
        private Vector3 _closePos, _closePosVel, _closeLook, _closeLookVel;
        private Vector3 _paddlePos, _paddlePosVel, _paddleLook, _paddleLookVel;
        private Vector3 _airPos, _airPosVel, _airLook, _airLookVel;
        private Vector3 _wipePos, _wipePosVel, _wipeLook, _wipeLookVel;

        private float _followFloorY, _sideFloorY, _closeFloorY, _paddleFloorY, _airFloorY, _wipeFloorY;
        private float _currentFov = 58f;
        private float _fovVel;
        private float _trauma;
        private float _foamTrauma;
        private float _bottomDip;
        private float _bottomDipVel;
        private bool _ownsConfig;
        private bool _ownsBlends;

        /// <summary>0 Sunod (Follow), 1 Tabi (Side), 2 Malapit (Close).</summary>
        public int Mode
        {
            get { return _mode; }
            set
            {
                int clamped = Mathf.Clamp(value, 0, 2);
                if (clamped == _mode) return;
                _mode = clamped;
                UpdatePriorities();
                // Allow paused mode switch preview to settle immediately on the camera output
                if (Time.timeScale <= 1e-4f && _init)
                    SnapBaseCamerasToTarget();
            }
        }

        public bool ReduceMotion
        {
            get { return _reduceMotion; }
            set
            {
                _reduceMotion = value;
                if (_reduceMotion)
                {
                    _trauma = 0f;
                    _foamTrauma = 0f;
                }
                if (postStage != null) postStage.SetReduceMotion(_reduceMotion);
            }
        }

        public CameraConfig Config { get { return config; } }
        public VirtualCamSlot ActiveSlot { get { return _activeSlot; } }
        public CinemachineBrain Brain { get { return brain; } }
        public CinemachineCamera VcamFollow { get { return vcamFollow; } }
        public CinemachineCamera VcamSide { get { return vcamSide; } }
        public CinemachineCamera VcamClose { get { return vcamClose; } }
        public CinemachineCamera VcamPaddle { get { return vcamPaddle; } }
        public CinemachineCamera VcamAirFlip { get { return vcamAirFlip; } }
        public CinemachineCamera VcamWipeout { get { return vcamWipeout; } }

        private void Awake()
        {
            EnsureRigReady();
        }

        private void OnDestroy()
        {
            if (_ownsConfig && config != null) Destroy(config);
            if (_ownsBlends && customBlends != null) Destroy(customBlends);
        }

        /// <summary>
        /// Ensures CameraConfig, CinemachineBrain, RiderCameraPostStage, 6 CinemachineCameras, and CustomBlends exist.
        /// Safe to call from both Awake and Editor tooling.
        /// </summary>
        public void EnsureRigReady()
        {
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<CameraConfig>();
                _ownsConfig = true;
            }
            if (view == null) view = RiderFind.First<RiderView>();
            if (recovery == null) recovery = RiderFind.First<RecoveryController>();
            if (outputCamera == null) outputCamera = Camera.main;

            if (outputCamera != null)
            {
                if (brain == null) brain = outputCamera.GetComponent<CinemachineBrain>();
                if (brain == null) brain = outputCamera.gameObject.AddComponent<CinemachineBrain>();

                if (postStage == null) postStage = outputCamera.GetComponent<RiderCameraPostStage>();
                if (postStage == null) postStage = outputCamera.gameObject.AddComponent<RiderCameraPostStage>();
                postStage.Bind(config, this);
            }

            vcamFollow = EnsureVcam(vcamFollow, "Vcam_Follow");
            vcamSide = EnsureVcam(vcamSide, "Vcam_Side");
            vcamClose = EnsureVcam(vcamClose, "Vcam_Close");
            vcamPaddle = EnsureVcam(vcamPaddle, "Vcam_Paddle");
            vcamAirFlip = EnsureVcam(vcamAirFlip, "Vcam_AirFlip");
            vcamWipeout = EnsureVcam(vcamWipeout, "Vcam_Wipeout");

            ConfigureBrainAndBlends();
            ApplyLensAll(config.baseFovFollow);
            UpdatePriorities();
        }

        private CinemachineCamera EnsureVcam(CinemachineCamera existing, string goName)
        {
            if (existing != null) return existing;
            Transform child = transform.Find(goName);
            GameObject go = child != null ? child.gameObject : new GameObject(goName);
            if (child == null) go.transform.SetParent(transform, false);
            var vcam = go.GetComponent<CinemachineCamera>();
            if (vcam == null) vcam = go.AddComponent<CinemachineCamera>();
            return vcam;
        }

        private void ConfigureBrainAndBlends()
        {
            if (customBlends == null)
            {
                customBlends = BuildBlenderSettings(config);
                _ownsBlends = true;
            }

            if (brain != null)
            {
                brain.IgnoreTimeScale = true;
                brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
                brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
                brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, config.blendDefault);
                brain.CustomBlends = customBlends;
            }
        }

        /// <summary>Builds explicit blend rules across all 6 virtual cameras for smooth transitions.</summary>
        public static CinemachineBlenderSettings BuildBlenderSettings(CameraConfig cfg)
        {
            var s = ScriptableObject.CreateInstance<CinemachineBlenderSettings>();
            float modeB = cfg != null ? cfg.blendModeSwitch : 0.32f;
            float airIn = cfg != null ? cfg.blendAirFlipIn : 0.35f;
            float airOut = cfg != null ? cfg.blendAirFlipOut : 0.42f;
            float wipeIn = cfg != null ? cfg.blendWipeoutIn : 0.28f;
            float paddleB = cfg != null ? cfg.blendPaddle : 0.72f;
            float rideReturn = cfg != null ? cfg.blendReturnToRide : 0.55f;

            s.CustomBlends = new[]
            {
                Blend("Vcam_Follow", "Vcam_Side", modeB),
                Blend("Vcam_Side", "Vcam_Follow", modeB),
                Blend("Vcam_Follow", "Vcam_Close", modeB),
                Blend("Vcam_Close", "Vcam_Follow", modeB),
                Blend("Vcam_Side", "Vcam_Close", modeB),
                Blend("Vcam_Close", "Vcam_Side", modeB),
                Blend(CinemachineBlenderSettings.kBlendFromAnyCameraLabel, "Vcam_AirFlip", airIn),
                Blend("Vcam_AirFlip", CinemachineBlenderSettings.kBlendFromAnyCameraLabel, airOut),
                Blend(CinemachineBlenderSettings.kBlendFromAnyCameraLabel, "Vcam_Wipeout", wipeIn),
                Blend("Vcam_Wipeout", "Vcam_Paddle", paddleB),
                Blend(CinemachineBlenderSettings.kBlendFromAnyCameraLabel, "Vcam_Paddle", paddleB),
                Blend("Vcam_Paddle", CinemachineBlenderSettings.kBlendFromAnyCameraLabel, rideReturn)
            };
            return s;
        }

        private static CinemachineBlenderSettings.CustomBlend Blend(string from, string to, float sec)
        {
            return new CinemachineBlenderSettings.CustomBlend
            {
                From = from,
                To = to,
                Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, sec)
            };
        }

        public void SetBlendSettingsAsset(CinemachineBlenderSettings asset)
        {
            if (_ownsBlends && customBlends != null) Destroy(customBlends);
            _ownsBlends = false;
            customBlends = asset;
            if (brain != null) brain.CustomBlends = asset;
        }

        // ------------------------------------------------------------------ Public Feel / Shake Triggers
        public void AddTrauma(float amount)
        {
            if (_reduceMotion || amount <= 0f) return;
            _trauma = Mathf.Clamp01(Mathf.Max(_trauma, amount));
        }

        public void TriggerLandingShake(LandQuality quality, bool bigAir, bool isBackflip)
        {
            if (_reduceMotion || config == null) return;
            if (quality == LandQuality.Sketchy) AddTrauma(config.landSketchyTrauma);
            else if (isBackflip) AddTrauma(config.landBackflipCleanTrauma);
            else if (bigAir) AddTrauma(config.landBigCleanTrauma);
            else AddTrauma(config.landSmallTrauma);
        }

        public void TriggerWipeoutShake(bool isDiskarsya)
        {
            if (_reduceMotion || config == null) return;
            AddTrauma(isDiskarsya ? config.diskarsyaTrauma : config.wipeoutTrauma);
        }

        public void SetCameraConfig(CameraConfig cfg)
        {
            if (cfg == null) return;
            if (_ownsConfig && config != null) Destroy(config);
            _ownsConfig = false;
            config = cfg;
            if (postStage != null) postStage.Bind(config, this);
        }

        // ------------------------------------------------------------------ LateUpdate (-5)
        private void LateUpdate()
        {
            if (view == null || view.Rider == null || !view.Rider.IsReady || view.Board == null || config == null) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, PhysicsTiming.MaxFrameDelta);
            bool paused = Time.timeScale <= 1e-4f;

            RiderController rc = view.Rider;
            RiderState rs = rc.State;
            Vector3 p = view.VisualPosition;
            float yaw = view.VisualYaw;
            float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw);

            float waveSpd = rc.LastWave.valid ? rc.LastWave.speed : 6f;
            Vector3 worldVel = new Vector3(rs.u, rs.vy, rs.w + rs.carry * waveSpd);
            float horizSpeed = Mathf.Sqrt(worldVel.x * worldVel.x + worldVel.z * worldVel.z);

            float aspect = outputCamera != null && outputCamera.aspect > 0.01f
                ? outputCamera.aspect
                : (Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f);
            float portraitT = CameraFeelMath.ComputePortraitFactor(aspect, config.portraitAspectThreshold);
            float distMult = Mathf.Lerp(1f, config.portraitDistanceMultiplier, portraitT);
            float sideScale = Mathf.Lerp(1f, config.portraitSideScale, portraitT);

            // Velocity look-ahead + wave carry feedforward
            float lookAheadScale = _reduceMotion ? 0.5f : 1f;
            Vector3 velLook = CameraFeelMath.ComputeVelocityLookAhead(worldVel, config.velocityLookAheadGain * lookAheadScale, config.velocityLookAheadMax);
            Vector3 carryComp = CameraFeelMath.ComputeWaveCarryCompensation(rs.carry, waveSpd, config.waveCarryCompensation);

            float wantDip = _reduceMotion
                ? 0f
                : CameraFeelMath.ComputeBottomTurnDip(
                    Mathf.Abs(rs.lean), horizSpeed, rs.air,
                    config.bottomTurnMinLean, config.bottomTurnMinSpeed, config.bottomTurnDipMax);
            if (!paused && dt > 0f)
                _bottomDip = Mathf.SmoothDamp(_bottomDip, wantDip, ref _bottomDipVel, 0.22f, Mathf.Infinity, dt);

            // ---- 1. Follow (Sunod)
            Vector3 wantFollowP = new Vector3(
                p.x - fx * (config.followDistance * distMult) + Mathf.Abs(fz) * (config.followYawBias * sideScale) + carryComp.x,
                p.y + config.followHeight - _bottomDip,
                p.z - fz * (config.followDistance * distMult) + config.followSideOffset * sideScale + carryComp.z);
            Vector3 wantFollowL = new Vector3(
                p.x + fx * config.followLookAhead + velLook.x,
                p.y + config.followLookHeight,
                p.z + fz * config.followLookAhead + config.followLookZBias + velLook.z + carryComp.z * 0.5f);

            // ---- 2. Side (Tabi)
            Vector3 wantSideP = new Vector3(
                p.x + config.sidePosOffset.x * distMult,
                Mathf.Max(config.sideMinY, p.y + config.sidePosOffset.y),
                p.z + config.sidePosOffset.z * distMult + carryComp.z);
            Vector3 wantSideL = new Vector3(
                p.x + config.sideLookOffset.x + velLook.x * 0.5f,
                p.y + config.sideLookOffset.y,
                p.z + config.sideLookOffset.z + velLook.z * 0.5f);

            // ---- 3. Close (Malapit)
            Vector3 wantCloseP = new Vector3(
                p.x - fx * (config.closeDistance * distMult) + carryComp.x,
                p.y + config.closeHeight - _bottomDip * 0.7f,
                p.z - fz * (config.closeDistance * distMult) + config.closeZOffset * sideScale + carryComp.z);
            Vector3 wantCloseL = new Vector3(
                p.x + fx * config.closeLookAhead + velLook.x * 0.6f,
                p.y + config.closeLookHeight,
                p.z + fz * config.closeLookAhead + config.closeLookZBias + velLook.z * 0.6f + carryComp.z * 0.5f);

            // ---- 4. Paddle / Recovery
            RecoveryConfig recCfg = recovery != null ? recovery.Config : null;
            float padSide = recCfg != null ? recCfg.paddleCameraSideOffset : 3.2f;
            float padDist = (recCfg != null ? recCfg.paddleCameraDistance : 7.2f) * distMult;
            float padHeight = recCfg != null ? recCfg.paddleCameraHeight : 1.7f;
            float padLookBack = recCfg != null ? recCfg.paddleCameraWaveLookBack : 6.0f;
            Vector3 wantPaddleP = new Vector3(p.x + padSide * sideScale + padDist * 0.36f, p.y + padHeight, p.z + padDist * 0.52f);
            Vector3 wantPaddleL = new Vector3(p.x - 0.4f, p.y + 0.5f, p.z - padLookBack);

            // ---- 5. Air / Flip Cinematic (never rolls camera horizon)
            Vector3 fwdHoriz = new Vector3(fx, 0f, fz);
            Vector3 rightSide = new Vector3(fz, 0f, -fx);
            float airBack = (rs.flipActive ? config.airFlipBackDist : config.followDistance * 0.65f) * distMult;
            float airSide = (rs.flipActive ? config.airFlipSideDist : 2.8f) * sideScale;
            Vector3 wantAirP = p + rightSide * airSide - fwdHoriz * airBack + Vector3.up * (rs.flipActive ? config.airFlipHeight : 1.45f) + carryComp * 0.6f;
            Vector3 wantAirL = p + fwdHoriz * config.airFlipLookAhead + Vector3.up * config.airFlipLookHeight;

            // ---- 6. Wipeout
            Vector3 wipeMid = recovery != null && recovery.IsRecovering
                ? (recovery.RiderWorldPosition + recovery.BoardWorldPosition) * 0.5f
                : p;
            float wipeDist = (recCfg != null ? recCfg.wipeCameraDistance : 5.4f) * distMult;
            float wipeHeight = recCfg != null ? recCfg.wipeCameraHeight : 1.35f;
            Vector3 wantWipeP = new Vector3(wipeMid.x + wipeDist * 0.62f * sideScale, wipeMid.y + wipeHeight, wipeMid.z + wipeDist * 0.72f);
            Vector3 wantWipeL = new Vector3(wipeMid.x, wipeMid.y + 0.25f, wipeMid.z);

            // ---- Teleport snap vs critically damped 2-axis springs
            bool teleported = !_init || rc.TeleportCount != _teleports;
            if (teleported)
            {
                _teleports = rc.TeleportCount;
                _init = true;
                _trauma = 0f;
                _foamTrauma = 0f;

                _followPos = wantFollowP; _followLook = wantFollowL; _followPosVel = _followLookVel = Vector3.zero;
                _sidePos = wantSideP; _sideLook = wantSideL; _sidePosVel = _sideLookVel = Vector3.zero;
                _closePos = wantCloseP; _closeLook = wantCloseL; _closePosVel = _closeLookVel = Vector3.zero;
                _paddlePos = wantPaddleP; _paddleLook = wantPaddleL; _paddlePosVel = _paddleLookVel = Vector3.zero;
                _airPos = wantAirP; _airLook = wantAirL; _airPosVel = _airLookVel = Vector3.zero;
                _wipePos = wantWipeP; _wipeLook = wantWipeL; _wipePosVel = _wipeLookVel = Vector3.zero;
            }
            else if (!paused && dt > 0f)
            {
                float cScale = config.closeSmoothScale;
                _followPos = CameraFeelMath.DampPositionSeparateAxes(_followPos, wantFollowP, ref _followPosVel, config.posSmoothTimeH, config.posSmoothTimeV, dt);
                _followLook = CameraFeelMath.DampPositionSeparateAxes(_followLook, wantFollowL, ref _followLookVel, config.lookSmoothTimeH, config.lookSmoothTimeV, dt);

                _sidePos = CameraFeelMath.DampPositionSeparateAxes(_sidePos, wantSideP, ref _sidePosVel, config.posSmoothTimeH * 1.15f, config.posSmoothTimeV * 1.1f, dt);
                _sideLook = CameraFeelMath.DampPositionSeparateAxes(_sideLook, wantSideL, ref _sideLookVel, config.lookSmoothTimeH, config.lookSmoothTimeV, dt);

                _closePos = CameraFeelMath.DampPositionSeparateAxes(_closePos, wantCloseP, ref _closePosVel, config.posSmoothTimeH * cScale, config.posSmoothTimeV * cScale, dt);
                _closeLook = CameraFeelMath.DampPositionSeparateAxes(_closeLook, wantCloseL, ref _closeLookVel, config.lookSmoothTimeH * cScale, config.lookSmoothTimeV * cScale, dt);

                _paddlePos = CameraFeelMath.DampPositionSeparateAxes(_paddlePos, wantPaddleP, ref _paddlePosVel, config.posSmoothTimeH * 1.25f, config.posSmoothTimeV * 1.25f, dt);
                _paddleLook = CameraFeelMath.DampPositionSeparateAxes(_paddleLook, wantPaddleL, ref _paddleLookVel, config.lookSmoothTimeH * 1.25f, config.lookSmoothTimeV * 1.25f, dt);

                _airPos = CameraFeelMath.DampPositionSeparateAxes(_airPos, wantAirP, ref _airPosVel, config.posSmoothTimeH * 0.85f, config.posSmoothTimeV * 0.9f, dt);
                _airLook = CameraFeelMath.DampPositionSeparateAxes(_airLook, wantAirL, ref _airLookVel, config.lookSmoothTimeH * 0.85f, config.lookSmoothTimeV * 0.85f, dt);

                _wipePos = CameraFeelMath.DampPositionSeparateAxes(_wipePos, wantWipeP, ref _wipePosVel, config.posSmoothTimeH * 1.1f, config.posSmoothTimeV * 1.05f, dt);
                _wipeLook = CameraFeelMath.DampPositionSeparateAxes(_wipeLook, wantWipeL, ref _wipeLookVel, config.lookSmoothTimeH, config.lookSmoothTimeV, dt);
            }

            // ---- Water-surface anti-clip safety clamping (never dips underwater unintentionally)
            bool allowSubmerge = recovery != null && recovery.IsRecovering && recovery.Phase == RecoveryPhase.Underwater;
            ApplyWaterSafety(ref _followPos, _followLook, ref _followFloorY, !teleported, dt, false);
            ApplyWaterSafety(ref _sidePos, _sideLook, ref _sideFloorY, !teleported, dt, false);
            ApplyWaterSafety(ref _closePos, _closeLook, ref _closeFloorY, !teleported, dt, false);
            ApplyWaterSafety(ref _paddlePos, _paddleLook, ref _paddleFloorY, !teleported, dt, false);
            ApplyWaterSafety(ref _airPos, _airLook, ref _airFloorY, !teleported, dt, false);
            ApplyWaterSafety(ref _wipePos, _wipeLook, ref _wipeFloorY, !teleported, dt, allowSubmerge);

            // ---- Choose active virtual camera slot & priority
            VirtualCamSlot desiredSlot = ResolveDesiredSlot(in rs);
            if (desiredSlot != _activeSlot)
            {
                _activeSlot = desiredSlot;
                UpdatePriorities();
            }

            // ---- Speed FOV + Foam/Trauma Shake
            float portraitFovAdd = config.portraitFovBoost * portraitT;
            float baseFov = BaseFovForSlot(_activeSlot);
            float targetFov = CameraFeelMath.ComputeTargetFov(
                baseFov, horizSpeed, config.speedFovMinSpeed, config.speedFovMaxSpeed, config.speedFovGain,
                portraitFovAdd, rs.air && rs.big && rs.fall == RiderFallState.Ok, config.bigAirFovBoost, _reduceMotion);

            if (teleported)
                _currentFov = targetFov;
            else if (!paused && dt > 0f)
                _currentFov = Mathf.SmoothDamp(_currentFov, targetFov, ref _fovVel, config.fovSmoothTime, Mathf.Infinity, dt);

            if (!paused && dt > 0f)
            {
                _trauma = Mathf.MoveTowards(_trauma, 0f, config.shakeDecayRate * dt);
                float wantFoam = (!_reduceMotion && !rs.air && rs.fall == RiderFallState.Ok && rs.broken > 0.15f)
                    ? rs.broken * Mathf.Clamp01(horizSpeed / 12f) * config.foamShakeMaxTrauma
                    : 0f;
                _foamTrauma = Mathf.MoveTowards(_foamTrauma, wantFoam, 1.5f * dt);
            }

            if (postStage != null)
            {
                postStage.SetReduceMotion(_reduceMotion);
                postStage.SetCurrentTrauma(Mathf.Max(_trauma, _foamTrauma), allowSubmerge);
            }

            // ---- Write all 6 CinemachineCamera transforms & lenses
            ApplyPose(vcamFollow, _followPos, _followLook, _currentFov);
            ApplyPose(vcamSide, _sidePos, _sideLook, _currentFov);
            ApplyPose(vcamClose, _closePos, _closeLook, _currentFov);
            ApplyPose(vcamPaddle, _paddlePos, _paddleLook, _currentFov);
            ApplyPose(vcamAirFlip, _airPos, _airLook, _currentFov);
            ApplyPose(vcamWipeout, _wipePos, _wipeLook, _currentFov);
        }

        private VirtualCamSlot ResolveDesiredSlot(in RiderState rs)
        {
            if (recovery != null && recovery.IsRecovering)
            {
                RecoveryPhase ph = recovery.Phase;
                if (ph == RecoveryPhase.Wipeout || ph == RecoveryPhase.Underwater || ph == RecoveryPhase.Surface || ph == RecoveryPhase.LeashPull)
                    return VirtualCamSlot.Wipeout;
                if (ph == RecoveryPhase.Mount || ph == RecoveryPhase.Paddle || ph == RecoveryPhase.Catch || ph == RecoveryPhase.PopUp)
                    return VirtualCamSlot.Paddle;
            }
            if (rs.fall != RiderFallState.Ok)
                return VirtualCamSlot.Wipeout;

            if (rs.air && rs.big && rs.fall == RiderFallState.Ok && !_reduceMotion)
            {
                bool activeFlip = rs.flipActive && (rs.flipRemTime > 0.22f || rs.flipAngle < 5.1f);
                if (activeFlip || (config.activateAirCamOnNonFlipBigAir && rs.airT > 0.22f && rs.vy > -3.2f))
                    return VirtualCamSlot.AirFlip;
            }

            switch (_mode)
            {
                case 1: return VirtualCamSlot.Side;
                case 2: return VirtualCamSlot.Close;
                default: return VirtualCamSlot.Follow;
            }
        }

        private float BaseFovForSlot(VirtualCamSlot slot)
        {
            switch (slot)
            {
                case VirtualCamSlot.Side: return config.baseFovSide;
                case VirtualCamSlot.Close: return config.baseFovClose;
                case VirtualCamSlot.Paddle: return config.baseFovPaddle;
                case VirtualCamSlot.AirFlip: return config.baseFovAirFlip;
                case VirtualCamSlot.Wipeout: return config.baseFovWipeout;
                default: return config.baseFovFollow;
            }
        }

        private void ApplyWaterSafety(ref Vector3 pos, Vector3 look, ref float floorY, bool floorInit, float dt, bool allowSubmerged)
        {
            if (!OceanSurface.IsReady) return;
            OceanFrame water = OceanSurface.Render;
            float3 n;
            float wCam = OceanSurface.GetSurface(water, pos.x, pos.z, out n);
            float midX = (pos.x + look.x) * 0.5f;
            float midZ = (pos.z + look.z) * 0.5f;
            float wMid = OceanSurface.GetSurface(water, midX, midZ, out n);
            CameraFeelMath.ClampAboveWater(
                ref pos, wCam, wMid,
                config.waterSafetyMargin, config.lookPathSampleMargin,
                ref floorY, floorInit, config.safetyReleaseSpeed, dt, allowSubmerged);
        }

        private void ApplyPose(CinemachineCamera vcam, Vector3 pos, Vector3 look, float fov)
        {
            if (vcam == null) return;
            Vector3 fwd = look - pos;
            Quaternion rot = fwd.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : Quaternion.identity;
            vcam.transform.SetPositionAndRotation(pos, rot);
            var lens = vcam.Lens;
            lens.FieldOfView = fov;
            lens.NearClipPlane = config.nearClipPlane;
            lens.FarClipPlane = config.farClipPlane;
            vcam.Lens = lens;
        }

        private void ApplyLensAll(float fov)
        {
            SetLens(vcamFollow, fov);
            SetLens(vcamSide, fov);
            SetLens(vcamClose, fov);
            SetLens(vcamPaddle, fov);
            SetLens(vcamAirFlip, fov);
            SetLens(vcamWipeout, fov);
        }

        private void SetLens(CinemachineCamera vcam, float fov)
        {
            if (vcam == null || config == null) return;
            var lens = vcam.Lens;
            lens.FieldOfView = fov;
            lens.NearClipPlane = config.nearClipPlane;
            lens.FarClipPlane = config.farClipPlane;
            vcam.Lens = lens;
        }

        private void UpdatePriorities()
        {
            if (vcamFollow != null) vcamFollow.Priority = _activeSlot == VirtualCamSlot.Follow ? ActiveBasePriority : InactivePriority;
            if (vcamSide != null) vcamSide.Priority = _activeSlot == VirtualCamSlot.Side ? ActiveBasePriority : InactivePriority;
            if (vcamClose != null) vcamClose.Priority = _activeSlot == VirtualCamSlot.Close ? ActiveBasePriority : InactivePriority;
            if (vcamAirFlip != null) vcamAirFlip.Priority = _activeSlot == VirtualCamSlot.AirFlip ? ActiveAirPriority : InactivePriority;
            if (vcamPaddle != null) vcamPaddle.Priority = _activeSlot == VirtualCamSlot.Paddle ? ActivePaddlePriority : InactivePriority;
            if (vcamWipeout != null) vcamWipeout.Priority = _activeSlot == VirtualCamSlot.Wipeout ? ActiveWipePriority : InactivePriority;
        }

        private void SnapBaseCamerasToTarget()
        {
            _init = false;
            LateUpdate();
        }
    }
}
