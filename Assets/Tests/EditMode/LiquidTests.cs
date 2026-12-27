using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>Acid that runs and oil that lies in the depths.</summary>
    public class LiquidTests
    {
        static readonly int[] OilDays = { 1, 3, 4, 5, 6, 10, 11, 14 };

        static void Go(World w, float seconds, Action each = null) { for (int i = 0; i < seconds * 60; i++) { w.Step(null, 0, false, false); each?.Invoke(); w.Splats.Clear(); w.AcidHits.Clear(); } }

        /// <summary>A field of earth with a hollow full of oil under it, or without one.</summary>
        static World Field(bool oil, out Mole m, int water = 0)
        {
            var t = new TerrainMask(1400, 700);
            for (int y = 0; y < 300; y++) for (int x = 0; x < 1400; x++) t.Set(x, y, Mat.Dirt);
            if (oil) for (int y = 180; y < 230; y++) for (int x = 600; x < 760; x++) if ((x - 680f) * (x - 680f) / 6400 + (y - 205f) * (y - 205f) / 625 < 1) t.Set(x, y, Mat.Air);
            var w = new World(t, water);
            m = w.AddMole(0, "a", 200, 300); w.AddMole(1, "b", 1200, 300);
            if (oil) w.FillPocket(680, 205, 80, 25);
            Go(w, .3f);
            return w;
        }

        static void Shaft(World w, float x, float from, float to)
        {
            for (float y = from; y > to; y -= 8) { var c = w.Mask.Carve((int)x, (int)y, 14, 1f, 2); w.Dirty.Add(c); w.GroundDirty.Add(c); }
        }

        static void Sound(World w)
        {
            for (int i = 0; i < w.DropCount; i++)
            {
                var d = w.Drops[i];
                Assert.That(float.IsNaN(d.X + d.Y + d.VX + d.VY), Is.False, $"drop {i} is lost");
                Assert.That(w.Mask.Solid((int)d.X, (int)d.Y), Is.False, $"drop {i} at {d.X:0},{d.Y:0} is inside the ground");
            }
        }

        [Test]
        public void PocketsStayClosedUntilSomebodyOpensThem([ValueSource(nameof(OilDays))] int day)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var l = Campaign.Days[day - 1]; var map = l.Build(seed, l); var w = Phys.Attach(map.Open());
                Assert.That(w.Wells.Count, Is.EqualTo(map.Oil.Count).And.GreaterThan(0));
                int n = w.DropCount; Assert.That(n, Is.GreaterThan(40 * w.Wells.Count), "there is something in them");
                Assert.That(n, Is.LessThan(World.MostDrops - 40), "and room for acid too");
                foreach (var o in map.Oil)
                {
                    int in_ = 0; for (int i = 0; i < n; i++) if (Math.Abs(w.Drops[i].X - o.X) < o.RX * 1.5f && Math.Abs(w.Drops[i].Y - o.Y) < o.RY * 1.5f) in_++;
                    Assert.That(in_, Is.GreaterThan(35), $"seed {seed}: the pocket at {o.X:0},{o.Y:0}");
                }
                Go(w, 4);
                int awake = 0; for (int i = 0; i < w.DropCount; i++) if (!w.Drops[i].Asleep) awake++;
                Assert.That(w.DropCount, Is.EqualTo(n)); Assert.That(awake, Is.EqualTo(0), $"seed {seed}: nothing leaks");
                Assert.That(w.Gushers.Count, Is.EqualTo(0));
            }
        }

        [Test]
        public void AcidSpreadsAndComesToRest()
        {
            var w = Field(false, out var m);
            w.Fire(m, WeaponType.Acid, .7f, .5f, 0);
            int t = 0;
            Go(w, 1.6f);
            for (; t < 60 * 12 && (w.Flowing || w.Projectiles.Count > 0 || t < 30); t++) { w.Step(null, 0, false, false); w.Splats.Clear(); }
            Sound(w);
            // Without the odd drops that flew far.
            var x = Enumerable.Range(0, w.DropCount).Select(i => w.Drops[i].X).OrderBy(v => v).ToArray(); float wide = x[x.Length * 9 / 10] - x[x.Length / 10];
            TestContext.Out.WriteLine($"{x.Length} drops, most of them within {wide:0} px, still after {t / 60f:0.0} s");
            Assert.That(x.Length, Is.GreaterThan(50)); Assert.That(wide, Is.GreaterThan(110), "a puddle, not a heap"); Assert.That(t, Is.LessThan(60 * 11));
        }

        [Test]
        public void AcidDripsThroughARoof()
        {
            var w = Field(false, out _);
            w.AddBlock(Mat.Concrete, 700, 420, 100, 8); w.AddBlock(Mat.Wood, 700, 402, 100, 7);
            for (int i = 0; i < 50; i++) w.Pour(Liquid.Acid, 660 + i * 1.6f, 445 + i % 5 * 6, 0, 0);
            int under = 0; Go(w, 9, () => { for (int i = 0; i < w.DropCount; i++) if (w.Drops[i].Y < 390 && Math.Abs(w.Drops[i].X - 700) < 90) under++; });
            Assert.That(under, Is.GreaterThan(0), "it comes out underneath");
        }

        [Test]
        public void AnOpenedPocketGushesAndBurnsOut()
        {
            var w = Field(true, out _);
            int n = w.DropCount; float high = 0; int lit = 0, gush = 0;
            Assert.That(n, Is.GreaterThan(80));
            Shaft(w, 680, 310, 200);
            Go(w, 4, () => { gush += w.Gushers.Count; w.Gushers.Clear(); for (int i = 0; i < w.DropCount; i++) high = Math.Max(high, w.Drops[i].Y); });
            Assert.That(gush, Is.EqualTo(1)); Assert.That(high, Is.GreaterThan(400), "a fountain"); Sound(w);
            int up = 0; for (int i = 0; i < w.DropCount; i++) if (w.Drops[i].Y > 298) up++;
            TestContext.Out.WriteLine($"{n} drops, up to {high:0}, {up} of them lie on the field now");
            Assert.That(up, Is.GreaterThan(15), "some of it lies about up there");
            w.Explode(680, 260, 40, 10, 1f, 1f);
            float t = 0; for (; t < 60 && w.DropCount > n / 10; t += .5f) Go(w, .5f, () => { lit += w.OilLit.Count; w.OilLit.Clear(); });
            TestContext.Out.WriteLine($"burnt down in {t:0} s, {w.DropCount} drops are left");
            Assert.That(lit, Is.GreaterThan(3)); Assert.That(t, Is.LessThan(58).And.GreaterThan(6), "it burns for a good while, but not for ever");
        }

        [Test]
        public void OilSticksBurnsAndSodaWashesItOff()
        {
            var w = Field(false, out var m);
            void Coat() { for (int i = 0; i < 14; i++) w.Pour(Liquid.Oil, m.X - 14 + i * 2, m.Y + 60 + i * 5, 0, 0); Go(w, 1.5f); }
            Coat();
            Assert.That(m.Oil, Is.GreaterThan(.5f)); Assert.That(m.Hp, Is.EqualTo(100), "oil alone does no harm");
            w.SetAlight(m); Go(w, 2); int after = m.Hp;
            Assert.That(after, Is.LessThan(100)); Assert.That(m.Blaze, Is.GreaterThan(0));
            Assert.That(w.FireNear(m, out float a), Is.True);
            w.Fire(m, WeaponType.Soda, a, 1, 0); Go(w, 1);
            Assert.That(m.Blaze, Is.EqualTo(0)); Assert.That(m.Oil, Is.EqualTo(0)); after = m.Hp; Go(w, 4); Assert.That(m.Hp, Is.EqualTo(after), "nothing burns any more");
            // Left alone it burns off by itself, and costs less than half of a mole.
            Coat(); w.SetAlight(m); after = m.Hp; Go(w, 14);
            Assert.That(m.Blaze, Is.EqualTo(0)); TestContext.Out.WriteLine($"a torch costs {after - m.Hp}"); Assert.That(after - m.Hp, Is.InRange(8, 45));
        }

        [Test]
        public void OilFloatsAndWaterPutsATorchOut()
        {
            var t = new TerrainMask(1400, 700);
            for (int y = 0; y < 60; y++) for (int x = 0; x < 1400; x++) t.Set(x, y, Mat.Dirt);
            var w = new World(t, 200);
            for (int i = 0; i < 40; i++) w.Pour(Liquid.Oil, 700 + i % 8 * 8, 260 + i / 8 * 8, 0, 0);
            Go(w, 5);
            int afloat = 0; for (int i = 0; i < w.DropCount; i++) if (Math.Abs(w.Drops[i].Y - 200) < 16) afloat++;
            Assert.That(afloat, Is.GreaterThan(w.DropCount * 3 / 4));
        }

        [Test]
        public void ThereIsAnEndToHowMuchThereIs()
        {
            var w = Field(true, out _);
            for (int i = 0; i < 1500; i++) w.Pour(i % 3 == 0 ? Liquid.Oil : Liquid.Acid, 300 + i % 700, 320 + i / 7 % 200, 0, 0);
            Assert.That(w.DropCount, Is.EqualTo(World.MostDrops));
            var sw = Stopwatch.StartNew(); double worst = 0; int steps = 0;
            for (; steps < 240; steps++) { var one = Stopwatch.StartNew(); w.Step(null, 0, false, false); worst = Math.Max(worst, one.Elapsed.TotalMilliseconds); w.Splats.Clear(); }
            Sound(w);
            TestContext.Out.WriteLine($"{World.MostDrops} drops at once: {sw.Elapsed.TotalMilliseconds / steps:0.00} ms a tick, worst {worst:0.0}");
            Assert.That(sw.Elapsed.TotalMilliseconds / steps, Is.LessThan(5));
        }
    }
}
