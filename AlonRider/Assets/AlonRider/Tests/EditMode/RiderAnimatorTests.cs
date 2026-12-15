using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using AlonRider.Rider;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace AlonRider.Tests
{
    public sealed class RiderAnimatorTests
    {
        private RiderVisualConfig _cfg;

        [SetUp]
        public void SetUp()
        {
            _cfg = ScriptableObject.CreateInstance<RiderVisualConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_cfg != null) Object.DestroyImmediate(_cfg);
        }

        [Test]
        public void SurfboardMeshBuilder_ProducesValidFourSubmeshSurfboard()
        {
            Mesh m = SurfboardMeshBuilder.BuildMesh(_cfg);
            try
            {
                Assert.IsNotNull(m);
                Assert.AreEqual(4, m.subMeshCount);
                Assert.Greater(m.vertexCount, 500);
                for (int s = 0; s < 4; s++)
                    Assert.Greater(m.GetIndexCount(s), 0, "Submesh " + s + " must have triangles");

                Bounds b = m.bounds;
                Assert.AreEqual(_cfg.boardLength, b.size.z, 0.05f, "Surfboard length matches prototype 2.5875m");
                Assert.AreEqual(_cfg.boardHalfWidth * 2f, b.size.x, 0.05f, "Surfboard width matches prototype");
            }
            finally
            {
                Object.DestroyImmediate(m);
            }
        }

        [Test]
        public void ProceduralHumanoid_BuildsValidHumanoidAvatarWithRigAndLods()
        {
            var boardGo = new GameObject("BoardTest");
            var deckGo = new GameObject("Deck");
            deckGo.transform.SetParent(boardGo.transform, false);
            SurfboardAnchors anchors = SurfboardMeshBuilder.EnsureAnchors(deckGo.transform, _cfg);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = lit != null ? new Material(lit) : null;

            RiderProceduralHumanoid.BuildResult res = RiderProceduralHumanoid.Build(
                deckGo.transform, _cfg, anchors, mat, mat, mat, mat);
            try
            {
                Assert.IsNotNull(res.characterRoot);
                Assert.IsNotNull(res.animator);
                Assert.IsNotNull(res.avatar);
                Assert.IsTrue(res.avatar.isValid, "Avatar must be valid");
                Assert.IsTrue(res.avatar.isHuman, "Avatar must be Humanoid");
                Assert.IsNotNull(res.proceduralRig);
                Assert.IsNotNull(res.leftFootBone);
                Assert.IsNotNull(res.rightFootBone);

                var lod = res.characterRoot.GetComponent<LODGroup>();
                Assert.IsNotNull(lod);
                Assert.AreEqual(3, lod.lodCount);

                var springs = res.characterRoot.GetComponents<SpringBoneChain>();
                Assert.AreEqual(2, springs.Length, "Hair and Shorts SpringBoneChains present");
            }
            finally
            {
                if (res.avatar != null) Object.DestroyImmediate(res.avatar);
                if (mat != null) Object.DestroyImmediate(mat);
                Object.DestroyImmediate(boardGo);
            }
        }

        [Test]
        public void ProceduralRig_LocksFeetToRegularAndGoofyAnchors_WithZeroGC()
        {
            var boardGo = new GameObject("BoardTest");
            var deckGo = new GameObject("Deck");
            deckGo.transform.SetParent(boardGo.transform, false);
            SurfboardAnchors anchors = SurfboardMeshBuilder.EnsureAnchors(deckGo.transform, _cfg);
            RiderProceduralHumanoid.BuildResult res = RiderProceduralHumanoid.Build(
                deckGo.transform, _cfg, anchors, null, null, null, null);

            try
            {
                RiderProceduralRig rig = res.proceduralRig;
                Transform lFootT = res.characterRoot.transform.Find("SurfRig/LeftFootIKTarget");
                Transform rFootT = res.characterRoot.transform.Find("SurfRig/RightFootIKTarget");
                Assert.IsNotNull(lFootT);
                Assert.IsNotNull(rFootT);

                // Regular: Left foot front, Right foot rear
                rig.SetStance(false);
                rig.EvaluatePose(1f / 60f, 1f, 0.3f, 0.2f, 9f, 1.5f, false, false, 0f, 0f, false, RiderPoseOverride.None, deckGo.transform);
                Assert.AreEqual(anchors.frontFootRegular.position.z, lFootT.position.z, 0.01f);
                Assert.AreEqual(anchors.rearFootRegular.position.z, rFootT.position.z, 0.01f);

                // Goofy: Right foot front, Left foot rear
                rig.SetStance(true);
                rig.EvaluatePose(1f / 60f, 1.1f, 0.3f, 0.2f, 9f, 1.5f, false, false, 0f, 0f, false, RiderPoseOverride.None, deckGo.transform);
                Assert.AreEqual(anchors.rearFootGoofy.position.z, lFootT.position.z, 0.01f);
                Assert.AreEqual(anchors.frontFootGoofy.position.z, rFootT.position.z, 0.01f);

                // Zero GC check
                Assert.That(() =>
                {
                    rig.EvaluatePose(1f / 60f, 1.2f, 0.5f, -0.4f, 11f, 1.4f, false, true, 0.5f, 0.2f, false, RiderPoseOverride.None, deckGo.transform);
                }, Is.Not.AllocatingGCMemory());
            }
            finally
            {
                if (res.avatar != null) Object.DestroyImmediate(res.avatar);
                Object.DestroyImmediate(boardGo);
            }
        }

        [Test]
        public void RiderAnimator_PoseAndWetnessHooks_WorkWithoutController()
        {
            var go = new GameObject("AnimHost");
            var ra = go.AddComponent<RiderAnimator>();
            try
            {
                ra.SetPoseOverride(RiderPoseOverride.PronePaddle, true);
                Assert.AreEqual(RiderPoseOverride.PronePaddle, ra.PoseOverride);

                ra.SetPoseOverride(RiderPoseOverride.LeashPull, true);
                Assert.AreEqual(RiderPoseOverride.LeashPull, ra.PoseOverride);

                ra.SetWetnessOverride(0.95f);
                ra.SetWetnessOverride(null);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
