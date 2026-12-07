using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AlonRider.Game;
using AlonRider.Ocean;
using AlonRider.Rider;
using AlonRider.UI;

namespace AlonRider.EditorTools
{
    /// <summary>
    /// Part 3 editor tooling: GameConfig asset, the game scene (Part 2 rider scene + GameManager + GameUiRoot, menu first) and two save-data helpers.
    /// Everything on screen is built by GameUiRoot at run time, so the scene only needs these two components.
    /// </summary>
    public static class AlonRiderPart3Tools
    {
        private const string Part2Scene = AlonRiderProjectSetup.Root + "/Scenes/Part2_RiderTest.unity";
        private const string Part3Scene = AlonRiderProjectSetup.Root + "/Scenes/Part3_Game.unity";
        private const string ConfigPath = AlonRiderPart1Assets.Configs + "/GameConfig.asset";

        [MenuItem("Alon Rider/Part 3/1 Check TextMeshPro Essentials", priority = 31)]
        public static void CheckTmpMenu()
        {
            EnsureTmpEssentials(true);
        }

        /// <summary>The UI needs the TMP shaders and default font in the project (and so in the build). Returns true when they are there.</summary>
        public static bool EnsureTmpEssentials(bool interactive)
        {
            if (Resources.Load("TMP Settings") != null) return true;
            Debug.LogWarning("[AlonRider] TextMeshPro Essential Resources are missing. Opening the importer: click 'Import TMP Essentials', then run this menu again.");
            EditorApplication.ExecuteMenuItem("Window/TextMeshPro/Import TMP Essential Resources");
            return false;
        }

        [MenuItem("Alon Rider/Part 3/2 Build Game Scene", priority = 32)]
        public static void BuildGameScene()
        {
            if (!EnsureTmpEssentials(true)) return;

            AlonRiderProjectSetup.EnsureFolders();
            var cfg = AlonRiderPart1Assets.LoadOrCreate<GameConfig>(ConfigPath, null);
            AssetDatabase.SaveAssets();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Part2Scene) == null) AlonRiderPart2Tools.BuildRiderScene();
            var scene = EditorSceneManager.OpenScene(Part2Scene, OpenSceneMode.Single);

            var rider = Object.FindFirstObjectByType<RiderController>();
            var view = Object.FindFirstObjectByType<RiderView>();
            var touch = Object.FindFirstObjectByType<RiderTouchInput>();
            var cam = Object.FindFirstObjectByType<RiderTestCamera>();
            var slow = Object.FindFirstObjectByType<RiderSlowMotion>();
            var waves = Object.FindFirstObjectByType<WaveManager>();
            if (rider == null || view == null || touch == null || slow == null || waves == null)
            {
                Debug.LogError("[AlonRider] The Part 2 scene is missing the rider objects. Run Alon Rider > Part 2 > 2 Build Rider Test Scene first.");
                return;
            }

            // the game layer decides what a fall means, and the menu starts with the autopilot riding in the background
            SetBool(rider, "autoRespawn", false);
            SetEnum(rider, "mode", (int)RiderRunMode.Demo);
            SetEnum(rider, "style", (int)RiderStyle.Score);

            var existing = Object.FindFirstObjectByType<GameManager>();
            GameObject root = existing != null ? existing.gameObject : new GameObject("Game");
            var gm = existing != null ? existing : root.AddComponent<GameManager>();
            var ui = root.GetComponent<GameUiRoot>();
            if (ui == null) ui = root.AddComponent<GameUiRoot>();

            Wire(gm, "config", cfg);
            Wire(gm, "rider", rider);
            Wire(gm, "view", view);
            Wire(gm, "touch", touch);
            Wire(gm, "cameraRig", cam);
            Wire(gm, "slowMotion", slow);
            Wire(gm, "waves", waves);
            Wire(ui, "game", gm);

            EditorSceneManager.SaveScene(scene, Part3Scene);
            MakeFirstInBuild(Part3Scene);
            Selection.activeGameObject = root;
            Debug.Log("[AlonRider] Part 3 scene saved to " + Part3Scene + " and set as the first scene of the build. Press Play: the menu appears over the demo ride.");
        }

        [MenuItem("Alon Rider/Part 3/Delete Save Data", priority = 41)]
        public static void DeleteSaveData()
        {
            var store = new SaveStore(SaveStore.DefaultPath(Application.persistentDataPath));
            store.DeleteAll();
            Debug.Log("[AlonRider] Deleted the save files in " + Application.persistentDataPath);
        }

        [MenuItem("Alon Rider/Part 3/Reveal Save Folder", priority = 42)]
        public static void RevealSaveFolder()
        {
            string dir = Application.persistentDataPath;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(SaveStore.DefaultPath(dir));
        }

        // ------------------------------------------------------------------ helpers
        private static void Wire(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[AlonRider] Missing serialized field '" + field + "' on " + target.GetType().Name); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[AlonRider] Missing serialized field '" + field + "' on " + target.GetType().Name); return; }
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnum(Object target, string field, int index)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[AlonRider] Missing serialized field '" + field + "' on " + target.GetType().Name); return; }
            p.enumValueIndex = index;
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
