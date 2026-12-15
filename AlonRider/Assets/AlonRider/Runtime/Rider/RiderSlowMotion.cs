using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Big-air slow motion. Owns Time.timeScale while enabled: scale = pause ? 0 : slow, where slow eases to RiderConfig.slowMoScale
    /// at the top of a big air and back to 1 with a critically damped transition (ease in AND out).
    /// The transition runs on UNSCALED time, so its length does not depend on the scale it is changing.
    /// Time.fixedDeltaTime is left alone: the simulation still steps 1/90 s of simulated time per FixedUpdate (the fixed step just
    /// happens less often in real time), and RiderView interpolates with a scaled-time alpha, so the motion stays smooth.
    /// Game layers must pause through <see cref="Paused"/>, not by writing Time.timeScale.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RiderSlowMotion : MonoBehaviour
    {
        [SerializeField] private RiderController rider;
        [SerializeField] private bool paused;

        private float _slow = 1f;
        private float _velocity;

        public bool Paused { get { return paused; } set { paused = value; Apply(); } }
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
                target = rider.State.flipActive ? rider.Config.flipSlowMoScale : rider.Config.slowMoScale;
            float dtU = Mathf.Min(Time.unscaledDeltaTime, PhysicsTimingMaxDelta);
            float smooth = rider != null && rider.Config != null ? rider.Config.slowMoSmoothTime : 0.15f;
            _slow = Mathf.SmoothDamp(_slow, target, ref _velocity, Mathf.Max(0.01f, smooth), Mathf.Infinity, dtU);
            if (Mathf.Abs(_slow - target) < 0.002f) { _slow = target; _velocity = 0f; }
            Apply();
        }

        private const float PhysicsTimingMaxDelta = 0.05f;

        private void Apply()
        {
            Time.timeScale = paused ? 0f : Mathf.Max(0.05f, _slow);
        }
    }
}
