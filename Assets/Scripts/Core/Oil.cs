using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// Oil in the depths. It lies closed in pockets of the ground until somebody opens one: then it runs down the
    /// slopes, spurts out of craters and floats on water. Anything hot sets it alight, and it burns for a long time.
    /// It sticks to moles, and a mole black with oil burns like a torch. Soda foam puts it all out and washes it off.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Moles that have just caught fire, and places where oil has just been lit, for the picture and the sound.</summary>
        public readonly List<Mole> Torches = new List<Mole>();
        public readonly List<DigEvent> OilLit = new List<DigEvent>();

        /// <summary>How long a drop burns when it lies on the surface.</summary>
        const float OilSeconds = 11f;
        /// <summary>How long a mole black with oil burns, and what it costs every half a second.</summary>
        const float TorchSeconds = 7f; const int TorchHurts = 2;

        /// <summary>The hollow round a point as pairs of pixels: what air there is within a box that hangs together with the point.</summary>
        static HashSet<(int x, int y)> Hollow(TerrainMask mask, float x, float y, float rx, float ry)
        {
            var hollow = new HashSet<(int x, int y)>(); var open = new Stack<(int x, int y)>(); int x0 = (int)(x / 2), y0 = (int)(y / 2);
            void Look(int cx, int cy) { if (Math.Abs(cx - x0) <= rx * 0.7f && Math.Abs(cy - y0) <= ry * 0.7f && !mask.Solid(cx * 2, cy * 2) && hollow.Add((cx, cy))) open.Push((cx, cy)); }
            Look(x0, y0);
            while (open.Count > 0) { var (cx, cy) = open.Pop(); Look(cx + 1, cy); Look(cx - 1, cy); Look(cx, cy + 1); Look(cx, cy - 1); }
            return hollow;
        }

        /// <summary>Fills a hollow in the ground with oil, up to its ceiling.</summary>
        public void FillPocket(float x, float y, float rx, float ry)
        {
            const float step = 7.4f;
            int row = 0, first = DropCount; var hollow = Hollow(Mask, x, y, rx, ry);
            for (float py = y - ry * 1.4f; py <= y + ry * 1.4f; py += step * 0.866f, row++)
                for (float px = x - rx * 1.4f + (row & 1) * step * 0.5f; px <= x + rx * 1.4f; px += step)
                {
                    if (DropCount >= MostDrops - 60 || !hollow.Contains(((int)px / 2, (int)py / 2)) || Mask.Solid((int)px, (int)py) || Bank(px, py, out float deep, out _, out _) && deep > 0.8f) continue;
                    Drops[Pour(Liquid.Oil, px, py, 0, 0)].Still = RestTicks + 1;
                }
            // What lies on what: only the surface shines and burns.
            for (int i = first; i < DropCount; i++)
                for (int k = first; k < DropCount; k++)
                {
                    float dx = Math.Abs(Drops[k].X - Drops[i].X), dy = Drops[k].Y - Drops[i].Y;
                    if (dy > dx * 0.7f && dx * dx + dy * dy < 11f * 11f) Drops[i].Above++;
                }
            Wells.Add(new OilWell { X = x, Y = y, RX = rx * 1.4f, RY = ry * 1.4f });
        }

        /// <summary>A pocket of oil. It stands under pressure: opened towards the sky, it throws up a fountain.</summary>
        public sealed class OilWell
        {
            public float X, Y, RX, RY, VentX, VentY;
            public float Gush = -1;     // seconds the fountain goes on; -1 = still closed
            public bool Holds(ref Drop d) => d.Kind == Liquid.Oil && Math.Abs(d.X - X) < RX && Math.Abs(d.Y - Y) < RY;
        }
        public readonly List<OilWell> Wells = new List<OilWell>();
        /// <summary>Pockets that have just been opened.</summary>
        public readonly List<OilWell> Gushers = new List<OilWell>();
        const float GushSeconds = 2.2f;

        void StepWells()
        {
            foreach (var w in Wells)
            {
                if (w.Gush == 0) continue;
                if (w.Gush < 0)
                {
                    if (_dug.IsEmpty || _dug.XMax < w.X - w.RX || _dug.XMin > w.X + w.RX || _dug.YMax < w.Y - w.RY || _dug.YMin > w.Y + w.RY) continue;
                    if (Vent(w)) { w.Gush = GushSeconds; Gushers.Add(w); }
                    continue;
                }
                w.Gush = Math.Max(0, w.Gush - Dt);
                // What lies deepest is pressed out through the hole.
                int from = -1; float far = 0;
                for (int i = Tick % 2; i < DropCount; i += 2)
                {
                    ref var d = ref Drops[i];
                    if (!w.Holds(ref d) || d.Y > w.VentY - 4f && Math.Abs(d.X - w.VentX) < 14f) continue;
                    float f = Math.Abs(d.X - w.VentX) + (w.VentY - d.Y) * 1.5f;
                    if (f > far) { far = f; from = i; }
                }
                if (from < 0) { w.Gush = 0; continue; }
                ref var o = ref Drops[from];
                float k = 0.55f + 0.45f * w.Gush / GushSeconds;
                Rouse(o.X, o.Y, Reach);
                o.X = w.VentX + ((float)_rng.NextDouble() - 0.5f) * 12f; o.Y = w.VentY + 5f;
                o.VX = ((float)_rng.NextDouble() - 0.5f) * 3.4f; o.VY = (8f + 2.6f * (float)_rng.NextDouble()) * k; o.On = InAir; o.Still = 0;
            }
        }

        /// <summary>Finds the hole of a pocket: oil with nothing but air above it.</summary>
        bool Vent(OilWell w)
        {
            float best = float.MaxValue;
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (!w.Holds(ref d)) continue;
                bool free = true;
                for (int k = 1; k <= 7 && free; k++) free = !SolidAt(d.X, d.Y + k * 9f);
                float off = Math.Abs(d.X - w.X) - d.Y;
                if (!free || off >= best) continue;
                best = off; w.VentX = d.X; w.VentY = d.Y;
            }
            return best < float.MaxValue;
        }

        void StepOil()
        {
            StepWells();
            bool tick = Tick % 30 == 0; int burning = 0;
            for (int i = DropCount - 1; i >= 0; i--)
            {
                ref var d = ref Drops[i];
                if (d.Kind != Liquid.Oil) continue;
                if (d.Foam > 0) d.Foam -= Dt;
                if (Abyss && d.Y < WaterLevel - 10f) { RemoveDrop(i); continue; }
                if ((!d.Asleep || (Tick + i) % 10 == 0) && Smears(ref d)) { RemoveDrop(i); continue; }
                if (d.On == OnWater) { d.Left -= Dt / 90f; if (d.Left < 0.15f) { RemoveDrop(i); continue; } }
                var b = d.On >= 0 ? Blocks[d.On] : null;
                if (d.Fire <= 0) { if (b != null && b.Burning && (Tick + i) % 12 == 0) Ignite(ref d); continue; }
                burning++;
                if (FireWaits) continue;
                d.Fire += Dt;
                d.Left -= Dt / OilSeconds * (d.Above == 0 ? 1f : 0.12f) * (DouseChance > 0 ? 1.5f : 1f);     // it burns off from the top
                if (d.Left < 0.15f) { RemoveDrop(i); continue; }
                if ((Tick + i * 5) % 9 == 0) Spread(d.X, d.Y);
                if (b != null && (Tick + i * 7) % 30 == 0 && Burnable(b) && _rng.NextDouble() < 0.1 + 0.4 * Materials.Flammability(b.Mat)) b.Burning = true;
            }
            if (Tick % 12 == 0 && DropCount > 0)
            {
                foreach (var f in GroundFires) LightOil(f.X, f.Y + 4f, 17f);
                foreach (var m in Moles) if (m.Blaze > 0) LightOil(m.X, m.Y + 6f, 18f);
            }
            foreach (var m in Moles)
            {
                if (m.Scorched > 0) m.Scorched -= Dt;
                if (m.Oil <= 0 && m.Blaze <= 0) continue;
                if (m.Drowned || m.Y < WaterLevel - 2) { m.Oil = m.Blaze = 0; continue; }
                if (m.Blaze > 0)
                {
                    if (FireWaits && !m.WalkingThisTick) continue;
                    m.Oil = Math.Max(0, m.Oil - m.Oil * Dt / m.Blaze);
                    m.Blaze -= Dt;
                    if (tick && Feels(m)) Hurt(m, TorchHurts, Harm.Fire);
                    if (tick && DouseChance > 0 && _rng.NextDouble() < DouseChance) m.Blaze = 0;
                    if (m.Blaze <= 0) { m.Blaze = m.Oil = 0; m.Scorched = 6f; }
                    if (tick && m.On != null && Burnable(m.On) && _rng.NextDouble() < 0.15) m.On.Burning = true;
                }
                else if (tick && Hot(m)) SetAlight(m);
            }
            if (!tick || burning == 0) return;
            foreach (var m in Moles) if (m.Blaze <= 0 && Feels(m) && OnFire(m)) Hurt(m, 2, Harm.Fire);
        }

        /// <summary>Does it stand in burning oil?</summary>
        public bool OnFire(Mole m)
        {
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (d.Fire > 0 && Math.Abs(d.X - m.X) <= 15f && d.Y >= m.Y - 12f && d.Y <= m.Y + 30f) return true;
            }
            return false;
        }

        /// <summary>Oil that touches a mole stays on it. True when the drop is used up by that.</summary>
        bool Smears(ref Drop d)
        {
            foreach (var m in Moles)
            {
                if (!m.Alive || Math.Abs(d.X - m.X) > Mole.HitHalfW - 2 || d.Y < m.Y - 2f || d.Y > m.Y + Mole.HitH) continue;
                if (d.Fire > 0 && (m.Scorched <= 0 || m.Oil > 0.3f)) { m.Oil = Math.Max(m.Oil, 0.3f); SetAlight(m); }
                if (m.Oil >= 1f || d.Foam > 0 || d.Fire > 0) return false;
                m.Oil = Math.Min(1f, m.Oil + 0.17f * d.Left);
                return true;
            }
            return false;
        }

        /// <summary>Is there fire so close to a mole that the oil on it catches it?</summary>
        bool Hot(Mole m)
        {
            foreach (var f in GroundFires) if (Math.Abs(m.X - f.X) < 18f && m.Y > f.Y - 12f && m.Y < f.Y + 24f) return true;
            foreach (var o in Moles) if (o != m && o.Blaze > 0 && Math.Abs(o.X - m.X) < 26f && Math.Abs(o.Y - m.Y) < 40f) return true;
            foreach (var b in Blocks) if (b.Burning && !b.Broken && Math.Abs(b.X - m.X) < b.Radius + 20f && Math.Abs(b.Y - m.CenterY) < b.Radius + 20f && Distance(b, m.X, m.CenterY, out _, out _) < 16f) return true;
            return false;
        }

        public void SetAlight(Mole m)
        {
            if (!m.Alive || m.Drowned || m.Blaze > 0) return;
            m.Blaze = 2.5f + (TorchSeconds - 2.5f) * m.Oil;
            Torches.Add(m);
        }

        /// <summary>So black with oil that a spark would be a misfortune? Gives the angle to spray at: the floor before its feet.</summary>
        public bool Smeared(Mole m, out float angle) { angle = (float)Math.Atan2(-HandY, 34f * m.Facing); return m.Oil > 0.35f; }

        /// <summary>Washes a mole: no oil on it, no fire.</summary>
        public void Wash(Mole m) { m.Oil = m.Blaze = 0; }

        void Ignite(ref Drop d)
        {
            if (d.Fire > 0 || d.Foam > 0 || d.Kind != Liquid.Oil) return;
            d.Fire = Dt;
            if (OilLit.Count < 6) OilLit.Add(new DigEvent { X = d.X, Y = d.Y });
        }

        /// <summary>The flames run on to a neighbour.</summary>
        void Spread(float x, float y)
        {
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (d.Fire > 0 || d.Kind != Liquid.Oil) continue;
                float dx = d.X - x, dy = d.Y - y;
                if (dx * dx + dy * dy < 16f * 16f && _rng.NextDouble() < 0.4) Ignite(ref d);
            }
        }

        /// <summary>Something hot at a point: the oil round it catches fire, and so do moles that are covered with it.</summary>
        void LightOil(float x, float y, float r)
        {
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (d.Fire <= 0 && d.Kind == Liquid.Oil && (d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) < r * r) Ignite(ref d);
            }
            foreach (var m in Moles) if (m.Oil > 0.05f && m.Blaze <= 0 && BlastDistance(m, x, y) < r) SetAlight(m);
        }

        /// <summary>The same along a burning ray.</summary>
        void LightOil(float x0, float y0, float x1, float y1)
        {
            float dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy + 1e-3f;
            for (int i = 0; i < DropCount; i++)
            {
                ref var d = ref Drops[i];
                if (d.Fire > 0 || d.Kind != Liquid.Oil) continue;
                float t = ((d.X - x0) * dx + (d.Y - y0) * dy) / l2; t = t < 0 ? 0 : t > 1 ? 1 : t;
                float ex = x0 + dx * t - d.X, ey = y0 + dy * t - d.Y;
                if (ex * ex + ey * ey < 11f * 11f) Ignite(ref d);
            }
        }
    }
}
