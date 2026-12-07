using System;
using System.Collections.Generic;
using NUnit.Framework;
using AlonRider.Core;
using AlonRider.Game;
using AlonRider.Rider;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace AlonRider.Tests
{
    /// <summary>State machine, localization table, text buffers and the status / goal texts.</summary>
    public sealed class FlowTests
    {
        // ------------------------------------------------------------ state machine
        [Test]
        public void Starts_in_the_main_menu_and_follows_the_normal_flow()
        {
            var sm = new GameStateMachine();
            Assert.AreEqual(GameState.MainMenu, sm.State);
            Assert.IsTrue(sm.TryGo(GameState.Playing));
            Assert.IsTrue(sm.Pause());
            Assert.AreEqual(GameState.Paused, sm.State);
            Assert.IsTrue(sm.Resume());
            Assert.AreEqual(GameState.Playing, sm.State);
            Assert.IsTrue(sm.TryGo(GameState.Recovering));
            Assert.IsTrue(sm.TryGo(GameState.Playing));
            Assert.IsTrue(sm.TryGo(GameState.Recovering));
            Assert.IsTrue(sm.TryGo(GameState.GameOver));
            Assert.IsTrue(sm.TryGo(GameState.MainMenu));
        }

        [Test]
        public void Illegal_moves_are_refused_and_change_nothing()
        {
            var sm = new GameStateMachine();
            Assert.IsFalse(sm.TryGo(GameState.Paused), "cannot pause from the menu");
            Assert.IsFalse(sm.TryGo(GameState.GameOver));
            Assert.IsFalse(sm.TryGo(GameState.Recovering));
            Assert.IsFalse(sm.Pause());
            Assert.IsFalse(sm.Resume());
            Assert.AreEqual(GameState.MainMenu, sm.State);

            sm.TryGo(GameState.Playing);
            Assert.IsFalse(sm.TryGo(GameState.GameOver), "game over only after Recovering");
            Assert.IsFalse(sm.TryGo(GameState.MainMenu), "the menu is reached through pause or game over");
            Assert.AreEqual(GameState.Playing, sm.State);
        }

        [Test]
        public void Pause_during_recovering_resumes_to_recovering()
        {
            var sm = new GameStateMachine();
            sm.TryGo(GameState.Playing);
            sm.TryGo(GameState.Recovering);
            Assert.IsTrue(sm.Pause());
            Assert.AreEqual(GameState.Recovering, sm.ResumeState);
            Assert.IsTrue(sm.Resume());
            Assert.AreEqual(GameState.Recovering, sm.State);
        }

        [Test]
        public void Menu_over_a_paused_run_can_go_back_to_it()
        {
            var sm = new GameStateMachine();
            sm.TryGo(GameState.Playing);
            sm.Pause();
            Assert.IsTrue(sm.TryGo(GameState.MainMenu));
            Assert.IsTrue(sm.RunSuspended);
            Assert.IsTrue(sm.Resume(), "Ituloy ang sakay");
            Assert.AreEqual(GameState.Playing, sm.State);
            Assert.IsFalse(sm.RunSuspended);
        }

        [Test]
        public void Menu_after_game_over_has_no_run_to_resume()
        {
            var sm = new GameStateMachine();
            sm.TryGo(GameState.Playing); sm.TryGo(GameState.Recovering); sm.TryGo(GameState.GameOver);
            sm.TryGo(GameState.MainMenu);
            Assert.IsFalse(sm.RunSuspended);
            Assert.IsFalse(sm.Resume());
        }

        [Test]
        public void Changed_event_reports_from_and_to()
        {
            var sm = new GameStateMachine();
            var log = new List<string>();
            sm.Changed += (a, b) => log.Add(a + ">" + b);
            sm.TryGo(GameState.Playing);
            sm.Pause();
            sm.TryGo(GameState.Playing);     // Paused -> Playing is Resume/Restart
            CollectionAssert.AreEqual(new[] { "MainMenu>Playing", "Playing>Paused", "Paused>Playing" }, log);
        }

        // ------------------------------------------------------------ localization
        [Test]
        public void Every_string_has_text_except_None()
        {
            foreach (Str id in Enum.GetValues(typeof(Str)))
            {
                if (id == Str.None) { Assert.AreEqual(string.Empty, Loc.Get(id)); continue; }
                Assert.IsFalse(string.IsNullOrEmpty(Loc.Get(id)), "missing text for " + id);
            }
        }

        [Test]
        public void Menu_buttons_use_the_requested_wording()
        {
            Assert.AreEqual("Chill (walang puntos)", Loc.Get(Str.MenuChillButton));
            Assert.AreEqual("Score (may puntos)", Loc.Get(Str.MenuScoreButton));
        }

        [Test]
        public void Prototype_voice_keys_are_kept()
        {
            Assert.AreEqual("bagsak", Loc.VoiceKey(Str.FallSlam));
            Assert.AreEqual("alanganin", Loc.VoiceKey(Str.PopupSketchy));
            Assert.AreEqual("balik", Loc.VoiceKey(Str.PopupBackOnWave));
            Assert.AreEqual("gameover", Loc.VoiceKey(Str.GameOverMessage));
            Assert.AreEqual(4, Loc.VoicePriority(Str.GameOverMessage));
            Assert.IsNull(Loc.VoiceKey(Str.None));
        }

        // ------------------------------------------------------------ text buffer
        [Test]
        public void TextBuffer_formats_numbers_like_the_prototype()
        {
            var b = new TextBuffer(8);
            Assert.AreEqual("1,234,567", b.Clear().AppendGrouped(1234567).ToString());
            Assert.AreEqual("0", b.Clear().AppendGrouped(0).ToString());
            Assert.AreEqual("999", b.Clear().AppendGrouped(999).ToString());
            Assert.AreEqual("-1,000", b.Clear().AppendGrouped(-1000).ToString());
            Assert.AreEqual("1.8", b.Clear().AppendFixed1(1.75f).ToString());
            Assert.AreEqual("0.0", b.Clear().AppendFixed1(0f).ToString());
            Assert.AreEqual("1:15", b.Clear().AppendClock(75).ToString());
            Assert.AreEqual("0:05", b.Clear().AppendClock(5).ToString());
            Assert.AreEqual("x8", b.Clear().Append('x').Append(8).ToString());
        }

        [Test]
        public void TextBuffer_grows_beyond_its_first_capacity()
        {
            var b = new TextBuffer(2);
            for (int i = 0; i < 50; i++) b.Append("ab");
            Assert.AreEqual(100, b.Length);
        }

        [Test]
        public void TextBuffer_does_not_allocate_once_it_is_big_enough()
        {
            var b = new TextBuffer(64);
            var other = new TextBuffer(64);
            b.Clear().AppendGrouped(123456).Append(" +").Append(7).AppendFixed1(2.5f).AppendClock(95);   // warm up
            Assert.That(() =>
            {
                b.Clear().Append("Puntos ").AppendGrouped(1234567).Append(' ').Append(3).AppendFixed1(3.25f).AppendClock(61);
                other.Clear().Append(b);
                bool same = b.ContentEquals(other);
                if (!same) throw new Exception("copy differs");
            }, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------ status line
        [Test]
        public void Chill_never_shows_a_failure_message()
        {
            var allowed = new HashSet<Str> { Str.None, Str.ChillFallSlam, Str.ChillFallFoam, Str.StatusTakeoff, Str.StatusNearFoam, Str.StatusReturnToFace, Str.StatusChillGood };
            foreach (RiderFallState fall in Enum.GetValues(typeof(RiderFallState)))
                foreach (bool air in new[] { false, true })
                    foreach (bool launch in new[] { false, true })
                        foreach (float rel in new[] { -5f, 0f, 2.9f, 3f, 9f, 10f, 40f })
                            foreach (float d in new[] { -3f, 0f, 0.29f, 0.31f, 5f, 9.6f, 20f })
                            {
                                StatusResult r = StatusResolver.Resolve(GameMode.Chill, fall, air, launch, rel, d);
                                Assert.IsTrue(allowed.Contains(r.text), "Chill showed " + r.text);
                                Assert.AreNotEqual(StatusTone.Bad, r.tone, "Chill must stay calm");
                            }
        }

        [Test]
        public void Score_status_follows_the_prototype_order()
        {
            Assert.AreEqual(Str.FallSlam, StatusResolver.Resolve(GameMode.Score, RiderFallState.Slam, true, true, 0f, 0f).text);
            Assert.AreEqual(Str.FallFoam, StatusResolver.Resolve(GameMode.Score, RiderFallState.Foam, false, false, 0f, 0f).text);
            Assert.AreEqual(Str.None, StatusResolver.Resolve(GameMode.Score, RiderFallState.Ok, true, true, 0f, 0f).text, "airborne: empty");
            Assert.AreEqual(Str.StatusChaseFoam, StatusResolver.Resolve(GameMode.Score, RiderFallState.Ok, false, true, 2f, 5f).text, "behind the foam beats takeoff");
            Assert.AreEqual(Str.StatusTakeoff, StatusResolver.Resolve(GameMode.Score, RiderFallState.Ok, false, true, 6f, 5f).text);
            Assert.AreEqual(Str.StatusAtTop, StatusResolver.Resolve(GameMode.Score, RiderFallState.Ok, false, false, 6f, 0.1f).text);
            Assert.AreEqual(Str.StatusReturnToFace, StatusResolver.Resolve(GameMode.Score, RiderFallState.Ok, false, false, 6f, 12f).text);
            Assert.AreEqual(Str.StatusInPocket, StatusResolver.Resolve(GameMode.Score, RiderFallState.Ok, false, false, 6f, 5f).text);
            Assert.AreEqual(Str.None, StatusResolver.Resolve(GameMode.Score, RiderFallState.Ok, false, false, 20f, 5f).text);
        }

        // ------------------------------------------------------------ HUD texts
        [Test]
        public void Trick_names_are_composed_without_a_per_frame_table()
        {
            var b = new TextBuffer(48);
            HudText.AppendTrickName(b, TrickKind.Air, 1, true, 0f);
            Assert.AreEqual("360 Grab Air", b.ToString());
            HudText.AppendTrickName(b.Clear(), TrickKind.Air, 0, false, 0f);
            Assert.AreEqual("Air", b.ToString());
            HudText.AppendTrickName(b.Clear(), TrickKind.Air, 2, false, 0f);
            Assert.AreEqual("720 Air", b.ToString());
            HudText.AppendTrickName(b.Clear(), TrickKind.Tube, 0, false, 1.84f);
            Assert.AreEqual("Tube 1.8s", b.ToString());
            HudText.AppendTrickName(b.Clear(), TrickKind.Cutback, 0, false, 0f);
            Assert.AreEqual("Cutback", b.ToString());
        }

        [Test]
        public void Goal_line_shows_number_progress_and_the_score_target()
        {
            var rules = new ScoreRules();
            rules.waveSizeGoals = false;
            var goals = GoalList.Build(rules);
            var c = new GoalCounters();
            c.airs = 1;
            var b = new TextBuffer(96);
            HudText.AppendGoal(b, goals[0], c, 1, 0, rules);
            StringAssert.StartsWith("Hamon 1:", b.ToString());
            StringAssert.Contains("(1/2)", b.ToString());

            HudText.AppendGoal(b.Clear(), goals[goals.Count - 1], c, goals.Count, 1, rules);
            StringAssert.StartsWith("Hamon 6:", b.ToString());
            StringAssert.Contains("8,000", b.ToString());   // 4000 x (round 1 + 1)
        }
    }
}
