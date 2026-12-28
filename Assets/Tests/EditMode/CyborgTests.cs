using System;
using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>The cyborg: he comes in a crate, stands where he is put, fights like the others, and acid is the end of him.</summary>
    public class CyborgTests
    {
        static readonly int[] All = Enumerable.Range(1, Campaign.Days.Length).ToArray();

        /// <summary>A long field, 300 high, with a mole of each team on it.</summary>
        static World Field(out Mole red, out Mole blue, float x0 = 600, float x1 = 1700, Action<TerrainMask> more = null)
        {
            var t = new TerrainMask(2400, 1100);
            for (int y = 0; y < 300; y++) for (int x = 0; x < 2400; x++) t.Set(x, y, Mat.Dirt);
            more?.Invoke(t);
            var w = Phys.Attach(new World(t, 0));
            red = w.AddMole(0, "a", x0, 300); blue = w.AddMole(1, "b", x1, 300);
            Go(w, .5f);
            return w;
        }

        static void Go(World w, float seconds, Mole who = null, int dir = 0, bool jump = false) { for (int i = 0; i < seconds * 60; i++) w.Step(who, dir, jump, false); }

        static Mole Iron(World w, Mole by, float x, float y = 320) { w.Supply(WeaponType.Cyborg, 1); var m = w.Build(by, "iron", x, y); Assert.That(m, Is.Not.Null); w.Supply(WeaponType.Cyborg, 0); return m; }

        // ---------------- the crate ----------------

        /// <summary>On every day it comes down on dry, firm ground, on nobody's head, and at least one mole can walk to it.</summary>
        [Test, Timeout(300000)]
        public void TheCrateComesDownWhereItCanBeFetched([ValueSource(nameof(All))] int day)
        {
            const int n = 6; int near = 0, both = 0; string said = ""; var bad = new List<string>(); var clock = new System.Diagnostics.Stopwatch();
            for (int seed = 1; seed <= n; seed++)
            {
                var w = DaysTests.Open(day, seed, out var map, out _); Go(w, 1.5f); w.Wind = w.Airless ? 0 : seed * 5 % 13 - 6; w.Damages.Clear();
                clock.Start(); var spot = w.FindDrop(new Random(seed), seed % 2); clock.Stop();
                Assert.That(spot.Found && w.DropCrate(spot), Is.True, $"seed {seed}: no place for it"); Assert.That(w.DropCrate(), Is.False, "one at a time");
                var c = w.Crate; Assert.That(w.Unrest(), Is.Not.Null, "everybody waits for it");
                int t = 0; while (c.Chute && !c.Broken && t < 60 * 14) { w.Step(null, 0, false, false); t++; }
                if (c.Broken || c.Chute) { bad.Add($"seed {seed}: {(c.Broken ? "broken" : "still in the air")} at {c.X:0},{c.Y:0}"); continue; }
                float lx = c.X; Go(w, 2.5f);
                if (c.Broken || c.Y < w.WaterLevel + 12) bad.Add($"seed {seed}: lost at {c.X:0},{c.Y:0}");
                if (Math.Abs(lx - spot.X) > 60 || Math.Abs(c.Y - 18 - spot.Floor) > 40) bad.Add($"seed {seed}: was to come down at {spot.X:0},{spot.Floor:0} and did at {lx:0}, lies at {c.X:0},{c.Y - 18:0}");
                if (c.Speed > 12) bad.Add($"seed {seed}: does not lie still ({c.Speed:0})");
                if (c.X < w.Side || c.X > map.Mask.Width - w.Side) bad.Add($"seed {seed}: out of the picture at {c.X:0}");
                if (w.Damages.Count > 0) bad.Add($"seed {seed}: it hurt somebody");
                float Way(int team) { float best = float.MaxValue; foreach (var m in w.Moles) if (m.Team == team && m.Grounded) { var way = w.WayToCrate(m, 24f); if (way != null) best = Math.Min(best, Long(m, way)); } return best; }
                float a = Way(0), b = Way(1); if (a < 99 || b < 99) near++; if (a < 99 && b < 99) both++;
                string T(float s) => s < 99 ? s.ToString("0.0") : "-";
                said += $" [{c.X:0},{c.Y:0} after {t / 60f:0.0} s, red {T(a)} blue {T(b)}, thought red {T(spot.Red)} blue {T(spot.Blue)}]";
            }
            TestContext.Out.WriteLine($"day {day}: somebody can get there {near}/{n}, both {both}/{n}, {clock.ElapsedMilliseconds / n} ms to find a place;{said}");
            Assert.That(bad, Is.Empty, string.Join("\n", bad) + said);
        }

        /// <summary>About how many seconds a way takes.</summary>
        static float Long(Mole m, List<World.Leg> way) { float s = 0, x = m.X; foreach (var l in way) { s += l.Hop ? 1.1f : Math.Abs(l.X - x) / World.WalkSpeed; x = l.X; } return s; }

        /// <summary>The feet of the computer really get to where its head has been.</summary>
        [Test, Timeout(300000)]
        public void FeetFindTheWay([ValueSource(nameof(All))] int day)
        {
            int ways = 0, got = 0; string said = "";
            for (int seed = 1; seed <= 5; seed++)
            {
                var w = DaysTests.Open(day, seed, out _, out _); Go(w, 1.5f); if (!w.DropCrate()) continue;
                Go(w, 9f); if (w.Crate == null || w.Crate.Chute) continue;
                Mole me = null; List<World.Leg> way = null; float len = float.MaxValue;
                foreach (var m in w.Moles) if (w.WayToCrate(m, 20f) is { Count: > 0 } o && Long(m, o) < len) { me = m; way = o; len = Long(m, o); }
                if (way == null) continue;
                ways++; int tries = 0, t = 0, hp = me.Hp;
                for (; tries < 3 && w.Finds.Count == 0 && way != null; tries++, way = w.WayToCrate(me, 20f))
                {
                    var feet = new Footwork(way);
                    for (int i = 0; i < 60 * 24 && w.Finds.Count == 0 && !feet.Done && !feet.Lost && me.Alive; i++, t++) { feet.Next(me, out int dir, out bool hop); w.Step(me, dir, hop, false); }
                    for (int i = 0; i < 60 && !me.Grounded; i++) w.Step(null, 0, false, false);
                }
                if (w.Finds.Count > 0) got++;
                said += $" [{len:0.0} s: {(w.Finds.Count > 0 ? "got it" : "did not get there, stands at " + $"{me.X:0},{me.Y:0} crate {w.Crate?.X:0},{w.Crate?.Y:0}")} after {t / 60f:0.0} s, {tries} tries, lost {hp - me.Hp} hp]";
            }
            TestContext.Out.WriteLine($"day {day}: {got} of {ways};{said}");
            Assert.That(got, Is.GreaterThanOrEqualTo(ways - 1), said);
        }

        [Test]
        public void WhoeverTouchesItHasTheCyborg()
        {
            var w = Field(out var red, out var blue); Assert.That(w.Has(0, WeaponType.Cyborg) || w.Has(1, WeaponType.Cyborg), Is.False, "nobody starts with one");
            Assert.That(w.DropCrate(), Is.True); Go(w, 8); var c = w.Crate; Assert.That(c.Chute, Is.False);
            red.X = c.X - 60; int t = 0; while (w.Finds.Count == 0 && t++ < 120) w.Step(red, 1, false, false);
            Assert.That(w.Finds.Count, Is.EqualTo(1)); Assert.That(w.Finds[0].MoleId, Is.EqualTo(red.Id));
            Assert.That(c.Broken, Is.True, "the crate is open"); Assert.That(w.Crate, Is.Null);
            Assert.That(w.Left(0, WeaponType.Cyborg), Is.EqualTo(1)); Assert.That(w.Left(1, WeaponType.Cyborg), Is.Zero);
            Go(w, 1); Assert.That(w.Finds.Count, Is.EqualTo(1)); Assert.That(w.Left(0, WeaponType.Cyborg), Is.EqualTo(1));
            Assert.That(red.Hp, Is.EqualTo(100), "it does not hurt to open it");
            Assert.That(w.DropCrate(), Is.True, "another one may come later");
        }

        /// <summary>Somebody who stands right under it has it as soon as it is down; and in the air nobody can reach it.</summary>
        [Test]
        public void ItIsNotCaughtInTheAir()
        {
            var w = Field(out var red, out _); w.DropCrate(); var c = w.Crate; int t = 0;
            for (; t < 60 * 9 && w.Finds.Count == 0; t++) { if (c.Chute) { red.X = c.X; red.Y = 300; red.Grounded = true; Assert.That(w.Finds, Is.Empty); } w.Step(null, 0, false, false); }
            Assert.That(w.Finds.Count, Is.EqualTo(1)); Assert.That(red.Alive, Is.True);
        }

        /// <summary>A post between the two does not matter, a wall does.</summary>
        [TestCase(18, true)]
        [TestCase(90, false)]
        public void AnArmReachesOverAPostButNotThroughAWall(int height, bool got)
        {
            var w = Field(out var red, out _); w.DropCrate(); Go(w, 8); var c = w.Crate; float x = c.X - 40;
            w.AddBlock(BlockSpec.Box(Mat.Concrete, x - 7, 300, x + 7, 300 + height)); Go(w, .5f); Assert.That(w.Finds, Is.Empty);
            red.X = x - 15; red.Y = 301; Go(w, .2f);
            Assert.That(w.Finds.Count, Is.EqualTo(got ? 1 : 0)); Assert.That(c.Broken, Is.EqualTo(got));
        }

        /// <summary>It is made of iron: a grenade does not open it, heavy things do, and then there is nothing to find.</summary>
        [Test]
        public void TheCrateCanBeBlownUp()
        {
            var w = Field(out _, out _); w.DropCrate(); Go(w, 8); var c = w.Crate;
            w.Explode(c.X + 20, c.Y, 45, 45, 1f, 2f); Go(w, 3); Assert.That(c.Broken, Is.False, "a grenade beside it is not enough"); Assert.That(w.Crate, Is.SameAs(c));
            for (int i = 0; i < 6 && !c.Broken; i++) { w.Explode(c.X, c.Y, 95, 75, 1f, 3.5f); Go(w, 3); }
            Assert.That(c.Broken, Is.True); Go(w, .1f); Assert.That(w.Crate, Is.Null); Assert.That(w.Finds, Is.Empty); Assert.That(w.Has(0, WeaponType.Cyborg) || w.Has(1, WeaponType.Cyborg), Is.False);
        }

        // ---------------- setting him down ----------------

        [Test]
        public void HeIsSetDownOnTheFloorUnderTheFinger()
        {
            var w = Field(out var red, out var blue, more: t => t.BlockSpecs.Add(BlockSpec.Box(Mat.Concrete, 900, 300, 1000, 400)));
            Assert.That(w.Build(red, "x", 1200, 700), Is.Null, "there is none yet"); Assert.That(w.Moles.Count, Is.EqualTo(2));
            Assert.That(w.IronSpot(1200, 700, out float x, out float y), Is.True); Assert.That(x, Is.EqualTo(1200)); Assert.That(y, Is.EqualTo(300).Within(1.5), "down to the ground");
            Assert.That(w.IronSpot(950, 700, out _, out y), Is.True); Assert.That(y, Is.EqualTo(400).Within(1.5), "on the roof");
            Assert.That(w.IronSpot(950, 350, out _, out _), Is.False, "not inside a wall");
            Assert.That(w.IronSpot(1200, 280, out _, out y), Is.True, "a finger a little under the grass"); Assert.That(y, Is.EqualTo(300).Within(1.5));
            Assert.That(w.IronSpot(1200, 200, out _, out _), Is.False, "deep in the ground");
            Assert.That(w.IronSpot(red.X + 8, 700, out _, out _), Is.False, "on somebody's head");
            Assert.That(w.IronSpot(-40, 700, out _, out _), Is.False); Assert.That(w.IronSpot(2500, 700, out _, out _), Is.False);
            w.Supply(WeaponType.Cyborg, 1);
            Assert.That(w.Build(red, "x", red.X + 8, 700), Is.Null); Assert.That(w.Left(0, WeaponType.Cyborg), Is.EqualTo(1), "a refusal costs nothing");
            var m = w.Build(red, "Болт", 1200, 700);
            Assert.That(m, Is.Not.Null); Assert.That(m.Iron, Is.True); Assert.That(m.Hp, Is.EqualTo(World.IronHp)); Assert.That(m.Team, Is.Zero); Assert.That(m.Facing, Is.EqualTo(1), "he looks at the enemy");
            Assert.That(w.Moles[m.Id], Is.SameAs(m)); Assert.That(w.Built, Is.EqualTo(new[] { m })); Assert.That(w.Left(0, WeaponType.Cyborg), Is.Zero);
            Assert.That(w.Build(red, "x", 1300, 700), Is.Null, "there was only one");
            Go(w, 1); Assert.That(m.X, Is.EqualTo(1200)); Assert.That(m.Y, Is.EqualTo(300).Within(1.5)); Assert.That(m.Hp, Is.EqualTo(World.IronHp));
        }

        [Test]
        public void NotIntoTheWater()
        {
            var t = new TerrainMask(1200, 800); for (int y = 0; y < 100; y++) for (int x = 0; x < 1200; x++) t.Set(x, y, Mat.Dirt);
            for (int y = 100; y < 300; y++) for (int x = 0; x < 500; x++) t.Set(x, y, Mat.Dirt);
            var w = Phys.Attach(new World(t, 200)); var me = w.AddMole(0, "a", 300, 300); w.AddMole(1, "b", 100, 300); w.Supply(WeaponType.Cyborg, 1);
            Assert.That(w.IronSpot(800, 600, out _, out _), Is.False); Assert.That(w.Build(me, "x", 800, 600), Is.Null);
            Assert.That(w.IronSpot(800, 150, out _, out _), Is.False); Assert.That(w.IronSpot(400, 600, out _, out _), Is.True);
        }

        /// <summary>He is one fighter more: his turn comes at once, then the others go on where they were, and he is not in front of them twice.</summary>
        [Test]
        public void HeTakesTheVeryNextTurn()
        {
            var w = Field(out var a, out _); var b = w.AddMole(0, "b2", 700, 300); var c = w.AddMole(0, "c2", 800, 300);
            Assert.That(w.NextMole(0), Is.SameAs(a)); var iron = Iron(w, a, 1000);
            Assert.That(new[] { w.NextMole(0), w.NextMole(0), w.NextMole(0) }, Is.EqualTo(new[] { iron, b, c }), "first he, then the two that have been waiting");
            var round = new List<Mole>(); for (int i = 0; i < 8; i++) round.Add(w.NextMole(0));
            for (int i = 1; i < round.Count; i++) Assert.That(round[i], Is.Not.SameAs(round[i - 1]), "nobody twice in a row");
            foreach (var m in new[] { a, b, c, iron }) Assert.That(round.Count(o => o == m), Is.EqualTo(2), "everybody as often as the others");
            // Built by the last one in the row: he would be the next anyway, but not after himself.
            var second = Iron(w, c, 1200); Assert.That(w.NextMole(0), Is.SameAs(second)); Assert.That(w.NextMole(0), Is.Not.SameAs(second));
            foreach (var m in new[] { a, b, c, second }) w.Kill(m, false);
            Assert.That(w.NextMole(0), Is.SameAs(iron)); Assert.That(w.NextMole(0), Is.SameAs(iron), "alone he goes every time"); w.Kill(iron, false); Assert.That(w.NextMole(0), Is.Null);
        }

        // ---------------- what he is made of ----------------

        [Test]
        public void HeStandsWhereHeIsPut()
        {
            var w = Field(out var red, out var blue); var iron = Iron(w, red, 1000); Go(w, .3f);
            Go(w, 1, iron, 1); Assert.That(iron.X, Is.EqualTo(1000), "he does not walk"); Go(w, .5f, iron, -1, true); Assert.That(iron.X, Is.EqualTo(1000)); Assert.That(iron.Y, Is.EqualTo(300).Within(1), "nor jump");
            Assert.That(w.Teleport(iron, 1300, 400), Is.False); Assert.That(iron.X, Is.EqualTo(1000));
            w.StartDig(iron, -1f); Go(w, 1); Assert.That(iron.Y, Is.EqualTo(300).Within(1), "nor dig");
            Assert.That(w.Fire(iron, WeaponType.Grenade, 1f, .6f, 3), Is.Not.Null, "but he shoots");
        }

        /// <summary>The same mole of flesh and of iron, side by side in the same trouble.</summary>
        [Test]
        public void AcidEatsHimFireHardlyDoesGasNotAtAll()
        {
            foreach (var (by, dmg, iron) in new[] { (Harm.Blow, 20, 20), (Harm.Fire, 3, 2), (Harm.Fire, 2, 1), (Harm.Acid, 2, 6), (Harm.Acid, 8, 24), (Harm.Gas, 9, 0) })
            {
                var w = Field(out var red, out _); var m = Iron(w, red, 1000); int hp = red.Hp;
                w.Hurt(red, dmg, by); w.Hurt(m, dmg, by);
                Assert.That(hp - red.Hp, Is.EqualTo(dmg)); Assert.That(World.IronHp - m.Hp, Is.EqualTo(iron), by.ToString());
                Assert.That(w.Damages.Count(d => d.MoleId == m.Id), Is.EqualTo(iron > 0 ? 1 : 0)); Assert.That(w.Damages.All(d => d.By == by), Is.True);
            }
        }

        [Test]
        public void AFlaskOfAcidIsWorseForIron()
        {
            int Lost(bool iron, WeaponType with)
            {
                var w = Field(out var red, out var blue); var m = iron ? Iron(w, red, 1000) : w.AddMole(0, "flesh", 1000, 300); m.Hp = 1000; Go(w, .3f);
                blue.X = 1180; blue.Facing = -1; float power = 0, near = 1e9f;
                for (float p = .1f; p <= 1; p += .02f) if (w.SimulateShot(blue, with, 2.5f, p, 3, out float hx, out _) && Math.Abs(hx - 1004) < near) { near = Math.Abs(hx - 1004); power = p; }
                Assert.That(near, Is.LessThan(25), with + " does not reach him"); w.Fire(blue, with, 2.5f, power, 3); w.TakeTurn(1); Go(w, 14); w.TakeTurn(0); Go(w, 6);
                return 1000 - m.Hp;
            }
            int flesh = Lost(false, WeaponType.Acid), steel = Lost(true, WeaponType.Acid), gas0 = Lost(false, WeaponType.Gas), gas1 = Lost(true, WeaponType.Gas);
            TestContext.Out.WriteLine($"a flask of acid takes {flesh} hp of a mole and {steel} of the cyborg; gas {gas0} and {gas1}");
            Assert.That(flesh, Is.GreaterThan(5)); Assert.That(steel, Is.GreaterThan(flesh * 2)); Assert.That(gas0, Is.GreaterThan(5)); Assert.That(gas1, Is.LessThan(5), "at most the knock of the can itself");
        }

        [Test]
        public void HeIsHeavy()
        {
            float Far(bool iron)
            {
                var w = Field(out var red, out _); var m = iron ? Iron(w, red, 1000) : w.AddMole(0, "flesh", 1000, 300); Go(w, .3f);
                w.Explode(970, 312, 55, 45, 1f, 2f); float far = 0; for (int i = 0; i < 240; i++) { w.Step(null, 0, false, false); far = Math.Max(far, Math.Abs(m.X - 1000) + m.Y - 300); }
                return far;
            }
            float flesh = Far(false), steel = Far(true); TestContext.Out.WriteLine($"a grenade throws a mole {flesh:0} px and the cyborg {steel:0}");
            Assert.That(steel, Is.LessThan(flesh * .5f)); Assert.That(steel, Is.GreaterThan(3));
        }

        /// <summary>His boiler takes along whoever stands beside him, but not half of the map.</summary>
        [Test]
        public void HisBoilerBursts()
        {
            var w = Field(out var red, out var blue, 1030, 1200); var iron = Iron(w, red, 1000); Go(w, .3f); w.Damages.Clear();
            w.Kill(iron, false); w.BurstBoiler(iron); Go(w, 1);
            Assert.That(red.Hp, Is.InRange(75, 95), "he stood beside it"); Assert.That(blue.Hp, Is.EqualTo(100)); Assert.That(iron.Alive, Is.False); Assert.That(w.Damages.All(d => d.MoleId == red.Id), Is.True);
        }

        // ---------------- the computer ----------------

        /// <summary>The computer finds him a place on every day: dry, not on something that gives way, and one from where he can hit somebody.</summary>
        [Test, Timeout(300000)]
        public void TheComputerFindsHimAPlace([ValueSource(nameof(All))] int day)
        {
            string said = ""; int found = 0, useful = 0; const int n = 4;
            for (int seed = 1; seed <= n; seed++)
            {
                var w = DaysTests.Open(day, seed, out _, out _); Go(w, 1.5f); var rng = new Random(seed); w.Wind = 0; w.Supply(WeaponType.Cyborg, 1);
                var me = w.Moles.First(m => m.Team == 1);
                if (!Bot.Post(w, me, rng, out float x, out float y)) { said += " [none]"; continue; }
                found++; var iron = w.Build(me, "iron", x, y); Assert.That(iron, Is.Not.Null, $"seed {seed}: {x:0},{y:0}");
                Go(w, 2); Assert.That(iron.Drowned, Is.False); Assert.That(iron.Hp, Is.EqualTo(World.IronHp));
                Assert.That(w.NextMole(1), Is.SameAs(iron)); w.TakeTurn(1);
                var plan = Bot.Plan(w, iron, rng, 0, false, null, day); if (plan.Score > 15) useful++;
                Assert.That(plan.WalkDir, Is.Zero); Assert.That(plan.Weapon, Is.Not.EqualTo(WeaponType.Teleport));
                said += $" [{iron.X:0},{iron.Y:0} {plan.Weapon} {plan.Score:0}]";
            }
            TestContext.Out.WriteLine($"day {day}: {found}/{n} found, {useful} of them can hit somebody;{said}");
            Assert.That(found, Is.GreaterThanOrEqualTo(n - 1), said); Assert.That(useful, Is.GreaterThanOrEqualTo(found - 1), said);
        }

        /// <summary>It knows what he is made of: among all the weapons acid comes up more often against iron than against flesh, gas never.</summary>
        [Test]
        public void TheComputerKnowsWhatHurtsHim()
        {
            int Uses(bool iron, WeaponType what)
            {
                int k = 0;
                for (int seed = 0; seed < 40; seed++)
                {
                    var w = Field(out var red, out var blue); if (iron) { Iron(w, red, 1300); w.Kill(red, false); } else red.X = 1300; Go(w, .2f);
                    w.TakeTurn(1); w.TakeTurn(1); w.TakeTurn(1);
                    if (Bot.Plan(w, blue, new Random(seed), 0, false, null, 99).Weapon == what) k++;
                }
                return k;
            }
            int acid = Uses(true, WeaponType.Acid) + Uses(true, WeaponType.AcidRain), flesh = Uses(false, WeaponType.Acid) + Uses(false, WeaponType.AcidRain), gas = Uses(true, WeaponType.Gas);
            TestContext.Out.WriteLine($"of 40 shots with acid: at the cyborg {acid}, at a mole {flesh}; gas at the cyborg {gas}");
            Assert.That(acid, Is.GreaterThan(flesh + 3)); Assert.That(gas, Is.Zero);
        }
    }
}
