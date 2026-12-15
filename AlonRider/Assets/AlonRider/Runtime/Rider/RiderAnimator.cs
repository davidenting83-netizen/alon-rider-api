using UnityEngine;
using Unity.Mathematics;
using AlonRider.Core;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    public enum RiderPoseOverride : byte
    {
        None = 0,
        IdleOnBoard = 1,
        PronePaddle = 2,
        PopUp = 3,
        Swim = 4,
        LeashPull = 5,
        BackflipTuck = 6,
        MountProne = 7
    }

    /// <summary>
    /// Part 4 character controller: reads RiderController state and events, drives the Animator Controller
    /// with smoothed parameters, drives RiderProceduralRig (Animation Rigging IK / aim / spine twist),
    /// updates character &amp; surfboard _Wetness via MaterialPropertyBlock, manages Low-tier BlobShadow,
    /// handles wipeout tumble &amp; float, and exposes clean hooks for Parts 5 &amp; 6 (recovery, swim, leash pull, backflip).
    /// Runs in Update (-15) after RiderView (-20) and before Animator/RigBuilder evaluation.
    /// Zero per-frame GC allocations.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    [DisallowMultipleComponent]
    public sealed class RiderAnimator : MonoBehaviour
    {
        // ---- Cached Animator hashes
        private static readonly int HashCrouch = Animator.StringToHash("Crouch");
        private static readonly int HashLean = Animator.StringToHash("Lean");
        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashAirborne = Animator.StringToHash("Airborne");
        private static readonly int HashBigAir = Animator.StringToHash("BigAir");
        private static readonly int HashGrab = Animator.StringToHash("Grab");
        private static readonly int HashInTube = Animator.StringToHash("InTube");
        private static readonly int HashBackflip = Animator.StringToHash("Backflip");
        private static readonly int HashAbsorb = Animator.StringToHash("Absorb");
        private static readonly int HashStumble = Animator.StringToHash("Stumble");
        private static readonly int HashBail = Animator.StringToHash("Bail");
        private static readonly int HashPoseOverride = Animator.StringToHash("PoseOverride");
        private static readonly int HashGoofy = Animator.StringToHash("Goofy");
        private static readonly int HashVerticalVel = Animator.StringToHash("VerticalVel");

        // ---- Cached Shader property IDs
        private static readonly int WetnessId = Shader.PropertyToID("_Wetness");
        private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");

        [Header("References")]
        [SerializeField] private RiderVisualConfig visualConfig;
        [SerializeField] private RiderController rider;
        [SerializeField] private RiderView view;
        [SerializeField] private Animator animator;
        [SerializeField] private RiderProceduralRig proceduralRig;
        [SerializeField] private SurfboardAnchors boardAnchors;
        [SerializeField] private RiderLeash leash;
        [SerializeField] private Transform characterRoot;
        [SerializeField] private Transform rearAnkleLeft;
        [SerializeField] private Transform rearAnkleRight;
        [SerializeField] private Renderer blobShadowRenderer;

        [Header("Materials driven by _Wetness (auto-collected if empty)")]
        [SerializeField] private Renderer[] wettableRenderers;

        // ---- internal state
        private MaterialPropertyBlock _wetMpb;
        private MaterialPropertyBlock _shadowMpb;
        private Color _shadowBaseColor = new Color(0.01f, 0.08f, 0.12f, 0.45f);
        private float _appliedWetness = -1f;
        private float _wetness = 0.42f;
        private float? _wetnessOverride;

        private float _crouch = 0.3f;
        private float _lean;
        private float _speedNorm;
        private float _tubeWeight;
        private float _stumbleWeight;
        private float _stumbleTimer;
        private float _absorbTimer;

        private bool _goofy;
        private RiderPoseOverride _poseOverride = RiderPoseOverride.None;
        private bool _backflipActive;
        private float _backflipProgress;
        private bool _suppressAutoBail;

        // Wipeout detach physics
        private bool _wiping;
        private bool _wipeWet;
        private Vector3 _wipePos;
        private Vector3 _wipeVel;
        private Vector3 _wipeSpin;
        private Quaternion _wipeRot;
        private int _wipeSeed;
        private RiderFallState _lastFall;
        private int _lastTeleportCount = -1;
        private bool _subscribed;
        private bool _externalWipeControl;
        private bool _externalSuppressedAutoBail;

        public RiderVisualConfig VisualConfig { get { return visualConfig; } }
        public Animator Animator { get { return animator; } }
        public RiderProceduralRig ProceduralRig { get { return proceduralRig; } }
        public SurfboardAnchors BoardAnchors { get { return boardAnchors; } }
        public RiderLeash Leash { get { return leash; } }
        public Transform CharacterRoot { get { return characterRoot; } }
        public float Wetness { get { return _wetness; } }
        public bool IsWiping { get { return _wiping; } }
        public RiderPoseOverride PoseOverride { get { return _poseOverride; } }

        public Transform ActiveAnkleLeashAnchor
        {
            get { return _goofy ? rearAnkleLeft : rearAnkleRight; }
        }

        public void BindReferences(
            RiderVisualConfig cfg,
            RiderController ctrl,
            RiderView riderView,
            Animator anim,
            RiderProceduralRig rig,
            SurfboardAnchors anchors,
            RiderLeash boardLeash,
            Transform charRoot,
            Transform ankleL,
            Transform ankleR,
            Renderer shadowQuad,
            Renderer[] wetRenderers)
        {
            visualConfig = cfg;
            rider = ctrl;
            view = riderView;
            animator = anim;
            proceduralRig = rig;
            boardAnchors = anchors;
            leash = boardLeash;
            characterRoot = charRoot;
            rearAnkleLeft = ankleL;
            rearAnkleRight = ankleR;
            blobShadowRenderer = shadowQuad;
            wettableRenderers = wetRenderers;
        }

        private void Awake()
        {
            if (rider == null) rider = RiderFind.First<RiderController>();
            if (view == null) view = GetComponentInParent<RiderView>();
            if (view == null) view = RiderFind.First<RiderView>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (proceduralRig == null) proceduralRig = GetComponentInChildren<RiderProceduralRig>();
            if (boardAnchors == null && view != null && view.Deck != null) boardAnchors = view.Deck.GetComponentInChildren<SurfboardAnchors>();
            if (leash == null) leash = GetComponentInChildren<RiderLeash>();
            if (characterRoot == null && animator != null) characterRoot = animator.transform;

            if (animator != null)
            {
                if (rearAnkleLeft == null) rearAnkleLeft = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                if (rearAnkleRight == null) rearAnkleRight = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }

            if (wettableRenderers == null || wettableRenderers.Length == 0)
                wettableRenderers = GetComponentsInChildren<Renderer>(true);

            _wetMpb = new MaterialPropertyBlock();
            _shadowMpb = new MaterialPropertyBlock();
            if (blobShadowRenderer != null && blobShadowRenderer.sharedMaterial != null && blobShadowRenderer.sharedMaterial.HasProperty(ShadowColorId))
                _shadowBaseColor = blobShadowRenderer.sharedMaterial.GetColor(ShadowColorId);

            _wetness = visualConfig != null ? visualConfig.wetBaselineRide : 0.42f;
            ApplyWetnessPropertyBlock(_wetness, true);
            RefreshBlobShadowTier(QualityTierManager.Current);
        }

        private void OnEnable()
        {
            Subscribe(true);
            QualityTierManager.TierChanged += RefreshBlobShadowTier;
            RefreshBlobShadowTier(QualityTierManager.Current);
        }

        private void OnDisable()
        {
            Subscribe(false);
            QualityTierManager.TierChanged -= RefreshBlobShadowTier;
        }

        private void Subscribe(bool on)
        {
            if (rider == null || on == _subscribed) return;
            _subscribed = on;
            if (on)
            {
                rider.OnLandDetailed += HandleLandDetailed;
                rider.OnWipeout += HandleWipeout;
                rider.OnRespawn += HandleRespawn;
            }
            else
            {
                rider.OnLandDetailed -= HandleLandDetailed;
                rider.OnWipeout -= HandleWipeout;
                rider.OnRespawn -= HandleRespawn;
            }
        }

        // ------------------------------------------------------------------ Part 5 / 6 Public Pose API
        public void SetStance(bool goofy)
        {
            _goofy = goofy;
            if (animator != null) animator.SetBool(HashGoofy, goofy);
            if (proceduralRig != null) proceduralRig.SetStance(goofy);
            if (leash != null) leash.SetAnkleAnchor(ActiveAnkleLeashAnchor);
        }

        /// <summary>Part 5 recovery sets true so RecoveryController owns ragdoll/board physics instead of Part 4 simple detach.</summary>
        public bool ExternalWipeControl
        {
            get { return _externalWipeControl; }
            set
            {
                _externalWipeControl = value;
                if (value && _wiping) EndWipe();
            }
        }

        /// <summary>Part 5 recovery / Part 6 menu pose override (None returns to normal surfing state machine).</summary>
        public void SetPoseOverride(RiderPoseOverride pose, bool suppressAutoBail = false)
        {
            _poseOverride = pose;
            _suppressAutoBail = suppressAutoBail;
            if (pose != RiderPoseOverride.None && _wiping && suppressAutoBail)
                EndWipe();
            int animId = pose == RiderPoseOverride.MountProne ? (int)RiderPoseOverride.PronePaddle : (int)pose;
            if (animator != null) animator.SetInteger(HashPoseOverride, animId);
        }

        /// <summary>Part 5 backflip hook: rotates rider + board together and enters BackflipTuck.</summary>
        public void SetBackflipState(bool active, float normalizedProgress)
        {
            _backflipActive = active;
            _backflipProgress = Mathf.Clamp01(normalizedProgress);
            if (animator != null) animator.SetBool(HashBackflip, active);
            if (view != null) view.SetBackflipVisualPitch(active ? -_backflipProgress * 360f : 0f);
        }

        /// <summary>Part 5 leash-pull hook: drives the character's front hand toward the leash line.</summary>
        public void SetLeashPullHandTarget(Vector3 worldPos, bool active)
        {
            if (proceduralRig != null) proceduralRig.SetExternalLeftHandTarget(worldPos, active);
        }

        /// <summary>Part 5 hook: drives both hands independently for Verlet leash hand-over-hand pulling.</summary>
        public void SetExternalHandTargets(bool active, Vector3 leftWorldPos, float leftWeight, Vector3 rightWorldPos, float rightWeight)
        {
            if (proceduralRig != null) proceduralRig.SetExternalHandTargets(active, leftWorldPos, leftWeight, rightWorldPos, rightWeight);
        }

        /// <summary>Part 5 hook: drives alternating prone paddle arm IK phase and stroke intensity.</summary>
        public void SetPaddleMotion(float phaseRad, float intensity)
        {
            if (proceduralRig != null) proceduralRig.SetPaddleMotion(phaseRad, intensity);
        }

        /// <summary>Part 5 hook: overrides foot IK weight (0 prone, 0..1 smooth pop-up ramp).</summary>
        public void SetFootIkWeightOverride(float? weight)
        {
            if (proceduralRig != null) proceduralRig.SetFootIkWeightOverride(weight);
        }

        /// <summary>Override automatic wetness (null restores automatic water/air wetness).</summary>
        public void SetWetnessOverride(float? wetness)
        {
            _wetnessOverride = wetness.HasValue ? Mathf.Clamp01(wetness.Value) : (float?)null;
        }

        // ------------------------------------------------------------------ Events
        private void HandleLandDetailed(RiderEvent e)
        {
            var q = (LandQuality)e.a;
            if (q == LandQuality.Clean)
            {
                _absorbTimer = visualConfig != null ? visualConfig.absorbLandingDuration : 0.34f;
                if (animator != null) animator.SetTrigger(HashAbsorb);
                _wetness = Mathf.Clamp01(_wetness + 0.35f);
            }
            else if (q == LandQuality.Sketchy)
            {
                _stumbleTimer = visualConfig != null ? visualConfig.sketchyStumbleDuration : 0.75f;
                _wetness = Mathf.Clamp01(_wetness + 0.45f);
            }
        }

        private void HandleWipeout(RiderFallState fall)
        {
            if (_suppressAutoBail || _externalWipeControl) return;
            _wetness = 1f;
            if (!_wiping && view != null)
            {
                RiderState s = rider.State;
                Vector3 vel = new Vector3(s.u, 0f, s.w + s.carry * rider.LastWave.speed);
                BeginWipe(view.VisualPosition + Vector3.up * 0.85f, vel);
            }
        }

        private void HandleRespawn()
        {
            if (_wiping) EndWipe();
            _absorbTimer = 0f;
            _stumbleTimer = 0f;
            _backflipActive = false;
            _backflipProgress = 0f;
            if (view != null) view.SetBackflipVisualPitch(0f);
            if (proceduralRig != null) proceduralRig.SnapHands();
        }

        // ------------------------------------------------------------------ Frame Update
        private void Update()
        {
            if (rider == null || !rider.IsReady || view == null || visualConfig == null) return;

            if (rider.TeleportCount != _lastTeleportCount)
            {
                _lastTeleportCount = rider.TeleportCount;
                if (_wiping && !_suppressAutoBail) EndWipe();
                if (proceduralRig != null) proceduralRig.SnapHands();
            }

            float dt = Time.deltaTime;
            RiderState a = rider.PreviousState;
            RiderState b = rider.State;
            float alpha = RiderInterpolation.Alpha(Time.timeAsDouble, Time.fixedTimeAsDouble, Time.fixedDeltaTime);
            float lean = RiderInterpolation.Lerp(a.lean, b.lean, alpha);
            float yaw = RiderInterpolation.Lerp(a.yaw, b.yaw, alpha);
            float vy = RiderInterpolation.Lerp(a.vy, b.vy, alpha);
            float simTime = RiderInterpolation.Lerp(a.time, b.time, alpha);

            bool fallen = b.fall != RiderFallState.Ok && !_suppressAutoBail;
            if (!_externalWipeControl)
            {
                if (fallen && !_wiping)
                {
                    Vector3 vel = new Vector3(b.u, 0f, b.w + b.carry * rider.LastWave.speed);
                    BeginWipe(view.VisualPosition + Vector3.up * 0.85f, vel);
                }
                else if (!fallen && _wiping)
                {
                    EndWipe();
                }

                if (_wiping)
                    UpdateWipe(dt);
            }

            // ---- Smoothed parameters
            bool launchReady = !fallen && RiderSim.CanLaunch(b, rider.Config);
            float wantCrouch = ComputeCrouchTarget(in b, launchReady, visualConfig);
            _crouch = ExpSmooth(_crouch, wantCrouch, visualConfig.crouchSmoothRate, dt);
            _lean = ExpSmooth(_lean, fallen ? 0f : lean, visualConfig.leanSmoothRate, dt);

            float speed = b.Speed;
            float wantSpeed = Mathf.Clamp01(speed / visualConfig.speedNormalizeRef);
            _speedNorm = ExpSmooth(_speedNorm, wantSpeed, visualConfig.speedSmoothRate, dt);

            float wantTube = (!fallen && b.tubeV > 0.01f) ? Mathf.Clamp01(b.tubeV) : 0f;
            _tubeWeight = ExpSmooth(_tubeWeight, wantTube, visualConfig.tubeBlendRate, dt);

            if (_absorbTimer > 0f) _absorbTimer = Mathf.Max(0f, _absorbTimer - dt);
            if (_stumbleTimer > 0f) _stumbleTimer = Mathf.Max(0f, _stumbleTimer - dt);

            float yawErrDeg = b.air ? Mathf.Abs(RiderSim.Wrap(yaw - math.atan2(b.u, b.w))) * Mathf.Rad2Deg : 0f;
            float wantStumble = (!fallen && (_stumbleTimer > 0f || (b.air && yawErrDeg > visualConfig.windmillYawErrorDeg) || b.broken > 0.65f)) ? 1f : 0f;
            _stumbleWeight = ExpSmooth(_stumbleWeight, wantStumble, visualConfig.stumbleBlendRate, dt);

            bool airTuck = b.air && b.airT >= visualConfig.airTuckDelay;
            bool grabbing = !fallen && b.air && b.grabbing;
            bool simFlipping = !fallen && b.flipActive;
            bool flipState = _backflipActive || simFlipping || _poseOverride == RiderPoseOverride.BackflipTuck;

            int animPoseId = _poseOverride == RiderPoseOverride.MountProne ? (int)RiderPoseOverride.PronePaddle : (int)_poseOverride;

            // ---- Animator parameters (zero allocations)
            if (animator != null)
            {
                animator.SetFloat(HashCrouch, _crouch);
                animator.SetFloat(HashLean, _lean);
                animator.SetFloat(HashSpeed, _speedNorm);
                animator.SetBool(HashAirborne, airTuck);
                animator.SetBool(HashBigAir, b.big);
                animator.SetBool(HashGrab, grabbing);
                animator.SetBool(HashInTube, _tubeWeight > 0.2f);
                animator.SetBool(HashBackflip, flipState);
                animator.SetFloat(HashStumble, _stumbleWeight);
                animator.SetBool(HashBail, fallen && !_externalWipeControl);
                animator.SetInteger(HashPoseOverride, animPoseId);
                animator.SetBool(HashGoofy, _goofy);
                animator.SetFloat(HashVerticalVel, vy);
            }

            // ---- Procedural IK & Rigging targets (runs BEFORE Animator + RigBuilder!)
            if (proceduralRig != null && view.Deck != null)
            {
                proceduralRig.EvaluatePose(
                    dt,
                    simTime,
                    _crouch,
                    _lean,
                    speed,
                    yaw,
                    b.air,
                    grabbing,
                    _tubeWeight,
                    _stumbleWeight,
                    fallen,
                    _poseOverride,
                    view.Deck,
                    flipState);
            }

            // ---- Wetness & Low-tier Blob Shadow
            UpdateWetness(dt, in b, fallen);
            UpdateBlobShadow();

            _lastFall = b.fall;
        }

        private float ComputeCrouchTarget(in RiderState s, bool canLaunch, RiderVisualConfig vc)
        {
            float speed = s.Speed;
            float hard = Mathf.Abs(s.lean);
            float t = 0.30f + 0.12f * Mathf.Clamp01((speed - 8f) / 6f);
            if (s.up) t = 0.45f + vc.pumpCompressionAmp * Mathf.Sin(s.time * vc.pumpCompressionFreq);
            if (s.down) t = 0.68f;
            if (hard > 0.35f)
            {
                t = s.d > 2.8f
                    ? 0.32f + (s.lean > 0f ? 0.5f : 0.16f) * hard + vc.bottomTurnCompression * hard
                    : 0.42f - 0.3f * hard;
            }
            if (s.snap) t = 0.64f;
            if (canLaunch) t = 0.78f;
            if (s.air) t = s.flipActive ? 0.96f : (s.airT < vc.airTuckDelay ? 0.05f : (s.big ? 0.90f : 0.65f));
            if (_absorbTimer > 0f && !s.air) t = Mathf.Max(t, 0.85f * (_absorbTimer / vc.absorbLandingDuration));
            if (s.tubeV > 0.25f) t = Mathf.Max(t, 0.88f);
            if (s.fall != RiderFallState.Ok) t = 0.12f;
            return Mathf.Clamp(t, 0f, 1.05f);
        }

        // ------------------------------------------------------------------ Wetness
        private void UpdateWetness(float dt, in RiderState s, bool fallen)
        {
            if (_wetnessOverride.HasValue)
            {
                _wetness = _wetnessOverride.Value;
            }
            else
            {
                float target = _wetness;
                if (fallen || s.broken > 0.25f)
                {
                    target += visualConfig.wetGainOnWipeout * dt;
                }
                else if (s.tubeV > 0.2f)
                {
                    target += visualConfig.wetGainInTube * dt;
                }
                else if (!s.air)
                {
                    float carveSplash = Mathf.Abs(s.lean) * Mathf.Clamp01(s.Speed / 12f);
                    target += (carveSplash * visualConfig.wetGainInWater - visualConfig.wetDryRateRide) * dt;
                    target = Mathf.Max(target, visualConfig.wetBaselineRide);
                }
                else
                {
                    target -= visualConfig.wetDryRateAir * dt;
                }
                _wetness = Mathf.Clamp(target, visualConfig.wetMinimum, 1f);
            }

            if (Mathf.Abs(_wetness - _appliedWetness) > 0.005f)
                ApplyWetnessPropertyBlock(_wetness, false);
        }

        private void ApplyWetnessPropertyBlock(float wetness, bool force)
        {
            if (!force && Mathf.Abs(wetness - _appliedWetness) <= 0.005f) return;
            _appliedWetness = wetness;
            if (_wetMpb == null) _wetMpb = new MaterialPropertyBlock();
            _wetMpb.SetFloat(WetnessId, wetness);
            if (wettableRenderers == null) return;
            for (int i = 0; i < wettableRenderers.Length; i++)
            {
                Renderer r = wettableRenderers[i];
                if (r != null && r != blobShadowRenderer)
                    r.SetPropertyBlock(_wetMpb);
            }
        }

        // ------------------------------------------------------------------ Low-Tier Blob Shadow
        private void RefreshBlobShadowTier(QualityTier tier)
        {
            if (blobShadowRenderer != null)
                blobShadowRenderer.gameObject.SetActive(tier == QualityTier.Low);
        }

        private void UpdateBlobShadow()
        {
            if (blobShadowRenderer == null || !blobShadowRenderer.gameObject.activeSelf || !OceanSurface.IsReady) return;
            bool detached = _wiping || (_externalWipeControl && characterRoot != null && (view == null || characterRoot.parent != view.Deck));
            Vector3 p = detached && characterRoot != null ? characterRoot.position : view.VisualPosition;
            float3 n;
            float wy = OceanSurface.GetSurface(OceanSurface.Render, p.x, p.z, out n);
            float height = Mathf.Max(0f, p.y - wy);
            float t = Mathf.Clamp01(height / visualConfig.blobShadowMaxHeight);
            float radius = visualConfig.blobShadowBaseRadius * (1f + t * 0.55f);

            Transform st = blobShadowRenderer.transform;
            st.position = new Vector3(p.x, wy + 0.04f, p.z);
            st.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(n.x, n.y, n.z));
            st.localScale = new Vector3(radius * 2f, radius * 2.4f, 1f);

            Color c = _shadowBaseColor;
            c.a = Mathf.Lerp(visualConfig.blobShadowMaxAlpha, visualConfig.blobShadowMinAlpha, t);
            _shadowMpb.SetColor(ShadowColorId, c);
            blobShadowRenderer.SetPropertyBlock(_shadowMpb);
        }

        // ------------------------------------------------------------------ Wipeout Detach & Float
        private void BeginWipe(Vector3 worldPos, Vector3 worldVelocity)
        {
            if (_wiping || characterRoot == null) return;
            _wiping = true;
            _wipeWet = false;
            _wipeSeed++;

            characterRoot.SetParent(null, true);
            _wipePos = characterRoot.position;
            _wipeRot = characterRoot.rotation;

            float r1 = Hash(_wipeSeed * 3 + 1);
            float r2 = Hash(_wipeSeed * 3 + 2);
            float r3 = Hash(_wipeSeed * 3 + 3);
            _wipeVel = new Vector3(
                worldVelocity.x * visualConfig.wipeoutVelKeep + (r1 - 0.5f) * 2f,
                visualConfig.wipeoutUpSpeed,
                worldVelocity.z * visualConfig.wipeoutVelKeep + 1.2f);
            _wipeSpin = new Vector3(3f + r2 * 3f, (r3 - 0.5f) * 5f, (r1 - 0.5f) * 6f);

            if (leash != null) leash.SetWiping(true);
        }

        private void EndWipe()
        {
            if (!_wiping || characterRoot == null || view == null || view.Deck == null) return;
            _wiping = false;
            characterRoot.SetParent(view.Deck, false);
            characterRoot.localPosition = Vector3.zero;
            characterRoot.localRotation = Quaternion.identity;
            if (leash != null) leash.SetWiping(false);
        }

        private void UpdateWipe(float dt)
        {
            if (!_wiping || characterRoot == null || dt <= 0f || !OceanSurface.IsReady) return;
            float3 n;
            float wy = OceanSurface.GetSurface(OceanSurface.Render, _wipePos.x, _wipePos.z, out n);
            float restY = wy + 0.16f;

            if (!_wipeWet)
            {
                _wipeVel.y -= 9.81f * dt;
                _wipePos += _wipeVel * dt;
                if (_wipePos.y <= restY && _wipeVel.y < 0f)
                {
                    _wipeWet = true;
                    _wipeVel.y *= 0.3f;
                    _wipeSpin *= 0.35f;
                }
            }
            else
            {
                _wipeVel.y += (restY - _wipePos.y) * visualConfig.wipeoutBuoyancySpring * dt;
                _wipeVel.y *= Mathf.Exp(-visualConfig.wipeoutVerticalDamp * dt);
                float drag = Mathf.Exp(-visualConfig.wipeoutWaterDrag * dt);
                _wipeVel.x *= drag;
                float waveZ = rider.LastWave.speed * 0.65f;
                _wipeVel.z += (waveZ - _wipeVel.z) * (1f - Mathf.Exp(-1.6f * dt));
                _wipePos += _wipeVel * dt;
                _wipeSpin *= Mathf.Exp(-2.6f * dt);
            }

            // Leash tether clamp
            if (boardAnchors != null && boardAnchors.leashPlug != null)
            {
                Vector3 plug = boardAnchors.leashPlug.position;
                Vector3 delta = _wipePos - plug;
                float dist = delta.magnitude;
                if (dist > visualConfig.wipeoutMaxLeashDist && dist > 1e-4f)
                {
                    float pull = (dist - visualConfig.wipeoutMaxLeashDist) / dist;
                    _wipePos -= delta * pull * (1f - Mathf.Exp(-8f * dt));
                }
            }

            _wipeRot = Quaternion.Euler(_wipeSpin * (dt * Mathf.Rad2Deg)) * _wipeRot;
            characterRoot.SetPositionAndRotation(_wipePos, _wipeRot);
        }

        private static float ExpSmooth(float cur, float target, float rate, float dt)
        {
            if (dt <= 0f) return target;
            return cur + (target - cur) * (1f - Mathf.Exp(-rate * dt));
        }

        private static float Hash(int n)
        {
            unchecked
            {
                uint h = (uint)n * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
