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
    }
}
