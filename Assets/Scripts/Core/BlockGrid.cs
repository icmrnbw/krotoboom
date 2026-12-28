using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// Buckets of blocks by place, so that shots and moles only look at what is near them. Rebuilt
    /// after every tick in which something moved. A new set of buckets is swapped in whole, so the
    /// bot may read the old one on its own thread meanwhile.
    /// </summary>
    sealed class BlockGrid
    {
        const int Cell = 64;
        readonly int _w, _h;
        readonly int[] _start;
        int[] _items = new int[256];

        public BlockGrid(int width, int height)
        {
            _w = width / Cell + 1; _h = height / Cell + 1;
            _start = new int[_w * _h + 1];
        }

        int Col(float x) { int c = (int)(x / Cell); return c < 0 ? 0 : c >= _w ? _w - 1 : c; }
        int Row(float y) { int c = (int)(y / Cell); return c < 0 ? 0 : c >= _h ? _h - 1 : c; }

        public void Fill(List<Block> blocks)
        {
            Array.Clear(_start, 0, _start.Length);
            // Count, then sum up, then place from the back.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = blocks.Count - 1; i >= 0; i--)
                {
                    var b = blocks[i];
                    if (b.Broken) continue;
                    float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                    for (int k = 0; k < b.Verts.Length; k++)
                    {
                        b.World(k, out float x, out float y);
                        if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
                    int c0 = Col(x0 - 1), c1 = Col(x1 + 1), r0 = Row(y0 - 1), r1 = Row(y1 + 1);
                    for (int r = r0; r <= r1; r++)
                        for (int c = c0; c <= c1; c++)
                            if (pass == 0) _start[r * _w + c]++;
                            else _items[--_start[r * _w + c]] = i;
                }
                if (pass != 0) continue;
                int sum = 0;
                for (int i = 0; i < _start.Length; i++) { sum += _start[i]; _start[i] = sum; }
                if (_items.Length < sum) _items = new int[sum * 2];
            }
        }

        /// <summary>Walks over the blocks near a box. The same block may come up more than once.</summary>
        public Near Around(float x0, float y0, float x1, float y1) => new Near(this, Col(x0), Row(y0), Col(x1), Row(y1));

        public struct Near
        {
            readonly BlockGrid _g; readonly int _c0, _c1, _r1; int _c, _r, _i, _end;
            public Near(BlockGrid g, int c0, int r0, int c1, int r1)
            {
                _g = g; _c0 = c0; _c1 = c1; _r1 = r1; _c = c0; _r = r0;
                int cell = r0 * g._w + c0;
                _i = g._start[cell]; _end = g._start[cell + 1];
            }
            public bool Next(out int id)
            {
                while (_i >= _end)
                {
                    if (++_c > _c1) { _c = _c0; if (++_r > _r1) { id = -1; return false; } }
                    int cell = _r * _g._w + _c;
                    _i = _g._start[cell]; _end = _g._start[cell + 1];
                }
                id = _g._items[_i++];
                return true;
            }
        }
    }

    public sealed partial class World
    {
        BlockGrid _grid;
        readonly BlockGrid[] _grids = new BlockGrid[3];
        int _gridTurn;

        /// <summary>Call after blocks were moved or added.</summary>
        void RebuildGrid()
        {
            _gridTurn = (_gridTurn + 1) % _grids.Length;
            var g = _grids[_gridTurn] ??= new BlockGrid(Mask.Width, Mask.Height);
            g.Fill(Blocks);
            _grid = g;
        }

        /// <summary>How far a shot flies before cables and cranes are in its way.</summary>
        public const float Clear = 620f;

        /// <summary>The block a point is in (within r), for shots; background posts don't count, those of cranes only for shots from afar.</summary>
        public Block BlockAt(float x, float y, float r, bool afar = false)
        {
            Block best = null;
            var near = _grid.Around(x - r, y - r, x + r, y + r);
            while (near.Next(out int i))
            {
                if (best != null && i >= best.Id) continue;
                var b = Blocks[i];
                if (b.Broken || b.Background && !(afar && b.Afar)) continue;
                float dx = b.X - x, dy = b.Y - y, rr = b.Radius + r;
                if (dx * dx + dy * dy > rr * rr) continue;
                if (Distance(b, x, y, out _, out _) <= r) best = b;
            }
            return best;
        }
    }
}
