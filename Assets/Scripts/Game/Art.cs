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

        static Sprite _button;
        /// <summary>Cartoon button: dark rim, glossy top, darker bottom. White-based so Image.color tints it.</summary>
        public static Sprite Button
        {
            get
            {
                if (_button != null) return _button;
                int n = 96; float rad = 28f;
                var buf = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Max(rad - x, x - (n - 1 - rad)));
                        float dy = Mathf.Max(0, Mathf.Max(rad - y, y - (n - 1 - rad)));
                        float d = rad - Mathf.Sqrt(dx * dx + dy * dy);          // distance inside the outline
                        float edge = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y));
                        float inside = Mathf.Min(d, edge + 0.5f);
                        if (dx <= 0 && dy <= 0) inside = edge + 0.5f;
                        float a = Mathf.Clamp01(inside + 0.5f);
                        float v = y / (float)(n - 1);
                        float shade = Mathf.Lerp(0.78f, 1f, v);                  // darker bottom
                        if (v > 0.58f && inside > 7f) shade = Mathf.Lerp(shade, 1.18f, 0.5f); // gloss band
                        if (inside < 5f) shade = 0.32f;                          // rim
                        else if (inside < 7f) shade = Mathf.Lerp(0.32f, shade, (inside - 5f) / 2f);
                        if (v < 0.2f && inside >= 7f) shade *= 0.88f;
                        buf[y * n + x] = new Color(Mathf.Min(1, shade), Mathf.Min(1, shade), Mathf.Min(1, shade), a);
                    }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                t.SetPixels(buf); t.Apply(false, true);
                _button = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(34, 34, 34, 34));
                return _button;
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

        /// <summary>
        /// Mole sprite, drawn at 4x resolution with smooth edges, round shading and a soft outline.
        /// pose 0 = idle, 1 = walk step, 2 = flying/scared. Faces right; 24x26 world units.
        /// </summary>
        public static Sprite Mole(int team, int pose)
        {
            if (_moles[team, pose] != null) return _moles[team, pose];
            Color fur = new Color(0.52f, 0.36f, 0.26f), furDark = new Color(0.36f, 0.24f, 0.17f), belly = new Color(0.86f, 0.7f, 0.54f);
            Color helmet = TeamColors[team], ink = new Color(0.14f, 0.08f, 0.06f);
            Color pink = new Color(1f, 0.56f, 0.64f), claw = new Color(0.96f, 0.9f, 0.8f);
            var p = new Paint(48, 52, 4);
            float bob = pose == 1 ? 1.5f : 0f;
            float stepA = pose == 1 ? 2.5f : 0f;

            // Silhouette outline first: every outer shape, a bit larger, in ink.
            const float o = 1.4f;
            p.Ellipse(9, 13 + bob, 4 + o, 3 + o, ink, 0);                       // tail
            p.Ellipse(16 - stepA, 4, 7 + o, 4 + o, ink, 0); p.Ellipse(32 + stepA, 4, 7 + o, 4 + o, ink, 0); // feet
            p.Ellipse(24, 17 + bob * 0.5f, 15 + o, 14 + o, ink, 0);              // body
            p.Ellipse(26, 33 + bob, 14 + o, 12 + o, ink, 0);                     // head
            p.Ellipse(38, 29.5f + bob, 8 + o, 5.8f + o, ink, 0);                 // snout
            p.Ellipse(44, 31 + bob, 4 + o, 3.4f + o, ink, 0);                    // nose
            p.Ellipse(25, 40 + bob, 16 + o, 11 + o, ink, 0, top: 38 + bob - o);  // helmet dome
            p.Ellipse(25, 50.5f + bob, 3.4f + o, 2.6f + o, ink, 0);              // lamp
            p.Ellipse(35, 17 + bob * 0.5f, 5 + o, 4 + o, ink, 0);                // arm

            // Fill, back to front, with round shading (light from the upper left).
            p.Ellipse(9, 13 + bob, 4, 3, furDark, 0.35f);
            p.Ellipse(16 - stepA, 4, 7, 4, furDark, 0.4f);
            p.Ellipse(24, 17 + bob * 0.5f, 15, 14, fur, 0.45f);
            p.Ellipse(26, 14 + bob * 0.5f, 9.5f, 9.5f, belly, 0.25f);
            p.Ellipse(32 + stepA, 4, 7, 4, furDark, 0.4f);
            for (int i = 0; i < 3; i++) p.Ellipse(37 + stepA + i * 1.8f, 2.6f, 1.1f, 1.6f, claw, 0.2f);
            p.Ellipse(26, 33 + bob, 14, 12, fur, 0.45f);
            p.Ellipse(33.5f, 28 + bob, 3.2f, 2f, new Color(pink.r, pink.g, pink.b, 0.55f), 0);  // cheek
            p.Ellipse(38, 29.5f + bob, 8, 5.8f, belly, 0.3f);
            p.Ellipse(44, 31 + bob, 4, 3.4f, pink, 0.45f);
            p.Ellipse(43.2f, 32.2f + bob, 1.3f, 0.9f, new Color(1, 1, 1, 0.85f), 0);           // shiny nose
            // whiskers
            p.Line(41, 28 + bob, 47, 26.5f + bob, 0.35f, ink); p.Line(41, 27 + bob, 47, 24 + bob, 0.35f, ink);
            if (pose == 2)
            {
                p.Ellipse(31, 36.5f + bob, 5, 5.5f, Color.white, 0.1f);
                p.Ellipse(32, 36.5f + bob, 1.6f, 1.8f, ink, 0);
                p.Ellipse(38, 24.5f + bob, 2.6f, 3f, ink, 0);                    // "oh!" mouth
                p.Ellipse(38, 23.6f + bob, 1.5f, 1.3f, pink, 0);
            }
            else
            {
                p.Ellipse(31, 36 + bob, 4.2f, 4.8f, Color.white, 0.1f);
                p.Ellipse(32.2f, 35.6f + bob, 2.4f, 3f, ink, 0);
                p.Ellipse(33f, 36.8f + bob, 0.9f, 0.9f, Color.white, 0);
                p.Arc(37.5f, 26.5f + bob, 2.6f, 200f, 320f, 0.45f, ink);         // smile
            }
            // Miner's helmet in team colour with a shine and a lamp.
            p.Ellipse(25, 40 + bob, 16, 11, helmet, 0.5f, top: 38 + bob);
            p.Ellipse(19, 45 + bob, 4.5f, 2f, new Color(1, 1, 1, 0.45f), 0);
            p.Rect(9, 37 + bob, 41.5f, 39.6f + bob, Dk(helmet, 0.7f));
            p.Ellipse(25, 50.5f + bob, 3.4f, 2.6f, new Color(1f, 0.92f, 0.45f), 0.3f);
            p.Ellipse(24.2f, 51.3f + bob, 1.2f, 0.9f, Color.white, 0);
            // Arm with claws in front.
            p.Ellipse(35, 17 + bob * 0.5f, 5, 4, fur, 0.4f);
            for (int i = 0; i < 3; i++) p.Ellipse(39.5f, 15.5f + bob * 0.5f + i * 1.6f, 1.6f, 0.9f, claw, 0.2f);

            var sp = p.ToSprite(new Vector2(0.5f, 0f));
            _moles[team, pose] = sp;
            return sp;
        }

        static readonly Sprite[] _clouds = new Sprite[3];
        /// <summary>A puffy cartoon cloud, 1 world unit = 1 sprite unit (about 96x44).</summary>
        public static Sprite Cloud(int variant)
        {
            variant = Mathf.Abs(variant) % _clouds.Length;
            if (_clouds[variant] != null) return _clouds[variant];
            var rnd = new System.Random(17 + variant * 31);
            var p = new Paint(100, 48, 2) { UnitWorld = 1f };
            var puffs = new System.Collections.Generic.List<Vector3>();
            int n = 5 + variant;
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                float r = 11f + (float)rnd.NextDouble() * 8f + 7f * Mathf.Sin(t * Mathf.PI);
                puffs.Add(new Vector3(12f + t * 76f, 14f + r * 0.55f + (float)rnd.NextDouble() * 4f, r));
            }
            Color under = new Color(0.78f, 0.84f, 0.93f), top = Color.white;
            foreach (var q in puffs) p.Ellipse(q.x, q.y - 2f, q.z, q.z * 0.9f, under, 0);
            foreach (var q in puffs) p.Ellipse(q.x - 1.5f, q.y + 1.5f, q.z * 0.92f, q.z * 0.84f, top, 0.25f, top: 12f);
            p.Ellipse(50, 12, 40, 5, under, 0);
            return _clouds[variant] = p.ToSprite(new Vector2(0.5f, 0.3f));
        }

        static Sprite _sun, _ring;
        /// <summary>Sun disc with a soft rim, 1 unit across.</summary>
        public static Sprite Sun => _sun ??= Make(128, 128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f));
            float disc = Mathf.Clamp01(52f - d);
            Color c = Color.Lerp(new Color(1f, 0.97f, 0.82f), new Color(1f, 0.86f, 0.45f), d / 52f);
            float glow = Mathf.Clamp01(1f - d / 64f); glow *= glow;
            return new Color(c.r, c.g, c.b, Mathf.Max(disc, glow * 0.6f));
        }, 128);

        /// <summary>Thin soft ring for shock waves, 1 unit across.</summary>
        public static Sprite Ring => _ring ??= Make(128, 128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)) / 64f;
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.12f);
            return new Color(1, 1, 1, a * a);
        }, 128);

        /// <summary>Little anti-aliased vector painter for procedural sprites (coordinates in sprite units).</summary>
        sealed class Paint
        {
            readonly Color[] _buf; readonly int _w, _h; readonly float _s; readonly float _units;
            /// <summary>World size of one sprite unit (moles: half a map pixel).</summary>
            public float UnitWorld = 0.5f;
            public Paint(int unitsW, int unitsH, int scale)
            {
                _s = scale; _w = unitsW * scale; _h = unitsH * scale; _units = unitsW;
                _buf = new Color[_w * _h];
            }

            void Blend(int i, Color c, float cov)
            {
                float a = c.a * cov;
                if (a <= 0) return;
                var d = _buf[i];
                float oa = a + d.a * (1 - a);
                if (oa <= 0) return;
                _buf[i] = new Color((c.r * a + d.r * d.a * (1 - a)) / oa, (c.g * a + d.g * d.a * (1 - a)) / oa, (c.b * a + d.b * d.a * (1 - a)) / oa, oa);
            }

            /// <summary>Filled ellipse; shade gives it a round, lit-from-the-upper-left look. Pixels below top are skipped.</summary>
            public void Ellipse(float cx, float cy, float rx, float ry, Color c, float shade, float top = float.MinValue)
            {
                int x0 = Mathf.Max(0, (int)((cx - rx - 1) * _s)), x1 = Mathf.Min(_w - 1, (int)((cx + rx + 1) * _s));
                int y0 = Mathf.Max(0, (int)((Mathf.Max(cy - ry, top) - 1) * _s)), y1 = Mathf.Min(_h - 1, (int)((cy + ry + 1) * _s));
                float rmin = Mathf.Min(rx, ry) * _s;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float ux = (x + 0.5f) / _s, uy = (y + 0.5f) / _s;
                        float nx = (ux - cx) / rx, ny = (uy - cy) / ry;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float cov = Mathf.Clamp01((1f - r) * rmin + 0.5f);
                        if (uy < top) cov *= Mathf.Clamp01((uy - top) * _s + 0.5f);
                        if (cov <= 0) continue;
                        Color col = c;
                        if (shade > 0)
                        {
                            // Sphere-ish normal; light from the upper left, darker rim.
                            float nz = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Min(1, r * r)));
                            float l = (-nx * 0.45f + ny * 0.6f + nz * 0.65f);
                            float k = 1f + shade * (l - 0.55f);
                            k -= shade * 0.35f * Mathf.Pow(Mathf.Clamp01(r), 6f);
                            col = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);
                        }
                        Blend(y * _w + x, col, cov);
                    }
            }

            public void Rect(float ax, float ay, float bx, float by, Color c)
            {
                for (int y = Mathf.Max(0, (int)(ay * _s) - 1); y <= Mathf.Min(_h - 1, (int)(by * _s) + 1); y++)
                    for (int x = Mathf.Max(0, (int)(ax * _s) - 1); x <= Mathf.Min(_w - 1, (int)(bx * _s) + 1); x++)
                    {
                        float ux = (x + 0.5f) / _s, uy = (y + 0.5f) / _s;
                        float d = Mathf.Min(Mathf.Min(ux - ax, bx - ux), Mathf.Min(uy - ay, by - uy)) * _s;
                        // Only inside existing paint (a band across a dome).
                        if (_buf[y * _w + x].a < 0.5f) continue;
                        Blend(y * _w + x, c, Mathf.Clamp01(d + 0.5f));
                    }
            }

            public void Line(float ax, float ay, float bx, float by, float width, Color c)
            {
                float minx = Mathf.Min(ax, bx) - width - 1, maxx = Mathf.Max(ax, bx) + width + 1;
                float miny = Mathf.Min(ay, by) - width - 1, maxy = Mathf.Max(ay, by) + width + 1;
                Vector2 a = new Vector2(ax, ay), ab = new Vector2(bx - ax, by - ay);
                for (int y = Mathf.Max(0, (int)(miny * _s)); y <= Mathf.Min(_h - 1, (int)(maxy * _s)); y++)
                    for (int x = Mathf.Max(0, (int)(minx * _s)); x <= Mathf.Min(_w - 1, (int)(maxx * _s)); x++)
                    {
                        var q = new Vector2((x + 0.5f) / _s, (y + 0.5f) / _s);
                        float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                        float d = (q - (a + ab * t)).magnitude;
                        Blend(y * _w + x, c, Mathf.Clamp01((width - d) * _s + 0.5f));
                    }
            }

            public void Arc(float cx, float cy, float r, float a0, float a1, float width, Color c)
            {
                int n = 12; float prevx = 0, prevy = 0;
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
                    float x = cx + Mathf.Cos(a) * r, y = cy + Mathf.Sin(a) * r;
                    if (i > 0) Line(prevx, prevy, x, y, width, c);
                    prevx = x; prevy = y;
                }
            }

            public Sprite ToSprite(Vector2 pivot)
            {
                var t = new Texture2D(_w, _h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                t.SetPixels(_buf); t.Apply(true, true);
                return Sprite.Create(t, new Rect(0, 0, _w, _h), pivot, _w / (_units * UnitWorld), 0, SpriteMeshType.FullRect);
            }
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

        static Sprite _softStrip;
        /// <summary>1 x 1 unit, soft across its height and hard along its length: stretched into beams.</summary>
        public static Sprite SoftStrip => _softStrip ??= Make(32, 32, (x, y) =>
        {
            float d = Mathf.Abs(y - 15.5f) / 16f;
            return new Color(1, 1, 1, Mathf.Clamp01(1f - d * d) * Mathf.Clamp01((1f - d) * 2f));
        }, 32f);

        public static Sprite Blaster => _blaster ??= MakeOutlined(30, 14, (x, y) =>
        {
            // chunky sci-fi pistol, pointing right; pivot at the grip
            if (x >= 6 && x <= 24 && y >= 6 && y <= 11) return y >= 10 ? new Color(0.75f, 0.8f, 0.9f) : new Color(0.45f, 0.5f, 0.62f);
            if (x > 24 && x <= 28 && y >= 7 && y <= 10) return new Color(0.3f, 1f, 0.85f);
            if (x >= 12 && x <= 20 && y >= 7 && y <= 9 && (x % 3 == 0)) return new Color(0.3f, 1f, 0.85f);
            if (x >= 6 && x <= 11 && y >= 0 && y < 6 && x - 6 >= (5 - y) * 0.4f) return new Color(0.3f, 0.3f, 0.36f);
            return Color.clear;
        }, 1.05f, new Vector2(0.3f, 0.3f));
        static Sprite _blaster;

        public static Sprite Bottle => _bottle ??= MakeOutlined(12, 26, (x, y) =>
        {
            if (Ellipse(x, y, 6, 8, 5f, 7.5f)) return x < 4 ? new Color(0.35f, 0.6f, 0.3f) : new Color(0.45f, 0.75f, 0.38f);
            if (x >= 4 && x <= 7 && y >= 14 && y <= 20) return new Color(0.45f, 0.75f, 0.38f);
            if (x >= 3 && x <= 8 && y > 20 && y <= 24) return new Color(0.95f, 0.92f, 0.8f); // rag
            return Color.clear;
        }, 1.6f, new Vector2(0.5f, 0.4f));
        static Sprite _bottle;

        public static Sprite Drill => _drill ??= MakeOutlined(34, 14, (x, y) =>
        {
            if (x > 22 && Mathf.Abs(y - 7) < (33 - x) * 0.62f) return ((x + y) % 4 < 2) ? new Color(0.85f, 0.85f, 0.9f) : new Color(0.55f, 0.55f, 0.62f);
            if (x >= 4 && x <= 23 && y >= 3 && y <= 10) return y > 7 ? new Color(1f, 0.75f, 0.2f) : new Color(0.85f, 0.55f, 0.12f);
            if (x < 6 && (y < 4 || y > 9)) return new Color(0.3f, 0.3f, 0.35f);
            return Color.clear;
        }, 2f, new Vector2(0.5f, 0.5f));
        static Sprite _drill;

        public static Sprite Cluster => _cluster ??= MakeOutlined(22, 22, (x, y) =>
        {
            if (Ellipse(x, y, 11, 10, 9f, 9f)) return ((x / 4 + y / 4) % 2 == 0) ? new Color(0.25f, 0.3f, 0.25f) : new Color(0.85f, 0.75f, 0.2f);
            if (x >= 9 && x <= 13 && y >= 19) return new Color(0.4f, 0.4f, 0.45f);
            return Color.clear;
        }, 1.3f, new Vector2(0.5f, 0.45f));
        static Sprite _cluster;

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
