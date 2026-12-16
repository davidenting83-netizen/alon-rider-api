using TMPro;
using UnityEngine;
using UnityEngine.UI;
using AlonRider.Game;
using AlonRider.Rider;

namespace AlonRider.UI
{
    /// <summary>
    /// Draws the five touch pads where RiderTouchInput says they are (bottom-left: left / right, bottom-right column: TALON, PUMP, STALL-GRAB).
    /// The input logic stays in RiderTouchInput; this only mirrors its rectangles and its "held" state, so what is drawn is what is hit-tested.
    /// FLIP is reserved: when the backflip exists it gets a pad to the left of TALON (see PART3_GUIDE.md).
    /// </summary>
    public sealed class TouchControlsView
    {
        private static readonly TouchZone[] Zones = { TouchZone.Left, TouchZone.Right, TouchZone.Talon, TouchZone.Pump, TouchZone.Stall };
        private static readonly Str[] Labels = { Str.None, Str.None, Str.PadTalon, Str.PadPump, Str.PadStall };

        private readonly RiderTouchInput _touch;
        private readonly RectTransform _root;
        private readonly Image[] _pads = new Image[5];
        private readonly Image[] _arrows = new Image[2];
        private readonly CachedLabel[] _labels = new CachedLabel[5];
        private readonly bool[] _heldShown = new bool[5];
        private readonly Image _flipPad;
        private readonly CachedLabel _flipLabel;
        private bool _flipVisibleShown;
        private bool _flipEnabledShown;
        private bool _flipActiveShown;
        private bool _flipHeldShown;
        private int _layoutVersion = -1;
        private float _scale = -1f;
        private bool _visible = true;

        public TouchControlsView(RiderTouchInput touch, RectTransform canvasRoot)
        {
            _touch = touch;
            _root = UiFactory.NewRect("TouchPads", canvasRoot);
            UiFactory.Stretch(_root);

            for (int i = 0; i < 5; i++)
            {
                Color idle = Zones[i] == TouchZone.Talon ? UiTheme.PadTalon : UiTheme.PadIdle;
                Image img = UiFactory.NewImage("Pad" + Zones[i], _root, UiSprites.RoundedRect, idle, true, false);
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero; rt.pivot = Vector2.zero;
                _pads[i] = img;

                if (i < 2)
                {
                    Image arrow = UiFactory.NewImage("Arrow", rt, UiSprites.Arrow, new Color(1f, 1f, 1f, 0.92f), false, false);
                    UiFactory.Stretch(arrow.rectTransform);
                    arrow.rectTransform.offsetMin = new Vector2(10f, 10f);
                    arrow.rectTransform.offsetMax = new Vector2(-10f, -10f);
                    arrow.preserveAspect = true;
                    if (i == 0) arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
                    _arrows[i] = arrow;
                }
                else
                {
                    CachedLabel l = UiFactory.NewLabel("Label", rt, 13f, UiTheme.Text, TextAlignmentOptions.Center, true, true);
                    UiFactory.Stretch(l.Text.rectTransform);
                    l.Text.rectTransform.offsetMin = new Vector2(3f, 3f);
                    l.Text.rectTransform.offsetMax = new Vector2(-3f, -3f);
                    UiFactory.AutoSize(l, 10.5f, 14f);
                    l.Set(Labels[i]);
                    _labels[i] = l;
                }
            }

            _flipPad = UiFactory.NewImage("PadFlip", _root, UiSprites.RoundedRect, UiTheme.PadFlipReady, true, false);
            RectTransform frt = _flipPad.rectTransform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.zero; frt.pivot = Vector2.zero;
            _flipLabel = UiFactory.NewLabel("Label", frt, 13f, UiTheme.Text, TextAlignmentOptions.Center, true, true);
            UiFactory.Stretch(_flipLabel.Text.rectTransform);
            _flipLabel.Text.rectTransform.offsetMin = new Vector2(3f, 3f);
            _flipLabel.Text.rectTransform.offsetMax = new Vector2(-3f, -3f);
            UiFactory.AutoSize(_flipLabel, 10f, 14f);
            _flipLabel.Set(Str.PadFlip);
            _flipPad.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;
            _root.gameObject.SetActive(visible);
            if (visible) _layoutVersion = -1;   // redraw positions when shown again
        }

        /// <summary>Call every frame while visible. scale = screen pixels per UI unit (the canvas scale factor).</summary>
        public void Refresh(float scale)
        {
            if (!_visible || _touch == null) return;

            int version = _touch.LayoutVersion;
            _touch.PadRect(TouchZone.Left);                 // makes sure the layout is current
            if (version != _touch.LayoutVersion || _layoutVersion != _touch.LayoutVersion || !Mathf.Approximately(scale, _scale))
            {
                _layoutVersion = _touch.LayoutVersion;
                _scale = scale;
                for (int i = 0; i < 5; i++)
                {
                    Rect r = _touch.PadRect(Zones[i]);
                    var rt = _pads[i].rectTransform;
                    rt.anchoredPosition = new Vector2(r.x / scale, r.y / scale);
                    rt.sizeDelta = new Vector2(r.width / scale, r.height / scale);
                }
                Rect fr = _touch.PadRect(TouchZone.Flip);
                RectTransform frt = _flipPad.rectTransform;
                frt.anchoredPosition = new Vector2(fr.x / scale, fr.y / scale);
                frt.sizeDelta = new Vector2(fr.width / scale, fr.height / scale);
            }

            for (int i = 0; i < 5; i++)
            {
                bool held = _touch.IsHeld(Zones[i]);
                if (held == _heldShown[i]) continue;
                _heldShown[i] = held;
                _pads[i].color = held ? UiTheme.PadHeld : (Zones[i] == TouchZone.Talon ? UiTheme.PadTalon : UiTheme.PadIdle);
            }

            bool fVis = _touch.FlipVisible;
            if (fVis != _flipVisibleShown)
            {
                _flipVisibleShown = fVis;
                _flipPad.gameObject.SetActive(fVis);
            }
            if (fVis)
            {
                bool fEn = _touch.FlipEnabled;
                bool fAct = _touch.FlipActive;
                bool fHeld = _touch.IsHeld(TouchZone.Flip);
                if (fEn != _flipEnabledShown || fAct != _flipActiveShown || fHeld != _flipHeldShown || version == -1)
                {
                    _flipEnabledShown = fEn;
                    _flipActiveShown = fAct;
                    _flipHeldShown = fHeld;
                    bool blocked = !fEn && !fAct;
                    _flipLabel.Set(blocked ? Str.FlipTooLow : Str.PadFlip);
                    _flipPad.color = blocked
                        ? UiTheme.PadFlipDisabled
                        : (fHeld ? UiTheme.PadHeld : (fAct ? UiTheme.PadFlipActive : UiTheme.PadFlipReady));
                }
            }
        }
    }
}
