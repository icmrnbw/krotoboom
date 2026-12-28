using System;
using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>The great bomb: up into the sky and nowhere else, a night of some turns, and a rain of fire on everybody without a roof.</summary>
    public class NukeTests
    {
        const float Up = (float)Math.PI / 2;

        /// <summary>A long field, 300 high under a high sky; a roof of this material on two pillars over the first mole.</summary>
        static World Field(byte roof, out Mole me, params float[] foes)
        {
            var t = new TerrainMask(2400, 1500);
            for (int y = 0; y < 300; y++) for (int x = 0; x < 2400; x++) t.Set(x, y, Mat.Dirt);
            if (roof != Mat.Air)
            {
                t.BlockSpecs.Add(BlockSpec.Box(Mat.Concrete, 500, 300, 520, 400)); t.BlockSpecs.Add(BlockSpec.Box(Mat.Concrete, 680, 300, 700, 400));
                t.BlockSpecs.Add(BlockSpec.Box(roof, 496, 400, 704, 420));
            }
            var w = Phys.Attach(new World(t, 0)); w.High = 1200;
            me = w.AddMole(0, "a", 600, 300);
            foreach (float x in foes) w.AddMole(1, "b", x, 300);
            Go(w, .5f);
            return w;
        }

        static void Go(World w, float seconds, Action each = null) { for (int i = 0; i < seconds * 60; i++) { w.Step(null, 0, false, false); each?.Invoke(); } }

        [Test]
        public void ItGoesUpAndNowhereElse()
        {
            foreach (float asked in new[] { 0f, -1.2f, .3f, 1.2f, Up, 2f, 3.1f, -Up, 4f, 6.2f })
            {
                float a = World.Skyward(asked);
                Assert.That(a, Is.InRange(Up - World.SkyCone - 1e-4f, Up + World.SkyCone + 1e-4f), $"asked for {asked}");
                var w = Field(Mat.Air, out var me, 1800);
                var p = w.Fire(me, WeaponType.Nuke, asked, .1f, 3);
                Assert.That(p, Is.Not.Null); Assert.That(Math.Atan2(p.VY, p.VX), Is.EqualTo(a).Within(.01), "the pull does not matter, only the direction");
                int t = 0; while (w.NukeBeats.Count == 0 && t < 60 * 4) { w.Step(null, 0, false, false); t++; }
                Assert.That(w.NukeBeats.Count, Is.EqualTo(1)); var b = w.NukeBeats[0];
                TestContext.Out.WriteLine($"asked {asked:0.0}: bursts after {t / 60f:0.0} s at {b.X:0},{b.Y:0}");
                Assert.That(b.Beat, Is.EqualTo(NukeBeat.Blast)); Assert.That(t / 60f, Is.InRange(.8f, 2.4f)); Assert.That(b.Y, Is.GreaterThan(1195));
            }
            Assert.That(World.Skyward(1.2f), Is.EqualTo(1.2f).Within(1e-4), "inside the cone it goes where it is sent");
        }

        [Test]
        public void HardRoofsStopItThinOnesDoNot()
        {
            foreach (byte roof in new[] { Mat.Concrete, Mat.Brick, Mat.Steel, Mat.RConcrete, Mat.Stone })
            {
                var w = Field(roof, out var me, 1800); int left = w.Left(0, WeaponType.Nuke); w.Supply(WeaponType.Nuke, 1);
                Assert.That(w.SkyOpen(me, Up, out _, out float y), Is.False, Materials.Name(roof)); Assert.That(y, Is.InRange(385f, 412f), "it is the roof that is in the way");
                Assert.That(w.Fire(me, WeaponType.Nuke, Up, 1, 3), Is.Null); Assert.That(w.Left(0, WeaponType.Nuke), Is.EqualTo(1), "it stays in the paws"); Assert.That(w.Projectiles.Count, Is.Zero);
                me.X = 1000; Assert.That(w.SkyOpen(me, Up, out _, out _), Is.True, "outside there is a sky");
                Assert.That(w.Fire(me, WeaponType.Nuke, Up, 1, 3), Is.Not.Null); Assert.That(w.Left(0, WeaponType.Nuke), Is.Zero);
                Assert.That(w.Fire(me, WeaponType.Nuke, Up, 1, 3), Is.Null, "there was only one");
            }
            foreach (byte roof in new[] { Mat.Wood, Mat.Straw, Mat.Glass })
            {
                var w = Field(roof, out var me, 1800); var top = w.Blocks.First(b => b.Mat == roof);
                Assert.That(w.SkyOpen(me, Up, out _, out _), Is.True, Materials.Name(roof));
                Assert.That(w.Fire(me, WeaponType.Nuke, Up, 1, 3), Is.Not.Null); Go(w, 2.4f);
                Assert.That(top.Broken, Is.True, "it goes through and leaves a hole"); Assert.That(w.NukeBeats.Any(b => b.Beat == NukeBeat.Blast && b.Y > 1195), Is.True);
            }
        }

        [Test]
        public void TheSunIsOutForSomeTurnsAndIsMended()
        {
            var w = Field(Mat.Air, out var me, 1800); w.TakeTurn(0); w.Weather = WeatherKind.Rain;
            Assert.That(w.Dark, Is.Zero);
            w.Fire(me, WeaponType.Nuke, Up, 1, 3); Go(w, 12);
            Assert.That(w.Weather, Is.EqualTo(WeatherKind.Clear), "the blast sweeps the clouds away");
            Assert.That(w.NukeBeats.Select(b => b.Beat), Is.EqualTo(new[] { NukeBeat.Blast, NukeBeat.Wave, NukeBeat.SunOut })); w.NukeBeats.Clear();
            int dark = 0, team = 1; while (w.Dark > 0 && dark < 20) { w.TakeTurn(team); team = 1 - team; if (w.Dark > 0) { dark++; Assert.That(w.NukeBeats, Is.Empty); } }
            Assert.That(dark, Is.EqualTo(World.DarkTurns)); Assert.That(w.NukeBeats.Count, Is.EqualTo(1)); Assert.That(w.NukeBeats[0].Beat, Is.EqualTo(NukeBeat.SunBack));
            w.NukeBeats.Clear(); w.TakeTurn(0); Assert.That(w.NukeBeats, Is.Empty, "it is mended once");
            // A second one while it is dark: the sun does not go out twice, it only stays away longer.
            w = Field(Mat.Air, out me, 1800); w.Fire(me, WeaponType.Nuke, Up, 1, 3); Go(w, 12); w.TakeTurn(1); w.TakeTurn(0); w.NukeBeats.Clear();
            w.Fire(me, WeaponType.Nuke, Up, 1, 3); Go(w, 12); Assert.That(w.NukeBeats.Count(b => b.Beat == NukeBeat.SunOut), Is.Zero); Assert.That(w.Dark, Is.EqualTo(World.DarkTurns + 1));
        }

        [Test]
        public void TheRainHurtsWhoeverStandsInTheOpen()
        {
            float open = 0, under = 0; int n = 0, worst = 0;
            for (int i = 0; i < 12; i++)
            {
                var w = Field(Mat.Concrete, out var inside, 1000 + i * 23, 1400, 1700, 2100); var me = w.AddMole(0, "shooter", 1240 + i * 31, 300); Go(w, .3f);
                foreach (var m in w.Moles) m.Hp = 100;
                w.Fire(me, WeaponType.Nuke, Up, 1, 3); Go(w, 14);
                foreach (var m in w.Moles) { int hurt = 100 - m.Hp; if (m == inside) under += hurt / 12f; else { open += hurt; n++; worst = Math.Max(worst, hurt); } }
            }
            TestContext.Out.WriteLine($"in the open {open / n:0.0}, worst {worst}, under the roof {under:0.0}");
            Assert.That(open / n, Is.InRange(9f, 45f), "it is a shower, not the end of the match"); Assert.That(under, Is.LessThan(4f), "a roof is a roof"); Assert.That(worst, Is.LessThan(100));
        }

        [Test]
        public void EverywhereItBurstsRainsAndComesToRest([Range(1, 16)] int day)
        {
            var l = Campaign.Days[day - 1];
            for (int seed = 1; seed <= 2; seed++)
            {
                var map = l.Build(seed, l); var w = Phys.Attach(map.Open()); foreach (var s in map.Spawns) w.AddMole(s.Team, "m", s.X, s.Y); Go(w, 1);
                Assert.That(w.High, Is.InRange(map.Ground + 300, w.Mask.Height - 59f));
                Mole me = null; float a = Up;
                foreach (var m in w.Moles) for (int i = -4; i <= 4 && me == null; i++) if (w.SkyOpen(m, Up + i * .2f, out _, out _)) { me = m; a = Up + i * .2f; }
                if (l.NoSky) { Assert.That(me, Is.Null, "no way out of the mine"); return; }
                if (me == null) { me = w.Moles[0]; for (float x = me.X; x > 60; x -= 20) { float y = w.High; while (y > w.WaterY && !w.SolidAt(x, y)) y -= 2; if (y > w.WaterY + 20) { me.X = x; me.Y = y + 2; if (w.SkyOpen(me, Up, out _, out _)) break; } } }
                var fired = w.Fire(me, WeaponType.Nuke, a, 1, 3); Assert.That(fired, Is.Not.Null, $"seed {seed}: from {me.X:0},{me.Y:0}");
                string Fast() => string.Join(",", w.Blocks.Where(b => !b.Broken && b.Awake && b.Speed > 90).Select(b => $"#{b.Id} {b.Pic ?? Materials.Name(b.Mat)} at {b.X:0},{b.Y:0} v {b.VX:0},{b.VY:0}")) + string.Join(",", w.Moles.Where(m => !m.Grounded || m.Knocked).Select(m => $" mole {m.Id} {m.Hp} hp at {m.X:0},{m.Y:0} v {m.VX:0},{m.VY:0}"));
                var waits = new List<string>(); string last = null;
                float t = 0; for (int calm = 0; t < 26 && calm < 60; t += World.Dt) { if (t > 16f) { w.GroundFires.Clear(); foreach (var b in w.Blocks) b.Burning = false; } w.Step(null, 0, false, false); calm = w.IsSettled(t) ? calm + 1 : 0; string now = w.IsSettled(t) ? "calm" : w.Unrest(t) ?? "fire"; if (now != last && t > 12) waits.Add($"{t:0.0} {now} {(now == "calm" ? "" : Fast())}"); last = now; } // the game waits 16 s at most, and a house on fire can go on falling for longer
                TestContext.Out.WriteLine($"day {day} seed {seed}: calm after {t:0.0} s, burning {w.Blocks.Count(b => b.Burning && !b.Broken)}, broken {w.Blocks.Count(b => b.Broken)} of {w.Blocks.Count}, hp {string.Join(" ", w.Moles.Select(m => m.Hp))}");
                Assert.That(w.NukeBeats.Select(b => b.Beat), Does.Contain(NukeBeat.SunOut)); Assert.That(w.Raining, Is.False);
                Assert.That(t, Is.LessThan(24f), $"seed {seed} still waits: {string.Join("; ", waits)}: {string.Join(", ", w.Blocks.Where(b => !b.Broken && b.Awake && b.Speed > 12).Select(b => $"#{b.Id} {b.Pic ?? Materials.Name(b.Mat)} at {b.X:0},{b.Y:0} v {b.VX:0},{b.VY:0} w {b.W:0.0}"))}");
                foreach (var m in w.Moles) Assert.That(float.IsNaN(m.X + m.Y), Is.False);
            }
        }

        [Test]
        public void ItIsBroughtWithTheSecondTurnAndNotIntoTheMine()
        {
            foreach (var l in Campaign.Days)
            {
                var w = new World(new TerrainMask(400, 300), 0); l.Arm(w); var brought = new List<WeaponType>();
                w.TakeTurn(0, brought); Assert.That(w.Has(0, WeaponType.Nuke), Is.False, l.Title);
                w.TakeTurn(0, brought); Assert.That(w.Has(0, WeaponType.Nuke), Is.EqualTo(!l.NoSky), l.Title); Assert.That(brought.Contains(WeaponType.Nuke), Is.EqualTo(!l.NoSky));
            }
            Assert.That(Campaign.Days.Count(l => l.NoSky), Is.EqualTo(1));
        }

        [Test]
        public void TheComputerSendsItOverThoseWithoutARoof()
        {
            int used = 0; const int asked = 60;
            for (int i = 0; i < asked; i++)
            {
                var w = Field(Mat.Air, out _, 1100, 1800); foreach (float fx in new[] { 690f, 780f }) w.AddMole(0, "a", fx, 300); Go(w, .3f);
                var me = w.Moles[1]; var plan = Bot.Plan(w, me, new Random(i), .03f, false);
                if (plan.Weapon != WeaponType.Nuke) continue;
                used++; Assert.That(w.SkyOpen(me, plan.Angle, out float x, out _), Is.True); Assert.That(x, Is.LessThan(1000), "over the others, not over itself");
            }
            TestContext.Out.WriteLine($"sent {used} times of {asked}"); Assert.That(used, Is.InRange(1, 40));
            // Under its own roof it does not even think of it, and it spares its friends.
            for (int i = 0; i < 40; i++)
            {
                var w = Field(Mat.Concrete, out var me, 1500, 1560); me.Team = 1; w.Moles[1].Team = w.Moles[2].Team = 0; Assert.That(Bot.Plan(w, me, new Random(i), .03f, false).Weapon, Is.Not.EqualTo(WeaponType.Nuke), "under a roof");
                w = Field(Mat.Concrete, out var hidden, 1000, 1060, 1120); foreach (var m in w.Moles) m.Team = m == hidden ? 0 : 1;
                Assert.That(Bot.Plan(w, w.Moles[1], new Random(i), .03f, false).Weapon, Is.Not.EqualTo(WeaponType.Nuke), "only its friends are in the open");
            }
        }
    }
}
