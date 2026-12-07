using System.Collections.Generic;

namespace AlonRider.Game
{
    /// <summary>The Hamon goal types. The first five and ScoreTarget are the prototype's six goals.</summary>
    public enum GoalKind : byte
    {
        AirCount = 0,       // prototype "Air x2"
        Grab = 1,           // "Grab sa ere, malinis na lapag"
        Tube = 2,           // "Tube nang 2s"
        Spin360 = 3,        // "Gumawa ng 360"
        Combo = 4,          // "Combo x4"
        ScoreTarget = 5,    // "Umabot ng 4000 * (round + 1) puntos"
        AirOnMediumUp = 6,  // NEW: a clean big air on a Medium or Large wave
        AirOnLarge = 7,     // NEW: a clean big air on a Large wave
        Backflip = 8        // NEW, for later: needs the FLIP control
    }

    public struct GoalDef
    {
        public GoalKind kind;
        /// <summary>Count, seconds or multiplier to reach (ScoreTarget uses the rules and the round instead).</summary>
        public float target;

        public GoalDef(GoalKind kind, float target)
        {
            this.kind = kind;
            this.target = target;
        }
    }

    /// <summary>Progress since the last Hamon was finished (the prototype's C object).</summary>
    public struct GoalCounters
    {
        public int airs;
        public int grabs;
        public int spins;
        /// <summary>Best combo multiplier reached.</summary>
        public int mult;
        /// <summary>Longest single stay in the tube, seconds.</summary>
        public float tube;
        public int airsMediumUp;
        public int airsLarge;
        public int backflips;

        public void Reset()
        {
            airs = grabs = spins = mult = airsMediumUp = airsLarge = backflips = 0;
            tube = 0f;
        }
    }

    /// <summary>The ordered list of goals (the prototype's GOALS) and the rule that decides when one is met.</summary>
    public sealed class GoalList
    {
        private readonly GoalDef[] _goals;

        private GoalList(GoalDef[] goals)
        {
            _goals = goals;
        }

        public int Count { get { return _goals.Length; } }
        public GoalDef this[int index] { get { return _goals[index]; } }

        /// <summary>Prototype order first, the wave-size goals and the backflip goal just before the score finale of the round.</summary>
        public static GoalList Build(ScoreRules rules)
        {
            var list = new List<GoalDef>(9);
            list.Add(new GoalDef(GoalKind.AirCount, 2f));
            list.Add(new GoalDef(GoalKind.Grab, 1f));
            list.Add(new GoalDef(GoalKind.Tube, 2f));
            list.Add(new GoalDef(GoalKind.Spin360, 1f));
            list.Add(new GoalDef(GoalKind.Combo, 4f));
            if (rules.waveSizeGoals)
            {
                list.Add(new GoalDef(GoalKind.AirOnMediumUp, 1f));
                list.Add(new GoalDef(GoalKind.AirOnLarge, 1f));
            }
            if (rules.backflipGoal) list.Add(new GoalDef(GoalKind.Backflip, 1f));
            list.Add(new GoalDef(GoalKind.ScoreTarget, 0f));
            return new GoalList(list.ToArray());
        }

        public static bool IsMet(GoalDef g, in GoalCounters c, double score, int round, ScoreRules rules)
        {
            switch (g.kind)
            {
                case GoalKind.AirCount: return c.airs >= g.target;
                case GoalKind.Grab: return c.grabs >= g.target;
                case GoalKind.Tube: return c.tube >= g.target;
                case GoalKind.Spin360: return c.spins >= g.target;
                case GoalKind.Combo: return c.mult >= g.target;
                case GoalKind.AirOnMediumUp: return c.airsMediumUp >= g.target;
                case GoalKind.AirOnLarge: return c.airsLarge >= g.target;
                case GoalKind.Backflip: return c.backflips >= g.target;
                case GoalKind.ScoreTarget: return score >= (double)rules.scoreGoalBase * (round + 1);
            }
            return false;
        }
    }
}
