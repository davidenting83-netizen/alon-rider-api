using System;
using UnityEngine;
using AlonRider.Core;

namespace AlonRider.Rider
{
    public enum SpringChainKind : byte
    {
        Hair = 0,
        Shorts = 1
    }

    /// <summary>
    /// Zero-GC damped spring secondary motion for hair strands and boardshorts hems/ties.
    /// Evaluates after Animator + Animation Rigging (execution order -10).
    /// Automatically disables simulation on QualityTier.Low to keep mid/low phones fast.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class SpringBoneChain : MonoBehaviour
    {
        [Serializable]
        public struct BoneEntry
        {
            public Transform bone;
            [Tooltip("Local axis pointing from this bone toward its tip/child.")]
            public Vector3 localAimAxis;
            [Tooltip("Segment length (m).")]
            public float length;
        }

        [SerializeField] private RiderVisualConfig config;
        [SerializeField] private SpringChainKind kind = SpringChainKind.Hair;
        [SerializeField] private BoneEntry[] bones = Array.Empty<BoneEntry>();

        private Quaternion[] _bindLocalRot;
        private Vector3[] _tipPosWS;
        private Vector3[] _tipVelWS;
        private Vector3 _lastRootPos;
        private bool _initialized;

        public void Configure(RiderVisualConfig visualConfig, SpringChainKind chainKind, BoneEntry[] entries)
        {
            config = visualConfig;
            kind = chainKind;
            bones = entries ?? Array.Empty<BoneEntry>();
            _initialized = false;
            Initialize();
        }

        private void Awake()
        {
            Initialize();
        }

        public void Initialize()
        {
            if (bones == null || bones.Length == 0) return;
            int n = bones.Length;
            _bindLocalRot = new Quaternion[n];
            _tipPosWS = new Vector3[n];
            _tipVelWS = new Vector3[n];

            for (int i = 0; i < n; i++)
            {
                Transform b = bones[i].bone;
                if (b == null) continue;
                _bindLocalRot[i] = b.localRotation;
                Vector3 axis = bones[i].localAimAxis.sqrMagnitude > 1e-4f ? bones[i].localAimAxis.normalized : Vector3.down;
                bones[i].localAimAxis = axis;
                float len = bones[i].length > 0.01f ? bones[i].length : 0.12f;
                bones[i].length = len;
                _tipPosWS[i] = b.position + b.TransformDirection(axis) * len;
                _tipVelWS[i] = Vector3.zero;
            }
            _lastRootPos = transform.position;
            _initialized = true;
        }

        public void SnapToBindPose()
        {
            if (!_initialized) Initialize();
            if (bones == null) return;
            for (int i = 0; i < bones.Length; i++)
            {
                Transform b = bones[i].bone;
                if (b == null) continue;
                b.localRotation = _bindLocalRot[i];
                _tipPosWS[i] = b.position + b.TransformDirection(bones[i].localAimAxis) * bones[i].length;
                _tipVelWS[i] = Vector3.zero;
            }
            _lastRootPos = transform.position;
        }

        private void LateUpdate()
        {
            if (!_initialized) Initialize();
            if (!_initialized || bones == null || bones.Length == 0) return;

            float dt = Time.deltaTime;
            if (dt <= 1e-5f) return;

            // Low tier skips spring physics completely (zero CPU overhead)
            if (QualityTierManager.HasInstance && QualityTierManager.Current == QualityTier.Low)
            {
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i].bone != null) bones[i].bone.localRotation = _bindLocalRot[i];
                _lastRootPos = transform.position;
                return;
            }

            Vector3 rootPos = transform.position;
            Vector3 worldVel = (rootPos - _lastRootPos) / dt;
            _lastRootPos = rootPos;
            // Clamp huge teleport spikes
            if (worldVel.sqrMagnitude > 1600f)
            {
                SnapToBindPose();
                return;
            }

            float stiffness = config != null ? (kind == SpringChainKind.Hair ? config.hairStiffness : config.shortsStiffness) : 260f;
            float damping = config != null ? (kind == SpringChainKind.Hair ? config.hairDamping : config.shortsDamping) : 14f;
            float gravity = config != null ? (kind == SpringChainKind.Hair ? config.hairGravity : 2.5f) : 6.5f;
            float windDrag = config != null ? (kind == SpringChainKind.Hair ? config.hairWindDrag : config.shortsWindDrag) : 0.25f;
            float maxAngle = config != null ? (kind == SpringChainKind.Hair ? config.hairMaxAngleDeg : config.shortsMaxAngleDeg) : 45f;

            int substeps = (QualityTierManager.HasInstance && QualityTierManager.Current == QualityTier.High) ? 2 : 1;
            float subDt = Mathf.Min(dt, 0.033f) / substeps;
            Vector3 extForce = new Vector3(0f, -gravity, 0f) - worldVel * windDrag;

            for (int i = 0; i < bones.Length; i++)
            {
                Transform b = bones[i].bone;
                if (b == null || b.parent == null) continue;

                float len = bones[i].length;
                Vector3 localAxis = bones[i].localAimAxis;
                Quaternion restWorldRot = b.parent.rotation * _bindLocalRot[i];
                Vector3 restDirWS = restWorldRot * localAxis;
                Vector3 restTipWS = b.position + restDirWS * len;

                Vector3 tip = _tipPosWS[i];
                Vector3 vel = _tipVelWS[i];

                for (int s = 0; s < substeps; s++)
                {
                    Vector3 force = (restTipWS - tip) * stiffness - vel * damping + extForce;
                    vel += force * subDt;
                    tip += vel * subDt;
                    Vector3 dir = tip - b.position;
                    float dist = dir.magnitude;
                    tip = b.position + (dist > 1e-4f ? dir / dist : restDirWS) * len;
                }

                Vector3 finalDir = (tip - b.position).normalized;
                float angle = Vector3.Angle(restDirWS, finalDir);
                if (angle > maxAngle && angle > 1e-3f)
                {
                    finalDir = Vector3.Slerp(restDirWS, finalDir, maxAngle / angle).normalized;
                    tip = b.position + finalDir * len;
                }

                _tipPosWS[i] = tip;
                _tipVelWS[i] = vel;

                Quaternion delta = Quaternion.FromToRotation(restDirWS, finalDir);
                b.rotation = delta * restWorldRot;
            }
        }
    }
}
