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
    /// stairs, bubbles of foam, kegs, crates, wheels, sails and the like are pictures.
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
            public bool Turned;                          // stairs with their low end on the left
            public float Ux = 1, Uy;                     // which way the sheet runs, block space
            public Spr Pic; public float PX, PY, KX = 1, KY = 1; // a picture instead: its place and scale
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
        readonly List<Item> _things = new List<Item>(), _planks = new List<Item>();
        readonly Dictionary<string, int> _many = new Dictionary<string, int>();
        readonly SpriteMesh _stairMesh, _foamMesh, _thingsBack, _thingsFront, _ropes;
        readonly Spr _white = Comic.Get("white");
        readonly Spr[] _crack = Comic.Set("crack", 2);
        readonly Spr _chute = Comic.Get("chute");
        readonly Spr[] _cable = Comic.Set("cable", 3);
        readonly Spr _link = Comic.Get("chain");
        /// <summary>Whose cables and chains are pale, see World.By: those that the shot which is being aimed flies past. 0: nobody's.</summary>
        public int Past;
        readonly float[] _pale = new float[4];
        /// <summary>How pale those of an owner are now, 0..1.</summary>
        public float Pale(int of) => of >= 0 && of < _pale.Length ? _pale[of] : 0;
        /// <summary>Middle of the place: what stands to the right of it looks to the left.</summary>
        public float Middle = float.MaxValue;
        sealed class Silk { public float X, Y, A, T, Vx; }
        readonly List<Silk> _silk = new List<Silk>();
        readonly HashSet<Block> _hanging = new HashSet<Block>();
        /// <summary>Carries off the silk of parachutes that have landed.</summary>
        public float Wind;
        readonly Spr[] _stairR = new Spr[3], _stairL = new Spr[3], _foamSpr;
        readonly Spr _foamInk;
        static readonly Dictionary<int, Material> Mats = new Dictionary<int, Material>();

        public BlocksView(Transform parent)
        {
            _root = new GameObject("Blocks").transform;
            _root.SetParent(parent, false);
            _stairMesh = new SpriteMesh("Stairs", _root, Comic.Mat("world"), Order.Stairs);
            _foamMesh = new SpriteMesh("Foam", _root, Comic.Mat("world"), Order.Foam);
            _thingsBack = new SpriteMesh("Things in depth", _root, Comic.Mat("world"), Order.ThingsBack);
            _ropes = new SpriteMesh("Ropes", _root, Comic.Mat("fx"), Order.Things);
            _thingsFront = new SpriteMesh("Things", _root, Comic.Mat("world"), Order.Things);
            for (int i = 0; i < 3; i++) { _stairR[i] = Comic.Get($"stairs{i}_r"); _stairL[i] = Comic.Get($"stairs{i}_l"); }
            _foamSpr = Comic.Set("foam", 3); _foamInk = Comic.Get("foam_ink");
        }

        static string Sheet(byte m) => m switch
        {
            Mat.Straw => "straw", Mat.Wood => "wood", Mat.Glass => "glass", Mat.Brick => "brick", Mat.Concrete => "concrete", Mat.RConcrete => "rconcrete", Mat.Steel => "steel",
            Mat.Stone => "masonry", Mat.Ice => "ice", _ => "wood",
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
            if (b.Pic != null && Picture(it)) { _things.Add(it); return; }

            // Sides, the long ones first (rivets and nails count on it); the grain runs along them.
            int n = Mathf.Min(4, b.Verts.Length), longest = 0; float len = 0;
            for (int i = 0; i < b.Verts.Length; i++)
            {
                var p = b.Verts[i]; var q = b.Verts[(i + 1) % b.Verts.Length];
                float ex = q.x - p.x, ey = q.y - p.y, l = Mathf.Sqrt(ex * ex + ey * ey);
                if (l < len + .5f) continue;
                len = l; longest = i;
                if (!(b.Mat is Mat.Wood or Mat.Steel or Mat.Straw)) continue;
                it.Ux = ex / l; it.Uy = ey / l;
                if (Mathf.Abs(it.Uy) < .12f) { it.Ux = 1; it.Uy = 0; } else if (Mathf.Abs(it.Ux) < .12f) { it.Ux = 0; it.Uy = 1; } else if (it.Ux < 0) { it.Ux = -it.Ux; it.Uy = -it.Uy; }
            }
            int first = n == 4 ? longest & 1 : 0;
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
                    if (it.X == b.X && it.Y == b.Y && it.A == b.Angle && Mathf.Abs(it.Dmg - b.Damage01) < .004f && Mathf.Abs(it.Char - b.Soot) < .004f && Mathf.Abs(it.Acid - b.Acid) < .004f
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
                float k = 1f - .72f * Mathf.Min(1f, b.Soot * 1.2f);
                _stairMesh.Add(it.Turned ? _stairR[s] : _stairL[s], b.X, b.Y, b.Angle * Mathf.Rad2Deg, 1, 1, new Color(k, k * .97f, k * .94f));
            }
            _stairMesh.Flush();
            DrawFoam();
            DrawThings();
            DrawRopes();
        }

        /// <summary>Things with a picture of their own, fitted to the outline of the block.</summary>
        bool Picture(Item it)
        {
            var b = it.B; float w = it.X1 - it.X0, h = it.Y1 - it.Y0;
            _many.TryGetValue(b.Pic, out int n); _many[b.Pic] = n + 1;
            it.PX = (it.X0 + it.X1) * .5f; it.PY = (it.Y0 + it.Y1) * .5f;
            switch (b.Pic)
            {
                case "keg": it.Pic = Comic.Get("keg"); it.PY = it.Y0; it.KX = w / 27f; it.KY = h / 35f; return true;
                case "wheel": case "boulder": it.Pic = Comic.Get(b.Pic); it.PX = it.PY = 0; it.KX = it.KY = w / (100f * 1.02f * .92388f); return true;
                case "cabin": it.Pic = Comic.Get("cabin" + n % 2); it.KX = w / 44f; it.KY = h / 34f; return true;
                case "sail": it.Pic = Comic.Get("sail" + n % 2); it.KX = w / 150f; it.KY = h / 70f; return true;
                case "box": it.Pic = Comic.Get("box" + n % 2); it.KX = w / 36f; it.KY = h / 36f; return true;
                case "bale": it.Pic = Comic.Get("bale"); it.KX = w / 52f; it.KY = h / 36f; return true;
                case "crate": it.Pic = Comic.Get("ironbox"); it.KX = w / 46f; it.KY = h / 36f; return true;
                case "mast": it.Pic = Comic.Get("mast"); it.KX = w / 56f; it.KY = h / 157f; return true;
                case "arm": it.Pic = Comic.Get("arm"); it.KX = w / 166f; it.KY = h / 36f; return true;
                case "slew": it.Pic = Comic.Get("slew"); it.KX = w / 72f; it.KY = h / 42f; return true;
                case "crane_cab": it.Pic = Comic.Get("crane_cab"); it.KX = w / 56f * (b.HomeX > Middle ? -1 : 1); it.KY = h / 60f; return true;
                case "net": it.Pic = Comic.Get("net" + n / 2 % 2); it.KX = w / 113f; it.KY = h / 123f; return true;
                case "cable": it.Pic = _cable[0]; it.KY = (h + 5) / 67f; return true;
                case "chain":       // link after link along the long side, whichever way that runs
                    it.Pic = _link; it.KY = 0;
                    for (int i = 0; i < b.Verts.Length; i++)
                    {
                        var p = b.Verts[i]; var q = b.Verts[(i + 1) % b.Verts.Length]; float l = Mathf.Sqrt((q.x - p.x) * (q.x - p.x) + (q.y - p.y) * (q.y - p.y));
                        if (l > it.KY) { it.KY = l; it.Ux = (q.x - p.x) / l; it.Uy = (q.y - p.y) / l; }
                    }
                    return true;
                case "plank": _planks.Add(it); return false;     // a plank of a rope bridge: wood like any other, with ropes on it
                default: return false;
            }
        }

        static readonly Color32 RopeC = Comic.Hex("bfa066");

        /// <summary>The ropes of the bridges: planks tied end to end, a handrail on cords above them.</summary>
        void DrawRopes()
        {
            if (_planks.Count == 0) return;
            _ropes.Clear();
            for (int n = _planks.Count - 1; n >= 0; n--) if (_planks[n].B.Broken) _planks.RemoveAt(n);
            const float rail = 27;
            for (int pass = 0; pass < 2; pass++)
            {
                float thick = pass == 0 ? 5.2f : 2.4f; Color32 c = pass == 0 ? (Color32)Comic.Ink : RopeC;
                for (int i = 0; i < _planks.Count; i++)
                {
                    var a = _planks[i]; Vector2 top = At(a, 0, a.Y1 + rail), l = At(a, a.X0, a.Y1 - 3), r = At(a, a.X1, a.Y1 - 3);
                    _ropes.Line(_white, At(a, 0, a.Y1 - 4), top, thick * .8f, c);
                    var b = i + 1 < _planks.Count ? _planks[i + 1] : null; var p = i > 0 ? _planks[i - 1] : null;
                    bool next = b != null && b.B.Id == a.B.Id + 1 && (At(b, b.X0, b.Y1 - 3) - r).sqrMagnitude < 45 * 45, last = p != null && p.B.Id == a.B.Id - 1 && (At(p, p.X1, p.Y1 - 3) - l).sqrMagnitude < 45 * 45;
                    if (next) { _ropes.Line(_white, r, At(b, b.X0, b.Y1 - 3), thick, c); _ropes.Line(_white, top, At(b, 0, b.Y1 + rail), thick, c); }
                    else _ropes.Line(_white, top, At(a, a.X1 + 6, a.Y1 + rail - 13), thick, c);
                    if (!last) _ropes.Line(_white, top, At(a, a.X0 - 6, a.Y1 + rail - 13), thick, c);
                }
            }
            _ropes.Flush();
        }
        static Vector2 At(Item i, float x, float y) => new Vector2(i.B.X + x * i.B.C - y * i.B.S, i.B.Y + x * i.B.S + y * i.B.C);

        void DrawThings()
        {
            _thingsBack.Clear(); _thingsFront.Clear();
            float t = Time.time, dt = Time.deltaTime;
            for (int i = 1; i < _pale.Length; i++) _pale[i] = Mathf.MoveTowards(_pale[i], i == Past ? 1 : 0, dt * (i == Past ? 6f : 1.3f));
            for (int n = _things.Count - 1; n >= 0; n--) if (_things[n].B.Broken) { if (_things[n].B.Chute) Let(_things[n].B); _things.RemoveAt(n); }
            foreach (var it in _things)
            {
                var b = it.B; float a = b.Angle * Mathf.Rad2Deg, x = b.X + it.PX * b.C - it.PY * b.S, y = b.Y + it.PX * b.S + it.PY * b.C;
                if (b.Chute) { _hanging.Add(b); _thingsFront.Add(_chute, b.X, b.Y, a * .6f + 3.5f * Mathf.Sin(t * 2.3f + b.Id), 1, 1, SpriteMesh.White); }
                else if (_hanging.Count > 0 && _hanging.Contains(b)) Let(b);
                float k = (1f - .72f * Mathf.Min(1f, b.Soot * 1.2f)) * (1f - .22f * b.Damage01) * (b.Background ? .9f : 1f);
                var c = new Color(k, k * .98f, k * .95f);
                if (b.Acid > .05f) c = Color.Lerp(c, new Color(.66f * k, .95f * k, .36f * k), Mathf.Clamp01(b.Acid) * .85f);
                if (b.Foam > 0) c = Color.Lerp(c, new Color(.96f, 1f, 1f), Mathf.Clamp01(b.Foam / 6f) * .5f);
                var m = b.Background ? _thingsBack : _thingsFront;
                if (b.Rope != null || b.Thin) c.a = 1f - .62f * _pale[b.Of];
                if (it.Pic == _link)
                {
                    int links = Mathf.Max(1, Mathf.RoundToInt(it.KY / 21f)); float step = it.KY / links, ux = it.Ux * b.C - it.Uy * b.S, uy = it.Ux * b.S + it.Uy * b.C, lean = Mathf.Atan2(uy, ux) * Mathf.Rad2Deg - 90f;
                    for (int i = 0; i < links; i++) { float q = (i + .5f) * step - it.KY * .5f; m.Add(_link, x + ux * q, y + uy * q, lean, .86f, step / 24f, c); }
                    continue;
                }
                if (b.Holds > 0)            // a cable: strand after strand gives way, red-hot when it carries more than it can
                {
                    float over = b.Pull / Mathf.Max(1, World.Holds(b));
                    if (over > 1) c = Color.Lerp(c, new Color(1f, .42f, .3f), .55f + .45f * Mathf.Sin(t * 22 + b.Id));
                    m.Add(_cable[b.Damage01 > .55f ? 2 : b.Damage01 > .12f ? 1 : 0], x, y, a, b.Id % 2 == 0 ? 1 : -1, it.KY, c);
                    continue;
                }
                m.Add(it.Pic, x, y, a, it.KX, it.KY, c);
                if (b.Damage01 > .25f && b.Pic is not ("sail" or "net"))
                {
                    float q = Mathf.Min(it.X1 - it.X0, it.Y1 - it.Y0) / 100f;
                    m.Add(_crack[b.Damage01 > .6f ? 1 : 0], b.X, b.Y, a + b.Id * 97, q, q, SpriteMesh.White);
                }
            }
            // Empty parachutes fold up and blow away.
            for (int i = _silk.Count - 1; i >= 0; i--)
            {
                var s = _silk[i]; s.T += dt;
                float u = s.T / 1.1f;
                if (u >= 1) { _silk.RemoveAt(i); continue; }
                s.Vx += (Wind * 14f - s.Vx) * dt * 2f; s.X += s.Vx * dt; s.Y += (26f - 70f * u) * dt; s.A += s.Vx * dt * .5f;
                _thingsFront.Add(_chute, s.X, s.Y, s.A, 1 - .35f * u, Mathf.Lerp(1, .16f, u * u * (3 - 2 * u)), SpriteMesh.White);
            }
            _thingsBack.Flush(); _thingsFront.Flush();
        }

        void Let(Block b) { _hanging.Remove(b); _silk.Add(new Silk { X = b.X, Y = b.Y, A = b.Angle * Mathf.Rad2Deg * .6f }); }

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
                    float k = 1f - .8f * Mathf.Min(1f, b.Soot * 1.3f + b.Damage01 * .25f), s = (r + .4f) / (49f / 65f);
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
                it.X = b.X; it.Y = b.Y; it.A = b.Angle; it.Dmg = b.Damage01; it.Char = b.Soot; it.Acid = b.Acid; it.Soda = b.Foam; it.Eaten = b.Eaten;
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
                    v.Uv = new Vector4(x * it.Ux + y * it.Uy, y * it.Ux - x * it.Uy, x + sx, y + sy);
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
            _stairMesh.Destroy(); _foamMesh.Destroy(); _thingsBack.Destroy(); _thingsFront.Destroy(); _ropes.Destroy();
        }

        /// <summary>Colour and shape of the pieces a material breaks into.</summary>
        public static Color Bits(byte m) => m switch
        {
            Mat.Straw => Comic.Hex("d0ad66"), Mat.Wood => Comic.Hex("a8835c"), Mat.Stairs => Comic.Hex("a8835c"), Mat.Glass => Comic.Hex("cfe6e2"), Mat.Brick => Comic.Hex("b2503a"),
            Mat.Concrete => Comic.Hex("d8cbb0"), Mat.RConcrete => Comic.Hex("a39a8a"), Mat.Steel => Comic.Hex("a39d92"), Mat.Stone => Comic.Hex("a89d88"), Mat.Foam => Comic.Hex("f0d68f"), Mat.Keg => Comic.Hex("8a5a34"), Mat.Ice => Comic.Hex("d3ebf2"), _ => Comic.Hex("7d6a55"),
        };
    }
}
