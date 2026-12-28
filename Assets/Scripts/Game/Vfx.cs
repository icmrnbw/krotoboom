using System;
using System.Collections.Generic;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Everything short-lived: blasts, smoke, dust, splinters, sparks, tracers, lightning and the big words.
    /// Printed-comic manners: hard edges, nothing fades, things pop in, hold and shrink away.
    /// </summary>
    public sealed class Vfx
    {
        public const int Back = 0, Mid = 1, Front = 2, Top = 3;
        enum Mode : byte { Puff, Pop, Streak, Chunk, Flat }

        struct P
        {
            public Spr S; public float X, Y, VX, VY, G, Drag, Air, A, W, K0, K1, SX, T, Life;
            public Color32 C; public byte L; public Mode M; public sbyte Hits;
        }

        P[] _p = new P[1600]; int _n;
        readonly SpriteMesh[] _mesh = new SpriteMesh[4];
        readonly SpriteMesh _wordMesh, _impactMesh;

        /// <summary>Is there something solid here? Debris bounces off it.</summary>
        public Func<float, float, bool> Solid;
        public float Wind, WaterLevel = -1000;
        /// <summary>The water here is lava.</summary>
        public bool Lava;
        /// <summary>How hard the picture shakes, 0..1.</summary>
        public float Shake;
        /// <summary>What the camera sees; words stay inside it.</summary>
        public Rect View;

        // pictures
        readonly Spr[] _boom = Comic.Set("boom", 4), _smoke = Comic.Set("smoke", 3), _dust = Comic.Set("dust", 3), _rock = Comic.Set("rock", 3), _splinter = Comic.Set("splinter", 2),
            _shard = Comic.Set("shard", 2), _muzzle = Comic.Set("muzzle", 2), _crown = Comic.Set("crown", 2), _flame = Comic.Set("flame", 4);
        readonly Spr _rays = Comic.Get("rays"), _lines = Comic.Get("lines"), _halo = Comic.Get("halo"), _disc = Comic.Get("disc"), _white = Comic.Get("white"), _ring = Comic.Get("ring"),
            _slash = Comic.Get("slash"), _spark = Comic.Get("spark"), _ember = Comic.Get("ember"), _drop = Comic.Get("drop");
        static readonly Color32 White = SpriteMesh.White;
        static readonly Color32 Ember0 = Comic.Hex("ffd16e"), Ember1 = Comic.Hex("f0972e"), Ember2 = Comic.Hex("d2342a"), SmokeGrey = Comic.Hex("8d8171"), Pale = Comic.Hex("f4e6c4"), InkC = Comic.Ink;

        /// <param name="lift">Added to every drawing order: effects of the menu lie above the whole match.</param>
        public Vfx(Transform parent, int lift = 0)
        {
            var mat = Comic.Mat("fx");
            int[] order = { Order.FxBack, Order.FxMid, Order.FxFront, Order.FxTop };
            for (int i = 0; i < 4; i++) _mesh[i] = new SpriteMesh("Fx" + i, parent, mat, order[i] + lift);
            _wordMesh = new SpriteMesh("Words", parent, Comic.Mat("words"), Order.Words + lift);
            _impactMesh = new SpriteMesh("Impact", parent, mat, Order.Specks + 1 + lift);
        }

        public void Destroy() { foreach (var m in _mesh) m.Destroy(); _wordMesh.Destroy(); _impactMesh.Destroy(); }

        static float R(float a, float b) => UnityEngine.Random.Range(a, b);
        static Vector2 Dir(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));

        ref P New(Spr s, float x, float y, float life, float k0, float k1, Mode m, int layer, Color32 c)
        {
            if (_n == _p.Length)
            {   // full: the oldest gives way
                Array.Copy(_p, 200, _p, 0, _n - 200); _n -= 200;
            }
            ref var p = ref _p[_n++];
            p = default;
            p.S = s; p.X = x; p.Y = y; p.Life = life; p.K0 = k0; p.K1 = k1; p.M = m; p.L = (byte)layer; p.C = c; p.SX = 1;
            return ref p;
        }

        // ---------------- building bricks ----------------

        public void Smoke(float x, float y, float size, float vx = 0, float vy = 40, float life = 1.1f)
        {
            ref var p = ref New(_smoke[UnityEngine.Random.Range(0, 3)], x, y, life, size * .45f, size, Mode.Puff, Back, White);
            p.VX = vx; p.VY = vy; p.Drag = 1.6f; p.Air = 1; p.A = R(0, 360); p.W = R(-40, 40);
        }

        /// <summary>A light so strong that no smoke is left in the air.</summary>
        public void Sweep() { for (int i = 0; i < _n; i++) if (_p[i].M == Mode.Puff) _p[i].T = _p[i].Life; }

        /// <summary>A light puff: dust, steam, breath.</summary>
        public void Puff(float x, float y, float size, Color c, float vx = 0, float vy = 20, float life = .7f, int layer = Back, float air = 1f)
        {
            ref var p = ref New(_dust[UnityEngine.Random.Range(0, 3)], x, y, life, size * .4f, size, Mode.Puff, layer, c);
            p.VX = vx; p.VY = vy; p.Drag = 2.4f; p.Air = air; p.A = R(-25, 25); p.W = R(-25, 25);
        }

        public void Sparks(float x, float y, int n, float speed, float size = 14, float dir = 0, float cone = 3.2f, Color? c = null)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Dir(dir + R(-cone, cone)) * speed * R(.4f, 1.1f);
                ref var p = ref New(_spark, x, y, R(.16f, .42f), size * R(.7f, 1.3f), 0, Mode.Streak, Mid, c ?? (Color)(Color32)(i % 3 == 0 ? Ember0 : i % 3 == 1 ? Pale : Ember1));
                p.VX = d.x; p.VY = d.y; p.G = 420; p.Drag = 1.5f;
            }
        }

        /// <summary>Glowing scraps that hang in the air and go out one by one.</summary>
        public void Embers(float x, float y, int n, float spread, float speed, float size = 6)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Dir(R(0, 6.283f)); float k = Mathf.Sqrt(R(0, 1));
                ref var p = ref New(_ember, x + d.x * spread * k, y + d.y * spread * k, R(.5f, 1.9f), size * R(.5f, 1.3f), 0, Mode.Pop, Mid, i % 3 == 0 ? Ember0 : i % 3 == 1 ? Ember1 : Ember2);
                p.VX = d.x * speed * R(.3f, 1f); p.VY = d.y * speed * R(.3f, 1f) + speed * .45f; p.G = 60; p.Drag = 1.3f; p.Air = 1.4f; p.A = R(0, 360); p.W = R(-420, 420);
            }
        }

        /// <summary>A glowing flake that sinks slowly.</summary>
        public void Ash(float x, float y, float size)
        {
            ref var p = ref New(_ember, x, y, R(2.2f, 4.2f), size, 0, Mode.Pop, Mid, UnityEngine.Random.value < .5f ? Ember1 : Ember2);
            p.VX = R(-18, 18); p.VY = R(-75, -40); p.Air = .8f; p.Drag = .1f; p.A = R(0, 360); p.W = R(-200, 200);
        }

        /// <summary>Lumps thrown up in an arc; they bounce once or twice.</summary>
        public void Chunks(float x, float y, int n, Color c, float speed, float size, float spread = 6, Spr[] set = null)
        {
            set ??= _rock;
            for (int i = 0; i < n; i++)
            {
                float a = R(-.25f, 3.4f), v = speed * R(.35f, 1.1f), k = R(.82f, 1.12f);
                ref var p = ref New(set[UnityEngine.Random.Range(0, set.Length)], x + R(-spread, spread), y + R(-spread, spread), R(.8f, 1.9f), size * R(.5f, 1.25f), 0, Mode.Chunk, Front,
                    new Color(c.r * k, c.g * k, c.b * k));
                p.VX = Mathf.Cos(a) * v; p.VY = Mathf.Sin(a) * v * 1.15f; p.G = 620; p.A = R(0, 360); p.W = R(-700, 700);
            }
        }

        public void Shards(float x, float y, int n, Color c, float speed = 260, float size = 11) => Chunks(x, y, n, c, speed, size, 10, _shard);
        public void Splinters(float x, float y, int n, Color c, float speed = 260, float size = 20) => Chunks(x, y, n, c, speed, size, 12, _splinter);

        /// <summary>Small drops flying up from a splash.</summary>
        public void Drops(float x, float y, int n, float speed, Color c)
        {
            for (int i = 0; i < n; i++)
            {
                float a = R(.5f, 2.64f);
                ref var p = ref New(_drop, x, y, R(.25f, .5f), R(5, 9), 0, Mode.Streak, Mid, c);
                p.VX = Mathf.Cos(a) * speed * R(.5f, 1.2f); p.VY = Mathf.Sin(a) * speed * R(.6f, 1.3f); p.G = 620; p.SX = .7f;
            }
        }

        /// <summary>One heavy drop that falls straight down.</summary>
        public void Drip(float x, float y, float size, Color c)
        {
            ref var p = ref New(_drop, x, y, .7f, size, 0, Mode.Streak, Mid, c);
            p.VY = -20; p.G = 520;
        }

        /// <summary>A picture that appears at full size, holds for a moment and is gone.</summary>
        public void Stamp(Spr s, float x, float y, float deg, float k, float life, Color c, int layer = Mid, float grow = 1.15f, float vx = 0, float vy = 0)
        {
            ref var p = ref New(s, x, y, life, k, k * grow, Mode.Flat, layer, c);
            p.A = deg; p.VX = vx; p.VY = vy;
        }

        public void Muzzle(float x, float y, float deg, float k)
        {
            Stamp(_muzzle[UnityEngine.Random.Range(0, 2)], x, y, deg, k, .06f, Color.white, Mid, 1.2f);
            var d = Dir(deg * Mathf.Deg2Rad);
            Sparks(x + d.x * 14 * k, y + d.y * 14 * k, (int)(3 + 4 * k), 320 * k, 9, deg * Mathf.Deg2Rad, .35f);
            Puff(x + d.x * 20 * k, y + d.y * 20 * k, 15 * k, SmokeGrey, d.x * 70 * k, d.y * 70 * k + 14, .55f);
        }

        public void Slash(float x, float y, float deg, bool left, float k = 1f)
        {
            ref var p = ref New(_slash, x, y, .13f, k, k * 1.06f, Mode.Flat, Mid, White);
            p.A = deg; p.SX = 1;
            if (left) p.SX = -1;
        }

        public void Ring(float x, float y, float from, float to, float life, Color c, int layer = Mid)
        {
            ref var p = ref New(_ring, x, y, life, from, to, Mode.Puff, layer, c);
            p.W = 90;
        }

        public void Lines(float x, float y, float r0, float r1, float life, Color c)
        {
            ref var p = ref New(_lines, x, y, life, r0, r1, Mode.Flat, Mid, c);
            p.A = R(0, 360);
        }

        public void Dirt(float x, float y, Color c, float k = 1f)
        {
            Chunks(x, y, (int)(4 * k), c, 170, 8, 5);
            Puff(x + R(-6, 6), y + R(-2, 6), 26 * k, Color.Lerp(c, Pale, .35f), R(-30, 30), 22, .6f);
        }

        /// <summary>A mole is gone in a puff; a moment later the cross breaks through the floor.</summary>
        public void Vanish(float x, float y, Color dirt)
        {
            for (int i = 0; i < 10; i++)
            {
                var d = Dir(i * .628f + R(-.2f, .2f));
                Puff(x + d.x * 13, y + 29 + d.y * 19, R(20, 33), Color.Lerp(dirt, Pale, i % 3 == 0 ? .5f : .8f), d.x * 95, d.y * 75 + 16, R(.3f, .55f), Front);
            }
            for (int i = 0; i < 5; i++)
            {   // a thick cloud at once: nobody sees the body go
                ref var p = ref New(_dust[i % 3], x + R(-9, 9), y + 10 + i * 10, R(.26f, .4f), R(24, 30), R(36, 44), Mode.Puff, Front, Color.Lerp(dirt, Pale, .75f));
                p.VY = 18; p.Drag = 2; p.A = R(0, 360); p.W = R(-60, 60);
            }
            Smoke(x, y + 38, 30, 0, 55, 1.1f);
            Later(.17f, () => { Chunks(x, y + 4, 8, dirt, 200, 8, 9); for (int s = -1; s < 2; s += 2) Puff(x + s * 14, y + 5, 20, Color.Lerp(dirt, Pale, .35f), s * 70, 16, .5f); });
        }

        /// <summary>Dust rolling along the ground from a heavy fall.</summary>
        public void Thud(float x, float y, float width, Color c, float shake)
        {
            int n = Mathf.Clamp((int)(width / 16), 3, 12);
            c = Color.Lerp(c, Pale, .3f);
            for (int i = 0; i < n; i++)
            {
                float u = (i + .5f) / n * 2 - 1;
                Puff(x + u * width * .5f, y + 4, Mathf.Clamp(width * .22f, 14, 52) * R(.7f, 1.2f), c, u * 120 + R(-20, 20), R(15, 60), R(.5f, 1f));
            }
            Shake = Mathf.Max(Shake, shake);
        }

        public void Splash(float x, float size)
        {
            float y = WaterLevel;
            Color bone = Comic.Hex(Lava ? "ffa53a" : "d9cba6"), crown = Lava ? Comic.Hex("ff8a2a") : Color.white;
            Later(0, () => Stamp(_crown[0], x, y - 4, 0, 62 * size, .1f, crown, Front, 1.25f));
            Later(.1f, () => Stamp(_crown[1], x, y - 4, 0, 84 * size, .16f, crown, Front, .9f));
            if (Lava) { Flames(x, y + 6, 5 + (int)(5 * size), 40 * size, 26 * size); Embers(x, y + 6, 12, 20, 260, 9); Smoke(x, y + 22, 60 * size, 0, 70, 1.6f); }
            for (int i = 0; i < 6 + 12 * size; i++)
            {
                ref var p = ref New(_drop, x + R(-14, 14) * size, y + 4, R(.6f, 1.2f), R(7, 15) * Mathf.Sqrt(size), 0, Mode.Streak, Front, bone);
                p.VX = R(-130, 130) * Mathf.Sqrt(size); p.VY = R(160, 430) * Mathf.Sqrt(size); p.G = 700; p.SX = .6f; p.Hits = 1;
            }
            Ring(x, y - 6, 30 * size, 150 * size, .5f, bone, Front);
        }

        static readonly Color CloudC = Comic.Hex("f3e8d8");
        /// <summary>Something falls through the clouds: they puff up where it went.</summary>
        public void IntoTheClouds(float x, float size)
        {
            float y = WaterLevel + 40, q = Mathf.Sqrt(size);
            for (int i = 0; i < 5 + 5 * size; i++) Puff(x + R(-26, 26) * q, y + R(-8, 14), R(26, 46) * q, CloudC, R(-110, 110) * q, R(50, 190) * q, R(.7f, 1.3f), Front, .5f);
            Ring(x, y, 24 * q, 130 * q, .45f, CloudC, Front);
        }

        public void Flames(float x, float y, int n, float size, float spread)
        {
            for (int i = 0; i < n; i++)
            {
                ref var p = ref New(_flame[UnityEngine.Random.Range(0, 4)], x + R(-spread, spread), y + R(-spread, spread) * .6f, R(.22f, .5f), size * R(.6f, 1.2f), size * .4f, Mode.Pop, Mid, White);
                p.VY = R(30, 90); p.VX = R(-20, 20); p.Air = .6f; p.A = R(-14, 14);
            }
        }

        // ---------------- blasts ----------------

        sealed class Blast { public float X, Y, R, T, A, B, Flip; public bool Small; }
        readonly List<Blast> _blasts = new List<Blast>();
        struct Due { public float T; public Action Do; }
        readonly List<Due> _due = new List<Due>();
        public void Later(float t, Action a) { if (t <= 0) a(); else _due.Add(new Due { T = t, Do = a }); }

        /// <summary>Only the light of a blast, with its rays: no smoke, no dirt.</summary>
        public void Sunburst(float x, float y, float r, bool small = false)
        {
            Star(x, y, r, small);
            if (small) return;
            Sparks(x, y, 40, 1500, 44); Embers(x, y, 40, r * .7f, 420, 17);
            _impactT = .12f; _impactX = x; _impactY = y; _impactFlip = !_impactFlip;
        }

        void Star(float x, float y, float r, bool small = false) => _blasts.Add(new Blast { X = x, Y = y, R = r, A = R(0, 360), B = R(0, 360), Flip = R(0, 1) < .5f ? -1 : 1, Small = small });

        public void Explosion(float x, float y, float r, Color dirt, bool word = true)
        {
            float q = Mathf.Sqrt(r / 60f);
            Star(x, y, r);
            Shake = Mathf.Max(Shake, Mathf.Clamp(r / 170f, .1f, 1f));

            // Black smoke rolls out and climbs.
            int n = Mathf.Clamp((int)(4 + r / 11), 4, 26);
            for (int i = 0; i < n; i++)
            {
                var d = Dir(R(0, 6.283f)); float k = Mathf.Sqrt(R(0, 1)) * r * .7f, far = R(.5f, 1.2f);
                Smoke(x + d.x * k, y + d.y * k, r * R(.45f, .85f) + 8, d.x * r * 1.3f * far, d.y * r * 1.1f * far + 50 + r * .5f, R(.7f, 1.5f) * Mathf.Lerp(1, 1.6f, r / 300f));
            }
            for (int i = 0; i < 2 + r / 24; i++)
            {
                float a = R(.1f, 3.04f);
                Puff(x + Mathf.Cos(a) * r * .5f, y - r * .2f, r * R(.4f, .7f) + 8, Color.Lerp(dirt, Pale, .25f), Mathf.Cos(a) * r * 3.2f, Mathf.Sin(a) * r * 1.5f, R(.6f, 1.1f));
            }
            Chunks(x, y, Mathf.Clamp((int)(4 + r / 7), 5, 34), dirt, 240 + r * 1.6f, 7 + 5 * q, r * .3f);
            Sparks(x, y, Mathf.Clamp((int)(6 + r / 6), 6, 36), 420 + r * 3, 15 + 6 * q);
            Embers(x, y, Mathf.Clamp((int)(6 + r / 5), 6, 60), r * .6f, 90 + r * 1.2f, 5 + 2.4f * q);

            // The bigger the blast, the more of a show: a string of crackers, fountains of fire, a mushroom.
            if (r >= 58)
            {
                int m = Mathf.Clamp((int)(r / 26), 2, 11);
                for (int i = 0; i < m; i++)
                {
                    float a = R(0, 6.283f), k = r * R(.55f, 1.15f), rr = r * R(.2f, .4f), t = .1f + i * R(.045f, .085f);
                    float bx = x + Mathf.Cos(a) * k, by = y + Mathf.Sin(a) * k;
                    Later(t, () => { Star(bx, by, rr, true); Embers(bx, by, 7, rr * .5f, 150, 6); Sparks(bx, by, 5, 420, 14); });
                }
            }
            if (r >= 90)
            {
                int f = Mathf.Clamp((int)(r / 40), 2, 7);
                for (int i = 0; i < f; i++)
                {
                    float a = Mathf.Lerp(.5f, 2.64f, (i + .5f) / f) + R(-.12f, .12f);
                    Fountain(x, y, a, 380 + r * 1.5f, .55f);
                }
                _impactT = .085f; _impactX = x; _impactY = y; _impactFlip = !_impactFlip;
            }
            if (r >= 200) Mushroom(x, y, r);
            if (word) Word(r < 36 ? "bac" : r < 52 ? Pick("boom", "trah") : r < 85 ? Pick("trah", "boom", "bdysh") : r < 200 ? "babah" : "babababah", x, y + r * .75f, Mathf.Clamp(20 + r * .55f, 30, 150), r < 36 ? 1 : r < 85 ? 2 : 4);
        }

        static string Pick(params string[] s) => s[UnityEngine.Random.Range(0, s.Length)];

        /// <summary>A burning lump that draws a thick black arc with sparks falling off it.</summary>
        void Fountain(float x, float y, float a, float speed, float life)
        {
            var v = Dir(a) * speed * R(.8f, 1.15f); int steps = (int)(life / .03f);
            for (int i = 0; i < steps; i++)
            {
                float t = i * .03f, px = x + v.x * t * (1 - t * .3f), py = y + v.y * t - 420 * t * t, k = 1 - t / life;
                Later(t, () =>
                {
                    Smoke(px, py, 12 + 22 * k, R(-12, 12), R(0, 30), .55f + .5f * k);
                    if (UnityEngine.Random.value < .7f) Embers(px, py, 1, 4, 50, 8 * k + 4);
                });
            }
        }

        void Mushroom(float x, float y, float r)
        {
            float top = r * 1.25f;
            for (int i = 0; i < 26; i++)
            {
                float t = .12f + i * .05f, u = i / 25f;
                Later(t, () =>
                {
                    Smoke(x + R(-.12f, .12f) * r, y + R(0, .3f) * r, r * R(.34f, .5f), 0, r * 1.5f, 1.5f);
                    float side = R(-1, 1), cy = y + top * Mathf.Sqrt(u) + R(-.12f, .12f) * r;
                    Smoke(x + side * r * .32f, cy, r * R(.45f, .75f), side * r * .8f, r * .32f, 2.1f);
                    if (UnityEngine.Random.value < .6f)
                    {
                        Star(x + R(-.45f, .45f) * r, cy + R(-.15f, .15f) * r, r * R(.10f, .2f), true);
                        Embers(x, cy, 4, r * .4f, 140, 8);
                    }
                });
            }
        }

        // An impact frame: for a blink the sky behind the scene turns to paper with black rays.
        float _impactT, _impactX, _impactY; bool _impactFlip;

        // ---------------- lines: tracers, rays, lightning ----------------

        sealed class Ray { public Vector2 A, B; public Vector2[] Path; public float T, Life, W; public Color Core, Edge; public bool Jag; }
        readonly List<Ray> _rayList = new List<Ray>();

        public void Beam(Vector2 a, Vector2 b, float w, Color core, Color edge, float life = .22f) => _rayList.Add(new Ray { A = a, B = b, W = w, Core = core, Edge = edge, Life = life });
        public void Arc(Vector2[] path, float w, Color core, Color edge, float life = .4f) => _rayList.Add(new Ray { Path = path, W = w, Core = core, Edge = edge, Life = life, Jag = true });

        readonly List<Vector2> _pts = new List<Vector2>();
        void DrawRays(float dt)
        {
            for (int i = _rayList.Count - 1; i >= 0; i--)
            {
                var r = _rayList[i]; r.T += dt;
                if (r.T >= r.Life) { _rayList.RemoveAt(i); continue; }
                float k = r.T / r.Life, w = r.W * (k < .12f ? 1.35f : Mathf.Pow(1 - k, .7f));
                var m = _mesh[Top];
                if (!r.Jag)
                {
                    m.Line(_white, r.A, r.B, w * 1.7f + 3.4f, InkC); m.Line(_white, r.A, r.B, w * 1.7f, r.Edge); m.Line(_white, r.A, r.B, w * .8f, r.Core);
                    continue;
                }
                // Lightning: a new crooked line every few frames.
                UnityEngine.Random.State old = UnityEngine.Random.state;
                UnityEngine.Random.InitState(i * 77 + (int)(r.T * 22));
                _pts.Clear();
                for (int s = 0; s + 1 < r.Path.Length; s++)
                {
                    Vector2 a = r.Path[s], b = r.Path[s + 1], d = b - a; float l = d.magnitude; int n = Mathf.Clamp((int)(l / 17), 2, 60);
                    var q = new Vector2(-d.y, d.x) / Mathf.Max(1, l);
                    for (int j = 0; j < n; j++) _pts.Add(a + d * (j / (float)n) + (j == 0 ? Vector2.zero : q * R(-1, 1) * Mathf.Min(16, l * .12f)));
                }
                _pts.Add(r.Path[r.Path.Length - 1]);
                m.Path(_white, _pts, w * 1.8f + 4, InkC, w + 3); m.Path(_white, _pts, w * 1.8f, r.Edge, w); m.Path(_white, _pts, w * .8f, r.Core, w * .4f);
                UnityEngine.Random.state = old;
            }
        }

        // ---------------- big words ----------------

        sealed class W { public Spr S; public float X, Y, K, A, T, Life, Rank; }
        readonly List<W> _w = new List<W>();

        /// <summary>A word in letters of the given height. A weightier word pushes lesser ones aside.</summary>
        public void Word(string name, float x, float y, float height, float rank = 1, float life = .95f)
        {
            float gap = Mathf.Max(60, height * 2.2f);
            foreach (var o in _w)
                if (o.T < .45f && Mathf.Abs(o.X - x) < gap * 2 && Mathf.Abs(o.Y - y) < gap) { if (o.Rank >= rank) return; o.T = o.Life; }
            if (_w.Count >= 4 && rank < 3) return;
            var s = Comic.Get("word_" + name);
            _w.Add(new W { S = s, X = x + R(-10, 10), Y = y, K = height / s.H, A = R(-11, 11), Life = life, Rank = rank });
        }

        void DrawWords(float dt)
        {
            _wordMesh.Clear();
            for (int i = 0; i < _w.Count; i++)
            {
                var w = _w[i]; w.T += dt;
                if (w.T >= w.Life) { _w.RemoveAt(i--); continue; }
                float t = w.T, u = w.Life - t;
                float s = t < .07f ? Mathf.Lerp(.2f, 1.28f, t / .07f) : t < .15f ? Mathf.Lerp(1.28f, 1f, (t - .07f) / .08f) : 1f + (t - .15f) * .06f;
                if (u < .12f) s *= u / .12f;
                float shake = w.Rank >= 3 && t < .5f ? (1 - t * 2) * w.K * .16f : 0;
                float k = w.K * s, hw = w.S.W * w.K * .5f + 6, hh = w.S.H * w.K * .5f + 6;
                float x = w.X, y = w.Y + t * 16;
                if (View.width > 10)
                {
                    x = View.width > hw * 2 ? Mathf.Clamp(x, View.xMin + hw, View.xMax - hw) : View.center.x;
                    y = View.height > hh * 2 ? Mathf.Clamp(y, View.yMin + hh, View.yMax - hh) : View.center.y;
                }
                _wordMesh.Add(w.S, x + R(-shake, shake), y + R(-shake, shake), w.A, k, k, White);
            }
            _wordMesh.Flush();
        }

        // ---------------- frame ----------------

        public void Clear() { _n = 0; _blasts.Clear(); _due.Clear(); _rayList.Clear(); _w.Clear(); Shake = 0; }

        public void Update(float dt)
        {
            for (int i = 0; i < _due.Count; i++)
            {
                var d = _due[i]; d.T -= dt;
                if (d.T <= 0) { _due.RemoveAt(i--); d.Do(); } else _due[i] = d;
            }
            Shake = Mathf.Max(0, Shake - dt * (1.1f + Shake * 1.2f));
            foreach (var m in _mesh) m.Clear();
            DrawBlasts(dt, false);
            StepParticles(dt);
            DrawBlasts(0, true);
            DrawRays(dt);
            foreach (var m in _mesh) m.Flush();
            DrawWords(dt);

            _impactMesh.Clear();
            if (_impactT > 0)
            {
                _impactT -= dt;
                bool paper = _impactT > .035f;
                _impactMesh.Rect(View.xMin - 60, View.yMin - 60, View.xMax + 60, View.yMax + 60, (_white.U0 + _white.U1) / 2, (_white.V0 + _white.V1) / 2, (_white.U0 + _white.U1) / 2, (_white.V0 + _white.V1) / 2,
                    paper ? Pale : Ember2);
                // Wedges of ink running from the edges of the picture towards the blast.
                var old = UnityEngine.Random.state; UnityEngine.Random.InitState((_impactFlip ? 17 : 91) + (paper ? 0 : 5));
                var c = new Vector2(_impactX, _impactY); float far = View.width * 1.1f; int n = 46;
                for (int i = 0; i < n; i++)
                {
                    var d = Dir((i + R(-.45f, .45f)) / n * 6.283f);
                    _impactMesh.Line(_white, c + d * far, c + d * View.height * R(.42f, .95f), far * R(.02f, .085f), InkC, 0);
                }
                UnityEngine.Random.state = old;
            }
            _impactMesh.Flush();
        }

        void DrawBlasts(float dt, bool over)
        {
            for (int i = 0; i < _blasts.Count; i++)
            {
                var b = _blasts[i]; b.T += dt;
                float t = b.Small ? b.T * 1.5f : b.T, r = b.R;
                if (t > .5f) { if (!over) _blasts.RemoveAt(i--); continue; }
                var m = _mesh[Mid];
                if (!over)
                {
                    // under the sparks: spikes of ink and the glow
                    if (t > .02f && t < .3f) { float k = r * Mathf.Lerp(.7f, 1.3f, Mathf.Sqrt(t / .3f)); m.Add(_rays, b.X, b.Y, b.A + (t < .16f ? 0 : 31), k * b.Flip, k, White); }
                    if (!b.Small && t > .04f && t < .24f) { float k = r * Mathf.Lerp(1.5f, 2.1f, t / .24f); m.Add(_halo, b.X, b.Y, b.A, k, k, t < .14f ? Ember0 : Ember1); }
                    continue;
                }
                if (t < .045f) { float k = r * Mathf.Lerp(1.2f, 1.9f, t / .045f); m.Add(_disc, b.X, b.Y, 0, k * 1.09f, k * 1.09f, InkC); m.Add(_disc, b.X, b.Y, 0, k, k, White); }
                else if (t < .09f) { float k = r * 1.5f; m.Add(_boom[0], b.X, b.Y, b.B, k * b.Flip, k, White); }
                else if (t < .21f) { float k = r * Mathf.Lerp(1.05f, 1.2f, (t - .09f) / .12f); m.Add(_boom[1], b.X, b.Y, b.A, k * b.Flip, k, White); }
                else if (t < .33f) { float k = r * Mathf.Lerp(1.15f, 1.02f, (t - .21f) / .12f); m.Add(_boom[2], b.X, b.Y, b.B, k * b.Flip, k, White); }
                else { float k = r * Mathf.Lerp(1.05f, .3f, Mathf.Pow((t - .33f) / .17f, 1.6f)); m.Add(_boom[3], b.X, b.Y, b.A + 40 * b.Flip, k * b.Flip, k, White); }
                if (!b.Small && t > .07f && t < .36f) { float k = r * Mathf.Lerp(1.1f, 2.3f, Mathf.Sqrt((t - .07f) / .29f)); m.Add(_lines, b.X, b.Y, b.B, k, k, Pale); }
            }
        }

        void StepParticles(float dt)
        {
            int n = 0;
            for (int i = 0; i < _n; i++)
            {
                ref var p = ref _p[i];
                p.T += dt;
                if (p.T >= p.Life) continue;
                p.VY -= p.G * dt;
                if (p.Drag > 0) { float d = 1f / (1f + p.Drag * dt); p.VX *= d; p.VY *= d; }
                if (p.Air > 0) p.VX += Wind * p.Air * 5f * dt;
                float nx = p.X + p.VX * dt, ny = p.Y + p.VY * dt;
                if (p.M == Mode.Chunk && p.VY < 0 && Solid != null && Solid(nx, ny))
                {
                    if (p.Hits < 2 && p.VY < -70) { p.Hits++; p.VY *= -.38f; p.VX *= .6f; p.W *= .5f; ny = p.Y; }
                    else { p.VX = p.VY = p.G = p.W = 0; nx = p.X; ny = p.Y; if (p.Life - p.T > .5f) p.Life = p.T + .5f; }
                }
                if (p.G > 0 && ny < WaterLevel - 6) continue;
                p.X = nx; p.Y = ny; p.A += p.W * dt;

                float u = p.T / p.Life, k, a = p.A, sx, sy;
                switch (p.M)
                {
                    case Mode.Puff: // swells, then eats itself away
                        k = Mathf.Lerp(p.K0, p.K1, 1 - (1 - u) * (1 - u)) * (u < .55f ? 1 : 1 - (u - .55f) * (u - .55f) / .2025f); sx = sy = k; break;
                    case Mode.Pop:
                        k = p.K0 * (u < .12f ? u / .12f : 1 - (u - .12f) / .88f * .9f); sx = sy = k; break;
                    case Mode.Streak:
                        k = p.K0 * (1 - u * u); a = Mathf.Atan2(p.VY, p.VX) * Mathf.Rad2Deg; sx = k * (p.S == _drop ? 1 : 1.5f); sy = k * (p.S == _drop ? 1 : 1.2f); if (p.S == _drop) a -= 90; break;
                    case Mode.Chunk:
                        k = p.K0 * (u < .75f ? 1 : (1 - u) / .25f); sx = sy = k; break;
                    default:
                        k = Mathf.Lerp(p.K0, p.K1, u); sx = k * p.SX; sy = k; break;
                }
                _mesh[p.L].Add(p.S, p.X, p.Y, a, sx, sy, p.C);
                if (n != i) _p[n] = p;
                n++;
            }
            _n = n;
        }
    }
}
