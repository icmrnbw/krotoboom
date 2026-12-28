using System;
using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>What shots do to the cables of the high place, from one scaffold to the other and right beside them, and to chains.</summary>
    public class CableTests
    {
        static void Go(World w, float seconds) { for (int t = 0; t < 60 * seconds; t++) w.Step(null, 0, false, false); }
        static World Open(Func<int, LevelDef, GameMap> place = null)
        {
            var l = Campaign.Days.First(d => d.Build == (place ?? Maps.Scaffolds)); var map = l.Build(1, l);
            var w = Phys.Attach(map.Open()); foreach (var s in map.Spawns) w.AddMole(s.Team, "m" + w.Moles.Count, s.X, s.Y);
            Go(w, 1f); w.Wind = 0; return w;
        }
        /// <summary>The cables of one side, the one next to the abyss first, each with its links from the top down.</summary>
        static List<List<Block>> Ropes(World w, bool right) =>
            w.Blocks.Where(b => b.Pic == "cable" && b.X > w.Mask.Width * .5f == right).GroupBy(b => (int)Math.Round(b.HomeX)).OrderBy(g => right ? g.Key : -g.Key).Select(g => g.OrderByDescending(b => b.HomeY).ToList()).ToList();
        static Mole Alone(World w) { var me = w.Moles.First(m => m.Team == 0 && m.Y > 1000); foreach (var m in w.Moles) if (m != me) w.Kill(m, true); return me; }
        static void Put(World w, Mole m, float x, float y, int facing) { m.X = x; m.Y = y; m.Hp = 100; m.Alive = true; m.Drowned = false; m.VX = m.VY = 0; m.Facing = facing; m.FallStartY = y; Go(w, .2f); }
        static void Calm(World w) { Go(w, 1); for (int k = 0; k < 16 && !w.IsSettled(k * .5f); k++) Go(w, .5f); }

        /// <summary>Aims at a point: the flight that passes closest to it, the faster the better.</summary>
        static void Aim(World w, Mole me, WeaponType t, float x, float y, out float angle, out float power)
        {
            angle = (float)Math.Atan2(y - me.Y - World.HandY, x - me.X); power = 1;
            if (Weapons.Straight(t)) return;
            var pts = new List<(float x, float y)>(); float best = 1e9f; int side = x > me.X ? 1 : -1;
            for (int a = -10; a <= 75; a++)
                for (int p = 4; p <= 20; p++)
                {
                    float an = side > 0 ? a * .01745f : (float)Math.PI - a * .01745f; w.Predict(me, t, an, p * .05f, 4, pts);
                    for (int i = 1; i < pts.Count; i++)
                    {
                        float ax = pts[i - 1].x, ay = pts[i - 1].y, dx = pts[i].x - ax, dy = pts[i].y - ay, u = Math.Max(0, Math.Min(1, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy + 1e-3f)));
                        float ex = ax + dx * u - x, ey = ay + dy * u - y, d = (float)Math.Sqrt(ex * ex + ey * ey) - p * .4f;
                        if (d < best) { best = d; angle = an; power = p * .05f; }
                    }
                }
        }

        /// <summary>How many hits cut a cable from the other scaffold and from right beside it; 0 = it does not get there, or does nothing to steel.</summary>
        static readonly Dictionary<WeaponType, (int far, int near)> Cuts = new Dictionary<WeaponType, (int, int)>
        {
            [WeaponType.Rocket] = (3, 3), [WeaponType.Mortar] = (3, 2), [WeaponType.Salvo] = (3, 3), [WeaponType.Homing] = (0, 4), [WeaponType.Drill] = (4, 2), [WeaponType.Harpoon] = (4, 4),
            [WeaponType.Cannonball] = (2, 2), [WeaponType.MegaBomb] = (1, 1), [WeaponType.Rifle] = (3, 3), [WeaponType.MachineGun] = (3, 3), [WeaponType.AntiTank] = (2, 2), [WeaponType.Blaster] = (3, 3),
            [WeaponType.Shotgun] = (0, 2), [WeaponType.Tesla] = (0, 3), [WeaponType.Club] = (0, 2), [WeaponType.Cluster] = (4, 5), [WeaponType.Sticky] = (2, 2), [WeaponType.Vacuum] = (4, 4),
            [WeaponType.Acid] = (2, 2), [WeaponType.Orbital] = (2, 2),
        };

        /// <summary>"Shots do not hit the cables": every shot that reaches one takes a good piece out of it, from near and from afar.</summary>
        [Test, Timeout(120000)]
        public void WhatEveryWeaponDoesToACable([Values(false, true)] bool near)
        {
            var wrong = new List<string>();
            foreach (var t in Weapons.Arsenal)
            {
                if (t == WeaponType.Nuke) continue;
                var w = Open(); var rope = Ropes(w, true)[0]; var mid = rope[1]; var me = Alone(w); w.Supply(t, -1);
                float x0 = !near ? me.X : t == WeaponType.Club ? mid.X + 27 : mid.X + 78, y0 = near ? 1043 : me.Y; var took = new List<string>(); int cut = 0;
                for (int shot = 1; shot <= 6 && cut == 0; shot++)
                {
                    Put(w, me, x0, y0, near ? -1 : 1); float was = rope[0].Rope.Left;
                    if (Weapons.Targeted(t)) w.Call(me, t, mid.X);
                    else if (Weapons.Placed(t)) { if (!near) break; me.X = mid.X + 14; Go(w, .1f); w.Fire(me, t, me.Facing > 0 ? 0 : (float)Math.PI, 0, 2f); me.X = mid.X + 260; }
                    else { var at = t == WeaponType.Club ? rope[2] : mid; Aim(w, me, t, at.X, at.Y, out float a, out float p); w.Fire(me, t, a, p, 2f); }
                    Calm(w); if (t == WeaponType.Acid) Go(w, 10);
                    float now = rope[0].Rope.Left; took.Add(((was - now) * 100).ToString("0")); if (rope[0].Rope.Cut) cut = shot;
                    if (shot == 2 && now > .99f) break;
                }
                int gone = Ropes(w, true).Count(r => r[0].Rope.Cut), want = !Cuts.TryGetValue(t, out var must) ? 0 : near ? must.near : must.far;
                TestContext.Out.WriteLine($"{(near ? "near" : "far ")} {t,-13} {(took.Count == 0 ? "cannot" : cut > 0 ? "cut by shot " + cut : "holds")}: takes {string.Join(" ", took)} %; cables gone {gone}");
                if (want > 0 && (cut == 0 || Math.Abs(cut - want) > 1)) wrong.Add($"{t}: cut by shot {cut}, not {want}");
                // (a vacuum bomb drags the load to the edge: once in ten times the next cable has too much of it then)
                if (want == 0 && cut > 0 && cut < 4 || want > 1 && gone > 1 && t != WeaponType.Vacuum) wrong.Add($"{t}: cut by shot {cut}, {gone} cables gone");
            }
            Assert.That(wrong, Is.Empty, string.Join("; ", wrong));
        }

        /// <summary>Nobody cuts the rope over his own head by mistake: his shots fly past the cables, the chain and the crane of his own side.</summary>
        [Test]
        public void OwnCablesAreInNobodysWay()
        {
            foreach (var t in new[] { WeaponType.Rocket, WeaponType.Mortar, WeaponType.Rifle, WeaponType.MachineGun, WeaponType.AntiTank, WeaponType.Blaster, WeaponType.Shotgun, WeaponType.Harpoon, WeaponType.Cannonball, WeaponType.Tesla, WeaponType.Club, WeaponType.Acid })
            {
                var w = Open(); var own = Ropes(w, false); var me = Alone(w); w.Supply(t, -1); var chain = w.Ropes.First(r => r.Links[0].Thin && r.Links[0].X < w.Mask.Width * .5f);
                Put(w, me, own[0][2].X - (t == WeaponType.Club ? 26 : 50), me.Y, 1); w.Twangs.Clear();
                w.Fire(me, t, (float)Math.Atan2(own[0][2].Y - me.Y - World.HandY, own[0][2].X - me.X), 1, 3); Go(w, 3);
                Assert.That(own.All(r => r[0].Rope.Left > .999f) && chain.Left > .999f, $"{t} hurts its own cables"); Assert.That(w.Twangs.Any(q => q.X < w.Mask.Width * .5f), Is.False, t.ToString());
            }
        }

        /// <summary>Whoever stands right in front of a mast of the others still fires outwards, and what comes back from afar hits it.</summary>
        [Test]
        public void AShotGetsOutOfWhatTheShooterStandsInFrontOf()
        {
            var w = Open(); var me = Alone(w); var row = w.Blocks.Where(b => b.Pic == "mast" && b.X > w.Mask.Width * .5f).OrderBy(b => b.Y).ToList(); var mast = row[0]; float hp = mast.Hp;
            Put(w, me, mast.X, mast.Y - 20, -1); me.Grounded = true;
            var shot = w.Fire(me, WeaponType.Rocket, 2.6f, 1, 0); for (int t = 0; t < 20 && !shot.Dead; t++) Go(w, 1 / 60f);
            TestContext.Out.WriteLine($"mast at {mast.X:0}, after a third of a second the rocket is at {shot.X:0},{shot.Y:0}"); Assert.That(Math.Abs(shot.X - mast.X), Is.GreaterThan(120), "it was on its way"); Assert.That(mast.Hp, Is.EqualTo(hp));
            hp = row[2].Hp; Put(w, me, mast.X - 200, row[2].Y, 1); w.Fire(me, WeaponType.Rifle, 0, 1, 0); Go(w, .2f); Assert.That(row[2].Hp, Is.LessThan(hp), "from there the mast is in the way");
        }

        /// <summary>What runs or lies on the ground passes a mast like a mole does: a rat gets across the foot of a crane, whosever it is.</summary>
        [Test]
        public void ARatRunsPastAMast([Values(false, true)] bool theirs)
        {
            var w = Open(); var me = Alone(w); w.Supply(WeaponType.Rat, -1); var mast = w.Blocks.Where(b => b.Pic == "mast" && b.X > w.Mask.Width * .5f == theirs).OrderBy(b => b.Y).First(); int away = theirs ? 1 : -1;
            var foot = w.Blocks.First(b => b.Rooted && Math.Abs(b.X - mast.X) < 5);
            Put(w, me, mast.X - away * 46, foot.Y + 20, away); Go(w, 1); Assert.That(me.Grounded && me.Y > foot.Y, "stands on the foot"); float x = me.X;
            var rat = w.Fire(me, WeaponType.Rat, me.Facing > 0 ? 0 : (float)Math.PI, 1, 0); float far = 0; for (int t = 0; t < 60 * 3 && !rat.Dead; t++) { Go(w, 1 / 60f); far = Math.Max(far, (rat.X - x) * away); }
            TestContext.Out.WriteLine($"from {x:0} it ran {far:0} px, mast at {mast.X:0}"); Assert.That(far, Is.GreaterThan(80));
            var bomb = w.Fire(me, WeaponType.Dynamite, 0, 0, 3); Assert.That(bomb.By, Is.Zero); Assert.That(rat.By, Is.Zero);
        }

        /// <summary>Building foam sticks to a cable of the others like to anything else, and nothing goes wrong with it.</summary>
        [Test]
        public void FoamSticksToACable()
        {
            var w = Open(); var me = Alone(w); w.Supply(WeaponType.FoamGun, -1); var rope = Ropes(w, true)[0]; Put(w, me, rope[1].X + 90, 1043, -1);
            w.Fire(me, WeaponType.FoamGun, (float)Math.Atan2(rope[1].Y - 20 - me.Y - World.HandY, rope[1].X - me.X), 1, 0); Go(w, 8);
            int stuck = w.Blocks.Count(b => b.IsFoam && !b.Broken && Math.Abs(b.X - rope[1].X) < 60 && b.Y > 1090);
            TestContext.Out.WriteLine($"{w.Blocks.Count(b => b.IsFoam && !b.Broken)} bubbles, {stuck} on the cable, {rope[0].Rope.Left:0.00} left, {w.Unrest() ?? "calm"}"); Assert.That(w.IsSettled(8), w.Unrest(8));
            Assert.That(w.Blocks.All(b => b.Broken || !float.IsNaN(b.X) && Math.Abs(b.X) < 1e5f)); Assert.That(rope[0].Rope.Cut, Is.False);
        }

        /// <summary>The powder beside the scaffold hangs on a chain: shells brush past it and go on to the cable behind it, a bullet cuts it.</summary>
        [Test]
        public void AChainIsBrushedByShellsAndCutByABullet()
        {
            var w = Open(); var me = Alone(w); var rope = Ropes(w, true)[0]; var chain = w.Ropes.First(r => r.Links[0].Thin && r.Links[0].X > w.Mask.Width * .5f); var kegs = w.Kegs.Where(k => Math.Abs(k.X - chain.Links[0].X) < 60 && k.Y < rope[2].Y - 100 && k.Y > 700).ToList();
            Assert.That(kegs.Count, Is.EqualTo(2)); w.Twangs.Clear(); Aim(w, me, WeaponType.Rocket, rope[1].X, rope[1].Y, out float a, out float p); w.Fire(me, WeaponType.Rocket, a, p, 3); Go(w, 3);
            TestContext.Out.WriteLine($"brushed: chain {chain.Left:0.00}, cable {rope[0].Rope.Left:0.00}; {string.Join(", ", w.Twangs.Select(q => $"{q.X:0},{q.Y:0} {q.Took:0.00} {q.Brushed}"))}");
            var first = w.Twangs.First(q => q.Rope == chain); Assert.That(first.Brushed && first.Took < .25f); Assert.That(w.Twangs.Count(q => q.Brushed && q.Rope == chain), Is.EqualTo(1));
            Assert.That(chain.Cut, Is.False, "the blast behind it takes some more"); Assert.That(rope[0].Rope.Left, Is.LessThan(.7f)); Assert.That(kegs.All(k => !k.Broken));
            float y = kegs[0].Y; w.Fire(me, WeaponType.Rifle, (float)Math.Atan2(1200 - me.Y - World.HandY, chain.Links[2].X - me.X), 1, 0); Go(w, 1);
            Assert.That(chain.Cut); Assert.That(rope[0].Rope.Left, Is.LessThan(.4f), "and the bullet goes on into the cable"); Assert.That(kegs[0].Y, Is.LessThan(y - 100), "the powder falls");
        }

        /// <summary>Acid runs into the strands and eats at them; soda washes it off.</summary>
        [Test]
        public void AcidEatsACableUntilItIsWashed([Values(false, true)] bool washed)
        {
            var w = Open(); var rope = Ropes(w, true)[0]; var me = w.Moles.First(m => m.Team == 0 && m.Y > 1000); var foe = w.Moles.First(m => m.Team == 1 && m.Y > 1000);
            Aim(w, me, WeaponType.Acid, rope[1].X, rope[1].Y, out float a, out float p); w.Fire(me, WeaponType.Acid, a, p, 3); Go(w, 5); float early = rope[0].Rope.Left;
            var wet = rope.OrderByDescending(b => b.Acid).First(); Assert.That(wet.Acid, Is.GreaterThan(.5f)); Assert.That(early, Is.InRange(.7f, .97f));
            if (washed) { Put(w, foe, wet.X + 70, foe.Y, -1); w.Fire(foe, WeaponType.Soda, (float)Math.Atan2(wet.Y - 40 - foe.Y - World.HandY, wet.X - foe.X), 1, 0); }
            Go(w, 20); TestContext.Out.WriteLine($"after 5 s {early:0.00}, after 25 s {rope[0].Rope.Left:0.00}, acid {wet.Acid:0.00}");
            if (washed) Assert.That(rope[0].Rope.Left, Is.GreaterThan(early - .12f)); else Assert.That(rope[0].Rope.Left, Is.InRange(.3f, .55f));
            Assert.That(rope[0].Rope.Cut, Is.False);
        }

        /// <summary>The links wear out together, wherever they are hit, and a cable that has parted is in nobody's way any more.</summary>
        [Test]
        public void HitsAtDifferentPlacesAddUp()
        {
            var w = Open(); var me = Alone(w); var rope = Ropes(w, true)[0]; var r = rope[0].Rope; int n = 0;
            foreach (var link in new[] { rope[0], rope[2], rope[1] }) { if (r.Cut) break; w.Fire(me, WeaponType.Rifle, (float)Math.Atan2(link.Y - me.Y - World.HandY, link.X - me.X), 1, 0); Go(w, 1); n++; Assert.That(r.Left, Is.EqualTo(Math.Max(0, 1 - .338f * n)).Within(.03f), $"shot {n}"); }
            Assert.That(r.Cut); Go(w, 3);
            var left = rope.Where(b => !b.Broken).ToList(); Assert.That(left.Count, Is.EqualTo(2)); foreach (var b in left) Assert.That(w.BlockAt(b.X, b.Y, 3, World.By(me)), Is.Null, "the ends dangle in depth");
        }

        /// <summary>"What hangs from the ceiling will get there": in the mine a bullet through a chain brings the powder down.</summary>
        [Test]
        public void InTheMineTheTrayComesDown()
        {
            var w = Open(Maps.Mine); var chains = w.Ropes.Where(r => r.Links[0].Thin).OrderBy(r => r.Links[0].X).ToList(); Assert.That(chains.Count, Is.EqualTo(2));
            var me = w.Moles.First(m => m.Team == 0); var kegs = w.Kegs.Where(k => k.X > chains[0].Links[0].X && k.X < chains[1].Links[0].X && k.Y > 740).ToList(); Assert.That(kegs.Count, Is.EqualTo(4)); float y = kegs.Average(k => k.Y);
            var at = chains[0].Links[2]; Put(w, me, at.X - 160, at.Y - World.HandY, 1); me.Grounded = true; w.Fire(me, WeaponType.Rifle, 0, 1, 0); Go(w, .1f); Assert.That(chains[0].Cut); Go(w, 5);
            TestContext.Out.WriteLine($"chains {string.Join(" ", chains.Select(c => c.Left.ToString("0.00")))}, kegs {string.Join(" ", kegs.Select(k => k.Broken ? "gone" : k.Y.ToString("0")))}, was {y:0}");
            Assert.That(kegs.Count(k => k.Broken || k.Y < y - 150), Is.GreaterThan(2));
        }
    }
}
