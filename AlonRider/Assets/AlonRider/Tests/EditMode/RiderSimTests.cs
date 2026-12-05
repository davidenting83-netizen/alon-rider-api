using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using AlonRider.Ocean;
using AlonRider.Rider;

namespace AlonRider.Tests
{
    public sealed class RiderSimTests
    {
        private RiderTestRig _r;

        [SetUp] public void SetUp() { _r = new RiderTestRig(); }
        [TearDown] public void TearDown() { _r.Dispose(); }

        private static RiderInput Jump() { var i = new RiderInput(); i.jumpPressed = true; return i; }

        // ------------------------------------------------------------ launch conditions
        [Test]
        public void CanLaunch_FollowsThePrototypeTruthTable()
        {
            var c = _r.cfg;
            RiderState s = default;
            s.air = false; s.d = 2f; s.w = -3f; s.u = 7f; s.broken = 0f;
            Assert.IsTrue(RiderSim.CanLaunch(s, c), "base case");
            var t = s; t.air = true; Assert.IsFalse(RiderSim.CanLaunch(t, c), "already airborne");
            t = s; t.d = 3.0f; Assert.IsFalse(RiderSim.CanLaunch(t, c), "d too large");
            t = s; t.d = -2.5f; Assert.IsFalse(RiderSim.CanLaunch(t, c), "d too small");
            t = s; t.w = -1.0f; Assert.IsFalse(RiderSim.CanLaunch(t, c), "not heading up the face");
            t = s; t.u = 3f; Assert.IsFalse(RiderSim.CanLaunch(t, c), "too slow");
            t = s; t.broken = 0.35f; Assert.IsFalse(RiderSim.CanLaunch(t, c), "too much foam");
        }

        [Test]
        public void Jump_InsideTheZone_TakesOffBigImmediately()
        {
            _r.Put(0f, 2.0f, 7f, -3f);
            _r.Step(Jump());
            Assert.IsTrue(_r.s.air && _r.s.big);
            Assert.IsTrue(_r.Has(RiderEventType.Takeoff));
        }

        [Test]
        public void JumpBuffer_PressJustBeforeTheZone_StillLaunchesBig()
        {
            _r.Put(0f, 3.2f, 7f, -3f);     // not launchable yet (needs d < 3.0), but the rider is climbing
            _r.Step(Jump());
            int n = 0;
            while (!_r.s.air && n < 30) { _r.Step(); n++; }
            Assert.IsTrue(_r.s.air && _r.s.big, "should have launched big");
            Assert.Less((n + 1) * RiderTestRig.Dt, _r.cfg.jumpBuffer, "inside the 0.18 s buffer");
        }

        [Test]
        public void Jump_OutsideTheZone_BecomesASmallHopWhenTheBufferExpires()
        {
            _r.Put(0f, 6.0f, 8f, 2f);
            _r.Step(Jump());
            int n = 1;
            while (!_r.s.air && n < 40) { _r.Step(); n++; }
            Assert.IsTrue(_r.s.air && !_r.s.big);
            Assert.AreEqual(_r.cfg.jumpBuffer, n * RiderTestRig.Dt, 0.03f);
            Assert.AreEqual(_r.cfg.smallHopVy, _r.s.vy, 0.01f);
        }

        [Test]
        public void Coyote_LatePressStillGivesBigAir_AndZeroIsThePrototype()
        {
            _r.Put(0f, 4.5f, 7f, -3f);
            _r.s.sinceLaunchable = 0.05f;               // the launch zone lapsed 0.05 s ago
            _r.Step(Jump());
            int n = 0;
            while (!_r.s.air && n < 40) { _r.Step(); n++; }
            Assert.IsTrue(_r.s.air && _r.s.big, "within the coyote window");

            using (var p = new RiderTestRig())
            {
                p.cfg.coyoteTime = 0f;
                p.Put(0f, 4.5f, 7f, -3f);
                p.s.sinceLaunchable = 0.05f;
                p.Step(Jump());
                n = 0;
                while (!p.s.air && n < 40) { p.Step(); n++; }
                Assert.IsTrue(p.s.air && !p.s.big, "coyote 0 = prototype: small hop");
            }
        }

        // ------------------------------------------------------------ landing
        private RiderTestRig Land(float yawError)
        {
            var r = new RiderTestRig();
            r.Put(0f, 2.5f, 8f, 1f);
            float3 n;
            float surf = OceanSurface.GetSurface(r.frame, 0f, r.s.z, out n);
            r.s.air = true; r.s.big = true; r.s.airT = 1.0f; r.s.vy = -4f; r.s.y = surf;
            r.s.yaw = Mathf.Atan2(r.s.u, r.s.w) + yawError;
            r.Step();
            return r;
        }

        [Test]
        public void Land_YawErrorThresholds_CleanSketchySlam()
        {
            using (var r = Land(0.5f))
            {
                Assert.IsTrue(r.log.Exists(e => e.type == RiderEventType.Land && (LandQuality)e.a == LandQuality.Clean));
                Assert.AreEqual(RiderFallState.Ok, r.s.fall);
                Assert.IsTrue(r.log.Exists(e => e.type == RiderEventType.Trick && e.text.EndsWith("Air")), "clean big landing scores an Air trick");
            }
            using (var r = Land(1.1f))
            {
                Assert.IsTrue(r.log.Exists(e => e.type == RiderEventType.Land && (LandQuality)e.a == LandQuality.Sketchy));
                Assert.AreEqual(RiderFallState.Ok, r.s.fall);
                Assert.IsFalse(r.Has(RiderEventType.Trick), "a sketchy landing scores nothing");
            }
            using (var r = Land(1.6f))
            {
                Assert.IsTrue(r.log.Exists(e => e.type == RiderEventType.Land && (LandQuality)e.a == LandQuality.Slam));
                Assert.IsTrue(r.log.Exists(e => e.type == RiderEventType.Wipeout && (RiderFallState)e.a == RiderFallState.Slam));
                Assert.AreEqual(RiderFallState.Slam, r.s.fall);
            }
        }

        // ------------------------------------------------------------ tube
        private RiderTestRig TubeRun(bool capableWave, bool needCapable, bool play)
        {
            var r = new RiderTestRig();
            r.rules.play = play; r.rules.assist = false;
            r.cfg.tubeNeedsCapableWave = needCapable;
            r.tubeCapable = capableWave;
            r.Put(0f, 2.0f, 9f, 0f, 5f);
            for (int i = 0; i < 180; i++)
            {
                r.s.d = 2f;
                r.Step();
                // pin the rider in the pocket so the test is about the tube logic, not about where the physics carries it
                r.s.z = r.waveZ + OceanSurface.Bend(r.frame, r.s.x) + 2f;
                r.s.u = 9f; r.s.w = 0f; r.s.yaw = Mathf.PI * 0.5f;
                r.peel = r.s.x - 5f; r.Publish();
            }
            return r;
        }

        [Test]
        public void Tube_RaisesStartAndTimeEvents_OnlyWhileRiding()
        {
            using (var r = TubeRun(true, false, true))
            {
                Assert.IsTrue(r.Has(RiderEventType.TubeStart));
                Assert.Greater(r.Count(RiderEventType.TubeTime), 50);
                Assert.Greater(r.s.tubeT, 1.9f);
            }
            using (var r = TubeRun(true, false, false))
                Assert.IsFalse(r.log.Exists(e => e.type == RiderEventType.TubeStart || e.type == RiderEventType.TubeTime), "demo mode has no tube");
        }

        [Test]
        public void Tube_CanBeLimitedToTubeCapableWaves()
        {
            using (var r = TubeRun(false, true, true))
                Assert.IsFalse(r.log.Exists(e => e.type == RiderEventType.TubeStart || e.type == RiderEventType.TubeTime), "wave is not tube capable");
            using (var r = TubeRun(true, true, true))
                Assert.IsTrue(r.Has(RiderEventType.TubeStart), "capable wave");
            using (var r = TubeRun(false, false, true))
                Assert.IsTrue(r.Has(RiderEventType.TubeStart), "prototype behaviour: any wave");
        }

        // ------------------------------------------------------------ falls
        [Test]
        public void Foam_BackFront_AndRespawnRules()
        {
            _r.Put(0f, 1.0f, 8f, 0f, -10f);
            _r.Step();
            Assert.AreEqual(RiderFallState.Foam, _r.s.fall);
            int n = 0;
            while (_r.s.fall != RiderFallState.Ok && n < 90 * 5) { _r.Step(); n++; }
            Assert.IsTrue(_r.Has(RiderEventType.Respawn), "autoRespawn");
            Assert.AreEqual(_r.cfg.holdTimeHard, n * RiderTestRig.Dt, 0.1f, "foam holds for 3.1 s");

            using (var q = new RiderTestRig())
            {
                q.rules.autoRespawn = false;
                q.Put(0f, 1.0f, 8f, 0f, -10f);
                q.Step();
                for (int i = 0; i < 90 * 6; i++) q.Step();
                Assert.AreEqual(1, q.Count(RiderEventType.RespawnDue), "RespawnDue is raised once");
                Assert.AreEqual(RiderFallState.Foam, q.s.fall, "stays fallen until the game layer decides");
            }
            using (var q = new RiderTestRig()) { q.Put(0f, -10.5f, 8f, 0f); q.Step(); Assert.AreEqual(RiderFallState.Back, q.s.fall); }
            using (var q = new RiderTestRig()) { q.Put(0f, 17.5f, 8f, 0f); q.Step(); Assert.AreEqual(RiderFallState.Front, q.s.fall); }
        }

        // ------------------------------------------------------------ misc
        [Test]
        public void SlowMotion_OnlyAtTheTopOfABigAirWhilePlaying()
        {
            var c = _r.cfg; var rules = new RiderRules { play = true };
            RiderState s = default; s.air = true; s.big = true; s.airT = 0.5f; s.vy = 1f;
            Assert.IsTrue(RiderSim.WantsSlowMotion(s, rules, c));
            var t = s; t.airT = 0.1f; Assert.IsFalse(RiderSim.WantsSlowMotion(t, rules, c), "too early");
            t = s; t.vy = -4f; Assert.IsFalse(RiderSim.WantsSlowMotion(t, rules, c), "falling fast");
            t = s; t.big = false; Assert.IsFalse(RiderSim.WantsSlowMotion(t, rules, c), "small hop");
            rules.play = false; Assert.IsFalse(RiderSim.WantsSlowMotion(s, rules, c), "demo");
        }

        [Test]
        public void Autopilot_MatchesThePrototypeFormula()
        {
            _r.Put(0f, 4.0f, 8f, 2f, 10f);
            RiderInput a = RiderSim.Autopilot(_r.s, _r.wave, _r.cfg);
            float err = RiderSim.Wrap(RiderSim.AssistYaw(_r.s, _r.cfg) - _r.s.yaw);
            Assert.AreEqual(Mathf.Clamp(err * 1.8f, -1f, 1f), a.turn, 1e-5f);
            Assert.IsTrue(a.pump, "rel 10 < 13 pumps");
            Assert.IsFalse(a.stallGrab);
        }

        [Test]
        public void Simulation_IsDeterministic()
        {
            RiderState Run()
            {
                using (var r = new RiderTestRig())
                {
                    r.rules.assist = true;
                    r.Put(0f, 4f, 8f, 2f);
                    for (int i = 0; i < 400; i++)
                    {
                        var inp = new RiderInput { turn = Mathf.Sin(i / 20f), pump = i % 50 < 30, jumpPressed = i == 200 };
                        r.Step(inp);
                    }
                    return r.s;
                }
            }
            RiderState a = Run(), b = Run();
            Assert.AreEqual(a.x, b.x); Assert.AreEqual(a.z, b.z); Assert.AreEqual(a.y, b.y);
            Assert.AreEqual(a.yaw, b.yaw); Assert.AreEqual(a.u, b.u); Assert.AreEqual(a.w, b.w); Assert.AreEqual(a.lean, b.lean);
        }

        [Test]
        public void TakeoffAndLanding_EmitSprayHooksOnly()
        {
            _r.Put(0f, 2.0f, 7f, -3f);
            _r.Step(Jump());
            Assert.Greater(_r.spray, 0, "tail spray / takeoff burst events were produced");
            Assert.IsFalse(_r.log.Exists(e => e.type == RiderEventType.Spray), "spray never reaches the gameplay log");
        }
    }
}
