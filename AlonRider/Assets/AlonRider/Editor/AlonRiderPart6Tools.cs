using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AlonRider.Audio;
using AlonRider.Game;
using AlonRider.Rider;

namespace AlonRider.EditorTools
{
    /// <summary>
    /// Part 6 Editor utilities:
    /// 1. Ensure GameConfig.asset enables Part 6 Backflip Hamon goal (score.backflipGoal = true) and RiderConfig uses valid Part 6 defaults
    /// 2. Build/refresh Part6_BackflipTest.unity with RiderFlipAudio + GameManager + RecoveryController ready for testing
    /// </summary>
    public static class AlonRiderPart6Tools
    {
        private const string Part5Scene = AlonRiderProjectSetup.Root + "/Scenes/Part5_RecoveryTest.unity";
        private const string Part6Scene = AlonRiderProjectSetup.Root + "/Scenes/Part6_BackflipTest.unity";
        private const string GameConfigPath = AlonRiderPart1Assets.Configs + "/GameConfig.asset";

        [MenuItem("Alon Rider/Part 6/1 Enable Backflip Config & Goal", priority = 61)]
        public static void EnableBackflipConfigMenu()
        {
            GameConfig gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gameCfg != null)
            {
                if (!gameCfg.score.backflipGoal)
                {
                    gameCfg.score.backflipGoal = true;
                    EditorUtility.SetDirty(gameCfg);
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AlonRider] Part 6 GameConfig.score.backflipGoal = true ready.");
        }

        [MenuItem("Alon Rider/Part 6/2 Build Part 6 Backflip Test Scene", priority = 62)]
        public static void BuildBackflipSceneMenu()
        {
            EnableBackflipConfigMenu();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Part5Scene) == null)
                AlonRiderPart5Tools.BuildRecoverySceneMenu();

            var scene = EditorSceneManager.OpenScene(Part5Scene, OpenSceneMode.Single);
            var gm = Object.FindFirstObjectByType<GameManager>();
            if (gm != null)
            {
                var flipAudio = Object.FindFirstObjectByType<RiderFlipAudio>();
                if (flipAudio == null)
                    flipAudio = gm.gameObject.AddComponent<RiderFlipAudio>();

                var so = new SerializedObject(gm);
                var prop = so.FindProperty("flipAudio");
                if (prop != null)
                {
                    prop.objectReferenceValue = flipAudio;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                // Ensure GameManager uses the updated GameConfig asset with backflipGoal enabled
                GameConfig gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
                var cfgProp = so.FindProperty("config");
                if (cfgProp != null && gameCfg != null)
                {
                    cfgProp.objectReferenceValue = gameCfg;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.SaveScene(scene, Part6Scene);
            Debug.Log("[AlonRider] Saved " + Part6Scene + ". Catch a Medium or Large wave, launch Big Air (TALON / Space), press FLIP (or F / Swipe Down) and try Clean, Sketchy, and Diskarsya landings!");
        }
    }
}
