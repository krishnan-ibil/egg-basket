using System.Collections.Generic;
using System.Linq;
using EggBasket.Core;
using NUnit.Framework;

namespace EggBasket.Tests
{
    public class GameEngineTests
    {
        static Settings S(System.Action<Settings> edit = null)
        {
            var s = new Settings();
            edit?.Invoke(s);
            return s;
        }

        static List<GameEvent> Run(GameState g, GameParams p, float seconds, float dt = 1f / 60f)
        {
            var all = new List<GameEvent>();
            for (float t = 0; t < seconds; t += dt) all.AddRange(GameEngine.Step(g, p, dt));
            return all;
        }

        [Test]
        public void FirstEggSpawnsImmediately()
        {
            var p = GameEngine.ParamsFrom(S(), 0.5f);
            var g = GameEngine.NewGame(p, 1);
            // The hen first walks to the lane (well under a second), then lays.
            var ev = Run(g, p, 0.5f);
            Assert.That(ev.Any(e => e.Type == GameEventType.Spawn));
            Assert.AreEqual(1, g.Eggs.Count);
        }

        [Test]
        public void LaneModeSpawnsOnLaneCentres()
        {
            var p = GameEngine.ParamsFrom(S(s => { s.mode = GameMode.Counting; s.lanes = LaneMode.Three; }), 0.5f);
            var g = GameEngine.NewGame(p, 7);
            GameEngine.Step(g, p, 0.016f);
            Assert.That(Tracking.Lanes, Does.Contain(g.Eggs[0].X));
            Assert.That(g.Eggs[0].Lane, Is.InRange(0, 2));
        }

        [Test]
        public void ClassicHasSixLanesAndThreeWalkingHens()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Classic), 0.5f);
            Assert.AreEqual(6, p.LaneCount);
            Assert.That(p.HensWalk);
            var g = GameEngine.NewGame(p, 21);
            var lanes = new HashSet<int>();
            var walked = false;
            for (var i = 0; i < 60 * 120 && !g.Finished; i++)
            {
                if (g.Eggs.Count > 0) g.BasketX = g.Eggs[0].X; // perfect player, so the game keeps going
                foreach (var ev in GameEngine.Step(g, p, 1f / 60f))
                {
                    if (ev.Type != GameEventType.Spawn) continue;
                    var egg = ev.Egg;
                    lanes.Add(egg.Lane);
                    Assert.AreEqual(GameEngine.LaneCenter(egg.Lane, 6), egg.X, 1e-5);
                    // Each hen has her own two lanes, and she is standing over the egg when she lays it.
                    Assert.AreEqual(egg.Lane / 2, egg.Hen);
                    Assert.AreEqual(egg.X, g.HenX[egg.Hen], 1e-5);
                }
                if (g.WalkingHen >= 0) walked = true;
                for (var h = 0; h < 3; h++)
                    Assert.That(g.HenX[h], Is.InRange(h / 3f, (h + 1) / 3f), "hens stay over their own lanes");
            }
            Assert.That(lanes.Count, Is.GreaterThan(3), "eggs fall in more than three lanes");
            Assert.That(walked, "hens walk between lanes");
        }

        [Test]
        public void RaisedBasketCatchesHigherUp()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Classic), 0.5f);
            var g = GameEngine.NewGame(p, 3);
            for (var i = 0; i < 120 && g.Eggs.Count == 0; i++) GameEngine.Step(g, p, 1f / 60f);
            var egg = g.Eggs[0];
            g.BasketX = egg.X;
            g.BasketY = 0.4f;
            float caughtAt = -1;
            for (var i = 0; i < 600 && caughtAt < 0; i++)
                foreach (var ev in GameEngine.Step(g, p, 1f / 60f))
                    if (ev.Type == GameEventType.Catch) caughtAt = ev.Egg.Y;
            Assert.That(caughtAt, Is.InRange(0.4f, 0.47f));
            Assert.AreEqual(1, g.Caught);
        }

        [Test]
        public void LiftingTheBasketPastAnEggDoesNotScoopIt()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Classic), 0.5f);
            var g = GameEngine.NewGame(p, 3);
            for (var i = 0; i < 120 && g.Eggs.Count == 0; i++) GameEngine.Step(g, p, 1f / 60f);
            var egg = g.Eggs[0];
            g.BasketX = egg.X > 0.5f ? 0.05f : 0.95f;
            while (egg.Y < 0.7f) GameEngine.Step(g, p, 1f / 60f);
            // The egg is low now; the basket comes over to it but is held high above it.
            g.BasketX = egg.X;
            g.BasketY = 0.35f;
            var ev = new List<GameEvent>();
            for (var i = 0; i < 300; i++) ev.AddRange(GameEngine.Step(g, p, 1f / 60f));
            Assert.That(ev.Any(e => e.Type == GameEventType.Catch && e.Egg.Id == egg.Id), Is.False);
            Assert.That(ev.Any(e => e.Type == GameEventType.Miss && e.Egg.Id == egg.Id));
        }

        [Test]
        public void EggUnderBasketIsCaughtWithPoints()
        {
            var p = GameEngine.ParamsFrom(S(s => { s.mode = GameMode.Classic; s.lanes = LaneMode.Free; }), 0.5f);
            var g = GameEngine.NewGame(p, 3);
            for (var i = 0; i < 120 && g.Eggs.Count == 0; i++) GameEngine.Step(g, p, 1f / 60f); // hen walks, then lays
            var egg = g.Eggs[0];
            g.BasketX = egg.X;
            var ev = Run(g, p, 10);
            var c = ev.First(e => e.Type == GameEventType.Catch);
            Assert.AreEqual(egg.Id, c.Egg.Id);
            Assert.AreEqual(GameEngine.NormalPoints, c.Points);
            Assert.AreEqual(1, g.Caught);
        }

        [Test]
        public void ClassicMissFallsAway()
        {
            var p = GameEngine.ParamsFrom(S(s => { s.mode = GameMode.Classic; s.lanes = LaneMode.Free; }), 0.5f);
            var g = GameEngine.NewGame(p, 3);
            for (var i = 0; i < 120 && g.Eggs.Count == 0; i++) GameEngine.Step(g, p, 1f / 60f); // hen walks, then lays
            g.BasketX = g.Eggs[0].X > 0.5f ? 0.05f : 0.95f;
            var ev = Run(g, p, 12);
            Assert.That(ev.Any(e => e.Type == GameEventType.Miss));
            Assert.That(g.Missed, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void CalmEggsWaitAndHint()
        {
            var p = GameEngine.ParamsFrom(S(s => { s.mode = GameMode.Calm; s.lanes = LaneMode.Free; }), 0.5f);
            var g = GameEngine.NewGame(p, 5);
            GameEngine.Step(g, p, 0.016f);
            g.BasketX = g.Eggs[0].X > 0.5f ? 0.05f : 0.95f;
            var ev = Run(g, p, 15);
            Assert.That(ev.Any(e => e.Type == GameEventType.Miss), Is.False, "calm mode never misses");
            Assert.That(ev.Any(e => e.Type == GameEventType.Hint));
            Assert.AreEqual(p.CatchY, g.Eggs[0].Y, 1e-4);
        }

        [Test]
        public void GameEndsAfterSessionLength()
        {
            var p = GameEngine.ParamsFrom(S(s => { s.mode = GameMode.Classic; s.lives = false; s.sessionLength = 10; s.speed = Speed.Fast; }), 0.5f);
            var g = GameEngine.NewGame(p, 9);
            var ev = Run(g, p, 120);
            Assert.That(ev.Count(e => e.Type == GameEventType.Done), Is.EqualTo(1));
            Assert.AreEqual(10, g.Spawned);
            Assert.That(g.Finished);
        }

        [Test]
        public void CountingFinishesAtGoal()
        {
            var p = GameEngine.ParamsFrom(S(s => { s.mode = GameMode.Counting; s.countingGoal = 3; s.lanes = LaneMode.Three; }), 0.5f);
            var g = GameEngine.NewGame(p, 11);
            var events = new List<GameEvent>();
            for (var i = 0; i < 60 * 60 && !g.Finished; i++)
            {
                if (g.Eggs.Count > 0) g.BasketX = g.Eggs[0].X; // perfect player
                events.AddRange(GameEngine.Step(g, p, 1f / 60f));
            }
            Assert.AreEqual(3, g.Caught);
            Assert.That(events.Last().Type, Is.EqualTo(GameEventType.Done));
        }

        [Test]
        public void ClassicHasThreeHeartsByDefault()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Classic), 0.5f);
            Assert.AreEqual(3, p.Lives);
        }

        [Test]
        public void ThreeMissesWithLivesEndsTheRound()
        {
            var p = GameEngine.ParamsFrom(S(s => { s.mode = GameMode.Classic; s.lives = true; s.sessionLength = 20; s.speed = Speed.Fast; }), 0.5f);
            var g = GameEngine.NewGame(p, 13);
            var events = new List<GameEvent>();
            for (var i = 0; i < 60 * 120 && !g.Finished; i++)
            {
                if (g.Eggs.Count > 0) g.BasketX = g.Eggs[0].X > 0.5f ? 0.02f : 0.98f; // always miss
                events.AddRange(GameEngine.Step(g, p, 1f / 60f));
            }
            Assert.AreEqual(3, events.Count(e => e.Type == GameEventType.LifeLost));
            Assert.AreEqual(0, g.LivesLeft);
            Assert.That(g.Finished);
        }

        [Test]
        public void StreakMultiplierGrows()
        {
            Assert.AreEqual(1, GameEngine.Multiplier(0));
            Assert.AreEqual(2, GameEngine.Multiplier(3));
            Assert.AreEqual(3, GameEngine.Multiplier(6));
            Assert.AreEqual(3, GameEngine.Multiplier(50));
        }

        [Test]
        public void AdaptiveSpeedsUpForPerfectPlayer()
        {
            var p = GameEngine.ParamsFrom(S(s => { s.mode = GameMode.Classic; s.adaptiveDifficulty = true; s.sessionLength = 20; s.lanes = LaneMode.Three; }), 0.5f);
            var g = GameEngine.NewGame(p, 17);
            for (var i = 0; i < 60 * 200 && !g.Finished; i++)
            {
                if (g.Eggs.Count > 0) g.BasketX = g.Eggs[0].X;
                GameEngine.Step(g, p, 1f / 60f);
            }
            Assert.That(g.SpeedFactor, Is.GreaterThan(1f));
            Assert.That(g.SpeedFactor, Is.LessThanOrEqualTo(1.6f));
        }

        [Test]
        public void GuidedShowsTargetBeforeSpawn()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Guided), 0.5f);
            var g = GameEngine.NewGame(p, 19);
            var ev = Run(g, p, 3);
            var target = ev.FindIndex(e => e.Type == GameEventType.Target);
            var spawn = ev.FindIndex(e => e.Type == GameEventType.Spawn);
            Assert.That(target, Is.GreaterThanOrEqualTo(0));
            Assert.That(target, Is.LessThan(spawn));
            Assert.AreEqual(ev[target].Value, ev[spawn].Egg.X, 1e-5);
        }

        [Test]
        public void StarsAreAlwaysThreeInCalm()
        {
            Assert.AreEqual(3, GameEngine.StarsFor(0, 10, true));
            Assert.AreEqual(3, GameEngine.StarsFor(8, 10, false));
            Assert.AreEqual(2, GameEngine.StarsFor(5, 10, false));
            Assert.AreEqual(1, GameEngine.StarsFor(1, 10, false));
        }

        [Test]
        public void SeededGamesAreDeterministic()
        {
            var p = GameEngine.ParamsFrom(S(s => s.lanes = LaneMode.Free), 0.5f);
            var a = GameEngine.NewGame(p, 42);
            var b = GameEngine.NewGame(p, 42);
            Run(a, p, 20);
            Run(b, p, 20);
            Assert.AreEqual(a.Spawned, b.Spawned);
            Assert.AreEqual(a.Eggs.Select(e => e.X), b.Eggs.Select(e => e.X));
        }
        [Test]
        public void SlowTrackerCapsTheSpeed()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Classic), 0.5f);
            GameEngine.FitToTracker(p, 30);
            Assert.AreEqual(GameEngine.MaxRamp, p.MaxRamp);
            GameEngine.FitToTracker(p, 0);
            Assert.AreEqual(GameEngine.MaxRamp, p.MaxRamp, "unknown / touch keeps the normal cap");
            GameEngine.FitToTracker(p, 12);
            Assert.AreEqual(GameEngine.SlowTrackerMaxRamp, p.MaxRamp);
            var g = GameEngine.NewGame(p, 1);
            g.Spawned = 1000;
            Assert.AreEqual(GameEngine.SlowTrackerMaxRamp, GameEngine.Ramp(g, p), 1e-5);
        }

        [Test]
        public void FastEggsAreALittleMoreForgiving()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Classic), 0.5f);
            var g = GameEngine.NewGame(p, 1);
            var reachSlow = p.BasketW / 2 + p.EggW * 0.25f;
            var egg = new Egg { X = 0.5f + reachSlow + p.EggW * 0.1f };
            g.BasketX = 0.5f;
            g.Spawned = 1;
            Assert.That(GameEngine.IsUnderBasket(egg, g, p), Is.False);
            g.Spawned = 30; // ramp at the cap
            Assert.That(GameEngine.IsUnderBasket(egg, g, p));
        }

        [Test]
        public void SpeedKeepsRisingAfterTheQuickStart()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Classic), 0.5f);
            var g = GameEngine.NewGame(p, 3);
            var last = 0f;
            for (var n = 1; n <= 55; n++)
            {
                g.Spawned = n;
                var r = GameEngine.Ramp(g, p);
                Assert.That(r, Is.GreaterThan(last), $"egg {n} should be faster than egg {n - 1}");
                last = r;
            }
            g.Spawned = 20;
            Assert.AreEqual(2.0f + 0.04f * 9, GameEngine.Ramp(g, p), 1e-4);
            g.Spawned = 500;
            Assert.AreEqual(GameEngine.MaxRamp, GameEngine.Ramp(g, p), 1e-5);
        }

        [Test]
        public void ClassicEggsSpeedUpEggByEgg()
        {
            var p = GameEngine.ParamsFrom(S(s => s.mode = GameMode.Classic), 0.5f);
            var g = GameEngine.NewGame(p, 3);
            Assert.AreEqual(1f, GameEngine.Ramp(g, p), 1e-5);
            g.Spawned = 10;
            Assert.AreEqual(1.9f, GameEngine.Ramp(g, p), 1e-4);
        }

        [Test]
        public void ClassicGoesOnUntilTheHeartsRunOut()
        {
            var s = new Settings { sessionLength = 20, lives = false, speed = Speed.Slow };
            s.Normalize();
            var p = GameEngine.ParamsFrom(s, 0.5f);
            Assert.AreEqual(int.MaxValue, p.Total);
            Assert.AreEqual(3, p.Lives);
            var g = GameEngine.NewGame(p, 5);
            g.Spawned = 1000;
            Assert.AreEqual(GameEngine.MaxRamp, GameEngine.Ramp(g, p), 1e-5);
            // Nobody moves the basket: eggs only miss, so the game ends on the third lost heart.
            var ev = new List<GameEvent>();
            var game = GameEngine.NewGame(p, 5);
            game.BasketX = -5;
            for (var t = 0f; t < 120 && !game.Finished; t += 1f / 60) ev.AddRange(GameEngine.Step(game, p, 1f / 60));
            Assert.That(game.Finished);
            Assert.AreEqual(0, game.LivesLeft);
        }
    }
}
