using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// The show of the great bomb. The sky turns to paper, out of the light comes a skull of fire that laughs and burns
    /// down to smoke, a wave of air runs over the whole place, the sun flickers like an old bulb and goes out, and
    /// some turns later somebody screws in a new one.
    /// </summary>
    public sealed class NukeView
    {
        readonly World _w;
        readonly GameMap _map;
        readonly Vfx _vfx;
        readonly Scenery _scene;
        readonly Lighting _light;
        readonly SpriteMesh _stem, _cloud, _eyes, _wave;
        readonly Spr[] _top = Comic.Set("nuke_top", 2), _jaw = Comic.Set("nuke_jaw", 2);
        readonly Spr _disc = Comic.Get("disc"), _white = Comic.Get("white");
        static readonly Color32 White32 = SpriteMesh.White, Ink = Comic.Ink, Hot = Comic.Hex("f0972e"), Glow = Comic.Hex("fbe08a"), Soot = Comic.Hex("2a1512"), Dust32 = Comic.Hex("4d3329");
        static readonly Color FireC = new Color(1f, .62f, .28f), EyeC = new Color(1f, .30f, .16f), DustC = Comic.Hex("b59a78");

        /// <summary>How long the skull hangs over the place, and when it turns from fire to smoke.</summary>
        const float Hangs = 7.6f, Cools = 1.45f, Size = 1.06f;
        const float WaveFrom = .25f, WaveSpeed = 1000f;

        /// <summary>Seconds since the last blast, or a negative number if there has been none.</summary>
        public float T { get; private set; } = -1;
        public Vector2 At { get; private set; }
        /// <summary>How much of the light is gone, 0..1. It flickers on the way out and on the way back.</summary>
        public float Dead { get; private set; }
        /// <summary>Seconds since the sun went out or came back.</summary>
        public float SunT { get; private set; } = 99;
        bool _out, _popped, _cold, _gone = true, _grounded;
        float _aside, _puffT, _ashT, _low;

        struct Post { public float X, Y, D; }
        readonly List<Post> _posts = new List<Post>();
        int _nextPost;

        public NukeView(World w, GameMap map, Transform parent, Vfx vfx, Scenery scene, Lighting light)
        {
            _w = w; _map = map; _vfx = vfx; _scene = scene; _light = light;
            _stem = new SpriteMesh("Stem of the cloud", parent, Comic.Mat("fx"), Order.Specks + 2);
            _cloud = new SpriteMesh("Skull cloud", parent, Comic.Mat("nuke"), Order.Specks + 3);
            _eyes = new SpriteMesh("Its eyes", parent, Comic.Mat("fx"), Order.Specks + 4);
            _wave = new SpriteMesh("Wave of air", parent, Comic.Mat("fx"), Order.FxFront - 1);
        }

        public void Destroy() { _stem.Destroy(); _cloud.Destroy(); _eyes.Destroy(); _wave.Destroy(); }

        // ---------------- what happens ----------------

        /// <summary>It is on its way to this place: the sun steps aside so that the skull does not cover it.</summary>
        public void Rises(float x)
        {
            float off = .5f - x / _w.Mask.Width;
            _aside = Mathf.Abs(off) >= .27f ? 0 : (off >= 0 ? 1 : -1) * (.27f - Mathf.Abs(off));
        }

        public void Blast(float x, float y)
        {
            x = Mathf.Clamp(x, 370, _w.Mask.Width - 370);                 // near the edge it steps into the picture
            T = 0; At = new Vector2(x, y); _cold = _gone = _grounded = false; _puffT = 0; _low = Root(x) - 16;
            Rises(x); _vfx.Sweep();
            _vfx.Sunburst(x, y, 300);
            _vfx.Shake = 1;
            _light.Flash(At, 1700f, new Color(1f, .9f, .66f), 1.5f, 2.2f);
            for (int i = 0; i < 9; i++)
            {   // crackers around it
                float a = i * .7f + Random.Range(-.2f, .2f), r = Random.Range(190f, 330f);
                float bx = x + Mathf.Cos(a) * r, by = y + Mathf.Sin(a) * r * .8f, t = .14f + i * .07f, big = Random.Range(46f, 88f);
                _vfx.Later(t, () => { _vfx.Sunburst(bx, by, big, true); _vfx.Embers(bx, by, 6, big * .5f, 190, 13); });
            }
            // The word stands beside the skull, where there is more room and no sun.
            float left = x - 350, right = _w.Mask.Width - x - 350; bool goes = _scene.Disc.x > x ? left > 480 : right < 480;
            float wx = goes ? x - 350 - Mathf.Min(310, left * .5f) : x + 350 + Mathf.Min(310, right * .5f);
            wx = Mathf.Clamp(wx, 345, _w.Mask.Width - 345);
            _vfx.Later(.38f, () => _vfx.Word("kapec", wx, y + 10, 235, 6, 1.7f));
            // Where the wave will meet the ground, the nearest places first.
            _posts.Clear(); _nextPost = 0;
            for (float px = 20; px < _w.Mask.Width; px += 46)
            {
                float g = Ground(px); if (g < _w.WaterLevel + 2) continue;
                _posts.Add(new Post { X = px, Y = g, D = Mathf.Sqrt((px - x) * (px - x) + (g - y) * (g - y)) });
            }
            _posts.Sort((a, b) => a.D.CompareTo(b.D));
        }

        /// <summary>The top of whatever stands on this place: earth, or the roof over it.</summary>
        float Ground(float x)
        {
            for (float y = Mathf.Min(_w.Mask.Height - 2, _w.High); y > _w.WaterLevel; y -= 9) if (_w.SolidAt(x, y)) return y + 5;
            return _w.WaterLevel;
        }

        /// <summary>Where a column of smoke begins: at the earth, not at a bridge, a crane or a roof.</summary>
        float Root(float x)
        {
            for (int y = (int)Mathf.Min(_w.Mask.Height - 2, _w.High); y > _w.WaterLevel; y -= 8) if (_w.Mask.Solid((int)x, y) && _w.Mask.Solid((int)x, y - 60)) return y;
            return _w.WaterLevel;
        }

        public void SunGoes() { _out = true; _popped = false; SunT = 0; }
        public void SunComesBack() { _out = false; SunT = 0; _aside = 0; }

        /// <summary>Is the wave passing here right now? Whoever feels it ducks.</summary>
        public bool Ducks(float x, float y)
        {
            if (T < 0 || T > 6) return false;
            if (T < .3f) return true;
            float r = (T - WaveFrom) * WaveSpeed, d = Mathf.Sqrt((x - At.x) * (x - At.x) + (y - At.y) * (y - At.y));
            return r > d - 330 && r < d + 420;
        }

        /// <summary>For how long everybody stares at the place where the sun was.</summary>
        public bool Stares => SunT > .3f && SunT < 2.4f;

        /// <summary>How white the sky is, 0..1.</summary>
        public float White => T < 0 ? 0 : Mathf.Clamp01(1.12f - T / 1.05f);

        // ---------------- frame ----------------

        static float Flicker(float t, bool goes) => goes
            ? t < .07f ? .6f : t < .24f ? 0 : t < .32f ? .75f : t < .56f ? .06f : Mathf.Clamp01((t - .56f) / .06f)
            : t < .09f ? .35f : t < .34f ? 1 : t < .42f ? .15f : t < .72f ? 1 : 1 - Mathf.Clamp01((t - .72f) / .1f);

        public void Update(float dt)
        {
            SunT += dt;
            Dead = SunT < 1.2f ? Flicker(SunT, _out) : _out ? 1 : 0;
            _scene.Aside = Mathf.MoveTowards(_scene.Aside, _aside, dt * (_out || T >= 0 && T < 9 || _aside != 0 ? .30f : .03f));
            if (_out && !_popped && SunT > .56f) Pop();
            if (_out && SunT > 1.2f) Ash(dt);
            _stem.Clear(); _cloud.Clear(); _eyes.Clear(); _wave.Clear();
            if (T >= 0)
            {
                T += dt;
                if (T < 14) { Wave(); Stem(dt); }
                if (!_gone) Skull(dt);
            }
            _stem.Flush(); _cloud.Flush(); _eyes.Flush(); _wave.Flush();
        }

        /// <summary>The bulb of the sun burns through: a spark, and smoke curling away.</summary>
        void Pop()
        {
            _popped = true;
            var d = _scene.Disc; float k = d.z / 130f;
            _vfx.Sparks(d.x, d.y, 26, 620 * k, 34 * k); _vfx.Embers(d.x, d.y, 16, d.z * .6f, 150 * k, 13 * k);
            _vfx.Word("bzzz", d.x, d.y + d.z * .3f, Mathf.Clamp(78 * k, 46, 130), 5, 1.2f);
            for (int i = 0; i < 9; i++)
            {
                float t = i * .16f, q = d.z * Random.Range(.24f, .42f), ox = Random.Range(-.3f, .3f) * d.z;
                _vfx.Later(t, () => _vfx.Smoke(d.x + ox, d.y + d.z * .5f, q, Random.Range(-14f, 14f), 85 * k, 1.7f));
            }
        }

        /// <summary>As long as it is dark glowing ash keeps coming down.</summary>
        void Ash(float dt)
        {
            var v = _vfx.View;
            for (_ashT += dt * 16; _ashT > 1; _ashT--) _vfx.Ash(Random.Range(v.xMin, v.xMax), Random.Range(v.yMin + v.height * .25f, v.yMax + 20), Random.Range(4f, 9f) * Mathf.Clamp(v.height / 620f, .8f, 1.9f));
        }

        void Skull(float dt)
        {
            float t = T, x = At.x, y = At.y;
            if (t > Hangs) { FallApart(); return; }
            // Out of the light it jumps, one size too big, and settles.
            float k = t < .16f ? 0 : t < .34f ? Mathf.Lerp(.35f, 1.2f, (t - .16f) / .18f) : t < .5f ? Mathf.Lerp(1.2f, 1, (t - .34f) / .16f) : 1 + .012f * Mathf.Sin(t * 1.9f) + (t - .5f) * .008f;
            if (t > Cools && t < Cools + .2f) k *= 1 + .07f * Mathf.Sin((t - Cools) / .2f * Mathf.PI);
            if (k <= 0) return;
            k *= Size;
            // It laughs: head back, the jaw going up and down.
            float laugh = Mathf.Clamp01((t - .5f) * 5) * Mathf.Clamp01((3.1f - t) * 1.6f), ha = Mathf.Abs(Mathf.Sin(t * 11.3f));
            float open = 7 + 46 * laugh * ha + 9 * Mathf.Sin(t * 1.3f) * (1 - laugh), deg = Mathf.Sin(t * .8f) * 1.6f + laugh * (3.4f * Mathf.Sin(t * 5.65f)), up = laugh * ha * 12;
            int s = t < Cools ? 0 : 1;
            if (s == 1 && !_cold) { _cold = true; Cool(k); }
            var body = M2.At(x + 5 * Mathf.Sin(t * .7f), y + up, deg, k, k);
            _cloud.Add(_jaw[s], body * M2.At(0, -open, -deg * .5f, 1, 1), White32);
            _cloud.Add(_top[s], body, White32);
            if (s == 1)
            {
                float beat = 1 + .16f * Mathf.Sin(t * 7) + .3f * Mathf.Clamp01(1 - (t - Cools) * 2);
                for (int i = -1; i <= 1; i += 2)
                {
                    var e = body.Mul(i * 84, 0); float r = k * beat;
                    _eyes.Add(_disc, e.x, e.y, 0, 62 * r, 52 * r, Comic.Red); _eyes.Add(_disc, e.x, e.y, 0, 42 * r, 35 * r, Hot); _eyes.Add(_disc, e.x, e.y, 0, 21 * r, 18 * r, Glow);
                    _light.Add(e, 210 * k, EyeC, 1.1f);
                }
            }
            _light.Add(At + new Vector2(0, -40), (s == 0 ? 900 : 430) * k, FireC, s == 0 ? 1.5f : .62f);
            // Smoke rolls off its edges, fire drips from its chin.
            for (_puffT += dt * (s == 0 ? 30 : 11); _puffT > 1; _puffT--)
            {
                float a = Random.Range(-.5f, 3.64f), r = k * 235;
                _vfx.Smoke(x + Mathf.Cos(a) * r, y + 40 * k + Mathf.Sin(a) * r * .9f, Random.Range(34f, 62f) * k, Mathf.Cos(a) * 60, Mathf.Sin(a) * 40 + 18, 1.1f);
                if (Random.value < .6f) _vfx.Embers(x + Random.Range(-130f, 130f) * k, y - Random.Range(150f, 260f) * k, 1, 10, 80, 15);
            }
        }

        /// <summary>The fire goes in and the smoke comes out.</summary>
        void Cool(float k)
        {
            for (int i = 0; i < 20; i++)
            {
                float a = i * .314f, r = 220 * k;
                _vfx.Smoke(At.x + Mathf.Cos(a) * r, At.y + 30 + Mathf.Sin(a) * r * .95f, Random.Range(50f, 84f) * k, Mathf.Cos(a) * 130, Mathf.Sin(a) * 110, 1.2f);
            }
            _vfx.Embers(At.x, At.y, 24, 250 * k, 240, 16);
        }

        void FallApart()
        {
            _gone = true;
            for (int i = 0; i < 46; i++)
            {
                float a = i * 2.39996f, r = Mathf.Sqrt((i + .5f) / 46f) * 250 * Size, px = At.x + Mathf.Cos(a) * r, py = At.y + 25 + Mathf.Sin(a) * r * 1.05f;
                _vfx.Smoke(px, py, Random.Range(95f, 150f), Mathf.Cos(a) * 70 + _w.Wind * 9, Mathf.Sin(a) * 50 + 40, Random.Range(.9f, 2f));
            }
            _vfx.Embers(At.x, At.y, 26, 230, 150, 14);
        }

        /// <summary>What the wave has torn off the ground climbs up to the cloud and becomes its stem.</summary>
        void Stem(float dt)
        {
            float meets = WaveFrom + (At.y - _low) / WaveSpeed;
            if (T < meets) return;
            float grow = Mathf.SmoothStep(0, 1, (T - meets) / 1.5f), thin = Mathf.Clamp01((Hangs + 2.6f - T) / 2.4f), end = At.y - 225 * Size, top = Mathf.Lerp(_low, end, grow), tall = Mathf.Clamp01((end - _low) / 420f);
            if (thin <= 0 || top - _low < 20) return;
            const int balls = 28; Color rim = Color.Lerp(Ink, Comic.Red, Dead);
            // Outlines, bodies, and on each of them a lighter side.
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < balls; i++)
                {
                    float u = (i + (T * .9f) % 1f) / balls, y = Mathf.Lerp(_low, top, u); int id = i + balls * 64 - (int)(T * .9f);
                    float wide = (30 + 88 * Mathf.Pow(1 - u, 3) + 40 * Mathf.Pow(u, 4)) * Mathf.Lerp(.6f, 1, tall), r = wide * (.84f + .3f * Mathf.Abs(Mathf.Sin(id * 1.7f))) * thin * Mathf.Clamp01((grow - u * .3f) * 3);
                    float x = At.x + Mathf.Sin(id * 2.4f) * wide * .46f + Mathf.Sin(u * 5 + T * .5f) * 14;
                    if (pass == 0) _stem.Add(_disc, x, y - 4, 0, r * 2 + 15, r * 2 + 15, rim);
                    else if (pass == 1) _stem.Add(_disc, x, y, 0, r * 2, r * 2, Soot);
                    else _stem.Add(_disc, x - r * .22f, y + r * .26f, 0, r * 1.15f, r * 1.05f, Dust32);
                }
        }

        void Wave()
        {
            float r = (T - WaveFrom) * WaveSpeed;
            if (r <= 0 || r > _w.Mask.Width + 300) return;
            Ring(r, Mathf.Lerp(17, 5, r / 2200f)); if (r > 90) Ring(r - 74, Mathf.Lerp(7, 2, r / 2200f));
            for (; _nextPost < _posts.Count && _posts[_nextPost].D < r; _nextPost++)
            {
                var p = _posts[_nextPost]; float s = Mathf.Sign(p.X - At.x);
                if (!_grounded)
                {
                    _grounded = true; _vfx.Shake = Mathf.Max(_vfx.Shake, .85f);
                    _scene.Blast(At.x, p.Y, 420);
                    _vfx.Thud(p.X, p.Y, 340, DustC, .8f);
                }
                _vfx.Puff(p.X, p.Y + 6, Random.Range(44f, 78f), Color.Lerp(DustC, Comic.Cream, Random.Range(.1f, .5f)), s * Random.Range(170f, 330f), Random.Range(20f, 90f), Random.Range(.6f, 1.1f), Vfx.Front, .4f);
            }
        }

        readonly List<Vector2> _circle = new List<Vector2>();
        void Ring(float r, float w)
        {
            _circle.Clear();
            for (int i = 0; i <= 72; i++) { float a = i * Mathf.PI / 36; _circle.Add(At + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            _wave.Path(_white, _circle, w + 7, Ink); _wave.Path(_white, _circle, w, Comic.Cream);
        }
    }
}
