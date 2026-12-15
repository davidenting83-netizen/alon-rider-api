using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using AlonRider.Game;
using AlonRider.Ocean;
using AlonRider.Rider;

namespace AlonRider.EditorTools
{
    /// <summary>
    /// Part 5 Editor tooling:
    /// 1. Create RecoveryConfig asset + URP Underwater VolumeProfile asset
    /// 2. Upgrade AR_RiderCharacter prefab with ConfigurableJoint RiderRagdoll
    /// 3. Build Part5_RecoveryTest.unity with full recovery state machine, URP underwater volume, and AudioLowPassFilter
    /// </summary>
    public static class AlonRiderPart5Tools
    {
        private const string RecoveryConfigPath = AlonRiderPart1Assets.Configs + "/RecoveryConfig.asset";
        private const string UnderwaterProfilePath = AlonRiderProjectSetup.Root + "/Art/AR_UnderwaterProfile.asset";
        private const string CharacterPrefabPath = AlonRiderProjectSetup.Root + "/Prefabs/AR_RiderCharacter.prefab";
        private const string Part4Scene = AlonRiderProjectSetup.Root + "/Scenes/Part4_CharacterTest.unity";
        private const string Part5Scene = AlonRiderProjectSetup.Root + "/Scenes/Part5_RecoveryTest.unity";

        [MenuItem("Alon Rider/Part 5/1 Create Recovery Config & Underwater Profile", priority = 51)]
        public static void CreateAssetsMenu()
        {
            EnsureAssets(out RecoveryConfig cfg, out VolumeProfile profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = cfg;
            Debug.Log("[AlonRider] Part 5 RecoveryConfig & AR_UnderwaterProfile ready (" + cfg.name + ", " + profile.name + ").");
        }

        [MenuItem("Alon Rider/Part 5/2 Upgrade Character Prefab With Ragdoll", priority = 52)]
        public static GameObject UpgradeCharacterPrefabMenu()
        {
            EnsureAssets(out RecoveryConfig cfg, out _);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPrefabPath) == null)
                AlonRiderPart4Tools.BuildCharacterPrefab();

            GameObject contents = PrefabUtility.LoadPrefabContents(CharacterPrefabPath);
            if (contents == null)
            {
                Debug.LogError("[AlonRider] Could not load " + CharacterPrefabPath);
                return null;
            }

            try
            {
                var anim = contents.GetComponentInChildren<Animator>(true);
                if (anim == null || !anim.isHuman)
                {
                    Debug.LogError("[AlonRider] AR_RiderCharacter prefab is missing a Humanoid Animator.");
                    return null;
                }

                var ragdoll = anim.GetComponent<RiderRagdoll>();
                if (ragdoll == null) ragdoll = anim.gameObject.AddComponent<RiderRagdoll>();
                ragdoll.EnsureBuilt(anim, cfg);

                var leash = contents.GetComponentInChildren<RiderLeash>(true);
                if (leash != null) Wire(leash, "recoveryConfig", cfg);

                PrefabUtility.SaveAsPrefabAsset(contents, CharacterPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            AssetDatabase.SaveAssets();
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPrefabPath);
            Selection.activeObject = saved;
            Debug.Log("[AlonRider] Upgraded AR_RiderCharacter prefab with ConfigurableJoint RiderRagdoll.");
            return saved;
        }

        [MenuItem("Alon Rider/Part 5/3 Build Part 5 Recovery Scene", priority = 53)]
        public static void BuildRecoverySceneMenu()
        {
            EnsureAssets(out RecoveryConfig cfg, out VolumeProfile profile);
            GameObject prefab = UpgradeCharacterPrefabMenu();
            if (prefab == null) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Part4Scene) == null)
                AlonRiderPart4Tools.BuildCharacterSceneMenu();

            var scene = EditorSceneManager.OpenScene(Part4Scene, OpenSceneMode.Single);
            var controller = Object.FindFirstObjectByType<RiderController>();
            var view = Object.FindFirstObjectByType<RiderView>();
            var waves = Object.FindFirstObjectByType<WaveManager>();
            var camRig = Object.FindFirstObjectByType<RiderTestCamera>();
            var gm = Object.FindFirstObjectByType<GameManager>();

            if (controller == null || view == null || waves == null)
            {
                Debug.LogError("[AlonRider] Part 4 scene is missing RiderController, RiderView, or WaveManager.");
                return;
            }

            // Refresh RiderCharacter instance from upgraded prefab so Ragdoll components are baked in
            var oldAnim = view.GetComponentInChildren<RiderAnimator>(true);
            if (oldAnim != null) Object.DestroyImmediate(oldAnim.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, view.transform);
            instance.name = "RiderCharacter";

            Transform boardT = instance.transform.Find("RiderBoard");
            Transform deckT = boardT != null ? boardT.Find("Deck") : null;
            var anim = instance.GetComponent<RiderAnimator>();
            var ragdoll = instance.GetComponentInChildren<RiderRagdoll>(true);
            var leash = instance.GetComponentInChildren<RiderLeash>(true);

            Wire(anim, "rider", controller);
            Wire(anim, "view", view);
            view.SetCharacterAnimator(anim, boardT, deckT);
            Wire(view, "characterAnimator", anim);
            if (boardT != null) Wire(view, "board", boardT);
            if (deckT != null) Wire(view, "deck", deckT);

            // Configure camera URP Post-Processing + AudioLowPassFilter
            Camera mainCam = camRig != null ? camRig.GetComponent<Camera>() : Camera.main;
            AudioLowPassFilter lowPass = null;
            if (mainCam != null)
            {
                var urpData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (urpData == null) urpData = mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                urpData.renderPostProcessing = true;

                lowPass = mainCam.GetComponent<AudioLowPassFilter>();
                if (lowPass == null) lowPass = mainCam.gameObject.AddComponent<AudioLowPassFilter>();
                lowPass.cutoffFrequency = cfg.aboveWaterLowPassHz;
                lowPass.lowpassResonanceQ = 1f;
            }

            // Global URP Underwater Volume (weight driven smoothly by RecoveryUnderwaterFx)
            Volume vol = null;
            var existingVolGo = GameObject.Find("UnderwaterVolume");
            if (existingVolGo == null)
            {
                existingVolGo = new GameObject("UnderwaterVolume");
                vol = existingVolGo.AddComponent<Volume>();
            }
            else
            {
                vol = existingVolGo.GetComponent<Volume>() ?? existingVolGo.AddComponent<Volume>();
            }
            vol.isGlobal = true;
            vol.priority = 5f;
            vol.weight = 0f;
            vol.sharedProfile = profile;

            // RecoveryController + RecoveryUnderwaterFx
            var existingRec = Object.FindFirstObjectByType<RecoveryController>();
            GameObject recGo = existingRec != null ? existingRec.gameObject : new GameObject("Recovery");
            var rec = existingRec != null ? existingRec : recGo.AddComponent<RecoveryController>();
            var fx = recGo.GetComponent<RecoveryUnderwaterFx>() ?? recGo.AddComponent<RecoveryUnderwaterFx>();

            Wire(fx, "config", cfg);
            Wire(fx, "underwaterVolume", vol);
            if (lowPass != null) Wire(fx, "lowPassFilter", lowPass);

            Wire(rec, "config", cfg);
            Wire(rec, "rider", controller);
            Wire(rec, "view", view);
            Wire(rec, "waves", waves);
            Wire(rec, "riderAnimator", anim);
            Wire(rec, "ragdoll", ragdoll);
            Wire(rec, "leash", leash);
            Wire(rec, "underwaterFx", fx);

            if (camRig != null)
            {
                Wire(camRig, "view", view);
                Wire(camRig, "recovery", rec);
            }

            if (gm != null)
            {
                Wire(gm, "view", view);
                Wire(gm, "recovery", rec);
            }

            EditorSceneManager.SaveScene(scene, Part5Scene);
            Selection.activeGameObject = recGo;
            Debug.Log("[AlonRider] Saved " + Part5Scene + ". Press Play in Chill or Score mode and fall intentionally to test the full wipeout -> ragdoll -> underwater -> leash pull -> mount -> paddle -> wave catch -> pop-up cycle!");
        }

        private static void EnsureAssets(out RecoveryConfig cfg, out VolumeProfile profile)
        {
            AlonRiderProjectSetup.EnsureFolders();
            string artFolder = AlonRiderProjectSetup.Root + "/Art";
            if (!AssetDatabase.IsValidFolder(artFolder)) AssetDatabase.CreateFolder(AlonRiderProjectSetup.Root, "Art");

            cfg = AlonRiderPart1Assets.LoadOrCreate<RecoveryConfig>(RecoveryConfigPath, null);

            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UnderwaterProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, UnderwaterProfilePath);

                var colorAdj = profile.Add<ColorAdjustments>(true);
                colorAdj.colorFilter.Override(cfg.underwaterColorFilter);
                colorAdj.postExposure.Override(cfg.underwaterPostExposure);

                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(cfg.underwaterVignette);
                vignette.smoothness.Override(0.45f);
                vignette.color.Override(new Color(0.02f, 0.12f, 0.24f, 1f));

                var chroma = profile.Add<ChromaticAberration>(true);
                chroma.intensity.Override(cfg.underwaterChromaticAberration);

                var lens = profile.Add<LensDistortion>(true);
                lens.intensity.Override(cfg.underwaterLensDistortion);

                EditorUtility.SetDirty(profile);
            }
        }

        private static void Wire(Object target, string field, Object value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[AlonRider] Missing serialized field '" + field + "' on " + target.GetType().Name); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
