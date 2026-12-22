using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>Rain as slanting ink strokes, snow, banks of dotted fog, lightning. Changes come over a couple of seconds.</summary>
    public sealed class WeatherView
    {
        const int Drops = 230, Flakes = 170, Banks = 9;
        readonly SpriteMesh _rainMesh, _fogMesh, _bolt;
        readonly Vector2[] _drop = new Vector2[Drops];
        readonly Vector3[] _flake = new Vector3[Flakes];
        readonly Vector3[] _bank = new Vector3[Banks];
        readonly Spr _white = Comic.Get("white"), _flakeSpr = Comic.Get("flake"), _halo = Comic.Get("halo");
        readonly Spr[] _dust = Comic.Set("dust", 3);
        WeatherKind _kind;
        Rect _view;
        bool _ready;

        public float Wind, Night;
        /// <summary>How much of each there is right now, 0..1.</summary>
        public float Rain, Snow, Fog;
        /// <summary>White-out after a lightning strike, 0..1.</summary>
        public float Flash;

        public WeatherView(Transform parent)
        {
            _rainMesh = new SpriteMesh("Rain", parent, Comic.Mat("fx"), Order.Rain);
            _fogMesh = new SpriteMesh("Fog", parent, Comic.Mat("fx"), Order.Fog);
            _bolt = new SpriteMesh("Lightning", parent, Comic.Mat("fx"), Order.FxTop + 1);
        }

        public void Destroy() { _rainMesh.Destroy(); _fogMesh.Destroy(); _bolt.Destroy(); }

        static float RainOf(WeatherKind k) => k == WeatherKind.Storm ? 1f : k == WeatherKind.Rain ? .6f : 0f;

        public void Set(WeatherKind k, bool instant = false)
        {
            _kind = k;
            if (!instant) return;
            Rain = RainOf(k); Snow = k == WeatherKind.Snow ? 1 : 0; Fog = k == WeatherKind.Fog ? 1 : 0;
        }

        // ---------------- lightning ----------------

        readonly List<Vector2> _path = new List<Vector2>(), _side = new List<Vector2>();
        float _boltT = 9;

        /// <summary>A bolt from the sky down to a point.</summary>
        public void Lightning(float x, float y)
        {
            _path.Clear(); _side.Clear();
            float top = Mathf.Max(y + 700, _view.yMax + 60), px = x + Random.Range(-170f, 170f);
            const int n = 15;
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n;
                _path.Add(i == n ? new Vector2(x, y) : new Vector2(Mathf.Lerp(px, x, u) + Random.Range(-44f, 44f) * (1 - u * .5f), Mathf.Lerp(top, y, u)));
                if (i > 3 && i < n - 1 && Random.value < .3f) { _side.Add(_path[i]); _side.Add(_path[i] + new Vector2(Random.Range(-110f, 110f), Random.Range(-90f, -30f))); }
            }
            _boltT = 0; Flash = 1;
        }

        void DrawBolt(float dt)
        {
            _bolt.Clear();
            _boltT += dt;
            if (_boltT < .34f)
            {
                bool dim = _boltT is > .07f and < .12f;
                float w = dim ? 4 : Mathf.Lerp(15, 3, _boltT / .34f);
                for (int pass = 0; pass < 3; pass++)
                {
                    Color32 c = pass == 0 ? (Color32)Comic.Ink : pass == 1 ? (Color32)Comic.Yellow : new Color32(255, 252, 238, 255);
                    float k = pass == 0 ? w + 7 : pass == 1 ? w : w * .45f;
                    for (int i = 0; i + 1 < _path.Count; i++) _bolt.Line(_white, _path[i], _path[i + 1], k, c, k * .96f);
                    for (int i = 0; i + 1 < _side.Count; i += 2) _bolt.Line(_white, _side[i], _side[i + 1], k * .6f, c, 1);
                }
            }
            _bolt.Flush();
            Flash = Mathf.Max(0, Flash - dt * 4.5f);
        }

        // ---------------- frame ----------------

        public void Update(float dt, Camera cam)
        {
            float f = 1f - Mathf.Exp(-dt * .9f);
            Rain = Mathf.Lerp(Rain, RainOf(_kind), f); Snow = Mathf.Lerp(Snow, _kind == WeatherKind.Snow ? 1 : 0, f); Fog = Mathf.Lerp(Fog, _kind == WeatherKind.Fog ? 1 : 0, f);
            float h = cam.orthographicSize, w = h * cam.aspect; var p = cam.transform.position;
            var r = _view = new Rect(p.x - w - 60, p.y - h - 60, 2 * w + 120, 2 * h + 120);
            if (!_ready)
            {
                _ready = true;
                for (int i = 0; i < Drops; i++) _drop[i] = In(r);
                for (int i = 0; i < Flakes; i++) { var q = In(r); _flake[i] = new Vector3(q.x, q.y, Random.value * 6); }
                for (int i = 0; i < Banks; i++) _bank[i] = new Vector3(Random.value, Random.value, Random.value);
            }
            float z = Mathf.Pow(h / 300f, .75f);
            _rainMesh.Clear();
            RainStrokes(dt, r, z);
            SnowFlakes(dt, r, z);
            _rainMesh.Flush();
            FogBanks(dt, r, h);
            DrawBolt(dt);
        }

        static Vector2 In(Rect r) => new Vector2(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax));

        void RainStrokes(float dt, Rect r, float z)
        {
            int n = Mathf.RoundToInt(Drops * Rain);
            float slant = Mathf.Clamp(Wind * .06f, -.6f, .6f), fall = 1500 * z;
            var d = new Vector2(slant, -1).normalized;
            Color32 pale = new Color(.93f, .87f, .74f, .85f), ink = Comic.Ink;
            for (int i = 0; i < n; i++)
            {
                var p = _drop[i] + d * (fall * dt * (.8f + .4f * (i % 7) / 7f));
                if (p.y > r.yMax + 200 || p.y < r.yMin - 200 || p.x < r.xMin - 200 || p.x > r.xMax + 200) p = In(r); // the camera jumped
                else if (p.y < r.yMin || p.x < r.xMin || p.x > r.xMax) p = new Vector2(Random.Range(r.xMin, r.xMax), r.yMax - Random.Range(0f, 80f));
                _drop[i] = p;
                float len = (26 + 20 * (i % 5) / 4f) * z;
                bool black = i % 3 == 0;
                _rainMesh.Line(_white, p, p - d * len, .4f * z, black ? ink : pale, (black ? 2.6f : 2.1f) * z);
            }
        }

        void SnowFlakes(float dt, Rect r, float z)
        {
            int n = Mathf.RoundToInt(Flakes * Snow);
            for (int i = 0; i < n; i++)
            {
                var p = _flake[i];
                p.z += dt;
                p.x += (Wind * 9f + Mathf.Sin(p.z * 1.7f + i) * 30f) * dt * z; p.y -= (70f + (i % 5) * 14f) * dt * z;
                if (p.y > r.yMax + 200 || p.x < r.xMin - 200 || p.x > r.xMax + 200 || p.y < r.yMin - 200) { var q = In(r); p.x = q.x; p.y = q.y; }
                else if (p.y < r.yMin) { p.y = r.yMax; p.x = Random.Range(r.xMin, r.xMax); }
                else if (p.x < r.xMin) p.x = r.xMax; else if (p.x > r.xMax) p.x = r.xMin;
                _flake[i] = p;
                float s = (5.5f + (i % 4) * 2.2f) * z;
                _rainMesh.Add(_flakeSpr, p.x, p.y, 0, s, s, SpriteMesh.White);
            }
        }

        void FogBanks(float dt, Rect r, float h)
        {
            _fogMesh.Clear();
            if (Fog > .02f)
            {
                Color c = Color.Lerp(new Color(.80f, .74f, .64f), new Color(.24f, .25f, .33f), Night);
                c.a = .30f * Fog;
                _fogMesh.Rect(r.xMin, r.yMin, r.xMax, r.yMax, (_white.U0 + _white.U1) / 2, (_white.V0 + _white.V1) / 2, (_white.U0 + _white.U1) / 2, (_white.V0 + _white.V1) / 2, c);
                c.a = .62f * Fog;
                for (int i = 0; i < Banks; i++)
                {
                    var b = _bank[i];
                    b.x += (Wind * .006f + .012f + .01f * b.z) * dt; b.x -= Mathf.Floor(b.x + .2f) == 0 ? 0 : 1.4f * Mathf.Sign(b.x);
                    if (b.x > 1.2f) b.x = -.2f; else if (b.x < -.2f) b.x = 1.2f;
                    _bank[i] = b;
                    float k = h * (.75f + .5f * b.z);
                    _fogMesh.Add(_halo, r.xMin + b.x * r.width, r.yMin + (.08f + .62f * b.y) * r.height, 0, k * 1.9f, k * .62f, c);
                }
            }
            _fogMesh.Flush();
        }
    }
}
