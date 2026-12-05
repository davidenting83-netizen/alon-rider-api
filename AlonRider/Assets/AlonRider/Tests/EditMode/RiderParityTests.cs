using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using AlonRider.Rider;

namespace AlonRider.Tests
{
    [Serializable] public class GoldenStart { public float d, waveZ, peel, t, x; }
    [Serializable] public class GoldenEvent { public string k, name, q, reason; public int step, pts; public bool big; public float airT; }
    [Serializable]
    public class GoldenDoc
    {
        public string name, mode, gameMode;
        public bool assist;
        public int steps, every, rowStride;
        public GoldenStart start;
        public float[] ch;          // stride 4: step, turn, pump, stall (persistent channels, change list)
        public int[] jumps;         // steps on which TALON was pressed
        public float[] rows;        // stride rowStride: step, x, z, y, yaw, u, w, lean, d, broken, vy, tubeT, fall, air
        public List<GoldenEvent> events;
    }

    /// <summary>
    /// "Side by side with the prototype": replays the exact inputs recorded from the HTML prototype's own code
    /// (Tools/ParityCheck/parity.js golden) through RiderSim and compares paths and events.
    /// Golden files live in Tests/EditMode/Golden. The prototype is the reference, so a failure here means the port drifted.
    /// </summary>
    public sealed class RiderParityTests
    {
        private struct Tol { public float pos; public int evStep; public int transient; }

        private static Tol ToleranceFor(string name)
        {
            // Part 1's water solver converges where the prototype's 10-step relaxation does not, so the open-loop tube ride
            // (steep, folded water) drifts more than the others. Everything else stays within centimetres.
            if (name == "tube_run") return new Tol { pos = 2.5f, evStep = 25, transient = 4 };
            return new Tol { pos = 0.5f, evStep = 3, transient = 4 };
        }

        private static string GoldenDir { get { return Path.Combine(Application.dataPath, "AlonRider/Tests/EditMode/Golden"); } }

        public static IEnumerable<string> Scenarios()
        {
            if (!Directory.Exists(GoldenDir)) yield break;
            var files = Directory.GetFiles(GoldenDir, "*.json");
            Array.Sort(files);
            foreach (var f in files) yield return Path.GetFileNameWithoutExtension(f);
        }

        private struct Ev { public string key; public int step; }

        private static string Key(GoldenEvent e)
        {
            switch (e.k)
            {
                case "trick": return "trick:" + (e.name.StartsWith("Tube") ? "Tube" : e.name);
                case "land": return "land:" + e.q + ":" + (e.big ? "big" : "small");
                case "wipeout": return "wipeout:" + e.reason;
                case "takeoff": return "takeoff:" + (e.big ? "big" : "small");
                case "reset": return e.step > 0 ? "respawn" : null;
            }
            return null;
        }

        [TestCaseSource(nameof(Scenarios))]
        public void ReplayMatchesPrototype(string scenario)
        {
            var doc = JsonUtility.FromJson<GoldenDoc>(File.ReadAllText(Path.Combine(GoldenDir, scenario + ".json")));
            Assert.IsNotNull(doc);
            Assert.IsNotNull(doc.start);
            Tol tol = ToleranceFor(doc.name);

            // ---- decode the recorded inputs
            var jumps = new HashSet<int>(doc.jumps ?? new int[0]);
            float turn = 0f; bool pump = false, stall = false; int chi = 0;

            using (var rig = new RiderTestRig())
            {
                rig.cfg.coyoteTime = 0f;                      // exact prototype behaviour (coyote is the one deliberate addition)
                rig.rules.play = doc.mode == "play";
                rig.rules.chill = doc.gameMode == "chill";
                rig.rules.assist = doc.assist;
                rig.rules.autopilot = doc.mode == "demo";
                rig.rules.autoRespawn = true;

                rig.t = doc.start.t; rig.waveZ = doc.start.waveZ; rig.peel = doc.start.peel;
                rig.s = RiderState.CreateInitial(rig.cfg);
                rig.s.x = doc.start.x; rig.s.time = doc.start.t;
                rig.Publish();
                RiderSim.ResetInPlace(ref rig.s, rig.wave, rig.cfg);
                rig.s.fade = 0f;
                rig.s.d = doc.start.d;                        // the prototype's P.d starts at 3 and is read by step 1

                var xs = new float[doc.steps]; var zs = new float[doc.steps];
                for (int i = 0; i < doc.steps; i++)
                {
                    while (chi * 4 < doc.ch.Length && (int)doc.ch[chi * 4] == i)
                    {
                        turn = doc.ch[chi * 4 + 1]; pump = doc.ch[chi * 4 + 2] > 0.5f; stall = doc.ch[chi * 4 + 3] > 0.5f; chi++;
                    }
                    var inp = new RiderInput { turn = turn, pump = pump, stallGrab = stall, jumpPressed = jumps.Contains(i) };
                    rig.Step(inp);
                    xs[i] = rig.s.x; zs[i] = rig.s.z;
                }

                // ---- events
                var golden = new List<Ev>();
                foreach (var e in doc.events) { string k = Key(e); if (k != null) golden.Add(new Ev { key = k, step = e.step }); }
                var mine = new List<Ev>();
                for (int i = 0; i < rig.log.Count; i++)
                {
                    var e = rig.log[i]; string k = null;
                    switch (e.type)
                    {
                        case RiderEventType.Trick: k = "trick:" + (e.text.StartsWith("Tube") ? "Tube" : e.text); break;
                        case RiderEventType.Land: k = "land:" + ((LandQuality)e.a).ToString().ToLowerInvariant() + ":" + (e.b == 1 ? "big" : "small"); break;
                        case RiderEventType.Wipeout: k = "wipeout:" + ((RiderFallState)e.a).ToString().ToLowerInvariant(); break;
                        case RiderEventType.Takeoff: k = "takeoff:" + (e.a == 1 ? "big" : "small"); break;
                        case RiderEventType.Respawn: k = "respawn"; break;
                    }
                    if (k != null) mine.Add(new Ev { key = k, step = rig.logStep[i] });
                }

                string g = string.Join(" | ", golden.ConvertAll(e => e.key + "@" + e.step));
                string m = string.Join(" | ", mine.ConvertAll(e => e.key + "@" + e.step));
                Assert.AreEqual(golden.Count, mine.Count, scenario + " event count.\nprototype: " + g + "\nport:      " + m);
                int maxShift = 0;
                for (int i = 0; i < golden.Count; i++)
                {
                    Assert.AreEqual(golden[i].key, mine[i].key, scenario + " event " + i + ".\nprototype: " + g + "\nport:      " + m);
                    maxShift = Mathf.Max(maxShift, Mathf.Abs(golden[i].step - mine[i].step));
                }
                Assert.LessOrEqual(maxShift, tol.evStep, scenario + " events drifted in time (steps).\nprototype: " + g + "\nport:      " + m);

                // ---- path, away from event transients (a landing one step earlier moves a respawn by a step)
                float maxPos = 0f;
                for (int off = 0; off + doc.rowStride <= doc.rows.Length; off += doc.rowStride)
                {
                    int step = (int)doc.rows[off];
                    bool nearEvent = false;
                    foreach (var e in golden) if (Mathf.Abs(e.step - step) <= tol.transient) { nearEvent = true; break; }
                    if (nearEvent) continue;
                    float dx = doc.rows[off + 1] - xs[step - 1], dz = doc.rows[off + 2] - zs[step - 1];
                    maxPos = Mathf.Max(maxPos, Mathf.Sqrt(dx * dx + dz * dz));
                }
                Assert.LessOrEqual(maxPos, tol.pos, scenario + " path differs from the prototype by " + maxPos.ToString("0.000") + " m");
            }
        }
    }
}
