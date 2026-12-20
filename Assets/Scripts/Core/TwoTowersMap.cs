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
                float offset = Wall + 119 + (i % 2) * 35; // past the stairwell hole from below, short of this floor's ramp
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
                // Windows: wide on the side facing the enemy, narrow on the back.
                // Windows only on the side facing the enemy; the back wall is the tower's backbone.
                int winY0 = floorTop + 34, winY1 = floorTop + 100;
                // Only on floors whose stairs climb on the window side: there the stair strip bridges
                // the opening. Elsewhere the wall piece is what holds the floor above to the tower.
                if (StairsOnRight(f, facingRight) == facingRight)
                {
                    if (facingRight) Fill(m, x1 - Wall, winY0, x1, winY1, Mat.Air);
                    else Fill(m, x0, winY0, x0 + Wall, winY1, Mat.Air);
                }

                // Stairs to the next floor: a hole in the ceiling slab and a stepped ramp under it.
                if (f < FloorCount)
                {
                    bool holeOnRight = StairsOnRight(f, facingRight);
                    int holeW = 90;
                    // Keep a strip of slab against the wall: a hole touching the wall would cut
                    // the floors above off the tower's backbone.
                    const int keep = 16;
                    int hx0 = holeOnRight ? x1 - Wall - keep - holeW : x0 + Wall + keep;
                    int kx0 = holeOnRight ? x1 - Wall - keep : x0 + Wall;
                    int floorTopK = floorTop, nextYK = y + FloorHeight;
                    ramps.Add(() => Fill(m, kx0, floorTopK, kx0 + keep, nextYK, Mat.Brick)); // no pocket behind the ramp
                    int nextY = y + FloorHeight;
                    holes.Add((hx0, nextY, hx0 + holeW, nextY + Slab)); // cut after all slabs are laid
                    // Steps: 6 px up every 8 px across, rising towards the hole.
                    int rise = FloorHeight; // from floorTop up to next floorTop
                    int stepsCount = rise / 6;
                    int run = stepsCount * 8;
                    int startX = holeOnRight ? hx0 + holeW - run : hx0 + run;
                    int floorTopC = floorTop;
                    ramps.Add(() => {
                    int floorTop = floorTopC; // ramps go in after the holes, or the holes would eat the top steps
                    for (int s = 0; s < stepsCount; s++)
                    {
                        int sy = floorTop + s * 6;
                        int sx = holeOnRight ? startX + s * 8 : startX - s * 8;
                        int a = holeOnRight ? sx : sx - 8;
                        int b = a + 8 + 0;
                        Fill(m, Math.Max(x0 + Wall, a), sy, Math.Min(x1 - Wall, b), sy + 6, Mat.Brick);
                        Fill(m, Math.Max(x0 + Wall, a), floorTop, Math.Min(x1 - Wall, b), sy, Mat.Brick); // solid: nothing can hide under it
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
