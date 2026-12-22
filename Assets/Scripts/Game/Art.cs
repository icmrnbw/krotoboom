using System.Collections.Generic;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>Procedurally drawn cartoon sprites, so the prototype needs no art files.</summary>
    public static class Art
    {
        static Sprite _circle, _soft, _star, _square, _tomb, _rocket, _grenade, _white;
        static readonly Sprite[,] _moles = new Sprite[2, 9];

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

        static Sprite _rock, _splinter;
        /// <summary>An irregular lump with a lit top edge: rock, brick or concrete debris (tinted).</summary>
        public static Sprite Rock => _rock ??= Make(24, 24, (x, y) =>
        {
            float dx = x - 11.5f, dy = y - 11.5f;
            float a = Mathf.Atan2(dy, dx), r = Mathf.Sqrt(dx * dx + dy * dy);
            float edge = 9f + 2.2f * Mathf.Sin(a * 3f + 1f) + 1.4f * Mathf.Sin(a * 5f + 2f);
            if (r > edge + 0.5f) return Color.clear;
            float k = Mathf.Clamp01(edge + 0.5f - r);
            float lit = r > edge - 2.5f ? (dy > 0 ? 1.15f : 0.55f) : 0.85f + 0.15f * dy / 12f;
            if (r > edge - 1f) lit = 0.35f;
            return new Color(Mathf.Min(1, lit), Mathf.Min(1, lit), Mathf.Min(1, lit), k);
        }, 24);
        /// <summary>A long splinter for wood and straw debris (tinted).</summary>
        public static Sprite Splinter => _splinter ??= Make(32, 32, (x, y) =>
        {
            float u = x / 31f, half = 4f * Mathf.Sin(u * Mathf.PI) + 0.5f;
            float dy = y - 15.5f;
            if (Mathf.Abs(dy) > half) return Color.clear;
            float lit = dy > half - 1.2f ? 1.15f : dy < -half + 1.2f ? 0.45f : 0.85f + ((x * 7) % 5) * 0.03f;
            return new Color(Mathf.Min(1, lit), Mathf.Min(1, lit), Mathf.Min(1, lit), 1);
        }, 32);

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
        /// <summary>Mole poses (sprite frames).</summary>
        public const int PoseIdle = 0, PoseWalk1 = 1, PoseScared = 2, PoseWalk2 = 3, PoseJump = 4, PoseBlink = 5, PoseAim = 6, PoseHurt = 7, PoseHappy = 8, PoseCount = 9;

        public static Sprite Mole(int team, int pose)
        {
            if (_moles[team, pose] != null) return _moles[team, pose];
            Color fur = new Color(0.66f, 0.42f, 0.27f), furDark = new Color(0.46f, 0.28f, 0.18f), belly = new Color(0.98f, 0.82f, 0.62f);
            Color helmet = TeamColors[team], ink = new Color(0.14f, 0.08f, 0.06f);
            Color pink = new Color(1f, 0.56f, 0.64f), claw = new Color(0.96f, 0.9f, 0.8f);
            var p = new Paint(58, 62, 4) { UnitWorld = 0.84f };
            const float X = 4f; // shift right: room for a raised arm / tail
            // Body language per pose.
            float bob = 0, stepL = 0, stepR = 0, liftL = 0, liftR = 0, armY = 0, armX = 0, lean = 0;
            switch (pose)
            {
                case PoseWalk1: bob = 1.5f; stepL = -3f; stepR = 3f; liftR = 2f; armX = 1.5f; break;
                case PoseWalk2: bob = 1.5f; stepL = 3f; stepR = -3f; liftL = 2f; armX = -1.5f; break;
                case PoseJump: bob = 2f; stepL = 1.5f; stepR = -1.5f; liftL = 4f; liftR = 3f; armY = 11f; armX = -2f; break;
                case PoseScared: bob = 2.5f; liftL = 2f; liftR = 2f; armY = 13f; armX = -3f; break;
                case PoseAim: armY = 6f; armX = 3f; lean = 1f; break;
                case PoseHurt: bob = -1.5f; armY = 4f; lean = -1.5f; break;
                case PoseHappy: bob = 2f; armY = 14f; armX = 1f; break;
            }
            float hx = X + lean; // head shift

            // Silhouette outline first: every outer shape, a bit larger, in ink.
            const float o = 2.1f;
            p.Ellipse(X + 9, 13 + bob, 4 + o, 3 + o, ink, 0);                                    // tail
            p.Ellipse(X + 16 + stepL, 4 + liftL, 7 + o, 4 + o, ink, 0); p.Ellipse(X + 32 + stepR, 4 + liftR, 7 + o, 4 + o, ink, 0); // feet
            p.Ellipse(X + 24, 17 + bob * 0.5f, 15 + o, 14 + o, ink, 0);                           // body
            p.Ellipse(hx + 26, 33 + bob, 14 + o, 12 + o, ink, 0);                                 // head
            p.Ellipse(hx + 38, 29.5f + bob, 8 + o, 5.8f + o, ink, 0);                             // snout
            p.Ellipse(hx + 44, 31 + bob, 4 + o, 3.4f + o, ink, 0);                                // nose
            p.Ellipse(hx + 25, 40 + bob, 16 + o, 11 + o, ink, 0, top: 38 + bob - o);              // helmet dome
            p.Ellipse(hx + 25, 50.5f + bob, 3.4f + o, 2.6f + o, ink, 0);                          // lamp
            p.Ellipse(X + 35 + armX, 17 + bob * 0.5f + armY, 5 + o, 4 + o, ink, 0);               // arm

            // Fill, back to front, with round shading (light from the upper left).
            p.Ellipse(X + 9, 13 + bob, 4, 3, furDark, 0.35f);
            p.Ellipse(X + 16 + stepL, 4 + liftL, 7, 4, furDark, 0.4f);
            p.Ellipse(X + 24, 17 + bob * 0.5f, 15, 14, fur, 0.45f);
            p.Ellipse(X + 26, 14 + bob * 0.5f, 9.5f, 9.5f, belly, 0.25f);
            // Overalls in the team colour: the team reads at a glance, like a bird's colour.
            float waist = 17 + bob * 0.5f;
            p.Ellipse(X + 24, 17 + bob * 0.5f, 15, 14, helmet, 0.45f, ceil: waist);
            p.Rect(X + 25, waist - 1, X + 33, waist + 6, helmet);
            p.Line(X + 27, waist + 6, X + 22, waist + 13, 1.3f, Dk(helmet, 0.8f));
            p.Ellipse(X + 29, waist + 3, 1.3f, 1.3f, new Color(1f, 0.85f, 0.3f), 0.2f);
            p.Line(X + 10.5f, waist, X + 37.5f, waist, 0.5f, Dk(helmet, 0.6f));
            p.Ellipse(X + 32 + stepR, 4 + liftR, 7, 4, furDark, 0.4f);
            for (int i = 0; i < 3; i++) p.Ellipse(X + 37 + stepR + i * 1.8f, 2.6f + liftR, 1.1f, 1.6f, claw, 0.2f);
            p.Ellipse(hx + 26, 33 + bob, 14, 12, fur, 0.45f);
            p.Ellipse(hx + 33.5f, 28 + bob, 3.2f, 2f, new Color(pink.r, pink.g, pink.b, pose == PoseHurt ? 0.9f : 0.55f), 0);  // cheek
            p.Ellipse(hx + 38, 29.5f + bob, 8, 5.8f, belly, 0.3f);
            p.Ellipse(hx + 44, 31 + bob, 4, 3.4f, pink, 0.45f);
            p.Ellipse(hx + 43.2f, 32.2f + bob, 1.3f, 0.9f, new Color(1, 1, 1, 0.85f), 0);           // shiny nose
            p.Line(hx + 41, 28 + bob, hx + 47, 26.5f + bob, 0.35f, ink); p.Line(hx + 41, 27 + bob, hx + 47, 24 + bob, 0.35f, ink); // whiskers

            // Face: eyes, brows and mouth tell the mood.
            float ex = hx + 31, ey = 36 + bob;
            switch (pose)
            {
                case PoseScared:
                    p.Ellipse(ex, ey + 0.5f, 5, 5.5f, Color.white, 0.1f);
                    p.Ellipse(ex + 1, ey + 0.5f, 1.6f, 1.8f, ink, 0);
                    p.Line(ex - 4, ey + 7.5f, ex + 3, ey + 6f, 0.6f, ink);                          // raised brow
                    p.Ellipse(hx + 38, 24.5f + bob, 2.6f, 3f, ink, 0);                              // "oh!" mouth
                    p.Ellipse(hx + 38, 23.6f + bob, 1.5f, 1.3f, pink, 0);
                    break;
                case PoseBlink:
                    p.Arc(ex + 0.5f, ey + 1, 3.2f, 200f, 340f, 0.6f, ink);                          // closed eye
                    p.Arc(hx + 37.5f, 26.5f + bob, 2.6f, 200f, 320f, 0.45f, ink);
                    break;
                case PoseAim:
                    p.Ellipse(ex, ey, 4.2f, 3.6f, Color.white, 0.1f);                               // squint
                    p.Ellipse(ex + 1.4f, ey, 2.2f, 2.4f, ink, 0);
                    p.Ellipse(ex + 2f, ey + 0.8f, 0.8f, 0.8f, Color.white, 0);
                    p.Line(ex - 4, ey + 4.5f, ex + 4, ey + 3f, 0.7f, ink);                          // focused brow
                    p.Line(hx + 35.5f, 26 + bob, hx + 39.5f, 26.5f + bob, 0.45f, ink);              // tight mouth
                    break;
                case PoseHurt:
                    p.Line(ex - 3, ey - 3, ex + 3, ey + 3, 0.6f, ink); p.Line(ex - 3, ey + 3, ex + 3, ey - 3, 0.6f, ink); // X eye
                    p.Ellipse(hx + 38, 25 + bob, 2.8f, 1.6f, ink, 0);                               // grimace
                    p.Rect(hx + 36, 25 + bob, hx + 40, 25.8f + bob, Color.white);
                    break;
                case PoseHappy:
                    p.Arc(ex + 0.5f, ey - 1, 3.2f, 20f, 160f, 0.6f, ink);                           // ^ eye
                    p.Ellipse(hx + 38, 25.5f + bob, 3.2f, 2.4f, ink, 0);                            // open grin
                    p.Ellipse(hx + 38, 24.4f + bob, 1.8f, 1f, pink, 0);
                    break;
                default:
                    p.Ellipse(ex, ey, 4.2f, 4.8f, Color.white, 0.1f);
                    p.Ellipse(ex + 1.2f, ey - 0.4f, 2.4f, 3f, ink, 0);
                    p.Ellipse(ex + 2f, ey + 0.8f, 0.9f, 0.9f, Color.white, 0);
                    p.Arc(hx + 37.5f, 26.5f + bob, 2.6f, 200f, 320f, 0.45f, ink);                  // smile
                    break;
            }
            // Miner's helmet in team colour with a shine and a lamp.
            p.Ellipse(hx + 25, 40 + bob, 16, 11, helmet, 0.5f, top: 38 + bob);
            p.Ellipse(hx + 19, 45 + bob, 4.5f, 2f, new Color(1, 1, 1, 0.45f), 0);
            p.Rect(hx + 9, 37 + bob, hx + 41.5f, 39.6f + bob, Dk(helmet, 0.7f));
            p.Ellipse(hx + 25, 50.5f + bob, 3.4f, 2.6f, new Color(1f, 0.92f, 0.45f), 0.3f);
            p.Ellipse(hx + 24.2f, 51.3f + bob, 1.2f, 0.9f, Color.white, 0);
            // Arm with claws in front.
            p.Ellipse(X + 35 + armX, 17 + bob * 0.5f + armY, 5, 4, fur, 0.4f);
            for (int i = 0; i < 3; i++) p.Ellipse(X + 39.5f + armX, 15.5f + bob * 0.5f + armY + i * 1.6f, 1.6f, 0.9f, claw, 0.2f);

            var sp = p.ToSprite(new Vector2((X + 24f) / 58f, 0f));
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
            public void Ellipse(float cx, float cy, float rx, float ry, Color c, float shade, float top = float.MinValue, float ceil = float.MaxValue)
            {
                int x0 = Mathf.Max(0, (int)((cx - rx - 1) * _s)), x1 = Mathf.Min(_w - 1, (int)((cx + rx + 1) * _s));
                int y0 = Mathf.Max(0, (int)((Mathf.Max(cy - ry, top) - 1) * _s)), y1 = Mathf.Min(_h - 1, (int)((Mathf.Min(cy + ry, ceil) + 1) * _s));
                float rmin = Mathf.Min(rx, ry) * _s;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float ux = (x + 0.5f) / _s, uy = (y + 0.5f) / _s;
                        float nx = (ux - cx) / rx, ny = (uy - cy) / ry;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float cov = Mathf.Clamp01((1f - r) * rmin + 0.5f);
                        if (uy < top) cov *= Mathf.Clamp01((uy - top) * _s + 0.5f);
                        if (uy > ceil) cov *= Mathf.Clamp01((ceil - uy) * _s + 0.5f);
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

            /// <summary>Solid box with a dark ink outline (props).</summary>
            public void Box(float ax, float ay, float bx, float by, Color c, float ink = 1f)
            {
                var k = new Color(0.14f, 0.08f, 0.06f);
                for (int pass = 0; pass < 2; pass++)
                {
                    float o = pass == 0 ? ink : 0; var col = pass == 0 ? k : c;
                    if (pass == 0 && ink <= 0) continue;
                    for (int y = Mathf.Max(0, (int)((ay - o) * _s) - 1); y <= Mathf.Min(_h - 1, (int)((by + o) * _s) + 1); y++)
                        for (int x = Mathf.Max(0, (int)((ax - o) * _s) - 1); x <= Mathf.Min(_w - 1, (int)((bx + o) * _s) + 1); x++)
                        {
                            float ux = (x + 0.5f) / _s, uy = (y + 0.5f) / _s;
                            float d = Mathf.Min(Mathf.Min(ux - ax + o, bx + o - ux), Mathf.Min(uy - ay + o, by + o - uy)) * _s;
                            if (d <= -0.5f) continue;
                            var cc = col;
                            if (pass == 1) { float v = (uy - ay) / Mathf.Max(0.01f, by - ay); cc = new Color(col.r * (0.85f + 0.2f * v), col.g * (0.85f + 0.2f * v), col.b * (0.85f + 0.2f * v), col.a); }
                            Blend(y * _w + x, cc, Mathf.Clamp01(d + 0.5f));
                        }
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

        // ---------- tower decor (cosmetic, rides on the floor slabs) ----------
        static readonly Dictionary<string, Sprite> _props = new Dictionary<string, Sprite>();
        static Sprite Prop(string key, int w, int h, System.Action<Paint> draw, Vector2 pivot)
        {
            if (_props.TryGetValue(key, out var s)) return s;
            var p = new Paint(w, h, 3) { UnitWorld = 0.8f };
            draw(p);
            s = p.ToSprite(pivot);
            _props[key] = s;
            return s;
        }
        static readonly Color WoodC = new Color(0.62f, 0.4f, 0.22f), WoodD = new Color(0.45f, 0.28f, 0.15f);
        public static Sprite Table => Prop("table", 44, 24, p =>
        {
            p.Box(3, 1, 6, 17, WoodD); p.Box(38, 1, 41, 17, WoodD);
            p.Box(1, 17, 43, 21, WoodC);
            p.Ellipse(30, 24, 3, 2.2f, new Color(0.95f, 0.95f, 1f), 0.3f); // a mug
        }, new Vector2(0.5f, 0f));
        public static Sprite Chair => Prop("chair", 20, 32, p =>
        {
            p.Box(3, 1, 5, 13, WoodD); p.Box(14, 1, 16, 13, WoodD);
            p.Box(2, 12, 17, 15, WoodC); p.Box(14, 15, 17, 30, WoodC); p.Box(14, 22, 17, 24, WoodD, 0);
        }, new Vector2(0.5f, 0f));
        public static Sprite Shelf => Prop("shelf", 30, 46, p =>
        {
            p.Box(1, 1, 29, 44, WoodD);
            Color[] books = { new Color(0.85f, 0.25f, 0.2f), new Color(0.25f, 0.5f, 0.85f), new Color(0.95f, 0.8f, 0.25f), new Color(0.3f, 0.65f, 0.35f) };
            for (int row = 0; row < 3; row++)
            {
                float y0 = 4 + row * 13.5f;
                p.Box(3, y0 - 1.5f, 27, y0, WoodC, 0);
                for (int b = 0; b < 5; b++) p.Box(4 + b * 4.6f, y0, 7.6f + b * 4.6f, y0 + 9 - (b * 7 + row * 3) % 3, books[(b + row) % 4], 0.5f);
            }
        }, new Vector2(0.5f, 0f));
        public static Sprite Plant => Prop("plant", 22, 34, p =>
        {
            Color leaf = new Color(0.3f, 0.7f, 0.32f);
            p.Ellipse(11, 22, 7, 9, new Color(0.14f, 0.08f, 0.06f), 0);
            p.Ellipse(7, 22, 5, 8, leaf, 0.4f); p.Ellipse(15, 23, 5, 8, leaf, 0.4f); p.Ellipse(11, 28, 5, 5, leaf, 0.4f);
            p.Box(5, 1, 17, 12, new Color(0.8f, 0.42f, 0.25f));
        }, new Vector2(0.5f, 0f));
        public static Sprite Crate => Prop("crate", 26, 24, p =>
        {
            p.Box(1, 1, 25, 23, WoodC); p.Line(3, 3, 23, 21, 1.2f, WoodD); p.Line(3, 21, 23, 3, 1.2f, WoodD);
        }, new Vector2(0.5f, 0f));
        public static Sprite Lamp => Prop("lamp", 18, 30, p =>
        {
            p.Line(9, 29, 9, 14, 0.6f, new Color(0.2f, 0.2f, 0.22f));
            p.Ellipse(9, 10, 8, 6, new Color(0.14f, 0.08f, 0.06f), 0, top: 10);
            p.Ellipse(9, 10, 7, 5, new Color(0.9f, 0.75f, 0.3f), 0.4f, top: 10);
            p.Ellipse(9, 9, 3, 3, new Color(1f, 0.97f, 0.75f), 0);
        }, new Vector2(0.5f, 1f));
        public static Sprite Pole => Prop("pole", 6, 70, p => { p.Box(2, 0, 4, 68, new Color(0.7f, 0.7f, 0.75f)); p.Ellipse(3, 68, 2.5f, 2.5f, new Color(0.95f, 0.8f, 0.3f), 0.3f); }, new Vector2(0.5f, 0f));
        public static Sprite Flag(int team) => Prop("flag" + team, 40, 28, p =>
        {
            var c = TeamColors[team];
            p.Box(1, 2, 38, 26, c);
            p.Ellipse(19, 14, 6.5f, 6.5f, new Color(1, 1, 1, 0.9f), 0);           // emblem: a white disc
            p.Ellipse(19, 14, 3.5f, 3.5f, Dk(c, 0.8f), 0);
        }, new Vector2(0f, 1f));

        // ---------- weapon icons ----------
        public static Sprite Plane => Prop("plane", 44, 24, p =>
        {
            Color body = new Color(0.55f, 0.65f, 0.75f), dark = new Color(0.35f, 0.42f, 0.5f);
            p.Ellipse(22, 12, 17, 5, new Color(0.14f, 0.08f, 0.06f), 0); p.Ellipse(22, 12, 16, 4, body, 0.4f);
            p.Box(16, 3, 24, 21, dark); p.Box(3, 10, 7, 20, dark);
            p.Ellipse(33, 13, 3, 2, new Color(0.6f, 0.85f, 1f), 0.2f);
        }, new Vector2(0.5f, 0.5f));
        public static Sprite Satellite => Prop("sat", 40, 30, p =>
        {
            Color panel = new Color(0.25f, 0.4f, 0.85f);
            p.Box(1, 10, 13, 20, panel); p.Box(27, 10, 39, 20, panel);
            p.Box(14, 8, 26, 22, new Color(0.85f, 0.85f, 0.88f));
            p.Line(20, 8, 20, 2, 1f, new Color(0.14f, 0.08f, 0.06f));
            p.Ellipse(20, 2.5f, 4, 2.2f, new Color(1f, 0.4f, 0.3f), 0.2f);
        }, new Vector2(0.5f, 0.5f));
        public static Sprite Shovel => Prop("shovel", 20, 44, p =>
        {
            p.Box(9, 16, 11, 40, WoodC); p.Box(5, 38, 15, 42, WoodD);
            p.Ellipse(10, 9, 7, 9, new Color(0.14f, 0.08f, 0.06f), 0); p.Ellipse(10, 9, 6, 8, new Color(0.75f, 0.78f, 0.82f), 0.4f);
        }, new Vector2(0.5f, 0.5f));

        public static Sprite WeaponIcon(Krotoboom.Core.WeaponType w) => w switch
        {
            Krotoboom.Core.WeaponType.Grenade => Grenade, Krotoboom.Core.WeaponType.Dynamite => Dynamite,
            Krotoboom.Core.WeaponType.Airstrike => Plane, Krotoboom.Core.WeaponType.MegaBomb => MegaBomb,
            Krotoboom.Core.WeaponType.Blaster => Blaster, Krotoboom.Core.WeaponType.Cluster => Cluster,
            Krotoboom.Core.WeaponType.Molotov => Bottle, Krotoboom.Core.WeaponType.Drill => Drill,
            Krotoboom.Core.WeaponType.Orbital => Satellite, Krotoboom.Core.WeaponType.Dig => Shovel,
            _ => Rocket,
        };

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
