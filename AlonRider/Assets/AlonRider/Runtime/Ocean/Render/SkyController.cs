using UnityEngine;
using UnityEngine.Rendering;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Pushes SkyConfig into the sky/water shaders (global vectors), the directional light, ambient and Unity fog.
    /// Runs in Edit mode too, so the sky is visible in the Scene view while you tweak it.
    /// </summary>
    [ExecuteAlways]
    public sealed class SkyController : MonoBehaviour
    {
        [SerializeField] private SkyConfig config;
        [SerializeField, Tooltip("Directional light that represents the sun.")] private Light sunLight;
        [SerializeField, Tooltip("Material using AlonRider/Sky (assigned as the scene skybox).")] private Material skyMaterial;

        private int _revision = -1;

        private void OnEnable() { Apply(); }

        private void Update()
        {
            if (config != null && config.Revision != _revision) Apply();
        }

        [ContextMenu("Apply Now")]
        public void Apply()
        {
            if (config == null) return;
            _revision = config.Revision;

            Vector3 sd = config.sunDirection.sqrMagnitude > 1e-6f ? config.sunDirection.normalized : Vector3.up;
            Shader.SetGlobalVector(OceanShaderIds.SunDir, new Vector4(sd.x, sd.y, sd.z, 0f));
            Shader.SetGlobalVector(OceanShaderIds.Fog, new Vector4(config.fogDistance, config.fogHorizonY, 0f, 0f));
            Shader.SetGlobalVector(OceanShaderIds.SkyHorizon, config.horizon);
            Shader.SetGlobalVector(OceanShaderIds.SkyMid, config.mid);
            Shader.SetGlobalVector(OceanShaderIds.SkyZenith, config.zenith);
            Shader.SetGlobalVector(OceanShaderIds.SkyParams0, config.gradientEdges);
            Shader.SetGlobalVector(OceanShaderIds.SunGlowColor, config.sunGlowColor);
            Shader.SetGlobalVector(OceanShaderIds.SunDiscColor, config.sunDiscColor);
            Shader.SetGlobalVector(OceanShaderIds.SunParams, config.sunParams);
            Shader.SetGlobalVector(OceanShaderIds.CloudColor, config.cloudColor);
            Shader.SetGlobalVector(OceanShaderIds.CloudSunTint, config.cloudSunTint);
            Shader.SetGlobalVector(OceanShaderIds.CloudParams0, config.cloudParams0);
            Shader.SetGlobalVector(OceanShaderIds.CloudParams1, config.cloudParams1);

            if (sunLight != null)
            {
                sunLight.type = LightType.Directional;
                sunLight.transform.rotation = Quaternion.LookRotation(-sd, Vector3.up);
                sunLight.color = config.sunLightColor;
                sunLight.intensity = config.sunLightIntensity;
                sunLight.shadows = LightShadows.Soft;
                RenderSettings.sun = sunLight;
            }

            if (skyMaterial != null) RenderSettings.skybox = skyMaterial;

            float k = config.ambientIntensity;
            Color sky = config.ambientSky * k;
            Color ground = config.ambientGround * k;
            sky.a = 1f;
            ground.a = 1f;
            Color equator = Color.Lerp(sky, ground, 0.5f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;

            // Unity exp2 fog: factor = exp(-(density*dist)^2). With density = 1/D this equals the water shader's haze.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 1f / Mathf.Max(1f, config.fogDistance);
            RenderSettings.fogColor = new Color(config.horizon.x, config.horizon.y, config.horizon.z, 1f);
        }
    }
}
