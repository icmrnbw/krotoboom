using System;
using Krotoboom.Game;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>How coarse the picture gets on phones of different strength.</summary>
    public class PaceTests
    {
        /// <summary>A phone: the milliseconds its graphics need for a full picture and for everything else at a given moment, and the work of the game itself.</summary>
        static (float scale, float fps, float full) Play(float seconds, Func<float, (float full, float fixedCost, float own)> phone, bool pacing = true, int cap = 60)
        {
            float scale = 1, t = 0, at = 0, fluentFrom = seconds * .5f; int n = 0;
            var pace = new Pace(s => scale = s); float full = 0;
            while (t < seconds)
            {
                var (dots, rest, own) = phone(t);
                float ms = Math.Max(dots * scale * scale + rest, own + 3), least = 1000f / cap;
                ms = pacing ? (float)Math.Ceiling(Math.Max(ms, least) / (1000 / 60f) - .001) * (1000 / 60f) : Math.Max(ms, least);
                t += ms / 1000; if (scale == 1) full += ms / 1000;
                if (t > fluentFrom) { n++; at += ms / 1000; }
                pace.Tick(ms / 1000, own / 1000);
            }
            return (scale, n / at, full / seconds);
        }

        [Test]
        public void AStrongPhoneKeepsTheFullPicture()
        {
            var r = Play(600, t => (8, 2, 5));
            Assert.That(r.full, Is.EqualTo(1).Within(.001f)); Assert.That(r.fps, Is.GreaterThan(59));
        }

        [TestCase(19.5f, .85f), TestCase(26f, .72f), TestCase(38f, .6f)]
        public void AWeakPhoneStaysFluent(float dots, float scale)
        {
            foreach (bool pacing in new[] { true, false })
            {
                var r = Play(900, t => (dots, 2, 6), pacing);
                Assert.That(r.scale, Is.EqualTo(scale)); Assert.That(r.fps, Is.GreaterThan(57), "a look at the finer picture now and then costs little");
            }
        }

        [Test]
        public void AVeryWeakPhoneGetsWhatHelps()
        {
            var r = Play(900, t => (120, 2, 8)); Assert.That(r.scale, Is.EqualTo(.6f)); Assert.That(r.fps, Is.GreaterThan(19));
            r = Play(900, t => (33, 20, 8)); Assert.That(r.scale, Is.EqualTo(.6f));                        // 53 ms: from 15 to 30 frames at the last step
        }

        [Test]
        public void NothingIsLostWhereItCannotHelp()
        {
            var r = Play(1200, t => (5, 2, 5), cap: 30);                                                     // the phone saves its battery
            Assert.That(r.scale, Is.EqualTo(1)); Assert.That(r.full, Is.GreaterThan(.9f));
            r = Play(600, t => (6, 2, 28)); Assert.That(r.full, Is.EqualTo(1).Within(.001f));               // the houses fall and fall
        }

        [Test]
        public void ABusyStartIsForgotten()
        {
            var r = Play(400, t => (8, t < 20 ? 24 : 2, 5));
            Assert.That(r.scale, Is.EqualTo(1)); Assert.That(r.full, Is.GreaterThan(.6f)); Assert.That(r.fps, Is.GreaterThan(59));
        }

        [Test]
        public void HeatMakesItCoarserLater()
        {
            var r = Play(1200, t => (t < 400 ? 10 : 19, 2, 6)); Assert.That(r.scale, Is.EqualTo(.85f)); Assert.That(r.fps, Is.GreaterThan(57));
        }
    }
}
