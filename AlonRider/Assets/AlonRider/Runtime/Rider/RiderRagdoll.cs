using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// ConfigurableJoint humanoid ragdoll swapped from the animated rig on Wipeout.
    /// Zero per-frame GC allocations: caches all rigidbodies, colliders, joints, and pose-blend buffers at setup/Awake.
    /// Samples OceanSurface.Physics per segment for realistic water buoyancy, drag, and splash VFX events,
    /// and smoothly blends captured bone rotations back into the Animator when recovering.
    /// </summary>
    [DefaultExecutionOrder(-12)]
    public sealed class RiderRagdoll : MonoBehaviour
    {
        private const int MaxSegments = 12;

        [Serializable]
        public struct Segment
        {
            public string label;
            public Transform bone;
            public Rigidbody body;
            public CapsuleCollider collider;
            public ConfigurableJoint joint;
            public float massFraction;
            public float submergeRadius;
            public bool wasSubmerged;
        }

        [SerializeField] private Animator animator;
        [SerializeField] private RigBuilder rigBuilder;
        [SerializeField] private RecoveryConfig config;
        [SerializeField] private Segment[] segments = Array.Empty<Segment>();
        [SerializeField] private Transform hipsBone;
        [SerializeField] private Transform headBone;
        [SerializeField] private Transform leftFootBone;
        [SerializeField] private Transform rightFootBone;

        private bool _active;
        private bool _blendingOut;
        private float _blendTimer;
        private float _blendDuration = 0.35f;
        private Quaternion[] _capturedLocalRots;
        private Vector3 _capturedHipsLocalPos;

        public bool IsActive { get { return _active; } }
        public bool IsBlendingOut { get { return _blendingOut; } }
        public Transform HipsBone { get { return hipsBone; } }
        public Transform HeadBone { get { return headBone; } }

        public Vector3 HipsWorldPosition
        {
            get { return hipsBone != null ? hipsBone.position : transform.position; }
        }

        public Vector3 HeadWorldPosition
        {
            get { return headBone != null ? headBone.position : (transform.position + Vector3.up * 1.4f); }
        }

        public Vector3 HipsVelocity
        {
            get
            {
                if (segments == null || segments.Length == 0 || segments[0].body == null) return Vector3.zero;
#if UNITY_6000_0_OR_NEWER
                return segments[0].body.linearVelocity;
#else
                return segments[0].body.velocity;
#endif
            }
        }

        public event Action<Vector3, float> OnWaterSplash;

        public void SetConfig(RecoveryConfig recoveryConfig)
        {
            config = recoveryConfig;
        }

        /// <summary>
        /// Builds ConfigurableJoint ragdoll components on any Humanoid Animator (idempotent; safe in EditMode or Awake).
        /// </summary>
        public void EnsureBuilt(Animator targetAnimator = null, RecoveryConfig recoveryConfig = null)
        {
            if (targetAnimator != null) animator = targetAnimator;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (rigBuilder == null) rigBuilder = GetComponentInChildren<RigBuilder>();
            if (recoveryConfig != null) config = recoveryConfig;
            if (animator == null || !animator.isHuman) return;

            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            leftFootBone = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFootBone = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            if (segments != null && segments.Length > 0 && segments[0].body != null)
            {
                AllocatePoseBuffers();
                SetKinematicState(true);
                return;
            }

            Transform spine = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            Transform lUpLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform lLowLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform rUpLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform rLowLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform lUpArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform lLowArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform rUpArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform rLowArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);

            var list = new Segment[MaxSegments];
            int count = 0;

            float totalMass = config != null ? config.ragdollMassTotal : 74f;
            float jointSpring = config != null ? config.ragdollJointSpring : 28f;
            float jointDamper = config != null ? config.ragdollJointDamper : 9f;

            // 0: Hips root
            Rigidbody hipsRb = null;
            if (hipsBone != null)
            {
                hipsRb = AddSegment(ref list[count++], "Hips", hipsBone, null, totalMass * 0.22f, 0.14f, 0.24f, 1, 0f, 0f, 0f, jointSpring, jointDamper);
            }
            // 1: Chest / Spine
            Rigidbody chestRb = hipsRb;
            if (spine != null)
            {
                chestRb = AddSegment(ref list[count++], "Chest", spine, hipsRb, totalMass * 0.24f, 0.14f, 0.34f, 1, 35f, 25f, 30f, jointSpring, jointDamper);
            }
            // 2: Head
            if (headBone != null)
            {
                AddSegment(ref list[count++], "Head", headBone, chestRb, totalMass * 0.08f, 0.105f, 0.24f, 1, 40f, 45f, 30f, jointSpring, jointDamper);
            }
            // Legs
            Rigidbody lLegRb = hipsRb;
            if (lUpLeg != null)
                lLegRb = AddSegment(ref list[count++], "L_Thigh", lUpLeg, hipsRb, totalMass * 0.10f, 0.08f, 0.38f, 1, 75f, 25f, 35f, jointSpring, jointDamper);
            if (lLowLeg != null)
                AddSegment(ref list[count++], "L_Shin", lLowLeg, lLegRb, totalMass * 0.06f, 0.065f, 0.38f, 1, 90f, 10f, 10f, jointSpring, jointDamper);

            Rigidbody rLegRb = hipsRb;
            if (rUpLeg != null)
                rLegRb = AddSegment(ref list[count++], "R_Thigh", rUpLeg, hipsRb, totalMass * 0.10f, 0.08f, 0.38f, 1, 75f, 25f, 35f, jointSpring, jointDamper);
            if (rLowLeg != null)
                AddSegment(ref list[count++], "R_Shin", rLowLeg, rLegRb, totalMass * 0.06f, 0.065f, 0.38f, 1, 90f, 10f, 10f, jointSpring, jointDamper);

            // Arms
            Rigidbody lArmRb = chestRb;
            if (lUpArm != null)
                lArmRb = AddSegment(ref list[count++], "L_Arm", lUpArm, chestRb, totalMass * 0.04f, 0.055f, 0.26f, 0, 85f, 65f, 70f, jointSpring * 0.6f, jointDamper);
            if (lLowArm != null)
                AddSegment(ref list[count++], "L_Forearm", lLowArm, lArmRb, totalMass * 0.03f, 0.048f, 0.25f, 0, 95f, 15f, 15f, jointSpring * 0.6f, jointDamper);

            Rigidbody rArmRb = chestRb;
            if (rUpArm != null)
                rArmRb = AddSegment(ref list[count++], "R_Arm", rUpArm, chestRb, totalMass * 0.04f, 0.055f, 0.26f, 0, 85f, 65f, 70f, jointSpring * 0.6f, jointDamper);
            if (rLowArm != null)
                AddSegment(ref list[count++], "R_Forearm", rLowArm, rArmRb, totalMass * 0.03f, 0.048f, 0.25f, 0, 95f, 15f, 15f, jointSpring * 0.6f, jointDamper);

            segments = new Segment[count];
            for (int i = 0; i < count; i++) segments[i] = list[i];

            AllocatePoseBuffers();
            SetKinematicState(true);
        }

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (rigBuilder == null) rigBuilder = GetComponentInChildren<RigBuilder>();
            EnsureBuilt(animator, config);
        }

        private void AllocatePoseBuffers()
        {
            int n = segments != null ? segments.Length : 0;
            if (_capturedLocalRots == null || _capturedLocalRots.Length != n)
                _capturedLocalRots = new Quaternion[n];
        }

        private Rigidbody AddSegment(
            ref Segment seg, string label, Transform bone, Rigidbody connectedBody,
            float mass, float radius, float height, int dirAxis,
            float swingXDeg, float twistYDeg, float swingZDeg,
            float spring, float damper)
        {
            var rb = bone.GetComponent<Rigidbody>();
            if (rb == null) rb = bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(0.5f, mass);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

            var col = bone.GetComponent<CapsuleCollider>();
            if (col == null) col = bone.gameObject.AddComponent<CapsuleCollider>();
            col.radius = radius;
            col.height = height;
            col.direction = dirAxis; // 0 = X (arms in T-pose), 1 = Y (legs/torso)
            col.center = dirAxis == 0
                ? new Vector3(bone.localPosition.x < 0f ? -height * 0.45f : height * 0.45f, 0f, 0f)
                : new Vector3(0f, label.Contains("Thigh") || label.Contains("Shin") ? -height * 0.45f : height * 0.35f, 0f);

            ConfigurableJoint cj = null;
            if (connectedBody != null)
            {
                cj = bone.GetComponent<ConfigurableJoint>();
                if (cj == null) cj = bone.gameObject.AddComponent<ConfigurableJoint>();
                cj.connectedBody = connectedBody;
                cj.xMotion = ConfigurableJointMotion.Locked;
                cj.yMotion = ConfigurableJointMotion.Locked;
                cj.zMotion = ConfigurableJointMotion.Locked;
                cj.angularXMotion = ConfigurableJointMotion.Limited;
                cj.angularYMotion = ConfigurableJointMotion.Limited;
                cj.angularZMotion = ConfigurableJointMotion.Limited;
                cj.lowAngularXLimit = new SoftJointLimit { limit = -swingXDeg };
                cj.highAngularXLimit = new SoftJointLimit { limit = swingXDeg };
                cj.angularYLimit = new SoftJointLimit { limit = twistYDeg };
                cj.angularZLimit = new SoftJointLimit { limit = swingZDeg };
                cj.rotationDriveMode = RotationDriveMode.XYAndZ;
                var drive = new JointDrive { positionSpring = spring, positionDamper = damper, maximumForce = 250f };
                cj.angularXDrive = drive;
                cj.angularYZDrive = drive;
                cj.enableCollision = false;
                cj.enablePreprocessing = false;
            }

            seg = new Segment
            {
                label = label,
                bone = bone,
                body = rb,
                collider = col,
                joint = cj,
                massFraction = mass / 74f,
                submergeRadius = radius * 1.4f,
                wasSubmerged = false
            };
            return rb;
        }

        private void SetKinematicState(bool kinematic)
        {
            if (segments == null) return;
            for (int i = 0; i < segments.Length; i++)
            {
                Rigidbody rb = segments[i].body;
                if (rb != null)
                {
                    rb.isKinematic = kinematic;
                    rb.detectCollisions = !kinematic;
                }
                if (segments[i].collider != null)
                    segments[i].collider.enabled = !kinematic;
            }
        }

        /// <summary>Activates the ConfigurableJoint ragdoll immediately on Wipeout.</summary>
        public void Activate(Vector3 inheritVelocity, Vector3 tumbleAngularVel)
        {
            EnsureBuilt(animator, config);
            if (_active || segments == null || segments.Length == 0) return;
            _active = true;
            _blendingOut = false;

            if (rigBuilder != null) rigBuilder.enabled = false;
            if (animator != null) animator.enabled = false;

            SetKinematicState(false);

            Vector3 pivot = HipsWorldPosition;
            for (int i = 0; i < segments.Length; i++)
            {
                Rigidbody rb = segments[i].body;
                if (rb == null) continue;
                Vector3 arm = segments[i].bone.position - pivot;
                Vector3 v = inheritVelocity + Vector3.Cross(tumbleAngularVel, arm);
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = v;
                rb.angularVelocity = tumbleAngularVel;
                rb.linearDamping = 0.15f;
                rb.angularDamping = 0.6f;
#else
                rb.velocity = v;
                rb.angularVelocity = tumbleAngularVel;
                rb.drag = 0.15f;
                rb.angularDrag = 0.6f;
#endif
                segments[i].wasSubmerged = false;
            }
        }

        /// <summary>Pulls hips gently toward a target underwater depth or leash tether without breaking joint stability.</summary>
        public void ApplyRecoveryTether(Vector3 boardPlugPos, float maxDist, float targetDepthBelowWater, float depthSpring, float horizontalPullX, float horizontalPullZ)
        {
            if (!_active || segments == null || segments.Length == 0 || segments[0].body == null) return;
            Rigidbody hips = segments[0].body;
            Vector3 p = hips.position;

            if (OceanSurface.IsReady)
            {
                float3 unused;
                float wy = OceanSurface.GetSurface(OceanSurface.Physics, p.x, p.z, out unused);
                float targetY = wy - targetDepthBelowWater;
                float dy = targetY - p.y;
                hips.AddForce(new Vector3(horizontalPullX, dy * depthSpring, horizontalPullZ), ForceMode.Acceleration);
            }

            Vector3 delta = p - boardPlugPos;
            float dist = delta.magnitude;
            if (dist > maxDist && dist > 1e-4f)
            {
                Vector3 dir = delta / dist;
                float stretch = dist - maxDist;
                hips.AddForce(-dir * (stretch * 42f), ForceMode.Acceleration);
            }
        }

        /// <summary>Captures ragdoll bone rotations, re-enables Animator + RigBuilder, and blends out smoothly.</summary>
        public void DeactivateWithBlend()
        {
            if (!_active) return;
            _active = false;
            AllocatePoseBuffers();

            Vector3 hipsWorldPos = HipsWorldPosition;
            Quaternion hipsWorldRot = hipsBone != null ? hipsBone.rotation : transform.rotation;

            for (int i = 0; i < segments.Length; i++)
            {
                _capturedLocalRots[i] = segments[i].bone != null ? segments[i].bone.localRotation : Quaternion.identity;
            }

            SetKinematicState(true);

            // Reset character root to hips XZ upright on water before re-enabling Animator so hips stay continuous
            Vector3 rootPos = new Vector3(hipsWorldPos.x, hipsWorldPos.y - 0.55f, hipsWorldPos.z);
            transform.position = rootPos;
            if (hipsBone != null)
            {
                _capturedHipsLocalPos = hipsBone.localPosition;
                hipsBone.rotation = hipsWorldRot;
            }

            if (animator != null) animator.enabled = true;
            if (rigBuilder != null) rigBuilder.enabled = true;

            _blendDuration = config != null ? config.ragdollBlendOutTime : 0.35f;
            _blendTimer = 0f;
            _blendingOut = _blendDuration > 0.01f;
        }

        public void ForceOffImmediate()
        {
            _active = false;
            _blendingOut = false;
            SetKinematicState(true);
            if (animator != null) animator.enabled = true;
            if (rigBuilder != null) rigBuilder.enabled = true;
        }

        private void FixedUpdate()
        {
            if (!_active || segments == null || !OceanSurface.IsReady) return;

            float buoyancy = config != null ? config.ragdollWaterBuoyancy : 16.5f;
            float waterDrag = config != null ? config.ragdollWaterDrag : 4.2f;
            float angDrag = config != null ? config.ragdollAngularDrag : 3.5f;
            float splashSpeed = config != null ? config.ragdollSplashMinSpeed : 2.2f;
            OceanFrame water = OceanSurface.Physics;

            for (int i = 0; i < segments.Length; i++)
            {
                Rigidbody rb = segments[i].body;
                if (rb == null) continue;
                Vector3 pos = rb.worldCenterOfMass;
                float3 n;
                float wy = OceanSurface.GetSurface(water, pos.x, pos.z, out n);
                float r = segments[i].submergeRadius;
                float depth = (wy + r * 0.5f) - pos.y;
                bool sub = depth > 0f;

                if (sub)
                {
                    float subFrac = Mathf.Clamp01(depth / Mathf.Max(0.05f, r * 2f));
                    rb.AddForce(Vector3.up * (buoyancy * subFrac), ForceMode.Acceleration);
#if UNITY_6000_0_OR_NEWER
                    Vector3 v = rb.linearVelocity;
                    rb.linearDamping = waterDrag * subFrac;
                    rb.angularDamping = angDrag * subFrac;
#else
                    Vector3 v = rb.velocity;
                    rb.drag = waterDrag * subFrac;
                    rb.angularDrag = angDrag * subFrac;
#endif
                    if (!segments[i].wasSubmerged && -v.y > splashSpeed)
                    {
                        if (OnWaterSplash != null) OnWaterSplash(new Vector3(pos.x, wy, pos.z), Mathf.Clamp01(-v.y / 8f));
                    }
                }
                else
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearDamping = 0.08f;
                    rb.angularDamping = 0.35f;
#else
                    rb.drag = 0.08f;
                    rb.angularDrag = 0.35f;
#endif
                }
                segments[i].wasSubmerged = sub;
            }
        }

        private void LateUpdate()
        {
            if (!_blendingOut || segments == null) return;
            _blendTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_blendTimer / _blendDuration);
            float smooth = t * t * (3f - 2f * t);

            for (int i = 0; i < segments.Length; i++)
            {
                Transform b = segments[i].bone;
                if (b == null) continue;
                b.localRotation = Quaternion.Slerp(_capturedLocalRots[i], b.localRotation, smooth);
            }
            if (hipsBone != null)
                hipsBone.localPosition = Vector3.Lerp(_capturedHipsLocalPos, hipsBone.localPosition, smooth);

            if (t >= 1f) _blendingOut = false;
        }
    }
}
