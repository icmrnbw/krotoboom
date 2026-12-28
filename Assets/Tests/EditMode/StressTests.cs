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
                for (int a = 0; a < 16; a += 2)
                {
                    var spawns = new List<SpawnPoint>();
                    var mask = TwoTowersMap.Generate(12345, spawns, 3);
                    var w = Phys.Attach(new World(mask, TwoTowersMap.WaterLevel));
                    foreach (var s in spawns) w.AddMole(s.Team, "m", s.X, s.Y);
                    for (int i = 0; i < 240; i++) w.Step(null, 0, false, false);
                    var m = w.Moles[mi];
                    float angle = (float)((a % 8) * Math.PI / 4);
                    w.Fire(m, a < 8 ? WeaponType.Rocket : WeaponType.Grenade, angle, a < 8 ? 0.15f : 0.29f, 2);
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
                    var w = Phys.Attach(new World(TwoTowersMap.Generate(12345, spawns, 3), TwoTowersMap.WaterLevel));
                    foreach (var s in spawns) w.AddMole(s.Team, "m", s.X, s.Y);
                    for (int i = 0; i < 120; i++) w.Step(null, 0, false, false);
                    var m = w.Moles[mi];
                    float y0 = m.Y;
                    // Walk to the wall (window or stairs side) on the same floor.
                    for (int i = 0; i < 60 * 8; i++) w.Step(m, dir, false, false);
                    if (System.Math.Abs(m.Y - y0) > 3) fails.Add($"mole{mi} dir{dir}: left its floor walking to the wall (dy={m.Y - y0:F0})");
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
        // A few pixels of sag are normal (Block.InPlace allows 8); the bug slid a top wall by up to 72.
        public void TowersStandStraightWhenAMatchStarts()
        {
            for (int k = 0; k < 24; k++)
            {
                var w = new World(TwoTowersMap.Generate(12345 + k % 4, new List<SpawnPoint>(), 3), TwoTowersMap.WaterLevel);
                var built = new List<(float x, float y)>();
                foreach (var b in w.Blocks) built.Add((b.X, b.Y));
                Phys.Attach(w);
                for (int i = 0; i < built.Count; i++)
                {
                    Assert.That(Math.Abs(w.Blocks[i].X - built[i].x), Is.LessThan(8f), $"match {k}: block #{i} slid sideways");
                    Assert.That(Math.Abs(w.Blocks[i].Y - built[i].y), Is.LessThan(8f), $"match {k}: block #{i} sank");
                }
            }
        }

        [Test]
        public void LeaningOnAWallDoesNotMoveTheTower()
        {
            for (int mi = 0; mi < 6; mi++)
            {
                var w = Towers();
                int outward = w.Moles[mi].Team == 0 ? -1 : 1;
                void Lean(float most, string say)
                {
                    var start = new Dictionary<Block, (float x, float y)>();
                    foreach (var b in w.Blocks) start[b] = (b.X, b.Y);
                    for (int i = 0; i < 60 * 15; i++) w.Step(w.Moles[mi], outward, false, false);
                    foreach (var kv in start)
                    {
                        float dx = kv.Key.X - kv.Value.x, dy = kv.Key.Y - kv.Value.y;
                        Assert.That(Math.Max(Math.Abs(dx), Math.Abs(dy)), Is.LessThan(most), $"mole{mi} at {w.Moles[mi].X:0},{w.Moles[mi].Y:0}: #{kv.Key.Id} {kv.Key.Mat} at {kv.Value.x:0},{kv.Value.y:0} moved {dx:0.00},{dy:0.00}: {say}");
                    }
                }
                Lean(2.5f, "it wakes the tower, and the seams settle: a tenth of a pixel each, that adds up to the roof");
                Lean(.1f, "but only once, however long it leans");
            }
        }

        [Test, Timeout(600000)]
        public void BotVersusBotFinishesAMatch()
        {
            var spawns = new List<SpawnPoint>();
            var g = Phys.Attach(new World(TwoTowersMap.Generate(777, spawns, 3), TwoTowersMap.WaterLevel));
            foreach (var s in spawns) g.AddMole(s.Team, "m", s.X, s.Y);
            for (int i = 0; i < 120; i++) g.Step(null, 0, false, false);
            var rng = new Random(5);
            var used = new Dictionary<WeaponType, int>(); var think = new Stopwatch();
            var recent = new[] { new Queue<WeaponType>(), new Queue<WeaponType>() }; // as in the game: it likes a change
            int team = 0;
            int turn = 0;
            for (; turn < 120; turn++)
            {
                var me = g.NextMole(team);
                g.Wind = rng.Next(-10, 11);
                think.Start();
                var plan = Bot.Plan(g, me, rng, recent: recent[team]);
                think.Stop();
                if (plan.WalkDir != 0)
                {
                    for (int i = 0; i < 240; i++) g.Step(me, plan.WalkDir, false, false);
                    plan = Bot.Plan(g, me, rng, allowWalk: false, recent: recent[team]);
                }
                recent[team].Enqueue(plan.Weapon); if (recent[team].Count > 3) recent[team].Dequeue();
                used[plan.Weapon] = used.TryGetValue(plan.Weapon, out int n) ? n + 1 : 1;
                if (Weapons.Targeted(plan.Weapon)) g.Call(me, plan.Weapon, plan.TargetX);
                else g.Fire(me, plan.Weapon, plan.Angle, plan.Power, plan.Fuse);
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
            string kinds = ""; foreach (var kv in used) kinds += $" {kv.Key}x{kv.Value}";
            UnityEngine.Debug.Log($"[Bot] match over after {turn + 1} turns, {think.ElapsedMilliseconds / (turn + 1)} ms a turn to think:{kinds}");
            Assert.That(turn, Is.LessThan(120), "bots finish a match");
            Assert.That(used.Count, Is.GreaterThan(4), "the bot likes variety:" + kinds);
        }
    
        static World Towers()
        {
            var spawns = new List<SpawnPoint>();
            var w = Phys.Attach(new World(TwoTowersMap.Generate(12345, spawns, 3), TwoTowersMap.WaterLevel));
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

        static float Top(World w, float x0, float x1)
        {
            float top = 0;
            foreach (var b in w.Blocks)
            {
                if (b.Broken || b.X < x0 || b.X > x1) continue;
                for (int i = 0; i < b.Verts.Length; i++) { b.World(i, out _, out float y); top = Math.Max(top, y); }
            }
            return top;
        }

        [Test]
        public void MegaBombFloorsATowerInOneShot()
        {
            var w = Towers();
            float tx = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f;
            float half = TwoTowersMap.TowerWidth / 2f + 40;
            float top = Top(w, tx - half, tx + half);
            w.Explode(tx, 900, Weapons.Radius(WeaponType.MegaBomb), Weapons.Damage(WeaponType.MegaBomb), Weapons.StoneFactor(WeaponType.MegaBomb), Weapons.BlockPower(WeaponType.MegaBomb));
            for (int i = 0; i < 60 * 12; i++) w.Step(null, 0, false, false);
            float after = Top(w, tx - half, tx + half);
            Assert.That(after, Is.LessThan(top - 200), $"tower top {top} -> {after}");
        }

        [Test]
        public void TowersStandOnTheirOwn()
        {
            var w = Towers();
            Assert.That(w.Blocks.Count, Is.GreaterThan(100));
            var start = new Dictionary<Block, (float, float, float)>();
            foreach (var b in w.Blocks) start[b] = (b.X, b.Y, b.Angle);
            for (int i = 0; i < 60 * 8; i++) w.Step(null, 0, false, false);
            var bad = new List<string>();
            foreach (var kv in start)
            {
                var b = kv.Key; var (x, y, a) = kv.Value;
                if (b.Broken) { bad.Add($"#{b.Id} {Materials.Name(b.Mat)} broke"); continue; }
                float d = (float)Math.Sqrt((b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y));
                if (d > 3 || Math.Abs(b.Angle - a) > 0.03f) bad.Add($"#{b.Id} {Materials.Name(b.Mat)} {b.Layer} at {x:F0},{y:F0} moved {d:F1}px {b.Angle - a:F3}rad");
            }
            Assert.That(bad, Is.Empty, "nothing falls or breaks by itself:\n" + string.Join("\n", bad));
        }

        [Test]
        public void StrawBreaksButReinforcedConcreteHolds()
        {
            var w = Towers();
            Block straw = null, rc = null;
            foreach (var b in w.Blocks)
            {
                if (straw == null && b.Mat == Mat.Straw) straw = b;
                if (rc == null && b.Mat == Mat.RConcrete && b.Layer == BlockLayer.Front) rc = b;
            }
            w.Explode(straw.X, straw.Y, 60, 50, 0.6f, 2.2f);
            w.Explode(rc.X, rc.Y, 60, 50, 0.6f, 2.2f);
            Assert.That(straw.Broken, Is.True, "straw breaks from a rocket");
            Assert.That(rc.Broken, Is.False, "reinforced concrete takes more than one rocket");
            Assert.That(rc.Hp, Is.LessThan(rc.MaxHp));
        }

        [Test]
        public void StrawRoofCatchesFireAndBurnsDown()
        {
            var w = Towers();
            Block roof = null;
            foreach (var b in w.Blocks) if (b.Mat == Mat.Straw && (roof == null || b.Y > roof.Y)) roof = b;
            for (int tries = 0; tries < 10 && !roof.Burning; tries++) w.Explode(roof.X, roof.Y + 90, 40, 5, 0.6f, 0.01f);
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
            foreach (var b in r.Blocks) if (b.Mat == Mat.Stairs) { b.Burning = true; burning.Add(b); }
            for (int i = 0; i < 60 * 10; i++) r.Step(null, 0, false, false);
            int still = 0; foreach (var b in burning) if (!b.Broken && b.Burning) still++;
            Assert.That(still, Is.LessThan(burning.Count / 3), "rain puts most fires out");
        }
    }

    /// Gives a test world real block physics (Box2D), cleaning up the previous test's bodies.
    static class Phys
    {
        static Krotoboom.Game.BlockPhysics _current;
        public static World Attach(World w)
        {
            _current?.Dispose();
            _current = new Krotoboom.Game.BlockPhysics(w.Mask, null, w.G);
            w.Physics = _current;
            return w;
        }
    }
}