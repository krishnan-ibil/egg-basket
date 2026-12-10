using System.Collections.Generic;
using EggBasket.Core;
using NUnit.Framework;

namespace EggBasket.Tests
{
    public class TrackingTests
    {
        [Test]
        public void OneEuroPassesFirstSampleAndSmoothsJitter()
        {
            var f = Tracking.MakeFilter(3);
            Assert.AreEqual(0.5, f.Filter(0.5, 0), 1e-9);
            double last = 0.5;
            for (var i = 1; i < 60; i++) last = f.Filter(i % 2 == 0 ? 0.52 : 0.48, i * 16.0);
            Assert.That(System.Math.Abs(last - 0.5), Is.LessThan(0.01));
        }

        [Test]
        public void OneEuroFollowsBigMoves()
        {
            var f = Tracking.MakeFilter(1);
            f.Filter(0.1, 0);
            double v = 0;
            for (var i = 1; i <= 60; i++) v = f.Filter(0.9, i * 16.0);
            Assert.That(v, Is.GreaterThan(0.85));
        }

        [Test]
        public void FingerFilterIsSmootherThanPalm()
        {
            Assert.That(Tracking.MakeFilter(2, TrackPoint.Finger).MinCutoff, Is.LessThan(Tracking.MakeFilter(2, TrackPoint.Palm).MinCutoff));
        }

        [Test]
        public void MapStretchesSmallReach()
        {
            Assert.AreEqual(0f, Tracking.MapToScreen(0.45f, 0.45f, 0.55f), 1e-5);
            Assert.AreEqual(0.5f, Tracking.MapToScreen(0.5f, 0.45f, 0.55f), 1e-5);
            Assert.AreEqual(1f, Tracking.MapToScreen(0.9f, 0.45f, 0.55f), 1e-5);
        }

        [Test]
        public void DeadZoneHoldsTinyMoves()
        {
            Assert.AreEqual(0.5f, Tracking.DeadZone(0.505f, 0.5f, 0.01f));
            Assert.AreEqual(0.52f, Tracking.DeadZone(0.52f, 0.5f, 0.01f));
        }

        [Test]
        public void LaneHysteresis()
        {
            Assert.AreEqual(0, Tracking.ToLane(0.1f, 1));
            Assert.AreEqual(1, Tracking.ToLane(0.31f, 1), "inside the middle lane's margin");
            Assert.AreEqual(0, Tracking.ToLane(0.36f, 0), "stays left until past the margin");
            Assert.AreEqual(2, Tracking.ToLane(0.9f, 1));
        }

        [Test]
        public void CalibrationUsesPercentilesAndPullsIn()
        {
            var samples = new List<float>();
            for (var i = 0; i <= 100; i++) samples.Add(0.3f + 0.4f * i / 100f);
            var (min, max) = Tracking.CalibrationFromSamples(samples);
            Assert.That(min, Is.GreaterThan(0.3f));
            Assert.That(max, Is.LessThan(0.7f));
            Assert.AreEqual(0.5f, (min + max) / 2, 1e-3);
        }

        [Test]
        public void CalibrationFallsBackWithFewSamples()
        {
            var (min, max) = Tracking.CalibrationFromSamples(new List<float> { 0.5f });
            Assert.AreEqual(Tracking.DefaultMinX, min);
            Assert.AreEqual(Tracking.DefaultMaxX, max);
        }
    }

    public class CommandParserTests
    {
        [Test]
        public void MatchesAliasesAndTypos()
        {
            Assert.AreEqual(VoiceCommand.Left, CommandParser.Match("left"));
            Assert.AreEqual(VoiceCommand.Right, CommandParser.Match("write"));
            Assert.AreEqual(VoiceCommand.Middle, CommandParser.Match("midle"));
            Assert.IsNull(CommandParser.Match("banana"));
        }

        [Test]
        public void OnlyNewWordsProduceCommands()
        {
            var p = new CommandParser();
            CollectionAssert.AreEqual(new[] { VoiceCommand.Left }, p.Process("left", false, false));
            CollectionAssert.AreEqual(new[] { VoiceCommand.Right }, p.Process("left right", false, false));
            CollectionAssert.IsEmpty(p.Process("left right", true, false));
        }

        [Test]
        public void IgnoresWordsWhileWeAreSpeaking()
        {
            var p = new CommandParser();
            CollectionAssert.IsEmpty(p.Process("great catch go", false, true));
            CollectionAssert.AreEqual(new[] { VoiceCommand.Start }, p.Process("great catch go start", false, false));
        }

        [Test]
        public void SettingsDefaultsMatchTheStorybookHud()
        {
            var s = new Settings();
            Assert.AreEqual(TrackPoint.Finger, s.trackPoint);
            Assert.IsTrue(s.lives);
            Assert.IsTrue(s.showScoreDetails);
            Assert.IsTrue(s.bonusEggs);
            Assert.IsTrue(s.magnetButton);
            Assert.AreEqual(GameMode.Classic, s.mode);
        }

        [Test]
        public void NormalizeKeepsClassicAndCameraOrTouch()
        {
            var s = new Settings { mode = GameMode.Calm, control = ControlMode.Voice, voiceCommands = true, showScoreDetails = false };
            s.Normalize();
            Assert.AreEqual(GameMode.Classic, s.mode);
            Assert.AreEqual(ControlMode.Hand, s.control);
            Assert.IsFalse(s.voiceCommands);
            Assert.IsTrue(s.showScoreDetails); // old saves move to the new HUD once
        }

        [Test]
        public void FilterHasLittleLagDuringAMove()
        {
            // Finger moving steadily at 2 screen widths per second, 30 samples/s: the filtered point should trail by < 4 %.
            var f = Tracking.MakeFilter(1, TrackPoint.Finger);
            double x = 0, v = 0;
            for (var i = 0; i <= 12; i++) { x = 0.1 + i * (2.0 / 30); v = f.Filter(x, i * 1000.0 / 30); }
            Assert.That(x - v, Is.LessThan(0.04));
        }
    }
}
