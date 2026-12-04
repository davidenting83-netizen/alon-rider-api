using System.Text;
using AlonRider.Core;
using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Developer overlay: FPS, tier, wave list, last CPU/GPU compare. Rebuilt 4x per second.
    /// Developer-only text (not localized, not shipped): stripped from release builds.
    /// </summary>
    public sealed class OceanDebugHud : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private WaveManager waves;
        [SerializeField] private OceanRenderer oceanRenderer;
        [SerializeField] private OceanDebugCompare compare;
        [SerializeField, Tooltip("Text size relative to a 1080p screen.")] private float scale = 1f;

        private readonly StringBuilder _sb = new StringBuilder(512);
        private string _text = string.Empty;
        private float _nextRebuild;
        private float _smoothDt = 0.016f;
        private GUIStyle _style;

        private void Update()
        {
            _smoothDt += (Time.unscaledDeltaTime - _smoothDt) * 0.05f;
            if (Time.unscaledTime < _nextRebuild) return;
            _nextRebuild = Time.unscaledTime + 0.25f;

            _sb.Clear();
            _sb.Append("FPS ").Append((1f / Mathf.Max(0.0001f, _smoothDt)).ToString("0"))
               .Append("  (").Append((_smoothDt * 1000f).ToString("0.0")).Append(" ms)");
            if (oceanRenderer != null) _sb.Append("   tier ").Append(oceanRenderer.ActiveTier);
            _sb.Append('\n');

            if (waves != null)
            {
                for (int i = 0; i < waves.SlotCount; i++)
                {
                    WaveInfo w;
                    if (!waves.TryGetWave(i, out w)) { _sb.Append(i).Append(": -\n"); continue; }
                    _sb.Append(i).Append(i == waves.CurrentSlot ? " * " : (i == waves.UpcomingSlot ? " > " : "   "))
                       .Append(w.size).Append(" H").Append(w.height.ToString("0.0"))
                       .Append("  d ").Append(w.distanceFromCrest.ToString("0"))
                       .Append("  peel ").Append(w.peelX.ToString("0"))
                       .Append("  amp ").Append(w.amplitude.ToString("0.00")).Append('\n');
                }
            }
            if (compare != null && compare.LastResult.valid)
            {
                _sb.Append("Compare ").Append(compare.LastResult.pass ? "PASS" : "FAIL")
                   .Append("  disp ").Append((compare.LastResult.maxDisplaceError * 1000f).ToString("0.00")).Append(" mm")
                   .Append("  h ").Append((compare.LastResult.maxHeightError * 1000f).ToString("0.00")).Append(" mm");
            }
            _text = _sb.ToString();
        }

        private void OnGUI()
        {
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { richText = false, alignment = TextAnchor.UpperLeft };
                _style.normal.textColor = Color.white;
            }
            _style.fontSize = Mathf.RoundToInt(Mathf.Max(10f, Screen.height / 54f * scale));
            Rect safe = Screen.safeArea;
            GUI.Label(new Rect(safe.x + 12f, Screen.height - safe.yMax + 8f, Screen.width * 0.6f, Screen.height * 0.5f), _text, _style);
        }
#endif
    }
}
