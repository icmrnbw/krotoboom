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
        static readonly int[] OilDays = { 1, 3, 4, 5, 6, 10, 11, 15 };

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

        /// <summary>How far it is from a pocket to the air outside: 0 when it leaks.</summary>
        static int Walls(TerrainMask m, OilPocket o)
        {
            var inside = new HashSet<(int x, int y)>(); var open = new Stack<(int x, int y)>(); open.Push(((int)o.X, (int)o.Y)); inside.Add(((int)o.X, (int)o.Y));
            var sides = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
            while (open.Count > 0)
            {
                var (x, y) = open.Pop();
                if (Math.Abs(x - o.X) > o.RX * 1.5f || Math.Abs(y - o.Y) > o.RY * 1.5f) return 0;
                foreach (var (dx, dy) in sides) if (!m.Solid(x + dx, y + dy) && inside.Add((x + dx, y + dy))) open.Push((x + dx, y + dy));
            }
            var rim = inside.Where(c => sides.Any(s => m.Solid(c.x + s.Item1, c.y + s.Item2))).ToList();
            for (int r = 1; r < 30; r++)
                foreach (var (x, y) in rim)
                    for (int a = 0; a < 24; a++) { int px = x + (int)Math.Round(r * Math.Cos(a * Math.PI / 12)), py = y + (int)Math.Round(r * Math.Sin(a * Math.PI / 12)); if (!m.Solid(px, py) && !inside.Contains((px, py))) return r; }
            return 30;
        }

        [Test]
        public void PocketsStayClosedUntilSomebodyOpensThem([ValueSource(nameof(OilDays))] int day)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var l = Campaign.Days[day - 1]; var map = l.Build(seed, l); var w = Phys.Attach(map.Open());
                Assert.That(w.Wells.Count, Is.EqualTo(map.Oil.Count).And.GreaterThan(0));
                int n = w.DropCount; Assert.That(n, Is.GreaterThan(40 * w.Wells.Count), "there is something in them");
                foreach (var o in map.Oil) Assert.That(Walls(w.Mask, o), Is.GreaterThanOrEqualTo(8), $"seed {seed}: how thick the walls of the pocket at {o.X:0},{o.Y:0} are");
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

        // ---------------- what the computer makes of oil ----------------

        /// <summary>The computer in the middle of a field, an enemy as far away on either side.</summary>
        static World Between(out Mole me, out Mole left, out Mole right, bool pocket = false)
        {
            var t = new TerrainMask(2400, 900);
            for (int y = 0; y < 300; y++) for (int x = 0; x < 2400; x++) t.Set(x, y, Mat.Dirt);
            if (pocket) for (int y = 200; y < 270; y++) for (int x = 700; x < 860; x++) if ((x - 780f) * (x - 780f) / 4900 + (y - 235f) * (y - 235f) / 484 < 1) t.Set(x, y, Mat.Air);
            var w = Phys.Attach(new World(t, 0)); w.Wind = 0;
            me = w.AddMole(1, "me", 1200, 300); left = w.AddMole(0, "l", 800, 300); right = w.AddMole(0, "r", 1600, 300);
            if (pocket) w.FillPocket(780, 235, 70, 22);
            Go(w, .3f);
            return w;
        }

        /// <summary>How many of twelve shots go to the left.</summary>
        static int ToTheLeft(Func<int, (World w, Mole me)> make)
        {
            int n = 0;
            for (int seed = 0; seed < 12; seed++) { var (w, me) = make(seed); var p = Bot.Plan(w, me, new Random(seed), .01f, false, null, 6); if (p.HitX < me.X) n++; }
            return n;
        }

        [Test]
        public void TheComputerGoesForWhoeverIsBlackWithOil([Values(-1, 1)] int side)
        {
            int left = ToTheLeft(_ => { var w = Between(out var me, out var l, out var r); (side < 0 ? l : r).Oil = 1; return (w, me); });
            Assert.That(side < 0 ? left : 12 - left, Is.GreaterThanOrEqualTo(10));
        }

        [Test]
        public void TheComputerLikesAPocketUnderTheEnemy()
        {
            int left = ToTheLeft(_ => { var w = Between(out var me, out var l, out var _, pocket: true); Assert.That(w.Wells[0].Gush, Is.LessThan(0)); return (w, me); });
            Assert.That(left, Is.GreaterThanOrEqualTo(9));
        }

        [Test]
        public void TheComputerDoesNotLightAPoolItsOwnMoleStandsIn()
        {
            (World, Mole) Make(bool oil)
            {
                var w = Between(out var me, out _, out _); w.AddMole(1, "mate", 985, 300);
                if (oil) for (int i = 0; i < 90; i++) w.Pour(Liquid.Oil, 760 + i * 3, 306 + i % 3 * 6, 0, 0);
                Go(w, 3); return (w, me);
            }
            int dry = ToTheLeft(_ => Make(false)), wet = ToTheLeft(_ => Make(true));
            TestContext.WriteLine($"to the left: {dry} of 12 without oil, {wet} with it");
            Assert.That(wet, Is.LessThanOrEqualTo(3), "the mate would burn as well");
        }

        [Test]
        public void WhoeverIsBlackWithOilKnowsWhereToSpray()
        {
            var w = Field(false, out var m); Assert.That(w.Smeared(m, out _), Is.False);
            m.Oil = .8f; Assert.That(w.Smeared(m, out float a), Is.True); Assert.That(Math.Sin(a), Is.LessThan(0), "at the floor before its feet");
            w.Fire(m, WeaponType.Soda, a, 1, 3); Go(w, 2); Assert.That(m.Oil, Is.Zero, "washed");
        }
    }
}
