using TMPro;
using UnityEngine;

namespace AlonRider.UI
{
    /// <summary>
    /// The one font of the UI. The TextMeshPro default font (LiberationSans SDF from "TMP Essential Resources") is used when it exists: a static
    /// atlas, nothing generated at run time. If the Essentials were not imported, a dynamic font asset is built from Unity's built-in font as a
    /// fallback (a little slower on the first frames, and the shaders still have to be in the build: import the Essentials, see PART3_GUIDE.md).
    /// </summary>
    public static class UiFont
    {
        private static TMP_FontAsset _font;
        private const string WarmUp = " 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,:;!?'\"()+-x/%&*#=@_<>";

        public static TMP_FontAsset Get()
        {
            if (_font != null) return _font;

            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
            {
                _font = TMP_Settings.defaultFontAsset;
                return _font;
            }

            Font builtin = null;
#if UNITY_6000_0_OR_NEWER
            builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            if (builtin != null)
            {
                _font = TMP_FontAsset.CreateFontAsset(builtin);
                if (_font != null)
                {
                    _font.hideFlags = HideFlags.HideAndDontSave;
                    string missing;
                    _font.TryAddCharacters(WarmUp, out missing);   // fill the atlas now so no glyph is generated during play
                }
            }
            if (_font == null) Debug.LogError("[AlonRider] No TextMeshPro font. Import TMP Essential Resources (Window > TextMeshPro > Import TMP Essential Resources).");
            return _font;
        }
    }
}
