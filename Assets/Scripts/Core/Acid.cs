using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>A drop of acid in the air.</summary>
    public sealed class AcidDrop { public float X, Y, VX, VY, Amount; public Block From; }
    /// <summary>A puddle of acid sinking into the ground.</summary>
    public sealed class AcidPool { public float X, Y, Life; }

    /// <summary>
    /// Acid: eats the blocks it lands on for a couple of turns, drips through to what is below them,
    /// etches pits in the ground and burns the moles that stand in it. Concrete, brick and steel go
    /// fast, wood slowly, glass hardly at all. Rain washes it away.
    /// </summary>
    public sealed partial class World
    {
        public readonly List<AcidDrop> AcidDrops = new List<AcidDrop>();
        public readonly List<AcidPool> AcidPools = new List<AcidPool>();
        /// <summary>Drops that have just landed, for hiss and steam.</summary>
        public readonly List<DigEvent> AcidHits = new List<DigEvent>();

        /// <summary>Hit points a block loses per second when it is covered in acid.</summary>
        public static float AcidRate(byte m) => m switch
        {
            Mat.Steel => 15f, Mat.RConcrete => 13f, Mat.Concrete => 11f, Mat.Brick => 7f,
            Mat.Wood => 2.4f, Mat.Stairs => 2.4f, Mat.Straw => 1.6f, Mat.Foam => 14f, Mat.Glass => 0.03f, _ => 5f,
        };

        const float DropAmount = 0.3f;

        /// <summary>A flask or a barrel breaks: drops fly in all directions.</summary>
        void SplashAcid(float x, float y, int count, float speed)
        {
            foreach (var m in Moles)
                if (m.Alive && BlastDistance(m, x, y) < 26f) Hurt(m, 8);
            for (int i = 0; i < count; i++)
            {
                double a = Math.PI * (0.08 + 0.84 * (i + _rng.NextDouble()) / count);
                float s = speed * (0.45f + 0.75f * (float)_rng.NextDouble());
                AcidDrops.Add(new AcidDrop { X = x, Y = y + 5, VX = (float)Math.Cos(a) * s, VY = (float)Math.Sin(a) * s, Amount = DropAmount });
            }
        }

        // ---------------- soda foam ----------------

        /// <summary>Where foam has just landed.</summary>
        public readonly List<DigEvent> FoamHits = new List<DigEvent>();
        const float FoamSeconds = 60f; // about a turn

        /// <summary>Foam washes acid and fire off everything close by and keeps new acid away for about a turn.</summary>
        void FoamHit(float x, float y)
        {
            const float r = 30f;
            FoamHits.Add(new DigEvent { X = x, Y = y });
            foreach (var b in Blocks)
            {
                if (b.Broken) continue;
                float dx = b.X - x, dy = b.Y - y, rr = b.Radius + r;
                if (dx * dx + dy * dy > rr * rr || DistanceTo(b, x, y) > r) continue;
                b.Acid = 0; b.Burning = false; b.Foam = FoamSeconds;
            }
            AcidPools.RemoveAll(p => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) < 44f * 44f);
            GroundFires.RemoveAll(f => (f.X - x) * (f.X - x) + (f.Y - y) * (f.Y - y) < 44f * 44f);
        }

        /// <summary>Do burning blocks hurt this mole, or nearly? Gives the angle to spray at.</summary>
        public bool FireNear(Mole m, out float angle)
        {
            angle = 0; float best = 22f;
            foreach (var b in Blocks)
            {
                if (b.Broken || !b.Burning) continue;
                float dx = m.X - b.X, dy = m.CenterY - b.Y, rr = b.Radius + 24f;
                if (dx * dx + dy * dy > rr * rr) continue;
                float d = Distance(b, m.X, m.CenterY, out float nx, out float ny);
                bool floor = ny > 0.7f; if (floor && d < 22f) d -= 12f;   // the floor under its feet matters most
                if (d >= best) continue;
                best = d; angle = floor ? (float)Math.Atan2(-HandY, 34f * m.Facing) : (float)Math.Atan2(-ny, -nx); // at the floor just before its feet
            }
            return best < 22f;
        }

        /// <summary>Is there acid close enough for this mole to wash off? Gives the angle to spray at (for the bot).</summary>
        public bool AcidNear(Mole m, out float angle)
        {
            angle = 0; float best = 0;
            foreach (var b in Blocks)
            {
                if (b.Broken || b.Acid < 0.3f) continue;
                float dx = b.X - m.X, dy = b.Y - (m.Y + HandY), d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d > 200f || b.Acid <= best) continue;
                best = b.Acid; angle = (float)Math.Atan2(dy, dx);
            }
            return best > 0;
        }

        void StepAcid()
        {
            for (int i = AcidDrops.Count - 1; i >= 0; i--)
            {
                var d = AcidDrops[i];
                d.VY -= G * Dt;
                float dx = d.VX * Dt, dy = d.VY * Dt;
                int n = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / 2f));
                bool gone = false;
                for (int k = 0; k < n && !gone; k++)
                {
                    d.X += dx / n; d.Y += dy / n;
                    foreach (var m in Moles)
                        if (m.Alive && Math.Abs(d.X - m.X) < Mole.HitHalfW && d.Y > m.Y && d.Y < m.Y + Mole.HitH) { Hurt(m, 3); gone = true; break; }
                    if (gone) break;
                    var b = BlockAt(d.X, d.Y, 1);
                    if (b != null && b != d.From)
                    {
                        if (b.Foam <= 0) b.Acid = Math.Min(1.2f, b.Acid + d.Amount);
                        gone = true;
                    }
                    else if (Mask.Solid((int)Math.Floor(d.X), (int)Math.Floor(d.Y)))
                    {
                        AcidPools.Add(new AcidPool { X = d.X, Y = d.Y + 2, Life = 4f + 14f * d.Amount });
                        gone = true;
                    }
                }
                if (gone) AcidHits.Add(new DigEvent { X = d.X, Y = d.Y });
                if (gone || d.Y < WaterLevel || AcidDrops.Count > 400) AcidDrops.RemoveAt(i);
            }

            float wash = DouseChance > 0 ? 4f : 1f;
            bool tick = Tick % 30 == 0;
            foreach (var b in Blocks)
            {
                if (b.Foam > 0) b.Foam -= Dt;
                if (b.Acid <= 0) continue;
                if (b.Broken) { Drip(b, 3, b.Acid / 3f); b.Acid = 0; continue; } // the rest pours down through the hole
                if (b.Y < WaterLevel) { b.Acid = 0; continue; }
                DamageBlock(b, AcidRate(b.Mat) * Math.Min(1f, b.Acid) * Dt);
                b.Eaten = Math.Min(1f, b.Eaten + Dt * 0.03f);
                b.Acid = Math.Max(0, b.Acid - 0.012f * wash * Dt);
                if (tick && b.Acid > 0.25f && _rng.NextDouble() < 0.22) { Drip(b, 1, 0.12f); b.Acid -= 0.06f; }
            }

            for (int i = AcidPools.Count - 1; i >= 0; i--)
            {
                var p = AcidPools[i];
                p.Life -= Dt * wash;
                if (!SolidAt(p.X, p.Y - 2)) p.Y -= 2f;
                if (p.Life <= 0 || p.Y < WaterLevel) { AcidPools.RemoveAt(i); continue; }
                if ((Tick + i * 7) % 24 == 0)
                {
                    var c = Mask.Carve((int)Math.Round(p.X), (int)Math.Round(p.Y) - 2, 5, 0.6f, 1);
                    Dirty.Add(c); GroundDirty.Add(c);
                }
            }

            if (!tick) return;
            foreach (var m in Moles)
            {
                if (!m.Grounded || !Feels(m)) continue;
                bool wet = false;
                foreach (var p in AcidPools) if (Math.Abs(p.X - m.X) < 13f && Math.Abs(p.Y - m.Y) < 12f) { wet = true; break; }
                if (!wet) { var b = BlockAt(m.X, m.Y - 3f, 2); wet = b != null && b.Acid > 0.15f; }
                if (wet) Hurt(m, 2);
            }
        }

        /// <summary>Lets drops fall from the underside of a block.</summary>
        void Drip(Block b, int count, float amount)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue;
            for (int i = 0; i < b.Verts.Length; i++) { b.World(i, out float x, out float y); x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); }
            for (int i = 0; i < count; i++)
                AcidDrops.Add(new AcidDrop { X = x0 + (x1 - x0) * (float)_rng.NextDouble(), Y = b.Broken ? b.Y : y0 - 1f, Amount = amount, From = b });
        }
    }
}
