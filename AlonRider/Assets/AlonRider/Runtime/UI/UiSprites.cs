using UnityEngine;

namespace AlonRider.UI
{
    /// <summary>
    /// Sprites made in code (no art files): a 9-sliced rounded rectangle, a disc and a triangle. Created once, white, tinted by Image.color.
    /// </summary>
    public static class UiSprites
    {
        private static Sprite _round;
        private static Sprite _disc;
        private static Sprite _ring;
        private static Sprite _arrow;
        private static Sprite _white;

        /// <summary>Radius 16 of 64, border 20 so it slices cleanly at any size.</summary>
        public static Sprite RoundedRect
        {
            get
            {
                if (_round == null) _round = MakeRounded(64, 18f, 22f);
                return _round;
            }
        }

        public static Sprite Disc
        {
            get
            {
                if (_disc == null) _disc = MakeRounded(64, 32f, 0f);
                return _disc;
            }
        }

        /// <summary>Anti-aliased circular ring for radial rotation meters.</summary>
        public static Sprite Ring
        {
            get
            {
                if (_ring == null) _ring = MakeRing(128, 0.70f, 0.94f);
                return _ring;
            }
        }

        /// <summary>Right-pointing triangle; rotate the Image by 180 for the left pad.</summary>
        public static Sprite Arrow
        {
            get
            {
                if (_arrow == null) _arrow = MakeArrow(64);
                return _arrow;
            }
        }

        public static Sprite White
        {
            get
            {
                if (_white == null)
                {
                    var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                    t.hideFlags = HideFlags.HideAndDontSave;
                    var px = new Color32[16];
                    for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                    t.SetPixels32(px);
                    t.Apply(false, true);
                    _white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                    _white.hideFlags = HideFlags.HideAndDontSave;
                }
                return _white;
            }
        }

        private static Sprite MakeRounded(int size, float radius, float border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // signed distance to a rounded square centred in the texture, 1 px anti-aliasing
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                    float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float a = Mathf.Clamp01(0.5f - dist);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var rect = new Rect(0, 0, size, size);
            var border4 = new Vector4(border, border, border, border);
            Sprite s = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border4);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        private static Sprite MakeArrow(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            // triangle with corners (0.2, 0.1) (0.2, 0.9) (0.85, 0.5), anti-aliased by 4x4 supersampling
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float u = (x + (sx + 0.5f) / 4f) / size;
                            float v = (y + (sy + 0.5f) / 4f) / size;
                            if (u < 0.2f || u > 0.85f) continue;
                            float halfH = 0.4f * (0.85f - u) / 0.65f;
                            if (Mathf.Abs(v - 0.5f) <= halfH) hit++;
                        }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 16));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        private static Sprite MakeRing(int size, float innerNorm, float outerNorm)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float half = size * 0.5f;
            float rIn = innerNorm * half;
            float rOut = outerNorm * half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dy = (y + 0.5f) - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float aIn = Mathf.Clamp01((r - rIn) + 0.5f);
                    float aOut = Mathf.Clamp01((rOut - r) + 0.5f);
                    float a = Mathf.Min(aIn, aOut);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }
    }
}
