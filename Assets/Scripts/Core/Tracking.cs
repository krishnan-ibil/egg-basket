using System;

namespace EggBasket.Core
{
    /// <summary>
    /// One-Euro filter: smooths jitter (tremor) when the hand is slow but stays responsive when it moves fast.
    /// https://gery.casiez.net/1euro/ — ported from D:\eb\src\game\tracking.ts.
    /// </summary>
    public sealed class OneEuro
    {
        public double MinCutoff;
        public double Beta;
        public double DCutoff;
        double? _x;
        double _dx;
        double _tPrev;

        public OneEuro(double minCutoff, double beta, double dCutoff = 1)
        {
            MinCutoff = minCutoff;
            Beta = beta;
            DCutoff = dCutoff;
        }

        static double Alpha(double cutoff, double dt)
        {
            var tau = 1 / (2 * Math.PI * cutoff);
            return 1 / (1 + tau / dt);
        }

        public void Reset()
        {
            _x = null;
            _dx = 0;
        }

        public double Filter(double value, double tMs)
        {
            if (_x == null)
            {
                _x = value;
                _tPrev = tMs;
                return value;
            }
            var dt = Math.Max(1e-3, (tMs - _tPrev) / 1000);
            _tPrev = tMs;
            var rawDx = (value - _x.Value) / dt;
            _dx += Alpha(DCutoff, dt) * (rawDx - _dx);
            var cutoff = MinCutoff + Beta * Math.Abs(_dx);
            _x += Alpha(cutoff, dt) * (value - _x.Value);
            return _x.Value;
        }
    }

    public static class Tracking
    {
        // Positions are 0..1 of the screen, so a quick hand move is ~2-4 units/s. Beta has to be large for the
        // cutoff to open up during a move (low lag), while minCutoff keeps a resting finger steady.
        static readonly (double minCutoff, double beta)[] Smoothing =
        {
            (30, 0),
            (3.0, 6.0),
            (1.6, 3.0),
            (0.8, 1.2),
        };

        /// <summary>
        /// Filter for a smoothing level 0..3. The fingertip jitters more than the palm, so finger tracking
        /// gets a slightly lower cutoff (stronger smoothing) at the same level.
        /// </summary>
        public static OneEuro MakeFilter(int level, TrackPoint point = TrackPoint.Palm)
        {
            var (minCutoff, beta) = Smoothing[Math.Max(0, Math.Min(3, level))];
            if (point == TrackPoint.Finger && level > 0) minCutoff *= 0.85;
            return new OneEuro(minCutoff, beta);
        }

        public const float DefaultMinX = 0.2f;
        public const float DefaultMaxX = 0.8f;

        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;

        /// <summary>Stretch the child's comfortable reach (even a few cm) to the full screen width.</summary>
        public static float MapToScreen(float x, float minX, float maxX)
        {
            var span = Math.Max(0.03f, maxX - minX);
            return Clamp01((x - minX) / span);
        }

        /// <summary>
        /// Ignore movements smaller than <paramref name="deadZone"/> (fraction of the width) so tiny tremors
        /// at the fingertip don't wiggle the basket. Returns the new held position.
        /// </summary>
        public static float DeadZone(float target, float held, float deadZone)
        {
            return Math.Abs(target - held) < deadZone ? held : target;
        }

        public static readonly float[] Lanes = { 1f / 6f, 1f / 2f, 5f / 6f };

        /// <summary>Snap a 0..1 position to a lane, with hysteresis so tremor near a border doesn't flicker.</summary>
        public static int ToLane(float x, int current)
        {
            const float margin = 0.05f;
            var lo = 1f / 3f + (current == 0 ? margin : current == 1 ? -margin : 0);
            var hi = 2f / 3f + (current == 2 ? -margin : current == 1 ? margin : 0);
            return x < lo ? 0 : x > hi ? 2 : 1;
        }

        /// <summary>Calibration range from sweep samples: 5th–95th percentile, pulled in to 88 % so both edges are comfy.</summary>
        public static (float minX, float maxX) CalibrationFromSamples(System.Collections.Generic.List<float> samples)
        {
            if (samples == null || samples.Count <= 10) return (DefaultMinX, DefaultMaxX);
            var s = new System.Collections.Generic.List<float>(samples);
            s.Sort();
            float P(double p) => s[Math.Min(s.Count - 1, Math.Max(0, (int)Math.Round((s.Count - 1) * p)))];
            var lo = P(0.05);
            var hi = P(0.95);
            var span = Math.Max(0.04f, hi - lo);
            var mid = (lo + hi) / 2;
            return (mid - span / 2 * 0.88f, mid + span / 2 * 0.88f);
        }
    }
}
