using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    public enum NukeBeat : byte { Blast, Wave, SunOut, SunBack }

    /// <summary>One moment in the life of the great bomb, for the picture and the sound.</summary>
    public struct NukeEvent { public NukeBeat Beat; public float X, Y; }

    /// <summary>
    /// The bomb that goes up into the sky and nowhere else. High above everything it bursts, a wave of air comes
    /// down and makes the houses tremble, the sun burns out, and burning pieces rain on everybody who has no
    /// roof over the head, whichever side he is on.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>How far from straight up it can be sent, radians.</summary>
        public const float SkyCone = 0.87f;
        /// <summary>Whole turns without a sun.</summary>
        public const int DarkTurns = 4;
        /// <summary>Burning pieces, and which part of them comes down around the place under the blast.</summary>
        public const int Cinders = 42;
        const float CinderNear = 0.45f, CinderSpread = 230f;
        const float WaveStart = 0.25f, WaveSpeed = 1000f, SunOutAt = 2.1f;
        const float SkyEdge = 60f;

        /// <summary>The height at which it bursts: above everything that stands here.</summary>
        public float High;
        /// <summary>Turns that begin in the dark, the running one included; 0 = the sun is shining.</summary>
        public int Dark { get; private set; }
        public readonly List<NukeEvent> NukeBeats = new List<NukeEvent>();

        sealed class Fallout { public float X, Y, Age; public bool Waved; }
        Fallout _fallout;

        /// <summary>Burning pieces are in the air, or on their way.</summary>
        public bool Raining => _fallout != null || Projectiles.Exists(p => p.Type == WeaponType.Cinder) || _volley.Exists(l => l.P.Type == WeaponType.Cinder);

        /// <summary>The nearest direction in which it can be fired.</summary>
        public static float Skyward(float angle)
        {
            double off = Math.IEEERemainder(angle - Math.PI / 2, Math.PI * 2);
            return (float)(Math.PI / 2 + Math.Max(-SkyCone, Math.Min(SkyCone, off)));
        }

        /// <summary>
        /// Follows its way into the sky: to the point where it bursts, or to what stops it. Planks, straw and glass
        /// it goes through; walls, ceilings and earth it does not. At the edge of the place it turns straight up.
        /// </summary>
        public bool SkyOpen(Mole m, float angle, out float x, out float y, List<(float x, float y)> path = null)
        {
            angle = Skyward(angle);
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            Muzzle(m, dx, dy, out x, out y);
            for (int i = 0; y < High; i++)
            {
                if (HardAt(x, y)) return false;
                x += dx * 4f; y += dy * 4f; if (AtTheEdge(ref x)) dx = 0;
                if (path != null && i % 6 == 0) path.Add((x, y));
            }
            return true;
        }

        bool AtTheEdge(ref float x)
        {
            if (x >= SkyEdge && x <= Mask.Width - SkyEdge) return false;
            x = Math.Max(SkyEdge, Math.Min(Mask.Width - SkyEdge, x));
            return true;
        }

        static bool Thin(byte m) => m is Mat.Wood or Mat.Stairs or Mat.Straw or Mat.Glass or Mat.Foam;

        bool HardAt(float x, float y)
        {
            int xi = (int)x, yi = (int)y;
            if (Mask.Solid(xi, yi) || Mask.Solid(xi - 5, yi) || Mask.Solid(xi + 5, yi) || Mask.Solid(xi, yi + 5)) return true;
            var near = _grid.Around(x - 5f, y - 5f, x + 5f, y + 5f);
            while (near.Next(out int i))
            {
                var b = Blocks[i];
                if (!b.Broken && !b.Background && !Thin(b.Mat) && DistanceTo(b, x, y) < 5f) return true;
            }
            return false;
        }

        /// <summary>One tick on its way up: heavy at first, then faster and faster, and straight on.</summary>
        int Climb(Projectile p, bool events)
        {
            float v = (float)Math.Sqrt(p.VX * p.VX + p.VY * p.VY) + 1e-3f, faster = Math.Min(1150f, v + 980f * Dt) / v;
            p.VX *= faster; p.VY *= faster;
            p.X += p.VX * Dt; p.Y += p.VY * Dt;
            if (AtTheEdge(ref p.X)) p.VX = 0;
            if (events && Tick % 2 == 0)
            {
                var near = _grid.Around(p.X - 9f, p.Y - 9f, p.X + 9f, p.Y + 9f);
                while (near.Next(out int i))
                {
                    var b = Blocks[i];
                    if (!b.Broken && !b.Background && Thin(b.Mat) && DistanceTo(b, p.X, p.Y) < 9f) DamageBlock(b, 1000f);
                }
            }
            return p.Y >= High ? 1 : 0;
        }

        /// <summary>It bursts. What rains down is on its way from this moment on.</summary>
        void BurstInTheSky(float x, float y)
        {
            _fallout = new Fallout { X = x, Y = y };
            Weather = WeatherKind.Clear;                        // it sweeps the clouds away: nobody shall miss what comes
            NukeBeats.Add(new NukeEvent { Beat = NukeBeat.Blast, X = x, Y = y });
            foreach (var g in GasClouds) if (g.Marsh && Math.Abs(g.X - x) < 500f) g.Lit = true;
            float left = Side * 0.7f, right = Mask.Width - left;
            int near = (int)(Cinders * CinderNear), far = Cinders - near;
            for (int i = 0; i < Cinders; i++)
            {
                // Around the place under the blast by chance, over the rest evenly, so that no side is spared.
                float u = (float)_rng.NextDouble();
                float tx = i < near ? x + (float)(Rnd() + Rnd() + Rnd()) * CinderSpread : left + (right - left) * ((i - near) * 7 % far + u) / far;
                if (tx < left || tx > right) tx = left + (right - left) * u;
                float late = 1.5f + 5.6f * (float)Math.Pow(i * 5 % Cinders / (float)Cinders, 0.85) + 0.25f * u;
                if (i % 3 == 0) Lob(WeaponType.Cinder, x + (float)Rnd() * 60f, y + (float)Rnd() * 40f, tx, Low(tx), 2.4f + 0.7f * u, Math.Min(late, 3.2f)); // thrown out by the blast
                else Lob(WeaponType.Cinder, tx + (0.4f + 0.6f * u) * (x < tx ? -170f : 170f), High + 160f + 140f * u, tx, Low(tx), 1.9f + 0.5f * u, late);     // out of the cloud above
            }
        }

        /// <summary>Somewhere near the ground at this place: what a falling thing is aimed at.</summary>
        float Low(float x)
        {
            int xi = Math.Max(0, Math.Min(Mask.Width - 1, (int)x));
            for (int y = (int)Math.Min(Mask.Height - 1, High); y > WaterLevel; y -= 6) if (Mask.Solid(xi, y)) return y;
            return WaterLevel;
        }

        void StepNuke()
        {
            var f = _fallout;
            if (f == null) return;
            float r0 = (f.Age - WaveStart) * WaveSpeed, r1 = r0 + Dt * WaveSpeed;
            bool dark = f.Age >= SunOutAt;
            f.Age += Dt;
            if (r1 > 0)
            {
                if (!f.Waved) { f.Waved = true; NukeBeats.Add(new NukeEvent { Beat = NukeBeat.Wave, X = f.X, Y = f.Y }); }
                foreach (var b in Blocks)
                {
                    if (b.Broken) continue;
                    float dx = b.X - f.X, dy = b.Y - f.Y, d2 = dx * dx + dy * dy;
                    if (d2 < r0 * r0 || d2 >= r1 * r1 || r0 < 0) continue;
                    if (b.Mat == Mat.Glass && !b.Background) { DamageBlock(b, 1000f); continue; }
                    if (b.Chute || b.Rooted) continue;
                    float d = (float)Math.Sqrt(d2) + 1f, push = (b.Loose ? 60f : 11f) * Math.Max(0.35f, 1.5f - d / 1600f);
                    _physics?.Impulse(b, dx / d * push, dy / d * push * 0.5f, 0);
                }
            }
            if (!dark && f.Age >= SunOutAt)
            {
                if (Dark == 0) NukeBeats.Add(new NukeEvent { Beat = NukeBeat.SunOut, X = f.X, Y = f.Y });
                Dark = DarkTurns + 1;
            }
            if (r0 > Mask.Width && f.Age > SunOutAt + 0.5f) _fallout = null;
        }

        /// <summary>A turn has begun: somebody mends the sun in the end.</summary>
        void MendTheSun()
        {
            if (Dark > 0 && --Dark == 0) NukeBeats.Add(new NukeEvent { Beat = NukeBeat.SunBack });
        }

        /// <summary>Where a burning piece has come down a few small flames stay, and what is near and burns catches fire.</summary>
        void Kindle(float x, float y)
        {
            foreach (var b in Blocks)
                if (Burnable(b) && DistanceTo(b, x, y) < 26f && _rng.NextDouble() < Materials.Flammability(b.Mat) * 0.3 * FireFactor) b.Burning = true;
            if (GroundFires.Count < 44) SpillFlames(x, y, 2);
        }
    }
}
