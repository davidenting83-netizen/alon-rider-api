using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using AlonRider.Core;
using AlonRider.Game;
using AlonRider.Rider;

namespace AlonRider.UI
{
    /// <summary>
    /// Score HUD: Puntos, Buhay (board icons), Best, combo, Hamon line. Chill HUD: only the ride time.
    /// Both: pause button, trick popup, status line, first-run tip. Every label is a <see cref="CachedLabel"/>: text is written only when it changes.
    /// </summary>
    public sealed class HudView
    {
        private const int MaxLifeIcons = 6;

        private readonly GameManager _gm;
        private readonly RectTransform _root;

        // Score mode
        private readonly RectTransform _scoreGroup;
        private readonly CachedLabel _scoreCaption, _scoreValue, _bestLabel;
        private readonly Image[] _lifeIcons = new Image[MaxLifeIcons];
        private int _livesShownCount = -1;
        private int _livesMax = -1;
        private readonly RectTransform _livesChip;
        private readonly RectTransform _comboGroup;
        private readonly CachedLabel _comboMult, _comboPending;
        private readonly Image _comboBar;
        private float _barShown = -1f;
        private bool _comboVisible = true;
        private readonly CachedLabel _goal;
        private readonly RectTransform _goalChip;

        // Chill mode
        private readonly RectTransform _chillGroup;
        private readonly CachedLabel _rideTime;

        // Both
        private readonly UiButton _cameraButton;
        private readonly UiButton _pauseButton;
        private int _camModeShown = -1;
        private readonly CachedLabel _popup;
        private readonly CachedLabel _status;
        private readonly CachedLabel _tip;
        private readonly RectTransform _tipChip;
        private bool _scoreMode = true;
        private bool _modeKnown;
        private bool _popupShown, _statusShown, _tipShown;
        private float _popupAlpha = -1f;
        private StatusTone _popupTone = (StatusTone)255;
        private int _lastLayoutW = -1, _lastLayoutH = -1;

        // Backflip rotation meter (Part 6)
        private readonly RectTransform _flipMeterGroup;
        private readonly Image _flipSafeZone;
        private readonly Image _flipProgress;
        private readonly RectTransform _flipDotPivot;
        private readonly RectTransform _flipTickLeftPivot;
        private readonly RectTransform _flipTickRightPivot;
        private readonly CachedLabel _flipCenterLabel;
        private readonly TextBuffer _flipScratch = new TextBuffer(24);
        private bool _flipMeterVisible;
        private float _flipTolShown = -1f;
        private float _flipProgressShown = -1f;
        private int _flipDegShown = int.MinValue;
        private bool _flipTooLowShown;
        private bool _flipInZoneShown;

        public Rect PauseRectUnits { get; private set; }
        public Rect CameraRectUnits { get; private set; }

        public HudView(GameManager gm, RectTransform safeRoot, UnityAction onPause, UnityAction onCycleCamera = null)
        {
            _gm = gm;
            _root = UiFactory.NewRect("Hud", safeRoot);
            UiFactory.Stretch(_root);

            // ---- Score group
            _scoreGroup = UiFactory.NewRect("ScoreGroup", _root);
            UiFactory.Stretch(_scoreGroup);
            _scoreCaption = Chip(_scoreGroup, "ScoreChip");
            _scoreCaption.Set(Str.HudScore);
            _scoreValue = UiFactory.NewLabel("ScoreValue", _scoreGroup, 28f, UiTheme.Text, TextAlignmentOptions.Left, true, false, true);
            _bestLabel = UiFactory.NewLabel("Best", _scoreGroup, 13f, UiTheme.Accent, TextAlignmentOptions.Right, true, false, true);

            _livesChip = UiFactory.NewImage("LivesChip", _scoreGroup, UiSprites.RoundedRect, UiTheme.Chip, true, false).rectTransform;
            var livesCaption = UiFactory.NewLabel("LivesCaption", _livesChip, 12f, UiTheme.TextDim, TextAlignmentOptions.Left, false);
            livesCaption.Set(Str.HudLives);
            livesCaption.Text.rectTransform.anchorMin = new Vector2(0f, 0f); livesCaption.Text.rectTransform.anchorMax = new Vector2(0f, 1f);
            livesCaption.Text.rectTransform.pivot = new Vector2(0f, 0.5f);
            livesCaption.Text.rectTransform.anchoredPosition = new Vector2(10f, 0f);
            livesCaption.Text.rectTransform.sizeDelta = new Vector2(54f, 0f);
            for (int i = 0; i < MaxLifeIcons; i++)
            {
                // a board: a long rounded capsule, tilted a little
                Image icon = UiFactory.NewImage("Life" + i, _livesChip, UiSprites.RoundedRect, UiTheme.Accent, true, false);
                var rt = icon.rectTransform;
                rt.anchorMin = new Vector2(0f, 0.5f); rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(30f, 11f);
                rt.anchoredPosition = new Vector2(64f + i * 34f, 0f);
                rt.localEulerAngles = new Vector3(0f, 0f, 12f);
                _lifeIcons[i] = icon;
            }

            _comboGroup = UiFactory.NewImage("ComboChip", _scoreGroup, UiSprites.RoundedRect, UiTheme.Chip, true, false).rectTransform;
            _comboMult = UiFactory.NewLabel("ComboMult", _comboGroup, 24f, UiTheme.Accent, TextAlignmentOptions.Left, true, false, true);
            _comboPending = UiFactory.NewLabel("ComboPending", _comboGroup, 18f, UiTheme.Text, TextAlignmentOptions.Left, true, false, true);
            _comboBar = UiFactory.NewImage("ComboTimer", _comboGroup, UiSprites.White, UiTheme.Accent, false, false);
            _comboBar.type = Image.Type.Filled;
            _comboBar.fillMethod = Image.FillMethod.Horizontal;
            _comboBar.fillAmount = 1f;

            _goalChip = UiFactory.NewImage("GoalChip", _scoreGroup, UiSprites.RoundedRect, UiTheme.Chip, true, false).rectTransform;
            _goal = UiFactory.NewLabel("Goal", _goalChip, 14f, UiTheme.Text, TextAlignmentOptions.Center, false);
            UiFactory.Stretch(_goal.Text.rectTransform);
            _goal.Text.rectTransform.offsetMin = new Vector2(8f, 0f);
            _goal.Text.rectTransform.offsetMax = new Vector2(-8f, 0f);
            UiFactory.AutoSize(_goal, 11f, 14.5f);

            // ---- Chill group (ride time only)
            _chillGroup = UiFactory.NewImage("RideChip", _root, UiSprites.RoundedRect, UiTheme.Chip, true, false).rectTransform;
            _rideTime = UiFactory.NewLabel("RideTime", _chillGroup, 16f, UiTheme.Text, TextAlignmentOptions.Center, true);
            UiFactory.Stretch(_rideTime.Text.rectTransform);

            // ---- shared
            _popup = UiFactory.NewLabel("Popup", _root, 28f, UiTheme.Text, TextAlignmentOptions.Center, true, false, true);
            UiFactory.AutoSize(_popup, 14f, 28f);
            _status = UiFactory.NewLabel("Status", _root, 17f, UiTheme.Text, TextAlignmentOptions.Center, true, false, true);
            UiFactory.AutoSize(_status, 12f, 17f);

            _tipChip = UiFactory.NewImage("TipChip", _root, UiSprites.RoundedRect, new Color(0.02f, 0.08f, 0.14f, 0.78f), true, false).rectTransform;
            _tip = UiFactory.NewLabel("Tip", _tipChip, 15f, UiTheme.Text, TextAlignmentOptions.Center, false, true);
            UiFactory.Stretch(_tip.Text.rectTransform);
            _tip.Text.rectTransform.offsetMin = new Vector2(10f, 4f);
            _tip.Text.rectTransform.offsetMax = new Vector2(-10f, -4f);
            UiFactory.AutoSize(_tip, 11f, 15f);

            _cameraButton = UiFactory.NewButton("Camera", _root, 13f, false, onCycleCamera);
            _cameraButton.Background.color = new Color(0.04f, 0.12f, 0.2f, 0.62f);

            _pauseButton = UiFactory.NewButton("Pause", _root, 22f, false, onPause);
            _pauseButton.Label.Text.text = "II";
            _pauseButton.Background.color = new Color(0.04f, 0.12f, 0.2f, 0.62f);

            // ---- Backflip rotation meter (ring/arc with green landing zone centered at 12 o'clock)
            _flipMeterGroup = UiFactory.NewImage("FlipMeterBg", _root, UiSprites.Disc, new Color(0.02f, 0.08f, 0.14f, 0.52f), false, false).rectTransform;
            Image track = UiFactory.NewImage("FlipTrack", _flipMeterGroup, UiSprites.Ring, UiTheme.FlipMeterTrack, false, false);
            UiFactory.Stretch(track.rectTransform);

            _flipSafeZone = UiFactory.NewImage("FlipSafeZone", _flipMeterGroup, UiSprites.Ring, UiTheme.FlipMeterSafeZone, false, false);
            UiFactory.Stretch(_flipSafeZone.rectTransform);
            _flipSafeZone.type = Image.Type.Filled;
            _flipSafeZone.fillMethod = Image.FillMethod.Radial360;
            _flipSafeZone.fillOrigin = (int)Image.Origin360.Top;
            _flipSafeZone.fillClockwise = true;

            _flipProgress = UiFactory.NewImage("FlipProgress", _flipMeterGroup, UiSprites.Ring, UiTheme.FlipMeterProgress, false, false);
            UiFactory.Stretch(_flipProgress.rectTransform);
            _flipProgress.type = Image.Type.Filled;
            _flipProgress.fillMethod = Image.FillMethod.Radial360;
            _flipProgress.fillOrigin = (int)Image.Origin360.Top;
            _flipProgress.fillClockwise = true;
            _flipProgress.fillAmount = 0f;

            _flipDotPivot = UiFactory.NewRect("FlipDotPivot", _flipMeterGroup);
            UiFactory.Stretch(_flipDotPivot);
            Image dot = UiFactory.NewImage("FlipDot", _flipDotPivot, UiSprites.Disc, UiTheme.Text, false, false);
            dot.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            dot.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            dot.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            dot.rectTransform.sizeDelta = new Vector2(10f, 10f);

            // Colorblind-safe physical radial bracket ticks marking exact landing zone boundaries
            _flipTickLeftPivot = CreateBracketTick("FlipTickL", _flipMeterGroup);
            _flipTickRightPivot = CreateBracketTick("FlipTickR", _flipMeterGroup);

            _flipCenterLabel = UiFactory.NewLabel("FlipLabel", _flipMeterGroup, 14f, UiTheme.Text, TextAlignmentOptions.Center, true, true, true);
            UiFactory.Stretch(_flipCenterLabel.Text.rectTransform);
            _flipCenterLabel.Text.rectTransform.offsetMin = new Vector2(8f, 8f);
            _flipCenterLabel.Text.rectTransform.offsetMax = new Vector2(-8f, -8f);
            UiFactory.AutoSize(_flipCenterLabel, 10.5f, 14f);

            PlaceAll(UiLayout.Hud(640f, 360f));      // a first guess; Layout() runs with the real size before the first frame
            UiFactory.PlaceTopLeft(_flipMeterGroup, new Rect(640f * 0.5f - 46f, 114f, 92f, 92f));
            _flipMeterGroup.gameObject.SetActive(false);
            _popup.SetActive(false); _status.SetActive(false); _tipChip.gameObject.SetActive(false);
            _root.gameObject.SetActive(false);
        }

        // Builds a chip behind the score block and returns the "Puntos" caption that sits on it.
        private CachedLabel Chip(RectTransform parent, string name)
        {
            Image chip = UiFactory.NewImage(name, parent, UiSprites.RoundedRect, UiTheme.Chip, true, false);
            _scoreChipRect = chip.rectTransform;
            return UiFactory.NewLabel("ScoreCaption", parent, 12f, UiTheme.TextDim, TextAlignmentOptions.Left, false);
        }

        private static RectTransform CreateBracketTick(string name, RectTransform parent)
        {
            RectTransform pivot = UiFactory.NewRect(name, parent);
            UiFactory.Stretch(pivot);
            Image tick = UiFactory.NewImage("Tick", pivot, UiSprites.White, UiTheme.Text, false, false);
            tick.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            tick.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            tick.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tick.rectTransform.anchoredPosition = new Vector2(0f, -7f);
            tick.rectTransform.sizeDelta = new Vector2(3f, 12f);
            return pivot;
        }

        private RectTransform _scoreChipRect;

        /// <summary>Positions everything for a safe area of the given size in UI units. Cheap; called only when the size changes.</summary>
        public void Layout(float safeW, float safeH)
        {
            int w = Mathf.RoundToInt(safeW * 4f), h = Mathf.RoundToInt(safeH * 4f);
            if (w == _lastLayoutW && h == _lastLayoutH) return;
            _lastLayoutW = w; _lastLayoutH = h;
            HudRects r = UiLayout.Hud(safeW, safeH);
            PauseRectUnits = r.pause;
            CameraRectUnits = r.camera;
            PlaceAll(r);
            UiFactory.PlaceTopLeft(_flipMeterGroup, new Rect(safeW * 0.5f - 46f, 114f, 92f, 92f));
        }

        private void PlaceAll(HudRects r)
        {
            UiFactory.PlaceTopLeft(_scoreChipRect, r.score);
            UiFactory.PlaceTopLeft(_scoreCaption.Text.rectTransform, new Rect(r.score.x + 10f, r.score.y + 4f, 80f, 16f));
            UiFactory.PlaceTopLeft(_bestLabel.Text.rectTransform, new Rect(r.score.x + 84f, r.score.y + 4f, r.score.width - 94f, 16f));
            UiFactory.PlaceTopLeft(_scoreValue.Text.rectTransform, new Rect(r.score.x + 10f, r.score.y + 20f, r.score.width - 20f, 40f));
            UiFactory.PlaceTopLeft(_livesChip, r.lives);

            UiFactory.PlaceTopLeft(_comboGroup, r.combo);
            UiFactory.PlaceTopLeft(_comboMult.Text.rectTransform, new Rect(8f, 2f, 52f, r.combo.height - 8f));
            UiFactory.PlaceTopLeft(_comboPending.Text.rectTransform, new Rect(60f, 2f, r.combo.width - 68f, r.combo.height - 8f));
            UiFactory.PlaceTopLeft(_comboBar.rectTransform, new Rect(8f, r.combo.height - 6f, r.combo.width - 16f, 3f));

            UiFactory.PlaceTopLeft(_goalChip, r.goal);
            UiFactory.PlaceTopLeft(_chillGroup, r.rideTime);
            UiFactory.PlaceTopLeft(_popup.Text.rectTransform, r.popup);
            UiFactory.PlaceTopLeft(_status.Text.rectTransform, r.status);
            UiFactory.PlaceTopLeft(_tipChip, r.tip);
            UiFactory.PlaceTopLeft(_cameraButton.Rect, r.camera);
            UiFactory.PlaceTopLeft(_pauseButton.Rect, r.pause);
        }

        public void SetVisible(bool visible)
        {
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
        }

        public void Refresh()
        {
            bool score = _gm.Mode == GameMode.Score;
            if (!_modeKnown || score != _scoreMode)
            {
                _modeKnown = true;
                _scoreMode = score;
                _scoreGroup.gameObject.SetActive(score);
                _chillGroup.gameObject.SetActive(!score);
                _comboVisible = true;
                _livesMax = -1;
            }

            if (score) RefreshScore(); else RefreshChill();
            RefreshCameraLabel();
            RefreshMessages();
            RefreshFlipMeter();
        }

        private void RefreshCameraLabel()
        {
            int mode = _gm.Settings.camera;
            if (mode == _camModeShown) return;
            _camModeShown = mode;
            switch (mode)
            {
                case 1: _cameraButton.Label.Set(Str.CamSide); break;
                case 2: _cameraButton.Label.Set(Str.CamClose); break;
                default: _cameraButton.Label.Set(Str.CamFollow); break;
            }
        }

        private void RefreshChill()
        {
            _rideTime.SetClock((int)_gm.RideSeconds, Str.HudTime);
        }

        private void RefreshScore()
        {
            ScoreSystem s = _gm.Score;
            _scoreValue.SetGrouped(s.ScoreInt);
            _bestLabel.SetGrouped(s.BestShown, Str.HudBest);

            int max = Mathf.Min(MaxLifeIcons, s.Rules.lives);
            int lives = s.LivesShown;
            if (max != _livesMax || lives != _livesShownCount)
            {
                _livesMax = max;
                _livesShownCount = lives;
                for (int i = 0; i < MaxLifeIcons; i++)
                {
                    Image icon = _lifeIcons[i];
                    bool exists = i < max;
                    if (icon.gameObject.activeSelf != exists) icon.gameObject.SetActive(exists);
                    if (exists) icon.color = i < lives ? UiTheme.Accent : new Color(1f, 1f, 1f, 0.20f);
                }
            }

            bool combo = s.Pending > 0.0;
            if (combo != _comboVisible)
            {
                _comboVisible = combo;
                _comboGroup.gameObject.SetActive(combo);
            }
            if (combo)
            {
                _comboMult.SetMultiplier(s.Multiplier);
                _comboPending.SetGrouped(s.PendingInt, Str.None, true);
                float f = Mathf.Clamp01(s.ComboTime / s.Rules.comboWindow);
                f = Mathf.Round(f * 64f) / 64f;
                if (!Mathf.Approximately(f, _barShown)) { _barShown = f; _comboBar.fillAmount = f; }
            }

            _goal.Set(_gm.GoalText);
        }

        private void RefreshMessages()
        {
            // popup
            bool popup = _gm.PopupVisible;
            if (popup != _popupShown) { _popupShown = popup; _popup.SetActive(popup); _popupAlpha = -1f; }
            if (popup)
            {
                _popup.Set(_gm.PopupText);
                float life = _gm.PopupLife;
                float a = life < 0.25f ? life / 0.25f : 1f;
                a = Mathf.Round(a * 16f) / 16f;
                if (!Mathf.Approximately(a, _popupAlpha) || _gm.PopupTone != _popupTone)
                {
                    _popupAlpha = a;
                    _popupTone = _gm.PopupTone;
                    Color c = UiTheme.ToneColor(_gm.PopupTone);
                    c.a = a;
                    _popup.SetColor(c);
                }
            }

            // status line
            Str line = _gm.StatusLine;
            bool status = line != Str.None;
            if (status != _statusShown) { _statusShown = status; _status.SetActive(status); }
            if (status)
            {
                _status.Set(line);
                _status.SetColor(UiTheme.ToneColor(_gm.StatusTone));
            }

            // tip (first run only)
            bool tip = _gm.TipLine != Str.None && _gm.State == GameState.Playing;
            if (tip != _tipShown) { _tipShown = tip; _tipChip.gameObject.SetActive(tip); }
            if (tip) _tip.Set(_gm.TipLine);
        }

        private void RefreshFlipMeter()
        {
            RiderController rc = _gm.Rider;
            bool show = _gm.State == GameState.Playing && rc != null && rc.IsReady;
            RiderState s = default;
            if (show)
            {
                s = rc.State;
                show = s.fall == RiderFallState.Ok && s.air && s.big && (s.flipActive || s.flipAvail || s.flipTooLow);
            }

            if (show != _flipMeterVisible)
            {
                _flipMeterVisible = show;
                _flipMeterGroup.gameObject.SetActive(show);
                _flipProgressShown = -1f;
                _flipDegShown = int.MinValue;
            }
            if (!show) return;

            RiderConfig cfg = rc.Config;
            float tolDeg = _gm.Settings.assist
                ? (cfg != null ? cfg.flipCleanPitchAssistDeg : 35f)
                : (cfg != null ? cfg.flipCleanPitchStrictDeg : 25f);
            if (!Mathf.Approximately(tolDeg, _flipTolShown))
            {
                _flipTolShown = tolDeg;
                _flipSafeZone.fillAmount = Mathf.Clamp01((tolDeg * 2f) / 360f);
                _flipSafeZone.rectTransform.localEulerAngles = new Vector3(0f, 0f, tolDeg);
                _flipTickLeftPivot.localEulerAngles = new Vector3(0f, 0f, tolDeg);
                _flipTickRightPivot.localEulerAngles = new Vector3(0f, 0f, -tolDeg);
            }

            if (s.flipActive)
            {
                float totalDeg = s.flipAngle * Mathf.Rad2Deg;
                float wrapDeg = Mathf.Repeat(totalDeg, 360f);
                float fill = Mathf.Round((wrapDeg / 360f) * 180f) / 180f;
                float errFromUpright = wrapDeg <= 180f ? wrapDeg : 360f - wrapDeg;
                bool inZone = s.flipAngle >= Mathf.PI && errFromUpright <= tolDeg;

                if (!Mathf.Approximately(fill, _flipProgressShown) || inZone != _flipInZoneShown || _flipTooLowShown)
                {
                    _flipProgressShown = fill;
                    _flipInZoneShown = inZone;
                    _flipTooLowShown = false;
                    _flipProgress.fillAmount = fill;
                    _flipProgress.color = inZone ? UiTheme.FlipMeterSafeZone : UiTheme.FlipMeterProgress;
                    _flipDotPivot.localEulerAngles = new Vector3(0f, 0f, -wrapDeg);
                }

                int degInt = Mathf.RoundToInt(totalDeg);
                if (degInt != _flipDegShown || inZone != _flipInZoneShown)
                {
                    _flipDegShown = degInt;
                    _flipScratch.Clear().Append(degInt).Append('\u00B0');
                    if (inZone) _flipScratch.Append(' ').Append(Loc.Get(Str.FlipSafeBadge));
                    _flipCenterLabel.Set(_flipScratch);
                    _flipCenterLabel.SetColor(inZone ? UiTheme.FlipMeterSafeZone : UiTheme.Text);
                }
            }
            else if (s.flipTooLow)
            {
                if (!_flipTooLowShown || !Mathf.Approximately(0f, _flipProgressShown))
                {
                    _flipTooLowShown = true;
                    _flipProgressShown = 0f;
                    _flipProgress.fillAmount = 1f;
                    _flipProgress.color = UiTheme.FlipMeterTooLow;
                    _flipDotPivot.localEulerAngles = Vector3.zero;
                    _flipCenterLabel.Set(Str.FlipTooLow);
                    _flipCenterLabel.SetColor(UiTheme.Bad);
                    _flipDegShown = int.MinValue;
                }
            }
            else
            {
                if (_flipTooLowShown || !Mathf.Approximately(0f, _flipProgressShown) || _flipDegShown != -1)
                {
                    _flipTooLowShown = false;
                    _flipProgressShown = 0f;
                    _flipDegShown = -1;
                    _flipProgress.fillAmount = 0f;
                    _flipProgress.color = UiTheme.FlipMeterProgress;
                    _flipDotPivot.localEulerAngles = Vector3.zero;
                    _flipCenterLabel.Set(Str.PadFlip);
                    _flipCenterLabel.SetColor(UiTheme.Accent);
                }
            }
        }
    }
}
