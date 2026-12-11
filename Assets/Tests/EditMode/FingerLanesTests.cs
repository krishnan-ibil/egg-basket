using EggBasket.Core;
using NUnit.Framework;

namespace EggBasket.Tests
{
    public class FingerLanesTests
    {
        const Fingers I = Fingers.Index, M = Fingers.Middle, R = Fingers.Ring, P = Fingers.Pinky, T = Fingers.Thumb;

        [Test]
        public void FingerCountPicksTheLane()
        {
            Assert.AreEqual(1, FingerLanes.LaneFor(I));
            Assert.AreEqual(2, FingerLanes.LaneFor(I | M));
            Assert.AreEqual(3, FingerLanes.LaneFor(I | M | R));
            Assert.AreEqual(4, FingerLanes.LaneFor(I | M | R | P));
            Assert.AreEqual(5, FingerLanes.LaneFor(I | M | R | P | T), "open hand");
            Assert.AreEqual(6, FingerLanes.LaneFor(T), "thumbs up");
            Assert.AreEqual(0, FingerLanes.LaneFor(Fingers.None), "fist keeps the lane");
        }

        [Test]
        public void ThumbStickingOutDoesNotChangeOneToThree()
        {
            Assert.AreEqual(1, FingerLanes.LaneFor(I | T));
            Assert.AreEqual(2, FingerLanes.LaneFor(I | M | T));
            Assert.AreEqual(3, FingerLanes.LaneFor(I | M | R | T));
        }

        [Test]
        public void StabilizerIgnoresAOneFrameInBetweenCount()
        {
            var s = new LaneStabilizer();
            s.Push(2); s.Push(2);
            Assert.AreEqual(2, s.Lane);
            // 2 -> 4 passes through 3 for a single frame: the basket must not stop in lane 3.
            Assert.AreEqual(2, s.Push(3));
            Assert.AreEqual(2, s.Push(4));
            Assert.AreEqual(4, s.Push(4));
        }

        [Test]
        public void FistKeepsTheLane()
        {
            var s = new LaneStabilizer();
            s.Push(5); s.Push(5);
            Assert.AreEqual(5, s.Push(0));
            Assert.AreEqual(5, s.Push(0));
        }

        [Test]
        public void SnappingToSixLanes()
        {
            Assert.AreEqual(0, Tracking.ToLane(0.05f, -1, 6));
            Assert.AreEqual(5, Tracking.ToLane(0.99f, -1, 6));
            Assert.AreEqual(2, Tracking.ToLane(0.45f, -1, 6));
            // Just past the border between lane 2 and 3 (x = 0.5): stay in lane 2 until clearly over.
            Assert.AreEqual(2, Tracking.ToLane(0.51f, 2, 6));
            Assert.AreEqual(3, Tracking.ToLane(0.56f, 2, 6));
        }
    }
}
