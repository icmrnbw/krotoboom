using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    public struct SpawnPoint
    {
        public int Team; public float X, Y;
    }

    /// <summary>
    /// Builds the «Две башни» map: two mirrored towers on hills, a flooded valley with islands.
    /// Walls are brick, the frame (pillars, slabs, roof) is stone.
    /// </summary>
    public static class TwoTowersMap
    {
        public const int Width = 2900; // towers ~1350 px apart: a full-power rocket reaches the enemy
        public const int Height = 2560;
        public const int WaterLevel = 220;

        public const int TowerWidth = 440;
        public const int FloorCount = 6;
        public const int FloorHeight = 150;
        public const int Wall = 26;
        public const int Slab = 22;

        public static TerrainMask Generate(int seed, List<SpawnPoint> spawns, int molesPerTeam)
        {
            var m = new TerrainMask(Width, Height);
            var rnd = new Random(seed);
            float ox = (float)rnd.NextDouble() * 1000f;

            // --- Ground silhouette (left half, then mirrored) ---
            int half = Width / 2;
            var ground = new int[Width];
            for (int x = 0; x < half; x++)
            {
                // Hill plateau under the tower (ends ~60 px past it), falling into the valley.
                float hill = 720f * Smooth(1f - Clamp01((x - 830f) / 330f));
                float valley = 90f;
                // A small island in the middle of the valley.
                float island = 230f * Bump(x / (float)half, 1.0f, 0.10f);
                float noise = (Perlin(ox + x * 0.004f) - 0.5f) * 90f + (Perlin(ox * 2 + x * 0.02f) - 0.5f) * 16f;
                float h = Math.Max(valley + island, hill + 60f) + noise;
                h *= 0.25f + 0.75f * Smooth(Clamp01((x - 20f) / 260f)); // outer edge slopes into the sea
                ground[x] = (int)Math.Max(40, h);
            }
            for (int x = half; x < Width; x++) ground[x] = ground[Width - 1 - x];

            for (int x = 0; x < Width; x++)
                for (int y = 0; y < ground[x]; y++)
                    m.Data[y * Width + x] = Mat.Dirt;

            // Pebbles of stone in the dirt for variety.
            for (int i = 0; i < 35; i++)
            {
                int cx = rnd.Next(0, half), cy = rnd.Next(30, Math.Max(31, ground[cx] - 30));
                int r = rnd.Next(10, 28);
                FillCircleIfSolid(m, cx, cy, r, Mat.Stone);
                FillCircleIfSolid(m, Width - 1 - cx, cy, r, Mat.Stone);
            }

            // --- Towers ---
            int leftX = 330;
            int rightX = Width - 330 - TowerWidth;
            int baseY = Math.Max(Max(ground, leftX, leftX + TowerWidth), Max(ground, rightX, rightX + TowerWidth));
            BuildTower(m, leftX, baseY, facingRight: true, ground);
            BuildTower(m, rightX, baseY, facingRight: false, ground);

            // --- Spawns: one mole per floor, alternating ---
            spawns.Clear();
            int[] floorsOrder = { 1, 4, 0, 2, 5, 3 };
            for (int i = 0; i < molesPerTeam; i++)
            {
                int f = floorsOrder[i % floorsOrder.Length];
                float floorY = baseY + Slab + f * FloorHeight;
                // Stand in the open half of the floor, away from the staircase.
                float offset = Wall + 50 + (i % 2) * 40; // between the wall and the stairwell from below
                spawns.Add(new SpawnPoint { Team = 0, X = SpawnX(leftX, f, true, offset), Y = floorY + 2 });
                spawns.Add(new SpawnPoint { Team = 1, X = SpawnX(rightX, f, false, offset), Y = floorY + 2 });
            }
            return m;
        }

        static bool StairsOnRight(int floor, bool facingRight) => (floor % 2 == 0) == facingRight;

        static float SpawnX(int x0, int floor, bool facingRight, float offset)
            => StairsOnRight(floor, facingRight) ? x0 + offset : x0 + TowerWidth - offset;

        static void BuildTower(TerrainMask m, int x0, int baseY, bool facingRight, int[] ground)
        {
            int x1 = x0 + TowerWidth;
            int top = baseY + FloorCount * FloorHeight + Slab;

            // Foundation: fill from the ground up to the base with stone so the tower stands on it.
            for (int x = x0 - 20; x < x1 + 20; x++)
                for (int y = Math.Max(0, ground[Math.Max(0, Math.Min(m.Width - 1, x))] - 40); y < baseY + Slab; y++)
                    m.Set(x, y, Mat.Stone);

            // Outer walls (brick) and stone corner pillars.
            Fill(m, x0, baseY, x0 + Wall, top, Mat.Brick);
            Fill(m, x1 - Wall, baseY, x1, top, Mat.Brick);
            Fill(m, x0, baseY, x0 + 12, top, Mat.Stone);
            Fill(m, x1 - 12, baseY, x1, top, Mat.Stone);

            var holes = new System.Collections.Generic.List<(int, int, int, int)>();
            var ramps = new System.Collections.Generic.List<Action>();
            for (int f = 0; f <= FloorCount; f++)
            {
                int y = baseY + f * FloorHeight;
                // Floor slab: brick with a stone beam on top edge.
                Fill(m, x0, y, x1, y + Slab, Mat.Brick);
                Fill(m, x0, y + Slab - 6, x1, y + Slab, Mat.Stone);
                if (f == FloorCount) break;

                int floorTop = y + Slab;
                // A window on every floor, on the side facing the enemy, low enough to shoot from.
                // (The back wall fills it and keeps the wall pieces attached to each other.)
                int winY0 = floorTop + 8, winY1 = floorTop + 86;
                if (facingRight) Fill(m, x1 - Wall, winY0, x1, winY1, Mat.Air);
                else Fill(m, x0, winY0, x0 + Wall, winY1, Mat.Air);

                // Stairs to the next floor: a wooden flight that starts by the wall on its side and
                // climbs towards the middle; the hole in the ceiling is over its upper part, so a mole
                // walks off the top step straight onto the next floor.
                if (f < FloorCount)
                {
                    bool right = StairsOnRight(f, facingRight);
                    int wallIn = right ? x1 - Wall : x0 + Wall;   // inner face of the wall on the stairs side
                    int dir = right ? -1 : 1;                      // towards the middle of the tower
                    int stepsCount = FloorHeight / 6;              // 6 px up per step...
                    const int d0 = 10, stepW = 8;                  // ...8 px across, starting 10 px from the wall
                    int topD = d0 + stepsCount * stepW;            // where the next floor begins
                    const int holeW = 90;
                    int nextY = y + FloorHeight;
                    int ha = wallIn + dir * (topD - holeW), hb = wallIn + dir * topD;
                    holes.Add((Math.Min(ha, hb), nextY, Math.Max(ha, hb), nextY + Slab)); // cut after all slabs are laid
                    int floorTopC = floorTop;
                    ramps.Add(() =>
                    {
                        for (int s = 0; s < stepsCount; s++)
                        {
                            int sy = floorTopC + s * 6;
                            // Tread plus a thin stringer. The flight starts a hop above the floor, so moles
                            // can walk beneath it (to the window) and jump on to climb.
                            if (sy - 8 < floorTopC + 12) continue;
                            int ea = wallIn + dir * (d0 + s * stepW), eb = wallIn + dir * (d0 + (s + 1) * stepW);
                            Fill(m, Math.Min(ea, eb), sy - 8, Math.Max(ea, eb), sy + 6, Mat.Wood);
                        }
                    });
                }
            }

            foreach (var (hx0, hy0, hx1, hy1) in holes) Fill(m, hx0, hy0, hx1, hy1, Mat.Air);
            foreach (var ramp in ramps) ramp();

            // Decorative back wall inside the tower.
            for (int y = baseY; y < top; y++)
                for (int x = x0; x < x1; x++)
                {
                    int i = y * m.Width + x;
                    if (m.Data[i] == Mat.Air) m.Data[i] = Mat.BackWall;
                }

            // Roof with crenellations (stone).
            for (int i = 0; i < 6; i++)
            {
                int cx0 = x0 + i * (TowerWidth / 6) + 8;
                Fill(m, cx0, top, cx0 + TowerWidth / 12, top + 34, Mat.Stone);
            }
        }

        static void Fill(TerrainMask m, int x0, int y0, int x1, int y1, byte mat)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(m.Height, y1); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(m.Width, x1); x++)
                    m.Data[y * m.Width + x] = mat;
        }

        static void FillCircleIfSolid(TerrainMask m, int cx, int cy, int r, byte mat)
        {
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r && m.Solid(x, y))
                        m.Set(x, y, mat);
        }

        static int Max(int[] a, int from, int to)
        {
            int v = 0;
            for (int i = Math.Max(0, from); i < Math.Min(a.Length, to); i++) v = Math.Max(v, a[i]);
            return v;
        }

        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static float Smooth(float t) => t * t * (3 - 2 * t);
        static float Bump(float t, float c, float w) { float d = (t - c) / w; return (float)Math.Exp(-d * d); }

        // Small deterministic 1D value noise (no engine dependency).
        static float Perlin(float x)
        {
            int i = (int)Math.Floor(x); float f = x - i;
            float a = Hash(i), b = Hash(i + 1);
            float u = f * f * (3 - 2 * f);
            return a + (b - a) * u;
        }
        static float Hash(int n)
        {
            unchecked
            {
                uint h = (uint)n * 374761393u + 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }
    }
}
