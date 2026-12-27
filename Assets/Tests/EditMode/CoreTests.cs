using System;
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

        /// <summary>One after another, and nobody twice in a row because a friend has fallen.</summary>
        [Test]
        public void MolesOfATeamGoInTurn()
        {
            var w = NewTowersWorld(out _); var red = w.Moles.FindAll(m => m.Team == 0); var blue = w.Moles.FindAll(m => m.Team == 1);
            Assert.That(w.NextMole(0), Is.SameAs(red[0])); Assert.That(w.NextMole(1), Is.SameAs(blue[0]));
            Assert.That(w.NextMole(0), Is.SameAs(red[1]));
            red[0].Alive = false;                                   // whoever went first is gone: the third one is next, not the second again
            Assert.That(w.NextMole(0), Is.SameAs(red[2])); Assert.That(w.NextMole(0), Is.SameAs(red[1])); Assert.That(w.NextMole(0), Is.SameAs(red[2]));
            red[1].Alive = false; Assert.That(w.NextMole(0), Is.SameAs(red[2]), "the last one goes every time");
            red[2].Alive = false; Assert.That(w.NextMole(0), Is.Null);
            Assert.That(w.NextMole(1), Is.SameAs(blue[1]));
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

        /// <summary>The fast search for loose ground finds just what a plain flood fill finds: small bits and lumps of thousands of pixels.</summary>
        [Test]
        public void LooseGroundIsFoundLikeWithAPlainFloodFill()
        {
            int lumps = 0, big = 0;
            for (int seed = 0; seed < 60; seed++)
            {
                var r = new System.Random(seed);
                int W = 300 + r.Next(200), H = 200 + r.Next(150), n = 0;
                var t = new TerrainMask(W, H);
                for (int y = 0; y < 14; y++) for (int x = 0; x < W; x++) if (seed % 3 != 0 || x % 40 > 3) t.Set(x, y, Mat.Dirt);
                for (int k = 0; k < 26; k++) // blobs and beams in the air, some of them touching
                {
                    int cx = r.Next(W), cy = 10 + r.Next(H - 10), a = 6 + r.Next(60), b = 4 + r.Next(22);
                    bool round = r.Next(2) == 0;
                    for (int y = cy - b; y <= cy + b; y++) for (int x = cx - a; x <= cx + a; x++)
                        if (!round || (x - cx) * (x - cx) * b * b + (y - cy) * (y - cy) * a * a <= a * a * b * b) t.Set(x, y, r.Next(5) == 0 ? Mat.Stone : Mat.Dirt);
                }
                int ex = r.Next(W), ey = 20 + r.Next(H - 40), er = 14 + r.Next(40);
                t.Carve(ex, ey, er);
                var before = (byte[])t.Data.Clone();

                // Plain: what hangs together with the bottom row, and what hangs together with each spot on the ring.
                var firm = new bool[W * H]; var todo = new Queue<int>();
                void Flood(int from, bool[] seen) { if (seen[from] || (before[from] & Mat.TypeMask) == 0) return; seen[from] = true; todo.Enqueue(from); while (todo.Count > 0) { int i = todo.Dequeue(), x = i % W, y = i / W; void Go(int q) { if (!seen[q] && (before[q] & Mat.TypeMask) != 0) { seen[q] = true; todo.Enqueue(q); } } if (x > 0) Go(i - 1); if (x < W - 1) Go(i + 1); if (y > 0) Go(i - W); if (y < H - 1) Go(i + W); } }
                for (int x = 0; x < W; x++) Flood(x, firm);
                var loose = new bool[W * H]; int steps = Math.Max(16, (int)(2 * Math.PI * (er + 2) / 2));
                for (int q = 0; q < steps; q++) for (int ring = 0; ring < 6; ring++)
                {
                    double a = 2 * Math.PI * q / steps; int x = ex + (int)Math.Round(Math.Cos(a) * (er + 2 + ring)), y = ey + (int)Math.Round(Math.Sin(a) * (er + 2 + ring));
                    if (t.Solid(x, y) && !firm[y * W + x]) Flood(y * W + x, loose);
                }

                var found = new bool[W * H];
                foreach (var isl in t.DetachIslands(ex, ey, er))
                {
                    int count = 0; lumps++;
                    for (int y = 0; y < isl.Height; y++) for (int x = 0; x < isl.Width; x++)
                    {
                        byte v = isl.Pixels[y * isl.Width + x]; if (v == 0) continue;
                        int i = (isl.OriginY + y) * W + isl.OriginX + x; count++;
                        Assert.That(found[i], Is.False); found[i] = true; Assert.That(v, Is.EqualTo(before[i])); Assert.That(t.Data[i], Is.EqualTo(Mat.Air));
                    }
                    Assert.That(count, Is.EqualTo(isl.Count)); if (count > 4000) big++;
                }
                for (int i = 0; i < W * H; i++) { if (found[i] != loose[i]) n++; if (!loose[i]) Assert.That(t.Data[i], Is.EqualTo(before[i])); }
                Assert.That(n, Is.EqualTo(0), "map " + seed);
            }
            Console.WriteLine($"{lumps} lumps, {big} of them large");
            Assert.That(big, Is.GreaterThan(3)); Assert.That(lumps - big, Is.GreaterThan(10));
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

        /// <summary>A mole that has walked up against a box and jumps gets on to it or over it. A wall is still a wall.</summary>
        [Test]
        public void AHopGetsOverWhatIsRightInFrontOfIt([Values(-1, 1)] int dir)
        {
            foreach (var (tall, over) in new[] { (8, true), (10, true), (24, true), (32, true), (46, false), (90, false) })
            {
                var t = new TerrainMask(600, 300);
                for (int y = 0; y < 50; y++) for (int x = 0; x < 600; x++) t.Set(x, y, Mat.Dirt);
                for (int y = 50; y < 50 + tall; y++) for (int x = 296; x < 304; x++) t.Set(x, y, Mat.Stone);
                var w = new World(t, 0); var m = w.AddMole(0, "m", 300 - dir * 60, 50);
                for (int i = 0; i < 90; i++) w.Step(m, dir, false, false);
                float before = m.X; Assert.That((300 - before) * dir, Is.InRange(8, 16), $"{tall}: walked up against it");
                w.Step(m, 0, true, false); for (int i = 0; i < 90; i++) w.Step(m, 0, false, false);
                Assert.That(m.Grounded, Is.True); Assert.That((m.X - 300) * dir > 0, Is.EqualTo(over), $"{tall} px: from {before} to {m.X}");
                if (!over) Assert.That(m.X, Is.EqualTo(before).Within(1.5f));
            }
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
