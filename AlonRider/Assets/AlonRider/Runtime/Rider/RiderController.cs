using System;
using UnityEngine;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>Anything that can feed the rider: keyboard / pad / touch, a replay, a test script.</summary>
    public interface IRiderInputProvider
    {
        /// <summary>Called exactly once per fixed step, in FixedUpdate. Must be a pure function of what the player did, so physics stays deterministic.</summary>
        RiderInput SampleFixed(float dt);
        /// <summary>Forget latched presses and filter state (respawn, mode change).</summary>
        void Clear();
    }

    public delegate void RiderEventHandler(in RiderEvent e);

    /// <summary>
    /// Kinematic rider. Simulates in FixedUpdate (1/90 s) with <see cref="RiderSim"/>, keeps the previous and the current
    /// state for interpolation, follows the wave train of <see cref="WaveManager"/> and turns simulation events into C# events.
    /// It never moves a visible transform: <see cref="RiderView"/> does that in LateUpdate.
    /// Runs after WaveManager (execution order -100), so the water has already been stepped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RiderController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RiderConfig config;
        [SerializeField, Tooltip("The wave train. Found automatically when empty.")] private WaveManager waves;
        [SerializeField, Tooltip("Optional. A RiderInputSource on the same object or anywhere in the scene is used when empty.")] private RiderInputSource inputSource;

        [Header("Run")]
        [SerializeField] private RiderRunMode mode = RiderRunMode.Player;
        [SerializeField] private RiderStyle style = RiderStyle.Score;
        [SerializeField, Tooltip("Steer toward the wave face and align big airs automatically.")] private bool assist = true;
        [SerializeField, Tooltip("Reset by itself after a fall. Turn off when a game layer decides (game over): it then gets OnRespawnDue and calls Respawn().")]
        private bool autoRespawn = true;
        [SerializeField, Tooltip("World X where the rider starts.")] private float startX = 0f;
        [SerializeField, Tooltip("Place the rider on the first wave in Start.")] private bool respawnOnStart = true;

        // ---- state
        private RiderState _state;
        private RiderState _prev;
        private bool _teleported;
        private int _teleportCount;
        private int _stepCount;
        private bool _ready;
        private readonly RiderEventBuffer _events = new RiderEventBuffer();
        private IRiderInputProvider _provider;
        private Transform _anchor;
        private int _waveSlot = -1;
        private int _waveId = -1;
        private RiderWaveContext _lastWave;
        private bool _simSuspended;

        // ---- events (everything is raised right after the fixed step that produced it)
        /// <summary>Scoring hook: trick name and base points (before any multiplier).</summary>
        public event Action<string, int> OnTrick;
        /// <summary>Full trick data: text, a = points, b = (int)TrickKind, f0 = spins or tube seconds, scoreMultiplier of the wave.</summary>
        public event Action<RiderEvent> OnTrickDetailed;
        /// <summary>Raised every fixed step while the rider is credited tube time (after tubeCreditAfter seconds). Args: step seconds, total tube seconds.</summary>
        public event Action<float, float> OnTubeTime;
        public event Action OnTubeStart;
        public event Action<LandQuality> OnLand;
        /// <summary>a = quality, b = 1 big air, f0 air time, f1 yaw error, f2 spins (360s), f3 grab seconds.</summary>
        public event Action<RiderEvent> OnLandDetailed;
        public event Action<RiderFallState> OnWipeout;
        /// <summary>Wipeout with Diskarsya crash flag (true when caused by a bad backflip landing).</summary>
        public event Action<RiderFallState, bool> OnWipeoutDetailed;
        /// <summary>true = big air, false = small hop.</summary>
        public event Action<bool> OnTakeoff;
        public event Action OnRespawn;
        /// <summary>The fall is over and AutoRespawn is off: call Respawn() (or end the game).</summary>
        public event Action OnRespawnDue;
        /// <summary>VFX hook: tail spray each step, burst on takeoff and landing. Nothing consumes it yet (VFX come later).</summary>
        public event RiderEventHandler OnSpray;

        // ---- public surface
        public RiderState State { get { return _state; } }
        public RiderState PreviousState { get { return _prev; } }
        /// <summary>True for the step in which the rider was teleported (respawn). The view must not interpolate across it.</summary>
        public bool TeleportedThisStep { get { return _teleported; } }
        public int StepCount { get { return _stepCount; } }
        /// <summary>Increments on every teleport (respawn). The view snaps its smoothing when this changes.</summary>
        public int TeleportCount { get { return _teleportCount; } }
        public RiderConfig Config { get { return config; } }
        public WaveManager Waves { get { return waves; } }
        public bool IsReady { get { return _ready; } }
        public Transform FocusAnchor { get { return _anchor; } }
        public RiderWaveContext LastWave { get { return _lastWave; } }

        public RiderRunMode Mode { get { return mode; } set { SetMode(value); } }
        public RiderStyle Style { get { return style; } set { style = value; } }
        public bool Assist { get { return assist; } set { assist = value; } }
        public bool AutoRespawn { get { return autoRespawn; } set { autoRespawn = value; } }
        /// <summary>Part 5 recovery sets this true while RecoveryController drives the ragdoll/paddle cycle.</summary>
        public bool SimSuspended { get { return _simSuspended; } set { _simSuspended = value; } }
        public IRiderInputProvider InputProvider { get { return _provider; } }

        public RiderRules Rules
        {
            get
            {
                RiderRules r = default;
                r.play = mode == RiderRunMode.Player;
                r.chill = style == RiderStyle.Chill;
                r.assist = assist;
                r.autopilot = mode == RiderRunMode.Demo;
                r.autoRespawn = autoRespawn;
                return r;
            }
        }

        /// <summary>The game should be in big-air slow motion right now.</summary>
        public bool WantsSlowMotion { get { return _ready && RiderSim.WantsSlowMotion(_state, Rules, config); } }

        /// <summary>0..1 suggested black overlay: 1 right after a respawn, rises again just before one.</summary>
        public float ScreenFade
        {
            get
            {
                float f = _state.fade;
                if (_state.fall != RiderFallState.Ok && config != null)
                {
                    float hold = RiderSim.HoldTime(_state, config);
                    f = Mathf.Max(f, Mathf.Clamp01((_state.lost - (hold - 0.45f)) / 0.45f));
                }
                return f;
            }
        }

        // ------------------------------------------------------------------ lifecycle
        private void Awake()
        {
            if (waves == null) waves = RiderFind.First<WaveManager>();
            if (inputSource == null) inputSource = GetComponent<RiderInputSource>();
            if (inputSource == null) inputSource = RiderFind.First<RiderInputSource>();
            if (inputSource != null) _provider = inputSource;

            // The wave train is arranged around this transform, so it must hold the PHYSICS position (not the interpolated one).
            var go = new GameObject("RiderFocus");
            go.hideFlags = HideFlags.DontSave;
            _anchor = go.transform;
            _anchor.position = new Vector3(startX, 0f, 0f);
            if (waves != null) waves.Focus = _anchor;
        }

        private void Start()
        {
            if (config == null) { Debug.LogError("RiderController: no RiderConfig assigned.", this); enabled = false; return; }
            if (waves == null) { Debug.LogError("RiderController: no WaveManager in the scene.", this); enabled = false; return; }
            if (Mathf.Abs(Time.fixedDeltaTime - 1f / 90f) > 0.0001f)
                Debug.LogWarning("RiderController: Time.fixedDeltaTime is " + Time.fixedDeltaTime + ", the rider is tuned for 1/90 s.", this);

            _state = RiderState.CreateInitial(config);
            _state.x = startX;
            _ready = true;
            if (respawnOnStart) Respawn();
        }

        private void OnDestroy()
        {
            if (_anchor != null) Destroy(_anchor.gameObject);
            if (waves != null && waves.Focus == _anchor) waves.Focus = null;
        }

        public void SetInputProvider(IRiderInputProvider provider)
        {
            _provider = provider;
        }

        public void SetMode(RiderRunMode newMode)
        {
            if (mode == newMode) return;
            mode = newMode;
            if (_provider != null) _provider.Clear();
            if (_ready) Respawn();
        }

        /// <summary>Prototype play(): start a run in the given style on the wave in front of the rider.</summary>
        public void StartRun(RiderStyle runStyle)
        {
            style = runStyle;
            mode = RiderRunMode.Player;
            if (_provider != null) _provider.Clear();
            if (_ready) Respawn();
        }

        // ------------------------------------------------------------------ stepping
        private void FixedUpdate()
        {
            if (!_ready || _simSuspended) return;
            float dt = Time.fixedDeltaTime;
            RiderInput inp = default;
            if (_provider != null)
            {
                inp = _provider.SampleFixed(dt);          // always sampled so presses never go stale
                if (mode == RiderRunMode.Demo) inp = default;
            }
            StepOnce(inp, dt);
        }

        /// <summary>One simulation step. FixedUpdate calls this; tests and replays may call it directly (disable the component first).</summary>
        public bool StepOnce(in RiderInput inp, float dt)
        {
            RiderWaveContext ctx;
            if (!ResolveWave(out ctx)) return false;

            _prev = _state;
            _teleported = false;
            _events.Clear();
            RiderSim.Step(ref _state, inp, ctx, config, Rules, dt, _events);
            _lastWave = ctx;

            if (_state.respawned) SeatOnWave(_waveSlot);
            UpdateAnchor();
            if (_state.respawned) { _prev = _state; _teleported = true; _teleportCount++; }
            _stepCount++;
            Dispatch();
            return true;
        }

        private bool ResolveWave(out RiderWaveContext ctx)
        {
            ctx = default;
            WaveInfo info;
            bool got = waves.TryGetCurrentWave(out info);
            if (!got && _waveSlot >= 0 && waves.TryGetWave(_waveSlot, out info) && info.id == _waveId) got = true;
            if (!got) got = waves.TryGetUpcomingWave(out info);
            if (!got || !OceanSurface.IsReady) return false;

            _waveSlot = info.slot;
            _waveId = info.id;
            ctx.valid = true;
            ctx.frame = OceanSurface.Physics;
            ctx.crestZ = info.crestZ;
            ctx.uShift = info.uShift;
            ctx.peelX = info.peelX;
            ctx.speed = info.speed;
            ctx.tubeCapable = info.tubeCapable;
            ctx.scoreMultiplier = info.scoreMultiplier;
            ctx.waveId = info.id;
            ctx.waveSize = (int)info.size;
            ctx.hasWaveSize = true;
            return true;
        }

        /// <summary>The wave manager owns the peel line: put it behind the rider and snap Z onto the face.</summary>
        private void SeatOnWave(int slot)
        {
            float z;
            if (slot >= 0 && waves.TryPlaceFocusOnWave(slot, _state.x, config.respawnDistance, config.respawnPeelBehind, out z))
                _state.z = z;
        }

        private void UpdateAnchor()
        {
            _anchor.position = new Vector3(_state.x, _state.y, _state.z);
        }

        /// <summary>Keeps WaveManager focus tracking the recovering surfer while RiderSim is suspended.</summary>
        public void SetExternalFocus(Vector3 worldPos)
        {
            if (_anchor != null) _anchor.position = worldPos;
        }

        /// <summary>
        /// Part 5 recovery handoff: resumes RiderSim on the caught wave with matching world velocity
        /// and ZERO teleporting (does not increment TeleportCount or fade screen).
        /// </summary>
        public void HandOffFromRecovery(float x, float y, float z, float yaw, float u, float w, int waveSlot)
        {
            if (!_ready) return;
            _simSuspended = false;

            if (waveSlot >= 0 && waves != null)
            {
                WaveInfo info;
                if (waves.TryGetWave(waveSlot, out info))
                {
                    _waveSlot = info.slot;
                    _waveId = info.id;
                    float curD = z - waves.GetCrestZ(_waveSlot, x);
                    float dummyZ;
                    waves.TryPlaceFocusOnWave(_waveSlot, x, curD, config.respawnPeelBehind, out dummyZ);
                }
            }

            RiderWaveContext ctx;
            ResolveWave(out ctx);
            _lastWave = ctx;

            _state.x = x;
            _state.y = y;
            _state.z = z;
            _state.yaw = yaw;
            _state.u = u;
            _state.w = w;
            _state.lean = 0f;
            _state.fall = RiderFallState.Ok;
            _state.lost = 0f;
            _state.ride = 0f;
            _state.air = false;
            _state.big = false;
            _state.vy = 0f;
            _state.airT = 0f;
            _state.spin = 0f;
            _state.grabT = 0f;
            _state.grabbing = false;
            _state.jumpBuf = 0f;
            _state.jumpOK = false;
            _state.snap = false;
            _state.bt = 0f; _state.tt = 0f; _state.cut = 0f; _state.side = 0;
            _state.tubeT = 0f; _state.tubeV = 0f;
            _state.fade = 0f;
            _state.respawned = false;
            _state.respawnDueSent = false;
            _state.sinceLaunchable = 99f;
            _state.flipActive = false;
            _state.flipAngle = 0f;
            _state.flipRateMult = 1f;
            _state.flipAvail = false;
            _state.flipTooLow = false;
            _state.flipRemTime = 0f;
            _state.flipGrabbed = false;
            _state.lastLandPitchErrDeg = 0f;
            _state.lastLandDiskarsya = false;
            _state.d = ctx.valid ? (z - RiderSim.CrestAt(ctx, x)) : config.respawnDistance;
            _state.carry = 1f;

            _prev = _state;
            _teleported = false;
            UpdateAnchor();
            if (_provider != null) _provider.Clear();
            if (OnRespawn != null) OnRespawn();
        }

        /// <summary>Puts the rider back on the wave in play (or the next one coming) at the same X, like the prototype reset().</summary>
        public void Respawn()
        {
            if (!_ready) return;
            _simSuspended = false;
            RiderWaveContext ctx;
            if (!ResolveWave(out ctx))
            {
                waves.ResetWaves();
                if (!ResolveWave(out ctx)) return;
            }
            RiderSim.ResetInPlace(ref _state, ctx, config);
            _state.d = config.respawnDistance;
            SeatOnWave(_waveSlot);
            UpdateAnchor();
            _prev = _state;
            _teleported = true;
            _teleportCount++;
            if (_provider != null) _provider.Clear();
            if (OnRespawn != null) OnRespawn();
        }

        // ------------------------------------------------------------------ events
        private void Dispatch()
        {
            int n = _events.Count;
            for (int i = 0; i < n; i++)
            {
                RiderEvent e = _events.Items[i];
                switch (e.type)
                {
                    case RiderEventType.Trick:
                        if (OnTrick != null) OnTrick(e.text, e.a);
                        if (OnTrickDetailed != null) OnTrickDetailed(e);
                        break;
                    case RiderEventType.TubeStart:
                        if (OnTubeStart != null) OnTubeStart();
                        break;
                    case RiderEventType.TubeTime:
                        if (OnTubeTime != null) OnTubeTime(e.f0, e.f1);
                        break;
                    case RiderEventType.Takeoff:
                        if (OnTakeoff != null) OnTakeoff(e.a == 1);
                        break;
                    case RiderEventType.Land:
                        if (OnLand != null) OnLand((LandQuality)e.a);
                        if (OnLandDetailed != null) OnLandDetailed(e);
                        break;
                    case RiderEventType.Wipeout:
                        if (OnWipeout != null) OnWipeout((RiderFallState)e.a);
                        if (OnWipeoutDetailed != null) OnWipeoutDetailed((RiderFallState)e.a, e.b != 0);
                        break;
                    case RiderEventType.Respawn:
                        if (OnRespawn != null) OnRespawn();
                        break;
                    case RiderEventType.RespawnDue:
                        if (OnRespawnDue != null) OnRespawnDue();
                        break;
                    case RiderEventType.Spray:
                        if (OnSpray != null) OnSpray(in e);
                        break;
                }
            }
        }
    }

    /// <summary>FindFirstObjectByType on Unity 6, FindObjectOfType before (same guard as Part 1).</summary>
    internal static class RiderFind
    {
        public static T First<T>() where T : UnityEngine.Object
        {
#if UNITY_6000_0_OR_NEWER
            return UnityEngine.Object.FindFirstObjectByType<T>();
#else
            return UnityEngine.Object.FindObjectOfType<T>();
#endif
        }
    }
}
