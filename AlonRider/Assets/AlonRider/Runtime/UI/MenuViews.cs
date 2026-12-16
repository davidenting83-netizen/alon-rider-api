using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using AlonRider.Core;
using AlonRider.Game;

namespace AlonRider.UI
{
    /// <summary>
    /// Base of the three full-screen menus: a dim layer over the whole canvas (it also blocks taps from reaching anything below)
    /// and a card in the safe area, scaled down (never up) so it always fits, even on a 640 x 360 phone.
    /// </summary>
    public abstract class MenuPanel
    {
        public RectTransform Root { get; private set; }
        protected RectTransform Card;
        protected float CardW, CardH;
        private float _fit = 1f;

        protected MenuPanel(string name, RectTransform canvasRoot)
        {
            Root = UiFactory.NewRect(name, canvasRoot);
            UiFactory.Stretch(Root);
            Image dim = Root.gameObject.AddComponent<Image>();
            dim.sprite = UiSprites.White;
            dim.color = UiTheme.Dim;
            dim.raycastTarget = true;

            // the card lives in a safe-area rectangle that GameUiRoot keeps up to date
            SafeHolder = UiFactory.NewRect("Safe", Root);
            Card = UiFactory.NewRect("Card", SafeHolder);
            Image bg = Card.gameObject.AddComponent<Image>();
            bg.sprite = UiSprites.RoundedRect;
            bg.type = Image.Type.Sliced;
            bg.color = UiTheme.Panel;
            bg.raycastTarget = true;
            Card.anchorMin = Card.anchorMax = Card.pivot = new Vector2(0.5f, 0.5f);
        }

        public RectTransform SafeHolder { get; private set; }

        public bool Visible { get { return Root.gameObject.activeSelf; } }

        public void SetVisible(bool visible)
        {
            if (Root.gameObject.activeSelf != visible) Root.gameObject.SetActive(visible);
        }

        protected void SetCardSize(float w, float h, Vector2 expected)
        {
            if (Mathf.Abs(w - expected.x) > 0.5f || Mathf.Abs(h - expected.y) > 0.5f)
                Debug.LogWarning("[AlonRider] " + Root.name + " card is " + w + "x" + h + " but UiLayout says " + expected + ". Update UiLayout.");
            CardW = w; CardH = h;
            Card.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Scale that was used for the card in the last <see cref="Fit"/> (tests and the guide quote it).</summary>
        public float FitScaleUsed { get { return _fit; } }

        public void Fit(float safeW, float safeH)
        {
            _fit = UiLayout.FitScale(CardW, CardH, safeW - 16f, safeH - 16f);
            Card.localScale = new Vector3(_fit, _fit, 1f);
        }

        protected static Rect R(float x, float y, float w, float h)
        {
            return new Rect(x, y, w, h);
        }
    }

    // ====================================================================================================== main menu
    public sealed class MainMenuView : MenuPanel
    {
        private readonly GameManager _gm;
        private readonly UiButton _chill, _score, _resume;
        private readonly CachedLabel _title, _hint, _bestLabel;
        private bool _resumeShown = true;
        private GameMode _selected = (GameMode)255;

        public MainMenuView(GameManager gm, RectTransform canvasRoot, UnityAction onChill, UnityAction onScore, UnityAction onResume)
            : base("MainMenu", canvasRoot)
        {
            _gm = gm;

            _title = UiFactory.NewLabel("Title", Card, 38f, UiTheme.Text, TextAlignmentOptions.Center, true);
            _title.Set(Str.GameTitle);

            _chill = UiFactory.NewButton("ChillButton", Card, 24f, true, onChill);
            _chill.Label.Set(Str.MenuChillButton);
            _chill.Sub.Set(Str.MenuChillDesc);

            _score = UiFactory.NewButton("ScoreButton", Card, 24f, true, onScore);
            _score.Label.Set(Str.MenuScoreButton);
            _score.Sub.Set(Str.MenuScoreDesc);

            _bestLabel = UiFactory.NewLabel("Best", _score.Rect, 13f, UiTheme.Accent, TextAlignmentOptions.TopRight, true);
            _bestLabel.Text.rectTransform.anchorMin = new Vector2(1f, 1f);
            _bestLabel.Text.rectTransform.anchorMax = new Vector2(1f, 1f);
            _bestLabel.Text.rectTransform.pivot = new Vector2(1f, 1f);
            _bestLabel.Text.rectTransform.anchoredPosition = new Vector2(-12f, -6f);
            _bestLabel.Text.rectTransform.sizeDelta = new Vector2(150f, 18f);

            _resume = UiFactory.NewButton("ResumeButton", Card, 20f, false, onResume);
            _resume.Label.Set(Str.MenuResume);

            _hint = UiFactory.NewLabel("Hint", Card, 14f, UiTheme.TextDim, TextAlignmentOptions.Center, false);
            _hint.Set(Str.MenuHint);

            ArrangeCard(true);
            SetVisible(true);
        }

        private void ArrangeCard(bool withResume)
        {
            const float w = 440f, pad = 20f, bw = 400f;
            float y = 16f;
            UiFactory.PlaceTopLeft(_title.Text.rectTransform, R(pad, y, bw, 46f)); y += 46f + 8f;
            UiFactory.PlaceTopLeft(_chill.Rect, R(pad, y, bw, 84f)); y += 84f + 8f;
            UiFactory.PlaceTopLeft(_score.Rect, R(pad, y, bw, 84f)); y += 84f + 8f;
            if (withResume) { UiFactory.PlaceTopLeft(_resume.Rect, R(pad, y, bw, 52f)); y += 52f + 8f; }
            UiFactory.PlaceTopLeft(_hint.Text.rectTransform, R(pad, y + 2f, bw, 22f)); y += 24f + 14f;
            SetCardSize(w, y, withResume ? UiLayout.MainMenuCardWithResume : UiLayout.MainMenuCard);
        }

        /// <summary>Call whenever the menu is shown and when the save changes (last mode, best score).</summary>
        public void Refresh()
        {
            bool resume = _gm.RunSuspended;
            if (resume != _resumeShown)
            {
                _resumeShown = resume;
                _resume.GameObject.SetActive(resume);
                ArrangeCard(resume);
            }
            GameMode last = _gm.LastMode;
            if (last != _selected)
            {
                _selected = last;
                _chill.SetSelected(last == GameMode.Chill);
                _score.SetSelected(last == GameMode.Score);
            }
            int best = _gm.Score.Best;
            _bestLabel.Text.gameObject.SetActive(best > 0);
            if (best > 0) _bestLabel.SetGrouped(best, Str.HudBest);
            _bestLabel.SetColor(last == GameMode.Score ? UiTheme.ButtonTextOnSelected : UiTheme.Accent);
        }
    }

    // ====================================================================================================== pause menu
    public sealed class PauseMenuView : MenuPanel
    {
        private readonly GameManager _gm;
        private readonly UiButton _camera, _assist, _haptics, _quality, _stance, _sound, _music, _reduceMotion;
        private readonly UiSlider _sensSlider;
        private readonly CachedLabel _sensValue;
        private readonly CachedLabel _title;

        public PauseMenuView(GameManager gm, RectTransform canvasRoot, UnityAction onResume, UnityAction onRestart, UnityAction onChangeMode)
            : base("PauseMenu", canvasRoot)
        {
            _gm = gm;
            const float pad = 20f, colW = 250f, gapX = 20f, rowH = 44f, gapY = 5f, nameW = 96f;
            const float cardW = 560f;

            _title = UiFactory.NewLabel("Title", Card, 26f, UiTheme.Text, TextAlignmentOptions.Left, true);
            _title.Set(Str.PauseTitle);
            UiFactory.PlaceTopLeft(_title.Text.rectTransform, R(pad, 10f, 400f, 34f));

            const float gridTop = 50f;
            _camera = Cell(0, gridTop, pad, colW, gapX, rowH, gapY, nameW, Str.SetCamera, CycleCamera);
            _assist = Cell(1, gridTop, pad, colW, gapX, rowH, gapY, nameW, Str.SetAssist, ToggleAssist);

            // sensitivity: name, drag slider, live percentage readout
            {
                int i = 2;
                float x = pad + (i % 2) * (colW + gapX);
                float y = gridTop + (i / 2) * (rowH + gapY);
                CachedLabel name = UiFactory.NewLabel("SensName", Card, 15f, UiTheme.TextDim, TextAlignmentOptions.Left, false);
                name.Set(Str.SetSensitivity);
                UiFactory.PlaceTopLeft(name.Text.rectTransform, R(x, y, nameW + 4f, rowH));
                UiFactory.AutoSize(name, 10f, 15f);
                float bx = x + nameW + 4f;
                float availW = colW - (nameW + 4f);
                float readoutW = 44f;
                _sensSlider = UiFactory.NewSlider("SensSlider", Card, GameSettings.SensitivityMin, GameSettings.SensitivityMax, OnSensSliderChanged);
                UiFactory.PlaceTopLeft(_sensSlider.Rect, R(bx, y, availW - readoutW - 4f, rowH));
                _sensValue = UiFactory.NewLabel("SensValue", Card, 15f, UiTheme.Text, TextAlignmentOptions.Right, true);
                UiFactory.PlaceTopLeft(_sensValue.Text.rectTransform, R(bx + availW - readoutW, y, readoutW, rowH));
            }

            _haptics = Cell(3, gridTop, pad, colW, gapX, rowH, gapY, nameW, Str.SetHaptics, ToggleHaptics);
            _quality = Cell(4, gridTop, pad, colW, gapX, rowH, gapY, nameW, Str.SetGraphics, CycleQuality);
            _stance = Cell(5, gridTop, pad, colW, gapX, rowH, gapY, nameW, Str.SetStance, ToggleStance);
            _sound = Cell(6, gridTop, pad, colW, gapX, rowH, gapY, nameW, Str.SetSound, ToggleSound);
            _music = Cell(7, gridTop, pad, colW, gapX, rowH, gapY, nameW, Str.SetMusic, ToggleMusic);
            _reduceMotion = Cell(8, gridTop, pad, colW, gapX, rowH, gapY, nameW, Str.SetReduceMotion, ToggleReduceMotion);

            float by = gridTop + 5 * (rowH + gapY) + 6f;
            const float bh = 50f, bw = 162f, bg = 12f;
            UiButton resume = UiFactory.NewButton("Resume", Card, 20f, false, onResume);
            resume.Label.Set(Str.PauseResume);
            resume.SetSelected(true);
            UiFactory.PlaceTopLeft(resume.Rect, R(pad, by, bw, bh));
            UiButton restart = UiFactory.NewButton("Restart", Card, 20f, false, onRestart);
            restart.Label.Set(Str.PauseRestart);
            UiFactory.PlaceTopLeft(restart.Rect, R(pad + bw + bg, by, bw, bh));
            UiButton change = UiFactory.NewButton("ChangeMode", Card, 20f, false, onChangeMode);
            change.Label.Set(Str.PauseChangeMode);
            UiFactory.PlaceTopLeft(change.Rect, R(pad + 2f * (bw + bg), by, bw, bh));

            SetCardSize(cardW, by + bh + 16f, UiLayout.PauseCard);
            SetVisible(false);
        }

        private UiButton Cell(int index, float top, float pad, float colW, float gapX, float rowH, float gapY, float nameW, Str name, UnityAction click)
        {
            float x = pad + (index % 2) * (colW + gapX);
            float y = top + (index / 2) * (rowH + gapY);
            CachedLabel l = UiFactory.NewLabel("Name" + index, Card, 15f, UiTheme.TextDim, TextAlignmentOptions.Left, false);
            l.Set(name);
            UiFactory.AutoSize(l, 10f, 15f);
            UiFactory.PlaceTopLeft(l.Text.rectTransform, R(x, y, nameW, rowH));
            UiButton b = UiFactory.NewButton("Value" + index, Card, 17f, false, click);
            UiFactory.PlaceTopLeft(b.Rect, R(x + nameW + 4f, y, colW - nameW - 4f, rowH));
            return b;
        }

        // ---- value changes
        private void CycleCamera() { _gm.SetCamera((_gm.Settings.camera + 1) % GameSettings.CameraCount); Refresh(); }
        private void ToggleAssist() { _gm.SetAssist(!_gm.Settings.assist); Refresh(); }
        private void ToggleHaptics()
        {
            _gm.SetHaptics(!_gm.Settings.haptics);
            if (_gm.Settings.haptics) Haptics.Pulse(HapticKind.Medium);     // feel it when it is switched on
            Refresh();
        }
        private void CycleQuality() { _gm.SetQuality((QualityChoice)(((int)_gm.Settings.QualityChoice + 1) % 4)); Refresh(); }
        private void ToggleStance() { _gm.SetStance(_gm.Settings.Stance == Stance.Regular ? Stance.Goofy : Stance.Regular); Refresh(); }
        private void ToggleSound() { _gm.SetSound(!_gm.Settings.soundOn); Refresh(); }
        private void ToggleMusic() { _gm.SetMusic(!_gm.Settings.musicOn); Refresh(); }
        private void ToggleReduceMotion() { _gm.SetReduceMotion(!_gm.Settings.reduceMotion); Refresh(); }
        private void OnSensSliderChanged(float val)
        {
            _gm.SetSensitivity(val);
            _sensValue.SetPercent(Mathf.RoundToInt(_gm.Settings.sensitivity * 100f));
        }

        public void Refresh()
        {
            GameSettings s = _gm.Settings;
            switch (s.camera)
            {
                case 1: _camera.Label.Set(Str.CamSide); break;
                case 2: _camera.Label.Set(Str.CamClose); break;
                default: _camera.Label.Set(Str.CamFollow); break;
            }
            _assist.Label.Set(s.assist ? Str.On : Str.Off);
            _haptics.Label.Set(s.haptics ? Str.On : Str.Off);
            _sound.Label.Set(s.soundOn ? Str.On : Str.Off);
            _music.Label.Set(s.musicOn ? Str.On : Str.Off);
            _reduceMotion.Label.Set(s.reduceMotion ? Str.On : Str.Off);
            _stance.Label.Set(s.Stance == Stance.Goofy ? Str.StanceGoofy : Str.StanceRegular);
            switch (s.QualityChoice)
            {
                case QualityChoice.Low: _quality.Label.Set(Str.QualityLow); break;
                case QualityChoice.Medium: _quality.Label.Set(Str.QualityMedium); break;
                case QualityChoice.High: _quality.Label.Set(Str.QualityHigh); break;
                default: _quality.Label.Set(Str.QualityAuto); break;
            }
            int pct = Mathf.RoundToInt(s.sensitivity * 100f);
            _sensValue.SetPercent(pct);
            _sensSlider.Slider.SetValueWithoutNotify(s.sensitivity);
        }
    }

    // ====================================================================================================== game over
    public sealed class GameOverView : MenuPanel
    {
        private readonly GameManager _gm;
        private readonly CachedLabel _title, _message, _scoreCaption, _scoreValue, _best, _newBest;
        private readonly UiButton _again, _change;

        public GameOverView(GameManager gm, RectTransform canvasRoot, UnityAction onAgain, UnityAction onChangeMode)
            : base("GameOver", canvasRoot)
        {
            _gm = gm;
            const float w = 440f, pad = 20f, iw = w - 2f * pad;
            float y = 14f;

            _title = UiFactory.NewLabel("Title", Card, 34f, UiTheme.Bad, TextAlignmentOptions.Center, true);
            _title.Set(Str.GameOverTitle);
            UiFactory.PlaceTopLeft(_title.Text.rectTransform, R(pad, y, iw, 42f)); y += 42f + 2f;

            _message = UiFactory.NewLabel("Message", Card, 15f, UiTheme.TextDim, TextAlignmentOptions.Center, false, true);
            _message.Set(Str.GameOverMessage);
            UiFactory.AutoSize(_message, 11f, 15f);
            UiFactory.PlaceTopLeft(_message.Text.rectTransform, R(pad, y, iw, 40f)); y += 40f + 4f;

            _scoreCaption = UiFactory.NewLabel("ScoreCaption", Card, 14f, UiTheme.TextDim, TextAlignmentOptions.Center, false);
            _scoreCaption.Set(Str.GameOverScore);
            UiFactory.PlaceTopLeft(_scoreCaption.Text.rectTransform, R(pad, y, iw, 18f)); y += 18f;

            _scoreValue = UiFactory.NewLabel("ScoreValue", Card, 44f, UiTheme.Text, TextAlignmentOptions.Center, true);
            UiFactory.PlaceTopLeft(_scoreValue.Text.rectTransform, R(pad, y, iw, 52f)); y += 52f;

            _best = UiFactory.NewLabel("Best", Card, 16f, UiTheme.Accent, TextAlignmentOptions.Center, true);
            UiFactory.PlaceTopLeft(_best.Text.rectTransform, R(pad, y, iw, 22f)); y += 22f;

            _newBest = UiFactory.NewLabel("NewBest", Card, 18f, UiTheme.Good, TextAlignmentOptions.Center, true);
            _newBest.Set(Str.GameOverNewBest);
            UiFactory.PlaceTopLeft(_newBest.Text.rectTransform, R(pad, y, iw, 24f)); y += 24f + 8f;

            const float bw = 196f, bh = 56f;
            _again = UiFactory.NewButton("Again", Card, 22f, false, onAgain);
            _again.Label.Set(Str.GameOverAgain);
            _again.SetSelected(true);
            UiFactory.PlaceTopLeft(_again.Rect, R(pad, y, bw, bh));
            _change = UiFactory.NewButton("ChangeMode", Card, 22f, false, onChangeMode);
            _change.Label.Set(Str.GameOverChangeMode);
            UiFactory.PlaceTopLeft(_change.Rect, R(pad + bw + 8f, y, bw, bh));
            y += bh + 16f;

            SetCardSize(w, y, UiLayout.GameOverCard);
            SetVisible(false);
        }

        /// <summary>Call when the screen opens.</summary>
        public void Refresh()
        {
            ScoreSystem s = _gm.Score;
            _scoreValue.SetGrouped(s.ScoreInt);
            _best.SetGrouped(s.Best, Str.HudBest);
            _newBest.SetActive(_gm.NewBest);
        }
    }
}
