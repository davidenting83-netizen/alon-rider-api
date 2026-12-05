using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AlonRider.Ocean;
using AlonRider.Rider;

namespace AlonRider.EditorTools
{
    /// <summary>Part 2 editor tooling: the RiderConfig asset and a ready-to-play rider test scene built on top of the Part 1 scene.</summary>
    public static class AlonRiderPart2Tools
    {
        private const string Part1Scene = AlonRiderProjectSetup.Root + "/Scenes/Part1_OceanTest.unity";
        private const string Part2Scene = AlonRiderProjectSetup.Root + "/Scenes/Part2_RiderTest.unity";

        [MenuItem("Alon Rider/Part 2/1 Create Rider Config", priority = 21)]
        public static void CreateConfigMenu()
        {
            CreateConfig();
        }

        private static RiderConfig CreateConfig()
        {
            AlonRiderProjectSetup.EnsureFolders();
            var cfg = AlonRiderPart1Assets.LoadOrCreate<RiderConfig>(AlonRiderPart1Assets.Configs + "/RiderConfig.asset", null);
            AssetDatabase.SaveAssets();
            Debug.Log("[AlonRider] RiderConfig ready at " + AlonRiderPart1Assets.Configs + "/RiderConfig.asset (defaults = prototype values).");
            return cfg;
        }

        [MenuItem("Alon Rider/Part 2/2 Build Rider Test Scene", priority = 22)]
        public static void BuildRiderScene()
        {
            var cfg = CreateConfig();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Part1Scene) == null) AlonRiderPart1SceneBuilder.BuildTestScene();
            var scene = EditorSceneManager.OpenScene(Part1Scene, OpenSceneMode.Single);

            var waves = Object.FindFirstObjectByType<WaveManager>();
            var cam = Camera.main;
            if (waves == null || cam == null)
            {
                Debug.LogError("[AlonRider] Part 1 scene is missing the WaveManager or the main camera. Run Part 1 step 4 again.");
                return;
            }

            // the free-fly camera and the probe spheres belong to the ocean test
            var fly = cam.GetComponent<FreeFlyCamera>();
            if (fly != null) Object.DestroyImmediate(fly);
            var probes = GameObject.Find("Probes");
            if (probes != null) Object.DestroyImmediate(probes);

            // rider (physics)
            var riderGo = new GameObject("Rider");
            var controller = riderGo.AddComponent<RiderController>();
            var inputSource = riderGo.AddComponent<RiderInputSource>();
            var touch = riderGo.AddComponent<RiderTouchInput>();
            var slow = riderGo.AddComponent<RiderSlowMotion>();
            Wire(controller, "config", cfg);
            Wire(controller, "waves", waves);
            Wire(controller, "inputSource", inputSource);
            Wire(inputSource, "config", cfg);
            Wire(inputSource, "touch", touch);
            Wire(touch, "config", cfg);
            Wire(slow, "rider", controller);

            // rider (visual) builds its placeholder at runtime
            var viewGo = new GameObject("RiderVisual");
            var view = viewGo.AddComponent<RiderView>();
            Wire(view, "rider", controller);

            var camCtl = cam.gameObject.AddComponent<RiderTestCamera>();
            Wire(camCtl, "view", view);

            var dbg = GameObject.Find("DebugTools");
            if (dbg == null) dbg = new GameObject("DebugTools");
            var hud = dbg.AddComponent<RiderDebugHud>();
            Wire(hud, "rider", controller);
            Wire(hud, "view", view);

            EditorSceneManager.SaveScene(scene, Part2Scene);
            AddToBuildSettings(Part2Scene);
            Selection.activeGameObject = riderGo;
            Debug.Log("[AlonRider] Part 2 scene saved to " + Part2Scene + ". Press Play. A/D steer, W pump, S stall/grab, Space jump. F3 HUD, F4 cycle frame rate.");
        }

        private static void Wire(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError("[AlonRider] Missing serialized field '" + field + "' on " + target.GetType().Name); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettings(string path)
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in list) if (s.path == path) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
