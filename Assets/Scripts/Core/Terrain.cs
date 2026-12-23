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

        // ---------- Island detection ----------

        ulong[] _visited;
        readonly Stack<int> _stack = new Stack<int>(1 << 16);
        readonly List<int> _component = new List<int>(1 << 16);

        bool Visited(int i) => (_visited[i >> 6] & (1UL << (i & 63))) != 0;
        void Visit(int i) => _visited[i >> 6] |= 1UL << (i & 63);

        /// <summary>
        /// Looks for solid regions near (cx, cy) that no longer connect to the bottom row
        /// and lifts them out of the mask. Components bigger than maxIslandPixels stay in place.
        /// </summary>
        public List<Island> DetachIslands(int cx, int cy, int r, int maxIslandPixels = 1_500_000)
        {
            var result = new List<Island>();
            int words = (Width * Height + 63) >> 6;
            if (_visited == null || _visited.Length != words) _visited = new ulong[words];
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
                    if (Visited(idx)) continue;
                    if (!ExploreFloating(idx, maxIslandPixels)) continue;
                    result.Add(Extract());
                }
            }
            return result;
        }

        /// <summary>
        /// Depth-first search preferring downward moves. Returns true when the component is
        /// floating (never reaches y == 0 nor an already visited, hence anchored, pixel).
        /// </summary>
        bool ExploreFloating(int start, int maxPixels)
        {
            _stack.Clear(); _component.Clear();
            if (_current == null || _current.Length != _visited.Length) _current = new ulong[_visited.Length];
            _stack.Push(start); Visit(start);
            _current[start >> 6] |= 1UL << (start & 63);
            bool anchored = false;
            while (_stack.Count > 0)
            {
                int i = _stack.Pop();
                _component.Add(i);
                int x = i % Width, y = i / Width;
                if (y == 0) { anchored = true; break; }
                if (_component.Count > maxPixels) { anchored = true; break; }
                // Push up first so down is explored first.
                TryPush(x, y + 1, ref anchored);
                TryPush(x - 1, y, ref anchored);
                TryPush(x + 1, y, ref anchored);
                TryPush(x, y - 1, ref anchored);
                if (anchored) break;
            }
            ClearCurrent();
            return !anchored;
        }

        void TryPush(int x, int y, ref bool anchored)
        {
            if (!InBounds(x, y)) return;
            int i = y * Width + x;
            if (!IsGround(i)) return;
            if (Visited(i))
            {
                // Visited by an earlier search, which only stops early on an anchor.
                if ((_current[i >> 6] & (1UL << (i & 63))) == 0) anchored = true;
                return;
            }
            Visit(i);
            _current[i >> 6] |= 1UL << (i & 63);
            _stack.Push(i);
        }

        ulong[] _current;

        void ClearCurrent()
        {
            foreach (var c in _component) _current[c >> 6] &= ~(1UL << (c & 63));
            foreach (var c in _stack) _current[c >> 6] &= ~(1UL << (c & 63));
        }

        Island Extract()
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var i in _component)
            {
                int x = i % Width, y = i / Width;
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (y < minY) minY = y; if (y > maxY) maxY = y;
            }
            var isl = new Island { OriginX = minX, OriginY = minY, Width = maxX - minX + 1, Height = maxY - minY + 1 };
            isl.Pixels = new byte[isl.Width * isl.Height];
            foreach (var i in _component)
            {
                int x = i % Width, y = i / Width;
                isl.Pixels[(y - minY) * isl.Width + (x - minX)] = Data[i];
                Data[i] = Mat.Air;
            }
            isl.Count = _component.Count;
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
