using System.Collections.Generic;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Evening and night: a low-resolution light map laid over the view. Darkness covers the world and
    /// every light (lamps, fire, blasts, beams, helmet lamps) burns a warm hole in it. Cheap enough for phones:
    /// 160 x 90 pixels updated on the CPU.
    /// </summary>
    public sealed class Lighting : MonoBehaviour
    {
        struct L { public Vector2 P; public float R, I; public Color C; public float Life, Max; }
        const int W = 160, H = 90;
        Texture2D _tex;
        Color32[] _px;
        SpriteRenderer _sr;
        Camera _cam;
        readonly List<L> _frame = new List<L>();
        readonly List<L> _timed = new List<L>();
        readonly List<L> _lights = new List<L>();
        readonly float[] light = new float[W * H], lr = new float[W * H], lg = new float[W * H], lb = new float[W * H];

        /// <summary>0 = day, 1 = full night.</summary>
        public float Night;
        /// <summary>0..1 sunset glow.</summary>
        public float Dusk;

        public void Init(Camera cam)
        {
            _cam = cam;
            _tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _px = new Color32[W * H];
            _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sprite = Sprite.Create(_tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            _sr.sortingOrder = 53; // over the world and effects, under rain, fog and lightning
        }

        /// <summary>A light for this frame only (call every frame for steady lights).</summary>
        public void Add(Vector2 p, float radius, Color c, float intensity = 1f) => _frame.Add(new L { P = p, R = radius, C = c, I = intensity });

        /// <summary>A light that fades out by itself (explosions, beams).</summary>
        public void Flash(Vector2 p, float radius, Color c, float seconds, float intensity = 1f) =>
            _timed.Add(new L { P = p, R = radius, C = c, I = intensity, Life = seconds, Max = seconds });

        void LateUpdate()
        {
            if (_cam == null) return;
            float dark = Night * 0.66f + Dusk * 0.14f;
            if (dark < 0.01f) { _sr.enabled = false; _frame.Clear(); AgeTimed(); return; }
            _sr.enabled = true;

            float h = _cam.orthographicSize * 2f, w = h * _cam.aspect;
            Vector2 c0 = (Vector2)_cam.transform.position - new Vector2(w, h) * 0.5f;
            _sr.transform.position = new Vector3(_cam.transform.position.x, _cam.transform.position.y, 0);
            _sr.transform.localScale = new Vector3(w / W, h / H, 1);

            Color darkC = Color.Lerp(new Color(0.42f, 0.16f, 0.12f), new Color(0.02f, 0.03f, 0.1f), Night / Mathf.Max(0.01f, Night + Dusk * 0.5f));
            // Accumulate light per pixel.
            _lights.Clear(); _lights.AddRange(_frame);
            foreach (var t in _timed) { var l = t; l.I *= Mathf.Clamp01(t.Life / t.Max); _lights.Add(l); }
            float sx = w / W, sy = h / H;
            System.Array.Clear(light, 0, light.Length); System.Array.Clear(lr, 0, lr.Length);
            System.Array.Clear(lg, 0, lg.Length); System.Array.Clear(lb, 0, lb.Length);
            foreach (var l in _lights)
            {
                int x0 = Mathf.Max(0, (int)((l.P.x - l.R - c0.x) / sx)), x1 = Mathf.Min(W - 1, (int)((l.P.x + l.R - c0.x) / sx));
                int y0 = Mathf.Max(0, (int)((l.P.y - l.R - c0.y) / sy)), y1 = Mathf.Min(H - 1, (int)((l.P.y + l.R - c0.y) / sy));
                if (x0 > x1 || y0 > y1) continue;
                float inv = 1f / (l.R * l.R);
                for (int y = y0; y <= y1; y++)
                {
                    float wy = c0.y + (y + 0.5f) * sy - l.P.y;
                    for (int x = x0; x <= x1; x++)
                    {
                        float wx = c0.x + (x + 0.5f) * sx - l.P.x;
                        float d2 = (wx * wx + wy * wy) * inv;
                        if (d2 >= 1f) continue;
                        float k = (1f - d2); k *= k * l.I;
                        int i = y * W + x;
                        light[i] += k; lr[i] += l.C.r * k; lg[i] += l.C.g * k; lb[i] += l.C.b * k;
                    }
                }
            }
            for (int i = 0; i < _px.Length; i++)
            {
                float L = Mathf.Min(1f, light[i]);
                float a = dark * (1f - L);
                // Warm glow where it is lit: the light colour, gently laid over the scene.
                float glow = Mathf.Min(0.2f, L * 0.18f) * Mathf.Clamp01(Night * 2f - 0.3f);
                float s = light[i] > 0 ? 1f / light[i] : 0;
                Color c = glow > a ? new Color(lr[i] * s, lg[i] * s, lb[i] * s) : darkC;
                float alpha = Mathf.Max(a, glow);
                _px[i] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), (byte)(alpha * 255));
            }
            _tex.SetPixels32(_px);
            _tex.Apply(false, false);
            _frame.Clear();
            AgeTimed();
        }

        void AgeTimed()
        {
            float dt = Time.deltaTime;
            for (int i = _timed.Count - 1; i >= 0; i--)
            {
                var t = _timed[i]; t.Life -= dt;
                if (t.Life <= 0) _timed.RemoveAt(i); else _timed[i] = t;
            }
        }
    }
}
