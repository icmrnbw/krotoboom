using System.Collections.Generic;
using Krotoboom.Core;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    public class CoreTests
    {
        static World NewTowersWorld(out List<SpawnPoint> spawns)
        {
            spawns = new List<SpawnPoint>();
            var mask = TwoTowersMap.Generate(12345, spawns, 3);
            var w = Phys.Attach(new World(mask, TwoTowersMap.WaterLevel));
            foreach (var s in spawns) w.AddMole(s.Team, "m", s.X, s.Y);
            return w;
        }

        static void Run(World w, float seconds)
        {
            for (int i = 0; i < seconds * 60; i++) w.Step(null, 0, false, false);
        }

        [Test]
        public void MolesSpawnAndSettleInsideTowers()
        {
            var w = NewTowersWorld(out _);
            Run(w, 4f);
            Assert.That(w.IsSettled(), Is.True, "world settles");
            foreach (var m in w.Moles)
            {
                Assert.That(m.Alive, Is.True, $"mole {m.Id} alive");
                Assert.That(m.Y, Is.GreaterThan(700), $"mole {m.Id} stays in the tower, y={m.Y}");
                Assert.That(m.Hp, Is.EqualTo(100), $"mole {m.Id} took no damage");
            }
        }

        [Test]
        public void CarveRemovesDirtButStoneResists()
        {
            var t = new TerrainMask(200, 200);
            for (int y = 0; y < 100; y++) for (int x = 0; x < 200; x++) t.Set(x, y, x < 100 ? Mat.Dirt : Mat.Stone);
            t.Carve(100, 99, 40);
            Assert.That(t.Solid(80, 99), Is.False, "dirt inside radius removed");
            Assert.That(t.Solid(125, 99), Is.True, "stone at 25 px (outside 0.55 r) stays");
            Assert.That(t.Solid(110, 99), Is.False, "stone close to centre removed");
            Assert.That((t.Get(58, 99) & Mat.Burnt) != 0, Is.True, "rim is burnt");
        }

        [Test]
        public void CuttingThePillarDetachesTheTopAsIsland()
        {
            var t = new TerrainMask(300, 400);
            for (int y = 0; y < 20; y++) for (int x = 0; x < 300; x++) t.Set(x, y, Mat.Dirt);   // ground
            for (int y = 20; y < 300; y++) for (int x = 140; x < 160; x++) t.Set(x, y, Mat.Brick); // pillar
            for (int y = 300; y < 330; y++) for (int x = 80; x < 220; x++) t.Set(x, y, Mat.Brick); // top
            t.Carve(150, 150, 20);
            var islands = t.DetachIslands(150, 150, 20);
            Assert.That(islands.Count, Is.EqualTo(1));
            Assert.That(islands[0].Count, Is.GreaterThan(140 * 30));
            Assert.That(t.Solid(150, 310), Is.False, "island lifted out of the mask");
            Assert.That(t.Solid(150, 100), Is.True, "lower part stays anchored");
        }

        [Test]
        public void FallingIslandLandsAndIsStamped()
        {
            var t = new TerrainMask(300, 400);
            for (int y = 0; y < 20; y++) for (int x = 0; x < 300; x++) t.Set(x, y, Mat.Dirt);
            for (int y = 20; y < 300; y++) for (int x = 120; x < 180; x++) t.Set(x, y, Mat.Brick);
            for (int y = 300; y < 330; y++) for (int x = 80; x < 220; x++) t.Set(x, y, Mat.Brick);
            var w = new World(t, 0);
            w.Explode(150, 150, 34, 0);
            Assert.That(w.Islands.Count, Is.EqualTo(1));
            Run(w, 4f);
            Assert.That(w.Islands.Count, Is.EqualTo(0), "island came to rest");
            Assert.That(w.LandedIslands.Count, Is.GreaterThanOrEqualTo(1));
            // The top half (pillar piece + slab) dropped onto the stump and was baked back.
            int slabRow = 0;
            for (int y = 200; y < 300; y++) { int n = 0; for (int x = 0; x < 300; x++) if (t.Solid(x, y)) n++; if (n > 100) slabRow = y; }
            Assert.That(slabRow, Is.GreaterThan(0), "slab baked back lower down");
            for (int x = 0; x < 300; x++) Assert.That(t.Solid(x, 315), Is.False, "old slab position is empty");
        }

        [Test]
        public void RocketExplodesOnWallAndHurtsNearbyMole()
        {
            var t = new TerrainMask(600, 300);
            for (int y = 0; y < 50; y++) for (int x = 0; x < 600; x++) t.Set(x, y, Mat.Dirt);
            for (int y = 50; y < 200; y++) for (int x = 400; x < 430; x++) t.Set(x, y, Mat.Brick);
            var w = new World(t, 0);
            var shooter = w.AddMole(0, "a", 100, 50);
            var target = w.AddMole(1, "b", 385, 50);
            Run(w, 0.5f);
            w.Fire(shooter, WeaponType.Rocket, 0.08f, 0.9f, 3);
            Run(w, 3f);
            string state = w.Projectiles.Count > 0 ? $"p=({w.Projectiles[0].X},{w.Projectiles[0].Y}) v=({w.Projectiles[0].VX},{w.Projectiles[0].VY}) shooter=({shooter.X},{shooter.Y})" : "";
            Assert.That(w.Projectiles.Count, Is.EqualTo(0), state);
            Assert.That(target.Hp, Is.LessThan(100), "target damaged");
            Assert.That(shooter.Hp, Is.EqualTo(100), "shooter safe");
        }

        [Test]
        public void GrenadeBouncesThenExplodesOnTimer()
        {
            var t = new TerrainMask(800, 300);
            for (int y = 0; y < 50; y++) for (int x = 0; x < 800; x++) t.Set(x, y, Mat.Dirt);
            var w = new World(t, 0);
            var shooter = w.AddMole(0, "a", 100, 50);
            Run(w, 0.3f);
            w.Fire(shooter, WeaponType.Grenade, 0.7f, 0.433f, 3);
            Run(w, 1.5f);
            Assert.That(w.Projectiles.Count, Is.EqualTo(1), "grenade still alive after 1.5 s");
            Run(w, 2f);
            Assert.That(w.Projectiles.Count, Is.EqualTo(0), "exploded by 3 s");
            Assert.That(w.Explosions.Count, Is.EqualTo(1));
        }

        [Test]
        public void WalkingClimbsStairsAndJumpWorks()
        {
            var t = new TerrainMask(400, 300);
            for (int y = 0; y < 50; y++) for (int x = 0; x < 400; x++) t.Set(x, y, Mat.Dirt);
            for (int s = 0; s < 10; s++) for (int y = 50; y < 50 + (s + 1) * 6; y++) for (int x = 200 + s * 8; x < 400; x++) t.Set(x, y, Mat.Dirt);
            var w = new World(t, 0);
            var m = w.AddMole(0, "a", 150, 50);
            Run(w, 0.2f);
            for (int i = 0; i < 60 * 3; i++) w.Step(m, 1, false, false);
            Assert.That(m.Y, Is.GreaterThan(90), $"climbed stairs, y={m.Y}");
            float y0 = m.Y; bool rose = false;
            w.Step(m, 0, true, false);
            for (int i = 0; i < 20; i++) { w.Step(m, 0, false, false); if (m.Y > y0 + 20) rose = true; }
            Assert.That(rose, Is.True, "jumped");
        }

        [Test]
        public void MoleKnockedIntoWaterDrowns()
        {
            var t = new TerrainMask(600, 400);
            for (int y = 0; y < 150; y++) for (int x = 0; x < 200; x++) t.Set(x, y, Mat.Dirt);
            var w = new World(t, 100);
            var m = w.AddMole(0, "a", 180, 150);
            Run(w, 0.2f);
            w.Explode(160, 160, 30, 50);
            Run(w, 4f);
            Assert.That(m.Drowned, Is.True);
            Assert.That(m.Alive, Is.False);
        }
    
        [Test]
        public void BlowingTheTowerBaseMakesItFall()
        {
            var w = NewTowersWorld(out var spawns);
            Run(w, 2f);
            float towerX = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f;
            float baseY = float.MaxValue;
            foreach (var m in w.Moles) if (m.Team == 1) baseY = System.Math.Min(baseY, m.Y);
            var y0 = new Dictionary<Block, float>();
            foreach (var b in w.Blocks) y0[b] = b.Y;
            for (int i = -3; i <= 3; i++) w.Explode(towerX + i * 70, baseY + 40, 75, 50, 1f, 14f);
            Run(w, 8f);
            int fell = 0;
            foreach (var kv in y0) if (kv.Key.Broken || kv.Key.Y < kv.Value - 40) fell++;
            Assert.That(fell, Is.GreaterThan(y0.Count / 4), $"{fell} of {y0.Count} blocks fell or broke");
        }
    }
}
