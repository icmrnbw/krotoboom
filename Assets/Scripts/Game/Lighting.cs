using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Evening and night: a small light map (160 x 90, worked out by a Burst job) that ComicNight.shader lays over
    /// the picture as dots of ink. Lamps, fire, blasts and headlamps burn holes in it.
    /// </summary>
    public sealed class Lighting
    {
        struct L { public Vector2 P; public float R, I; public Color C; public float Life, Max; }
        const int W = 160, H = 90;
        readonly Texture2D _tex;
        readonly Material _mat;
        readonly Transform _quad;
        readonly MeshRenderer _r;
        readonly List<L> _frame = new List<L>(), _timed = new List<L>();
        NativeArray<L> _lights;

        /// <summary>0 = day, 1 = full night; how much the sunset, a storm and fog take away; 1 = there is no sun at all.</summary>
        public float Night, Dusk, Gloom, Dead;

        public Lighting(Transform parent)
        {
            _tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            _mat = Comic.NewMaterial("ComicNight");
            _mat.mainTexture = _tex;
            _quad = Scenery.ScreenQuad("Night", parent, _mat, Order.Night);
            _r = _quad.GetComponent<MeshRenderer>(); _r.enabled = false;
        }

        public void Destroy() { Object.Destroy(_tex); Object.Destroy(_mat); if (_lights.IsCreated) _lights.Dispose(); }

        /// <summary>A light for this frame only (call every frame for steady lights).</summary>
        public void Add(Vector2 p, float radius, Color c, float intensity = 1f) => _frame.Add(new L { P = p, R = radius, C = c, I = intensity });

        /// <summary>A light that fades out by itself (explosions, beams).</summary>
        public void Flash(Vector2 p, float radius, Color c, float seconds, float intensity = 1f) =>
            _timed.Add(new L { P = p, R = radius, C = c, I = intensity, Life = seconds, Max = seconds });

        /// <summary>How thick the ink lies. Even at midnight everybody has to be seen: the moon is always out in this war.</summary>
        float Dark => Mathf.Clamp01(Night * (.66f + .06f * Dead) + Dusk * .18f + Gloom * .3f * (1 - Night * .5f));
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
            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            Vector2 c0 = (Vector2)cam.transform.position - new Vector2(w, h) * .5f;
            int n = _frame.Count + _timed.Count;
            if (!_lights.IsCreated || _lights.Length < n) { if (_lights.IsCreated) _lights.Dispose(); _lights = new NativeArray<L>(Mathf.NextPowerOfTwo(Mathf.Max(64, n)), Allocator.Persistent); }
            for (int i = 0; i < _frame.Count; i++) _lights[i] = _frame[i];
            for (int i = 0; i < _timed.Count; i++) { var l = _timed[i]; l.I *= Mathf.Clamp01(l.Life / l.Max); _lights[_frame.Count + i] = l; }
            new MapJob { Lights = _lights, Count = n, Out = _tex.GetRawTextureData<Color32>(), X0 = c0.x, Y0 = c0.y, Sx = w / W, Sy = h / H }.Run();
            _tex.Apply(false, false);
            Color c = Color.Lerp(new Color(.17f, .04f, .06f), new Color(.06f, .08f, .22f), Mathf.Clamp01(Night * 1.6f));
            c = Color.Lerp(c, new Color(.06f, .06f, .08f), Gloom * (1 - Night) * .8f);
            c = Color.Lerp(c, new Color(.13f, .035f, .04f), Dead);              // no moonlight: the dark is red from the fires
            _mat.SetColor("_Dark", c);
            _mat.SetVector("_Shape", new Vector4(dark, 118, cam.aspect, Mathf.Clamp01(Night * 1.5f)));
        }

        /// <summary>Adds up the lights at every point of the map: their mean colour, and in alpha how bright it is.</summary>
        [BurstCompile]
        struct MapJob : IJob
        {
            [ReadOnly] public NativeArray<L> Lights;
            [WriteOnly] public NativeArray<Color32> Out;
            public int Count; public float X0, Y0, Sx, Sy;

            public void Execute()
            {
                var sum = new NativeArray<Vector4>(W * H, Allocator.Temp);
                for (int i = 0; i < Count; i++)
                {
                    var l = Lights[i];
                    int x0 = Mathf.Max(0, (int)((l.P.x - l.R - X0) / Sx)), x1 = Mathf.Min(W - 1, (int)((l.P.x + l.R - X0) / Sx));
                    int y0 = Mathf.Max(0, (int)((l.P.y - l.R - Y0) / Sy)), y1 = Mathf.Min(H - 1, (int)((l.P.y + l.R - Y0) / Sy));
                    float inv = 1f / (l.R * l.R); var c = new Vector4(l.C.r, l.C.g, l.C.b, 1);
                    for (int y = y0; y <= y1; y++)
                    {
                        float dy = Y0 + (y + .5f) * Sy - l.P.y;
                        for (int x = x0; x <= x1; x++)
                        {
                            float dx = X0 + (x + .5f) * Sx - l.P.x, k = Mathf.Max(0, 1f - (dx * dx + dy * dy) * inv);
                            sum[y * W + x] += c * (k * k * l.I);
                        }
                    }
                }
                for (int i = 0; i < sum.Length; i++)
                {
                    var q = sum[i]; float s = q.w > 0 ? 255f / q.w : 0;
                    Out[i] = new Color32((byte)Mathf.Min(255, q.x * s), (byte)Mathf.Min(255, q.y * s), (byte)Mathf.Min(255, q.z * s), (byte)(Mathf.Min(1f, q.w) * 255));
                }
                sum.Dispose();
            }
        }
    }
}
