using UnityEngine;

namespace AlonRider.UI
{
    /// <summary>The on-screen rectangles of the HUD, in UI units, origin at the top-left of the SAFE area, y pointing down.</summary>
    public struct HudRects
    {
        public Rect score;       // Puntos + value + Best (Score mode)
        public Rect lives;       // board icons (Score mode)
        public Rect combo;       // multiplier, pending points, timer bar (Score mode)
        public Rect rideTime;    // "Oras 02:15" (Chill mode); shares the corner with the score block
        public Rect camera;      // camera selector button (Sunod / Tabi / Malapit), left of pause
        public Rect pause;       // pause button, top right
        public Rect popup;       // trick names, events
        public Rect goal;        // Hamon line (Score mode)
        public Rect status;      // steady message
        public Rect tip;         // first-run tip, bottom centre
    }

    /// <summary>
    /// All layout numbers of the UI in one place, as pure functions (no engine state), so a unit test can check small phones, big tablets and
    /// notches without a device. "UI unit" = 1 dp at the chosen scale: a 70 unit pad is about 11 mm on any device.
    /// </summary>
    public static class UiLayout
    {
        public const float Margin = 12f;
        public const float PauseSize = 48f;
        public const float CamButtonWidth = 68f;
        public const float ScoreBlockWidth = 196f;
        /// <summary>Smallest size of anything that can be tapped, UI units (about 7 mm; Android guidance is 48 dp).</summary>
        public const float MinTouch = 44f;

        // Pad geometry must match RiderConfig defaults (padWidthDp 70, padHeightDp 62, padGapDp 10, padMarginDp 16).
        public const float PadWidth = 70f, PadHeight = 62f, PadGap = 10f, PadMargin = 16f;

        // Natural (unscaled) card sizes of the three menus, in UI units. The views build to these; UiLayoutTests checks they fit.
        public static readonly Vector2 MainMenuCard = new Vector2(440f, 292f);
        public static readonly Vector2 MainMenuCardWithResume = new Vector2(440f, 352f);
        public static readonly Vector2 PauseCard = new Vector2(560f, 328f);
        public static readonly Vector2 GameOverCard = new Vector2(440f, 298f);

        /// <summary>
        /// Pixels per UI unit. Screen.dpi / 160 (Android's dp), at least 1 and at most 4. Tablets and big screens (more than 600 units tall)
        /// are enlarged up to 1.5x so the HUD does not look tiny.
        /// </summary>
        public static float CanvasScale(float dpi, float screenHeightPx)
        {
            float d = dpi > 1f ? dpi : 160f;
            float s = Mathf.Clamp(d / 160f, 1f, 4f);
            float heightUnits = screenHeightPx / s;
            float boost = heightUnits > 600f ? Mathf.Min(1.5f, heightUnits / 600f) : 1f;
            return s * boost;
        }

        /// <summary>Scale (at most 1) that makes a card of the given natural size fit in the available area.</summary>
        public static float FitScale(float cardW, float cardH, float availW, float availH)
        {
            if (cardW <= 0f || cardH <= 0f) return 1f;
            return Mathf.Min(1f, Mathf.Min(availW / cardW, availH / cardH));
        }

        public static HudRects Hud(float safeW, float safeH)
        {
            var r = new HudRects();
            float m = Margin;
            r.score = new Rect(m, 8f, ScoreBlockWidth, 64f);
            r.lives = new Rect(m, 74f, ScoreBlockWidth, 26f);
            r.combo = new Rect(m, 102f, ScoreBlockWidth, 36f);
            r.rideTime = new Rect(m, 8f, 150f, 28f);
            r.pause = new Rect(safeW - m - PauseSize, 8f, PauseSize, PauseSize);
            r.camera = new Rect(r.pause.x - 8f - CamButtonWidth, 8f, CamButtonWidth, PauseSize);

            // the centre column lives between the score block and the camera/pause buttons
            float x0 = m + ScoreBlockWidth + 12f;
            float x1 = r.camera.x - 12f;
            // on a short screen the top of the right pad column reaches up beside the status line: keep clear of it
            float padColumnTop = safeH - (PadMargin + 3f * PadHeight + 2f * PadGap);
            if (padColumnTop < 76f + 28f + 4f) x1 = Mathf.Min(x1, safeW - PadMargin - PadWidth - 10f);
            float span = Mathf.Max(80f, x1 - x0);
            float width = Mathf.Min(560f, span);
            float cx = Mathf.Clamp(safeW * 0.5f, x0 + width * 0.5f, x1 - width * 0.5f);
            float left = cx - width * 0.5f;
            r.popup = new Rect(left, 8f, width, 40f);
            r.goal = new Rect(left, 50f, width, 24f);
            r.status = new Rect(left, 76f, width, 28f);

            // the tip sits at the bottom between the left pads and the right pad column
            float leftPadsEdge = PadMargin + PadWidth + PadGap + PadWidth + 10f;
            float rightColEdge = safeW - PadMargin - PadWidth - 10f;
            float tipSpan = Mathf.Max(80f, rightColEdge - leftPadsEdge);
            float tipW = Mathf.Min(520f, tipSpan);
            float tipX = Mathf.Clamp(safeW * 0.5f - tipW * 0.5f, leftPadsEdge, rightColEdge - tipW);
            r.tip = new Rect(tipX, safeH - PadMargin - 54f, tipW, 54f);
            return r;
        }

        /// <summary>
        /// A pad rectangle from RiderTouchLayout (screen pixels, origin bottom-left) as a UI rectangle (units, origin top-left of the safe area).
        /// </summary>
        public static Rect PadToUi(Rect padPixels, Rect safePixels, float scale)
        {
            float x = (padPixels.xMin - safePixels.xMin) / scale;
            float w = padPixels.width / scale;
            float h = padPixels.height / scale;
            float yTop = (safePixels.yMax - padPixels.yMax) / scale;
            return new Rect(x, yTop, w, h);
        }
    }
}
