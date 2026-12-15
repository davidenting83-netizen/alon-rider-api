using UnityEngine;
using AlonRider.Core;

namespace AlonRider.Rider
{
    /// <summary>Pure critically-damped slow-motion transition helper (testable across 60/90/120 Hz).</summary>
    public static class RiderSlowMotionMath
    {
        public static float StepSlowScale(float current, float target, ref float velocity, float smoothTime, float dtUnscaled)
        {
            if (dtUnscaled <= 1e-6f) return current;
            float smooth = Mathf.Max(0.01f, smoothTime);
            float next = Mathf.SmoothDamp(current, target, ref velocity, smooth, Mathf.Infinity, dtUnscaled);
            if (Mathf.Abs(next - target) < 0.002f)
            {
                next = target;
                velocity = 0f;
            }
            return Mathf.Clamp(next, 0.05f, 1f);
        }
    }

    /// <summary>
    /// Big-air &amp; flip slow motion. Owns Time.timeScale while enabled: scale = pause ? 0 : slow, where slow eases to
    /// RiderConfig.slowMoScale / flipSlowMoScale at big air apex and back to 1 with critically damped ease in/out.
    /// Runs on UNSCALED time clamped by PhysicsTiming.MaxFrameDelta so transitions never hitch at 60/90/120Hz.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RiderSlowMotion : MonoBehaviour
    {
        [SerializeField] private RiderController rider;
        [SerializeField] private bool paused;

        private float _slow = 1f;
        private float _velocity;
        private bool _reduceMotion;

        public bool Paused { get { return paused; } set { paused = value; Apply(); } }
        public bool ReduceMotion { get { return _reduceMotion; } set { _reduceMotion = value; } }
        /// <summary>Current slow-motion factor (1 = normal), ignoring pause.</summary>
        public float Slow { get { return _slow; } }

        private void Awake()
        {
            if (rider == null) rider = RiderFind.First<RiderController>();
        }

        private void OnDisable()
        {
            _slow = 1f; _velocity = 0f;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            float target = 1f;
            if (rider != null && rider.IsReady && !paused && rider.WantsSlowMotion)
            {
                target = rider.State.flipActive ? rider.Config.flipSlowMoScale : rider.Config.slowMoScale;
                if (_reduceMotion) target = Mathf.Lerp(target, 1f, 0.45f);
            }

            float dtU = Mathf.Min(Time.unscaledDeltaTime, PhysicsTiming.MaxFrameDelta);
            float smooth = rider != null && rider.Config != null ? rider.Config.slowMoSmoothTime : 0.15f;
            if (_reduceMotion) smooth *= 1.35f;

            _slow = RiderSlowMotionMath.StepSlowScale(_slow, target, ref _velocity, smooth, dtU);
            Apply();
        }

        private void Apply()
        {
            Time.timeScale = paused ? 0f : Mathf.Max(0.05f, _slow);
        }
    }
}
