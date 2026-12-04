using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>Cached shader property IDs (never call Shader.PropertyToID per frame).</summary>
    public static class OceanShaderIds
    {
        // Ocean frame arrays (see AROcean.hlsl)
        public static readonly int Params = Shader.PropertyToID("_AR_Params");
        public static readonly int SwellA = Shader.PropertyToID("_AR_SwellA");
        public static readonly int SwellB = Shader.PropertyToID("_AR_SwellB");
        public static readonly int WaveA = Shader.PropertyToID("_AR_WaveA");
        public static readonly int WaveB = Shader.PropertyToID("_AR_WaveB");
        public static readonly int NoiseTex = Shader.PropertyToID("_AR_NoiseTex");

        // Sky / sun / fog globals (see ARCommon.hlsl)
        public static readonly int SunDir = Shader.PropertyToID("_AR_SunDir");
        public static readonly int Fog = Shader.PropertyToID("_AR_Fog");
        public static readonly int SkyHorizon = Shader.PropertyToID("_AR_SkyHorizon");
        public static readonly int SkyMid = Shader.PropertyToID("_AR_SkyMid");
        public static readonly int SkyZenith = Shader.PropertyToID("_AR_SkyZenith");
        public static readonly int SkyParams0 = Shader.PropertyToID("_AR_SkyParams0");
        public static readonly int SunGlowColor = Shader.PropertyToID("_AR_SunGlowColor");
        public static readonly int SunDiscColor = Shader.PropertyToID("_AR_SunDiscColor");
        public static readonly int SunParams = Shader.PropertyToID("_AR_SunParams");
        public static readonly int CloudColor = Shader.PropertyToID("_AR_CloudColor");
        public static readonly int CloudSunTint = Shader.PropertyToID("_AR_CloudSunTint");
        public static readonly int CloudParams0 = Shader.PropertyToID("_AR_CloudParams0");
        public static readonly int CloudParams1 = Shader.PropertyToID("_AR_CloudParams1");
    }
}
