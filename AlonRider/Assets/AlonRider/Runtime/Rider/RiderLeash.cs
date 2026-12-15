using Unity.Mathematics;
using UnityEngine;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// Zero-GC Verlet rope surfboard leash (12..16 nodes, default 14) connecting the board's LeashPlug
    /// to the rider's rear ankle. Simulates gravity, water contact/buoyancy, wave drag, sag, and max-length
    /// tension (3.4 m), and exposes SampleAlongRope(t) for hand-over-hand LeashPull IK.
    /// Evaluates after Animation/Springs (execution order -5).
    /// </summary>
    [DefaultExecutionOrder(-5)]
    [RequireComponent(typeof(LineRenderer))]
    public sealed class RiderLeash : MonoBehaviour
    {
        private const int MaxNodes = 16;

        [SerializeField] private LineRenderer line;
        [SerializeField] private Transform boardPlug;
        [SerializeField] private Transform ankleAnchor;
        [SerializeField] private RiderVisualConfig config;
        [SerializeField] private RecoveryConfig recoveryConfig;

        private readonly Vector3[] _pos = new Vector3[MaxNodes];
        private readonly Vector3[] _prev = new Vector3[MaxNodes];
        private Vector3[] _renderPoints;
        private int _nodeCount = 14;
        private bool _wiping;
        private bool _initialized;
        private float _tension01;

        public float Tension01 { get { return _tension01; } }
        public int NodeCount { get { return _nodeCount; } }

        public void Bind(Transform plug, Transform ankle, RiderVisualConfig visualConfig, RecoveryConfig recConfig = null)
        {
            boardPlug = plug;
            ankleAnchor = ankle;
            config = visualConfig;
            if (recConfig != null) recoveryConfig = recConfig;
            _initialized = false;
            EnsureSetup();
        }

        public void SetRecoveryConfig(RecoveryConfig recConfig)
        {
            recoveryConfig = recConfig;
            _initialized = false;
            EnsureSetup();
        }

        public void SetAnkleAnchor(Transform ankle)
        {
            ankleAnchor = ankle;
        }

        public void SetWiping(bool wiping)
        {
            _wiping = wiping;
        }

        public void SnapToEndpoints()
        {
            if (boardPlug == null || ankleAnchor == null) return;
            Vector3 a = boardPlug.position;
            Vector3 b = ankleAnchor.position;
            for (int i = 0; i < _nodeCount; i++)
            {
                float t = _nodeCount > 1 ? (float)i / (_nodeCount - 1) : 0f;
                Vector3 p = Vector3.Lerp(a, b, t);
                _pos[i] = p;
                _prev[i] = p;
            }
            _initialized = true;
        }

        /// <summary>Returns a world point along the live Verlet rope (0 = boardPlug, 1 = ankleAnchor). Zero allocations.</summary>
        public Vector3 SampleAlongRope(float t)
        {
            if (!_initialized || _nodeCount < 2)
            {
                if (boardPlug != null && ankleAnchor != null) return Vector3.Lerp(boardPlug.position, ankleAnchor.position, Mathf.Clamp01(t));
                return transform.position;
            }
            float f = Mathf.Clamp01(t) * (_nodeCount - 1);
            int i0 = Mathf.Clamp((int)f, 0, _nodeCount - 2);
            return Vector3.Lerp(_pos[i0], _pos[i0 + 1], f - i0);
        }

        private void Awake()
        {
            EnsureSetup();
        }

        private void EnsureSetup()
        {
            if (line == null) line = GetComponent<LineRenderer>();
            if (line == null) return;

            int desired = recoveryConfig != null
                ? Mathf.Clamp(recoveryConfig.leashNodes, 12, MaxNodes)
                : Mathf.Clamp(config != null ? config.leashSegments : 14, 12, MaxNodes);

            _nodeCount = desired;
            float w = config != null ? config.leashWidth : 0.011f;
            if (_renderPoints == null || _renderPoints.Length != _nodeCount)
                _renderPoints = new Vector3[_nodeCount];

            line.useWorldSpace = true;
            line.positionCount = _nodeCount;
            line.startWidth = w;
            line.endWidth = w * 0.9f;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        private void LateUpdate()
        {
            if (line == null || boardPlug == null || ankleAnchor == null) return;
            EnsureSetup();

            Vector3 a = boardPlug.position;
            Vector3 b = ankleAnchor.position;
            float span = Vector3.Distance(a, b);
            float maxLen = recoveryConfig != null ? recoveryConfig.leashMaxLength : (config != null ? config.wipeoutMaxLeashDist : 3.4f);

            if (!_initialized || Vector3.Distance(_pos[0], a) > maxLen * 2.5f || Vector3.Distance(_pos[_nodeCount - 1], b) > maxLen * 2.5f)
                SnapToEndpoints();

            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            float gravity = recoveryConfig != null ? recoveryConfig.leashGravity : 9.81f;
            float damping = recoveryConfig != null ? recoveryConfig.leashVerletDamping : 0.955f;
            float buoyancy = recoveryConfig != null ? recoveryConfig.leashWaterBuoyancy : 11.2f;
            float clearance = recoveryConfig != null ? recoveryConfig.leashWaterClearance : (config != null ? config.leashWaterClearance : 0.025f);
            float slack = recoveryConfig != null ? recoveryConfig.leashSlackFactor : (_wiping ? 1.04f : 1.01f);
            int iters = recoveryConfig != null ? recoveryConfig.leashConstraintIterations : 4;

            bool hasOcean = OceanSurface.IsReady;
            OceanFrame water = hasOcean ? OceanSurface.Render : default;

            // 1. Pin endpoints + Verlet integration for interior nodes
            _pos[0] = a; _prev[0] = a;
            _pos[_nodeCount - 1] = b; _prev[_nodeCount - 1] = b;

            float dt2 = dt * dt;
            for (int i = 1; i < _nodeCount - 1; i++)
            {
                Vector3 cur = _pos[i];
                Vector3 vel = (cur - _prev[i]) * damping;
                _prev[i] = cur;

                Vector3 acc = new Vector3(0f, -gravity, 0f);
                if (hasOcean)
                {
                    float3 unused;
                    float wy = OceanSurface.GetSurface(water, cur.x, cur.z, out unused);
                    float pen = (wy + clearance) - cur.y;
                    if (pen > 0f)
                    {
                        acc.y += buoyancy * Mathf.Clamp01(pen * 4f);
                        vel *= 0.88f; // water contact drag
                    }
                }
                _pos[i] = cur + vel + acc * dt2;
            }

            // 2. Distance constraints + water floor contact
            float desiredTotal = Mathf.Clamp(span * slack, 0.25f, maxLen);
            float segLen = desiredTotal / (_nodeCount - 1);

            for (int iter = 0; iter < iters; iter++)
            {
                _pos[0] = a;
                _pos[_nodeCount - 1] = b;
                for (int i = 0; i < _nodeCount - 1; i++)
                {
                    Vector3 p0 = _pos[i];
                    Vector3 p1 = _pos[i + 1];
                    Vector3 delta = p1 - p0;
                    float d = delta.magnitude;
                    if (d < 1e-5f) continue;
                    float err = (d - segLen) / d;
                    if (i == 0)
                    {
                        _pos[i + 1] -= delta * err;
                    }
                    else if (i + 1 == _nodeCount - 1)
                    {
                        _pos[i] += delta * err;
                    }
                    else
                    {
                        Vector3 corr = delta * (err * 0.5f);
                        _pos[i] += corr;
                        _pos[i + 1] -= corr;
                    }
                }
            }

            if (hasOcean)
            {
                for (int i = 1; i < _nodeCount - 1; i++)
                {
                    float3 unused;
                    float wy = OceanSurface.GetSurface(water, _pos[i].x, _pos[i].z, out unused) + clearance * 0.5f;
                    if (_pos[i].y < wy - 0.08f) _pos[i].y = wy - 0.08f;
                }
            }

            _tension01 = Mathf.Clamp01((span - maxLen * 0.88f) / Mathf.Max(0.1f, maxLen * 0.16f));

            for (int i = 0; i < _nodeCount; i++)
                _renderPoints[i] = _pos[i];
            line.SetPositions(_renderPoints);
        }
    }
}
