using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// Oil as the computer sees it: moles black with it that would burn like torches, pools that would go up under somebody's
    /// feet, and closed pockets that would throw a burning fountain over whoever stands near.
    /// </summary>
    public sealed partial class Bot
    {
        // Who would burn is kept as bits, one for each mole: nobody burns twice.
        readonly List<(List<(float x, float y)> at, int who)> _pools = new List<(List<(float, float)>, int)>();
        readonly List<(World.OilWell well, int who)> _wells = new List<(World.OilWell, int)>();
        int _black;                                             // those who have oil on them
        float[] _burns;                                         // what it is worth when somebody burns

        const float Cell = 22f;

        void FindOil()
        {
            var moles = _w.Moles; _burns = new float[moles.Count];
            foreach (var m in moles)
            {
                if (!m.Alive || m.Id > 30) continue;
                float hp = (10f + 18f * Math.Max(0.35f, m.Oil)) * (m.Iron ? 0.5f : 1f); bool ends = hp >= m.Hp;
                _burns[m.Id] = m.Team != _me.Team ? Math.Min(hp, m.Hp) + (ends ? 40f : 0f) : -(m == _me ? 2.2f : 1.5f) * hp - (ends ? 80f : 0f);
                if (m.Oil > 0.05f && m.Blaze <= 0) _black |= 1 << m.Id;
            }
            foreach (var w in _w.Wells)
            {
                if (w.Gush >= 0) continue;
                int who = 0;
                foreach (var m in moles)
                {
                    float dx = Math.Abs(m.X - w.X), up = m.Y - w.Y;
                    if (m.Alive && m.Id <= 30 && (up > 0 ? up < 230f && dx < 120f : up > -420f && dx < 60f)) who |= 1 << m.Id;
                }
                if (who != 0) _wells.Add((w, who));
            }
            var cells = new Dictionary<(int x, int y), bool>();             // seen already?
            for (int i = 0, n = _w.DropCount; i < n; i++)
            {
                ref var d = ref _w.Drops[i];
                if (d.Kind != Liquid.Oil || d.Fire > 0 || d.Foam > 0) continue;
                bool shut = false; foreach (var w in _w.Wells) if (w.Gush < 0 && w.Holds(ref d)) { shut = true; break; }
                if (!shut) cells[((int)Math.Floor(d.X / Cell), (int)Math.Floor(d.Y / Cell))] = false;
            }
            foreach (var first in new List<(int x, int y)>(cells.Keys))
            {
                if (cells[first]) continue;
                var pool = new List<(float x, float y)>(); var open = new Stack<(int x, int y)>(); open.Push(first); cells[first] = true;
                while (open.Count > 0)
                {
                    var (cx, cy) = open.Pop(); pool.Add(((cx + 0.5f) * Cell, (cy + 0.5f) * Cell));
                    for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (cells.TryGetValue((cx + dx, cy + dy), out bool seen) && !seen) { cells[(cx + dx, cy + dy)] = true; open.Push((cx + dx, cy + dy)); }
                }
                int who = 0;
                foreach (var m in moles)
                    if (m.Alive && m.Id <= 30) foreach (var (x, y) in pool) if (Math.Abs(x - m.X) < 27f && y > m.Y - 26f && y < m.Y + 40f) { who |= 1 << m.Id; break; }
                if (who != 0) _pools.Add((pool, who));
            }
        }

        /// <summary>Who would burn after a blast at a point.</summary>
        int Lit(float x, float y, int radius)
        {
            if (_black == 0 && _pools.Count == 0 && _wells.Count == 0) return 0;
            int who = 0; float r = radius * 1.1f + 12f;
            if (_black != 0) foreach (var m in _w.Moles) if (m.Id <= 30 && (_black >> m.Id & 1) != 0 && World.BlastDistance(m, x, y) < r) who |= 1 << m.Id;
            foreach (var (at, those) in _pools)
                foreach (var (px, py) in at) if ((px - x) * (px - x) + (py - y) * (py - y) < r * r) { who |= those; break; }
            foreach (var (w, those) in _wells)
            {
                float a = w.RX / 1.4f, b = w.RY / 1.4f, dx = Math.Max(0f, Math.Abs(x - w.X) - a + b), dy = y - w.Y, near = radius * 0.95f + b;
                if (dx * dx + dy * dy < near * near) who |= those;
            }
            return who;
        }

        /// <summary>What it is worth when they burn, the enemies, or what it costs when they are its own.</summary>
        float Burning(int who, bool good)
        {
            float sum = 0;
            for (int i = 0; who != 0 && i < _burns.Length; i++, who >>= 1) if ((who & 1) != 0 && _burns[i] > 0 == good) sum += _burns[i];
            return sum;
        }

        /// <summary>What it is worth to rain fire on somebody, because of the oil on him and round him.</summary>
        float Fuel(Mole foe)
        {
            int bit = foe.Id <= 30 ? 1 << foe.Id : 0, who = _black & bit;
            foreach (var (_, those) in _pools) if ((those & bit) != 0) who |= those;
            return Burning(who, true) + Burning(who, false);
        }

        /// <summary>Does it go off with fire?</summary>
        static bool Hot(WeaponType t) => !(t is WeaponType.Acid or WeaponType.Gas);
    }
}
