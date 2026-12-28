using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>What does the harm. Moles of flesh make no difference, the cyborg does.</summary>
    public enum Harm : byte { Blow, Fire, Acid, Gas }

    /// <summary>Somebody has got to the crate.</summary>
    public struct FindEvent { public float X, Y; public int MoleId; }

    /// <summary>
    /// The cyborg: what is left of a mole, welded into a boiler, both legs in a tub of concrete. Now and then a crate with
    /// his parts comes down on a parachute. The team that gets to it first may set him down wherever it likes and has one
    /// fighter more. He takes his turns like everybody else, with the whole arsenal, but he never walks, and acid eats him
    /// three times as fast. When he has had enough his boiler bursts.
    /// </summary>
    public sealed partial class World
    {
        public const int IronHp = 120;
        /// <summary>How many times worse acid is for iron than for a mole.</summary>
        public const int AcidOnIron = 3;

        static int OnIron(int dmg, Harm by) => by switch { Harm.Acid => dmg * AcidOnIron, Harm.Fire => (dmg + 1) / 2, Harm.Gas => 0, _ => dmg };

        /// <summary>How far a blow sends somebody: a tub of concrete does not fly far.</summary>
        static float Shove(Mole m) => m.Iron ? 0.42f : 1f;

        // ---------------- the crate ----------------

        /// <summary>The crate with the cyborg, in the air or on the ground; null when there is none.</summary>
        public Block Crate { get; private set; }
        public readonly List<FindEvent> Finds = new List<FindEvent>();

        const float CrateHalfW = 23f, CrateHalfH = 18f;

        static BlockSpec CrateAt(float x, float y)
        {
            var s = BlockSpec.Box(Mat.Steel, x - CrateHalfW, y - CrateHalfH, x + CrateHalfW, y + CrateHalfH);
            s.Pic = "crate"; s.Density = 0.45f; s.Hp = 300f; s.Loose = true;
            return s;
        }

        /// <summary>A place for the crate to come down, and how long it takes either team to get there on foot (Far: not on foot).</summary>
        public struct DropSpot { public bool Found; public float X, Roof, Floor, Red, Blue; }
        public const float Far = 1000f;

        /// <summary>
        /// Looks for a place that both teams can get to, about as far from one as from the other. Where the teams cannot get
        /// to each other on foot it takes a place that one of them can reach, rather the one it is asked to favour; and only
        /// if there is no such place either, one between them, for those who have a teleport or a spade.
        /// Changes nothing in the world but takes a fraction of a second, so it may run beside the picture.
        /// </summary>
        public DropSpot FindDrop(Random rng, int favour = -1)
        {
            var walks = new[] { Walks(0, 17f), Walks(1, 17f) };
            var best = new DropSpot(); float top = float.MinValue, wide = Mask.Width - 2 * Side - 100f;
            const int n = 90;
            for (int i = 0; i < 2 * n && (i < n || !best.Found); i++)
            {
                bool anywhere = i >= n;                                                                         // on a hillside or on a roof only if there is nothing else
                float x = Side + 50f + wide * (i % n + (float)rng.NextDouble()) / n, roof = Mask.Height - 6f;
                if (Cave) while (roof > WaterLevel && !SolidAt(x, roof)) roof -= 6f;                             // in a mine it comes out of the ceiling, nobody would look for it on the hill
                bool cave = SolidAt(x, roof);
                for (int level = 0; level < 8; level++)
                {
                    while (roof > WaterLevel && SolidAt(x, roof)) roof -= 6f;                                   // the rock over a mine
                    float y = Floor(x, roof), a = Time(walks[0], x, y), b = Time(walks[1], x, y);
                    if (y < WaterLevel + 12f) break;
                    float s = Worth(x, roof, y, anywhere, a, b, favour) + (float)rng.NextDouble() * 40f;
                    if (s > top) { top = s; best = new DropSpot { Found = true, X = x, Roof = roof, Floor = y, Red = a, Blue = b }; }
                    if (!cave) break;                                                                           // under a roof nothing comes down
                    roof = y - 8f;
                }
            }
            return best;
        }

        /// <summary>What a place for the crate is worth. Never on somebody's head, on stairs or in the wet.</summary>
        float Worth(float x, float roof, float y, bool anywhere, float a, float b, int favour)
        {
            const float no = float.NegativeInfinity;
            if (roof - y < 104f || !Carries(x, y - 3f) && (Shaky(x, y - 3f) || y < WaterLevel + 24f + (anywhere ? 1.5f : 3f) * Rise)) return no;
            float tilt = 0;
            for (int i = -2; i <= 2; i++) tilt = Math.Max(tilt, Math.Abs(Floor(x + i * 15f, y + 40f) - y));                // no edge near
            if (tilt > (anywhere ? 26f : Mask.Solid((int)x, (int)y - 3) ? 15f : 8f) || !WayDown(x, y + tilt, Height(roof, y) - tilt, anywhere ? 1f : 5f)) return no;
            float s = -1.5f * tilt, d0 = 4000f, d1 = 4000f;
            foreach (var m in Moles)
            {
                if (!m.Alive) continue;
                if (Math.Abs(m.X - x) < 74f && m.Y > y - 40f) return no;                                                    // nobody gets it without a step
                float d = Math.Abs(m.X - x) + 1.5f * Math.Abs(m.Y - y);
                if (m.Team == 0) d0 = Math.Min(d0, d); else d1 = Math.Min(d1, d);
            }
            foreach (var k in _kegs) if (!k.Broken && Math.Abs(k.X - x) < 90f && Math.Abs(k.Y - y) < 90f) s -= 120f;
            foreach (var n in Mines) if (Math.Abs(n.X - x) < 50f && Math.Abs(n.Y - y) < 60f) s -= 200f;
            bool red = a < Far, blue = b < Far; float near = Math.Min(a, b);
            if (red && blue) s += 320f - 5f * Math.Abs(a - b);
            else if (red || blue) s += favour < 0 ? 120f : favour == (red ? 0 : 1) ? 190f : 0f;
            else s += 40f - 0.1f * (favour < 0 ? Math.Abs(Math.Min(d0, 900f) - Math.Min(d1, 900f)) : Math.Max(0f, favour == 0 ? d0 - d1 : d1 - d0));     // only by teleport, but not at the back of the others
            if (near < 2.2f) s -= 170f; else if (near < Far) s -= 3f * Math.Max(0f, near - 9f);
            return s;
        }

        /// <summary>How high over the floor the crate appears, and how far the wind carries it until it is down.</summary>
        static float Height(float roof, float floor) => Math.Min(roof - 26f, floor + 560f) - floor;
        float Drift(float height) => Wind * (height * 0.0145f + 0.8f);

        /// <summary>Is the way down to this point free, for the whole width of the crate?</summary>
        bool WayDown(float x, float y, float height, float spare)
        {
            for (float h = 14f; h < height + CrateHalfH; h += 9f)
                for (int i = -1; i <= 1; i++)
                {
                    float px = x - Drift(h) + i * (CrateHalfW + spare), py = y + h;
                    if (Mask.Solid((int)px, (int)py) || BlockAt(px, py, 6f) != null) return false;                       // cables are thin
                }
            return true;
        }

        /// <summary>How soon somebody who has walked these ways can be at a place.</summary>
        static float Time(List<Stop> walks, float x, float y)
        {
            float t = Far;
            foreach (var s in walks)
            {
                float d = Math.Abs(s.X - x);
                if (d < 36f && s.Y > y - 26f && s.Y < y + 38f) t = Math.Min(t, s.Cost + d / WalkSpeed);
            }
            return t;
        }

        /// <summary>A crate comes down there on a parachute. False when that place is no good any more, or when there is a crate already.</summary>
        public bool DropCrate(DropSpot at)
        {
            if (!at.Found || Crate != null && !Crate.Broken) return false;
            float floor = Floor(at.X, at.Roof), height = Height(at.Roof, floor);
            if (Math.Abs(floor - at.Floor) > 60f || height < 60f) return false;
            Crate = AddBlock(CrateAt(Math.Max(40f, Math.Min(Mask.Width - 40f, at.X - Drift(height))), floor + height));
            Crate.Chute = Crate.Awake = true;
            _chutes.Add(Crate);
            _physics?.Impulse(Crate, Wind * 5f, -120f, 0);
            return true;
        }

        /// <summary>A crate comes down somewhere. False when there is no place for it to land.</summary>
        public bool DropCrate(int favour = -1) => (Crate == null || Crate.Broken) && DropCrate(FindDrop(_rng, favour));

        /// <summary>The first floor under a point, going down through the air; the water when there is none.</summary>
        float Floor(float x, float y)
        {
            while (y > WaterLevel - 6f && !SolidAt(x, y)) y -= 6f;
            if (y <= WaterLevel - 6f) return WaterLevel - 6f;
            for (int i = 0; i < 6 && SolidAt(x, y); i++) y += 1f;
            return y;
        }

        int _crateLies;
        void StepCrate()
        {
            var c = Crate;
            if (c == null) return;
            if (c.Broken) { Crate = null; return; }
            if (c.Chute) { _crateLies = 0; return; }
            if (_crateLies++ < 40) _physics?.Impulse(c, -0.2f * c.VX, 0, -0.3f * c.W);              // comes down softly and does not roll downhill
            foreach (var m in Moles)
            {
                if (!m.Alive || m.Hp <= 0 || !Reaches(c, m.X, m.Y)) continue;
                _left[m.Team, (int)WeaponType.Cyborg]++;
                Finds.Add(new FindEvent { X = c.X, Y = c.Y, MoleId = m.Id });
                BreakBlock(c);                                      // the walls fall apart, he is inside
                Crate = null;
                return;
            }
        }

        // ---------------- setting him down ----------------

        /// <summary>Cyborgs that have just been put together.</summary>
        public readonly List<Mole> Built = new List<Mole>();

        /// <summary>Where the cyborg would stand if a finger pointed here: on the first floor under it, not in the water and not on anybody's head.</summary>
        public bool IronSpot(float x, float y, out float fx, out float fy)
        {
            fx = (float)Math.Round(x); fy = (float)Math.Round(y);
            if (x < Brink + 4 || x > Mask.Width - Brink - 4 || y < WaterLevel - 4f || y > Mask.Height + 400f) return false;
            for (int up = 0; up < 46 && BoxHit(fx, fy); up += 2) fy += 2f;      // the finger is on the floor itself
            if (BoxHit(fx, fy)) return false;
            while (fy > WaterLevel && !BoxHit(fx, fy - 1f)) fy -= 1f;
            if (fy <= WaterLevel + 3f) return false;
            foreach (var m in Moles) if (m.Alive && Math.Abs(m.X - fx) < 24f && Math.Abs(m.Y - fy) < Mole.HitH) return false;
            return true;
        }

        /// <summary>Puts the cyborg together at a point of the map. Null (and nothing happens) if he cannot stand there.</summary>
        public Mole Build(Mole by, string name, float x, float y)
        {
            if (!by.Alive || !Has(by.Team, WeaponType.Cyborg) || !IronSpot(x, y, out float fx, out float fy)) return null;
            Spend(by.Team, WeaponType.Cyborg);
            var m = new Mole { Id = Moles.Count, Team = by.Team, Name = name, X = fx, Y = fy, FallStartY = fy, Hp = IronHp, Iron = true, Grounded = true, Facing = Towards(by.Team, fx) };
            Moles.Add(m); Built.Add(m); _new[by.Team] = m;
            return m;
        }

        /// <summary>Which way the nearest enemy of a team is from here.</summary>
        public int Towards(int team, float x)
        {
            float near = float.MaxValue; int face = 1;
            foreach (var o in Moles)
            {
                float d = Math.Abs(o.X - x);
                if (o.Alive && o.Team != team && d < near) { near = d; face = o.X > x ? 1 : -1; }
            }
            return face;
        }

        // ---------------- his end ----------------

        public const int BoilerRadius = 54, BoilerDamage = 30;
        /// <summary>The fire goes out with a bang. Better not to stand beside him.</summary>
        public void BurstBoiler(Mole m) => Explode(m.X, m.Y + 16f, BoilerRadius, BoilerDamage, 0.5f, 1.6f);

        // ---------------- ways on foot ----------------

        /// <summary>One leg of a way on foot: a walk to one side or a hop, and where it ends.</summary>
        public struct Leg { public int Dir; public float X, Y; public bool Hop; }

        struct Stop { public float X, Y, Cost; public int From, Hurt; public Leg By; public HookLine Wire; public float At, Off; public bool Under; }
        static Stop Start(Mole m) => new Stop { X = m.X, Y = m.Y, From = -1, Wire = m.Wire, At = m.WireAt, Off = m.WireOff, Under = m.WireUnder };

        /// <summary>Numbers of stops, the cheapest first.</summary>
        sealed class Heap
        {
            readonly List<(float cost, int at)> _a = new List<(float, int)>();
            public int Count => _a.Count;
            public void Push(float cost, int at)
            {
                int i = _a.Count; _a.Add((cost, at));
                for (int up = (i - 1) / 2; i > 0 && _a[up].cost > cost; i = up, up = (i - 1) / 2) (_a[i], _a[up]) = (_a[up], _a[i]);
            }
            public int Pop(out float cost)
            {
                var top = _a[0]; int n = _a.Count - 1; _a[0] = _a[n]; _a.RemoveAt(n); cost = top.cost;
                for (int i = 0; ;)
                {
                    int k = 2 * i + 1; if (k >= n) break;
                    if (k + 1 < n && _a[k + 1].cost < _a[k].cost) k++;
                    if (_a[i].cost <= _a[k].cost) break;
                    (_a[i], _a[k]) = (_a[k], _a[i]); i = k;
                }
                return top.at;
            }
        }

        /// <summary>
        /// Goes out from these stops in all directions: walking, hopping, dropping from ledges as long as all the falls together
        /// do not hurt too much. With a goal it ends as soon as it is there and tells the stop, without one it goes everywhere
        /// it can within the time.
        /// </summary>
        int Search(List<Stop> stops, float seconds, int mayLose, Block goal)
        {
            var seen = new Dictionary<long, float>(); var open = new Heap(); float cell = goal == null ? 11f : 8f;
            for (int i = 0; i < stops.Count; i++) open.Push(0, i);
            while (open.Count > 0 && stops.Count < 6000)
            {
                int here = open.Pop(out float low); var s = stops[here];
                if (low > seconds) return -1;
                if (goal != null && Reaches(goal, s.X, s.Y)) return here;
                if (seen.TryGetValue(Key(s.X, s.Y), out float better) && better < s.Cost - 0.01f) continue;          // somebody has been here sooner
                for (int dir = -1; dir <= 1; dir += 2)
                    for (int hop = 0; hop <= 1; hop++)
                    {
                        var g = new Mole { X = s.X, Y = s.Y, Grounded = true, Facing = dir, Hp = 0, Wire = s.Wire, WireAt = s.At, WireOff = s.Off, WireUnder = s.Under };        // (goes below zero with every fall)
                        float cost = hop == 0 ? Stroll(g, dir, goal) : Leap(g, dir);
                        if (cost < 0 || s.Cost + cost > seconds || s.Hurt - g.Hp > mayLose) continue;
                        long k = Key(g.X, g.Y); float all = s.Cost + cost;
                        if (seen.TryGetValue(k, out float had) && had <= all + 0.01f) continue;
                        seen[k] = all;
                        var to = Start(g); to.Cost = all; to.Hurt = s.Hurt - g.Hp; to.From = here; to.By = new Leg { Dir = dir, X = g.X, Y = g.Y, Hop = hop == 1 };
                        stops.Add(to);
                        open.Push(all + (goal == null ? 0 : Math.Max(0f, Math.Abs(g.X - goal.X) - 30f) / WalkSpeed), stops.Count - 1);
                    }
            }
            return -1;
            long Key(float x, float y) => ((long)Math.Round(x / cell) << 20) + (long)Math.Round(y / cell);
        }

        /// <summary>Everywhere the moles of a team can get to on foot within so many seconds.</summary>
        List<Stop> Walks(int team, float seconds)
        {
            var stops = new List<Stop>();
            foreach (var m in Moles) if (m.Alive && m.Team == team && !m.Iron && m.Grounded) stops.Add(Start(m));
            Search(stops, seconds, 30, null);
            return stops;
        }

        /// <summary>
        /// Looks for a way on foot from a mole to the crate. Changes nothing in the world, so it may run beside the picture.
        /// Null when there is none within so many seconds.
        /// </summary>
        public List<Leg> WayToCrate(Mole from, float seconds)
        {
            var goal = Crate;
            if (goal == null || goal.Broken || goal.Chute || from.Iron || !from.Grounded) return null;
            var stops = new List<Stop> { Start(from) };
            int end = Search(stops, seconds, Math.Max(0, Math.Min(30, from.Hp - 20)), goal);
            return end < 0 ? null : Legs(stops, end);
        }

        /// <summary>A place right beside the crate for somebody who comes by teleport.</summary>
        public bool BesideCrate(out float x, out float y)
        {
            var c = Crate; x = y = 0;
            if (c == null || c.Broken || c.Chute) return false;
            for (int i = 0; i < 12; i++)
            {
                x = c.X + (i % 2 == 0 ? 1 : -1) * (31f + i / 4 * 2f); y = c.Y + (i / 2 % 3) * 12f;
                if (TeleportSpot(x, y, out float fx, out float fy) && Reaches(c, fx, fy)) return true;
            }
            x = c.X; y = c.Y + 34f + Mole.H * 0.5f;                                     // or on top of it
            return TeleportSpot(x, y, out float tx, out float ty) && Math.Abs(tx - c.X) < 26f && ty < c.Y + 60f;
        }

        /// <summary>Near enough to take the crate: right beside it, or an arm's length away over a post or a stone, but not through a wall.</summary>
        bool Reaches(Block goal, float x, float y)
        {
            const float arm = 36f; float dx = goal.X - x;
            if (Math.Abs(dx) > goal.Radius + Mole.HalfW + arm || Math.Abs(goal.Y - y) > goal.Radius + 34f) return false;
            if (BoxOverlaps(goal, x - Mole.HalfW - 5f, y - 5f, x + Mole.HalfW + 6f, y + Mole.H + 5f)) return true;
            if (!BoxOverlaps(goal, x - Mole.HalfW - arm, y + 8f, x + Mole.HalfW + arm, y + Mole.H + 5f)) return false;
            for (float d = Mole.HalfW + 1f, hand = y + 26f; d < Mole.HalfW + arm; d += 2f)
            {
                float px = x + Math.Sign(dx) * d;
                if (DistanceTo(goal, px, hand) <= 3f) break;
                if (SolidAt(px, hand)) return false;
            }
            return true;
        }

        static List<Leg> Legs(List<Stop> stops, int last)
        {
            var way = new List<Leg>();
            for (int i = last; stops[i].From >= 0; i = stops[i].From)
            {
                var l = stops[i].By;
                // Steps in one direction are one walk.
                if (!l.Hop && way.Count > 0 && !way[way.Count - 1].Hop && way[way.Count - 1].Dir == l.Dir) continue;
                way.Add(l);
            }
            way.Reverse();
            return way;
        }

        /// <summary>Walks a mole (that is not in the world) twenty steps or down from a ledge. Seconds it takes, or less than zero when it cannot or should not.</summary>
        float Stroll(Mole g, int dir, Block goal)
        {
            float from = g.X;
            for (int i = 0; i < 20; i++)
            {
                if (goal != null && Reaches(goal, g.X, g.Y)) break;
                foreach (var n in Mines) if (Math.Abs(n.X - g.X - dir * 8f) < 30f && Math.Abs(n.Y - g.Y) < 40f) return -1f;
                if (!WalkStep(g, dir)) break;
                if (g.Y < WaterLevel + 2f || g.X < 12f || g.X > Mask.Width - 12f) return -1f;
                if (!g.Grounded) return Drop(g) is var t && t < 0 ? -1f : t + Math.Abs(g.X - from) / WalkSpeed;
            }
            return Math.Abs(g.X - from) < 1f ? -1f : Math.Abs(g.X - from) / WalkSpeed;
        }

        float Leap(Mole g, int dir)
        {
            if (g.Wire != null) { bool under = g.WireUnder; LeaveWire(g); g.LetGo = true; if (under) return -1f; }
            g.Grounded = false; g.FallStartY = g.Y; g.VX = dir * 110f; g.VY = 215f;
            float x = g.X, y = g.Y, t = Drop(g);
            if (t < 0 || Math.Abs(g.X - x) + Math.Abs(g.Y - y) < 6f) return -1f;
            foreach (var n in Mines) if (Math.Abs(n.X - g.X) < 34f && Math.Abs(n.Y - g.Y) < 40f) return -1f;
            return t + 0.35f;
        }

        /// <summary>Until it comes down. A fall that hurts costs time as well; into the water, or one that hurts much, is no way at all.</summary>
        float Drop(Mole g)
        {
            for (int t = 1; t < 240; t++)
            {
                bool down = Fly(g);
                if (g.Y > g.FallStartY) g.FallStartY = g.Y;
                if (g.Y < WaterLevel + 2f || g.X < 12f || g.X > Mask.Width - 12f) return -1f;
                if (!down) continue;
                float heights = (g.FallStartY - g.Y) / 24f; int hurts = heights > 4f ? (int)(heights * 2f) : 0;
                if (g.Wire != null) hurts /= 2; else g.Y = (float)Math.Round(g.Y);
                g.Grounded = true; g.VX = g.VY = 0; g.FallStartY = g.Y; g.Hp -= hurts;
                return hurts > 40 ? -1f : t * Dt + 0.15f + 0.4f * hurts;
            }
            return -1f;
        }
    }

    /// <summary>Feet that follow a way leg by leg: asked before every step what to press.</summary>
    public sealed class Footwork
    {
        readonly List<World.Leg> _way; int _at, _still; bool _hop, _flew; float _lastX = float.NaN;
        /// <summary>Has come to the end; or is not where it should be, and somebody has to look for another way.</summary>
        public bool Done, Lost;
        public Footwork(List<World.Leg> way) { _way = way; }

        public void Next(Mole m, out int dir, out bool jump)
        {
            dir = 0; jump = false;
            if (Done || Lost) return;
            if (!m.Grounded) { _flew = true; _still = 0; return; }
            if (_at >= _way.Count) { Done = true; return; }
            var l = _way[_at];
            if (l.Hop)
            {
                if (!_hop) { m.Facing = l.Dir; jump = _hop = true; _flew = false; _still = 0; return; }
                if (!_flew && ++_still < 8) return;                         // it leaves the ground with the next tick
                _hop = false;
                if (Math.Abs(m.X - l.X) > 12f) { Lost = true; return; }
            }
            else if ((l.X - m.X) * l.Dir > 0.5f)
            {
                _still = m.X == _lastX ? _still + 1 : 0; _lastX = m.X;
                if (_still > 14) Lost = true; else dir = l.Dir;
                return;
            }
            if (Math.Abs(m.Y - l.Y) > (m.Wire != null ? 34f : 14f)) { Lost = true; return; }       // (a cable gives under the feet)
            _at++; _still = 0; _lastX = float.NaN;
        }
    }
}
