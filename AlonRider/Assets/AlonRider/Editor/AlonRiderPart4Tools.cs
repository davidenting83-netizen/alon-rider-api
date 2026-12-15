using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using AlonRider.Game;
using AlonRider.Ocean;
using AlonRider.Rider;

namespace AlonRider.EditorTools
{
    /// <summary>
    /// Part 4 Editor tooling:
    /// 1. Create RiderVisualConfig, surfboard mesh asset, and Part 4 URP materials
    /// 2. Build AR_RiderCharacter prefab (7.5-head Humanoid Avatar + Surfboard + Animation Rigging + SpringBones + Leash + BlobShadow)
    /// 3. Build Part4_CharacterTest.unity (and optionally upgrade Part3_Game.unity)
    /// 4. Bind any custom imported Humanoid FBX to the Alon Rider surf rig
    /// </summary>
    public static class AlonRiderPart4Tools
    {
        private const string ConfigPath = AlonRiderPart1Assets.Configs + "/RiderVisualConfig.asset";
        private const string ArtFolder = AlonRiderProjectSetup.Root + "/Art";
        private const string PrefabsFolder = AlonRiderProjectSetup.Root + "/Prefabs";
        private const string MatsFolder = AlonRiderPart1Assets.Materials;

        private const string SurfboardMeshPath = ArtFolder + "/AR_Surfboard.asset";
        private const string CharacterPrefabPath = PrefabsFolder + "/AR_RiderCharacter.prefab";
        private const string Part3Scene = AlonRiderProjectSetup.Root + "/Scenes/Part3_Game.unity";
        private const string Part2Scene = AlonRiderProjectSetup.Root + "/Scenes/Part2_RiderTest.unity";
        private const string Part4Scene = AlonRiderProjectSetup.Root + "/Scenes/Part4_CharacterTest.unity";

        [MenuItem("Alon Rider/Part 4/1 Create Visual Config & Materials", priority = 41)]
        public static void CreateAssetsMenu()
        {
            EnsureAssets(out _, out _, out _, out _, out _, out _, out _, out _, out _, out _, out _);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AlonRider] Part 4 configs, surfboard mesh, materials, and AnimatorController ready.");
        }

        [MenuItem("Alon Rider/Part 4/2 Build Character & Surfboard Prefab", priority = 42)]
        public static GameObject BuildCharacterPrefabMenu()
        {
            GameObject prefab = BuildCharacterPrefab();
            Selection.activeObject = prefab;
            Debug.Log("[AlonRider] Built Part 4 character prefab at " + CharacterPrefabPath);
            return prefab;
        }

        [MenuItem("Alon Rider/Part 4/3 Build Part 4 Character Scene", priority = 43)]
        public static void BuildCharacterSceneMenu()
        {
            GameObject prefab = BuildCharacterPrefab();
            if (prefab == null) return;

            string sourceScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Part3Scene) != null ? Part3Scene : Part2Scene;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(sourceScene) == null)
            {
                AlonRiderPart2Tools.BuildRiderScene();
                sourceScene = Part2Scene;
            }

            var scene = EditorSceneManager.OpenScene(sourceScene, OpenSceneMode.Single);
            var controller = Object.FindFirstObjectByType<RiderController>();
            var view = Object.FindFirstObjectByType<RiderView>();
            if (controller == null || view == null)
            {
                Debug.LogError("[AlonRider] Scene is missing RiderController or RiderView.");
                return;
            }

            // Remove old placeholder visual children on Deck if any
            if (view.Deck != null)
            {
                for (int i = view.Deck.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(view.Deck.GetChild(i).gameObject);
            }
            var oldPlaceholder = view.GetComponent<RiderPlaceholder>();
            if (oldPlaceholder != null) Object.DestroyImmediate(oldPlaceholder);

            var existingAnim = view.GetComponentInChildren<RiderAnimator>(true);
            if (existingAnim != null) Object.DestroyImmediate(existingAnim.gameObject);

            // Instantiate character prefab cleanly under view
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, view.transform);
            instance.name = "RiderCharacter";

            Transform boardT = instance.transform.Find("RiderBoard");
            Transform deckT = boardT != null ? boardT.Find("Deck") : null;
            var anim = instance.GetComponent<RiderAnimator>();
            Wire(anim, "rider", controller);
            Wire(anim, "view", view);
            view.SetCharacterAnimator(anim, boardT, deckT);
            Wire(view, "characterAnimator", anim);
            if (boardT != null) Wire(view, "board", boardT);
            if (deckT != null) Wire(view, "deck", deckT);
            SetBool(view, "buildPlaceholder", false);

            var gm = Object.FindFirstObjectByType<GameManager>();
            if (gm != null) Wire(gm, "view", view);

            var cam = Object.FindFirstObjectByType<RiderTestCamera>();
            if (cam != null) Wire(cam, "view", view);

            EditorSceneManager.SaveScene(scene, Part4Scene);
            Debug.Log("[AlonRider] Saved " + Part4Scene + ". Press Play to inspect the realistic 7.5-head surfer, IK, wet shader, and spring bones.");
        }

        [MenuItem("Alon Rider/Part 4/4 Bind Selected Humanoid FBX To Surf Rig", priority = 44)]
        public static void BindSelectedHumanoidMenu()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                Debug.LogWarning("[AlonRider] Select a Humanoid character instance in the Hierarchy first.");
                return;
            }
            var anim = selected.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman || anim.avatar == null)
            {
                Debug.LogError("[AlonRider] Selected object does not have a valid Humanoid Animator/Avatar. Check Import Settings -> Rig -> Humanoid.");
                return;
            }

            EnsureAssets(out RiderVisualConfig cfg, out _, out _, out _, out _, out _, out _, out _, out _, out _, out AnimatorController ctrl);
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;

            Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform lEye = anim.GetBoneTransform(HumanBodyBones.LeftEye);
            Transform rEye = anim.GetBoneTransform(HumanBodyBones.RightEye);
            Transform lUpLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform lLowLeg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rUpLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform rLowLeg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lUpArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform lLowArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rUpArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform rLowArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);

            var anchors = Object.FindFirstObjectByType<SurfboardAnchors>();
            if (anchors == null)
                Debug.LogWarning("[AlonRider] No SurfboardAnchors found in open scene. Place the Humanoid inside AR_RiderCharacter/RiderBoard/Deck or assign boardAnchors on RiderProceduralRig.");

            RiderProceduralRig rig = RiderProceduralHumanoid.BuildAnimationRigging(
                anim.gameObject, cfg, anchors,
                spine, chest, head, lEye, rEye,
                lUpLeg, lLowLeg, lFoot, rUpLeg, rLowLeg, rFoot,
                lUpArm, lLowArm, lHand, rUpArm, rLowArm, rHand);

            EditorUtility.SetDirty(anim.gameObject);
            Debug.Log("[AlonRider] Bound Animation Rigging + AR_Rider.controller onto Humanoid '" + anim.name + "'. Assign hair/shorts bones on SpringBoneChain if present.");
        }

        // ------------------------------------------------------------------ Prefab Builder
        public static GameObject BuildCharacterPrefab()
        {
            EnsureAssets(
                out RiderVisualConfig cfg,
                out Mesh boardMesh,
                out Material skinMat,
                out Material rashMat,
                out Material shortsMat,
                out Material hairMat,
                out Material boardMat,
                out Material stringerMat,
                out Material padMat,
                out Material finsMat,
                out AnimatorController controller);

            Material blobMat = AlonRiderPart1Assets.LoadOrCreateMaterial("AlonRider/BlobShadow", MatsFolder + "/AR_BlobShadow.mat");
            Material leashMat = CreateColorMaterial("Universal Render Pipeline/Lit", MatsFolder + "/AR_Leash.mat", new Color(0.05f, 0.08f, 0.1f, 1f), 0.35f);

            var root = new GameObject("AR_RiderCharacter");
            var riderAnim = root.AddComponent<RiderAnimator>();

            var boardGo = new GameObject("RiderBoard");
            boardGo.transform.SetParent(root.transform, false);
            var deckGo = new GameObject("Deck");
            deckGo.transform.SetParent(boardGo.transform, false);

            // Surfboard mesh + 4 submesh materials
            var boardMeshGo = new GameObject("SurfboardMesh");
            boardMeshGo.transform.SetParent(deckGo.transform, false);
            var mf = boardMeshGo.AddComponent<MeshFilter>();
            mf.sharedMesh = boardMesh;
            var mr = boardMeshGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { boardMat, stringerMat, padMat, finsMat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;

            SurfboardAnchors anchors = SurfboardMeshBuilder.EnsureAnchors(deckGo.transform, cfg);

            // Build 7.5-head Humanoid character under Deck
            RiderProceduralHumanoid.BuildResult charRes = RiderProceduralHumanoid.Build(
                deckGo.transform, cfg, anchors, skinMat, rashMat, shortsMat, hairMat);

            // Save Humanoid Avatar as sub-asset or standalone asset so prefab retains it reliably
            string avatarPath = ArtFolder + "/AR_SurferAvatar.asset";
            var existingAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath);
            if (existingAvatar != null) AssetDatabase.DeleteAsset(avatarPath);
            AssetDatabase.CreateAsset(charRes.avatar, avatarPath);
            charRes.animator.avatar = charRes.avatar;
            charRes.animator.runtimeAnimatorController = controller;

            // Leash LineRenderer
            var leashGo = new GameObject("SurfboardLeash");
            leashGo.transform.SetParent(root.transform, false);
            var lr = leashGo.AddComponent<LineRenderer>();
            lr.sharedMaterial = leashMat;
            var leash = leashGo.AddComponent<RiderLeash>();
            leash.Bind(anchors.leashPlug, charRes.rightFootBone, cfg);

            // Low-Tier BlobShadow quad
            var shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = "BlobShadow";
            Object.DestroyImmediate(shadowGo.GetComponent<Collider>());
            shadowGo.transform.SetParent(root.transform, false);
            shadowGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var shadowRenderer = shadowGo.GetComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial = blobMat;
            shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = false;

            // Collect wettable renderers
            var wetList = new List<Renderer>(charRes.renderers);
            wetList.Add(mr);

            riderAnim.BindReferences(
                cfg, null, null,
                charRes.animator,
                charRes.proceduralRig,
                anchors,
                leash,
                charRes.characterRoot.transform,
                charRes.leftFootBone,
                charRes.rightFootBone,
                shadowRenderer,
                wetList.ToArray());

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CharacterPrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab;
        }

        private static void EnsureAssets(
            out RiderVisualConfig cfg,
            out Mesh boardMesh,
            out Material skinMat,
            out Material rashMat,
            out Material shortsMat,
            out Material hairMat,
            out Material boardMat,
            out Material stringerMat,
            out Material padMat,
            out Material finsMat,
            out AnimatorController controller)
        {
            AlonRiderProjectSetup.EnsureFolders();
            if (!AssetDatabase.IsValidFolder(ArtFolder)) AssetDatabase.CreateFolder(AlonRiderProjectSetup.Root, "Art");
            if (!AssetDatabase.IsValidFolder(PrefabsFolder)) AssetDatabase.CreateFolder(AlonRiderProjectSetup.Root, "Prefabs");

            cfg = AlonRiderPart1Assets.LoadOrCreate<RiderVisualConfig>(ConfigPath, null);

            boardMesh = AssetDatabase.LoadAssetAtPath<Mesh>(SurfboardMeshPath);
            if (boardMesh == null)
            {
                boardMesh = SurfboardMeshBuilder.BuildMesh(cfg);
                AssetDatabase.CreateAsset(boardMesh, SurfboardMeshPath);
            }

            // Character materials (AlonRider/CharacterLit) — yellow identity rashguard (#FFC629)
            skinMat = CreateCharacterMat(MatsFolder + "/AR_RiderSkin.mat", new Color(0.725f, 0.490f, 0.337f, 1f), 0.38f, 0.88f, 0.16f);
            rashMat = CreateCharacterMat(MatsFolder + "/AR_RiderRashguard.mat", new Color(1.0f, 0.776f, 0.161f, 1f), 0.32f, 0.86f, 0.08f);
            shortsMat = CreateCharacterMat(MatsFolder + "/AR_RiderShorts.mat", new Color(0.086f, 0.141f, 0.180f, 1f), 0.25f, 0.82f, 0.04f);
            hairMat = CreateCharacterMat(MatsFolder + "/AR_RiderHair.mat", new Color(0.114f, 0.075f, 0.051f, 1f), 0.22f, 0.78f, 0.03f);

            // Surfboard materials
            boardMat = AlonRiderPart1Assets.LoadOrCreateMaterial("AlonRider/SurfboardLit", MatsFolder + "/AR_SurfboardDeck.mat");
            stringerMat = CreateColorMaterial("AlonRider/SurfboardLit", MatsFolder + "/AR_SurfboardAccent.mat", new Color(0.051f, 0.424f, 0.471f, 1f), 0.84f);
            padMat = CreateColorMaterial("AlonRider/SurfboardLit", MatsFolder + "/AR_SurfboardPad.mat", new Color(0.078f, 0.145f, 0.169f, 1f), 0.22f);
            finsMat = CreateColorMaterial("AlonRider/SurfboardLit", MatsFolder + "/AR_SurfboardFins.mat", new Color(0.043f, 0.231f, 0.271f, 1f), 0.72f);

            controller = AlonRiderPart4ClipBuilder.BuildOrLoadController(false);
        }

        private static Material CreateCharacterMat(string path, Color baseColor, float drySmooth, float wetSmooth, float wrapStrength)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader s = Shader.Find("AlonRider/CharacterLit") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(s) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", drySmooth);
            if (m.HasProperty("_WetSmoothness")) m.SetFloat("_WetSmoothness", wetSmooth);
            if (m.HasProperty("_SubsurfaceStrength")) m.SetFloat("_SubsurfaceStrength", wrapStrength);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material CreateColorMaterial(string shaderName, string path, Color color, float smoothness)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader s = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(s) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void Wire(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[AlonRider] Missing field '" + field + "' on " + target.GetType().Name); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) return;
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
