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
            for (int y = 0; y < ChunkSize; y++)
                for (int x = 0; x < ChunkSize; x++)
                {
                    var c = ColorAt(_mask, x0 + x, y0 + y);
                    _buf[y * ChunkSize + x] = c;
                    if (c.a != 0) any = true;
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

        /// <summary>Colour of one terrain pixel. Shared with falling islands.</summary>
        public static Color32 ColorAt(TerrainMask m, int x, int y)
        {
            byte v = m.Get(x, y);
            byte t = Mat.Type(v);
            if (t == Mat.Air)
            {
                if ((v & Mat.BackWall) == 0) return default;
                var bw = Base(Mat.Brick, x, y);
                float k = (v & Mat.Burnt) != 0 ? 0.55f : 1f; // scorched by an explosion
                return new Color32((byte)(bw.r * 0.42f * k), (byte)(bw.g * 0.36f * k), (byte)(bw.b * 0.4f * k), 255);
            }

            // Distance to air (0..3) for the dark outline.
            if (NearAir(m, x, y, 2)) return Outline;

            Color32 c = Base(t, x, y);
            // Grass on top of dirt.
            if (t == Mat.Dirt)
            {
                int depth = 0;
                while (depth < 14 && m.Solid(x, y + depth + 1)) depth++;
                if (depth < 10 && (v & Mat.Burnt) == 0)
                    c = depth < 3 ? GrassDark : Grass;
                else if (depth < 14 && (v & Mat.Burnt) == 0)
                    c = Lerp(Grass, c, (depth - 10) / 4f);
            }
            if ((v & Mat.Burnt) != 0) c = Lerp(c, new Color32(40, 30, 26, 255), 0.65f);
            return c;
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

        static Color32 Base(byte t, int x, int y)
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
                case Mat.Wood:
                {
                    // Planks along the stairs with dark seams.
                    bool seam = (y % 7) == 0 || ((x + (y / 7) * 13) % 31) == 0;
                    if (seam) return new Color32(96, 62, 34, 255);
                    return Shade(new Color32(176, 122, 70, 255), n * 0.1f - 0.05f);
                }
            }
            return new Color32(255, 0, 255, 255);
        }

        static float Noise(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        static Color32 Shade(Color32 c, float k)
        {
            float f = 1f + k;
            return new Color32((byte)Mathf.Clamp(c.r * f, 0, 255), (byte)Mathf.Clamp(c.g * f, 0, 255), (byte)Mathf.Clamp(c.b * f, 0, 255), 255);
        }

        static Color32 Lerp(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);
    }
}
