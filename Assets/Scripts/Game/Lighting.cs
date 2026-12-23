using System.Collections.Generic;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Evening and night: a small light map (160 x 90, worked out on the CPU) that ComicNight.shader lays over
    /// the picture as dots of ink. Lamps, fire, blasts and headlamps burn holes in it.
    /// </summary>
    public sealed class Lighting
    {
        struct L { public Vector2 P; public float R, I; public Color C; public float Life, Max; }
        const int W = 160, H = 90;
        readonly Texture2D _tex;
        readonly Color32[] _px = new Color32[W * H];
        readonly Material _mat;
        readonly Transform _quad;
        readonly MeshRenderer _r;
        readonly List<L> _frame = new List<L>(), _timed = new List<L>(), _lights = new List<L>();
        readonly float[] _a = new float[W * H], _cr = new float[W * H], _cg = new float[W * H], _cb = new float[W * H];

        /// <summary>0 = day, 1 = full night; how much the sunset, a storm and fog take away.</summary>
        public float Night, Dusk, Gloom;

        public Lighting(Transform parent)
        {
            _tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            _mat = Comic.NewMaterial("ComicNight");
            _mat.mainTexture = _tex;
            _quad = Scenery.ScreenQuad("Night", parent, _mat, Order.Night);
            _r = _quad.GetComponent<MeshRenderer>(); _r.enabled = false;
        }

        public void Destroy() { Object.Destroy(_tex); Object.Destroy(_mat); }

        /// <summary>A light for this frame only (call every frame for steady lights).</summary>
        public void Add(Vector2 p, float radius, Color c, float intensity = 1f) => _frame.Add(new L { P = p, R = radius, C = c, I = intensity });

        /// <summary>A light that fades out by itself (explosions, beams).</summary>
        public void Flash(Vector2 p, float radius, Color c, float seconds, float intensity = 1f) =>
            _timed.Add(new L { P = p, R = radius, C = c, I = intensity, Life = seconds, Max = seconds });

        /// <summary>How thick the ink lies. Even at midnight everybody has to be seen: the moon is always out in this war.</summary>
        float Dark => Mathf.Clamp01(Night * .66f + Dusk * .18f + Gloom * .3f * (1 - Night * .5f));
        public bool On => Dark > .03f;

        public void Update(float dt, Camera cam)
        {
            float dark = Dark;
            _r.enabled = dark > .03f;
            if (_r.enabled) Draw(cam, dark);
            _frame.Clear();
            for (int i = _timed.Count - 1; i >= 0; i--)
            {
                var t = _timed[i]; t.Life -= dt;
                if (t.Life <= 0) _timed.RemoveAt(i); else _timed[i] = t;
            }
        }

        void Draw(Camera cam, float dark)
        {
            Scenery.Place(_quad, cam);
            float h = cam.orthographicSize * 2f, w = h * cam.aspect, sx = w / W, sy = h / H;
            Vector2 c0 = (Vector2)cam.transform.position - new Vector2(w, h) * .5f;
            _lights.Clear(); _lights.AddRange(_frame);
            foreach (var t in _timed) { var l = t; l.I *= Mathf.Clamp01(t.Life / t.Max); _lights.Add(l); }
            System.Array.Clear(_a, 0, _a.Length); System.Array.Clear(_cr, 0, _a.Length); System.Array.Clear(_cg, 0, _a.Length); System.Array.Clear(_cb, 0, _a.Length);
            foreach (var l in _lights)
            {
                int x0 = Mathf.Max(0, (int)((l.P.x - l.R - c0.x) / sx)), x1 = Mathf.Min(W - 1, (int)((l.P.x + l.R - c0.x) / sx));
                int y0 = Mathf.Max(0, (int)((l.P.y - l.R - c0.y) / sy)), y1 = Mathf.Min(H - 1, (int)((l.P.y + l.R - c0.y) / sy));
                if (x0 > x1 || y0 > y1) continue;
                float inv = 1f / (l.R * l.R);
                for (int y = y0; y <= y1; y++)
                {
                    float wy = c0.y + (y + .5f) * sy - l.P.y;
                    for (int x = x0; x <= x1; x++)
                    {
                        float wx = c0.x + (x + .5f) * sx - l.P.x, d2 = (wx * wx + wy * wy) * inv;
                        if (d2 >= 1f) continue;
                        float k = 1f - d2; k *= k * l.I;
                        int i = y * W + x;
                        _a[i] += k; _cr[i] += l.C.r * k; _cg[i] += l.C.g * k; _cb[i] += l.C.b * k;
                    }
                }
            }
            for (int i = 0; i < _px.Length; i++)
            {
                float a = _a[i], s = a > 0 ? 255f / a : 0;
                _px[i] = new Color32((byte)Mathf.Min(255, _cr[i] * s), (byte)Mathf.Min(255, _cg[i] * s), (byte)Mathf.Min(255, _cb[i] * s), (byte)(Mathf.Min(1f, a) * 255));
            }
            _tex.SetPixels32(_px);
            _tex.Apply(false, false);
            Color c = Color.Lerp(new Color(.17f, .04f, .06f), new Color(.06f, .08f, .22f), Mathf.Clamp01(Night * 1.6f));
            c = Color.Lerp(c, new Color(.06f, .06f, .08f), Gloom * (1 - Night) * .8f);
            _mat.SetColor("_Dark", c);
            _mat.SetVector("_Shape", new Vector4(dark, 118, cam.aspect, Mathf.Clamp01(Night * 1.5f)));
        }
    }
}
