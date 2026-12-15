using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using AlonRider.Ocean;
using AlonRider.Rider;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace AlonRider.Tests
{
    public sealed class RecoveryTests
    {
        private RecoveryConfig _recCfg;
        private RiderVisualConfig _visCfg;

        [SetUp]
        public void SetUp()
        {
            _recCfg = ScriptableObject.CreateInstance<RecoveryConfig>();
            _visCfg = ScriptableObject.CreateInstance<RiderVisualConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_recCfg != null) Object.DestroyImmediate(_recCfg);
            if (_visCfg != null) Object.DestroyImmediate(_visCfg);
        }

        [Test]
        public void UnderwaterDuration_ScalesByImpactSpeedBetween08And16()
        {
            float gentle = RecoveryController.ComputeUnderwaterDuration(2f, _recCfg);
            float medium = RecoveryController.ComputeUnderwaterDuration(8f, _recCfg);
            float slam = RecoveryController.ComputeUnderwaterDuration(16f, _recCfg);

            Assert.AreEqual(0.8f, gentle, 0.01f);
            Assert.Greater(medium, gentle);
            Assert.Less(medium, slam);
            Assert.AreEqual(1.6f, slam, 0.01f);
        }

        [Test]
        public void VerletLeash_Simulates14Nodes_AndSamplesWithZeroGC()
        {
            var host = new GameObject("LeashHost");
            var plug = new GameObject("Plug").transform;
            var ankle = new GameObject("Ankle").transform;
            plug.position = new Vector3(0f, 0.2f, 0f);
            ankle.position = new Vector3(1.8f, 0.3f, -1.2f);

            var lr = host.AddComponent<LineRenderer>();
            var leash = host.AddComponent<RiderLeash>();
            leash.Bind(plug, ankle, _visCfg, _recCfg);
            leash.SnapToEndpoints();

            try
            {
                Assert.AreEqual(14, leash.NodeCount);
                Assert.AreEqual(3.4f, _recCfg.leashMaxLength, 0.01f);

                Vector3 mid = leash.SampleAlongRope(0.5f);
                Assert.That(Vector3.Distance(mid, (plug.position + ankle.position) * 0.5f), Is.LessThan(0.5f));

                Assert.That(() =>
                {
                    Vector3 s = leash.SampleAlongRope(0.75f);
                    Assert.GreaterOrEqual(s.sqrMagnitude, 0f);
                }, Is.Not.AllocatingGCMemory());
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(plug.gameObject);
                Object.DestroyImmediate(ankle.gameObject);
            }
        }

        [Test]
        public void RiderRagdoll_BuildsConfigurableJoints_AndTogglesAnimator()
        {
            var boardGo = new GameObject("BoardTest");
            var deckGo = new GameObject("Deck");
            deckGo.transform.SetParent(boardGo.transform, false);
            SurfboardAnchors anchors = SurfboardMeshBuilder.EnsureAnchors(deckGo.transform, _visCfg);
            RiderProceduralHumanoid.BuildResult res = RiderProceduralHumanoid.Build(
                deckGo.transform, _visCfg, anchors, null, null, null, null);

            try
            {
                var ragdoll = res.characterRoot.AddComponent<RiderRagdoll>();
                ragdoll.EnsureBuilt(res.animator, _recCfg);

                var joints = res.characterRoot.GetComponentsInChildren<ConfigurableJoint>(true);
                Assert.GreaterOrEqual(joints.Length, 8, "Humanoid ragdoll should attach ConfigurableJoints across torso, head, arms, and legs");

                ragdoll.Activate(new Vector3(2f, 1.5f, 4f), new Vector3(3f, 1f, -2f));
                Assert.IsTrue(ragdoll.IsActive);
                Assert.IsFalse(res.animator.enabled);

                ragdoll.DeactivateWithBlend();
                Assert.IsFalse(ragdoll.IsActive);
                Assert.IsTrue(res.animator.enabled);

                ragdoll.ForceOffImmediate();
                Assert.IsFalse(ragdoll.IsActive);
                Assert.IsFalse(ragdoll.IsBlendingOut);
            }
            finally
            {
                if (res.avatar != null) Object.DestroyImmediate(res.avatar);
                Object.DestroyImmediate(boardGo);
            }
        }

        [Test]
        public void RecoveryCycle_VisitsAllPhases_CompletesWithin12Seconds_AndZeroTeleports()
        {
            var root = new GameObject("RecoveryTestRig");
            OceanConfig oceanCfg = ScriptableObject.CreateInstance<OceanConfig>();
            WaveSpawnConfig spawnCfg = CreateTestSpawnConfig();
            RiderConfig riderCfg = ScriptableObject.CreateInstance<RiderConfig>();

            try
            {
                var waves = root.AddComponent<WaveManager>();
                SetPrivate(waves, "ocean", oceanCfg);
                SetPrivate(waves, "spawn", spawnCfg);
                InvokeNonPublic(waves, "Awake");
                InvokeNonPublic(waves, "Start");

                var rider = root.AddComponent<RiderController>();
                SetPrivate(rider, "config", riderCfg);
                SetPrivate(rider, "waves", waves);
                SetPrivate(rider, "assist", true);
                SetPrivate(rider, "autoRespawn", false);
                InvokeNonPublic(rider, "Awake");
                InvokeNonPublic(rider, "Start");

                var view = root.AddComponent<RiderView>();
                SetPrivate(view, "rider", rider);
                InvokeNonPublic(view, "Awake");

                var rec = root.AddComponent<RecoveryController>();
                rec.BindReferences(_recCfg, rider, view, waves, null, null, null, null);

                var visited = new List<RecoveryPhase>();
                rec.PhaseChanged += (_, to) => visited.Add(to);

                int teleportsBefore = rider.TeleportCount;
                rec.BeginRecovery(RiderFallState.Slam, false);

                const float dt = 1f / 90f;
                int maxSteps = Mathf.CeilToInt(12.2f / dt);
                RiderInput paddleInp = new RiderInput { pump = true };

                for (int step = 0; step < maxSteps && rec.IsRecovering; step++)
                {
                    InvokeNonPublic(waves, "Tick", dt);
                    rec.StepFixed(dt, in paddleInp);
                }

                Assert.IsFalse(rec.IsRecovering, "Recovery must complete back to Ride within ~12s");
                Assert.AreEqual(RecoveryPhase.Ride, rec.Phase);
                Assert.LessOrEqual(rec.ElapsedTotal, 12.1f);
                Assert.AreEqual(teleportsBefore, rider.TeleportCount, "HandOffFromRecovery must NOT increment TeleportCount");
                Assert.AreEqual(RiderFallState.Ok, rider.State.fall);
                Assert.IsFalse(rider.SimSuspended);

                CollectionAssert.Contains(visited, RecoveryPhase.Wipeout);
                CollectionAssert.Contains(visited, RecoveryPhase.Underwater);
                CollectionAssert.Contains(visited, RecoveryPhase.Surface);
                CollectionAssert.Contains(visited, RecoveryPhase.LeashPull);
                CollectionAssert.Contains(visited, RecoveryPhase.Mount);
                CollectionAssert.Contains(visited, RecoveryPhase.Paddle);
                CollectionAssert.Contains(visited, RecoveryPhase.Catch);
                CollectionAssert.Contains(visited, RecoveryPhase.PopUp);
                CollectionAssert.Contains(visited, RecoveryPhase.Ride);
            }
            finally
            {
                Object.DestroyImmediate(root);
                DestroyTestSpawnConfig(spawnCfg);
                Object.DestroyImmediate(oceanCfg);
                Object.DestroyImmediate(riderCfg);
            }
        }

        [Test]
        public void RecoveryController_ScoreOutOfLives_TriggersGameOverAfterSurface()
        {
            var root = new GameObject("GameOverSurfaceTest");
            OceanConfig oceanCfg = ScriptableObject.CreateInstance<OceanConfig>();
            WaveSpawnConfig spawnCfg = CreateTestSpawnConfig();
            RiderConfig riderCfg = ScriptableObject.CreateInstance<RiderConfig>();

            try
            {
                var waves = root.AddComponent<WaveManager>();
                SetPrivate(waves, "ocean", oceanCfg);
                SetPrivate(waves, "spawn", spawnCfg);
                InvokeNonPublic(waves, "Awake");
                InvokeNonPublic(waves, "Start");

                var rider = root.AddComponent<RiderController>();
                SetPrivate(rider, "config", riderCfg);
                SetPrivate(rider, "waves", waves);
                InvokeNonPublic(rider, "Awake");
                InvokeNonPublic(rider, "Start");

                var rec = root.AddComponent<RecoveryController>();
                rec.BindReferences(_recCfg, rider, null, waves, null, null, null, null);

                bool gameOverFired = false;
                bool enteredLeashPull = false;
                rec.OnGameOverDue += () => gameOverFired = true;
                rec.PhaseChanged += (_, to) => { if (to == RecoveryPhase.LeashPull) enteredLeashPull = true; };

                rec.BeginRecovery(RiderFallState.Foam, true);

                const float dt = 1f / 90f;
                RiderInput inp = default;
                for (int i = 0; i < 450 && !gameOverFired; i++)
                {
                    InvokeNonPublic(waves, "Tick", dt);
                    rec.StepFixed(dt, in inp);
                }

                Assert.IsTrue(gameOverFired, "Score with 0 lives must fire OnGameOverDue after short Surface sequence");
                Assert.AreEqual(RecoveryPhase.Surface, rec.Phase);
                Assert.IsFalse(enteredLeashPull, "Should stop at Surface for Game Over instead of entering LeashPull");
            }
            finally
            {
                Object.DestroyImmediate(root);
                DestroyTestSpawnConfig(spawnCfg);
                Object.DestroyImmediate(oceanCfg);
                Object.DestroyImmediate(riderCfg);
            }
        }

        private static WaveSpawnConfig CreateTestSpawnConfig()
        {
            var spawnCfg = ScriptableObject.CreateInstance<WaveSpawnConfig>();
            spawnCfg.small = ScriptableObject.CreateInstance<WaveSizeConfig>();
            spawnCfg.small.ApplyDefaults(WaveSizeClass.Small);
            spawnCfg.medium = ScriptableObject.CreateInstance<WaveSizeConfig>();
            spawnCfg.medium.ApplyDefaults(WaveSizeClass.Medium);
            spawnCfg.large = ScriptableObject.CreateInstance<WaveSizeConfig>();
            spawnCfg.large.ApplyDefaults(WaveSizeClass.Large);
            return spawnCfg;
        }

        private static void DestroyTestSpawnConfig(WaveSpawnConfig spawnCfg)
        {
            if (spawnCfg == null) return;
            if (spawnCfg.small != null) Object.DestroyImmediate(spawnCfg.small);
            if (spawnCfg.medium != null) Object.DestroyImmediate(spawnCfg.medium);
            if (spawnCfg.large != null) Object.DestroyImmediate(spawnCfg.large);
            Object.DestroyImmediate(spawnCfg);
        }

        private static void SetPrivate(object obj, string field, object val)
        {
            FieldInfo fi = obj.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(fi, "Field " + field + " not found on " + obj.GetType().Name);
            fi.SetValue(obj, val);
        }

        private static void InvokeNonPublic(object obj, string method, params object[] args)
        {
            MethodInfo mi = obj.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(mi, "Method " + method + " not found on " + obj.GetType().Name);
            mi.Invoke(obj, args);
        }
    }
}
