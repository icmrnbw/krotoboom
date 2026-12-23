using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// A box of building bricks for places to fight in: land with hills, level spots and caves, houses with
    /// floors and stairs, towers, ships, bridges, kegs. Heights are in pixels from the bottom of the map.
    /// </summary>
    public sealed class MapKit
    {
        public const int Storey = 150, Slab = 22, Wall = 26, Post = 16;

        public readonly GameMap Map = new GameMap();
        public readonly TerrainMask M;
        public readonly Random R;
        public readonly int W, H, Water;
        readonly float[] _top;
        readonly float _ox;

        public MapKit(int seed, int w, int h, int water)
        {
            W = w; H = h; Water = water;
            M = Map.Mask = new TerrainMask(w, h);
            Map.Water = water; Map.City = false;
            R = new Random(seed * 7919 + w);
            _top = new float[w]; _ox = (float)R.NextDouble() * 1000f;
        }

        public float Rnd(float a, float b) => a + (float)R.NextDouble() * (b - a);
        public bool Flip() => R.Next(2) == 0;

        // ---------------- land ----------------

        /// <summary>Gives the ground its shape: the height at every x, with slow waves and fine grit on top.</summary>
        public MapKit Land(Func<float, float> height, float waves = 60f, float grit = 12f)
        {
            for (int x = 0; x < W; x++)
                _top[x] = height(x) + (Noise(_ox + x * 0.004f) - 0.5f) * waves + (Noise(_ox * 2f + x * 0.022f) - 0.5f) * grit;
            return this;
        }

        /// <summary>Makes a level place between two x's, running out softly on both sides. Without a height it takes the average.</summary>
        public int Flat(float x0, float x1, float y = -1, float soft = 60f)
        {
            int a = Math.Max(0, (int)x0), b = Math.Min(W - 1, (int)x1);
            if (y < 0) { double s = 0; for (int x = a; x <= b; x++) s += _top[x]; y = (float)(s / Math.Max(1, b - a + 1)); }
            int level = (int)Math.Round(y);
            for (int x = Math.Max(0, (int)(x0 - soft)); x <= Math.Min(W - 1, (int)(x1 + soft)); x++)
            {
                float d = x < x0 ? (x0 - x) / soft : x > x1 ? (x - x1) / soft : 0;
                _top[x] = level + (_top[x] - level) * Smooth(d);
            }
            return level;
        }

        /// <summary>Height of the ground at x as shaped so far.</summary>
        public float Top(float x) => _top[Math.Max(0, Math.Min(W - 1, (int)x))];

        /// <summary>Turns the shape into earth with stones in it.</summary>
        public MapKit Paint(int stones = 45, bool back = false)
        {
            for (int x = 0; x < W; x++)
            {
                int t = Math.Max(4, Math.Min(H, (int)_top[x]));
                for (int y = 0; y < t; y++) M.Data[y * W + x] = Mat.Dirt;
            }
            for (int i = 0; i < stones; i++)
            {
                int cx = R.Next(0, W), cy = R.Next(20, Math.Max(21, (int)_top[cx] - 24));
                Disc(cx, cy, R.Next(9, 28), Mat.Stone, true);
            }
            if (back) { Map.Back = new float[W]; for (int x = 0; x < W; x++) Map.Back[x] = _top[x]; }
            float sum = 0; for (int x = 0; x < W; x += 8) sum += Math.Max(Water, _top[x]);
            Map.Ground = sum / ((W + 7) / 8);
            return this;
        }

        public void Fill(float x0, float y0, float x1, float y1, byte mat)
        {
            for (int y = Math.Max(0, (int)y0); y < Math.Min(H, (int)y1); y++)
                for (int x = Math.Max(0, (int)x0); x < Math.Min(W, (int)x1); x++) M.Data[y * W + x] = mat;
        }

        /// <summary>A round patch; only where there is ground already if inside is set.</summary>
        public void Disc(float cx, float cy, float r, byte mat, bool inside = false)
        {
            for (int y = Math.Max(0, (int)(cy - r)); y <= Math.Min(H - 1, (int)(cy + r)); y++)
                for (int x = Math.Max(0, (int)(cx - r)); x <= Math.Min(W - 1, (int)(cx + r)); x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r && (!inside || M.Data[y * W + x] != 0)) M.Data[y * W + x] = mat;
        }

        /// <summary>Hollows out a cave with rough walls and a floor that is nearly level.</summary>
        public void Cave(float x0, float floor, float x1, float ceiling, float rough = 16f)
        {
            float mid = (x0 + x1) * 0.5f, half = (x1 - x0) * 0.5f, seed = (float)R.NextDouble() * 500f;
            for (int x = Math.Max(0, (int)x0); x <= Math.Min(W - 1, (int)x1); x++)
            {
                float u = Math.Abs(x - mid) / half, round = (float)Math.Sqrt(Math.Max(0, 1 - u * u * u * u));
                float lo = floor + (Noise(seed + x * 0.03f) - 0.5f) * 6f, hi = floor + (ceiling - floor) * round + (Noise(seed + 90 + x * 0.035f) - 0.5f) * rough * 2f;
                for (int y = Math.Max(0, (int)lo); y < Math.Min(H, (int)hi); y++) M.Data[y * W + x] = Mat.Air;
            }
        }

        /// <summary>A round tunnel along a line of points.</summary>
        public void Tunnel(float r, params (float x, float y)[] p)
        {
            for (int i = 0; i + 1 < p.Length; i++)
            {
                float dx = p[i + 1].x - p[i].x, dy = p[i + 1].y - p[i].y; int n = Math.Max(1, (int)(Math.Sqrt(dx * dx + dy * dy) / 5));
                for (int k = 0; k <= n; k++) Disc(p[i].x + dx * k / n, p[i].y + dy * k / n, r * (0.92f + 0.16f * Noise(i * 31 + k * 0.4f)), Mat.Air);
            }
        }

        /// <summary>The first solid height below a point.</summary>
        public int Floor(float x, float from = -1)
        {
            int xi = Math.Max(0, Math.Min(W - 1, (int)x)), y = from < 0 ? H - 1 : Math.Min(H - 1, (int)from);
            while (y > 0 && M.Data[y * W + xi] == 0) y--;
            return y + 1;
        }

        // ---------------- pieces ----------------

        public int Add(BlockSpec s) { M.BlockSpecs.Add(s); return M.BlockSpecs.Count - 1; }
        public BlockSpec Spec(int i) => M.BlockSpecs[i];
        /// <summary>A wall, crate or anything else solid.</summary>
        public int Box(byte mat, float x0, float y0, float x1, float y1) => Add(BlockSpec.Box(mat, x0, y0, x1, y1));
        /// <summary>A post in depth: holds things up; moles and shots pass it.</summary>
        public int Pole(byte mat, float x0, float y0, float x1, float y1) => Add(BlockSpec.Box(mat, x0, y0, x1, y1, true));
        /// <summary>A beam that rests on walls and posts alike.</summary>
        public int Beam(byte mat, float x0, float y0, float x1, float y1) { var s = BlockSpec.Box(mat, x0, y0, x1, y1); s.Layer = BlockLayer.Beam; return Add(s); }
        public int Poly(byte mat, params (float x, float y)[] p) => Add(BlockSpec.Poly(mat, p));
        public int Keg(float x, float y) => Add(World.Keg(x, y + 17.5f));
        /// <summary>A pile of kegs with its middle at x: three below, two on top and so on.</summary>
        public void Kegs(float x, float y, int bottom, int rows = 1)
        {
            for (int r = 0; r < rows && bottom - r > 0; r++)
                for (int i = 0; i < bottom - r; i++) Keg(x + (i - (bottom - r - 1) * 0.5f) * 29f, y + r * 35f);
        }
        public void Crate(float x, float y, float size = 36f, byte mat = Mat.Wood) => Box(mat, x - size / 2, y, x + size / 2, y + size);

        /// <summary>Bolts one piece to another; if that one breaks, this one comes off with everything bolted to it.</summary>
        public int Bolt(int piece, int to) { var s = Spec(piece); s.JointTo = to; s.JointX = s.X; s.JointY = s.Y; return piece; }
        public int Loose(int piece, float density = 0, float hp = 0) { var s = Spec(piece); s.Loose = true; if (density > 0) s.Density = density; if (hp > 0) s.Hp = hp; return piece; }
        /// <summary>A hinge between two pieces, or a piece and the ground (b = -1).</summary>
        public void Pin(int a, int b, float x, float y, float strength = 0) => M.Links.Add(new LinkSpec { A = a, B = b, X = x, Y = y, Strength = strength });

        public void Stand(int team, float x, float y) => Map.Spawns.Add(new SpawnPoint { Team = team, X = x, Y = y + 2 });
        public void Mine(float x) => Map.Mines.Add((x, Floor(x) + 6));

        // ---------------- houses ----------------

        /// <summary>A building of storeys, 150 px each.</summary>
        public sealed class House
        {
            public int X0, X1, Y, Floors; public bool OpenRight;
            public readonly List<int> Pieces = new List<int>();
            public float FloorY(int f) => Y + Slab + f * Storey;
            /// <summary>Which side the stairs of a floor are on.</summary>
            public bool StairsRight(int f) => (f % 2 == 0) == OpenRight;
            public float Top => Y + Slab + Floors * Storey;
            /// <summary>A good place to stand on a floor, away from the stairs.</summary>
            public float Spot(int f, float off = 50f) => f >= Floors ? (X0 + X1) * 0.5f : StairsRight(f) ? X0 + Wall + off : X1 - Wall - off;
        }

        /// <summary>
        /// Builds a house the way the two towers are built: beams lying on walls and on posts that stand in depth,
        /// wooden stairs bolted to the floor above, a low sill towards the enemy. From 300 px of width; a hut of
        /// one floor may be narrower and has no stairs.
        /// </summary>
        public House Build(int x0, int x1, int y, byte[] walls, byte[] slabs, bool openRight, byte roof = Mat.Straw, int roofHeight = 90, bool stairsUp = true)
        {
            var h = new House { X0 = x0, X1 = x1, Y = y, Floors = walls.Length, OpenRight = openRight };
            int floors = walls.Length, first = M.BlockSpecs.Count, w = x1 - x0;
            Fill(x0 - 16, y - 46, x1 + 16, y, Mat.Stone);       // foundation
            int stairs = -1, holeA = -1, holeB = -1; float jx = 0, jy = 0;
            for (int f = 0; f <= floors; f++)
            {
                int fy = y + f * Storey; byte sm = slabs[Math.Min(f, slabs.Length - 1)];
                if (holeA < 0)
                {
                    int mid = (x0 + x1) / 2;
                    if (w > 260) { Beam(sm, x0, fy, mid, fy + Slab); Beam(sm, mid, fy, x1, fy + Slab); } else Beam(sm, x0, fy, x1, fy + Slab);
                }
                else
                {
                    int left = Beam(sm, x0, fy, holeA, fy + Slab), right = Beam(sm, holeB, fy, x1, fy + Slab);
                    var st = Spec(stairs);
                    st.JointTo = Math.Abs(jx - holeA) < Math.Abs(jx - holeB) ? left : right; st.JointX = jx; st.JointY = jy;
                }
                if (f == floors) break;

                int floor = fy + Slab, ceil = fy + Storey; byte wm = walls[f];
                int ox = openRight ? x0 : x1 - Wall, ex = openRight ? x1 - Wall : x0;
                Box(wm, ox, floor, ox + Wall, ceil);
                Pole(wm, ex, floor, ex + Wall, ceil);
                Box(wm, ex, floor, ex + Wall, floor + 10);
                bool last = f == floors - 1 && !stairsUp || w < 300;
                if (last)
                {
                    holeA = holeB = -1;
                    if (w > 260) { int c = (x0 + x1) / 2; Pole(wm, c - Post / 2, floor, c + Post / 2, ceil); }
                    continue;
                }
                bool r = h.StairsRight(f);
                int wallIn = r ? x1 - Wall : x0 + Wall, dir = r ? -1 : 1, up = ceil + Slab;
                float ax = wallIn + dir * 10, bx = wallIn + dir * 210;
                stairs = Poly(Mat.Stairs, (ax, floor + 14f), (bx, up - 40f), (bx, up), (ax, floor + 26f));
                jx = bx - dir * 4; jy = up - 6;
                int ha = wallIn + dir * 120, hb = wallIn + dir * 210; holeA = Math.Min(ha, hb); holeB = Math.Max(ha, hb);
                int inner = w - 2 * Wall, far = inner >= 340 ? 270 : inner >= 262 ? 226 : 212;
                foreach (int p in new[] { 120 - Post, far })
                {
                    int px = dir > 0 ? wallIn + p : wallIn - p - Post;
                    Pole(wm, px, floor, px + Post, ceil);
                }
            }
            int top = y + floors * Storey + Slab;
            if (roof != 0 && roofHeight > 0) Gable(roof, x0 - 14, x1 + 14, top, roofHeight);
            for (int i = first; i < M.BlockSpecs.Count; i++) h.Pieces.Add(i);
            return h;
        }

        /// <summary>A pitched roof in two halves.</summary>
        public void Gable(byte mat, float x0, float x1, float y, float h)
        {
            float mid = (x0 + x1) * 0.5f;
            Poly(mat, (x0, y), (mid, y), (mid, y + h)); Poly(mat, (mid, y), (x1, y), (mid, y + h));
        }

        /// <summary>A chimney or a mast: pieces bolted one on top of the other, so that it falls over in one piece from where it breaks.</summary>
        public int Stack(byte mat, float cx, float y, float w0, float w1, float piece, int n)
        {
            int last = -1;
            for (int i = 0; i < n; i++)
            {
                float a = w0 + (w1 - w0) * i / n, b = w0 + (w1 - w0) * (i + 1) / n, y0 = y + i * piece;
                int s = Poly(mat, (cx - a / 2, y0), (cx + a / 2, y0), (cx + b / 2, y0 + piece), (cx - b / 2, y0 + piece));
                if (last >= 0) Bolt(s, last);
                last = s;
            }
            return last;
        }

        /// <summary>A bridge of planks hanging between two points.</summary>
        /// <param name="a">Piece it is tied to on the left, -1 for the ground; b the same on the right.</param>
        public void Rope(float x0, float y0, float x1, float y1, int a = -1, int b = -1, float plank = 36f, byte mat = Mat.Wood)
        {
            int n = Math.Max(3, (int)Math.Round((x1 - x0) / plank)), last = a; float dx = (x1 - x0) / n, dy = (y1 - y0) / n;
            for (int i = 0; i < n; i++)
            {
                float ax = x0 + dx * i, ay = y0 + dy * i;
                int p = Loose(Beam(mat, ax + 1, ay + dy * 0.5f - 9, ax + dx - 1, ay + dy * 0.5f + 1), 0, 90);
                Pin(p, last, ax, ay - 4); last = p;
            }
            Pin(last, b, x1, y1 - 4);
        }

        /// <summary>
        /// A hull floating on the water: hollow segments bolted one to the next from the middle outwards, so that a
        /// hit lets the water in at one place, and a broken hull floats on in two halves. Returns the segments from
        /// left to right; the deck is at Water + freeboard.
        /// </summary>
        public int[] Hull(byte mat, float cx, float length, float depth, float freeboard, float load, float hp = 260f, bool bow = true, int segments = 0)
        {
            int n = segments > 0 ? segments : Math.Max(3, (int)Math.Round(length / 100f)); if (n % 2 == 0) n++;
            float seg = length / n, y1 = Water + freeboard, y0 = y1 - depth;
            // As heavy as the water it has to push away, less what it will carry.
            float under = (depth - freeboard) * length * (bow ? 1f - 0.6f / n : 1f), density = Math.Max(0.08f, (under - load) / (length * depth * (bow ? 1f - 0.6f / n : 1f)));
            var id = new int[n]; int mid = n / 2;
            for (int k = 0; k < n; k++)
            {
                int i = k == 0 ? mid : k % 2 == 1 ? mid - (k + 1) / 2 : mid + k / 2;
                float xa = cx - length / 2 + i * seg, xb = xa + seg, cut = depth * 0.7f;
                id[i] = bow && i == 0 ? Poly(mat, (xa + seg * 0.62f, y0), (xb, y0), (xb, y1), (xa, y1)) : bow && i == n - 1 ? Poly(mat, (xa, y0), (xb - seg * 0.62f, y0), (xb, y1), (xa, y1)) : Box(mat, xa, y0, xb, y1);
                Spec(id[i]).Layer = BlockLayer.Beam; Loose(id[i], density, hp);
                if (i != mid) Bolt(id[i], id[i < mid ? i + 1 : i - 1]);
            }
            return id;
        }

        // ---------------- numbers ----------------

        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static float Smooth(float t) { t = Clamp01(t); return t * t * (3 - 2 * t); }
        /// <summary>0 at a, 1 at b, softly.</summary>
        public static float Step(float x, float a, float b) => Smooth((x - a) / (b - a));
        public static float Bump(float x, float at, float width) { float d = (x - at) / width; return (float)Math.Exp(-d * d); }

        /// <summary>Smooth noise 0..1, the same for the same x.</summary>
        public static float Noise(float x)
        {
            int i = (int)Math.Floor(x); float f = x - i, a = Hash(i), b = Hash(i + 1);
            return a + (b - a) * f * f * (3 - 2 * f);
        }
        static float Hash(int n)
        {
            unchecked { uint h = (uint)n * 374761393u + 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return (h ^ (h >> 16)) / (float)uint.MaxValue; }
        }
    }
}
