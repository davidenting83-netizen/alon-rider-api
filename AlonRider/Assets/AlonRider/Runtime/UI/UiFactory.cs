using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using AlonRider.Game;

namespace AlonRider.UI
{
    /// <summary>A button with a title label and an optional smaller second line. Built by <see cref="UiFactory"/>.</summary>
    public sealed class UiButton
    {
        public RectTransform Rect;
        public Button Button;
        public Image Background;
        public CachedLabel Label;
        public CachedLabel Sub;
        private bool _selected;
        private bool _hasState;

        public GameObject GameObject { get { return Rect.gameObject; } }

        /// <summary>Highlighted (the last played mode on the main menu).</summary>
        public void SetSelected(bool selected)
        {
            if (_hasState && _selected == selected) return;
            _hasState = true;
            _selected = selected;
            Background.color = selected ? UiTheme.ButtonSelected : UiTheme.Button;
            Label.SetColor(selected ? UiTheme.ButtonTextOnSelected : UiTheme.ButtonText);
            if (Sub != null) Sub.SetColor(selected ? new Color(0.2f, 0.15f, 0.05f, 0.9f) : UiTheme.TextDim);
        }
    }

    /// <summary>A horizontal drag slider built cleanly from uGUI Slider + rounded track + circular thumb handle.</summary>
    public sealed class UiSlider
    {
        public RectTransform Rect;
        public Slider Slider;
    }

    /// <summary>Small helpers that build uGUI objects in code. Runs once at start-up, so allocations here do not matter.</summary>
    public static class UiFactory
    {
        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;   // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Puts the rectangle in UI units from the top-left corner of its parent (y down), anchored top-left.</summary>
        public static void PlaceTopLeft(RectTransform rt, Rect r)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = new Vector2(r.width, r.height);
        }

        public static Image NewImage(string name, Transform parent, Sprite sprite, Color color, bool sliced, bool raycast)
        {
            RectTransform rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static void SetWrap(TMP_Text t, bool wrap)
        {
#if UNITY_6000_0_OR_NEWER
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
#else
            t.enableWordWrapping = wrap;
#endif
        }

        public static CachedLabel NewLabel(string name, Transform parent, float size, Color color, TextAlignmentOptions align, bool bold, bool wrap = false, bool outline = false)
        {
            RectTransform rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = UiFont.Get();
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.text = string.Empty;
            SetWrap(t, wrap);
            if (outline)
            {
                // a dark edge keeps white text readable over bright water (this makes one material instance per label, once, at build time)
                t.outlineWidth = 0.22f;
                t.outlineColor = new Color32(0, 24, 44, 230);
            }
            var label = new CachedLabel(t);
            label.SetColor(color);
            return label;
        }

        /// <summary>Text that shrinks to fit its box instead of overflowing (popups, long Tagalog lines on a small phone).</summary>
        public static void AutoSize(CachedLabel label, float min, float max)
        {
            label.Text.enableAutoSizing = true;
            label.Text.fontSizeMin = min;
            label.Text.fontSizeMax = max;
        }

        /// <summary>A rounded button. When subText is true a second, smaller line sits under the title.</summary>
        public static UiButton NewButton(string name, Transform parent, float titleSize, bool withSub, UnityAction onClick)
        {
            var b = new UiButton();
            b.Rect = NewRect(name, parent);
            b.Background = b.Rect.gameObject.AddComponent<Image>();
            b.Background.sprite = UiSprites.RoundedRect;
            b.Background.type = Image.Type.Sliced;
            b.Background.color = UiTheme.Button;
            b.Background.raycastTarget = true;

            b.Button = b.Rect.gameObject.AddComponent<Button>();
            b.Button.targetGraphic = b.Background;
            var colors = b.Button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.06f;
            b.Button.colors = colors;
            var nav = b.Button.navigation;
            nav.mode = Navigation.Mode.None;          // touch only: no sticky keyboard focus
            b.Button.navigation = nav;

            if (withSub)
            {
                b.Label = NewLabel("Title", b.Rect, titleSize, UiTheme.ButtonText, TextAlignmentOptions.Center, true);
                b.Sub = NewLabel("Sub", b.Rect, Mathf.Max(11f, titleSize * 0.62f), UiTheme.TextDim, TextAlignmentOptions.Center, false, true);
                var lt = b.Label.Text.rectTransform;
                lt.anchorMin = new Vector2(0f, 0.5f); lt.anchorMax = new Vector2(1f, 1f);
                lt.offsetMin = new Vector2(12f, 0f); lt.offsetMax = new Vector2(-12f, -6f);
                var st = b.Sub.Text.rectTransform;
                st.anchorMin = new Vector2(0f, 0f); st.anchorMax = new Vector2(1f, 0.5f);
                st.offsetMin = new Vector2(12f, 6f); st.offsetMax = new Vector2(-12f, 0f);
                b.Label.Text.alignment = TextAlignmentOptions.Bottom;
                b.Sub.Text.alignment = TextAlignmentOptions.Top;
            }
            else
            {
                b.Label = NewLabel("Title", b.Rect, titleSize, UiTheme.ButtonText, TextAlignmentOptions.Center, true);
                Stretch(b.Label.Text.rectTransform);
                b.Label.Text.rectTransform.offsetMin = new Vector2(8f, 2f);
                b.Label.Text.rectTransform.offsetMax = new Vector2(-8f, -2f);
                AutoSize(b.Label, Mathf.Max(11f, titleSize * 0.62f), titleSize);
            }

            if (onClick != null)
            {
                b.Button.onClick.AddListener(onClick);
                b.Button.onClick.AddListener(Tick);
            }
            return b;
        }

        public static UiSlider NewSlider(string name, Transform parent, float min, float max, UnityAction<float> onChanged)
        {
            var us = new UiSlider();
            us.Rect = NewRect(name, parent);

            // Track background (10 px tall, centered vertically inside touchable box)
            Image trackBg = NewImage("Background", us.Rect, UiSprites.RoundedRect, UiTheme.Button, true, true);
            trackBg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            trackBg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            trackBg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            trackBg.rectTransform.sizeDelta = new Vector2(0f, 10f);

            RectTransform fillArea = NewRect("FillArea", us.Rect);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.sizeDelta = new Vector2(-16f, 10f);

            Image fillImg = NewImage("Fill", fillArea, UiSprites.RoundedRect, UiTheme.Accent, true, false);
            Stretch(fillImg.rectTransform);

            RectTransform handleArea = NewRect("HandleArea", us.Rect);
            handleArea.anchorMin = new Vector2(0f, 0f);
            handleArea.anchorMax = new Vector2(1f, 1f);
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);

            Image handleImg = NewImage("Handle", handleArea, UiSprites.Disc, UiTheme.Text, false, true);
            handleImg.rectTransform.sizeDelta = new Vector2(24f, 24f);

            Slider sl = us.Rect.gameObject.AddComponent<Slider>();
            sl.targetGraphic = handleImg;
            sl.fillRect = fillImg.rectTransform;
            sl.handleRect = handleImg.rectTransform;
            sl.direction = Slider.Direction.LeftToRight;
            sl.minValue = min;
            sl.maxValue = max;
            sl.wholeNumbers = false;
            var nav = sl.navigation;
            nav.mode = Navigation.Mode.None;
            sl.navigation = nav;
            if (onChanged != null) sl.onValueChanged.AddListener(onChanged);

            us.Slider = sl;
            return us;
        }

        private static void Tick()
        {
            Haptics.Pulse(HapticKind.Tick);
            UiAudioEvents.RaiseClick();
        }
    }
}
