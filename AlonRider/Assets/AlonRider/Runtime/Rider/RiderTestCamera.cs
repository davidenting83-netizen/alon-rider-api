using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Placeholder chase camera for testing the rider (Part 3 replaces it). Prototype "Sunod" camera numbers:
    /// behind the board along its heading, 3.5 m toward +Z (the face side), looking slightly ahead. Follows the INTERPOLATED view
    /// pose, after RiderView has run this frame, so it never jitters.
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

            Vector3 wantP = new Vector3(p.x - fx * distance + Mathf.Abs(fz) * 1f, p.y + height, p.z - fz * distance + sideOffset);
            Vector3 wantL = new Vector3(p.x + fx * lookAhead, p.y + 0.85f, p.z + fz * lookAhead - 0.7f);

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
