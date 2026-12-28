using System;
using System.Collections.Generic;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>
    /// Wrecks a place again and again and watches every block. A block squeezed between a slab and the ground
    /// used to be thrown off at thousands of pixels a second; this must not come back.
    /// </summary>
    public class TraceTests
    {
        [TestCase(1), TestCase(2), TestCase(4), TestCase(6), TestCase(8), TestCase(13), TestCase(15)]
        public void NothingFliesOffLikeARocket(int day)
        {
            var bad = new List<string>(); float top = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var l = Campaign.Days[day - 1]; var map = l.Build(seed, l); var w = Phys.Attach(map.Open());
                foreach (var s in map.Spawns) w.AddMole(s.Team, "m", s.X, s.Y);
                var rng = new Random(seed); var said = new HashSet<int>();
                for (int k = 0; k < 7; k++)
                {
                    var m = w.Moles[rng.Next(w.Moles.Count)];
                    float x = m.X + rng.Next(-160, 160), y = m.Y + rng.Next(-60, 160);
                    string what = new[] { "blast", "acid", "slab" }[k % 3] + $" at {x:0},{y:0}";
                    switch (k % 3)
                    {
                        case 0: w.Explode(x, y, 60, 50); break;
                        case 1: w.Call(w.Moles[0], WeaponType.AcidRain, x); break;
                        default: w.Call(w.Moles[0], WeaponType.Slab, x); break;
                    }
                    for (int t = 0; t < 420; t++)
                    {
                        w.Step(null, 0, false, false);
                        foreach (var b in w.Blocks)
                        {
                            if (b.Broken || !b.Awake) continue;
                            top = Math.Max(top, b.Speed);
                            if (b.Speed > 2500 && said.Add(b.Id) && bad.Count < 8)
                                bad.Add($"seed {seed} {what} tick {t}: #{b.Id} mat {b.Mat} area {b.Area:0} at {b.X:0},{b.Y:0} v {b.VX:0},{b.VY:0} w {b.W:0.0}");
                        }
                        w.Explosions.Clear();
                    }
                }
            }
            TestContext.Out.WriteLine($"day {day}: fastest block {top:0} px/s");
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }
    }
}
