using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace AlonRider.Rider
{
    public enum TouchZone : byte { None = 0, Left = 1, Right = 2, Talon = 3, Pump = 4, Stall = 5, Drag = 6 }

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
    /// On-screen controls: LEFT / RIGHT pads, PUMP, TALON (jump), STALL-GRAB and drag-to-steer anywhere else.
    /// Fingers are captured by the control they started on (a pad stays held while the finger slides off it, like pointer capture
    /// in the prototype). Reads EnhancedTouch, so it also works with the editor's touch simulation (mouse as finger).
    /// The pad drawing is a placeholder (IMGUI) until the UI part; the logic is final.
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
        private readonly Rect[] _rects = new Rect[RiderTouchLayout.PadCount];
        private readonly bool[] _held = new bool[8];
        private Rect _layoutSafe;
        private float _layoutDpi;
        private float _layoutScale;
        private bool _jumpLatch;
        private float _dragAxis;
        private int _dragFinger = -1;
        private bool _touchEnabled;

        public bool Left { get { return _held[(int)TouchZone.Left]; } }
        public bool Right { get { return _held[(int)TouchZone.Right]; } }
        public bool Pump { get { return _held[(int)TouchZone.Pump]; } }
        public bool Stall { get { return _held[(int)TouchZone.Stall]; } }
        public bool TalonHeld { get { return _held[(int)TouchZone.Talon]; } }
        /// <summary>-1..1, positive = finger dragged to the right.</summary>
        public float DragAxis { get { return _dragAxis; } }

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
            ClearAll();
        }

        public bool ConsumeJump()
        {
            bool j = _jumpLatch;
            _jumpLatch = false;
            return j;
        }

        public void ClearLatches()
        {
            _jumpLatch = false;
        }

        private void ClearAll()
        {
            for (int i = 0; i < MaxFingers; i++) _zoneOfFinger[i] = TouchZone.None;
            for (int i = 0; i < _held.Length; i++) _held[i] = false;
            _dragAxis = 0f;
            _dragFinger = -1;
            _jumpLatch = false;
        }

        private void EnsureLayout()
        {
            Rect safe = Screen.safeArea;
            float dpi = Screen.dpi;
            float scale = config != null ? config.padScale : 1f;
            if (safe == _layoutSafe && Mathf.Approximately(dpi, _layoutDpi) && Mathf.Approximately(scale, _layoutScale)) return;
            _layoutSafe = safe; _layoutDpi = dpi; _layoutScale = scale;
            RiderTouchLayout.Compute(safe, dpi, config, _rects);
        }

        private void Update()
        {
            if (!_touchEnabled) return;
            EnsureLayout();

            for (int i = 0; i < _held.Length; i++) _held[i] = false;
            int seenMask = 0;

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
                    continue;
                }

                if (_zoneOfFinger[id] == TouchZone.None)
                {
                    TouchZone z = RiderTouchLayout.HitTest(_rects, pos);
                    _zoneOfFinger[id] = z;
                    if (z == TouchZone.Talon) _jumpLatch = true;         // press edge, latched until the next fixed step
                    if (z == TouchZone.Drag && _dragFinger < 0) { _dragFinger = id; _dragStart[id] = pos; }
                    else if (z == TouchZone.Drag) _zoneOfFinger[id] = TouchZone.None;   // only one steering finger
                }
                _dragNow[id] = pos;
                TouchZone zone = _zoneOfFinger[id];
                if (zone != TouchZone.None && zone != TouchZone.Drag) _held[(int)zone] = true;
            }

            // fingers that vanished without an Ended phase
            for (int id = 0; id < MaxFingers; id++)
                if ((seenMask & (1 << id)) == 0 && _zoneOfFinger[id] != TouchZone.None) ReleaseFinger(id);

            if (_dragFinger >= 0)
            {
                float dpi = Screen.dpi > 0f ? Screen.dpi : 160f;
                float range = (config != null ? config.dragRangeCm : 2.1f) / 2.54f * dpi;
                float dz = config != null ? config.dragDeadzone : 0.06f;
                float sens = config != null ? config.dragSensitivity : 1f;
                _dragAxis = RiderInputMath.DragToAxis(_dragNow[_dragFinger].x - _dragStart[_dragFinger].x, range, dz, sens);
            }
            else _dragAxis = 0f;
        }

        private void ReleaseFinger(int id)
        {
            if (_dragFinger == id) { _dragFinger = -1; _dragAxis = 0f; }
            _zoneOfFinger[id] = TouchZone.None;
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
            if (!_touchEnabled || !ShowOverlay() || Event.current.type != EventType.Repaint) return;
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
            GUI.color = old;
        }
    }
}
