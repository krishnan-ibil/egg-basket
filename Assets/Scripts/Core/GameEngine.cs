using System;
using System.Collections.Generic;

namespace EggBasket.Core
{
    /// <summary>All positions are normalized: x 0..1 across the play area, y 0 (top) .. 1 (bottom).</summary>
    public sealed class Egg
    {
        public int Id;
        public float X;
        public float Y;
        /// <summary>Lane 0..LaneCount-1, or -1 in free mode.</summary>
        public int Lane = -1;
        /// <summary>Which of the three hens laid it (-1 when the hens don't walk).</summary>
        public int Hen = -1;
        public EggColor Color;
        public EggKind Kind;
        public float Waited;
        public bool Hinted;
        public bool Assisted;
    }

    public sealed class GameParams
    {
        public float Speed;
        public float EggW;
        public float BasketW;
        public float CatchY = 0.8f;
        public int EggsAtOnce;
        /// <summary>Eggs per game; int.MaxValue = endless (free play, and classic with hearts: play until the hearts run out).</summary>
        public int Total;
        public int SpawnLimit;
        public bool Calm;
        public GameMode Mode;
        public bool Lanes;
        /// <summary>Number of lanes the eggs fall in (3, or 6 in classic where the three hens walk to them).</summary>
        public int LaneCount = 3;
        /// <summary>Hen walking speed along the rafter (play-area widths per second, before the ramp).</summary>
        public float HenSpeed = 0.5f;
        public bool HensWalk => LaneCount > 3;
        public float SpawnGap;
        public EggColor TargetColor;
        public int Assist;
        public bool Adaptive;
        public bool BonusEggs;
        public float TimeLimitSec;
        /// <summary>Classic: each new egg falls a bit faster (and comes a bit sooner) than the last.</summary>
        public float RampPerEgg;
        /// <summary>Hearts for classic mode; 0 = off (default, kid-safe).</summary>
        public int Lives;
        /// <summary>Most the speed-up can reach this game (lower when the camera tracking is slow on this phone).</summary>
        public float MaxRamp = GameEngine.MaxRamp;
    }

    public enum GameEventType { Spawn, Catch, Miss, Hint, Target, LetGo, Avoid, WrongColor, Assist, Adapt, LifeLost, Done }

    public readonly struct GameEvent
    {
        public readonly GameEventType Type;
        public readonly Egg Egg;
        public readonly int Points;
        public readonly float Value;

        public GameEvent(GameEventType type, Egg egg = null, int points = 0, float value = 0)
        {
            Type = type;
            Egg = egg;
            Points = points;
            Value = value;
        }

        public override string ToString() => $"{Type}{(Egg != null ? $"#{Egg.Id}" : "")}";
    }

    public sealed class GameState
    {
        public readonly List<Egg> Eggs = new List<Egg>();
        public float BasketX = 0.5f;
        /// <summary>Height of the basket rim (0 top .. 1 bottom). The basket can move up; eggs are caught at its rim.</summary>
        public float BasketY = 0.8f;
        /// <summary>Where the three hens stand on the rafter (x, 0..1).</summary>
        public readonly float[] HenX = { 1f / 6f, 0.5f, 5f / 6f };
        /// <summary>Hen currently walking to the next egg's lane (-1 = none).</summary>
        public int WalkingHen = -1;
        /// <summary>Lane of the next egg, chosen early so its hen can walk there (-1 = not chosen yet).</summary>
        public int NextLane = -1;
        public int Spawned;
        public int Caught;
        public int Missed;
        public int Points;
        /// <summary>Catches in a row (shown as the x2/x3 badge only when grown-ups enable score details).</summary>
        public int Streak;
        public int LivesLeft;
        public float SinceSpawn;
        public int NextId = 1;
        public int LastLane = -1;
        public int StreakLane;
        public uint? RngState;
        public float SpeedFactor = 1;
        public readonly List<bool> Outcomes = new List<bool>();
        public int OutcomeCount;
        public int AdaptationCount;
        public float ElapsedSec;
        /// <summary>Guided mode: where the next egg will land (shown before it spawns).</summary>
        public float? GuidedTargetX;
        public bool Finished;
        public readonly Random SystemRandom = new Random();
    }

    /// <summary>Pure game simulation, ported from D:\eb\src\game\engine.ts. No Unity types so it can be unit-tested.</summary>
    public static class GameEngine
    {
        public static readonly EggColor[] EggColors = { EggColor.Blue, EggColor.Red, EggColor.Yellow, EggColor.Green };
        public const int NormalPoints = 10;
        public const int GoldenPoints = 50;

        static float SpeedOf(Speed s) => s == Speed.Fast ? 0.27f : s == Speed.Medium ? 0.18f : 0.11f;
        static float EggOf(EggSize s) => s == EggSize.Giant ? 0.22f : s == EggSize.Big ? 0.14f : 0.09f;
        static float BasketOf(BasketSize s) => s == BasketSize.ExtraWide ? 0.4f : s == BasketSize.Wide ? 0.3f : 0.22f;

        public static GameParams ParamsFrom(Settings s, float aspect)
        {
            var classic = s.mode == GameMode.Classic;
            // Classic: eggs always fall in lanes (6 of them, the three hens walk between them).
            var lanes = classic || s.lanes == LaneMode.Three || s.control == ControlMode.Voice;
            var sizeScale = aspect > 1 ? Math.Min(1f, 1.4f / aspect) : 1f;
            var basketW = BasketOf(s.basketSize) * sizeScale;
            if (lanes && !classic) basketW = Math.Max(basketW, 0.24f);
            // Classic with hearts has no egg limit: eggs keep coming (faster) until all hearts are gone.
            var endless = s.mode == GameMode.Free || (s.mode == GameMode.Classic && s.lives);
            return new GameParams
            {
                Speed = SpeedOf(s.speed),
                EggW = EggOf(s.eggSize) * sizeScale,
                BasketW = basketW,
                CatchY = 0.8f,
                EggsAtOnce = lanes ? 1 : s.eggsAtOnce,
                Total = endless ? int.MaxValue : s.mode == GameMode.Counting ? s.countingGoal : s.sessionLength,
                SpawnLimit = endless ? int.MaxValue : s.mode == GameMode.Counting ? s.countingGoal * 3 : s.sessionLength,
                Calm = s.mode == GameMode.Calm || s.mode == GameMode.Guided,
                Mode = s.mode,
                Lanes = lanes,
                LaneCount = lanes && classic ? 6 : 3,
                SpawnGap = s.speed == Speed.Fast ? 0.9f : s.speed == Speed.Medium ? 1.3f : 1.8f,
                TargetColor = s.targetColor,
                Assist = s.assist,
                Adaptive = s.adaptiveDifficulty,
                BonusEggs = s.bonusEggs,
                TimeLimitSec = endless ? 0 : s.sessionMinutes * 60,
                Lives = s.lives && s.mode == GameMode.Classic ? 3 : 0,
                RampPerEgg = s.mode == GameMode.Classic ? 0.1f : 0,
            };
        }

        /// <summary>Most the speed-up can reach (around egg 60), so a very long game stays catchable.</summary>
        public const float MaxRamp = 4.0f;
        /// <summary>Speed-up cap when hand tracking runs below <see cref="SlowTrackerFps"/> on this phone (and for finger counting).</summary>
        public const float SlowTrackerMaxRamp = 3.0f;
        /// <summary>After the first <see cref="FastRampEggs"/> eggs the speed keeps rising, but more gently.</summary>
        public const int FastRampEggs = 10;
        public const float SlowRampPerEgg = 0.04f;
        public const float SlowTrackerFps = 20f;

        /// <summary>Lower the speed cap if the camera tracking can't keep up (detections per second; 0 = unknown/touch).</summary>
        public static void FitToTracker(GameParams p, float detectFps)
        {
            if (detectFps > 0 && detectFps < SlowTrackerFps) p.MaxRamp = Math.Min(p.MaxRamp, SlowTrackerMaxRamp);
        }

        /// <summary>
        /// Speed-up for the current egg: 1.0 for the first egg, +RampPerEgg for each of the next ones (quick start),
        /// then +4 % per egg after egg 10 so every egg is still a little faster, up to the game's MaxRamp.
        /// </summary>
        public static float Ramp(GameState g, GameParams p)
        {
            if (p.RampPerEgg <= 0) return 1;
            var n = Math.Max(0, g.Spawned - 1);
            var quick = Math.Min(n, FastRampEggs);
            var gentle = Math.Max(0, n - FastRampEggs);
            return Math.Min(p.MaxRamp, 1 + p.RampPerEgg * quick + SlowRampPerEgg * gentle);
        }

        public static GameState NewGame(GameParams p, uint? seed = null)
        {
            return new GameState
            {
                SinceSpawn = p.Mode == GameMode.Guided ? 0 : 99,
                RngState = seed,
                LivesLeft = p.Lives,
                BasketY = p.CatchY,
            };
        }

        static float Random01(GameState g)
        {
            if (g.RngState == null) return (float)g.SystemRandom.NextDouble();
            var x = g.RngState.Value;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            g.RngState = x;
            return (float)(x / 4294967296.0);
        }

        /// <summary>Centre of a lane (0..1) when there are <paramref name="count"/> lanes.</summary>
        public static float LaneCenter(int lane, int count) => (lane + 0.5f) / count;

        /// <summary>The hen that looks after a lane: each of the three hens has its own few lanes.</summary>
        public static int HenOf(int lane, int count) => Math.Max(0, Math.Min(2, lane * 3 / Math.Max(1, count)));

        static int ChooseLane(GameState g, GameParams p)
        {
            var n = p.LaneCount;
            var lane = (int)(Random01(g) * n) % n;
            if (lane == g.LastLane && g.StreakLane >= 2) lane = (lane + 1 + (int)(Random01(g) * (n - 1))) % n;
            g.StreakLane = lane == g.LastLane ? g.StreakLane + 1 : 1;
            g.LastLane = lane;
            return lane;
        }

        static (int lane, float x) LaneX(GameState g, GameParams p)
        {
            if (p.Lanes)
            {
                var lane = p.HensWalk && g.NextLane >= 0 ? g.NextLane : ChooseLane(g, p);
                return (lane, LaneCenter(lane, p.LaneCount));
            }
            var margin = p.EggW / 2 + 0.02f;
            float x;
            var tries = 0;
            bool crowded;
            do
            {
                x = margin + Random01(g) * (1 - 2 * margin);
                tries++;
                crowded = false;
                foreach (var e in g.Eggs)
                    if (Math.Abs(e.X - x) < p.EggW * 1.5f && e.Y < 0.4f) { crowded = true; break; }
            } while (tries < 8 && crowded);
            return (-1, x);
        }

        static Egg Spawn(GameState g, GameParams p)
        {
            (int lane, float x) pos;
            if (g.GuidedTargetX.HasValue)
            {
                var gx = g.GuidedTargetX.Value;
                pos = (p.Lanes ? NearestLane(gx, p.LaneCount) : -1, gx);
            }
            else pos = LaneX(g, p);
            g.GuidedTargetX = null;
            var color = EggColors[(int)(Random01(g) * EggColors.Length) % EggColors.Length];
            var kind = EggKind.Normal;
            if (p.BonusEggs && p.Mode == GameMode.Classic)
            {
                var roll = Random01(g);
                kind = roll < 0.12f ? EggKind.Golden : roll < 0.24f ? EggKind.Rotten : EggKind.Normal;
            }
            var egg = new Egg { Id = g.NextId++, X = pos.x, Y = -0.05f, Lane = pos.lane, Color = color, Kind = kind };
            if (p.HensWalk && pos.lane >= 0)
            {
                egg.Hen = HenOf(pos.lane, p.LaneCount);
                g.NextLane = -1;
            }
            g.Eggs.Add(egg);
            g.Spawned++;
            g.SinceSpawn = 0;
            return egg;
        }

        public static int NearestLane(float x, int count = 3)
        {
            return Math.Max(0, Math.Min(count - 1, (int)(x * count)));
        }

        /// <summary>Walk the hen for the next egg towards its lane. True once she is standing over it.</summary>
        static bool WalkHen(GameState g, GameParams p, float dt, float ramp)
        {
            g.WalkingHen = -1;
            if (!p.HensWalk) return true;
            if (g.NextLane < 0)
            {
                if (g.Spawned >= p.SpawnLimit) return false;
                g.NextLane = ChooseLane(g, p);
            }
            var h = HenOf(g.NextLane, p.LaneCount);
            var target = LaneCenter(g.NextLane, p.LaneCount);
            var d = target - g.HenX[h];
            var stepLen = p.HenSpeed * g.SpeedFactor * ramp * dt;
            if (Math.Abs(d) <= stepLen) { g.HenX[h] = target; return true; }
            g.HenX[h] += Math.Sign(d) * stepLen;
            g.WalkingHen = h;
            return false;
        }

        public static bool IsUnderBasket(Egg egg, GameState g, GameParams p)
        {
            // Fast eggs are a little more forgiving (the hand has less time to get there).
            var extra = 0.25f + 0.1f * (Ramp(g, p) - 1);
            return Math.Abs(egg.X - g.BasketX) <= p.BasketW / 2 + p.EggW * extra;
        }

        /// <summary>Streak multiplier: x1, x2 after 3 catches in a row, x3 after 6.</summary>
        public static int Multiplier(int streak) => Math.Min(3, 1 + streak / 3);

        static void RecordOutcome(GameState g, GameParams p, bool success, List<GameEvent> events)
        {
            g.Outcomes.Add(success);
            g.OutcomeCount++;
            if (g.Outcomes.Count > 8) g.Outcomes.RemoveAt(0);
            if (!p.Adaptive || p.Calm) return;
            if (g.OutcomeCount % 3 != 0 || g.Outcomes.Count < 3) return;
            var good = 0;
            foreach (var o in g.Outcomes) if (o) good++;
            var rate = (float)good / g.Outcomes.Count;
            if (rate > 0.85f) g.SpeedFactor = Math.Min(1.6f, g.SpeedFactor * 1.08f);
            else if (rate < 0.7f) g.SpeedFactor = Math.Max(0.5f, g.SpeedFactor * 0.9f);
            else return;
            g.AdaptationCount++;
            events.Add(new GameEvent(GameEventType.Adapt, value: p.Speed * g.SpeedFactor));
        }

        /// <summary>Advance the game by dt seconds. Mutates <paramref name="g"/> and returns what happened this tick.</summary>
        public static List<GameEvent> Step(GameState g, GameParams p, float dt, bool allowSpawn = true)
        {
            var events = new List<GameEvent>();
            if (g.Finished) return events;
            g.ElapsedSec += dt;
            if (p.TimeLimitSec > 0 && g.ElapsedSec >= p.TimeLimitSec) return Finish(g, events);
            g.SinceSpawn += dt;
            var ramp = Ramp(g, p);
            var spawnGap = p.SpawnGap / (g.SpeedFactor * ramp);

            if (p.Mode == GameMode.Guided && !g.GuidedTargetX.HasValue && g.Spawned < p.SpawnLimit &&
                g.SinceSpawn + 1e-6f >= Math.Max(0, spawnGap - 1.5f))
            {
                g.GuidedTargetX = LaneX(g, p).x;
                events.Add(new GameEvent(GameEventType.Target, value: g.GuidedTargetX.Value));
            }

            var henReady = WalkHen(g, p, dt, ramp);
            if (allowSpawn && henReady && g.Spawned < p.SpawnLimit && g.Eggs.Count < p.EggsAtOnce && g.SinceSpawn >= spawnGap)
                events.Add(new GameEvent(GameEventType.Spawn, Spawn(g, p)));

            var remaining = new List<Egg>();
            foreach (var egg in g.Eggs)
            {
                var prevY = egg.Y;
                var rim = p.Calm ? p.CatchY : g.BasketY;
                var assistRange = 0.25f * p.Assist / 3f;
                var edgeDistance = Math.Max(0, Math.Abs(egg.X - g.BasketX) - p.BasketW / 2);
                if (p.Assist > 0 && egg.Y > rim - 0.25f && egg.Y < rim && edgeDistance <= assistRange)
                {
                    if (!egg.Assisted)
                    {
                        egg.Assisted = true;
                        events.Add(new GameEvent(GameEventType.Assist, egg));
                    }
                    egg.X += (g.BasketX - egg.X) * (0.15f + p.Assist * 0.11f) * dt;
                }

                if (p.Calm && egg.Y >= p.CatchY)
                {
                    egg.Y = p.CatchY;
                    egg.Waited += dt;
                }
                else
                {
                    egg.Y = Math.Min(p.Calm ? p.CatchY : 1.2f, egg.Y + p.Speed * g.SpeedFactor * ramp * dt);
                }

                // Caught when the egg reaches the rim, wherever the basket is (it can be raised). An egg already well
                // below the rim isn't scooped up by lifting the basket past it.
                var window = Math.Max(0.06f, egg.Y - prevY + 0.001f);
                var atRim = egg.Y >= rim && egg.Y < rim + window;
                if (atRim && IsUnderBasket(egg, g, p))
                {
                    if (p.BonusEggs && p.Mode == GameMode.Classic && egg.Kind == EggKind.Rotten)
                    {
                        events.Add(new GameEvent(GameEventType.Avoid, egg));
                    }
                    else if (p.Mode == GameMode.Colour && egg.Color != p.TargetColor)
                    {
                        events.Add(new GameEvent(GameEventType.WrongColor, egg));
                    }
                    else
                    {
                        g.Streak++;
                        var points = (egg.Kind == EggKind.Golden ? GoldenPoints : NormalPoints) * Multiplier(g.Streak - 1);
                        g.Caught++;
                        g.Points += points;
                        events.Add(new GameEvent(GameEventType.Catch, egg, points));
                        RecordOutcome(g, p, true, events);
                    }
                    continue;
                }
                if (p.Calm && egg.Waited > 4 && !egg.Hinted)
                {
                    egg.Hinted = true;
                    events.Add(new GameEvent(GameEventType.Hint, egg));
                }
                if (p.Calm && egg.Waited > 9)
                {
                    egg.Hinted = false;
                    egg.Waited = 4;
                }
                if (!p.Calm && egg.Y >= 1.1f)
                {
                    if (p.Mode == GameMode.Colour && egg.Color != p.TargetColor)
                    {
                        events.Add(new GameEvent(GameEventType.LetGo, egg));
                    }
                    else if (p.BonusEggs && p.Mode == GameMode.Classic && egg.Kind == EggKind.Rotten)
                    {
                        events.Add(new GameEvent(GameEventType.Avoid, egg));
                    }
                    else
                    {
                        g.Missed++;
                        g.Streak = 0;
                        events.Add(new GameEvent(GameEventType.Miss, egg));
                        RecordOutcome(g, p, false, events);
                        if (p.Lives > 0)
                        {
                            g.LivesLeft = Math.Max(0, g.LivesLeft - 1);
                            events.Add(new GameEvent(GameEventType.LifeLost, egg, value: g.LivesLeft));
                        }
                    }
                    continue;
                }
                remaining.Add(egg);
            }
            g.Eggs.Clear();
            g.Eggs.AddRange(remaining);

            var targetReached = p.Mode == GameMode.Counting && g.Caught >= p.Total;
            var exhausted = p.Mode != GameMode.Free && g.Spawned >= p.SpawnLimit && g.Eggs.Count == 0;
            var outOfLives = p.Lives > 0 && g.LivesLeft == 0;
            if (targetReached || exhausted || outOfLives) Finish(g, events);
            return events;
        }

        static List<GameEvent> Finish(GameState g, List<GameEvent> events)
        {
            g.Finished = true;
            events.Add(new GameEvent(GameEventType.Done));
            return events;
        }

        public static int StarsFor(int caught, int total, bool calm)
        {
            if (calm) return 3;
            if (total == int.MaxValue || total <= 0) return caught >= 20 ? 3 : caught >= 10 ? 2 : 1; // endless: by eggs caught
            var r = (float)caught / total;
            return r >= 0.8f ? 3 : r >= 0.5f ? 2 : 1;
        }

        public static string LaneName(int lane) => lane == 0 ? "left" : lane == 1 ? "middle" : "right";

        public static string SideName(float x) => x < 1f / 3f ? "left" : x > 2f / 3f ? "right" : "middle";
    }
}
