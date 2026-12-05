using UnityEngine;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// Placeholder rider for testing the physics before the real character (Part 4): a board and a capsule, built from
    /// primitives at runtime (no art assets). The capsule crouches (pump / launch / grab), and detaches and tumbles when the rider falls.
    /// Board length matches the prototype (2.25 m x 1.15 scale).
    /// </summary>
    public sealed class RiderPlaceholder : MonoBehaviour
    {
        public const float BoardLength = 2.6f;
        public const float BoardWidth = 0.68f;
        public const float BoardThickness = 0.09f;
        private const float StandHeight = 1.7f;
        private const float CrouchHeight = 1.05f;

        private Transform _body;
        private Transform _bodyHome;
        private Renderer _bodyRenderer;
        private Color _bodyColor;
        private float _crouch;

        // wipeout tumble
        private bool _wiping;
        private Vector3 _wPos, _wVel, _wSpin;
        private Quaternion _wRot;
        private bool _wet;

        public bool IsWiping { get { return _wiping; } }

        /// <summary>Builds the meshes under 'deck' (the transform that rolls with the rail).</summary>
        public void Build(Transform deck)
        {
            var boardGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boardGo.name = "Board";
            StripCollider(boardGo);
            boardGo.transform.SetParent(deck, false);
            boardGo.transform.localScale = new Vector3(BoardWidth, BoardThickness, BoardLength);
            Tint(boardGo, new Color(0.95f, 0.55f, 0.15f));

            // nose marker so the direction is obvious
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "NoseMarker";
            StripCollider(nose);
            nose.transform.SetParent(deck, false);
            nose.transform.localScale = new Vector3(BoardWidth * 0.8f, BoardThickness * 1.2f, 0.42f);
            nose.transform.localPosition = new Vector3(0f, 0.012f, BoardLength * 0.5f - 0.21f);
            Tint(nose, new Color(1f, 0.95f, 0.8f));

            var tail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tail.name = "TailMarker";
            StripCollider(tail);
            tail.transform.SetParent(deck, false);
            tail.transform.localScale = new Vector3(BoardWidth * 0.5f, BoardThickness * 1.2f, 0.3f);
            tail.transform.localPosition = new Vector3(0f, 0.012f, -BoardLength * 0.5f + 0.15f);
            Tint(tail, new Color(0.25f, 0.25f, 0.28f));

            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            cap.name = "RiderBody";
            StripCollider(cap);
            cap.transform.SetParent(deck, false);
            _body = cap.transform;
            _bodyHome = deck;
            _bodyColor = new Color(0.2f, 0.55f, 0.95f);
            Tint(cap, _bodyColor);
            _bodyRenderer = cap.GetComponent<Renderer>();
            ApplyCrouch(0.2f);
        }

        private static void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        private static void Tint(GameObject go, Color color)
        {
            var r = go.GetComponent<Renderer>();
            // CreatePrimitive uses the active pipeline's default material, so this is URP/Lit in this project
            var mat = new Material(r.sharedMaterial);
            mat.color = color;
            r.sharedMaterial = mat;
        }

        /// <summary>The prototype's crouch value (0 stretched .. ~1 deep) from the state.</summary>
        public static float CrouchTarget(in RiderState s, RiderConfig c, bool canLaunch)
        {
            float speed = Mathf.Sqrt(s.u * s.u + s.w * s.w);
            float hard = Mathf.Abs(s.lean);
            float t = 0.3f + 0.12f * Mathf.Clamp01((speed - 8f) / 6f);
            if (s.up) t = 0.45f + 0.3f * Mathf.Sin(s.time * 7.5f);
            if (s.down) t = 0.68f;
            if (hard > 0.35f) t = s.d > 2.8f ? 0.32f + (s.lean > 0f ? 0.5f : 0.16f) * hard : 0.42f - 0.3f * hard;
            if (s.snap) t = 0.6f;
            if (canLaunch) t = 0.78f;
            if (s.air) t = s.airT < 0.16f ? 0.02f : (s.big ? 0.92f : 0.65f);
            if (s.fall != RiderFallState.Ok) t = 0.1f;
            return Mathf.Clamp(t, 0f, 1.05f);
        }

        public void ApplyCrouch(float crouch)
        {
            if (_body == null || _wiping) return;
            _crouch = crouch;
            float h = Mathf.Lerp(StandHeight, CrouchHeight, Mathf.Clamp01(crouch));
            _body.localScale = new Vector3(0.42f, h * 0.5f, 0.42f);          // Capsule primitive is 2 m tall
            _body.localPosition = new Vector3(0f, BoardThickness * 0.5f + h * 0.5f, -0.1f);
            _body.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 18f, Mathf.Clamp01(crouch)), 0f, 0f);   // lean forward when low
        }

        // ------------------------------------------------------------------ wipeout
        public void BeginWipe(Vector3 worldPos, Vector3 worldVelocity, int seed)
        {
            if (_wiping || _body == null) return;
            _wiping = true; _wet = false;
            _body.SetParent(null, true);
            _wPos = _body.position;
            _wRot = _body.rotation;
            _body.localScale = new Vector3(0.42f, StandHeight * 0.5f * 0.8f, 0.42f);
            // deterministic "random" so the same fall always looks the same
            float r1 = Hash(seed * 3 + 1), r2 = Hash(seed * 3 + 2), r3 = Hash(seed * 3 + 3);
            _wVel = new Vector3(worldVelocity.x * 0.75f + (r1 - 0.5f) * 2f, 3.4f, worldVelocity.z * 0.75f + 1.2f);
            _wSpin = new Vector3(4f + r2 * 5f, (r3 - 0.5f) * 6f, (r1 - 0.5f) * 8f);
            if (_bodyRenderer != null) _bodyRenderer.sharedMaterial.color = new Color(0.9f, 0.3f, 0.25f);
        }

        public void EndWipe()
        {
            if (!_wiping || _body == null) return;
            _wiping = false;
            _body.SetParent(_bodyHome, false);
            if (_bodyRenderer != null) _bodyRenderer.sharedMaterial.color = _bodyColor;
            ApplyCrouch(0.2f);
        }

        public void UpdateWipe(float dt, OceanFrame render, float waveSpeed)
        {
            if (!_wiping || _body == null || dt <= 0f) return;
            float3Surface(render, _wPos.x, _wPos.z, out float surfaceY);
            float restY = surfaceY + 0.16f;
            if (!_wet)
            {
                _wVel.y -= 9.81f * dt;
                _wPos += _wVel * dt;
                if (_wPos.y <= restY && _wVel.y < 0f) { _wet = true; _wVel.y = 0f; _wSpin *= 0.3f; }
            }
            else
            {
                _wPos.y += (restY - _wPos.y) * (1f - Mathf.Exp(-8f * dt));
                float e = 1f - Mathf.Exp(-1.6f * dt);
                _wVel.x += (0f - _wVel.x) * e;
                _wVel.z += (waveSpeed * 0.65f - _wVel.z) * e;
                _wPos.x += _wVel.x * dt;
                _wPos.z += _wVel.z * dt;
                _wSpin *= Mathf.Exp(-2f * dt);
            }
            _wRot = Quaternion.Euler(_wSpin * (dt * Mathf.Rad2Deg)) * _wRot;
            _body.SetPositionAndRotation(_wPos, _wRot);
        }

        private static void float3Surface(OceanFrame frame, float x, float z, out float y)
        {
            Unity.Mathematics.float3 n;
            y = OceanSurface.GetSurface(frame, x, z, out n);
        }

        private static float Hash(int n)
        {
            unchecked
            {
                uint h = (uint)n * 2654435761u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
