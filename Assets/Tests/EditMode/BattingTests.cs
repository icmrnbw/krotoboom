using System;
using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>"Hit a barrel with the bat and it flies off": kegs of powder on their way from the club to where they go off.</summary>
    public class BattingTests
    {
        const float Rad = (float)Math.PI / 180;
        /// <summary>Flat ground at 300, water at 100 beyond the shore.</summary>
        static World Field(int shore = 4000, Action<TerrainMask> more = null)
        {
            var m = new TerrainMask(4000, 1400);
            for (int x = 0; x < 4000; x++) for (int y = 0; y < (x < shore ? 300 : 20); y++) m.Set(x, y, Mat.Dirt);
            more?.Invoke(m); return Phys.Attach(new World(m, 100));
        }
        static void Go(World w, float seconds) { for (int i = 0; i < seconds * 60; i++) w.Step(null, 0, false, false); }
        static Mole Man(World w, int team, float x, int facing = 1) { var m = w.AddMole(team, "m" + w.Moles.Count, x, 302); m.Facing = facing; return m; }

        /// <summary>It flies as far as the dots promise, goes off there and nowhere else, and does not hurt whoever has sent it off.</summary>
        [Test]
        public void ItGoesOffWhereItComesDown([Values(-1, 1)] int side)
        {
            var wrong = new List<string>();
            foreach (int a in new[] { -40, 0, 15, 30, 45, 60, 75 })
            {
                var w = Field(); var me = Man(w, 0, 2000, side); var keg = w.AddBlock(World.Keg(2000 + side * 22, 317.5f)); Go(w, 1.5f);
                float angle = side > 0 ? a * Rad : (float)Math.PI - a * Rad, x0 = keg.X; var pile = new List<Block>(); var path = new List<(float x, float y)>();
                Assert.That(w.KegPath(me, angle, 9, path, pile, out float px, out float py) && pile.Single() == keg); w.Explosions.Clear();
                w.Fire(me, WeaponType.Club, angle, 1, 0); Assert.That(keg.Lit > 0 && !keg.Broken); Assert.That(w.Knocks.Single().Kegs, Is.EqualTo(1));
                float high = 0, t = 0; for (; t < 6 && w.Explosions.Count == 0; t += 1 / 60f) { w.Step(null, 0, false, false); if (!keg.Broken) high = Math.Max(high, keg.Y); }
                var e = w.Explosions.FirstOrDefault(); Go(w, .5f);
                TestContext.Out.WriteLine($"{a,4}°: {Math.Abs(e.X - x0):0} px in {t:0.00} s, {high - 317:0} high, the dots say {Math.Abs(px - x0):0}; thrower {me.Hp}");
                if (w.Explosions.Count != 1 || Math.Abs(e.X - px) > 45 || Math.Abs(e.Y - py) > 45 || me.Hp < 100 || !w.IsSettled(3)) wrong.Add($"{a}°: {w.Explosions.Count} blasts at {e.X:0},{e.Y:0}, dots {px:0},{py:0}, thrower {me.Hp}, {w.Unrest(3)}");
                if (Math.Abs(e.X - x0) < (a == 45 ? 850 : 130)) wrong.Add($"{a}°: only {Math.Abs(e.X - x0):0} px");
            }
            Assert.That(wrong, Is.Empty, string.Join("; ", wrong));
        }

        /// <summary>Whoever stands in its way gets it, and is thrown.</summary>
        [Test]
        public void AFoeInItsWaySetsItOff()
        {
            var w = Field(); var me = Man(w, 0, 1000); var foe = Man(w, 1, 1140); var other = Man(w, 1, 1700); w.AddBlock(World.Keg(1022, 317.5f)); Go(w, 1.5f);
            w.Explosions.Clear(); w.Fire(me, WeaponType.Club, 5 * Rad, 1, 0); Go(w, .35f);
            var e = w.Explosions.Single(); TestContext.Out.WriteLine($"blast at {e.X:0}, foe {foe.Hp}, me {me.Hp}");
            Assert.That(e.X, Is.InRange(1100, 1160)); Assert.That(foe.Hp, Is.InRange(38, 62)); Assert.That(me.Hp, Is.EqualTo(100)); Assert.That(other.Hp, Is.EqualTo(100));
            Assert.That(foe.Knocked || foe.X > 1160, "it flies, too");
        }

        /// <summary>A pile flies together: what would be run into goes along.</summary>
        [Test]
        public void APileFliesTogether([Values(0, 20, 45)] int a)
        {
            var w = Field(); var me = Man(w, 0, 1000);
            var kegs = new List<Block>(); for (int row = 0; row < 2; row++) for (int i = 0; i < 3; i++) kegs.Add(w.AddBlock(World.Keg(1023 + 28 * i, 317.5f + 35.5f * row))); Go(w, 2);
            Assert.That(kegs.All(k => !k.Broken), "the pile stands"); w.Explosions.Clear(); w.Fire(me, WeaponType.Club, a * Rad, 1, 0); int lit = kegs.Count(k => k.Lit > 0); Assert.That(w.Knocks.Single().Kegs, Is.EqualTo(lit));
            Go(w, 5); TestContext.Out.WriteLine($"{a}°: {lit} lit, blasts at {string.Join(" ", w.Explosions.Select(e => e.X.ToString("0")))}, {kegs.Count(k => !k.Broken)} left, thrower {me.Hp}, {w.Unrest() ?? "calm"}");
            Assert.That(lit, Is.InRange(5, 6)); Assert.That(w.Explosions.Count, Is.EqualTo(lit)); Assert.That(w.Explosions.All(e => e.X > (a == 0 ? 1190 : 1500))); Assert.That(kegs.Count(k => !k.Broken), Is.EqualTo(6 - lit)); Assert.That(me.Hp, Is.EqualTo(100));
        }

        /// <summary>Water and soda foam put the fuse out, and the keg can be used again.</summary>
        [Test]
        public void WaterPutsTheFuseOut()
        {
            var w = Field(1300); var me = Man(w, 0, 1000); var keg = w.AddBlock(World.Keg(1022, 317.5f)); Go(w, 1.5f); w.Explosions.Clear();
            w.Fire(me, WeaponType.Club, 40 * Rad, 1, 0); Go(w, 8);
            TestContext.Out.WriteLine($"keg at {keg.X:0},{keg.Y:0}, lit {keg.Lit}, broken {keg.Broken}, {w.Explosions.Count} blasts, {w.Unrest() ?? "calm"}");
            Assert.That(w.Explosions, Is.Empty); Assert.That(!keg.Broken && keg.Lit == 0); Assert.That(keg.X, Is.GreaterThan(1500)); Assert.That(w.IsSettled(8), w.Unrest(8));
        }

        /// <summary>A wall right behind it: it drops down, the fuse goes on burning, there is time to run.</summary>
        [Test]
        public void AWallRightBehindIt()
        {
            var w = Field(more: m => { for (int x = 1040; x < 1100; x++) for (int y = 300; y < 600; y++) m.Set(x, y, Mat.Stone); }); var me = Man(w, 0, 1000); var keg = w.AddBlock(World.Keg(1024, 317.5f)); Go(w, 1.5f);
            w.Explosions.Clear(); w.Fire(me, WeaponType.Club, 10 * Rad, 1, 0); float t = 0; for (; t < 6 && w.Explosions.Count == 0; t += 1 / 60f) w.Step(me, -1, false, false);
            Go(w, 1); TestContext.Out.WriteLine($"after {t:0.00} s, I am at {me.X:0} with {me.Hp}"); Assert.That(w.Explosions.Count, Is.EqualTo(1)); Assert.That(t, Is.LessThan(World.FuseSeconds + .3f)); if (t > 1.6f) Assert.That(me.Hp, Is.EqualTo(100));
        }

        /// <summary>Kegs bolted to a tray come off it, and those behind one's back stay.</summary>
        [Test]
        public void WhatIsBoltedComesOff()
        {
            var w = Field(more: m =>
            {
                var tray = BlockSpec.Box(Mat.Wood, 1005, 300, 1215, 310); tray.Loose = true; m.BlockSpecs.Add(tray);
                foreach (float x in new[] { 1030f, 1200f }) { var k = World.Keg(x, 327.6f); k.Loose = true; k.JointTo = 0; k.JointX = x; k.JointY = 310; m.BlockSpecs.Add(k); }
                m.BlockSpecs.Add(World.Keg(975, 317.5f));
            });
            var me = Man(w, 0, 1000); Go(w, 1); var tray = w.Blocks[0]; var (first, second, back) = (w.Blocks[1], w.Blocks[2], w.Blocks[3]); w.Explosions.Clear();
            w.Fire(me, WeaponType.Club, 35 * Rad, 1, 0); Go(w, .5f); TestContext.Out.WriteLine($"first {first.X:0},{first.Y:0} second {second.X:0},{second.Y:0} tray {tray.X:0},{tray.Y:0} back {back.X:0}");
            Assert.That(first.X, Is.GreaterThan(1200)); Assert.That(second.X, Is.InRange(1185, 1215)); Assert.That(tray.X, Is.InRange(1095, 1125)); Assert.That(back.X, Is.InRange(970, 980)); Assert.That(back.Broken, Is.False);
            Go(w, 5); Assert.That(w.Explosions.Count, Is.EqualTo(1)); Assert.That(!second.Broken && !back.Broken); Assert.That(w.IsSettled(5), w.Unrest(5));
        }

        /// <summary>Dots of the way it will take while a keg is in reach, the short line of a blow when there is none.</summary>
        [Test]
        public void TheAimShowsTheWayOfTheKeg()
        {
            var w = Field(); var me = Man(w, 0, 1000); var keg = w.AddBlock(World.Keg(1026, 317.5f)); Go(w, 1.5f); var pts = new List<(float x, float y)>();
            w.Predict(me, WeaponType.Club, 45 * Rad, 1, .6f, pts); Assert.That(pts.Count, Is.GreaterThan(20)); Assert.That(pts.Max(p => p.x), Is.GreaterThan(1500)); Assert.That(keg.Lit == 0 && !keg.Broken && w.Knocks.Count == 0);
            w.Predict(me, WeaponType.Club, 135 * Rad, 1, .6f, pts); Assert.That(pts.Count, Is.InRange(5, 8)); Assert.That(pts.Min(p => p.x), Is.GreaterThan(930));
        }

        /// <summary>In every place: a blow at every keg somebody can stand beside, and the turn comes to rest.</summary>
        [Test, Timeout(280000)]
        public void EveryKegOfEveryDay()
        {
            int blows = 0, bangs = 0; var wrong = new List<string>();
            foreach (var day in Campaign.Days)
                for (int n = 0; ; n++)
                {
                    var map = day.Build(1, day); var w = Phys.Attach(map.Open()); foreach (var s in map.Spawns) w.AddMole(s.Team, "m" + w.Moles.Count, s.X, s.Y); Go(w, 1); w.Wind = 0;
                    if (n >= w.Kegs.Count) break;
                    var k = w.Kegs[n]; if (k.Broken) continue;
                    int side = k.X < w.Mask.Width * .5f ? 1 : -1; var me = w.Moles.First(m => m.Team == (side > 0 ? 0 : 1)); bool there = false;
                    foreach (int gap in new[] { 23, 27, 32 })
                    {
                        me.X = k.X - side * gap; me.Y = k.Y - 16; me.FallStartY = me.Y; me.Facing = side; w.Unstick(me); float x = me.X; Go(w, .3f);
                        if (me.Alive && me.Grounded && Math.Abs(me.X - (k.X - side * gap)) < 8 && Math.Abs(me.Y - k.Y + 17) < 14) { there = true; break; }
                    }
                    if (!there) continue;
                    var pile = new List<Block>(); w.KegsInReach(me, side > 0 ? 40 * Rad : 140 * Rad, pile); if (pile.Count == 0) { wrong.Add($"day {day.Day} keg {n}: out of reach at {me.X - k.X:0},{me.Y - k.Y:0}"); continue; }
                    w.Explosions.Clear(); w.Fire(me, WeaponType.Club, side > 0 ? 40 * Rad : 140 * Rad, 1, 0); blows++;
                    float t = 0; for (; t < 25 && !w.IsSettled(t); t += .1f) Go(w, .1f);
                    bangs += w.Explosions.Count;
                    if (t >= 25) wrong.Add($"day {day.Day} keg {n}: {w.Unrest(25)}"); if (w.Blocks.Any(b => float.IsNaN(b.X) || float.IsNaN(b.Y))) wrong.Add($"day {day.Day} keg {n}: NaN");
                }
            TestContext.Out.WriteLine($"{blows} blows, {bangs} blasts"); Assert.That(wrong, Is.Empty, string.Join("; ", wrong)); Assert.That(blows, Is.GreaterThan(12));
        }
    }
}
