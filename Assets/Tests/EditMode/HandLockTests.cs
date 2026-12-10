using System.Collections.Generic;
using EggBasket.Core;
using NUnit.Framework;

namespace EggBasket.Tests
{
    public class HandLockTests
    {
        static HandCandidate H(string label, float x, float y, float size = 0.12f) =>
            new HandCandidate { Label = label, X = x, Y = y, Size = size };

        [Test]
        public void LocksOntoTheFirstHandAndIgnoresAnotherOne()
        {
            var l = new HandLock();
            Assert.AreEqual(0, l.Pick(new List<HandCandidate> { H("Right", 0.3f, 0.5f) }, 0));
            Assert.That(l.Locked);
            // A second hand appears on the other side: we keep following the first one, whatever order MediaPipe uses.
            Assert.AreEqual(1, l.Pick(new List<HandCandidate> { H("Left", 0.8f, 0.5f), H("Right", 0.32f, 0.5f) }, 0.033));
            Assert.AreEqual(0, l.Pick(new List<HandCandidate> { H("Right", 0.36f, 0.48f), H("Left", 0.75f, 0.5f) }, 0.066));
        }

        [Test]
        public void OnlyTheOtherHandVisibleIsIgnored()
        {
            var l = new HandLock();
            l.Pick(new List<HandCandidate> { H("Right", 0.3f, 0.5f) }, 0);
            Assert.AreEqual(-1, l.Pick(new List<HandCandidate> { H("Left", 0.85f, 0.5f) }, 0.033));
            Assert.AreEqual(-1, l.Pick(new List<HandCandidate> { H("Left", 0.85f, 0.5f) }, 2.0), "a different hand doesn't take over");
        }

        [Test]
        public void FollowsAFastMoveOfTheSameHand()
        {
            var l = new HandLock();
            l.Pick(new List<HandCandidate> { H("Right", 0.2f, 0.5f) }, 0);
            var x = 0.2f;
            for (var t = 1; t <= 10; t++)
            {
                x += 0.06f; // about 1.8 screen widths per second
                Assert.AreEqual(0, l.Pick(new List<HandCandidate> { H("Right", x, 0.5f) }, t / 30.0));
            }
        }

        [Test]
        public void SameHandComingBackIsFollowedAgain()
        {
            var l = new HandLock();
            l.Pick(new List<HandCandidate> { H("Right", 0.3f, 0.5f) }, 0);
            // Gone for a second, comes back somewhere else; a smaller far-away left hand is also there.
            var pick = l.Pick(new List<HandCandidate> { H("Left", 0.4f, 0.5f, 0.05f), H("Right", 0.7f, 0.4f) }, 1.0);
            Assert.AreEqual(1, pick);
        }

        [Test]
        public void FirstLockPrefersTheClosestHand()
        {
            var l = new HandLock();
            Assert.AreEqual(1, l.Pick(new List<HandCandidate> { H("Left", 0.2f, 0.5f, 0.05f), H("Right", 0.6f, 0.5f, 0.14f) }, 0));
        }

        [Test]
        public void ResetLetsANewGameLockAnotherHand()
        {
            var l = new HandLock();
            l.Pick(new List<HandCandidate> { H("Right", 0.3f, 0.5f) }, 0);
            l.Reset();
            Assert.That(l.Locked, Is.False);
            Assert.AreEqual(0, l.Pick(new List<HandCandidate> { H("Left", 0.9f, 0.5f, 0.06f) }, 5));
        }
    }
}
