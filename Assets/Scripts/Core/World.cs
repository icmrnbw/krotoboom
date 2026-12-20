using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    public enum WeaponType { Rocket = 0, Grenade = 1, Skip = 2 }

    public sealed class Mole
    {
        public int Id, Team;
        public string Name;
        public float X, Y;          // feet centre
        public float VX, VY;
        public int Hp = 100;
        public bool Alive = true, Drowned;
        public bool Grounded;
        public bool Knocked;        // flying from an explosion: bounces, can't walk
        public int Facing = 1;
        public float FallStartY;
        public float WalkAcc;
        public bool WalkingThisTick;
        public float StillTime;

        public const int HalfW = 6, H = 22;
        public float CenterY => Y + H * 0.5f;
    }

    public sealed class Projectile
    {
        public WeaponType Type;
        public float X, Y, VX, VY;
        public float Fuse;          // seconds, grenades
        public float Age;
        public int OwnerId;
        public bool Dead;
        public float Angle;
    }

    public sealed class FallingIsland
    {
        public Island Island;
        public int X, Y;            // current origin
        public float VY, Acc;
        public bool Done, Sunk;
        public readonly List<int> Edge = new List<int>(); // index into pixels: pixels with empty below
        public readonly HashSet<int> Crushed = new HashSet<int>();
    }

    public struct ExplosionEvent { public float X, Y, Radius; public int Damage; }
    public struct DamageEvent { public int MoleId; public int Amount; }
    public struct SplashEvent { public float X; public float Size; }

    /// <summary>
    /// The game simulation: terrain, moles, projectiles and falling islands at a fixed 60 ticks/s.
    /// No UnityEngine dependency. (Prototype uses floats; the plan is fixed-point for online.)
    /// </summary>
    public sealed class World
    {
        public const float Dt = 1f / 60f;
        public const float Gravity = 620f;
        public const float WalkSpeed = 70f;
        public const int StepUp = 6;
        public const float WindAccel = 14f;

        public readonly TerrainMask Mask;
        public readonly int WaterLevel;
        public readonly List<Mole> Moles = new List<Mole>();
        public readonly List<Projectile> Projectiles = new List<Projectile>();
        public readonly List<FallingIsland> Islands = new List<FallingIsland>();
        public float Wind;          // -10..10
        public int Tick;

        // Events for the presentation layer, cleared by the consumer.
        public readonly List<ExplosionEvent> Explosions = new List<ExplosionEvent>();
        public readonly List<DamageEvent> Damages = new List<DamageEvent>();
        public readonly List<SplashEvent> Splashes = new List<SplashEvent>();
        public readonly List<FallingIsland> NewIslands = new List<FallingIsland>();
        public readonly List<FallingIsland> LandedIslands = new List<FallingIsland>();
        public readonly List<Projectile> Bounces = new List<Projectile>();
        public DirtyRect Dirty = DirtyRect.Empty;

        public World(TerrainMask mask, int waterLevel)
        {
            Mask = mask; WaterLevel = waterLevel;
        }

        public Mole AddMole(int team, string name, float x, float y)
        {
            var m = new Mole { Id = Moles.Count, Team = team, Name = name, X = x, Y = y, FallStartY = y, Facing = team == 0 ? 1 : -1 };
            Moles.Add(m);
            Unstick(m);
            return m;
        }

        // ---------------- tick ----------------

        /// <param name="active">Mole controlled this tick (may be null).</param>
        /// <param name="walkDir">-1, 0, 1</param>
        public void Step(Mole active, int walkDir, bool jump, bool backflip)
        {
            Tick++;
            foreach (var m in Moles)
            {
                int dir = m == active ? walkDir : 0;
                StepMole(m, dir, m == active && jump, m == active && backflip);
            }
            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                StepProjectile(Projectiles[i]);
                if (Projectiles[i].Dead) Projectiles.RemoveAt(i);
            }
            for (int i = Islands.Count - 1; i >= 0; i--)
            {
                StepIsland(Islands[i]);
                if (Islands[i].Done) Islands.RemoveAt(i);
            }
        }

        public bool IsSettled()
        {
            if (Projectiles.Count > 0 || Islands.Count > 0) return false;
            foreach (var m in Moles)
            {
                if (!m.Alive && m.Drowned) continue;
                if (!m.Grounded || m.Knocked) return false;
            }
            return true;
        }

        // ---------------- moles ----------------

        /// <summary>
        /// Mole collision box. Wood (stairs) only counts at the feet row, so moles walk up stairs
        /// but pass under and jump through them; nothing can get boxed in beneath a staircase.
        /// </summary>
        bool BoxHit(float x, float y, bool woodAtFeet = true)
        {
            int xi = (int)Math.Round(x), yi = (int)Math.Round(y);
            for (int py = yi; py <= yi + Mole.H - 1; py++)
                for (int px = xi - Mole.HalfW; px <= xi + Mole.HalfW; px++)
                {
                    if (!Mask.InBounds(px, py)) continue;
                    byte t = Mat.Type(Mask.Data[py * Mask.Width + px]);
                    if (t == Mat.Air) continue;
                    if (t == Mat.Wood && (py != yi || !woodAtFeet)) continue;
                    return true;
                }
            return false;
        }

        // Must agree exactly with the landing test in StepMole, otherwise a mole on a ledge
        // flips between "landed" and "falling" every tick and the turn never settles.
        bool GroundBelow(Mole m) => BoxHit(m.X, m.Y - 1);

        void StepMole(Mole m, int dir, bool jump, bool backflip)
        {
            if (m.Drowned) return;
            m.WalkingThisTick = false;

            if (m.Grounded && !m.Knocked)
            {
                if (!GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y; }
                else if (m.Alive && (jump || backflip))
                {
                    m.Grounded = false; m.FallStartY = m.Y;
                    if (backflip) { m.VX = -m.Facing * 45f; m.VY = 290f; }
                    else { m.VX = m.Facing * 110f; m.VY = 215f; }
                }
                else if (m.Alive && dir != 0)
                {
                    m.Facing = dir;
                    m.WalkAcc += dir * WalkSpeed * Dt;
                    while (Math.Abs(m.WalkAcc) >= 1f)
                    {
                        int s = Math.Sign(m.WalkAcc); m.WalkAcc -= s;
                        if (!WalkStep(m, s)) { m.WalkAcc = 0; break; }
                        m.WalkingThisTick = true;
                        if (!m.Grounded) break;
                    }
                }
                if (m.Grounded) { m.VX = 0; m.VY = 0; }
            }

            if (!m.Grounded)
            {
                m.VY -= Gravity * Dt;
                if (m.VY < -900f) m.VY = -900f;
                float dx = m.VX * Dt, dy = m.VY * Dt;
                int n = (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)));
                if (n < 1) n = 1;
                float sx = dx / n, sy = dy / n;
                for (int i = 0; i < n; i++)
                {
                    if (sx != 0)
                    {
                        if (!BoxHit(m.X + sx, m.Y)) m.X += sx;
                        else if (!BoxHit(m.X + sx, m.Y + 2)) { m.X += sx; m.Y += 2; }
                        else { m.VX = m.Knocked ? -m.VX * 0.35f : 0; sx = m.Knocked ? -sx * 0.35f : 0; }
                    }
                    if (sy != 0)
                    {
                        if ((int)Math.Round(m.Y + sy) == (int)Math.Round(m.Y) || !BoxHit(m.X, m.Y + sy, woodAtFeet: sy < 0)) m.Y += sy;
                        else if (sy < 0)
                        {
                            float speed = (float)Math.Sqrt(m.VX * m.VX + m.VY * m.VY);
                            if (m.Knocked && speed > 170f)
                            {
                                m.VY = -m.VY * 0.3f; m.VX *= 0.55f; sy = -sy * 0.3f; sx *= 0.55f;
                            }
                            else { Land(m); break; }
                        }
                        else { m.VY = 0; sy = 0; }
                    }
                }
                if (m.Y > m.FallStartY) m.FallStartY = m.Y;
            }

            // Water and map edges.
            if (m.Y < WaterLevel - 6 || m.X < -50 || m.X > Mask.Width + 50)
            {
                if (m.Y < WaterLevel - 6) Splashes.Add(new SplashEvent { X = m.X, Size = 1f });
                Kill(m, drowned: true);
            }

            float v = Math.Abs(m.VX) + Math.Abs(m.VY);
            m.StillTime = (m.Grounded && v < 1f) ? m.StillTime + Dt : 0;
        }

        bool WalkStep(Mole m, int s)
        {
            float nx = m.X + s;
            for (int up = 0; up <= StepUp; up++)
            {
                if (!BoxHit(nx, m.Y + up))
                {
                    m.X = nx; m.Y += up;
                    // Follow the slope down.
                    int down = 0;
                    while (down < StepUp && !GroundBelow(m)) { m.Y -= 1; down++; }
                    if (!GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y + down; m.VX = s * WalkSpeed * 0.6f; m.VY = 0; }
                    return true;
                }
            }
            return false;
        }

        void Land(Mole m)
        {
            float fall = m.FallStartY - m.Y;
            m.Grounded = true; m.Knocked = false; m.VX = 0; m.VY = 0;
            m.Y = (float)Math.Round(m.Y);
            float heights = fall / 24f;
            if (heights > 4f) Hurt(m, (int)(heights * 2f));
            m.FallStartY = m.Y;
        }

        public void Hurt(Mole m, int dmg)
        {
            if (!m.Alive || dmg <= 0) return;
            m.Hp -= dmg;
            if (m.Hp < 0) m.Hp = 0;
            Damages.Add(new DamageEvent { MoleId = m.Id, Amount = dmg });
        }

        public void Kill(Mole m, bool drowned)
        {
            if (drowned) { m.Drowned = true; m.Grounded = true; m.VX = m.VY = 0; }
            if (m.Alive && m.Hp > 0 && drowned) Damages.Add(new DamageEvent { MoleId = m.Id, Amount = m.Hp });
            m.Alive = false; m.Hp = 0;
        }

        /// <summary>Pushes a mole out of solid terrain (after islands land or at spawn).</summary>
        public void Unstick(Mole m)
        {
            if (m.Drowned || !BoxHit(m.X, m.Y)) return;
            for (int d = 1; d <= 60; d++)
            {
                if (!BoxHit(m.X, m.Y + d)) { m.Y += d; return; }
                if (d <= 30 && !BoxHit(m.X - d, m.Y)) { m.X -= d; return; }
                if (d <= 30 && !BoxHit(m.X + d, m.Y)) { m.X += d; return; }
            }
        }

        // ---------------- weapons ----------------

        public Projectile Fire(Mole shooter, WeaponType type, float angle, float power, float fuse)
        {
            var p = MakeProjectile(shooter, type, angle, power, fuse);
            Projectiles.Add(p);
            return p;
        }

        public const int RocketRadius = 60, RocketDamage = 50, GrenadeRadius = 55, GrenadeDamage = 45;

        public static Projectile MakeProjectile(Mole shooter, WeaponType type, float angle, float power, float fuse)
        {
            // power 0..1
            float speed = type == WeaponType.Rocket ? 120f + power * 830f : 100f + power * 620f;
            float cx = shooter.X, cy = shooter.CenterY + 2;
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            var p = new Projectile
            {
                Type = type, X = cx + dx * 14f, Y = cy + dy * 14f, VX = dx * speed, VY = dy * speed,
                Fuse = fuse, OwnerId = shooter.Id, Angle = angle
            };
            return p;
        }

        /// <summary>
        /// Flies a shot through the current world without changing anything (for the bot).
        /// Returns true and the blast centre if it explodes; false if it drowns or leaves the map.
        /// </summary>
        public bool SimulateShot(Mole shooter, WeaponType type, float angle, float power, float fuse, out float x, out float y)
        {
            var p = MakeProjectile(shooter, type, angle, power, fuse);
            for (int t = 0; t < 60 * 8; t++)
            {
                int r = Integrate(p, false);
                if (r == 1) { x = p.X; y = p.Y; return true; }
                if (r == 2) break;
            }
            x = p.X; y = p.Y;
            return false;
        }

        /// <summary>Same physics as StepProjectile, used for the aiming preview.</summary>
        public void Predict(Mole shooter, WeaponType type, float angle, float power, float seconds, List<(float x, float y)> outPts)
        {
            outPts.Clear();
            float speed = type == WeaponType.Rocket ? 120f + power * 830f : 100f + power * 620f;
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            float x = shooter.X + dx * 14f, y = shooter.CenterY + 2 + dy * 14f, vx = dx * speed, vy = dy * speed;
            int ticks = (int)(seconds / Dt);
            for (int t = 0; t < ticks; t++)
            {
                vy -= Gravity * Dt;
                if (type == WeaponType.Rocket) vx += Wind * WindAccel * Dt;
                x += vx * Dt; y += vy * Dt;
                if (Mask.Solid((int)x, (int)y)) break;
                if (t % 3 == 0) outPts.Add((x, y));
            }
        }

        bool HitsTerrain(float x, float y, int r)
        {
            int xi = (int)Math.Round(x), yi = (int)Math.Round(y);
            return Mask.Solid(xi, yi) || Mask.Solid(xi + r, yi) || Mask.Solid(xi - r, yi) || Mask.Solid(xi, yi + r) || Mask.Solid(xi, yi - r);
        }

        Mole HitsMole(Projectile p, float x, float y)
        {
            foreach (var m in Moles)
            {
                if (!m.Alive) continue;
                if (m.Id == p.OwnerId && p.Age < 0.25f) continue;
                if (x > m.X - Mole.HalfW - 2 && x < m.X + Mole.HalfW + 2 && y > m.Y && y < m.Y + Mole.H + 2) return m;
            }
            return null;
        }

        void StepProjectile(Projectile p)
        {
            int r = Integrate(p, true);
            if (r == 1)
            {
                if (p.Type == WeaponType.Rocket) Explode(p.X, p.Y, RocketRadius, RocketDamage);
                else Explode(p.X, p.Y, GrenadeRadius, GrenadeDamage);
            }
            if (r != 0) p.Dead = true;
        }

        /// <summary>One tick of projectile flight. 0 = flying, 1 = explodes at (p.X, p.Y), 2 = gone.</summary>
        int Integrate(Projectile p, bool events)
        {
            p.Age += Dt;
            p.VY -= Gravity * Dt;
            if (p.Type == WeaponType.Rocket) p.VX += Wind * WindAccel * Dt;
            float dx = p.VX * Dt, dy = p.VY * Dt;
            int n = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy))));
            float sx = dx / n, sy = dy / n;
            int r = p.Type == WeaponType.Rocket ? 2 : 4;
            for (int i = 0; i < n; i++)
            {
                float nx = p.X + sx, ny = p.Y + sy;
                var mole = HitsMole(p, nx, ny);
                bool terrain = HitsTerrain(nx, ny, r);
                if (p.Type == WeaponType.Rocket && (mole != null || terrain))
                {
                    p.X = nx; p.Y = ny; return 1;
                }
                if (terrain || mole != null)
                {
                    float nxn, nyn;
                    if (terrain) Mask.Normal(nx, ny, 6, out nxn, out nyn);
                    else { nxn = p.X - mole.X; nyn = p.Y - mole.CenterY; float l = (float)Math.Sqrt(nxn * nxn + nyn * nyn) + 1e-4f; nxn /= l; nyn /= l; }
                    float vn = p.VX * nxn + p.VY * nyn;
                    if (vn < 0)
                    {
                        float e = 0.45f;
                        p.VX -= (1 + e) * vn * nxn; p.VY -= (1 + e) * vn * nyn;
                        // tangential friction
                        float tx = -nyn, ty = nxn; float vt = p.VX * tx + p.VY * ty;
                        p.VX -= vt * 0.15f * tx; p.VY -= vt * 0.15f * ty;
                        if (events && Math.Abs(vn) > 60f) Bounces.Add(p);
                    }
                    // nudge out of the surface
                    if (terrain && HitsTerrain(p.X, p.Y, r)) { p.X += nxn; p.Y += nyn; }
                    break;
                }
                else { p.X = nx; p.Y = ny; }
            }
            p.Angle = (float)Math.Atan2(p.VY, p.VX);

            if (p.Type == WeaponType.Grenade)
            {
                p.Fuse -= Dt;
                if (p.Fuse <= 0) return 1;
            }
            if (p.Y < WaterLevel - 8)
            {
                if (events) Splashes.Add(new SplashEvent { X = p.X, Size = 0.5f });
                return 2;
            }
            if (p.X < -300 || p.X > Mask.Width + 300) return 2;
            return 0;
        }

        public void Explode(float x, float y, int radius, int maxDamage)
        {
            Explosions.Add(new ExplosionEvent { X = x, Y = y, Radius = radius, Damage = maxDamage });
            int cx = (int)Math.Round(x), cy = (int)Math.Round(y);
            Dirty.Add(Mask.Carve(cx, cy, radius));

            foreach (var m in Moles)
            {
                if (m.Drowned) continue;
                float ddx = m.X - x, ddy = m.CenterY - y;
                float d = (float)Math.Sqrt(ddx * ddx + ddy * ddy);
                float reach = radius + 10f;
                if (d >= reach) continue;
                float k = 1f - d / reach;
                int dmg = (int)Math.Round(maxDamage * k);
                if (m.Alive) Hurt(m, dmg);
                float nx = d > 0.01f ? ddx / d : 0, ny = d > 0.01f ? ddy / d : 1;
                ny += 0.6f; float l = (float)Math.Sqrt(nx * nx + ny * ny); nx /= l; ny /= l;
                float speed = 90f + maxDamage * 7.5f * k;
                m.VX = nx * speed; m.VY = ny * speed;
                m.Grounded = false; m.Knocked = true; m.FallStartY = m.Y;
            }

            foreach (var isl in Mask.DetachIslands(cx, cy, radius))
            {
                if (isl.Count < 150) { Dirty.Add(Rect(isl)); NewIslands.Add(new FallingIsland { Island = isl, X = isl.OriginX, Y = isl.OriginY, Done = true }); continue; }
                var f = new FallingIsland { Island = isl, X = isl.OriginX, Y = isl.OriginY };
                for (int py = 0; py < isl.Height; py++)
                    for (int px = 0; px < isl.Width; px++)
                    {
                        int i = py * isl.Width + px;
                        if (!Mat.IsSolid(isl.Pixels[i])) continue;
                        if (py == 0 || !Mat.IsSolid(isl.Pixels[i - isl.Width])) f.Edge.Add(i);
                    }
                Islands.Add(f); NewIslands.Add(f);
                Dirty.Add(Rect(isl));
            }
            // Ground may have vanished under anyone.
            foreach (var m in Moles) if (m.Grounded && !m.Drowned && !GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y; }
        }

        static DirtyRect Rect(Island isl) => new DirtyRect { XMin = isl.OriginX, YMin = isl.OriginY, XMax = isl.OriginX + isl.Width, YMax = isl.OriginY + isl.Height };

        // ---------------- falling islands ----------------

        void StepIsland(FallingIsland f)
        {
            if (f.Done) return;
            f.VY -= Gravity * Dt;
            if (f.VY < -800f) f.VY = -800f;
            f.Acc += f.VY * Dt;
            var isl = f.Island;
            while (f.Acc <= -1f)
            {
                f.Acc += 1f;
                bool blocked = false;
                foreach (int i in f.Edge)
                {
                    int px = i % isl.Width, py = i / isl.Width;
                    if (Mask.Solid(f.X + px, f.Y + py - 1)) { blocked = true; break; }
                }
                if (blocked)
                {
                    Dirty.Add(Mask.Stamp(isl, f.X, f.Y));
                    f.Done = true;
                    LandedIslands.Add(f);
                    foreach (var m in Moles) Unstick(m);
                    return;
                }
                f.Y -= 1;
                CarryMoles(f);
                if (f.Y + isl.Height < WaterLevel - 20)
                {
                    f.Done = true; f.Sunk = true;
                    Splashes.Add(new SplashEvent { X = f.X + isl.Width * 0.5f, Size = 3f });
                    return;
                }
            }
        }

        void CarryMoles(FallingIsland f)
        {
            var isl = f.Island;
            foreach (var m in Moles)
            {
                if (m.Drowned) continue;
                int mx = (int)Math.Round(m.X), my = (int)Math.Round(m.Y);
                if (mx + Mole.HalfW < f.X || mx - Mole.HalfW >= f.X + isl.Width) continue;
                if (my + Mole.H < f.Y || my >= f.Y + isl.Height) continue;
                // Is any island pixel inside the mole box?
                bool overlap = false;
                for (int y = my; y < my + Mole.H && !overlap; y += 2)
                    for (int x = mx - Mole.HalfW; x <= mx + Mole.HalfW && !overlap; x += 2)
                    {
                        int lx = x - f.X, ly = y - f.Y;
                        if (lx < 0 || ly < 0 || lx >= isl.Width || ly >= isl.Height) continue;
                        if (Mat.IsSolid(isl.Pixels[ly * isl.Width + lx])) overlap = true;
                    }
                if (!overlap) continue;
                // Pushed down by the falling block; crushed if there is ground below.
                if (!BoxHit(m.X, m.Y - 1)) { m.Y -= 1; m.Grounded = false; if (m.VY > f.VY) m.VY = f.VY; }
                else if (f.Crushed.Add(m.Id))
                {
                    Hurt(m, 30);
                    m.Knocked = true; m.Grounded = false;
                    m.VX = (m.X < f.X + isl.Width * 0.5f ? -1 : 1) * 260f; m.VY = 160f;
                    m.X += m.VX > 0 ? 6 : -6;
                }
            }
        }
    }
}
