using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>Material ids stored in the low nibble of each mask byte.</summary>
    public static class Mat
    {
        public const byte Air = 0;
        public const byte Dirt = 1;
        public const byte Brick = 2;
        public const byte Stone = 3;
        /// <summary>Wooden stairs: solid for shots, but moles only stand on it (one-way from below).</summary>
        public const byte Stairs = 4;
        public const byte Straw = 5;
        public const byte Wood = 6;
        public const byte Glass = 7;
        public const byte Concrete = 8;
        public const byte Steel = 9;
        public const byte RConcrete = 10;
        /// <summary>Building foam: only ever a block, never in the mask.</summary>
        public const byte Foam = 11;
        /// <summary>A keg of powder: goes up when it is broken, burnt or dropped. Only ever a block.</summary>
        public const byte Keg = 12;
        /// <summary>Ice: slippery, floats, breaks like glass. Only ever a block.</summary>
        public const byte Ice = 13;
        public const byte TypeMask = 0x0F;
        public const byte Burnt = 0x10;

        public static byte Type(byte v) => (byte)(v & TypeMask);
        public static bool IsSolid(byte v) => (v & TypeMask) != Air;
    }

    /// <summary>A rectangle of changed pixels, inclusive min, exclusive max.</summary>
    public struct DirtyRect
    {
        public int XMin, YMin, XMax, YMax;
        public bool IsEmpty => XMax <= XMin || YMax <= YMin;
        public static DirtyRect Empty => new DirtyRect { XMin = int.MaxValue, YMin = int.MaxValue, XMax = int.MinValue, YMax = int.MinValue };
        public void Add(int x, int y)
        {
            if (x < XMin) XMin = x; if (y < YMin) YMin = y;
            if (x + 1 > XMax) XMax = x + 1; if (y + 1 > YMax) YMax = y + 1;
        }
        public void Add(DirtyRect r)
        {
            if (r.IsEmpty) return;
            if (r.XMin < XMin) XMin = r.XMin; if (r.YMin < YMin) YMin = r.YMin;
            if (r.XMax > XMax) XMax = r.XMax; if (r.YMax > YMax) YMax = r.YMax;
        }
    }

    /// <summary>A hinge: two blocks turn round one point of the map. B = -1 pins block A to the world.</summary>
    public struct LinkSpec
    {
        public int A, B; public float X, Y;
        /// <summary>Tears off under this much pull, in weights of a wooden beam of 100 x 20 px; 0 = never.</summary>
        public float Strength;
    }

    /// <summary>A detached piece of terrain: pixel offsets relative to (OriginX, OriginY).</summary>
    public sealed class Island
    {
        public int OriginX, OriginY, Width, Height;
        public byte[] Pixels; // Width*Height, row-major, Air where empty
        public int Count;
    }

    /// <summary>
    /// Pixel mask of materials. 1 pixel = 1 game unit. y = 0 is the bottom row.
    /// Engine-independent so it can run on a server and in tests.
    /// </summary>
    public sealed class TerrainMask
    {
        public readonly int Width, Height;
        public readonly byte[] Data;
        /// <summary>Building blocks the map places on top of the ground (they live in the physics, not in the mask).</summary>
        public readonly List<BlockSpec> BlockSpecs = new List<BlockSpec>();
        /// <summary>Hinges between blocks, or between a block and the world.</summary>
        public readonly List<LinkSpec> Links = new List<LinkSpec>();

        public TerrainMask(int width, int height)
        {
            Width = width; Height = height;
            Data = new byte[width * height];
        }

        public bool IsGround(int i) => (Data[i] & Mat.TypeMask) != 0;

        public bool InBounds(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

        public byte Get(int x, int y) => InBounds(x, y) ? Data[y * Width + x] : Mat.Air;

        public bool Solid(int x, int y) => InBounds(x, y) && (Data[y * Width + x] & Mat.TypeMask) != 0;

        public void Set(int x, int y, byte v) { if (InBounds(x, y)) Data[y * Width + x] = v; }

        /// <summary>True if any pixel of the axis-aligned box is solid.</summary>
        public bool BoxSolid(int xMin, int yMin, int xMax, int yMax)
        {
            for (int y = yMin; y <= yMax; y++)
                for (int x = xMin; x <= xMax; x++)
                    if (Solid(x, y)) return true;
            return false;
        }

        /// <summary>Surface normal estimated from solid pixels around (x,y); points into air.</summary>
        public void Normal(float x, float y, int radius, out float nx, out float ny)
        {
            int cx = (int)Math.Round(x), cy = (int)Math.Round(y);
            float sx = 0, sy = 0;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > radius * radius) continue;
                    if (Solid(cx + dx, cy + dy)) { sx -= dx; sy -= dy; }
                }
            float len = (float)Math.Sqrt(sx * sx + sy * sy);
            if (len < 1e-4f) { nx = 0; ny = 1; return; }
            nx = sx / len; ny = sy / len;
        }

        /// <summary>
        /// Carves a circle in the ground. Stone resists: it is only removed within stoneRadiusFactor * r.
        /// Leaves a burnt rim a few pixels wide. Returns the changed area.
        /// </summary>
        public DirtyRect Carve(int cx, int cy, int r, float stoneRadiusFactor = 0.55f, int rim = 4)
        {
            var dirty = DirtyRect.Empty;
            int outer = r + rim;
            int r2 = r * r, outer2 = outer * outer;
            int sr = (int)(r * stoneRadiusFactor); int sr2 = sr * sr;
            int y0 = Math.Max(0, cy - outer), y1 = Math.Min(Height - 1, cy + outer);
            int x0 = Math.Max(0, cx - outer), x1 = Math.Min(Width - 1, cx + outer);
            for (int y = y0; y <= y1; y++)
            {
                int dy = y - cy; int row = y * Width;
                for (int x = x0; x <= x1; x++)
                {
                    int dx = x - cx; int d2 = dx * dx + dy * dy;
                    if (d2 > outer2) continue;
                    byte v = Data[row + x];
                    byte t = (byte)(v & Mat.TypeMask);
                    if (t == Mat.Air) continue;
                    bool remove = t == Mat.Stone ? d2 <= sr2 : d2 <= r2;
                    if (remove) Data[row + x] = Mat.Air;
                    else Data[row + x] = (byte)(v | Mat.Burnt);
                    dirty.Add(x, y);
                }
            }
            return dirty;
        }

        /// <summary>Clears away the last crumbs: solid pixels with next to nothing around them.</summary>
        public void Crumble(DirtyRect r)
        {
            int x0 = Math.Max(2, r.XMin - 1), x1 = Math.Min(Width - 3, r.XMax), y0 = Math.Max(2, r.YMin - 1), y1 = Math.Min(Height - 3, r.YMax);
            for (int pass = 0; pass < 2; pass++)
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int i = y * Width + x;
                        if ((Data[i] & Mat.TypeMask) == 0) continue;
                        int n = 0;
                        for (int oy = -2; oy <= 2; oy++) for (int ox = -2; ox <= 2; ox++) if ((Data[i + oy * Width + ox] & Mat.TypeMask) != 0) n++;
                        if (n < 9) Data[i] = Mat.Air;
                    }
        }

        // ---------- Island detection ----------

        ulong[] _visited, _current;
        readonly Stack<int> _stack = new Stack<int>(1 << 12);
        readonly List<int> _component = new List<int>(1 << 12);

        /// <summary>A stretch of ground in one row, both ends included.</summary>
        struct Run { public int Y, A, B; }
        readonly Stack<Run> _runStack = new Stack<Run>(1 << 10);
        readonly List<Run> _runs = new List<Run>(1 << 10);
        const int SmallIsland = 4000;   // up to here a search goes pixel by pixel, beyond it row by row

        static bool Marked(ulong[] map, int i) => (map[i >> 6] & (1UL << (i & 63))) != 0;
        static void Mark(ulong[] map, int i) => map[i >> 6] |= 1UL << (i & 63);
        static void Unmark(ulong[] map, int i) => map[i >> 6] &= ~(1UL << (i & 63));

        /// <summary>
        /// Looks for solid regions near (cx, cy) that no longer connect to the bottom row
        /// and lifts them out of the mask. Components bigger than maxIslandPixels stay in place.
        /// </summary>
        public List<Island> DetachIslands(int cx, int cy, int r, int maxIslandPixels = 1_500_000)
        {
            var result = new List<Island>();
            int words = (Width * Height + 63) >> 6;
            if (_visited == null || _visited.Length != words) { _visited = new ulong[words]; _current = new ulong[words]; }
            else Array.Clear(_visited, 0, words);

            // Seeds: solid pixels on a ring just outside the crater.
            int seedR = r + 2;
            int steps = Math.Max(16, (int)(2 * Math.PI * seedR / 2));
            for (int s = 0; s < steps; s++)
            {
                double a = 2 * Math.PI * s / steps;
                for (int ring = 0; ring < 6; ring++)
                {
                    int x = cx + (int)Math.Round(Math.Cos(a) * (seedR + ring));
                    int y = cy + (int)Math.Round(Math.Sin(a) * (seedR + ring));
                    if (!InBounds(x, y) || !IsGround(y * Width + x)) continue;
                    int idx = y * Width + x;
                    if (Marked(_visited, idx)) continue;
                    if (ExploreFloating(idx, out bool big)) result.Add(Extract(false));
                    else if (big && ExploreRuns(x, y, maxIslandPixels)) result.Add(Extract(true));
                }
            }
            return result;
        }

        /// <summary>
        /// Depth-first search preferring downward moves: firm ground is known for what it is after a short dive.
        /// Returns true when the component is floating (never reaches y == 0 nor an already visited, hence anchored, pixel).
        /// big: it gave up, and has left no marks.
        /// </summary>
        bool ExploreFloating(int start, out bool big)
        {
            _stack.Clear(); _component.Clear(); big = false;
            _stack.Push(start); Mark(_visited, start); Mark(_current, start);
            bool anchored = false;
            while (_stack.Count > 0)
            {
                int i = _stack.Pop();
                _component.Add(i);
                int x = i % Width, y = i / Width;
                if (y == 0) { anchored = true; break; }
                if (_component.Count > SmallIsland) { big = true; break; }
                // Push up first so down is explored first.
                TryPush(x, y + 1, ref anchored);
                TryPush(x - 1, y, ref anchored);
                TryPush(x + 1, y, ref anchored);
                TryPush(x, y - 1, ref anchored);
                if (anchored) break;
            }
            foreach (var c in _component) { Unmark(_current, c); if (big) Unmark(_visited, c); }
            foreach (var c in _stack) { Unmark(_current, c); if (big) Unmark(_visited, c); }
            return !anchored && !big;
        }

        void TryPush(int x, int y, ref bool anchored)
        {
            if (!InBounds(x, y)) return;
            int i = y * Width + x;
            if (!IsGround(i)) return;
            if (Marked(_visited, i))
            {
                // Visited by an earlier search, which only stops early on an anchor.
                if (!Marked(_current, i)) anchored = true;
                return;
            }
            Mark(_visited, i); Mark(_current, i);
            _stack.Push(i);
        }

        /// <summary>The same search for a large region, a whole stretch of a row at a time.</summary>
        bool ExploreRuns(int x, int y, int maxPixels)
        {
            _runStack.Clear(); _runs.Clear();
            bool anchored = false; int count = 0;
            PushRun(x, y);
            while (_runStack.Count > 0 && !anchored)
            {
                var r = _runStack.Pop();
                _runs.Add(r); count += r.B - r.A + 1;
                if (r.Y == 0 || count > maxPixels) { anchored = true; break; }
                Beside(r, r.Y + 1, ref anchored);
                if (!anchored) Beside(r, r.Y - 1, ref anchored);
            }
            foreach (var r in _runs) MarkRun(_current, r, false);
            foreach (var r in _runStack) MarkRun(_current, r, false);
            return !anchored;
        }

        /// <summary>Goes on to the stretches of row y that touch run r.</summary>
        void Beside(Run r, int y, ref bool anchored)
        {
            if (y >= Height) return;
            int row = y * Width;
            for (int x = r.A; x <= r.B; x++)
            {
                if ((Data[row + x] & Mat.TypeMask) == 0) continue;
                if (Marked(_visited, row + x))
                {
                    if (!Marked(_current, row + x)) { anchored = true; return; }
                    while (x < r.B && (Data[row + x + 1] & Mat.TypeMask) != 0) x++;
                    continue;
                }
                x = PushRun(x, y);
            }
        }

        /// <summary>Marks the whole stretch around (x, y) and puts it on the stack; returns its last pixel.</summary>
        int PushRun(int x, int y)
        {
            int row = y * Width, a = x, b = x;
            while (a > 0 && (Data[row + a - 1] & Mat.TypeMask) != 0) a--;
            while (b < Width - 1 && (Data[row + b + 1] & Mat.TypeMask) != 0) b++;
            var r = new Run { Y = y, A = a, B = b };
            MarkRun(_visited, r, true); MarkRun(_current, r, true);
            _runStack.Push(r);
            return b;
        }

        void MarkRun(ulong[] map, Run r, bool on)
        {
            int i = r.Y * Width + r.A, last = r.Y * Width + r.B;
            while (i <= last)
            {
                int bit = i & 63, n = Math.Min(64 - bit, last - i + 1);
                ulong m = (n == 64 ? ulong.MaxValue : (1UL << n) - 1) << bit;
                if (on) map[i >> 6] |= m; else map[i >> 6] &= ~m;
                i += n;
            }
        }

        Island Extract(bool byRuns)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue, count = 0;
            if (byRuns)
                foreach (var r in _runs)
                {
                    if (r.A < minX) minX = r.A; if (r.B > maxX) maxX = r.B;
                    if (r.Y < minY) minY = r.Y; if (r.Y > maxY) maxY = r.Y;
                    count += r.B - r.A + 1;
                }
            else
            {
                foreach (var i in _component)
                {
                    int x = i % Width, y = i / Width;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
                count = _component.Count;
            }
            var isl = new Island { OriginX = minX, OriginY = minY, Width = maxX - minX + 1, Height = maxY - minY + 1, Count = count };
            isl.Pixels = new byte[isl.Width * isl.Height];
            if (byRuns)
                foreach (var r in _runs)
                {
                    int from = r.Y * Width + r.A, n = r.B - r.A + 1;
                    Buffer.BlockCopy(Data, from, isl.Pixels, (r.Y - minY) * isl.Width + r.A - minX, n);
                    Array.Clear(Data, from, n);
                }
            else
                foreach (var i in _component)
                {
                    int x = i % Width, y = i / Width;
                    isl.Pixels[(y - minY) * isl.Width + (x - minX)] = Data[i];
                    Data[i] = Mat.Air;
                }
            return isl;
        }

        /// <summary>Writes an island back into the mask at the given origin.</summary>
        public DirtyRect Stamp(Island isl, int originX, int originY)
        {
            var dirty = DirtyRect.Empty;
            for (int y = 0; y < isl.Height; y++)
                for (int x = 0; x < isl.Width; x++)
                {
                    byte v = isl.Pixels[y * isl.Width + x];
                    if (v == Mat.Air) continue;
                    int wx = originX + x, wy = originY + y;
                    if (!InBounds(wx, wy)) continue;
                    int i = wy * Width + wx;
                    Data[i] = v;
                    dirty.Add(wx, wy);
                }
            return dirty;
        }
    }
}
