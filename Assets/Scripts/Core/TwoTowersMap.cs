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

        // A real mid-rise: reinforced concrete at the bottom, concrete in the middle, brick on top;
        // floors are long beams; a thatched roof.
        static readonly byte[] WallMat = { Mat.RConcrete, Mat.RConcrete, Mat.Concrete, Mat.Concrete, Mat.Brick, Mat.Brick };
        static readonly byte[] SlabMat = { Mat.RConcrete, Mat.RConcrete, Mat.RConcrete, Mat.Steel, Mat.Concrete, Mat.Concrete, Mat.Wood };
        const int Post = 16;

        /// <summary>
        /// A tower built like a physics puzzle: every piece is a free rigid body that stands only
        /// because it rests on something. Each floor: beams lying on the outer wall and on frame posts
        /// (posts stand in depth, so moles and shots pass them), a low sill facing the enemy, a wooden
        /// flight of stairs bolted to the floor above, and a straw roof on top.
        /// </summary>
        static void BuildTower(TerrainMask m, int x0, int baseY, bool facingRight, int[] ground)
        {
            int x1 = x0 + TowerWidth;
            int top = baseY + FloorCount * FloorHeight + Slab;

            // Foundation: stone ground from the hill up to the base so the tower stands on it.
            for (int x = x0 - 20; x < x1 + 20; x++)
                for (int y = Math.Max(0, ground[Math.Max(0, Math.Min(m.Width - 1, x))] - 40); y < baseY; y++)
                    m.Set(x, y, Mat.Stone);

            var specs = m.BlockSpecs;
            int stairsSpec = -1; float jx = 0, jy = 0;
            int holeA = -1, holeB = -1;         // stairwell in this slab (from the floor below)
            for (int f = 0; f <= FloorCount; f++)
            {
                int y = baseY + f * FloorHeight;
                byte sm = SlabMat[Math.Min(f, SlabMat.Length - 1)];
                if (holeA < 0)
                {
                    int mid = (x0 + x1) / 2;
                    specs.Add(Slab0(sm, x0, y, mid)); specs.Add(Slab0(sm, mid, y, x1));
                }
                else
                {
                    specs.Add(Slab0(sm, x0, y, holeA));
                    int upper = specs.Count;
                    specs.Add(Slab0(sm, holeB, y, x1));
                    if (stairsSpec >= 0)
                    {   // the stairs from below are bolted to whichever beam their top end touches
                        var st = specs[stairsSpec];
                        st.JointTo = Math.Abs(jx - holeA) < Math.Abs(jx - holeB) ? upper - 1 : upper;
                        st.JointX = jx; st.JointY = jy;
                    }
                }
                if (f == FloorCount) break;

                int floorTop = y + Slab, ceil = y + FloorHeight;
                byte wm = WallMat[f];
                // Outer wall: a solid column.
                int ox0 = facingRight ? x0 : x1 - Wall;
                specs.Add(BlockSpec.Box(wm, ox0, floorTop, ox0 + Wall, ceil));
                // Facing the enemy: a frame post in depth carries the floor above, a low sill in front.
                int ex0 = facingRight ? x1 - Wall : x0;
                specs.Add(BlockSpec.Box(wm, ex0, floorTop, ex0 + Wall, ceil, background: true));
                specs.Add(BlockSpec.Box(wm, ex0, floorTop, ex0 + Wall, floorTop + 10));

                // Stairs to the next floor: a wooden flight from the wall on its side up towards the
                // middle; the hole in the ceiling is over its upper part.
                bool right = StairsOnRight(f, facingRight);
                int wallIn = right ? x1 - Wall : x0 + Wall;   // inner face of the wall on the stairs side
                int dir = right ? -1 : 1;                      // towards the middle of the tower
                const int d0 = 10, topD = 210, holeW = 90;
                int nextTop = ceil + Slab;
                float ax = wallIn + dir * d0, bx = wallIn + dir * topD;
                // A ramp whose low end is a hop above the floor, so moles walk beneath it; its underside
                // rises gently, so a hop from the wall always lands on it.
                var pts = new[] { (ax, floorTop + 14f), (bx, nextTop - 40f), (bx, (float)nextTop), (ax, floorTop + 26f) };
                stairsSpec = specs.Count;
                specs.Add(BlockSpec.Poly(Mat.Stairs, pts));
                jx = bx - dir * 4; jy = nextTop - 6;

                int ha = wallIn + dir * (topD - holeW), hb = wallIn + dir * topD;
                holeA = Math.Min(ha, hb); holeB = Math.Max(ha, hb);
                // Frame posts under the beams' inner ends (where the slab below is solid).
                int p1 = wallIn + dir * (topD - holeW - Post), p2 = wallIn + dir * 270;
                foreach (int p in new[] { p1, p2 })
                {
                    int px0 = dir > 0 ? p : p - Post;
                    specs.Add(BlockSpec.Box(wm, px0, floorTop, px0 + Post, ceil, background: true));
                }
            }

            // Straw roof: two halves of a gable.
            int midX = (x0 + x1) / 2;
            const int over = 14, roofH = 96;
            specs.Add(BlockSpec.Poly(Mat.Straw, (x0 - over, top), (midX, top), (midX, top + roofH)));
            specs.Add(BlockSpec.Poly(Mat.Straw, (midX, top), (x1 + over, top), (midX, top + roofH)));
        }

        static BlockSpec Slab0(byte mat, int xa, int y, int xb)
        {
            var s = BlockSpec.Box(mat, xa, y, xb, y + Slab);
            s.Layer = BlockLayer.Beam;
            return s;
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
