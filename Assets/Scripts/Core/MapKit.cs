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

        /// <summary>A closed pocket in the ground, full of oil. After Paint, and well below the surface.</summary>
        public void Oil(float cx, float cy, float rx, float ry)
        {
            float seed = (float)R.NextDouble() * 500f;
            for (int y = Math.Max(4, (int)(cy - ry * 1.4f)); y <= Math.Min(H - 1, (int)(cy + ry * 1.4f)); y++)
                for (int x = Math.Max(0, (int)(cx - rx * 1.4f)); x <= Math.Min(W - 1, (int)(cx + rx * 1.4f)); x++)
                {
                    float dx = (x - cx) / rx, dy = (y - cy) / ry, a = (float)Math.Atan2(dy, dx), r = 0.8f + 0.4f * Noise(seed + 5f + 2.2f * (float)Math.Cos(a)) + 0.24f * (Noise(seed + 60f + 3.1f * (float)Math.Sin(a)) - 0.5f);
                    if (dx * dx + dy * dy < r * r) M.Data[y * W + x] = Mat.Air;
                }
            Map.Oil.Add(new OilPocket { X = cx, Y = cy, RX = rx, RY = ry });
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
        public int Crate(float x, float y, float size = 36f, byte mat = Mat.Wood) { int i = Box(mat, x - size / 2, y, x + size / 2, y + size); if (mat == Mat.Wood) Spec(i).Pic = "box"; return i; }

        /// <summary>Bolts one piece to another; if that one breaks, this one comes off with everything bolted to it, unless it is bolted to something else as well.</summary>
        public int Bolt(int piece, int to, params int[] also) { var s = Spec(piece); s.JointTo = to; s.JointX = s.X; s.JointY = s.Y; if (also.Length > 0) s.Also = also; return piece; }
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
            /// <summary>The way up through the topmost ceiling, if there is one.</summary>
            public int HoleA = -1, HoleB = -1;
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
        /// wooden stairs bolted to the floor above, a low sill towards the enemy. With one flight of stairs it has
        /// to be 300 px wide, with more 382 px; narrower ones have a single floor and no stairs.
        /// </summary>
        /// <param name="through">No solid wall at the back either: one can walk right through.</param>
        public House Build(int x0, int x1, int y, byte[] walls, byte[] slabs, bool openRight, byte roof = Mat.Straw, int roofHeight = 90, bool stairsUp = true, bool through = false)
        {
            var h = new House { X0 = x0, X1 = x1, Y = y, Floors = walls.Length, OpenRight = openRight };
            int floors = walls.Length, first = M.BlockSpecs.Count, w = x1 - x0;
            Fill(x0 - 16, y - 46, x1 + 16, y, Mat.Stone);       // foundation
            Fill(x0 - 2, y, x1 + 2, y + floors * Storey + Slab + Math.Max(4, roofHeight), Mat.Air); // room for it in a cave or a slope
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
                if (through) { Pole(wm, ox, floor, ox + Wall, ceil); if (f > 0) Box(wm, ox, floor, ox + Wall, floor + 10); }
                else Box(wm, ox, floor, ox + Wall, ceil);
                Pole(wm, ex, floor, ex + Wall, ceil);
                Box(wm, ex, floor, ex + Wall, floor + 10);
                bool last = f == floors - 1 && !stairsUp || w < 300;
                if (last)
                {
                    // Posts in the middle, but not over the hole the stairs come up through.
                    int c = (x0 + x1) / 2;
                    if (holeA >= 0 && c + Post > holeA && c - Post < holeB) { Pole(wm, holeA - Post - 1, floor, holeA - 1, ceil); Pole(wm, holeB + 1, floor, holeB + 1 + Post, ceil); }
                    else if (w > 260) Pole(wm, c - Post / 2, floor, c + Post / 2, ceil);
                    holeA = holeB = -1;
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
            h.HoleA = holeA; h.HoleB = holeB;
            int top = y + floors * Storey + Slab;
            if (roof != 0 && roofHeight > 0) Gable(roof, x0 - 14, x1 + 14, top, roofHeight);
            for (int i = first; i < M.BlockSpecs.Count; i++) h.Pieces.Add(i);
            return h;
        }

        /// <summary>A pitched roof in two halves.</summary>
        public void Gable(byte mat, float x0, float x1, float y, float h, int bolt = -1)
        {
            float mid = (x0 + x1) * 0.5f;
            int a = Poly(mat, (x0, y), (mid, y), (mid, y + h)), b = Poly(mat, (mid, y), (x1, y), (mid, y + h));
            if (bolt >= 0) { Loose(Bolt(a, bolt)); Loose(Bolt(b, bolt)); }
        }

        /// <summary>The roof of a workshop: teeth with their steep side to the left or the right.</summary>
        public void Saw(byte mat, float x0, float x1, float y, float h, int teeth, bool steepLeft)
        {
            float w = (x1 - x0) / teeth;
            for (int i = 0; i < teeth; i++) { float a = x0 + i * w; Poly(mat, (a, y), (a + w, y), (steepLeft ? a : a + w, y + h)); }
        }

        /// <summary>The teeth of a castle on the roof of a house, none over the stairs.</summary>
        public void Merlons(byte mat, House on, float w = 30, float h = 32, float gap = 34)
        {
            float x0 = on.X0, x1 = on.X1, y = on.Top;
            int n = Math.Max(2, (int)((x1 - x0 + gap) / (w + gap))); float step = (x1 - x0 - w) / (n - 1);
            for (int i = 0; i < n; i++)
            {
                float x = x0 + i * step;
                if (on.HoleA < 0 || x + w < on.HoleA || x > on.HoleB) Box(mat, x, y, x + w, y + h);
            }
        }

        /// <summary>
        /// A hut of one room on a floor that is there already: a solid wall at the back, open towards the enemy.
        /// Bolted to something (a deck, a floe) it moves along with it. Returns the piece that is its ceiling.
        /// </summary>
        public int Hut(float x0, float x1, float y, byte wall, byte slab, bool openRight, float height = 108, byte roof = Mat.Straw, float roofHeight = 56, int bolt = -1)
        {
            float ox = openRight ? x0 : x1 - 20, ex = openRight ? x1 - 14 : x0;
            int w = Box(wall, ox, y, ox + 20, y + height), p = Pole(wall, ex, y, ex + 14, y + height), s = Box(wall, ex, y, ex + 14, y + 10), c = Beam(slab, x0 - 8, y + height, x1 + 8, y + height + 18);
            if (bolt >= 0) { Loose(Bolt(w, bolt)); Loose(Bolt(p, bolt)); Loose(Bolt(s, bolt)); Loose(Bolt(c, w)); }
            if (roof != 0) Gable(roof, x0 - 16, x1 + 16, y + height + 18, roofHeight, bolt >= 0 ? c : -1);
            return c;
        }

        /// <summary>A beam from one point to another, as wide as said at both ends. It stands in depth unless told otherwise.</summary>
        public int Strut(byte mat, float x0, float y0, float x1, float y1, float w0, float w1 = -1, BlockLayer layer = BlockLayer.Frame)
        {
            if (w1 < 0) w1 = w0;
            float dx = x1 - x0, dy = y1 - y0, l = (float)Math.Sqrt(dx * dx + dy * dy), nx = -dy / l * 0.5f, ny = dx / l * 0.5f;
            int i = Poly(mat, (x0 - nx * w0, y0 - ny * w0), (x1 - nx * w1, y1 - ny * w1), (x1 + nx * w1, y1 + ny * w1), (x0 + nx * w0, y0 + ny * w0));
            Spec(i).Layer = layer;
            return i;
        }

        /// <summary>A dead tree in depth: it burns well and comes down in one piece.</summary>
        public int Tree(float x, float h = 190, float lean = 0)
        {
            float y = 0; for (int i = -13; i <= 13; i++) y = Math.Max(y, Floor(x + i));
            float ax = x + lean * 0.4f, ay = y + h * 0.42f, bx = x + lean, by = y + h * 0.76f, side = Flip() ? 1 : -1;
            int foot = Poly(Mat.Wood, (x - 14, y), (x + 14, y), (ax + 9, ay), (ax - 9, ay)); Spec(foot).Layer = BlockLayer.Frame;
            int mid = Bolt(Strut(Mat.Wood, ax, ay - 2, bx, by, 18, 11), foot);
            Bolt(Strut(Mat.Wood, bx, by - 2, bx + lean * 0.5f + side * h * 0.13f, y + h, 11, 4), mid);
            Bolt(Strut(Mat.Wood, ax, ay - 6, ax - side * h * 0.32f, ay + h * 0.26f, 12, 5), foot);
            Bolt(Strut(Mat.Wood, bx - lean * 0.1f, by - 8, bx + side * h * 0.34f, by + h * 0.1f, 10, 4), mid);
            return foot;
        }

        /// <summary>A new cable or chain; its links are marked with the number.</summary>
        public int NewRope() => ++_ropes;
        int _ropes;

        /// <summary>A chain hanging down from the ground above it. Returns its last link; the lower end is at y - length.</summary>
        /// <param name="of">Whom it belongs to, see BlockSpec.Of: the shots of the others brush or cut it. By default everyone's do.</param>
        public int Chain(float x, float y, float length, int links, int of = World.Sky)
        {
            int last = -1, rope = NewRope(); float s = length / links;
            for (int i = 0; i < links; i++)
            {
                int p = Loose(Pole(Mat.Steel, x - 3, y - (i + 1) * s + 1, x + 3, y - i * s - 1), 0, 60);
                var q = Spec(p); q.Rope = rope; q.Of = of; q.Thin = true; q.Pic = "chain";
                Pin(p, last, x, y - i * s); last = p;
            }
            return last;
        }

        /// <summary>A mine cart with kegs in it.</summary>
        public void Cart(float x, float y, int kegs = 2)
        {
            int body = Beam(Mat.Steel, x - 38, y + 17, x + 38, y + 26);
            Bolt(Box(Mat.Steel, x - 38, y + 26, x - 32, y + 42), body); Bolt(Box(Mat.Steel, x + 32, y + 26, x + 38, y + 42), body);
            for (int i = -1; i <= 1; i += 2) { int w = Wheel(x + i * 24, y + 11, 11); Pin(w, body, x + i * 24, y + 11); }
            for (int i = 0; i < kegs; i++) Keg(x + (i - (kegs - 1) * 0.5f) * 28f, y + 26);
        }

        public int Wheel(float x, float y, float r) => Round(Mat.Steel, x, y, r, "wheel");
        /// <summary>A boulder that rolls when nothing holds it.</summary>
        public int Boulder(float x, float y, float r) => Round(Mat.Stone, x, y, r, "boulder");

        int Round(byte mat, float x, float y, float r, string pic)
        {
            var v = new (float, float)[8];
            for (int i = 0; i < 8; i++) { double a = (i + 0.5) * Math.PI / 4; v[i] = ((float)Math.Cos(a) * r * 1.02f, (float)Math.Sin(a) * r * 1.02f); }
            return Add(new BlockSpec { Mat = mat, X = x, Y = y, Verts = v, Pic = pic });
        }

        /// <summary>The piece at a point, -1 if there is none.</summary>
        public int At(float x, float y)
        {
            for (int i = M.BlockSpecs.Count - 1; i >= 0; i--)
            {
                var s = M.BlockSpecs[i]; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
                foreach (var v in s.Verts) { x0 = Math.Min(x0, v.x); x1 = Math.Max(x1, v.x); y0 = Math.Min(y0, v.y); y1 = Math.Max(y1, v.y); }
                if (x >= s.X + x0 && x <= s.X + x1 && y >= s.Y + y0 && y <= s.Y + y1) return i;
            }
            return -1;
        }

        /// <summary>Takes a bowl out of the ground: a pond, a crater.</summary>
        public void Bowl(float x0, float x1, float y, float depth)
        {
            for (int x = Math.Max(0, (int)x0); x <= Math.Min(W - 1, (int)x1); x++)
            {
                float d = depth * (float)Math.Sin(Math.PI * (x - x0) / (x1 - x0));
                for (int q = Math.Max(4, (int)(y - d)); q < Math.Min(H, y + 40); q++) M.Data[q * W + x] = Mat.Air;
            }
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
                Spec(p).Pic = "plank";
                Pin(p, last, ax, ay - 4); last = p;
            }
            Pin(last, b, x1, y1 - 4);
        }

        /// <summary>Something that floats: its segments from left to right and what is known about it.</summary>
        public sealed class Ship
        {
            public int[] Seg; public float X, Length, Deck; public int First;
            public int At(float x) => Seg[Math.Max(0, Math.Min(Seg.Length - 1, (int)((x - X + Length / 2) / Length * Seg.Length)))];
        }

        /// <summary>
        /// A hull floating on the water: hollow segments bolted one to the next from the middle outwards, so that a
        /// hit lets the water in at one place, and a broken hull floats on in two halves. The deck is at
        /// Water + freeboard once Trim has been called.
        /// </summary>
        public Ship Hull(byte mat, float cx, float length, float depth, float freeboard, float hp = 260f, bool bow = true, int segments = 0)
        {
            int n = segments > 0 ? segments : Math.Max(3, (int)Math.Round(length / 100f)); if (n % 2 == 0) n++;
            float seg = length / n, y1 = Water + freeboard, y0 = y1 - depth;
            var id = new int[n]; int mid = n / 2;
            for (int k = 0; k < n; k++)
            {
                int i = k == 0 ? mid : k % 2 == 1 ? mid - (k + 1) / 2 : mid + k / 2;
                float xa = cx - length / 2 + i * seg, xb = xa + seg, cut = depth * 0.7f;
                id[i] = bow && i == 0 ? Poly(mat, (xa + seg * 0.62f, y0), (xb, y0), (xb, y1), (xa, y1)) : bow && i == n - 1 ? Poly(mat, (xa, y0), (xb - seg * 0.62f, y0), (xb, y1), (xa, y1)) : Box(mat, xa, y0, xb, y1);
                Spec(id[i]).Layer = BlockLayer.Beam; Loose(id[i], 0.3f, hp);
                if (i != mid) Bolt(id[i], id[i < mid ? i + 1 : i - 1]);
            }
            return new Ship { Seg = id, X = cx, Length = length, Deck = y1, First = M.BlockSpecs.Count };
        }

        /// <summary>
        /// Weighs all that has been put on a hull, moles too, and gives it the ballast to lie level and just as deep
        /// as it was drawn.
        /// </summary>
        /// <param name="reach">How far things may stick out over its ends.</param>
        public void Trim(Ship s, float reach = 10)
        {
            float load = 0, turn = 0, under = 0, area = 0, spread = 0, x0 = s.X - s.Length / 2, x1 = s.X + s.Length / 2;
            for (int i = s.First; i < M.BlockSpecs.Count; i++)
            {
                var b = Spec(i);
                if (b.X < x0 - reach || b.X > x1 + reach || b.Y < Water) continue;
                float m = Area(b, 1e9f) * (b.Density > 0 ? b.Density : Materials.Density(b.Mat));
                load += m; turn += m * (b.X - s.X);
            }
            foreach (var p in Map.Spawns) if (p.X > x0 && p.X < x1 && p.Y >= s.Deck) { load += World.MoleWeight; turn += World.MoleWeight * (p.X - s.X); }
            foreach (int i in s.Seg) { var b = Spec(i); float a = Area(b, 1e9f), d = b.X - s.X; area += a; spread += a * d * d; under += Area(b, Water); }
            float even = (under - load) / area, lean = -turn / spread;
            foreach (int i in s.Seg) Spec(i).Density = Math.Max(0.03f, even + lean * (Spec(i).X - s.X));
        }

        /// <summary>The area of the part of a piece that is below a level.</summary>
        static float Area(BlockSpec b, float level)
        {
            var p = new List<(float x, float y)>(); int n = b.Verts.Length;
            for (int i = 0; i < n; i++)
            {
                var (ax, ay) = b.Verts[i]; var (bx, by) = b.Verts[(i + 1) % n]; ay += b.Y; by += b.Y;
                if (ay <= level) p.Add((ax, ay));
                if (ay <= level != by <= level) p.Add((ax + (bx - ax) * (level - ay) / (by - ay), level));
            }
            float s = 0; for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; s += p[i].x * q.y - q.x * p[i].y; }
            return Math.Abs(s) * 0.5f;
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
