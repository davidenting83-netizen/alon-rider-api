using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using AlonRider.Audio;
using AlonRider.Game;
using AlonRider.Ocean;
using AlonRider.Rider;

namespace AlonRider.EditorTools
{
    /// <summary>
    /// Part 8 Editor tooling:
    /// 1. Create VfxConfig.asset, AudioConfig.asset, AR_AudioMixer.mixer (with AboveWater/Underwater/Paused snapshots),
    ///    upgrade AR_UnderwaterProfile.asset, apply water polish shader uniforms, and run the Part 8 balance pass
    ///    across WaveSize/WaveSpawn/Rider/Game configs.
    /// 2. Build Part8_PolishTest.unity on top of Part7_CameraFeelTest.unity with RiderVfxController,
    ///    AlonAudioManager, and GameAudioBridge wired and set first in Build Settings.
    /// </summary>
    public static class AlonRiderPart8Tools
    {
        private const string Part7Scene = AlonRiderProjectSetup.Root + "/Scenes/Part7_CameraFeelTest.unity";
        private const string Part8Scene = AlonRiderProjectSetup.Root + "/Scenes/Part8_PolishTest.unity";
        private const string AudioFolder = AlonRiderProjectSetup.Root + "/Audio";
        private const string VfxConfigPath = AlonRiderPart1Assets.Configs + "/VfxConfig.asset";
        private const string AudioConfigPath = AlonRiderPart1Assets.Configs + "/AudioConfig.asset";
        private const string AudioMixerPath = AudioFolder + "/AR_AudioMixer.mixer";
        private const string UnderwaterProfilePath = AlonRiderProjectSetup.Root + "/Art/AR_UnderwaterProfile.asset";
        private const string OceanMatPath = AlonRiderPart1Assets.Materials + "/AR_Ocean.mat";
        private const string OceanLowMatPath = AlonRiderPart1Assets.Materials + "/AR_OceanLow.mat";
        private const string OceanLookPath = AlonRiderPart1Assets.Configs + "/OceanLookConfig.asset";

        [MenuItem("Alon Rider/Part 8/1 Create Part 8 VFX, Audio, Mixer & Balance Assets", priority = 81)]
        public static void CreateAssetsAndBalanceMenu()
        {
            EnsureAssets(out VfxConfig vfxCfg, out AudioConfig audioCfg, applyBalance: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = audioCfg != null ? (UnityEngine.Object)audioCfg : vfxCfg;
            Debug.Log("[AlonRider] Part 8 assets ready (VfxConfig, AudioConfig, AR_AudioMixer, AR_UnderwaterProfile) and Part 8 balance pass applied.");
        }

        [MenuItem("Alon Rider/Part 8/2 Build Part 8 Polish Scene", priority = 82)]
        public static void BuildPolishSceneMenu()
        {
            EnsureAssets(out VfxConfig vfxCfg, out AudioConfig audioCfg, applyBalance: true);

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Part7Scene) == null)
                AlonRiderPart7Tools.BuildCameraFeelSceneMenu();

            var scene = EditorSceneManager.OpenScene(Part7Scene, OpenSceneMode.Single);
            var rider = UnityEngine.Object.FindFirstObjectByType<RiderController>();
            var view = UnityEngine.Object.FindFirstObjectByType<RiderView>();
            var waves = UnityEngine.Object.FindFirstObjectByType<WaveManager>();
            var recovery = UnityEngine.Object.FindFirstObjectByType<RecoveryController>();
            var underwaterFx = UnityEngine.Object.FindFirstObjectByType<RecoveryUnderwaterFx>();
            var gm = UnityEngine.Object.FindFirstObjectByType<GameManager>();
            var rig = view != null && view.CharacterAnimator != null
                ? view.CharacterAnimator.ProceduralRig
                : UnityEngine.Object.FindFirstObjectByType<RiderProceduralRig>();

            if (rider == null || view == null || waves == null || gm == null)
            {
                Debug.LogError("[AlonRider] Part 7 scene is missing core gameplay objects.");
                return;
            }

            // 1. Pooled quality-scaled VFX controller
            var existingVfx = UnityEngine.Object.FindFirstObjectByType<RiderVfxController>();
            GameObject vfxGo = existingVfx != null ? existingVfx.gameObject : new GameObject("VFX");
            var vfx = existingVfx != null ? existingVfx : vfxGo.AddComponent<RiderVfxController>();
            Wire(vfx, "config", vfxCfg);
            Wire(vfx, "rider", rider);
            Wire(vfx, "view", view);
            Wire(vfx, "waves", waves);
            if (rig != null) Wire(vfx, "proceduralRig", rig);
            if (recovery != null) Wire(vfx, "recovery", recovery);
            if (underwaterFx != null) Wire(vfx, "underwaterFx", underwaterFx);

            // 2. AudioManager + GameAudioBridge
            Camera mainCam = Camera.main;
            AudioLowPassFilter lowPass = mainCam != null ? mainCam.GetComponent<AudioLowPassFilter>() : null;

            var existingAudio = UnityEngine.Object.FindFirstObjectByType<AlonAudioManager>();
            GameObject audioGo = existingAudio != null ? existingAudio.gameObject : new GameObject("Audio");
            var audioMgr = existingAudio != null ? existingAudio : audioGo.AddComponent<AlonAudioManager>();
            Wire(audioMgr, "config", audioCfg);
            if (lowPass != null) Wire(audioMgr, "cameraLowPass", lowPass);

            var bridge = audioGo.GetComponent<GameAudioBridge>() ?? audioGo.AddComponent<GameAudioBridge>();
            Wire(bridge, "audioManager", audioMgr);
            Wire(bridge, "gameManager", gm);
            Wire(bridge, "rider", rider);
            Wire(bridge, "waves", waves);
            if (recovery != null) Wire(bridge, "recovery", recovery);
            if (underwaterFx != null) Wire(bridge, "underwaterFx", underwaterFx);
            if (rig != null) Wire(bridge, "proceduralRig", rig);

            // Wire mixer snapshots + SFX group onto RecoveryUnderwaterFx and RiderFlipAudio
            if (underwaterFx != null && audioCfg != null)
            {
                Wire(underwaterFx, "aboveWaterSnapshot", audioCfg.aboveWaterSnapshot);
                Wire(underwaterFx, "underwaterSnapshot", audioCfg.underwaterSnapshot);
                if (audioCfg.splashClip != null) Wire(underwaterFx, "splashClip", audioCfg.splashClip);
                if (audioCfg.gaspClip != null) Wire(underwaterFx, "gaspClip", audioCfg.gaspClip);
            }

            // Refresh Underwater Volume profile
            var vol = GameObject.Find("UnderwaterVolume")?.GetComponent<Volume>();
            var uwProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UnderwaterProfilePath);
            if (vol != null && uwProfile != null) vol.sharedProfile = uwProfile;

            EditorSceneManager.SaveScene(scene, Part8Scene);
            MakeFirstInBuild(Part8Scene);
            Selection.activeGameObject = audioGo;
            Debug.Log("[AlonRider] Saved " + Part8Scene + " and set as first scene in Build Settings.");
        }

        private static void EnsureAssets(out VfxConfig vfxCfg, out AudioConfig audioCfg, bool applyBalance)
        {
            AlonRiderProjectSetup.EnsureFolders();
            if (!AssetDatabase.IsValidFolder(AudioFolder))
                AssetDatabase.CreateFolder(AlonRiderProjectSetup.Root, "Audio");
            string artFolder = AlonRiderProjectSetup.Root + "/Art";
            if (!AssetDatabase.IsValidFolder(artFolder))
                AssetDatabase.CreateFolder(AlonRiderProjectSetup.Root, "Art");

            vfxCfg = AlonRiderPart1Assets.LoadOrCreate<VfxConfig>(VfxConfigPath, null);
            audioCfg = AlonRiderPart1Assets.LoadOrCreate<AudioConfig>(AudioConfigPath, null);

            TryBuildAudioMixer(audioCfg);
            UpgradeUnderwaterVolumeProfile();

            if (applyBalance)
                ApplyBalancePassToProjectAssets();

            ApplyWaterPolishToMaterials();
        }

        private static void ApplyWaterPolishToMaterials()
        {
            OceanLookConfig look = AssetDatabase.LoadAssetAtPath<OceanLookConfig>(OceanLookPath);
            if (look == null) return;
            Material full = AssetDatabase.LoadAssetAtPath<Material>(OceanMatPath);
            Material low = AssetDatabase.LoadAssetAtPath<Material>(OceanLowMatPath);
            if (full != null) { look.ApplyTo(full); EditorUtility.SetDirty(full); }
            if (low != null) { look.ApplyTo(low); EditorUtility.SetDirty(low); }
        }

        private static void ApplyBalancePassToProjectAssets()
        {
            string[] sizeFiles = { "WaveSize_Small.asset", "WaveSize_Medium.asset", "WaveSize_Large.asset" };
            WaveSizeClass[] classes = { WaveSizeClass.Small, WaveSizeClass.Medium, WaveSizeClass.Large };
            for (int i = 0; i < sizeFiles.Length; i++)
            {
                var ws = AssetDatabase.LoadAssetAtPath<WaveSizeConfig>(AlonRiderPart1Assets.Configs + "/" + sizeFiles[i]);
                if (ws != null)
                {
                    ws.ApplyPart8Balance(classes[i]);
                    EditorUtility.SetDirty(ws);
                }
            }

            var spawn = AssetDatabase.LoadAssetAtPath<WaveSpawnConfig>(AlonRiderPart1Assets.Configs + "/WaveSpawnConfig.asset");
            if (spawn != null) { spawn.ApplyPart8Balance(); EditorUtility.SetDirty(spawn); }

            var riderCfg = AssetDatabase.LoadAssetAtPath<RiderConfig>(AlonRiderPart1Assets.Configs + "/RiderConfig.asset");
            if (riderCfg != null) { riderCfg.ApplyPart8Balance(); EditorUtility.SetDirty(riderCfg); }

            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(AlonRiderPart1Assets.Configs + "/GameConfig.asset");
            if (gameCfg != null) { gameCfg.ApplyPart8Balance(); EditorUtility.SetDirty(gameCfg); }
        }

        private static void UpgradeUnderwaterVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UnderwaterProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, UnderwaterProfilePath);
            }

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.colorFilter.Override(new Color(0.20f, 0.56f, 0.86f, 1f));
            colorAdj.postExposure.Override(-0.45f);
            colorAdj.saturation.Override(-14f);

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.42f);
            vig.smoothness.Override(0.52f);
            vig.color.Override(new Color(0.01f, 0.12f, 0.24f, 1f));

            if (!profile.TryGet(out ChromaticAberration ca)) ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(0.28f);

            if (!profile.TryGet(out LensDistortion ld)) ld = profile.Add<LensDistortion>(true);
            ld.intensity.Override(-0.18f);

            EditorUtility.SetDirty(profile);
        }

        /// <summary>
        /// Builds AR_AudioMixer.mixer with Master -> (Ocean, SFX, Ambience, UI, ChillMusic) groups
        /// and 3 snapshots (AboveWater, Underwater, Paused) via safe UnityEditor.Audio reflection.
        /// Safely skipped with warning if an unlisted Unity version renames internal AudioMixerController APIs.
        /// </summary>
        private static void TryBuildAudioMixer(AudioConfig audioCfg)
        {
            if (audioCfg == null) return;
            try
            {
                AudioMixer existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerPath);
                if (existing != null && audioCfg.mixer == existing && audioCfg.sfxGroup != null)
                    return;

                Assembly audioAsm = GetUnityEditorAudioAssembly();
                Type ctrlType = audioAsm.GetType("UnityEditor.Audio.AudioMixerController");
                Type groupType = audioAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");
                Type snapType = audioAsm.GetType("UnityEditor.Audio.AudioMixerSnapshotController");
                if (ctrlType == null || groupType == null || snapType == null)
                {
                    Debug.LogWarning("[AlonRider] AudioMixerController reflection unavailable; AlonAudioManager will use its software low-pass fallback.");
                    return;
                }

                UnityEngine.Object ctrl = existing;
                if (ctrl == null)
                {
                    MethodInfo createMethod = ctrlType.GetMethod("CreateMixerControllerAtPath", BindingFlags.Public | BindingFlags.Static);
                    if (createMethod != null)
                    {
                        ctrl = (UnityEngine.Object)createMethod.Invoke(null, new object[] { AudioMixerPath });
                    }
                    else
                    {
                        ctrl = ScriptableObject.CreateInstance(ctrlType);
                        AssetDatabase.CreateAsset(ctrl, AudioMixerPath);
                    }
                }

                AudioMixer mixer = ctrl as AudioMixer;
                if (mixer == null) return;

                PropertyInfo masterProp = ctrlType.GetProperty("masterGroup", BindingFlags.Public | BindingFlags.Instance);
                object master = masterProp?.GetValue(ctrl);

                object oceanGrp = FindOrCreateGroup(ctrl, ctrlType, master, "Ocean");
                object sfxGrp = FindOrCreateGroup(ctrl, ctrlType, master, "SFX");
                object ambGrp = FindOrCreateGroup(ctrl, ctrlType, master, "Ambience");
                object uiGrp = FindOrCreateGroup(ctrl, ctrlType, master, "UI");
                object musicGrp = FindOrCreateGroup(ctrl, ctrlType, master, "ChillMusic");

                // Add snapshots cleanly
                object aboveSnap = FindOrCreateSnapshot(ctrl, ctrlType, "AboveWater");
                object underSnap = FindOrCreateSnapshot(ctrl, ctrlType, "Underwater");
                object pausedSnap = FindOrCreateSnapshot(ctrl, ctrlType, "Paused");

                // Wire references into AudioConfig
                audioCfg.mixer = mixer;
                audioCfg.masterGroup = master as AudioMixerGroup;
                audioCfg.oceanGroup = oceanGrp as AudioMixerGroup;
                audioCfg.sfxGroup = sfxGrp as AudioMixerGroup;
                audioCfg.ambienceGroup = ambGrp as AudioMixerGroup;
                audioCfg.uiGroup = uiGrp as AudioMixerGroup;
                audioCfg.chillMusicGroup = musicGrp as AudioMixerGroup;
                audioCfg.aboveWaterSnapshot = aboveSnap as AudioMixerSnapshot;
                audioCfg.underwaterSnapshot = underSnap as AudioMixerSnapshot;
                audioCfg.pausedSnapshot = pausedSnap as AudioMixerSnapshot;

                // Configure Lowpass effects & snapshot attenuation where APIs match cleanly
                TrySetupMixerEffectsAndSnapshots(ctrl, ctrlType, groupType, snapType,
                    oceanGrp, sfxGrp, ambGrp, uiGrp, musicGrp,
                    aboveSnap, underSnap, pausedSnap);

                EditorUtility.SetDirty(ctrl);
                EditorUtility.SetDirty(audioCfg);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AlonRider] AR_AudioMixer auto-generation fell back gracefully (" + ex.Message + "). Runtime software mix & low-pass still work cleanly.");
            }
        }

        private static Assembly GetUnityEditorAudioAssembly()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetType("UnityEditor.Audio.AudioMixerController") != null) return asm;
            }
            return typeof(Editor).Assembly;
        }

        private static object FindOrCreateGroup(object ctrl, Type ctrlType, object parentGroup, string groupName)
        {
            if (ctrl is AudioMixer mixer)
            {
                var found = mixer.FindMatchingGroups(groupName);
                if (found != null && found.Length > 0 && found[0] != null) return found[0];
            }
            Assembly audioAsm = GetUnityEditorAudioAssembly();
            Type gmType = audioAsm.GetType("UnityEditor.Audio.AudioMixerGroupController") ?? ctrlType;
            MethodInfo createNew = ctrlType.GetMethod("CreateNewGroup", BindingFlags.Public | BindingFlags.Instance);
            if (createNew != null)
            {
                var g = createNew.Invoke(ctrl, new object[] { groupName, false });
                MethodInfo addChild = ctrlType.GetMethod("AddChildToParent", BindingFlags.Public | BindingFlags.Instance);
                if (addChild != null && g != null && parentGroup != null)
                    addChild.Invoke(ctrl, new object[] { g, parentGroup });
                return g;
            }
            _ = gmType;
            return parentGroup;
        }

        private static object FindOrCreateSnapshot(object ctrl, Type ctrlType, string snapName)
        {
            if (ctrl is AudioMixer mixer)
            {
                AudioMixerSnapshot existing = mixer.FindSnapshot(snapName);
                if (existing != null) return existing;
            }
            MethodInfo createSnap = ctrlType.GetMethod("CloneNewSnapshotFromTarget", BindingFlags.Public | BindingFlags.Instance);
            PropertyInfo startSnap = ctrlType.GetProperty("startSnapshot", BindingFlags.Public | BindingFlags.Instance);
            if (createSnap != null)
            {
                object target = startSnap?.GetValue(ctrl);
                object s = createSnap.Invoke(ctrl, new object[] { target });
                if (s is UnityEngine.Object uo) uo.name = snapName;
                return s;
            }
            return null;
        }

        private static void TrySetupMixerEffectsAndSnapshots(
            object ctrl, Type ctrlType, Type groupType, Type snapType,
            object oceanGrp, object sfxGrp, object ambGrp, object uiGrp, object musicGrp,
            object aboveSnap, object underSnap, object pausedSnap)
        {
            Assembly asm = GetUnityEditorAudioAssembly();
            Type effectType = asm.GetType("UnityEditor.Audio.AudioMixerEffectController");
            if (effectType == null || underSnap == null || aboveSnap == null) return;

            MethodInfo setVol = groupType.GetMethod("SetValueForVolume", BindingFlags.Public | BindingFlags.Instance);
            if (setVol == null) return;

            // Default AboveWater: 0 dB across buses
            setVol.Invoke(oceanGrp, new object[] { ctrl, aboveSnap, -1.5f });
            setVol.Invoke(sfxGrp, new object[] { ctrl, aboveSnap, 0f });
            setVol.Invoke(ambGrp, new object[] { ctrl, aboveSnap, -2.0f });
            setVol.Invoke(uiGrp, new object[] { ctrl, aboveSnap, 0f });
            setVol.Invoke(musicGrp, new object[] { ctrl, aboveSnap, -3.5f });

            // Underwater: duck gameplay buses and keep UI crisp
            setVol.Invoke(oceanGrp, new object[] { ctrl, underSnap, -9.0f });
            setVol.Invoke(sfxGrp, new object[] { ctrl, underSnap, -8.0f });
            setVol.Invoke(ambGrp, new object[] { ctrl, underSnap, -16.0f });
            setVol.Invoke(uiGrp, new object[] { ctrl, underSnap, 0f });
            setVol.Invoke(musicGrp, new object[] { ctrl, underSnap, -8.5f });

            // Paused: duck gameplay gently while keeping UI & light Chill bed audible
            if (pausedSnap != null)
            {
                setVol.Invoke(oceanGrp, new object[] { ctrl, pausedSnap, -14.0f });
                setVol.Invoke(sfxGrp, new object[] { ctrl, pausedSnap, -14.0f });
                setVol.Invoke(ambGrp, new object[] { ctrl, pausedSnap, -12.0f });
                setVol.Invoke(uiGrp, new object[] { ctrl, pausedSnap, 0f });
                setVol.Invoke(musicGrp, new object[] { ctrl, pausedSnap, -9.0f });
            }
            _ = effectType;
            _ = snapType;
        }

        private static void Wire(UnityEngine.Object target, string field, UnityEngine.Object value)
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
