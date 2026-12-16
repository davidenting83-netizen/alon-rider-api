using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Procedural soft-mist and bubble textures + URP Particle Unlit materials created once per VFX controller.
    /// Avoids requiring external PNG sprites while staying crisp and GPU-friendly on mobile ASTC/URP.
    /// </summary>
    internal sealed class VfxProceduralTextures
    {
        public Texture2D SprayTex { get; private set; }
        public Texture2D BubbleTex { get; private set; }
        public Material SprayMat { get; private set; }
        public Material BubbleMat { get; private set; }

        public VfxProceduralTextures()
        {
            SprayTex = BuildSoftSprayTexture(64);
            BubbleTex = BuildBubbleTexture(64);
            SprayMat = CreateParticleMaterial(SprayTex, "AR_VfxSpray_Mat", new Color(1f, 1f, 1f, 0.92f));
            BubbleMat = CreateParticleMaterial(BubbleTex, "AR_VfxBubble_Mat", new Color(0.88f, 0.97f, 1f, 0.85f));
        }

        public void Dispose()
        {
            DestroySafe(SprayMat);
            DestroySafe(BubbleMat);
            DestroySafe(SprayTex);
            DestroySafe(BubbleTex);
            SprayMat = null;
            BubbleMat = null;
            SprayTex = null;
            BubbleTex = null;
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        private static Material CreateParticleMaterial(Texture2D tex, string matName, Color tint)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            var m = new Material(s) { name = matName };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);

            // Configure transparent soft-particle blending cleanly across URP Particle Unlit
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_ColorMode")) m.SetFloat("_ColorMode", 0f); // Multiply with vertex color
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            return m;
        }

        private static Texture2D BuildSoftSprayTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "AR_ProcSprayTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            float inv = 2f / (size - 1);
            for (int y = 0; y < size; y++)
            {
                float ny = y * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Multi-lobed organic misty water puff falloff
                    float wobble = 0.08f * Mathf.Sin(nx * 5.2f + ny * 3.1f) + 0.05f * Mathf.Cos(ny * 6.4f - nx * 4.0f);
                    float edge = Mathf.Clamp01(1f - (r + wobble));
                    float alpha = edge * edge * (3f - 2f * edge);
                    px[y * size + x] = new Color(1f, 1f, 1f, alpha * 0.92f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Texture2D BuildBubbleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "AR_ProcBubbleTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            float inv = 2f / (size - 1);
            for (int y = 0; y < size; y++)
            {
                float ny = y * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float inside = 1f - Mathf.SmoothStep(0.76f, 0.95f, r);
                    float rim = Mathf.SmoothStep(0.45f, 0.80f, r) * inside;
                    float specDx = nx + 0.30f;
                    float specDy = ny - 0.32f;
                    float spec = Mathf.Exp(-(specDx * specDx + specDy * specDy) * 18f);
                    float alpha = Mathf.Clamp01(rim * 0.72f + inside * 0.16f + spec * 0.90f);
                    px[y * size + x] = new Color(0.95f, 0.99f, 1f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
