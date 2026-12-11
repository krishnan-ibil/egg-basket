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

        /// <summary>
        /// Speed of the tracked point (units per second), for predicting where it is now. Measured from the raw samples
        /// (the filter's own derivative over-reads during a move because it includes the filter's lag).
        /// </summary>
        public double Velocity => _vel;
        double _vel;
        double _rawPrev;
        const double VelocityCutoff = 2.0;
        /// <summary>Last filtered value (or the input if nothing has been filtered yet).</summary>
        public double Value => _x ?? 0;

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
            _vel = 0;
        }

        public double Filter(double value, double tMs)
        {
            if (_x == null)
            {
                _x = value;
                _tPrev = tMs;
                _rawPrev = value;
                _vel = 0;
                return value;
            }
            var dt = Math.Max(1e-3, (tMs - _tPrev) / 1000);
            _tPrev = tMs;
            _vel += Alpha(VelocityCutoff, dt) * ((value - _rawPrev) / dt - _vel);
            _rawPrev = value;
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

        /// <summary>
        /// Lead a moving point by its velocity to make up for camera + detection delay: where the finger is NOW,
        /// not where it was when the frame was taken. The lead is capped at <paramref name="maxLead"/> and fades to
        /// nothing when the point is nearly still, so a resting finger never drifts.
        /// </summary>
        public static float Predict(float x, float velocity, float aheadSec, float maxLead)
        {
            const float still = 0.05f, moving = 0.3f; // units per second
            var speed = Math.Abs(velocity);
            if (speed <= still || aheadSec <= 0) return x;
            var fade = Math.Min(1f, (speed - still) / (moving - still));
            var lead = velocity * aheadSec * fade;
            if (lead > maxLead) lead = maxLead;
            if (lead < -maxLead) lead = -maxLead;
            return x + lead;
        }

        /// <summary>
        /// Snap a 0..1 position to one of <paramref name="count"/> lanes. The basket only leaves its lane once the point
        /// is 20 % of a lane past the border, so a finger resting on a border doesn't make it flicker.
        /// </summary>
        public static int ToLane(float x, int current, int count)
        {
            var lane = Math.Max(0, Math.Min(count - 1, (int)(x * count)));
            if (current >= 0 && current < count && lane != current)
            {
                var w = 1f / count;
                if (x >= current * w - 0.2f * w && x <= (current + 1) * w + 0.2f * w) return current;
            }
            return lane;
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
