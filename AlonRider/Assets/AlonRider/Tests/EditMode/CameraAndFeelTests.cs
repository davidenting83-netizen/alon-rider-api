using NUnit.Framework;
using UnityEngine;
using AlonRider.Game;
using AlonRider.Rider;

namespace AlonRider.Tests
{
    /// <summary>
    /// Part 7 EditMode tests verifying frame-rate independence (60/90/120 Hz), wave-carry compensation,
    /// bottom-turn dip, portrait-aspect adjustments, OceanSurface anti-clip clamping, speed FOV, shake trauma,
    /// Reduce Motion accessibility filtering, slow-motion ease-in/out, drag curves, and save round-trips.
    /// </summary>
    public sealed class CameraAndFeelTests
    {
        [Test]
        public void Follow_springs_converge_equivalently_at_60_90_120Hz_and_use_separate_H_V_response()
        {
            Vector3 start = Vector3.zero;
            Vector3 target = new Vector3(10f, 4f, 15f);
            float duration = 0.35f;

            Vector3 p60 = StepSpring(start, target, 0.24f, 0.36f, 60, duration);
            Vector3 p90 = StepSpring(start, target, 0.24f, 0.36f, 90, duration);
            Vector3 p120 = StepSpring(start, target, 0.24f, 0.36f, 120, duration);

            // Frame-rate independence across 60/90/120Hz
            Assert.AreEqual(p90.x, p60.x, 0.12f, "60Hz vs 90Hz horizontal spring must track closely");
            Assert.AreEqual(p90.x, p120.x, 0.08f, "120Hz vs 90Hz horizontal spring must track closely");
            Assert.AreEqual(p90.y, p60.y, 0.08f, "60Hz vs 90Hz vertical spring must track closely");
            Assert.AreEqual(p90.z, p120.z, 0.12f, "120Hz vs 90Hz Z spring must track closely");

            // Separate horizontal (faster) vs vertical (looser) fraction toward target
            float fracH = p90.x / target.x;
            float fracV = p90.y / target.y;
            Assert.Greater(fracH, fracV + 0.05f, "Horizontal spring must lead looser vertical spring");

            // Zero dt (paused) leaves position unchanged and produces zero NaN
            Vector3 v = new Vector3(1f, 2f, 3f);
            Vector3 paused = CameraFeelMath.DampPositionSeparateAxes(p90, target, ref v, 0.24f, 0.36f, 0f);
            Assert.AreEqual(p90, paused);
        }

        private static Vector3 StepSpring(Vector3 start, Vector3 target, float sh, float sv, int hz, float duration)
        {
            Vector3 p = start, v = Vector3.zero;
            float dt = 1f / hz;
            int steps = Mathf.RoundToInt(duration * hz);
            for (int i = 0; i < steps; i++)
                p = CameraFeelMath.DampPositionSeparateAxes(p, target, ref v, sh, sv, dt);
            return p;
        }

        [Test]
        public void Lookahead_bottom_turn_dip_and_wave_carry_compensation_scale_cleanly()
        {
            // Look-ahead clamps smoothly at maxOffset
            Vector3 lookSlow = CameraFeelMath.ComputeVelocityLookAhead(new Vector3(4f, 2f, 3f), 0.15f, 2.5f);
            Assert.AreEqual(0f, lookSlow.y);
            Assert.AreEqual(0.6f, lookSlow.x, 1e-4f);

            Vector3 lookFast = CameraFeelMath.ComputeVelocityLookAhead(new Vector3(30f, 0f, 30f), 0.2f, 2.5f);
            Assert.AreEqual(2.5f, lookFast.magnitude, 1e-4f);

            // Wave carry compensation feeds forward carry * waveSpeed along +Z
            Vector3 carryFull = CameraFeelMath.ComputeWaveCarryCompensation(1f, 8f, 0.16f);
            Vector3 carryZero = CameraFeelMath.ComputeWaveCarryCompensation(0f, 8f, 0.16f);
            Assert.AreEqual(1.28f, carryFull.z, 1e-4f);
            Assert.AreEqual(0f, carryZero.z, 1e-4f);

            // Bottom-turn dip engages on fast hard turns, 0 while airborne or light lean
            float hardTurnDip = CameraFeelMath.ComputeBottomTurnDip(0.95f, 12f, false, 0.35f, 6f, 0.58f);
            float softTurnDip = CameraFeelMath.ComputeBottomTurnDip(0.20f, 12f, false, 0.35f, 6f, 0.58f);
            float airDip = CameraFeelMath.ComputeBottomTurnDip(0.95f, 12f, true, 0.35f, 6f, 0.58f);
            Assert.Greater(hardTurnDip, 0.4f);
            Assert.AreEqual(0f, softTurnDip);
            Assert.AreEqual(0f, airDip);
        }

        [Test]
        public void Portrait_aspect_pulls_camera_back_and_widens_fov()
        {
            float landscape = CameraFeelMath.ComputePortraitFactor(16f / 9f);
            float square = CameraFeelMath.ComputePortraitFactor(1.0f);
            float phonePortrait = CameraFeelMath.ComputePortraitFactor(9f / 16f);

            Assert.AreEqual(0f, landscape, 1e-5f);
            Assert.Greater(square, 0f);
            Assert.Greater(phonePortrait, 0.8f);
            Assert.LessOrEqual(phonePortrait, 1f);
        }

        [Test]
        public void Water_safety_clamp_prevents_wave_clipping_and_avoids_flicker()
        {
            float floorY = 0f;
            Vector3 camPos = new Vector3(0f, 1.0f, 0f);

            // Steep crest rises under camera and sightline midpoint
            CameraFeelMath.ClampAboveWater(ref camPos, 2.2f, 2.5f, 0.52f, 0.35f, ref floorY, false, 8.5f, 1f / 90f, false);
            Assert.GreaterOrEqual(camPos.y, 2.5f + 0.35f - 1e-4f, "Camera must snap up immediately above crest midpoint");
            Assert.GreaterOrEqual(camPos.y, 2.2f + 0.52f - 1e-4f, "Camera must stay above local water + safetyMargin");

            // Water drops suddenly: floor lowers gradually (no instant snap flicker)
            float highFloor = floorY;
            Vector3 lowTarget = new Vector3(0f, 0.8f, 0f);
            CameraFeelMath.ClampAboveWater(ref lowTarget, 0f, 0f, 0.52f, 0.35f, ref floorY, true, 8.5f, 1f / 90f, false);
            Assert.Greater(floorY, 2.0f, "Floor must release gradually instead of dropping instantly");
            Assert.Less(floorY, highFloor);

            // Intentional underwater phase permits submergence
            Vector3 subPos = new Vector3(0f, -0.6f, 0f);
            CameraFeelMath.ClampAboveWater(ref subPos, 1.5f, 1.5f, 0.52f, 0.35f, ref floorY, true, 8.5f, 1f / 90f, true);
            Assert.AreEqual(-0.6f, subPos.y, 1e-5f);
        }

        [Test]
        public void Speed_fov_and_shake_respect_reduce_motion_toggle()
        {
            float fovSlow = CameraFeelMath.ComputeTargetFov(58f, 4f, 5f, 19f, 11f, 0f, false, 3.5f, false);
            float fovFast = CameraFeelMath.ComputeTargetFov(58f, 19f, 5f, 19f, 11f, 0f, true, 3.5f, false);
            float fovReduced = CameraFeelMath.ComputeTargetFov(58f, 19f, 5f, 19f, 11f, 0f, true, 3.5f, true);

            Assert.AreEqual(58f, fovSlow, 1e-4f);
            Assert.Greater(fovFast, 70f);
            Assert.AreEqual(58f, fovReduced, 1e-4f, "Reduce Motion must freeze dynamic speed/air FOV expansion");

            Quaternion rActive, rReduced;
            Vector3 pActive, pReduced;
            CameraFeelMath.EvaluateShakeOffset(0.8f, 1.23f, 26f, 2.1f, 0.14f, false, out rActive, out pActive);
            CameraFeelMath.EvaluateShakeOffset(0.8f, 1.23f, 26f, 2.1f, 0.14f, true, out rReduced, out pReduced);

            Assert.Greater(Quaternion.Angle(Quaternion.identity, rActive), 0.1f);
            Assert.Greater(pActive.magnitude, 0.005f);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, rReduced), 1e-5f, "Reduce Motion must zero shake rotation");
            Assert.AreEqual(Vector3.zero, pReduced, "Reduce Motion must zero shake position");
        }

        [Test]
        public void SlowMotion_eases_smoothly_across_60_90_120hz_without_overshoot()
        {
            float s60 = StepSlow(1f, 0.48f, 0.15f, 60, 0.25f);
            float s90 = StepSlow(1f, 0.48f, 0.15f, 90, 0.25f);
            float s120 = StepSlow(1f, 0.48f, 0.15f, 120, 0.25f);

            Assert.GreaterOrEqual(s90, 0.48f);
            Assert.LessOrEqual(s90, 0.72f);
            Assert.AreEqual(s90, s60, 0.02f);
            Assert.AreEqual(s90, s120, 0.02f);
        }

        private static float StepSlow(float cur, float target, float smooth, int hz, float duration)
        {
            float v = 0f;
            float dt = 1f / hz;
            int steps = Mathf.RoundToInt(duration * hz);
            for (int i = 0; i < steps; i++)
            {
                cur = RiderSlowMotionMath.StepSlowScale(cur, target, ref v, smooth, dt);
                Assert.GreaterOrEqual(cur, target - 1e-4f, "Slow motion ease-in should not overshoot");
            }
            return cur;
        }

        [Test]
        public void Input_feel_tuning_shapes_drag_curve_and_preserves_full_lock()
        {
            var cfg = ScriptableObject.CreateInstance<RiderConfig>();
            try
            {
                cfg.ApplyPart7InputFeelTuning();
                float linearMid = RiderInputMath.DragToAxis(0.5f, 1f, 0f, 1f, null);
                float curvedMid = RiderInputMath.DragToAxis(0.5f, 1f, 0f, 1f, cfg.dragCurve);
                float curvedFull = RiderInputMath.DragToAxis(1.0f, 1f, 0f, 1f, cfg.dragCurve);

                Assert.Less(curvedMid, linearMid, "Progressive Part 7 curve softens center micro-steering");
                Assert.AreEqual(1f, curvedFull, 1e-4f, "Full drag still reaches full carve lock");
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void SaveData_round_trips_reduceMotion_and_legacy_json_defaults_false()
        {
            var d = new SaveData();
            d.settings.reduceMotion = true;
            string json = SaveCodec.Encode(d);
            DecodeStatus st;
            SaveData decoded = SaveCodec.Decode(json, out st);
            Assert.AreEqual(DecodeStatus.Ok, st);
            Assert.IsTrue(decoded.settings.reduceMotion);

            string legacy = "{\"magic\":\"ALONRIDER\",\"version\":1,\"settings\":{\"camera\":1,\"assist\":true,\"sensitivity\":1.0,\"haptics\":true}}";
            SaveData legacyDecoded = SaveCodec.Decode(legacy, out st);
            Assert.AreEqual(DecodeStatus.Ok, st);
            Assert.IsFalse(legacyDecoded.settings.reduceMotion);
        }
    }
}
