using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AlonRider.Game;
using AlonRider.Rider;

namespace AlonRider.EditorTools
{
    /// <summary>
    /// Part 7 Editor utilities:
    /// 1. Create CameraConfig.asset + AR_CameraBlends.asset (CinemachineBlenderSettings) and apply Part 7 input curves
    /// 2. Build/upgrade Part7_CameraFeelTest.unity with CinemachineBrain, 6 CinemachineCamera virtual cameras,
    ///    RiderCameraRig, RiderCameraPostStage, HUD Camera button, Sensitivity Slider, and Reduce Motion toggle
    /// </summary>
    public static class AlonRiderPart7Tools
    {
        private const string Part6Scene = AlonRiderProjectSetup.Root + "/Scenes/Part6_BackflipTest.unity";
        private const string Part7Scene = AlonRiderProjectSetup.Root + "/Scenes/Part7_CameraFeelTest.unity";
        private const string CameraConfigPath = AlonRiderPart1Assets.Configs + "/CameraConfig.asset";
        private const string CameraBlendsPath = AlonRiderPart1Assets.Configs + "/AR_CameraBlends.asset";
        private const string RiderConfigPath = AlonRiderPart1Assets.Configs + "/RiderConfig.asset";

        [MenuItem("Alon Rider/Part 7/1 Create Camera Config, Blends & Input Curves", priority = 71)]
        public static void CreateAssetsMenu()
        {
            EnsureAssets(out CameraConfig camCfg, out CinemachineBlenderSettings blends, applyInputPreset: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = camCfg;
            Debug.Log("[AlonRider] Part 7 assets ready (" + camCfg.name + ", " + blends.name + ") and RiderConfig input feel tuned.");
        }

        [MenuItem("Alon Rider/Part 7/2 Build Part 7 Camera & Feel Scene", priority = 72)]
        public static void BuildCameraFeelSceneMenu()
        {
            EnsureAssets(out CameraConfig camCfg, out CinemachineBlenderSettings blends, applyInputPreset: true);

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Part6Scene) == null)
                AlonRiderPart6Tools.BuildBackflipSceneMenu();

            var scene = EditorSceneManager.OpenScene(Part6Scene, OpenSceneMode.Single);
            var view = Object.FindFirstObjectByType<RiderView>();
            var recovery = Object.FindFirstObjectByType<RecoveryController>();
            var gm = Object.FindFirstObjectByType<GameManager>();
            var testCam = Object.FindFirstObjectByType<RiderTestCamera>();
            Camera mainCam = testCam != null ? testCam.GetComponent<Camera>() : Camera.main;

            if (view == null || mainCam == null)
            {
                Debug.LogError("[AlonRider] Part 6 scene is missing RiderView or Main Camera.");
                return;
            }

            var existingRig = Object.FindFirstObjectByType<RiderCameraRig>();
            GameObject rigGo = existingRig != null ? existingRig.gameObject : new GameObject("CameraRig");
            RiderCameraRig rig = existingRig != null ? existingRig : rigGo.AddComponent<RiderCameraRig>();

            Wire(rig, "config", camCfg);
            Wire(rig, "view", view);
            if (recovery != null) Wire(rig, "recovery", recovery);
            Wire(rig, "outputCamera", mainCam);
            rig.SetCameraConfig(camCfg);
            rig.SetBlendSettingsAsset(blends);
            rig.EnsureRigReady();

            if (testCam != null)
                Wire(testCam, "cinemachineRig", rig);

            if (gm != null)
            {
                Wire(gm, "cinemachineCamera", rig);
                if (testCam != null) Wire(gm, "cameraRig", testCam);
            }

            EditorSceneManager.SaveScene(scene, Part7Scene);
            MakeFirstInBuild(Part7Scene);
            Selection.activeGameObject = rigGo;
            Debug.Log("[AlonRider] Saved " + Part7Scene + " with 6 Cinemachine virtual cameras, smooth blends, water safety clamp, speed FOV, shake, haptics, and Reduce Motion.");
        }

        private static void EnsureAssets(out CameraConfig camCfg, out CinemachineBlenderSettings blends, bool applyInputPreset)
        {
            AlonRiderProjectSetup.EnsureFolders();
            camCfg = AlonRiderPart1Assets.LoadOrCreate<CameraConfig>(CameraConfigPath, null);

            blends = AssetDatabase.LoadAssetAtPath<CinemachineBlenderSettings>(CameraBlendsPath);
            if (blends == null)
            {
                blends = RiderCameraRig.BuildBlenderSettings(camCfg);
                AssetDatabase.CreateAsset(blends, CameraBlendsPath);
                EditorUtility.SetDirty(blends);
            }

            if (applyInputPreset)
            {
                RiderConfig riderCfg = AssetDatabase.LoadAssetAtPath<RiderConfig>(RiderConfigPath);
                if (riderCfg != null)
                {
                    riderCfg.ApplyPart7InputFeelTuning();
                    EditorUtility.SetDirty(riderCfg);
                }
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

        private static void MakeFirstInBuild(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
