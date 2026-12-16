using System;

namespace AlonRider.Game
{
    /// <summary>Chill = no score, no lives, no game over. Score = points, combo, 3 lives and the Hamon goals. The numbers are saved: do not reorder.</summary>
    public enum GameMode : byte { Chill = 0, Score = 1 }

    /// <summary>
    /// MainMenu -> Playing -> Paused -> (Recovering) -> GameOver.
    /// Recovering is the time between a wipeout and the respawn (or the game over), see <see cref="GameStateMachine"/>.
    /// </summary>
    public enum GameState : byte { MainMenu = 0, Playing = 1, Paused = 2, Recovering = 3, GameOver = 4 }

    public enum StatusTone : byte { Normal = 0, Good = 1, Bad = 2 }

    /// <summary>Saved as numbers: do not reorder.</summary>
    public enum Stance : byte { Regular = 0, Goofy = 1 }

    /// <summary>Saved as numbers: do not reorder. Auto uses the device detection of Part 1 (QualityTierConfig.AutoDetect).</summary>
    public enum QualityChoice : byte { Auto = 0, Low = 1, Medium = 2, High = 3 }

    /// <summary>One-time hints that were already shown (bit mask in the save file). Saved as numbers: do not reorder.</summary>
    [Flags]
    public enum TutorialFlags
    {
        None = 0,
        Controls = 1,
        ChillTip = 2,
        ScoreTip = 4,
        PauseTip = 8,
        TurnTip = 16,
        PumpTip = 32,
        JumpTip = 64,
        FlipTip = 128
    }

    /// <summary>A request for a spoken line. The audio part plays the clip named by <see cref="key"/> (null = no clip recorded yet).</summary>
    public struct VoiceCue
    {
        public string key;
        public int priority;
        public Str text;
    }

    /// <summary>Lightweight zero-allocation UI audio bus so AlonRider.UI triggers click SFX without circular asmdef references.</summary>
    public static class UiAudioEvents
    {
        public static event Action ClickRequested;
        public static void RaiseClick() { ClickRequested?.Invoke(); }
    }
}
