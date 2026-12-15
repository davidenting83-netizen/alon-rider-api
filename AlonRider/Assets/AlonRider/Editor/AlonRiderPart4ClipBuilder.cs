using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using AlonRider.Rider;

namespace AlonRider.EditorTools
{
    /// <summary>
    /// Generates Humanoid-muscle AnimationClips (compatible with ANY Unity Humanoid Avatar: both the built-in
    /// 7.5-head surfer and any external Asset Store / Blender FBX) and builds AR_Rider.controller with all 13 states
    /// and the StandRide 2D Blend Tree (Lean x Crouch).
    /// </summary>
    public static class AlonRiderPart4ClipBuilder
    {
        public const string ArtFolder = AlonRiderProjectSetup.Root + "/Art";
        public const string ClipsFolder = ArtFolder + "/Animations";
        public const string ControllerPath = ArtFolder + "/AR_Rider.controller";

        public static AnimatorController BuildOrLoadController(bool forceRebuild = false)
        {
            EnsureClipFolders();

            if (!forceRebuild)
            {
                var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                if (existing != null) return existing;
            }

            // Build all Humanoid Muscle clips
            var clipUpright = CreatePoseClip("AR_Stand_Upright", true, PoseSpec.Upright);
            var clipCrouch = CreatePoseClip("AR_Stand_Crouch", true, PoseSpec.Crouch);
            var clipCarveL = CreatePoseClip("AR_Stand_CarveLeft", true, PoseSpec.CarveLeft);
            var clipCarveR = CreatePoseClip("AR_Stand_CarveRight", true, PoseSpec.CarveRight);
            var clipDeepL = CreatePoseClip("AR_Stand_DeepLeft", true, PoseSpec.DeepLeft);
            var clipDeepR = CreatePoseClip("AR_Stand_DeepRight", true, PoseSpec.DeepRight);

            var clipTube = CreatePoseClip("AR_TubeCrouch", true, PoseSpec.TubeCrouch);
            var clipAir = CreatePoseClip("AR_AirTuck", true, PoseSpec.AirTuck);
            var clipGrab = CreatePoseClip("AR_Grab", true, PoseSpec.Grab);
            var clipBackflip = CreatePoseClip("AR_BackflipTuck", true, PoseSpec.BackflipTuck);
            var clipAbsorb = CreatePoseClip("AR_AbsorbLanding", false, PoseSpec.AbsorbLanding);
            var clipStumble = CreatePoseClip("AR_SketchyStumble", true, PoseSpec.SketchyStumble);
            var clipBail = CreatePoseClip("AR_Bail", true, PoseSpec.Bail);

            var clipIdle = CreatePoseClip("AR_IdleOnBoard", true, PoseSpec.IdleOnBoard);
            var clipPaddle = CreatePoseClip("AR_PronePaddle", true, PoseSpec.PronePaddle);
            var clipPopUp = CreatePoseClip("AR_PopUp", false, PoseSpec.PopUp);
            var clipSwim = CreatePoseClip("AR_Swim", true, PoseSpec.Swim);
            var clipLeash = CreatePoseClip("AR_LeashPull", true, PoseSpec.LeashPull);

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            // Parameters
            controller.AddParameter("Crouch", AnimatorControllerParameterType.Float);
            controller.AddParameter("Lean", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
            controller.AddParameter("BigAir", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Grab", AnimatorControllerParameterType.Bool);
            controller.AddParameter("InTube", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Backflip", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Absorb", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Stumble", AnimatorControllerParameterType.Float);
            controller.AddParameter("Bail", AnimatorControllerParameterType.Bool);
            controller.AddParameter("PoseOverride", AnimatorControllerParameterType.Int);
            controller.AddParameter("Goofy", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalVel", AnimatorControllerParameterType.Float);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // 1. StandRide 2D Blend Tree (Lean x Crouch)
            AnimatorState standState = controller.CreateBlendTreeInController("StandRide", out BlendTree standTree, 0);
            standTree.name = "StandRideBlendTree";
            standTree.blendType = BlendTreeType.FreeformDirectional2D;
            standTree.blendParameter = "Lean";
            standTree.blendParameterY = "Crouch";
            standTree.AddChild(clipUpright, new Vector2(0f, 0f));
            standTree.AddChild(clipCrouch, new Vector2(0f, 1f));
            standTree.AddChild(clipCarveL, new Vector2(-1f, 0.25f));
            standTree.AddChild(clipCarveR, new Vector2(1f, 0.25f));
            standTree.AddChild(clipDeepL, new Vector2(-1f, 0.9f));
            standTree.AddChild(clipDeepR, new Vector2(1f, 0.9f));
            sm.defaultState = standState;

            // 2. Remaining 12 States
            AnimatorState tubeState = AddState(sm, "TubeCrouch", clipTube);
            AnimatorState airState = AddState(sm, "AirTuck", clipAir);
            AnimatorState grabState = AddState(sm, "Grab", clipGrab);
            AnimatorState backflipState = AddState(sm, "BackflipTuck", clipBackflip);
            AnimatorState absorbState = AddState(sm, "AbsorbLanding", clipAbsorb);
            AnimatorState stumbleState = AddState(sm, "SketchyStumble", clipStumble);
            AnimatorState bailState = AddState(sm, "Bail", clipBail);

            AnimatorState idleState = AddState(sm, "IdleOnBoard", clipIdle);
            AnimatorState paddleState = AddState(sm, "PronePaddle", clipPaddle);
            AnimatorState popUpState = AddState(sm, "PopUp", clipPopUp);
            AnimatorState swimState = AddState(sm, "Swim", clipSwim);
            AnimatorState leashState = AddState(sm, "LeashPull", clipLeash);

            // Transitions from StandRide
            AddBoolTrans(standState, tubeState, "InTube", true, 0.16f);
            AddBoolTrans(tubeState, standState, "InTube", false, 0.18f);

            AddBoolTrans(standState, airState, "Airborne", true, 0.10f);
            AddBoolTrans(tubeState, airState, "Airborne", true, 0.10f);
            AddBoolTrans(airState, standState, "Airborne", false, 0.14f);

            AddBoolTrans(airState, grabState, "Grab", true, 0.10f);
            AddBoolTrans(grabState, airState, "Grab", false, 0.12f);
            AddBoolTrans(grabState, standState, "Airborne", false, 0.12f);

            AddBoolTrans(airState, backflipState, "Backflip", true, 0.08f);
            AddBoolTrans(grabState, backflipState, "Backflip", true, 0.08f);
            var flipOverrideIn = sm.AddAnyStateTransition(backflipState);
            flipOverrideIn.hasExitTime = false;
            flipOverrideIn.duration = 0.08f;
            flipOverrideIn.canTransitionToSelf = false;
            flipOverrideIn.AddCondition(AnimatorConditionMode.Equals, (int)RiderPoseOverride.BackflipTuck, "PoseOverride");

            var flipToAir = backflipState.AddTransition(airState);
            flipToAir.hasExitTime = false;
            flipToAir.duration = 0.12f;
            flipToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Backflip");
            flipToAir.AddCondition(AnimatorConditionMode.NotEqual, (int)RiderPoseOverride.BackflipTuck, "PoseOverride");

            var flipToStand = backflipState.AddTransition(standState);
            flipToStand.hasExitTime = false;
            flipToStand.duration = 0.12f;
            flipToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");
            flipToStand.AddCondition(AnimatorConditionMode.NotEqual, (int)RiderPoseOverride.BackflipTuck, "PoseOverride");

            // AbsorbLanding trigger
            var absorbIn = sm.AddAnyStateTransition(absorbState);
            absorbIn.hasExitTime = false;
            absorbIn.duration = 0.06f;
            absorbIn.canTransitionToSelf = false;
            absorbIn.AddCondition(AnimatorConditionMode.If, 0f, "Absorb");
            absorbIn.AddCondition(AnimatorConditionMode.IfNot, 0f, "Bail");
            absorbIn.AddCondition(AnimatorConditionMode.Equals, 0f, "PoseOverride");

            var absorbOut = absorbState.AddTransition(standState);
            absorbOut.hasExitTime = true;
            absorbOut.exitTime = 0.85f;
            absorbOut.duration = 0.16f;

            // SketchyStumble
            var stumIn = standState.AddTransition(stumbleState);
            stumIn.hasExitTime = false;
            stumIn.duration = 0.12f;
            stumIn.AddCondition(AnimatorConditionMode.Greater, 0.45f, "Stumble");

            var stumOut = stumbleState.AddTransition(standState);
            stumOut.hasExitTime = false;
            stumOut.duration = 0.18f;
            stumOut.AddCondition(AnimatorConditionMode.Less, 0.25f, "Stumble");

            // Bail (AnyState -> Bail, Bail -> StandRide on respawn)
            var bailIn = sm.AddAnyStateTransition(bailState);
            bailIn.hasExitTime = false;
            bailIn.duration = 0.08f;
            bailIn.canTransitionToSelf = false;
            bailIn.AddCondition(AnimatorConditionMode.If, 0f, "Bail");
            bailIn.AddCondition(AnimatorConditionMode.Equals, 0f, "PoseOverride");

            var bailOut = bailState.AddTransition(standState);
            bailOut.hasExitTime = false;
            bailOut.duration = 0.15f;
            bailOut.AddCondition(AnimatorConditionMode.IfNot, 0f, "Bail");
            bailOut.AddCondition(AnimatorConditionMode.Equals, 0f, "PoseOverride");

            // Part 5 / 6 PoseOverrides (1 IdleOnBoard, 2 PronePaddle, 3 PopUp, 4 Swim, 5 LeashPull)
            AddOverrideTrans(sm, idleState, standState, (int)RiderPoseOverride.IdleOnBoard);
            AddOverrideTrans(sm, paddleState, standState, (int)RiderPoseOverride.PronePaddle);
            AddOverrideTrans(sm, popUpState, standState, (int)RiderPoseOverride.PopUp);
            AddOverrideTrans(sm, swimState, standState, (int)RiderPoseOverride.Swim);
            AddOverrideTrans(sm, leashState, standState, (int)RiderPoseOverride.LeashPull);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip)
        {
            AnimatorState st = sm.AddState(name);
            st.motion = clip;
            return st;
        }

        private static void AddBoolTrans(AnimatorState from, AnimatorState to, string param, bool value, float duration)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
        }

        private static void AddOverrideTrans(AnimatorStateMachine sm, AnimatorState target, AnimatorState fallback, int id)
        {
            var enter = sm.AddAnyStateTransition(target);
            enter.hasExitTime = false;
            enter.duration = 0.14f;
            enter.canTransitionToSelf = false;
            enter.AddCondition(AnimatorConditionMode.Equals, id, "PoseOverride");

            var exit = target.AddTransition(fallback);
            exit.hasExitTime = false;
            exit.duration = 0.15f;
            exit.AddCondition(AnimatorConditionMode.NotEqual, id, "PoseOverride");
        }

        private static void EnsureClipFolders()
        {
            if (!AssetDatabase.IsValidFolder(ArtFolder))
                AssetDatabase.CreateFolder(AlonRiderProjectSetup.Root, "Art");
            if (!AssetDatabase.IsValidFolder(ClipsFolder))
                AssetDatabase.CreateFolder(ArtFolder, "Animations");
        }

        private enum PoseSpec
        {
            Upright, Crouch, CarveLeft, CarveRight, DeepLeft, DeepRight,
            TubeCrouch, AirTuck, Grab, BackflipTuck, AbsorbLanding, SketchyStumble, Bail,
            IdleOnBoard, PronePaddle, PopUp, Swim, LeashPull
        }

        private static AnimationClip CreatePoseClip(string clipName, bool loop, PoseSpec spec)
        {
            string path = ClipsFolder + "/" + clipName + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);

            var clip = new AnimationClip { name = clipName, frameRate = 30f };
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            float len = spec == PoseSpec.PopUp ? 0.65f : (spec == PoseSpec.AbsorbLanding ? 0.35f : 1.0f);

            // Base surf orientation: body rotated sideways (~70 deg) so hips face board rail (+X), head looks +Z
            float rootHeight = 0.90f;
            float spineFB = -0.15f;
            float spineTwist = -0.45f;
            float chestFB = -0.12f;
            float kneeBend = -0.32f;
            float hipBend = 0.36f;
            float armL = 0.35f;
            float armR = 0.35f;
            float armOsc = 0f;
            float legOsc = 0f;
            float rootPitch = 0f;

            switch (spec)
            {
                case PoseSpec.Upright:
                    rootHeight = 0.92f; spineFB = -0.10f; hipBend = 0.24f; kneeBend = -0.22f; break;
                case PoseSpec.Crouch:
                    rootHeight = 0.66f; spineFB = -0.42f; chestFB = -0.32f; hipBend = 0.72f; kneeBend = -0.78f; break;
                case PoseSpec.CarveLeft:
                    rootHeight = 0.80f; spineTwist = -0.65f; hipBend = 0.44f; kneeBend = -0.45f; armL = 0.55f; armR = 0.25f; break;
                case PoseSpec.CarveRight:
                    rootHeight = 0.80f; spineTwist = -0.20f; hipBend = 0.44f; kneeBend = -0.45f; armL = 0.25f; armR = 0.55f; break;
                case PoseSpec.DeepLeft:
                    rootHeight = 0.64f; spineFB = -0.46f; spineTwist = -0.75f; hipBend = 0.75f; kneeBend = -0.82f; armL = 0.68f; break;
                case PoseSpec.DeepRight:
                    rootHeight = 0.64f; spineFB = -0.46f; spineTwist = -0.12f; hipBend = 0.75f; kneeBend = -0.82f; armR = 0.68f; break;
                case PoseSpec.TubeCrouch:
                    rootHeight = 0.56f; spineFB = -0.62f; chestFB = -0.45f; hipBend = 0.88f; kneeBend = -0.92f; armR = 0.75f; break;
                case PoseSpec.AirTuck:
                    rootHeight = 0.74f; spineFB = -0.40f; hipBend = 0.82f; kneeBend = -0.85f; armL = 0.52f; armR = 0.52f; break;
                case PoseSpec.Grab:
                    rootHeight = 0.66f; spineFB = -0.52f; hipBend = 0.86f; kneeBend = -0.88f; armR = 0.82f; break;
                case PoseSpec.BackflipTuck:
                    rootHeight = 0.68f; spineFB = -0.65f; chestFB = -0.55f; hipBend = 0.95f; kneeBend = -0.95f; armL = 0.75f; armR = 0.75f; break;
                case PoseSpec.AbsorbLanding:
                    rootHeight = 0.60f; spineFB = -0.50f; hipBend = 0.84f; kneeBend = -0.88f; break;
                case PoseSpec.SketchyStumble:
                    rootHeight = 0.78f; spineFB = -0.18f; hipBend = 0.48f; kneeBend = -0.52f; armOsc = 0.45f; break;
                case PoseSpec.Bail:
                    rootHeight = 0.88f; spineFB = 0.22f; hipBend = -0.25f; kneeBend = -0.35f; armOsc = 0.65f; legOsc = 0.55f; break;
                case PoseSpec.IdleOnBoard:
                    rootHeight = 0.52f; spineFB = -0.05f; hipBend = 0.92f; kneeBend = -0.82f; armL = 0.18f; armR = 0.18f; break;
                case PoseSpec.PronePaddle:
                    rootHeight = 0.20f; rootPitch = 82f; spineFB = 0.25f; hipBend = -0.05f; kneeBend = -0.10f; armOsc = 0.75f; break;
                case PoseSpec.PopUp:
                    rootHeight = 0.55f; rootPitch = 30f; spineFB = -0.35f; hipBend = 0.65f; kneeBend = -0.70f; break;
                case PoseSpec.Swim:
                    rootHeight = 0.35f; rootPitch = 70f; spineFB = 0.15f; armOsc = 0.8f; legOsc = 0.6f; break;
                case PoseSpec.LeashPull:
                    rootHeight = 0.48f; rootPitch = 40f; spineFB = -0.20f; armL = 0.85f; armOsc = 0.25f; break;
            }

            SetConstOrWave(clip, "RootT.y", rootHeight, 0.012f, len);
            if (Mathf.Abs(rootPitch) > 0.1f)
            {
                Quaternion rq = Quaternion.Euler(rootPitch, 0f, 0f);
                SetConst(clip, "RootQ.x", rq.x, len);
                SetConst(clip, "RootQ.y", rq.y, len);
                SetConst(clip, "RootQ.z", rq.z, len);
                SetConst(clip, "RootQ.w", rq.w, len);
            }
            else
            {
                Quaternion rq = Quaternion.Euler(0f, -65f, 0f);
                SetConst(clip, "RootQ.x", rq.x, len);
                SetConst(clip, "RootQ.y", rq.y, len);
                SetConst(clip, "RootQ.z", rq.z, len);
                SetConst(clip, "RootQ.w", rq.w, len);
            }

            SetConst(clip, "Spine Front-Back", spineFB, len);
            SetConst(clip, "Spine Twist Left-Right", spineTwist, len);
            SetConst(clip, "Chest Front-Back", chestFB, len);

            SetConstOrWave(clip, "Left Upper Leg Front-Back", hipBend, legOsc, len);
            SetConstOrWave(clip, "Right Upper Leg Front-Back", hipBend, -legOsc, len);
            SetConst(clip, "Left Lower Leg Stretch", kneeBend, len);
            SetConst(clip, "Right Lower Leg Stretch", kneeBend, len);

            SetConstOrWave(clip, "Left Arm Down-Up", armL, armOsc, len);
            SetConstOrWave(clip, "Right Arm Down-Up", armR, -armOsc, len);
            SetConst(clip, "Left Forearm Stretch", 0.35f, len);
            SetConst(clip, "Right Forearm Stretch", 0.35f, len);
            SetConst(clip, "Head Nod Down-Up", 0.15f, len);

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static void SetConst(AnimationClip clip, string muscle, float value, float len)
        {
            if (!IsValidProperty(muscle)) return;
            var curve = new AnimationCurve(new Keyframe(0f, value), new Keyframe(len, value));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
        }

        private static void SetConstOrWave(AnimationClip clip, string muscle, float baseVal, float amp, float len)
        {
            if (!IsValidProperty(muscle)) return;
            if (Mathf.Abs(amp) < 1e-4f) { SetConst(clip, muscle, baseVal, len); return; }
            var curve = new AnimationCurve(
                new Keyframe(0f, baseVal),
                new Keyframe(len * 0.25f, baseVal + amp),
                new Keyframe(len * 0.5f, baseVal),
                new Keyframe(len * 0.75f, baseVal - amp),
                new Keyframe(len, baseVal));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
        }

        private static bool IsValidProperty(string name)
        {
            if (name.StartsWith("RootT.") || name.StartsWith("RootQ.")) return true;
            return Array.IndexOf(HumanTrait.MuscleName, name) >= 0;
        }
    }
}
