using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Chase camera with the prototype's three views (pause menu "Camera"): 0 Sunod (follow), 1 Tabi (from the side, further out),
    /// 2 Malapit (close behind). Sunod numbers: behind the board along its heading, 3.5 m toward +Z (the face side), looking slightly
    /// ahead. Follows the INTERPOLATED view pose, after RiderView has run this frame, so it never jitters.
    /// Part 5: smoothly blends to water-level wipeout/leash framing and pulled-back low Paddle framing showing incoming waves.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class RiderTestCamera : MonoBehaviour
    {
        [SerializeField] private RiderView view;
        [SerializeField] private RecoveryController recovery;
        [SerializeField] private RiderCameraRig cinemachineRig;
        [SerializeField] private float distance = 5.9f;
        [SerializeField] private float height = 2.7f;
        [SerializeField] private float sideOffset = 3.5f;
        [SerializeField] private float lookAhead = 2.2f;
        [SerializeField, Tooltip("Follow stiffness (1/s). Uses scaled time so it slows with the world.")] private float follow = 3.2f;

        private Vector3 _pos;
        private Vector3 _look;
        private bool _init;
        private int _teleports = -1;
        private int _mode;
        private float _flipWeight;

        /// <summary>0 Sunod, 1 Tabi, 2 Malapit. Delegates to RiderCameraRig when Part 7 Cinemachine rig is active.</summary>
        public int Mode
        {
            get { return _mode; }
            set
            {
                value = Mathf.Clamp(value, 0, 2);
                if (cinemachineRig != null) cinemachineRig.Mode = value;
                if (value != _mode) { _mode = value; _init = false; }
            }
        }

        private void Awake()
        {
            if (view == null) view = RiderFind.First<RiderView>();
            if (recovery == null) recovery = RiderFind.First<RecoveryController>();
            if (cinemachineRig == null) cinemachineRig = RiderFind.First<RiderCameraRig>();
        }

        private void LateUpdate()
        {
            if (cinemachineRig != null && cinemachineRig.isActiveAndEnabled) return;
            if (view == null || view.Rider == null || !view.Rider.IsReady || view.Board == null) return;
            Vector3 p = view.VisualPosition;
            float yaw = view.VisualYaw;
            float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw);

            Vector3 wantP, wantL;
            switch (_mode)
            {
                case 1:   // Tabi (prototype CAMS[1])
                    wantP = new Vector3(p.x + 7.6f, Mathf.Max(3.3f, p.y + 1.4f), p.z + 7.8f);
                    wantL = new Vector3(p.x - 1.4f, p.y + 0.7f, p.z - 0.9f);
                    break;
                case 2:   // Malapit (prototype CAMS[2])
                    wantP = new Vector3(p.x - fx * 3.1f, p.y + 1.9f, p.z - fz * 3.1f + 2.0f);
                    wantL = new Vector3(p.x + fx * 0.9f, p.y + 0.9f, p.z + fz * 0.9f - 0.2f);
                    break;
                default:  // Sunod
                    wantP = new Vector3(p.x - fx * distance + Mathf.Abs(fz) * 1f, p.y + height, p.z - fz * distance + sideOffset);
                    wantL = new Vector3(p.x + fx * lookAhead, p.y + 0.85f, p.z + fz * lookAhead - 0.7f);
                    break;
            }

            // Part 5 recovery framing: blends smoothly without cutting or teleporting
            if (recovery != null)
            {
                float wipeW = recovery.CameraWipeWeight;
                float paddleW = recovery.CameraPaddleWeight;
                RecoveryConfig rc = recovery.Config;

                if (wipeW > 0.001f && rc != null)
                {
                    Vector3 mid = (recovery.RiderWorldPosition + recovery.BoardWorldPosition) * 0.5f;
                    Vector3 wipeP = new Vector3(mid.x + rc.wipeCameraDistance * 0.62f, mid.y + rc.wipeCameraHeight, mid.z + rc.wipeCameraDistance * 0.72f);
                    Vector3 wipeL = new Vector3(mid.x, mid.y + 0.25f, mid.z);
                    wantP = Vector3.Lerp(wantP, wipeP, wipeW);
                    wantL = Vector3.Lerp(wantL, wipeL, wipeW);
                }

                if (paddleW > 0.001f && rc != null)
                {
                    // Pull back and lower slightly to the side-front (+X, +Z) so the incoming -Z wave wall fills the frame behind the paddler
                    Vector3 padP = new Vector3(
                        p.x + rc.paddleCameraSideOffset + rc.paddleCameraDistance * 0.36f,
                        p.y + rc.paddleCameraHeight,
                        p.z + rc.paddleCameraDistance * 0.52f);
                    Vector3 padL = new Vector3(p.x - 0.4f, p.y + 0.5f, p.z - rc.paddleCameraWaveLookBack);
                    wantP = Vector3.Lerp(wantP, padP, paddleW);
                    wantL = Vector3.Lerp(wantL, padL, paddleW);
                }
            }

            // Part 6 backflip cinematic side-low upright angle (never rolls camera horizon -> non-nauseating)
            RiderState rs = view.Rider.State;
            bool wantFlipCam = rs.flipActive && rs.fall == RiderFallState.Ok && (rs.flipRemTime > 0.22f || rs.flipAngle < 5.1f);
            float flipRate = wantFlipCam ? 9.5f : 5.5f;
            _flipWeight += ((wantFlipCam ? 1f : 0f) - _flipWeight) * (1f - Mathf.Exp(-flipRate * Time.deltaTime));
            if (_flipWeight > 0.001f)
            {
                Vector3 fwd = new Vector3(fx, 0f, fz);
                Vector3 side = new Vector3(fz, 0f, -fx);
                Vector3 flipP = p + side * 4.9f - fwd * 1.5f + Vector3.up * 0.85f;
                Vector3 flipL = p + fwd * 0.35f + Vector3.up * 0.65f;
                wantP = Vector3.Lerp(wantP, flipP, _flipWeight);
                wantL = Vector3.Lerp(wantL, flipL, _flipWeight);
            }

            if (!_init || view.Rider.TeleportCount != _teleports)
            {
                _teleports = view.Rider.TeleportCount;
                _flipWeight = 0f;
                _pos = wantP; _look = wantL; _init = true;
            }
            else
            {
                float e = 1f - Mathf.Exp(-follow * Time.deltaTime);
                _pos += (wantP - _pos) * e;
                _look += (wantL - _look) * Mathf.Min(1f, e * 1.6f);
            }
            transform.position = _pos;
            Vector3 fwdLook = _look - _pos;
            if (fwdLook.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(fwdLook.normalized, Vector3.up);
        }
    }
}
