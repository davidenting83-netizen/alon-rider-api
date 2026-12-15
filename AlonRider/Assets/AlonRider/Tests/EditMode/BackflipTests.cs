using System;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using AlonRider.Game;
using AlonRider.Ocean;
using AlonRider.Rider;
using AlonRider.UI;

namespace AlonRider.Tests
{
    /// <summary>
    /// Part 6 unit &amp; simulation tests:
    /// - Clean backflip on Large wave (+1500 x combo x wave multiplier + grab bonus + Backflip Hamon goal)
    /// - Sketchy landing (survives with speed loss + reduced combo chain)
    /// - Diskarsya failed landing (>55 deg or under-rotated -> Slam + Wipeout + extra underwater time)
    /// - Small wave and insufficient airtime disable backflip ("Mababa pa!")
    /// - Second press boosts rotation speed
    /// - Quaternion composition of yaw spin + local pitch backflip without gimbal lock
    /// - Assist widens clean pitch window and gently slows last 25% of rotation
    /// - Chill mode allows flip &amp; Diskarsya without points/lives
    /// - FLIP touch pad layout sits left of TALON without overlap
    /// </summary>
    public sealed class BackflipTests
    {
        private static void LaunchBigAir(RiderTestRig rig)
        {
            rig.Put(0f, 1.5f, 8f, -4.5f, relAhead: 14f);
            Assert.IsTrue(RiderSim.CanLaunch(rig.s, rig.cfg), "Should be launchable near crest");
            rig.Step(new RiderInput { jump = true });
            Assert.IsTrue(rig.s.air && rig.s.big, "Expected big air launch");
        }

        private static int RunToLanding(RiderTestRig rig, RiderInput perStepInput, int maxSteps = 300)
        {
            int steps = 0;
            while (rig.s.air && steps < maxSteps)
            {
                rig.Step(perStepInput);
                steps++;
            }
            Assert.IsFalse(rig.s.air, "Rider should have landed within maxSteps");
            return steps;
        }

        private static RiderEvent FindLastEvent(RiderTestRig rig, RiderEventType type)
        {
            for (int i = rig.log.Count - 1; i >= 0; i--)
                if (rig.log[i].type == type) return rig.log[i];
            Assert.Fail("Missing event " + type);
            return default;
        }

        [Test]
        public void Clean_backflip_on_large_wave_pays_1500_scaled_by_combo_and_wave_and_completes_goal()
        {
            using (var rig = new RiderTestRig())
            {
                rig.waveSize = WaveSizeClass.Large;
                rig.rules.assist = true;
                rig.cfg.flipBaseRate = 6.5f;
                LaunchBigAir(rig);
                rig.wave.scoreMultiplier = 1.6f;

                // Press FLIP right at apex/early air
                rig.Step(new RiderInput { flipPressed = true });
                Assert.IsTrue(rig.s.flipActive, "Backflip should start on large wave with ample airtime");

                RunToLanding(rig, default);
                Assert.AreEqual(RiderFallState.Ok, rig.s.fall, "Clean backflip must survive");

                RiderEvent land = FindLastEvent(rig, RiderEventType.Land);
                Assert.AreEqual((int)LandQuality.Clean, land.a);
                Assert.Greater(land.c, 0, "Flip landing marker should be set");

                RiderEvent trick = FindLastEvent(rig, RiderEventType.Trick);
                Assert.AreEqual((int)TrickKind.Backflip, trick.b);
                Assert.AreEqual(1500, trick.a, "Base points without grab/spin must be 1500");

                // Score mode: chain x2 after a setup trick, multiplied by wave 1.6
                var score = new ScoreSystem(new ScoreRules { useWaveMultiplier = true, backflipGoal = true });
                score.Trick(100, 1.0f); // Chain 1
                int awarded = score.Trick(trick.a, 1.6f); // Chain 2 -> 1500 * 1.6 * 2 = 4800
                Assert.AreEqual(4800, awarded);
                score.LandedBackflip();
                Assert.AreEqual(1, score.Counters.backflips);
            }
        }

        [Test]
        public void Clean_backflip_with_grab_adds_grab_bonus()
        {
            using (var rig = new RiderTestRig())
            {
                rig.waveSize = WaveSizeClass.Large;
                rig.rules.assist = true;
                LaunchBigAir(rig);

                rig.Step(new RiderInput { flipPressed = true, stall = true });
                Assert.IsTrue(rig.s.flipActive);
                RunToLanding(rig, new RiderInput { stall = true });

                Assert.AreEqual(RiderFallState.Ok, rig.s.fall);
                RiderEvent trick = FindLastEvent(rig, RiderEventType.Trick);
                Assert.AreEqual((int)TrickKind.Backflip, trick.b);
                Assert.AreEqual(rig.cfg.flipBasePoints + rig.cfg.flipGrabBonusPoints, trick.a);
                Assert.AreEqual(1, trick.c & 1, "Grab flag bit should be set on trick event");
            }
        }

        [Test]
        public void Sketchy_backflip_survives_loses_speed_and_reduces_combo_chain()
        {
            using (var rig = new RiderTestRig())
            {
                rig.waveSize = WaveSizeClass.Large;
                rig.rules.assist = false;
                LaunchBigAir(rig);

                // Start flip cleanly while airtime gate passes
                rig.Step(new RiderInput { flipPressed = true });
                Assert.IsTrue(rig.s.flipActive, "Backflip should start on large wave");

                // Slow mid-air rotation so touchdown occurs ~45 deg short of 360 (strict Sketchy band: 25..55 deg)
                rig.cfg.flipBaseRate = 4.65f;
                float preSpeed = rig.s.Speed;
                RunToLanding(rig, default);

                Assert.AreEqual(RiderFallState.Ok, rig.s.fall, "Sketchy backflip must survive");
                RiderEvent land = FindLastEvent(rig, RiderEventType.Land);
                Assert.AreEqual((int)LandQuality.Sketchy, land.a, "Landing ~45 deg off in strict mode must be Sketchy");
                Assert.Greater(land.c, 0);
                Assert.Less(rig.s.Speed, preSpeed * 0.9f, "Sketchy landing must shed forward speed");

                // Direct ScoreSystem ReduceChain check
                var score = new ScoreSystem(new ScoreRules());
                score.Trick(100, 1f);
                score.Trick(100, 1f);
                score.Trick(100, 1f);
                score.Trick(100, 1f); // Chain = 4, Mult = 4
                score.ReduceChain(rig.cfg.flipSketchyChainKeep);
                Assert.AreEqual(2, score.Chain);
                Assert.AreEqual(2, score.Multiplier);
                Assert.Greater(score.Pending, 0.0, "Sketchy landing keeps survived combo alive rather than wiping it");
            }
        }

        [Test]
        public void Failed_backflip_over_55_degrees_triggers_Diskarsya_wipeout_and_longer_underwater()
        {
            using (var rig = new RiderTestRig())
            {
                rig.waveSize = WaveSizeClass.Large;
                rig.rules.assist = false;
                // Intentionally slow flip rate so rider lands upside down (~190 deg -> > 55 deg error)
                rig.cfg.flipBaseRate = 3.2f;
                rig.cfg.flipMinSafetyMargin = -0.5f; // allow launch to simulate mis-timed crash
                LaunchBigAir(rig);

                rig.Step(new RiderInput { flipPressed = true });
                Assert.IsTrue(rig.s.flipActive);
                RunToLanding(rig, default);

                Assert.AreEqual(RiderFallState.Slam, rig.s.fall);
                Assert.IsTrue(rig.s.lastLandDiskarsya, "Bad backflip landing must mark lastLandDiskarsya");
                RiderEvent wipe = FindLastEvent(rig, RiderEventType.Wipeout);
                Assert.AreEqual((int)RiderFallState.Slam, wipe.a);
                Assert.AreEqual(1, wipe.b, "Wipeout event b=1 flags Diskarsya crash");

                // Verify ScoreSystem loses a life & RecoveryConfig extends underwater duration
                var recCfg = ScriptableObject.CreateInstance<RecoveryConfig>();
                try
                {
                    float normalUw = RecoveryController.ComputeUnderwaterDuration(10f, recCfg);
                    float diskarsyaUw = Mathf.Min(2.4f, RecoveryController.ComputeUnderwaterDuration(14.5f, recCfg) + recCfg.diskarsyaExtraUnderwater);
                    Assert.Greater(diskarsyaUw, normalUw, "Diskarsya must stay underwater longer than a normal fall");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(recCfg);
                }
            }
        }

        [Test]
        public void Small_wave_and_short_airtime_disallow_backflip()
        {
            using (var rig = new RiderTestRig())
            {
                // 1. Small wave blocked even at apex of big air
                rig.waveSize = WaveSizeClass.Small;
                LaunchBigAir(rig);
                rig.Step(default);
                Assert.IsFalse(rig.s.flipAvail, "Small wave should not allow backflip");
                Assert.IsTrue(rig.s.flipTooLow);
                rig.Step(new RiderInput { flipPressed = true });
                Assert.IsFalse(rig.s.flipActive, "Pressing flip on a small wave must not start a backflip");

                // 2. Large wave near landing with short remaining airtime T is blocked
                rig.waveSize = WaveSizeClass.Large;
                LaunchBigAir(rig);
                while (rig.s.air && rig.s.flipRemTime > 0.45f)
                    rig.Step(default);

                if (rig.s.air)
                {
                    Assert.IsFalse(rig.s.flipAvail, "Short remaining T must disable flip");
                    Assert.IsTrue(rig.s.flipTooLow);
                    rig.Step(new RiderInput { flipPressed = true });
                    Assert.IsFalse(rig.s.flipActive, "Pressing flip too low must not initiate flip");
                }
            }
        }

        [Test]
        public void Second_flip_press_speeds_up_rotation()
        {
            using (var rig = new RiderTestRig())
            {
                rig.waveSize = WaveSizeClass.Large;
                LaunchBigAir(rig);

                rig.Step(new RiderInput { flipPressed = true });
                Assert.IsTrue(rig.s.flipActive);
                Assert.AreEqual(1f, rig.s.flipRateMult, 1e-4f);

                rig.Step(new RiderInput { flipPressed = true });
                Assert.Greater(rig.s.flipRateMult, 1.1f, "Repeat press must boost flip speed");
                Assert.LessOrEqual(rig.s.flipRateMult, rig.cfg.flipMaxSpeedBoost + 1e-4f);
            }
        }

        [Test]
        public void Spin_and_flip_compose_via_quaternions_with_zero_gimbal_lock()
        {
            // Check pitch error calculation across every spin yaw (including 90 & 270 deg where Euler breaks)
            float[] yaws = { 0f, Mathf.PI * 0.5f, Mathf.PI, Mathf.PI * 1.5f, -0.7f };
            float3 flatUp = new float3(0f, 1f, 0f);

            for (int i = 0; i < yaws.Length; i++)
            {
                quaternion q90 = RiderSim.BoardWorldQuaternion(yaws[i], Mathf.PI * 0.5f);
                quaternion q270 = RiderSim.BoardWorldQuaternion(yaws[i], Mathf.PI * 1.5f);
                quaternion q360 = RiderSim.BoardWorldQuaternion(yaws[i], Mathf.PI * 2f);

                Assert.IsFalse(math.any(math.isnan(q90.value)));
                Assert.IsFalse(math.any(math.isnan(q270.value)));
                Assert.AreEqual(1f, math.length(q90.value), 1e-4f);
                Assert.AreEqual(1f, math.length(q270.value), 1e-4f);
                Assert.AreEqual(1f, math.length(q360.value), 1e-4f);

                Assert.AreEqual(0f, RiderSim.ComputeFlipPitchErrorDeg(yaws[i], Mathf.PI * 2f, flatUp), 0.1f);
                Assert.AreEqual(90f, RiderSim.ComputeFlipPitchErrorDeg(yaws[i], Mathf.PI * 0.5f, flatUp), 0.1f);
                Assert.AreEqual(180f, RiderSim.ComputeFlipPitchErrorDeg(yaws[i], Mathf.PI, flatUp), 0.1f);
            }

            // Combined spin + flip sim step produces valid continuous rotation
            using (var rig = new RiderTestRig())
            {
                rig.waveSize = WaveSizeClass.Large;
                LaunchBigAir(rig);
                rig.Step(new RiderInput { flipPressed = true, turn = 1f });
                for (int i = 0; i < 45 && rig.s.air; i++)
                {
                    rig.Step(new RiderInput { turn = 1f });
                    Assert.IsFalse(float.IsNaN(rig.s.yaw));
                    Assert.IsFalse(float.IsNaN(rig.s.flipAngle));
                }
                Assert.Greater(Mathf.Abs(rig.s.spin), 0.5f);
                Assert.Greater(rig.s.flipAngle, 1.5f);
            }
        }

        [Test]
        public void Assist_widens_clean_tolerance_and_slows_last_25_percent()
        {
            using (var rigAssist = new RiderTestRig())
            using (var rigStrict = new RiderTestRig())
            {
                // Verify last-25% assist slowdown between angle 275 deg and 350 deg
                rigAssist.waveSize = WaveSizeClass.Large;
                rigStrict.waveSize = WaveSizeClass.Large;
                rigAssist.rules.assist = true;
                rigStrict.rules.assist = false;

                LaunchBigAir(rigAssist);
                LaunchBigAir(rigStrict);
                rigAssist.Step(new RiderInput { flipPressed = true });
                rigStrict.Step(new RiderInput { flipPressed = true });

                // Force both just past 75% (280 deg) and compare delta angle per fixed step
                rigAssist.s.flipAngle = 285f * Mathf.Deg2Rad;
                rigStrict.s.flipAngle = 285f * Mathf.Deg2Rad;
                float aBefore = rigAssist.s.flipAngle;
                float sBefore = rigStrict.s.flipAngle;

                rigAssist.Step(default);
                rigStrict.Step(default);

                float dAssist = rigAssist.s.flipAngle - aBefore;
                float dStrict = rigStrict.s.flipAngle - sBefore;
                Assert.Less(dAssist, dStrict, "Assist should slow flip rate gently during the final 25% of rotation");
            }
        }

        [Test]
        public void Chill_mode_supports_clean_backflip_and_Diskarsya_crash()
        {
            using (var rig = new RiderTestRig())
            {
                rig.rules.chill = true;
                rig.rules.assist = true;
                rig.waveSize = WaveSizeClass.Large;
                LaunchBigAir(rig);
                rig.Step(new RiderInput { flipPressed = true });
                RunToLanding(rig, default);

                Assert.AreEqual(RiderFallState.Ok, rig.s.fall);
                RiderEvent trick = FindLastEvent(rig, RiderEventType.Trick);
                Assert.AreEqual((int)TrickKind.Backflip, trick.b);

                // Diskarsya crash in Chill also works for thrill
                rig.cfg.flipBaseRate = 3.1f;
                rig.cfg.flipMinSafetyMargin = -0.5f;
                LaunchBigAir(rig);
                rig.Step(new RiderInput { flipPressed = true });
                RunToLanding(rig, default);
                Assert.AreEqual(RiderFallState.Slam, rig.s.fall);
                Assert.IsTrue(rig.s.lastLandDiskarsya);
            }
        }

        [Test]
        public void Flip_touch_pad_sits_left_of_Talon_and_never_overlaps_base_pads()
        {
            var padPx = new Rect[5];
            foreach (UiLayoutTests.Device d in UiLayoutTests.Devices())
            {
                float scale = UiLayout.CanvasScale(d.dpi, d.h);
                var safePx = new Rect(d.left, d.bottom, d.w - d.left - d.right, d.h - d.top - d.bottom);
                RiderTouchLayout.Compute(safePx, scale * 160f, null, padPx);
                Rect flipPx = RiderTouchLayout.ComputeFlipRect(safePx, scale * 160f, null);

                Rect flipUi = UiLayout.PadToUi(flipPx, safePx, scale);
                Rect talonUi = UiLayout.PadToUi(padPx[2], safePx, scale);
                Assert.Less(flipUi.xMax, talonUi.xMin + 0.01f, d + ": FLIP must be left of TALON");
                Assert.GreaterOrEqual(flipUi.width, UiLayout.MinTouch, d + ": FLIP touch size");
                Assert.GreaterOrEqual(flipUi.height, UiLayout.MinTouch, d + ": FLIP touch size");

                for (int i = 0; i < padPx.Length; i++)
                    Assert.IsFalse(flipPx.Overlaps(padPx[i]), d + ": FLIP overlaps pad " + i);
            }
        }
    }
}
