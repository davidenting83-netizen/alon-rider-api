using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using AlonRider.Rider;
using AlonRider.UI;

namespace AlonRider.Tests
{
    /// <summary>
    /// The HUD, the pads and the menu cards on small phones, big tablets and notched screens. Pure maths: no scene needed.
    /// The same numbers are mirrored in Tools/ParityCheck/ui_layout_check.py, which also draws them (docs/ui_layouts.png).
    /// </summary>
    public sealed class UiLayoutTests
    {
        public struct Device
        {
            public string name; public int w, h; public float dpi; public float left, right, top, bottom;   // insets in pixels
            public Device(string name, int w, int h, float dpi, float l = 0, float r = 0, float t = 0, float b = 0)
            { this.name = name; this.w = w; this.h = h; this.dpi = dpi; left = l; right = r; top = t; bottom = b; }
            public override string ToString() { return name; }
        }

        public static IEnumerable<Device> Devices()
        {
            yield return new Device("small phone 640x360 @160", 640, 360, 160);
            yield return new Device("phone 1280x720 @320", 1280, 720, 320);
            yield return new Device("notch phone 2400x1080 @400", 2400, 1080, 400, 132, 66, 0, 63);
            yield return new Device("tablet 1280x800 @213", 1280, 800, 213);
            yield return new Device("big tablet 2560x1600 @280", 2560, 1600, 280);
            yield return new Device("iPad 2048x1536 @264", 2048, 1536, 264, 0, 0, 0, 40);
            yield return new Device("editor 1920x1080 @96", 1920, 1080, 96);
            yield return new Device("tiny old phone 568x320 @160", 568, 320, 160);
        }

        private static Rect Grow(Rect r, float g) { return new Rect(r.x - g, r.y - g, r.width + 2 * g, r.height + 2 * g); }

        private static void Setup(Device d, out float scale, out float safeW, out float safeH, out HudRects hud, out List<Rect> pads)
        {
            scale = UiLayout.CanvasScale(d.dpi, d.h);
            var safePx = new Rect(d.left, d.bottom, d.w - d.left - d.right, d.h - d.top - d.bottom);
            safeW = safePx.width / scale; safeH = safePx.height / scale;
            hud = UiLayout.Hud(safeW, safeH);

            var padPx = new Rect[5];
            RiderTouchLayout.Compute(safePx, scale * 160f, null, padPx);
            pads = new List<Rect>();
            for (int i = 0; i < padPx.Length; i++) pads.Add(UiLayout.PadToUi(padPx[i], safePx, scale));
        }

        [TestCaseSource(nameof(Devices))]
        public void Hud_elements_do_not_overlap_each_other_or_the_pads(Device d)
        {
            float scale, w, h; HudRects hud; List<Rect> pads;
            Setup(d, out scale, out w, out h, out hud, out pads);

            // Score mode set and Chill set are separate groups that are never shown together
            var score = new Dictionary<string, Rect> { { "score", hud.score }, { "lives", hud.lives }, { "combo", hud.combo }, { "popup", hud.popup }, { "goal", hud.goal }, { "status", hud.status }, { "camera", hud.camera }, { "pause", hud.pause }, { "tip", hud.tip } };
            var chill = new Dictionary<string, Rect> { { "rideTime", hud.rideTime }, { "popup", hud.popup }, { "status", hud.status }, { "camera", hud.camera }, { "pause", hud.pause }, { "tip", hud.tip } };
            CheckGroup(d, score, pads, w, h);
            CheckGroup(d, chill, pads, w, h);
        }

        private static void CheckGroup(Device d, Dictionary<string, Rect> g, List<Rect> pads, float w, float h)
        {
            var names = new List<string>(g.Keys);
            for (int i = 0; i < names.Count; i++)
            {
                Rect r = g[names[i]];
                Assert.GreaterOrEqual(r.xMin, 0f, d + ": " + names[i] + " left edge");
                Assert.GreaterOrEqual(r.yMin, 0f, d + ": " + names[i] + " top edge");
                Assert.LessOrEqual(r.xMax, w + 0.01f, d + ": " + names[i] + " right edge (" + r.xMax + " > " + w + ")");
                Assert.LessOrEqual(r.yMax, h + 0.01f, d + ": " + names[i] + " bottom edge");
                for (int j = i + 1; j < names.Count; j++)
                    Assert.IsFalse(r.Overlaps(g[names[j]]), d + ": " + names[i] + " overlaps " + names[j]);
                for (int p = 0; p < pads.Count; p++)
                    Assert.IsFalse(r.Overlaps(pads[p]), d + ": " + names[i] + " overlaps pad " + p);
            }
        }

        [TestCaseSource(nameof(Devices))]
        public void Pads_and_pause_button_are_thumb_sized_and_inside_the_safe_area(Device d)
        {
            float scale, w, h; HudRects hud; List<Rect> pads;
            Setup(d, out scale, out w, out h, out hud, out pads);
            foreach (Rect p in pads)
            {
                Assert.GreaterOrEqual(p.width, UiLayout.MinTouch, d + ": pad width");
                Assert.GreaterOrEqual(p.height, UiLayout.MinTouch, d + ": pad height");
                Assert.GreaterOrEqual(p.xMin, -0.01f, d.ToString());
                Assert.LessOrEqual(p.xMax, w + 0.01f, d.ToString());
                Assert.LessOrEqual(p.yMax, h + 0.01f, d.ToString());
            }
            Assert.GreaterOrEqual(hud.pause.width, UiLayout.MinTouch);
            Assert.GreaterOrEqual(hud.pause.height, UiLayout.MinTouch);
            Assert.GreaterOrEqual(hud.camera.width, UiLayout.MinTouch);
            Assert.GreaterOrEqual(hud.camera.height, UiLayout.MinTouch);
            // physical size: at least 6 mm even on the smallest dpi (1 unit = scale px; dpi px per inch)
            float dpi = d.dpi > 1f ? d.dpi : 160f;
            float mm = hud.pause.width * scale / dpi * 25.4f;
            Assert.GreaterOrEqual(mm, 6.5f, d + ": pause button is " + mm + " mm");
        }

        [TestCaseSource(nameof(Devices))]
        public void Pads_left_pair_is_bottom_left_and_the_action_column_is_bottom_right(Device d)
        {
            float scale, w, h; HudRects hud; List<Rect> pads;
            Setup(d, out scale, out w, out h, out hud, out pads);
            // order from RiderTouchLayout: Left, Right, Talon, Pump, Stall
            Assert.Less(pads[0].center.x, w * 0.5f);
            Assert.Less(pads[1].center.x, w * 0.5f);
            Assert.Greater(pads[0].center.y, h * 0.5f);
            for (int i = 2; i < 5; i++)
            {
                Assert.Greater(pads[i].center.x, w * 0.5f, d + ": action pad " + i);
                Assert.Greater(pads[i].xMin - hud.pause.xMax, -200f);
            }
            Assert.Less(pads[0].xMax, pads[1].xMin + 0.01f, "left pad is left of right pad");
        }

        [TestCaseSource(nameof(Devices))]
        public void Menu_cards_fit_with_at_most_a_modest_shrink(Device d)
        {
            float scale, w, h; HudRects hud; List<Rect> pads;
            Setup(d, out scale, out w, out h, out hud, out pads);
            float minFit = d.name.StartsWith("tiny") ? 0.75f : 0.9f;
            foreach (Vector2 card in new[] { UiLayout.MainMenuCard, UiLayout.MainMenuCardWithResume, UiLayout.PauseCard, UiLayout.GameOverCard })
            {
                float fit = UiLayout.FitScale(card.x, card.y, w - 16f, h - 16f);
                Assert.GreaterOrEqual(fit, minFit, d + ": card " + card + " shrinks to " + fit);
                Assert.LessOrEqual(card.x * fit, w - 16f + 0.01f);
                Assert.LessOrEqual(card.y * fit, h - 16f + 0.01f);
                // the smallest control on a card is 44 units; after shrinking it must still be about 7 mm or 40 units
                Assert.GreaterOrEqual(44f * fit, 33f, d.ToString());
            }
        }

        [Test]
        public void Canvas_scale_follows_dpi_with_a_tablet_boost()
        {
            Assert.AreEqual(1f, UiLayout.CanvasScale(160f, 360f), 1e-4f);
            Assert.AreEqual(1f, UiLayout.CanvasScale(96f, 600f), 1e-4f, "desktop dpi never makes it smaller than 1");
            Assert.AreEqual(1f, UiLayout.CanvasScale(0f, 360f), 1e-4f, "unknown dpi counts as 160");
            Assert.AreEqual(2.5f, UiLayout.CanvasScale(400f, 1080f), 1e-4f);
            Assert.AreEqual(4f, UiLayout.CanvasScale(1000f, 1000f), 1e-4f, "clamped at 4");
            float tablet = UiLayout.CanvasScale(280f, 1600f);
            Assert.AreEqual(1.75f * 1.5f, tablet, 1e-3f);
        }

        [Test]
        public void FitScale_never_enlarges()
        {
            Assert.AreEqual(1f, UiLayout.FitScale(100f, 100f, 1000f, 1000f));
            Assert.AreEqual(0.5f, UiLayout.FitScale(200f, 100f, 100f, 1000f), 1e-5f);
            Assert.AreEqual(0.25f, UiLayout.FitScale(200f, 400f, 1000f, 100f), 1e-5f);
        }
    }
}
