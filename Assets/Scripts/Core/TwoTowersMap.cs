using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    public struct SpawnPoint
    {
        public int Team; public float X, Y;
    }

    /// <summary>
    /// Builds the «Две башни» map: two mirrored towers of building blocks on hills, a flooded
    /// valley with an island.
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
            var m = new TerrainMask(Width, Height, owners: true);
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

        // Like a real mid-rise: reinforced concrete frame at the bottom, concrete and steel in the
        // middle, load-bearing brick on top; floors are monolithic slabs; a thatched roof.
        static readonly byte[] WallMat = { Mat.RConcrete, Mat.RConcrete, Mat.Concrete, Mat.Concrete, Mat.Brick, Mat.Brick };
        static readonly byte[] SlabMat = { Mat.RConcrete, Mat.RConcrete, Mat.RConcrete, Mat.Steel, Mat.Concrete, Mat.Concrete, Mat.Concrete };

        /// <summary>
        /// A tower as an open frame of building blocks (no back wall: the sky shows through).
        /// Each floor: a slab made of beams, an outer wall of two blocks, a wall facing the enemy
        /// with a window (sill, glass, lintel) and a wooden flight of stairs. A straw roof on top.
        /// </summary>
        static void BuildTower(TerrainMask m, int x0, int baseY, bool facingRight, int[] ground)
        {
            int x1 = x0 + TowerWidth;
            int top = baseY + FloorCount * FloorHeight + Slab;

            // Foundation: stone ground from the hill up to the base so the tower stands on it.
            for (int x = x0 - 20; x < x1 + 20; x++)
                for (int y = Math.Max(0, ground[Math.Max(0, Math.Min(m.Width - 1, x))] - 40); y < baseY; y++)
                    m.Set(x, y, Mat.Stone);

            int prevHoleA = -1, prevHoleB = -1;
            for (int f = 0; f <= FloorCount; f++)
            {
                int y = baseY + f * FloorHeight;
                // Slab: beams up to ~120 px long, leaving the stairwell hole from the floor below.
                byte sm = SlabMat[Math.Min(f, SlabMat.Length - 1)];
                if (prevHoleA < 0) Beams(m, x0, x1, y, sm);
                else { Beams(m, x0, prevHoleA, y, sm); Beams(m, prevHoleB, x1, y, sm); }
                prevHoleA = prevHoleB = -1;
                if (f == FloorCount) break;

                int floorTop = y + Slab, ceil = y + FloorHeight;
                byte wm = WallMat[f];
                // Outer wall: a column the height of the floor.
                int ox0 = facingRight ? x0 : x1 - Wall, ox1 = ox0 + Wall;
                Block(m, ox0, floorTop, ox1, ceil, wm);
                // Wall facing the enemy: low sill, open window, glass, lintel. The window frame runs
                // around the opening in depth, so the sill carries what is above it.
                int ex0 = facingRight ? x1 - Wall : x0, ex1 = ex0 + Wall;
                int sill = Block(m, ex0, floorTop, ex1, floorTop + 10, wm);
                int glass = Block(m, ex0, floorTop + 86, ex1, floorTop + 108, Mat.Glass);
                int lintel = Block(m, ex0, floorTop + 108, ex1, ceil, wm);
                m.Links.Add((sill, glass)); m.Links.Add((sill, lintel));

                // Stairs to the next floor: a wooden flight that starts by the wall on its side and
                // climbs towards the middle; the hole in the ceiling is over its upper part, so a mole
                // walks off the top step straight onto the next floor.
                bool right = StairsOnRight(f, facingRight);
                int wallIn = right ? x1 - Wall : x0 + Wall;   // inner face of the wall on the stairs side
                int dir = right ? -1 : 1;                      // towards the middle of the tower
                int stepsCount = FloorHeight / 6;              // 6 px up per step...
                const int d0 = 10, stepW = 8;                  // ...8 px across, starting 10 px from the wall
                int topD = d0 + stepsCount * stepW;            // where the next floor begins
                const int holeW = 90;
                int ha = wallIn + dir * (topD - holeW), hb = wallIn + dir * topD;
                prevHoleA = Math.Min(ha, hb); prevHoleB = Math.Max(ha, hb);
                int id = NewBlock(m, Mat.Stairs);
                for (int s = 0; s < stepsCount; s++)
                {
                    int sy = floorTop + s * 6;
                    // The flight starts a hop above the floor, so moles walk beneath it (to the
                    // window) and jump on to climb.
                    if (sy - 8 < floorTop + 12) continue;
                    int ea = wallIn + dir * (d0 + s * stepW), eb = wallIn + dir * (d0 + (s + 1) * stepW);
                    Paint(m, Math.Min(ea, eb), sy - 8, Math.Max(ea, eb), sy + 6, Mat.Stairs, id);
                }
            }

            // Straw roof: two halves of a gable.
            int mid = (x0 + x1) / 2;
            int left = NewBlock(m, Mat.Straw), rightHalf = NewBlock(m, Mat.Straw);
            const int over = 14, roofH = 96;
            for (int x = x0 - over; x < x1 + over; x++)
            {
                float t = x < mid ? (x - (x0 - over)) / (float)(mid - (x0 - over)) : ((x1 + over) - x) / (float)((x1 + over) - mid);
                int h = 6 + (int)(roofH * t);
                for (int y = top; y < top + h; y++) Paint(m, x, y, x + 1, y + 1, Mat.Straw, x < mid ? left : rightHalf);
            }
        }

        /// <summary>A row of beams between xa and xb, split into roughly equal pieces up to 120 px.</summary>
        static void Beams(TerrainMask m, int xa, int xb, int y, byte mat)
        {
            int len = xb - xa;
            if (len <= 0) return;
            int pieces = Math.Max(1, (len + 119) / 120);
            for (int i = 0; i < pieces; i++)
                Block(m, xa + len * i / pieces, y, xa + len * (i + 1) / pieces, y + Slab, mat);
        }

        static int NewBlock(TerrainMask m, byte mat)
        {
            m.BlockMats.Add(mat);
            return m.BlockMats.Count - 1;
        }

        static int Block(TerrainMask m, int x0, int y0, int x1, int y1, byte mat)
        {
            int id = NewBlock(m, mat);
            Paint(m, x0, y0, x1, y1, mat, id);
            return id;
        }

        static void Paint(TerrainMask m, int x0, int y0, int x1, int y1, byte mat, int id)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(m.Height, y1); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(m.Width, x1); x++)
                {
                    m.Data[y * m.Width + x] = mat;
                    m.Owner[y * m.Width + x] = (ushort)id;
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
