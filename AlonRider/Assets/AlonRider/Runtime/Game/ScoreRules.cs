using System;
using UnityEngine;

namespace AlonRider.Game
{
    /// <summary>
    /// Score mode rules. The defaults ARE the HTML prototype's numbers; each tooltip names the prototype line.
    /// Plain data so ScoreSystem can be created in a test without any asset.
    /// </summary>
    [Serializable]
    public sealed class ScoreRules
    {
        [Tooltip("Highest combo multiplier (prototype Math.min(8, chain)).")]
        public int maxMultiplier = 8;
        [Tooltip("Seconds on the ground after the last trick before the combo is banked (prototype comboT = 4).")]
        public float comboWindow = 4f;
        [Tooltip("Tube points per second, times the combo multiplier (prototype 230 * max(1, mult) * dt).")]
        public float tubePointsPerSecond = 230f;
        [Tooltip("Tube keeps the combo alive: comboT = max(comboT, this) (prototype 2.5).")]
        public float tubeComboRefresh = 2.5f;
        [Tooltip("Lives per game (prototype 3).")]
        public int lives = 3;
        [Tooltip("Hamon bonus = this * (round + 1) (prototype 500).")]
        public int goalBonusBase = 500;
        [Tooltip("Last Hamon of each round: reach this * (round + 1) points (prototype 4000).")]
        public int scoreGoalBase = 4000;
        [Tooltip("NEW: trick points are also multiplied by the wave size multiplier of Part 1 (Small 1.0, Medium 1.25, Large 1.6). Off = prototype.")]
        public bool useWaveMultiplier = true;
        [Tooltip("NEW: add the two wave-size Hamon (air on a Medium or bigger wave, air on a Large wave). Off = the prototype's six goals.")]
        public bool waveSizeGoals = true;
        [Tooltip("NEW, for later: add the Backflip Hamon. Leave off until FLIP exists, otherwise the round can never be finished.")]
        public bool backflipGoal = false;

        /// <summary>Clamps values so a bad inspector entry cannot break the game.</summary>
        public void Sanitize()
        {
            maxMultiplier = Mathf.Max(1, maxMultiplier);
            comboWindow = Mathf.Max(0.1f, comboWindow);
            tubePointsPerSecond = Mathf.Max(0f, tubePointsPerSecond);
            tubeComboRefresh = Mathf.Max(0f, tubeComboRefresh);
            lives = Mathf.Max(1, lives);
            goalBonusBase = Mathf.Max(0, goalBonusBase);
            scoreGoalBase = Mathf.Max(1, scoreGoalBase);
        }
    }
}
