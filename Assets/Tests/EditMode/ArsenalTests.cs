using System;
using System.Collections.Generic;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    public class ArsenalTests
    {
        static World Towers()
        {
            var spawns = new List<SpawnPoint>();
            var w = Phys.Attach(new World(TwoTowersMap.Generate(12345, spawns, 3), TwoTowersMap.WaterLevel));
            foreach (var s in spawns) w.AddMole(s.Team, "m", s.X, s.Y);
            for (int i = 0; i < 120; i++) w.Step(null, 0, false, false);
            return w;
        }

        static Mole MoleOnOpenGround(World w, float x)
        {
            var m = w.AddMole(0, "digger", x, TwoTowersMap.Height - 200);
            for (int i = 0; i < 400 && !m.Grounded; i++) w.Step(null, 0, false, false);
            Assert.That(m.Grounded && m.Alive, Is.True);
            Assert.That(m.Y, Is.GreaterThan(TwoTowersMap.WaterLevel + 100));
            return m;
        }

        [Test]
        public void ThrownWeaponsReachTheEnemyTower()
        {
            var w = Towers();
            int enemyX = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth;
            foreach (var wind in new[] { 0f, -10f })
            {
                w.Wind = wind;
                foreach (var type in new[] { WeaponType.Grenade, WeaponType.Cluster, WeaponType.Molotov, WeaponType.Rocket })
                {
                    // A mole standing at the enemy-side window of its floor, the place you throw from.
                    float worst = float.MaxValue; string log = "";
                    foreach (var m0 in w.Moles)
                    {
                        if (m0.Team != 0) continue;
                        var m = new Mole { X = 330 + TwoTowersMap.TowerWidth - 40, Y = m0.Y, Facing = 1, Team = 0, Id = 999 };
                        float best = float.MinValue;
                        for (float a = 0.05f; a < 1.5f; a += 0.02f)
                            if (w.SimulateShot(m, type, a, 1f, 5f, out float x, out _)) best = Math.Max(best, x);
                        worst = Math.Min(worst, best); log += $" y{m.Y:0}:{best:0}";
                    }
                    TestContext.Out.WriteLine($"{type} wind {wind}: reach{log} (enemy tower at {enemyX})");
                    Assert.That(worst, Is.GreaterThan(enemyX + (wind == 0 ? 40 : 10)), $"{type} wind {wind}");
                }
            }
        }

        [Test]
        public void ConcreteResistsTheBeamMost()
        {
            Assert.That(World.BeamResist(Mat.Straw), Is.LessThan(World.BeamResist(Mat.Wood)));
            Assert.That(World.BeamResist(Mat.Wood), Is.LessThan(World.BeamResist(Mat.Brick)));
            Assert.That(World.BeamResist(Mat.Brick), Is.LessThan(World.BeamResist(Mat.Steel)));
            Assert.That(World.BeamResist(Mat.Steel), Is.LessThan(World.BeamResist(Mat.Concrete)));
            Assert.That(World.BeamResist(Mat.Concrete), Is.LessThanOrEqualTo(World.BeamResist(Mat.RConcrete)));
        }

        [Test]
        public void BlasterBurnsIntoTheWallAndStops()
        {
            var w = Towers();
            var me = w.Moles[0];
            float[] hp0 = new float[w.Blocks.Count];
            for (int i = 0; i < hp0.Length; i++) hp0[i] = w.Blocks[i].Hp;
            w.Fire(me, WeaponType.Blaster, (float)Math.PI / 2, 1f, 0); // up into the concrete slab above
            Assert.That(w.Beams.Count, Is.EqualTo(1));
            var b = w.Beams[0];
            float len = (float)Math.Sqrt((b.X1 - b.X0) * (b.X1 - b.X0) + (b.Y1 - b.Y0) * (b.Y1 - b.Y0));
            int hurt = 0;
            for (int i = 0; i < hp0.Length; i++) if (w.Blocks[i].Hp < hp0[i] || w.Blocks[i].Broken) hurt++;
            UnityEngine.Debug.Log($"[Blaster] beam {len:F0} px, {hurt} blocks hit");
            Assert.That(hurt, Is.GreaterThan(0), "the beam damages what it passes through");
            Assert.That(len, Is.LessThan(300f), "concrete soaks up the beam fast");
        }

        [Test]
        public void OrbitalLaserBurnsIntoTheGround()
        {
            var w = Towers();
            var m = MoleOnOpenGround(w, 880);
            w.Explosions.Clear();
            w.OrbitalStrike(m, 960);
            var beam = w.Beams[0];
            Assert.That(beam.Orbital, Is.True);
            Assert.That(beam.Y1, Is.LessThan(m.Y - 30f), "burns down below the surface");
            Assert.That(w.Explosions.Count, Is.EqualTo(1), "ends in a blast");
        }

        [Test]
        public void DiggingMovesTheMoleThroughTheGround()
        {
            var w = Towers();
            var m = MoleOnOpenGround(w, 900);
            float x0 = m.X, y0 = m.Y;
            w.Fire(m, WeaponType.Dig, -0.35f, 1f, 0);
            Assert.That(m.DigTime, Is.GreaterThan(0));
            Assert.That(w.IsSettled(), Is.False, "the turn waits for the digging");
            for (int i = 0; i < 300 && m.DigTime > 0; i++) w.Step(null, 0, false, false);
            for (int i = 0; i < 200; i++) w.Step(null, 0, false, false);
            float moved = (float)Math.Sqrt((m.X - x0) * (m.X - x0) + (m.Y - y0) * (m.Y - y0));
            UnityEngine.Debug.Log($"[Dig] moved {moved:F0} px to {m.X:F0},{m.Y:F0}");
            Assert.That(moved, Is.GreaterThan(60f), "dug a tunnel");
            Assert.That(m.Y, Is.LessThan(y0 - 10f), "went down into the ground");
            Assert.That(m.Alive, Is.True);
        }

        [Test]
        public void ClusterBombSplitsIntoBomblets()
        {
            var w = Towers();
            var m = MoleOnOpenGround(w, 900);
            w.Fire(m, WeaponType.Cluster, (float)Math.PI * 0.45f, 0.36f, 0);
            int blasts = 0;
            for (int i = 0; i < 60 * 10 && (blasts == 0 || w.Projectiles.Count > 0); i++) { w.Step(null, 0, false, false); blasts += w.Explosions.Count; w.Explosions.Clear(); }
            Assert.That(blasts, Is.GreaterThanOrEqualTo(4), "main blast plus bomblets");
        }

        [Test]
        public void MolotovLeavesFireOnTheGround()
        {
            var w = Towers();
            var m = MoleOnOpenGround(w, 900);
            w.Fire(m, WeaponType.Molotov, 0.9f, 0.325f, 0);
            for (int i = 0; i < 60 * 6 && w.Projectiles.Count > 0; i++) w.Step(null, 0, false, false);
            Assert.That(w.GroundFires.Count, Is.GreaterThan(0));
            for (int i = 0; i < 60 * 10; i++) w.Step(null, 0, false, false);
            Assert.That(w.GroundFires.Count, Is.EqualTo(0), "fire burns out");
        }

        [Test]
        public void DrillBoresInBeforeItGoesOff()
        {
            var w = Towers();
            var m = MoleOnOpenGround(w, 900);
            float y0 = m.Y;
            w.Fire(m, WeaponType.Drill, (float)Math.PI * 0.5f, 0.25f, 0); // straight up, falls back down
            ExplosionEvent? e = null;
            for (int i = 0; i < 60 * 10 && e == null; i++) { w.Step(null, 0, false, false); if (w.Explosions.Count > 0) e = w.Explosions[0]; }
            Assert.That(e, Is.Not.Null);
            Assert.That(e.Value.Y, Is.LessThan(y0 - 40f), "went off deep below where it hit");
        }
    }
}
