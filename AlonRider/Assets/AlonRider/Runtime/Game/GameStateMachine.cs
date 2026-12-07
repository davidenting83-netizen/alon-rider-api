using System;

namespace AlonRider.Game
{
    /// <summary>
    /// The state machine of the game flow, with no engine dependency. Allowed moves:
    /// <code>
    /// MainMenu   -> Playing                                     (a mode was picked)
    ///            -> Playing | Recovering                        (only when a run is suspended: "Ituloy ang sakay")
    /// Playing    -> Paused | Recovering
    /// Recovering -> Playing | Paused | GameOver
    /// Paused     -> Playing | Recovering | MainMenu             (Resume | Resume | Palit mode; the run stays suspended)
    /// GameOver   -> Playing | MainMenu                          (Ulit | Palit mode)
    /// </code>
    /// <see cref="ResumeState"/> remembers whether the pause interrupted Playing or Recovering.
    /// </summary>
    public sealed class GameStateMachine
    {
        public GameState State { get; private set; }
        /// <summary>Where Resume goes: Playing or Recovering (whatever the pause interrupted).</summary>
        public GameState ResumeState { get; private set; }
        /// <summary>The main menu is open on top of a paused run (Pause menu -> Palit mode). The menu then offers "Ituloy ang sakay".</summary>
        public bool RunSuspended { get; private set; }

        /// <summary>(from, to), raised after the change.</summary>
        public event Action<GameState, GameState> Changed;

        public GameStateMachine()
        {
            State = GameState.MainMenu;
            ResumeState = GameState.Playing;
        }

        public bool CanGo(GameState to)
        {
            GameState from = State;
            switch (from)
            {
                case GameState.MainMenu:
                    if (to == GameState.Playing) return true;
                    return to == GameState.Recovering && RunSuspended;
                case GameState.Playing:
                    return to == GameState.Paused || to == GameState.Recovering;
                case GameState.Recovering:
                    return to == GameState.Playing || to == GameState.Paused || to == GameState.GameOver;
                case GameState.Paused:
                    return to == GameState.Playing || to == GameState.Recovering || to == GameState.MainMenu;
                case GameState.GameOver:
                    return to == GameState.Playing || to == GameState.MainMenu;
            }
            return false;
        }

        /// <summary>Moves when the move is allowed. Returns false (and changes nothing) otherwise.</summary>
        public bool TryGo(GameState to)
        {
            if (!CanGo(to)) return false;
            GameState from = State;
            if (to == GameState.Paused) ResumeState = from;
            RunSuspended = from == GameState.Paused && to == GameState.MainMenu;
            State = to;
            if (Changed != null) Changed(from, to);
            return true;
        }

        /// <summary>Playing or Recovering to Paused.</summary>
        public bool Pause()
        {
            return (State == GameState.Playing || State == GameState.Recovering) && TryGo(GameState.Paused);
        }

        /// <summary>Paused to whatever the pause interrupted, or the suspended run behind the menu.</summary>
        public bool Resume()
        {
            if (State == GameState.Paused || (State == GameState.MainMenu && RunSuspended)) return TryGo(ResumeState);
            return false;
        }

        public bool IsRunning { get { return State == GameState.Playing || State == GameState.Recovering; } }
    }
}
