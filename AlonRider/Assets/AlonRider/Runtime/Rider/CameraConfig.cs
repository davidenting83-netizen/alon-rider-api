using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// All Part 7 camera, Cinemachine blend, FOV, shake, and safety tunables in one asset.
    /// Live changes in Play mode take effect immediately on the next LateUpdate.
    /// </summary>
    [CreateAssetMenu(menuName = "Alon Rider/Rider/Camera Config", fileName = "CameraConfig")]
    public sealed class CameraConfig : ScriptableObject
    {
        [Header("Follow (Sunod - default)")]
        [Tooltip("Behind the board along its travel heading (m).")] public float followDistance = 5.9f;
        [Tooltip("Height above board visual position (m).")] public float followHeight = 2.7f;
        [Tooltip("Offset toward +Z (the wave face side) so the wall stays framed.")] public float followSideOffset = 3.5f;
        [Tooltip("Extra X offset scaled by |fz| like prototype Sunod.")] public float followYawBias = 1.0f;
        [Tooltip("Forward look-ahead distance along board heading (m).")] public float followLookAhead = 2.2f;
        [Tooltip("Look target vertical offset above board (m).")] public float followLookHeight = 0.85f;
        [Tooltip("Look target Z bias toward the wave face (m).")] public float followLookZBias = -0.7f;

        [Header("Side (Tabi) & Close (Malapit)")]
        public Vector3 sidePosOffset = new Vector3(7.6f, 1.4f, 7.8f);
        public float sideMinY = 3.3f;
        public Vector3 sideLookOffset = new Vector3(-1.4f, 0.7f, -0.9f);
        [Space(4)]
        public float closeDistance = 3.1f;
        public float closeHeight = 1.9f;
        public float closeZOffset = 2.0f;
        public float closeLookAhead = 0.9f;
        public float closeLookHeight = 0.9f;
        public float closeLookZBias = -0.2f;
        [Range(0.4f, 1f), Tooltip("Close camera tightens spring times by this multiplier.")]
        public float closeSmoothScale = 0.72f;

        [Header("Critically Damped Springs & Compensation")]
        [Tooltip("Horizontal (XZ) critically damped spring smoothTime (s).")] public float posSmoothTimeH = 0.24f;
        [Tooltip("Vertical (Y) critically damped spring smoothTime (s). Looser keeps horizon steady over chop.")]
        public float posSmoothTimeV = 0.34f;
        [Tooltip("Horizontal look-target spring smoothTime (s).")] public float lookSmoothTimeH = 0.14f;
        [Tooltip("Vertical look-target spring smoothTime (s).")] public float lookSmoothTimeV = 0.18f;
        [Tooltip("Extra look-ahead along world velocity (m per m/s).")] public float velocityLookAheadGain = 0.14f;
        public float velocityLookAheadMax = 2.6f;
        [Tooltip("Wave-carry velocity feedforward time (s) so fast waves never pull away from camera spring.")]
        public float waveCarryCompensation = 0.16f;
        [Tooltip("Maximum camera height dip during fast bottom turns (m).")] public float bottomTurnDipMax = 0.58f;
        [Range(0.1f, 0.9f)] public float bottomTurnMinLean = 0.35f;
        public float bottomTurnMinSpeed = 6.0f;

        [Header("Portrait Aspect Adjustment")]
        [Tooltip("Aspects narrower than this trigger portrait pull-back and FOV compensation.")]
        public float portraitAspectThreshold = 1.05f;
        public float portraitDistanceMultiplier = 1.28f;
        [Range(0.5f, 1f)] public float portraitSideScale = 0.72f;
        public float portraitFovBoost = 10f;

        [Header("Air / Backflip Cinematic")]
        public float airFlipSideDist = 4.9f;
        public float airFlipBackDist = 1.5f;
        public float airFlipHeight = 0.85f;
        public float airFlipLookAhead = 0.35f;
        public float airFlipLookHeight = 0.65f;
        public float bigAirFovBoost = 3.5f;
        [Tooltip("Also gently engage the cinematic air camera on high non-flip big airs when Reduce Motion is off.")]
        public bool activateAirCamOnNonFlipBigAir = true;

        [Header("Ocean Surface Anti-Clip Safety")]
        [Tooltip("Minimum height above render OceanSurface at camera XZ (m).")] public float waterSafetyMargin = 0.52f;
        [Tooltip("Minimum height above render OceanSurface at midpoint toward look target (m).")] public float lookPathSampleMargin = 0.35f;
        [Tooltip("Rate at which the safety height floor relaxes downward (m/s) to avoid crest flicker.")]
        public float safetyReleaseSpeed = 8.5f;

        [Header("Speed FOV")]
        public float baseFovFollow = 58f;
        public float baseFovSide = 52f;
        public float baseFovClose = 64f;
        public float baseFovPaddle = 60f;
        public float baseFovAirFlip = 62f;
        public float baseFovWipeout = 58f;
        public float speedFovMinSpeed = 5f;
        public float speedFovMaxSpeed = 19f;
        public float speedFovGain = 11f;
        public float fovSmoothTime = 0.25f;

        [Header("Camera Shake (Frame-Rate Independent Trauma)")]
        [Tooltip("Maximum rotational shake angle at trauma = 1 (deg).")] public float shakeMaxAngleDeg = 2.1f;
        [Tooltip("Maximum positional shake jitter at trauma = 1 (m).")] public float shakeMaxPosOffset = 0.14f;
        public float shakeFrequency = 26f;
        public float shakeDecayRate = 2.4f;
        [Range(0f, 1f)] public float foamShakeMaxTrauma = 0.26f;
        [Range(0f, 1f)] public float landSmallTrauma = 0.10f;
        [Range(0f, 1f)] public float landBigCleanTrauma = 0.32f;
        [Range(0f, 1f)] public float landBackflipCleanTrauma = 0.44f;
        [Range(0f, 1f)] public float landSketchyTrauma = 0.58f;
        [Range(0f, 1f)] public float wipeoutTrauma = 0.78f;
        [Range(0f, 1f)] public float diskarsyaTrauma = 0.96f;

        [Header("Cinemachine Blend Durations (s)")]
        public float blendDefault = 0.48f;
        public float blendModeSwitch = 0.32f;
        public float blendAirFlipIn = 0.35f;
        public float blendAirFlipOut = 0.42f;
        public float blendWipeoutIn = 0.28f;
        public float blendPaddle = 0.72f;
        public float blendReturnToRide = 0.55f;

        [Tooltip("Near and far clip planes applied to every virtual camera lens.")]
        public float nearClipPlane = 0.25f;
        public float farClipPlane = 1200f;

        private void OnValidate()
        {
            followDistance = Mathf.Max(1.5f, followDistance);
            posSmoothTimeH = Mathf.Max(0.02f, posSmoothTimeH);
            posSmoothTimeV = Mathf.Max(0.02f, posSmoothTimeV);
            lookSmoothTimeH = Mathf.Max(0.02f, lookSmoothTimeH);
            lookSmoothTimeV = Mathf.Max(0.02f, lookSmoothTimeV);
            waterSafetyMargin = Mathf.Max(0.15f, waterSafetyMargin);
            lookPathSampleMargin = Mathf.Max(0.1f, lookPathSampleMargin);
            safetyReleaseSpeed = Mathf.Max(1f, safetyReleaseSpeed);
            baseFovFollow = Mathf.Clamp(baseFovFollow, 35f, 95f);
            baseFovSide = Mathf.Clamp(baseFovSide, 35f, 95f);
            baseFovClose = Mathf.Clamp(baseFovClose, 35f, 95f);
            speedFovMaxSpeed = Mathf.Max(speedFovMinSpeed + 1f, speedFovMaxSpeed);
            fovSmoothTime = Mathf.Max(0.04f, fovSmoothTime);
            shakeDecayRate = Mathf.Max(0.4f, shakeDecayRate);
            nearClipPlane = Mathf.Clamp(nearClipPlane, 0.05f, 2f);
            farClipPlane = Mathf.Max(200f, farClipPlane);
        }
    }
}
