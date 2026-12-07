using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Chase camera with the prototype's three views (pause menu "Camera"): 0 Sunod (follow), 1 Tabi (from the side, further out),
    /// 2 Malapit (close behind). Sunod numbers: behind the board along its heading, 3.5 m toward +Z (the face side), looking slightly
    /// ahead. Follows the INTERPOLATED view pose, after RiderView has run this frame, so it never jitters.
    /// A real camera rig can replace it later; the game layer only sets <see cref="Mode"/>.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class RiderTestCamera : MonoBehaviour
    {
        [SerializeField] private RiderView view;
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

        /// <summary>0 Sunod, 1 Tabi, 2 Malapit. Switching snaps to the new view (no flying across the scene).</summary>
        public int Mode
        {
            get { return _mode; }
            set { value = Mathf.Clamp(value, 0, 2); if (value != _mode) { _mode = value; _init = false; } }
        }

        private void Awake()
        {
            if (view == null) view = RiderFind.First<RiderView>();
        }

        private void LateUpdate()
        {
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

            if (!_init || view.Rider.TeleportCount != _teleports)
            {
                _teleports = view.Rider.TeleportCount;
                _pos = wantP; _look = wantL; _init = true;
            }
            else
            {
                float e = 1f - Mathf.Exp(-follow * Time.deltaTime);
                _pos += (wantP - _pos) * e;
                _look += (wantL - _look) * Mathf.Min(1f, e * 1.6f);
            }
            transform.position = _pos;
            transform.rotation = Quaternion.LookRotation((_look - _pos).normalized, Vector3.up);
        }
    }
}
