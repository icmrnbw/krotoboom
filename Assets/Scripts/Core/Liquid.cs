using System;

namespace Krotoboom.Core
{
    public enum Liquid : byte { Acid, Oil }

    /// <summary>A round lump of liquid. Many of them together run, pour, drip and lie in puddles.</summary>
    public struct Drop
    {
        public Liquid Kind;
        public float X, Y, VX, VY;      // place in px, speed in px per tick
        public float NX, NY;            // away from what it touches
        public int On;                  // the block it touches, or one of World.InAir, OnGround, OnWater
        public float Left;              // how much there is left of it, 1..0
        public float Fire;              // seconds it goes on burning; 0 = not alight
        public float Foam;              // seconds it stays covered with soda foam
        public float Life;              // seconds since it was poured
        public int Still;               // ticks without moving
        public byte Crowd, Above;       // others close by, and those of them that lie on top of it
        public bool Asleep => Still > World.RestTicks;
        public float Speed2 => VX * VX + VY * VY;
    }

    /// <summary>
    /// Liquids: acid and oil. Drops push each other apart when they are crowded and hold together when they are
    /// few (double density relaxation after Clavet, Beaudoin and Poulin), cling to surfaces, run downhill, pour over
    /// edges and down stairs and come to rest in puddles. What lies still costs next to nothing.
    /// </summary>
    public sealed partial class World
    {
        public const int MostDrops = 720;
        public const int InAir = -1, OnGround = -2, OnWater = -3, RestTicks = 24;
        public readonly Drop[] Drops = new Drop[MostDrops];
        public int DropCount { get; private set; }

        public struct Splat { public Liquid Kind; public float X, Y, Hard; }
        /// <summary>Drops that have just slapped against something, for the picture and the sound.</summary>
        public readonly System.Collections.Generic.List<Splat> Splats = new System.Collections.Generic.List<Splat>();

        const float Reach = 15f;                    // two drops this close feel each other
        const float Skin = 3.2f;                    // the middle of a drop stays this far from a surface
        const float Dense = 2.3f, Stiff = 0.30f, Tight = 1.1f;
        const float Fastest = 13f;
        const float Spring = 0.3f;                 // pressure makes a drop faster by no more than this in a tick

        readonly float[] _fromX = new float[MostDrops], _fromY = new float[MostDrops], _dens = new float[MostDrops], _tight = new float[MostDrops], _dx = new float[MostDrops], _dy = new float[MostDrops];
        readonly int[] _cellOf = new int[MostDrops], _nextIn = new int[MostDrops], _firstIn = new int[1024];
        int[] _pairA = new int[2048], _pairB = new int[2048]; float[] _pairW = new float[2048], _pairX = new float[2048], _pairY = new float[2048];
        int _pairs;
        DirtyRect _dug = DirtyRect.Empty;

        /// <summary>How thick each liquid is: how fast drops share their speed, and how surfaces slow them down.</summary>
        static float Thick(Liquid k) => k == Liquid.Oil ? 0.16f : 0.07f;
        static float Drag(Liquid k) => k == Liquid.Oil ? 0.13f : 0.055f;
        /// <summary>Straw and rough wood hold a liquid back, it slides over glass and ice.</summary>
        static float Rough(byte m) => m switch { Mat.Straw => 2f, Mat.Foam => 2f, Mat.Wood => 1.5f, Mat.Stairs => 1.2f, Mat.Glass => 0.6f, Mat.Ice => 0.5f, _ => 1f };

        /// <summary>One more drop in the world. Speed in px per second. When there is no room left the smallest of its kind makes way.</summary>
        public int Pour(Liquid kind, float x, float y, float vx, float vy, float left = 1f)
        {
            int i = DropCount;
            if (i == MostDrops)
            {
                float least = float.MaxValue; i = 0;
                for (int k = 0; k < MostDrops; k++) if (Drops[k].Kind == kind && Drops[k].Left < least) { least = Drops[k].Left; i = k; }
            }
            else DropCount++;
            Drops[i] = new Drop { Kind = kind, X = x, Y = y, VX = vx * Dt, VY = vy * Dt, Left = left, On = InAir, NY = 1 };
            return i;
        }

        /// <summary>Something full of liquid bursts at a point: the drops fly off into the open.</summary>
        void Spill(Liquid kind, float x, float y, int count, float speed, float vx = 0, float vy = 0)
        {
            float nx = 0, ny = 1;
            for (int i = 0; i < 6 && Touch(ref x, ref y, out float tx, out float ty, out _); i++) { nx = tx; ny = ty; }
            float up = (float)Math.Atan2(ny, nx);
            for (int i = 0; i < count; i++)
            {
                float a = up + ((float)_rng.NextDouble() * 2f - 1f) * 1.5f, s = speed * (0.25f + 0.85f * (float)_rng.NextDouble()) * (i % 6 == 0 ? 1.9f : 1f), r = (i % 6 == 0 ? 15f : 11f) * (float)Math.Sqrt(_rng.NextDouble());
                float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
                int k = Pour(kind, x + dx * r + nx * 3f, y + dy * r + ny * 3f, dx * s + vx, dy * s + vy, 0.75f + 0.25f * (float)_rng.NextDouble());
                Walk(ref Drops[k], x, y);
                Drops[k].VX = (dx * s + vx) * Dt; Drops[k].VY = (dy * s + vy) * Dt; Drops[k].Still = 0;
            }
        }

        /// <summary>A blast throws about what liquid is close.</summary>
        void BlastDrops(float x, float y, float radius)
        {
            float reach = radius * 1.35f + 12f;
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                float dx = d.X - x, dy = d.Y - y, l = (float)Math.Sqrt(dx * dx + dy * dy) + 0.01f;
                if (l > reach) continue;
                float k = (1f - l / reach) * 9f + 1.5f;
                d.VX += dx / l * k * (0.7f + 0.6f * (float)_rng.NextDouble()); d.VY += (dy / l * 0.8f + 0.55f) * k * (0.7f + 0.6f * (float)_rng.NextDouble());
                d.Still = 0;
            }
        }

        void RemoveDrop(int i)
        {
            float x = Drops[i].X, y = Drops[i].Y;
            Drops[i] = Drops[--DropCount];
            Drops[DropCount] = default;
            Rouse(x, y, Reach);
        }

        /// <summary>Wakes the drops around a point.</summary>
        void Rouse(float x, float y, float r)
        {
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (d.Still > 0 && (d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) < r * r) d.Still = 0;
            }
        }

        /// <summary>Is there much liquid still in the air or running fast?</summary>
        public bool Flowing
        {
            get
            {
                int fast = 0;
                for (int i = 0; i < DropCount; i++) if (Drops[i].Speed2 > 1.1f * 1.1f && ++fast > 5) return true;
                return false;
            }
        }

        // ---------------- motion ----------------

        void StepLiquid()
        {
            int n = DropCount;
            if (n == 0) return;
            float g = G * Dt * Dt;
            _dug.Add(GroundDirty);                              // what has changed since the last time
            bool dug = !_dug.IsEmpty;
            int awake = 0;
            for (int i = 0; i < n; i++)
            {
                ref var d = ref Drops[i];
                d.Life += Dt;
                _fromX[i] = d.X; _fromY[i] = d.Y;
                if (d.Still > 0 && Disturbed(ref d, dug)) d.Still = 0;
                if (d.Asleep) continue;
                awake++;
                if (d.On == OnWater) { d.VY *= 0.8f; d.VX = d.VX * 0.97f + Wind * 0.0006f; }
                else
                {
                    d.VY -= g;
                    if (d.On != InAir)
                    {
                        // It clings to walls and round corners, but hardly to a ceiling: there it gathers and falls.
                        float cling = d.NY < -0.4f ? 0.10f : 0.22f;
                        d.VX -= d.NX * g * cling * 3f; d.VY -= d.NY * g * cling * 3f;
                    }
                }
                float v2 = d.Speed2;
                if (v2 > Fastest * Fastest) { float k = Fastest / (float)Math.Sqrt(v2); d.VX *= k; d.VY *= k; }
                d.X += d.VX; d.Y += d.VY;
            }
            if (awake == 0) return;

            FindPairs(n);
            for (int p = 0; p < _pairs; p++)
            {
                int a = _pairA[p], b = _pairB[p]; float w = _pairW[p], w2 = w * w;
                float la = Drops[a].Left, lb = Drops[b].Left;      // what is nearly used up takes less room
                _dens[a] += w2 * lb; _dens[b] += w2 * la; _tight[a] += w2 * w * lb; _tight[b] += w2 * w * la;
            }
            for (int p = 0; p < _pairs; p++)
            {
                int a = _pairA[p], b = _pairB[p];
                ref var da = ref Drops[a]; ref var db = ref Drops[b];
                float w = _pairW[p];
                float pa = Stiff * (_dens[a] - Dense), pb = db.Asleep ? pa : Stiff * (_dens[b] - Dense);
                float na = Tight * _tight[a], nb = db.Asleep ? na : Tight * _tight[b];
                float push = ((pa + pb) * w + (na + nb) * w * w) * 0.25f;
                push = push > 2.5f ? 2.5f : push < -0.35f ? -0.35f : push;
                float vis = Thick(da.Kind) * w;
                float mx = _pairX[p] * push + (da.VX - db.VX) * vis, my = _pairY[p] * push + (da.VY - db.VY) * vis;
                _dx[a] -= mx; _dy[a] -= my;
                if (!db.Asleep) { _dx[b] += mx; _dy[b] += my; }
                else if (mx * mx + my * my > 0.3f * 0.3f) db.Still = 0;
            }

            float most = 3f;
            for (int i = 0; i < n; i++)
            {
                ref var d = ref Drops[i];
                if (d.Asleep) continue;
                float mx = _dx[i], my = _dy[i], l2 = mx * mx + my * my;
                if (l2 > most * most) { float k = most / (float)Math.Sqrt(l2); mx *= k; my *= k; l2 = most * most; }
                d.X += mx; d.Y += my;
                // Drops that are squeezed make room, but they do not shoot off like shrapnel.
                float x = _fromX[i], y = _fromY[i];
                if (l2 > Spring * Spring) { float k = 1f - Spring / (float)Math.Sqrt(l2); x += mx * k; y += my * k; }
                Walk(ref d, x, y);
            }
        }

        /// <summary>Has what this resting drop lies on moved, broken or been dug away?</summary>
        bool Disturbed(ref Drop d, bool dug)
        {
            if (d.On >= 0)
            {
                var b = Blocks[d.On];
                return b.Broken || b.Awake && b.Speed > 5f;
            }
            if (d.On == OnWater) return WaterMoving;
            return dug && d.X > _dug.XMin - 10 && d.X < _dug.XMax + 10 && d.Y > _dug.YMin - 10 && d.Y < _dug.YMax + 10;
        }

        /// <summary>Lists the pairs of drops that feel each other; at least one of the two is awake, the first one always.</summary>
        void FindPairs(int n)
        {
            for (int k = 0; k < _firstIn.Length; k++) _firstIn[k] = -1;
            for (int i = 0; i < n; i++)
            {
                int cx = (int)Math.Floor(Drops[i].X * (1f / Reach)), cy = (int)Math.Floor(Drops[i].Y * (1f / Reach));
                int cell = _cellOf[i] = Cell(cx, cy), k = Bucket(cell);
                _nextIn[i] = _firstIn[k]; _firstIn[k] = i;
                _dens[i] = _tight[i] = _dx[i] = _dy[i] = 0;
                if (!Drops[i].Asleep) Drops[i].Crowd = Drops[i].Above = 0;
            }
            _pairs = 0;
            for (int i = 0; i < n; i++)
            {
                ref var d = ref Drops[i];
                if (d.Asleep) continue;
                int cx = (int)Math.Floor(d.X * (1f / Reach)), cy = (int)Math.Floor(d.Y * (1f / Reach));
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int cell = Cell(cx + ox, cy + oy);
                        for (int j = _firstIn[Bucket(cell)]; j >= 0; j = _nextIn[j])
                        {
                            if (_cellOf[j] != cell || j == i) continue;
                            ref var e = ref Drops[j];
                            bool rests = e.Asleep;
                            if (!rests && j < i) continue;
                            float x = e.X - d.X, y = e.Y - d.Y, r2 = x * x + y * y;
                            if (r2 >= Reach * Reach) continue;
                            float r = (float)Math.Sqrt(r2);
                            if (r < 0.01f) { x = (i & 1) == 0 ? 0.01f : -0.01f; y = 0.01f; r = 0.0141f; }
                            if (_pairs == _pairA.Length)
                            {
                                int m = _pairs * 2;
                                Array.Resize(ref _pairA, m); Array.Resize(ref _pairB, m); Array.Resize(ref _pairW, m); Array.Resize(ref _pairX, m); Array.Resize(ref _pairY, m);
                            }
                            _pairA[_pairs] = i; _pairB[_pairs] = j; _pairW[_pairs] = 1f - r / Reach; _pairX[_pairs] = x / r; _pairY[_pairs] = y / r; _pairs++;
                            if (r > 11f) continue;
                            if (d.Crowd < 255) d.Crowd++;
                            if (y > Math.Abs(x) * 0.7f) d.Above++;
                            if (rests) continue;
                            if (e.Crowd < 255) e.Crowd++;
                            if (-y > Math.Abs(x) * 0.7f) e.Above++;
                        }
                    }
            }
        }
        static int Cell(int cx, int cy) => cx << 16 ^ (cy & 0xffff);
        static int Bucket(int cell) { unchecked { uint h = (uint)cell * 2654435761u; return (int)(h >> 22); } }

        /// <summary>Takes a drop from where it was to where it wants to be, along the surfaces in between.</summary>
        void Walk(ref Drop d, float x, float y)
        {
            float dx = d.X - x, dy = d.Y - y, x0 = x, y0 = y;
            int n = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / 4f));
            dx /= n; dy /= n;
            int on = InAir; float nx = 0, ny = 0;
            for (int k = 0; k < n; k++)
            {
                x += dx; y += dy;
                if (!Touch(ref x, ref y, out float tx, out float ty, out int what)) continue;
                on = what; nx = tx; ny = ty;
                float into = dx * nx + dy * ny;
                if (into < 0) { dx -= into * nx; dy -= into * ny; }
            }
            if (y < WaterLevel + 2f && d.Kind == Liquid.Oil && !Abyss) { y += Math.Min(1.5f, (WaterLevel + 2f - y) * 0.25f); if (on == InAir) { on = OnWater; nx = 0; ny = 1; } }
            float vx = x - x0, vy = y - y0;
            if (on != InAir && on != OnWater)
            {
                float ux = 0, uy = 0, rough = 1f;
                if (on >= 0) { var b = Blocks[on]; rough = Rough(b.Mat); if (b.Awake) { ux = (b.VX - b.W * (y - b.Y)) * Dt; uy = (b.VY + b.W * (x - b.X)) * Dt; } }
                float rx = vx - ux, ry = vy - uy, hit = d.VX * nx + d.VY * ny - ux * nx - uy * ny;
                float rn = rx * nx + ry * ny, tx = rx - rn * nx, ty = ry - rn * ny;
                float keep = 1f - Math.Min(0.4f, Drag(d.Kind) * rough * (Math.Abs(nx) > 0.75f ? 2.2f : 1f));
                rn = hit < -4f ? -hit * 0.16f : rn > 0.6f ? 0.6f : rn < 0 ? 0 : rn;
                vx = ux + tx * keep + rn * nx; vy = uy + ty * keep + rn * ny;
                if (hit < -2.2f && d.On == InAir && Splats.Count < 10) Splats.Add(new Splat { Kind = d.Kind, X = x, Y = y, Hard = -hit });
            }
            d.X = x; d.Y = y; d.VX = vx; d.VY = vy;
            if (on != InAir) { d.NX = nx; d.NY = ny; }
            d.On = on;
            if (vx * vx + vy * vy < 0.09f * 0.09f && (on != InAir || d.Crowd > 1)) { d.Still++; d.VX *= 0.5f; d.VY *= 0.5f; } else d.Still = 0;
        }

        /// <summary>Pushes a point out of what it is in or too close to. Gives the direction and what it was.</summary>
        bool Touch(ref float x, ref float y, out float nx, out float ny, out int what)
        {
            nx = ny = 0; what = InAir; bool any = false;
            var near = _grid.Around(x - Skin, y - Skin, x + Skin, y + Skin);
            int last = -1;
            while (near.Next(out int i))
            {
                if (i == last) continue;
                var b = Blocks[last = i];
                if (b.Broken || b.Background) continue;
                float cx = b.X - x, cy = b.Y - y, rr = b.Radius + Skin;
                if (cx * cx + cy * cy > rr * rr) continue;
                float dist = Distance(b, x, y, out float bx, out float by);
                if (dist >= Skin) continue;
                x += bx * (Skin - dist); y += by * (Skin - dist);
                nx += bx; ny += by; what = i; any = true;
            }
            if (Bank(x, y, out float deep, out float gx, out float gy))
            {
                x += gx * deep; y += gy * deep;
                nx += gx; ny += gy; if (!any) what = OnGround; any = true;
            }
            if (!any) return false;
            float l = (float)Math.Sqrt(nx * nx + ny * ny);
            if (l > 1e-3f) { nx /= l; ny /= l; } else { nx = 0; ny = 1; }
            return true;
        }

        // The cells of a small disc round a drop. The share of them that is earth tells how far away the surface is.
        const int Feel = 5;
        static readonly (sbyte x, sbyte y)[] Disc = MakeDisc();
        static (sbyte, sbyte)[] MakeDisc()
        {
            var l = new System.Collections.Generic.List<(sbyte, sbyte)>();
            for (int y = -Feel; y <= Feel; y++) for (int x = -Feel; x <= Feel; x++) if (x * x + y * y <= Feel * Feel + 1) l.Add(((sbyte)x, (sbyte)y));
            return l.ToArray();
        }

        /// <summary>Is a point in the ground or too close to it? How far it has to go, and which way.</summary>
        bool Bank(float x, float y, out float deep, out float nx, out float ny)
        {
            deep = nx = ny = 0;
            int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y), w = Mask.Width, h = Mask.Height;
            if (cy >= h + Feel) return false;
            var data = Mask.Data;
            bool Earth(int px, int py) { px = px < 0 ? 0 : px >= w ? w - 1 : px; return py < 0 || py < h && (data[py * w + px] & Mat.TypeMask) != 0; }
            if (!Earth(cx, cy) && !Earth(cx, cy - Feel) && !Earth(cx - Feel, cy) && !Earth(cx + Feel, cy) && !Earth(cx, cy + Feel) && !Earth(cx - 3, cy - 3) && !Earth(cx + 3, cy - 3)) return false;
            int solid = 0, sx = 0, sy = 0;
            foreach (var (ox, oy) in Disc) if (Earth(cx + ox, cy + oy)) { solid++; sx += ox; sy += oy; }
            if (solid == 0) return false;
            float share = solid / (float)Disc.Length, dist = Feel * (1f - 2f * share) * 0.86f;
            deep = Skin - dist;
            if (deep <= 0) return false;
            float l = (float)Math.Sqrt(sx * sx + sy * sy);
            if (l < 0.5f) { nx = 0; ny = 1; deep = Math.Min(deep, 3f); return true; }  // buried: up and out
            nx = -sx / l; ny = -sy / l;
            return true;
        }
    }
}
