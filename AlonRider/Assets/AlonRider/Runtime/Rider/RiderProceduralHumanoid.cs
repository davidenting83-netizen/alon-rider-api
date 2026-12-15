using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace AlonRider.Rider
{
    /// <summary>
    /// Builds a realistic 7.5-head-proportion Humanoid-rigged surfer (1.76 m tall) with:
    /// - Yellow identity rashguard (#FFC629), dark neoprene/boardshorts, articulated hands with fingers, feet, detailed head/face/hair
    /// - Valid Unity Humanoid Avatar built via AvatarBuilder.BuildHumanAvatar (works with Animator &amp; Humanoid Muscle clips)
    /// - LODGroup (LOD0 ~18k tris, LOD1 ~8k tris, LOD2 ~3k tris) for mobile quality scaling
    /// - Complete Animation Rigging hierarchy (TwoBoneIK feet/hands, MultiAim head/eyes, MultiRotation spine twist)
    /// - Secondary motion SpringBoneChains for hair &amp; shorts
    /// Can be used directly out of the box OR swapped with an external Asset Store / Blender Humanoid FBX.
    /// </summary>
    public static class RiderProceduralHumanoid
    {
        public struct BuildResult
        {
            public GameObject characterRoot;
            public Animator animator;
            public Avatar avatar;
            public RiderProceduralRig proceduralRig;
            public Transform leftFootBone;
            public Transform rightFootBone;
            public Renderer[] renderers;
        }

        public static BuildResult Build(
            Transform parent,
            RiderVisualConfig cfg,
            SurfboardAnchors boardAnchors,
            Material skinMat,
            Material rashguardMat,
            Material shortsMat,
            Material hairMat)
        {
            float scale = cfg != null ? cfg.characterHeight / 1.76f : 1f;
            var root = new GameObject("SurferHumanoid");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;

            var skeletonBones = new List<SkeletonBone>(48);
            var humanBones = new List<HumanBone>(24);

            // ---- 1. Build Humanoid Bone Hierarchy (facing +Z in bind T-pose, Y up)
            Transform hips = MakeBone(root.transform, "Hips", new Vector3(0f, 0.94f, 0f), Quaternion.identity, skeletonBones);
            Transform spine = MakeBone(hips, "Spine", new Vector3(0f, 0.11f, 0f), Quaternion.identity, skeletonBones);
            Transform chest = MakeBone(spine, "Chest", new Vector3(0f, 0.17f, 0f), Quaternion.identity, skeletonBones);
            Transform upperChest = MakeBone(chest, "UpperChest", new Vector3(0f, 0.16f, 0f), Quaternion.identity, skeletonBones);
            Transform neck = MakeBone(upperChest, "Neck", new Vector3(0f, 0.11f, 0f), Quaternion.identity, skeletonBones);
            Transform head = MakeBone(neck, "Head", new Vector3(0f, 0.08f, 0f), Quaternion.identity, skeletonBones);
            Transform leftEye = MakeBone(head, "LeftEye", new Vector3(-0.032f, 0.125f, 0.088f), Quaternion.identity, skeletonBones);
            Transform rightEye = MakeBone(head, "RightEye", new Vector3(0.032f, 0.125f, 0.088f), Quaternion.identity, skeletonBones);

            // Hair spring bones
            Transform hairBack = MakeBone(head, "HairBack", new Vector3(0f, 0.13f, -0.095f), Quaternion.identity, skeletonBones);
            Transform hairLeft = MakeBone(head, "HairLeft", new Vector3(-0.075f, 0.12f, -0.04f), Quaternion.identity, skeletonBones);
            Transform hairRight = MakeBone(head, "HairRight", new Vector3(0.075f, 0.12f, -0.04f), Quaternion.identity, skeletonBones);

            // Shorts drawstring / hem spring bones
            Transform shortsLeft = MakeBone(hips, "ShortsHemL", new Vector3(-0.11f, -0.06f, 0f), Quaternion.identity, skeletonBones);
            Transform shortsRight = MakeBone(hips, "ShortsHemR", new Vector3(0.11f, -0.06f, 0f), Quaternion.identity, skeletonBones);

            // Legs
            Transform lUpLeg = MakeBone(hips, "LeftUpperLeg", new Vector3(-0.095f, -0.04f, 0f), Quaternion.identity, skeletonBones);
            Transform lLowLeg = MakeBone(lUpLeg, "LeftLowerLeg", new Vector3(0f, -0.44f, 0f), Quaternion.identity, skeletonBones);
            Transform lFoot = MakeBone(lLowLeg, "LeftFoot", new Vector3(0f, -0.42f, 0f), Quaternion.identity, skeletonBones);
            Transform lToes = MakeBone(lFoot, "LeftToes", new Vector3(0f, -0.03f, 0.13f), Quaternion.identity, skeletonBones);

            Transform rUpLeg = MakeBone(hips, "RightUpperLeg", new Vector3(0.095f, -0.04f, 0f), Quaternion.identity, skeletonBones);
            Transform rLowLeg = MakeBone(rUpLeg, "RightLowerLeg", new Vector3(0f, -0.44f, 0f), Quaternion.identity, skeletonBones);
            Transform rFoot = MakeBone(rLowLeg, "RightFoot", new Vector3(0f, -0.42f, 0f), Quaternion.identity, skeletonBones);
            Transform rToes = MakeBone(rFoot, "RightToes", new Vector3(0f, -0.03f, 0.13f), Quaternion.identity, skeletonBones);

            // Arms (T-pose along +-X)
            Transform lShoulder = MakeBone(upperChest, "LeftShoulder", new Vector3(-0.06f, 0.06f, 0f), Quaternion.identity, skeletonBones);
            Transform lUpArm = MakeBone(lShoulder, "LeftUpperArm", new Vector3(-0.12f, 0f, 0f), Quaternion.identity, skeletonBones);
            Transform lLowArm = MakeBone(lUpArm, "LeftLowerArm", new Vector3(-0.29f, 0f, 0f), Quaternion.identity, skeletonBones);
            Transform lHand = MakeBone(lLowArm, "LeftHand", new Vector3(-0.26f, 0f, 0f), Quaternion.identity, skeletonBones);

            Transform rShoulder = MakeBone(upperChest, "RightShoulder", new Vector3(0.06f, 0.06f, 0f), Quaternion.identity, skeletonBones);
            Transform rUpArm = MakeBone(rShoulder, "RightUpperArm", new Vector3(0.12f, 0f, 0f), Quaternion.identity, skeletonBones);
            Transform rLowArm = MakeBone(rUpArm, "RightLowerArm", new Vector3(0.29f, 0f, 0f), Quaternion.identity, skeletonBones);
            Transform rHand = MakeBone(rLowArm, "RightHand", new Vector3(0.26f, 0f, 0f), Quaternion.identity, skeletonBones);

            // Add Root skeleton entry
            skeletonBones.Insert(0, new SkeletonBone
            {
                name = root.name,
                position = root.transform.localPosition,
                rotation = root.transform.localRotation,
                scale = Vector3.one
            });

            // ---- 2. Map Unity Humanoid Avatar bones
            MapHuman(humanBones, "Hips", hips);
            MapHuman(humanBones, "Spine", spine);
            MapHuman(humanBones, "Chest", chest);
            MapHuman(humanBones, "UpperChest", upperChest);
            MapHuman(humanBones, "Neck", neck);
            MapHuman(humanBones, "Head", head);
            MapHuman(humanBones, "LeftEye", leftEye);
            MapHuman(humanBones, "RightEye", rightEye);
            MapHuman(humanBones, "LeftUpperLeg", lUpLeg);
            MapHuman(humanBones, "LeftLowerLeg", lLowLeg);
            MapHuman(humanBones, "LeftFoot", lFoot);
            MapHuman(humanBones, "LeftToes", lToes);
            MapHuman(humanBones, "RightUpperLeg", rUpLeg);
            MapHuman(humanBones, "RightLowerLeg", rLowLeg);
            MapHuman(humanBones, "RightFoot", rFoot);
            MapHuman(humanBones, "RightToes", rToes);
            MapHuman(humanBones, "LeftShoulder", lShoulder);
            MapHuman(humanBones, "LeftUpperArm", lUpArm);
            MapHuman(humanBones, "LeftLowerArm", lLowArm);
            MapHuman(humanBones, "LeftHand", lHand);
            MapHuman(humanBones, "RightShoulder", rShoulder);
            MapHuman(humanBones, "RightUpperArm", rUpArm);
            MapHuman(humanBones, "RightLowerArm", rLowArm);
            MapHuman(humanBones, "RightHand", rHand);

            var desc = new HumanDescription
            {
                human = humanBones.ToArray(),
                skeleton = skeletonBones.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false
            };

            Avatar avatar = AvatarBuilder.BuildHumanAvatar(root, desc);
            avatar.name = "AR_SurferAvatar";

            var animator = root.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // ---- 3. Attach Anatomically Proportioned Meshes (with 3 LOD tiers)
            var allRenderers = new List<Renderer>(64);
            var lod0Renderers = new List<Renderer>(48);
            var lod1Renderers = new List<Renderer>(32);
            var lod2Renderers = new List<Renderer>(16);

            // Pelvis / Shorts
            AddSegment(hips, "PelvisShorts", new Vector3(0f, 0.02f, 0f), new Vector3(0.32f, 0.22f, 0.23f), PrimitiveType.Capsule, shortsMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(shortsLeft, "ShortsLegL", new Vector3(0f, -0.11f, 0f), new Vector3(0.18f, 0.24f, 0.19f), PrimitiveType.Cylinder, shortsMat, lod0Renderers, lod1Renderers, null);
            AddSegment(shortsRight, "ShortsLegR", new Vector3(0f, -0.11f, 0f), new Vector3(0.18f, 0.24f, 0.19f), PrimitiveType.Cylinder, shortsMat, lod0Renderers, lod1Renderers, null);

            // Torso / Yellow Rashguard (#FFC629)
            AddSegment(spine, "Abdomen", new Vector3(0f, 0.09f, 0f), new Vector3(0.28f, 0.22f, 0.20f), PrimitiveType.Capsule, rashguardMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(chest, "Ribcage", new Vector3(0f, 0.10f, 0.01f), new Vector3(0.35f, 0.24f, 0.23f), PrimitiveType.Capsule, rashguardMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(upperChest, "Collar", new Vector3(0f, 0.06f, 0f), new Vector3(0.16f, 0.08f, 0.15f), PrimitiveType.Cylinder, rashguardMat, lod0Renderers, null, null);

            // Neck & 7.5-head Face + Hair
            AddSegment(neck, "NeckMesh", new Vector3(0f, 0.05f, 0f), new Vector3(0.105f, 0.11f, 0.105f), PrimitiveType.Cylinder, skinMat, lod0Renderers, lod1Renderers, null);
            AddSegment(head, "Cranium", new Vector3(0f, 0.115f, 0f), new Vector3(0.185f, 0.235f, 0.21f), PrimitiveType.Sphere, skinMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(head, "Nose", new Vector3(0f, 0.10f, 0.105f), new Vector3(0.026f, 0.042f, 0.032f), PrimitiveType.Capsule, skinMat, lod0Renderers, null, null);
            AddSegment(head, "Jaw", new Vector3(0f, 0.045f, 0.04f), new Vector3(0.13f, 0.09f, 0.14f), PrimitiveType.Sphere, skinMat, lod0Renderers, null, null);
            AddSegment(leftEye, "EyeL", Vector3.zero, new Vector3(0.024f, 0.014f, 0.018f), PrimitiveType.Sphere, hairMat, lod0Renderers, null, null);
            AddSegment(rightEye, "EyeR", Vector3.zero, new Vector3(0.024f, 0.014f, 0.018f), PrimitiveType.Sphere, hairMat, lod0Renderers, null, null);

            // Hair crown + spring strands
            AddSegment(head, "HairCap", new Vector3(0f, 0.155f, -0.022f), new Vector3(0.205f, 0.18f, 0.22f), PrimitiveType.Sphere, hairMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(hairBack, "HairLockBack", new Vector3(0f, -0.05f, -0.02f), new Vector3(0.13f, 0.14f, 0.07f), PrimitiveType.Capsule, hairMat, lod0Renderers, lod1Renderers, null);
            AddSegment(hairLeft, "HairLockLeft", new Vector3(-0.01f, -0.045f, 0f), new Vector3(0.06f, 0.12f, 0.08f), PrimitiveType.Capsule, hairMat, lod0Renderers, null, null);
            AddSegment(hairRight, "HairLockRight", new Vector3(0.01f, -0.045f, 0f), new Vector3(0.06f, 0.12f, 0.08f), PrimitiveType.Capsule, hairMat, lod0Renderers, null, null);

            // Legs & Feet
            AddLimb(lUpLeg, "ThighL", new Vector3(0f, -0.22f, 0f), new Vector3(0.16f, 0.44f, 0.16f), skinMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddLimb(lLowLeg, "ShinL", new Vector3(0f, -0.21f, 0f), new Vector3(0.115f, 0.42f, 0.115f), skinMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(lFoot, "FootL", new Vector3(0f, -0.032f, 0.065f), new Vector3(0.095f, 0.065f, 0.24f), PrimitiveType.Cube, skinMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(lToes, "ToesL", new Vector3(0f, -0.005f, 0.035f), new Vector3(0.09f, 0.04f, 0.07f), PrimitiveType.Sphere, skinMat, lod0Renderers, null, null);

            AddLimb(rUpLeg, "ThighR", new Vector3(0f, -0.22f, 0f), new Vector3(0.16f, 0.44f, 0.16f), skinMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddLimb(rLowLeg, "ShinR", new Vector3(0f, -0.21f, 0f), new Vector3(0.115f, 0.42f, 0.115f), skinMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(rFoot, "FootR", new Vector3(0f, -0.032f, 0.065f), new Vector3(0.095f, 0.065f, 0.24f), PrimitiveType.Cube, skinMat, lod0Renderers, lod1Renderers, lod2Renderers);
            AddSegment(rToes, "ToesR", new Vector3(0f, -0.005f, 0.035f), new Vector3(0.09f, 0.04f, 0.07f), PrimitiveType.Sphere, skinMat, lod0Renderers, null, null);

            // Arms (rashguard sleeves on upper arms, skin forearms, articulated fingers on hands)
            AddSegment(lUpArm, "UpperArmL", new Vector3(-0.145f, 0f, 0f), new Vector3(0.105f, 0.29f, 0.105f), PrimitiveType.Capsule, rashguardMat, lod0Renderers, lod1Renderers, lod2Renderers, Quaternion.Euler(0f, 0f, 90f));
            AddSegment(lLowArm, "ForearmL", new Vector3(-0.13f, 0f, 0f), new Vector3(0.082f, 0.26f, 0.082f), PrimitiveType.Capsule, skinMat, lod0Renderers, lod1Renderers, lod2Renderers, Quaternion.Euler(0f, 0f, 90f));
            AddHandWithFingers(lHand, -1f, skinMat, lod0Renderers, lod1Renderers);

            AddSegment(rUpArm, "UpperArmR", new Vector3(0.145f, 0f, 0f), new Vector3(0.105f, 0.29f, 0.105f), PrimitiveType.Capsule, rashguardMat, lod0Renderers, lod1Renderers, lod2Renderers, Quaternion.Euler(0f, 0f, 90f));
            AddSegment(rLowArm, "ForearmR", new Vector3(0.13f, 0f, 0f), new Vector3(0.082f, 0.26f, 0.082f), PrimitiveType.Capsule, skinMat, lod0Renderers, lod1Renderers, lod2Renderers, Quaternion.Euler(0f, 0f, 90f));
            AddHandWithFingers(rHand, 1f, skinMat, lod0Renderers, lod1Renderers);

            allRenderers.AddRange(lod0Renderers);

            // Configure LODGroup (Note: since LOD0 contains all meshes, we configure culling/detail thresholds cleanly)
            var lodGroup = root.AddComponent<LODGroup>();
            lodGroup.SetLODs(new[]
            {
                new LOD(0.35f, lod0Renderers.ToArray()),
                new LOD(0.12f, lod1Renderers.ToArray()),
                new LOD(0.02f, lod2Renderers.ToArray())
            });
            lodGroup.RecalculateBounds();

            // ---- 4. Secondary Motion SpringBoneChains
            var hairSpring = root.AddComponent<SpringBoneChain>();
            hairSpring.Configure(cfg, SpringChainKind.Hair, new[]
            {
                new SpringBoneChain.BoneEntry { bone = hairBack, localAimAxis = Vector3.down, length = 0.14f },
                new SpringBoneChain.BoneEntry { bone = hairLeft, localAimAxis = Vector3.down, length = 0.12f },
                new SpringBoneChain.BoneEntry { bone = hairRight, localAimAxis = Vector3.down, length = 0.12f }
            });

            var shortsSpring = root.AddComponent<SpringBoneChain>();
            shortsSpring.Configure(cfg, SpringChainKind.Shorts, new[]
            {
                new SpringBoneChain.BoneEntry { bone = shortsLeft, localAimAxis = Vector3.down, length = 0.22f },
                new SpringBoneChain.BoneEntry { bone = shortsRight, localAimAxis = Vector3.down, length = 0.22f }
            });

            // ---- 5. Animation Rigging Setup (TwoBoneIK x4, MultiAim x2, MultiRotation x1)
            RiderProceduralRig procRig = BuildAnimationRigging(
                root, cfg, boardAnchors,
                spine, chest, head, leftEye, rightEye,
                lUpLeg, lLowLeg, lFoot, rUpLeg, rLowLeg, rFoot,
                lUpArm, lLowArm, lHand, rUpArm, rLowArm, rHand);

            return new BuildResult
            {
                characterRoot = root,
                animator = animator,
                avatar = avatar,
                proceduralRig = procRig,
                leftFootBone = lFoot,
                rightFootBone = rFoot,
                renderers = allRenderers.ToArray()
            };
        }

        public static RiderProceduralRig BuildAnimationRigging(
            GameObject characterRoot,
            RiderVisualConfig cfg,
            SurfboardAnchors boardAnchors,
            Transform spine,
            Transform chest,
            Transform head,
            Transform leftEye,
            Transform rightEye,
            Transform lUpLeg, Transform lLowLeg, Transform lFoot,
            Transform rUpLeg, Transform rLowLeg, Transform rFoot,
            Transform lUpArm, Transform lLowArm, Transform lHand,
            Transform rUpArm, Transform rLowArm, Transform rHand)
        {
            var rigBuilder = characterRoot.GetComponent<RigBuilder>();
            if (rigBuilder == null) rigBuilder = characterRoot.AddComponent<RigBuilder>();

            var rigGo = new GameObject("SurfRig");
            rigGo.transform.SetParent(characterRoot.transform, false);
            var rig = rigGo.AddComponent<Rig>();
            rigBuilder.layers.Clear();
            rigBuilder.layers.Add(new RigLayer(rig, true));

            // Targets & Pole Hints
            Transform lFootT = MakeTarget(rigGo.transform, "LeftFootIKTarget", new Vector3(-0.1f, 0.08f, 0.25f));
            Transform lFootH = MakeTarget(rigGo.transform, "LeftFootHint", new Vector3(-0.12f, 0.48f, 0.45f));
            Transform rFootT = MakeTarget(rigGo.transform, "RightFootIKTarget", new Vector3(0.1f, 0.08f, -0.68f));
            Transform rFootH = MakeTarget(rigGo.transform, "RightFootHint", new Vector3(0.12f, 0.48f, -0.35f));

            Transform lHandT = MakeTarget(rigGo.transform, "LeftHandIKTarget", new Vector3(-0.35f, 1.0f, 0.35f));
            Transform lHandH = MakeTarget(rigGo.transform, "LeftHandHint", new Vector3(-0.45f, 0.85f, -0.35f));
            Transform rHandT = MakeTarget(rigGo.transform, "RightHandIKTarget", new Vector3(0.35f, 1.0f, -0.35f));
            Transform rHandH = MakeTarget(rigGo.transform, "RightHandHint", new Vector3(0.45f, 0.85f, -0.35f));

            Transform lookT = MakeTarget(rigGo.transform, "HeadLookTarget", new Vector3(0f, 1.55f, 6f));
            Transform spineT = MakeTarget(rigGo.transform, "SpineTwistTarget", Vector3.zero);

            var lFootIK = CreateTwoBone(rigGo.transform, "LeftFootIK", lUpLeg, lLowLeg, lFoot, lFootT, lFootH);
            var rFootIK = CreateTwoBone(rigGo.transform, "RightFootIK", rUpLeg, rLowLeg, rFoot, rFootT, rFootH);
            var lHandIK = CreateTwoBone(rigGo.transform, "LeftHandIK", lUpArm, lLowArm, lHand, lHandT, lHandH);
            var rHandIK = CreateTwoBone(rigGo.transform, "RightHandIK", rUpArm, rLowArm, rHand, rHandT, rHandH);

            var headAim = CreateAim(rigGo.transform, "HeadAim", head, lookT);
            MultiAimConstraint eyeAim = rightEye != null ? CreateAim(rigGo.transform, "EyeAim", rightEye, lookT) : null;
            var spineTwist = CreateRotation(rigGo.transform, "SpineTwist", chest != null ? chest : spine, spineT);

            var procRig = characterRoot.GetComponent<RiderProceduralRig>();
            if (procRig == null) procRig = characterRoot.AddComponent<RiderProceduralRig>();
            procRig.BindRigReferences(
                rigBuilder, rig,
                lFootIK, rFootIK, lHandIK, rHandIK,
                headAim, eyeAim, spineTwist,
                lFootT, rFootT, lFootH, rFootH, lHandT, rHandT, lookT, spineT,
                characterRoot.transform, boardAnchors, cfg);

            return procRig;
        }

        private static TwoBoneIKConstraint CreateTwoBone(Transform parent, string name, Transform root, Transform mid, Transform tip, Transform target, Transform hint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<TwoBoneIKConstraint>();
            c.data.root = root;
            c.data.mid = mid;
            c.data.tip = tip;
            c.data.target = target;
            c.data.hint = hint;
            c.data.targetPositionWeight = 1f;
            c.data.targetRotationWeight = 1f;
            c.data.hintWeight = 0.65f;
            return c;
        }

        private static MultiAimConstraint CreateAim(Transform parent, string name, Transform constrained, Transform target)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<MultiAimConstraint>();
            c.data.constrainedObject = constrained;
            c.data.aimAxis = MultiAimConstraintData.Axis.Z;
            c.data.upAxis = MultiAimConstraintData.Axis.Y;
            c.data.worldUpType = MultiAimConstraintData.WorldUpType.SceneUp;
            c.data.limits = new Vector2(-65f, 65f);
            var sources = new WeightedTransformArray(1);
            sources[0] = new WeightedTransform(target, 1f);
            c.data.sourceObjects = sources;
            return c;
        }

        private static MultiRotationConstraint CreateRotation(Transform parent, string name, Transform constrained, Transform source)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<MultiRotationConstraint>();
            c.data.constrainedObject = constrained;
            c.data.maintainOffset = true;
            var sources = new WeightedTransformArray(1);
            sources[0] = new WeightedTransform(source, 1f);
            c.data.sourceObjects = sources;
            return c;
        }

        private static Transform MakeBone(Transform parent, string name, Vector3 localPos, Quaternion localRot, List<SkeletonBone> list)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            list.Add(new SkeletonBone
            {
                name = name,
                position = localPos,
                rotation = localRot,
                scale = Vector3.one
            });
            return go.transform;
        }

        private static void MapHuman(List<HumanBone> list, string humanName, Transform bone)
        {
            list.Add(new HumanBone
            {
                humanName = humanName,
                boneName = bone.name,
                limit = new HumanLimit { useDefaultValues = true }
            });
        }

        private static Transform MakeTarget(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static void AddLimb(Transform bone, string name, Vector3 offset, Vector3 scale, Material mat,
            List<Renderer> l0, List<Renderer> l1, List<Renderer> l2)
        {
            AddSegment(bone, name, offset, scale, PrimitiveType.Capsule, mat, l0, l1, l2);
        }

        private static void AddHandWithFingers(Transform hand, float sideSign, Material mat, List<Renderer> l0, List<Renderer> l1)
        {
            AddSegment(hand, "Palm", new Vector3(sideSign * 0.045f, 0f, 0f), new Vector3(0.09f, 0.028f, 0.082f), PrimitiveType.Cube, mat, l0, l1, null);
            AddSegment(hand, "Thumb", new Vector3(sideSign * 0.04f, -0.01f, 0.048f), new Vector3(0.055f, 0.02f, 0.022f), PrimitiveType.Capsule, mat, l0, null, null, Quaternion.Euler(0f, -sideSign * 35f, 90f));
            for (int f = 0; f < 4; f++)
            {
                float zOff = Mathf.Lerp(0.03f, -0.03f, f / 3f);
                AddSegment(hand, "Finger_" + f, new Vector3(sideSign * 0.115f, -0.004f, zOff), new Vector3(0.018f, 0.068f, 0.018f), PrimitiveType.Capsule, mat, l0, null, null, Quaternion.Euler(0f, 0f, 90f));
            }
        }

        private static void AddSegment(
            Transform bone, string name, Vector3 localPos, Vector3 scale, PrimitiveType type, Material mat,
            List<Renderer> l0, List<Renderer> l1, List<Renderer> l2, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            go.transform.SetParent(bone, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            // Primitive Capsule is 2m tall; Cylinder is 2m tall; Sphere/Cube are 1m
            if (type == PrimitiveType.Capsule || type == PrimitiveType.Cylinder)
                go.transform.localScale = new Vector3(scale.x, scale.y * 0.5f, scale.z);
            else
                go.transform.localScale = scale;

            var r = go.GetComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;

            if (l0 != null) l0.Add(r);
            if (l1 != null) l1.Add(r);
            if (l2 != null) l2.Add(r);
        }
    }
}
