using System;
using System.Collections.Generic;
using System.Diagnostics;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    public class StressTests
    {
        [Test]
        public void ShotsInsideTowerAlwaysSettle()
        {
            var report = new List<string>();
            int shots = 0;
            double worstMs = 0;
            for (int mi = 0; mi < 6; mi++)
            {
                for (int a = 0; a < 16; a++)
                {
                    var spawns = new List<SpawnPoint>();
                    var mask = TwoTowersMap.Generate(12345, spawns, 3);
                    var w = new World(mask, TwoTowersMap.WaterLevel);
                    foreach (var s in spawns) w.AddMole(s.Team, "m", s.X, s.Y);
                    for (int i = 0; i < 240; i++) w.Step(null, 0, false, false);
                    var m = w.Moles[mi];
                    float angle = (float)((a % 8) * Math.PI / 4);
                    w.Fire(m, a < 8 ? WeaponType.Rocket : WeaponType.Grenade, angle, a < 8 ? 0.15f : 0.4f, 2);
                    shots++;
                    var sw = Stopwatch.StartNew();
                    int t = 0; int settledFor = 0;
                    for (; t < 60 * 30; t++)
                    {
                        var ts = Stopwatch.StartNew();
                        w.Step(null, 0, false, false);
                        worstMs = Math.Max(worstMs, ts.Elapsed.TotalMilliseconds);
                        w.Explosions.Clear(); w.Damages.Clear(); w.NewIslands.Clear(); w.LandedIslands.Clear(); w.Bounces.Clear(); w.Splashes.Clear();
                        settledFor = w.IsSettled() ? settledFor + 1 : 0;
                        if (settledFor > 60) break;
                    }
                    if (settledFor <= 60)
                    {
                        string why = $"mole{mi} a{a}: proj={w.Projectiles.Count} isl={w.Islands.Count}";
                        foreach (var o in w.Moles) if (!o.Drowned && (!o.Grounded || o.Knocked)) why += $" | m{o.Id} x={o.X:F1} y={o.Y:F1} vx={o.VX:F1} vy={o.VY:F1} g={o.Grounded} k={o.Knocked}";
                        foreach (var f in w.Islands) why += $" | isl at {f.X},{f.Y} {f.Island.Width}x{f.Island.Height} vy={f.VY:F0}";
                        report.Add(why);
                    }
                }
            }
            UnityEngine.Debug.Log($"[Stress] shots={shots} worstTickMs={worstMs:F1} failures={report.Count}\n" + string.Join("\n", report));
            Assert.That(report, Is.Empty, string.Join("\n", report));
        }
    
        [Test]
        public void EverySpawnedMoleCanReachBothWallsAndClimbTheStairs()
        {
            var fails = new List<string>();
            for (int mi = 0; mi < 6; mi++)
            {
                bool climbed = false;
                foreach (int dir in new[] { -1, 1 })
                {
                    var spawns = new List<SpawnPoint>();
                    var w = new World(TwoTowersMap.Generate(12345, spawns, 3), TwoTowersMap.WaterLevel);
                    foreach (var s in spawns) w.AddMole(s.Team, "m", s.X, s.Y);
                    for (int i = 0; i < 120; i++) w.Step(null, 0, false, false);
                    var m = w.Moles[mi];
                    float y0 = m.Y;
                    // Walk to the wall (window or stairs side) on the same floor.
                    for (int i = 0; i < 60 * 5; i++) w.Step(m, dir, false, false);
                    if (System.Math.Abs(m.Y - y0) > 1) fails.Add($"mole{mi} dir{dir}: left its floor walking to the wall (dy={m.Y - y0:F0})");
                    float wallX = m.X;
                    // Turn round, hop on to the stairs and walk up.
                    for (int i = 0; i < 60 * 10; i++) w.Step(m, -dir, i == 3, false);
                    if (m.Y - y0 > TwoTowersMap.FloorHeight - 2) climbed = true;
                }
                if (!climbed) fails.Add($"mole{mi}: could not climb to the next floor");
            }
            Assert.That(fails, Is.Empty, string.Join("\n", fails));
        }
    
        [Test]
        public void BotVersusBotFinishesAMatch()
        {
            var spawns = new List<SpawnPoint>();
            var g = new World(TwoTowersMap.Generate(777, spawns, 3), TwoTowersMap.WaterLevel);
            foreach (var s in spawns) g.AddMole(s.Team, "m", s.X, s.Y);
            for (int i = 0; i < 120; i++) g.Step(null, 0, false, false);
            var rng = new Random(5);
            int team = 0; int[] next = { 0, 0 };
            int turn = 0;
            for (; turn < 120; turn++)
            {
                var list = g.Moles.FindAll(m => m.Team == team && m.Alive);
                var me = list[next[team]++ % list.Count];
                g.Wind = rng.Next(-10, 11);
                var plan = Bot.Plan(g, me, rng);
                if (plan.WalkDir != 0)
                {
                    for (int i = 0; i < 240; i++) g.Step(me, plan.WalkDir, false, false);
                    plan = Bot.Plan(g, me, rng, allowWalk: false);
                }
                g.Fire(me, plan.Weapon, plan.Angle, plan.Power, plan.Fuse);
                int settled = 0;
                for (int t = 0; t < 60 * 15 && settled < 40; t++)
                {
                    g.Step(null, 0, false, false);
                    g.Explosions.Clear(); g.Damages.Clear(); g.NewIslands.Clear(); g.LandedIslands.Clear(); g.Bounces.Clear(); g.Splashes.Clear();
                    settled = g.IsSettled() ? settled + 1 : 0;
                }
                foreach (var m in g.Moles) if (m.Alive && m.Hp <= 0) m.Alive = false;
                if (!g.Moles.Exists(m => m.Team == 0 && m.Alive) || !g.Moles.Exists(m => m.Team == 1 && m.Alive)) break;
                team = 1 - team;
            }
            UnityEngine.Debug.Log($"[Bot] match over after {turn + 1} turns");
            Assert.That(turn, Is.LessThan(120), "bots finish a match");
        }
    
        static World Towers()
        {
            var spawns = new List<SpawnPoint>();
            var w = new World(TwoTowersMap.Generate(12345, spawns, 3), TwoTowersMap.WaterLevel);
            foreach (var s in spawns) w.AddMole(s.Team, "m", s.X, s.Y);
            for (int i = 0; i < 120; i++) w.Step(null, 0, false, false);
            return w;
        }

        [Test]
        public void DynamiteSitsThenBlowsABigHole()
        {
            var w = Towers();
            var me = w.Moles[0];
            w.Fire(me, WeaponType.Dynamite, 0, 0, 4);
            for (int i = 0; i < 60 * 3; i++) { w.Step(null, 0, false, false); Assert.That(w.Explosions.Count, Is.EqualTo(0), "not before the fuse"); }
            for (int i = 0; i < 60 * 2 && w.Explosions.Count == 0; i++) w.Step(null, 0, false, false);
            Assert.That(w.Explosions.Count, Is.EqualTo(1));
            Assert.That(w.Explosions[0].Radius, Is.EqualTo(Weapons.Radius(WeaponType.Dynamite)));
            Assert.That(System.Math.Abs(w.Explosions[0].X - me.X), Is.LessThan(40), "went off where it was dropped");
        }

        [Test]
        public void AirstrikeDropsFiveMissilesOnTheTarget()
        {
            var w = Towers();
            float target = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f;
            w.Airstrike(w.Moles[0], target);
            int booms = 0; float minX = float.MaxValue, maxX = float.MinValue;
            for (int i = 0; i < 60 * 8; i++)
            {
                w.Step(null, 0, false, false);
                foreach (var e in w.Explosions) { booms++; minX = System.Math.Min(minX, e.X); maxX = System.Math.Max(maxX, e.X); }
                w.Explosions.Clear();
            }
            Assert.That(booms, Is.EqualTo(5));
            Assert.That(minX, Is.GreaterThan(target - 200)); Assert.That(maxX, Is.LessThan(target + 200));
        }

        [Test]
        public void MegaBombFloorsATowerInOneShot()
        {
            var w = Towers();
            float tx = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f;
            int top = 0; for (int y = w.Mask.Height - 1; y > 0; y--) if (w.Mask.Solid((int)tx, y)) { top = y; break; }
            w.Explode(tx, 900, Weapons.Radius(WeaponType.MegaBomb), Weapons.Damage(WeaponType.MegaBomb), Weapons.StoneFactor(WeaponType.MegaBomb), Weapons.BlockPower(WeaponType.MegaBomb));
            Assert.That(w.Islands.Count, Is.GreaterThan(0), "the top comes loose");
            for (int i = 0; i < 60 * 12 && w.Islands.Count > 0; i++) w.Step(null, 0, false, false);
            int after = 0; for (int y = w.Mask.Height - 1; y > 0; y--) if (w.Mask.Solid((int)tx, y)) { after = y; break; }
            Assert.That(after, Is.LessThan(top - 200), $"tower top {top} -> {after}");
        }

        [Test]
        public void TowersStandOnTheirOwn()
        {
            var w = Towers();
            Assert.That(w.Blocks.Count, Is.GreaterThan(100));
            w.UpdateSupport();
            for (int i = 0; i < 120; i++) w.Step(null, 0, false, false);
            int moving = 0, broken = 0;
            foreach (var b in w.Blocks) { if (b == null) continue; if (b.Body != null) moving++; if (b.Broken) broken++; }
            Assert.That(moving + broken, Is.EqualTo(0), "nothing falls or breaks by itself");
        }

        [Test]
        public void GlassShattersButReinforcedConcreteHolds()
        {
            var w = Towers();
            Block glass = null, rc = null;
            foreach (var b in w.Blocks)
            {
                if (b == null) continue;
                if (glass == null && b.Mat == Mat.Glass) glass = b;
                if (rc == null && b.Mat == Mat.RConcrete) rc = b;
            }
            w.BlockCenter(glass, out float gx, out float gy);
            w.BlockCenter(rc, out float rx, out float ry);
            w.Explode(gx, gy, 30, 20);
            w.Explode(rx, ry, 60, 50, 0.6f, 2.2f);
            Assert.That(glass.Broken, Is.True, "glass breaks from a small blast");
            Assert.That(rc.Broken, Is.False, "reinforced concrete takes more than one rocket");
            Assert.That(rc.Hp, Is.LessThan(rc.MaxHp));
        }

        [Test]
        public void StrawRoofCatchesFireAndBurnsDown()
        {
            var w = Towers();
            Block roof = null;
            foreach (var b in w.Blocks) if (b != null && b.Mat == Mat.Straw && (roof == null || b.YMax > roof.YMax)) roof = b;
            w.BlockCenter(roof, out float x, out float y);
            for (int tries = 0; tries < 10 && !roof.Burning; tries++) w.Explode(x, roof.YMax + 80, 40, 5, 0.6f, 0.01f);
            Assert.That(roof.Burning, Is.True, "a blast nearby sets straw alight");
            for (int i = 0; i < 60 * 15 && !roof.Broken; i++) w.Step(null, 0, false, false);
            Assert.That(roof.Broken, Is.True, "straw burns away");
        }

        [Test]
        public void WeatherChangesAndSetsTheWind()
        {
            var w = Towers();
            var rng = new Random(5);
            w.InitWeather(rng);
            var seen = new HashSet<WeatherKind>();
            for (int t = 0; t < 300; t++)
            {
                var forecast = w.Forecast;
                w.NextTurnWeather(rng);
                Assert.That(w.Weather, Is.EqualTo(forecast), "the forecast comes true");
                seen.Add(w.Weather);
                Assert.That(Math.Abs(w.Wind), Is.LessThanOrEqualTo(10));
                if (w.Weather == WeatherKind.Fog) Assert.That(Math.Abs(w.Wind), Is.LessThanOrEqualTo(2));
                if (w.Weather == WeatherKind.Windy) Assert.That(Math.Abs(w.Wind), Is.GreaterThanOrEqualTo(5));
            }
            Assert.That(seen.Count, Is.EqualTo(6), "every kind of weather shows up");
        }

        [Test]
        public void StormThrowsLightningAndRainPutsOutFire()
        {
            var w = Towers();
            w.Weather = WeatherKind.Storm;
            int strikes = 0;
            for (int i = 0; i < 60 * 30; i++) { w.Step(null, 0, false, false); strikes += w.Lightnings.Count; w.Lightnings.Clear(); }
            Assert.That(strikes, Is.GreaterThanOrEqualTo(2), "lightning strikes during a storm");

            var r = Towers();
            r.Weather = WeatherKind.Rain;
            var burning = new List<Block>();
            foreach (var b in r.Blocks) if (b != null && b.Mat == Mat.Stairs) { b.Burning = true; burning.Add(b); }
            for (int i = 0; i < 60 * 10; i++) r.Step(null, 0, false, false);
            int still = 0; foreach (var b in burning) if (!b.Broken && b.Burning) still++;
            Assert.That(still, Is.LessThan(burning.Count / 3), "rain puts most fires out");
        }
    }
}