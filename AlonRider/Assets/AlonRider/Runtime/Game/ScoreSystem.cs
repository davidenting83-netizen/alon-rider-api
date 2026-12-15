using System;

namespace AlonRider.Game
{
    /// <summary>
    /// Score mode, ported from the prototype's trick() / bank() / checkGoal() / lose() and the inline lines of step() and land().
    /// No engine objects and no allocation, so it is unit tested against numbers recorded from the prototype's own code.
    ///
    /// Order inside one fixed step (same as the prototype): the rider's events (tricks, tube time, landings, wipeout) are
    /// applied as they come, then <see cref="Tick"/> runs once (only while the rider is not fallen): combo countdown, then
    /// at most one Hamon check.
    /// Score and pending points are doubles because the prototype's are JS numbers (tube points are fractional).
    /// </summary>
    public sealed class ScoreSystem
    {
        public readonly ScoreRules Rules;
        private readonly GoalList _goals;
        private GoalCounters _c;

        public ScoreSystem(ScoreRules rules)
        {
            Rules = rules ?? new ScoreRules();
            Rules.Sanitize();
            _goals = GoalList.Build(Rules);
            NewGame();
        }

        public GoalList Goals { get { return _goals; } }

        public double Score { get; private set; }
        /// <summary>Combo points not banked yet (prototype P.pend).</summary>
        public double Pending { get; private set; }
        public int Chain { get; private set; }
        /// <summary>Current combo multiplier, 1..maxMultiplier.</summary>
        public int Multiplier { get; private set; }
        /// <summary>Seconds left to bank the combo (prototype comboT).</summary>
        public float ComboTime { get; private set; }
        /// <summary>Not clamped (a wipeout always takes one); the HUD shows <see cref="LivesShown"/>.</summary>
        public int Lives { get; private set; }
        /// <summary>How many Hamon were finished this game (prototype P.goal). The one in progress is GoalIndex + 1.</summary>
        public int GoalIndex { get; private set; }
        public int Round { get; private set; }
        public GoalCounters Counters { get { return _c; } }
        /// <summary>Best score, rounded (prototype P.best).</summary>
        public int Best { get; private set; }
        /// <summary>Increases on every change. The HUD compares it instead of polling many values.</summary>
        public int Version { get; private set; }

        public int ScoreInt { get { return ToInt(Score); } }
        public int PendingInt { get { return ToInt(Pending); } }
        public int LivesShown { get { return Lives < 0 ? 0 : Lives; } }
        /// <summary>Best shown in the HUD: the saved best or the live score, whichever is higher (prototype Math.max(P.best, P.score)).</summary>
        public int BestShown { get { return Math.Max(Best, ScoreInt); } }
        public bool IsOutOfLives { get { return Lives <= 0; } }
        public GoalDef CurrentGoal { get { return _goals[GoalIndex % _goals.Count]; } }

        // ---- events (plain ints: no allocation)
        /// <summary>(points added to the combo, multiplier used).</summary>
        public event Action<int, int> TrickScored;
        /// <summary>Points banked.</summary>
        public event Action<int> Banked;
        /// <summary>Bonus awarded for a finished Hamon.</summary>
        public event Action<int> GoalCompleted;
        /// <summary>The best score changed (new value).</summary>
        public event Action<int> BestChanged;

        private static int ToInt(double v)
        {
            double r = Math.Round(v, MidpointRounding.AwayFromZero);
            if (r > int.MaxValue) return int.MaxValue;
            if (r < int.MinValue) return int.MinValue;
            return (int)r;
        }

        /// <summary>The stored best (from the save file). Never lowers a better value.</summary>
        public void SetBest(int best)
        {
            Best = Math.Max(0, best);
            Version++;
        }

        /// <summary>Prototype newGame(): everything back to the start of a game. The best score stays.</summary>
        public void NewGame()
        {
            Score = 0.0;
            Pending = 0.0;
            Chain = 0;
            Multiplier = 1;
            ComboTime = 0f;
            Lives = Rules.lives;
            GoalIndex = 0;
            Round = 0;
            _c.Reset();
            Version++;
        }

        /// <summary>Prototype trick(), Score mode. Returns the points added to the combo.</summary>
        public int Trick(int basePoints, float waveMultiplier)
        {
            Chain++;
            Multiplier = Math.Min(Rules.maxMultiplier, Chain);
            if (Multiplier > _c.mult) _c.mult = Multiplier;
            double wave = Rules.useWaveMultiplier ? (double)waveMultiplier : 1.0;
            int v = ToInt(basePoints * wave * Multiplier);
            Pending += v;
            ComboTime = Rules.comboWindow;
            Version++;
            if (TrickScored != null) TrickScored(v, Multiplier);
            return v;
        }

        /// <summary>
        /// Prototype tube lines, once per fixed step while the rider is credited tube time (after the first half second):
        /// points keep adding to the combo and the combo cannot run out.
        /// </summary>
        public void TubeTime(float dt, float totalSeconds, float waveMultiplier)
        {
            if (totalSeconds > _c.tube) _c.tube = totalSeconds;
            double wave = Rules.useWaveMultiplier ? (double)waveMultiplier : 1.0;
            Pending += Rules.tubePointsPerSecond * Math.Max(1, Multiplier) * dt * wave;
            if (ComboTime < Rules.tubeComboRefresh) ComboTime = Rules.tubeComboRefresh;
            Version++;
        }

        /// <summary>
        /// Prototype land(): a CLEAN big air counts for the Hamon (counters update before the trick is scored).
        /// waveSize: 0 Small, 1 Medium, 2 Large (WaveSizeClass).
        /// </summary>
        public void LandedBigAir(int spins, bool grab, int waveSize)
        {
            _c.airs++;
            if (spins > 0) _c.spins++;
            if (grab) _c.grabs++;
            if (waveSize >= 1) _c.airsMediumUp++;
            if (waveSize >= 2) _c.airsLarge++;
            Version++;
        }

        /// <summary>Part 6 clean backflip goal counter.</summary>
        public void LandedBackflip()
        {
            _c.backflips++;
            Version++;
        }

        /// <summary>Part 6 sketchy landing: survives without wiping out, but cuts the active combo chain.</summary>
        public void ReduceChain(float keepFraction)
        {
            float keep = Math.Max(0f, Math.Min(1f, keepFraction));
            Chain = Math.Max(0, (int)Math.Floor(Chain * keep));
            Multiplier = Math.Max(1, Math.Min(Rules.maxMultiplier, Chain));
            if (Chain == 0) ComboTime = Math.Min(ComboTime, Rules.comboWindow * 0.6f);
            Version++;
        }

        /// <summary>
        /// Prototype step(): only while the rider is not fallen. The combo counts down while the rider is on the water; at 0 it is banked.
        /// Then one Hamon check.
        /// </summary>
        public void Tick(float dt, bool airborne)
        {
            if (Pending > 0.0 && !airborne)
            {
                ComboTime -= dt;
                if (ComboTime <= 0f) Bank();
            }
            CheckGoal();
        }

        /// <summary>Prototype bank().</summary>
        public void Bank()
        {
            double n = Pending;
            Score += n;
            Pending = 0.0;
            Chain = 0;
            Multiplier = 1;
            ComboTime = 0f;
            Version++;
            if (Banked != null) Banked(ToInt(n));
            UpdateBest();
        }

        /// <summary>Prototype lose() in Score mode: the best is saved first, then a life goes and the unbanked combo is lost.</summary>
        public void Wipeout()
        {
            UpdateBest();
            Lives--;
            Pending = 0.0;
            Chain = 0;
            Multiplier = 1;
            ComboTime = 0f;
            Version++;
        }

        private void CheckGoal()
        {
            GoalDef g = _goals[GoalIndex % _goals.Count];
            if (!GoalList.IsMet(g, _c, Score, Round, Rules)) return;
            int bonus = Rules.goalBonusBase * (Round + 1);
            Score += bonus;
            GoalIndex++;
            if (GoalIndex % _goals.Count == 0) Round++;
            _c.Reset();
            Version++;
            if (GoalCompleted != null) GoalCompleted(bonus);
            UpdateBest();
        }

        /// <summary>Prototype saveBest(): the best never goes down.</summary>
        public void UpdateBest()
        {
            if (Score > Best)
            {
                int rounded = ToInt(Score);
                if (rounded != Best)
                {
                    Best = rounded;
                    Version++;
                    if (BestChanged != null) BestChanged(Best);
                }
            }
        }
    }
}
