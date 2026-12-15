using UnityEngine;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// Zero-GC LineRenderer surfboard leash connecting the board's LeashPlug to the rider's rear ankle.
    /// Evaluates after Animation/Springs (execution order -5).
    /// </summary>
    [DefaultExecutionOrder(-5)]
    [RequireComponent(typeof(LineRenderer))]
    public sealed class RiderLeash : MonoBehaviour
    {
        [SerializeField] private LineRenderer line;
        [SerializeField] private Transform boardPlug;
        [SerializeField] private Transform ankleAnchor;
        [SerializeField] private RiderVisualConfig config;

        private Vector3[] _points;
        private bool _wiping;

        public void Bind(Transform plug, Transform ankle, RiderVisualConfig visualConfig)
        {
            boardPlug = plug;
            ankleAnchor = ankle;
            config = visualConfig;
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

        private void Awake()
        {
            EnsureSetup();
        }

        private void EnsureSetup()
        {
            if (line == null) line = GetComponent<LineRenderer>();
            if (line == null) return;

            int segs = config != null ? config.leashSegments : 14;
            float w = config != null ? config.leashWidth : 0.011f;
            if (_points == null || _points.Length != segs) _points = new Vector3[segs];

            line.useWorldSpace = true;
            line.positionCount = segs;
            line.startWidth = w;
            line.endWidth = w * 0.9f;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        private void LateUpdate()
        {
            if (line == null || boardPlug == null || ankleAnchor == null) return;
            int n = config != null ? config.leashSegments : 14;
            if (_points == null || _points.Length != n) EnsureSetup();

            Vector3 a = boardPlug.position;
            Vector3 b = ankleAnchor.position;
            float sag = config != null ? (_wiping ? config.leashSagWipeout : config.leashSagRide) : (_wiping ? 0.35f : 0.09f);
            float clearance = config != null ? config.leashWaterClearance : 0.03f;
            bool hasOcean = OceanSurface.IsReady;
            OceanFrame water = hasOcean ? OceanSurface.Render : default;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / (n - 1);
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y -= Mathf.Sin(t * Mathf.PI) * sag;
                if (hasOcean)
                {
                    Unity.Mathematics.float3 unused;
                    float wy = OceanSurface.GetSurface(water, p.x, p.z, out unused) + clearance;
                    if (p.y < wy) p.y = wy;
                }
                _points[i] = p;
            }
            line.SetPositions(_points);
        }
    }
}
