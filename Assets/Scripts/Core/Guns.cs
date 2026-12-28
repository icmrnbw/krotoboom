using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>One discharge of a weapon, for the flash at the muzzle and the sound.</summary>
    public struct ShotEvent { public WeaponType Type; public float X, Y, Angle; public int MoleId; }
    /// <summary>An electric arc through the points.</summary>
    public struct ArcEvent { public (float x, float y)[] Points; }

    /// <summary>A weapon that keeps firing for a while.</summary>
    public sealed class Burst { public WeaponType Type; public int OwnerId, Left; public float Angle, Power, Fuse, Wait; }

    /// <summary>A harpoon line hauling a wall or a mole towards the shooter.</summary>
    public sealed class Tug { public int OwnerId; public Block Block; public Mole Mole; public float X, Y, Life; }

    /// <summary>Hand guns: rifle, machine gun, shotgun, anti-tank rifle, flamethrower, lightning gun, harpoon and the club.</summary>
    public sealed partial class World
    {
        public readonly List<ShotEvent> Shots = new List<ShotEvent>();
        public readonly List<ArcEvent> Arcs = new List<ArcEvent>();
        public readonly List<Burst> Bursts = new List<Burst>();
        public readonly List<Tug> Tugs = new List<Tug>();

        /// <summary>Height of the paws above the feet: where shots leave from.</summary>
        public const float HandY = 30f;

        /// <summary>Where a shot leaves the mole. In a low tunnel there is no room to stand up, so it fires from the belly.</summary>
        void Muzzle(Mole m, float dx, float dy, out float x, out float y)
        {
            float low = m.CenterY + 2f, h = m.Y + HandY;
            bool room = true;
            for (float q = low; q <= h + 3f && room; q += 4f) room = !SolidAt(m.X, q);
            if (room && !SolidAt(m.X + dx * 8f, h + dy * 8f) && !SolidAt(m.X + dx * 16f, h + dy * 16f)) { x = m.X + dx * 16f; y = h + dy * 16f; return; }
            x = m.X + dx * 14f; y = low + dy * 14f;
        }

        double Rnd() => _rng.NextDouble() * 2 - 1;

        void StartBurst(Mole m, WeaponType t, float angle, float power, float fuse) =>
            Bursts.Add(new Burst { Type = t, OwnerId = m.Id, Left = Weapons.Def(t).Shots, Angle = angle, Power = power, Fuse = fuse });

        bool Bursting(Mole m)
        {
            foreach (var b in Bursts) if (b.OwnerId == m.Id) return true;
            return false;
        }

        /// <summary>Swings a weapon that is still firing round to a new aim.</summary>
        public void Steer(Mole m, float angle, float power)
        {
            foreach (var b in Bursts) if (b.OwnerId == m.Id) { b.Angle = angle; b.Power = power; }
        }

        void StepBursts()
        {
            for (int i = Bursts.Count - 1; i >= 0; i--)
            {
                var b = Bursts[i];
                var m = Moles[b.OwnerId];
                if (!m.Alive || b.Left <= 0) { Bursts.RemoveAt(i); continue; }
                b.Wait -= Dt;
                if (b.Wait > 0) continue;
                var def = Weapons.Def(b.Type);
                b.Wait += def.Interval; b.Left--;
                bool first = b.Left == def.Shots - 1;
                float a = b.Angle + (first ? 0 : (float)Rnd() * def.SpreadAngle), p = b.Power * (first ? 1f : 1f + (float)Rnd() * def.SpreadPower);
                switch (b.Type)
                {
                    case WeaponType.MachineGun: Bullet(m, b.Type, a, 5.5f, 2600f, 2, 2.4f, 48f, 30f); break;
                    case WeaponType.Soda: Launch(m, WeaponType.Foam, a, (float)_rng.NextDouble(), 0, b.Type); break;
                    case WeaponType.FoamGun: Launch(m, WeaponType.FoamBlob, a, p, 0, b.Type); break;
                    case WeaponType.Flamethrower: Launch(m, WeaponType.Flame, a, (float)_rng.NextDouble(), 0, b.Type); break;
                    default: Launch(m, b.Type, a, p, b.Fuse, b.Type); break;
                }
            }
        }

        void Launch(Mole m, WeaponType t, float angle, float power, float fuse, WeaponType heard)
        {
            var p = MakeProjectile(m, t, angle, power, fuse);
            Projectiles.Add(p);
            Shots.Add(new ShotEvent { Type = heard, X = p.X, Y = p.Y, Angle = angle, MoleId = m.Id });
        }

        // ---------------- bullets ----------------

        /// <summary>A bullet that goes through soft materials until its energy is spent.</summary>
        void Bullet(Mole m, WeaponType t, float angle, float energy, float length, int hole, float blockDmg, float knock, float push, bool heard = true)
        {
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            Muzzle(m, dx, dy, out float x, out float y);
            float end = Beam(x, y, dx, dy, energy, length, hole, blockDmg, Weapons.Damage(t), m.Id, knock, push, burns: false);
            Beams.Add(new BeamEvent { X0 = x, Y0 = y, X1 = x + dx * end, Y1 = y + dy * end, Width = 0.4f, Type = t });
            if (heard) Shots.Add(new ShotEvent { Type = t, X = x, Y = y, Angle = angle, MoleId = m.Id });
        }

        void FireShotgun(Mole m, float angle)
        {
            for (int i = 0; i < 9; i++)
                Bullet(m, WeaponType.Shotgun, angle + (i - 4) / 4f * Weapons.Def(WeaponType.Shotgun).SpreadAngle + (float)Rnd() * 0.02f, 5f, 420f, 2, 3f, 330f, 60f, heard: i == 0);
        }

        /// <summary>One huge round: breaks a concrete wall and kicks the shooter back.</summary>
        void FireAntiTank(Mole m, float angle)
        {
            Bullet(m, WeaponType.AntiTank, angle, 75f, 2600f, 4, 14f, 260f, 120f);
            m.VX = -(float)Math.Cos(angle) * 150f; m.VY = 110f;
            m.Grounded = false; m.FallStartY = m.Y;
        }

        // ---------------- flamethrower ----------------

        void FlameHit(Projectile p, Mole mole, Block block)
        {
            if (mole != null) { Hurt(mole, Weapons.Damage(WeaponType.Flame), Harm.Fire); mole.VX += Math.Sign(p.VX) * 8f; }
            LightOil(p.X, p.Y, 24f);
            if (block != null && Burnable(block) && _rng.NextDouble() < Materials.Flammability(block.Mat) * 0.6 * FireFactor) block.Burning = true;
            if (GroundFires.Count < 60 && _rng.NextDouble() < 0.3)
                GroundFires.Add(new GroundFire { X = p.X, Y = p.Y + 2, Life = 1.2f + (float)_rng.NextDouble() * 1.2f });
        }

        // ---------------- lightning gun ----------------

        /// <summary>Strikes the nearest mole in the aimed cone, walls or not, then jumps on to others close by.</summary>
        void FireTesla(Mole s, float angle)
        {
            const float reach = 520f, jump = 240f;
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            Muzzle(s, dx, dy, out float x, out float y);
            Shots.Add(new ShotEvent { Type = WeaponType.Tesla, X = x, Y = y, Angle = angle, MoleId = s.Id });
            var pts = new List<(float, float)> { (x, y) };
            Mole target = null; float best = reach;
            foreach (var m in Moles)
            {
                if (!m.Alive || m == s) continue;
                float vx = m.X - x, vy = m.Y + 25f - y, d = (float)Math.Sqrt(vx * vx + vy * vy) + 1e-3f;
                if (d < best && (vx * dx + vy * dy) / d > 0.82f) { best = d; target = m; }
            }
            if (target == null)
            {
                // Nobody there: the spark earths itself in the first solid thing.
                float d = 0;
                int by = Outside(x, y, 2, By(s));
                while (d < reach && !SolidAt(x + dx * d, y + dy * d) && BlockAt(x + dx * d, y + dy * d, 0, by) == null) d += 3f;
                float ex = x + dx * d, ey = y + dy * d;
                pts.Add((ex, ey));
                var b = BlockAt(ex, ey, 2, by);
                if (b != null)
                {
                    if (Burnable(b)) b.Burning = true;
                    Strike(b, b.Rope != null ? Bite * Weapons.Damage(WeaponType.Tesla) : 70f, ex, ey);
                }
            }
            var hit = new HashSet<int> { s.Id };
            float dmg = Weapons.Damage(WeaponType.Tesla);
            for (int i = 0; i < 4 && target != null; i++)
            {
                float tx = target.X, ty = target.Y + 25f;
                pts.Add((tx, ty));
                hit.Add(target.Id);
                Hurt(target, (int)Math.Round(dmg));
                dmg *= 0.7f;
                Throw(target, Math.Sign(tx - x) * 90f, 170f);
                Mole next = null; float nd = jump;
                foreach (var m in Moles)
                {
                    if (!m.Alive || hit.Contains(m.Id)) continue;
                    float d = (float)Math.Sqrt((m.X - tx) * (m.X - tx) + (m.Y + 25f - ty) * (m.Y + 25f - ty));
                    if (d < nd) { nd = d; next = m; }
                }
                target = next;
            }
            Arcs.Add(new ArcEvent { Points = pts.ToArray() });
        }

        /// <summary>Sends a mole flying.</summary>
        void Throw(Mole m, float vx, float vy)
        {
            float k = Shove(m);
            m.VX = vx * k; m.VY = vy * k; m.Grounded = false; m.Knocked = true; m.FallStartY = m.Y;
        }

        // ---------------- club ----------------

        void SwingClub(Mole s, float angle)
        {
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            float cx = s.X + dx * 24f, cy = s.Y + 24f + dy * 14f;
            Shots.Add(new ShotEvent { Type = WeaponType.Club, X = cx, Y = cy, Angle = angle, MoleId = s.Id });
            foreach (var m in Moles)
            {
                if (!m.Alive || m == s) continue;
                float vx = m.X - cx, vy = m.Y + 22f - cy;
                if (vx * vx + vy * vy > 44f * 44f) continue;
                Hurt(m, Weapons.Damage(WeaponType.Club));
                Throw(m, dx * 520f, Math.Max(dy, 0) * 480f + 190f);
            }
            KegsInReach(s, angle, _pile);
            if (_pile.Count > 0) Bat(s, angle);
            Rope struck = null;
            foreach (var b in Blocks)
            {
                bool mine = b.Pic == "wire" && s.Wire == null && b.Of == By(s);      // the cable of one's own hook, no longer wanted
                if (b.Broken || b.Mat == Mat.Keg || b.Background && !mine && !Meets(b, By(s)) || DistanceTo(b, cx, cy) > (b.Rope != null ? 32f : 20f) || b.Rope != null && b.Rope == struck) continue;       // (cables end over one's head)
                struck = b.Rope ?? struck;
                if (b.Rope != null) { OnLink(b, cx, cy, out float px, out float py); Strike(b, mine ? 999f : Bite * Weapons.Damage(WeaponType.Club), px, py); }
                else DamageBlock(b, 110f);
                if (!b.Broken) { float v = Math.Min(190f, 600000f / Math.Max(1f, b.Mass)); _physics?.Impulse(b, dx * v, dy * v + 20f, 0); }
            }
        }

        // ---------------- harpoon ----------------

        void HarpoonHit(Projectile p, Mole mole, Block block)
        {
            var s = Moles[p.OwnerId];
            if (mole != null) Hurt(mole, Weapons.Damage(WeaponType.Harpoon));
            else Digs.Add(new DigEvent { X = p.X, Y = p.Y });
            if (mole == null && block == null) return;
            if (block?.Rope != null) Strike(block, Bite * Weapons.Damage(WeaponType.Harpoon), p.X, p.Y);
            else if (block != null) DamageBlock(block, 40f);
            if (block != null && block.Broken) return;
            float lx = 0, ly = 0;
            if (block != null) { float ex = p.X - block.X, ey = p.Y - block.Y; lx = ex * block.C + ey * block.S; ly = -ex * block.S + ey * block.C; }
            Tugs.Add(new Tug { OwnerId = s.Id, Mole = mole, Block = mole == null ? block : null, X = lx, Y = ly, Life = mole != null ? 0.45f : 0.7f });
        }

        /// <summary>World position of the hooked end of a harpoon line.</summary>
        public static void TugPoint(Tug t, out float x, out float y)
        {
            if (t.Mole != null) { x = t.Mole.X; y = t.Mole.Y + 22f; return; }
            var b = t.Block;
            x = b.X + t.X * b.C - t.Y * b.S; y = b.Y + t.X * b.S + t.Y * b.C;
        }

        void StepTugs()
        {
            for (int i = Tugs.Count - 1; i >= 0; i--)
            {
                var t = Tugs[i];
                var s = Moles[t.OwnerId];
                t.Life -= Dt;
                if (t.Life <= 0 || s.Drowned || (t.Block != null && t.Block.Broken) || (t.Mole != null && t.Mole.Drowned)) { Tugs.RemoveAt(i); continue; }
                TugPoint(t, out float x, out float y);
                float dx = s.X - x, dy = s.Y + HandY - y, d = (float)Math.Sqrt(dx * dx + dy * dy) + 1e-3f;
                if (d < 50f) { Tugs.RemoveAt(i); continue; }
                dx /= d; dy /= d;
                if (t.Mole != null) Throw(t.Mole, dx * 470f, dy * 330f + 150f);
                else
                {
                    // Enough to tear out planks and rubble; a loaded concrete wall stays.
                    float dv = Math.Min(14f, 60000f / Math.Max(1f, t.Block.Mass));
                    _physics?.Impulse(t.Block, dx * dv, dy * dv + dv * 0.3f, 0);
                }
            }
        }
    }
}
