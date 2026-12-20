using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>Procedurally drawn cartoon sprites, so the prototype needs no art files.</summary>
    public static class Art
    {
        static Sprite _circle, _soft, _star, _square, _tomb, _rocket, _grenade, _white;
        static readonly Sprite[,] _moles = new Sprite[2, 3];

        public static readonly Color[] TeamColors = { new Color(0.93f, 0.27f, 0.22f), new Color(0.2f, 0.5f, 0.95f) };
        public static readonly string[] TeamNames = { "Красные", "Синие" };

        public static Sprite White => _white ??= Make(4, 4, (x, y) => Color.white, 4f);
        public static Sprite Circle => _circle ??= Make(64, 64, (x, y) => Disc(x, y, 32, 32, 30) ? Color.white : Color.clear, 64f);
        public static Sprite Soft => _soft ??= Make(64, 64, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 32f;
            return new Color(1, 1, 1, Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d));
        }, 64);
        static Sprite _tri;
        /// <summary>Triangle pointing right, 1 unit wide.</summary>
        public static Sprite Triangle => _tri ??= Make(64, 64, (x, y) =>
        {
            float fx = x / 63f, fy = Mathf.Abs(y - 31.5f) / 31.5f;
            return fy <= 1f - fx ? Color.white : Color.clear;
        }, 64f);
        static Sprite _round;
        /// <summary>Rounded rectangle for buttons (9-sliced).</summary>
        public static Sprite RoundRect
        {
            get
            {
                if (_round != null) return _round;
                int n = 64; float rad = 20f;
                var buf = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Max(rad - x, x - (n - 1 - rad)));
                        float dy = Mathf.Max(0, Mathf.Max(rad - y, y - (n - 1 - rad)));
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        buf[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(rad - d + 0.5f));
                    }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                t.SetPixels(buf); t.Apply(false, true);
                _round = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
                return _round;
            }
        }

        public static Sprite Square => _square ??= Make(8, 8, (x, y) => Color.white, 8);
        public static Sprite Star => _star ??= Make(64, 64, (x, y) =>
        {
            Vector2 p = new Vector2(x - 31.5f, y - 31.5f);
            float a = Mathf.Atan2(p.y, p.x);
            float r = 18f + 13f * Mathf.Cos(a * 6f);
            return p.magnitude < r ? Color.white : Color.clear;
        }, 64);

        /// <summary>Mole sprite. pose 0 = idle, 1 = walk bob, 2 = flying/scared.</summary>
        public static Sprite Mole(int team, int pose)
        {
            if (_moles[team, pose] != null) return _moles[team, pose];
            Color fur = new Color(0.47f, 0.33f, 0.24f), belly = new Color(0.78f, 0.62f, 0.47f);
            Color helmet = TeamColors[team], dark = new Color(0.15f, 0.09f, 0.07f);
            Color pink = new Color(1f, 0.55f, 0.65f), glass = new Color(0.65f, 0.9f, 1f);
            int w = 48, h = 52;
            float bob = pose == 1 ? 2 : 0;
            var fill = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color c = Color.clear;
                    // feet
                    if (Ellipse(x, y, 16, 4, 6, 4) || Ellipse(x, y, 32, 4, 6, 4)) c = Dk(fur, 0.8f);
                    // body
                    if (Ellipse(x, y, 24, 17 + bob * 0.5f, 15, 14)) c = fur;
                    if (Ellipse(x, y, 25, 15 + bob * 0.5f, 9, 9)) c = belly;
                    // head
                    if (Ellipse(x, y, 26, 33 + bob, 14, 12)) c = fur;
                    // snout + nose (facing right)
                    if (Ellipse(x, y, 37, 30 + bob, 7, 5)) c = belly;
                    if (Ellipse(x, y, 43, 31 + bob, 3.5f, 3)) c = pink;
                    // eyes / goggles
                    if (pose == 2)
                    {
                        if (Ellipse(x, y, 30, 37 + bob, 5, 5)) c = Color.white;
                        if (Ellipse(x, y, 31, 37 + bob, 1.5f, 1.5f)) c = dark;
                    }
                    else
                    {
                        if (Ellipse(x, y, 31, 37 + bob, 4.5f, 4.5f)) c = glass;
                        if (Ellipse(x, y, 32, 37 + bob, 2f, 2.5f)) c = dark;
                        if (Ellipse(x, y, 33, 38.5f + bob, 0.8f, 0.8f)) c = Color.white;
                    }
                    // helmet
                    if (y >= 38 + bob && Ellipse(x, y, 25, 38 + bob, 15, 12)) c = helmet;
                    if (y >= 37 + bob && y < 40 + bob && x > 9 && x < 42) c = Dk(helmet, 0.75f);
                    // little lamp on the helmet
                    if (Ellipse(x, y, 25, 49 + bob, 3, 2.2f)) c = new Color(1f, 0.9f, 0.4f);
                    // mouth
                    if (pose == 2 && Ellipse(x, y, 37, 25 + bob, 2.5f, 3)) c = dark;
                    fill[y * w + x] = c;
                }
            var s = MakeFromBuffer(Outlined(fill, w, h, dark), w, h, 2f, new Vector2(0.5f, 0f));
            _moles[team, pose] = s;
            return s;
        }

        public static Sprite Tomb => _tomb ??= MakeOutlined(32, 40, (x, y) =>
        {
            Color stone = new Color(0.62f, 0.64f, 0.7f);
            if (y < 4) return new Color(0.45f, 0.3f, 0.2f);
            if (x >= 6 && x < 26 && y < 26) return stone;
            if (Disc(x, y, 16, 26, 10)) return stone;
            return Color.clear;
        }, 2f, new Vector2(0.5f, 0f));

        public static Sprite Rocket => _rocket ??= MakeOutlined(32, 14, (x, y) =>
        {
            if (x > 24 && Mathf.Abs(y - 7) < (32 - x) * 0.9f) return new Color(0.95f, 0.85f, 0.3f);
            if (x >= 4 && x <= 25 && y >= 3 && y <= 10) return new Color(0.85f, 0.25f, 0.2f);
            if (x < 6 && (y < 4 || y > 9)) return new Color(0.4f, 0.4f, 0.45f);
            return Color.clear;
        }, 2f, new Vector2(0.5f, 0.5f));

        public static Sprite Dynamite => _dynamite ??= MakeOutlined(14, 26, (x, y) =>
        {
            // red stick with a fuse
            if (x >= 2 && x <= 11 && y >= 2 && y <= 19) return x < 5 ? new Color(0.65f, 0.12f, 0.1f) : new Color(0.88f, 0.2f, 0.16f);
            if (y >= 2 && y <= 19 && (y == 6 || y == 15) && x >= 2 && x <= 11) return new Color(0.95f, 0.85f, 0.5f);
            if (x >= 6 && x <= 7 && y > 19 && y <= 24) return new Color(0.3f, 0.25f, 0.2f);
            return Color.clear;
        }, 2f, new Vector2(0.5f, 0.15f));
        static Sprite _dynamite;

        public static Sprite MegaBomb => _megaBomb ??= MakeOutlined(28, 30, (x, y) =>
        {
            if (Ellipse(x, y, 14, 13, 12f, 12f)) return Ellipse(x, y, 10, 17, 3f, 3f) ? new Color(0.55f, 0.55f, 0.6f) : new Color(0.13f, 0.13f, 0.16f);
            if (x >= 12 && x <= 16 && y >= 24 && y <= 27) return new Color(0.75f, 0.7f, 0.3f);
            return Color.clear;
        }, 1f, new Vector2(0.5f, 0.45f));
        static Sprite _megaBomb;

        public static Sprite Grenade => _grenade ??= MakeOutlined(20, 24, (x, y) =>
        {
            // pine-cone grenade
            if (Ellipse(x, y, 10, 10, 7.5f, 9.5f)) return ((x + y) % 6 < 3) ? new Color(0.55f, 0.35f, 0.18f) : new Color(0.42f, 0.26f, 0.13f);
            if (x >= 8 && x <= 12 && y >= 19 && y <= 22) return new Color(0.3f, 0.55f, 0.25f);
            return Color.clear;
        }, 2f, new Vector2(0.5f, 0.5f));

        // ---------- helpers ----------

        static Color Dk(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static bool Disc(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
        static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry; return dx * dx + dy * dy <= 1f;
        }

        delegate Color Painter(int x, int y);

        static Sprite Make(int w, int h, Painter p, float ppu)
        {
            var buf = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) buf[y * w + x] = p(x, y);
            return MakeFromBuffer(buf, w, h, w, new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeOutlined(int w, int h, Painter p, float ppu, Vector2 pivot)
        {
            var buf = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) buf[y * w + x] = p(x, y);
            return MakeFromBuffer(Outlined(buf, w, h, new Color(0.15f, 0.09f, 0.07f)), w, h, ppu, pivot);
        }

        /// <summary>Adds a 2-pixel dark outline around opaque pixels (cartoon look).</summary>
        static Color[] Outlined(Color[] src, int w, int h, Color outline)
        {
            var dst = (Color[])src.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (src[y * w + x].a > 0.5f) continue;
                    bool near = false;
                    for (int dy = -2; dy <= 2 && !near; dy++)
                        for (int dx = -2; dx <= 2 && !near; dx++)
                        {
                            if (dx * dx + dy * dy > 5) continue;
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            if (src[ny * w + nx].a > 0.5f) near = true;
                        }
                    if (near) dst[y * w + x] = outline;
                }
            // Inner edge between colours also gets a thin line for the cartoon style.
            return dst;
        }

        /// <summary>Creates a sprite; Make() passes ppu = width so the sprite is 1 world unit wide.</summary>
        static Sprite MakeFromBuffer(Color[] buf, int w, int h, float ppu, Vector2 pivot)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(buf); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
        }
    }
}
