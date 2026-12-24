using System;
using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    public class FoamTests
    {
        /// <summary>A cliff on the left up to y = 700, a floor at 200, water below 60 on the right.</summary>
        static World Cliff(int cliff = 400, int floorEnd = 1600)
        {
            var m = new TerrainMask(1600, 1200);
            for (int y = 0; y < 700; y++)
                for (int x = 0; x < 1600; x++)
                    if (x < cliff || (y < 200 && x < floorEnd)) m.Set(x, y, Mat.Dirt);
            return Phys.Attach(new World(m, 60));
        }

        static void Go(World w, float seconds) { for (int i = 0; i < seconds * 60; i++) w.Step(null, 0, false, false); }

        static List<Block> Row(World w, float x, float y, int n, int rows = 1, float step = 21f)
        {
            var l = new List<Block>();
            for (int i = 0; i < n; i++)
                for (int k = 0; k < rows; k++) l.Add(w.AddFoam(x + i * step + (k % 2) * step * 0.5f, y - k * 18f, 16f));
            return l;
        }

        /// <summary>Writes the scene down for a look at it (only when KROTO_DUMP names a folder).</summary>
        static void Dump(World w, string name)
        {
            string dir = Environment.GetEnvironmentVariable("KROTO_DUMP");
            if (string.IsNullOrEmpty(dir)) return;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"size {w.Mask.Width} {w.Mask.Height} {w.WaterLevel}");
            for (int x = 0; x < w.Mask.Width; x += 4)
            {
                int y = w.Mask.Height - 1; while (y > 0 && !w.Mask.Solid(x, y)) y--;
                sb.AppendLine($"g {x} {y}");
            }
            foreach (var b in w.Blocks)
            {
                if (b.Broken) continue;
                sb.Append($"b {b.Mat} {b.X:0.0} {b.Y:0.0} {b.Radius:0.0}");
                for (int i = 0; i < b.Verts.Length; i++) { b.World(i, out float x, out float y); sb.Append($" {x:0.0} {y:0.0}"); }
                sb.AppendLine();
            }
            foreach (var m in w.Moles) sb.AppendLine($"m {m.X:0} {m.Y:0} {m.Team}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, name + ".txt"), sb.ToString());
        }

        static void Settle(World w, float max = 20) { for (int i = 0; i < max * 60 && (!w.IsSettled() || i < 30); i++) w.Step(null, 0, false, false); }

        [Test]
        public void ATowerThatIsMerelyTouchedStaysUp()
        {
            foreach (int seed in new[] { 12345, 7, 42, 99 })
            {
                var w = Phys.Attach(new World(TwoTowersMap.Generate(seed, new List<SpawnPoint>(), 3), TwoTowersMap.WaterLevel));
                for (int k = 0; k < 6; k++)
                {
                    foreach (var b in w.Blocks) w.Physics.Impulse(b, 0, 0, 0);
                    int t = 0; for (; t < 600; t++) { w.Step(null, 0, false, false); if (t > 5 && !w.Blocks.Any(b => b.Awake)) break; }
                    float worst = w.Blocks.Max(b => b.Broken ? 999 : Math.Abs(b.X - b.HomeX));
                    var far = w.Blocks.OrderByDescending(b => Math.Abs(b.X - b.HomeX)).First();
                    string what = $"{Materials.Name(far.Mat)} {far.Layer} #{far.Id}, {far.Mass:0} kg at {far.HomeX:0},{far.HomeY:0}";
                    if (k == 5) TestContext.Out.WriteLine($"map {seed}: leans {worst:0.0} px after 6 touches, last one took {t / 60f:0.0} s");
                    Assert.That(worst, Is.LessThan(6f), $"map {seed}, touch {k + 1}: {what} slid");
                    Assert.That(t, Is.LessThan(60 * 5), $"map {seed}, touch {k + 1}: goes on creaking");
                }
            }
        }

        [Test]
        public void ShortRowHoldsLongRowTearsThickRowReachesFurther()
        {
            string log = "";
            var tips = new Dictionary<(int, int), float>();
            foreach (var (rows, n) in new[] { (1, 7), (1, 16), (2, 10), (3, 12), (3, 26) })
            {
                var w = Cliff();
                var row = Row(w, 406, 640, n, rows);
                Go(w, 6);
                float low = row.Min(b => b.Y);
                tips[(rows, n)] = 640 - low;
                log += $" {rows}x{n}: lowest {640 - low:0} px down;";
            }
            TestContext.Out.WriteLine(log);
            Assert.That(tips[(1, 7)], Is.InRange(2f, 60f), "bends but holds");
            Assert.That(tips[(1, 16)], Is.GreaterThan(300f), "too long: tears off and falls");
            Assert.That(tips[(2, 10)], Is.LessThan(90f), "two bubbles thick reaches 200 px");
            Assert.That(tips[(3, 12)], Is.LessThan(110f), "three bubbles thick reaches 250 px");
            Assert.That(tips[(3, 26)], Is.GreaterThan(300f), "but not for ever");
        }

        [Test]
        public void MoleWalksOutOnAFoamLedgeAndItBends()
        {
            var w = Cliff();
            var row = Row(w, 406, 680, 9, 2);
            Go(w, 3);
            float before = row[16].Y;
            var m = w.AddMole(0, "m", 380, 702);
            for (int i = 0; i < 60 * 6 && m.X < 550; i++) w.Step(m, 1, false, false);
            Go(w, 3);
            TestContext.Out.WriteLine($"mole at {m.X:0},{m.Y:0}; the end went from {before:0} to {row[16].Y:0}");
            Assert.That(m.X, Is.GreaterThan(540f)); Assert.That(m.Y, Is.GreaterThan(600f)); Assert.That(m.Alive, Is.True);
            Assert.That(row[16].Y, Is.LessThan(before - 2f), "it bends under the weight");
            Assert.That(w.IsSettled(), Is.True);
        }

        [Test]
        public void MolesClimbFoamWithTheirClaws()
        {
            var w = Cliff();
            // A lumpy column 200 px high against the cliff: a ladder.
            for (int i = 0; i < 10; i++) w.AddFoam(410 + (i % 2) * 8, 214 + i * 21, 16);
            Go(w, 1);
            var m = w.AddMole(0, "m", 470, 202);
            for (int i = 0; i < 60 * 10 && !(m.X < 425); i++) w.Step(m, -1, false, false);
            TestContext.Out.WriteLine($"mole at {m.X:0},{m.Y:0}");
            Assert.That(m.Y, Is.GreaterThan(400f));
            Go(w, 1);
            Assert.That(m.Alive, Is.True);
        }

        [Test]
        public void SpanBetweenTwoCliffsCarriesAMoleAcross()
        {
            var w = Cliff();
            for (int y = 0; y < 700; y++) for (int x = 720; x < 1100; x++) w.Mask.Set(x, y, Mat.Dirt);
            w.Physics.GroundChanged(new DirtyRect { XMin = 0, YMin = 0, XMax = 1600, YMax = 1200 });
            Row(w, 406, 685, 16, 2, 20.6f);
            Go(w, 4);
            var m = w.AddMole(0, "m", 380, 702);
            for (int i = 0; i < 60 * 9 && m.X < 740; i++) w.Step(m, 1, false, false);
            Assert.That(m.X, Is.GreaterThan(735f), $"stopped at {m.X:0},{m.Y:0}");
            Assert.That(m.Y, Is.GreaterThan(660f)); Assert.That(m.Alive, Is.True);
        }

        [Test]
        public void GunPoursALumpThatStaysAndTheTurnEnds()
        {
            var w = Cliff();
            var m = w.AddMole(0, "m", 600, 202);
            Go(w, 1);
            w.Fire(m, WeaponType.FoamGun, 0.5f, 0.35f, 0);
            Assert.That(w.IsSettled(), Is.False);
            int t = 0; for (; t < 60 * 20 && !(w.IsSettled() && t > 60); t++) w.Step(null, 0, false, false);
            var foam = w.Blocks.Where(b => b.IsFoam && !b.Broken).ToList();
            float x0 = foam.Min(b => b.X), x1 = foam.Max(b => b.X), y1 = foam.Max(b => b.Y);
            TestContext.Out.WriteLine($"{foam.Count} bubbles, x {x0:0}..{x1:0}, up to {y1:0}, settled after {t / 60f:0.0} s");
            Dump(w, "pile");
            Assert.That(foam.Count, Is.InRange(18, 30));
            Go(w, 1);
            Assert.That(foam.All(b => b.Grow >= 1f), Is.True);
            Assert.That(y1, Is.GreaterThan(240f), "piles up into cover");
            Assert.That(t, Is.LessThan(60 * 9));
        }

        [Test]
        public void FoamNeverSwallowsAMole()
        {
            var w = Cliff();
            var foe = w.AddMole(1, "foe", 760, 202);
            var m = w.AddMole(0, "m", 600, 202);
            Go(w, 1);
            foreach (var (a, p) in new[] { (0.5f, 0.3f), (0.3f, 0.35f), (0.8f, 0.3f) }) { w.Fire(m, WeaponType.FoamGun, a, p, 0); Settle(w); }
            foreach (var q in w.Moles)
                foreach (var b in w.Blocks)
                {
                    float dx = b.X - Math.Max(q.X - 6, Math.Min(q.X + 6, b.X)), dy = b.Y - Math.Max(q.Y, Math.Min(q.Y + 22, b.Y));
                    Assert.That(Math.Sqrt(dx * dx + dy * dy), Is.GreaterThan(b.Radius * 0.85f), $"{q.Name} is inside a bubble");
                }
            Assert.That(foe.Hp, Is.EqualTo(100), "foam does not hurt");
        }

        [Test]
        public void FoamClosesAHoleAndTakesABullet()
        {
            var w = Cliff();
            var m = w.AddMole(0, "m", 600, 202); var foe = w.AddMole(1, "foe", 900, 202);
            Go(w, 1);
            for (int i = 0; i < 4; i++) { Row(w, 700, 216 + i * 20, 3); }
            Go(w, 2);
            float cost = w.LineCost(m, foe.X, foe.Y + 25, 100f, out _, out _);
            Assert.That(cost, Is.GreaterThan(5.5f), "stops a machine gun bullet");
            w.Fire(m, WeaponType.MachineGun, 0f, 1f, 0); Settle(w);
            TestContext.Out.WriteLine($"cost {cost:0}, foe {foe.Hp} HP, {w.FoamCount} of 12 bubbles left");
            Assert.That(foe.Hp, Is.GreaterThan(90), "a lump takes nearly a whole burst");
            Assert.That(w.FoamCount, Is.LessThan(12), "and suffers");
        }

        [Test]
        public void FoamBurnsAway()
        {
            var w = Cliff();
            var row = Row(w, 500, 214, 12);
            Go(w, 1);
            row[0].Burning = true;
            Go(w, 25);
            int left = row.Count(b => !b.Broken);
            TestContext.Out.WriteLine($"{left} of 12 left after 25 s");
            Assert.That(left, Is.LessThan(5));
        }

        [Test]
        public void FoamFallsWhenTheGroundItHangsOnGoes()
        {
            var w = Cliff();
            var row = Row(w, 406, 640, 5, 2);
            Go(w, 2);
            Assert.That(row[8].Y, Is.GreaterThan(600f));
            w.Explode(380, 640, 60, 5, 1f, 0f); // a crater in the cliff, harmless to the foam
            Settle(w);
            Assert.That(row.Where(b => !b.Broken).Max(b => b.Y), Is.LessThan(400f), "nothing holds it any more");
            Assert.That(row.Count(b => !b.Broken), Is.GreaterThan(5), "soft landing");
        }

        [Test]
        public void FoamRaftFloatsAndCarriesAMoleOverTheWater()
        {
            // Two banks 230 px apart with water between them.
            var m = new TerrainMask(1200, 800);
            for (int y = 0; y < 150; y++) for (int x = 0; x < 1200; x++) if (x < 400 || x > 630) m.Set(x, y, Mat.Dirt);
            var w = Phys.Attach(new World(m, 130));
            var mole = w.AddMole(0, "m", 370, 152);
            Go(w, 1);
            // Sweeps the stream from the far end back to the mole while it pours.
            int shots = 0;
            for (; shots < 4 && mole.X < 640; shots++)
            {
                w.Fire(mole, WeaponType.FoamGun, 0.35f, 0.42f, 0);
                for (int i = 0; i < 60 * 3; i++) { w.Steer(mole, 0.35f, Math.Max(0.1f, 0.42f - 0.34f * i / 130f)); w.Step(null, 0, false, false); }
                Settle(w);
                Dump(w, "raft" + shots);
                for (int i = 0; i < 60 * 14 && mole.X < 645; i++)
                {
                    if (w.Blocks.All(b => b.Broken || b.X < mole.X + 8) && mole.X > 380 && mole.X < 615) break; // the end of the raft
                    w.Step(mole, 1, false, false);
                }
                Settle(w);
                TestContext.Out.WriteLine($"shot {shots + 1}: {w.FoamCount} bubbles, mole at {mole.X:0},{mole.Y:0} {(mole.Alive ? "" : "drowned")}");
                Assert.That(mole.Alive, Is.True);
            }
            Assert.That(mole.X, Is.GreaterThan(632f), "got across");
            Assert.That(shots, Is.LessThanOrEqualTo(3));
        }

        [Test]
        public void FoamSticksToATowerAndLeavesItStanding()
        {
            var spawns = new List<SpawnPoint>();
            var w = Phys.Attach(new World(TwoTowersMap.Generate(12345, spawns, 3), TwoTowersMap.WaterLevel));
            foreach (var s in spawns) w.AddMole(s.Team, "m", s.X, s.Y);
            Go(w, 2);
            TestContext.Out.WriteLine($"before foam {w.Blocks.Count(b => !b.InPlace)} out of place");
            int before = w.Blocks.Count;
            var me = w.Moles.First(q => q.Team == 0);
            for (int k = 0; k < 3; k++)
            {
                w.Fire(me, WeaponType.FoamGun, 0.2f + 0.2f * k, 0.12f + 0.1f * k, 0);
                Settle(w);
                TestContext.Out.WriteLine($"shot {k}: awake {w.Blocks.Count(b => b.Awake && !b.Broken && b.X < 1450)} left, {w.Blocks.Count(b => b.Awake && !b.Broken && b.X > 1450)} right");
            }
            Dump(w, "tower");
            foreach (var b in w.Blocks.Take(before).Where(b => b.Broken || !b.InPlace).Take(12))
                TestContext.Out.WriteLine($"  block {b.Id} mat {b.Mat} {b.Layer}: {(b.Broken ? "broken" : "")} moved {b.X - b.HomeX:0.0},{b.Y - b.HomeY:0.0} turned {b.Angle - b.HomeAngle:0.00} home {b.HomeX:0},{b.HomeY:0}");
            int moved = w.Blocks.Take(before).Count(b => b.Broken || !b.InPlace);
            TestContext.Out.WriteLine($"{w.FoamCount} bubbles; {moved} blocks of the towers out of place");
            Assert.That(moved, Is.LessThanOrEqualTo(1));
        }
    }
}
