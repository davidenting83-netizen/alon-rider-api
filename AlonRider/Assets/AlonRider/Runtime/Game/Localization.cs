using System;

namespace AlonRider.Game
{
    /// <summary>Every string the game shows. Add an id here, then a line in <see cref="Loc"/>; LocalizationTests fails if one is missing.</summary>
    public enum Str
    {
        None = 0,

        // ---- main menu
        GameTitle,
        MenuChillButton,
        MenuChillDesc,
        MenuScoreButton,
        MenuScoreDesc,
        MenuResume,
        MenuHint,

        // ---- HUD labels
        HudScore,
        HudLives,
        HudBest,
        HudTime,
        HudGoal,

        // ---- pause menu
        PauseTitle,
        PauseResume,
        PauseRestart,
        PauseChangeMode,
        SetCamera,
        SetAssist,
        SetSensitivity,
        SetHaptics,
        SetGraphics,
        SetStance,
        SetSound,
        SetMusic,
        SetReduceMotion,
        On,
        Off,
        CamFollow,
        CamSide,
        CamClose,
        StanceRegular,
        StanceGoofy,
        QualityAuto,
        QualityLow,
        QualityMedium,
        QualityHigh,

        // ---- game over
        GameOverTitle,
        GameOverNewBest,
        GameOverMessage,
        GameOverScore,
        GameOverAgain,
        GameOverChangeMode,

        // ---- touch pads
        PadTalon,
        PadPump,
        PadStall,
        PadFlip,
        PadLeftHint,
        PadRightHint,

        // ---- trick names
        TrickBottomTurn,
        TrickTopTurn,
        TrickSnap,
        TrickCutback,
        TrickMiniGrab,
        TrickAir,
        TrickGrab,
        TrickTube,
        TrickBackflip,

        // ---- popups
        PopupCombo,
        PopupGoalDone,
        PopupTube,
        PopupSketchy,
        PopupBackOnWave,

        // ---- falls (Score) and falls (Chill)
        FallBack,
        FallFront,
        FallFoam,
        FallSlam,
        ChillFallFoam,
        ChillFallSlam,

        // ---- steady status line
        StatusChaseFoam,
        StatusTakeoff,
        StatusAtTop,
        StatusReturnToFace,
        StatusInPocket,
        StatusNearFoam,
        StatusChillGood,

        // ---- Hamon goals
        GoalAir,
        GoalGrab,
        GoalTube,
        GoalSpin,
        GoalCombo,
        GoalScoreBefore,
        GoalScoreAfter,
        GoalAirMediumUp,
        GoalAirLarge,
        GoalBackflip,

        // ---- one-time tips
        TipControls,
        TipChill,
        TipScore,

        // ---- Part 5 recovery prompts
        RecoveryPullHint,
        RecoveryMountHint,
        RecoveryPaddleHint,
        RecoveryAutoPaddleHint,
        RecoveryCaughtWave,
        RecoveryPopUp,

        // ---- Part 6 backflip & landing risk
        FlipTooLow,
        PopupBackflip,
        PopupGrabBackflip,
        PopupSketchyFlip,
        FallDiskarsya,
        FlipBoostHint,

        // ---- Part 8 UX & tutorial steps
        TipTurn,
        TipPump,
        TipJump,
        TipFlip,
        FlipSafeBadge
    }

    /// <summary>
    /// Tagalog string table. Strings that were in the HTML prototype are copied exactly. Lookups return cached instances (no allocation).
    /// </summary>
    public static class Loc
    {
        private static readonly string[] Table = Build();
        private static readonly string[] VoiceKeys = BuildVoiceKeys();
        private static readonly int[] VoicePriorities = BuildVoicePriorities();

        public static int Count { get { return Table.Length; } }

        public static string Get(Str id)
        {
            int i = (int)id;
            if (i <= 0 || i >= Table.Length) return string.Empty;
            return Table[i] ?? string.Empty;
        }

        /// <summary>Name of the voice clip for this line (voice/&lt;key&gt;.mp3 in the prototype) or null when none was recorded.</summary>
        public static string VoiceKey(Str id)
        {
            int i = (int)id;
            return i > 0 && i < VoiceKeys.Length ? VoiceKeys[i] : null;
        }

        /// <summary>Prototype priorities: hint 1, trick 2, fall and "alanganin" 3, game over 4.</summary>
        public static int VoicePriority(Str id)
        {
            int i = (int)id;
            return i > 0 && i < VoicePriorities.Length ? VoicePriorities[i] : 0;
        }

        private static string[] Build()
        {
            int n = Enum.GetValues(typeof(Str)).Length;
            var t = new string[n];

            // main menu (buttons exactly as asked; descriptions from the prototype)
            t[(int)Str.GameTitle] = "Alon Rider";
            t[(int)Str.MenuChillButton] = "Chill (walang puntos)";
            t[(int)Str.MenuChillDesc] = "Walang puntos. Lagaw-lagaw lang, kahit saan, mabilis.";
            t[(int)Str.MenuScoreButton] = "Score (may puntos)";
            t[(int)Str.MenuScoreDesc] = "May puntos, combo, 3 buhay at Hamon.";
            t[(int)Str.MenuResume] = "Ituloy ang sakay";
            t[(int)Str.MenuHint] = "I-drag ang screen para lumiko.";

            // HUD
            t[(int)Str.HudScore] = "Puntos";
            t[(int)Str.HudLives] = "Buhay";
            t[(int)Str.HudBest] = "Best";
            t[(int)Str.HudTime] = "Oras";
            t[(int)Str.HudGoal] = "Hamon";

            // pause
            t[(int)Str.PauseTitle] = "Naka-pause";
            t[(int)Str.PauseResume] = "Ituloy";
            t[(int)Str.PauseRestart] = "Ulit";
            t[(int)Str.PauseChangeMode] = "Palit mode";
            t[(int)Str.SetCamera] = "Camera";
            t[(int)Str.SetAssist] = "Assist";
            t[(int)Str.SetSensitivity] = "Sensitibidad";
            t[(int)Str.SetHaptics] = "Haptics";
            t[(int)Str.SetGraphics] = "Grapiks";
            t[(int)Str.SetStance] = "Tindig";
            t[(int)Str.SetSound] = "Tunog";
            t[(int)Str.SetMusic] = "Musika";
            t[(int)Str.SetReduceMotion] = "Bawasan galaw";
            t[(int)Str.On] = "On";
            t[(int)Str.Off] = "Off";
            t[(int)Str.CamFollow] = "Sunod";
            t[(int)Str.CamSide] = "Tabi";
            t[(int)Str.CamClose] = "Malapit";
            t[(int)Str.StanceRegular] = "Regular";
            t[(int)Str.StanceGoofy] = "Goofy";
            t[(int)Str.QualityAuto] = "Auto";
            t[(int)Str.QualityLow] = "Mababa";
            t[(int)Str.QualityMedium] = "Katamtaman";
            t[(int)Str.QualityHigh] = "Mataas";

            // game over (message and title as in the prototype)
            t[(int)Str.GameOverTitle] = "Game Over";
            t[(int)Str.GameOverNewBest] = "Bagong high score!";
            t[(int)Str.GameOverMessage] = "Naubos ang buhay mo bubu ka ksi. Subukan ulit.";
            t[(int)Str.GameOverScore] = "Puntos";
            t[(int)Str.GameOverAgain] = "Ulit";
            t[(int)Str.GameOverChangeMode] = "Palit mode";

            // pads
            t[(int)Str.PadTalon] = "TALON";
            t[(int)Str.PadPump] = "PUMP";
            t[(int)Str.PadStall] = "STALL-GRAB";
            t[(int)Str.PadFlip] = "FLIP";
            t[(int)Str.PadLeftHint] = "Pakaliwa";
            t[(int)Str.PadRightHint] = "Pakanan";

            // tricks (surf words stay as in the prototype)
            t[(int)Str.TrickBottomTurn] = "Bottom turn";
            t[(int)Str.TrickTopTurn] = "Top turn";
            t[(int)Str.TrickSnap] = "Snap!";
            t[(int)Str.TrickCutback] = "Cutback";
            t[(int)Str.TrickMiniGrab] = "Mini Grab";
            t[(int)Str.TrickAir] = "Air";
            t[(int)Str.TrickGrab] = "Grab";
            t[(int)Str.TrickTube] = "Tube";
            t[(int)Str.TrickBackflip] = "Backflip";

            // popups
            t[(int)Str.PopupCombo] = "Combo";
            t[(int)Str.PopupGoalDone] = "Hamon tapos!";
            t[(int)Str.PopupTube] = "Tube!";
            t[(int)Str.PopupSketchy] = "Alanganing lapag bubu";
            t[(int)Str.PopupBackOnWave] = "Balik tayo sa alon";

            // falls (prototype MSG and MSGC)
            t[(int)Str.FallBack] = "Naiwan ka ng alon";
            t[(int)Str.FallFront] = "Lumayo ka sa alon";
            t[(int)Str.FallFoam] = "Nilamon ka ng bula HAHAHA";
            t[(int)Str.FallSlam] = "Bagsak! Hindi nakatutok ang board tanga";
            t[(int)Str.ChillFallFoam] = "Nilamon ka ng bula BWHAHAH";
            t[(int)Str.ChillFallSlam] = "Bomm Bagsak! si tanga HAHAH";

            // steady status (prototype hud())
            t[(int)Str.StatusChaseFoam] = "Habol ang bula, bilisan mo bubu!";
            t[(int)Str.StatusTakeoff] = "Talon na!";
            t[(int)Str.StatusAtTop] = "Nasa tuktok, bumaba ka";
            t[(int)Str.StatusReturnToFace] = "Bumalik sa mukha ng alon baliw";
            t[(int)Str.StatusInPocket] = "Nasa pocket!";
            t[(int)Str.StatusNearFoam] = "Malapit ang bula";
            t[(int)Str.StatusChillGood] = "Ayos ang alon bubu!";

            // Hamon
            t[(int)Str.GoalAir] = "Air x2";
            t[(int)Str.GoalGrab] = "Grab sa ere, malinis na lapag";
            t[(int)Str.GoalTube] = "Tube nang 2s";
            t[(int)Str.GoalSpin] = "Gumawa ng 360";
            t[(int)Str.GoalCombo] = "Combo x4";
            t[(int)Str.GoalScoreBefore] = "Umabot ng";
            t[(int)Str.GoalScoreAfter] = "puntos";
            t[(int)Str.GoalAirMediumUp] = "Air sa katamtaman o malaking alon";
            t[(int)Str.GoalAirLarge] = "Air sa malaking alon";
            t[(int)Str.GoalBackflip] = "Gumawa ng Backflip";

            // tips (shown once)
            t[(int)Str.TipControls] = "I-drag ang screen para lumiko. TALON para tumalon, PUMP para bumilis.";
            t[(int)Str.TipChill] = "Chill: walang puntos. Idiin ang PUMP kahit saan para bumilis.";
            t[(int)Str.TipScore] = "Score: mag-trick, bumuo ng combo at tapusin ang Hamon. 3 ang buhay mo.";

            // Part 5 recovery prompts
            t[(int)Str.RecoveryPullHint] = "Hila! (I-tap para bilisan)";
            t[(int)Str.RecoveryMountHint] = "Sampa sa board...";
            t[(int)Str.RecoveryPaddleHint] = "Sagwan! (PUMP para bumilis)";
            t[(int)Str.RecoveryAutoPaddleHint] = "Sagwan (Auto-paddle)";
            t[(int)Str.RecoveryCaughtWave] = "Huli mo!";
            t[(int)Str.RecoveryPopUp] = "Tayo!";

            // Part 6 backflip & landing risk
            t[(int)Str.FlipTooLow] = "Mababa pa!";
            t[(int)Str.PopupBackflip] = "BACKFLIP!";
            t[(int)Str.PopupGrabBackflip] = "GRAB BACKFLIP!";
            t[(int)Str.PopupSketchyFlip] = "Muntik na!";
            t[(int)Str.FallDiskarsya] = "Diskarsya! Mali ang lapag";
            t[(int)Str.FlipBoostHint] = "Pindutin uli = mas mabilis";

            // Part 8 UX & tutorial steps
            t[(int)Str.TipTurn] = "I-drag pakaliwa o pakanan ang screen para lumiko.";
            t[(int)Str.TipPump] = "Idiin ang PUMP habang lumiliko para bumilis!";
            t[(int)Str.TipJump] = "Pindutin ang TALON malapit sa tuktok ng alon!";
            t[(int)Str.TipFlip] = "Mataas na ere! Pindutin ang FLIP o i-swipe pababa.";
            t[(int)Str.FlipSafeBadge] = "OK!";
            return t;
        }

        // The clips that exist in the prototype's voice/ folder. Falls: bagsak, bagsak-chill, bula-chill. Others: alanganin, balik, bumalik, spin, gameover.
        private static string[] BuildVoiceKeys()
        {
            var k = new string[Table.Length];
            k[(int)Str.FallSlam] = "bagsak";
            k[(int)Str.ChillFallSlam] = "bagsak-chill";
            k[(int)Str.FallFoam] = "bula-chill";
            k[(int)Str.ChillFallFoam] = "bula-chill";
            k[(int)Str.PopupSketchy] = "alanganin";
            k[(int)Str.PopupBackOnWave] = "balik";
            k[(int)Str.StatusReturnToFace] = "bumalik";
            k[(int)Str.GameOverMessage] = "gameover";
            k[(int)Str.TrickAir] = "spin";
            return k;
        }

        private static int[] BuildVoicePriorities()
        {
            var p = new int[Table.Length];
            p[(int)Str.FallSlam] = 3;
            p[(int)Str.ChillFallSlam] = 3;
            p[(int)Str.FallFoam] = 3;
            p[(int)Str.ChillFallFoam] = 3;
            p[(int)Str.PopupSketchy] = 3;
            p[(int)Str.PopupBackOnWave] = 3;
            p[(int)Str.StatusReturnToFace] = 1;
            p[(int)Str.GameOverMessage] = 4;
            p[(int)Str.TrickAir] = 2;
            return p;
        }
    }
}
