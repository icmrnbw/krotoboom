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
                foreach (var type in new[] { WeaponType.Grenade, WeaponType.Cluster, WeaponType.Molotov, WeaponType.Rocket, WeaponType.Mortar, WeaponType.Salvo, WeaponType.Drill, WeaponType.Sticky, WeaponType.Gas, WeaponType.Vacuum, WeaponType.Harpoon, WeaponType.Acid })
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

        // ---------------- the thirty ----------------

        [Test]
        public void ThereAreThirtyThreeWeaponsWithNamesAndHints()
        {
            Assert.That(Weapons.Arsenal.Length, Is.EqualTo(33));
            Assert.That(new HashSet<WeaponType>(Weapons.Arsenal).Count, Is.EqualTo(33), "no repeats");
            var names = new HashSet<string>();
            foreach (var t in Weapons.Arsenal)
            {
                Assert.That(Weapons.Name(t).Length, Is.GreaterThan(2), t.ToString());
                Assert.That(Weapons.Def(t).Hint.Length, Is.GreaterThan(8), t.ToString());
                Assert.That(names.Add(Weapons.Name(t)), Is.True, "every name is different");
            }
        }

        /// <summary>Uses a weapon the way the game does.</summary>
        static void Use(World w, Mole m, WeaponType t, float angle, float power, float targetX)
        {
            if (Weapons.Targeted(t)) w.Call(m, t, targetX);
            else w.Fire(m, t, angle, power, 4);
        }

        [Test]
        public void EveryWeaponFiresAndTheTurnEnds([ValueSource(typeof(Weapons), nameof(Weapons.Arsenal))] WeaponType type)
        {
            var w = Towers();
            var m = w.Moles[0];
            float enemyX = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f;
            Use(w, m, type, 0.35f, 0.85f, enemyX);
            Assert.That(w.Shots.Count + w.Bursts.Count, Is.GreaterThan(0), "it is heard");
            int settled = 0, t = 0;
            int marks = 0;
            for (; t < 60 * 45 && settled < 40; t++)
            {
                w.Step(null, 0, false, false);
                marks += w.Explosions.Count + w.Beams.Count + w.Arcs.Count + w.Digs.Count + w.Bounces.Count + w.Splashes.Count + w.AcidHits.Count + w.Splats.Count + w.NewBlocks.Count + w.Mines.Count + (type == WeaponType.Club ? 1 : 0) + (type == WeaponType.Flamethrower ? w.Projectiles.Count : 0);
                w.Explosions.Clear(); w.Beams.Clear(); w.Arcs.Clear(); w.Digs.Clear(); w.Bounces.Clear(); w.Splashes.Clear(); w.AcidHits.Clear(); w.Splats.Clear();
                if (t == 60 * 12) UnityEngine.Debug.Log($"[{type}] still busy at 12 s: {Busy(w)}");
                settled = w.IsSettled() ? settled + 1 : 0;
            }
            UnityEngine.Debug.Log($"[{type}] settled after {t / 60f:F1} s, {marks} marks");
            Assert.That(settled, Is.GreaterThanOrEqualTo(40), $"the turn ends: proj={w.Projectiles.Count} bursts={w.Bursts.Count} tugs={w.Tugs.Count} gas={w.GasClouds.Count} moving={w.BlocksMoving()}");
            Assert.That(marks, Is.GreaterThan(0), "something happens");
        }

        static string Busy(World w)
        {
            string s = $"proj={w.Projectiles.Count} isl={w.Islands.Count} bursts={w.Bursts.Count} tugs={w.Tugs.Count} gas={w.GasClouds.Count}";
            foreach (var m in w.Moles) if (!m.Drowned && (!m.Grounded || m.Knocked)) s += $" | mole{m.Id} {m.X:F0},{m.Y:F0} v {m.VX:F0},{m.VY:F0}";
            foreach (var b in w.Blocks) if (!b.Broken && b.Awake && b.Speed > 12f) s += $" | #{b.Id} {Materials.Name(b.Mat)} {b.X:F0},{b.Y:F0} v {b.VX:F0},{b.VY:F0} w {b.W:F2} r {b.Radius:F0}";
            return s;
        }

        /// <summary>A long flat field of dirt, 100 high, with the shooter at x = 200.</summary>
        static World Field(out Mole me, params float[] foes)
        {
            var t = new TerrainMask(1400, 500);
            for (int y = 0; y < 100; y++) for (int x = 0; x < 1400; x++) t.Set(x, y, Mat.Dirt);
            var w = new World(t, 0);
            me = w.AddMole(0, "a", 200, 100);
            foreach (float x in foes) w.AddMole(1, "b", x, 100);
            Go(w, 0.3f);
            return w;
        }

        static void Go(World w, float seconds) { for (int i = 0; i < seconds * 60; i++) w.Step(null, 0, false, false); }

        [Test]
        public void GunsHurtWhatTheyHit()
        {
            foreach (var (type, x) in new[]
            {
                (WeaponType.Rifle, 700f), (WeaponType.MachineGun, 500f), (WeaponType.Shotgun, 280f), (WeaponType.AntiTank, 900f),
                (WeaponType.Flamethrower, 330f), (WeaponType.Blaster, 900f), (WeaponType.Tesla, 600f), (WeaponType.Club, 235f),
            })
            {
                var w = Field(out var me, x);
                w.Fire(me, type, 0f, 1f, 0);
                Go(w, 3f);
                var foe = w.Moles[1];
                UnityEngine.Debug.Log($"[{type}] foe at {x}: hp {foe.Hp}, thrown to {foe.X:F0}; shooter hp {me.Hp}, at {me.X:F0}");
                Assert.That(foe.Hp, Is.InRange(20, 85), $"{type} hurts but does not kill at once");
                Assert.That(me.Hp, Is.EqualTo(100), $"{type} spares the shooter");
            }
        }

        [Test]
        public void ShotgunAndFlamesAreUselessFromAfar()
        {
            foreach (var type in new[] { WeaponType.Shotgun, WeaponType.Flamethrower, WeaponType.Club })
            {
                var w = Field(out var me, 760f);
                w.Fire(me, type, 0f, 1f, 0);
                Go(w, 3f);
                Assert.That(w.Moles[1].Hp, Is.EqualTo(100), type.ToString());
            }
        }

        [Test]
        public void ClubSendsTheEnemyFlying()
        {
            var w = Field(out var me, 232f);
            float x0 = w.Moles[1].X;
            w.Fire(me, WeaponType.Club, 0.4f, 1f, 0);
            Go(w, 4f);
            Assert.That(w.Moles[1].X - x0, Is.GreaterThan(150f));
        }

        [Test]
        public void HarpoonDragsTheEnemyCloser()
        {
            var w = Field(out var me, 700f);
            w.Fire(me, WeaponType.Harpoon, 0.06f, 1f, 0);
            Go(w, 4f);
            Assert.That(w.Moles[1].Hp, Is.LessThan(100), "it hits");
            Assert.That(w.Moles[1].X, Is.LessThan(560f), "and pulls");
        }

        [Test]
        public void HomingRocketFindsTheEnemy()
        {
            var w = Field(out var me, 1000f);
            w.Fire(me, WeaponType.Homing, 1.2f, 0.5f, 0);
            Go(w, 6f);
            Assert.That(w.Moles[1].Hp, Is.LessThan(70));
        }

        [Test]
        public void RatRunsToTheEnemyOverAStep()
        {
            var w = Field(out var me, 520f);
            for (int y = 100; y < 128; y++) for (int x = 360; x < 400; x++) w.Mask.Set(x, y, Mat.Dirt); // a wall in its way
            me.Facing = 1;
            w.Fire(me, WeaponType.Rat, 0, 0, 0);
            Go(w, 6f);
            Assert.That(w.Moles[1].Hp, Is.LessThan(70));
        }

        [Test]
        public void MineWaitsForSomeoneToWalkIn()
        {
            var w = Field(out var me, 330f);
            w.Fire(me, WeaponType.Mine, 0, 0, 0);
            for (int i = 0; i < 60 * 2; i++) w.Step(me, -1, false, false); // walks away in time
            Go(w, 3f);
            Assert.That(w.Mines.Count, Is.EqualTo(1), "quiet while nobody comes");
            var foe = w.Moles[1];
            for (int i = 0; i < 60 * 4 && w.Mines.Count > 0; i++) w.Step(foe, -1, false, false);
            Assert.That(w.Mines.Count, Is.EqualTo(0), "went off");
            Assert.That(foe.Hp, Is.LessThan(75));
            Assert.That(me.Hp, Is.EqualTo(100));
        }

        [Test]
        public void StickyBombStaysWhereItHits()
        {
            var w = Field(out var me);
            for (int y = 100; y < 400; y++) for (int x = 700; x < 760; x++) w.Mask.Set(x, y, Mat.Dirt);
            w.Fire(me, WeaponType.Sticky, 0.7f, 0.75f, 0);
            for (int i = 0; i < 60 * 4 && !(w.Projectiles.Count > 0 && w.Projectiles[0].Stuck); i++) w.Step(null, 0, false, false);
            var p = w.Projectiles[0];
            float x0 = p.X, y0 = p.Y;
            Assert.That(x0, Is.InRange(690f, 712f), "on the wall"); Assert.That(y0, Is.GreaterThan(130f), "above the ground");
            Go(w, 1.5f);
            Assert.That(Math.Abs(p.X - x0) + Math.Abs(p.Y - y0), Is.LessThan(1f), "holds");
            Go(w, 1f);
            Assert.That(w.Explosions.Count, Is.EqualTo(1));
        }

        [Test]
        public void GasPoisonsAndThenClears()
        {
            var w = Field(out var me, 620f);
            w.GasClouds.Add(new GasCloud { X = 620, Y = 120, R = 40, Life = 5.5f });
            Go(w, 3f);
            Assert.That(w.Moles[1].Hp, Is.InRange(60, 90));
            Assert.That(me.Hp, Is.EqualTo(100));
            Go(w, 4f);
            Assert.That(w.GasClouds.Count, Is.EqualTo(0));
        }

        [Test]
        public void VacuumPullsBeforeItBlows()
        {
            var w = Field(out var me, 700f);
            w.Vortices.Add(new Vortex { X = 560, Y = 130, Left = 0.8f });
            Go(w, 0.7f);
            Assert.That(w.Moles[1].X, Is.LessThan(660f), "dragged in");
            Assert.That(w.Explosions.Count, Is.EqualTo(0));
            Go(w, 0.3f);
            Assert.That(w.Explosions.Count, Is.EqualTo(1));
        }

        [Test]
        public void TeslaJumpsFromMoleToMole()
        {
            var w = Field(out var me, 500f, 640f, 780f);
            w.Fire(me, WeaponType.Tesla, 0, 1, 0);
            Assert.That(w.Moles[1].Hp, Is.LessThan(100)); Assert.That(w.Moles[2].Hp, Is.LessThan(100)); Assert.That(w.Moles[3].Hp, Is.LessThan(100));
            Assert.That(w.Moles[3].Hp, Is.GreaterThan(w.Moles[1].Hp), "weaker with every jump");
        }

        [Test]
        public void AcidEatsConcreteDripsDownAndSparesGlass()
        {
            var w = Towers();
            Assert.That(World.AcidRate(Mat.Steel), Is.GreaterThan(World.AcidRate(Mat.Wood) * 3));
            Assert.That(World.AcidRate(Mat.Glass), Is.LessThan(0.1f));
            var m = w.Moles[0];
            w.Fire(m, WeaponType.Acid, 1.2f, 0f, 0); // poured out at its own feet
            Go(w, 1.5f);
            var floor = w.Blocks.Find(b => !b.Broken && b.Acid > 0 && b.Layer == BlockLayer.Beam);
            Assert.That(floor, Is.Not.Null, "the floor is wet");
            float hp = floor.Hp;
            for (int i = 0; i < 40; i++) w.Step(m, i < 20 ? -1 : 1, false, false);
            Go(w, 12f);
            int wet = 0; foreach (var b in w.Blocks) if (b.Acid > 0) wet++;
            UnityEngine.Debug.Log($"[Acid] {Materials.Name(floor.Mat)} hp {hp:F0} -> {floor.Hp:F0}, {wet} blocks wet, {w.DropCount} drops, mole hp {m.Hp}");
            Assert.That(floor.Hp, Is.LessThan(hp - 40), "eaten little by little");
            Assert.That(wet, Is.GreaterThan(1), "it spreads to other blocks");
            Go(w, 90f);
            Assert.That(w.Blocks.FindAll(b => !b.Broken && b.Acid > 0.3f).Count, Is.EqualTo(0), "and wears off in the end");
        }

        [Test]
        public void SodaFoamStopsAcidAndFireTwicePerTeam()
        {
            var w = Towers();
            var m = w.Moles[0];
            Block floor = null;
            foreach (var b in w.Blocks) if (b.Layer == BlockLayer.Beam && b.Y < m.Y && Math.Abs(b.X - m.X) < b.Radius + 40 && (floor == null || b.Y > floor.Y)) floor = b;
            float down = m.Facing > 0 ? -0.35f : (float)Math.PI + 0.35f;
            floor.Acid = 1f;
            float hp = floor.Hp;
            w.Fire(m, WeaponType.Soda, down, 1f, 0);
            Go(w, 2f);
            Assert.That(floor.Acid, Is.EqualTo(0), "washed off"); Assert.That(floor.Foam, Is.GreaterThan(0));
            float left = floor.Hp;
            Assert.That(left, Is.LessThan(hp), "what is eaten stays eaten");
            for (int i = 0; i < 6; i++) w.Pour(Liquid.Acid, m.X + m.Facing * 30, m.Y + 14 + i * 5, 0, 0);
            Go(w, 1f);
            Assert.That(floor.Acid, Is.EqualTo(0), "the foam keeps new acid away");
            Assert.That(w.Left(0, WeaponType.Soda), Is.EqualTo(1));
            w.Fire(m, WeaponType.Soda, down, 1f, 0); Go(w, 2f);
            w.Shots.Clear();
            w.Fire(m, WeaponType.Soda, down, 1f, 0); Go(w, 1f);
            Assert.That(w.Shots.Count, Is.EqualTo(0), "the third time it is empty");
            Assert.That(w.Left(1, WeaponType.Soda), Is.EqualTo(2), "the other team has its own");
            foreach (var o in w.Moles) Assert.That(o.Hp, Is.EqualTo(100), "foam hurts nobody");
        }

        [Test]
        public void AcidBarrelsLandOnTheTower()
        {
            var w = Towers();
            float tx = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f;
            w.Call(w.Moles[0], WeaponType.AcidRain, tx);
            Go(w, 8f);
            int wet = 0; foreach (var b in w.Blocks) if (b.Acid > 0 || b.Eaten > 0) wet++;
            Assert.That(wet, Is.GreaterThan(2));
        }

        [Test]
        public void TeleportGoesWhereThereIsRoomOnly()
        {
            var w = Towers();
            var m = w.Moles[0];
            var foe = w.Moles[1];
            float x0 = m.X, y0 = m.Y;
            Assert.That(w.Teleport(m, foe.X, w.WaterLevel - 30), Is.False, "not into the water");
            Assert.That(w.Teleport(m, 880, 300), Is.False, "not into the ground");
            Block wall = w.Blocks.Find(b => b.Mat == Mat.RConcrete && b.Layer == BlockLayer.Front && b.Radius > 50);
            Assert.That(w.Teleport(m, wall.X, wall.Y), Is.False, "not into a wall");
            Assert.That(m.X == x0 && m.Y == y0 && w.Teleports.Count == 0, Is.True, "a refused jump changes nothing");
            Assert.That(w.Teleport(m, foe.X + 40, foe.Y + 20), Is.True, "into the enemy's room");
            Go(w, 1f);
            Assert.That(m.Alive && m.Grounded && m.Hp == 100, Is.True);
            Assert.That(Math.Abs(m.X - foe.X), Is.LessThan(60)); Assert.That(Math.Abs(m.Y - foe.Y), Is.LessThan(12));
            Assert.That(w.Teleports.Count, Is.EqualTo(1));
        }

        [Test]
        public void SlabGoesThroughTheRoof()
        {
            var w = Towers();
            float tx = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f;
            int before = w.Blocks.Count, broken = 0;
            w.Call(w.Moles[0], WeaponType.Slab, tx);
            Assert.That(w.Blocks.Count, Is.EqualTo(before + 1));
            Assert.That(w.NewBlocks.Count, Is.EqualTo(1), "the view is told");
            Go(w, 8f);
            foreach (var b in w.Blocks) if (b.Broken) broken++;
            Assert.That(broken, Is.GreaterThan(0), "something gave way");
        }

        [Test]
        public void AntiTankRifleBreaksAConcreteWallSooner()
        {
            float Left(WeaponType t)
            {
                var w = Towers();
                Block wall = null;
                foreach (var b in w.Blocks) if (b.Mat == Mat.RConcrete && b.Layer == BlockLayer.Front && !b.IsStairs && b.Radius > 50 && b.X > 1500 && (wall == null || b.X > wall.X)) wall = b;
                var m = w.Moles[1];
                float hp = wall.Hp;
                m.X = wall.X - 60; m.Y = wall.Y - 20;
                w.Fire(m, t, 0f, 1f, 0);
                return hp - wall.Hp;
            }
            float anti = Left(WeaponType.AntiTank), rifle = Left(WeaponType.Rifle);
            UnityEngine.Debug.Log($"[Wall] anti-tank {anti:F0}, rifle {rifle:F0}");
            Assert.That(anti, Is.GreaterThan(rifle * 4)); Assert.That(anti, Is.LessThan(400), "one round does not bring the wall down");
            Assert.That(anti, Is.GreaterThan(80));
        }
    }
}
