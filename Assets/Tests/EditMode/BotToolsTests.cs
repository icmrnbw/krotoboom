using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>The computer and the new things: it knocks kegs over to the others, cuts cables and goes over its own.</summary>
    public class BotToolsTests
    {
        const float Rad = (float)Math.PI / 180;

        static World Land(Func<int, int> height, Action<TerrainMask> more = null)
        {
            var m = new TerrainMask(3000, 1400);
            for (int x = 0; x < 3000; x++) for (int y = 0; y < height(x); y++) m.Set(x, y, Mat.Dirt);
            more?.Invoke(m); return Phys.Attach(new World(m, 100));
        }
        static void Go(World w, float seconds, Mole who = null, int dir = 0) { for (int i = 0; i < seconds * 60; i++) w.Step(who, dir, false, false); }
        static Mole Man(World w, int team, float x, float y = 302, int facing = 1) { var m = w.AddMole(team, "m" + w.Moles.Count, x, y); m.Facing = facing; return m; }
        /// <summary>Everybody has these weapons and nothing else.</summary>
        static void Only(World w, params WeaponType[] have) { foreach (WeaponType t in Enum.GetValues(typeof(WeaponType))) if (t != WeaponType.Skip) w.Supply(t, have.Contains(t) ? 9 : 0); }

        /// <summary>A keg beside it, or a few steps away, and somebody where a blow can reach him: it takes the club and hits him.</summary>
        [Test]
        public void ItKnocksPowderOverToTheOthers([Values(22, 40, 90, 140)] int keg, [Values(1400, 1650)] int foe)
        {
            var w = Land(x => 300); var me = Man(w, 1, 2200, 302, -1); var he = Man(w, 0, foe); w.AddBlock(World.Keg(2200 - keg, 317.5f)); w.Wind = 0; Go(w, 1.5f);
            Only(w, WeaponType.Club, WeaponType.Shotgun);
            var plan = Bot.Plan(w, me, new Random(3), .012f, day: 9);
            TestContext.Out.WriteLine($"{plan.Weapon} {plan.Angle / Rad:0}° from {plan.StandX:0}, score {plan.Score:0}");
            Assert.That(plan.Weapon, Is.EqualTo(WeaponType.Club)); Assert.That(plan.WalkDir, Is.Zero);
            if (!float.IsNaN(plan.StandX)) for (int i = 0; i < 300 && Math.Abs(me.X - plan.StandX) > 1.3f; i++) w.Step(me, plan.StandX > me.X ? 1 : -1, false, false);
            w.Fire(me, WeaponType.Club, plan.Angle, 1, 0); Assert.That(w.Knocks, Has.Count.EqualTo(1), "the club has met a keg"); Go(w, 5);
            Assert.That(he.Hp, Is.LessThan(90)); Assert.That(me.Hp, Is.EqualTo(100));
        }

        /// <summary>It does not play with powder when that would hit its own people.</summary>
        [Test]
        public void ItDoesNotKnockPowderIntoItsFriends()
        {
            var w = Land(x => 300); var me = Man(w, 1, 2200, 302, -1); Man(w, 1, 2160); Man(w, 1, 2050); Man(w, 1, 1950); Man(w, 1, 1840); Man(w, 1, 1720); Man(w, 1, 1600); Man(w, 1, 1480); Man(w, 1, 1380); Man(w, 0, 1420);
            w.AddBlock(World.Keg(2178, 317.5f)); w.Wind = 0; Go(w, 1.5f); Only(w, WeaponType.Club, WeaponType.Grenade);
            var plan = Bot.Plan(w, me, new Random(3), .012f, day: 9); TestContext.Out.WriteLine($"{plan.Weapon} score {plan.Score:0}");
            Assert.That(plan.Weapon != WeaponType.Club || plan.Score < 0 || plan.WalkDir != 0);
        }

        /// <summary>Somebody walks over a cable high above the water: a bullet into the cable, and he is gone.</summary>
        [Test]
        public void ItCutsTheCableUnderSomebody([Values(WeaponType.Rifle, WeaponType.Rocket, WeaponType.MachineGun)] WeaponType with)
        {
            var w = Land(x => x < 600 ? 300 : x >= 1200 ? 420 : 20); w.Wind = 0; var he = Man(w, 0, 560); var me = Man(w, 1, 1236, 422, -1); Go(w, .5f);
            w.Supply(WeaponType.Grapnel, 3); w.Fire(he, WeaponType.Grapnel, .06f, 1, 0); for (int i = 0; i < 90 && w.Lines.Count == 0; i++) w.Step(he, 0, false, false);
            var l = w.Lines.Single(); for (int i = 0; i < 900 && he.WireAt < l.Dist * .5f; i++) w.Step(he, 1, false, false);
            Assert.That(he.Wire, Is.SameAs(l)); Assert.That(w.FallCost(he), Is.EqualTo(he.Hp), "water below"); Only(w, with); int shots = 0;
            for (; shots < 4 && he.Alive; shots++)
            {
                var plan = Bot.Plan(w, me, new Random(7 + shots), .012f, false, day: 9); TestContext.Out.WriteLine($"{plan.Weapon} at {plan.HitX:0},{plan.HitY:0} score {plan.Score:0}, he is at {he.X:0},{he.Y:0} {he.Hp} hp, cable {l.Rope.Left:0.00}");
                Assert.That(plan.Weapon, Is.EqualTo(with)); w.Fire(me, with, plan.Angle, plan.Power, 3); Go(w, 3.5f);
            }
            Assert.That(he.Alive, Is.False); TestContext.Out.WriteLine($"{shots} shots");
        }

        /// <summary>Nothing it has reaches the others over a chasm: it throws the hook over, goes across and finds something to do there.</summary>
        [Test]
        public void ItGoesOverToTheOthers()
        {
            var w = Land(x => x < 700 ? 300 : x >= 1300 ? 300 : 20, m => { for (int x = 560; x < 580; x++) for (int y = 300; y < 420; y++) m.Set(x, y, Mat.Brick); });
            w.Wind = 0; var he = Man(w, 0, 420); var me = Man(w, 1, 1330, 302, -1); Go(w, .5f); Only(w, WeaponType.Grapnel, WeaponType.Shotgun, WeaponType.Club);
            var plan = Bot.Plan(w, me, new Random(5), .012f, false, day: 9, hook: true); TestContext.Out.WriteLine($"{plan.Weapon} {plan.Angle / Rad:0}° to {plan.HitX:0},{plan.HitY:0}, score {plan.Score:0}");
            Assert.That(plan.Weapon, Is.EqualTo(WeaponType.Grapnel)); Assert.That(w.HookPath(me, plan.Angle, null, out _, out _), Is.EqualTo(HookEnd.Holds));
            w.Fire(me, plan.Weapon, plan.Angle, 1, 0); float t = 0; for (; t < 20 && me.X > 640; t += 1 / 60f) w.Step(me, -1, false, false);
            Assert.That(me.X, Is.LessThan(645)); TestContext.Out.WriteLine($"there after {t:0.0} s"); Assert.That(Bot.Plan(w, me, new Random(5), .012f, false, day: 9).Weapon, Is.Not.EqualTo(WeaponType.Grapnel), "only when it is asked to");
        }

        /// <summary>The way to a crate on the far side leads over a cable.</summary>
        [Test]
        public void TheWayToTheCrateLeadsOverACable()
        {
            var w = Land(x => x < 600 ? 300 : x >= 1200 ? 330 : 20); w.Wind = 0; var me = Man(w, 1, 560); Go(w, .5f); w.Supply(WeaponType.Grapnel, 3);
            Assert.That(w.DropCrate(new World.DropSpot { Found = true, X = 1300, Roof = 1300, Floor = 330 }), Is.True); Go(w, 9); var c = w.Crate; Assert.That(c, Is.Not.Null); Assert.That(c.Chute, Is.False); Assert.That(c.X, Is.GreaterThan(1200));
            Assert.That(w.WayToCrate(me, 30), Is.Null, "no way through the water");
            w.Fire(me, WeaponType.Grapnel, .02f, 1, 0); for (int i = 0; i < 90 && w.Lines.Count == 0; i++) w.Step(me, 0, false, false); Go(w, 1);
            var way = w.WayToCrate(me, 30); Assert.That(way, Is.Not.Null); var feet = new Footwork(way); float t = 0;
            for (; t < 30 && w.Finds.Count == 0 && !feet.Done && !feet.Lost; t += 1 / 60f) { feet.Next(me, out int dir, out bool hop); w.Step(me, dir, hop, false); }
            TestContext.Out.WriteLine($"{way.Count} legs, {t:0.0} s, mole at {me.X:0},{me.Y:0}, crate {c.X:0},{c.Y:0}, lost {feet.Lost}"); Assert.That(w.Finds, Is.Not.Empty);
        }

        const int Seeds = 1;         // (more of them for a closer look)

        /// <summary>In every place: how often does it think of the new things, does it think any longer, and does a hook take it nearer to the others?</summary>
        [Test]
        public void InEveryPlace()
        {
            var used = new Dictionary<WeaponType, int>(); int plans = 0, walks = 0, came = 0, hooks = 0, timed = 0; double with = 0, without = 0, worst = 0; var wrong = new List<string>();
            foreach (var day in Campaign.Days)
            {
                var map = day.Build(1, day); var w = Phys.Attach(map.Open()); foreach (var s in map.Spawns) w.AddMole(s.Team, "m" + w.Moles.Count, s.X, s.Y); Go(w, 1); w.Wind = 0; string said = "";
                foreach (var m in w.Moles.ToList())
                    for (int seed = 0; seed < Seeds; seed++)
                    {
                        if (!m.Alive || !w.CanHook(m)) continue;
                        var t = Stopwatch.StartNew(); if (m.Id < 2) { Bot.Plan(w, m, new Random(seed), .02f, true, null, day.Day); without += t.Elapsed.TotalMilliseconds; timed++; } t.Restart();
                        var p = Bot.Plan(w, m, new Random(seed), .02f, true, null, day.Day, false, true); double ms = t.Elapsed.TotalMilliseconds; if (m.Id < 2) with += ms; worst = Math.Max(worst, ms); plans++;
                        if (p.WalkDir != 0) { walks++; continue; }
                        used.TryGetValue(p.Weapon, out int k); used[p.Weapon] = k + 1; if (!float.IsNaN(p.StandX)) said += $" club after {Math.Abs(p.StandX - m.X):0} px,";
                        if (p.Weapon != WeaponType.Grapnel) continue;
                        hooks++; float Near() => w.Moles.Where(o => o.Alive && o.Team != m.Team).Min(o => (float)Math.Sqrt((o.X - m.X) * (o.X - m.X) + (o.Y - m.Y) * (o.Y - m.Y)));
                        float x = m.X, y = m.Y, a = Near(); w.Hooks.Clear(); w.Fire(m, WeaponType.Grapnel, p.Angle, 1, 0); for (int i = 0; i < 90 && w.HookFlies; i++) w.Step(m, 0, false, false);
                        var l = w.Hooks.LastOrDefault().Line; int still = 0; float s = 0; bool on = false;
                        for (; l != null && s < 24 && still < 26 && !(on && m.Wire == null && m.Grounded) && !l.Cut; s += 1 / 60f) { float ox = m.X, oy = m.Y; w.Step(m, l.Dir, false, false); on |= m.Wire == l; still = Math.Abs(m.X - ox) + Math.Abs(m.Y - oy) < .02f ? still + 1 : 0; }
                        float b = m.Alive ? Near() : 9999; if (b < a - 20) came++; said += $" hook {a:0} to {b:0} px in {s:0} s{(l == null ? $" (no bite: {string.Join(" ", w.Hooks.Select(h => h.Beat))}, struck {string.Join(" ", w.Moles.Where(o => o.Knocked).Select(o => o.Name))})" : "")}{(m.Alive ? "" : " (dead)")},";
                        if (b >= a - 20) said += $"\n   ! {m.Name} seed {seed} at {x:0},{y:0} angle {p.Angle / Rad:0} hit {p.HitX:0},{p.HitY:0} now {m.X:0.0},{m.Y:0.0} wire {(m.Wire == null ? "-" : $"{m.WireAt:0.0} off {m.WireOff:0.0} under {m.WireUnder}")} ground {m.Grounded} still {still} cut {l?.Cut}" + (l == null ? "" : $" dir {l.Dir} peg {l.SX:0.0},{l.SY:0.0} top {l.TX:0.0},{l.TY:0.0} hook {l.HX:0},{l.HY:0} ramp {l.Ramp:0.0} near {l.Near} far {l.Far}") + "\n";
                        if (l != null && !l.Cut) w.DamageBlock(l.Rope.Links[0], 1e5f); m.X = x; m.Y = y; m.Hp = 100; m.VX = m.VY = 0; m.Knocked = false; m.FallStartY = y; Go(w, 1);
                    }
                TestContext.Out.WriteLine($"@ day {day.Day}:{said}");
            }
            TestContext.Out.WriteLine($"@ {plans} plans, {walks} walks, {string.Join(", ", used.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value))}");
            TestContext.Out.WriteLine($"@ thinks {without / timed:0} ms, with hooks {with / timed:0} ms, at most {worst:0} ms; {came} of {hooks} hooks took it nearer");
            Assert.That(hooks, Is.GreaterThan(3)); Assert.That(came, Is.GreaterThanOrEqualTo(hooks * .8f)); Assert.That(with, Is.LessThan(without * 1.6 + 400));
        }
    }
}
