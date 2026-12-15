using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace AlonRider.Rider
{
    public enum TouchZone : byte { None = 0, Left = 1, Right = 2, Talon = 3, Pump = 4, Stall = 5, Drag = 6, Blocked = 7, Flip = 8 }

    /// <summary>Where the pads are, in screen pixels with the origin at the bottom-left (Input System convention). Pure, unit tested.</summary>
    public static class RiderTouchLayout
    {
        public const int PadCount = 5;

        /// <summary>Order: Left, Right, Talon, Pump, Stall. Same arrangement as the prototype: arrows bottom-left, a column bottom-right.</summary>
        public static void Compute(Rect safeArea, float dpi, RiderConfig c, Rect[] rects)
        {
            float pxPerDp = (dpi > 0f ? dpi : 160f) / 160f * (c != null ? c.padScale : 1f);
            float w = (c != null ? c.padWidthDp : 70f) * pxPerDp;
            float h = (c != null ? c.padHeightDp : 62f) * pxPerDp;
            float gap = (c != null ? c.padGapDp : 10f) * pxPerDp;
            float margin = (c != null ? c.padMarginDp : 16f) * pxPerDp;

            float xl = safeArea.xMin + margin;
            float y0 = safeArea.yMin + margin;
            float xr = safeArea.xMax - margin - w;

            rects[0] = new Rect(xl, y0, w, h);                         // Left
            rects[1] = new Rect(xl + w + gap, y0, w, h);               // Right
            rects[2] = new Rect(xr, y0 + 2f * (h + gap), w, h);        // Talon (top of the column)
            rects[3] = new Rect(xr, y0 + (h + gap), w, h);             // Pump
            rects[4] = new Rect(xr, y0, w, h);                         // Stall-Grab (bottom)
        }

        /// <summary>Part 6 FLIP pad rectangle: positioned directly to the left of TALON.</summary>
        public static Rect ComputeFlipRect(Rect safeArea, float dpi, RiderConfig c)
        {
            float pxPerDp = (dpi > 0f ? dpi : 160f) / 160f * (c != null ? c.padScale : 1f);
            float w = (c != null ? c.padWidthDp : 70f) * pxPerDp;
            float h = (c != null ? c.padHeightDp : 62f) * pxPerDp;
            float gap = (c != null ? c.padGapDp : 10f) * pxPerDp;
            float margin = (c != null ? c.padMarginDp : 16f) * pxPerDp;

            float y0 = safeArea.yMin + margin;
            float xr = safeArea.xMax - margin - w;
            return new Rect(xr - w - gap, y0 + 2f * (h + gap), w, h);
        }

        /// <summary>Which pad contains the point, or Drag when none does.</summary>
        public static TouchZone HitTest(Rect[] rects, Vector2 p)
        {
            if (rects[0].Contains(p)) return TouchZone.Left;
            if (rects[1].Contains(p)) return TouchZone.Right;
            if (rects[2].Contains(p)) return TouchZone.Talon;
            if (rects[3].Contains(p)) return TouchZone.Pump;
            if (rects[4].Contains(p)) return TouchZone.Stall;
            return TouchZone.Drag;
        }
    }

    /// <summary>
    /// On-screen controls: LEFT / RIGHT pads, PUMP, TALON (jump), STALL-GRAB, contextual FLIP (big air) and drag-to-steer anywhere else.
    /// Fingers are captured by the control they started on (a pad stays held while the finger slides off it, like pointer capture
    /// in the prototype). Reads EnhancedTouch, so it also works with the editor's touch simulation (mouse as finger).
    /// The IMGUI pad drawing below is only a fallback for scenes without the Part 3 UI (set Overlay to Never when the UI draws them).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RiderTouchInput : MonoBehaviour
    {
        public enum OverlayMode { Auto, Always, Never }

        [SerializeField] private RiderConfig config;
        [SerializeField] private OverlayMode overlay = OverlayMode.Auto;
        [SerializeField, Tooltip("Editor only: the mouse acts as a finger so the touch controls can be tested in the Game view.")] private bool simulateTouchInEditor = false;

        private const int MaxFingers = 10;
        private readonly TouchZone[] _zoneOfFinger = new TouchZone[MaxFingers];
        private readonly Vector2[] _dragStart = new Vector2[MaxFingers];
        private readonly Vector2[] _dragNow = new Vector2[MaxFingers];
        private readonly bool[] _swipeFlipConsumed = new bool[MaxFingers];
        private readonly Rect[] _rects = new Rect[RiderTouchLayout.PadCount];
        private Rect _flipRect;
        private readonly bool[] _held = new bool[9];
        private Rect _layoutSafe;
        private float _layoutDpi;
        private float _layoutScale;
        private readonly Rect[] _blockedRects = new Rect[4];
        private int _blockedRectCount;
        private int _blockedFingers;       // fingers that must be ignored until they lift (they started on a menu or before the controls were active)
        private bool _active = true;
        private float _dpiOverride;
        private float _sensitivityScale = 1f;
        private int _layoutVersion;
        private bool _jumpLatch;
        private bool _flipLatch;
        private bool _flipTooLowTapLatch;
        private bool _flipVisible;
        private bool _flipEnabled;
        private bool _flipActive;
        private float _dragAxis;
        private int _dragFinger = -1;
        private bool _touchEnabled;

        public bool Left { get { return _held[(int)TouchZone.Left]; } }
        public bool Right { get { return _held[(int)TouchZone.Right]; } }
        public bool Pump { get { return _held[(int)TouchZone.Pump]; } }
        public bool Stall { get { return _held[(int)TouchZone.Stall]; } }
        public bool TalonHeld { get { return _held[(int)TouchZone.Talon]; } }
        public bool FlipHeld { get { return _held[(int)TouchZone.Flip]; } }
        /// <summary>-1..1, positive = finger dragged to the right.</summary>
        public float DragAxis { get { return _dragAxis; } }

        public bool FlipVisible { get { return _flipVisible; } }
        public bool FlipEnabled { get { return _flipEnabled; } }
        public bool FlipActive { get { return _flipActive; } }

        /// <summary>The UI part draws the pads itself: set Never to hide the placeholder IMGUI boxes.</summary>
        public OverlayMode Overlay { get { return overlay; } set { overlay = value; } }
        public bool Active { get { return _active; } }

        /// <summary>
        /// Multiplier on the drag steering (pause menu "Sensitibidad", 0.5 to 1.5). It scales the finger-travel-to-steer gain.
        /// </summary>
        public float SensitivityScale { get { return _sensitivityScale; } set { _sensitivityScale = Mathf.Clamp(value, 0.25f, 2f); } }

        /// <summary>
        /// When above 0, the pad layout uses this dpi instead of Screen.dpi, so the pads follow the UI scale (the UI part sets scale * 160).
        /// The drag range keeps using the real dpi because it is a physical distance.
        /// </summary>
        public float DpiOverride { get { return _dpiOverride; } set { _dpiOverride = Mathf.Max(0f, value); } }

        /// <summary>Increases whenever the pads moved, so the UI redraws them only then.</summary>
        public int LayoutVersion { get { return _layoutVersion; } }

        /// <summary>Updates contextual FLIP pad state from gameplay/airtime check.</summary>
        public void SetFlipPadState(bool visible, bool enabled, bool activeFlip)
        {
            _flipVisible = visible;
            _flipEnabled = visible && enabled;
            _flipActive = visible && activeFlip;
        }

        /// <summary>Pad rectangle in screen pixels, origin bottom-left. Zero rect for zones that are not pads.</summary>
        public Rect PadRect(TouchZone zone)
        {
            EnsureLayout();
            switch (zone)
            {
                case TouchZone.Left: return _rects[0];
                case TouchZone.Right: return _rects[1];
                case TouchZone.Talon: return _rects[2];
                case TouchZone.Pump: return _rects[3];
                case TouchZone.Stall: return _rects[4];
                case TouchZone.Flip: return _flipRect;
            }
            return default;
        }

        public bool IsHeld(TouchZone zone)
        {
            int i = (int)zone;
            return i >= 0 && i < _held.Length && _held[i];
        }

        /// <summary>
        /// Screen rectangles (bottom-left origin) that belong to the UI, such as the pause button: a finger that starts inside one
        /// never steers or presses a pad. At most 4.
        /// </summary>
        public void SetBlockedRects(Rect[] rects, int count)
        {
            _blockedRectCount = Mathf.Clamp(count, 0, _blockedRects.Length);
            for (int i = 0; i < _blockedRectCount; i++) _blockedRects[i] = rects[i];
        }

        /// <summary>
        /// Turns the controls on or off (menus, pause, game over). Turning them on ignores every finger that is already down
        /// (the one that tapped a menu button) until it lifts, so a button press never turns into a jump or a steer.
        /// </summary>
        public void SetActive(bool active)
        {
            if (_active == active) return;
            _active = active;
            ClearAll();
            if (active) _blockedFingers = CurrentFingerMask();
        }

        private int CurrentFingerMask()
        {
            int mask = 0;
            if (!_touchEnabled) return mask;
            var touches = Touch.activeTouches;
            for (int t = 0; t < touches.Count; t++)
            {
                int id = touches[t].finger.index;
                if (id >= 0 && id < MaxFingers) mask |= 1 << id;
            }
            return mask;
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
#if UNITY_EDITOR
            if (simulateTouchInEditor) TouchSimulation.Enable();
#endif
            _touchEnabled = true;
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            if (simulateTouchInEditor) TouchSimulation.Disable();
#endif
            EnhancedTouchSupport.Disable();
            _touchEnabled = false;
            _blockedFingers = 0;
            ClearAll();
        }

        public bool ConsumeJump()
        {
            bool j = _jumpLatch;
            _jumpLatch = false;
            return j;
        }

        public bool ConsumeFlip()
        {
            bool f = _flipLatch;
            _flipLatch = false;
            return f;
        }

        public bool ConsumeFlipTooLowTap()
        {
            bool f = _flipTooLowTapLatch;
            _flipTooLowTapLatch = false;
            return f;
        }

        public void ClearLatches()
        {
            _jumpLatch = false;
            _flipLatch = false;
            _flipTooLowTapLatch = false;
        }

        private void ClearAll()
        {
            for (int i = 0; i < MaxFingers; i++)
            {
                _zoneOfFinger[i] = TouchZone.None;
                _swipeFlipConsumed[i] = false;
            }
            for (int i = 0; i < _held.Length; i++) _held[i] = false;
            _dragAxis = 0f;
            _dragFinger = -1;
            _jumpLatch = false;
            _flipLatch = false;
            _flipTooLowTapLatch = false;
        }

        private void EnsureLayout()
        {
            Rect safe = Screen.safeArea;
            float dpi = _dpiOverride > 0f ? _dpiOverride : Screen.dpi;
            float scale = config != null ? config.padScale : 1f;
            if (safe == _layoutSafe && Mathf.Approximately(dpi, _layoutDpi) && Mathf.Approximately(scale, _layoutScale)) return;
            _layoutSafe = safe; _layoutDpi = dpi; _layoutScale = scale;
            RiderTouchLayout.Compute(safe, dpi, config, _rects);
            _flipRect = RiderTouchLayout.ComputeFlipRect(safe, dpi, config);
            _layoutVersion++;
        }

        private void Update()
        {
            if (!_touchEnabled) return;
            EnsureLayout();

            if (!_active)
            {
                for (int i = 0; i < _held.Length; i++) _held[i] = false;
                return;
            }

            for (int i = 0; i < _held.Length; i++) _held[i] = false;
            int seenMask = 0;
            float realDpi = Screen.dpi > 0f ? Screen.dpi : 160f;
            float swipeThreshPx = (config != null ? config.flipSwipeThresholdCm : 1.15f) / 2.54f * realDpi;
            bool swipeEnabled = config == null || config.flipSwipeEnabled;

            var touches = Touch.activeTouches;
            for (int t = 0; t < touches.Count; t++)
            {
                Touch touch = touches[t];
                int id = touch.finger.index;
                if (id < 0 || id >= MaxFingers) continue;
                seenMask |= 1 << id;
                Vector2 pos = touch.screenPosition;

                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    ReleaseFinger(id);
                    _blockedFingers &= ~(1 << id);
                    continue;
                }

                if ((_blockedFingers & (1 << id)) != 0) continue;     // started on a menu button: not ours

                if (_zoneOfFinger[id] == TouchZone.None)
                {
                    TouchZone z;
                    if (InBlockedRect(pos)) z = TouchZone.Blocked;
                    else if (_flipVisible && _flipRect.Contains(pos)) z = TouchZone.Flip;
                    else z = RiderTouchLayout.HitTest(_rects, pos);

                    if (z == TouchZone.Blocked) { _blockedFingers |= 1 << id; continue; }
                    _zoneOfFinger[id] = z;
                    if (z == TouchZone.Talon) _jumpLatch = true;         // press edge, latched until the next fixed step
                    if (z == TouchZone.Flip)
                    {
                        if (_flipEnabled || _flipActive) _flipLatch = true;
                        else _flipTooLowTapLatch = true;
                    }
                    if (z == TouchZone.Drag && _dragFinger < 0)
                    {
                        _dragFinger = id;
                        _dragStart[id] = pos;
                        _swipeFlipConsumed[id] = false;
                    }
                    else if (z == TouchZone.Drag) _zoneOfFinger[id] = TouchZone.None;   // only one steering finger
                }
                _dragNow[id] = pos;
                TouchZone zone = _zoneOfFinger[id];
                if (zone == TouchZone.Drag && swipeEnabled && _flipVisible && !_swipeFlipConsumed[id])
                {
                    // Bottom-left screen origin: downward swipe decreases Y
                    if (_dragStart[id].y - pos.y >= swipeThreshPx)
                    {
                        _swipeFlipConsumed[id] = true;
                        if (_flipEnabled || _flipActive) _flipLatch = true;
                        else _flipTooLowTapLatch = true;
                    }
                }
                if (zone != TouchZone.None && zone != TouchZone.Drag) _held[(int)zone] = true;
            }

            // fingers that vanished without an Ended phase
            _blockedFingers &= seenMask;
            for (int id = 0; id < MaxFingers; id++)
                if ((seenMask & (1 << id)) == 0 && _zoneOfFinger[id] != TouchZone.None) ReleaseFinger(id);

            if (_dragFinger >= 0)
            {
                float range = (config != null ? config.dragRangeCm : 2.1f) / 2.54f * realDpi;
                float dz = config != null ? config.dragDeadzone : 0.06f;
                float sens = (config != null ? config.dragSensitivity : 1f) * _sensitivityScale;
                AnimationCurve curve = config != null ? config.dragCurve : null;
                _dragAxis = RiderInputMath.DragToAxis(_dragNow[_dragFinger].x - _dragStart[_dragFinger].x, range, dz, sens, curve);
            }
            else _dragAxis = 0f;
        }

        private bool InBlockedRect(Vector2 p)
        {
            for (int i = 0; i < _blockedRectCount; i++)
                if (_blockedRects[i].Contains(p)) return true;
            return false;
        }

        private void ReleaseFinger(int id)
        {
            if (_dragFinger == id) { _dragFinger = -1; _dragAxis = 0f; }
            _zoneOfFinger[id] = TouchZone.None;
            _swipeFlipConsumed[id] = false;
        }

        // ------------------------------------------------------------------ placeholder drawing (replaced by the UI part)
        private GUIStyle _style;

        private bool ShowOverlay()
        {
            if (overlay == OverlayMode.Never) return false;
            if (overlay == OverlayMode.Always) return true;
            return simulateTouchInEditor || Touchscreen.current != null;
        }

        private void OnGUI()
        {
            if (!_touchEnabled || !_active || !ShowOverlay() || Event.current.type != EventType.Repaint) return;
            EnsureLayout();
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box);
                _style.alignment = TextAnchor.MiddleCenter;
                _style.fontStyle = FontStyle.Bold;
                _style.wordWrap = true;
            }
            _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(_rects[0].height * 0.22f));
            string[] labels = { "<", ">", "TALON", "PUMP", "STALL\nGRAB" };
            TouchZone[] zones = { TouchZone.Left, TouchZone.Right, TouchZone.Talon, TouchZone.Pump, TouchZone.Stall };
            Color old = GUI.color;
            for (int i = 0; i < labels.Length; i++)
            {
                Rect r = _rects[i];
                var gui = new Rect(r.x, Screen.height - r.yMax, r.width, r.height);   // IMGUI has the origin at the top-left
                GUI.color = _held[(int)zones[i]] ? new Color(1f, 0.85f, 0.3f, 0.95f) : new Color(1f, 1f, 1f, 0.55f);
                GUI.Box(gui, labels[i], _style);
            }
            if (_flipVisible)
            {
                var gui = new Rect(_flipRect.x, Screen.height - _flipRect.yMax, _flipRect.width, _flipRect.height);
                GUI.color = _flipActive ? new Color(1f, 0.85f, 0.3f, 0.95f) : (_flipEnabled ? new Color(0.35f, 0.95f, 0.85f, 0.85f) : new Color(0.9f, 0.2f, 0.2f, 0.8f));
                GUI.Box(gui, _flipEnabled || _flipActive ? "FLIP" : "Mababa\npa!", _style);
            }
            GUI.color = old;
        }
    }
}
