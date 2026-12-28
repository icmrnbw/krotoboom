using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// Acid: runs over what it is poured on and eats it for a turn or two, soaks through to what is below,
    /// etches pits in the ground and burns the moles that stand in it. Concrete, brick and steel go
    /// fast, wood slowly, glass hardly at all. Rain washes it away.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Where acid has just landed or is being neutralised, for hiss and steam.</summary>
        public readonly List<DigEvent> AcidHits = new List<DigEvent>();

        /// <summary>Hit points a block loses per second when it is covered in acid.</summary>
        public static float AcidRate(byte m) => m switch
        {
            Mat.Steel => 15f, Mat.RConcrete => 13f, Mat.Concrete => 11f, Mat.Brick => 7f,
            Mat.Wood => 2.4f, Mat.Stairs => 2.4f, Mat.Straw => 1.6f, Mat.Foam => 14f, Mat.Glass => 0.03f, _ => 5f,
        };

        /// <summary>The same for a cable, and how fast it drips off again: one flask takes a good half of its strength, unless somebody washes it off.</summary>
        const float CableAcid = 14f, CableDries = 0.07f;

        const int FlaskDrops = 96, BarrelDrops = 60;
        /// <summary>How long a drop goes on eating, on a block and on the ground.</summary>
        const float AcidSeconds = 42f, GroundSeconds = 15f;

        /// <summary>A flask or a barrel breaks: everything in it splashes away from what it hit.</summary>
        void SplashAcid(float x, float y, int count, float speed, float vx, float vy)
        {
            foreach (var m in Moles)
                if (m.Alive && BlastDistance(m, x, y) < 26f) Hurt(m, 8, Harm.Acid);
            foreach (var b in _cables) if (!b.Broken && !b.Rope.Cut && b.Foam <= 0 && DistanceTo(b, x, y) < 26f) b.Acid = 1.2f;     // it runs into the strands and stays there
            Spill(Liquid.Acid, x, y, count, speed, vx * 0.28f, vy * 0.1f);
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
            for (int i = DropCount - 1; i >= 0; i--)
            {
                ref var d = ref Drops[i];
                if ((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) > 44f * 44f) continue;
                if (d.Kind == Liquid.Acid) { if (AcidHits.Count < 12) AcidHits.Add(new DigEvent { X = d.X, Y = d.Y }); RemoveDrop(i); }
                else { d.Fire = 0; d.Foam = FoamSeconds; }
            }
            foreach (var m in Moles) if ((m.Oil > 0 || m.Blaze > 0) && BlastDistance(m, x, y) < 40f) Wash(m);
            GroundFires.RemoveAll(f => (f.X - x) * (f.X - x) + (f.Y - y) * (f.Y - y) < 44f * 44f);
        }

        /// <summary>Do burning blocks hurt this mole, or nearly? Gives the angle to spray at.</summary>
        public bool FireNear(Mole m, out float angle)
        {
            angle = 0; float best = 22f;
            if (m.Blaze > 0) { angle = (float)Math.Atan2(-HandY, 34f * m.Facing); return true; }
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (d.Fire <= 0 || Math.Abs(d.X - m.X) > 34f || Math.Abs(d.Y - m.Y) > 30f) continue;
                angle = (float)Math.Atan2(d.Y - (m.Y + HandY), d.X - m.X); return true;
            }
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
            for (int i = 0; best <= 0 && i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (d.Kind == Liquid.Acid && Math.Abs(d.X - m.X) < 40f && Math.Abs(d.Y - m.Y) < 30f) { best = 1; angle = (float)Math.Atan2(d.Y - (m.Y + HandY), d.X - m.X); }
            }
            return best > 0;
        }

        void StepAcid()
        {
            bool tick = Tick % 30 == 0, rain = DouseChance > 0;
            // How much of it lies on what.
            foreach (var b in Blocks) { b.Soak = 0; if (b.Foam > 0) b.Foam -= Dt; }
            bool dug = false; var pit = DirtyRect.Empty;
            for (int i = DropCount - 1; i >= 0; i--)
            {
                ref var d = ref Drops[i];
                if (d.Kind != Liquid.Acid) continue;
                if (d.Y < WaterLevel) { RemoveDrop(i); continue; }
                if (d.Speed2 > 1.6f && Bites(ref d)) { RemoveDrop(i); continue; }
                var b = d.On >= 0 ? Blocks[d.On] : null;
                if (b != null && b.Foam > 0) { d.Left -= Dt * 1.6f; if ((Tick + i) % 20 == 0) AcidHits.Add(new DigEvent { X = d.X, Y = d.Y }); }
                else if (b != null) { b.Soak += d.Left; d.Left -= Dt / AcidSeconds; }
                else if (d.On == OnGround && !(d.Life < 0.5f))
                {
                    d.Left -= Dt / GroundSeconds;
                    if ((Tick + i * 41) % 160 == 0)                      // a shallow bite out of the ground, a bit to one side: basins, not shafts
                    {
                        float aside = ((float)_rng.NextDouble() * 2f - 1f) * 8f;
                        var c = Mask.Carve((int)Math.Round(d.X + d.NY * aside), (int)Math.Round(d.Y - d.NX * aside), 7, 0.75f, 1);
                        pit.Add(c); dug = true;
                    }
                }
                else if (d.Crowd > 0) d.Left -= Dt / AcidSeconds * 0.5f;
                if (rain) d.Left -= Dt / 14f;
                if (d.Left < 0.12f) RemoveDrop(i);
            }
            if (dug) { Mask.Crumble(pit); Dirty.Add(pit); GroundDirty.Add(pit); }

            foreach (var b in Blocks)
            {
                if (b.Soak <= 0 && b.Acid <= 0) continue;
                if (b.Broken || b.Y < WaterLevel) { b.Acid = 0; continue; }
                float film = Math.Min(1.2f, b.Soak * 0.085f);
                b.Acid = film > b.Acid ? Math.Min(film, b.Acid + 0.9f * Dt) : Math.Max(film, b.Acid - (rain ? 0.09f : b.Rope != null ? CableDries : 0.02f) * Dt);
                if (b.Rope == null) DamageBlock(b, AcidRate(b.Mat) * Math.Min(1f, b.Acid) * Dt);
                else if (b.Rope.Eaten != Tick) { b.Rope.Eaten = Tick; DamageBlock(b, CableAcid * Math.Min(1f, b.Acid) * Dt); }     // once, however many links are wet
                b.Eaten = Math.Min(1f, b.Eaten + Dt * 0.03f * Math.Min(1f, b.Acid * 2f));
                if (b.Rope != null && !b.Broken && (Tick + b.Id * 7) % 22 == 0 && AcidHits.Count < 12 && b.Acid > 0.1f) AcidHits.Add(new DigEvent { X = b.X, Y = b.Y - b.Radius * 0.5f });
                if (!tick || b.Acid <= 0.3f || b.Foam > 0 || b.Rope != null) continue;
                for (int k = 1 + (int)(b.Soak / 9f); k > 0; k--) if (_rng.NextDouble() < 0.3) SoakThrough(b);
            }

            if (!tick) return;
            foreach (var m in Moles) if (m.Grounded && Feels(m) && InAcid(m)) Hurt(m, 2, Harm.Acid);
        }

        /// <summary>A drop that splashes against a mole burns it. No more than a bite in a while, however much rains down on it.</summary>
        bool Bites(ref Drop d)
        {
            foreach (var m in Moles)
            {
                if (!m.Alive || Math.Abs(d.X - m.X) > Mole.HitHalfW || d.Y < m.Y || d.Y > m.Y + Mole.HitH) continue;
                if (Tick - m.Bitten < 5) return false;
                m.Bitten = Tick; Hurt(m, 1, Harm.Acid);
                return true;
            }
            return false;
        }

        /// <summary>Does it stand in acid, or on something that is wet with it?</summary>
        public bool InAcid(Mole m)
        {
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (d.Kind == Liquid.Acid && Math.Abs(d.X - m.X) < 13f && d.Y > m.Y - 6f && d.Y < m.Y + 16f) return true;
            }
            return m.On != null && m.On.Acid > 0.4f;
        }

        /// <summary>One of the drops lying on a block comes out underneath.</summary>
        void SoakThrough(Block b)
        {
            int from = DropCount == 0 ? 0 : _rng.Next(DropCount);
            for (int k = 0; k < DropCount; k++)
            {
                int i = (from + k) % DropCount;
                ref var d = ref Drops[i];
                if (d.On != b.Id || d.Kind != Liquid.Acid || d.NY < 0.5f) continue;
                // Through this block and through what it lies on, as long as there is a room below them.
                float y = d.Y - Skin - 2f, end = y - 90f; Block under = b;
                while (y > end)
                {
                    if (Distance(under, d.X, y, out _, out _) < Skin) { y -= 1f; continue; }
                    var next = BlockAt(d.X, y - 2f, Skin);
                    if (next == null || next == under) break;
                    under = next; under.Acid = Math.Max(under.Acid, 0.35f); y -= 1f;
                }
                if (y <= end || SolidAt(d.X, y)) return;
                d.Y = y; d.VX = d.VY = 0; d.On = InAir; d.Still = 0;
                return;
            }
        }
    }
}
