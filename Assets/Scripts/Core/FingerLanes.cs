using System;

namespace EggBasket.Core
{
    /// <summary>Which fingers are held up (bit flags, from the hand tracker).</summary>
    [Flags]
    public enum Fingers { None = 0, Thumb = 1, Index = 2, Middle = 4, Ring = 8, Pinky = 16 }

    /// <summary>
    /// "Show me the number" control: the number of fingers held up picks the lane (1-based).
    /// 1-3 fingers = lanes 1-3 (the thumb is ignored here, it is the hardest finger to read),
    /// 4 fingers = lane 4, open hand (4 fingers + thumb) = lane 5, thumbs up (thumb only) = lane 6, fist = no change.
    /// </summary>
    public static class FingerLanes
    {
        public const int LaneCount = 6;

        public static int LaneFor(Fingers f)
        {
            var n = 0;
            if ((f & Fingers.Index) != 0) n++;
            if ((f & Fingers.Middle) != 0) n++;
            if ((f & Fingers.Ring) != 0) n++;
            if ((f & Fingers.Pinky) != 0) n++;
            var thumb = (f & Fingers.Thumb) != 0;
            if (n == 0) return thumb ? 6 : 0;
            if (n == 4) return thumb ? 5 : 4;
            return n;
        }

        /// <summary>Short words for the lane label / hint.</summary>
        public static string HowTo(int lane) => lane == 6 ? "thumb" : lane == 5 ? "hand" : lane == 1 ? "1 finger" : $"{lane} fingers";
    }

    /// <summary>
    /// Changing from 2 to 4 fingers briefly passes through 3, so a new lane only counts once the same count is seen
    /// on <see cref="Need"/> camera samples in a row (2 samples is about 65 ms at 30 fps).
    /// </summary>
    public sealed class LaneStabilizer
    {
        public int Need = 2;
        public int Lane { get; private set; }
        int _candidate;
        int _seen;

        public void Reset()
        {
            Lane = 0;
            _candidate = 0;
            _seen = 0;
        }

        /// <summary>Feed one camera sample's lane (0 = none/fist: keep the current lane). Returns the steady lane.</summary>
        public int Push(int lane)
        {
            if (lane <= 0) { _candidate = 0; _seen = 0; return Lane; }
            if (lane == Lane) { _candidate = 0; _seen = 0; return Lane; }
            if (lane == _candidate) _seen++;
            else { _candidate = lane; _seen = 1; }
            if (_seen >= Need) { Lane = lane; _candidate = 0; _seen = 0; }
            return Lane;
        }
    }
}
