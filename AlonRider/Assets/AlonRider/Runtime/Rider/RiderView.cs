using UnityEngine;
using Unity.Mathematics;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// Draws the rider and board. Never touches the simulation: in Update (order -20, right after WaveManager.Update at -100)
    /// it blends the previous and current fixed-step states with the same alpha WaveManager uses for the water,
    /// samples the RENDER water frame for the board, and orients the board with a damped spring.
    /// Running in Update ensures RiderAnimator (-15) and Animator/RigBuilder see the current frame's board pose
    /// with zero 1-frame IK lag, while RiderTestCamera (LateUpdate +100) follows VisualPosition smoothly.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    [DisallowMultipleComponent]
    public sealed class RiderView : MonoBehaviour
    {
        [SerializeField] private RiderController rider;
        [SerializeField, Tooltip("Moved and rotated every frame. Created when empty.")] private Transform board;
        [SerializeField, Tooltip("Child of the board that rolls with the rail. Created when empty.")] private Transform deck;
        [SerializeField, Tooltip("Part 4 character controller. Found in children when empty.")] private RiderAnimator characterAnimator;
        [SerializeField, Tooltip("Build the capsule + board placeholder meshes only when no Part 4 characterAnimator is assigned.")] private bool buildPlaceholder = true;

        private RiderPlaceholder _placeholder;
        private AngularSpring _spring;
        private float _roll;
        private float _tumbleRoll, _tumblePitch;
        private float _backflipPitchDeg;
        private float _flipAngleRad;
        private float _crouch = 0.2f;
        private int _lastTeleportStep = -1;
        private int _wipeSeed;
        private RiderFallState _lastFall;
        private bool _externalBoardPose;
        private Vector3 _extBoardPos;
        private Quaternion _extBoardRot;
        private Quaternion _extDeckLocalRot;
        private float _extYaw;

        private bool _goofy;

        /// <summary>
        /// Stance (pause menu "Tindig"). Cosmetic: Part 4 switches foot IK and body facing without negative-scaling
        /// the humanoid mesh; Part 2 placeholder falls back to mirroring the deck.
        /// </summary>
        public bool Goofy
        {
            get { return _goofy; }
            set { _goofy = value; ApplyStance(); }
        }

        private void ApplyStance()
        {
            if (characterAnimator != null)
            {
                if (deck != null) deck.localScale = Vector3.one;
                characterAnimator.SetStance(_goofy);
            }
            else if (deck != null)
            {
                deck.localScale = new Vector3(_goofy ? -1f : 1f, 1f, 1f);
            }
        }

        /// <summary>Visual board pose this frame (what a camera should follow).</summary>
        public Transform Board { get { return board; } }
        /// <summary>Child deck transform that rolls with the rail and carries the character.</summary>
        public Transform Deck { get { return deck; } }
        public RiderAnimator CharacterAnimator { get { return characterAnimator; } }
        /// <summary>Interpolated position of the rider this frame.</summary>
        public Vector3 VisualPosition { get; private set; }
        public float VisualYaw { get; private set; }
        public RiderController Rider { get { return rider; } }

        public void SetCharacterAnimator(RiderAnimator anim, Transform customBoard = null, Transform customDeck = null)
        {
            characterAnimator = anim;
            if (customBoard != null) board = customBoard;
            if (customDeck != null) deck = customDeck;
            if (characterAnimator != null) buildPlaceholder = false;
            ApplyStance();
        }

        /// <summary>Part 5 hook: pitches the deck (board + planted rider together) for backflips.</summary>
        public void SetBackflipVisualPitch(float degrees)
        {
            _backflipPitchDeg = degrees;
        }

        /// <summary>Part 5 recovery hook: lets RecoveryController drive floating/paddling board pose seamlessly.</summary>
        public void SetRecoveryBoardPose(Vector3 worldPos, Quaternion boardRot, Quaternion deckLocalRot, float yawRad)
        {
            _externalBoardPose = true;
            _extBoardPos = worldPos;
            _extBoardRot = boardRot;
            _extDeckLocalRot = deckLocalRot;
            _extYaw = yawRad;
        }

        /// <summary>Clears external recovery board override and snaps the angular spring to avoid jump on PopUp handoff.</summary>
        public void ClearRecoveryBoardPose()
        {
            if (!_externalBoardPose) return;
            _externalBoardPose = false;
            _spring.Snap(_extBoardRot);
            _roll = 0f;
            _tumbleRoll = 0f;
            _tumblePitch = 0f;
            _flipAngleRad = 0f;
        }

        private void Awake()
        {
            if (rider == null) rider = RiderFind.First<RiderController>();
            if (board == null) board = new GameObject("RiderBoard").transform;
            if (deck == null)
            {
                Transform existingDeck = board.Find("Deck");
                if (existingDeck != null) deck = existingDeck;
                else
                {
                    deck = new GameObject("Deck").transform;
                    deck.SetParent(board, false);
                }
            }
            if (characterAnimator == null) characterAnimator = GetComponentInChildren<RiderAnimator>(true);

            if (characterAnimator == null && buildPlaceholder && deck.childCount == 0)
            {
                _placeholder = GetComponent<RiderPlaceholder>();
                if (_placeholder == null) _placeholder = gameObject.AddComponent<RiderPlaceholder>();
                _placeholder.Build(deck);
            }
            ApplyStance();
        }

        private void Update()
        {
            if (_externalBoardPose)
            {
                if (board != null) board.SetPositionAndRotation(_extBoardPos, _extBoardRot);
                if (deck != null) deck.localRotation = _extDeckLocalRot;
                VisualPosition = _extBoardPos;
                VisualYaw = _extYaw;
                _lastFall = rider != null ? rider.State.fall : RiderFallState.Ok;
                return;
            }

            if (rider == null || !rider.IsReady || !OceanSurface.IsReady) return;
            RiderConfig c = rider.Config;
            RiderState a = rider.PreviousState, b = rider.State;
            OceanFrame water = OceanSurface.Render;

            float alpha = RiderInterpolation.Alpha(Time.timeAsDouble, Time.fixedTimeAsDouble, Time.fixedDeltaTime);
            float x = RiderInterpolation.Lerp(a.x, b.x, alpha);
            float z = RiderInterpolation.Lerp(a.z, b.z, alpha);
            float yaw = RiderInterpolation.Lerp(a.yaw, b.yaw, alpha);
            float lean = RiderInterpolation.Lerp(a.lean, b.lean, alpha);
            float vy = RiderInterpolation.Lerp(a.vy, b.vy, alpha);
            float simTime = RiderInterpolation.Lerp(a.time, b.time, alpha);
            float dt = Time.deltaTime;                 // scaled: the cosmetic springs slow down with the world

            float fx = math.sin(yaw), fz = math.cos(yaw);
            bool airborne = a.air || b.air;

            // ---- position and target orientation
            float3 n;
            float sy = OceanSurface.GetSurface(water, x, z, out n);
            float k = c.boardPitchSample;
            float3 n2;
            float ya = OceanSurface.GetSurface(water, x + fx * k, z + fz * k, out n2);
            float yb = OceanSurface.GetSurface(water, x - fx * k, z - fz * k, out n2);

            float y;
            Quaternion target;
            bool flipping = airborne && (a.flipActive || b.flipActive);
            if (airborne)
            {
                y = RiderInterpolation.Lerp(a.y, b.y, alpha) + 0.02f;
                float pitchY = flipping ? 0f : Mathf.Clamp(vy * c.airPitchPerVy, -c.airPitchMax, c.airPitchMax);
                Vector3 fwd = new Vector3(fx, pitchY, fz).normalized;
                target = Quaternion.LookRotation(fwd, Vector3.up);
            }
            else
            {
                float bob = math.sin(simTime * c.rideBobFrequency) * c.rideBobAmplitude
                          + b.broken * math.sin(simTime * c.foamShakeFrequency) * c.foamShakeAmplitude;
                y = Mathf.Max(sy, (ya + yb) * 0.5f) + c.boardLift + bob;
                Vector3 fwd = new Vector3(fx * 2f * k, ya - yb, fz * 2f * k).normalized;
                target = Quaternion.LookRotation(fwd, new Vector3(n.x, n.y, n.z));
            }

            // ---- fallen: the board tumbles and sinks a little (prototype loop())
            bool fallen = b.fall != RiderFallState.Ok;
            if (fallen)
            {
                float k2 = Mathf.Max(0f, 1f - b.lost / 1.4f);
                _tumbleRoll += dt * 8f * k2;
                _tumblePitch += dt * 3f * k2;
                y -= Mathf.Min(0.25f, b.lost * 0.3f);
            }
            else { _tumbleRoll = 0f; _tumblePitch = 0f; }

            // ---- snap on teleports (respawn), otherwise spring
            if (rider.TeleportCount != _lastTeleportStep)
            {
                _lastTeleportStep = rider.TeleportCount;
                _spring.Snap(target);
                _roll = 0f;
                _flipAngleRad = 0f;
            }
            else _spring.Step(target, dt, c.boardSpringFrequency, c.boardSpringDamping);

            _roll += (-lean * c.railRoll - _roll) * (1f - Mathf.Exp(-c.railRollRate * dt));

            float flipDeg = 0f;
            if (!fallen && b.flipActive)
            {
                float prevFlip = a.flipActive ? a.flipAngle : 0f;
                _flipAngleRad = RiderInterpolation.Lerp(prevFlip, b.flipAngle, alpha);
                flipDeg = _flipAngleRad * Mathf.Rad2Deg;
            }
            else
            {
                _flipAngleRad = 0f;
            }

            board.SetPositionAndRotation(new Vector3(x, y, z), _spring.rotation);
            // Pure quaternion composition (no Euler/gimbal problems when combined with big-air spin yaw on Board).
            // Unity is left-handed: negative rotation around local +X pitches nose up & rider backward (backflip);
            // negative roll about +Z dips the right rail, which is the inside of a turn with +lean.
            Quaternion qFlip = Quaternion.AngleAxis(_tumblePitch * Mathf.Rad2Deg + _backflipPitchDeg - flipDeg, Vector3.right);
            Quaternion qRoll = Quaternion.AngleAxis((_roll + _tumbleRoll) * Mathf.Rad2Deg, Vector3.forward);
            deck.localRotation = qFlip * qRoll;

            VisualPosition = new Vector3(x, y, z);
            VisualYaw = yaw;

            // ---- placeholder rig (only active when Part 4 characterAnimator is not present)
            if (characterAnimator == null && _placeholder != null)
            {
                if (fallen && !_lastFallWasFallen())
                {
                    _wipeSeed++;
                    var vel = new Vector3(b.u, 0f, b.w + b.carry * rider.LastWave.speed);
                    _placeholder.BeginWipe(board.position + Vector3.up * 0.9f, vel, _wipeSeed);
                }
                if (!fallen && _placeholder.IsWiping) _placeholder.EndWipe();
                if (_placeholder.IsWiping) _placeholder.UpdateWipe(dt, water, rider.LastWave.speed);
                else
                {
                    bool launchReady = !fallen && RiderSim.CanLaunch(b, c);
                    float want = RiderPlaceholder.CrouchTarget(b, c, launchReady);
                    _crouch += (want - _crouch) * (1f - Mathf.Exp(-14f * dt));
                    _placeholder.ApplyCrouch(_crouch);
                }
            }
            _lastFall = b.fall;
        }

        private bool _lastFallWasFallen()
        {
            return _lastFall != RiderFallState.Ok;
        }
    }
}
