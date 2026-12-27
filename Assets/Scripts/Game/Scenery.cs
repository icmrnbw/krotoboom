using System;
using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Everything that is there for the looks: the printed sky, the ruined city in three layers, columns of
    /// smoke, an airship, water or lava, grass and wrecks on the ground, furniture, lamps and flags in the
    /// buildings; the earth over the moon, bulbs and fireworks over the fair.
    /// </summary>
    public sealed class Scenery
    {
        readonly World _w;
        readonly Transform _root;
        readonly Material _skyMat;
        readonly Transform _sky;
        readonly SpriteMesh _city0, _city1, _front, _lit0, _lit1, _smoke, _ship, _specks, _stars, _waterBack, _waterFront, _shade, _back, _grass, _fore, _litFront, _globe, _bulbs, _wisps;
        readonly Spr _disc = Comic.Get("disc"), _ember = Comic.Get("ember");
        readonly float _ground;
        Vector2 _drift;
        readonly bool _noCity;
        readonly GameMap _map;
        bool Fair => _map.Horizon == "front_fair";
        static readonly Color32 White = SpriteMesh.White;

        /// <summary>Colours of the place by day.</summary>
        public Palette Day = Palette.City;
        /// <summary>Colours right now.</summary>
        public Palette Now = Palette.City;
        public float Night, Dusk, Rain, Fog, Snow;
        /// <summary>Lightning: for a blink the sky is paper and the city is ink, 0..1.</summary>
        public float Flash;
        /// <summary>The sun has burnt out, 0..1; how far it stands beside its usual place, in parts of the picture.</summary>
        public float Dead, Aside;
        /// <summary>Where the sun or the moon is in the world right now, and its radius, seen or not.</summary>
        public Vector3 Disc;
        /// <summary>Where the moon stands: x, y and radius in the world; radius 0 by day.</summary>
        public Vector3 Moon;

        public Scenery(World w, Transform parent, GameMap map, Palette day, int seed)
        {
            _w = w; _map = map; _ground = map.Ground; Day = Now = day; _noCity = !map.City;
            _root = new GameObject("Scenery").transform; _root.SetParent(parent, false);
            _skyMat = Comic.NewMaterial("ComicSky");
            _sky = ScreenQuad("Sky", _root, _skyMat, Order.Sky);
            _stars = New("Stars", "fx", Order.Sky + 1);
            string far = map.Sky ? map.Horizon : "city0";
            _city0 = New("City far", far, Order.City0); _lit0 = New("Windows far", far + "_lit", Order.City0 + 0);
            _smoke = New("Smoke columns", "fx", Order.Smoke);
            _ship = New("Airship", "airship", Order.Airship);
            _city1 = New("City near", "city1", Order.City1); _lit1 = New("Windows near", "city1_lit", Order.City1 + 0);
            _front = New("Horizon", map.Horizon, Order.Front);
            if (Fair || map.Sky) _litFront = New("Lights far", map.Horizon + "_lit", Order.Front + 0);
            if (map.Sky) _wisps = New("Wisps", "world", Order.Shade - 1);
            _globe = New("Earth", "world", Order.Sky + 2); _bulbs = New("Bulbs", "fx", Order.Things + 0);
            _specks = New("Ash", "specks", Order.Specks);
            string sea = map.Lava ? "water_lava" : map.Sky ? "water_sky" : "water";
            _waterBack = New("Water back", sea, Order.Shade - 2); _waterFront = New("Water front", sea, Order.Water);
            _shade = New("Shade", "world", Order.Shade); _back = New("Furniture", "world", Order.PropsBack); _grass = New("Grass", "world", Order.Grass); _fore = New("Things in front", "world", Order.PropsFront);
            foreach (var lit in new[] { _lit0, _lit1, _litFront }) if (lit != null) lit.Go.transform.localPosition = new Vector3(0, 0, -.01f);    // same order as its walls: a hair nearer
            _rnd = new System.Random(seed);
            for (int i = 0; i < 90; i++) _starAt.Add(new Vector3((float)_rnd.NextDouble(), Mathf.Sqrt((float)_rnd.NextDouble()), (float)_rnd.NextDouble()));
            Plant();
            Furnish();
            if (Fair) HangBulbs();
            if (map.Sky) Beacons();
        }

        SpriteMesh New(string name, string tex, int order) => new SpriteMesh(name, _root, Comic.Mat(tex), order);
        readonly System.Random _rnd;
        float Rnd(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);

        /// <summary>A quad over the whole screen with uv 0..1; Place() keeps it there.</summary>
        public static Transform ScreenQuad(string name, Transform parent, Material mat, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var m = new Mesh { hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.sortingOrder = order;
            return go.transform;
        }
        public static void Place(Transform quad, Camera cam)
        {
            var p = cam.transform.position; float h = cam.orthographicSize;
            quad.position = new Vector3(p.x, p.y, 0); quad.localScale = new Vector3(h * cam.aspect, h, 1);
        }

        public void Destroy()
        {
            foreach (var m in new[] { _city0, _city1, _front, _lit0, _lit1, _smoke, _ship, _specks, _stars, _waterBack, _waterFront, _shade, _back, _grass, _fore, _litFront, _globe, _bulbs, _wisps }) m?.Destroy();
            UnityEngine.Object.Destroy(_skyMat);
        }

        // ---------------- far away ----------------

        readonly List<Vector3> _starAt = new List<Vector3>();
        Rect _view;

        /// <summary>View of the camera with a margin.</summary>
        public Rect View => _view;

        public void Update(float dt, Camera cam, Vector2 at)
        {
            float t = Time.time, h = cam.orthographicSize, w = h * cam.aspect;
            var cp = (Vector2)cam.transform.position;
            _view = new Rect(cp.x - w - 40, cp.y - h - 40, w * 2 + 80, h * 2 + 80);
            Now = Palette.At(Day, Dusk, Night, Rain, Fog, Snow, Dead);
            Glows.Clear();
            if (Flash > 0)
            {
                Now.Low = Color.Lerp(Now.Low, Comic.Cream, Flash); Now.High = Color.Lerp(Now.High, Comic.Cream, Flash * .9f);
                Now.City0 = Color.Lerp(Now.City0, Comic.Ink, Flash * .7f); Now.City1 = Color.Lerp(Now.City1, Comic.Ink, Flash); Now.Front = Color.Lerp(Now.Front, Comic.Ink, Flash);
            }

            Place(_sky, cam);
            float W = _w.Mask.Width, ax = at.x - W * .5f, ay = at.y - _ground - 187;
            _skyMat.SetColor("_Low", Now.Low); _skyMat.SetColor("_High", Now.High);
            var dc = Now.Disc; dc.a = Now.DiscA; _skyMat.SetColor("_DiscColor", dc);
            float s0 = Mathf.Pow(h / 383f, .35f);
            var disc = new Vector4(.5f - ax / (W + 2000) * .5f + Aside, .5f - ay / 4200f + Now.Moon * .16f, Now.DiscR / Mathf.Max(.8f, s0) * 1.05f, Now.Moon * (1 - Dead));
            if (_map.Space) { var e = EarthAt(at, ay, w, h); disc = new Vector4(.5f + (e.x - cp.x) / (2 * w), .5f + (e.y - cp.y) / (2 * h), e.z / (2 * h), 0); }
            _skyMat.SetVector("_Disc", disc);
            _skyMat.SetColor("_Corona", Comic.A(Comic.Red, Dead * (.86f + .09f * Mathf.Sin(t * 2.1f) + .05f * Mathf.Sin(t * 5.3f))));
            Disc = new Vector3(cp.x + (disc.x * 2 - 1) * w, cp.y + (disc.y * 2 - 1) * h, disc.z * 2 * h);
            Moon = Now.Moon > .1f && Now.DiscA > .2f && Dead < .5f ? Disc : Vector3.zero;
            _skyMat.SetVector("_Shape", new Vector4(.18f - ay / 5200f, 1.0f - ay / 9000f, 118, cam.aspect));

            Stars(cp, w, h, t);
            float s = Mathf.Pow(h / 383f, .6f), sf = Mathf.Pow(h / 383f, .75f);
            _city0.Clear(); _city1.Clear(); _lit0.Clear(); _lit1.Clear(); _front.Clear(); _litFront?.Clear();
            if (!_noCity)
            {
                Band(_city0, _lit0, at, ay, .86f, 12, s, 120, Now.City0);
                Band(_city1, _lit1, at, ay, .72f, -10, s * .97f, 110, Now.City1);
            }
            if (_map.Sky)
            {   // the same towers twice: small ones in the haze, big ones before them
                Band(_city0, _lit0, at, ay, .84f, 30, s * .62f, 120, Color.Lerp(Now.City0, Now.Low, .5f), .847f);
                Band(_front, _litFront, at, ay, .66f, -58, sf * 1.1f, 70, Now.City0, .847f);
            }
            else Band(_front, _litFront, at, ay, .58f, -26, sf, 70, Now.Front);
            _city0.Flush(); _city1.Flush(); _lit0.Flush(); _lit1.Flush(); _front.Flush(); _litFront?.Flush();
            Smoke(at, ay, t, s);
            Globe(at, ay, w, h, t);
            if (Fair) Salute(dt, at, ay, s);
            Airship(at, ay, t, s);

            // Ash drifts down in front of the city; it stays fine when the camera comes close.
            _specks.Clear();
            _drift += dt * new Vector2(-_w.Wind * 5f, 9f) / 512f;
            float grain = 512f * Mathf.Clamp(h / 300f, .62f, 1.5f), u0 = (at.x * .6f) / 512f + _drift.x - _view.width * .5f / grain, v0 = (at.y * .6f) / 512f + _drift.y - _view.height * .5f / grain;
            if (!_map.Space) _specks.Rect(_view.xMin, _view.yMin, _view.xMax, _view.yMax, u0, v0, u0 + _view.width / grain, v0 + _view.height / grain, Color.Lerp(new Color(1, 1, 1, _noCity ? .7f : 1), Color.Lerp(new Color(.62f, .68f, .92f, _noCity ? .5f : .75f), new Color(1, .62f, .48f, 1), Dead), Night));
            _specks.Flush();

            if (_map.Sky) Clouds(dt, t, at, ay); else Water(t);
            Ground(dt, t);
            Rooms(dt, t);
            if (_map.Sky) Blink(t); else Bulbs(t);
        }

        /// <summary>Where a layer of the panorama begins that moves along with a part k of the camera.</summary>
        float Far(Vector2 at, float k) => (at.x - _map.Side) * k + _map.Side + 311;

        /// <summary>One layer of the panorama: repeats sideways, solid below. c: what the plain part of the picture, drawn in this shade of white, looks like.</summary>
        void Band(SpriteMesh m, SpriteMesh lit, Vector2 at, float ay, float k, float d, float s, float line, Color c, float white = .66f)
        {
            const float period = 2560f, tall = 420f;
            float baseY = _ground + d + ay * k, y0 = baseY - line * s, y1 = y0 + tall * s, off = Far(at, k);
            if (y0 > _view.yMax) y1 = y0;
            Color32 tint = new Color(Mathf.Min(1, c.r / white), Mathf.Min(1, c.g / white), Mathf.Min(1, c.b / white), 1);
            float u0 = (_view.xMin - off) / (period * s), u1 = (_view.xMax - off) / (period * s);
            m.Rect(_view.xMin, y0, _view.xMax, y1, u0, 0, u1, Comic.BandV, tint);
            if (y0 > _view.yMin) m.Rect(_view.xMin, _view.yMin - 10, _view.xMax, y0 + .5f, 0, .004f, 0, .004f, tint);
            float glow = Mathf.Clamp01(Night * 1.5f - .15f);
            if (lit != null && glow > .02f) lit.Rect(_view.xMin, y0, _view.xMax, y1, u0, 0, u1, Comic.BandV, new Color(1, 1, 1, glow));
        }

        void Stars(Vector2 cp, float w, float h, float t)
        {
            _stars.Clear();
            float a = _map.Space ? 1.15f * (1 - .55f * Dead) : Night * (1 - Rain) * (1 - Fog) * (1 - Dead);
            if (a > .05f)
                for (int i = 0; i < _starAt.Count; i++)
                {
                    var p = _starAt[i];
                    float k = h * (.008f + .012f * p.z) * a * (_map.Space ? 1 : .75f + .35f * Mathf.Sin(t * (1.3f + p.z * 3) + i));
                    _stars.Add(_ember, cp.x + (p.x * 2 - 1) * w, cp.y + (p.y * 1.25f - .25f) * h, 45, k, k, _map.Space ? Comic.Cream : Now.Disc);
                }
            if (!Fair) _stars.Flush();                  // the rockets come on top
        }

        static readonly float[][] Columns = { new[] { 180f, 1f, 1.1f }, new[] { 940f, .62f, -.5f }, new[] { 1380f, .85f, .7f }, new[] { 2080f, .7f, 1.4f } };

        /// <summary>Black columns rising over the ruins: balls of ink climbing one after another.</summary>
        void Smoke(Vector2 at, float ay, float t, float s)
        {
            _smoke.Clear();
            if (_map.CraterX > 0) Plume(t);
            if (_noCity) { _smoke.Flush(); return; }
            const float k = .86f, period = 2560f;
            float baseY = _ground + 12 + ay * k, off = Far(at, k);
            Color32 c = Color.Lerp(Comic.Ink, Now.City1, .12f + .3f * Fog);
            for (int n = Mathf.FloorToInt((_view.xMin - off) / (period * s)) - 1; n <= (_view.xMax - off) / (period * s) + 1; n++)
                foreach (var q in Columns)
                {
                    float x = off + (q[0] + n * period) * s, big = q[1] * s;
                    if (x < _view.xMin - 420 * s || x > _view.xMax + 420 * s) continue;
                    const int balls = 26;
                    float lean = q[2] * 60 + _w.Wind * 22;
                    for (int i = balls - 1; i >= 0; i--)
                    {
                        float u = (i + (t * .32f + q[0]) % 1f) / balls;
                        float y = baseY + (70 + 620 * u) * big, px = x + (lean * u * u + Mathf.Sin(u * 9 + q[0] + t * .25f) * 16 * u) * big;
                        float r = Mathf.Lerp(13, 66, Mathf.Pow(u, .85f)) * big * (u > .9f ? 1 - (u - .9f) * 10 : 1) * (1 + .12f * Mathf.Sin(i * 2.4f + q[0]));
                        _smoke.Add(_disc, px, y, 0, r * 2, r * 2, c);
                    }
                }
            _smoke.Flush();
        }

        /// <summary>What the volcano breathes: a black column out of its mouth, red from below.</summary>
        void Plume(float t)
        {
            float x = _map.CraterX, y = _map.CraterY - 34;
            if (x < _view.xMin - 700 || x > _view.xMax + 700) return;
            const int balls = 30;
            Color32 ink = Color.Lerp(Comic.Ink, Now.High, .12f);
            for (int i = balls - 1; i >= 0; i--)
            {
                float u = (i + (t * .55f) % 1f) / balls, up = 900 * Mathf.Pow(u, .9f), r = Mathf.Lerp(34, 150, Mathf.Pow(u, .8f)) * (u > .88f ? 1 - (u - .88f) * 8.3f : 1);
                int id = i + balls * 64 - (int)(t * .55f);              // every ball keeps its own shape on the way up
                float px = x + Mathf.Sin(u * 8 + t * .3f) * 26 * u + (30 + _w.Wind * 26) * u * u + Mathf.Sin(id * 2.4f) * r * .30f;
                r *= .86f + .26f * Mathf.Abs(Mathf.Sin(id * 1.7f));
                if (u < .22f) _smoke.Add(_disc, px, y + up - r * .10f, 0, r * 2.16f, r * 2.16f, Color.Lerp(LavaRed, ink, u / .22f));
                _smoke.Add(_disc, px, y + up, 0, r * 2, r * 2, ink);
            }
            float g = 1 + .08f * Mathf.Sin(t * 5) + .05f * Mathf.Sin(t * 13);
            _smoke.Add(_disc, x, y - 6, 0, 170 * g, 92 * g, LavaRed); _smoke.Add(_disc, x, y - 14, 0, 124 * g, 66 * g, LavaHot); _smoke.Add(_disc, x, y - 20, 0, 74 * g, 40 * g, Comic.Yellow);
            Glows.Add(new Glow { At = new Vector2(x, y + 20), R = 330 * g, C = LavaHot, I = 1.4f });
        }
        static readonly Color LavaRed = Comic.Hex("c8361c"), LavaHot = Comic.Hex("f0972e");

        // ---------------- the earth, the fireworks ----------------

        /// <summary>A steady light of the place, for the night.</summary>
        public struct Glow { public Vector2 At; public float R, I; public Color C; }
        public readonly List<Glow> Glows = new List<Glow>();

        /// <summary>Where the earth hangs over the moon, and its radius.</summary>
        Vector3 EarthAt(Vector2 at, float ay, float w, float h)
        {
            float W = _w.Mask.Width; var c = _view.center;
            return new Vector3(c.x + w * (.50f - (at.x - W * .5f) / (W + 1500) * .7f + Aside * 2), c.y + h * (.42f - ay / 4200f), h * .30f);
        }

        void Globe(Vector2 at, float ay, float w, float h, float t)
        {
            _globe.Clear();
            if (_map.Space)
            {
                var e = EarthAt(at, ay, w, h); float r = e.z / 50f;
                _globe.Add(_earth, e.x, e.y, -14 + t * .12f, r, r, Color.Lerp(Color.white, new Color(.15f, .11f, .13f), Dead));    // switched off it is a dark ball
            }
            _globe.Flush();
        }
        readonly Spr _earth = Comic.Get("earth"), _spark = Comic.Get("spark"), _ring = Comic.Get("ring");

        sealed class Rocket { public float X, Y, Y0, Rise, T, Size, Turn; public int Kind; public Color A, B; public bool Burst; }
        readonly List<Rocket> _rockets = new List<Rocket>();
        float _nextRocket = 1;
        /// <summary>How loud each rocket was that has just burst.</summary>
        public readonly List<float> Bangs = new List<float>();
        static readonly Color[] Dyes = { Comic.Hex("ff5a4a"), Comic.Hex("ffd16e"), Comic.Hex("7fe07a"), Comic.Hex("6fc8ff"), Comic.Hex("d98cff"), Comic.Hex("ff9a3c"), Comic.Hex("f4e6c4") };

        /// <summary>Rockets climb from behind the tents and burst into balls, palms and rings of sparks.</summary>
        void Salute(float dt, Vector2 at, float ay, float s)
        {
            const float k = .66f;
            float ox = at.x * k, oy = _ground + 60 + ay * k;
            if ((_nextRocket -= dt) <= 0)
            {
                bool many = _rnd.Next(5) == 0;
                _nextRocket = Rnd(.8f, 2.4f);
                for (int i = many ? 4 : 1; i > 0; i--)
                {
                    int a = _rnd.Next(Dyes.Length);
                    _rockets.Add(new Rocket { X = _view.center.x - ox + Rnd(-.5f, .5f) * _view.width, Y0 = 0, Rise = Rnd(330, 620) * s, T = many ? -Rnd(0, .7f) : 0, Size = Rnd(150, 270) * s, Turn = Rnd(0, 360), Kind = _rnd.Next(4), A = Dyes[a], B = Dyes[(a + 1 + _rnd.Next(Dyes.Length - 1)) % Dyes.Length] });
                }
            }
            for (int n = _rockets.Count - 1; n >= 0; n--)
            {
                var r = _rockets[n]; r.T += dt;
                if (r.T < 0) continue;
                const float climb = 1.05f, glow = 1.9f;
                float x = ox + r.X, top = oy + r.Rise;
                if (r.T < climb)
                {
                    float u = r.T / climb, e = 1 - (1 - u) * (1 - u), y = oy + r.Rise * e, wob = Mathf.Sin(r.T * 21 + r.Turn) * 3;
                    for (int i = 0; i < 7; i++) { float q = Mathf.Max(0, e - i * .022f), z = (9 - i) * .9f * s * (1 - u * .4f); _stars.Add(_ember, x + wob * q, oy + r.Rise * q, 45, z, z, i < 2 ? Comic.Cream : Comic.Orange); }
                    continue;
                }
                if (!r.Burst) { r.Burst = true; Bangs.Add(r.Size / (170 * s)); }
                float v = (r.T - climb) / glow;
                if (v >= 1) { _rockets.RemoveAt(n); continue; }
                float far = 1 - Mathf.Exp(-v * 5.5f), sag = 150 * s * v * v, end = v < .55f ? 1 : 1 - (v - .55f) / .45f;
                Glows.Add(new Glow { At = new Vector2(x, top), R = r.Size * 2.4f, C = r.A, I = 1.1f * end * end });
                if (v < .1f)                // the flash: a few long rays that shrink at once
                {
                    float q = 1 - v / .1f, z = r.Size * (.16f + .2f * q);
                    for (int i = 0; i < 8; i++) { float a = r.Turn + i * 45, l = r.Size * (i % 2 == 0 ? .62f : .4f) * q; _stars.Add(_spark, x + Mathf.Cos(a * Mathf.Deg2Rad) * l * .5f, top + Mathf.Sin(a * Mathf.Deg2Rad) * l * .5f, a, l, z * .3f, Comic.Cream); }
                    _stars.Add(_disc, x, top, 0, z, z, Comic.Cream);
                }
                int rays = r.Kind == 1 ? 14 : 30;
                for (int i = 0; i < rays; i++)
                {
                    float a = (r.Turn + i * 360f / rays) * Mathf.Deg2Rad, cx = Mathf.Cos(a), cy = Mathf.Sin(a) * (r.Kind == 2 ? .42f : 1);
                    var c = i % 2 == 0 ? r.A : r.B;
                    if (r.Kind == 1)            // a palm: thick arms that bend down
                        for (int j = 0; j < 7; j++) { float q = far * (1 - j * .11f), z = (24 - j * 2.2f) * s * end; _stars.Add(_ember, x + cx * r.Size * 1.15f * q, top + cy * r.Size * q - sag * 1.6f * q * q, 45, z, z, j == 0 ? Comic.Cream : r.A); }
                    else
                        for (int j = r.Kind == 0 ? 1 : 0; j >= 0; j--)
                        {
                            float q = far * r.Size * (j == 0 ? 1 : .56f) * (r.Kind == 3 && i % 2 == 0 ? .7f : 1), z = (j == 0 ? 21 : 15) * s * end * (v > .4f ? .75f + .5f * Mathf.Sin(r.T * 40 + i * 5) : 1);
                            _stars.Add(_spark, x + cx * q * .9f, top + cy * q * .9f - sag, a * Mathf.Rad2Deg, z * 2.6f * (1 - v * .7f), z * .8f, j == 0 ? c : r.B);
                            _stars.Add(_ember, x + cx * q, top + cy * q - sag, 45, z, z, j == 0 ? c : Comic.Cream);
                        }
                }
            }
            _stars.Flush();
        }

        void Airship(Vector2 at, float ay, float t, float s)
        {
            _ship.Clear();
            if (!_noCity || Fair || _map.Sky)
            {
                const float k = .9f;
                float lap = 5200 * s, x = at.x * k + _w.Mask.Width * (1 - k) * .5f + ((t * 9 * s + 900) % lap) - lap * .5f, y = _ground + 330 * s + ay * k + Mathf.Sin(t * .3f) * 8;
                float hw = 105 * s, hh = 41 * s;
                Color c = Color.Lerp(Now.High, Comic.Ink, .22f); c = new Color(Mathf.Min(1, c.r / .66f), Mathf.Min(1, c.g / .66f), Mathf.Min(1, c.b / .66f), 1);
                _ship.Rect(x - hw, y - hh, x + hw, y + hh, Comic.ShipU, 0, 0, Comic.ShipV, c);
            }
            _ship.Flush();
        }

        void Water(float t)
        {
            _waterBack.Clear(); _waterFront.Clear();
            Color tint = _map.Lava ? Color.Lerp(Color.white, Comic.Hex("ffd9a0"), .5f + .5f * Mathf.Sin(t * 1.7f)) : Now.Water;
            float L = _w.WaterLevel, y0 = L - 50 + Mathf.Sin(t * 1.2f) * 2.4f, x0 = _view.xMin, x1 = _view.xMax;
            if (L + 30 > _view.yMin)
            {
                Color back = _map.Lava ? Comic.Hex("b5a39c") : Color.Lerp(Now.Water, Now.Low, .25f);
                float u = t * (_map.Lava ? 5 : 13) / 256f;
                _waterBack.Rect(x0, y0 + 9 - Mathf.Sin(t * .9f) * 2, x1, y0 + 73 - Mathf.Sin(t * .9f) * 2, x0 / 256f - u * .7f + .37f, 0, x1 / 256f - u * .7f + .37f, 1, back);
                _waterFront.Rect(x0, y0, x1, y0 + 64, x0 / 256f + u, 0, x1 / 256f + u, 1, tint);
                if (y0 > _view.yMin)
                {
                    // Deeper down the same waves, slower and sparser, then plain black.
                    float d = Mathf.Min(y0 - _view.yMin, 50);
                    _waterFront.Rect(x0, y0 - d, x1, y0 + .5f, x0 / 330f - u * .5f, .5f * (1 - d / 50f), x1 / 330f - u * .5f, .5f, tint);
                    if (y0 - d > _view.yMin) _waterFront.Rect(x0, _view.yMin - 10, x1, y0 - d + .5f, 0, .004f, 0, .004f, tint);
                }
            }
            if (_map.Lava && Night + Dusk > .05f && L > _view.yMin - 200)
                for (float x = Mathf.Floor(x0 / 190) * 190; x < x1 + 190; x += 190) Glows.Add(new Glow { At = new Vector2(x, L - 10), R = 250, C = LavaHot, I = .8f + .1f * Mathf.Sin(t * 2 + x) });
            _waterBack.Flush(); _waterFront.Flush();
        }

        // ---------------- above the clouds ----------------

        /// <summary>One bank of the sea of clouds: its crest at this height, solid below. k: how much of the camera's way it goes along with.</summary>
        void Bank(SpriteMesh m, Vector2 at, float crest, float s, float k, float drift, Color c)
        {
            float wide = 512 * s, y0 = crest - 100 * s, off = Far(at, k) + drift;
            if (crest + 28 * s < _view.yMin) { m.Rect(_view.xMin, _view.yMin - 10, _view.xMax, Mathf.Max(_view.yMin - 10, y0), 0, .01f, 0, .01f, c); return; }
            if (y0 > _view.yMax) return;
            m.Rect(_view.xMin, y0, _view.xMax, y0 + 128 * s, (_view.xMin - off) / wide, 0, (_view.xMax - off) / wide, 1, c);
            if (y0 > _view.yMin) m.Rect(_view.xMin, _view.yMin - 10, _view.xMax, y0 + .5f, 0, .01f, 0, .01f, c);
        }

        readonly Spr[] _wisp = new Spr[2];
        /// <summary>Clouds from the horizon to right before our eyes, and small ones that the wind carries past the cranes.</summary>
        void Clouds(float dt, float t, Vector2 at, float ay)
        {
            _waterBack.Clear(); _waterFront.Clear(); _wisps.Clear();
            _blown += dt * (9 + _w.Wind * 11);
            float L = _w.WaterLevel;
            Color near = Color.Lerp(Now.Water, Now.Low, .16f + .3f * Dusk), far = Color.Lerp(near, Now.City0, .75f);
            near.a = far.a = 1;
            Bank(_waterBack, at, L + 150 + ay * .30f, .72f, .36f, _blown * .5f + 90, Color.Lerp(far, near, .1f));
            Bank(_waterBack, at, L + 92 + ay * .12f + 3 * Mathf.Sin(t * .31f), 1.05f, .16f, _blown * .8f + 400, Color.Lerp(far, near, .5f));
            Bank(_waterFront, at, L + 46 + 4 * Mathf.Sin(t * .37f + 1), 1.35f, 0, _blown * 1.1f, Color.Lerp(far, near, .85f));
            Bank(_waterFront, at, L - 34 - ay * .06f + 5 * Mathf.Sin(t * .29f + 2), 1.8f, -.12f, _blown * 1.6f + 700, near);
            _waterBack.Flush(); _waterFront.Flush();
            for (int i = 0; i < 7; i++)
            {
                float k = .55f - i % 3 * .16f, z = (.62f + i % 3 * .24f) * (1 + .13f * Mathf.Sin(i * 5)), span = _w.Mask.Width + 1400;
                float x = Far(at, k) + Mathf.Repeat(i * 733 + _blown * (1.2f + i % 3 * .5f), span) - 900, y = _ground + 190 + i * 397 % 900 + ay * k * .5f + 5 * Mathf.Sin(t * .4f + i);
                if (x < _view.xMin - 140 || x > _view.xMax + 140 || y < _view.yMin - 60 || y > _view.yMax + 60) continue;
                _wisps.Add(_wisp[i % 2] ??= Comic.Get("wisp" + i % 2), x, y, 0, i % 4 < 2 ? z : -z, z, Color.Lerp(far, near, .2f + i % 3 * .3f));
            }
            _wisps.Flush();
        }
        float _blown;

        /// <summary>Red lamps on the tips of the cranes, so that no airship runs into them.</summary>
        void Beacons()
        {
            foreach (var hub in _w.Blocks)
            {
                if (hub.Pic != "slew") continue;
                Block top = null, left = null, right = null;
                foreach (var b in _w.Blocks)
                {
                    if (Mathf.Abs(b.X - hub.X) > 1000 || b.Sway > 0) continue;
                    if (b.Pic == null && b.Mat == Mat.Steel && Mathf.Abs(b.X - hub.X) < 40 && (top == null || b.Y > top.Y)) top = b;
                    if (b.Pic != "arm") continue;
                    if (left == null || b.X < left.X) left = b;
                    if (right == null || b.X > right.X) right = b;
                }
                foreach (var b in new[] { top, left, right })
                {
                    if (b == null) continue;
                    int at = 0; float best = float.MinValue;
                    for (int i = 0; i < b.Verts.Length; i++) { b.World(i, out float x, out float y); float q = y + (b == left ? -x * .1f : b == right ? x * .1f : 0); if (q > best) { best = q; at = i; } }
                    _bulbAt.Add(new Bulb { B = b, X = b.Verts[at].x, Y = b.Verts[at].y + (b == top ? 1 : 3), N = _bulbAt.Count });
                }
            }
        }

        void Blink(float t)
        {
            _bulbs.Clear();
            for (int i = _bulbAt.Count - 1; i >= 0; i--)
            {
                var q = _bulbAt[i]; var b = q.B;
                if (b.Broken) { _bulbAt.RemoveAt(i); continue; }
                float x = b.X + q.X * b.C - q.Y * b.S, y = b.Y + q.X * b.S + q.Y * b.C;
                bool on = Mathf.Repeat(t * .62f + q.N * .37f, 1) < .3f;
                if (on) Glows.Add(new Glow { At = new Vector2(x, y), R = 130, C = Comic.Red, I = 1f });
                if (x < _view.xMin || x > _view.xMax || y < _view.yMin || y > _view.yMax) continue;
                _bulbs.Add(_disc, x, y, 0, 12, 12, Comic.Ink); _bulbs.Add(_disc, x, y, 0, 8.6f, 8.6f, on ? Comic.Hex("ff5a42") : Comic.Hex("6d1c18"));
                if (on) _bulbs.Add(_disc, x - 1, y + 1.2f, 0, 3.6f, 3.6f, Comic.Cream);
            }
            _bulbs.Flush();
        }

        // ---------------- on the ground ----------------

        sealed class Root { public Spr S; public int X, Y; public float K, Flip, Phase, Sway, Bend, BendV, Tilt; public bool Front, Tuft; }
        readonly List<Root> _roots = new List<Root>();

        int Top(int x)
        {
            var m = _w.Mask;
            int y = m.Height - 1;
            while (y > 0 && !m.Solid(x, y)) y -= 6;
            y = Mathf.Min(m.Height - 1, y + 6);
            while (y > 0 && !m.Solid(x, y)) y--;
            return y;
        }

        void Plant()
        {
            var m = _w.Mask;
            var grass = Comic.Set("grass", 4);
            string[] wrecks = { "prop_tree1", "prop_tree2", "prop_tree3", "prop_hedgehog", "prop_hedgehog", "prop_wire", "prop_wire", "prop_coil", "prop_bags1", "prop_bags2", "prop_sign", "prop_bomb", "prop_barrel", "prop_crate" };
            if (_map.Space) wrecks = new[] { "prop_hedgehog", "prop_barrel", "prop_crate", "prop_sign", "prop_bomb", "prop_radioset" };
            for (int x = 14; x < m.Width - 14 && !_map.Space; x += (int)Rnd(13, 44))
            {
                int y = Top(x);
                if (y <= _w.WaterLevel + 5 || Mat.Type(m.Get(x, y)) != Mat.Dirt || Mathf.Abs(Top(x + 7) - Top(x - 7)) > 13 || Under(x, y)) continue;
                _roots.Add(new Root { S = grass[_rnd.Next(4)], X = x, Y = y, K = Rnd(.8f, 1.35f), Flip = _rnd.Next(2) * 2 - 1, Phase = Rnd(0, 6.28f), Sway = 6, Tuft = true, Tilt = Slope(x) * .8f });
            }
            float last = -999;
            for (int x = 40; x < m.Width - 40; x += (int)(Rnd(46, 120) * (_map.Space ? 2.4f : 1)))
            {
                int y = Top(x);
                float slope = Slope(x);
                if (y <= _w.WaterLevel + 14 || Mat.Type(m.Get(x, y)) != Mat.Dirt || Mathf.Abs(slope) > 24 || Under(x, y) || x - last < 70) continue;
                string n = wrecks[_rnd.Next(wrecks.Length)];
                bool tree = n.StartsWith("prop_tree"), front = n.StartsWith("prop_bags");
                if (Taken(n) && _rnd.Next(3) > 0) continue;
                last = x;
                _roots.Add(new Root { S = Comic.Get(n), X = x, Y = y, K = tree ? Rnd(.95f, 1.45f) : Rnd(.9f, 1.1f), Flip = _rnd.Next(2) * 2 - 1, Phase = Rnd(0, 6.28f), Sway = tree ? 1.2f : 0, Front = front, Tilt = tree ? slope * .15f : slope });
            }
        }
        bool Taken(string n) { int c = 0; foreach (var r in _roots) if (r.S.Name == n) c++; return c >= 2; }
        float Slope(int x) => Mathf.Atan2(Top(x + 12) - Top(x - 12), 24) * Mathf.Rad2Deg;

        /// <summary>Is this spot inside or right next to a building?</summary>
        bool Under(int x, int y)
        {
            foreach (var b in _w.Blocks) if (Mathf.Abs(b.X - x) < b.Radius * .9f + 16 && b.Y > y - 60 && b.Y < y + 420) return true;
            return false;
        }

        void Ground(float dt, float t)
        {
            _grass.Clear(); _fore.Clear();
            Color32 mud = Color.Lerp(Now.Mud, Color.white, .3f);
            foreach (var r in _roots)
            {
                r.BendV += (-r.Bend * 60 - r.BendV * 5) * dt; r.Bend = Mathf.Clamp(r.Bend + r.BendV * dt, -60, 60);
                if (r.X < _view.xMin - 90 || r.X > _view.xMax + 90 || r.Y < _view.yMin - 160 || r.Y > _view.yMax) continue;
                float a = r.Tilt + r.Bend + r.Sway * (Mathf.Sin(t * 1.9f + r.Phase + r.X * .02f) * .5f - _w.Wind * .14f);
                (r.Front ? _fore : _grass).Add(r.S, r.X, r.Y - (r.Tuft ? 1 : 3), a, r.K * r.Flip, r.K, r.Tuft ? mud : White);
            }
            _grass.Flush(); _fore.Flush();
        }

        /// <summary>Whatever stood on ground that is gone flies apart.</summary>
        public void GroundGone(DirtyRect d, Vfx vfx)
        {
            for (int i = _roots.Count - 1; i >= 0; i--)
            {
                var r = _roots[i];
                if (r.X < d.XMin - 2 || r.X > d.XMax + 2 || r.Y < d.YMin - 3 || r.Y > d.YMax + 3) continue;
                byte v = _w.Mask.Get(r.X, r.Y - 1);
                if (Mat.IsSolid(v) && !(r.Tuft && (v & Mat.Burnt) != 0)) continue;
                if (!r.Tuft)
                {
                    string n = r.S.Name;
                    bool wood = n.StartsWith("prop_tree") || n is "prop_sign" or "prop_crate" or "prop_wire";
                    if (n.StartsWith("prop_bags")) { vfx.Puff(r.X, r.Y + 8, 30, Comic.Hex("c9b588"), 0, 30, .8f); vfx.Chunks(r.X, r.Y + 8, 6, Comic.Hex("c9b588"), 200, 9, 12); }
                    else if (wood) vfx.Splinters(r.X, r.Y + 20 * r.K, 8, Comic.Hex("6a5138"), 260, 24);
                    else vfx.Chunks(r.X, r.Y + 10, 7, Comic.Hex("7d766b"), 240, 10, 12);
                }
                _roots.RemoveAt(i);
            }
        }

        // ---------------- in the buildings ----------------

        sealed class Item { public Spr S; public Spr[] Frames; public Block B, Top; public float X, Y, KX = 1, KY = 1, A, V, Phase; public bool Hangs, Wedge, Flag, Pole, Paper, Torn; }
        readonly List<Item> _items = new List<Item>();
        /// <summary>Lamps that still hang and shine.</summary>
        public readonly List<Vector2> Lamps = new List<Vector2>();

        void Furnish()
        {
            string[] floor = { "prop_table", "prop_stool", "prop_bunk", "prop_stove", "prop_shelf", "prop_radioset", "prop_crate", "prop_ammo", "prop_barrel", "prop_crate" }, site = { "prop_bucket", "prop_tools", "prop_cone", "prop_helmet", "prop_crate", "prop_bucket", "prop_tools" };
            var used = new Dictionary<string, int>();
            // Each team flies its flag on the highest thing around it.
            Block[] roof = new Block[2]; float[] home = new float[2]; var many = new int[2];
            foreach (var m in _w.Moles) { home[m.Team] += m.X; many[m.Team]++; }
            for (int i = 0; i < 2; i++) home[i] /= Mathf.Max(1, many[i]);
            foreach (var b in _w.Blocks)
            {
                if (b.Broken || b.IsStairs || b.IsFoam) continue;
                Bounds(b, out float x0, out float y0, out float x1, out float y1);
                float w = x1 - x0, h = y1 - y0;
                if (Fair && b.Loose) continue;       // the big wheel
                int side = Mathf.Abs(b.X - home[0]) < Mathf.Abs(b.X - home[1]) ? 0 : 1;
                if ((!b.Background || b.Loose || _map.Sky) && b.Holds == 0 && b.Verts.Length <= 4 && Mathf.Abs(b.X - home[side]) < (_map.Sky ? 700 : 480) && (roof[side] == null || y1 > roof[side].Y + roof[side].Radius * .5f)) roof[side] = b;
                if (!b.Background && h >= 90 && w <= 44 && b.Verts.Length == 4) Wedge(b, x0, y0, x1, y1);
                if (b.Layer != BlockLayer.Beam || w < h * 3 || w < 80 || b.Verts.Length != 4) continue;
                bool attic = !Covered(b.X, y1 + 60), hung = b.Sway > 0;         // on a scaffold lies what builders leave behind
                int n = hung ? 1 + _rnd.Next(2) : attic ? 0 : w > 220 ? 1 + _rnd.Next(3) : 1 + _rnd.Next(2);
                float px = x0 + 26;
                for (int i = 0; i < n; i++)
                {
                    string name = hung ? site[_rnd.Next(site.Length)] : floor[_rnd.Next(floor.Length)];
                    used.TryGetValue(name, out int c); if (c > 2) continue; used[name] = c + 1;
                    var s = Comic.Get(name);
                    float x = Rnd(px, Mathf.Min(x1 - 26, px + (w - 50) / n * 1.1f)); px = x + s.W * .7f + 8;
                    if (px > x1 || Wall(x, y1 + 12, s.W * .5f)) continue;
                    _items.Add(new Item { S = s, B = b, X = x - b.X, Y = y1 - b.Y - 1, KX = _rnd.Next(2) * 2 - 1 });
                }
                // A lamp under the ceiling, if there is a room with a floor below.
                if (w > 90 && y0 - Top((int)b.X) > 70 && FloorBelow(b.X + w * .2f, y0 - 60) && _rnd.Next(3) > 0)
                    _items.Add(new Item { S = Comic.Get("prop_lamp"), B = b, X = Rnd(x0 + 36, x1 - 36) - b.X, Y = y0 - b.Y + 1, Hangs = true, Phase = Rnd(0, 6) });
            }
            for (int i = 0; i < 2; i++)
            {
                var b = roof[i];
                if (b == null) continue;
                // The flag stands on the highest corner.
                float bx = b.X, by = float.MinValue;
                for (int j = 0; j < b.Verts.Length; j++) { b.World(j, out float vx, out float vy); if (vy > by + .5f) { by = vy; bx = vx; } }
                if (b.Verts.Length == 4 && !_map.Sky) bx = b.X;
                _items.Add(new Item { S = Comic.Get("prop_pole"), B = b, X = bx - b.X, Y = by - b.Y - 8, Pole = true });
                _items.Add(new Item { S = Comic.Get("red_flag0"), Frames = Comic.Set(i == 0 ? "red_flag" : "blue_flag", 3), B = b, X = bx - b.X, Y = by - b.Y + 44, KX = 1, Flag = true, Phase = i * 1.7f });
            }
        }

        static void Bounds(Block b, out float x0, out float y0, out float x1, out float y1)
        {
            x0 = y0 = float.MaxValue; x1 = y1 = float.MinValue;
            for (int i = 0; i < b.Verts.Length; i++) { b.World(i, out float x, out float y); x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
        }
        bool FloorBelow(float x, float y) { for (float q = y; q > y - 150 && q > _w.WaterLevel; q -= 8) if (_w.SolidAt(x, q)) return true; return false; }
        bool Covered(float x, float y) { for (float q = y; q < y + 130; q += 10) if (_w.SolidAt(x, q)) return true; return false; }
        bool Wall(float x, float y, float r) => _w.SolidAt(x - r, y) || _w.SolidAt(x + r, y) || _w.SolidAt(x, y);

        /// <summary>The black corner of a room behind an outer wall.</summary>
        void Wedge(Block b, float x0, float y0, float x1, float y1)
        {
            float sum = 0; int left = 0, right = 0;
            foreach (var o in _w.Blocks)
            {
                if (o == b || o.IsStairs || o.IsFoam || o.Broken || Mathf.Abs(o.Y - b.Y) > 20 || Mathf.Abs(o.X - b.X) > 470) continue;
                Bounds(o, out float ox0, out float oy0, out float ox1, out float oy1);
                if (oy1 - oy0 < 80 || ox1 - ox0 > 44) continue;
                sum += o.X - b.X; if (o.X < b.X) left++; else right++;
            }
            if (left > 0 == right > 0) return;                  // stands alone or in the middle
            float dir = right > 0 ? 1 : -1;
            // The room is as deep as its ceiling reaches (stairs may pass through it): no shadow stands in the open air.
            float edge = dir > 0 ? x1 : x0, deep = 0;
            for (float d = 24; d <= 300; d += 12) if (_w.SolidAt(edge + dir * d, y1 + 9)) deep = d;
            if (deep < 48) return;
            var top = _w.BlockAt(edge + dir * 24, y1 + 9, 0);
            _items.Add(new Item { S = Comic.Get("shade"), B = b, X = (dir > 0 ? x1 - 2 : x0 + 2) - b.X, Y = y0 - b.Y - 1, KX = dir * Mathf.Min(1, (deep + 4) / 188f), KY = (y1 - y0 + 2) / 128f, Wedge = true, Top = top });
            // Posters hang only where there is a dark back wall to hang them on.
            if (_rnd.Next(5) < 2) _items.Add(new Item { S = Comic.Get("prop_poster" + _rnd.Next(2)), B = b, X = edge + dir * Rnd(34, 62) - b.X, Y = Rnd(2, 22), A = Rnd(-6, 6), Paper = true, Top = top });
        }

        /// <summary>A blast sets the lamps swinging and the grass bowing.</summary>
        public void Blast(float x, float y, float r)
        {
            foreach (var i in _items)
                if (i.Hangs) { float dx = i.B.X + i.X - x, d = Mathf.Sqrt(dx * dx + (i.B.Y - y) * (i.B.Y - y)) + 30; if (d < r * 7) i.V += Mathf.Sign(dx) * Mathf.Min(420, r * 260 / d); }
            foreach (var q in _roots) { float dx = q.X - x, d = Mathf.Sqrt(dx * dx + (q.Y - y) * (q.Y - y)) + 20; if (q.Sway > 0 && d < r * 5) q.BendV -= Mathf.Sign(dx) * Mathf.Min(700, r * 300 / d) * (q.Tuft ? 1 : .15f); }
        }

        void Rooms(float dt, float t)
        {
            _shade.Clear(); _back.Clear(); Lamps.Clear();
            for (int n = _items.Count - 1; n >= 0; n--) if (!Stays(_items[n], dt)) _items.RemoveAt(n);
            foreach (var i in _items)
            {
                var b = i.B; Spot(i, out float x, out float y, out float a);
                if (i.Hangs)
                {
                    i.V += (-(i.A + a) * 38 - i.V * 1.1f + Mathf.Sin(t * 1.3f + i.Phase) * 9 - _w.Wind * 3) * dt; i.A += i.V * dt;
                    i.A = Mathf.Clamp(i.A, -80, 80);
                    if (Mathf.Abs(Mathf.DeltaAngle(0, a)) < 40) Lamps.Add(new Vector2(x, y) + new Vector2(Mathf.Sin(i.A * Mathf.Deg2Rad), -Mathf.Cos(i.A * Mathf.Deg2Rad)) * 21);
                }
                if (x < _view.xMin - 210 || x > _view.xMax + 210 || y < _view.yMin - 150 || y > _view.yMax + 40) continue;
                if (i.Wedge) { if (IsRoom(i)) _shade.Add(i.S, x, y, a, i.KX, i.KY, White); continue; }
                if (i.Flag)
                {
                    float w = Mathf.Abs(_w.Wind), dir = _w.Wind < 0 ? -1 : 1;
                    var s = i.Frames[(int)(t * (4 + w * .7f) + i.Phase) % 3];
                    float droop = Mathf.Lerp(-34, 4, Mathf.Clamp01(w / 6f)) + Mathf.Sin(t * 3 + i.Phase) * 3;
                    _back.Add(s, x, y, a + droop * dir, dir, 1, White);
                    continue;
                }
                _back.Add(i.S, x, y, a + (i.Hangs || i.Paper ? i.A : 0), i.KX, i.KY, White);
            }
            _shade.Flush(); _back.Flush();
        }

        /// <summary>Where a thing is now: it moves with its block, a torn poster flies on its own.</summary>
        static void Spot(Item i, out float x, out float y, out float a)
        {
            var b = i.B;
            if (i.Torn) { x = i.X; y = i.Y; a = 0; return; }
            x = b.X + i.X * b.C - i.Y * b.S; y = b.Y + i.X * b.S + i.Y * b.C; a = b.Angle * Mathf.Rad2Deg;
        }

        /// <summary>The dark back of a room lasts while its outer wall and its ceiling hold together, be it on a barge that rocks.</summary>
        static bool IsRoom(Item i)
        {
            var b = i.B; var t = i.Top;
            if (b.Broken || b.Damage01 >= .97f) return false;
            if (t == null) return b.InPlace;
            float turn = b.Angle - b.HomeAngle, c = Mathf.Cos(turn), s = Mathf.Sin(turn), dx = t.X - b.X, dy = t.Y - b.Y;
            return !t.Broken && Mathf.Abs(turn) < .5f && Mathf.Abs(t.Angle - t.HomeAngle - turn) < .14f
                && Mathf.Abs(dx * c + dy * s - t.HomeX + b.HomeX) < 11 && Mathf.Abs(dy * c - dx * s - t.HomeY + b.HomeY) < 11;
        }

        /// <summary>False once a thing is gone: its block is broken, its floor has tipped over, the lamp is pressed into something.</summary>
        bool Stays(Item i, float dt)
        {
            var b = i.B;
            if (i.Paper)
            {
                if (!i.Torn && !IsRoom(i)) { Spot(i, out float px, out float py, out float a); i.X = px; i.Y = py; i.A += a; i.Phase = 0; i.Torn = true; }
                return !i.Torn || Flutters(i, dt);
            }
            if (i.Wedge || i.Flag || i.Pole) { if (b.Broken && !i.Wedge) Lost.Add((new Vector2(b.X, b.Y), false)); return !b.Broken; }
            if (!b.Broken && b.InPlace) return true;
            Spot(i, out float x, out float y, out float tilt);
            if (!b.Broken && (i.Hangs ? !_w.SolidAt(x, y - 15) : Mathf.Abs(Mathf.DeltaAngle(0, tilt)) < 40)) return true;
            Lost.Add((i.Hangs ? new Vector2(x, y - 12) : b.Broken ? new Vector2(b.X, b.Y) : new Vector2(x, y), i.Hangs));
            return false;
        }

        /// <summary>A poster whose wall has gone sways down like a leaf and stays on whatever it lands on.</summary>
        bool Flutters(Item i, float dt)
        {
            if (i.Y < _w.WaterLevel - 6) return false;
            bool lies = _w.SolidAt(i.X, i.Y - 6);
            i.KY = Mathf.MoveTowards(i.KY, lies ? .34f : 1, 2.4f * dt);
            if (lies) { i.A = Mathf.MoveTowardsAngle(i.A, 0, 150 * dt); return true; }
            i.Phase += dt; float s = Mathf.Sin(i.Phase * 2.6f);
            i.A = Mathf.MoveTowardsAngle(i.A, s * 38, 160 * dt);
            i.X += (Mathf.Cos(i.Phase * 2.6f) * 64 + _w.Wind * 5) * dt; i.Y -= (26 + 44 * (1 - s * s)) * dt;
            return true;
        }

        // ---------------- bulbs of the fair ----------------

        struct Bulb { public Block B; public float X, Y; public int N; }
        readonly List<Bulb> _bulbAt = new List<Bulb>();

        /// <summary>Coloured bulbs along the slopes of every roof and around the big wheel.</summary>
        void HangBulbs()
        {
            foreach (var b in _w.Blocks)
            {
                bool rim = b.Loose && b.Layer == BlockLayer.Front && b.Mat == Mat.Steel, roof = b.Mat == Mat.Straw && b.Verts.Length == 3;
                if (!rim && !roof) continue;
                // The longest side: the slope of a roof, the outer side of the rim.
                int at = 0; float best = -1;
                for (int i = 0; i < b.Verts.Length; i++)
                {
                    var p = b.Verts[i]; var q = b.Verts[(i + 1) % b.Verts.Length];
                    float l = Mathf.Sqrt((q.x - p.x) * (q.x - p.x) + (q.y - p.y) * (q.y - p.y));
                    if (rim) l += .02f * new Vector2(b.X + (p.x + q.x) / 2 - _w.Mask.Width * .5f, b.Y + (p.y + q.y) / 2 - _ground - 300).magnitude;
                    if (l > best) { best = l; at = i; }
                }
                var u = b.Verts[at]; var v = b.Verts[(at + 1) % b.Verts.Length];
                float len = Mathf.Sqrt((v.x - u.x) * (v.x - u.x) + (v.y - u.y) * (v.y - u.y)); int n = Mathf.Max(2, Mathf.RoundToInt(len / 27f));
                for (int i = 0; i < n; i++) { float k = (i + .5f) / n; _bulbAt.Add(new Bulb { B = b, X = Mathf.Lerp(u.x, v.x, k), Y = Mathf.Lerp(u.y, v.y, k), N = _bulbAt.Count }); }
            }
        }

        void Bulbs(float t)
        {
            if (_bulbAt.Count == 0) return;
            _bulbs.Clear();
            int beat = (int)(t * 3.2f);
            for (int i = _bulbAt.Count - 1; i >= 0; i--)
            {
                var q = _bulbAt[i]; var b = q.B;
                if (b.Broken || b.Charred > .4f) { _bulbAt.RemoveAt(i); continue; }
                float x = b.X + q.X * b.C - q.Y * b.S, y = b.Y + q.X * b.S + q.Y * b.C;
                bool on = (q.N + beat) % 3 != 0; var c = Dyes[q.N % 5];
                if (on) Glows.Add(new Glow { At = new Vector2(x, y), R = 74, C = c, I = .62f });
                if (x < _view.xMin || x > _view.xMax || y < _view.yMin || y > _view.yMax) continue;
                _bulbs.Add(_disc, x, y, 0, 9.4f, 9.4f, Comic.Ink); _bulbs.Add(_disc, x, y, 0, 6.6f, 6.6f, on ? c : Color.Lerp(c, Comic.Ink, .62f));
                if (on) _bulbs.Add(_disc, x - .9f, y + 1, 0, 2.6f, 2.6f, Comic.Cream);
            }
            _bulbs.Flush();
        }

        /// <summary>Places where furniture, or a lamp, has just been lost.</summary>
        public readonly List<(Vector2 at, bool lamp)> Lost = new List<(Vector2, bool)>();
        /// <summary>Posters that have come off their walls, and where they are.</summary>
        public IEnumerable<Vector2> Torn { get { foreach (var i in _items) if (i.Torn) yield return new Vector2(i.X, i.Y); } }
    }
}
