using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using AlonRider.Game;

namespace AlonRider.Tests
{
    /// <summary>Score mode rules (the prototype's trick/bank/lose/checkGoal) plus the wave-size extensions of Part 3.</summary>
    public sealed class ScoreTests
    {
        private static ScoreRules ProtoRules()
        {
            var r = new ScoreRules();
            r.waveSizeGoals = false; r.backflipGoal = false; r.useWaveMultiplier = false;
            return r;
        }

        [Test]
        public void Trick_chain_raises_multiplier_up_to_8_and_pays_points_times_multiplier()
        {
            var s = new ScoreSystem(ProtoRules());
            int total = 0;
            for (int i = 1; i <= 10; i++)
            {
                int v = s.Trick(100, 1f);
                Assert.AreEqual(100 * Math.Min(8, i), v, "trick " + i);
                total += v;
            }
            Assert.AreEqual(8, s.Multiplier);
            Assert.AreEqual(total, s.PendingInt);
            Assert.AreEqual(0, s.ScoreInt, "points stay pending until banked");
            Assert.AreEqual(8, s.Counters.mult);
        }

        [Test]
        public void Combo_banks_after_four_seconds_on_the_water_but_not_in_the_air()
        {
            var s = new ScoreSystem(ProtoRules());
            s.Trick(500, 1f);
            Assert.AreEqual(4f, s.ComboTime, 1e-6f);
            for (int i = 0; i < 100; i++) s.Tick(0.1f, true);      // 10 s in the air
            Assert.AreEqual(0, s.ScoreInt);
            Assert.AreEqual(500, s.PendingInt);
            for (int i = 0; i < 39; i++) s.Tick(0.1f, false);      // 3.9 s
            Assert.AreEqual(0, s.ScoreInt);
            s.Tick(0.125f, false);                                  // passes 4 s
            Assert.AreEqual(500, s.ScoreInt);
            Assert.AreEqual(0, s.PendingInt);
            Assert.AreEqual(0, s.Chain);
            Assert.AreEqual(1, s.Multiplier);
        }

        [Test]
        public void Wipeout_loses_pending_points_and_one_life_and_keeps_the_banked_score()
        {
            var s = new ScoreSystem(ProtoRules());
            s.Trick(300, 1f); s.Bank();
            s.Trick(900, 1f);
            Assert.AreEqual(3, s.Lives);
            s.Wipeout();
            Assert.AreEqual(2, s.Lives);
            Assert.AreEqual(0, s.PendingInt);
            Assert.AreEqual(300, s.ScoreInt);
            Assert.AreEqual(0, s.Chain);
            Assert.AreEqual(300, s.Best, "best is saved when a life is lost (prototype lose())");
        }

        [Test]
        public void Three_wipeouts_end_the_game()
        {
            var s = new ScoreSystem(ProtoRules());
            s.Wipeout(); s.Wipeout();
            Assert.IsFalse(s.IsOutOfLives);
            s.Wipeout();
            Assert.IsTrue(s.IsOutOfLives);
            Assert.AreEqual(0, s.LivesShown);
        }

        [Test]
        public void Wave_size_multiplier_scales_trick_points_once_and_rounds_at_the_end()
        {
            var rules = new ScoreRules();   // useWaveMultiplier defaults to true
            var s = new ScoreSystem(rules);
            Assert.AreEqual(Mathf.RoundToInt(120 * 1.3f * 1), s.Trick(120, 1.3f));     // x1 chain
            Assert.AreEqual(Mathf.RoundToInt(120 * 1.3f * 2), s.Trick(120, 1.3f));     // x2 chain
            var off = new ScoreSystem(ProtoRules());
            Assert.AreEqual(120, off.Trick(120, 1.3f), "with the switch off the wave multiplier is ignored");
        }

        [Test]
        public void Tube_time_pays_per_second_with_the_current_multiplier_and_keeps_the_combo_alive()
        {
            var s = new ScoreSystem(ProtoRules());
            s.Trick(100, 1f); s.Trick(100, 1f);                     // chain 2, pending 300
            s.Tick(0.5f, false);
            float before = s.ComboTime;
            s.TubeTime(0.5f, 1.0f, 1f);
            Assert.AreEqual(300 + 230 * 2 * 0.5, s.Pending, 1e-6);
            Assert.GreaterOrEqual(s.ComboTime, 2.5f);
            Assert.AreEqual(1.0f, s.Counters.tube, 1e-6f);
            Assert.GreaterOrEqual(s.ComboTime, before - 1e-6f);
        }

        [Test]
        public void Goals_in_order_pay_500_times_round_plus_one_and_reset_the_counters()
        {
            var s = new ScoreSystem(ProtoRules());
            // goal 1: two clean big airs
            s.LandedBigAir(0, false, 0); s.Tick(0.01f, false);
            Assert.AreEqual(0, s.GoalIndex);
            s.LandedBigAir(0, false, 0); s.Tick(0.01f, false);
            Assert.AreEqual(1, s.GoalIndex);
            Assert.AreEqual(500, s.ScoreInt, "bonus 500 x (round 0 + 1)");
            Assert.AreEqual(0, s.Counters.airs, "counters reset after a goal");
            // goal 2: a grab
            s.LandedBigAir(0, true, 0); s.Tick(0.01f, false);
            Assert.AreEqual(2, s.GoalIndex);
            Assert.AreEqual(1000, s.ScoreInt);
        }

        [Test]
        public void Round_advances_after_the_last_goal_and_bonuses_grow()
        {
            var rules = ProtoRules();
            var s = new ScoreSystem(rules);
            int n = s.Goals.Count;
            Assert.AreEqual(6, n, "prototype list: Air x2, Grab, Tube 2 s, 360, Combo x4, score target");
            // jump straight to the last goal by satisfying each in turn
            s.LandedBigAir(0, false, 0); s.LandedBigAir(0, false, 0); s.Tick(0.01f, false);
            s.LandedBigAir(0, true, 0); s.Tick(0.01f, false);
            s.TubeTime(0.1f, 2.0f, 1f); s.Tick(0.01f, false);
            s.LandedBigAir(1, false, 0); s.Tick(0.01f, false);
            for (int i = 0; i < 4; i++) s.Trick(50, 1f);
            s.Tick(0.01f, false);
            Assert.AreEqual(5, s.GoalIndex);
            Assert.AreEqual(0, s.Round);
            s.Bank();                                                // bank whatever is pending
            double need = rules.scoreGoalBase * 1;
            while (s.Score < need) { s.Trick(1000, 1f); s.Bank(); }
            s.Tick(0.01f, false);
            Assert.AreEqual(1, s.Round);
            Assert.AreEqual(0, s.GoalIndex % n);
        }

        [Test]
        public void Wave_size_goals_count_only_medium_or_larger_waves()
        {
            var rules = new ScoreRules();
            rules.waveSizeGoals = true;
            rules.backflipGoal = false;
            var s = new ScoreSystem(rules);
            Assert.AreEqual(8, s.Goals.Count);
            s.LandedBigAir(0, false, 0);       // small
            Assert.AreEqual(0, s.Counters.airsMediumUp);
            s.LandedBigAir(0, false, 1);       // medium
            Assert.AreEqual(1, s.Counters.airsMediumUp);
            Assert.AreEqual(0, s.Counters.airsLarge);
            s.LandedBigAir(0, false, 2);       // large
            Assert.AreEqual(2, s.Counters.airsMediumUp);
            Assert.AreEqual(1, s.Counters.airsLarge);
        }

        [Test]
        public void Backflip_goal_is_enabled_by_default_and_can_be_toggled()
        {
            Assert.AreEqual(6 + 2 + 1, new ScoreSystem(new ScoreRules()).Goals.Count);
            var r = new ScoreRules(); r.backflipGoal = false;
            Assert.AreEqual(6 + 2, new ScoreSystem(r).Goals.Count);
        }

        [Test]
        public void NewGame_keeps_the_best_score_and_resets_everything_else()
        {
            var s = new ScoreSystem(ProtoRules());
            s.Trick(5000, 1f); s.Bank(); s.Wipeout();
            int best = s.Best;
            Assert.Greater(best, 0);
            s.NewGame();
            Assert.AreEqual(0, s.ScoreInt);
            Assert.AreEqual(3, s.Lives);
            Assert.AreEqual(0, s.GoalIndex);
            Assert.AreEqual(best, s.Best);
        }

        [Test]
        public void Best_never_goes_down_and_reports_changes()
        {
            var s = new ScoreSystem(ProtoRules());
            s.SetBest(1000);
            int changed = 0;
            s.BestChanged += b => changed++;
            s.Trick(400, 1f); s.Bank();
            Assert.AreEqual(1000, s.Best);
            Assert.AreEqual(0, changed);
            s.Trick(2000, 1f); s.Bank();
            Assert.AreEqual(2400, s.Best);
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void Sanitize_repairs_nonsense_rules()
        {
            var r = new ScoreRules();
            r.maxMultiplier = 0; r.comboWindow = -1f; r.lives = 0;
            r.Sanitize();
            Assert.GreaterOrEqual(r.maxMultiplier, 1);
            Assert.Greater(r.comboWindow, 0f);
            Assert.GreaterOrEqual(r.lives, 1);
        }

        // ---------------------------------------------------------------- the prototype recorded
        [Serializable] private class GoldenRow { public string o; public float a, b, c, dt; public int air; public float[] s; }
        [Serializable] private class GoldenSet { public int seed; public GoldenRow[] rows; }
        [Serializable] private class GoldenDoc { public string note; public string[] fields; public GoldenSet[] sets; }

        private static string GoldenPath { get { return Path.Combine(Application.dataPath, "AlonRider/Tests/EditMode/Golden/score/score_ops.json"); } }

        [Test]
        public void Replays_the_prototype_scoring_session_row_by_row()
        {
            Assert.IsTrue(File.Exists(GoldenPath), "missing " + GoldenPath + " (run Tools/ParityCheck/score_parity.js all --golden)");
            var doc = JsonUtility.FromJson<GoldenDoc>(File.ReadAllText(GoldenPath));
            Assert.IsNotNull(doc);
            Assert.Greater(doc.sets.Length, 0);

            foreach (var set in doc.sets)
            {
                var sys = new ScoreSystem(ProtoRules());
                int maxGoal = 0, maxRound = 0;
                for (int i = 0; i < set.rows.Length; i++)
                {
                    GoldenRow r = set.rows[i];
                    switch (r.o)
                    {
                        case "trick": sys.Trick((int)r.a, 1f); break;
                        case "land": sys.LandedBigAir((int)r.a, r.b != 0f, 0); sys.Trick((int)r.c, 1f); break;
                        case "tube": if (r.a > 0.5f) sys.TubeTime(r.dt, r.a, 1f); break;
                        case "tick": sys.Tick(r.dt, r.air != 0); break;
                        case "tubeExit": if (r.b != 0f) sys.Trick((int)r.a, 1f); break;
                        case "lose": sys.Wipeout(); break;
                        case "new": sys.NewGame(); break;
                        case "respawn": break;
                        default: Assert.Fail("unknown op " + r.o); break;
                    }
                    Compare(set.seed, i, r, sys);
                    maxGoal = Math.Max(maxGoal, sys.GoalIndex);
                    maxRound = Math.Max(maxRound, sys.Round);
                }
                Assert.GreaterOrEqual(maxGoal, 6, "seed " + set.seed + " should go through every goal");
            }
        }

        private static void Compare(int seed, int row, GoldenRow r, ScoreSystem s)
        {
            float[] e = r.s;
            string where = "seed " + seed + " row " + row + " (" + r.o + ")";
            Near(e[0], s.Score, "score", where);
            Near(e[1], s.Pending, "pending", where);
            Assert.AreEqual((int)e[2], s.Chain, "chain " + where);
            Assert.AreEqual((int)e[3], s.Multiplier, "mult " + where);
            Near(e[4], s.ComboTime, "comboT", where);
            Assert.AreEqual((int)e[5], s.Lives, "lives " + where);
            Assert.AreEqual((int)e[6], s.GoalIndex, "goal " + where);
            Assert.AreEqual((int)e[7], s.Round, "round " + where);
            Assert.AreEqual((int)e[8], s.Best, "best " + where);
            Assert.AreEqual((int)e[9], s.Counters.airs, "airs " + where);
            Assert.AreEqual((int)e[10], s.Counters.grabs, "grabs " + where);
            Assert.AreEqual((int)e[11], s.Counters.spins, "spins " + where);
            Assert.AreEqual((int)e[12], s.Counters.mult, "comboMultReached " + where);
            Near(e[13], s.Counters.tube, "tube", where);
        }

        private static void Near(double expected, double actual, string what, string where)
        {
            double tol = 1e-5 + Math.Abs(expected) * 1e-9;
            Assert.AreEqual(expected, actual, tol, what + " " + where);
        }
    }
}
