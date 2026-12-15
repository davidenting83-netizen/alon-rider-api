using UnityEngine;
using UnityEngine.InputSystem;

namespace AlonRider.Rider
{
    /// <summary>Pure helpers behind the input layer (unit tested, no engine state).</summary>
    public static class RiderInputMath
    {
        /// <summary>Deadzone with rescale, then the response curve. Result keeps the sign, magnitude 0..1.</summary>
        public static float ShapeAnalog(float v, float deadzone, AnimationCurve curve)
        {
            float a = Mathf.Abs(v);
            if (a <= deadzone) return 0f;
            float t = Mathf.Clamp01((a - deadzone) / Mathf.Max(0.0001f, 1f - deadzone));
            float shaped = curve != null && curve.length > 0 ? Mathf.Clamp01(curve.Evaluate(t)) : t;
            return Mathf.Sign(v) * shaped;
        }

        /// <summary>
        /// Drag-to-steer. dragPixels is finger travel from where the drag began, positive = to the right.
        /// rangePixels is the travel for full lock (prototype: 80 CSS px). deadzone is a fraction of the range.
        /// </summary>
        public static float DragToAxis(float dragPixels, float rangePixels, float deadzone, float sensitivity)
        {
            return DragToAxis(dragPixels, rangePixels, deadzone, sensitivity, null);
        }

        /// <summary>Shaped drag-to-steer with an optional response curve on normalised travel.</summary>
        public static float DragToAxis(float dragPixels, float rangePixels, float deadzone, float sensitivity, AnimationCurve curve)
        {
            if (rangePixels <= 0.0001f) return 0f;
            float n = Mathf.Abs(dragPixels) / rangePixels;
            if (n <= deadzone) return 0f;
            float t = (n - deadzone) / Mathf.Max(0.0001f, 1f - deadzone);
            float scaled = Mathf.Clamp01(t * sensitivity);
            if (curve != null && curve.length > 0)
                scaled = Mathf.Clamp01(curve.Evaluate(scaled));
            return Mathf.Sign(dragPixels) * scaled;
        }

        /// <summary>
        /// Attack / release smoothing, advanced once per fixed step (so replays are exact).
        /// Moving away from 0 uses attackTime, returning toward 0 or reversing uses releaseTime (critically damped).
        /// A time of 0 is instant. Snaps to the target when within 0.002 so that "exactly 0" really is 0.
        /// </summary>
        public static float Filter(float current, float target, ref float velocity, float attackTime, float releaseTime, float dt)
        {
            bool attacking = Mathf.Abs(target) >= Mathf.Abs(current) && target * current >= 0f;
            float smoothTime = attacking ? attackTime : releaseTime;
            float result;
            if (smoothTime <= 0.0001f) { result = target; velocity = 0f; }
            else result = Mathf.SmoothDamp(current, target, ref velocity, smoothTime, Mathf.Infinity, dt);
            if (Mathf.Abs(result - target) < 0.002f) { result = target; velocity = 0f; }
            return result;
        }
    }

    /// <summary>
    /// Keyboard / gamepad (testing) and touch input, merged into ONE <see cref="RiderInput"/> per fixed step.
    /// Raw device state is read whenever, the attack/release filter and the jump latch advance only inside
    /// <see cref="SampleFixed"/>, so physics sees the same input regardless of the display frame rate.
    ///
    /// Keys (Unity is left-handed: +turn = right as seen from behind the rider):
    ///   A / Left arrow = turn left,  D / Right arrow = turn right,  W / Up = PUMP,  S / Down = STALL-GRAB,  Space = TALON (jump).
    ///   Gamepad: left stick X / D-pad = steer, West button or RT = PUMP, East button or LT = STALL-GRAB, South = TALON.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RiderInputSource : MonoBehaviour, IRiderInputProvider
    {
        [SerializeField] private RiderConfig config;
        [SerializeField, Tooltip("Touch pads and drag-to-steer. Found on this object when empty.")] private RiderTouchInput touch;
        [SerializeField] private bool useKeyboardAndGamepad = true;

        private InputActionMap _map;
        private InputAction _left, _right, _steer, _pump, _stall, _jump, _flip;
        private bool _jumpLatch;
        private bool _flipLatch;
        private float _smoothed;
        private float _velocity;
        private bool _wasDigital;
        private RiderInput _last;

        /// <summary>The last sample handed to the physics (for HUDs and recorders).</summary>
        public RiderInput LastSample { get { return _last; } }

        private void Awake()
        {
            if (touch == null) touch = GetComponent<RiderTouchInput>();
            if (config == null)
            {
                var rc = RiderFind.First<RiderController>();
                if (rc != null) config = rc.Config;
            }
            BuildActions();
        }

        private void BuildActions()
        {
            _map = new InputActionMap("Rider");

            _left = _map.AddAction("Left", InputActionType.Button);
            _left.AddBinding("<Keyboard>/a");
            _left.AddBinding("<Keyboard>/leftArrow");
            _left.AddBinding("<Gamepad>/dpad/left");

            _right = _map.AddAction("Right", InputActionType.Button);
            _right.AddBinding("<Keyboard>/d");
            _right.AddBinding("<Keyboard>/rightArrow");
            _right.AddBinding("<Gamepad>/dpad/right");

            _steer = _map.AddAction("Steer", InputActionType.Value, expectedControlType: "Axis");
            _steer.AddBinding("<Gamepad>/leftStick/x");

            _pump = _map.AddAction("Pump", InputActionType.Button);
            _pump.AddBinding("<Keyboard>/w");
            _pump.AddBinding("<Keyboard>/upArrow");
            _pump.AddBinding("<Gamepad>/buttonWest");
            _pump.AddBinding("<Gamepad>/rightTrigger");

            _stall = _map.AddAction("StallGrab", InputActionType.Button);
            _stall.AddBinding("<Keyboard>/s");
            _stall.AddBinding("<Keyboard>/downArrow");
            _stall.AddBinding("<Gamepad>/buttonEast");
            _stall.AddBinding("<Gamepad>/leftTrigger");

            _jump = _map.AddAction("Talon", InputActionType.Button);
            _jump.AddBinding("<Keyboard>/space");
            _jump.AddBinding("<Gamepad>/buttonSouth");

            _flip = _map.AddAction("Flip", InputActionType.Button);
            _flip.AddBinding("<Keyboard>/f");
            _flip.AddBinding("<Gamepad>/buttonNorth");
        }

        private void OnEnable()
        {
            if (_map == null) BuildActions();
            _jump.performed += OnJumpPerformed;
            _flip.performed += OnFlipPerformed;
            if (useKeyboardAndGamepad) _map.Enable();
        }

        private void OnDisable()
        {
            if (_map == null) return;
            _jump.performed -= OnJumpPerformed;
            _flip.performed -= OnFlipPerformed;
            _map.Disable();
        }

        private void OnDestroy()
        {
            if (_map != null) { _map.Dispose(); _map = null; }
        }

        private void OnJumpPerformed(InputAction.CallbackContext ctx)
        {
            _jumpLatch = true;
        }

        private void OnFlipPerformed(InputAction.CallbackContext ctx)
        {
            _flipLatch = true;
        }

        public void Clear()
        {
            _jumpLatch = false;
            _flipLatch = false;
            _smoothed = 0f;
            _velocity = 0f;
            _wasDigital = false;
            if (touch != null) touch.ClearLatches();
        }

        /// <summary>Call once per FixedUpdate. Advances the filter and consumes the jump latch.</summary>
        public RiderInput SampleFixed(float dt)
        {
            float attack = config != null ? config.analogAttack : 0.05f;
            float release = config != null ? config.analogRelease : 0.08f;
            float deadzone = config != null ? config.analogDeadzone : 0.08f;
            AnimationCurve curve = config != null ? config.analogCurve : null;
            bool smoothDigital = config != null && config.smoothDigitalSteer;

            bool left = touch != null && touch.Left;
            bool right = touch != null && touch.Right;
            float stick = 0f;
            bool pump = touch != null && touch.Pump;
            bool stall = touch != null && touch.Stall;
            bool jump = _jumpLatch;
            _jumpLatch = false;
            if (touch != null && touch.ConsumeJump()) jump = true;

            bool flip = _flipLatch;
            _flipLatch = false;
            if (touch != null && touch.ConsumeFlip()) flip = true;

            if (useKeyboardAndGamepad && _map != null && _map.enabled)
            {
                left |= _left.IsPressed();
                right |= _right.IsPressed();
                pump |= _pump.IsPressed();
                stall |= _stall.IsPressed();
                stick = RiderInputMath.ShapeAnalog(_steer.ReadValue<float>(), deadzone, curve);
            }

            float drag = touch != null ? touch.DragAxis : 0f;
            float analog = Mathf.Abs(stick) >= Mathf.Abs(drag) ? stick : drag;

            // prototype: turnIn = (left || right) ? left - right : axis   (both pads held = 0)
            bool anyDigital = left || right;
            if (anyDigital)
            {
                float digital = (right ? 1f : 0f) - (left ? 1f : 0f);
                if (smoothDigital) _smoothed = RiderInputMath.Filter(_smoothed, digital, ref _velocity, attack, release, dt);
                else { _smoothed = digital; _velocity = 0f; }
                _wasDigital = true;
            }
            else
            {
                if (_wasDigital && !smoothDigital) { _smoothed = 0f; _velocity = 0f; }   // keys release instantly, like the prototype
                _wasDigital = false;
                _smoothed = RiderInputMath.Filter(_smoothed, analog, ref _velocity, attack, release, dt);
            }

            RiderInput r = default;
            r.turn = Mathf.Clamp(_smoothed, -1f, 1f);
            r.pump = pump;
            r.stallGrab = stall;
            r.jumpPressed = jump;
            r.flipPressed = flip;
            _last = r;
            return r;
        }
    }
}
