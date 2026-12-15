using AlonRider.Core;
using AlonRider.Rider;

namespace AlonRider.Game
{
    public struct StatusResult
    {
        public Str text;
        public StatusTone tone;
    }

    /// <summary>
    /// The steady status line, ported from the prototype's hud(). Order of priority in the prototype: paused, fall message,
    /// popup, nothing while airborne, then the guidance below. The caller (GameManager) handles "paused" and "popup";
    /// this only decides the fall message and the guidance.
    /// Chill uses the prototype's Chill messages and never the urgent Score ones ("Habol ang bula...", "Nasa tuktok...").
    /// </summary>
    public static class StatusResolver
    {
        public static StatusResult Resolve(GameMode mode, RiderFallState fall, bool airborne, bool canLaunch, float rel, float d)
        {
            var r = new StatusResult { text = Str.None, tone = StatusTone.Normal };
            bool chill = mode == GameMode.Chill;

            if (fall != RiderFallState.Ok)
            {
                if (chill)
                {
                    if (fall == RiderFallState.Slam) r.text = Str.ChillFallSlam;
                    else if (fall == RiderFallState.Foam) r.text = Str.ChillFallFoam;
                    // Back and Front cannot happen in Chill
                }
                else
                {
                    r.tone = StatusTone.Bad;
                    switch (fall)
                    {
                        case RiderFallState.Back: r.text = Str.FallBack; break;
                        case RiderFallState.Front: r.text = Str.FallFront; break;
                        case RiderFallState.Foam: r.text = Str.FallFoam; break;
                        case RiderFallState.Slam: r.text = Str.FallSlam; break;
                    }
                }
                return r;
            }

            if (airborne) return r;

            if (chill)
            {
                if (canLaunch) { r.text = Str.StatusTakeoff; r.tone = StatusTone.Good; }
                else if (rel < 3f) r.text = Str.StatusNearFoam;
                else if (d > 9.5f) r.text = Str.StatusReturnToFace;
                else if (d > 0.3f && rel < 10f) r.text = Str.StatusChillGood;
                return r;
            }

            if (rel < 3f) { r.text = Str.StatusChaseFoam; r.tone = StatusTone.Bad; }
            else if (canLaunch) { r.text = Str.StatusTakeoff; r.tone = StatusTone.Good; }
            else if (d < 0.3f) { r.text = Str.StatusAtTop; r.tone = StatusTone.Bad; }
            else if (d > 9.5f) { r.text = Str.StatusReturnToFace; r.tone = StatusTone.Bad; }
            else if (rel < 10f) r.text = Str.StatusInPocket;
            return r;
        }
    }

    /// <summary>Builds the HUD strings into TextBuffers (no allocation).</summary>
    public static class HudText
    {
        /// <summary>"Bottom turn", "360 Grab Air", "Tube 1.8s". spins is the number of full turns (Air only).</summary>
        public static void AppendTrickName(TextBuffer b, TrickKind kind, int spins, bool grab, float tubeSeconds)
        {
            switch (kind)
            {
                case TrickKind.BottomTurn: b.Append(Loc.Get(Str.TrickBottomTurn)); break;
                case TrickKind.TopTurn: b.Append(Loc.Get(Str.TrickTopTurn)); break;
                case TrickKind.Snap: b.Append(Loc.Get(Str.TrickSnap)); break;
                case TrickKind.Cutback: b.Append(Loc.Get(Str.TrickCutback)); break;
                case TrickKind.MiniGrab: b.Append(Loc.Get(Str.TrickMiniGrab)); break;
                case TrickKind.Air:
                    if (spins > 0) b.Append(spins * 360).Append(' ');
                    if (grab) b.Append(Loc.Get(Str.TrickGrab)).Append(' ');
                    b.Append(Loc.Get(Str.TrickAir));
                    break;
                case TrickKind.Tube:
                    b.Append(Loc.Get(Str.TrickTube)).Append(' ').AppendFixed1(tubeSeconds).Append('s');
                    break;
                case TrickKind.Backflip:
                    if (spins > 0) b.Append(spins * 360).Append(' ');
                    if (tubeSeconds >= 1.5f) b.Append((int)(tubeSeconds + 0.5f)).Append("x ");
                    b.Append(Loc.Get(grab ? Str.PopupGrabBackflip : Str.PopupBackflip));
                    break;
            }
        }

        /// <summary>The Hamon line: "Hamon 3: Tube nang 2s (1.5s)". goalNumber is GoalIndex + 1.</summary>
        public static void AppendGoal(TextBuffer b, GoalDef goal, in GoalCounters c, int goalNumber, int round, ScoreRules rules)
        {
            b.Append(Loc.Get(Str.HudGoal)).Append(' ').Append(goalNumber).Append(':').Append(' ');
            switch (goal.kind)
            {
                case GoalKind.AirCount:
                    b.Append(Loc.Get(Str.GoalAir)).Append(" (").Append(c.airs).Append('/').Append((int)goal.target).Append(')');
                    break;
                case GoalKind.Grab: b.Append(Loc.Get(Str.GoalGrab)); break;
                case GoalKind.Tube:
                    b.Append(Loc.Get(Str.GoalTube)).Append(" (").AppendFixed1(c.tube).Append("s)");
                    break;
                case GoalKind.Spin360: b.Append(Loc.Get(Str.GoalSpin)); break;
                case GoalKind.Combo: b.Append(Loc.Get(Str.GoalCombo)); break;
                case GoalKind.ScoreTarget:
                    b.Append(Loc.Get(Str.GoalScoreBefore)).Append(' ').AppendGrouped(rules.scoreGoalBase * (round + 1)).Append(' ').Append(Loc.Get(Str.GoalScoreAfter));
                    break;
                case GoalKind.AirOnMediumUp: b.Append(Loc.Get(Str.GoalAirMediumUp)); break;
                case GoalKind.AirOnLarge: b.Append(Loc.Get(Str.GoalAirLarge)); break;
                case GoalKind.Backflip: b.Append(Loc.Get(Str.GoalBackflip)); break;
            }
        }
    }
}
