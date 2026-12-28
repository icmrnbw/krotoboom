using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>Poison drifting with the wind.</summary>
    public sealed class GasCloud { public float X, Y, R, Life; /* marsh gas: harmless until something lights it */ public bool Marsh, Lit; public int Rounds; }
    /// <summary>An implosion pulling everything in before it goes off.</summary>
    public sealed class Vortex { public float X, Y, Left; }
    /// <summary>A mine lying in wait, also through the following turns.</summary>
    public sealed class LandMine { public float X, Y, Arm, Beep = -1; public bool Dead; }

    /// <summary>Everything that is thrown, planted or dropped from the sky.</summary>
    public sealed partial class World
    {
        public readonly List<GasCloud> GasClouds = new List<GasCloud>();
        public readonly List<Vortex> Vortices = new List<Vortex>();
        public readonly List<LandMine> Mines = new List<LandMine>();
        /// <summary>Blocks added after the match started; the view makes sprites for them.</summary>
        public readonly List<Block> NewBlocks = new List<Block>();
        /// <summary>Mines that have just been triggered.</summary>
        public readonly List<LandMine> Beeps = new List<LandMine>();

        // ---------------- homing rocket ----------------

        void Steer(Projectile p)
        {
            if (p.Age < 0.35f) { p.VY -= G * 0.4f * Dt; return; }
            if (p.TargetId < 0)
            {
                int team = p.OwnerId < Moles.Count ? Moles[p.OwnerId].Team : 0;
                float best = float.MaxValue;
                foreach (var m in Moles)
                {
                    if (!m.Alive || m.Team == team) continue;
                    float d = (m.X - p.X) * (m.X - p.X) + (m.Y - p.Y) * (m.Y - p.Y);
                    if (d < best) { best = d; p.TargetId = m.Id; }
                }
                if (p.TargetId < 0) { p.VY -= G * Dt; return; }
            }
            var t = Moles[p.TargetId];
            double cur = Math.Atan2(p.VY, p.VX), want = Math.Atan2(t.Y + 22f - p.Y, t.X - p.X);
            double diff = Math.IEEERemainder(want - cur, Math.PI * 2), turn = Math.Max(-3.6 * Dt, Math.Min(3.6 * Dt, diff));
            float v = (float)Math.Sqrt(p.VX * p.VX + p.VY * p.VY);
            v += Math.Max(-600f * Dt, Math.Min(600f * Dt, 560f - v));
            p.VX = (float)Math.Cos(cur + turn) * v; p.VY = (float)Math.Sin(cur + turn) * v;
        }

        // ---------------- cannonball ----------------

        /// <summary>The ball smashes what it meets. Returns true if it went on through.</summary>
        bool BallHit(Projectile p, Mole mole, Block block, float nx, float ny)
        {
            float v = (float)Math.Sqrt(p.VX * p.VX + p.VY * p.VY);
            if (mole != null)
            {
                if (v > 120f && p.Struck.Add(mole.Id))
                {
                    Hurt(mole, (int)Math.Min(Weapons.Damage(WeaponType.Cannonball), v / 13f));
                    Throw(mole, p.VX * 0.55f, Math.Max(p.VY * 0.4f, 0) + 170f);
                    p.VX *= 0.8f; p.VY *= 0.8f;
                }
                p.X = nx; p.Y = ny;
                return true;
            }
            if (v < 90f) return false;
            if (block?.Rope != null)                 // it drops off a cable, unless that parts; then it flies on with half its speed
            {
                if (!p.Meet(block.Rope)) return false;
                _physics?.Impulse(block, p.VX * 0.5f, p.VY * 0.5f, 0);
                Strike(block, Bite * Weapons.Damage(WeaponType.Cannonball) * Math.Min(1f, v / 700f), nx, ny);
                if (!block.Broken) return false;
                p.VX *= 0.5f; p.VY *= 0.5f; return true;
            }
            if (block != null)
            {
                float k = Math.Min(0.5f, 900f / Math.Max(1f, block.Mass));
                _physics?.Impulse(block, p.VX * k, p.VY * k, 0);
                DamageBlock(block, v * 0.3f);
                if (block.Broken) { p.VX *= 0.66f; p.VY *= 0.66f; return true; }
            }
            else if (v > 320f)
            {
                var c = Mask.Carve((int)Math.Round(nx), (int)Math.Round(ny), Weapons.Radius(WeaponType.Cannonball), 0.4f, 1);
                Dirty.Add(c); GroundDirty.Add(c);
                Digs.Add(new DigEvent { X = nx, Y = ny });
            }
            return false;
        }

        // ---------------- sticky bomb ----------------

        void Stick(Projectile p, Mole mole, Block block)
        {
            p.Stuck = true; p.Fuse = 2f; p.VX = p.VY = 0;
            p.StuckMole = mole; p.StuckBlock = mole == null ? block : null;
            if (mole != null) { p.SX = p.X - mole.X; p.SY = p.Y - mole.Y; }
            else if (block != null)
            {
                float ex = p.X - block.X, ey = p.Y - block.Y;
                p.SX = ex * block.C + ey * block.S; p.SY = -ex * block.S + ey * block.C;
            }
            Bounces.Add(p);
        }

        int StepStuck(Projectile p)
        {
            p.Fuse -= Dt;
            if (p.Fuse <= 0) return 1;
            if (p.StuckMole != null) { p.X = p.StuckMole.X + p.SX; p.Y = p.StuckMole.Y + p.SY; if (p.StuckMole.Drowned) return 2; }
            else if (p.StuckBlock != null)
            {
                var b = p.StuckBlock;
                if (b.Broken) { p.StuckBlock = null; p.Stuck = false; p.Loose = true; return 0; }
                p.X = b.X + p.SX * b.C - p.SY * b.S; p.Y = b.Y + p.SX * b.S + p.SY * b.C;
            }
            else if (!SolidAt(p.X, p.Y - 5) && !SolidAt(p.X, p.Y + 5) && !SolidAt(p.X - 5, p.Y) && !SolidAt(p.X + 5, p.Y)) { p.Stuck = false; p.Loose = true; }
            return 0;
        }

        // ---------------- gas ----------------

        void StepGas()
        {
            for (int i = GasClouds.Count - 1; i >= 0; i--)
            {
                var g = GasClouds[i];
                if (g.Marsh) { if (StepMarsh(g)) GasClouds.RemoveAt(i); continue; }
                g.Life -= Dt * (DouseChance > 0 ? 1.8f : 1f);
                if (g.Life <= 0) { GasClouds.RemoveAt(i); continue; }
                g.R = Math.Min(95f, g.R + 70f * Dt);
                g.X += Wind * 4f * Dt;
                if (Tick % 30 != 0) continue;
                foreach (var m in Moles)
                {
                    float dx = m.X - g.X, dy = m.Y + 22f - g.Y;
                    if (m.Alive && dx * dx + dy * dy < g.R * g.R) Hurt(m, Weapons.Damage(WeaponType.Gas), Harm.Gas);
                }
            }
        }

        // ---------------- vacuum bomb ----------------

        void StepVortices()
        {
            for (int i = Vortices.Count - 1; i >= 0; i--)
            {
                var v = Vortices[i];
                const float reach = 230f;
                v.Left -= Dt;
                if (v.Left <= 0)
                {
                    Vortices.RemoveAt(i);
                    Explode(v.X, v.Y, Weapons.Radius(WeaponType.Vacuum), Weapons.Damage(WeaponType.Vacuum), 0.6f, Weapons.BlockPower(WeaponType.Vacuum));
                    continue;
                }
                foreach (var b in Blocks)
                {
                    if (b.Broken) continue;
                    float dx = v.X - b.X, dy = v.Y - b.Y;
                    if (dx * dx + dy * dy > (reach + b.Radius) * (reach + b.Radius)) continue;
                    float near = DistanceTo(b, v.X, v.Y);
                    if (near > reach) continue;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy) + 8f;
                    float a = 1700f * Dt * (1f - near / (reach + 40f)) * Math.Min(1f, 0.3f + 4000f / Math.Max(1f, b.Mass));
                    _physics?.Impulse(b, dx / d * a, dy / d * a, 0);
                }
                foreach (var m in Moles)
                {
                    if (m.Drowned) continue;
                    float dx = v.X - m.X, dy = v.Y - m.CenterY, d = (float)Math.Sqrt(dx * dx + dy * dy) + 8f;
                    if (d > reach) continue;
                    float a = 2200f * Dt * (1f - d / (reach + 40f)) * Shove(m);
                    m.VX += dx / d * a; m.VY += dy / d * a + G * Dt * 0.7f;
                    m.Grounded = false; m.Knocked = true; m.FallStartY = m.Y;
                }
            }
        }

        // ---------------- mines ----------------

        void PlaceMine(Mole m)
        {
            Mines.Add(new LandMine { X = m.X + m.Facing * 10f, Y = m.Y + 6f, Arm = 3.5f });
            Shots.Add(new ShotEvent { Type = WeaponType.Mine, X = m.X, Y = m.Y, MoleId = m.Id });
        }

        void StepMines()
        {
            for (int i = 0; i < Mines.Count; i++)
            {
                var n = Mines[i];
                if (n.Dead) continue;
                for (int k = 0; k < 6 && !SolidAt(n.X, n.Y - 1f) && n.Y > WaterLevel - 20; k++) n.Y -= 1f;
                if (n.Y < WaterLevel - 8) { Splashes.Add(new SplashEvent { X = n.X, Size = 0.5f }); n.Dead = true; continue; }
                if (n.Beep >= 0)
                {
                    n.Beep -= Dt;
                    if (n.Beep <= 0) { n.Dead = true; ExplodeAs(WeaponType.Mine, n.X, n.Y + 4f); }
                    continue;
                }
                if (n.Arm > 0) { n.Arm -= Dt; continue; }
                foreach (var m in Moles)
                {
                    if (!m.Alive || Math.Abs(m.X - n.X) > 26f || Math.Abs(m.Y - n.Y) > 34f) continue;
                    if (!m.WalkingThisTick && m.Grounded) continue; // waits for something that moves
                    Trigger(n, 0.55f);
                    break;
                }
            }
            Mines.RemoveAll(n => n.Dead);
        }

        void Trigger(LandMine n, float delay)
        {
            if (n.Beep >= 0 || n.Dead) return;
            n.Beep = delay; Beeps.Add(n);
        }

        /// <summary>Blasts set off the mines around them.</summary>
        void ShakeMines(float x, float y, float radius)
        {
            foreach (var n in Mines)
                if ((n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y) < (radius + 12f) * (radius + 12f)) Trigger(n, 0.18f);
        }

        // ---------------- rat ----------------

        bool RatFits(float x, float y) => !SolidAt(x - 7, y + 1) && !SolidAt(x + 7, y + 1) && !SolidAt(x - 7, y + 10) && !SolidAt(x + 7, y + 10) && !SolidAt(x, y + 1);

        /// <summary>A rat with a charge: runs ahead, climbs, jumps over what it can't climb.</summary>
        int StepRat(Projectile p, bool events = true)
        {
            const float run = 165f;
            p.Fuse -= Dt;
            if (p.Fuse <= 0) return 1;
            foreach (var m in Moles)
                if (m.Alive && (m.Id != p.OwnerId || p.Age > 1.5f) && Math.Abs(m.X - p.X) < 13f && p.Y > m.Y - 14f && p.Y < m.Y + 30f) return 1;
            int dir = p.Dir;
            if (p.Running)
            {
                p.VY = 0;
                float nx = p.X + dir * run * Dt;
                int up = 0;
                while (up <= 12 && !RatFits(nx, p.Y + up)) up++;
                if (up <= 12)
                {
                    p.X = nx; p.Y += up; p.Blocked = 0;
                    int down = 0;
                    while (down < 10 && RatFits(p.X, p.Y - 1)) { p.Y -= 1; down++; }
                    if (RatFits(p.X, p.Y - 1)) { p.Running = false; p.VX = dir * run; p.VY = 190f; }     // over the edge: leap
                }
                else
                {
                    p.Blocked++;
                    if (p.Blocked > 2) { p.Dir = -dir; p.Blocked = 0; }
                    p.Running = false; p.VX = dir * 60f; p.VY = 330f;
                }
            }
            else
            {
                p.VY -= G * Dt;
                float dx = p.Dir * run * Dt, dy = p.VY * Dt;
                if (RatFits(p.X + dx, p.Y)) p.X += dx;
                int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(dy)));
                for (int i = 0; i < n; i++)
                {
                    if (RatFits(p.X, p.Y + dy / n)) { p.Y += dy / n; continue; }
                    if (dy < 0) p.Running = true;
                    p.VY = 0;
                    break;
                }
            }
            p.Angle = p.Dir > 0 ? 0 : (float)Math.PI;
            if (p.Y < WaterLevel - 8) { if (events) Splashes.Add(new SplashEvent { X = p.X, Size = 0.6f }); return 2; }
            return p.X < -50 || p.X > Mask.Width + 50 ? 2 : 0;
        }

        // ---------------- from the sky ----------------

        /// <summary>Calls down whatever the weapon brings on targetX.</summary>
        public void Call(Mole caller, WeaponType type, float targetX)
        {
            if (!Has(caller.Team, type)) return;
            Spend(caller.Team, type);
            switch (type)
            {
                case WeaponType.Orbital: OrbitalStrike(caller, targetX); break;
                case WeaponType.Napalm: Bombs(caller, WeaponType.NapalmTank, targetX, 6, 46f); break;
                case WeaponType.AcidRain: Bombs(caller, WeaponType.AcidBarrel, targetX, 4, 70f); break;
                case WeaponType.Barrage: Barrage(caller, targetX); break;
                case WeaponType.Slab: DropSlab(targetX); break;
                default: Airstrike(caller, targetX); break;
            }
            Shots.Add(new ShotEvent { Type = type, X = targetX, Y = caller.Y, MoleId = caller.Id });
        }

        /// <summary>Moles that have just jumped through space: from and to (centre of the body).</summary>
        public readonly List<BeamEvent> Teleports = new List<BeamEvent>();

        /// <summary>
        /// Finds where a mole would appear if sent to a point: right there or, when that touches something,
        /// the nearest free spot. Not into water, ground or blocks.
        /// </summary>
        public bool TeleportSpot(float x, float y, out float fx, out float fy)
        {
            fx = x; fy = y - Mole.H * 0.5f; // the finger points at the middle of the body
            if (x < 10 || x > Mask.Width - 10 || y < WaterLevel + 6 || y > Mask.Height + 100) return false;
            if (Mask.Solid((int)x, (int)y) || BlockAt(x, y, 0) != null) return false;
            for (int d = 0; d <= 26; d += 2)
            {
                if (fy + d > WaterLevel && !BoxHit(fx, fy + d)) { fy += d; return true; }
                if (fy - d > WaterLevel && !BoxHit(fx, fy - d)) { fy -= d; return true; }
                if (!BoxHit(fx - d, fy)) { fx -= d; return true; }
                if (!BoxHit(fx + d, fy)) { fx += d; return true; }
            }
            return false;
        }

        /// <summary>Moves a mole to a point of the map. False (and nothing happens) if it does not fit there.</summary>
        public bool Teleport(Mole m, float x, float y)
        {
            if (!m.Alive || m.Iron || !Has(m.Team, WeaponType.Teleport) || !TeleportSpot(x, y, out float fx, out float fy)) return false;
            Spend(m.Team, WeaponType.Teleport);
            Teleports.Add(new BeamEvent { X0 = m.X, Y0 = m.CenterY, X1 = fx, Y1 = fy + Mole.H * 0.5f, Type = WeaponType.Teleport });
            if (Math.Abs(fx - m.X) > 1f) m.Facing = fx > m.X ? 1 : -1;
            m.X = fx; m.Y = fy; m.VX = m.VY = 0;
            m.Grounded = false; m.Knocked = false; m.FallStartY = fy;
            return true;
        }

        void Bombs(Mole caller, WeaponType bomb, float targetX, int count, float step)
        {
            for (int i = 0; i < count; i++)
                Projectiles.Add(new Projectile
                {
                    Type = bomb, X = targetX + (i - (count - 1) * 0.5f) * step - Wind * 20f, // aimed upwind so they drift on target
                    Y = Mask.Height + 40 + i * 30, VX = 0, VY = -380f, OwnerId = caller.Id, Angle = -(float)Math.PI / 2, Age = 1f,
                });
        }

        void Barrage(Mole caller, float targetX)
        {
            for (int i = 0; i < 10; i++)
                Projectiles.Add(new Projectile
                {
                    Type = WeaponType.Shell, X = targetX + (float)(Rnd() + Rnd()) * 85f, Y = Mask.Height + 60 + i * 210,
                    VX = (float)Rnd() * 30f, VY = -560f, OwnerId = caller.Id, Angle = -(float)Math.PI / 2, Age = 1f,
                });
        }

        void DropSlab(float x)
        {
            var b = AddBlock(Mat.RConcrete, x, Mask.Height + 80f, 66f, 20f);
            _physics?.Impulse(b, 0, -430f, (float)Rnd() * 0.25f);
        }

        /// <summary>Adds a box of a building material to the running match.</summary>
        public Block AddBlock(byte mat, float x, float y, float halfW, float halfH) => AddBlock(BlockSpec.Box(mat, x - halfW, y - halfH, x + halfW, y + halfH));

        /// <summary>Adds a block of any kind to the running match.</summary>
        public Block AddBlock(BlockSpec s)
        {
            var b = NewBlock(s);
            b.HomeX = -9999f;
            if (!b.Background && b.Pic != "crate") b.Layer = BlockLayer.Beam;      // rests on posts, too; the crate passes masts, cranes and sails
            NewBlocks.Add(b);
            _physics?.Add(b);
            RebuildGrid();
            return b;
        }
    }
}
