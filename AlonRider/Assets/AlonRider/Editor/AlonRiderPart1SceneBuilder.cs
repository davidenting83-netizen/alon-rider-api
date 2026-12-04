using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using AlonRider.Core;
using AlonRider.Ocean;

namespace AlonRider.EditorTools
{
    /// <summary>Builds Assets/AlonRider/Scenes/Part1_OceanTest.unity with every Part 1 component already wired.</summary>
    public static class AlonRiderPart1SceneBuilder
    {
        private const string ScenePath = AlonRiderProjectSetup.Root + "/Scenes/Part1_OceanTest.unity";

        [MenuItem("Alon Rider/Part 1/4 Build Ocean Test Scene", priority = 4)]
        public static void BuildTestScene()
        {
            AlonRiderPart1Assets.CreateAll();
            string cfg = AlonRiderPart1Assets.Configs;
            string mat = AlonRiderPart1Assets.Materials;

            var ocean = Load<OceanConfig>(cfg + "/OceanConfig.asset");
            var spawn = Load<WaveSpawnConfig>(cfg + "/WaveSpawnConfig.asset");
            var look = Load<OceanLookConfig>(cfg + "/OceanLookConfig.asset");
            var sky = Load<SkyConfig>(cfg + "/SkyConfig.asset");
            var tiers = Load<QualityTierConfig>(cfg + "/QualityTierConfig.asset");
            var waterMat = Load<Material>(mat + "/AR_Ocean.mat");
            var waterLowMat = Load<Material>(mat + "/AR_OceanLow.mat");
            var skyMat = Load<Material>(mat + "/AR_Sky.mat");
            var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(AlonRiderProjectSetup.Root + "/Runtime/Shaders/OceanCompare.compute");
            if (ocean == null || spawn == null || look == null || sky == null || tiers == null || waterMat == null || waterLowMat == null || skyMat == null)
            {
                Debug.LogError("[AlonRider] Missing config or material. Fix the Console errors (usually a shader compile error) and run step 3 again.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- camera (also the wave focus in this test scene)
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1500f;
            cam.fieldOfView = 62f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false;
            camGo.AddComponent<FreeFlyCamera>();
            camGo.transform.position = new Vector3(0f, 5f, -25f);
            camGo.transform.rotation = Quaternion.Euler(8f, 0f, 0f);

            // ---- systems
            var systems = new GameObject("Systems");
            var tierMgr = systems.AddComponent<QualityTierManager>();
            Wire(tierMgr, "config", tiers);
            Wire(tierMgr, "forceTier", true);
            SetEnum(tierMgr, "forcedTier", (int)QualityTier.High);

            // ---- sun + sky
            var sunGo = new GameObject("Sun");
            var sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            var skyCtrl = sunGo.AddComponent<SkyController>();
            Wire(skyCtrl, "config", sky);
            Wire(skyCtrl, "sunLight", sunLight);
            Wire(skyCtrl, "skyMaterial", skyMat);

            // ---- ocean
            var oceanGo = new GameObject("Ocean");
            var waves = oceanGo.AddComponent<WaveManager>();
            Wire(waves, "ocean", ocean);
            Wire(waves, "spawn", spawn);
            Wire(waves, "focus", camGo.transform);
            var oceanRenderer = oceanGo.AddComponent<OceanRenderer>();
            Wire(oceanRenderer, "look", look);
            Wire(oceanRenderer, "tierConfig", tiers);
            Wire(oceanRenderer, "fullMaterial", waterMat);
            Wire(oceanRenderer, "lowMaterial", waterLowMat);
            Wire(oceanRenderer, "follow", camGo.transform);
            var gizmos = oceanGo.AddComponent<WaveGizmos>();
            Wire(gizmos, "waves", waves);

            // ---- debug
            var dbg = new GameObject("DebugTools");
            var compare = dbg.AddComponent<OceanDebugCompare>();
            Wire(compare, "compute", compute);
            Wire(compare, "waves", waves);
            var hud = dbg.AddComponent<OceanDebugHud>();
            Wire(hud, "waves", waves);
            Wire(hud, "oceanRenderer", oceanRenderer);
            Wire(hud, "compare", compare);

            // ---- test spheres: must sit exactly on the water everywhere
            var probeMat = AssetDatabase.LoadAssetAtPath<Material>(mat + "/AR_Probe.mat");
            if (probeMat == null)
            {
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit != null)
                {
                    probeMat = new Material(lit) { name = "AR_Probe" };
                    probeMat.SetColor("_BaseColor", new Color(0.95f, 0.2f, 0.1f, 1f));
                    AssetDatabase.CreateAsset(probeMat, mat + "/AR_Probe.mat");
                }
            }
            var probes = new GameObject("Probes");
            float[] rowZ = { 0f, 18f, 36f };
            for (int r = 0; r < rowZ.Length; r++)
            {
                for (int c = -2; c <= 2; c++)
                {
                    var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    s.name = "Probe_" + r + "_" + (c + 2);
                    Object.DestroyImmediate(s.GetComponent<Collider>());
                    s.transform.SetParent(probes.transform, false);
                    s.transform.position = new Vector3(c * 14f, 0f, rowZ[r]);
                    s.transform.localScale = Vector3.one * 1.2f;
                    if (probeMat != null) s.GetComponent<MeshRenderer>().sharedMaterial = probeMat;
                    s.AddComponent<OceanFloater>();
                }
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Selection.activeGameObject = oceanGo;
            Debug.Log("[AlonRider] Step 4 done: opened and saved " + ScenePath + ". Press Play.");
        }

        private static T Load<T>(string path) where T : Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static void AddToBuildSettings(string path)
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++) if (list[i].path == path) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void Wire(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[AlonRider] Field '" + field + "' not found on " + target.GetType().Name); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Wire(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[AlonRider] Field '" + field + "' not found on " + target.GetType().Name); return; }
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[AlonRider] Field '" + field + "' not found on " + target.GetType().Name); return; }
            p.enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
