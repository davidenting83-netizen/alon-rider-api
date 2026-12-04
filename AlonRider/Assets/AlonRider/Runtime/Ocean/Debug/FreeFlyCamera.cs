using UnityEngine;
using UnityEngine.InputSystem;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Debug fly camera (Input System). Editor/desktop: WASD move, Q/E down/up, Shift = fast, hold right mouse to look.
    /// Phone: one finger drag = look, two fingers held = fly forward.
    /// </summary>
    public sealed class FreeFlyCamera : MonoBehaviour
    {
        [SerializeField, Tooltip("Metres per second.")] private float moveSpeed = 12f;
        [SerializeField, Tooltip("Speed multiplier while Shift is held.")] private float fastMultiplier = 4f;
        [SerializeField, Tooltip("Degrees per mouse count.")] private float mouseSensitivity = 0.12f;
        [SerializeField, Tooltip("Degrees per touch pixel.")] private float touchSensitivity = 0.15f;

        private float _yaw;
        private float _pitch;

        private void OnEnable()
        {
            Vector3 e = transform.eulerAngles;
            _yaw = e.y;
            _pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Vector3 move = Vector3.zero;
            float speed = moveSpeed;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move += Vector3.forward;
                if (kb.sKey.isPressed) move += Vector3.back;
                if (kb.aKey.isPressed) move += Vector3.left;
                if (kb.dKey.isPressed) move += Vector3.right;
                if (kb.eKey.isPressed) move += Vector3.up;
                if (kb.qKey.isPressed) move += Vector3.down;
                if (kb.leftShiftKey.isPressed) speed *= fastMultiplier;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue();
                _yaw += d.x * mouseSensitivity;
                _pitch -= d.y * mouseSensitivity;
            }

            Touchscreen ts = Touchscreen.current;
            if (ts != null)
            {
                int active = 0;
                Vector2 firstDelta = Vector2.zero;
                for (int i = 0; i < ts.touches.Count; i++)
                {
                    var t = ts.touches[i];
                    if (!t.press.isPressed) continue;
                    if (active == 0) firstDelta = t.delta.ReadValue();
                    active++;
                }
                if (active == 1)
                {
                    _yaw += firstDelta.x * touchSensitivity;
                    _pitch -= firstDelta.y * touchSensitivity;
                }
                else if (active >= 2)
                {
                    move += Vector3.forward;
                }
            }

            _pitch = Mathf.Clamp(_pitch, -89f, 89f);
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.rotation = rot;
            if (move.sqrMagnitude > 0f)
                transform.position += rot * (move.normalized * (speed * dt));
        }
    }
}
