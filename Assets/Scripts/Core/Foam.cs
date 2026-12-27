using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// Building foam: a stream of bubbles that stick where they land, swell and harden into one lumpy
    /// mass. Every bubble is a light live block glued to its neighbours, so the mass hangs on to what
    /// it stuck to, bends under its own weight and the weight of a mole, and tears when it reaches too
    /// far without support. It floats, burns well and stops little more than bullets.
    /// </summary>
    public sealed partial class World
    {
        public const float FoamRadius = 16f;
        const int MaxFoam = 300;
        const float SwellTime = 0.55f;
        /// <summary>What a mole weighs on foam, in the same units as block masses (a bubble is about 90).</summary>
        const float MoleMass = 380f;

        readonly List<Block> _foam = new List<Block>();
        readonly List<(float d, Block b)> _touch = new List<(float, Block)>();

        /// <summary>
        /// A gob of foam reached a surface: finds room for a bubble there and glues it on. On older foam it
        /// rolls on over the hump the way it was flying, so a stream poured on to the end of a ledge makes
        /// the ledge longer.
        /// </summary>
        void FoamStick(Block hit, float x, float y, int dir)
        {
            float r = FoamRadius * (0.84f + 0.34f * (float)_rng.NextDouble());
            float nx, ny;
            if (hit != null && hit.IsFoam)
            {
                nx = x - hit.X; ny = y - hit.Y;
                float l = (float)Math.Sqrt(nx * nx + ny * ny);
                if (l < 0.5f) { nx = 0; ny = 1; } else { nx /= l; ny /= l; }
                float s = (hit.Radius + r) * 0.68f;
                x = hit.X + nx * s; y = hit.Y + ny * s;
                if (dir == 0) dir = 1;
                // Over the hump and on; if there is no room, it slides down on the near side.
                double a = Math.Atan2(ny, nx);
                if (ny > -0.3f && Roll(hit, a, a - dir * (0.5 + 1.3 * _rng.NextDouble()), s, r, ref x, ref y) < 2 && nx * dir < 0.3f)
                    Roll(hit, a, a + dir * (0.4 + 1.1 * _rng.NextDouble()), s, r, ref x, ref y);
                nx = (x - hit.X) / s; ny = (y - hit.Y) / s;
            }
            else if (hit != null)
            {
                float d = Distance(hit, x, y, out nx, out ny);
                x += nx * (r * 0.5f - d); y += ny * (r * 0.5f - d);
            }
            else if (y <= WaterLevel + 2 && !Abyss) { nx = 0; ny = 1; y = WaterLevel + r * 0.7f; }
            else
            {
                Mask.Normal(x, y, 6, out nx, out ny);
                for (int i = 0; i < 12 && Mask.Solid((int)x, (int)y); i++) { x += nx; y += ny; }
                x += nx * r * 0.5f; y += ny * r * 0.5f;
            }

            // Bubbles press each other apart until each has room; they also keep off moles.
            for (int it = 0; it < 10; it++)
            {
                bool moved = false;
                foreach (var f in _foam)
                {
                    if (f.Broken) continue;
                    float dx = x - f.X, dy = y - f.Y, want = (f.Radius + r) * 0.62f, d2 = dx * dx + dy * dy;
                    if (d2 >= want * want) continue;
                    float d = (float)Math.Sqrt(d2);
                    if (d < 0.5f) { dx = nx; dy = ny; d = 1; }
                    float push = (want - d) * 0.6f + 0.3f;
                    x += dx / d * push; y += dy / d * push; moved = true;
                }
                foreach (var m in Moles)
                {
                    if (!m.Alive || !Crowds(m, x, y, r, out float ax, out float ay, out float gap)) continue;
                    x += ax * (1f - gap); y += ay * (1f - gap); moved = true;
                }
                var wall = SolidBlockAt(x, y, r * 0.42f);
                if (wall != null)
                {
                    float d = Distance(wall, x, y, out float wx, out float wy);
                    x += wx * (r * 0.45f - d); y += wy * (r * 0.45f - d); moved = true;
                }
                else if (GroundNear(x, y, r * 0.42f, out _, out _))
                {
                    Mask.Normal(x, y, (int)(r * 0.8f), out float gx, out float gy);
                    x += gx * 2.5f; y += gy * 2.5f; moved = true;
                }
                if (!moved) break;
            }
            foreach (var m in Moles)
                if (m.Alive && Crowds(m, x, y, r - 1.5f, out _, out _, out _)) { FoamPuffs.Add(new DigEvent { X = x, Y = y }); return; }
            foreach (var f in _foam)
            {   // no room at all: the bubble melts into its neighbour
                float dx = x - f.X, dy = y - f.Y, close = (f.Radius + r) * 0.4f;
                if (f.Broken || dx * dx + dy * dy > close * close) continue;
                f.MaxHp += 6; f.Hp += 6;
                FoamPuffs.Add(new DigEvent { X = x, Y = y });
                return;
            }
            AddFoam(x, y, r);
        }

        /// <summary>Rolls a bubble round another one from angle a towards b while there is room. Returns how many of 9 steps it got.</summary>
        int Roll(Block on, double a, double b, float s, float r, ref float x, ref float y)
        {
            for (int i = 1; i <= 9; i++)
            {
                double q = a + (b - a) * i / 9;
                float qx = on.X + (float)Math.Cos(q) * s, qy = on.Y + (float)Math.Sin(q) * s;
                if (!FoamFits(on, qx, qy, r)) return i - 1;
                x = qx; y = qy;
            }
            return 9;
        }

        bool FoamFits(Block on, float x, float y, float r)
        {
            foreach (var f in _foam)
            {
                if (f.Broken || f == on) continue;
                float dx = x - f.X, dy = y - f.Y, want = (f.Radius + r) * 0.6f;
                if (dx * dx + dy * dy < want * want) return false;
            }
            foreach (var m in Moles) if (m.Alive && Crowds(m, x, y, r, out _, out _, out _)) return false;
            return SolidBlockAt(x, y, r * 0.42f) == null && !GroundNear(x, y, r * 0.42f, out _, out _);
        }

        /// <summary>Where a gob of foam has just landed without making a new bubble.</summary>
        public readonly List<DigEvent> FoamPuffs = new List<DigEvent>();

        /// <summary>True if a circle runs into a mole; gives the way out and how far (negative) it is inside.</summary>
        static bool Crowds(Mole m, float x, float y, float r, out float ax, out float ay, out float gap)
        {
            float qx = Math.Max(m.X - Mole.HalfW - 1, Math.Min(m.X + Mole.HalfW + 1, x));
            float qy = Math.Max(m.Y, Math.Min(m.Y + Mole.H + 2, y));
            ax = x - qx; ay = y - qy; gap = 0;
            float d = (float)Math.Sqrt(ax * ax + ay * ay);
            if (d >= r) return false;
            if (d < 0.5f) { ax = x >= m.X ? 1 : -1; ay = 0; gap = -r; return true; }
            ax /= d; ay /= d; gap = d - r;
            return true;
        }

        /// <summary>A wall, slab or stair near a point, but not foam.</summary>
        Block SolidBlockAt(float x, float y, float r)
        {
            var near = _grid.Around(x - r, y - r, x + r, y + r);
            while (near.Next(out int i))
            {
                var b = Blocks[i];
                if (b.Broken || b.Background || b.IsFoam) continue;
                float dx = b.X - x, dy = b.Y - y, rr = b.Radius + r;
                if (dx * dx + dy * dy <= rr * rr && Distance(b, x, y, out _, out _) <= r) return b;
            }
            return null;
        }

        /// <summary>The nearest solid pixel of the ground within r.</summary>
        bool GroundNear(float x, float y, float r, out float gx, out float gy)
        {
            float best = r * r + 0.01f; gx = gy = 0;
            int x0 = (int)Math.Floor(x - r), x1 = (int)Math.Ceiling(x + r), y0 = (int)Math.Floor(y - r), y1 = (int)Math.Ceiling(y + r);
            for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px + 0.5f - x, dy = py + 0.5f - y, d = dx * dx + dy * dy;
                    if (d < best && Mask.Solid(px, py)) { best = d; gx = px + 0.5f; gy = py + 0.5f; }
                }
            return best <= r * r;
        }

        /// <summary>Puts a bubble of foam into the world and glues it to everything it touches.</summary>
        public Block AddFoam(float x, float y, float r)
        {
            int alive = 0; Block oldest = null;
            foreach (var f in _foam) if (!f.Broken) { alive++; oldest ??= f; }
            if (alive >= MaxFoam) BreakBlock(oldest);

            const int n = 8;
            var v = new (float, float)[n];
            double turn = _rng.NextDouble() * Math.PI / 4;
            for (int i = 0; i < n; i++) v[i] = ((float)Math.Cos(turn + i * Math.PI * 2 / n) * r, (float)Math.Sin(turn + i * Math.PI * 2 / n) * r);
            var b = new Block
            {
                Id = Blocks.Count, Mat = Mat.Foam, Hp = Materials.Hp(Mat.Foam), MaxHp = Materials.Hp(Mat.Foam), X = x, Y = y,
                Layer = BlockLayer.Front, IsFoam = true, Grow = 0, Verts = v, HomeX = -9999f, Radius = r,
                Area = 2f * (float)Math.Sqrt(2) * r * r, Awake = true, Density = Materials.Density(Mat.Foam),
            };
            b.Mass = b.Area * Materials.Density(Mat.Foam);

            _touch.Clear();
            var near = _grid.Around(x - r - 40, y - r - 40, x + r + 40, y + r + 40);
            while (near.Next(out int i))
            {
                var o = Blocks[i];
                if (o.Broken || o.Background) continue;
                float dx = o.X - x, dy = o.Y - y;
                float d = o.IsFoam ? (float)Math.Sqrt(dx * dx + dy * dy) - o.Radius - r : Distance(o, x, y, out _, out _) - r;
                if (d > 0) continue;
                bool known = false;
                foreach (var t in _touch) if (t.b == o) known = true; // it may be in several buckets
                if (!known) _touch.Add((d, o));
            }
            _touch.Sort((p, q) => p.d.CompareTo(q.d));

            Blocks.Add(b); NewBlocks.Add(b); _foam.Add(b);
            _physics?.Add(b);
            if (_physics != null)
            {
                int foam = 0, solid = 0;
                foreach (var (d, o) in _touch)
                {
                    _physics.PassThrough(b, o);
                    if (o.IsFoam)
                    {
                        if (d > -3f || foam >= 5) continue;
                        foam++;
                        _physics.Weld(b, o, (b.X + o.X) * 0.5f, (b.Y + o.Y) * 0.5f);
                    }
                    else if (solid < 3)
                    {
                        solid++;
                        float e = Distance(o, x, y, out float wx, out float wy);
                        _physics.Weld(b, o, x - wx * e, y - wy * e);
                    }
                }
                if (GroundNear(x, y, r, out float gx, out float gy)) _physics.Weld(b, null, gx, gy);
            }
            RebuildGrid();
            return b;
        }

        /// <summary>Swelling, the weight of moles standing on foam, and floating.</summary>
        void StepFoam()
        {
            if (_foam.Count == 0) return;
            for (int i = _foam.Count - 1; i >= 0; i--)
            {
                var b = _foam[i];
                if (b.Broken) { _foam.RemoveAt(i); continue; }
                if (b.Grow < 1f) b.Grow = Math.Min(1f, b.Grow + Dt / SwellTime);
                b.Standing = 0;
            }
            foreach (var m in Moles)
            {
                if (m.Drowned || Math.Abs(m.VY) > 90f) continue;
                float x0 = m.X - Mole.HalfW, x1 = m.X + Mole.HalfW + 1;
                int n = 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    foreach (var b in _foam)
                    {
                        if (Math.Abs(b.X - m.X) > 40f || Math.Abs(b.Y - m.Y) > 40f || !BoxOverlaps(b, x0, m.Y - 5f, x1, m.Y + 1f)) continue;
                        if (pass == 0) n++; else b.Standing += MoleMass / n;
                    }
                    if (n == 0) break;
                }
            }
            foreach (var b in _foam)
            {
                // The weight comes on softly, or a mole bobbing on a springy bridge would shake it to pieces.
                b.Bearing += (b.Standing - b.Bearing) * 0.12f;
                float lift = 0, deep = WaterLevel - (b.Y - b.Radius);
                if (deep > 0 && !Abyss) { float f = Math.Min(1f, deep / (2f * b.Radius)); lift = b.Area * f * f * (3f - 2f * f); }
                b.Load = b.Bearing - lift;
                if (Math.Abs(b.Load - b.LoadSent) < 3f) continue;
                b.LoadSent = b.Load;
                _physics?.Load(b, b.Load, lift > 0);
            }
        }

        /// <summary>Bubbles of building foam in the world.</summary>
        public int FoamCount { get { int n = 0; foreach (var b in _foam) if (!b.Broken) n++; return n; } }
    }
}
