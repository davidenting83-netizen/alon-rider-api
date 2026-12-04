using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using AlonRider.Core;

namespace AlonRider.EditorTools
{
    /// <summary>
    /// One-click project setup for Part 1 (menu: Alon Rider > Part 1).
    /// Steps are idempotent: running them again never overwrites configs you have tuned.
    /// URP asset / quality fields are written through SerializedObject so a renamed field in a future URP version
    /// only produces a warning ("set it manually") instead of a compile error.
    /// </summary>
    public static class AlonRiderProjectSetup
    {
        public const string Root = "Assets/AlonRider";
        public const string SettingsFolder = Root + "/Settings";

        // Change here if you need a different reach. Google Play requires target 36 for new apps and updates since 2026-08-31.
        public const int MinSdk = 28;     // Android 9: solid Vulkan 1.1 base, ~all active phones
        public const int TargetSdk = 36;  // Android 16

        private struct TierSpec
        {
            public string name;
            public int msaa;
            public bool hdr;
            public float renderScale;
            public bool shadows;
            public int shadowRes;
            public float shadowDistance;
            public int cascades;
            public bool softShadows;
            public float lodBias;
        }

        private static readonly TierSpec[] Tiers =
        {
            new TierSpec { name = "Low",    msaa = 1, hdr = false, renderScale = 0.70f, shadows = false, shadowRes = 512,  shadowDistance = 0f,  cascades = 1, softShadows = false, lodBias = 0.7f },
            new TierSpec { name = "Medium", msaa = 2, hdr = false, renderScale = 0.85f, shadows = true,  shadowRes = 1024, shadowDistance = 20f, cascades = 1, softShadows = false, lodBias = 1.0f },
            new TierSpec { name = "High",   msaa = 4, hdr = true,  renderScale = 1.00f, shadows = true,  shadowRes = 2048, shadowDistance = 30f, cascades = 2, softShadows = true,  lodBias = 1.5f },
        };

        [MenuItem("Alon Rider/Part 1/Run All Steps", priority = 0)]
        public static void RunAll()
        {
            ApplyProjectSettings();
            CreateUrpAssetsAndQualityLevels();
            AlonRiderPart1Assets.CreateAll();
            AlonRiderPart1SceneBuilder.BuildTestScene();
        }

        // ------------------------------------------------------------------ step 1
        [MenuItem("Alon Rider/Part 1/1 Apply Project Settings", priority = 1)]
        public static void ApplyProjectSettings()
        {
            EnsureFolders();

            // --- Fixed timestep 1/90 -------------------------------------------------
            var tm = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (tm != null && tm.Length > 0)
            {
                var so = new SerializedObject(tm[0]);
                SetFloat(so, "Fixed Timestep", PhysicsTiming.FixedDelta);
                SetFloat(so, "Maximum Allowed Timestep", PhysicsTiming.MaxFrameDelta);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Time.fixedDeltaTime = PhysicsTiming.FixedDelta;

            // --- Rendering -----------------------------------------------------------
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // --- Android -------------------------------------------------------------
            NamedBuildTarget android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Medium);

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });

            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)MinSdk;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetSdk;
            EditorUserBuildSettings.buildAppBundle = true;
            PlayerSettings.Android.optimizedFramePacing = true;
#if UNITY_6000_0_OR_NEWER
            PlayerSettings.Android.renderOutsideSafeArea = true;   // edge-to-edge is enforced from API 35; the game handles the safe area itself
#endif

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // --- Input System as the active input handler (needs an editor restart to take effect) ---
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps != null && ps.Length > 0)
            {
                var pso = new SerializedObject(ps[0]);
                var p = pso.FindProperty("activeInputHandler");
                if (p != null && p.intValue != 1)
                {
                    p.intValue = 1;
                    pso.ApplyModifiedPropertiesWithoutUndo();
                    Debug.LogWarning("[AlonRider] Active Input Handling set to 'Input System Package (New)'. Restart the Editor when asked.");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[AlonRider] Step 1 done: timestep 1/90, Linear, IL2CPP ARM64, Vulkan + GLES3, AAB, min API " + MinSdk + ", target API " + TargetSdk + ", landscape.");
        }

        // ------------------------------------------------------------------ step 2
        [MenuItem("Alon Rider/Part 1/2 Create URP Assets And Quality Levels", priority = 2)]
        public static void CreateUrpAssetsAndQualityLevels()
        {
            EnsureFolders();

            string rendererPath = SettingsFolder + "/AR_Renderer.asset";
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }
            {
                var rso = new SerializedObject(rendererData);
                SetBool(rso, "m_UseNativeRenderPass", true);      // big win on Vulkan tile GPUs
                SetInt(rso, "m_DepthPrimingMode", 0);              // disabled
                SetInt(rso, "m_RenderingMode", 0);                 // Forward
                rso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rendererData);
            }

            var assets = new UniversalRenderPipelineAsset[Tiers.Length];
            for (int i = 0; i < Tiers.Length; i++)
            {
                TierSpec t = Tiers[i];
                string path = SettingsFolder + "/AR_URP_" + t.name + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset == null)
                {
                    asset = UniversalRenderPipelineAsset.Create(rendererData);
                    AssetDatabase.CreateAsset(asset, path);
                }

                var so = new SerializedObject(asset);
                SetBool(so, "m_UseSRPBatcher", true);
                SetBool(so, "m_SupportsDynamicBatching", false);
                SetBool(so, "m_SupportsHDR", t.hdr);
                SetInt(so, "m_MSAA", t.msaa);
                SetFloat(so, "m_RenderScale", t.renderScale);
                SetBool(so, "m_RequireDepthTexture", false);
                SetBool(so, "m_RequireOpaqueTexture", false);
                SetInt(so, "m_MainLightRenderingMode", 1);              // per pixel
                SetInt(so, "m_AdditionalLightsRenderingMode", 0);       // disabled: the sun is the only light
                SetBool(so, "m_MainLightShadowsSupported", t.shadows);
                SetInt(so, "m_MainLightShadowmapResolution", t.shadowRes);
                SetFloat(so, "m_ShadowDistance", t.shadowDistance);
                SetInt(so, "m_ShadowCascadeCount", t.cascades);
                SetBool(so, "m_SoftShadowsSupported", t.softShadows);
                SetInt(so, "m_ColorGradingMode", 0);                    // LDR
                SetBool(so, "m_UseFastSRGBLinearConversion", true);
                SetBool(so, "m_SupportsTerrainHoles", false);
                SetBool(so, "m_MixedLightingSupported", false);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                assets[i] = asset;
            }

            ConfigureQualityLevels(assets);
            GraphicsSettings.defaultRenderPipeline = assets[1];
            QualitySettings.SetQualityLevel(1, true);

            AssetDatabase.SaveAssets();
            Debug.Log("[AlonRider] Step 2 done: URP assets Low/Medium/High created, quality levels 0/1/2 assigned, Medium is the default.");
        }

        private static void ConfigureQualityLevels(UniversalRenderPipelineAsset[] assets)
        {
            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qs == null || qs.Length == 0)
            {
                Debug.LogWarning("[AlonRider] Could not open QualitySettings.asset. Create 3 quality levels (Low, Medium, High) manually and assign the AR_URP_* assets.");
                return;
            }

            var so = new SerializedObject(qs[0]);
            var levels = so.FindProperty("m_QualitySettings");
            if (levels == null)
            {
                Debug.LogWarning("[AlonRider] QualitySettings layout not recognised. Create 3 quality levels manually and assign the AR_URP_* assets.");
                return;
            }

            levels.arraySize = Tiers.Length;
            for (int i = 0; i < Tiers.Length; i++)
            {
                SerializedProperty l = levels.GetArrayElementAtIndex(i);
                SetRelString(l, "name", Tiers[i].name);
                SetRelInt(l, "pixelLightCount", 1);
                SetRelInt(l, "shadows", Tiers[i].shadows ? 2 : 0);
                SetRelInt(l, "vSyncCount", 0);
                SetRelInt(l, "antiAliasing", 0);        // MSAA is owned by the URP asset
                SetRelFloat(l, "lodBias", Tiers[i].lodBias);
                SetRelInt(l, "anisotropicTextures", i == 0 ? 0 : 1);
                SetRelBool(l, "softParticles", false);
                SetRelBool(l, "realtimeReflectionProbes", false);
                SerializedProperty rp = l.FindPropertyRelative("customRenderPipeline");
                if (rp != null) rp.objectReferenceValue = assets[i];
                else Debug.LogWarning("[AlonRider] 'customRenderPipeline' not found for quality level " + Tiers[i].name + ": assign the URP asset by hand.");
                SerializedProperty ex = l.FindPropertyRelative("excludedTargetPlatforms");
                if (ex != null && ex.isArray) ex.arraySize = 0;
            }

            // Android defaults to Medium (index 1).
            var defaults = so.FindProperty("m_PerPlatformDefaultQuality");
            if (defaults != null && defaults.isArray)
            {
                bool found = false;
                for (int i = 0; i < defaults.arraySize; i++)
                {
                    var e = defaults.GetArrayElementAtIndex(i);
                    var first = e.FindPropertyRelative("first");
                    var second = e.FindPropertyRelative("second");
                    if (first != null && second != null && first.stringValue == "Android") { second.intValue = 1; found = true; }
                }
                if (!found)
                {
                    defaults.arraySize++;
                    var e = defaults.GetArrayElementAtIndex(defaults.arraySize - 1);
                    var first = e.FindPropertyRelative("first");
                    var second = e.FindPropertyRelative("second");
                    if (first != null && second != null) { first.stringValue = "Android"; second.intValue = 1; }
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ helpers
        public static void EnsureFolders()
        {
            string[] folders =
            {
                Root, Root + "/Configs", Root + "/Materials", Root + "/Scenes", Root + "/Settings",
                Root + "/Art", Root + "/Prefabs"
            };
            for (int i = 0; i < folders.Length; i++)
            {
                if (!AssetDatabase.IsValidFolder(folders[i]))
                {
                    string parent = Path.GetDirectoryName(folders[i]).Replace('\\', '/');
                    string leaf = Path.GetFileName(folders[i]);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }

        private static void SetBool(SerializedObject so, string name, bool v)
        {
            var p = so.FindProperty(name);
            if (p == null) Warn(so, name); else p.boolValue = v;
        }

        private static void SetInt(SerializedObject so, string name, int v)
        {
            var p = so.FindProperty(name);
            if (p == null) Warn(so, name); else p.intValue = v;
        }

        private static void SetFloat(SerializedObject so, string name, float v)
        {
            var p = so.FindProperty(name);
            if (p == null) Warn(so, name); else p.floatValue = v;
        }

        private static void Warn(SerializedObject so, string name)
        {
            Debug.LogWarning("[AlonRider] Property '" + name + "' not found on " + so.targetObject.name + " (different Unity/URP version?). Set it by hand in the Inspector.");
        }

        private static void SetRelString(SerializedProperty parent, string name, string v)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) p.stringValue = v;
        }

        private static void SetRelInt(SerializedProperty parent, string name, int v)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) p.intValue = v;
        }

        private static void SetRelFloat(SerializedProperty parent, string name, float v)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) p.floatValue = v;
        }

        private static void SetRelBool(SerializedProperty parent, string name, bool v)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) p.boolValue = v;
        }
    }
}
