using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Krotoboom.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Krotoboom.Game
{
    /// <summary>
    /// Draws all building blocks: one mesh per material and depth, cut and shaded by ComicBlock.shader;
    /// stairs and bubbles of foam are pictures.
    /// </summary>
    public sealed class BlocksView
    {
        [StructLayout(LayoutKind.Sequential)] struct Vert { public Vector3 P; public Vector4 Uv, E, K, M, N; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord4, VertexAttributeFormat.Float32, 4),
        };
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        const float Pad = 5f;

        /// <summary>A block with everything that does not change about it.</summary>
        sealed class Item
        {
            public Block B;
            public float X0, Y0, X1, Y1;                 // outline bounds, block space
            public readonly float[] Nx = new float[4], Ny = new float[4], D = new float[4]; // sides: inward normal and distance of the centre
            public int Sides;
            public bool Turned;                          // the sheet runs along the block's y
            public float Seed;
            // what was drawn last
            public float X = float.NaN, Y, A, Dmg, Char, Acid, Soda, Eaten;
            public bool Gone;
        }

        sealed class Group
        {
            public readonly List<Item> Items = new List<Item>();
            public Mesh Mesh; public MeshRenderer Renderer; public Vert[] V = Array.Empty<Vert>();
            public int Cap; public bool Dirty = true, Back;
        }

        readonly Transform _root;
        readonly Dictionary<int, Group> _groups = new Dictionary<int, Group>();
        readonly List<Item> _stairs = new List<Item>(), _foam = new List<Item>();
        readonly SpriteMesh _stairMesh, _foamMesh;
        readonly Spr[] _stairR = new Spr[3], _stairL = new Spr[3], _foamSpr;
        readonly Spr _foamInk;
        static readonly Dictionary<int, Material> Mats = new Dictionary<int, Material>();

        public BlocksView(Transform parent)
        {
            _root = new GameObject("Blocks").transform;
            _root.SetParent(parent, false);
            _stairMesh = new SpriteMesh("Stairs", _root, Comic.Mat("world"), Order.Stairs);
            _foamMesh = new SpriteMesh("Foam", _root, Comic.Mat("world"), Order.Foam);
            for (int i = 0; i < 3; i++) { _stairR[i] = Comic.Get($"stairs{i}_r"); _stairL[i] = Comic.Get($"stairs{i}_l"); }
            _foamSpr = Comic.Set("foam", 3); _foamInk = Comic.Get("foam_ink");
        }

        static string Sheet(byte m) => m switch
        {
            Mat.Straw => "straw", Mat.Wood => "wood", Mat.Glass => "glass", Mat.Brick => "brick", Mat.Concrete => "concrete", Mat.RConcrete => "rconcrete", Mat.Steel => "steel",
            Mat.Stone => "masonry", _ => "wood",
        };

        static Material Material(byte mat)
        {
            if (Mats.TryGetValue(mat, out var m) && m != null) return m;
            m = Comic.NewMaterial("ComicBlock");
            var tex = Comic.Tex("sheet_" + Sheet(mat));
            float w = tex.width * .5f, h = tex.height * .5f;
            m.mainTexture = tex;
            m.SetTexture("_Marks", Comic.Tex("marks"));
            m.SetVector("_Sheet", new Vector4(w, h, w / (1.41421f * Mathf.Round(w / (1.41421f * 2.8f))), 0));
            m.SetVector("_Kind", new Vector4(mat == Mat.Steel ? 1 : 0, mat == Mat.Wood ? 1 : 0, mat == Mat.Glass ? 1 : 0, mat == Mat.Straw ? 1 : 0));
            return Mats[mat] = m;
        }

        public void Add(Block b)
        {
            var it = new Item { B = b, X0 = float.MaxValue, Y0 = float.MaxValue, X1 = float.MinValue, Y1 = float.MinValue, Seed = (b.Id * 0.61803f) % 1f };
            foreach (var v in b.Verts)
            {
                it.X0 = Mathf.Min(it.X0, v.x); it.Y0 = Mathf.Min(it.Y0, v.y);
                it.X1 = Mathf.Max(it.X1, v.x); it.Y1 = Mathf.Max(it.Y1, v.y);
            }
            if (b.IsStairs) { it.Turned = b.Verts.Length > 0 && LowEndLeft(b); _stairs.Add(it); return; }
            if (b.IsFoam) { _foam.Add(it); return; }

            // Sides, the long ones first (rivets and nails count on it).
            bool grain = b.Mat is Mat.Wood or Mat.Steel or Mat.Straw;
            bool tall = it.Y1 - it.Y0 > it.X1 - it.X0;
            it.Turned = grain && tall;
            int n = Mathf.Min(4, b.Verts.Length), first = n == 4 && tall ? 1 : 0;
            for (int i = 0; i < 4; i++) { it.Nx[i] = 0; it.Ny[i] = 0; it.D[i] = 1000f; }
            for (int i = 0; i < n; i++)
            {
                var p = b.Verts[(i + first) % n]; var q = b.Verts[(i + first + 1) % n];
                float ex = q.x - p.x, ey = q.y - p.y, l = Mathf.Sqrt(ex * ex + ey * ey) + 1e-6f;
                it.Nx[i] = -ey / l; it.Ny[i] = ex / l;           // counter-clockwise: inside is on the left
                it.D[i] = -(p.x * it.Nx[i] + p.y * it.Ny[i]);
            }
            it.Sides = n;

            int order = b.Background ? Order.Posts : b.Layer == BlockLayer.Beam ? Order.Beams : Order.Walls;
            int key = b.Mat * 1000 + order + 500;
            if (!_groups.TryGetValue(key, out var g))
            {
                g = new Group { Back = b.Background };
                var go = new GameObject($"{Sheet(b.Mat)} {order}");
                go.transform.SetParent(_root, false);
                g.Mesh = new Mesh { hideFlags = HideFlags.DontSave };
                g.Mesh.MarkDynamic();
                g.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
                go.AddComponent<MeshFilter>().sharedMesh = g.Mesh;
                g.Renderer = go.AddComponent<MeshRenderer>();
                g.Renderer.sharedMaterial = Material(b.Mat); g.Renderer.sortingOrder = order;
                _groups[key] = g;
            }
            g.Items.Add(it); g.Dirty = true;
        }

        static bool LowEndLeft(Block b)
        {
            // The highest corner is over the high end.
            float x = 0, y = float.MinValue;
            foreach (var v in b.Verts) if (v.y > y) { y = v.y; x = v.x; }
            return x > 0;
        }

        public void Update()
        {
            foreach (var g in _groups.Values)
            {
                foreach (var it in g.Items)
                {
                    var b = it.B;
                    if (it.Gone) continue;
                    if (b.Broken) { it.Gone = true; g.Dirty = true; continue; }
                    if (it.X == b.X && it.Y == b.Y && it.A == b.Angle && Mathf.Abs(it.Dmg - b.Damage01) < .004f && Mathf.Abs(it.Char - b.Charred) < .004f && Mathf.Abs(it.Acid - b.Acid) < .004f
                        && Mathf.Abs(it.Soda - b.Foam) < .2f && it.Eaten == b.Eaten) continue;
                    g.Dirty = true;
                }
                if (g.Dirty) Rebuild(g);
            }

            _stairMesh.Clear();
            foreach (var it in _stairs)
            {
                var b = it.B;
                if (b.Broken) continue;
                int s = b.Damage01 > .66f ? 2 : b.Damage01 > .28f ? 1 : 0;
                float k = 1f - .72f * Mathf.Min(1f, b.Charred * 1.2f);
                _stairMesh.Add(it.Turned ? _stairR[s] : _stairL[s], b.X, b.Y, b.Angle * Mathf.Rad2Deg, 1, 1, new Color(k, k * .97f, k * .94f));
            }
            _stairMesh.Flush();
            DrawFoam();
        }

        void DrawFoam()
        {
            _foamMesh.Clear();
            for (int pass = 0; pass < 2; pass++)
                for (int i = _foam.Count - 1; i >= 0; i--)
                {
                    var b = _foam[pass == 0 ? i : _foam.Count - 1 - i].B;
                    if (b.Broken) { if (pass == 0) _foam.RemoveAt(i); continue; }
                    // Swells with a little overshoot, then sits a bit flatter than round.
                    float g = b.Grow, r = b.Radius * (g < 1 ? 1.16f * Mathf.Sin(g * 1.95f) / Mathf.Sin(1.95f) * Mathf.Min(1, g * 2.2f + .25f) - .16f * g : 1f);
                    float a = b.Angle * Mathf.Rad2Deg;
                    if (pass == 0) { float q = (r + 2.1f) / (57f / 65f); _foamMesh.Add(_foamInk, b.X, b.Y, a, q, q, SpriteMesh.White); continue; }
                    float k = 1f - .8f * Mathf.Min(1f, b.Charred * 1.3f + b.Damage01 * .25f), s = (r + .4f) / (49f / 65f);
                    Color c = b.Acid > .1f ? new Color(.78f * k, .95f * k, .55f * k) : new Color(k, k * .98f, k * .95f);
                    // The picture keeps its light side up whatever way the bubble rolls: only a nudge of the real turn.
                    _foamMesh.Add(_foamSpr[b.Id % 3], b.X, b.Y, Mathf.Clamp(Mathf.DeltaAngle(0, a), -35, 35) * .5f, s, s, c);
                }
            _foamMesh.Flush();
        }

        void Rebuild(Group g)
        {
            g.Dirty = false;
            int n = 0;
            if (g.V.Length < g.Items.Count * 4) g.V = new Vert[Mathf.NextPowerOfTwo(g.Items.Count * 4)];
            foreach (var it in g.Items)
            {
                if (it.Gone) continue;
                var b = it.B;
                it.X = b.X; it.Y = b.Y; it.A = b.Angle; it.Dmg = b.Damage01; it.Char = b.Charred; it.Acid = b.Acid; it.Soda = b.Foam; it.Eaten = b.Eaten;
                float c = Mathf.Cos(b.Angle), s = Mathf.Sin(b.Angle);
                Vector4 k = default;
                for (int i = 0; i < 4; i++)
                {
                    float nx = it.Nx[i] * c - it.Ny[i] * s, ny = it.Nx[i] * s + it.Ny[i] * c;
                    k[i] = .5f * nx - .85f * ny;
                }
                var m = new Vector4(it.Dmg, it.Char, Mathf.Clamp01(it.Acid), Mathf.Clamp01(it.Soda / 6f));
                var e = new Vector4(it.Eaten, g.Back ? .74f : 1f, g.Back ? -.10f : 0f, it.Seed);
                float sx = b.Id * 37.7f % 256, sy = b.Id * 91.3f % 256;
                for (int i = 0; i < 4; i++)
                {
                    float x = i is 0 or 3 ? it.X0 - Pad : it.X1 + Pad, y = i < 2 ? it.Y0 - Pad : it.Y1 + Pad;
                    ref var v = ref g.V[n++];
                    v.P = new Vector3(b.X + x * c - y * s, b.Y + x * s + y * c, 0);
                    v.Uv = it.Turned ? new Vector4(y, -x, x + sx, y + sy) : new Vector4(x, y, x + sx, y + sy);
                    for (int j = 0; j < 4; j++) v.E[j] = it.D[j] + it.Nx[j] * x + it.Ny[j] * y;
                    v.K = k; v.M = m; v.N = e;
                }
            }
            g.Renderer.enabled = n > 0;
            if (n == 0) return;
            if (n > g.Cap)
            {
                g.Cap = g.V.Length;
                g.Mesh.SetVertexBufferParams(g.Cap, Layout);
                var idx = new ushort[g.Cap / 4 * 6];
                for (int q = 0; q < g.Cap / 4; q++)
                {
                    int a = q * 4, z = q * 6;
                    idx[z] = (ushort)a; idx[z + 1] = (ushort)(a + 2); idx[z + 2] = (ushort)(a + 1); idx[z + 3] = (ushort)a; idx[z + 4] = (ushort)(a + 3); idx[z + 5] = (ushort)(a + 2);
                }
                g.Mesh.SetIndexBufferParams(idx.Length, IndexFormat.UInt16);
                g.Mesh.SetIndexBufferData(idx, 0, 0, idx.Length, Quiet);
            }
            g.Mesh.SetVertexBufferData(g.V, 0, 0, n, 0, Quiet);
            g.Mesh.subMeshCount = 1;
            g.Mesh.SetSubMesh(0, new SubMeshDescriptor(0, n / 4 * 6) { vertexCount = n, bounds = g.Mesh.bounds }, Quiet);
        }

        public void Destroy()
        {
            foreach (var g in _groups.Values) UnityEngine.Object.Destroy(g.Mesh);
            _stairMesh.Destroy(); _foamMesh.Destroy();
        }

        /// <summary>Colour and shape of the pieces a material breaks into.</summary>
        public static Color Bits(byte m) => m switch
        {
            Mat.Straw => Comic.Hex("d0ad66"), Mat.Wood => Comic.Hex("a8835c"), Mat.Stairs => Comic.Hex("a8835c"), Mat.Glass => Comic.Hex("cfe6e2"), Mat.Brick => Comic.Hex("b2503a"),
            Mat.Concrete => Comic.Hex("d8cbb0"), Mat.RConcrete => Comic.Hex("a39a8a"), Mat.Steel => Comic.Hex("a39d92"), Mat.Stone => Comic.Hex("a89d88"), Mat.Foam => Comic.Hex("f0d68f"), _ => Comic.Hex("7d6a55"),
        };
    }
}
