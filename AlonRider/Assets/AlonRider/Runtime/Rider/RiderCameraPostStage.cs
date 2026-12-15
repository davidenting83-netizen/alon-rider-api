using UnityEngine;
using Unity.Mathematics;
using AlonRider.Core;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// Post-blend stage running on Main Camera at execution order +90 (AFTER CinemachineBrain 0 and
    /// RIGHT BEFORE OceanRenderer +100). Guarantees two guarantees even mid-blend:
    /// 1) The blended camera never dips below OceanSurface + margin unless underwater recovery is intentional.
    /// 2) Frame-rate independent landing / foam shake is applied cleanly and respects Reduce Motion.
    /// </summary>
    [DefaultExecutionOrder(90)]
    [DisallowMultipleComponent]
    public sealed class RiderCameraPostStage : MonoBehaviour
    {
        [SerializeField] private CameraConfig config;
        [SerializeField] private RiderCameraRig rig;

        private float _trauma;
        private bool _allowSubmerged;
        private bool _reduceMotion;
        private float _smoothedFloorY;
        private bool _floorInit;

        public void Bind(CameraConfig cfg, RiderCameraRig owner)
        {
            config = cfg;
            rig = owner;
        }

        public void SetReduceMotion(bool reduceMotion)
        {
            _reduceMotion = reduceMotion;
            if (_reduceMotion) _trauma = 0f;
        }

        public void SetCurrentTrauma(float trauma, bool allowSubmerged)
        {
            _trauma = Mathf.Clamp01(trauma);
            _allowSubmerged = allowSubmerged;
        }

        private void LateUpdate()
        {
            if (rig == null || !rig.isActiveAndEnabled || config == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, PhysicsTiming.MaxFrameDelta);

            Vector3 pos = transform.position;
            Quaternion rot = transform.rotation;

            // Post-blend water safety clamp (keeps mid-blend arcs safely out of crests)
            if (OceanSurface.IsReady)
            {
                OceanFrame water = OceanSurface.Render;
                float3 n;
                float wCam = OceanSurface.GetSurface(water, pos.x, pos.z, out n);
                Vector3 ahead = pos + rot * Vector3.forward * 2.5f;
                float wAhead = OceanSurface.GetSurface(water, ahead.x, ahead.z, out n);

                CameraFeelMath.ClampAboveWater(
                    ref pos, wCam, wAhead,
                    config.waterSafetyMargin * 0.9f, config.lookPathSampleMargin,
                    ref _smoothedFloorY, _floorInit, config.safetyReleaseSpeed, dt, _allowSubmerged);
                _floorInit = true;
            }

            // Frame-rate independent shake (muted when Reduce Motion is enabled or paused)
            if (Time.timeScale > 1e-4f)
            {
                Quaternion shakeRot;
                Vector3 shakeLocal;
                CameraFeelMath.EvaluateShakeOffset(
                    _trauma, Time.unscaledTime, config.shakeFrequency,
                    config.shakeMaxAngleDeg, config.shakeMaxPosOffset, _reduceMotion,
                    out shakeRot, out shakeLocal);

                pos += rot * shakeLocal;
                rot = rot * shakeRot;
            }

            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
