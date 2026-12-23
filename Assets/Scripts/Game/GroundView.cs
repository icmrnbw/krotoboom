using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Draws the ground: the mask is cut into squares, each with a small map of distances to the surface that
    /// ComicGround.shader turns into ink, mud and stone. Lumps falling out of it are drawn the same way.
    /// </summary>
    public sealed class GroundView
    {
        const int Size = 128, Tex = Size + 2, Pad = 13;

        readonly TerrainMask _mask;
        readonly Transform _root;
        readonly int _cx, _cy;
        readonly Chunk[] _chunks;
        readonly List<int> _queue = new List<int>();
        readonly bool[] _queued;
        readonly Mesh _quad;
        readonly Material _proto;
        readonly Color _mud;

        sealed class Chunk { public Texture2D Field; public Material Mat; public MeshRenderer Sr; }

        /// <summary>Is the whole picture up to date?</summary>
        public bool Ready => _queue.Count == 0;

        public GroundView(TerrainMask mask, Transform parent, float waterLevel, Color mud)
        {
            _mask = mask; _mud = mud;
            _root = new GameObject("Ground").transform;
            _root.SetParent(parent, false);
            _cx = (mask.Width + Size - 1) / Size; _cy = (mask.Height + Size - 1) / Size;
            _chunks = new Chunk[_cx * _cy]; _queued = new bool[_cx * _cy];
            _quad = Quad(Size, Size, 1f / Tex, 1f / Tex, (Tex - 1f) / Tex, (Tex - 1f) / Tex);
            _proto = NewMaterial(waterLevel, mud);
            for (int i = 0; i < _chunks.Length; i++) Draw(i);
            Beyond(false); Beyond(true);
        }

        /// <summary>
        /// Beyond the sides of the map the ground goes on just as high as it is at the edge: one long
        /// rectangle whose map of distances is a single column.
        /// </summary>
        void Beyond(bool right)
        {
            int H = _mask.Height, W = _mask.Width, x = right ? W - 1 : 0;
            var d = new float[H]; float far = 99; bool any = false;
            bool In(int y) => _mask.Solid(x, y);
            for (int y = 0; y < H; y++) { bool s = In(y); any |= s; far = y > 0 && In(y - 1) != s ? .5f : far + 1; d[y] = far; }
            if (!any) return;
            far = 99;
            for (int y = H - 1; y >= 0; y--) { bool s = In(y); far = y < H - 1 && In(y + 1) != s ? .5f : far + 1; d[y] = Mathf.Min(Mathf.Min(d[y], far), 12) * (s ? 1 : -1); }
            var px = new Color32[H];
            for (int y = 0; y < H; y++)
            {
                float g = (d[Mathf.Min(H - 1, y + 1)] - d[Mathf.Max(0, y - 1)]) * .5f, lit = Mathf.Exp(-d[y] * d[y] / 27f) * -.85f * g;
                px[y] = new Color32((byte)Mathf.Clamp(127.5f + d[y] * 10.625f, 0, 255), 0, 0, (byte)Mathf.Clamp(127.5f + lit * 127f, 0, 255));
            }
            const float far1 = 3000;
            var tex = NewField(1, H); tex.SetPixels32(px); tex.Apply(false, true);
            var mat = new Material(_proto) { hideFlags = HideFlags.DontSave };
            mat.SetTexture("_Field", tex); mat.SetVector("_Place", new Vector4(right ? W : -far1, 0, far1, H));
            var r = Object(right ? "Ground beyond right" : "Ground beyond left", _root, Quad(far1, H, 0, 0, 1, 1), mat, Order.Ground);
            r.transform.localPosition = new Vector3(right ? W : -far1, 0, 0);
            _beyond.Add((tex, mat, r.GetComponent<MeshFilter>().sharedMesh));
        }
        readonly List<(Texture2D, Material, Mesh)> _beyond = new List<(Texture2D, Material, Mesh)>();

        static Material NewMaterial(float water, Color mud)
        {
            var m = Comic.NewMaterial("ComicGround");
            m.mainTexture = Comic.Tex("sheet_ground");
            m.SetTexture("_Stone", Comic.Tex("sheet_masonry"));
            m.SetTexture("_Marks", Comic.Tex("marks"));
            m.SetVector("_Water", new Vector4(water, 1, 1, 1));
            m.SetColor("_Mud", mud);
            return m;
        }

        // ---------------- the back of caves ----------------

        Mesh _wall; Material _wallMat; Texture2D _full; SpriteMesh _rim;

        /// <summary>Dark earth behind caves, up to the height the ground had before anything was dug.</summary>
        public void CaveWalls(float[] top)
        {
            const int step = 8;
            int n = (top.Length - 1) / step + 2;
            float W = _mask.Width, H = _mask.Height;
            var v = new Vector3[n * 2]; var uv = new Vector2[n * 2]; var t = new int[(n - 1) * 6]; var line = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                int x = Mathf.Min(top.Length - 1, i * step); float y = top[x] - 7;
                v[i * 2] = new Vector3(x, 0); v[i * 2 + 1] = new Vector3(x, y); uv[i * 2] = new Vector2(x / W, 0); uv[i * 2 + 1] = new Vector2(x / W, y / H);
                if (i % 2 == 0 || i == n - 1) line.Add(new Vector2(x, y));
                if (i == n - 1) break;
                int a = i * 2, q = i * 6;
                t[q] = a; t[q + 1] = a + 1; t[q + 2] = a + 2; t[q + 3] = a + 1; t[q + 4] = a + 3; t[q + 5] = a + 2;
            }
            _wall = new Mesh { hideFlags = HideFlags.DontSave, vertices = v, uv = uv, triangles = t };
            _full = NewField(1, 1); _full.SetPixels32(new[] { new Color32(255, 0, 0, 128) }); _full.Apply(false, true);
            _wallMat = NewMaterial(100000, _mud * .8f);
            _wallMat.SetFloat("_Dim", .34f);
            _wallMat.SetTexture("_Field", _full); _wallMat.SetVector("_Place", new Vector4(0, 0, W, H));
            Object("Cave walls", _root, _wall, _wallMat, Order.Cave);
            _rim = new SpriteMesh("Cave rim", _root, Comic.Mat("fx"), Order.Cave + 1);
            _rim.Path(Comic.Get("white"), line, 4.5f, Comic.Ink); _rim.Flush();
        }

        static Mesh Quad(float w, float h, float u0, float v0, float u1, float v1, float ox = 0, float oy = 0)
        {
            var m = new Mesh { hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(-ox, -oy), new Vector3(w - ox, -oy), new Vector3(w - ox, h - oy), new Vector3(-ox, h - oy) };
            m.uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            return m;
        }

        /// <summary>Marks the squares touched by the rectangle; they are redrawn over the next frames, nearest to the middle first.</summary>
        public void Redraw(DirtyRect r)
        {
            if (r.IsEmpty) return;
            int c0 = Mathf.Max(0, (r.XMin - Pad) / Size), c1 = Mathf.Min(_cx - 1, (r.XMax + Pad) / Size);
            int r0 = Mathf.Max(0, (r.YMin - Pad) / Size), r1 = Mathf.Min(_cy - 1, (r.YMax + Pad) / Size);
            int before = _queue.Count;
            for (int y = r0; y <= r1; y++)
                for (int x = c0; x <= c1; x++)
                {
                    int i = y * _cx + x;
                    if (_queued[i]) continue;
                    _queued[i] = true; _queue.Add(i);
                }
            if (_queue.Count - before < 2) return;
            float mx = (r.XMin + r.XMax) * .5f / Size - .5f, my = (r.YMin + r.YMax) * .5f / Size - .5f;
            _queue.Sort((a, b) => Far(a, mx, my).CompareTo(Far(b, mx, my)));
        }
        float Far(int i, float x, float y) { float dx = i % _cx - x, dy = i / _cx - y; return dx * dx + dy * dy; }

        /// <summary>Redraws a few of the waiting squares.</summary>
        public void Update(int budget = 7)
        {
            int n = Mathf.Min(budget, _queue.Count);
            for (int i = 0; i < n; i++) { _queued[_queue[i]] = false; Draw(_queue[i]); }
            if (n > 0) _queue.RemoveRange(0, n);
        }

        void Draw(int i)
        {
            int x0 = i % _cx * Size, y0 = i / _cx * Size;
            var c = _chunks[i];
            if (!Field(_mask.Data, _mask.Width, _mask.Height, x0 - 1, y0 - 1, Tex, Tex, true))
            {
                if (c != null) c.Sr.enabled = false;
                return;
            }
            if (c == null)
            {
                _chunks[i] = c = new Chunk { Field = NewField(Tex, Tex), Mat = new Material(_proto) { hideFlags = HideFlags.DontSave } };
                c.Mat.SetTexture("_Field", c.Field);
                c.Mat.SetVector("_Place", new Vector4(x0 - 1, y0 - 1, Tex, Tex));
                c.Sr = Object("Ground " + i, _root, _quad, c.Mat, Order.Ground);
                c.Sr.transform.localPosition = new Vector3(x0, y0, 0);
            }
            c.Sr.enabled = true;
            c.Field.SetPixels32(_out);
            c.Field.Apply(false, false);
        }

        static Texture2D NewField(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };

        static MeshRenderer Object(string name, Transform parent, Mesh mesh, Material mat, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.sortingOrder = order;
            return r;
        }

        // ---------------- distances ----------------

        static float[] _d = new float[0], _s = new float[0], _st = new float[0], _bu = new float[0], _tmp = new float[0];
        static byte[] _in = new byte[0];
        static Color32[] _out = new Color32[0];

        /// <summary>
        /// Fills _out with w x h pixels whose corner is at (x0, y0) of the mask. False if there is no ground at all.
        /// open: beyond the sides the ground goes on as it is at the edge, and below there is always ground.
        /// </summary>
        static bool Field(byte[] data, int dw, int dh, int x0, int y0, int w, int h, bool open)
        {
            int W = w + Pad * 2, H = h + Pad * 2, n = W * H;
            if (_d.Length < n) { _d = new float[n]; _s = new float[n]; _st = new float[n]; _bu = new float[n]; _tmp = new float[n]; _in = new byte[n]; }
            if (_out.Length != w * h) _out = new Color32[w * h];
            int solid = 0, odd = 0;
            for (int y = 0; y < H; y++)
            {
                int my = y0 - Pad + y;
                for (int x = 0; x < W; x++)
                {
                    int mx = x0 - Pad + x, i = y * W + x;
                    byte v = 0;
                    if (open)
                    {
                        if (my < 0) v = Mat.Dirt;
                        else if (my < dh) v = data[my * dw + (mx < 0 ? 0 : mx >= dw ? dw - 1 : mx)];
                    }
                    else if ((uint)mx < (uint)dw && (uint)my < (uint)dh) v = data[my * dw + mx];
                    byte t = (byte)(v & Mat.TypeMask);
                    _in[i] = t == 0 ? (byte)0 : (byte)1;
                    if (t != 0) solid++;
                    _st[i] = t == Mat.Stone ? 1f : 0f; _bu[i] = (v & Mat.Burnt) != 0 && t != 0 ? 1f : 0f;
                    if (t == Mat.Stone || _bu[i] > 0) odd++;
                }
            }
            if (solid == 0) return false;
            if (solid == n && odd == 0)
            {
                var full = new Color32(255, 0, 0, 128);
                for (int i = 0; i < _out.Length; i++) _out[i] = full;
                return true;
            }

            // How far to the nearest pixel of the other kind: two sweeps.
            const float Far = 99f, D = 1.41421f;
            for (int i = 0; i < n; i++) _d[i] = Far;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; byte k = _in[i]; float b = _d[i];
                    if (x > 0) b = Near(b, i - 1, k, 1f);
                    if (y > 0)
                    {
                        b = Near(b, i - W, k, 1f);
                        if (x > 0) b = Near(b, i - W - 1, k, D);
                        if (x < W - 1) b = Near(b, i - W + 1, k, D);
                    }
                    _d[i] = b;
                }
            for (int y = H - 1; y >= 0; y--)
                for (int x = W - 1; x >= 0; x--)
                {
                    int i = y * W + x; byte k = _in[i]; float b = _d[i];
                    if (x < W - 1) b = Near(b, i + 1, k, 1f);
                    if (y < H - 1)
                    {
                        b = Near(b, i + W, k, 1f);
                        if (x < W - 1) b = Near(b, i + W + 1, k, D);
                        if (x > 0) b = Near(b, i + W - 1, k, D);
                    }
                    _d[i] = b;
                }
            for (int i = 0; i < n; i++) { float q = Mathf.Min(_d[i], 12f); _s[i] = _in[i] != 0 ? q : -q; }
            Blur(_s, W, H); Blur(_st, W, H); Blur(_st, W, H); Blur(_bu, W, H); Blur(_bu, W, H); Blur(_bu, W, H);

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y + Pad) * W + x + Pad;
                    float s = _s[i], gx = (_s[i + 1] - _s[i - 1]) * .5f, gy = (_s[i + W] - _s[i - W]) * .5f;
                    float lit = Mathf.Exp(-s * s / 27f) * (.5f * gx - .85f * gy);
                    _out[y * w + x] = new Color32((byte)Mathf.Clamp(127.5f + s * 10.625f, 0, 255), (byte)(_st[i] * 255), (byte)(_bu[i] * 255), (byte)Mathf.Clamp(127.5f + lit * 127f, 0, 255));
                }
            return true;
        }

        static float Near(float b, int j, byte k, float step)
        {
            float q = _in[j] == k ? _d[j] + step : step * .5f;
            return q < b ? q : b;
        }

        /// <summary>A small soft blur, 1-2-1 both ways.</summary>
        static void Blur(float[] a, int W, int H)
        {
            for (int y = 0; y < H; y++)
            {
                int r = y * W;
                _tmp[r] = a[r]; _tmp[r + W - 1] = a[r + W - 1];
                for (int x = 1; x < W - 1; x++) _tmp[r + x] = (a[r + x - 1] + 2 * a[r + x] + a[r + x + 1]) * .25f;
            }
            for (int x = 0; x < W; x++) { a[x] = _tmp[x]; a[(H - 1) * W + x] = _tmp[(H - 1) * W + x]; }
            for (int y = 1; y < H - 1; y++)
            {
                int r = y * W;
                for (int x = 0; x < W; x++) a[r + x] = (_tmp[r + x - W] + 2 * _tmp[r + x] + _tmp[r + x + W]) * .25f;
            }
        }

        // ---------------- lumps ----------------

        sealed class Lump { public FallingIsland F; public Texture2D Field; public Material Mat; public Mesh Mesh; public Transform T; }
        readonly List<Lump> _lumps = new List<Lump>();

        public void AddLump(FallingIsland f)
        {
            var isl = f.Island;
            const int e = 4; // room for the outline
            int w = isl.Width + e * 2, h = isl.Height + e * 2;
            if (!Field(isl.Pixels, isl.Width, isl.Height, -e, -e, w, h, false)) return;
            var l = new Lump { F = f, Field = NewField(w, h), Mat = new Material(_proto) { hideFlags = HideFlags.DontSave } };
            l.Field.SetPixels32(_out); l.Field.Apply(false, true);
            l.Mat.SetTexture("_Field", l.Field);
            l.Mat.SetVector("_Place", new Vector4(isl.OriginX - e, isl.OriginY - e, w, h));
            l.Mesh = Quad(w, h, 0, 0, 1, 1, f.Cx + e, f.Cy + e);
            l.T = Object("Lump", _root, l.Mesh, l.Mat, Order.Ground + 1).transform;
            _lumps.Add(l);
        }

        public void RemoveLump(FallingIsland f)
        {
            for (int i = _lumps.Count - 1; i >= 0; i--)
            {
                if (_lumps[i].F != f) continue;
                Drop(_lumps[i]); _lumps.RemoveAt(i);
            }
        }

        static void Drop(Lump l) { UnityEngine.Object.Destroy(l.T.gameObject); UnityEngine.Object.Destroy(l.Field); UnityEngine.Object.Destroy(l.Mat); UnityEngine.Object.Destroy(l.Mesh); }

        public void MoveLumps(List<FallingIsland> alive)
        {
            for (int i = _lumps.Count - 1; i >= 0; i--)
            {
                var l = _lumps[i];
                if (l.F.Done && !alive.Contains(l.F)) { Drop(l); _lumps.RemoveAt(i); continue; }
                l.T.localPosition = new Vector3(l.F.X, l.F.Y, 0);
                l.T.localRotation = Quaternion.Euler(0, 0, l.F.Angle * Mathf.Rad2Deg);
            }
        }

        public void Destroy()
        {
            foreach (var l in _lumps) Drop(l);
            foreach (var c in _chunks) if (c != null) { UnityEngine.Object.Destroy(c.Field); UnityEngine.Object.Destroy(c.Mat); }
            UnityEngine.Object.Destroy(_quad); UnityEngine.Object.Destroy(_proto);
            foreach (var (t, m, q) in _beyond) { UnityEngine.Object.Destroy(t); UnityEngine.Object.Destroy(m); UnityEngine.Object.Destroy(q); }
            if (_wall != null) { UnityEngine.Object.Destroy(_wall); UnityEngine.Object.Destroy(_wallMat); UnityEngine.Object.Destroy(_full); _rim.Destroy(); }
        }
    }
}
