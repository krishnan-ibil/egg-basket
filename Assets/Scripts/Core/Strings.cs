using System;

namespace EggBasket.Core
{
    /// <summary>Everything the game says or shows to the child (English). Ported from D:\eb\src\i18n\en.ts.</summary>
    public static class Strings
    {
        public static readonly string[] Praise = { "Great catch!", "Well done!", "Yay!", "Super!", "You got it!", "Brilliant!", "Nice one!" };
        public static readonly string[] Nearly = { "Nearly!", "Good try!", "Almost!", "Keep going!" };
        public static readonly string[] HenQuips = { "BAWK!", "Bok bok BAGAWK!", "Ba-GAWK!", "Bok bok bok!", "Egg-cellent!", "Plop!", "Cluck-tastic!" };

        public const string Welcome = "Hello! Welcome to Egg Basket. Press play to start.";
        public const string ShowFinger = "Point your finger at the camera to start!";
        public const string ShowHand = "Show me your hand to start!";
        public const string CantSee = "I can't see your hand. Come a little closer!";
        public const string TooDark = "It's a bit dark. Can you turn on a light?";
        public const string Resting = "Resting. Say start, or tap keep playing.";
        public const string TapLane = "Tap a lane to move the basket";
        public const string CalibrateFind = "Point your finger at the camera. Hold it up so I can see it.";
        public const string CalibrateFindPalm = "Show me your hand. Hold it up in front of the camera.";
        public const string CalibrateSweep = "Great! Now move your finger to the left, and to the right, as far as feels comfy.";
        public const string CalibrateSweepPalm = "Great! Now move your hand to the left, and to the right, as far as feels comfy.";
        public const string CalibrateDone = "All done! Your basket will follow your finger.";
        public const string CalibrateDonePalm = "All done! Your basket will follow your hand.";
        public const string GrownUps = "Grown-ups";
        public const string HoldToOpen = "Hold to open settings";

        static readonly Random Rng = new Random();
        public static string Pick(string[] list) => list[Rng.Next(list.Length)];

        public static string ModeLabel(GameMode m)
        {
            switch (m)
            {
                case GameMode.Classic: return "Classic";
                case GameMode.Calm: return "Calm";
                case GameMode.Guided: return "Guided";
                case GameMode.Colour: return "Colour match";
                case GameMode.Counting: return "Counting";
                default: return "Free play";
            }
        }

        public static string ColorName(EggColor c) => c.ToString().ToLowerInvariant();

        public static string Instructions(GameMode mode, ControlMode control, TrackPoint point, EggColor target, int countingGoal)
        {
            var how = control == ControlMode.Fingers
                ? "Show fingers to pick a lane: 1 to 4 fingers, open hand for 5, thumbs up for 6."
                : control == ControlMode.Hand
                ? (point == TrackPoint.Finger ? "Move your finger to move the basket." : "Move your hand to move the basket.")
                : control == ControlMode.Voice ? "Say left, middle or right to move the basket." : "Tap a lane to move the basket.";
            switch (mode)
            {
                case GameMode.Colour: return $"Catch the {ColorName(target)} eggs. Let the other eggs fall. {how}";
                case GameMode.Counting: return $"Let's count! Catch {countingGoal} eggs. {how}";
                case GameMode.Free: return $"Free play! Catch as many eggs as you like. {how}";
                case GameMode.Guided: return $"Watch for the glow. It shows where the next egg will land. {how}";
                default: return $"Catch the eggs in your basket! {how}";
            }
        }
    }
}
