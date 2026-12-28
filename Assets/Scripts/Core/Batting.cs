using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>A club has hit powder: where, which way it flies, how many kegs at once and who did it.</summary>
    public struct KnockEvent { public float X, Y, Angle; public int Kegs, MoleId; }

    /// <summary>
    /// The club and the powder. A keg that is hit flies off like a ball with its fuse lit, together with those that are
    /// in its way. It goes off where it comes down, on the first body it meets, or when the fuse has burnt away.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>How fast a keg leaves the club, how much of that always goes upwards, and how long its fuse burns.</summary>
        public const float KegSpeed = 780f, KegLift = 80f, FuseSeconds = 3.2f;
        const float KegReach = 30f;

        public readonly List<KnockEvent> Knocks = new List<KnockEvent>();

        /// <summary>A keg on its way after a blow, whose shot it is as far as cables are concerned, and how fast it was a tick ago.</summary>
        sealed class Flight { public Block Keg; public int MoleId, By; public float Age, VX, VY; }
        readonly List<Flight> _flights = new List<Flight>();
        readonly List<Block> _pile = new List<Block>();

        /// <summary>The first keg that is on its way after a blow, null when there is none (for the camera).</summary>
        public Block FlyingKeg { get { foreach (var f in _flights) if (!f.Keg.Broken && f.Keg.Speed > 60f) return f.Keg; return null; } }

        /// <summary>The kegs a blow would send off, the nearest first: those the club reaches, and what they would run into at once.</summary>
        public void KegsInReach(Mole m, float angle, List<Block> pile)
        {
            pile.Clear();
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle), cx = m.X + dx * 24f, cy = m.Y + 24f + dy * 14f;
            int side = Math.Abs(dx) > 0.05f ? Math.Sign(dx) : m.Facing;
            foreach (var k in _kegs)
                if (!k.Broken && !k.Chute && (k.X - m.X) * side > 6f && Math.Abs(k.X - cx) < 60f && DistanceTo(k, cx, cy) <= KegReach) pile.Add(k);
            if (pile.Count == 0) return;
            float mx = m.X, my = m.Y + 18f;
            pile.Sort((a, b) => ((a.X - mx) * (a.X - mx) + (a.Y - my) * (a.Y - my)).CompareTo((b.X - mx) * (b.X - mx) + (b.Y - my) * (b.Y - my)));
            Kick(angle, side, 0, out float vx, out float vy); float v = (float)Math.Sqrt(vx * vx + vy * vy);
            for (int i = 0; i < pile.Count; i++)
                foreach (var k in _kegs)
                {
                    float ex = k.X - pile[i].X, ey = k.Y - pile[i].Y, along = (ex * vx + ey * vy) / v, across = (ex * vy - ey * vx) / v;
                    if (!k.Broken && !k.Chute && along > 0 && along < 75f && Math.Abs(across) < 33f && !pile.Contains(k)) pile.Add(k);
                }
        }

        /// <summary>Speed of a keg after a blow. What is further ahead flies a little faster and higher, so that they do not knock against each other.</summary>
        static void Kick(float angle, int side, int place, out float vx, out float vy)
        {
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            if (dy < 0) { dy = 0; dx = side; }                     // nothing flies through the floor it stands on
            float v = KegSpeed * (1f + 0.03f * place);
            vx = dx * v; vy = dy * v + KegLift + 14f * place;
        }

        /// <summary>The way a keg would take after a blow, up to what stops it. False when there is none in reach.</summary>
        /// <param name="path">Gets a point for every third tick; may be null.</param>
        /// <param name="pile">The kegs that would fly.</param>
        public bool KegPath(Mole m, float angle, float seconds, List<(float x, float y)> path, List<Block> pile, out float x, out float y)
        {
            KegsInReach(m, angle, pile); x = y = 0;
            if (pile.Count == 0) return false;
            path?.Clear();
            Kick(angle, Math.Abs(Math.Cos(angle)) > 0.05 ? Math.Sign(Math.Cos(angle)) : m.Facing, 0, out float vx, out float vy);
            x = pile[0].X; y = pile[0].Y; int by = InDepth(x, y, 2f, By(m)) ? 0 : By(m);
            int n = (int)(Math.Min(seconds, FuseSeconds) / Dt);
            for (int t = 1; t <= n; t++)
            {
                vy -= G * Dt; vx *= 0.99917f; vy *= 0.99917f;      // (the air holds blocks back a little)
                x += vx * Dt; y += vy * Dt;
                if (by == 0 && !InDepth(x, y, 2f, By(m))) by = By(m);
                if (y < WaterLevel + 8 || StopsKeg(x, y, by, pile, t * Dt < 0.35f ? m : null)) break;
                if (t % 3 == 0) path?.Add((x, y));
            }
            return true;
        }

        /// <summary>Does a keg run into something here? Its own pile does not count.</summary>
        bool StopsKeg(float x, float y, int by, List<Block> pile, Mole thrower)
        {
            const float r = 12f;
            foreach (var m in Moles)
                if (m.Alive && m != thrower && Math.Abs(m.X - x) < r + Mole.HitHalfW - 2 && y > m.Y - r && y < m.Y + Mole.HitH - 4 + r) return true;
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                if (Mask.Solid((int)Math.Floor(x + r * Math.Cos(a)), (int)Math.Floor(y + r * Math.Sin(a)))) return true;
            }
            var near = _grid.Around(x - r, y - r, x + r, y + r);
            while (near.Next(out int i))
            {
                var b = Blocks[i];
                if (b.Broken || b.Background || pile.Contains(b)) continue;
                if (DistanceTo(b, x, y) < r) return true;
            }
            return InDepth(x, y, 9f, by);
        }

        /// <summary>Is there a cable or a part of a crane of the others at a point?</summary>
        bool InDepth(float x, float y, float r, int by)
        {
            if (by == 0) return false;
            var near = _grid.Around(x - r, y - r, x + r, y + r);
            while (near.Next(out int i)) { var b = Blocks[i]; if (!b.Broken && b.Background && !b.Thin && Meets(b, by) && DistanceTo(b, x, y) <= r) return true; }
            return false;
        }

        /// <summary>Sends the kegs off that the club has reached.</summary>
        void Bat(Mole s, float angle)
        {
            int side = Math.Abs(Math.Cos(angle)) > 0.05 ? Math.Sign(Math.Cos(angle)) : s.Facing;
            Knocks.Add(new KnockEvent { X = _pile[0].X, Y = _pile[0].Y, Angle = angle, Kegs = _pile.Count, MoleId = s.Id });
            for (int i = 0; i < _pile.Count; i++)
            {
                var k = _pile[i];
                Kick(angle, side, i, out float vx, out float vy);
                // A body of its own, whatever it was bolted to, that flies past posts in depth like any wall does.
                _physics?.Remove(k); k.Layer = BlockLayer.Front; _physics?.Add(k);
                k.Awake = true; k.Burning = false; k.Lit = FuseSeconds; k.HitCooldown = 0.08f; k.PendingImpact = 0; k.PendingOther = null;
                _physics?.Impulse(k, vx, vy, -side * (6f + 3f * (float)_rng.NextDouble()));
                _flights.RemoveAll(f => f.Keg == k);
                _flights.Add(new Flight { Keg = k, MoleId = s.Id, By = InDepth(k.X, k.Y, 2f, By(s)) ? 0 : By(s), VX = vx, VY = vy });
            }
        }

        /// <summary>
        /// Kegs with a burning fuse: water and foam put it out; whatever they run into sets them off, unless it was right
        /// behind them when they were hit. Then they drop down and there is time to run.
        /// </summary>
        void StepFlights()
        {
            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                var f = _flights[i]; var k = f.Keg;
                if (k.Broken || k.Foam > 0 || Sunk(k)) { k.Lit = 0; _flights.RemoveAt(i); continue; }
                f.Age += Dt; k.Lit = Math.Max(0, k.Lit - Dt);
                int by = By(Moles[f.MoleId]); if (f.By == 0 && !InDepth(k.X, k.Y, 2f, by)) f.By = by;
                float ex = k.VX - f.VX, ey = k.VY - f.VY + G * Dt; f.VX = k.VX; f.VY = k.VY;
                bool knock = f.Age > 0.1f && ex * ex + ey * ey > 70f * 70f; Mole met = null;
                if (k.Speed > 90f)
                    foreach (var m in Moles)
                        if (m.Alive && (m.Id != f.MoleId || f.Age > 0.35f) && BoxOverlaps(k, m.X - Mole.HitHalfW + 2, m.Y, m.X + Mole.HitHalfW - 2, m.Y + Mole.HitH - 4)) { met = m; break; }
                if (met != null) Hurt(met, 10);
                if (met == null && !knock && k.Lit > 0 && !InDepth(k.X, k.Y, 9f, f.By)) continue;
                _flights.RemoveAt(i); k.Lit = 0;
                BreakBlock(k);
            }
        }
    }
}
