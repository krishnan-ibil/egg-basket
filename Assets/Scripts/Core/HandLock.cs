using System;
using System.Collections.Generic;

namespace EggBasket.Core
{
    /// <summary>One hand the camera found this frame (image coordinates 0..1, any orientation, as long as it's consistent).</summary>
    public struct HandCandidate
    {
        /// <summary>"Left", "Right" or "" when unknown.</summary>
        public string Label;
        /// <summary>Centre of the hand (wrist + middle knuckle).</summary>
        public float X, Y;
        /// <summary>Apparent hand size (wrist to middle knuckle): bigger = closer to the camera.</summary>
        public float Size;
    }

    /// <summary>
    /// Follows the first hand seen in a game and ignores any other hand (a sibling, a parent pointing) until the game
    /// is over. The locked hand is recognised by where it was a moment ago, and after it has been away, by being the
    /// same hand (left/right) at a similar size.
    /// </summary>
    public sealed class HandLock
    {
        public bool Locked { get; private set; }
        string _label = "";
        float _x, _y, _size;
        double _lastSeen;

        /// <summary>Hand within this distance per second of the last position counts as the same hand moving.</summary>
        const float MoveRadius = 0.18f;
        const float SpeedPerSec = 2.5f;

        public void Reset()
        {
            Locked = false;
            _label = "";
            _size = 0;
        }

        /// <summary>Index of the hand to follow among <paramref name="hands"/>, or -1 to ignore them all this frame.</summary>
        public int Pick(IReadOnlyList<HandCandidate> hands, double nowSec)
        {
            if (hands == null || hands.Count == 0) return -1;
            int pick;
            if (!Locked)
            {
                // First hand of the game: the one closest to the camera (biggest), i.e. the player in front.
                pick = 0;
                for (var i = 1; i < hands.Count; i++) if (hands[i].Size > hands[pick].Size) pick = i;
                Locked = true;
                _label = hands[pick].Label ?? "";
            }
            else
            {
                var gap = Math.Max(0, nowSec - _lastSeen);
                // How far the hand can have moved since we last saw it (a short dropout of a few frames is allowed for).
                var reach = MoveRadius + SpeedPerSec * (float)Math.Min(gap, 0.1);
                pick = -1;
                var best = float.MaxValue;
                // 1) The same hand moving: close to where it just was. Left/right may be misread for a frame, so a
                //    different label is only accepted right next to the last position.
                for (var i = 0; i < hands.Count; i++)
                {
                    var h = hands[i];
                    var d = Dist(h);
                    var labelClash = _label != "" && h.Label != "" && h.Label != _label;
                    if (d > reach || (labelClash && d > 0.1f) || !SimilarSize(h.Size)) continue;
                    if (d < best) { best = d; pick = i; }
                }
                // 2) It came back after being away: same left/right hand at a similar size, nearest to where it left.
                if (pick < 0 && gap > 0.3)
                {
                    for (var i = 0; i < hands.Count; i++)
                    {
                        var h = hands[i];
                        if (_label != "" && h.Label != "" && h.Label != _label) continue;
                        if (!SimilarSize(h.Size)) continue;
                        var d = Dist(h);
                        if (d < best) { best = d; pick = i; }
                    }
                }
                if (pick < 0) return -1;
            }
            var c = hands[pick];
            _x = c.X;
            _y = c.Y;
            // Size drifts slowly as the player leans in or out.
            _size = _size <= 0 ? c.Size : _size * 0.8f + c.Size * 0.2f;
            if (_label == "" && !string.IsNullOrEmpty(c.Label)) _label = c.Label;
            _lastSeen = nowSec;
            return pick;
        }

        float Dist(HandCandidate h)
        {
            var dx = h.X - _x;
            var dy = h.Y - _y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        bool SimilarSize(float size)
        {
            if (_size <= 0 || size <= 0) return true;
            var r = size / _size;
            return r > 0.55f && r < 1.8f;
        }
    }
}
