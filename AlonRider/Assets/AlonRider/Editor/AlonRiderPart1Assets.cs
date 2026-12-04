using UnityEditor;
using UnityEngine;
using AlonRider.Core;
using AlonRider.Ocean;

namespace AlonRider.EditorTools
{
    /// <summary>Creates the Part 1 ScriptableObject configs and materials (only if missing, so tuned values survive re-runs).</summary>
    public static class AlonRiderPart1Assets
    {
        public const string Configs = AlonRiderProjectSetup.Root + "/Configs";
        public const string Materials = AlonRiderProjectSetup.Root + "/Materials";

        [MenuItem("Alon Rider/Part 1/3 Create Config Assets And Materials", priority = 3)]
        public static void CreateAll()
        {
            AlonRiderProjectSetup.EnsureFolders();

            var ocean = LoadOrCreate<OceanConfig>(Configs + "/OceanConfig.asset", null);
            var small = LoadOrCreate<WaveSizeConfig>(Configs + "/WaveSize_Small.asset", c => c.ApplyDefaults(WaveSizeClass.Small));
            var medium = LoadOrCreate<WaveSizeConfig>(Configs + "/WaveSize_Medium.asset", c => c.ApplyDefaults(WaveSizeClass.Medium));
            var large = LoadOrCreate<WaveSizeConfig>(Configs + "/WaveSize_Large.asset", c => c.ApplyDefaults(WaveSizeClass.Large));
            var spawn = LoadOrCreate<WaveSpawnConfig>(Configs + "/WaveSpawnConfig.asset", c =>
            {
                c.small = small;
                c.medium = medium;
                c.large = large;
            });
            // Re-link in case the user deleted one of the size assets.
            if (spawn.small == null) spawn.small = small;
            if (spawn.medium == null) spawn.medium = medium;
            if (spawn.large == null) spawn.large = large;
            EditorUtility.SetDirty(spawn);

            var look = LoadOrCreate<OceanLookConfig>(Configs + "/OceanLookConfig.asset", null);
            LoadOrCreate<SkyConfig>(Configs + "/SkyConfig.asset", null);
            LoadOrCreate<QualityTierConfig>(Configs + "/QualityTierConfig.asset", null);

            Material water = LoadOrCreateMaterial("AlonRider/Ocean", Materials + "/AR_Ocean.mat");
            Material waterLow = LoadOrCreateMaterial("AlonRider/Ocean Low", Materials + "/AR_OceanLow.mat");
            LoadOrCreateMaterial("AlonRider/Sky", Materials + "/AR_Sky.mat");
            if (water != null) look.ApplyTo(water);
            if (waterLow != null) look.ApplyTo(waterLow);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AlonRider] Step 3 done: configs in " + Configs + ", materials in " + Materials + ".");
        }

        public static T LoadOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var so = ScriptableObject.CreateInstance<T>();
            if (init != null) init(so);
            AssetDatabase.CreateAsset(so, path);
            return so;
        }

        public static Material LoadOrCreateMaterial(string shaderName, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("[AlonRider] Shader '" + shaderName + "' not found. Look for shader compile errors in the Console (Runtime/Shaders).");
                return null;
            }
            var m = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
