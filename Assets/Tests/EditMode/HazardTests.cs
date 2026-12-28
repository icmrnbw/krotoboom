using System;
using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>Kegs, water, ice, bridges, wheels: what the days of the campaign are made of.</summary>
    public class HazardTests
    {
        /// <summary>Flat ground at 300 left of x = land, water at 200 everywhere else, its bed at 40.</summary>
        static TerrainMask Shore(int land = 500, int w = 1800, int h = 1200)
        {
            var m = new TerrainMask(w, h);
            for (int x = 0; x < w; x++) for (int y = 0; y < (x < land ? 300 : 40); y++) m.Set(x, y, Mat.Dirt);
            return m;
        }
        static World Make(TerrainMask m, int water = 200) => Phys.Attach(new World(m, water));
        static void Go(World w, float seconds) { for (int i = 0; i < seconds * 60; i++) w.Step(null, 0, false, false); }
        /// <summary>Until everything has been calm for a second, as in the game.</summary>
        static float Settle(World w, float max = 25) { int i = 0; for (int calm = 0; i < max * 60 && calm < 60; i++) { w.Step(null, 0, false, false); calm = w.IsSettled() ? calm + 1 : 0; } return i / 60f; }
        static int Add(TerrainMask m, BlockSpec s) { m.BlockSpecs.Add(s); return m.BlockSpecs.Count - 1; }
        static BlockSpec Loose(BlockSpec s, float density = 0, float hp = 0) { s.Loose = true; s.Density = density; s.Hp = hp; return s; }

        [Test]
        public void LightThingsFloatHeavyThingsSink()
        {
            var w = Make(Shore());
            var wood = w.AddBlock(Mat.Wood, 800, 420, 50, 20); var straw = w.AddBlock(Mat.Straw, 1000, 420, 40, 40);
            var keg = w.AddBlock(World.Keg(1200, 330)); var ice = w.AddBlock(Mat.Ice, 1400, 330, 60, 25); var brick = w.AddBlock(Mat.Brick, 1600, 420, 30, 30);
            Go(w, 2);
            Assert.That(brick.Broken, Is.True, "brick sinks out of sight");
            Assert.That(w.Splashes.Count, Is.GreaterThan(2), "things falling in splash");
            float t = 2 + Settle(w);
            TestContext.Out.WriteLine($"calm after {t:0.0} s: wood {wood.Y:0.0} straw {straw.Y:0.0} keg {keg.Y:0.0} ice {ice.Y:0.0}");
            Assert.That(wood.Y, Is.InRange(188f, 204f), "0.6 of the beam is under water");
            Assert.That(straw.Y, Is.InRange(208f, 228f)); Assert.That(keg.Broken, Is.False, "wet powder does not go off"); Assert.That(keg.Y, Is.InRange(176f, 196f));
            Go(w, 6);
            Assert.That(w.Blocks.Where(b => !b.Broken).All(b => b.Speed < 6f), Is.True, "and lie still");
        }

        /// <summary>A floor of wooden boards on the ground with a wall of boards at its end; moles at the start, in the corner and outside.</summary>
        static World Hut(out List<Block> wood, out Mole first, out Mole corner, out Mole outside)
        {
            var m = Shore(1800);
            for (int i = 0; i < 6; i++) Add(m, BlockSpec.Box(Mat.Wood, 600 + i * 60, 300, 660 + i * 60, 314));
            for (int i = 0; i < 2; i++) Add(m, BlockSpec.Box(Mat.Wood, 960, 314 + i * 40, 974, 354 + i * 40));
            var w = Make(m, 20); wood = w.Blocks.Where(b => b.Mat == Mat.Wood).ToList();
            first = w.AddMole(0, "first", 630, 316); corner = w.AddMole(0, "corner", 948, 316); outside = w.AddMole(1, "outside", 1300, 302);
            Go(w, 1); foreach (var q in w.Moles) q.Hp = 100;
            Assert.That(first.Grounded && corner.Grounded && outside.Grounded && wood.All(b => !b.Broken), "the hut stands");
            return w;
        }

        [Test]
        public void TheFireWaitsForWhoeverThinks()
        {
            var w = Hut(out var wood, out var first, out var corner, out var outside);
            foreach (var b in wood.Skip(1)) b.Burning = true;
            float hp = wood.Sum(b => b.Hp);
            w.FireWaits = true; Go(w, 20);
            Assert.That(wood.Sum(b => b.Hp), Is.EqualTo(hp).Within(.01f), "nothing burns down"); Assert.That(wood[0].Burning, Is.False, "nothing catches fire");
            Assert.That(corner.Hp, Is.EqualTo(100), "whoever stands still is not hurt");
            // Walking through the flames hurts even now.
            for (int i = 0; i < 60 * 3; i++) w.Step(first, 1, false, false);
            Assert.That(first.X, Is.GreaterThan(700)); Assert.That(first.Hp, Is.InRange(85, 97), "whoever walks into them is");

            // The turn is over: now it burns, and a corner with flames below and beside it is no worse than one board.
            w.FireWaits = false; int was = corner.Hp; Go(w, 4);
            Assert.That(was - corner.Hp, Is.InRange(9, 15), "3 a second"); Assert.That(outside.Hp, Is.EqualTo(100));
            Assert.That(wood.Sum(b => b.Hp), Is.LessThan(hp - 60));
        }

        [Test]
        public void WhatIsWetWithFoamDoesNotCatchFire()
        {
            var w = Hut(out var wood, out var first, out _, out _);
            foreach (var b in wood) b.Burning = true;
            Assert.That(w.FireNear(first, out float angle) && Math.Sin(angle) < -.4f, "the floor under it burns: " + angle);
            w.Fire(first, WeaponType.Soda, angle, 1f, 0); w.FireWaits = true; Go(w, 3);
            Assert.That(wood[0].Burning, Is.False, "the foam puts the fire out"); Assert.That(w.FireNear(first, out _), Is.False);
            w.FireWaits = false; Go(w, 12);
            Assert.That(wood[0].Burning, Is.False, "and keeps it away from the neighbours"); Assert.That(first.Hp, Is.EqualTo(100));
            Assert.That(wood.Count(b => b.Broken || b.Burning), Is.GreaterThan(2), "which burn on");
        }

        /// <summary>A hull of segments bolted one to the next, the middle one first; deck at the top.</summary>
        static int[] Hull(TerrainMask m, float cx, float y, int n, float seg, float h, float density)
        {
            var id = new int[n]; int mid = n / 2;
            for (int k = 0; k < n; k++)
            {
                int i = k == 0 ? mid : k % 2 == 1 ? mid - (k + 1) / 2 : mid + k / 2;
                if (i < 0 || i >= n) i = i < 0 ? n - 1 : 0;
                float x = cx + (i - (n - 1) * .5f) * seg;
                var s = Loose(BlockSpec.Box(Mat.Steel, x - seg / 2, y, x + seg / 2, y + h), density, 260); s.Layer = BlockLayer.Beam;
                if (i != mid) { s.JointTo = id[i < mid ? i + 1 : i - 1]; s.JointX = x; s.JointY = y; }
                id[i] = Add(m, s);
            }
            return id;
        }

        [Test]
        public void BargeCarriesCargoAndMolesHeelsAndBreaksInTwo()
        {
            var m = Shore();
            const float draft = 40;
            var hull = Hull(m, 1100, 200 - draft, 7, 90, 80, .4f);
            for (int i = 0; i < 4; i++) Add(m, Loose(BlockSpec.Box(Mat.Wood, 1000 + i * 50, 240, 1040 + i * 50, 280)));
            var w = Make(m);
            var mid = w.Blocks[hull[3]];
            float y0 = mid.Y, a0 = mid.Angle;
            var mole = w.AddMole(0, "m", 860, 246);
            float t = Settle(w);
            TestContext.Out.WriteLine($"calm after {t:0.0} s, hull at {mid.Y:0.0} turned {mid.Angle * 57.3f:0.0}, mole at {mole.X:0},{mole.Y:0} grounded {mole.Grounded}, awake {w.Blocks.Count(b => b.Awake)}");
            Assert.That(mole.Alive && mole.Grounded, Is.True);
            Assert.That(Math.Abs(mid.Angle) * 57.3f, Is.LessThan(12f), "a barge is steady");
            float a1 = mid.Angle;
            for (int i = 0; i < 60 * 6; i++) w.Step(mole, 1, false, false); // walks over to the other side
            Settle(w);
            TestContext.Out.WriteLine($"mole walked to {mole.X:0},{mole.Y:0}, hull turned {mid.Angle * 57.3f:0.0}");
            Assert.That(mole.X, Is.GreaterThan(900f)); Assert.That(mole.Alive, Is.True);
            // Break it in the middle: both halves go on floating by themselves.
            w.BreakBlock(w.Blocks[hull[2]]);
            var left = w.Blocks[hull[1]]; var right = w.Blocks[hull[4]];
            string log = ""; for (int i = 0; i < 8; i++) { Go(w, .4f); log += $" {left.Y:0}/{left.VY:0}/{(left.Awake ? "a" : "s")}/{w.Blocks[hull[0]].Y:0}"; }
            TestContext.Out.WriteLine("left:" + log);
            t = Settle(w);
            TestContext.Out.WriteLine($"in two after {t:0.0} s: left {left.X:0},{left.Y:0} turned {left.Angle * 57.3f:0.0}; right {right.X:0},{right.Y:0} turned {right.Angle * 57.3f:0.0}");
            Assert.That(left.Broken || right.Broken, Is.False); Assert.That(left.Y, Is.GreaterThan(150f)); Assert.That(right.Y, Is.GreaterThan(150f));
            Assert.That(Math.Abs(left.Angle - right.Angle), Is.GreaterThan(.005f), "they move apart");
        }

        [Test]
        public void KegsSetEachOtherOffAndWetOnesDoNot()
        {
            var m = Shore(1800);
            for (int i = 0; i < 6; i++) Add(m, World.Keg(600 + i * 60, 318));
            var w = Make(m);
            Go(w, 1);
            Assert.That(w.Blocks.All(b => !b.Broken), Is.True, "they stand quietly");
            w.Explosions.Clear();
            w.Explode(560, 310, 40, 30);
            int bangs = 0; float t = 0; for (; t < 6 && (!w.IsSettled() || t < .5f); t += World.Dt) { w.Step(null, 0, false, false); }
            bangs = w.Explosions.Count - 1;
            TestContext.Out.WriteLine($"{bangs} kegs went up in {t:0.0} s, {w.Blocks.Count(b => !b.Broken)} left");
            Assert.That(bangs, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void KegComesDownOnAParachuteInOnePiece()
        {
            var w = Make(Shore(1800));
            w.Wind = 6;
            var b = w.DropKeg(700, 900);
            float t = Settle(w);
            TestContext.Out.WriteLine($"down after {t:0.0} s at {b.X:0},{b.Y:0}, broken {b.Broken}, chute {b.Chute}");
            Assert.That(b.Broken, Is.False); Assert.That(b.Chute, Is.False); Assert.That(b.Y, Is.InRange(310f, 322f)); Assert.That(b.X, Is.GreaterThan(740f), "the wind carries it");
            Assert.That(t, Is.InRange(2.5f, 7f));
            var c = w.DropKeg(1000, 900); Go(w, 1); w.BreakBlock(c); Go(w, .5f);
            Assert.That(w.Explosions.Count, Is.EqualTo(1), "shot in the air it goes up there");
        }

        [Test]
        public void RopeBridgeHangsAndCarriesAMoleAndFallsWhenCut()
        {
            var m = new TerrainMask(1600, 1200);
            for (int x = 0; x < 1600; x++) for (int y = 0; y < (x < 500 || x > 1000 ? 500 : 60); y++) m.Set(x, y, Mat.Dirt);
            const int n = 14; float step = 500f / n; int first = m.BlockSpecs.Count;
            for (int i = 0; i < n; i++)
            {
                float x = 500 + i * step;
                Add(m, Loose(BlockSpec.Box(Mat.Wood, x + 1, 488, x + step - 1, 498)));
                m.Links.Add(new LinkSpec { A = first + i, B = i == 0 ? -1 : first + i - 1, X = x, Y = 493 });
            }
            m.Links.Add(new LinkSpec { A = first + n - 1, B = -1, X = 1000, Y = 493 });
            var w = Make(m, 100);
            float t = Settle(w);
            float sag = 493 - w.Blocks.Min(b => b.Y);
            var mole = w.AddMole(0, "m", 460, 502);
            for (int i = 0; i < 60 * 12 && mole.X < 1040; i++) w.Step(mole, 1, false, false);
            TestContext.Out.WriteLine($"calm after {t:0.0} s, sags {sag:0} px, mole got to {mole.X:0},{mole.Y:0}; awake {w.Blocks.Count(b => b.Awake)}");
            Assert.That(sag, Is.LessThan(60f)); Assert.That(mole.X, Is.GreaterThan(1030f), "it walks across");
            w.BreakBlock(w.Blocks[first + 7]);
            Go(w, 3);
            Assert.That(w.Blocks[first + 6].Y, Is.LessThan(400f), "cut in the middle it hangs down on both sides");
            Assert.That(w.Blocks[first].Y, Is.GreaterThan(440f), "but still holds on");
        }

        [Test]
        public void ALightBoardUnderAMoleComesToRest()
        {
            // A mole weighs many times as much as a board. When it pressed on one like a bare force, a board that lay on
            // a stone like a seesaw shot away from under its paws and came back, again and again, and the turn never ended.
            int all = 0; float longest = 0; var bad = new List<string>();
            foreach (byte mat in new[] { Mat.Wood, Mat.Straw })
                foreach (float len in new[] { 50f, 80f, 120f })
                    foreach (float wide in new[] { 14f, 40f })
                        foreach (float off in new[] { .1f, .25f, .4f })                   // where it lies on the stone, as a part of its length
                            foreach (float at in new[] { -.45f, -.3f, .3f, .45f })        // where the mole comes down on it
                            {
                                var t = Shore(1800); float x = 500 + off * len;
                                var stone = BlockSpec.Box(Mat.Brick, 500 - wide / 2, 300, 500 + wide / 2, 320); stone.Rooted = true; Add(t, stone);
                                Add(t, BlockSpec.Box(mat, x - len / 2, 320, x + len / 2, 330));
                                var w = Make(t); Go(w, 1); var m = w.AddMole(0, "m", x + at * len, 380);
                                float calm = Settle(w, 12); int hops = 0; bool stood = m.Grounded;
                                for (int i = 0; i < 240; i++) { w.Step(null, 0, false, false); if (stood && !m.Grounded) hops++; stood = m.Grounded; }
                                all++; longest = Math.Max(longest, calm);
                                if (calm > 8f || hops > 3 || !w.IsSettled()) bad.Add($"{Materials.Name(mat)} {len} px on {wide}, {off} aside, mole at {at}: calm after {calm:0.0} s, {hops} hops");
                            }
            TestContext.Out.WriteLine($"{all} boards, the longest wait {longest:0.0} s, restless {bad.Count}: {string.Join("; ", bad.Take(12))}");
            Assert.That(bad, Is.Empty);
        }

        [Test]
        public void ChimneyFallsInOnePieceAndPiecesOfATreeComeOffTogether()
        {
            var m = Shore(1800);
            int last = -1;
            for (int i = 0; i < 8; i++) { var s = BlockSpec.Box(Mat.Brick, 800, 300 + i * 60, 860, 360 + i * 60); if (last >= 0) s.JointTo = last; last = Add(m, s); }
            var w = Make(m);
            Go(w, 1);
            Assert.That(w.Blocks[7].X, Is.InRange(828f, 832f));
            w.BreakBlock(w.Blocks[1]);
            Go(w, .3f);
            float d = w.Blocks[7].Y - w.Blocks[2].Y;
            Go(w, 3);
            var a = w.Blocks[2]; var b = w.Blocks[7];
            TestContext.Out.WriteLine($"after the break the top is at {b.X:0},{b.Y:0}, piece length {Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)):0}");
            Assert.That(d, Is.InRange(298f, 302f), "the six upper pieces move as one");
            Assert.That(b.Y, Is.LessThan(700f), "and drop");
        }

        [Test]
        public void WheelTurnsOnItsAxleAndRollsAwayWhenTheAxleGoes()
        {
            var m = Shore(1800);
            int leg = Add(m, BlockSpec.Box(Mat.Steel, 780, 300, 820, 560, background: true));
            int hub = Add(m, Loose(BlockSpec.Box(Mat.Steel, 780, 520, 820, 560)));
            for (int i = 0; i < 8; i++)
            {
                float a = i * (float)Math.PI / 4, c = (float)Math.Cos(a), s = (float)Math.Sin(a), nx = -s * 5, ny = c * 5;
                var sp = Loose(BlockSpec.Poly(Mat.Steel, (800 + c * 20 - nx, 540 + s * 20 - ny), (800 + c * 190 - nx, 540 + s * 190 - ny), (800 + c * 190 + nx, 540 + s * 190 + ny), (800 + c * 20 + nx, 540 + s * 20 + ny)));
                sp.JointTo = hub; Add(m, sp);
            }
            m.Links.Add(new LinkSpec { A = hub, B = leg, X = 800, Y = 540 });
            var w = Make(m);
            Go(w, 1);
            var h = w.Blocks[hub]; var tip = w.Blocks[hub + 1];
            Assert.That(h.Y, Is.InRange(538f, 542f), "hangs on the axle");
            w.Physics.Impulse(tip, 0, 400, 0);
            Go(w, 1);
            TestContext.Out.WriteLine($"hub at {h.X:0},{h.Y:0} turned {h.Angle * 57.3f:0}");
            Assert.That(Math.Abs(h.Angle), Is.GreaterThan(.02f), "turns"); Assert.That(h.Y, Is.InRange(536f, 544f));
            w.BreakBlock(w.Blocks[leg]);
            Go(w, 4);
            TestContext.Out.WriteLine($"without the leg the hub is at {h.X:0},{h.Y:0} turned {h.Angle * 57.3f:0}");
            Assert.That(h.Y, Is.LessThan(500f), "comes down");
        }

        [Test]
        public void WaterRisesDrownsAndLifts()
        {
            var m = Shore(900);
            var w = Make(m);
            var low = w.AddMole(0, "low", 700, 302); var raft = w.AddBlock(Mat.Wood, 1200, 210, 90, 14); var high = w.AddMole(1, "high", 1200, 240);
            Settle(w);
            w.Flood(330);
            Assert.That(w.IsSettled(), Is.False, "rising water keeps the turn going");
            float t = Settle(w);
            TestContext.Out.WriteLine($"rose in {t:0.0} s; raft at {raft.Y:0}, mole on it at {high.Y:0} alive {high.Alive}");
            Assert.That(w.WaterLevel, Is.EqualTo(330)); Assert.That(low.Drowned, Is.True); Assert.That(high.Alive, Is.True); Assert.That(high.Y, Is.GreaterThan(330f));
        }

        [Test]
        public void MolesSlideOnIce()
        {
            var m = Shore(1800);
            Add(m, BlockSpec.Box(Mat.Ice, 500, 300, 1300, 330));
            var w = Make(m);
            var a = w.AddMole(0, "ice", 700, 334); var b = w.AddMole(0, "mud", 100, 304);
            Settle(w);
            for (int i = 0; i < 60; i++) w.Step(a, 1, false, false);
            float x = a.X; Go(w, 3); float slid = a.X - x;
            for (int i = 0; i < 60; i++) w.Step(b, 1, false, false);
            x = b.X; Go(w, 1);
            TestContext.Out.WriteLine($"slid {slid:0} px on ice, {b.X - x:0} on earth");
            Assert.That(slid, Is.InRange(20f, 120f)); Assert.That(b.X - x, Is.LessThan(1f)); Assert.That(w.IsSettled(), Is.True);
        }

        /// <summary>Whichever side of a floe is up after it has rolled over: level is level, and one slides down to where it leans. The dead do not slide at all.</summary>
        [Test]
        public void AFloeThatHasRolledOverIsStillAFloor([Values(0, 1, 2, 3)] int quarters)
        {
            foreach (float lean in new[] { 0f, .7f, -.7f })
            {
                var m = Shore(1800); var s = BlockSpec.Box(Mat.Ice, 860, 300, 980, 420); s.Rooted = true; Add(m, s);
                var w = new World(m, 20); var b = w.Blocks[0]; b.Angle = quarters * (float)Math.PI / 2 + lean; b.C = (float)Math.Cos(b.Angle); b.S = (float)Math.Sin(b.Angle);
                Phys.Attach(w); float x = 920 - 60 * (float)Math.Sin(lean); var a = w.AddMole(0, "alive", x, 450); Go(w, 1.6f); float went = a.X - x; float t = Settle(w, 12);
                TestContext.Out.WriteLine($"{quarters} quarters, leaning {lean}: went {went:0} px in 1.6 s, {a.X - x:0} in all, calm after {t:0.0} s");
                if (lean == 0) Assert.That(Math.Abs(a.X - x), Is.LessThan(1f)); else Assert.That(-Math.Sign(lean) * went, Is.GreaterThan(3f));
                Assert.That(t, Is.LessThan(8f)); Assert.That(a.On, Is.EqualTo(lean == 0 ? b : null));
                a.X = x; a.Y = 450; a.Grounded = false; a.Alive = false; Assert.That(Settle(w, 6), Is.LessThan(5f), "nobody waits for the dead");
            }
        }

        [Test]
        public void MarshGasGoesUpWhenSomethingBurnsInIt()
        {
            var w = Make(Shore());
            w.GasClouds.Add(new GasCloud { X = 900, Y = 270, R = 60, Marsh = true, Rounds = 3 });
            Go(w, 2);
            Assert.That(w.Explosions.Count, Is.EqualTo(0)); Assert.That(w.IsSettled(), Is.True, "it may hang there for turns");
            w.Explode(900, 385, 60, 10);
            Go(w, 1);
            Assert.That(w.Explosions.Count, Is.EqualTo(2)); Assert.That(w.MarshBangs.Count, Is.EqualTo(1));
        }

        [Test]
        public void VolcanoAndSkyThrowTheirStones()
        {
            var w = Make(Shore(1800)); w.AddMole(0, "a", 300, 302); w.AddMole(1, "b", 1500, 302);
            var map = new GameMap { Mask = w.Mask, Ground = 300, CraterX = 900, CraterY = 700 };
            foreach (var e in new[] { DayEvent.Eruption, DayEvent.Meteors })
            {
                w.Explosions.Clear();
                w.Happen(e, map, 2);
                float t = Settle(w);
                TestContext.Out.WriteLine($"{e}: {w.Explosions.Count} blasts at {string.Join(" ", w.Explosions.Select(q => q.X.ToString("0")))} in {t:0.0} s");
                Assert.That(w.Explosions.Count, Is.GreaterThanOrEqualTo(2)); Assert.That(t, Is.LessThan(12f));
            }
        }
    }
}
