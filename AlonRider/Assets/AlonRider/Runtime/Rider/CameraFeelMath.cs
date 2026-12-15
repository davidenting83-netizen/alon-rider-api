using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Pure, frame-rate independent camera feel math (no scene/Cinemachine dependencies so EditMode tests
    /// can verify 60/90/120 Hz convergence, wave-carry compensation, bottom-turn dip, portrait adaptation,
    /// OceanSurface anti-clip clamping, speed FOV, shake trauma, and Reduce Motion filtering).
    /// </summary>
    public static class CameraFeelMath
    {
        /// <summary>0 in landscape; ramps smoothly toward 1 on narrow portrait screens.</summary>
        public static float ComputePortraitFactor(float aspect, float threshold = 1.05f)
        {
            if (aspect <= 0.01f) return 0f;
            return Mathf.Clamp01((threshold - aspect) / 0.55f);
        }

        /// <summary>Horizontal velocity-based look-ahead vector in world XZ, clamped to maxOffset.</summary>
        public static Vector3 ComputeVelocityLookAhead(Vector3 worldVel, float gain, float maxOffset)
        {
            Vector3 horiz = new Vector3(worldVel.x, 0f, worldVel.z) * Mathf.Max(0f, gain);
            float mag = horiz.magnitude;
            if (mag > maxOffset && mag > 1e-5f)
                horiz *= maxOffset / mag;
            return horiz;
        }

        /// <summary>Extra camera compensation along wave travel (+Z) proportional to wave carry velocity.</summary>
        public static Vector3 ComputeWaveCarryCompensation(float carry, float waveSpeed, float compensationTime)
        {
            float carryVelZ = Mathf.Max(0f, carry) * Mathf.Max(0f, waveSpeed);
            return new Vector3(0f, 0f, carryVelZ * Mathf.Max(0f, compensationTime));
        }

        /// <summary>Lowers camera height smoothly during fast bottom turns; fades out while airborne.</summary>
        public static float ComputeBottomTurnDip(
            float absLean,
            float speed,
            bool airborne,
            float minLean,
            float minSpeed,
            float maxDip)
        {
            if (airborne || maxDip <= 0f) return 0f;
            float leanT = Mathf.Clamp01((absLean - minLean) / Mathf.Max(0.05f, 1f - minLean));
            float speedT = Mathf.Clamp01((speed - minSpeed) / 7f);
            float s = leanT * leanT * (3f - 2f * leanT) * speedT;
            return s * maxDip;
        }

        /// <summary>
        /// Critically damped spring with SEPARATE horizontal (XZ) and vertical (Y) response times.
        /// Frame-rate independent across 60/90/120 Hz; safe when dt == 0 (paused).
        /// </summary>
        public static Vector3 DampPositionSeparateAxes(
            Vector3 current,
            Vector3 target,
            ref Vector3 velocity,
            float smoothTimeH,
            float smoothTimeV,
            float dt)
        {
            if (dt <= 1e-6f) return current;
            float sh = Mathf.Max(0.005f, smoothTimeH);
            float sv = Mathf.Max(0.005f, smoothTimeV);
            float vx = velocity.x;
            float vy = velocity.y;
            float vz = velocity.z;

            float x = Mathf.SmoothDamp(current.x, target.x, ref vx, sh, Mathf.Infinity, dt);
            float y = Mathf.SmoothDamp(current.y, target.y, ref vy, sv, Mathf.Infinity, dt);
            float z = Mathf.SmoothDamp(current.z, target.z, ref vz, sh, Mathf.Infinity, dt);

            velocity = new Vector3(vx, vy, vz);
            return new Vector3(x, y, z);
        }

        /// <summary>
        /// Prevents camera from clipping through waves or dipping underwater unintentionally, with smoothed floor
        /// release so small surface ripples never cause vertical flicker.
        /// </summary>
        public static void ClampAboveWater(
            ref Vector3 camPos,
            float waterAtCam,
            float waterAtMid,
            float safetyMargin,
            float midMargin,
            ref float smoothedFloorY,
            bool floorInit,
            float releaseSpeed,
            float dt,
            bool allowSubmerged)
        {
            if (allowSubmerged)
            {
                smoothedFloorY = camPos.y - 5f;
                return;
            }

            float requiredY = Mathf.Max(waterAtCam + safetyMargin, waterAtMid + midMargin);
            if (!floorInit || requiredY > smoothedFloorY)
            {
                smoothedFloorY = requiredY;
            }
            else if (dt > 0f)
            {
                smoothedFloorY = Mathf.MoveTowards(smoothedFloorY, requiredY, Mathf.Max(0.5f, releaseSpeed) * dt);
            }

            if (camPos.y < smoothedFloorY)
                camPos.y = smoothedFloorY;
        }

        /// <summary>Speed-based + big-air dynamic FOV, muted cleanly when Reduce Motion is enabled.</summary>
        public static float ComputeTargetFov(
            float baseFov,
            float speed,
            float minSpeed,
            float maxSpeed,
            float speedGain,
            float portraitFovAdd,
            bool isBigAir,
            float airFovBoost,
            bool reduceMotion)
        {
            float fov = baseFov + portraitFovAdd;
            if (reduceMotion) return fov;

            float t = Mathf.Clamp01((speed - minSpeed) / Mathf.Max(0.5f, maxSpeed - minSpeed));
            float smooth = t * t * (3f - 2f * t);
            fov += smooth * speedGain;
            if (isBigAir) fov += airFovBoost;
            return Mathf.Clamp(fov, 35f, 95f);
        }

        /// <summary>Deterministic frame-rate independent rotational + positional camera shake from trauma [0..1].</summary>
        public static void EvaluateShakeOffset(
            float trauma,
            float unscaledTime,
            float frequency,
            float maxAngleDeg,
            float maxPosOffset,
            bool reduceMotion,
            out Quaternion rotOffset,
            out Vector3 localPosOffset)
        {
            if (reduceMotion || trauma <= 1e-4f)
            {
                rotOffset = Quaternion.identity;
                localPosOffset = Vector3.zero;
                return;
            }

            float t = Mathf.Clamp01(trauma);
            float sq = t * t;
            float w = unscaledTime * Mathf.Max(1f, frequency);

            float pitch = (Mathf.Sin(w * 1.00f) * 0.65f + Mathf.Cos(w * 1.73f + 0.7f) * 0.35f) * sq * maxAngleDeg;
            float yaw = (Mathf.Cos(w * 1.19f + 1.3f) * 0.65f + Mathf.Sin(w * 2.11f) * 0.35f) * sq * maxAngleDeg;
            float roll = (Mathf.Sin(w * 0.87f + 2.1f) * 0.60f + Mathf.Cos(w * 1.61f) * 0.40f) * sq * maxAngleDeg * 0.75f;

            float px = Mathf.Sin(w * 1.37f + 0.4f) * sq * maxPosOffset;
            float py = Mathf.Cos(w * 1.91f + 1.9f) * sq * maxPosOffset;

            rotOffset = Quaternion.Euler(pitch, yaw, roll);
            localPosOffset = new Vector3(px, py, 0f);
        }
    }
}
