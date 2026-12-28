using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>What the computer makes of kegs and cables: it knocks powder over to the others, cuts cables and goes over its own.</summary>
    public sealed partial class Bot
    {
        readonly List<Block> _pile = new List<Block>();

        // ---------------- the club and the powder ----------------

        /// <summary>A keg in reach of the club, here or after a few steps: where would it fly?</summary>
        void Bats(bool walk)
        {
            if (_taste[(int)WeaponType.Club] <= 0 || !_sly || _w.Kegs.Count == 0) return;
            Blow(_me, float.NaN, 0f);
            if (!walk || _me.Iron || _me.Wire != null) return;
            for (int dir = -1; dir <= 1; dir += 2)
            {
                var g = new Mole { Id = _me.Id, Team = _me.Team, X = _me.X, Y = _me.Y, Grounded = true, Facing = dir };
                for (int d = 1, tried = 0; d <= 160 && tried < 4; d++)
                {
                    bool on = _w.Tread(g, dir);
                    if ((d % 8 == 0 || !on) && Math.Abs(g.X - _me.X) > 3f && Blow(g, g.X, 2f + 0.03f * d)) tried++;
                    if (!on) break;
                }
            }
        }

        /// <summary>All the blows from one place. False when there is no keg in reach.</summary>
        bool Blow(Mole m, float stand, float cost)
        {
            bool any = false;
            for (int i = 0; i < 28; i++)
            {
                float angle = i / 2 * 0.105f; if (i % 2 == 1) angle = (float)Math.PI - angle;
                if (!float.IsNaN(stand) && !(Reaches(m, angle, -3f) && Reaches(m, angle, 3f))) continue;     // it will not stand there to the pixel
                if (!_w.KegPath(m, angle, World.FuseSeconds, null, _pile, out float x, out float y)) continue;
                any = true; float dx = x - m.X, dy = y - m.Y - 22f;
                if (y < _w.WaterY + 10f || dx * dx + dy * dy < (World.KegRadius + 22f) * (World.KegRadius + 22f)) continue;       // it sinks, or it comes back
                int damage = _pile.Count > 1 ? World.KegDamage * 3 / 2 : World.KegDamage;
                if (Offer(WeaponType.Club, Score(x, y, World.KegRadius, damage) - cost, angle, 1f, x, y)) { _best.StandX = stand; _best.StandY = m.Y; }
            }
            return any;
        }

        /// <summary>Would the club meet a keg from a place a little to the side?</summary>
        bool Reaches(Mole m, float angle, float aside)
        {
            _w.KegsInReach(new Mole { Id = m.Id, Team = m.Team, X = m.X + aside, Y = m.Y, Facing = m.Facing }, angle, _pile);
            return _pile.Count > 0;
        }

        // ---------------- cables ----------------

        /// <summary>Whoever is on the cable of a hook comes down with it, and a road of the others is better gone.</summary>
        void FindWires()
        {
            foreach (var l in _w.Lines)
            {
                if (l.Cut) continue;
                bool ours = l.Team == _me.Team; float worth = ours ? -5f : 9f;
                foreach (var m in _w.Moles)
                {
                    if (!m.Alive || m.Wire != l) continue;
                    int hurt = _w.FallCost(m);
                    worth += m.Team == _me.Team ? -(m == _me ? 2.5f : 1.5f) * hurt - (hurt >= m.Hp ? 80f : 0f) : hurt + (hurt >= m.Hp ? 40f : 0f);
                }
                var links = l.Rope.Links;
                for (int i = links.Count > 6 ? 1 : 0; i < links.Count; i += 3) _ropes.Add((links[i], worth, !ours));
            }
        }

        /// <summary>How near to one of the others something simple would come from there. 30 = right on to somebody.</summary>
        float Prospect(float x, float y)
        {
            var there = new Mole { Id = _me.Id, Team = _me.Team, X = x, Y = y }; float hit = 0;
            for (int a = 1; a <= 8; a++)
                for (int p = 4; p <= 10; p += 2)
                    foreach (int side in new[] { 1, -1 })
                        if (_w.SimulateShot(there, WeaponType.Rocket, side > 0 ? a * 0.17f : (float)Math.PI - a * 0.17f, p * 0.1f, 3, out float hx, out float hy))
                            foreach (var m in _w.Moles) if (m.Alive && m.Team != _me.Team) hit = Math.Max(hit, 30f * (1f - World.BlastDistance(m, hx, hy) / 400f));
            return hit;
        }

        /// <summary>
        /// Is there a better place at the far end of a cable? It looks for one when there is nothing good to shoot at from
        /// here, and now and then because it likes to come over.
        /// </summary>
        bool Swing(out BotPlan plan)
        {
            plan = null;
            bool poor = _best.Score < 13f, whim = _rng.NextDouble() < 0.18;
            if (_taste[(int)WeaponType.Grapnel] <= 0 || !poor && !whim) return false;
            var ends = new List<(float s, float angle, float x, float y, float hx, float hy)>(); float now = Nearest(_me.X, _me.Y);
            var walk = new List<(float x, float y)>();                     // where it gets to on foot
            for (int dir = -1; dir <= 1; dir += 2)
            {
                var g = new Mole { Id = _me.Id, Team = _me.Team, X = _me.X, Y = _me.Y, Grounded = true, Facing = dir };
                for (int d = 1; d <= 950 && _w.Tread(g, dir); d++) if (d % 20 == 0) walk.Add((g.X, g.Y));
            }
            for (int i = 0; i < 74; i++)
            {
                float angle = (i / 2 * 3 - 33) * (float)Math.PI / 180f; if (i % 2 == 1) angle = (float)Math.PI - angle;
                if (_w.HookPath(_me, angle, null, out float hx, out float hy) != HookEnd.Holds) continue;
                float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle), way = Math.Abs(hx - _me.X) + Math.Abs(hy - _me.Y), x = hx - c * 24f, y = hy - s * 24f - 4f, near = Nearest(x, y);
                if (way < 140f || way > 950f || near < 70f || now - near < (poor ? 60f : 220f)) continue;
                if (walk.Exists(p => Math.Abs(p.x - x) < 45f && Math.Abs(p.y - y) < 60f)) continue;
                float score = (now - near) * 0.03f - way * 0.012f - (near < 130f ? 6f : 0f); bool powder = false;
                foreach (var k in _w.Kegs)
                {   // the hook sets off what it goes through, and that tears the cable
                    float dx = k.X - _me.X, dy = k.Y - _me.Y - World.HandY, along = dx * c + dy * s;
                    if (!k.Broken && along > -20f && along < way + 20f && Math.Abs(dy * c - dx * s) < 30f) { powder = true; break; }
                }
                foreach (var m in _w.Moles)
                {
                    float dx = m.X - _me.X, dy = m.Y + 22f - _me.Y - World.HandY, along = dx * c + dy * s;
                    if (m.Alive && m != _me && m.Team == _me.Team && along > 10f && along < way && Math.Abs(dy * c - dx * s) < 32f) { powder = true; break; }     // (a friend in its way)
                }
                if (powder) continue;
                foreach (var k in _w.Kegs) if (!k.Broken && Math.Abs(k.X - x) + Math.Abs(k.Y - y) < 130f) { score -= 12f; break; }
                foreach (var n in _w.Mines) if (Math.Abs(n.X - x) + Math.Abs(n.Y - y) < 70f) { score -= 12f; break; }
                foreach (var m in _w.Moles)
                {   // whoever is in its way gets a knock
                    float dx = m.X - _me.X, dy = m.Y + 22f - _me.Y - World.HandY, along = dx * c + dy * s;
                    if (m.Alive && m.Team != _me.Team && along > 20f && along < way && Math.Abs(dy * c - dx * s) < 20f) score += 8f;
                }
                ends.Add((score, angle, x, y, hx, hy));
            }
            if (ends.Count == 0) return false;
            ends.Sort((a, b) => b.s.CompareTo(a.s));
            float here = Prospect(_me.X, _me.Y), best = poor ? here + 5f : here - 3f;
            for (int i = 0, tried = 0; i < ends.Count && tried < 6; i++)
            {
                var e = ends[i]; bool same = false;
                for (int k = 0; k < i && !same; k++) same = Math.Abs(ends[k].x - e.x) + Math.Abs(ends[k].y - e.y) < 50f;
                if (same) continue;
                tried++; float there = Prospect(e.x, e.y) + e.s * 0.25f;
                if (there <= best) continue;
                best = there; plan = new BotPlan { Weapon = WeaponType.Grapnel, Angle = e.angle, Power = 1f, Score = there, HitX = e.hx, HitY = e.hy, TargetX = e.hx };
            }
            return plan != null;
        }

        /// <summary>How far the nearest of the others is.</summary>
        float Nearest(float x, float y)
        {
            float near = 9999f;
            foreach (var m in _w.Moles) if (m.Alive && m.Team != _me.Team) near = Math.Min(near, (float)Math.Sqrt((m.X - x) * (m.X - x) + (m.Y - y) * (m.Y - y)));
            return near;
        }
    }
}
