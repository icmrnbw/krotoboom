using System;
using System.Collections.Generic;
using Krotoboom.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Draws the ground: the mask is cut into squares, each with a small map of distances to the surface that
    /// ComicGround.shader turns into ink, mud and stone. Lumps falling out of it are drawn the same way.
    /// The maps are made on the worker threads: a crater shows one frame after the blast and costs the game nothing.
    /// </summary>
    public sealed class GroundView
    {
        const int Size = 128, Tex = Size + 2, Pad = 13, Win = Tex + Pad * 2;

        readonly TerrainMask _mask;
        readonly Transform _root;
        readonly int _cx, _cy;
        readonly Chunk[] _chunks;
        readonly List<int> _queue = new List<int>();
        readonly bool[] _queued;
        readonly Mesh _quad;
        readonly Material _proto;
        readonly Color _mud;
        readonly string _sheet;

        /// <summary>One square. Deep in the ground it has no map of its own: it shares one that says "solid".</summary>
        sealed class Chunk { public Texture2D Field; public Material Mat; public MeshRenderer Sr; }

        /// <summary>A square being worked on.</summary>
        sealed class Work
        {
            public int Chunk; public JobHandle Job;
            public NativeArray<byte> Cells = new NativeArray<byte>(Win * Win, Allocator.Persistent);
            public NativeArray<Color32> Out = new NativeArray<Color32>(Tex * Tex, Allocator.Persistent);
            public NativeArray<int> Kind = new NativeArray<int>(1, Allocator.Persistent);
            public void Dispose() { Job.Complete(); Cells.Dispose(); Out.Dispose(); Kind.Dispose(); }
        }
        readonly List<Work> _busy = new List<Work>();
        readonly Stack<Work> _idle = new Stack<Work>();
        readonly byte[] _window = new byte[Win * Win];
        readonly Texture2D _solid;

        /// <summary>Is the whole picture up to date?</summary>
        public bool Ready => _queue.Count == 0 && _busy.Count == 0;

        /// <param name="sheet">What the soft part of the ground looks like: mud, or the wall of a skyscraper.</param>
        public GroundView(TerrainMask mask, Transform parent, float waterLevel, Color mud, string sheet = "sheet_ground")
        {
            _mask = mask; _mud = mud; _sheet = sheet;
            _root = new GameObject("Ground").transform;
            _root.SetParent(parent, false);
            _cx = (mask.Width + Size - 1) / Size; _cy = (mask.Height + Size - 1) / Size;
            _chunks = new Chunk[_cx * _cy]; _queued = new bool[_cx * _cy];
            _quad = Quad(Size, Size, 1f / Tex, 1f / Tex, (Tex - 1f) / Tex, (Tex - 1f) / Tex);
            _proto = NewMaterial(waterLevel, mud);
            _solid = NewField(1, 1); _solid.SetPixels32(new[] { new Color32(255, 0, 0, 128) }); _solid.Apply(false, true);
            for (int i = 0; i < _chunks.Length; i++) { _queued[i] = true; _queue.Add(i); }
            while (!Ready) Update(24);
            Beyond(false); Beyond(true);
        }

        /// <summary>
        /// Beyond the sides of the map the ground goes on just as high as it is at the edge: one long
        /// rectangle whose map of distances is a single column. Only a shaking camera ever sees a strip of it:
        /// this ground cannot be blown up (see GameMap.Widen).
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

        Material NewMaterial(float water, Color mud)
        {
            var m = Comic.NewMaterial("ComicGround");
            m.mainTexture = Comic.Tex(_sheet);
            m.SetTexture("_Stone", Comic.Tex("sheet_masonry"));
            m.SetTexture("_Marks", Comic.Tex("marks"));
            m.SetVector("_Water", new Vector4(water, 1, 1, 1));
            m.SetColor("_Mud", mud);
            return m;
        }

        // ---------------- the back of caves ----------------

        Mesh _wall; Material _wallMat; SpriteMesh _rim;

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
            _wallMat = NewMaterial(100000, _mud * .8f);
            _wallMat.SetFloat("_Dim", .34f);
            _wallMat.SetTexture("_Field", _solid); _wallMat.SetVector("_Place", new Vector4(0, 0, W, H));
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

        /// <summary>Shows what was started in the frame before and starts on some of the waiting squares.</summary>
        public void Update(int budget = 12)
        {
            foreach (var w in _busy) { w.Job.Complete(); Show(w); _idle.Push(w); }
            _busy.Clear();
            int n = Mathf.Min(budget, _queue.Count);
            for (int i = 0; i < n; i++)
            {
                int c = _queue[i]; _queued[c] = false;
                var w = _idle.Count > 0 ? _idle.Pop() : new Work();
                w.Chunk = c;
                Window(_mask.Data, _mask.Width, _mask.Height, c % _cx * Size - 1 - Pad, c / _cx * Size - 1 - Pad, Win, Win, true, _window);
                w.Cells.CopyFrom(_window);
                w.Job = new FieldJob { Cells = w.Cells, W = Win, H = Win, Out = w.Out, Kind = w.Kind }.Schedule();
                _busy.Add(w);
            }
            if (n == 0) return;
            _queue.RemoveRange(0, n);
            JobHandle.ScheduleBatchedJobs();
        }

        void Show(Work w)
        {
            int i = w.Chunk, kind = w.Kind[0];
            var c = _chunks[i];
            if (kind == FieldJob.Air) { if (c != null) c.Sr.enabled = false; return; }
            if (c == null)
            {
                int x0 = i % _cx * Size, y0 = i / _cx * Size;
                _chunks[i] = c = new Chunk { Mat = new Material(_proto) { hideFlags = HideFlags.DontSave } };
                c.Mat.SetVector("_Place", new Vector4(x0 - 1, y0 - 1, Tex, Tex));
                c.Mat.SetTexture("_Field", _solid);
                c.Sr = Object("Ground " + i, _root, _quad, c.Mat, Order.Ground);
                c.Sr.transform.localPosition = new Vector3(x0, y0, 0);
            }
            c.Sr.enabled = true;
            if (kind == FieldJob.Full)
            {
                if (c.Field == null) return;
                c.Mat.SetTexture("_Field", _solid); UnityEngine.Object.Destroy(c.Field); c.Field = null;
                return;
            }
            if (c.Field == null) { c.Field = NewField(Tex, Tex); c.Mat.SetTexture("_Field", c.Field); }
            c.Field.SetPixelData(w.Out, 0);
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

        /// <summary>
        /// Copies W x H cells whose corner is at (x0, y0) of the mask.
        /// open: beyond the sides the ground goes on as it is at the edge, and below there is always ground.
        /// </summary>
        static void Window(byte[] data, int dw, int dh, int x0, int y0, int W, int H, bool open, byte[] to)
        {
            int from = Mathf.Clamp(-x0, 0, W), until = Mathf.Clamp(dw - x0, 0, W);   // the part of a row that lies on the map
            for (int y = 0; y < H; y++)
            {
                int my = y0 + y, r = y * W;
                if (my < 0 || my >= dh) { Array.Fill(to, open && my < 0 ? Mat.Dirt : Mat.Air, r, W); continue; }
                if (from > 0) Array.Fill(to, open ? data[my * dw] : Mat.Air, r, from);
                if (until > from) Buffer.BlockCopy(data, my * dw + x0 + from, to, r + from, until - from);
                if (until < W) Array.Fill(to, open ? data[my * dw + dw - 1] : Mat.Air, r + until, W - until);
            }
        }

        /// <summary>
        /// The map of distances for one window. Red: how deep in the ground (12 px either way), green: stone, blue: burnt,
        /// alpha: light on the slopes. The window has Pad cells more on every side than the picture.
        /// </summary>
        [BurstCompile(CompileSynchronously = true)]
        struct FieldJob : IJob
        {
            public const int Air = 0, Full = 1, Mixed = 2;
            [ReadOnly] public NativeArray<byte> Cells;
            public int W, H;
            [WriteOnly] public NativeArray<Color32> Out;
            [WriteOnly] public NativeArray<int> Kind;

            public void Execute()
            {
                int n = W * H, solid = 0, stone = 0, burnt = 0;
                for (int i = 0; i < n; i++)
                {
                    int v = Cells[i], t = v & Mat.TypeMask;
                    if (t == 0) continue;
                    solid++;
                    if (t == Mat.Stone) stone++;
                    if ((v & Mat.Burnt) != 0) burnt++;
                }
                Kind[0] = solid == 0 ? Air : solid == n && stone + burnt == 0 ? Full : Mixed;
                if (solid == 0 || solid == n && stone + burnt == 0) return;

                var d = new NativeArray<float>(n, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                var s = new NativeArray<float>(n, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                var st = new NativeArray<float>(n, Allocator.Temp, NativeArrayOptions.ClearMemory);
                var bu = new NativeArray<float>(n, Allocator.Temp, NativeArrayOptions.ClearMemory);
                var tmp = new NativeArray<float>(n, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                var k = new NativeArray<byte>(n, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                for (int i = 0; i < n; i++)
                {
                    int v = Cells[i], t = v & Mat.TypeMask;
                    k[i] = (byte)(t != 0 ? 1 : 0);
                    if (t == Mat.Stone) st[i] = 1;
                    if (t != 0 && (v & Mat.Burnt) != 0) bu[i] = 1;
                }

                // How far to the nearest cell of the other kind: two sweeps.
                const float D = 1.41421f;
                for (int i = 0; i < n; i++) d[i] = 99f;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x; byte q = k[i]; float b = d[i];
                        if (x > 0) b = Near(b, k[i - 1] == q, d[i - 1], 1f);
                        if (y > 0)
                        {
                            b = Near(b, k[i - W] == q, d[i - W], 1f);
                            if (x > 0) b = Near(b, k[i - W - 1] == q, d[i - W - 1], D);
                            if (x < W - 1) b = Near(b, k[i - W + 1] == q, d[i - W + 1], D);
                        }
                        d[i] = b;
                    }
                for (int y = H - 1; y >= 0; y--)
                    for (int x = W - 1; x >= 0; x--)
                    {
                        int i = y * W + x; byte q = k[i]; float b = d[i];
                        if (x < W - 1) b = Near(b, k[i + 1] == q, d[i + 1], 1f);
                        if (y < H - 1)
                        {
                            b = Near(b, k[i + W] == q, d[i + W], 1f);
                            if (x < W - 1) b = Near(b, k[i + W + 1] == q, d[i + W + 1], D);
                            if (x > 0) b = Near(b, k[i + W - 1] == q, d[i + W - 1], D);
                        }
                        d[i] = b;
                    }
                for (int i = 0; i < n; i++) { float q = Mathf.Min(d[i], 12f); s[i] = k[i] != 0 ? q : -q; }
                Blur(s, tmp);
                if (stone > 0) { Blur(st, tmp); Blur(st, tmp); }
                if (burnt > 0) { Blur(bu, tmp); Blur(bu, tmp); Blur(bu, tmp); }

                int w = W - Pad * 2, h = H - Pad * 2;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = (y + Pad) * W + x + Pad;
                        float q = s[i], gx = (s[i + 1] - s[i - 1]) * .5f, gy = (s[i + W] - s[i - W]) * .5f;
                        float lit = Mathf.Exp(-q * q / 27f) * (.5f * gx - .85f * gy);
                        Out[y * w + x] = new Color32((byte)Mathf.Clamp(127.5f + q * 10.625f, 0, 255), (byte)(st[i] * 255), (byte)(bu[i] * 255), (byte)Mathf.Clamp(127.5f + lit * 127f, 0, 255));
                    }
            }

            static float Near(float b, bool same, float there, float step) => Mathf.Min(b, same ? there + step : step * .5f);

            /// <summary>A small soft blur, 1-2-1 both ways.</summary>
            void Blur(NativeArray<float> a, NativeArray<float> t)
            {
                for (int y = 0; y < H; y++)
                {
                    int r = y * W;
                    t[r] = a[r]; t[r + W - 1] = a[r + W - 1];
                    for (int x = 1; x < W - 1; x++) t[r + x] = (a[r + x - 1] + 2 * a[r + x] + a[r + x + 1]) * .25f;
                }
                for (int x = 0; x < W; x++) { a[x] = t[x]; a[(H - 1) * W + x] = t[(H - 1) * W + x]; }
                for (int i = W; i < (H - 1) * W; i++) a[i] = (t[i - W] + 2 * t[i] + t[i + W]) * .25f;
            }
        }

        // ---------------- lumps ----------------

        sealed class Lump { public FallingIsland F; public Texture2D Field; public Material Mat; public Mesh Mesh; public Transform T; public int Stay; }
        readonly List<Lump> _lumps = new List<Lump>();

        public void AddLump(FallingIsland f)
        {
            var isl = f.Island;
            const int e = 4; // room for the outline
            int w = isl.Width + e * 2, h = isl.Height + e * 2;
            int W = w + Pad * 2, H = h + Pad * 2;
            var window = new byte[W * H];
            Window(isl.Pixels, isl.Width, isl.Height, -e - Pad, -e - Pad, W, H, false, window);
            var cells = new NativeArray<byte>(window, Allocator.TempJob); var kind = new NativeArray<int>(1, Allocator.TempJob);
            var px = new NativeArray<Color32>(w * h, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            new FieldJob { Cells = cells, W = W, H = H, Out = px, Kind = kind }.Run();
            var l = kind[0] == FieldJob.Air ? null : new Lump { F = f, Field = NewField(w, h), Mat = new Material(_proto) { hideFlags = HideFlags.DontSave } };
            if (l != null) { l.Field.SetPixelData(px, 0); l.Field.Apply(false, true); }
            cells.Dispose(); kind.Dispose(); px.Dispose();
            if (l == null) return;
            l.Mat.SetTexture("_Field", l.Field);
            l.Mat.SetVector("_Place", new Vector4(isl.OriginX - e, isl.OriginY - e, w, h));
            l.Mesh = Quad(w, h, 0, 0, 1, 1, f.Cx + e, f.Cy + e);
            l.T = Object("Lump", _root, l.Mesh, l.Mat, Order.Ground + 1).transform;
            _lumps.Add(l);
        }

        static void Drop(Lump l) { UnityEngine.Object.Destroy(l.T.gameObject); UnityEngine.Object.Destroy(l.Field); UnityEngine.Object.Destroy(l.Mat); UnityEngine.Object.Destroy(l.Mesh); }

        public void MoveLumps(List<FallingIsland> alive)
        {
            for (int i = _lumps.Count - 1; i >= 0; i--)
            {
                var l = _lumps[i];
                if (l.F.Done && !alive.Contains(l.F))
                {
                    // It is part of the ground again and stays until the ground shows it.
                    if (l.F.Sunk || Ready || ++l.Stay > 6) { Drop(l); _lumps.RemoveAt(i); }
                    continue;
                }
                l.T.localPosition = new Vector3(l.F.X, l.F.Y, 0);
                l.T.localRotation = Quaternion.Euler(0, 0, l.F.Angle * Mathf.Rad2Deg);
            }
        }

        public void Destroy()
        {
            foreach (var w in _busy) w.Dispose();
            foreach (var w in _idle) w.Dispose();
            _busy.Clear(); _idle.Clear();
            foreach (var l in _lumps) Drop(l);
            foreach (var c in _chunks) if (c != null) { if (c.Field != null) UnityEngine.Object.Destroy(c.Field); UnityEngine.Object.Destroy(c.Mat); }
            UnityEngine.Object.Destroy(_quad); UnityEngine.Object.Destroy(_proto); UnityEngine.Object.Destroy(_solid);
            foreach (var (t, m, q) in _beyond) { UnityEngine.Object.Destroy(t); UnityEngine.Object.Destroy(m); UnityEngine.Object.Destroy(q); }
            if (_wall != null) { UnityEngine.Object.Destroy(_wall); UnityEngine.Object.Destroy(_wallMat); _rim.Destroy(); }
        }
    }
}
