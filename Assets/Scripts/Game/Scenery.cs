using System;
using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Everything that is there for the looks: the printed sky, the ruined city in three layers, columns of
    /// smoke, an airship, water, grass and wrecks on the ground, furniture, lamps and flags in the buildings.
    /// </summary>
    public sealed class Scenery
    {
        readonly World _w;
        readonly Transform _root;
        readonly Material _skyMat;
        readonly Transform _sky;
        readonly SpriteMesh _city0, _city1, _front, _lit0, _lit1, _smoke, _ship, _specks, _stars, _waterBack, _waterFront, _shade, _back, _grass, _fore;
        readonly Spr _disc = Comic.Get("disc"), _ember = Comic.Get("ember");
        readonly float _ground;
        readonly bool _noCity;
        static readonly Color32 White = SpriteMesh.White;

        /// <summary>Colours of the place by day.</summary>
        public Palette Day = Palette.City;
        /// <summary>Colours right now.</summary>
        public Palette Now = Palette.City;
        public float Night, Dusk, Rain, Fog, Snow;
        /// <summary>Lightning: for a blink the sky is paper and the city is ink, 0..1.</summary>
        public float Flash;
        /// <summary>Where the moon stands: x, y and radius in the world; radius 0 by day.</summary>
        public Vector3 Moon;

        /// <param name="ground">Height of the ground the horizon lines up with.</param>
        public Scenery(World w, Transform parent, float ground, Palette day, int seed, bool city = true)
        {
            _w = w; _ground = ground; Day = Now = day; _noCity = !city;
            _root = new GameObject("Scenery").transform; _root.SetParent(parent, false);
            _skyMat = Comic.NewMaterial("ComicSky");
            _sky = ScreenQuad("Sky", _root, _skyMat, Order.Sky);
            _stars = New("Stars", "fx", Order.Sky + 1);
            _city0 = New("City far", "city0", Order.City0); _lit0 = New("Windows far", "city0_lit", Order.City0 + 0);
            _smoke = New("Smoke columns", "fx", Order.Smoke);
            _ship = New("Airship", "airship", Order.Airship);
            _city1 = New("City near", "city1", Order.City1); _lit1 = New("Windows near", "city1_lit", Order.City1 + 0);
            _front = New("Front line", "front", Order.Front);
            _specks = New("Ash", "specks", Order.Specks);
            _waterBack = New("Water back", "water", Order.Shade - 2); _waterFront = New("Water front", "water", Order.Water);
            _shade = New("Shade", "world", Order.Shade); _back = New("Furniture", "world", Order.PropsBack); _grass = New("Grass", "world", Order.Grass); _fore = New("Things in front", "world", Order.PropsFront);
            _rnd = new System.Random(seed);
            for (int i = 0; i < 90; i++) _starAt.Add(new Vector3((float)_rnd.NextDouble(), Mathf.Sqrt((float)_rnd.NextDouble()), (float)_rnd.NextDouble()));
            Plant();
            Furnish();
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
            foreach (var m in new[] { _city0, _city1, _front, _lit0, _lit1, _smoke, _ship, _specks, _stars, _waterBack, _waterFront, _shade, _back, _grass, _fore }) m.Destroy();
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
            Now = Palette.At(Day, Dusk, Night, Rain, Fog, Snow);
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
            var disc = new Vector4(.5f - ax / (W + 2000) * .5f, .5f - ay / 4200f + Now.Moon * .16f, Now.DiscR / Mathf.Max(.8f, s0) * 1.05f, Now.Moon);
            _skyMat.SetVector("_Disc", disc);
            Moon = Now.Moon > .1f && Now.DiscA > .2f ? new Vector3(cp.x + (disc.x * 2 - 1) * w, cp.y + (disc.y * 2 - 1) * h, disc.z * 2 * h) : Vector3.zero;
            _skyMat.SetVector("_Shape", new Vector4(.18f - ay / 5200f, 1.0f - ay / 9000f, 118, cam.aspect));

            Stars(cp, w, h, t);
            float s = Mathf.Pow(h / 383f, .6f), sf = Mathf.Pow(h / 383f, .75f);
            _city0.Clear(); _city1.Clear(); _lit0.Clear(); _lit1.Clear(); _front.Clear();
            if (!_noCity)
            {
                Band(_city0, _lit0, at, ay, .86f, 12, s, 120, Now.City0);
                Band(_city1, _lit1, at, ay, .72f, -10, s * .97f, 110, Now.City1);
            }
            Band(_front, null, at, ay, .58f, -26, sf, 70, Now.Front);
            _city0.Flush(); _city1.Flush(); _lit0.Flush(); _lit1.Flush(); _front.Flush();
            Smoke(at, ay, t, s);
            Airship(at, ay, t, s);

            // Ash drifts down in front of the city.
            _specks.Clear();
            float u0 = (_view.xMin - at.x * .4f - t * _w.Wind * 5f) / 512f, v0 = (_view.yMin - at.y * .4f + t * 9f) / 512f;
            _specks.Rect(_view.xMin, _view.yMin, _view.xMax, _view.yMax, u0, v0, u0 + _view.width / 512f, v0 + _view.height / 512f, White);
            _specks.Flush();

            Water(t);
            Ground(dt, t);
            Rooms(dt, t);
        }

        /// <summary>One layer of the panorama: repeats sideways, solid below.</summary>
        void Band(SpriteMesh m, SpriteMesh lit, Vector2 at, float ay, float k, float d, float s, float line, Color c)
        {
            const float period = 2560f, tall = 420f;
            float baseY = _ground + d + ay * k, y0 = baseY - line * s, y1 = y0 + tall * s, off = at.x * k + 311;
            if (y0 > _view.yMax) y1 = y0;
            Color32 tint = new Color(Mathf.Min(1, c.r / .66f), Mathf.Min(1, c.g / .66f), Mathf.Min(1, c.b / .66f), 1);
            float u0 = (_view.xMin - off) / (period * s), u1 = (_view.xMax - off) / (period * s);
            m.Rect(_view.xMin, y0, _view.xMax, y1, u0, 0, u1, 1, tint);
            if (y0 > _view.yMin) m.Rect(_view.xMin, _view.yMin - 10, _view.xMax, y0 + .5f, 0, .004f, 0, .004f, tint);
            float glow = Mathf.Clamp01(Night * 1.5f - .15f);
            if (lit != null && glow > .02f) lit.Rect(_view.xMin, y0, _view.xMax, y1, u0, 0, u1, 1, new Color(1, 1, 1, glow));
        }

        void Stars(Vector2 cp, float w, float h, float t)
        {
            _stars.Clear();
            float a = Night * (1 - Rain) * (1 - Fog);
            if (a > .05f)
                for (int i = 0; i < _starAt.Count; i++)
                {
                    var p = _starAt[i];
                    float k = h * (.008f + .012f * p.z) * a * (.75f + .35f * Mathf.Sin(t * (1.3f + p.z * 3) + i));
                    _stars.Add(_ember, cp.x + (p.x * 2 - 1) * w, cp.y + (p.y * 1.25f - .25f) * h, 45, k, k, Now.Disc);
                }
            _stars.Flush();
        }

        static readonly float[][] Columns = { new[] { 180f, 1f, 1.1f }, new[] { 940f, .62f, -.5f }, new[] { 1380f, .85f, .7f }, new[] { 2080f, .7f, 1.4f } };

        /// <summary>Black columns rising over the ruins: balls of ink climbing one after another.</summary>
        void Smoke(Vector2 at, float ay, float t, float s)
        {
            _smoke.Clear();
            if (_noCity) { _smoke.Flush(); return; }
            const float k = .86f, period = 2560f;
            float baseY = _ground + 12 + ay * k, off = at.x * k + 311;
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

        void Airship(Vector2 at, float ay, float t, float s)
        {
            _ship.Clear();
            if (!_noCity)
            {
                const float k = .9f;
                float lap = 5200 * s, x = at.x * k + _w.Mask.Width * (1 - k) * .5f + ((t * 9 * s + 900) % lap) - lap * .5f, y = _ground + 330 * s + ay * k + Mathf.Sin(t * .3f) * 8;
                float hw = 105 * s, hh = 41 * s;
                Color c = Color.Lerp(Now.High, Comic.Ink, .22f); c = new Color(Mathf.Min(1, c.r / .66f), Mathf.Min(1, c.g / .66f), Mathf.Min(1, c.b / .66f), 1);
                _ship.Rect(x - hw, y - hh, x + hw, y + hh, 1, 0, 0, 1, c);
            }
            _ship.Flush();
        }

        void Water(float t)
        {
            _waterBack.Clear(); _waterFront.Clear();
            float L = _w.WaterLevel, y0 = L - 50 + Mathf.Sin(t * 1.2f) * 2.4f, x0 = _view.xMin, x1 = _view.xMax;
            if (L + 30 > _view.yMin)
            {
                Color back = Color.Lerp(Now.Water, Now.Low, .25f);
                float u = t * 13 / 256f;
                _waterBack.Rect(x0, y0 + 9 - Mathf.Sin(t * .9f) * 2, x1, y0 + 73 - Mathf.Sin(t * .9f) * 2, x0 / 256f - u * .7f + .37f, 0, x1 / 256f - u * .7f + .37f, 1, back);
                _waterFront.Rect(x0, y0, x1, y0 + 64, x0 / 256f + u, 0, x1 / 256f + u, 1, Now.Water);
                if (y0 > _view.yMin)
                {
                    // Deeper down the same waves, slower and sparser, then plain black.
                    float d = Mathf.Min(y0 - _view.yMin, 50);
                    _waterFront.Rect(x0, y0 - d, x1, y0 + .5f, x0 / 330f - u * .5f, .5f * (1 - d / 50f), x1 / 330f - u * .5f, .5f, Now.Water);
                    if (y0 - d > _view.yMin) _waterFront.Rect(x0, _view.yMin - 10, x1, y0 - d + .5f, 0, .004f, 0, .004f, Now.Water);
                }
            }
            _waterBack.Flush(); _waterFront.Flush();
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
            for (int x = 14; x < m.Width - 14; x += (int)Rnd(13, 44))
            {
                int y = Top(x);
                if (y <= _w.WaterLevel + 5 || Mat.Type(m.Get(x, y)) != Mat.Dirt || Mathf.Abs(Top(x + 7) - Top(x - 7)) > 13 || Under(x, y)) continue;
                _roots.Add(new Root { S = grass[_rnd.Next(4)], X = x, Y = y, K = Rnd(.8f, 1.35f), Flip = _rnd.Next(2) * 2 - 1, Phase = Rnd(0, 6.28f), Sway = 6, Tuft = true, Tilt = Slope(x) * .8f });
            }
            float last = -999;
            for (int x = 40; x < m.Width - 40; x += (int)Rnd(46, 120))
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

        sealed class Item { public Spr S; public Spr[] Frames; public Block B; public float X, Y, KX = 1, KY = 1, A, V, Phase; public bool Hangs, Wedge, Flag; }
        readonly List<Item> _items = new List<Item>();
        /// <summary>Lamps that still hang and shine.</summary>
        public readonly List<Vector2> Lamps = new List<Vector2>();

        void Furnish()
        {
            string[] floor = { "prop_table", "prop_stool", "prop_bunk", "prop_stove", "prop_shelf", "prop_radioset", "prop_crate", "prop_ammo", "prop_barrel", "prop_crate" };
            var used = new Dictionary<string, int>();
            Block[] roof = new Block[2]; float half = _w.Mask.Width * .5f;
            foreach (var b in _w.Blocks)
            {
                if (b.Broken || b.IsStairs || b.IsFoam) continue;
                Bounds(b, out float x0, out float y0, out float x1, out float y1);
                float w = x1 - x0, h = y1 - y0;
                int side = b.X < half ? 0 : 1;
                if (roof[side] == null || y1 > roof[side].Y + roof[side].Radius * .5f) roof[side] = b;
                if (!b.Background && h >= 90 && w <= 44 && b.Verts.Length == 4) Wedge(b, x0, y0, x1, y1);
                if (b.Layer != BlockLayer.Beam || w < h * 3 || w < 80 || b.Verts.Length != 4) continue;
                bool attic = !Covered(b.X, y1 + 60);
                int n = attic ? 0 : w > 220 ? 1 + _rnd.Next(3) : 1 + _rnd.Next(2);
                float px = x0 + 26;
                for (int i = 0; i < n; i++)
                {
                    string name = floor[_rnd.Next(floor.Length)];
                    used.TryGetValue(name, out int c); if (c > 2) continue; used[name] = c + 1;
                    var s = Comic.Get(name);
                    float x = Rnd(px, Mathf.Min(x1 - 26, px + (w - 50) / n * 1.1f)); px = x + s.W * .7f + 8;
                    if (px > x1 || Wall(x, y1 + 12, s.W * .5f)) continue;
                    _items.Add(new Item { S = s, B = b, X = x - b.X, Y = y1 - b.Y - 1, KX = _rnd.Next(2) * 2 - 1 });
                }
                // A lamp under the ceiling, unless there is only ground below.
                if (w > 90 && y0 - Top((int)b.X) > 70 && _rnd.Next(3) > 0)
                    _items.Add(new Item { S = Comic.Get("prop_lamp"), B = b, X = Rnd(x0 + 36, x1 - 36) - b.X, Y = y0 - b.Y + 1, Hangs = true, Phase = Rnd(0, 6) });
            }
            for (int i = 0; i < 2; i++)
            {
                var b = roof[i];
                if (b == null) continue;
                // The flag stands on the highest corner.
                float bx = b.X, by = float.MinValue;
                for (int j = 0; j < b.Verts.Length; j++) { b.World(j, out float vx, out float vy); if (vy > by + .5f) { by = vy; bx = vx; } }
                if (b.Verts.Length == 4) bx = b.X;
                _items.Add(new Item { S = Comic.Get("prop_pole"), B = b, X = bx - b.X, Y = by - b.Y - 8 });
                _items.Add(new Item { S = Comic.Get("red_flag0"), Frames = Comic.Set(i == 0 ? "red_flag" : "blue_flag", 3), B = b, X = bx - b.X, Y = by - b.Y + 44, KX = 1, Flag = true, Phase = i * 1.7f });
            }
        }

        static void Bounds(Block b, out float x0, out float y0, out float x1, out float y1)
        {
            x0 = y0 = float.MaxValue; x1 = y1 = float.MinValue;
            for (int i = 0; i < b.Verts.Length; i++) { b.World(i, out float x, out float y); x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
        }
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
            _items.Add(new Item { S = Comic.Get("shade"), B = b, X = (dir > 0 ? x1 - 2 : x0 + 2) - b.X, Y = y0 - b.Y - 1, KX = dir, KY = (y1 - y0 + 2) / 128f, Wedge = true });
            // Posters hang only where there is a dark back wall to hang them on.
            if (_rnd.Next(5) < 2) _items.Add(new Item { S = Comic.Get("prop_poster" + _rnd.Next(2)), B = b, X = (dir > 0 ? x1 : x0) + dir * Rnd(34, 62) - b.X, Y = Rnd(2, 22), Phase = Rnd(-6, 6) });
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
            for (int n = _items.Count - 1; n >= 0; n--) if (_items[n].B.Broken) { Lost.Add(new Vector2(_items[n].B.X, _items[n].B.Y)); _items.RemoveAt(n); }
            foreach (var i in _items)
            {
                var b = i.B;
                float x = b.X + i.X * b.C - i.Y * b.S, y = b.Y + i.X * b.S + i.Y * b.C, a = b.Angle * Mathf.Rad2Deg;
                if (i.Hangs)
                {
                    i.V += (-(i.A + a) * 38 - i.V * 1.1f + Mathf.Sin(t * 1.3f + i.Phase) * 9 - _w.Wind * 3) * dt; i.A += i.V * dt;
                    i.A = Mathf.Clamp(i.A, -80, 80);
                    if (Mathf.Abs(Mathf.DeltaAngle(0, a)) < 40) Lamps.Add(new Vector2(x, y) + new Vector2(Mathf.Sin(i.A * Mathf.Deg2Rad), -Mathf.Cos(i.A * Mathf.Deg2Rad)) * 21);
                }
                if (x < _view.xMin - 210 || x > _view.xMax + 210 || y < _view.yMin - 150 || y > _view.yMax + 40) continue;
                if (i.Wedge) { if (b.InPlace && b.Damage01 < .97f) _shade.Add(i.S, x, y, a, i.KX, i.KY, White); continue; }
                if (i.Flag)
                {
                    float w = Mathf.Abs(_w.Wind), dir = _w.Wind < 0 ? -1 : 1;
                    var s = i.Frames[(int)(t * (4 + w * .7f) + i.Phase) % 3];
                    float droop = Mathf.Lerp(-34, 4, Mathf.Clamp01(w / 6f)) + Mathf.Sin(t * 3 + i.Phase) * 3;
                    _back.Add(s, x, y, a + droop * dir, dir, 1, White);
                    continue;
                }
                _back.Add(i.S, x, y, a + (i.Hangs ? i.A : 0) + (i.S.Name.StartsWith("prop_poster") ? i.Phase : 0), i.KX, i.KY, White);
            }
            _shade.Flush(); _back.Flush();
        }

        /// <summary>Places where furniture has just been lost with its floor.</summary>
        public readonly List<Vector2> Lost = new List<Vector2>();
    }
}
