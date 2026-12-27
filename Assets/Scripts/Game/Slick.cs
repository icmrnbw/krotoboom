using System;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Many lumps drawn as one smooth shape: what is close together runs together like drops of water. It keeps, on
    /// small tiles of a grid, how deep every point lies under the common surface of all lumps, and cuts the shape out
    /// of that at any depth: outlines, bodies and lights all follow the same line. Clear, Add, Close, Fill.
    /// </summary>
    public sealed class Slick
    {
        const int N = 16, S = N + 1, Q = S * S;         // cells along a tile, samples along it, samples in it
        const float Soft = 2.6f, Cut = .04f, Far = 8.3f;    // lumps feel each other this far beyond their surface
        static readonly float[] Fade = MakeFade();
        static float[] MakeFade()
        {
            var t = new float[(int)((20 + Far) * 16) + 2];
            for (int i = 0; i < t.Length; i++) t[i] = Mathf.Max(0, Mathf.Exp(-(i / 16f - 20) / Soft) - Cut);
            return t;
        }

        float[] _f = new float[48 * Q];
        int[] _tx = new int[48], _ty = new int[48], _next = new int[48];
        float[] _deepest = new float[48];
        readonly int[] _head = new int[256];
        readonly uint[] _row = new uint[S];
        readonly Vector2[] _p = new Vector2[6];
        int _tiles;
        float _cell = 4;

        public bool Empty => _tiles == 0;

        /// <summary>Starts anew. The size of a cell of the grid in px: the finer, the smoother.</summary>
        public void Clear(float cell)
        {
            _cell = cell; _tiles = 0;
            for (int i = 0; i < _head.Length; i++) _head[i] = -1;
        }

        int Tile(int tx, int ty)
        {
            int h = (tx * 73856093 ^ ty * 19349663) & 255;
            for (int t = _head[h]; t >= 0; t = _next[t]) if (_tx[t] == tx && _ty[t] == ty) return t;
            if (_tiles == _tx.Length)
            {
                int m = _tiles * 2;
                Array.Resize(ref _f, m * Q); Array.Resize(ref _tx, m); Array.Resize(ref _ty, m); Array.Resize(ref _next, m); Array.Resize(ref _deepest, m);
            }
            Array.Clear(_f, _tiles * Q, Q);
            _tx[_tiles] = tx; _ty[_tiles] = ty; _next[_tiles] = _head[h];
            return _head[h] = _tiles++;
        }

        /// <summary>A lump, drawn out from one point to another, as thick as r0 at one end and r1 at the other.</summary>
        public void Add(float x0, float y0, float r0, float x1, float y1, float r1)
        {
            float far = Mathf.Max(r0, r1) + Far, c = _cell, ex = x1 - x0, ey = y1 - y0, l2 = ex * ex + ey * ey, inv = l2 > 1e-4f ? 1 / l2 : 0, dr = r1 - r0;
            int i0 = Mathf.CeilToInt((Mathf.Min(x0, x1) - far) / c), i1 = Mathf.FloorToInt((Mathf.Max(x0, x1) + far) / c),
                j0 = Mathf.CeilToInt((Mathf.Min(y0, y1) - far) / c), j1 = Mathf.FloorToInt((Mathf.Max(y0, y1) + far) / c);
            // The samples on the edge of a tile belong to both neighbours.
            for (int ty = j0 - 1 >> 4; ty <= j1 >> 4; ty++)
                for (int tx = i0 - 1 >> 4; tx <= i1 >> 4; tx++)
                {
                    int left = tx * N, low = ty * N, t = Tile(tx, ty) * Q;
                    int a0 = Math.Max(i0, left), a1 = Math.Min(i1, left + N), b0 = Math.Max(j0, low), b1 = Math.Min(j1, low + N);
                    for (int j = b0; j <= b1; j++)
                    {
                        float py = j * c - y0; int at = t + (j - low) * S + a0 - left;
                        for (int i = a0; i <= a1; i++, at++)
                        {
                            float px = i * c - x0, u = (px * ex + py * ey) * inv; u = u < 0 ? 0 : u > 1 ? 1 : u;
                            float dx = px - ex * u, dy = py - ey * u, d = Mathf.Sqrt(dx * dx + dy * dy) - r0 - dr * u;
                            if (d < Far) _f[at] += Fade[(int)((d + 20) * 16)];
                        }
                    }
                }
        }

        /// <summary>All lumps are in: turns their sum into depths.</summary>
        public void Close()
        {
            for (int t = 0; t < _tiles; t++)
            {
                float most = -99;
                for (int i = t * Q, end = i + Q; i < end; i++)
                {
                    // A quick logarithm out of the bits of the number; its little bends do not show.
                    float d = _f[i] <= 0 ? -Far : Mathf.Max(-Far, Soft * (BitConverter.SingleToInt32Bits(_f[i]) * 8.262958e-8f - 87.98997f));
                    _f[i] = d;
                    if (d > most) most = d;
                }
                _deepest[t] = most;
            }
        }

        /// <summary>
        /// Fills all that lies at least this deep (below 0: outside the surface), moved by (mx, my). The edge fades out
        /// over some px, for there is no other smoothing. A tint may give every place its own colour.
        /// </summary>
        public void Fill(SpriteMesh m, Spr s, float deep, float mx, float my, Color32 c, float fade = .8f, Func<float, float, Color32> tint = null)
        {
            float cell = _cell;
            for (int t = 0; t < _tiles; t++)
            {
                if (_deepest[t] <= deep) continue;
                int at = t * Q;
                for (int j = 0; j < S; j++)
                {
                    uint r = 0;
                    for (int i = 0; i < S; i++) if (_f[at + j * S + i] > deep) r |= 1u << i;
                    _row[j] = r;
                }
                float x0 = _tx[t] * N * cell + mx, y0 = _ty[t] * N * cell + my;
                for (int j = 0; j < N; j++)
                {
                    uint a = _row[j], b = _row[j + 1], any = (a | a >> 1 | b | b >> 1) & 0xffff;
                    if (any == 0) continue;
                    uint full = a & a >> 1 & b & b >> 1 & 0xffff;
                    for (int i = 0; i < N; i++)
                    {
                        if ((full >> i & 1) != 0)
                        {
                            int from = i, most = tint != null ? 3 : N;
                            while (i + 1 < N && i + 1 - from < most && (full >> i + 1 & 1) != 0) i++;
                            float l = x0 + from * cell, r = x0 + (i + 1) * cell, lo = y0 + j * cell, hi = lo + cell;
                            if (tint == null) m.Quad(s, new Vector2(l, lo), new Vector2(r, lo), new Vector2(r, hi), new Vector2(l, hi), c, c, c, c);
                            else m.Quad(s, new Vector2(l, lo), new Vector2(r, lo), new Vector2(r, hi), new Vector2(l, hi), tint(l, lo), tint(r, lo), tint(r, hi), tint(l, hi));
                        }
                        else if ((any >> i & 1) != 0) Border(m, s, at + j * S + i, x0 + i * cell, y0 + j * cell, deep, tint != null ? tint(x0 + (i + .5f) * cell, y0 + (j + .5f) * cell) : c, fade);
                    }
                }
            }
        }

        /// <summary>A cell the edge runs through.</summary>
        void Border(SpriteMesh m, Spr s, int at, float x, float y, float deep, Color32 c, float fade)
        {
            float a = _f[at] - deep, b = _f[at + 1] - deep, d = _f[at + S] - deep, e = _f[at + S + 1] - deep, k = _cell;   // round the cell: a, b, e, d
            bool ia = a > 0, ib = b > 0, ie = e > 0, id = d > 0;
            Vector2 A = new Vector2(x, y), B = new Vector2(x + k, y), E = new Vector2(x + k, y + k), D = new Vector2(x, y + k);
            Vector2 ab = new Vector2(x + k * a / (a - b), y), be = new Vector2(x + k, y + k * b / (b - e)), ed = new Vector2(x + k * d / (d - e), y + k), da = new Vector2(x, y + k * a / (a - d));
            if (ia == ie && ib == id && ia != ib && a + b + d + e <= 0)
            {
                // Two corners that only just do not meet.
                if (ia) { Corner(m, s, A, ab, da, c, fade); Corner(m, s, E, ed, be, c, fade); }
                else { Corner(m, s, B, be, ab, c, fade); Corner(m, s, D, da, ed, c, fade); }
                return;
            }
            int n = 0; Vector2 first = default, last = default; bool open = false, late = false;
            void Go(Vector2 p, bool inside, bool next, Vector2 cross)
            {
                if (inside) _p[n++] = p;
                if (inside == next) return;
                _p[n++] = cross;
                if (inside) { last = cross; open = true; }
                else if (open) { m.Fringe(s, last, cross, c, fade); open = false; }
                else { first = cross; late = true; }
            }
            Go(A, ia, ib, ab); Go(B, ib, ie, be); Go(E, ie, id, ed); Go(D, id, ia, da);
            if (open && late) m.Fringe(s, last, first, c, fade);
            m.Fan(s, _p, n, c);
        }

        void Corner(SpriteMesh m, Spr s, Vector2 p, Vector2 from, Vector2 to, Color32 c, float fade)
        {
            m.Triangle(s, p, from, to, c);
            m.Fringe(s, from, to, c, fade);
        }
    }
}
