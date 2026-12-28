using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>What becomes of a hook: it bites, falls off because there is no room for a cable, comes back with nothing; its cable parts; one of the ends lets go.</summary>
    public enum HookBeat : byte { Bite, Short, Miss, Cut, Slip }
    public struct HookEvent { public HookBeat Beat; public HookLine Line; public float X, Y, Angle; public int MoleId; }

    /// <summary>Where a hook would end up: in something that holds it, in something too close, nowhere.</summary>
    public enum HookEnd : byte { Holds, Short, Nothing }

    /// <summary>
    /// A grappling hook that has bitten into something, the winch it was shot from and the taut cable between them: a road
    /// in the air for everybody, until the cable is cut or one of its ends lets go. The way begins at a peg on the floor
    /// behind the winch, goes up to the top of it and from there over the cable to the hook.
    /// </summary>
    public sealed class HookLine
    {
        public int Team, MoleId;
        /// <summary>Which way one walks to get to the hook.</summary>
        public int Dir = 1;
        /// <summary>The parts of the cable that shots hit. They wear out together.</summary>
        public Rope Rope;
        /// <summary>The top of the winch, its feet, the peg and the point the hook sits in.</summary>
        public float TX, TY, FX, FY, SX, SY, HX, HY;
        /// <summary>Which way the hook points, radians.</summary>
        public float Angle;
        /// <summary>Length of the cable when it was drawn tight, the distance between its ends now, and the length of the way up from the peg.</summary>
        public float Length, Dist, Ramp;
        /// <summary>How deep it hangs in the middle by itself, and how it bounces (downwards).</summary>
        public float Sag, Sway, SwaySpeed;
        public float Age;
        /// <summary>It has parted, at this place (0 = winch, 1 = hook).</summary>
        public bool Cut; public float CutAt;
        /// <summary>Does the winch still stand, does the hook still sit?</summary>
        public bool Near = true, Far = true;

        internal Block NearOn, FarOn;
        /// <summary>The block that holds the hook, null = earth.</summary>
        public Block Wall => FarOn;
        internal float NearTurn, FarTurn, Aim;
        internal (float x, float y) T0, F0, S0, H0;
        /// <summary>Everybody on it: where (0..1) and how deep the cable goes down there. (Plain arrays: the computer looks at them while they change.)</summary>
        internal readonly float[] LoadAt = new float[8], LoadDeep = new float[8]; internal int Loads;

        /// <summary>A point of the way: from the peg (-Ramp) over the winch (0) to the hook (Dist).</summary>
        public void At(float w, out float x, out float y)
        {
            if (w < 0)
            {
                float u = Ramp > 0 ? Math.Min(1f, -w / Ramp) : 0;
                x = TX + (SX - TX) * u; y = TY + (SY - TY) * u; return;
            }
            float v = Math.Min(1f, w / Math.Max(1f, Dist));
            x = TX + (HX - TX) * v; y = TY + (HY - TY) * v - Hang(v);
        }

        /// <summary>How far the cable hangs below the straight line, 0 = winch, 1 = hook. Everyone on it presses it down.</summary>
        public float Hang(float v)
        {
            float y = 4f * v * (1f - v) * Sag + (float)Math.Sin(Math.PI * v) * Sway;
            for (int i = 0; i < Loads; i++) y += LoadDeep[i] * Math.Min(v / LoadAt[i], (1f - v) / (1f - LoadAt[i]));
            return y;
        }

        /// <summary>How steep the way is at a place, in the direction of the hook: the sine of its angle.</summary>
        public float Rise(float w)
        {
            At(w - 3f, out float ax, out float ay); At(w + 3f, out float bx, out float by);
            float dx = bx - ax, dy = by - ay; return dy / ((float)Math.Sqrt(dx * dx + dy * dy) + 1e-3f);
        }
    }

    /// <summary>The grappling hook: how it flies and bites, how its cable hangs and wears, and how moles walk on it.</summary>
    public sealed partial class World
    {
        public const float HookSpeed = 1150f, HookReach = 1250f, HookDamage = 90f, HookShort = 90f;
        const int HookSize = 4;
        const float LinkLength = 45f, WireHp = 150f, WireHolds = 10f, WireStretch = 0.1f;
        /// <summary>How high an edge a mole can pull itself up to from a cable.</summary>
        const int PullUp = 44;

        HookLine[] _lines = Array.Empty<HookLine>();        // (a new array with every change, for the sake of the computer's thread)
        /// <summary>All cables of grappling hooks, also what is left of those that have parted.</summary>
        public IReadOnlyList<HookLine> Lines => _lines;
        public readonly List<HookEvent> Hooks = new List<HookEvent>();

        // ---------------- the shot ----------------

        /// <summary>Is a hook on its way?</summary>
        public bool HookFlies { get { foreach (var p in Projectiles) if (p.Type == WeaponType.Grapnel && !p.Dead) return true; return false; } }

        /// <summary>The winch wants firm ground under it.</summary>
        public bool CanHook(Mole m) => m.Alive && m.Grounded && !m.Knocked && m.Wire == null && !HookFlies;

        /// <summary>
        /// Where a hook shot this way would end up. It flies straight, through whatever it breaks.
        /// </summary>
        /// <param name="path">Gets a point every nine steps; may be null.</param>
        public HookEnd HookPath(Mole m, float angle, List<(float x, float y)> path, out float x, out float y)
        {
            path?.Clear();
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            Muzzle(m, dx, dy, out float x0, out float y0);
            x = x0; y = y0; int team = By(m), by = Outside(x0, y0, HookSize, team);
            for (int d = 0; d < HookReach; d++)
            {
                x = x0 + dx * d; y = y0 + dy * d;
                if (y < WaterLevel - 4 || x < 0 || x > Mask.Width) break;
                if (d % 9 == 0) path?.Add((x, y));
                if (by == 0) by = Outside(x, y, HookSize, team);
                if (Rock(x, y, HookSize) || Holdfast(x, y, by, out _) != null) return d < HookShort ? HookEnd.Short : HookEnd.Holds;
            }
            return HookEnd.Nothing;
        }

        bool Rock(float x, float y, int r)
        {
            int xi = (int)Math.Round(x), yi = (int)Math.Round(y);
            return Mask.Solid(xi, yi) || Mask.Solid(xi + r, yi) || Mask.Solid(xi - r, yi) || Mask.Solid(xi, yi + r) || Mask.Solid(xi, yi - r);
        }

        /// <summary>A block at this point that the hook does not break, and one that it does break or a cable that it only strikes.</summary>
        Block Holdfast(float x, float y, int by, out Block weak)
        {
            Block firm = null; weak = null; const float r = HookSize;
            var near = _grid.Around(x - r, y - r, x + r, y + r);
            while (near.Next(out int i))
            {
                var b = Blocks[i];
                if (b.Broken || b.Background && (b.Thin || !Meets(b, by))) continue;
                float dx = b.X - x, dy = b.Y - y, rr = b.Radius + r;
                if (dx * dx + dy * dy > rr * rr || Distance(b, x, y, out _, out _) > r) continue;
                if (b.Rope != null || b.Hp <= HookDamage) weak = b; else if (firm == null || b.Id < firm.Id) firm = b;
            }
            return firm;
        }

        Projectile ThrowHook(Mole m, float angle)
        {
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            Muzzle(m, dx, dy, out float x, out float y);
            if (Math.Abs(dx) > 0.05f) m.Facing = dx > 0 ? 1 : -1;
            var p = new Projectile { Type = WeaponType.Grapnel, X = x, Y = y, SX = x, SY = y, StandX = m.X, StandY = m.Y, VX = dx * HookSpeed, VY = dy * HookSpeed, OwnerId = m.Id, Angle = angle, By = By(m), Fresh = true };
            Projectiles.Add(p);
            Shots.Add(new ShotEvent { Type = p.Type, X = x, Y = y, Angle = angle, MoleId = m.Id });
            return p;
        }

        /// <summary>One tick of its flight. 0 = flying, 2 = it is over.</summary>
        int StepHook(Projectile p)
        {
            float dx = (float)Math.Cos(p.Angle), dy = (float)Math.Sin(p.Angle); int by = p.By;
            if (p.Fresh) { by = Outside(p.X, p.Y, HookSize, by); p.Fresh = by == 0; }
            for (int i = (int)(HookSpeed * Dt); i > 0; i--)
            {
                p.X += dx; p.Y += dy; p.Way += 1f;
                bool wet = p.Y < WaterLevel - 4;
                if (wet) Splashes.Add(new SplashEvent { X = p.X, Size = 0.7f });
                if (wet || p.Way >= HookReach || p.X < 0 || p.X > Mask.Width) { EndHook(p, HookBeat.Miss, null); return 2; }
                var m = HitsMole(p, p.X, p.Y);
                if (m != null && m.Id != p.OwnerId && p.Struck.Add(m.Id)) { Hurt(m, Weapons.Damage(p.Type)); Throw(m, dx * 260f, Math.Max(dy, 0) * 180f + 190f); }
                var firm = Holdfast(p.X, p.Y, by, out var weak);
                if (weak != null)
                {
                    if (weak.Rope != null) { if (p.Meet(weak.Rope)) { p.Did = true; Strike(weak, Bite * 25f, p.X, p.Y); } }
                    else { p.Did = true; DamageBlock(weak, HookDamage); }
                }
                bool rock = Rock(p.X, p.Y, HookSize);
                if (firm == null && !rock) continue;
                if (firm != null) { p.Did = true; DamageBlock(firm, HookDamage); if (firm.Broken) continue; }
                else Digs.Add(new DigEvent { X = p.X, Y = p.Y });
                // Nobody is left to draw the cable tight when a blast has thrown the shooter off his feet meanwhile.
                var by0 = Moles[p.OwnerId]; bool stands = by0.Alive && by0.Grounded && !by0.Knocked && Apart(by0.X, by0.Y, p.StandX, p.StandY) < 24f;
                EndHook(p, p.Way < HookShort || !stands ? HookBeat.Short : HookBeat.Bite, firm);
                return 2;
            }
            return 0;
        }

        /// <summary>It bites, or it is reeled in again. A shot that has done nothing at all costs nothing.</summary>
        void EndHook(Projectile p, HookBeat beat, Block into)
        {
            var m = Moles[p.OwnerId]; HookLine line = null;
            if (beat == HookBeat.Bite) line = Tighten(p, m, into);
            else if (!p.Did && p.Struck.Count == 0 && _left[m.Team, (int)p.Type] >= 0) _left[m.Team, (int)p.Type]++;
            Hooks.Add(new HookEvent { Beat = beat, Line = line, X = p.X, Y = p.Y, Angle = p.Angle, MoleId = m.Id });
        }

        // ---------------- the cable ----------------

        /// <summary>The winch is planted at the feet of whoever has shot, a peg behind it, and the cable is drawn tight.</summary>
        HookLine Tighten(Projectile p, Mole m, Block into)
        {
            float dx = (float)Math.Cos(p.Angle);
            var l = new HookLine { Team = m.Team, MoleId = m.Id, Dir = Math.Abs(dx) > 0.12f ? Math.Sign(dx) : m.Facing, Angle = p.Angle, Aim = p.Angle, TX = p.SX, TY = p.SY, HX = p.X, HY = p.Y, FX = m.X, FY = m.Y };
            var g = new Mole { X = m.X, Y = m.Y, Grounded = true };
            for (int i = 0; i < 18; i++)
            {
                float ox = g.X, oy = g.Y;
                if (WalkStep(g, -l.Dir) && g.Grounded && g.Wire == null && Math.Abs(g.Y - m.Y) <= 8f) continue;
                g.X = ox; g.Y = oy; break;
            }
            l.SX = g.X; l.SY = g.Y;
            l.NearOn = Under(m); l.FarOn = into;
            if (l.NearOn != null) { l.NearTurn = l.NearOn.Angle; l.T0 = Local(l.NearOn, l.TX, l.TY); l.F0 = Local(l.NearOn, l.FX, l.FY); l.S0 = Local(l.NearOn, l.SX, l.SY); }
            if (into != null) { l.FarTurn = into.Angle; l.H0 = Local(into, l.HX, l.HY); }
            l.Length = l.Dist = Apart(l.TX, l.TY, l.HX, l.HY);
            int n = Math.Max(2, (int)Math.Round(l.Dist / LinkLength)), rope = _ropes.Count + 1; float half = l.Dist / n * 0.5f + 1.5f;
            for (int i = 0; i < n; i++)
            {
                var b = NewBlock(new BlockSpec
                {
                    Mat = Mat.Steel, Layer = BlockLayer.Frame, X = l.TX, Y = l.TY, Verts = new[] { (-4f, -half), (4f, -half), (4f, half), (-4f, half) },
                    Loose = true, Hp = WireHp, Holds = WireHolds, Of = 1 + l.Team, Rope = rope, Pic = "wire",
                });
                b.HomeX = -9999f;
            }
            l.Rope = _ropes[rope - 1]; l.SwaySpeed = 60f + 0.16f * l.Dist;
            _lines = new List<HookLine>(_lines) { l }.ToArray(); Shape(l); RebuildGrid();
            return l;
        }

        static float Apart(float ax, float ay, float bx, float by) => (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
        static (float x, float y) Local(Block b, float x, float y) { float ex = x - b.X, ey = y - b.Y; return (ex * b.C + ey * b.S, -ex * b.S + ey * b.C); }
        static void Back(Block b, (float x, float y) p, out float x, out float y) { x = b.X + p.x * b.C - p.y * b.S; y = b.Y + p.x * b.S + p.y * b.C; }

        /// <summary>Is there earth or stone round a point?</summary>
        bool RockAround(float x, float y, int r)
        {
            int xi = (int)Math.Round(x), yi = (int)Math.Round(y);
            for (int j = -r; j <= r; j += 2) for (int i = -r; i <= r; i += 2) if (Mask.Solid(xi + i, yi + j)) return true;
            return false;
        }

        void StepHooks()
        {
            bool gone = false;
            foreach (var l in _lines)
            {
                l.Age += Dt;
                // Both ends go with what they are fixed to, and let go when it is no longer there.
                bool near = l.Near, far = l.Far;
                if (l.NearOn != null)
                {
                    if (l.NearOn.Broken) l.Near = false;
                    else if (l.NearOn.Awake) { Back(l.NearOn, l.T0, out l.TX, out l.TY); Back(l.NearOn, l.F0, out l.FX, out l.FY); Back(l.NearOn, l.S0, out l.SX, out l.SY); }
                    if (Math.Abs(l.NearOn.Angle - l.NearTurn) > 0.9f) l.Near = false;      // the floor has tipped over
                }
                else if (near && Tick % 4 == 0 && !RockAround(l.FX, l.FY - 5f, 6)) l.Near = false;
                if (l.FarOn != null)
                {
                    if (l.FarOn.Broken) l.Far = false;
                    else if (l.FarOn.Awake) { Back(l.FarOn, l.H0, out l.HX, out l.HY); l.Angle = l.Aim + l.FarOn.Angle - l.FarTurn; }
                }
                else if (far && Tick % 4 == 0 && !RockAround(l.HX + (float)Math.Cos(l.Angle) * 5f, l.HY + (float)Math.Sin(l.Angle) * 5f, 6)) l.Far = false;
                if (near && !l.Near) Slip(l, 0f, l.TX, l.TY);
                if (far && !l.Far) Slip(l, 1f, l.HX, l.HY);
                if (l.Cut) { gone |= !l.Near && !l.Far; continue; }
                if (l.Rope.Cut) { Parted(l); continue; }
                Shape(l);
            }
            if (gone) _lines = Array.FindAll(_lines, l => l.Near || l.Far);
        }

        /// <summary>One end has let go. The cable falls, if it has not parted before.</summary>
        void Slip(HookLine l, float end, float x, float y)
        {
            Hooks.Add(new HookEvent { Beat = HookBeat.Slip, Line = l, X = x, Y = y, Angle = end, MoleId = l.MoleId });
            if (!l.Cut) { l.CutAt = end; Fall(l); }
        }

        void Parted(HookLine l)
        {
            var links = l.Rope.Links; int k = links.FindIndex(b => b.Broken); if (k < 0) k = links.Count / 2;
            l.CutAt = (k + 0.5f) / links.Count; Fall(l);
            l.At(l.CutAt * l.Dist, out float x, out float y);
            Hooks.Add(new HookEvent { Beat = HookBeat.Cut, Line = l, X = x, Y = y, Angle = l.Angle, MoleId = l.MoleId });
        }

        void Fall(HookLine l)
        {
            l.Cut = true; l.Rope.Cut = true;
            foreach (var b in l.Rope.Links) { b.Broken = true; b.Acid = 0; b.Pull = 0; }
            foreach (var m in Moles) if (m.Wire == l) LeaveWire(m);
        }

        /// <summary>The curve it hangs in now, with everybody who is on it, and the links along it.</summary>
        void Shape(HookLine l)
        {
            l.Dist = Math.Max(1f, Apart(l.TX, l.TY, l.HX, l.HY)); l.Ramp = Apart(l.TX, l.TY, l.SX, l.SY);
            float flat = Math.Abs(l.HX - l.TX) / l.Dist, slack = l.Length - l.Dist;
            l.Sag = flat * (3f + 0.009f * l.Dist + (slack > 0 ? (float)Math.Sqrt(0.375f * l.Dist * slack) : 0));
            l.SwaySpeed += (-110f * l.Sway - 3.2f * l.SwaySpeed) * Dt; l.Sway += l.SwaySpeed * Dt * flat;
            if (Math.Abs(l.Sway) < 0.05f && Math.Abs(l.SwaySpeed) < 1f) l.Sway = l.SwaySpeed = 0;
            int n = 0;
            foreach (var m in Moles)
            {
                if (m.Wire != l || m.WireAt <= 0 || n >= l.LoadAt.Length) continue;
                float v = Math.Max(0.02f, Math.Min(0.98f, m.WireAt / l.Dist));
                m.WireDip += (1f - m.WireDip) * 0.15f;
                l.LoadAt[n] = v; l.LoadDeep[n++] = m.WireDip * flat * (4f + 0.011f * l.Dist) * 4f * v * (1f - v);
                Lean(l.NearOn, l.TX, l.TY, 1f - v); Lean(l.FarOn, l.HX, l.HY, v);
            }
            l.Loads = n;
            // Drawn out by what its ends are fixed to, it frays and snaps.
            float pull = Math.Max(0, l.Dist / l.Length - 1f) / WireStretch * WireHolds; n = l.Rope.Links.Count; bool moved = false;
            l.At(0, out float ax, out float ay);
            for (int i = 0; i < n; i++)
            {
                l.At(l.Dist * (i + 1) / n, out float bx, out float by); var b = l.Rope.Links[i];
                float x = (ax + bx) * 0.5f, y = (ay + by) * 0.5f, a = (float)(Math.Atan2(by - ay, bx - ax) - Math.PI / 2);
                b.Pull = pull; b.VX = b.VY = b.W = 0;
                if (Math.Abs(b.X - x) + Math.Abs(b.Y - y) > 0.3f || Math.Abs(b.Angle - a) > 0.004f) { b.X = x; b.Y = y; b.Angle = a; b.C = (float)Math.Cos(a); b.S = (float)Math.Sin(a); moved = true; }
                ax = bx; ay = by;
            }
            foreach (var b in l.Rope.Links) b.Awake = moved;                 // (tells StepBlocks to sort them in again)
            if (l.Dist > l.Length * 1.4f) DamageBlock(l.Rope.Links[n - 1], 1e4f);
        }

        /// <summary>Things that swing or float feel the weight of whoever is on a cable fixed to them.</summary>
        void Lean(Block b, float x, float y, float share) { if (b != null && !b.Broken && (b.Loose || b.Wet > 0 || b.Density < 0.98f)) _physics?.Press(b, x, y, MoleWeight * share); }

        // ---------------- walking on it ----------------

        /// <summary>How far below the cable the feet of somebody are who hangs from it by the paws.</summary>
        const float Dangle = 46f;

        static void OffWire(Mole m) { m.Wire = null; m.WireOff = m.WireDip = 0; m.WireUnder = m.WireFirm = false; }
        static void LeaveWire(Mole m) { OffWire(m); m.Grounded = false; m.FallStartY = m.Y; m.VX = m.VY = 0; }

        /// <summary>One tick of somebody who is on a cable.</summary>
        void Ride(Mole m, int dir, bool jump, bool backflip)
        {
            var l = m.Wire;
            if (l.Cut || !m.Alive) { LeaveWire(m); return; }
            if (jump || backflip)
            {
                bool under = m.WireUnder; LeaveWire(m); m.LetGo = true; l.SwaySpeed += 110f;
                if (under) { m.VX = m.Facing * 60f; return; }               // whoever hangs from it only has to let go
                m.VX = backflip ? -m.Facing * 45f : m.Facing * 110f; m.VY = backflip ? 290f : 215f;
                return;
            }
            if (dir != 0)
            {
                m.Facing = dir;
                float up = l.Rise(m.WireAt) * dir * l.Dir;
                if (up > 0.8f || m.WireUnder) m.ClingTick = Tick;           // hand over hand
                m.WalkAcc += dir * WalkSpeed * (m.WireUnder ? 0.65f : 0.95f) * (1f - 0.3f * m.Oil) * (1f - 0.5f * Math.Max(0, up)) * Dt;
                while (Math.Abs(m.WalkAcc) >= 1f)
                {
                    int s = Math.Sign(m.WalkAcc); m.WalkAcc -= s;
                    if (!WireStep(m, s)) { m.WalkAcc = 0; break; }
                    m.WalkingThisTick = true;
                    if (m.Wire == null) return;                             // back on firm ground, or off the end of it
                }
            }
            Seat(m);
        }

        /// <summary>
        /// One step along the cable. The mole gets over things that stand in its way, lets itself down under the cable
        /// where there is no room above it, and pulls itself up on to an edge. False when it cannot go on.
        /// </summary>
        bool WireStep(Mole m, int s)
        {
            var l = m.Wire; float w = m.WireAt + s * l.Dir;
            if (w <= -l.Ramp)
            {   // down at the peg
                OffWire(m);
                if (!BoxHit(l.SX, l.SY)) { m.X = l.SX; m.Y = l.SY; }
                if (!GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y; }
                return true;
            }
            bool end = w >= l.Dist; if (end) w = l.Dist;
            if (m.WireUnder && RoomAbove(l, w, s * l.Dir)) m.WireUnder = false;
            l.At(w, out float x, out float y);
            float want = m.WireUnder ? -Dangle : 0, off = m.WireOff < want ? Math.Min(want, m.WireOff + 2f) : Math.Max(want, m.WireOff - (m.WireOff > 0 ? 1f : 2f));
            for (int i = 0; i <= 2 * StepUp; i++)
            {
                int d = (i & 1) == 0 ? i / 2 : -(i + 1) / 2; float o = off + d;
                if (o < -Dangle - 1f || BoxHit(x, y + o)) continue;
                bool firm = BoxHit(x, y + o - 1f);
                m.X = x; m.Y = y + o; m.WireAt = w; m.WireOff = o; m.WireFirm = firm;
                if (d < 0 && o < -3f) m.WireUnder = true;
                if (firm && (end || o > 30f)) { OffWire(m); m.Y = (float)Math.Round(m.Y); return true; }
                return !end || Haul(m, m.X + s, m.Y, upOnly: true) || GetDown(m);              // the hook sticks out of something: no further
            }
            return Haul(m, x, y + m.WireOff, upOnly: false) || Haul(m, m.X + s, m.Y, upOnly: true) || GetDown(m);
        }

        /// <summary>
        /// Something is in the way. Is there room for the next step further up or further down? Then the mole moves that
        /// way where it is, by one pixel.
        /// </summary>
        bool Haul(Mole m, float x, float y, bool upOnly)
        {
            if (upOnly && !BoxHit(x, y)) return false;                       // (nothing there to climb on)
            bool up = true, down = !upOnly;
            for (int d = 1; d <= PullUp + Dangle && (up || down); d++)
            {
                up &= m.WireOff + d <= PullUp && !BoxHit(m.X, m.Y + d); down &= m.WireOff - d >= -Dangle && !BoxHit(m.X, m.Y - d);
                bool above = up && !BoxHit(x, y + d);
                if (!above && !(down && !BoxHit(x, y - d))) continue;
                int go = above ? 1 : -1;
                m.Y += go; m.WireOff += go; m.WireUnder = !above || m.WireUnder && m.WireOff < 0; m.ClingTick = m.WireClimb = Tick;
                return true;
            }
            return false;
        }

        /// <summary>Is there room on top of the cable again, here and in the next few steps?</summary>
        bool RoomAbove(HookLine l, float w, int way)
        {
            for (int d = 0; d <= 12; d += 4)
            {
                float v = w + way * d; if (v < 0 || v > l.Dist) return d > 0;
                l.At(v, out float x, out float y); if (BoxHit(x, y)) return false;
            }
            return true;
        }

        /// <summary>It cannot go on: if there is a floor not far below, the mole lets itself down.</summary>
        bool GetDown(Mole m)
        {
            if (!FloorUnder(m.X, m.Y - 3f, 88f)) return false;
            LeaveWire(m); m.LetGo = true; return true;
        }

        /// <summary>Puts a mole where the cable is now.</summary>
        void Seat(Mole m)
        {
            var l = m.Wire; l.At(m.WireAt, out float x, out float y);
            if (m.WireClimb >= Tick - 1) return;                             // it is just pulling itself up or letting itself down
            if (m.WireOff > 0 && !BoxHit(x, m.Y) && BoxHit(x, m.Y - 1f) && m.Y >= y) { m.X = x; m.WireOff = m.Y - y; m.WireFirm = true; return; }        // stands on something that sticks out over the cable
            float want = m.WireUnder ? -Dangle : 0, off = m.WireOff < want ? Math.Min(want, m.WireOff + 0.8f) : Math.Max(want, m.WireOff - 2f);
            for (int i = 0; i <= 20; i++)
            {
                float o = off + ((i & 1) == 0 ? i / 2 : -(i + 1) / 2);
                if (o >= -Dangle - 1f && !BoxHit(x, y + o)) { m.X = x; m.Y = y + o; m.WireOff = o; m.WireFirm = BoxHit(x, y + o - 1f); return; }
            }
            if (!BoxHit(m.X, m.Y) && Math.Abs(m.X - x) < 14f && Math.Abs(m.Y - y) < Dangle + 8f) return;     // pressed against something
            LeaveWire(m);
        }

        /// <summary>Whoever passes the peg on the way to the hook goes up on to the cable.</summary>
        bool StepOnWire(Mole m, int s)
        {
            foreach (var l in _lines)
            {
                if (l.Cut || s != l.Dir || !OnRamp(l, m, out float w)) continue;
                l.At(w, out _, out float y);
                if (m.Y - y > 6f || m.Y - y < -PullUp - 10f) continue;
                m.Wire = l; m.WireAt = w; m.WireOff = Math.Min(0, m.Y - y); m.WireDip = 0; m.WireUnder = false;
                float ox = m.X, oy = m.Y;
                if (WireStep(m, s)) return true;
                OffWire(m); m.X = ox; m.Y = oy;
            }
            return false;
        }

        /// <summary>Does it stand between the peg and the winch of a cable, and how far up the way is that?</summary>
        static bool OnRamp(HookLine l, Mole m, out float w)
        {
            float past = (m.X - l.SX) * l.Dir, up = (l.TX - l.SX) * l.Dir; w = -l.Ramp;
            if (Math.Abs(m.Y - l.SY) > 9f || past < -1f || past > Math.Max(up, 0) + 12f) return false;
            if (up > 4f) w = past < up ? -l.Ramp * (1f - past / up) : past - up;
            return true;
        }

        /// <summary>Somebody who falls lands on a cable, if it crosses his way from above. After a hop off a cable he goes past it when there is a floor not far below.</summary>
        bool Catch(Mole m, float y0)
        {
            foreach (var l in _lines)
            {
                float run = l.HX - l.TX, v = Math.Abs(run) < 40f ? -1f : (m.X - l.TX) / run;
                if (l.Cut || v < 0.01f || v > 0.99f) continue;
                l.At(v * l.Dist, out _, out float y);
                if (y0 < y - 3f || m.Y > y || m.Iron || m.LetGo && FloorUnder(m.X, y - 3f, 110f)) continue;
                m.Wire = l; m.WireAt = v * l.Dist; m.WireOff = m.WireDip = 0; m.WireUnder = false; m.Y = y;
                return true;
            }
            return false;
        }

        bool FloorUnder(float x, float y, float deep)
        {
            for (float d = 0; d <= deep && y - d > WaterLevel; d += 4f) if (BoxHit(x, y - d)) return true;
            return false;
        }

        /// <summary>What it would cost somebody on a cable to lose it from under his feet: everything, when there is water below.</summary>
        public int FallCost(Mole m)
        {
            float y = m.Y; while (y > WaterLevel && !BoxHit(m.X, y - 4f)) y -= 4f;
            return y <= WaterLevel ? m.Hp : m.Y - y > 96f ? (int)((m.Y - y) / 12f) : 0;
        }

        /// <summary>One careful step of somebody who is only thought of: not over an edge, not on to a mine, not on to a cable.</summary>
        internal bool Tread(Mole g, int dir)
        {
            foreach (var n in Mines) if (Math.Abs(n.X - g.X - dir * 8f) < 34f && Math.Abs(n.Y - g.Y) < 40f) return false;
            float x = g.X, y = g.Y;
            if (WalkStep(g, dir) && g.Grounded && g.Wire == null && g.Y > WaterLevel + 4f && g.X > 14f && g.X < Mask.Width - 14f) return true;
            g.X = x; g.Y = y; g.Grounded = true; g.Wire = null; return false;
        }

        /// <summary>Can it go on this way over a cable, or up on to one (for the bot)?</summary>
        bool WireAhead(Mole m, int dir, float ahead)
        {
            if (m.Wire != null) { float w = m.WireAt + dir * m.Wire.Dir * ahead; return !m.Wire.Cut && w > -m.Wire.Ramp && w < m.Wire.Dist; }
            foreach (var l in _lines) if (!l.Cut && dir == l.Dir && OnRamp(l, m, out _)) return true;
            return false;
        }
    }
}
