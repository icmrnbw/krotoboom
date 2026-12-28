using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    public struct BeamEvent { public float X0, Y0, X1, Y1, Width; public WeaponType Type; public bool Orbital => Type == WeaponType.Orbital; }
    public struct DigEvent { public float X, Y; }

    /// <summary>A puddle of burning fuel on the ground (Molotov).</summary>
    public sealed class GroundFire { public float X, Y, Life; }

    /// <summary>The newer weapons: blaster, orbital laser, cluster bomb, Molotov, drill, and digging.</summary>
    public sealed partial class World
    {
        public readonly List<BeamEvent> Beams = new List<BeamEvent>();
        public readonly List<DigEvent> Digs = new List<DigEvent>();
        public readonly List<GroundFire> GroundFires = new List<GroundFire>();

        public const float DigLength = 120f, DigSeconds = 1.6f;
        public const float DrillTime = 0.8f, DrillSpeed = 260f;
        public const float BlasterLength = 2600f;

        /// <summary>
        /// How much beam energy one pixel of a material soaks up. Concrete is the hardest to cut;
        /// straw and glass barely slow the beam.
        /// </summary>
        public static float BeamResist(byte m) => m switch
        {
            Mat.Straw => 0.15f, Mat.Foam => 0.25f, Mat.Glass => 0.2f, Mat.Wood => 0.35f, Mat.Stairs => 0.35f, Mat.Brick => 1.0f,
            Mat.Steel => 1.6f, Mat.Concrete => 2.4f, Mat.RConcrete => 3.0f, Mat.Stone => 2.0f, Mat.Dirt => 0.5f, _ => 1f,
        };

        const float CableResist = 6f;

        // ---------------- blaster ----------------

        /// <summary>Hand blaster: a straight beam that burns through until its energy runs out.</summary>
        public void FireBlaster(Mole shooter, float angle)
        {
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            Muzzle(shooter, dx, dy, out float x0, out float y0);
            float end = Beam(x0, y0, dx, dy, 100f, BlasterLength, 4, 9f, Weapons.Damage(WeaponType.Blaster), shooter.Id);
            Beams.Add(new BeamEvent { X0 = x0, Y0 = y0, X1 = x0 + dx * end, Y1 = y0 + dy * end, Width = 1f, Type = WeaponType.Blaster });
            Shots.Add(new ShotEvent { Type = WeaponType.Blaster, X = x0, Y = y0, Angle = angle, MoleId = shooter.Id });
        }

        /// <summary>Laser from orbit: a thick vertical beam down onto targetX, ends in a small blast.</summary>
        public void OrbitalStrike(Mole caller, float targetX)
        {
            float top = Mask.Height + 60;
            float end = Beam(targetX, top, 0, -1, 150f, top - WaterLevel + 20, 9, 14f, 60f, -1);
            float ey = top - end;
            Beams.Add(new BeamEvent { X0 = targetX, Y0 = top, X1 = targetX, Y1 = ey, Width = 3f, Type = WeaponType.Orbital });
            Explode(targetX, Math.Max(ey, WaterLevel - 4), 45, 30, 0.8f, 2f);
        }

        /// <summary>
        /// Marches a beam pixel by pixel. Every pixel of ground or block costs energy by material;
        /// returns the length it reached.
        /// </summary>
        float Beam(float x0, float y0, float dx, float dy, float energy, float maxLen, int carveR, float blockDmg, float moleDmg, int ownerId,
                   float knock = 160f, float shove = 60f, bool burns = true)
        {
            float e = energy; int team = ownerId < 0 ? Sky : By(Moles[ownerId]), by = Outside(x0, y0, 0, team);
            _sawn.Clear();
            var hitMoles = new HashSet<int>();
            var hitBlocks = new Dictionary<Block, float>();
            float lastCarve = -100f;
            float d = 0;
            for (; d < maxLen && e > 0; d += 1f)
            {
                float x = x0 + dx * d, y = y0 + dy * d;
                if (y < WaterLevel - 4 || x < -50 || x > Mask.Width + 50) break;
                float k = 0.5f + 0.5f * e / energy;
                int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
                if (Mask.Solid(xi, yi))
                {
                    e -= BeamResist(Mat.Type(Mask.Data[yi * Mask.Width + xi]));
                    if (d - lastCarve >= 3f)
                    {
                        // Carve behind the tip, so the ground ahead still has to be burnt through.
                        lastCarve = d;
                        var c = Mask.Carve((int)Math.Round(x - dx * carveR), (int)Math.Round(y - dy * carveR), carveR, 1f, 1);
                        Dirty.Add(c); GroundDirty.Add(c);
                    }
                }
                if (by == 0) by = Outside(x, y, 0, team);
                if (_chains.Count > 0 && ChainAt(x, y, by) is { } link) Saw(link, moleDmg * e / energy, x, y);
                var b = BlockAt(x, y, 0, by);
                if (b?.Rope != null)
                {
                    Saw(b, moleDmg * e / energy, x, y);                // twisted steel: it bites into it once, and that eats up most of a bullet
                    e -= BeamResist(b.Mat) * CableResist;
                }
                else if (b != null)
                {
                    e -= BeamResist(b.Mat);
                    hitBlocks.TryGetValue(b, out float acc);
                    hitBlocks[b] = acc + blockDmg * k;
                }
                foreach (var m in Moles)
                {
                    if (!m.Alive || m.Id == ownerId || hitMoles.Contains(m.Id)) continue;
                    if (x > m.X - Mole.HitHalfW && x < m.X + Mole.HitHalfW && y > m.Y && y < m.Y + Mole.HitH)
                    {
                        hitMoles.Add(m.Id);
                        Hurt(m, (int)Math.Round(moleDmg * e / energy + moleDmg * 0.25f));
                        e -= 8f;
                        Throw(m, dx * knock, Math.Max(dy * knock, 0) + knock * 0.75f);
                    }
                }
            }
            if (burns) { LightMarshGas(x0, y0, x0 + dx * d, y0 + dy * d); LightOil(x0, y0, x0 + dx * d, y0 + dy * d); }
            foreach (var kv in hitBlocks)
            {
                var b = kv.Key;
                if (burns && Burnable(b) && _rng.NextDouble() < Materials.Flammability(b.Mat) * 0.6 * FireFactor) b.Burning = true;
                DamageBlock(b, kv.Value);
                if (!b.Broken)
                {
                    float push = Math.Min(shove, shove * 6000f / Math.Max(1f, b.Mass));
                    _physics?.Impulse(b, dx * push, dy * push, 0);
                }
            }
            foreach (var (link, dmg, x, y) in _sawn)
            {
                _physics?.Impulse(link, dx * 90f, dy * 90f, 0);
                Strike(link, dmg, x, y);
            }
            if (hitBlocks.Count > 0 || hitMoles.Count > 0 || _sawn.Count > 0)
                foreach (var m in Moles) if (m.Grounded && !m.Drowned && !GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y; }
            return d;
        }

        /// <summary>A bullet or a beam goes into a cable or through a chain: once each, wherever it touches it first.</summary>
        void Saw(Block link, float moleDmg, float x, float y)
        {
            foreach (var s in _sawn) if (s.link == link || link.Rope != null && s.link.Rope == link.Rope) return;
            _sawn.Add((link, Bite * moleDmg, x, y));
        }
        readonly List<(Block link, float dmg, float x, float y)> _sawn = new List<(Block, float, float, float)>();

        // ---------------- cluster bomb ----------------

        void SpawnBomblets(Projectile p)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = (float)(Math.PI / 2 + (i - 2) * 0.38 + (_rng.NextDouble() - 0.5) * 0.15);
                float s = 230f + (float)_rng.NextDouble() * 90f;
                Projectiles.Add(new Projectile
                {
                    Type = WeaponType.Bomblet, X = p.X, Y = p.Y + 8, VX = (float)Math.Cos(a) * s, VY = (float)Math.Sin(a) * s,
                    OwnerId = p.OwnerId, Age = 1f, Angle = a, By = p.By,
                });
            }
        }

        // ---------------- Molotov ----------------

        void SpillFire(float x, float y, int count = 7)
        {
            foreach (var b in Blocks)
            {
                if (!Burnable(b)) continue;
                if (DistanceTo(b, x, y) < 80f && _rng.NextDouble() < 0.4 + Materials.Flammability(b.Mat) * 0.6) b.Burning = true;
            }
            SpillFlames(x, y, count);
        }

        void SpillFlames(float x, float y, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float fx = x + (i - (count - 1) * 0.5f) * 16f + (float)(_rng.NextDouble() - 0.5) * 8f;
                // Find the surface below (or just above) this point.
                float fy = y + 30;
                int guard = 0;
                while (fy > WaterLevel && !SolidAt(fx, fy - 1) && guard++ < 200) fy -= 1;
                if (fy <= WaterLevel) continue;
                GroundFires.Add(new GroundFire { X = fx, Y = fy, Life = 5f + (float)_rng.NextDouble() * 2f });
            }
        }

        void StepGroundFires()
        {
            if (GroundFires.Count == 0) return;
            bool tick = Tick % 30 == 0;
            if (tick)
                foreach (var m in Moles)
                {
                    if (!Feels(m)) continue;
                    int near = 0; // standing in a big fire is no worse than between two flames
                    foreach (var f in GroundFires)
                        if (near < 2 && Math.Abs(m.X - f.X) < 14f && m.Y > f.Y - 8f && m.Y < f.Y + 16f) near++;
                    Hurt(m, 2 * near, Harm.Fire);
                }
            for (int i = GroundFires.Count - 1; i >= 0; i--)
            {
                var f = GroundFires[i];
                f.Life -= Dt * (DouseChance > 0 ? 3f : 1f);
                // Fire falls if the ground under it went away.
                if (!SolidAt(f.X, f.Y - 1)) f.Y -= 2f;
                if (f.Life <= 0 || f.Y < WaterLevel) { GroundFires.RemoveAt(i); continue; }
                if (!tick || FireWaits) continue;
                foreach (var b in Blocks)
                {
                    if (b.Burning || !Burnable(b)) continue;
                    if (DistanceTo(b, f.X, f.Y) < 20f && _rng.NextDouble() < Materials.Flammability(b.Mat) * 0.5 * FireFactor) b.Burning = true;
                }
            }
        }

        // ---------------- drill ----------------

        /// <summary>Drill missile boring through ground and blocks before it goes off.</summary>
        void StepDrill(Projectile p)
        {
            p.X += p.VX * Dt; p.Y += p.VY * Dt;
            p.Burrow -= Dt;
            var c = Mask.Carve((int)Math.Round(p.X), (int)Math.Round(p.Y), 10, 0.9f, 2);
            Dirty.Add(c); GroundDirty.Add(c);
            Rope sawn = null;
            foreach (var b in Blocks)
            {
                if (b.Broken || b.Background && !Meets(b, p.By)) continue;
                float ddx = b.X - p.X, ddy = b.Y - p.Y, rr = b.Radius + 10f;
                if (ddx * ddx + ddy * ddy > rr * rr) continue;
                if (Distance(b, p.X, p.Y, out _, out _) >= 10f || b.Rope != null && b.Rope == sawn) continue;
                if (b.Rope != null) { sawn = b.Rope; Strike(b, 15f, p.X, p.Y); } else DamageBlock(b, 15f);
            }
            if (Tick % 4 == 0) Digs.Add(new DigEvent { X = p.X, Y = p.Y });
            if (p.Y < WaterLevel - 8 || p.X < -50 || p.X > Mask.Width + 50) p.Burrow = 0;
        }

        // ---------------- digging ----------------

        /// <summary>The mole digs a short tunnel along the aim: through dirt, rubble and light blocks.</summary>
        public void StartDig(Mole m, float angle)
        {
            if (!m.Alive || m.Iron) return;
            m.DigDX = (float)Math.Cos(angle); m.DigDY = (float)Math.Sin(angle);
            m.DigTime = DigSeconds;
            if (Math.Abs(m.DigDX) > 0.1f) m.Facing = m.DigDX > 0 ? 1 : -1;
            m.Grounded = false; m.Knocked = false; m.VX = m.VY = 0;
        }

        void StepDig(Mole m)
        {
            m.DigTime -= Dt;
            float speed = DigLength / DigSeconds * Dt; // px per tick
            float cx = m.X + m.DigDX * 10f, cy = m.CenterY + m.DigDY * 10f;
            // Stone the claws can't get through stops the dig.
            int sxi = (int)Math.Floor(cx + m.DigDX * 6f), syi = (int)Math.Floor(cy + m.DigDY * 6f);
            bool stone = Mask.InBounds(sxi, syi) && Mat.Type(Mask.Data[syi * Mask.Width + sxi]) == Mat.Stone;
            var c = Mask.Carve((int)Math.Round(cx), (int)Math.Round(cy), 13, 0.35f, 2);
            Dirty.Add(c); GroundDirty.Add(c);
            // Chew and shove the blocks in the way.
            foreach (var b in Blocks)
            {
                if (b.Broken || b.Background) continue;
                float ddx = b.X - cx, ddy = b.Y - cy, rr = b.Radius + 14f;
                if (ddx * ddx + ddy * ddy > rr * rr) continue;
                if (Distance(b, cx, cy, out _, out _) >= 14f) continue;
                float chew = BeamResist(b.Mat) >= 2f ? 2f : 6f;
                DamageBlock(b, chew);
                if (!b.Broken)
                {
                    float push = Math.Min(30f, 3000f / Math.Max(1f, b.Mass));
                    _physics?.Impulse(b, m.DigDX * push, m.DigDY * push + 4f, 0);
                }
            }
            if (Tick % 5 == 0) Digs.Add(new DigEvent { X = cx, Y = cy });

            float nx = m.X + m.DigDX * speed, ny = m.Y + m.DigDY * speed;
            if (stone || BoxHit(nx, ny, woodAtFeet: false))
            {
                // Something hard ahead: try to slip past it, else stop.
                if (!BoxHit(nx, ny + 1, false)) { m.X = nx; m.Y = ny + 1; }
                else if (stone) m.DigTime = 0; // blocks: keep chewing until time runs out
            }
            else { m.X = nx; m.Y = ny; }
            if (m.Y < WaterLevel - 6) { m.DigTime = 0; }
            if (m.DigTime <= 0)
            {
                m.DigTime = 0;
                Unstick(m);
                m.Grounded = false; m.FallStartY = m.Y; m.VX = m.VY = 0;
            }
        }

        /// <summary>A mole walking into a light block shoves it a little (so rubble can be cleared by hand).</summary>
        void PushBlocksAhead(Mole m, int dir)
        {
            float x0 = m.X + dir * (Mole.HalfW + 1) - 1, x1 = x0 + 2, y0 = m.Y + 2, y1 = m.Y + Mole.H;
            foreach (var b in Blocks)
            {
                if (b.Broken || b.Background || b.IsStairs) continue;
                // Only rubble gives way. Leaning on a standing wall used to wake the whole tower and drag it along.
                if (b.InPlace) continue;
                if (!BoxOverlaps(b, Math.Min(x0, x1), y0, Math.Max(x0, x1), y1)) continue;
                float dv = b.IsFoam ? 1f : Math.Min(4f, 2000f / Math.Max(1f, b.Mass));
                if (dv < 0.3f) continue;
                _physics?.Impulse(b, dir * dv, 0, 0);
            }
        }
    }
}
