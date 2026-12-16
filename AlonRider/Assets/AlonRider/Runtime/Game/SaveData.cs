using System;

namespace AlonRider.Game
{
    /// <summary>Settings of the pause menu. Plain fields so JsonUtility can store them. Enums are saved as numbers.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        public const int CameraCount = 3;
        public const float SensitivityMin = 0.5f;
        public const float SensitivityMax = 1.5f;

        /// <summary>0 Sunod, 1 Tabi, 2 Malapit (the prototype's three cameras).</summary>
        public int camera = 0;
        /// <summary>Prototype default: assist on.</summary>
        public bool assist = true;
        /// <summary>Multiplier on the drag steering of the touch input, 0.5 to 1.5.</summary>
        public float sensitivity = 1f;
        public bool haptics = true;
        /// <summary>QualityChoice as a number.</summary>
        public int quality = 0;
        /// <summary>Stance as a number.</summary>
        public int stance = 0;
        public bool soundOn = true;
        /// <summary>Part 8: Relaxing background music option in Chill mode.</summary>
        public bool musicOn = true;
        /// <summary>Accessibility: disables camera shake, speed FOV kick, and strong air/flip camera swings.</summary>
        public bool reduceMotion = false;

        public QualityChoice QualityChoice { get { return (QualityChoice)quality; } set { quality = (int)value; } }
        public Stance Stance { get { return (Stance)stance; } set { stance = (int)value; } }

        /// <summary>Makes every value valid. A value that makes no sense (including a missing field read as 0) goes back to its default.</summary>
        public void Sanitize()
        {
            if (camera < 0 || camera >= CameraCount) camera = 0;
            if (float.IsNaN(sensitivity) || sensitivity < SensitivityMin || sensitivity > SensitivityMax) sensitivity = 1f;
            if (quality < 0 || quality > (int)QualityChoice.High) quality = 0;
            if (stance < 0 || stance > (int)Stance.Goofy) stance = 0;
        }
    }

    /// <summary>
    /// The save file (JSON, one small object). <see cref="version"/> changes when the layout changes and
    /// <see cref="SaveCodec"/> upgrades older files. <see cref="saveCounter"/> grows with every write so that after a crash
    /// the newest complete copy wins.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;
        public const string Magic = "ALONRIDER";
        public const int MaxBest = 999999999;

        public string magic = Magic;
        public int version = CurrentVersion;
        public int saveCounter;
        /// <summary>Best Score-mode score (prototype P.best).</summary>
        public int bestScore;
        /// <summary>GameMode as a number. The main menu highlights it.</summary>
        public int lastMode = (int)GameMode.Chill;
        /// <summary>TutorialFlags bit mask.</summary>
        public int tutorialFlags;
        public GameSettings settings = new GameSettings();

        public GameMode LastMode { get { return lastMode == (int)GameMode.Score ? GameMode.Score : GameMode.Chill; } set { lastMode = (int)value; } }

        public bool HasFlag(TutorialFlags f) { return (tutorialFlags & (int)f) != 0; }
        public void SetFlag(TutorialFlags f) { tutorialFlags |= (int)f; }

        public void Sanitize()
        {
            if (settings == null) settings = new GameSettings();
            settings.Sanitize();
            if (bestScore < 0) bestScore = 0;
            if (bestScore > MaxBest) bestScore = MaxBest;
            if (lastMode != (int)GameMode.Chill && lastMode != (int)GameMode.Score) lastMode = (int)GameMode.Chill;
            if (tutorialFlags < 0) tutorialFlags = 0;
            if (saveCounter < 0) saveCounter = 0;
        }
    }
}
