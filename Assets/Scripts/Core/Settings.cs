using System;
using System.Collections.Generic;

namespace EggBasket.Core
{
    public enum ControlMode { Hand, Touch, Voice, Fingers }
    public enum GameMode { Classic, Calm, Guided, Colour, Counting, Free }
    public enum EggColor { Blue, Red, Yellow, Green }
    public enum EggKind { Normal, Golden, Rotten }
    public enum Speed { Slow, Medium, Fast }
    public enum EggSize { Normal, Big, Giant }
    public enum BasketSize { Normal, Wide, ExtraWide }
    public enum LaneMode { Free, Three }
    /// <summary>What the basket follows. Index fingertip (MediaPipe landmark 8) by default.</summary>
    public enum TrackPoint { Finger, Palm }
    public enum HandSide { Either, Left, Right }
    public enum ThemeName { Storybook, HighContrast, Calm, Dark }
    public enum HenVoice { Funny, Soft, Off }

    /// <summary>
    /// All grown-up settings. Plain serializable fields so Unity's JsonUtility can save them.
    /// Ported from D:\eb\src\store\settings.tsx (subset used by the Unity version).
    /// </summary>
    [Serializable]
    public class Settings
    {
        public string childName = "";
        public bool captions = true;

        // Control
        public ControlMode control = ControlMode.Hand;
        public bool voiceCommands = false;
        public TrackPoint trackPoint = TrackPoint.Finger;
        public HandSide hand = HandSide.Either;
        /// <summary>0 = off … 3 = strong tremor smoothing.</summary>
        public int smoothing = 1;
        public bool hasCalibration = false;
        public float calMinX = 0.2f;
        public float calMaxX = 0.8f;

        // Game
        public GameMode mode = GameMode.Classic;
        public EggColor targetColor = EggColor.Blue;
        public int countingGoal = 5;
        /// <summary>0 = off … 3 = strongest magnet assist.</summary>
        public int assist = 0;
        public bool adaptiveDifficulty = false;
        public bool bonusEggs = true;
        public Speed speed = Speed.Medium;
        public EggSize eggSize = EggSize.Normal;
        public BasketSize basketSize = BasketSize.Normal;
        public LaneMode lanes = LaneMode.Three;
        public int eggsAtOnce = 1;
        public int sessionLength = 10;
        public int sessionMinutes = 0;

        // Storybook HUD (as in the gameplay mockup): score, streak, Best, hearts and the magnet pill are ON.
        public bool showScoreDetails = true;
        public bool lives = true;
        public bool magnetButton = true;
        /// <summary>Save-file layout version; older saves are moved to the current HUD defaults once.</summary>
        public int layoutVersion;
        public bool henIdleMotion = true;
        public int bestScore = 0;

        // Seeing
        public ThemeName theme = ThemeName.Storybook;
        public bool shapeMarkers = true;
        public bool reducedMotion = false;

        // Hearing & touch
        public bool sound = true;
        public HenVoice henVoice = HenVoice.Funny;
        public bool voice = true;
        public float voiceRate = 0.9f;
        public bool audioGuide = false;
        public bool announceEggs = false;
        public bool vibration = true;

        public Settings Clone() => (Settings)MemberwiseClone();

        /// <summary>Clamp anything an old or hand-edited save file could have broken.</summary>
        public void Normalize()
        {
            smoothing = Clamp(smoothing, 0, 3);
            assist = Clamp(assist, 0, 3);
            countingGoal = countingGoal == 3 || countingGoal == 10 ? countingGoal : 5;
            eggsAtOnce = Clamp(eggsAtOnce, 1, 3);
            sessionLength = sessionLength == 15 || sessionLength == 20 ? sessionLength : 10;
            sessionMinutes = sessionMinutes == 5 || sessionMinutes == 10 || sessionMinutes == 15 ? sessionMinutes : 0;
            voiceRate = voiceRate < 0.5f || voiceRate > 1.5f ? 0.9f : voiceRate;
            if (calMaxX - calMinX < 0.03f) { calMinX = 0.2f; calMaxX = 0.8f; hasCalibration = false; }
            if (childName == null) childName = "";
            // This version is Classic only, controlled by camera (finger/hand) or touch.
            mode = GameMode.Classic;
            if (control == ControlMode.Voice) control = ControlMode.Hand;
            voiceCommands = false;
            // Fixed game (no settings screen): 10 eggs, 3 hearts, speed ramps up egg by egg from medium.
            sessionLength = 10;
            sessionMinutes = 0;
            lives = true;
            speed = Speed.Medium;
            adaptiveDifficulty = false;
            eggsAtOnce = 1;
            lanes = LaneMode.Three;
            eggSize = EggSize.Normal;
            basketSize = BasketSize.Normal;
            showScoreDetails = true;
            bonusEggs = true;
            magnetButton = true;
            if (layoutVersion < 2)
            {
                showScoreDetails = true;
                lives = true;
                magnetButton = true;
                bonusEggs = true;
                smoothing = Math.Min(smoothing, 1);
                layoutVersion = 2;
            }
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }

    public sealed class Preset
    {
        public string Key;
        public string Label;
        public string Description;
        public Action<Settings> Apply;
    }

    public static class Presets
    {
        public static readonly IReadOnlyList<Preset> All = new List<Preset>
        {
            new Preset
            {
                Key = "standard", Label = "Standard", Description = "Finger control, calm mode, big eggs.",
                Apply = s =>
                {
                    s.control = ControlMode.Hand; s.mode = GameMode.Calm; s.speed = Speed.Slow; s.eggSize = EggSize.Big;
                    s.basketSize = BasketSize.Wide; s.lanes = LaneMode.Three; s.eggsAtOnce = 1; s.theme = ThemeName.Storybook;
                    s.audioGuide = false; s.announceEggs = false; s.reducedMotion = false; s.henVoice = HenVoice.Funny;
                },
            },
            new Preset
            {
                Key = "lowVision", Label = "Low vision", Description = "Giant eggs, high contrast, shapes on eggs, sound guide.",
                Apply = s =>
                {
                    s.eggSize = EggSize.Giant; s.basketSize = BasketSize.ExtraWide; s.theme = ThemeName.HighContrast;
                    s.eggsAtOnce = 1; s.speed = Speed.Slow; s.shapeMarkers = true; s.audioGuide = true; s.reducedMotion = true;
                },
            },
            new Preset
            {
                Key = "audioOnly", Label = "Audio only", Description = "Play by sound and vibration: three lanes, spoken egg positions.",
                Apply = s =>
                {
                    s.lanes = LaneMode.Three; s.eggsAtOnce = 1; s.speed = Speed.Slow; s.mode = GameMode.Calm;
                    s.theme = ThemeName.HighContrast; s.eggSize = EggSize.Giant; s.audioGuide = true; s.announceEggs = true;
                    s.vibration = true; s.reducedMotion = true;
                },
            },
            new Preset
            {
                Key = "calm", Label = "Calm", Description = "For autism / sensory needs: soft colours, no time pressure, soft hen.",
                Apply = s =>
                {
                    s.mode = GameMode.Calm; s.theme = ThemeName.Calm; s.speed = Speed.Slow; s.eggsAtOnce = 1;
                    s.reducedMotion = true; s.audioGuide = false; s.announceEggs = false; s.henVoice = HenVoice.Soft;
                    s.henIdleMotion = false;
                },
            },
            new Preset
            {
                Key = "limitedMovement", Label = "Limited movement", Description = "Tiny movements reach the whole screen; strong smoothing; palm tracking.",
                Apply = s =>
                {
                    s.control = ControlMode.Hand; s.smoothing = 3; s.basketSize = BasketSize.ExtraWide; s.trackPoint = TrackPoint.Palm;
                    s.speed = Speed.Slow; s.mode = GameMode.Calm; s.assist = 2;
                },
            },
        };
    }

    /// <summary>One finished game, for the grown-ups' "Recent games" list.</summary>
    [Serializable]
    public class SessionStat
    {
        public string date;
        public int caught;
        public int missed;
        public int eggs;
        public float durationSec;
        public int stars;
        public GameMode mode;
        public ControlMode control;
        public float reachMin = -1;
        public float reachMax = -1;
    }

    [Serializable]
    public class SaveData
    {
        public Settings settings = new Settings();
        public List<SessionStat> sessions = new List<SessionStat>();
        public int totalStars;
    }
}
