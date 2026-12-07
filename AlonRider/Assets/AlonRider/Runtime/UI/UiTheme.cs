using UnityEngine;

namespace AlonRider.UI
{
    /// <summary>Colours and text sizes of the UI. One place, so the look can change without touching the views.</summary>
    public static class UiTheme
    {
        public static readonly Color Text = new Color(1f, 1f, 1f, 1f);
        public static readonly Color TextDim = new Color(1f, 1f, 1f, 0.72f);
        public static readonly Color Accent = new Color(1f, 0.85f, 0.30f, 1f);
        public static readonly Color Good = new Color(0.55f, 1f, 0.75f, 1f);
        public static readonly Color Bad = new Color(1f, 0.52f, 0.46f, 1f);

        public static readonly Color Dim = new Color(0.02f, 0.07f, 0.12f, 0.58f);
        public static readonly Color Panel = new Color(0.05f, 0.13f, 0.21f, 0.94f);
        public static readonly Color Button = new Color(0.14f, 0.30f, 0.44f, 1f);
        public static readonly Color ButtonSelected = new Color(0.95f, 0.72f, 0.20f, 1f);
        public static readonly Color ButtonText = new Color(1f, 1f, 1f, 1f);
        public static readonly Color ButtonTextOnSelected = new Color(0.10f, 0.08f, 0.02f, 1f);
        public static readonly Color Chip = new Color(0.02f, 0.08f, 0.14f, 0.42f);

        public static readonly Color PadIdle = new Color(1f, 1f, 1f, 0.26f);
        public static readonly Color PadHeld = new Color(1f, 0.85f, 0.30f, 0.80f);
        public static readonly Color PadTalon = new Color(0.55f, 0.92f, 1f, 0.30f);

        public static Color ToneColor(AlonRider.Game.StatusTone tone)
        {
            switch (tone)
            {
                case AlonRider.Game.StatusTone.Good: return Good;
                case AlonRider.Game.StatusTone.Bad: return Bad;
                default: return Text;
            }
        }
    }
}
