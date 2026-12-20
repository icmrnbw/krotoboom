using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// Rigid-body debris: pieces of terrain that come loose fall, slide, tumble and shatter
    /// against the terrain mask, push moles around, and are baked back into the mask at rest.
    /// Pure C# with no engine physics, so the same code can run on an authoritative host.
    /// </summary>
    public sealed partial class World
    {
        public const int CrumbPixels = 150;     // smaller loose bits just turn into dust
        const float Restitution = 0.15f, Friction = 0.65f;
        const float ShatterSpeed = 230f;        // impact speed that breaks a big piece
        const int ShatterMinPixels = 700;
        const int MaxDebris = 48;

        /// <summary>Makes a rigid body from a detached island and adds it to the world (or dust if tiny).</summary>
        FallingIsland MakeRigid(Island isl, int generation)
        {
            if (isl.Count < CrumbPixels || Islands.Count >= MaxDebris)
            {
                NewIslands.Add(new FallingIsland { Island = isl, X = isl.OriginX + isl.Width * 0.5f, Y = isl.OriginY + isl.Height * 0.5f, Done = true });
                return null;
            }
            var f = new FallingIsland { Island = isl, Generation = generation };
            double sx = 0, sy = 0; int n = 0;
            int w = isl.Width, h = isl.Height;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (Mat.IsSolid(isl.Pixels[y * w + x])) { sx += x + 0.5; sy += y + 0.5; n++; }
            f.Cx = (float)(sx / n); f.Cy = (float)(sy / n);
            double inertia = 0; float r2max = 0;
            var hull = new List<(float, float)>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!Mat.IsSolid(isl.Pixels[y * w + x])) continue;
                    float rx = x + 0.5f - f.Cx, ry = y + 0.5f - f.Cy;
                    float r2 = rx * rx + ry * ry;
                    inertia += r2;
                    if (r2 > r2max) r2max = r2;
                    bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1
                        || !Mat.IsSolid(isl.Pixels[y * w + x - 1]) || !Mat.IsSolid(isl.Pixels[y * w + x + 1])
                        || !Mat.IsSolid(isl.Pixels[(y - 1) * w + x]) || !Mat.IsSolid(isl.Pixels[(y + 1) * w + x]);
                    if (edge) hull.Add((rx, ry));
                }
            // Keep contact tests cheap on huge pieces.
            int stride = Math.Max(1, hull.Count / 1500);
            for (int i = 0; i < hull.Count; i += stride) f.Hull.Add(hull[i]);
            f.InvMass = 1f / n;
            f.InvInertia = (float)(1.0 / Math.Max(1.0, inertia));
            f.Radius = (float)Math.Sqrt(r2max) + 1f;
            f.X = isl.OriginX + f.Cx; f.Y = isl.OriginY + f.Cy;
            Islands.Add(f); NewIslands.Add(f);
            return f;
        }

        void StepIsland(FallingIsland f)
        {
            if (f.Done) return;
            f.Age += Dt;
            float speed = (float)Math.Sqrt(f.VX * f.VX + f.VY * f.VY) + Math.Abs(f.W) * f.Radius;
            int sub = Math.Max(2, Math.Min(8, (int)Math.Ceiling(speed * Dt / 3f)));
            float h = Dt / sub;
            float impact = 0;
            for (int s = 0; s < sub && !f.Done; s++)
            {
                f.VY -= Gravity * h;
                f.X += f.VX * h; f.Y += f.VY * h; f.Angle += f.W * h;
                impact = Math.Max(impact, Collide(f));
            }
            f.W *= 0.995f;

            if (f.Y + f.Radius < WaterLevel - 10)
            {
                f.Done = true; f.Sunk = true;
                Splashes.Add(new SplashEvent { X = f.X, Size = Math.Min(4f, 1f + f.Island.Count / 4000f) });
                return;
            }
            if (f.X < -400 || f.X > Mask.Width + 400) { f.Done = true; f.Sunk = true; return; }

            PushMoles(f);

            if (impact > ShatterSpeed && f.Island.Count >= ShatterMinPixels && f.Generation < 2 && Islands.Count < MaxDebris - 6)
            {
                Shatter(f, impact);
                return;
            }

            // At rest when it has hardly moved over the last quarter second (contacts make the
            // velocity flicker, so judge by displacement).
            f.SleepTime += Dt;
            if (f.SleepTime >= 0.25f)
            {
                float dx = f.X - f.RestX, dy = f.Y - f.RestY, da = f.Angle - f.RestAngle;
                bool still = dx * dx + dy * dy < 3f * 3f && Math.Abs(da) * f.Radius < 3f;
                f.RestX = f.X; f.RestY = f.Y; f.RestAngle = f.Angle; f.SleepTime = 0;
                if (still && f.Age > 0.3f) { Bake(f); return; }
            }
            if (f.Age > 9f) Bake(f);
        }

        /// <summary>Resolves contacts with the terrain. Returns the hardest impact speed.</summary>
        float Collide(FallingIsland f)
        {
            float c = (float)Math.Cos(f.Angle), sn = (float)Math.Sin(f.Angle);
            var contacts = _contacts; contacts.Clear();
            float pushX = 0, pushY = 0;
            foreach (var (lx, ly) in f.Hull)
            {
                float rx = lx * c - ly * sn, ry = lx * sn + ly * c;
                float wx = f.X + rx, wy = f.Y + ry;
                int ix = (int)Math.Floor(wx), iy = (int)Math.Floor(wy);
                if (!Mask.Solid(ix, iy)) continue;
                Mask.Normal(wx, wy, 4, out float nx, out float ny);
                if (nx == 0 && ny == 0) { nx = 0; ny = 1; }
                int depth = 1;
                while (depth < 6 && Mask.Solid((int)Math.Floor(wx + nx * depth), (int)Math.Floor(wy + ny * depth))) depth++;
                pushX += nx * depth; pushY += ny * depth;
                contacts.Add((rx, ry, nx, ny));
            }
            if (contacts.Count == 0) return 0;
            // Rolling/scraping losses so resting pieces settle instead of creeping.
            f.W *= 0.97f; f.VX *= 0.995f;

            // Push out of the ground (averaged, so a few deep pixels don't launch it).
            float k = 0.5f / contacts.Count;
            float px = pushX * k, py = pushY * k;
            float pl = (float)Math.Sqrt(px * px + py * py);
            if (pl > 4f) { px *= 4f / pl; py *= 4f / pl; }
            f.X += px; f.Y += py;

            float impact = 0;
            int step = Math.Max(1, contacts.Count / 24);
            for (int it = 0; it < 3; it++)
                for (int i = it % step; i < contacts.Count; i += step)
                {
                    var (rx, ry, nx, ny) = contacts[i];
                    float vx = f.VX - f.W * ry, vy = f.VY + f.W * rx;
                    float vn = vx * nx + vy * ny;
                    if (vn >= 0) continue;
                    if (it == 0) impact = Math.Max(impact, -vn);
                    float rn = rx * ny - ry * nx;
                    float e = vn < -120f ? Restitution : 0f;
                    float j = -(1 + e) * vn / (f.InvMass + rn * rn * f.InvInertia);
                    f.VX += j * nx * f.InvMass; f.VY += j * ny * f.InvMass; f.W += rn * j * f.InvInertia;

                    // Friction along the surface.
                    float tx = -ny, ty = nx;
                    vx = f.VX - f.W * ry; vy = f.VY + f.W * rx;
                    float vt = vx * tx + vy * ty;
                    float rt = rx * ty - ry * tx;
                    float jt = -vt / (f.InvMass + rt * rt * f.InvInertia);
                    float maxF = Friction * j;
                    if (jt > maxF) jt = maxF; else if (jt < -maxF) jt = -maxF;
                    f.VX += jt * tx * f.InvMass; f.VY += jt * ty * f.InvMass; f.W += rt * jt * f.InvInertia;
                }
            return impact;
        }

        /// <summary>Pieces that broke apart this tick (for dust and sound).</summary>
        public readonly List<FallingIsland> Shattered = new List<FallingIsland>();

        readonly List<(float rx, float ry, float nx, float ny)> _contacts = new List<(float, float, float, float)>();

        /// <summary>World point → island pixel (or -1 if outside).</summary>
        static int LocalIndex(FallingIsland f, float c, float sn, float wx, float wy)
        {
            float dx = wx - f.X, dy = wy - f.Y;
            float lx = dx * c + dy * sn + f.Cx, ly = -dx * sn + dy * c + f.Cy;
            int ix = (int)Math.Floor(lx), iy = (int)Math.Floor(ly);
            if (ix < 0 || iy < 0 || ix >= f.Island.Width || iy >= f.Island.Height) return -1;
            return iy * f.Island.Width + ix;
        }

        /// <summary>Writes the piece back into the terrain at its current pose.</summary>
        void Bake(FallingIsland f)
        {
            float c = (float)Math.Cos(f.Angle), sn = (float)Math.Sin(f.Angle);
            int r = (int)Math.Ceiling(f.Radius) + 2;
            int x0 = (int)f.X - r, x1 = (int)f.X + r, y0 = (int)f.Y - r, y1 = (int)f.Y + r;
            var dirty = DirtyRect.Empty;
            var px = f.Island.Pixels;
            for (int y = Math.Max(0, y0); y <= Math.Min(Mask.Height - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(Mask.Width - 1, x1); x++)
                {
                    int li = LocalIndex(f, c, sn, x + 0.5f, y + 0.5f);
                    if (li < 0) continue;
                    byte v = px[li];
                    if (v == Mat.Air) continue;
                    int i = y * Mask.Width + x;
                    if (Mat.IsSolid(v)) { if (!Mat.IsSolid(Mask.Data[i])) Mask.Data[i] = v; }
                    else if (Mask.Data[i] == Mat.Air) Mask.Data[i] = v;
                    dirty.Add(x, y);
                }
            Dirty.Add(dirty);
            f.Done = true;
            LandedIslands.Add(f);
            foreach (var m in Moles) Unstick(m);
        }

        /// <summary>Breaks a piece into chunks around random seeds; tiny ones become dust.</summary>
        void Shatter(FallingIsland f, float impact)
        {
            var isl = f.Island;
            int w = isl.Width, h = isl.Height;
            int pieces = Math.Max(3, Math.Min(12, isl.Count / 1500));
            var rng = new Random(Tick * 7919 + isl.Count);
            var seeds = new (float x, float y)[pieces];
            for (int i = 0; i < pieces; i++)
            {
                // Seeds on solid pixels so no piece is empty.
                for (int tries = 0; tries < 50; tries++)
                {
                    int x = rng.Next(w), y = rng.Next(h);
                    seeds[i] = (x, y);
                    if (Mat.IsSolid(isl.Pixels[y * w + x])) break;
                }
            }
            var owner = new int[w * h];
            var minX = new int[pieces]; var minY = new int[pieces]; var maxX = new int[pieces]; var maxY = new int[pieces];
            for (int i = 0; i < pieces; i++) { minX[i] = minY[i] = int.MaxValue; maxX[i] = maxY[i] = int.MinValue; }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (isl.Pixels[idx] == Mat.Air) { owner[idx] = -1; continue; }
                    int best = 0; float bd = float.MaxValue;
                    for (int i = 0; i < pieces; i++)
                    {
                        float dx = x - seeds[i].x, dy = y - seeds[i].y, d = dx * dx + dy * dy;
                        if (d < bd) { bd = d; best = i; }
                    }
                    owner[idx] = best;
                    if (x < minX[best]) minX[best] = x; if (x > maxX[best]) maxX[best] = x;
                    if (y < minY[best]) minY[best] = y; if (y > maxY[best]) maxY[best] = y;
                }

            float c = (float)Math.Cos(f.Angle), sn = (float)Math.Sin(f.Angle);
            f.Done = true;
            for (int i = 0; i < pieces; i++)
            {
                if (maxX[i] < minX[i]) continue;
                var part = new Island { Width = maxX[i] - minX[i] + 1, Height = maxY[i] - minY[i] + 1 };
                part.Pixels = new byte[part.Width * part.Height];
                int solid = 0;
                for (int y = minY[i]; y <= maxY[i]; y++)
                    for (int x = minX[i]; x <= maxX[i]; x++)
                    {
                        int idx = y * w + x;
                        if (owner[idx] != i) continue;
                        byte v = isl.Pixels[idx];
                        part.Pixels[(y - minY[i]) * part.Width + (x - minX[i])] = v;
                        if (Mat.IsSolid(v)) solid++;
                    }
                part.Count = solid;
                // Where this chunk sits in the world (rotated with the parent).
                float lcx = (minX[i] + maxX[i] + 1) * 0.5f - f.Cx, lcy = (minY[i] + maxY[i] + 1) * 0.5f - f.Cy;
                float wcx = f.X + lcx * c - lcy * sn, wcy = f.Y + lcx * sn + lcy * c;
                part.OriginX = (int)(wcx - part.Width * 0.5f); part.OriginY = (int)(wcy - part.Height * 0.5f);
                var g = MakeRigid(part, f.Generation + 1);
                if (g == null) continue;
                // MakeRigid places it unrotated at the origin; put it at the parent's pose instead.
                float gx = minX[i] + g.Cx - f.Cx, gy = minY[i] + g.Cy - f.Cy;
                g.X = f.X + gx * c - gy * sn; g.Y = f.Y + gx * sn + gy * c;
                g.Angle = f.Angle;
                float rx = g.X - f.X, ry = g.Y - f.Y;
                float rl = (float)Math.Sqrt(rx * rx + ry * ry) + 1f;
                float burst = Math.Min(140f, impact * 0.35f);
                g.VX = f.VX - f.W * ry + rx / rl * burst * (float)(0.5 + rng.NextDouble());
                g.VY = f.VY + f.W * rx + ry / rl * burst * (float)(0.5 + rng.NextDouble()) + 40f;
                g.W = f.W + (float)(rng.NextDouble() - 0.5) * 3f;
            }
            Shattered.Add(f);
        }

        /// <summary>Moving debris shoves and hurts moles it runs into.</summary>
        void PushMoles(FallingIsland f)
        {
            float c = (float)Math.Cos(f.Angle), sn = (float)Math.Sin(f.Angle);
            foreach (var m in Moles)
            {
                if (m.Drowned) continue;
                float dx = m.X - f.X, dy = m.CenterY - f.Y;
                float reach = f.Radius + Mole.H;
                if (dx * dx + dy * dy > reach * reach) continue;
                bool overlap = false;
                for (int y = 0; y < Mole.H && !overlap; y += 3)
                    for (int x = -Mole.HalfW; x <= Mole.HalfW && !overlap; x += 3)
                    {
                        int li = LocalIndex(f, c, sn, m.X + x, m.Y + y);
                        if (li >= 0 && Mat.IsSolid(f.Island.Pixels[li])) overlap = true;
                    }
                if (!overlap) continue;
                float rx = m.X - f.X, ry = m.CenterY - f.Y;
                float vx = f.VX - f.W * ry, vy = f.VY + f.W * rx;
                float v = (float)Math.Sqrt(vx * vx + vy * vy);
                if (v > 110f && f.Crushed.Add(m.Id))
                {
                    Hurt(m, Math.Min(40, (int)(v / 12f)));
                    m.Knocked = true; m.Grounded = false; m.FallStartY = m.Y;
                    m.VX = vx * 0.9f + (rx >= 0 ? 70f : -70f);
                    m.VY = Math.Max(vy, 0) + 160f;
                }
                else
                {
                    // Gently squeezed out (upwards if there is room, else sideways).
                    if (!BoxHit(m.X, m.Y + 2)) m.Y += 2;
                    else m.X += rx >= 0 ? 2 : -2;
                    if (m.Grounded) { m.Grounded = false; m.FallStartY = m.Y; }
                }
            }
        }
    }
}
