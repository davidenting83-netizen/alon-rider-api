using UnityEngine;

namespace AlonRider.Game
{
    /// <summary>Tunables of the game flow (Part 3). One asset, created by the editor tool "Alon Rider/Part 3/Build Game Scene".</summary>
    [CreateAssetMenu(menuName = "Alon Rider/Game/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Score mode")]
        public ScoreRules score = new ScoreRules();

        [Header("Messages")]
        [Min(0.2f), Tooltip("How long a trick / event popup stays (seconds, real time while playing).")]
        public float popupSeconds = 1.5f;
        [Min(1f), Tooltip("How long a first-run tip stays.")]
        public float tipSeconds = 6f;
        [Min(0f), Tooltip("Minimum seconds between two spoken 'return to the wave face' hints (prototype 10).")]
        public float hintCooldown = 10f;

        [Header("Flow")]
        [Tooltip("Pause by itself when the app loses focus or goes to the background (phones only, never in the Editor).")]
        public bool autoPauseOnFocusLoss = true;
        [Tooltip("Mode that is highlighted on the very first start, before anything is saved.")]
        public GameMode defaultMode = GameMode.Chill;

        [Header("Save")]
        [Min(0.25f), Tooltip("Smallest gap between two automatic writes (seconds).")]
        public float saveMinInterval = 1f;

        public static GameConfig CreateDefault()
        {
            var c = CreateInstance<GameConfig>();
            c.hideFlags = HideFlags.DontSave;
            return c;
        }

        [ContextMenu("Apply Part 8 Balance Pass")]
        public void ApplyPart8Balance()
        {
            if (score == null) score = new ScoreRules();
            score.comboWindow = 4.2f;
            score.goalBonusBase = 550;
            score.scoreGoalBase = 4500;
            score.tubeBonusPerSecond = 250;
            score.waveSizeGoals = true;
            score.backflipGoal = true;
            score.useWaveMultiplier = true;
            popupSeconds = 1.6f;
            tipSeconds = 6.5f;
            hintCooldown = 9.0f;
            OnValidate();
        }

        private void OnValidate()
        {
            if (score == null) score = new ScoreRules();
            score.Sanitize();
            popupSeconds = Mathf.Max(0.2f, popupSeconds);
            tipSeconds = Mathf.Max(1f, tipSeconds);
            hintCooldown = Mathf.Max(0f, hintCooldown);
            saveMinInterval = Mathf.Max(0.25f, saveMinInterval);
        }
    }
}
