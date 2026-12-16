using AlonRider.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Draws the water: one camera-following grid mesh whose vertices are displaced in the vertex shader from the
    /// SAME OceanFrame the CPU samples. Each LateUpdate it uploads the Render frame as global shader arrays,
    /// moves the mesh (snapped to the centre cell size so near vertices never swim) and keeps material look in sync.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class OceanRenderer : MonoBehaviour
    {
        [SerializeField, Tooltip("Colours/foam tunables pushed into the water material.")]
        private OceanLookConfig look;

        [SerializeField, Tooltip("Per-tier mesh density and shader level. If a QualityTierManager exists its config wins.")]
        private QualityTierConfig tierConfig;

        [SerializeField, Tooltip("Material using AlonRider/Ocean (used for Medium and High).")]
        private Material fullMaterial;

        [SerializeField, Tooltip("Material using AlonRider/Ocean Low (used for Low).")]
        private Material lowMaterial;

        [SerializeField, Tooltip("The mesh centres on this Transform (camera or rider). Defaults to the main camera.")]
        private Transform follow;

        [SerializeField, Tooltip("Ignore the device tier and use the one below (Editor testing).")]
        private bool overrideTier;

        [SerializeField, Tooltip("Tier used when 'Override Tier' is ticked.")]
        private QualityTier tierOverride = QualityTier.High;

        private readonly Vector4[] _params = new Vector4[OceanFrame.ParamCount];
        private readonly Vector4[] _swellA = new Vector4[OceanFrame.MaxSwells];
        private readonly Vector4[] _swellB = new Vector4[OceanFrame.MaxSwells];
        private readonly Vector4[] _waveA = new Vector4[OceanFrame.MaxWaves];
        private readonly Vector4[] _waveB = new Vector4[OceanFrame.MaxWaves];

        private GameObject _meshObject;
        private Transform _meshTransform;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private Material _material;
        private float _snapStep = 0.25f;
        private int _lookRevision = -1;
        private QualityTier _builtTier = (QualityTier)(-1);

        public Material RuntimeMaterial { get { return _material; } }
        public QualityTier ActiveTier { get { return _builtTier; } }

        private void Start()
        {
            if (follow == null && Camera.main != null) follow = Camera.main.transform;
            BuildFor(ResolveTier());
        }

        private void OnEnable()
        {
            QualityTierManager.TierChanged += OnTierChanged;
        }

        private void OnDisable()
        {
            QualityTierManager.TierChanged -= OnTierChanged;
        }

        private void OnDestroy()
        {
            DestroyRuntimeObjects();
        }

        private QualityTier ResolveTier()
        {
            return overrideTier ? tierOverride : QualityTierManager.Current;
        }

        private void OnTierChanged(QualityTier tier)
        {
            if (!overrideTier) BuildFor(tier);
        }

        private void BuildFor(QualityTier tier)
        {
            QualityTierConfig cfg = QualityTierManager.Config != null ? QualityTierManager.Config : tierConfig;
            if (cfg == null) { Debug.LogError("[OceanRenderer] No QualityTierConfig available.", this); return; }
            if (fullMaterial == null || lowMaterial == null) { Debug.LogError("[OceanRenderer] Assign both water materials.", this); return; }

            QualityTierConfig.Entry e = cfg.Get(tier);
            DestroyRuntimeObjects();

            OceanNoiseTexture.GetOrCreate(e.noiseTextureSize);

            _mesh = OceanMeshBuilder.Build(e.oceanGridResolution, e.oceanInnerExtent, e.oceanOuterExtent, out _snapStep);

            Material source = e.waterShader == WaterShaderLevel.Low ? lowMaterial : fullMaterial;
            _material = new Material(source) { name = "AR_Ocean_Runtime_" + e.name };
            if (e.waterShader == WaterShaderLevel.Medium) _material.EnableKeyword("AR_LITE_DETAIL");
            else _material.DisableKeyword("AR_LITE_DETAIL");
            if (e.waterShader == WaterShaderLevel.Full) _material.EnableKeyword("AR_CAUSTICS");
            else _material.DisableKeyword("AR_CAUSTICS");

            _meshObject = new GameObject("OceanSurface");
            _meshObject.transform.SetParent(transform, false);
            _meshObject.hideFlags = HideFlags.DontSave;
            _meshTransform = _meshObject.transform;
            _meshFilter = _meshObject.AddComponent<MeshFilter>();
            _meshFilter.sharedMesh = _mesh;
            _meshRenderer = _meshObject.AddComponent<MeshRenderer>();
            _meshRenderer.sharedMaterial = _material;
            _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
            _meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            _meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _meshRenderer.allowOcclusionWhenDynamic = false;

            _builtTier = tier;
            _lookRevision = -1;
            ApplyLook();
        }

        private void DestroyRuntimeObjects()
        {
            if (_meshObject != null) Destroy(_meshObject);
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
            _meshObject = null;
            _mesh = null;
            _material = null;
        }

        private void ApplyLook()
        {
            if (look == null || _material == null) return;
            look.ApplyTo(_material);
            _lookRevision = look.Revision;
        }

        private void LateUpdate()
        {
            if (_meshTransform == null) return;
            OceanFrame frame = OceanSurface.Render;
            if (frame == null || !frame.IsCreated) return;

            if (look != null && look.Revision != _lookRevision) ApplyLook();
            Upload(frame);

            if (follow != null)
            {
                Vector3 p = follow.position;
                float x = Mathf.Round(p.x / _snapStep) * _snapStep;
                float z = Mathf.Round(p.z / _snapStep) * _snapStep;
                _meshTransform.position = new Vector3(x, 0f, z);
            }
        }

        private void Upload(OceanFrame frame)
        {
            var d = frame.Data;
            for (int i = 0; i < OceanFrame.ParamCount; i++) _params[i] = ToVector(d[i]);
            for (int i = 0; i < OceanFrame.MaxSwells; i++)
            {
                _swellA[i] = ToVector(d[OceanFrame.SwellA + i]);
                _swellB[i] = ToVector(d[OceanFrame.SwellB + i]);
            }
            for (int i = 0; i < OceanFrame.MaxWaves; i++)
            {
                _waveA[i] = ToVector(d[OceanFrame.WaveA + i]);
                _waveB[i] = ToVector(d[OceanFrame.WaveB + i]);
            }
            Shader.SetGlobalVectorArray(OceanShaderIds.Params, _params);
            Shader.SetGlobalVectorArray(OceanShaderIds.SwellA, _swellA);
            Shader.SetGlobalVectorArray(OceanShaderIds.SwellB, _swellB);
            Shader.SetGlobalVectorArray(OceanShaderIds.WaveA, _waveA);
            Shader.SetGlobalVectorArray(OceanShaderIds.WaveB, _waveB);
        }

        private static Vector4 ToVector(Unity.Mathematics.float4 v)
        {
            return new Vector4(v.x, v.y, v.z, v.w);
        }

        /// <summary>Uploads a frame's arrays to any ComputeShader (used by the compare tool).</summary>
        public static void UploadTo(ComputeShader cs, OceanFrame frame)
        {
            var p = new Vector4[OceanFrame.ParamCount];
            var sa = new Vector4[OceanFrame.MaxSwells];
            var sb = new Vector4[OceanFrame.MaxSwells];
            var wa = new Vector4[OceanFrame.MaxWaves];
            var wb = new Vector4[OceanFrame.MaxWaves];
            var d = frame.Data;
            for (int i = 0; i < p.Length; i++) p[i] = ToVector(d[i]);
            for (int i = 0; i < sa.Length; i++) { sa[i] = ToVector(d[OceanFrame.SwellA + i]); sb[i] = ToVector(d[OceanFrame.SwellB + i]); }
            for (int i = 0; i < wa.Length; i++) { wa[i] = ToVector(d[OceanFrame.WaveA + i]); wb[i] = ToVector(d[OceanFrame.WaveB + i]); }
            cs.SetVectorArray(OceanShaderIds.Params, p);
            cs.SetVectorArray(OceanShaderIds.SwellA, sa);
            cs.SetVectorArray(OceanShaderIds.SwellB, sb);
            cs.SetVectorArray(OceanShaderIds.WaveA, wa);
            cs.SetVectorArray(OceanShaderIds.WaveB, wb);
        }
    }
}
