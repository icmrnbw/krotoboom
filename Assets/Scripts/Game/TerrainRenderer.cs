using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Draws the terrain mask as 128x128 chunk sprites. Colours are computed from the mask
    /// (material, depth from surface, burnt flag), so the cartoon outline and grass follow
    /// every crater automatically.
    /// </summary>
    public sealed class TerrainRenderer : MonoBehaviour
    {
        public const int ChunkSize = 128;

        TerrainMask _mask;
        int _cx, _cy;
        Texture2D[] _tex;
        SpriteRenderer[] _sr;
        Color32[] _buf = new Color32[ChunkSize * ChunkSize];

        static readonly Color32 Outline = new Color32(38, 24, 18, 255);
        static readonly Color32 Grass = new Color32(104, 186, 62, 255);
        static readonly Color32 GrassDark = new Color32(70, 140, 44, 255);

        public void Init(TerrainMask mask)
        {
            _mask = mask;
            _cx = (mask.Width + ChunkSize - 1) / ChunkSize;
            _cy = (mask.Height + ChunkSize - 1) / ChunkSize;
            _tex = new Texture2D[_cx * _cy];
            _sr = new SpriteRenderer[_cx * _cy];
            Redraw(new DirtyRect { XMin = 0, YMin = 0, XMax = mask.Width, YMax = mask.Height });
        }

        /// <summary>Re-colours every chunk touched by the rectangle (grown by the outline width).</summary>
        public void Redraw(DirtyRect r)
        {
            if (r.IsEmpty) return;
            int pad = 8;
            int c0 = Mathf.Max(0, (r.XMin - pad) / ChunkSize), c1 = Mathf.Min(_cx - 1, (r.XMax + pad) / ChunkSize);
            int r0 = Mathf.Max(0, (r.YMin - pad) / ChunkSize), r1 = Mathf.Min(_cy - 1, (r.YMax + pad) / ChunkSize);
            for (int cy = r0; cy <= r1; cy++)
                for (int cx = c0; cx <= c1; cx++)
                    DrawChunk(cx, cy);
        }

        void DrawChunk(int cx, int cy)
        {
            int idx = cy * _cx + cx;
            int x0 = cx * ChunkSize, y0 = cy * ChunkSize;
            bool any = false;
            for (int x = 0; x < ChunkSize; x++)
            {
                // Depth below the surface, counted down each column (for darker soil deep down).
                int depth = 0;
                for (int k = 1; k <= DeepShade && _mask.Solid(x0 + x, y0 + ChunkSize - 1 + k); k++) depth = k;
                for (int y = ChunkSize - 1; y >= 0; y--)
                {
                    bool solid = _mask.Solid(x0 + x, y0 + y);
                    var c = ColorAt(_mask, x0 + x, y0 + y, solid ? depth : 0);
                    depth = solid ? Mathf.Min(DeepShade, depth + 1) : 0;
                    _buf[y * ChunkSize + x] = c;
                    if (c.a != 0) any = true;
                }
            }

            if (!any)
            {
                if (_sr[idx] != null) _sr[idx].enabled = false;
                return;
            }
            if (_tex[idx] == null)
            {
                var t = new Texture2D(ChunkSize, ChunkSize, TextureFormat.RGBA32, false);
                t.filterMode = FilterMode.Bilinear;
                t.wrapMode = TextureWrapMode.Clamp;
                _tex[idx] = t;
                var go = new GameObject($"Chunk_{cx}_{cy}");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(x0, y0, 0);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Sprite.Create(t, new Rect(0, 0, ChunkSize, ChunkSize), Vector2.zero, 1f, 0, SpriteMeshType.FullRect);
                sr.sortingOrder = 0;
                _sr[idx] = sr;
            }
            _sr[idx].enabled = true;
            _tex[idx].SetPixels32(_buf);
            _tex[idx].Apply(false, false);
        }

        const int DeepShade = 90;
        static readonly Color32 GrassLight = new Color32(150, 214, 84, 255);

        /// <summary>Colour of one pixel. Shared with falling ground islands.</summary>
        public static Color32 ColorAt(TerrainMask m, int x, int y) => ColorAt(m, x, y, -1);

        /// <summary>depth = solid pixels above this one (capped), or -1 to measure it here.</summary>
        public static Color32 ColorAt(TerrainMask m, int x, int y, int depthAbove)
        {
            byte v = m.Get(x, y);
            byte t = Mat.Type(v);
            if (t == Mat.Air) return GrassBlade(m, x, y);

            // Distance to air (0..3) for the dark outline.
            if (NearAir(m, x, y, 2)) return t == Mat.Glass ? new Color32(70, 110, 130, 255) : Outline;

            int depth = depthAbove;
            if (depth < 0) { depth = 0; while (depth < 20 && m.Solid(x, y + depth + 1)) depth++; }
            Color32 c = Base(t, x, y);
            bool burnt = (v & Mat.Burnt) != 0;
            // Grass on top of dirt: a light rim, darker below, a ragged lower edge and a shadow line.
            if (t == Mat.Dirt)
            {
                float edge = 9f + Noise(x / 3, 77) * 5f;
                Color32 g = c;
                if (depth < 4) g = GrassLight;
                else if (depth < edge) g = Lerp(Grass, GrassDark, (depth - 4) / (edge - 4));
                else if (depth < edge + 3) g = Shade(c, -0.3f);
                // Crater edges keep a singed grass rim instead of turning black.
                if (burnt && depth < edge) { c = Lerp(g, new Color32(92, 74, 38, 255), 0.5f); burnt = false; }
                else c = g;
                if (depth >= 12) c = Soil(c, x, y, depth);
            }
            // Soil and stone get darker deep down, like a cut through the hill.
            if (depth > 12) c = Shade(c, -0.28f * Mathf.Min(1f, (depth - 12) / (float)(DeepShade - 12)));
            if (burnt) c = Lerp(c, new Color32(40, 30, 26, 255), 0.65f);
            return c;
        }

        static float Hash(int a, int b, int seed)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263 + seed * 2246822519);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }

        static readonly Color32 RootC = new Color32(92, 60, 36, 255), BoneC = new Color32(238, 230, 205, 255);

        /// <summary>Layers of soil with roots near the top and the odd old bone deep down.</summary>
        static Color32 Soil(Color32 c, int x, int y, int depth)
        {
            float band = (y + 7f * Mathf.Sin(x * 0.021f) + 4f * Mathf.Sin(x * 0.067f + 1f)) / 34f;
            int bi = Mathf.FloorToInt(band); float fr = band - bi;
            c = Shade(c, (Hash(bi, 3, 5) - 0.5f) * 0.16f);
            if (fr < 0.05f) c = Shade(c, -0.14f);
            if (depth < 48)
            {
                // Roots: short wavy strands hanging down from the grass.
                int cx = Mathf.FloorToInt(x / 36f), cy = Mathf.FloorToInt(y / 28f);
                float h = Hash(cx, cy, 11);
                if (h < 0.35f)
                {
                    float ox = cx * 36 + 18, oy = cy * 28 + 14;
                    float a = -Mathf.PI / 2 + (Hash(cx, cy, 12) - 0.5f) * 1.6f;
                    float dx = Mathf.Cos(a), dy = Mathf.Sin(a);
                    float px = x - ox, py = y - oy;
                    float along = px * dx + py * dy, across = -px * dy + py * dx;
                    if (Mathf.Abs(along) < 13f && Mathf.Abs(across - Mathf.Sin(along * 0.45f + h * 20f) * 2f) < 0.9f) return RootC;
                }
            }
            else if (depth >= 70)
            {
                // A bone: a bar with knobbly ends, outlined.
                int cx = Mathf.FloorToInt(x / 90f), cy = Mathf.FloorToInt(y / 64f);
                if (Hash(cx, cy, 21) < 0.16f)
                {
                    float ox = cx * 90 + 25 + Hash(cx, cy, 22) * 40, oy = cy * 64 + 16 + Hash(cx, cy, 23) * 32;
                    float a = Hash(cx, cy, 24) * Mathf.PI;
                    float dx = Mathf.Cos(a), dy = Mathf.Sin(a);
                    float px = x - ox, py = y - oy;
                    float along = px * dx + py * dy, across = -px * dy + py * dx;
                    float d = Mathf.Abs(across) - 2.2f;
                    if (Mathf.Abs(along) > 8f) d = 99;
                    for (int e = -1; e <= 1; e += 2)
                        for (int k = -1; k <= 1; k += 2)
                        {
                            float qx = along - e * 8.5f, qy = across - k * 2.2f;
                            d = Mathf.Min(d, Mathf.Sqrt(qx * qx + qy * qy) - 3f);
                        }
                    if (d < 0) return BoneC;
                    if (d < 1.2f) return Shade(c, -0.45f);
                }
            }
            return c;
        }

        /// <summary>Tufts of grass sticking up from grassy ground (drawn in the air above it).</summary>
        static Color32 GrassBlade(TerrainMask m, int x, int y)
        {
            float n = Noise(x, 4242);
            if (n < 0.45f) return default;
            int h = 2 + (int)(Noise(x, 99) * 6f);
            for (int k = 1; k <= h; k++)
            {
                if (!m.InBounds(x, y - k)) return default;
                byte v = m.Get(x, y - k);
                if (Mat.Type(v) == Mat.Air) continue;
                if (Mat.Type(v) != Mat.Dirt) return default;
                if ((v & Mat.Burnt) != 0) return k > h - 3 ? default : new Color32(110, 96, 46, 255);
                return k > h - 2 ? GrassLight : GrassDark;
            }
            return default;
        }

        /// <summary>Cracks: edges of a random cell pattern per block; more of them as damage grows.</summary>
        public static bool Crack(int owner, int x, int y, float damage)
        {
            const int cell = 16;
            int gx = Mathf.FloorToInt(x / (float)cell), gy = Mathf.FloorToInt(y / (float)cell);
            float d1 = float.MaxValue, d2 = float.MaxValue; int c1 = 0;
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    int cx = gx + ox, cy = gy + oy;
                    float px = (cx + Noise(cx * 7 + owner, cy * 3)) * cell, py = (cy + Noise(cx * 5, cy * 11 + owner)) * cell;
                    float d = (px - x) * (px - x) + (py - y) * (py - y);
                    if (d < d1) { d2 = d1; d1 = d; c1 = cx * 31 + cy * 17; }
                    else if (d < d2) d2 = d;
                }
            if (Mathf.Sqrt(d2) - Mathf.Sqrt(d1) > 1.3f) return false;
            return Noise(c1 + owner * 13, owner) < (damage - 0.15f) * 1.3f;
        }

        static bool NearAir(TerrainMask m, int x, int y, int r)
        {
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > r * r + 1) continue;
                    int nx = x + dx, ny = y + dy;
                    if (!m.InBounds(nx, ny)) continue;
                    if (!m.Solid(nx, ny)) return true;
                }
            return false;
        }

        public static Color32 Base(byte t, int x, int y)
        {
            float n = Noise(x, y);
            switch (t)
            {
                case Mat.Dirt:
                {
                    // Warm brown with soft blotches.
                    float b = Mathf.PerlinNoise(x * 0.03f, y * 0.03f) * 0.25f + n * 0.08f;
                    return Shade(new Color32(150, 98, 56, 255), b - 0.12f);
                }
                case Mat.Brick:
                {
                    int bh = 12, bw = 28;
                    int row = y / bh;
                    int off = (row % 2) * (bw / 2);
                    bool mortar = (y % bh) < 2 || ((x + off) % bw) < 2;
                    if (mortar) return new Color32(214, 196, 170, 255);
                    float k = Noise(((x + off) / bw) * 7, row * 13) * 0.2f;
                    return Shade(new Color32(196, 84, 62, 255), k - 0.1f + n * 0.05f);
                }
                case Mat.Stone:
                {
                    int bh = 22, bw = 40;
                    int row = y / bh; int off = (row % 2) * 17;
                    bool joint = (y % bh) < 2 || ((x + off) % bw) < 2;
                    if (joint) return new Color32(92, 96, 110, 255);
                    float k = Noise(((x + off) / bw) * 5, row * 11) * 0.18f;
                    return Shade(new Color32(150, 156, 170, 255), k - 0.08f + n * 0.05f);
                }
                case Mat.Straw:
                {
                    // Bundles of yellow straw with darker strands.
                    int strand = (x * 3 + (int)(Noise(x / 3, 0) * 6) + y / 9) % 7;
                    float k = strand == 0 ? -0.3f : strand == 3 ? 0.1f : 0f;
                    return Shade(new Color32(232, 194, 92, 255), k + n * 0.08f - 0.04f);
                }
                case Mat.Wood:
                {
                    int ph = 9; int row = y / ph; int off = (int)(Noise(row, 5) * 60);
                    bool seam = (y % ph) == 0 || ((x + off) % 64) == 0;
                    if (seam) return new Color32(92, 58, 30, 255);
                    float grain = Mathf.Sin((x + off) * 0.21f + Noise(row, 9) * 6f) * 0.05f;
                    return Shade(new Color32(170, 112, 60, 255), grain + n * 0.06f - 0.03f);
                }
                case Mat.Glass:
                {
                    bool shine = ((x + y) % 23) < 3 || ((x + y + 9) % 37) < 2;
                    return shine ? new Color32(235, 250, 255, 220) : new Color32(150, 210, 235, 150);
                }
                case Mat.Concrete:
                {
                    bool form = (y % 32) == 0;
                    float k = (n - 0.5f) * 0.12f + (Noise(x / 3, y / 3) < 0.04f ? -0.25f : 0f);
                    return Shade(new Color32(176, 174, 166, 255), k + (form ? -0.12f : 0f));
                }
                case Mat.RConcrete:
                {
                    bool rebar = (x % 14) < 2 && (y % 14) < 2;
                    float k = (n - 0.5f) * 0.1f + (rebar ? -0.35f : 0f);
                    return Shade(new Color32(132, 140, 146, 255), k);
                }
                case Mat.Steel:
                {
                    bool rivet = (x % 18) is 4 or 5 && (y % 11) is 5 or 6;
                    float sheen = Mathf.Sin(y * 0.28f) * 0.08f;
                    if (rivet) return new Color32(210, 220, 232, 255);
                    return Shade(new Color32(112, 128, 150, 255), sheen + (n - 0.5f) * 0.04f);
                }
                case Mat.Stairs:
                {
                    // Planks along the stairs with dark seams.
                    bool seam = (y % 7) == 0 || ((x + (y / 7) * 13) % 31) == 0;
                    if (seam) return new Color32(96, 62, 34, 255);
                    return Shade(new Color32(176, 122, 70, 255), n * 0.1f - 0.05f);
                }
            }
            return new Color32(255, 0, 255, 255);
        }

        /// <summary>Typical colour of a material for particles.</summary>
        public static Color MatColor(byte t) => t switch
        {
            Mat.Straw => new Color(0.9f, 0.76f, 0.36f), Mat.Wood => new Color(0.66f, 0.44f, 0.24f), Mat.Stairs => new Color(0.66f, 0.44f, 0.24f),
            Mat.Glass => new Color(0.75f, 0.92f, 1f), Mat.Brick => new Color(0.75f, 0.33f, 0.24f), Mat.Concrete => new Color(0.68f, 0.68f, 0.65f),
            Mat.RConcrete => new Color(0.52f, 0.55f, 0.57f), Mat.Steel => new Color(0.45f, 0.5f, 0.6f), Mat.Stone => new Color(0.6f, 0.62f, 0.67f),
            _ => new Color(0.55f, 0.38f, 0.22f),
        };

        static float Noise(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        public static Color32 Shade(Color32 c, float k)
        {
            float f = 1f + k;
            return new Color32((byte)Mathf.Clamp(c.r * f, 0, 255), (byte)Mathf.Clamp(c.g * f, 0, 255), (byte)Mathf.Clamp(c.b * f, 0, 255), c.a);
        }

        static Color32 Lerp(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);
    }
}
