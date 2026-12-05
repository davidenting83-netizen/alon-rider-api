using NUnit.Framework;
using UnityEngine;
using AlonRider.Rider;

namespace AlonRider.Tests
{
    public sealed class RiderInputTests
    {
        [Test]
        public void ShapeAnalog_DeadzoneRescaleAndCurve()
        {
            var linear = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            Assert.AreEqual(0f, RiderInputMath.ShapeAnalog(0.05f, 0.1f, linear));
            Assert.AreEqual(0f, RiderInputMath.ShapeAnalog(-0.1f, 0.1f, linear));
            Assert.AreEqual(1f, RiderInputMath.ShapeAnalog(1f, 0.1f, linear), 1e-5f);
            Assert.AreEqual(-1f, RiderInputMath.ShapeAnalog(-1f, 0.1f, linear), 1e-5f);
            Assert.AreEqual(0.5f, RiderInputMath.ShapeAnalog(0.55f, 0.1f, linear), 1e-4f, "rescaled so there is no jump at the edge of the deadzone");
            var expo = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));
            Assert.Less(RiderInputMath.ShapeAnalog(0.55f, 0.1f, expo), 0.5f, "an expo curve softens small movements");
        }

        [Test]
        public void DragToAxis_DeadzoneSensitivityAndClamp()
        {
            Assert.AreEqual(0f, RiderInputMath.DragToAxis(2f, 80f, 0.06f, 1f));
            Assert.AreEqual(1f, RiderInputMath.DragToAxis(80f, 80f, 0.06f, 1f), 1e-5f);
            Assert.AreEqual(1f, RiderInputMath.DragToAxis(500f, 80f, 0.06f, 1f), 1e-5f, "clamped");
            Assert.AreEqual(-1f, RiderInputMath.DragToAxis(-500f, 80f, 0.06f, 1f), 1e-5f);
            float half = RiderInputMath.DragToAxis(40f, 80f, 0.0f, 1f);
            Assert.AreEqual(0.5f, half, 1e-5f);
            Assert.AreEqual(1f, RiderInputMath.DragToAxis(40f, 80f, 0.0f, 2f), 1e-5f, "sensitivity 2 doubles it");
            Assert.AreEqual(0f, RiderInputMath.DragToAxis(10f, 0f, 0f, 1f), "no range, no steering");
        }

        [Test]
        public void Filter_AttackIsSmooth_ReleaseReturnsToExactlyZero_AndIsDeterministic()
        {
            float v = 0f, vel = 0f; float prev = 0f;
            for (int i = 0; i < 90; i++)
            {
                v = RiderInputMath.Filter(v, 1f, ref vel, 0.1f, 0.2f, 1f / 90f);
                Assert.GreaterOrEqual(v, prev - 1e-6f, "monotonic attack (no overshoot)");
                Assert.LessOrEqual(v, 1f + 1e-6f);
                prev = v;
            }
            Assert.AreEqual(1f, v, 1e-3f);
            for (int i = 0; i < 180; i++) v = RiderInputMath.Filter(v, 0f, ref vel, 0.1f, 0.2f, 1f / 90f);
            Assert.AreEqual(0f, v, "exactly 0 so the sim sees 'no steering' (rail-centre rate and the assist rely on it)");

            // same inputs, same output: replays are exact
            float a = 0f, av = 0f, b = 0f, bv = 0f;
            for (int i = 0; i < 300; i++)
            {
                float target = Mathf.Sin(i * 0.05f);
                a = RiderInputMath.Filter(a, target, ref av, 0.05f, 0.08f, 1f / 90f);
                b = RiderInputMath.Filter(b, target, ref bv, 0.05f, 0.08f, 1f / 90f);
                Assert.AreEqual(a, b);
            }
        }

        [Test]
        public void Filter_ZeroTimesAreInstant()
        {
            float vel = 0f;
            Assert.AreEqual(0.7f, RiderInputMath.Filter(0f, 0.7f, ref vel, 0f, 0f, 1f / 90f));
            Assert.AreEqual(-0.3f, RiderInputMath.Filter(0.7f, -0.3f, ref vel, 0f, 0f, 1f / 90f));
        }

        [Test]
        public void TouchLayout_PadsDoNotOverlap_StayInsideSafeArea_AndHitTestsWork()
        {
            var cfg = ScriptableObject.CreateInstance<RiderConfig>();
            try
            {
                var rects = new Rect[RiderTouchLayout.PadCount];
                var safe = new Rect(48f, 20f, 2200f, 1040f);                 // a phone with a notch
                RiderTouchLayout.Compute(safe, 420f, cfg, rects);
                for (int i = 0; i < rects.Length; i++)
                {
                    Assert.GreaterOrEqual(rects[i].xMin, safe.xMin); Assert.LessOrEqual(rects[i].xMax, safe.xMax);
                    Assert.GreaterOrEqual(rects[i].yMin, safe.yMin); Assert.LessOrEqual(rects[i].yMax, safe.yMax);
                    for (int j = i + 1; j < rects.Length; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]), "pads " + i + " and " + j + " overlap");
                }
                Assert.AreEqual(TouchZone.Left, RiderTouchLayout.HitTest(rects, rects[0].center));
                Assert.AreEqual(TouchZone.Right, RiderTouchLayout.HitTest(rects, rects[1].center));
                Assert.AreEqual(TouchZone.Talon, RiderTouchLayout.HitTest(rects, rects[2].center));
                Assert.AreEqual(TouchZone.Pump, RiderTouchLayout.HitTest(rects, rects[3].center));
                Assert.AreEqual(TouchZone.Stall, RiderTouchLayout.HitTest(rects, rects[4].center));
                Assert.AreEqual(TouchZone.Drag, RiderTouchLayout.HitTest(rects, new Vector2(1100f, 600f)), "anywhere else steers by dragging");
                Assert.Less(rects[0].center.x, rects[4].center.x, "arrows on the left, actions on the right");
            }
            finally { Object.DestroyImmediate(cfg); }
        }
    }
}
