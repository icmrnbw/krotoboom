using System;
using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>"A huge grappling hook that stabs into a block and damages it, one can walk along its cable, and it can be destroyed."</summary>
    public class GrapnelTests
    {
        const float Rad = (float)Math.PI / 180;

        /// <summary>Two cliffs with water between them: the left one 300 high up to x = 600, the right one from x = 1200.</summary>
        static World Gap(int right = 300, Action<TerrainMask> more = null)
        {
            var m = new TerrainMask(2400, 1400);
            for (int x = 0; x < 2400; x++) { int h = x < 600 ? 300 : x >= 1200 ? right : 20; for (int y = 0; y < h; y++) m.Set(x, y, Mat.Dirt); }
            more?.Invoke(m); return Phys.Attach(new World(m, 100));
        }
        static void Go(World w, float seconds, Mole who = null, int dir = 0) { for (int i = 0; i < seconds * 60; i++) w.Step(who, dir, false, false); }
        static Mole Man(World w, int team, float x, float y = 302, int facing = 1) { var m = w.AddMole(team, "m" + w.Moles.Count, x, y); m.Facing = facing; return m; }
        static Block Wall(World w, float x, float y0, float y1, byte mat = Mat.Brick) => w.AddBlock(new BlockSpec { Mat = mat, X = x, Y = (y0 + y1) / 2, Verts = new[] { (-10f, (y0 - y1) / 2), (10f, (y0 - y1) / 2), (10f, (y1 - y0) / 2), (-10f, (y1 - y0) / 2) }, Rooted = true });
        static HookLine Shoot(World w, Mole m, float angle)
        {
            w.Hooks.Clear(); var p = w.Fire(m, WeaponType.Grapnel, angle, 1, 0); Assert.That(p, Is.Not.Null, "it is shot");
            for (int i = 0; i < 120 && w.HookFlies; i++) w.Step(m, 1, false, false);
            return w.Hooks.LastOrDefault(h => h.Beat == HookBeat.Bite).Line;
        }
        static float To(Mole m, float x, float y) => (float)Math.Atan2(y - m.Y - 30, x - m.X);

        /// <summary>Walks one way until it has got to a place, or for so many seconds. How it went: no leaps, no shaking.</summary>
        static float Walk(World w, Mole m, int dir, Func<bool> there, float most, List<string> wrong = null, string what = "")
        {
            float t = 0, y = m.Y, x = m.X;
            for (; t < most && !there(); t += 1 / 60f)
            {
                w.Step(m, dir, false, false);
                if (wrong != null && m.Grounded && (Math.Abs(m.Y - y) > World.StepUp + 1.2f || Math.Abs(m.X - x) > 4f)) wrong.Add($"{what}: leaps from {x:0.0},{y:0.0} to {m.X:0.0},{m.Y:0.0}");
                x = m.X; y = m.Y;
            }
            return t;
        }

        /// <summary>It flies straight, digs into what is in its way, hurts it and stays there; the turn may go on.</summary>
        [Test]
        public void ItBitesAndHurtsTheBlock()
        {
            var w = Gap(); var me = Man(w, 0, 500); var wall = Wall(w, 1260, 300, 420); Go(w, 1);
            float hp = wall.Hp; int left = w.Left(0, WeaponType.Grapnel);
            Assert.That(w.HookPath(me, 0, new List<(float, float)>(), out float px, out float py), Is.EqualTo(HookEnd.Holds));
            var l = Shoot(w, me, 0); Assert.That(l, Is.Not.Null); Go(w, 1);
            TestContext.Out.WriteLine($"hook at {l.HX:0},{l.HY:0} (dots {px:0},{py:0}), winch top {l.TX:0},{l.TY:0} feet {l.FX:0},{l.FY:0} peg {l.SX:0},{l.SY:0}, {l.Rope.Links.Count} links, {l.Dist:0} long, sag {l.Sag:0.0}, wall {hp:0} -> {wall.Hp:0}");
            Assert.That(l.HX, Is.InRange(1240, 1252)); Assert.That(Math.Abs(px - l.HX), Is.LessThan(2)); Assert.That(wall.Hp, Is.EqualTo(hp - World.HookDamage).Within(1));
            Assert.That(w.Left(0, WeaponType.Grapnel), Is.EqualTo(left - 1)); Assert.That(w.Lines.Single(), Is.EqualTo(l)); Assert.That(l.Near && l.Far && !l.Cut); Assert.That(w.Unrest(), Is.Null);
            Assert.That(l.SX, Is.LessThan(me.X - 10)); Assert.That(l.TX, Is.GreaterThan(me.X)); Assert.That(me.X, Is.EqualTo(500), "it holds still while the hook flies");
        }

        /// <summary>The cyborg cannot walk, but he shoots a cable for the others: they go past him, over it and off it on the far side.</summary>
        [Test]
        public void TheCyborgThrowsItForTheOthers()
        {
            var w = Gap(); var me = Man(w, 0, 440); Go(w, .5f); w.Supply(WeaponType.Cyborg, 1); var iron = w.Build(me, "Bolt", 520, 302); Assert.That(iron, Is.Not.Null); Go(w, 1);
            Assert.That(w.CanHook(iron)); w.Fire(iron, WeaponType.Grapnel, To(iron, 1206, 290), 1, 0); for (int i = 0; i < 120 && w.Lines.Count == 0; i++) w.Step(iron, 0, false, false);
            var l = w.Lines.Single(); var wrong = new List<string>(); float x = iron.X, t = Walk(w, me, 1, () => me.X > 1240 && me.Wire == null, 30, wrong);
            TestContext.Out.WriteLine($"he stands at {x:0}, the other one is at {me.X:0},{me.Y:0} after {t:0.0} s"); Assert.That(me.X, Is.GreaterThan(1240)); Assert.That(iron.X, Is.EqualTo(x)); Assert.That(wrong, Is.Empty); Assert.That(l.Cut, Is.False);
        }

        /// <summary>A shot into the sky comes back and costs nothing, one at one's own feet is refused, and there is no shot from a cable.</summary>
        [Test]
        public void AMissCostsNothing()
        {
            var w = Gap(); var me = Man(w, 0, 500); Go(w, .5f); int left = w.Left(0, WeaponType.Grapnel);
            Assert.That(Shoot(w, me, 80 * Rad), Is.Null); Assert.That(w.Left(0, WeaponType.Grapnel), Is.EqualTo(left)); Assert.That(w.Hooks.Single().Beat, Is.EqualTo(HookBeat.Miss));
            Assert.That(w.Fire(me, WeaponType.Grapnel, -70 * Rad, 1, 0), Is.Null); Assert.That(w.Left(0, WeaponType.Grapnel), Is.EqualTo(left));
            var l = Shoot(w, me, To(me, 1190, 270)); Assert.That(l, Is.Not.Null); Walk(w, me, 1, () => me.WireAt > 100, 6); Assert.That(me.Wire, Is.EqualTo(l));
            Assert.That(w.CanHook(me), Is.False); Assert.That(w.Fire(me, WeaponType.Grapnel, 0, 1, 0), Is.Null);
        }

        /// <summary>Over the water from cliff to cliff, up or down, and back again.</summary>
        [Test]
        public void AMoleWalksOver([Values(200, 290, 330, 420, 520)] int right)
        {
            var w = Gap(right); var me = Man(w, 0, 540); Go(w, .5f); var wrong = new List<string>();
            var l = Shoot(w, me, To(me, 1206, right - 8)); Assert.That(l, Is.Not.Null, string.Join(" ", w.Hooks.Select(h => h.Beat)));
            float deep = 0; float t = Walk(w, me, 1, () => { if (me.Wire != null && me.WireAt > 0) { float v = me.WireAt / l.Dist; deep = Math.Max(deep, l.TY + (l.HY - l.TY) * v - me.Y + me.WireOff); } return me.X > 1240 && me.Wire == null; }, 25, wrong, "there");
            float x = me.X, y = me.Y; int hp = me.Hp;
            float back = Walk(w, me, -1, () => me.X < 500, 25, wrong, "back");
            TestContext.Out.WriteLine($"cliff {right}: over in {t:0.0} s to {x:0},{y:0} ({hp} hp), it hangs {deep:0} px under it; walking back: {me.X:0},{me.Y:0} {me.Hp} hp in {back:0.0} s; {wrong.Count} leaps");
            Assert.That(x, Is.GreaterThan(1240)); Assert.That(y, Is.InRange(right - 2, right + 3)); Assert.That(hp, Is.EqualTo(100)); Assert.That(t, Is.LessThan(right > 400 ? 20 : 14)); Assert.That(deep, Is.InRange(6, 40));
            Assert.That(wrong, Is.Empty, string.Join("; ", wrong.Take(6)));
        }

        /// <summary>Shots of the others cut it, one's own fly past it; whoever is on it falls.</summary>
        [Test]
        public void ItCanBeCut([Values(WeaponType.Rocket, WeaponType.Rifle, WeaponType.Shotgun, WeaponType.MachineGun, WeaponType.Blaster)] WeaponType type)
        {
            var w = Gap(); var me = Man(w, 0, 540); var foe = Man(w, 1, 2000); var pal = Man(w, 0, 300); Go(w, .5f);
            var l = Shoot(w, me, To(me, 1206, 290)); Walk(w, me, 1, () => me.WireAt > 330, 12); Go(w, 1); Assert.That(me.Wire, Is.EqualTo(l)); Assert.That(w.Unrest(), Is.Null);
            float left = l.Rope.Left; w.Fire(pal, type, To(pal, 700, 330), 1, 0); Go(w, 3); Assert.That(l.Rope.Left, Is.EqualTo(left), "one's own team shoots past it"); Assert.That(!l.Cut);
            int shots = 0; foe.X = 700; foe.Y = 140; w.Mask.Set(0, 0, Mat.Dirt); for (int x = 640; x < 760; x++) for (int y = 20; y < 140; y++) w.Mask.Set(x, y, Mat.Dirt); Go(w, .3f);
            for (; shots < 9 && !l.Cut; shots++) { l.At(l.Dist * .3f, out float cx, out float cy); w.Fire(foe, type, (float)Math.Atan2(cy - foe.Y - 30, cx - foe.X), 1, 0); Go(w, 3.5f); }
            TestContext.Out.WriteLine($"{type}: cut by {shots} shots at {l.CutAt:0.00}; the mole on it: {me.Hp} hp, drowned {me.Drowned}; {string.Join(" ", w.Hooks.Select(h => h.Beat))}");
            Assert.That(l.Cut); Assert.That(shots, Is.InRange(1, type == WeaponType.MachineGun || type == WeaponType.Shotgun ? 4 : 3)); Assert.That(me.Drowned); Assert.That(l.Rope.Links.All(b => b.Broken)); Assert.That(w.Unrest(3), Is.Null);
        }

        /// <summary>What holds it is destroyed: the wall with the hook, or the ground under the winch.</summary>
        [Test]
        public void ItFallsWithWhatHoldsIt()
        {
            var w = Gap(); var me = Man(w, 0, 500); var wall = Wall(w, 1260, 300, 420); Go(w, 1);
            var l = Shoot(w, me, 0); Walk(w, me, 1, () => me.WireAt > 300, 12); Assert.That(me.Wire, Is.EqualTo(l));
            w.Hooks.Clear(); w.DamageBlock(wall, 1000); Go(w, .1f); Assert.That(l.Cut && !l.Far && l.Near); Assert.That(me.Wire, Is.Null); Assert.That(w.Hooks.Single().Beat, Is.EqualTo(HookBeat.Slip)); Go(w, 3); Assert.That(me.Drowned);

            w = Gap(); me = Man(w, 0, 500); Go(w, .5f); l = Shoot(w, me, To(me, 1206, 290)); Walk(w, me, 1, () => me.WireAt > 200, 12); Assert.That(me.Wire, Is.EqualTo(l));
            for (int x = 440; x < 560; x++) for (int y = 270; y < 301; y++) w.Mask.Set(x, y, Mat.Air); Go(w, .2f);
            Assert.That(l.Cut && !l.Near && l.Far); Assert.That(me.Wire, Is.Null);
        }

        /// <summary>A wall with a floor on top: up a steep cable, over the edge and on to the floor.</summary>
        [Test]
        public void ItLeadsUpOnToARoof([Values(500, 700, 900)] int roof)
        {
            var w = Gap(300, m => { for (int x = 400; x < 1000; x++) for (int y = 300; y < (x > 600 ? roof : 300); y++) m.Set(x, y, Mat.Stone); for (int x = 600; x < 601; x++) for (int y = 0; y < 300; y++) m.Set(x, y, Mat.Dirt); });
            var me = Man(w, 0, 300); Go(w, .5f); var wrong = new List<string>();
            var l = Shoot(w, me, To(me, 603, roof - 14)); Assert.That(l, Is.Not.Null);
            float t = Walk(w, me, 1, () => me.X > 640 && me.Wire == null, 30, wrong, "up");
            TestContext.Out.WriteLine($"roof {roof}: hook {l.HX:0},{l.HY:0}, up in {t:0.0} s: {me.X:0},{me.Y:0} {me.Hp} hp; {wrong.Count} leaps");
            Assert.That(me.X, Is.GreaterThan(640)); Assert.That(me.Y, Is.InRange(roof - 1, roof + 3)); Assert.That(me.Hp, Is.EqualTo(100)); Assert.That(wrong, Is.Empty, string.Join("; ", wrong.Take(6)));
        }

        /// <summary>A hop over the depths comes down on the cable again; with a floor beneath, the mole gets down to it.</summary>
        [Test]
        public void AHopFromTheCable()
        {
            var w = Gap(); var me = Man(w, 0, 540); Go(w, .5f); var l = Shoot(w, me, To(me, 1206, 290)); Walk(w, me, 1, () => me.WireAt > 250, 12);
            float at = me.WireAt; w.Step(me, 0, true, false); Assert.That(me.Wire, Is.Null); Assert.That(me.Grounded, Is.False); Go(w, 1.2f, me);
            TestContext.Out.WriteLine($"hop from {at:0} to {me.WireAt:0}, {me.Hp} hp"); Assert.That(me.Wire, Is.EqualTo(l)); Assert.That(me.WireAt, Is.InRange(at + 50, at + 100)); Assert.That(me.Hp, Is.EqualTo(100));
            w.Step(me, 0, false, true); Go(w, 1.6f, me); Assert.That(me.Wire, Is.EqualTo(l), "a backflip too");

            w = Gap(); me = Man(w, 0, 200); Go(w, .5f); l = Shoot(w, me, To(me, 1206, 290)); Walk(w, me, 1, () => me.WireAt > 90, 12); Assert.That(me.Wire, Is.EqualTo(l));
            w.Step(me, 0, true, false); Go(w, 1.5f, me); Assert.That(me.Wire, Is.Null); Assert.That(me.Y, Is.InRange(299, 302)); float x = me.X;
            Walk(w, me, 1, () => me.X > x + 60, 3); Assert.That(me.Wire, Is.Null, "it walks on beneath the cable"); Assert.That(me.X, Is.GreaterThan(x + 55));
        }

        /// <summary>Whoever walks the other way passes the winch on the floor; whoever falls on to the cable stays on it.</summary>
        [Test]
        public void OthersMeetIt()
        {
            var w = Gap(); var me = Man(w, 0, 400); Go(w, .5f); var l = Shoot(w, me, To(me, 1206, 290));
            Walk(w, me, -1, () => me.X < 340, 3); Assert.That(me.Wire, Is.Null); Assert.That(me.X, Is.LessThan(341));
            var foe = Man(w, 1, 900, 520); Go(w, 2); Assert.That(foe.Wire, Is.EqualTo(l)); TestContext.Out.WriteLine($"fell 200 px on to it: {foe.Hp} hp"); Assert.That(foe.Hp, Is.InRange(90, 100)); Assert.That(foe.Grounded);
            Walk(w, foe, -1, () => foe.Wire == null, 14); TestContext.Out.WriteLine($"off at {foe.X:0},{foe.Y:0}"); Assert.That(foe.X, Is.InRange(370, 400)); Assert.That(foe.Y, Is.InRange(299, 302));
        }

        /// <summary>In every place of the campaign: hooks into whatever is in reach, walks to the other end, cuts the cable again. Nobody gets stuck in something, nothing goes on for ever.</summary>
        [Test]
        public void InEveryPlace()
        {
            var wrong = new List<string>(); int shots = 0, over = 0, stuck = 0, fell = 0, astray = 0; var how = new Dictionary<string, int>();
            foreach (var day in Campaign.Days)
            {
                var map = day.Build(1, day); var w = Phys.Attach(map.Open()); foreach (var s in map.Spawns) w.AddMole(s.Team, "m" + w.Moles.Count, s.X, s.Y); Go(w, 1); w.Wind = 0; w.Supply(WeaponType.Grapnel, -1);
                int d0 = shots, o0 = over, s0 = stuck, f0 = fell; var line = new List<string>();
                foreach (var m in w.Moles.Where(m => m.Alive).ToList())
                {
                    float hx = m.X, hy = m.Y; var can = new List<(float a, float far)>();
                    for (int a = -60; a <= 240; a += 4) if (w.HookPath(m, a * Rad, null, out float x, out float y) == HookEnd.Holds) { float far = (float)Math.Sqrt((x - m.X) * (x - m.X) + (y - m.Y) * (y - m.Y)); if (far > 150) can.Add((a * Rad, far)); }
                    if (can.Count == 0) continue;
                    foreach (var (a, far) in new[] { can.OrderBy(c => -c.far).First(), can[can.Count / 2], can[can.Count / 4] }.Distinct())
                    {
                        if (!m.Alive || w.WaterLevel > hy) break;
                        m.X = hx; m.Y = hy; m.Hp = 100; m.Grounded = false; m.Knocked = false; m.VX = m.VY = 0; m.FallStartY = hy; Go(w, .5f); if (!m.Grounded || Math.Abs(m.X - hx) > 20 || Math.Abs(m.Y - hy) > 30 || !w.CanHook(m)) break;
                        if (w.HookPath(m, a, null, out _, out _) != HookEnd.Holds) continue;
                        w.Explosions.Clear(); var l = Shoot(w, m, a); string what = $"day {day.Day} {m.Name} {a / Rad:0}°";
                        if (l == null) { if (w.Explosions.Count == 0 && Math.Abs(m.Y - hy) < 12) astray++; line.Add($"{m.Name} {a / Rad:0}°: no line, {w.Explosions.Count} blasts, mole {m.X - hx:0},{m.Y - hy:0} {m.Hp} hp, {string.Join(" ", w.Hooks.Select(h => h.Beat))}"); continue; }
                        shots++;
                        float best = -99, still = 0, t = 0; bool on = false; string end = null;
                        for (; t < 40 && end == null; t += 1 / 60f)
                        {
                            w.Step(m, l.Dir, false, false);
                            if (float.IsNaN(m.X) || float.IsNaN(m.Y) || w.Lines.Any(q => float.IsNaN(q.HX + q.HY + q.Sag + q.Sway))) { wrong.Add(what + ": NaN"); break; }
                            if (m.Wire == l) { on = true; if (m.WireAt > best + .5f || m.ClingTick >= w.Tick - 1 && m.WireOff > 0) { best = Math.Max(best, m.WireAt); still = 0; } else still += 1 / 60f; }
                            if (!m.Alive) end = "dead"; else if (l.Cut) end = "cut"; else if (on && m.Wire == null && m.Grounded) end = best > l.Dist - 25 ? "over" : "off"; else if (still > 1) end = best > l.Dist - 25 ? "end" : "stuck"; else if (!on && t > 2) end = "never on";
                        }
                        how.TryGetValue(end ?? "slow", out int k); how[end ?? "slow"] = k + 1;
                        if (end == "over" || end == "end") over++; else if (end == "stuck" || end == "never on" || end == null) stuck++; else fell++;
                        if (end != "over" && end != "end") line.Add($"{m.Name} {a / Rad:0}° {l.Dist:0} px: {end ?? "slow"} at {best:0} ({m.X:0},{m.Y:0} {m.Hp} hp)");
                        foreach (var b in l.Rope.Links.Where(b => !b.Broken).Take(1).ToList()) w.DamageBlock(b, 1e4f);
                        Go(w, .2f); if (!l.Cut) wrong.Add(what + ": not cut"); if (w.Lines.Any(q => !q.Cut)) wrong.Add(what + ": a line is left");
                        for (t = 0; t < 25 && !w.IsSettled(t); t += .1f) Go(w, .1f); if (t >= 25) wrong.Add(what + ": " + w.Unrest(25));
                    }
                }
                TestContext.Out.WriteLine($"@ day {day.Day} {day.Title}: {shots - d0} hooks, {over - o0} walked to the end, {stuck - s0} stuck, {fell - f0} fell{(line.Count > 0 ? " | " + string.Join(" | ", line) : "")}");
            }
            TestContext.Out.WriteLine($"@ {shots} hooks: {string.Join(", ", how.Select(p => p.Key + " " + p.Value))}");
            Assert.That(wrong, Is.Empty, string.Join("; ", wrong)); Assert.That(over, Is.GreaterThan(shots * .8f)); Assert.That(stuck, Is.LessThan(6)); Assert.That(astray, Is.LessThan(5), "things that move out of its way");
        }
    }
}
