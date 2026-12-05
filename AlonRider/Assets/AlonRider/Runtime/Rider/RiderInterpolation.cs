using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Render-time interpolation between the two latest fixed steps.
    /// alpha = (time - fixedTime) / fixedDt is a ratio of two SCALED times, so it stays correct for any Time.timeScale
    /// (slow motion, easing in and out, pause): it never uses deltaTime, and it is the same alpha WaveManager uses for the water.
    /// </summary>
    public static class RiderInterpolation
    {
        /// <summary>Takes doubles (Time.timeAsDouble, Time.fixedTimeAsDouble): the float versions lose resolution in long sessions.</summary>
        public static float Alpha(double time, double fixedTime, float fixedDt)
        {
            if (fixedDt <= 0f) return 1f;
            double a = (time - fixedTime) / fixedDt;
            return a <= 0.0 ? 0f : (a >= 1.0 ? 1f : (float)a);
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }
    }

    /// <summary>
    /// Damped rotational spring (second order). Gives the board a little lag and, with damping below 1, a small overshoot.
    /// Sub-stepped, so it is stable at any frame rate.
    /// </summary>
    public struct AngularSpring
    {
        public Quaternion rotation;
        public Vector3 angularVelocity;   // rad/s, world space
        public bool initialised;

        public void Snap(Quaternion target)
        {
            rotation = target;
            angularVelocity = Vector3.zero;
            initialised = true;
        }

        /// <param name="frequencyHz">Natural frequency.</param>
        /// <param name="damping">Damping ratio: 1 = critical, 0.62 = about 9% overshoot.</param>
        public void Step(Quaternion target, float dt, float frequencyHz, float damping)
        {
            if (!initialised) { Snap(target); return; }
            if (dt <= 0f) return;

            float omega = 2f * Mathf.PI * Mathf.Max(0.01f, frequencyHz);
            float k = omega * omega;
            float c = 2f * damping * omega;

            const float maxSub = 1f / 120f;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / maxSub), 1, 12);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                Vector3 err = ShortestRotationVector(rotation, target);
                angularVelocity += (k * err - c * angularVelocity) * h;
                float mag = angularVelocity.magnitude;
                if (mag > 1e-6f)
                    rotation = Quaternion.AngleAxis(mag * h * Mathf.Rad2Deg, angularVelocity / mag) * rotation;
            }
            rotation = Quaternion.Normalize(rotation);
        }

        /// <summary>Rotation vector (axis * radians) that takes 'from' to 'to' the short way.</summary>
        public static Vector3 ShortestRotationVector(Quaternion from, Quaternion to)
        {
            Quaternion q = to * Quaternion.Inverse(from);
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            Vector3 v = new Vector3(q.x, q.y, q.z);
            float s = v.magnitude;
            if (s < 1e-6f) return v * 2f;                  // small angle: angle ~ 2 * sin(angle / 2)
            float angle = 2f * Mathf.Atan2(s, q.w);
            return v / s * angle;
        }
    }
}
