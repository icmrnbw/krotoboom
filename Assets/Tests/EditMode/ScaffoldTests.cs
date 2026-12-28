using System;
using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>The high place: scaffolds that hang on cables from cranes on the tops of skyscrapers.</summary>
    public class ScaffoldTests
    {
        static World Open(out GameMap map, bool moles = true, int seed = 1)
        {
            var l = Campaign.Days.First(d => d.Build == Maps.Scaffolds); map = l.Build(seed, l);
            var w = Phys.Attach(map.Open());
            if (moles) foreach (var s in map.Spawns) w.AddMole(s.Team, "m" + w.Moles.Count, s.X, s.Y);
            Go(w, 1f);
            return w;
        }

        static void Go(World w, float seconds) { for (int t = 0; t < 60 * seconds; t++) w.Step(null, 0, false, false); }

        /// <summary>The links of the four cables of one side, from its outer end to the one next to the abyss, each from the top down.</summary>
        static List<List<Block>> Cables(World w, bool right) =>
            w.Blocks.Where(b => b.Pic == "cable" && b.X > w.Mask.Width * .5f == right).GroupBy(b => (int)Math.Round(b.HomeX)).OrderBy(g => right ? -g.Key : g.Key).Select(g => g.OrderByDescending(b => b.HomeY).ToList()).ToList();
        static List<Block> Decks(World w, bool right) => w.Blocks.Where(b => b.Mat == Mat.Wood && b.Layer == BlockLayer.Beam && b.Sway > 0 && b.X > w.Mask.Width * .5f == right).ToList();
        static float Tilt(IEnumerable<Block> decks) => decks.Where(b => !b.Broken).Select(b => Math.Abs(b.Angle) * 57.3f).DefaultIfEmpty(0).Average();
        static float Drop(IEnumerable<Block> decks) => decks.Select(b => b.Broken ? 999 : b.HomeY - b.Y).Average();

        static string Told(World w, bool right)
        {
            var decks = Decks0(w, right);
            return $"tilt {Tilt(decks):0.0} drop {Drop(decks):0} decks {decks.Count(b => !b.Broken)}, cables {string.Join(" ", _cables[right ? 1 : 0].Select(c => c.Count(b => !b.Broken) + ":" + string.Join("/", c.Select(b => b.Pull.ToString("0")))))}, moles {string.Join(" ", w.Moles.Select(m => $"{m.X:0},{m.Y:0} {m.Hp}"))}, {w.Unrest() ?? "calm"}" +
                string.Concat(w.Blocks.Where(b => !b.Broken && b.Awake && b.Speed > 12).Take(2).Select(b => $" [#{b.Id} {b.Pic ?? "mat " + b.Mat} at {b.X:0},{b.Y:0} v {b.VX:0},{b.VY:0} w {b.W:0.00}]"));
        }
        // What belonged to which side at the start: later everything may lie anywhere.
        static readonly List<List<Block>>[] _cables = new List<List<Block>>[2]; static readonly List<Block>[] _decks = new List<Block>[2];
        static List<Block> Decks0(World w, bool right) => _decks[right ? 1 : 0];
        static World Begin(out GameMap map, bool moles = true)
        {
            var w = Open(out map, moles);
            for (int i = 0; i < 2; i++) { _cables[i] = Cables(w, i == 1); _decks[i] = Decks(w, i == 1); Assert.That(_cables[i].Count, Is.EqualTo(4)); Assert.That(_decks[i].Count, Is.EqualTo(6)); }
            return w;
        }

        [Test]
        public void WithOneCableLessItStillHangs([Values(0, 1, 2, 3)] int which)
        {
            var w = Begin(out _); w.BreakBlock(_cables[0][which][1]); Go(w, 9);
            TestContext.Out.WriteLine(Told(w, false));
            Assert.That(Drop(_decks[0]), Is.LessThan(12)); Assert.That(Tilt(_decks[0]), Is.LessThan(5));
            Assert.That(_cables[0].Count(c => c.All(b => !b.Broken)), Is.EqualTo(3)); Assert.That(w.Moles.All(m => m.Hp == 100)); Assert.That(w.IsSettled(3), w.Unrest(3));
        }

        [Test]
        public void WithTwoLessOnOneSideItComesDown([Values(0, 2)] int first)
        {
            var w = Begin(out var map); w.BreakBlock(_cables[1][first][0]); w.BreakBlock(_cables[1][first + 1][2]);
            float when = 0; for (; when < 25 && (when < 3 || !w.IsSettled(when)); when += .5f) { Go(w, .5f); if (when % 4 == 0) TestContext.Out.WriteLine($"{when + .5f:0.0} s: {Told(w, true)}"); }
            Assert.That(Drop(_decks[1]), Is.GreaterThan(110), "the scaffold is down"); Assert.That(w.IsSettled(when), $"{when} s: {w.Unrest(when)}");
            Assert.That(w.Moles.Where(m => m.Team == 1).Sum(m => m.Hp), Is.LessThan(230), "and it has cost them something");
            Assert.That(Drop(_decks[0]), Is.LessThan(1), "the other one hangs as before"); Assert.That(w.Moles.Where(m => m.Team == 0).All(m => m.Hp == 100));
        }

        /// <summary>"They can be destroyed, but they have a certain strength": so many rockets right at the foot of a cable, and so many sticks of dynamite.</summary>
        [Test]
        public void ACableTakesMoreThanOneHit()
        {
            foreach (var (t, from, to) in new[] { (WeaponType.Rocket, 2, 4), (WeaponType.Grenade, 2, 5), (WeaponType.Dynamite, 1, 2) })
            {
                var w = Begin(out _, false); var link = _cables[0][3][2]; int n = 0; var d = Weapons.Def(t);
                while (!link.Broken && n < 9) { n++; w.Explode(link.X + 14, link.Y - 34, d.Radius, d.Damage, d.StoneFactor, d.BlockPower); Go(w, 1.5f); }
                TestContext.Out.WriteLine($"{t}: {n}, {Told(w, false)}");
                Assert.That(n, Is.InRange(from, to), t.ToString());
            }
        }

        /// <summary>A mole shoots over its own cables without touching them, and hits those of the others.</summary>
        [Test]
        public void ShotsFromAfarHitCables()
        {
            var w = Begin(out _); var me = w.Moles.First(m => m.Team == 0 && m.Y > 1000); int own = 0, theirs = 0, arm = 0; var near = new HashSet<int>();
            for (int a = 10; a <= 80; a += 2)
                for (int p = 30; p <= 100; p += 5)
                {
                    if (!w.SimulateShot(me, WeaponType.Rocket, a * (float)Math.PI / 180f, p / 100f, 3, out float x, out float y)) continue;
                    var b = w.BlockAt(x, y, 3, true); if (b == null) continue;
                    if (b.Holds > 0) { if (b.X < w.Mask.Width * .5f) own++; else { theirs++; near.Add(b.Id); } }
                    if (b.Pic == "arm" && b.X > w.Mask.Width * .5f) arm++;
                }
            TestContext.Out.WriteLine($"own cables hit {own} times, theirs {theirs} ({near.Count} links), their crane {arm}");
            Assert.That(own, Is.Zero); Assert.That(theirs, Is.GreaterThan(3)); Assert.That(arm, Is.GreaterThan(1));
            // A heavy round, straight across: hurts the first cable badly, the second less, and does not get to the others.
            float at = w.Mask.Width - me.X; var row = _cables[1].Select(c => c[1]).ToList(); var hp = row.Select(b => b.Hp).ToList();
            var first = row.OrderBy(b => b.X).First(); w.Fire(me, WeaponType.AntiTank, (float)Math.Atan2(first.Y - me.Y - World.HandY, first.X - me.X), 1, 0); Go(w, 1);
            var lost = row.Select((b, i) => hp[i] - b.Hp).Reverse().ToList(); TestContext.Out.WriteLine("anti-tank rifle takes " + string.Join(" ", lost.Select(v => v.ToString("0"))));
            Assert.That(lost[0], Is.InRange(50, 120)); Assert.That(lost[1], Is.InRange(30, 90)); Assert.That(lost[3], Is.Zero);
        }

        /// <summary>The computer would rather cut a cable that carries more already.</summary>
        [Test]
        public void TheComputerKnowsWhatACableIsWorth()
        {
            int first = 0, second = 0;
            for (int seed = 0; seed < 6; seed++)
                for (int cut = 0; cut < 2; cut++)
                {
                    var w = Begin(out _); if (cut == 1) { w.BreakBlock(_cables[1][3][1]); Go(w, 5); }
                    var me = w.Moles.Where(m => m.Team == 0).ToList()[seed % 3]; var plan = Bot.Plan(w, me, new Random(seed), 0.01f, false, null, 13);
                    if (plan.WalkDir != 0 || Weapons.Straight(plan.Weapon) || Weapons.Targeted(plan.Weapon)) continue;
                    if (w.Cables.Any(b => !b.Broken && b.X > w.Mask.Width * .5f && World.Share(b, plan.HitX, plan.HitY, 60, 50) > .15f)) { if (cut == 0) first++; else second++; }
                    TestContext.Out.Write($"[{cut}] {plan.Weapon} at {plan.HitX:0},{plan.HitY:0} worth {plan.Score:0}; ");
                }
            TestContext.Out.WriteLine($"cables: {first} of 6 before, {second} of 6 when one is gone");
            Assert.That(second, Is.GreaterThan(1), "with one gone the next is worth a shot"); Assert.That(second, Is.GreaterThanOrEqualTo(first));
        }

        /// <summary>One fire is not the end of a scaffold: how many turns it stands if nobody puts it out, and what that costs those who stand on it.</summary>
        [Test]
        public void OneFireIsNotTheEndOfAScaffold([Values(WeaponType.Napalm, WeaponType.Molotov)] WeaponType with, [Values(WeatherKind.Clear, WeatherKind.Windy)] WeatherKind sky)
        {
            int turns = 0, lost = 0; const int n = 4, most = 12;
            for (int seed = 1; seed <= n; seed++)
            {
                var w = Begin(out _); w.Weather = sky; var me = w.Moles.First(m => m.Team == 0 && m.Y > 1000);
                if (with == WeaponType.Napalm) w.Call(me, with, w.Mask.Width - me.X - 130 + seed * 30);
                else
                {
                    float best = 1e9f, angle = 1, power = 1; float tx = w.Mask.Width - me.X - 120 + seed * 40;
                    for (int a = 20; a <= 70; a += 2) for (int q = 40; q <= 100; q += 4)
                        if (w.SimulateShot(me, with, a * .01745f, q * .01f, 3, out float x, out float y) && Math.Abs(x - tx) + Math.Abs(y - Decks0(w, true)[2].Y) * .2f is var d && d < best) { best = d; angle = a * .01745f; power = q * .01f; }
                    w.Fire(me, with, angle, power, 3);
                }
                int down = most; string told = "";
                for (int turn = 1; turn <= most; turn++)
                {
                    w.FireWaits = false; Go(w, turn == 1 ? 11 : 8); w.FireWaits = true; Go(w, 2);
                    int fires = w.Blocks.Count(b => b.Burning && !b.Broken && b.X > w.Mask.Width * .5f), up = _decks[1].Count(b => !b.Broken && b.HomeY - b.Y < 60);
                    told += $" {turn}: {fires} burn, {up} decks, hp {w.Moles.Where(m => m.Team == 1 && m.Alive).Sum(m => m.Hp)};";
                    if (up < 3) { down = turn; break; }
                    if (fires == 0) break;
                }
                turns += down; lost += 300 - w.Moles.Where(m => m.Team == 1 && m.Alive).Sum(m => m.Hp);
                TestContext.Out.WriteLine($"{with} {sky} {seed}: stood {down} turns.{told}");
            }
            TestContext.Out.WriteLine($"=> {with} {sky}: {turns / (float)n:0.0} turns, cost {lost / n} of 300");
            Assert.That(turns, Is.EqualTo(n * most), "scorched, but it hangs"); Assert.That(lost / n, Is.InRange(40, 170), "and it hurts");
        }

        [Test]
        public void ACraneFallsWithAllThatHangsOnIt([Values(false, true)] bool dug)
        {
            var w = Begin(out var map); var foot = w.Blocks.Find(b => b.Rooted && b.X < w.Mask.Width * .5f);
            if (dug) for (int i = -2; i <= 2; i++) { var c = w.Mask.Carve((int)foot.X + i * 34, (int)foot.Y - 40, 34, 1f, 2); w.Dirty.Add(c); w.GroundDirty.Add(c); }
            else w.BreakBlock(foot);
            var mast = w.Blocks.Where(b => b.Pic == "mast" && b.X < w.Mask.Width * .5f).ToList(); float top = mast.Max(b => b.Y);
            float when = 0; for (; when < 25 && (when < 3 || !w.IsSettled(when)); when += .5f) { Go(w, .5f); if (when % 4 == 0) TestContext.Out.WriteLine($"{when + .5f:0.0} s: {Told(w, false)}"); }
            Assert.That(w.IsSettled(when), $"{when} s: {w.Unrest(when)}");
            Assert.That(mast.Where(b => !b.Broken).Select(b => b.Y).DefaultIfEmpty(0).Max(), Is.LessThan(top - 150), "the mast has fallen over");
            Assert.That(Drop(_decks[0]), Is.GreaterThan(100)); Assert.That(Drop(_decks[1]), Is.LessThan(1));
        }

        [Test]
        public void PiecesHoldOnByTheirOtherBolts()
        {
            var w = Begin(out _, false); float x0 = _decks[0].Min(b => b.X - b.Radius);
            // Of the two posts that carry a half of the middle deck one is enough.
            var posts = w.Blocks.Where(b => b.Mat == Mat.Steel && b.Sway > 2 && b.Verts.Max(v => v.x) < 6 && b.X < w.Mask.Width * .5f && Math.Abs(b.Y - 956) < 30).OrderBy(b => b.X).ToList();
            Assert.That(posts.Count, Is.EqualTo(4));
            w.BreakBlock(posts[1]); Go(w, 4);
            TestContext.Out.WriteLine(Told(w, false)); Assert.That(Drop(_decks[0]), Is.LessThan(3));
            // Without the other three the lower half hangs on the stairs and a brace; without those it falls.
            foreach (var p in posts) w.BreakBlock(p);
            foreach (var b in w.Blocks.Where(b => b.IsStairs && b.X < w.Mask.Width * .5f && b.Y > 900).ToList()) w.BreakBlock(b);
            foreach (var b in w.Blocks.Where(b => b.Mat == Mat.Steel && b.Sway > 2 && Math.Abs(b.Y - 956) < 40 && b.X < w.Mask.Width * .5f).ToList()) w.BreakBlock(b);
            Go(w, 6); TestContext.Out.WriteLine(Told(w, false));
            var low = _decks[0].OrderBy(b => b.HomeY).Take(4).ToList(); var high = _decks[0].OrderBy(b => b.HomeY).Skip(4).ToList();
            Assert.That(Drop(low), Is.GreaterThan(150), "the lower half is down"); Assert.That(Drop(high), Is.LessThan(3), "the upper one still hangs");
        }

        /// <summary>From the end of the lower deck a mole gets down to the shed: boards at the ends stop those who walk, not those who jump.</summary>
        [Test]
        public void OverTheBoardsAtTheEndsOnlyWithAJump()
        {
            var w = Begin(out _); var m = w.Moles.First(q => q.Team == 0 && q.Y < 800); float y = m.Y;
            for (int i = 0; i < 60 * 3; i++) w.Step(m, -1, false, false);
            TestContext.Out.WriteLine($"stops at {m.X:0},{m.Y:0}"); Assert.That(m.Y, Is.EqualTo(y).Within(12)); Assert.That(m.X, Is.LessThan(_decks[0].Min(b => b.X - b.Radius) + 30));
            w.Step(m, -1, true, false); for (int i = 0; i < 60 * 3; i++) w.Step(m, 0, false, false);
            TestContext.Out.WriteLine($"lands at {m.X:0},{m.Y:0}, hp {m.Hp}"); Assert.That(m.Y, Is.InRange(540, 640), "on the shed"); Assert.That(m.Hp, Is.GreaterThan(80));
        }

        [Test]
        public void TheCloudsCarryNothing()
        {
            var w = Begin(out var map, false); float x = map.Mask.Width * .5f;
            var plank = w.AddBlock(Mat.Wood, x, 400, 40, 10); var m = w.AddMole(0, "falls", x + 200, 500);
            for (int i = 0; i < 6; i++) w.Pour(Liquid.Oil, x - 200 + i, 300, 0, 0);
            var shooter = w.AddMole(1, "foams", 1016, map.Ground + 2); shooter.Facing = 1; w.Fire(shooter, WeaponType.FoamGun, -1.2f, .1f, 0);
            Go(w, 5);
            Assert.That(plank.Broken, "the plank is gone"); Assert.That(!m.Alive && m.Drowned, "so is the mole"); Assert.That(w.DropCount, Is.Zero, "and the oil");
            foreach (var b in w.Blocks) if (b.IsFoam && !b.Broken) Assert.That(b.Y, Is.GreaterThan(w.WaterLevel + 40), "foam does not float on clouds");
        }
    }
}
