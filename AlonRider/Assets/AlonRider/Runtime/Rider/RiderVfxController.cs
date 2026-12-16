using Unity.Mathematics;
using UnityEngine;
using AlonRider.Core;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// Part 8 pooled ParticleSystem controller (mobile-safe, zero VFX Graph, zero per-frame GC allocations).
    /// Produces:
    /// - Board tail spray + rail carve spray tied to lean/speed &amp; snaps
    /// - Wake / foam trail on water behind the board (and paddle strokes in recovery)
    /// - Breaking wave lip mist near the active peel line
    /// - Landing / takeoff / wipeout / Diskarsya / recovery splash bursts
    /// - Barrel / tube rushing mist + trailing drag-hand rooster spray
    /// - Underwater rising bubbles
    /// All capacities &amp; emission rates scale automatically with <see cref="QualityTierManager"/>.
    /// </summary>
    [DefaultExecutionOrder(0)]
    [DisallowMultipleComponent]
    public sealed class RiderVfxController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private VfxConfig config;

        [Header("Scene References (auto-found if empty)")]
        [SerializeField] private RiderController rider;
        [SerializeField] private RiderView view;
        [SerializeField] private WaveManager waves;
        [SerializeField] private RiderProceduralRig proceduralRig;
        [SerializeField] private RecoveryController recovery;
        [SerializeField] private RecoveryUnderwaterFx underwaterFx;

        private VfxProceduralTextures _tex;
        private VfxTierBudget _budget;
        private QualityTier _activeTier = QualityTier.Medium;
        private bool _ownsConfig;
        private bool _subscribed;

        // 8 pre-allocated pooled ParticleSystems
        private ParticleSystem _tailSprayPS;
        private ParticleSystem _railSprayPS;
        private ParticleSystem _wakeTrailPS;
        private ParticleSystem _lipMistPS;
        private ParticleSystem _splashBurstPS;
        private ParticleSystem _tubeSprayPS;
        private ParticleSystem _dragHandSprayPS;
        private ParticleSystem _bubblePS;

        // Stochastic fractional accumulators & deterministic RNG (zero allocation)
        private float _tailCarry;
        private float _railCarry;
        private float _wakeCarry;
        private float _lipCarry;
        private float _tubeCarry;
        private float _dragCarry;
        private float _bubbleCarry;
        private float _prevPaddlePhase;
        private bool _hasPrevPaddle;
        private uint _rng = 0x6A09E667u;

        // Cached EmitParams (value type reused in place)
        private ParticleSystem.EmitParams _emit;

        public VfxConfig Config { get { return config; } }
        public QualityTier ActiveTier { get { return _activeTier; } }
        public VfxTierBudget ActiveBudget { get { return _budget; } }

        public void BindReferences(
            VfxConfig vfxConfig,
            RiderController riderCtrl,
            RiderView riderView,
            WaveManager waveMgr,
            RiderProceduralRig rig,
            RecoveryController recoveryCtrl,
            RecoveryUnderwaterFx uwFx)
        {
            config = vfxConfig;
            rider = riderCtrl;
            view = riderView;
            waves = waveMgr;
            proceduralRig = rig;
            recovery = recoveryCtrl;
            underwaterFx = uwFx;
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
                config = ScriptableObject.CreateInstance<VfxConfig>();
                _ownsConfig = true;
            }
            if (rider == null) rider = RiderFind.First<RiderController>();
            if (view == null) view = RiderFind.First<RiderView>();
            if (waves == null) waves = RiderFind.First<WaveManager>();
            if (proceduralRig == null && view != null && view.CharacterAnimator != null)
                proceduralRig = view.CharacterAnimator.ProceduralRig;
            if (proceduralRig == null) proceduralRig = RiderFind.First<RiderProceduralRig>();
            if (recovery == null) recovery = RiderFind.First<RecoveryController>();
            if (underwaterFx == null) underwaterFx = RiderFind.First<RecoveryUnderwaterFx>();

            if (_tex == null) _tex = new VfxProceduralTextures();
            EnsurePoolsBuilt();
            ApplyQualityTier(QualityTierManager.Current);
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (!_subscribed)
            {
                QualityTierManager.TierChanged += ApplyQualityTier;
                if (rider != null)
                {
                    rider.OnSpray += HandleRiderSpray;
                    rider.OnWipeoutDetailed += HandleWipeoutDetailed;
                    rider.OnTakeoff += HandleTakeoff;
                }
                if (recovery != null)
                {
                    recovery.OnSplash += HandleRecoverySplash;
                }
                _subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                QualityTierManager.TierChanged -= ApplyQualityTier;
                if (rider != null)
                {
                    rider.OnSpray -= HandleRiderSpray;
                    rider.OnWipeoutDetailed -= HandleWipeoutDetailed;
                    rider.OnTakeoff -= HandleTakeoff;
                }
                if (recovery != null)
                {
                    recovery.OnSplash -= HandleRecoverySplash;
                }
                _subscribed = false;
            }
        }

        private void OnDestroy()
        {
            _tex?.Dispose();
            _tex = null;
            if (_ownsConfig && config != null) Destroy(config);
        }

        public void ApplyQualityTier(QualityTier tier)
        {
            _activeTier = tier;
            if (config == null) return;
            _budget = config.ComputeTierBudget(tier);

            SetMaxParticles(_tailSprayPS, config.ScaleCap(config.tailSprayCap, tier));
            SetMaxParticles(_railSprayPS, config.ScaleCap(config.railSprayCap, tier));
            SetMaxParticles(_wakeTrailPS, config.ScaleCap(config.wakeTrailCap, tier));
            SetMaxParticles(_lipMistPS, config.ScaleCap(config.lipMistCap, tier));
            SetMaxParticles(_splashBurstPS, config.ScaleCap(config.splashBurstCap, tier));
            SetMaxParticles(_tubeSprayPS, config.ScaleCap(config.tubeSprayCap, tier));
            SetMaxParticles(_dragHandSprayPS, config.ScaleCap(config.dragHandCap, tier));
            SetMaxParticles(_bubblePS, config.ScaleCap(config.bubbleCap, tier));
        }

        public void ClearAllParticles()
        {
            ClearPool(_tailSprayPS);
            ClearPool(_railSprayPS);
            ClearPool(_wakeTrailPS);
            ClearPool(_lipMistPS);
            ClearPool(_splashBurstPS);
            ClearPool(_tubeSprayPS);
            ClearPool(_dragHandSprayPS);
            ClearPool(_bubblePS);
        }

        // ------------------------------------------------------------------ Pool Construction
        private void EnsurePoolsBuilt()
        {
            if (_tailSprayPS != null) return;
            _tailSprayPS = CreatePool("VFX_TailSpray", _tex.SprayMat, config.tailSprayCap, 0.38f, 0.68f, 0.14f, 0.36f, 0.45f, config.sprayTint, true);
            _railSprayPS = CreatePool("VFX_RailCarveSpray", _tex.SprayMat, config.railSprayCap, 0.32f, 0.58f, 0.12f, 0.30f, 0.55f, config.sprayTint, true);
            _wakeTrailPS = CreatePool("VFX_WakeFoamTrail", _tex.SprayMat, config.wakeTrailCap, 0.65f, 1.15f, 0.24f, 0.54f, 0.02f, config.foamWakeTint, true);
            _lipMistPS = CreatePool("VFX_WaveLipMist", _tex.SprayMat, config.lipMistCap, 0.60f, 1.10f, 0.28f, 0.68f, 0.14f, config.lipMistTint, true);
            _splashBurstPS = CreatePool("VFX_SplashBurst", _tex.SprayMat, config.splashBurstCap, 0.48f, 0.92f, 0.18f, 0.48f, 0.85f, config.sprayTint, true);
            _tubeSprayPS = CreatePool("VFX_TubeSpray", _tex.SprayMat, config.tubeSprayCap, 0.32f, 0.58f, 0.18f, 0.44f, 0.18f, config.lipMistTint, true);
            _dragHandSprayPS = CreatePool("VFX_DragHandSpray", _tex.SprayMat, config.dragHandCap, 0.28f, 0.50f, 0.10f, 0.22f, 0.42f, config.sprayTint, true);
            _bubblePS = CreatePool("VFX_UnderwaterBubbles", _tex.BubbleMat, config.bubbleCap, 0.60f, 1.25f, 0.03f, 0.09f, -0.35f, config.bubbleTint, false);
        }

        private ParticleSystem CreatePool(
            string poolName,
            Material mat,
            int maxParticles,
            float lifeMin,
            float lifeMax,
            float sizeMin,
            float sizeMax,
            float gravityMult,
            Color tint,
            bool growOverLife)
        {
            var go = new GameObject(poolName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = Mathf.Clamp(maxParticles, 8, 512);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startSpeed = 0f;
            main.gravityModifier = gravityMult;
            main.startColor = tint;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.14f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = new ParticleSystem.MinMaxGradient(grad);

            if (growOverLife)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                var curve = new AnimationCurve(
                    new Keyframe(0f, 0.55f),
                    new Keyframe(0.35f, 1.05f),
                    new Keyframe(1f, 1.45f)
                );
                sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
            }

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
                rend.sortMode = ParticleSystemSortMode.Distance;
            }
            return ps;
        }

        private static void SetMaxParticles(ParticleSystem ps, int maxCap)
        {
            if (ps == null) return;
            var main = ps.main;
            main.maxParticles = maxCap;
        }

        private static void ClearPool(ParticleSystem ps)
        {
            if (ps != null) ps.Clear();
        }

        // ------------------------------------------------------------------ Event Bursts
        private void HandleRiderSpray(in RiderEvent e)
        {
            if (config == null || _tailSprayPS == null) return;
            SprayKind kind = (SprayKind)e.a;
            Vector3 p = new Vector3(e.pos.x, e.pos.y, e.pos.z);
            Vector3 v = new Vector3(e.vel.x, e.vel.y, e.vel.z);

            if (kind == SprayKind.Tail)
            {
                _tailCarry += e.f0 * _budget.rateScale;
                int count = (int)_tailCarry;
                if (count <= 0) return;
                _tailCarry -= count;
                if (count > 8) count = 8;

                float fx = Mathf.Sin(e.yaw);
                float fz = Mathf.Cos(e.yaw);
                float rx = fz;
                float rz = -fx;
                bool snapping = e.f3 > 0.5f;
                float sidePush = Mathf.Sign(e.f1) * Mathf.Clamp(Mathf.Abs(e.f1) * 0.45f, 0.6f, 3.6f);

                for (int i = 0; i < count; i++)
                {
                    Vector3 spawn = p - new Vector3(fx, 0f, fz) * (0.45f + Rand01() * 0.25f)
                                      + new Vector3(rx, 0f, rz) * RandRange(-0.18f, 0.18f);
                    Vector3 vel = v * 0.25f
                                - new Vector3(fx, 0f, fz) * RandRange(1.2f, snapping ? 4.4f : 2.8f)
                                + new Vector3(rx, 0f, rz) * (sidePush + RandRange(-1.1f, 1.1f))
                                + Vector3.up * RandRange(0.9f, snapping ? 3.2f : 2.1f);
                    EmitParticle(_tailSprayPS, spawn, vel,
                        RandRange(0.14f, snapping ? 0.34f : 0.26f),
                        RandRange(0.32f, 0.58f),
                        config.sprayTint);
                }
            }
            else if (kind == SprayKind.Takeoff || kind == SprayKind.Land)
            {
                float scale = kind == SprayKind.Takeoff ? config.takeoffBurstScale : config.landingBurstScale;
                int count = Mathf.Clamp(Mathf.RoundToInt(e.f0 * scale * _budget.rateScale), 2, 26);
                float power = Mathf.Clamp(e.f4, 0.5f, 2.2f);
                EmitRadialSplash(p, v * 0.3f, count, 1.4f * power, 3.6f * power, 1.2f * power, 3.4f * power);
            }
        }

        private void HandleTakeoff(bool big)
        {
            if (config == null || rider == null) return;
            if (!big) return;
            RiderState s = rider.State;
            Vector3 p = view != null && view.Board != null ? view.Board.position : new Vector3(s.x, s.y, s.z);
            int count = Mathf.Clamp(Mathf.RoundToInt(10f * config.takeoffBurstScale * _budget.rateScale), 3, 18);
            EmitRadialSplash(p, new Vector3(s.u * 0.2f, 0f, s.w * 0.2f), count, 1.5f, 3.2f, 1.6f, 3.5f);
        }

        private void HandleWipeoutDetailed(RiderFallState fall, bool isDiskarsya)
        {
            if (config == null || rider == null) return;
            RiderState s = rider.State;
            Vector3 p = view != null && view.Board != null ? view.Board.position : new Vector3(s.x, s.y, s.z);
            float mult = isDiskarsya ? config.diskarsyaBurstMult : 1f;
            int count = Mathf.Clamp(Mathf.RoundToInt(22f * config.wipeoutBurstScale * mult * _budget.rateScale), 6, 44);
            EmitRadialSplash(p, new Vector3(s.u * 0.25f, 0.4f, s.w * 0.25f), count, 2.0f * mult, 4.8f * mult, 2.4f * mult, 5.2f * mult);
        }

        private void HandleRecoverySplash(Vector3 worldPos, float strength)
        {
            if (config == null) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(6f, 24f, strength) * _budget.rateScale), 3, 28);
            float spd = Mathf.Lerp(1.6f, 4.4f, strength);
            EmitRadialSplash(worldPos, Vector3.zero, count, spd * 0.6f, spd * 1.1f, spd * 0.7f, spd * 1.35f);
        }

        // ------------------------------------------------------------------ Continuous Frame VFX
        private void LateUpdate()
        {
            if (config == null || rider == null || !rider.IsReady || !OceanSurface.IsReady) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool recovering = recovery != null && recovery.IsRecovering;
            RiderState s = rider.State;
            Vector3 boardPos = view != null && view.Board != null ? view.Board.position : new Vector3(s.x, s.y, s.z);
            float yaw = view != null ? view.VisualYaw : s.yaw;
            float fx = Mathf.Sin(yaw);
            float fz = Mathf.Cos(yaw);
            Vector3 fwdXZ = new Vector3(fx, 0f, fz);
            Vector3 rightXZ = new Vector3(fz, 0f, -fx);

            // 1. Continuous Rail Carve Spray + Wake Trail during normal riding
            if (!recovering && s.fall == RiderFallState.Ok && !s.air)
            {
                float waveSpd = rider.LastWave.valid ? rider.LastWave.speed : 0f;
                Vector3 worldVel = new Vector3(s.u, 0f, s.w + s.carry * waveSpd);
                float spd = worldVel.magnitude;

                if (_budget.enableRailSpray && spd >= config.minSpraySpeed)
                {
                    float absLean = Mathf.Abs(s.lean);
                    if (absLean >= config.railLeanThreshold)
                    {
                        float leanFactor = Mathf.Clamp01((absLean - config.railLeanThreshold) / (1f - config.railLeanThreshold));
                        float spdFactor = Mathf.Clamp01((spd - config.minSpraySpeed) / 9f);
                        float rate = config.railSprayMaxRate * leanFactor * (0.35f + 0.65f * spdFactor) * _budget.rateScale;
                        _railCarry += rate * dt;
                        int n = Mathf.Min((int)_railCarry, 6);
                        if (n > 0)
                        {
                            _railCarry -= n;
                            float carveSide = s.lean >= 0f ? 1f : -1f; // inside rail
                            for (int i = 0; i < n; i++)
                            {
                                Vector3 origin = boardPos + rightXZ * (carveSide * 0.24f) + fwdXZ * RandRange(-0.55f, 0.30f);
                                Vector3 vel = worldVel * 0.18f
                                            + rightXZ * (carveSide * RandRange(1.4f, 3.8f) * (0.5f + leanFactor * 0.7f))
                                            - fwdXZ * RandRange(0.4f, 1.8f)
                                            + Vector3.up * RandRange(0.8f, 2.5f);
                                EmitParticle(_railSprayPS, origin, vel, RandRange(0.12f, 0.26f), RandRange(0.28f, 0.50f), config.sprayTint);
                            }
                        }
                    }
                }

                // Wake foam ribbon behind tail
                if (spd >= config.minSpraySpeed * 0.7f)
                {
                    float wakeRate = config.wakeTrailRate * Mathf.Clamp01(spd / 9f) * _budget.rateScale;
                    _wakeCarry += wakeRate * dt;
                    int n = Mathf.Min((int)_wakeCarry, 4);
                    if (n > 0)
                    {
                        _wakeCarry -= n;
                        for (int i = 0; i < n; i++)
                        {
                            Vector3 tail = boardPos - fwdXZ * 0.85f + rightXZ * RandRange(-0.22f, 0.22f);
                            tail.y = OceanSurface.GetHeight(OceanSurface.Render, tail.x, tail.z) + 0.03f;
                            Vector3 vel = rightXZ * RandRange(-0.55f, 0.55f) - fwdXZ * RandRange(0.3f, 0.9f) + Vector3.up * 0.12f;
                            EmitParticle(_wakeTrailPS, tail, vel, RandRange(0.26f, 0.52f), RandRange(0.60f, 1.05f), config.foamWakeTint);
                        }
                    }
                }

                // 2. Tube Barrel Spray & Trailing Drag-Hand Spray
                if (_budget.enableTubeSpray && s.tubeV > 0.08f)
                {
                    _tubeCarry += config.tubeSprayRate * s.tubeV * _budget.rateScale * dt;
                    int n = Mathf.Min((int)_tubeCarry, 5);
                    if (n > 0)
                    {
                        _tubeCarry -= n;
                        for (int i = 0; i < n; i++)
                        {
                            Vector3 origin = boardPos + Vector3.up * RandRange(0.55f, 1.35f) + rightXZ * RandRange(-0.9f, 0.9f) + fwdXZ * RandRange(0.5f, 2.2f);
                            Vector3 vel = -fwdXZ * RandRange(2.4f, 4.8f) + Vector3.up * RandRange(-0.3f, 0.8f) + rightXZ * RandRange(-0.6f, 0.6f);
                            EmitParticle(_tubeSprayPS, origin, vel, RandRange(0.20f, 0.40f), RandRange(0.28f, 0.50f), config.lipMistTint);
                        }
                    }
                }

                if (_budget.enableDragHandSpray && proceduralRig != null && proceduralRig.TubeDragActive01 > 0.15f)
                {
                    _dragCarry += config.dragHandSprayRate * proceduralRig.TubeDragActive01 * _budget.rateScale * dt;
                    int n = Mathf.Min((int)_dragCarry, 4);
                    if (n > 0)
                    {
                        _dragCarry -= n;
                        Vector3 handPos = proceduralRig.TrailHandWorldPos;
                        for (int i = 0; i < n; i++)
                        {
                            Vector3 origin = handPos + RandRange(-0.06f, 0.06f) * Vector3.one;
                            Vector3 vel = -fwdXZ * RandRange(1.5f, 3.2f) + Vector3.up * RandRange(0.7f, 1.8f) + rightXZ * RandRange(-0.5f, 0.5f);
                            EmitParticle(_dragHandSprayPS, origin, vel, RandRange(0.10f, 0.20f), RandRange(0.24f, 0.44f), config.sprayTint);
                        }
                    }
                }
            }
            else if (recovering)
            {
                // Paddle / Catch wake & alternating hand-dip splashes
                RecoveryPhase ph = recovery.Phase;
                if (ph == RecoveryPhase.Paddle || ph == RecoveryPhase.Catch)
                {
                    _wakeCarry += config.wakeTrailRate * 0.45f * _budget.rateScale * dt;
                    int nw = Mathf.Min((int)_wakeCarry, 3);
                    if (nw > 0)
                    {
                        _wakeCarry -= nw;
                        Vector3 tail = boardPos - fwdXZ * 0.78f + rightXZ * RandRange(-0.18f, 0.18f);
                        tail.y = OceanSurface.GetHeight(OceanSurface.Render, tail.x, tail.z) + 0.03f;
                        for (int i = 0; i < nw; i++)
                            EmitParticle(_wakeTrailPS, tail, -fwdXZ * 0.6f + Vector3.up * 0.15f, RandRange(0.20f, 0.38f), RandRange(0.45f, 0.75f), config.foamWakeTint);
                    }

                    if (proceduralRig != null && ph == RecoveryPhase.Paddle)
                    {
                        float pPhase = proceduralRig.PaddleStrokePhase;
                        if (_hasPrevPaddle)
                        {
                            // Fire crisp hand splash whenever sin(phase) or sin(phase+PI) crosses downward water dip
                            float prevSin = Mathf.Sin(_prevPaddlePhase);
                            float curSin = Mathf.Sin(pPhase);
                            if (prevSin >= 0f && curSin < 0f) EmitPaddleHandSplash(boardPos - rightXZ * 0.46f + fwdXZ * 0.28f);
                            if (prevSin <= 0f && curSin > 0f) EmitPaddleHandSplash(boardPos + rightXZ * 0.46f + fwdXZ * 0.28f);
                        }
                        _prevPaddlePhase = pPhase;
                        _hasPrevPaddle = true;
                    }
                }
                else
                {
                    _hasPrevPaddle = false;
                }

                // Continuous underwater bubble stream while submerged
                bool sub = ph == RecoveryPhase.Underwater || (underwaterFx != null && underwaterFx.UnderwaterWeight > 0.35f);
                if (sub)
                {
                    _bubbleCarry += 18f * _budget.rateScale * dt;
                    int nb = Mathf.Min((int)_bubbleCarry, 4);
                    if (nb > 0)
                    {
                        _bubbleCarry -= nb;
                        Vector3 riderPos = recovery.RiderWorldPosition;
                        for (int i = 0; i < nb; i++)
                        {
                            Vector3 bp = riderPos + new Vector3(RandRange(-0.35f, 0.35f), RandRange(-0.15f, 0.3f), RandRange(-0.35f, 0.35f));
                            Vector3 bv = new Vector3(RandRange(-0.25f, 0.25f), RandRange(0.4f, 1.1f), RandRange(-0.25f, 0.25f));
                            EmitParticle(_bubblePS, bp, bv, RandRange(0.035f, 0.085f), RandRange(0.55f, 1.1f), config.bubbleTint);
                        }
                    }
                }
            }
            else
            {
                _hasPrevPaddle = false;
            }

            // 3. Wave Lip Mist drifting off breaking curl behind peel line (Medium + High tiers)
            if (_budget.enableLipMist && waves != null)
            {
                WaveInfo w;
                if (waves.TryGetCurrentWave(out w) || waves.TryGetUpcomingWave(out w))
                {
                    if (w.valid && w.amplitude > 0.35f)
                    {
                        float lipRate = config.waveLipMistRate * w.amplitude * _budget.rateScale;
                        _lipCarry += lipRate * dt;
                        int nl = Mathf.Min((int)_lipCarry, 4);
                        if (nl > 0)
                        {
                            _lipCarry -= nl;
                            float span = Mathf.Max(4f, 14f);
                            for (int i = 0; i < nl; i++)
                            {
                                float lipX = w.peelX - RandRange(0.2f, span);
                                float lipZ = waves.GetCrestZ(w.slot, lipX) + RandRange(-0.3f, 0.6f);
                                float lipY = OceanSurface.GetHeight(OceanSurface.Render, lipX, lipZ) + 0.12f;
                                Vector3 lp = new Vector3(lipX, lipY, lipZ);
                                Vector3 lv = new Vector3(RandRange(-0.8f, 0.4f), RandRange(0.55f, 1.45f), w.speed * 0.45f + RandRange(-0.4f, 0.6f));
                                EmitParticle(_lipMistPS, lp, lv, RandRange(0.32f, 0.65f), RandRange(0.55f, 1.05f), config.lipMistTint);
                            }
                        }
                    }
                }
            }
        }

        private void EmitPaddleHandSplash(Vector3 worldPos)
        {
            worldPos.y = OceanSurface.GetHeight(OceanSurface.Render, worldPos.x, worldPos.z) + 0.04f;
            int n = Mathf.Clamp(Mathf.RoundToInt(3f * _budget.rateScale), 1, 4);
            for (int i = 0; i < n; i++)
            {
                Vector3 vel = new Vector3(RandRange(-0.8f, 0.8f), RandRange(0.9f, 1.9f), RandRange(-1.1f, -0.2f));
                EmitParticle(_railSprayPS, worldPos, vel, RandRange(0.09f, 0.16f), RandRange(0.22f, 0.38f), config.sprayTint);
            }
        }

        private void EmitRadialSplash(Vector3 center, Vector3 baseVel, int count, float minSide, float maxSide, float minUp, float maxUp)
        {
            if (_splashBurstPS == null || count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                float ang = Rand01() * Mathf.PI * 2f;
                float rSpd = RandRange(minSide, maxSide);
                Vector3 offset = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * RandRange(0.05f, 0.45f);
                Vector3 vel = baseVel + new Vector3(Mathf.Cos(ang) * rSpd, RandRange(minUp, maxUp), Mathf.Sin(ang) * rSpd);
                EmitParticle(_splashBurstPS, center + offset, vel, RandRange(0.18f, 0.45f), RandRange(0.45f, 0.88f), config.sprayTint);
            }
        }

        private void EmitParticle(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float lifetime, Color color)
        {
            if (ps == null) return;
            _emit.position = pos;
            _emit.velocity = vel;
            _emit.startSize = size;
            _emit.startLifetime = lifetime;
            _emit.startColor = color;
            _emit.applyShapeToPosition = false;
            ps.Emit(_emit, 1);
        }

        private float Rand01()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return (_rng & 0xFFFFu) / 65536f;
        }

        private float RandRange(float min, float max)
        {
            return min + (max - min) * Rand01();
        }
    }
}
