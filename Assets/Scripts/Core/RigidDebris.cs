using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// Rigid bodies: building blocks that lost their support and loose lumps of ground. They fall,
    /// slide, tumble, knock into each other, take impact damage and are written back into the mask
    /// when they come to rest. Pure C# with no engine physics, so an authoritative host can run it.
    /// </summary>
    public sealed partial class World
    {
        public const int CrumbPixels = 60;      // smaller loose bits just turn into dust
        const float Restitution = 0.12f, Friction = 0.7f;
        const float ImpactSafe = 140f;          // impacts slower than this do no damage
        const float ImpactDamageK = 0.22f;
        const int MaxDebris = 220;
        const int PairHull = 160;               // hull points used against other bodies

        /// <summary>Makes a rigid body from loose pixels and adds it to the world (or dust if tiny).</summary>
        FallingIsland MakeRigid(Island isl, int generation, Block block = null)
        {
            if ((isl.Count < CrumbPixels && block == null) || isl.Count < 12 || Islands.Count >= MaxDebris)
            {
                NewIslands.Add(new FallingIsland { Island = isl, X = isl.OriginX + isl.Width * 0.5f, Y = isl.OriginY + isl.Height * 0.5f, Done = true });
                return null;
            }
            var f = new FallingIsland { Island = isl, Generation = generation, Block = block };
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
            int stride = Math.Max(1, hull.Count / 1500);
            for (int i = 0; i < hull.Count; i += stride) f.Hull.Add(hull[i]);
            int ps = Math.Max(1, (f.Hull.Count + PairHull - 1) / PairHull);
            for (int i = 0; i < f.Hull.Count; i += ps) f.PairHull.Add(f.Hull[i]);
            float density = block != null ? Materials.Density(block.Mat) : 1.5f;
            f.Mass = n * density;
            f.InvMass = 1f / f.Mass;
            f.InvInertia = (float)(1.0 / Math.Max(1.0, inertia * density));
            f.Radius = (float)Math.Sqrt(r2max) + 1f;
            f.X = isl.OriginX + f.Cx; f.Y = isl.OriginY + f.Cy;
            if (block != null) block.Body = f;
            Islands.Add(f); NewIslands.Add(f);
            return f;
        }

        /// <summary>Moves every body one tick: integrate, ground contacts, body-body contacts, damage, rest.</summary>
        void StepBodies()
        {
            if (Islands.Count == 0) return;
            int sub = 2;
            foreach (var f in Islands)
            {
                if (f.Done) continue;
                f.Age += Dt; f.Impact = 0; f.HitBlock = null; f.HitSpeed = 0;
                float speed = (float)Math.Sqrt(f.VX * f.VX + f.VY * f.VY) + Math.Abs(f.W) * f.Radius;
                sub = Math.Max(sub, Math.Min(8, (int)Math.Ceiling(speed * Dt / 3f)));
            }
            float h = Dt / sub;
            for (int s = 0; s < sub; s++)
            {
                foreach (var f in Islands)
                {
                    if (f.Done) continue;
                    f.VY -= Gravity * h;
                    f.X += f.VX * h; f.Y += f.VY * h; f.Angle += f.W * h;
                    float imp = Collide(f, out Block hit);
                    if (imp > f.Impact) f.Impact = imp;
                    if (hit != null && imp > f.HitSpeed) { f.HitSpeed = imp; f.HitBlock = hit; }
                }
                CollidePairs();
            }

            for (int i = 0; i < Islands.Count; i++)
            {
                var f = Islands[i];
                if (f.Done) continue;
                f.W *= 0.995f;
                if (f.Y + f.Radius < WaterLevel - 10)
                {
                    f.Done = true; f.Sunk = true;
                    if (f.Block != null) { f.Block.Broken = true; f.Block.Body = null; }
                    Splashes.Add(new SplashEvent { X = f.X, Size = Math.Min(4f, 1f + f.Island.Count / 4000f) });
                    continue;
                }
                if (f.X < -400 || f.X > Mask.Width + 400)
                {
                    f.Done = true; f.Sunk = true;
                    if (f.Block != null) { f.Block.Broken = true; f.Block.Body = null; }
                    continue;
                }
                PushMoles(f);
                ImpactDamage(f);
                if (f.Done) continue;

                // At rest when it has hardly moved over the last quarter second (contacts make the
                // velocity flicker, so judge by displacement).
                f.SleepTime += Dt;
                if (f.SleepTime >= 0.25f)
                {
                    float dx = f.X - f.RestX, dy = f.Y - f.RestY, da = f.Angle - f.RestAngle;
                    bool still = dx * dx + dy * dy < 3f * 3f && Math.Abs(da) * f.Radius < 3f;
                    f.RestX = f.X; f.RestY = f.Y; f.RestAngle = f.Angle; f.SleepTime = 0;
                    if (still && f.Age > 0.3f) { Bake(f); continue; }
                }
                if (f.Age > 9f) Bake(f);
            }
        }

        void ImpactDamage(FallingIsland f)
        {
            if (f.Block != null && f.Block.HitCooldown > 0) f.Block.HitCooldown -= Dt;
            float v = Math.Max(f.Impact, f.HitSpeed);
            if (v <= ImpactSafe) return;
            float e = (v - ImpactSafe) * ImpactDamageK;
            if (f.HitBlock != null && f.HitBlock != f.Block && !f.HitBlock.Broken && f.HitBlock.HitCooldown <= 0)
            {
                float k = Math.Min(1f, f.Mass / 3000f);
                DamageBlock(f.HitBlock, e * Materials.Fragility(f.HitBlock.Mat) * k);
                f.HitBlock.HitCooldown = 0.2f;
            }
            if (f.Block != null && f.Block.HitCooldown <= 0)
            {
                f.Block.HitCooldown = 0.2f;
                DamageBlock(f.Block, e * Materials.Fragility(f.Block.Mat));
            }
        }

        /// <summary>Resolves contacts with the mask. Returns the hardest impact speed and the block it hit.</summary>
        float Collide(FallingIsland f, out Block hitBlock)
        {
            hitBlock = null;
            float c = (float)Math.Cos(f.Angle), sn = (float)Math.Sin(f.Angle);
            var contacts = _contacts; contacts.Clear();
            float pushX = 0, pushY = 0;
            int hitOwner = 0;
            foreach (var (lx, ly) in f.Hull)
            {
                float rx = lx * c - ly * sn, ry = lx * sn + ly * c;
                float wx = f.X + rx, wy = f.Y + ry;
                int ix = (int)Math.Floor(wx), iy = (int)Math.Floor(wy);
                if (!Mask.Solid(ix, iy)) continue;
                if (Mask.Owner != null && hitOwner == 0) hitOwner = Mask.Owner[iy * Mask.Width + ix];
                Mask.Normal(wx, wy, 4, out float nx, out float ny);
                if (nx == 0 && ny == 0) { nx = 0; ny = 1; }
                int depth = 1;
                while (depth < 6 && Mask.Solid((int)Math.Floor(wx + nx * depth), (int)Math.Floor(wy + ny * depth))) depth++;
                pushX += nx * depth; pushY += ny * depth;
                contacts.Add((rx, ry, nx, ny));
            }
            if (contacts.Count == 0) return 0;
            if (hitOwner != 0) hitBlock = Blocks[hitOwner];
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

        // ---------------- body against body ----------------

        void CollidePairs()
        {
            int n = Islands.Count;
            for (int i = 0; i < n; i++)
            {
                var a = Islands[i];
                if (a.Done) continue;
                for (int j = i + 1; j < n; j++)
                {
                    var b = Islands[j];
                    if (b.Done) continue;
                    float dx = b.X - a.X, dy = b.Y - a.Y, r = a.Radius + b.Radius;
                    if (dx * dx + dy * dy > r * r) continue;
                    CollideInto(a, b);
                    CollideInto(b, a);
                }
            }
        }

        /// <summary>Hull points of a that are inside b push the two apart.</summary>
        void CollideInto(FallingIsland a, FallingIsland b)
        {
            float ca = (float)Math.Cos(a.Angle), sa = (float)Math.Sin(a.Angle);
            float cb = (float)Math.Cos(b.Angle), sb = (float)Math.Sin(b.Angle);
            float pushX = 0, pushY = 0; int count = 0;
            var contacts = _contacts; contacts.Clear();
            foreach (var (lx, ly) in a.PairHull)
            {
                float wx = a.X + lx * ca - ly * sa, wy = a.Y + lx * sa + ly * ca;
                int li = LocalIndex(b, cb, sb, wx, wy);
                if (li < 0 || !Mat.IsSolid(b.Island.Pixels[li])) continue;
                // Normal of b's surface at this point, in world space, pointing out of b.
                float bx = (wx - b.X) * cb + (wy - b.Y) * sb + b.Cx, by = -(wx - b.X) * sb + (wy - b.Y) * cb + b.Cy;
                LocalNormal(b.Island, bx, by, 3, out float lnx, out float lny);
                float nx = lnx * cb - lny * sb, ny = lnx * sb + lny * cb;
                pushX += nx; pushY += ny; count++;
                contacts.Add((wx, wy, nx, ny));
            }
            if (count == 0) return;
            float tot = a.InvMass + b.InvMass;
            // Separate (shared by mass).
            float pl = (float)Math.Sqrt(pushX * pushX + pushY * pushY);
            if (pl > 1e-3f)
            {
                float d = Math.Min(2f, 0.6f + count * 0.05f);
                float ux = pushX / pl * d, uy = pushY / pl * d;
                a.X += ux * a.InvMass / tot; a.Y += uy * a.InvMass / tot;
                b.X -= ux * b.InvMass / tot; b.Y -= uy * b.InvMass / tot;
            }
            int step = Math.Max(1, contacts.Count / 12);
            for (int i = 0; i < contacts.Count; i += step)
            {
                var (wx, wy, nx, ny) = contacts[i];
                float rax = wx - a.X, ray = wy - a.Y, rbx = wx - b.X, rby = wy - b.Y;
                float vax = a.VX - a.W * ray, vay = a.VY + a.W * rax;
                float vbx = b.VX - b.W * rby, vby = b.VY + b.W * rbx;
                float rvx = vax - vbx, rvy = vay - vby;
                float vn = rvx * nx + rvy * ny;
                if (vn >= 0) continue;
                float ran = rax * ny - ray * nx, rbn = rbx * ny - rby * nx;
                float denom = a.InvMass + b.InvMass + ran * ran * a.InvInertia + rbn * rbn * b.InvInertia;
                float e = vn < -120f ? Restitution : 0f;
                float jn = -(1 + e) * vn / denom;
                if (-vn > a.Impact) a.Impact = -vn;
                if (-vn > b.Impact) b.Impact = -vn;
                if (b.Block != null && -vn > a.HitSpeed) { a.HitSpeed = -vn; a.HitBlock = b.Block; }
                if (a.Block != null && -vn > b.HitSpeed) { b.HitSpeed = -vn; b.HitBlock = a.Block; }
                Apply(a, b, rax, ray, rbx, rby, nx * jn, ny * jn);
                // Friction.
                float tx = -ny, ty = nx;
                vax = a.VX - a.W * ray; vay = a.VY + a.W * rax; vbx = b.VX - b.W * rby; vby = b.VY + b.W * rbx;
                float vt = (vax - vbx) * tx + (vay - vby) * ty;
                float rat = rax * ty - ray * tx, rbt = rbx * ty - rby * tx;
                float jt = -vt / (a.InvMass + b.InvMass + rat * rat * a.InvInertia + rbt * rbt * b.InvInertia);
                float maxF = Friction * jn;
                if (jt > maxF) jt = maxF; else if (jt < -maxF) jt = -maxF;
                Apply(a, b, rax, ray, rbx, rby, tx * jt, ty * jt);
            }
        }

        static void Apply(FallingIsland a, FallingIsland b, float rax, float ray, float rbx, float rby, float jx, float jy)
        {
            a.VX += jx * a.InvMass; a.VY += jy * a.InvMass; a.W += (rax * jy - ray * jx) * a.InvInertia;
            b.VX -= jx * b.InvMass; b.VY -= jy * b.InvMass; b.W -= (rbx * jy - rby * jx) * b.InvInertia;
        }

        static void LocalNormal(Island isl, float lx, float ly, int r, out float nx, out float ny)
        {
            int cx = (int)Math.Floor(lx), cy = (int)Math.Floor(ly);
            float sx = 0, sy = 0;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    bool solid = x >= 0 && y >= 0 && x < isl.Width && y < isl.Height && Mat.IsSolid(isl.Pixels[y * isl.Width + x]);
                    if (solid) { sx -= dx; sy -= dy; }
                }
            float len = (float)Math.Sqrt(sx * sx + sy * sy);
            if (len < 1e-4f)
            {   // Deep inside: push away from the centre.
                sx = lx - isl.Width * 0.5f; sy = ly - isl.Height * 0.5f;
                len = (float)Math.Sqrt(sx * sx + sy * sy);
                if (len < 1e-4f) { nx = 0; ny = 1; return; }
            }
            nx = sx / len; ny = sy / len;
        }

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

        /// <summary>Writes the piece back into the mask at its current pose (as the same block, if it is one).</summary>
        void Bake(FallingIsland f)
        {
            float c = (float)Math.Cos(f.Angle), sn = (float)Math.Sin(f.Angle);
            int r = (int)Math.Ceiling(f.Radius) + 2;
            int x0 = (int)f.X - r, x1 = (int)f.X + r, y0 = (int)f.Y - r, y1 = (int)f.Y + r;
            var dirty = DirtyRect.Empty;
            var px = f.Island.Pixels;
            var b = f.Block;
            ushort id = (ushort)(b?.Id ?? 0);
            for (int y = Math.Max(0, y0); y <= Math.Min(Mask.Height - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(Mask.Width - 1, x1); x++)
                {
                    int li = LocalIndex(f, c, sn, x + 0.5f, y + 0.5f);
                    if (li < 0) continue;
                    byte v = px[li];
                    if (!Mat.IsSolid(v)) continue;
                    int i = y * Mask.Width + x;
                    if (Mat.IsSolid(Mask.Data[i])) continue;
                    Mask.Data[i] = v;
                    if (Mask.Owner != null) Mask.Owner[i] = id;
                    if (b != null) b.Pixels.Add(i);
                    dirty.Add(x, y);
                }
            Dirty.Add(dirty);
            f.Done = true;
            if (b != null)
            {
                b.Body = null; b.Rubble = true;
                RefreshBounds(b);
                _structureDirty = true;
            }
            LandedIslands.Add(f);
            foreach (var m in Moles) Unstick(m);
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
                    int dmg = (int)Math.Min(40f, v / 12f * Math.Min(1f, 0.3f + f.Mass / 4000f));
                    Hurt(m, dmg);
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
