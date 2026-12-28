using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>Every day of the campaign has to begin in one piece and be playable to its end.</summary>
    public class DaysTests
    {
        static readonly int[] All = Enumerable.Range(1, Campaign.Days.Length).ToArray();

        /// <param name="free">A free fight: everybody has a hundred lives and all the weapons from the start.</param>
        internal static World Open(int day, int seed, out GameMap map, out LevelDef l, List<BlockSpec> specs = null, bool free = false)
        {
            l = Campaign.Days[day - 1];
            map = l.Build(seed, l);
            specs?.AddRange(map.Mask.BlockSpecs);
            var w = Phys.Attach(map.Open());
            var n = new int[2];
            foreach (var s in map.Spawns) { var m = w.AddMole(s.Team, "m" + w.Moles.Count, s.X, s.Y); if (!free) m.Hp = l.Hp(s.Team, n[s.Team]++); }
            if (!free) l.Arm(w); else if (l.NoSky) w.Supply(WeaponType.Nuke, 0);
            return w;
        }

        static void Clear(World w)
        {
            w.Explosions.Clear(); w.Damages.Clear(); w.NewIslands.Clear(); w.LandedIslands.Clear(); w.Bounces.Clear(); w.Splashes.Clear(); w.Breaks.Clear(); w.Shots.Clear(); w.Spits.Clear(); w.MarshBangs.Clear(); w.Beeps.Clear(); w.Frays.Clear();
        }

        /// <summary>What the cards of the days say is true: so many kegs, so many floors, no wind on the moon.</summary>
        [Test]
        public void StoriesKeepTheirWord()
        {
            GameMap Map(int day) => Campaign.Days[day - 1].Build(1, Campaign.Days[day - 1]);
            Assert.That(Map(4).Mask.BlockSpecs.Count(s => s.Mat == Mat.Keg), Is.EqualTo(22), Campaign.Days[3].Story);
            Assert.That(TwoTowersMap.FloorCount, Is.EqualTo(6), Campaign.Days[7].Story);
            var high = Map(13).Mask; Assert.That(high.Links.Count(k => high.BlockSpecs[k.A].Pic == "cable" && high.BlockSpecs[k.B].Pic == "arm"), Is.EqualTo(8), Campaign.Days[12].Story);
            Assert.That(high.BlockSpecs.Count(s => s.Rooted), Is.EqualTo(2), Campaign.Days[12].Story);
            foreach (var l in Campaign.Days) if (l.Story.Contains("нефт")) Assert.That(Map(l.Day).Oil, Is.Not.Empty, l.Story);
            var moon = Map(14).Open(); var rng = new Random(1);
            for (int i = 0; i < 40; i++) { moon.NextTurnWeather(rng); Assert.That(moon.Wind, Is.EqualTo(0), Campaign.Days[13].Story); }
        }

        /// <summary>As many of them as of us, on every day and in a free match on every place.</summary>
        [Test]
        public void TheTeamsAreEven()
        {
            foreach (var l in Campaign.Days)
            {
                var map = l.Build(1, l); int reds = map.Spawns.Count(s => s.Team == 0), blues = map.Spawns.Count(s => s.Team == 1);
                Assert.That(blues, Is.EqualTo(reds), $"day {l.Day} «{l.Title}»"); Assert.That(reds, Is.EqualTo(l.Day == 1 ? 2 : 3), l.Title);
            }
        }

        /// <summary>All the ground the camera can show is real: right up to the outermost pixel of every place a blast takes some of it away.</summary>
        [Test]
        public void TheGroundIsRealUpToTheEdges([ValueSource(nameof(All))] int day)
        {
            var l = Campaign.Days[day - 1];
            foreach (var map in new[] { l.Build(1, l), l.Build(2, l) }.Concat(day == 1 ? new[] { Maps.TwoTowers(1, 3) } : new GameMap[0]))
            {
                var w = Phys.Attach(map.Open()); int W = map.Mask.Width;
                Assert.That(map.Side, Is.EqualTo(GameMap.Margin));
                int Top(int x) { int y = map.Mask.Height - 1; while (y > 0 && !map.Mask.Solid(x, y)) y--; return y; }
                foreach (int x in new[] { 0, 60, map.Side - 1, map.Side + 1, W - 1, W - 61, W - map.Side, W - map.Side - 2 })
                {
                    int beside = x < W / 2 ? x + 20 : x - 20, top = Top(x), was = Top(beside);
                    Assert.That(Math.Abs(top - Top(x < W / 2 ? x + 1 : x - 1)), Is.LessThanOrEqualTo(3), $"{l.Title}: no step in the ground at {x}");
                    w.Explode(x, top + 1, 46, 0, .6f, 1f);
                    Assert.That(Top(x), Is.LessThan(Math.Max(1, top - 20)), $"{l.Title}: a hole at {x}");
                    Assert.That(Top(beside), Is.LessThan(Math.Max(1, was - 5)), $"{l.Title}: a hole beside {x}");
                }
            }
        }

        /// <summary>The sides of a place are walls: whoever walks or is thrown there comes to rest where the camera still sees it.</summary>
        [Test]
        public void NobodyLeavesThePicture()
        {
            var l = Campaign.Days[2]; var map = l.Build(1, l); map.Mines.Clear(); var w = Phys.Attach(map.Open()); int W = map.Mask.Width;
            var a = w.AddMole(0, "walks", 120, map.Mask.Height - 300); var b = w.AddMole(1, "flies", W - 200, map.Mask.Height - 400); var c = w.AddMole(1, "is hit", 60, map.Mask.Height - 300);
            for (int t = 0; t < 240; t++) w.Step(null, 0, false, false);
            b.VX = 900; b.VY = 300; b.Grounded = false; b.Knocked = true; c.VX = -700; c.VY = 200; c.Grounded = false; c.Knocked = true;
            for (int t = 0; t < 60 * 20; t++)
            {
                w.Step(a, t < 600 ? -1 : 0, t < 600 && t % 90 == 0, false);
                foreach (var m in w.Moles) Assert.That(m.X, Is.InRange(World.Brink - 1f, W - World.Brink), m.Name);
            }
            foreach (var m in w.Moles) Assert.That(m.Alive && !m.Drowned && m.Grounded, $"{m.Name} at {m.X:0},{m.Y:0}");
            Assert.That(a.X, Is.LessThan(World.Brink + 14), "it did get to the edge");
        }

        [Test]
        public void EveryDayStartsCalm([ValueSource(nameof(All))] int day)
        {
            var bad = new List<string>();
            for (int seed = 1; seed <= 3; seed++)
            {
                var specs = new List<BlockSpec>();
                var sw = Stopwatch.StartNew();
                var w = Open(day, seed, out var map, out var l, specs);
                double open = sw.Elapsed.TotalMilliseconds;
                Assert.That(map.Spawns.Count(s => s.Team == 0), Is.EqualTo(l.Reds)); Assert.That(map.Spawns.Count(s => s.Team == 1), Is.EqualTo(l.Blues));
                float shift = 0; int which = -1;
                void Look(string when)
                {
                    for (int i = 0; i < specs.Count; i++)
                    {
                        var b = w.Blocks[i]; var s = specs[i];
                        if (b.Broken) { bad.Add($"seed {seed} {when}: {b.Mat} #{i} at {s.X:0},{s.Y:0} is gone"); continue; }
                        float d = Math.Max(Math.Abs(b.X - s.X), Math.Abs(b.Y - s.Y) * (s.Loose ? .2f : .5f));
                        if (!s.Loose && when == "at once" && Math.Abs(b.Y - s.Y) > 6.5f) bad.Add($"seed {seed}: #{i} mat {s.Mat} at {s.X:0},{s.Y:0} had to be lifted by {b.Y - s.Y:0}: something is in its way");
                        if (!s.Loose && d > shift) { shift = d; which = i; }
                    }
                }
                Look("at once");
                int t = 0; double worst = 0; string movers = ""; sw.Restart();
                for (int calm = 0; t < 60 * 20 && calm < 90; t++) { var one = Stopwatch.StartNew(); w.Step(null, 0, false, false); worst = Math.Max(worst, one.Elapsed.TotalMilliseconds); calm = w.IsSettled() ? calm + 1 : 0; if (t is 120 or 300 or 600) movers += $" [{t / 60} s: " + string.Join(" ", w.Blocks.Where(b => !b.Broken && b.Awake && b.Speed > 12).Take(5).Select(b => $"#{b.Id} mat {b.Mat} at {b.X:0},{b.Y:0} v {b.VX:0},{b.VY:0} w {b.W:0.00}")) + "]"; }
                double each = sw.Elapsed.TotalMilliseconds / t;
                Look("later");
                TestContext.Out.WriteLine($"day {day} seed {seed}: {w.Blocks.Count} blocks, opened in {open:0} ms, calm after {t / 60f - 1.5f:0.0} s, tick {each:0.00} worst {worst:0.0} ms, awake {w.Blocks.Count(b => b.Awake && !b.Broken)}, biggest shift {shift:0.0} by #{which} {(which >= 0 ? $"mat {specs[which].Mat} at {specs[which].X:0},{specs[which].Y:0}" : "")}; moles " +
                    string.Join(" ", w.Moles.Select(m => $"{m.X:0},{m.Y:0}{(m.Grounded ? "" : "!")}")) + movers);
                if (t >= 60 * 20) bad.Add($"seed {seed}: never calm; moving: " + string.Join(" ", w.Blocks.Where(b => !b.Broken && b.Awake && b.Speed > 12).Take(6).Select(b => $"#{b.Id} mat {b.Mat} at {b.X:0},{b.Y:0} v {b.Speed:0}")));
                if (shift > 10) bad.Add($"seed {seed}: #{which} moved {shift:0}");
                if (w.Explosions.Count > 0) bad.Add($"seed {seed}: {w.Explosions.Count} explosions");
                for (int i = 0; i < w.Moles.Count; i++)
                {
                    var m = w.Moles[i]; var s = map.Spawns[i];
                    if (!m.Alive || !m.Grounded || Math.Abs(m.X - s.X) > 25 || Math.Abs(m.Y - s.Y) > 30) bad.Add($"seed {seed}: mole {i} of team {m.Team} meant for {s.X:0},{s.Y:0} is at {m.X:0},{m.Y:0} alive {m.Alive}");
                    if (w.Damages.Any(d => d.MoleId == i)) bad.Add($"seed {seed}: mole {i} got hurt");
                }
            }
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }

        /// <summary>Day ten: one push has to bring down the whole row.</summary>
        [Test]
        public void DominoesKnockEachOtherOver()
        {
            var said = new List<string>(); int worst = 99;
            foreach (var (h, r) in new[] { (215f, 60), (150f, 60), (90f, 60), (20f, 60), (215f, 32) })
            {
                var w = Open(10, 1, out var map, out _, new List<BlockSpec>());
                for (int t = 0; t < 60; t++) w.Step(null, 0, false, false);
                var row = w.Blocks.Where(b => b.Y > 400 && b.Verts.Length <= 8 && b.X > map.Side + 730 && b.X < map.Side + 2070).OrderBy(b => b.X).ToList();
                float x0 = row[0].X, foot = row[0].Y - 118;
                w.Explode(x0 - 20, foot + h, r, r == 32 ? 17 : 50, 1f, 2.2f);
                int t2 = 0;
                for (; t2 < 60 * 12; t2++) { w.Step(null, 0, false, false); if (t2 > 120 && w.IsSettled()) break; }
                int down = row.Count(b => b.Broken || Math.Abs(b.Angle) > .5f);
                if (r > 40) worst = Math.Min(worst, down);
                said.Add($"hit {h:0} above the foot, r {r}: {down} of {row.Count} down in {t2 / 60f:0.0} s, {row.Count(b => b.Broken)} broken");
            }
            TestContext.Out.WriteLine(string.Join("; ", said));
            Assert.That(worst, Is.GreaterThanOrEqualTo(10));
        }

        sealed class Outcome { public int Turn, Stuck, RedTurns, Reds, Irons; public bool RedLost, BlueLost, Crate; public string Said; }

        /// <summary>The computer plays both sides to the end, events of the place included.</summary>
        /// <param name="error">How badly Red aims on its n-th turn.</param>
        /// <param name="knows">Red uses what the computer knows by this day.</param>
        /// <param name="crate">In which round the crate with the cyborg comes down, 0 = not at all.</param>
        static Outcome Fight(int day, int seed, Func<int, float> error, int knows, int crate = 0)
        {
            var w = Open(day, seed, out var map, out var l);
            var rng = new Random(seed * 100 + day);
            for (int i = 0; i < 90; i++) w.Step(null, 0, false, false);
            var recent = new[] { new Queue<WeaponType>(), new Queue<WeaponType>() }; var turns = new int[2]; int team = 0, stuck = 0, walks = 0, booms = 0; string used = ""; double worst = 0, think = 0, longest = 0, wait = 0; int blocks = w.Blocks.Count;
            bool Beaten(int t) => !w.Moles.Exists(m => m.Team == t && m.Alive);
            bool came = false; int first = seed % 2, irons = 0;
            // Off to the crate and back to work with a cyborg, the way GameManager.Bot does it. True when the turn is over.
            bool Fetch(Mole me, int team)
            {
                for (int tries = 0; tries < 3 && w.Crate != null && !me.Iron && me.Alive && w.WayToCrate(me, 14f) is { Count: > 0 } way; tries++)
                {
                    var feet = new Footwork(way); used += " (off to the crate)";
                    for (int i = 0; i < 60 * 19 && w.Crate != null && !feet.Done && !feet.Lost && me.Alive; i++) { feet.Next(me, out int dir, out bool hop); w.Step(me, dir, hop, false); }
                    for (int i = 0; i < 90 && !me.Grounded; i++) w.Step(null, 0, false, false);
                }
                if (w.Crate != null && !me.Iron && me.Alive && rng.NextDouble() < .5 && w.Has(team, WeaponType.Teleport) && w.BesideCrate(out float bx, out float by)) { used += " (jumps to the crate)"; w.Teleport(me, bx, by); return true; }
                if (me.Alive && w.Has(team, WeaponType.Cyborg) && Bot.Post(w, me, rng, out float px, out float py) && w.Build(me, "iron", px, py) is { } iron) { irons++; used += $" (a cyborg at {iron.X:0},{iron.Y:0})"; }
                return !me.Alive;
            }
            void Calm(float max)
            {
                int calm = 0, t = 0;
                for (; t < 60 * max && calm < 40; t++)
                {
                    var sw = Stopwatch.StartNew(); w.Step(null, 0, false, false); worst = Math.Max(worst, sw.Elapsed.TotalMilliseconds);
                    booms += w.Explosions.Count; Clear(w);
                    calm = w.IsSettled(t / 60f) ? calm + 1 : 0;
                }
                longest = Math.Max(longest, t / 60.0); wait += t / 60.0;
                if (calm < 40) { stuck++; if (stuck < 3) used += $" <{w.Unrest()} " + string.Join(" ", w.Blocks.Where(b => !b.Broken && b.Awake && b.Speed > 12).Take(3).Select(b => $"#{b.Id} mat {b.Mat} at {b.X:0},{b.Y:0} v {b.Speed:0}")) + $" shots {w.Projectiles.Count} islands {w.Islands.Count} moles {string.Join(",", w.Moles.Where(m => !m.Drowned && (!m.Grounded || m.Knocked || m.Gliding)).Select(m => $"{m.X:0},{m.Y:0}{(m.Knocked ? " knocked" : "")}{(m.Gliding ? $" slides {m.Slide:0}" : "")}{(m.On != null ? $" on #{m.On.Id} mat {m.On.Mat} turned {m.On.Angle:0.00} at {m.On.X:0},{m.On.Y:0}" : "")}"))}>"; }
                bool burst = false;
                foreach (var m in w.Moles.ToList()) if (m.Alive && m.Hp <= 0) { m.Alive = false; if (m.Iron) { w.BurstBoiler(m); burst = true; } }
                if (burst) Calm(max);
            }
            int turn = 0;
            for (; turn < 60 && !Beaten(0) && !Beaten(1); turn++)
            {
                var me = w.NextMole(team); w.TakeTurn(team);
                w.Wind = w.Airless ? 0 : rng.Next(-6, 7);
                float miss = team == 0 ? error(turns[0] + 1) : Bot.AimError(l.BotError, day, turns[1] + 1);
                int level = team == 0 ? knows : day; bool over = Fetch(me, team);
                var clock = Stopwatch.StartNew(); var plan = Bot.Plan(w, me, rng, miss, true, recent[team], level); think = Math.Max(think, clock.Elapsed.TotalMilliseconds);
                if (plan.WalkDir != 0 && !me.Iron && !over)
                {
                    walks++;
                    for (int i = 0; i < 210 && me.Alive && w.SafeAhead(me, plan.WalkDir); i++) w.Step(me, plan.WalkDir, false, false);
                    if (me.Alive) plan = Bot.Plan(w, me, rng, miss, false, recent[team], level);
                }
                if (me.Alive && !over)
                {
                    used += (me.Iron ? " iron:" : " ") + plan.Weapon;
                    recent[team].Enqueue(plan.Weapon); if (recent[team].Count > 3) recent[team].Dequeue();
                    me.Facing = Math.Cos(plan.Angle) > 0 ? 1 : -1;
                    if (plan.Weapon == WeaponType.Teleport) w.Teleport(me, plan.TargetX, plan.HitY);
                    else if (Weapons.Targeted(plan.Weapon)) w.Call(me, plan.Weapon, plan.TargetX); else w.Fire(me, plan.Weapon, plan.Angle, plan.Power, plan.Fuse);
                }
                turns[team]++; string Held() => string.Join("/", w.Ropes.Where(r => !r.Links[0].Thin).OrderBy(r => r.Links[0].HomeX).Select(r => (r.Left * 100).ToString("0"))); string held = Held();
                Calm(18); if (Held() != held) used += $" (cables {Held()})";
                if (crate > 0 && !came && turns[0] + turns[1] >= 2 * crate - 1 && 1 - team == first && !Beaten(0) && !Beaten(1) && w.DropCrate(1 - first)) { came = true; used += $" (a crate to {w.Crate.X:0})"; Calm(18); }
                bool doom = turns[0] >= LevelDef.DoomAfter;
                if (turns[0] == turns[1] && (l.Event != DayEvent.None || doom) && !Beaten(0) && !Beaten(1)) { w.Happen(l.Event, map, turns[0]); if (doom) w.Happen(DayEvent.Doom, map, turns[0] - LevelDef.DoomAfter); Calm(18); }
                team = 1 - team;
            }
            int left(int t) => w.Moles.Where(m => m.Team == t && m.Alive).Sum(m => m.Hp);
            return new Outcome
            {
                Turn = turn, Stuck = stuck, RedLost = Beaten(0), BlueLost = Beaten(1), RedTurns = turns[0], Reds = w.Moles.Count(m => m.Team == 0 && m.Alive && !m.Iron), Crate = came, Irons = irons,
                Said = $"day {day} seed {seed}: {(Beaten(0) ? Beaten(1) ? "nobody" : "blue" : Beaten(1) ? "red" : "NOBODY YET")} after {turns[0]}+{turns[1]} turns, red {w.Moles.Count(m => m.Team == 0 && m.Alive)} moles {left(0)} hp, blue {w.Moles.Count(m => m.Team == 1 && m.Alive)} moles {left(1)} hp, drowned {w.Moles.Count(m => m.Drowned)}, blocks left {w.Blocks.Count(b => !b.Broken)}/{blocks}, {booms} blasts, walks {walks}, not calm {stuck}, longest wait {longest:0.0} mean {wait / Math.Max(1, turns[0] + turns[1]):0.0} s, worst tick {worst:0.0} ms, thinking up to {think:0} ms;{used}",
            };
        }

        /// <summary>What the computer's n-th turn does to itself, were it the first shot of the day: hp lost by its own moles, by the others, own moles dead.</summary>
        /// <param name="nerve">Not the campaign but a free fight against the computer in this temper.</param>
        static (int own, int foe, int dead, WeaponType used, string said, int lost) OneTurn(int day, int seed, int turn, int nerve = -1)
        {
            var w = Open(day, seed, out _, out var l, null, nerve >= 0); var rng = new Random(seed * 100 + day);
            var (error, like, knows) = nerve < 0 ? (l.BotError, day, day) : Bot.Temper(nerve);
            for (int i = 0; i < 90; i++) w.Step(null, 0, false, false);
            var list = w.Moles.FindAll(m => m.Team == 1); var me = list[seed % list.Count];
            for (int i = 0; i < turn; i++) w.TakeTurn(1);
            w.Wind = w.Airless ? 0 : rng.Next(-6, 7);
            int Hp(int t) => w.Moles.Where(m => m.Team == t && m.Alive).Sum(m => Math.Max(0, m.Hp)); int own = Hp(1), foe = Hp(0);
            float miss = Bot.AimError(error, like, turn), walked = me.X; int walks = 0; bool opening = nerve >= 0 && turn < 3;
            var plan = Bot.Plan(w, me, rng, miss, true, null, knows, opening);
            for (; plan.WalkDir != 0; plan = Bot.Plan(w, me, rng, miss, ++walks < 2, null, knows, opening))   // the way GameManager.Bot does it
            {
                float x = me.X;
                for (int i = 0, still = 0; i < 210 && still <= 10 && me.Alive && w.SafeAhead(me, plan.WalkDir); i++) { w.Step(me, plan.WalkDir, false, false); Clear(w); still = Math.Abs(me.X - x) < .01f ? still + 1 : 0; x = me.X; }
                for (int i = 0; i < 90 && !me.Grounded; i++) w.Step(null, 0, false, false);
                if (!me.Alive) return (own - Hp(1), 0, 1, WeaponType.Skip, $"{day}/{seed} died walking", 0);
            }
            string seen = $" {me.Id} at {walked:0}->{me.X:0},{me.Y:0} angle {plan.Angle * 57.3f:0} power {plan.Power:0.00} score {plan.Score:0} aims at {plan.HitX:0},{plan.HitY:0}" + (w.SimulateShot(me, plan.Weapon, plan.Angle, plan.Power, 3, out float sx, out float sy) ? $" would fall at {sx:0},{sy:0}" : " flies away");
            me.Facing = Math.Cos(plan.Angle) > 0 ? 1 : -1;
            if (plan.Weapon == WeaponType.Teleport) w.Teleport(me, plan.TargetX, plan.HitY);
            else if (Weapons.Targeted(plan.Weapon)) w.Call(me, plan.Weapon, plan.TargetX); else w.Fire(me, plan.Weapon, plan.Angle, plan.Power, plan.Fuse);
            for (int t = 0, calm = 0; t < 60 * 18 && calm < 40; t++) { w.Step(null, 0, false, false); Clear(w); calm = w.IsSettled(t / 60f) ? calm + 1 : 0; }
            foreach (var m in w.Moles) if (m.Alive && m.Hp <= 0) m.Alive = false;
            int dead = list.Count(m => !m.Alive);
            int lost = w.Moles.Count(m => m.Team == 0 && !m.Alive);
            return (own - Hp(1), foe - Hp(0), dead, plan.Weapon, $"{day}/{seed}/{turn} {plan.Weapon} own -{own - Hp(1)} foe -{foe - Hp(0)} dead {dead} killed {lost}{seen}", lost);
        }

        /// <summary>In a free fight everything lies ready from the start, but the computer does not end it before the player has had a shot.</summary>
        [Test, Timeout(300000)]
        public void ItsFirstTurnIsNotTheLast([Values(1, 13)] int day)
        {
            var all = Enumerable.Range(1, 12).Select(s => OneTurn(day, s, 1, 2)).ToList();
            TestContext.Out.WriteLine(string.Join("; ", all.Select(a => a.said)));
            Assert.That(all.Any(a => a.used is WeaponType.MegaBomb or WeaponType.Orbital or WeaponType.Nuke), Is.False);
            Assert.That(all.Max(a => a.lost), Is.LessThan(3), "nobody is left");
        }

        /// <summary>For the eye: what the very first shot of a free fight costs the player when the computer has it. KROTO_FIRST = number of tries, KROTO_NERVE = its temper.</summary>
        [Test, Timeout(900000)]
        public void WhatItsFirstTurnCosts([ValueSource(nameof(All))] int day)
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("KROTO_FIRST"), out int n)) Assert.Ignore("set KROTO_FIRST");
            int nerve = int.TryParse(Environment.GetEnvironmentVariable("KROTO_NERVE"), out int v) ? v : 1;
            var all = Enumerable.Range(1, n).Select(s => OneTurn(day, s, 1, nerve)).ToList();
            string said = $"day {day}, temper {nerve}: the first turn costs {all.Average(a => a.foe):0} hp, half of all in {all.Count(a => a.foe >= 150)}/{n}; a mole in {all.Count(a => a.lost > 0)}, two in {all.Count(a => a.lost > 1)}, all in {all.Count(a => a.lost > 2)}; own -{all.Average(a => a.own):0}";
            said += "; worst: " + string.Join(", ", all.OrderByDescending(a => a.foe).Take(6).Select(a => $"{a.used} -{a.foe} ({a.lost})"));
            if (Environment.GetEnvironmentVariable("KROTO_TALK") != null) said += " [" + string.Join("; ", all.Where(a => a.foe >= 100).Select(a => a.said)) + "]";
            TestContext.Out.WriteLine(said);
        }

        /// <summary>It lives among its own powder and under its own roofs: the first shots must not bring them down on it.</summary>
        [Test, Timeout(300000)]
        public void TheComputerDoesNotBlowItselfUp([Values(1, 4, 6, 11)] int day)
        {
            var all = Enumerable.Range(1, 6).Select(s => OneTurn(day, s, 1)).ToList();
            TestContext.Out.WriteLine(string.Join("; ", all.Select(a => a.said)));
            Assert.That(all.Sum(a => a.dead), Is.Zero, "no mole dies of its own shot");
            Assert.That(all.Count(a => a.own >= 30), Is.LessThanOrEqualTo(1), "hurts itself badly");
        }

        /// <summary>For the eye: how often the computer hurts itself. KROTO_OWN = number of tries.</summary>
        [Test, Timeout(900000)]
        public void HowOftenItHurtsItself([ValueSource(nameof(All))] int day)
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("KROTO_OWN"), out int n)) Assert.Ignore("set KROTO_OWN");
            string said = $"day {day}:";
            foreach (int turn in new[] { 1, 3 })
            {
                var all = Enumerable.Range(1, n).Select(s => OneTurn(day, s, turn)).ToList();
                said += $" turn {turn}: hurts itself {all.Count(a => a.own >= 10)}/{n}, badly {all.Count(a => a.own >= 30)}, loses a mole {all.Count(a => a.dead > 0)}, hits {all.Count(a => a.foe >= 10)}, mean own {all.Average(a => a.own):0} foe {all.Average(a => a.foe):0}, used {string.Join(" ", all.GroupBy(a => a.used).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))};";
                if (Environment.GetEnvironmentVariable("KROTO_TALK") != null) said += " [" + string.Join("; ", all.Where(a => a.own >= 10 || Environment.GetEnvironmentVariable("KROTO_TALK") == "all").Select(a => a.said)) + "]";
            }
            TestContext.Out.WriteLine(said);
        }

        [Test, Timeout(900000)]
        public void BotsFinishEveryDay([ValueSource(nameof(All))] int day)
        {
            var bad = new List<string>();
            for (int seed = 1; seed <= 2; seed++)
            {
                var o = Fight(day, seed, n => .03f, 99);
                TestContext.Out.WriteLine(o.Said);
                if (o.Turn >= 60) bad.Add($"seed {seed}: no end after 60 turns");
                if (o.Stuck > 2) bad.Add($"seed {seed}: {o.Stuck} times not calm in time");
            }
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }

        /// <summary>The same with a crate in the first round: somebody finds it, sets a cyborg down, and he fights along to the end.</summary>
        [Test, Timeout(900000)]
        public void BotsFinishWithCyborgs([ValueSource(nameof(All))] int day)
        {
            var bad = new List<string>(); int irons = 0;
            for (int seed = 1; seed <= 2; seed++)
            {
                var o = Fight(day, seed, n => .03f, 99, 1); irons += o.Irons;
                TestContext.Out.WriteLine(o.Said);
                if (!o.Crate && o.Turn > 3) bad.Add($"seed {seed}: no crate has come");       // (now and then the first two shots end it)
                if (o.Turn >= 60) bad.Add($"seed {seed}: no end after 60 turns");
                if (o.Stuck > 2) bad.Add($"seed {seed}: {o.Stuck} times not calm in time");
            }
            TestContext.Out.WriteLine($"{irons} cyborgs");
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }

        /// <summary>
        /// How hard the days are, for the eye, not a rule: KROTO_FIGHTS fights a day against the computer of that day (KROTO_FROM: other ones).
        /// KROTO_CRATE: the round in which a crate with a cyborg comes down.
        /// KROTO_WHO: a newcomer aims badly and uses simple things, a regular finds the range soon, a skilled one hardly misses.
        /// </summary>
        [Test, Timeout(1800000)]
        public void HowHardADayIs([ValueSource(nameof(All))] int day)
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("KROTO_FIGHTS"), out int n)) Assert.Ignore("set KROTO_FIGHTS");
            var l = Campaign.Days[day - 1]; string said = $"day {day}:";
            foreach (var (who, error, knows) in new (string, Func<int, float>, int)[] { ("newcomer", t => .07f + .12f / t, 3), ("regular", t => .045f + .08f / t, 99), ("skilled", t => .03f + .03f / t, 99) })
            {
                if (!(Environment.GetEnvironmentVariable("KROTO_WHO") ?? "regular").Contains(who)) continue;
                int won = 0, whole = 0, quick = 0, turns = 0;
                int from = int.TryParse(Environment.GetEnvironmentVariable("KROTO_FROM"), out int f) ? f : 11; int.TryParse(Environment.GetEnvironmentVariable("KROTO_CRATE"), out int crate);
                for (int seed = from; seed < from + n; seed++)
                {
                    var o = Fight(day, seed, error, knows, crate);
                    if (Environment.GetEnvironmentVariable("KROTO_TALK") != null) TestContext.Out.WriteLine(o.Said);
                    turns += o.RedTurns;
                    if (!o.BlueLost || o.RedLost) continue;
                    won++; if (o.Reds >= l.Reds - (l.MayLoseOne ? 1 : 0)) whole++; if (o.RedTurns <= l.Turns) quick++;
                }
                said += $" {who} won {won}/{n}, whole {whole}, within {l.Turns} turns {quick}, {turns / (float)n:0.0} turns on average;";
            }
            TestContext.Out.WriteLine(said);
        }
    }
}
