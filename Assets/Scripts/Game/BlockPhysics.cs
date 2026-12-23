using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Moves building blocks with Unity's 2D physics (Box2D, the engine physics puzzle games use).
    /// Every block is a Rigidbody2D that is always alive; the ground mask gets edge colliders that are
    /// rebuilt where explosions change it. The simulation is stepped by hand from World.Step, so it
    /// runs in lockstep with moles and shots. Physics works in metres: 100 px = 1 m.
    /// </summary>
    public sealed class BlockPhysics : IBlockPhysics, System.IDisposable
    {
        public const float Scale = 0.01f;
        const int Chunk = 64;
        const float LinearDamping = 0.05f, AngularDamping = 0.1f, SettleDamping = 20f;

        readonly TerrainMask _mask;
        readonly GameObject _root, _groundRoot;
        readonly Dictionary<int, GameObject> _chunks = new Dictionary<int, GameObject>();
        readonly PhysicsMaterial2D[] _mats = new PhysicsMaterial2D[16];
        readonly PhysicsMaterial2D _groundMat;

        sealed class Handle
        {
            public GameObject Go;
            public Rigidbody2D Body;          // the body that moves this block (the parent's when bolted on)
            public Collider2D Collider;
            public Block Block;
            public Handle Parent;             // set while bolted to another block
            public Vector2 LocalPos;          // pose relative to the parent body
            public float LocalAngle;
            public readonly List<Handle> Children = new List<Handle>();
            public bool Still;                // held back a little because it hardly moves
            public TargetJoint2D Nail;        // holds it where it was built, weakly
            public Vector2 Home;
        }

        sealed class Contact : MonoBehaviour
        {
            public Block Block;
            public Dictionary<Collider2D, Block> Lookup;
            void OnCollisionEnter2D(Collision2D c) => Hit(c);
            void Hit(Collision2D c)
            {
                float v = c.relativeVelocity.magnitude / Scale;
                if (v <= Block.PendingImpact) return;
                Block.PendingImpact = v;
                Lookup.TryGetValue(c.collider, out var other);
                Block.PendingOther = other;
            }
        }

        readonly Dictionary<Collider2D, Block> _lookup = new Dictionary<Collider2D, Block>();

        /// <summary>Foam glued to a block or to the ground.</summary>
        sealed class Seam { public Handle A, B; public FixedJoint2D Joint; public Vector2 At; }
        readonly List<Seam> _seams = new List<Seam>();
        const int GroundLayer = 30, FrameLayer = 29, FrontLayer = 28;
        // How hard foam bends and when a seam tears (in the engine's units: 100 px = 1 m, a bubble weighs about 0.05 N).
        const float SeamStiffness = 50f, SeamDamping = 1f, SeamForce = 13f, SeamTorque = 1.3f;
        const float FoamDamping = 0.8f, FoamSpin = 1.5f, WaterDamping = 5f;

        public BlockPhysics(TerrainMask mask, Transform parent = null)
        {
            _mask = mask;
            _root = new GameObject("BlockPhysics");
            if (parent != null) _root.transform.SetParent(parent, false);
            _groundRoot = new GameObject("Ground");
            _groundRoot.transform.SetParent(_root.transform, false);
            Physics2D.simulationMode = SimulationMode2D.Script;
            Physics2D.gravity = new Vector2(0, -World.Gravity * Scale);
            Physics2D.velocityIterations = 24;
            Physics2D.positionIterations = 8;
            Physics2D.defaultContactOffset = 0.005f;
            // Tall stacks creep slower than 7 px/s and should rest. The sooner they do, the less a tower
            // leans each time it is woken.
            Physics2D.linearSleepTolerance = 0.07f;
            Physics2D.angularSleepTolerance = 3f;
            Physics2D.timeToSleep = 0.28f;
            Physics2D.IgnoreLayerCollision(FrontLayer, FrameLayer, true);
            _groundMat = new PhysicsMaterial2D("ground") { friction = 0.8f, bounciness = 0f };
        }

        PhysicsMaterial2D MatFor(byte m)
        {
            return _mats[m] ??= new PhysicsMaterial2D(Materials.Name(m)) { friction = Materials.Friction(m), bounciness = 0.02f };
        }

        public void Add(Block b)
        {
            // Posts stand in depth: they hold beams but pass through walls, sills, stairs and foam. This goes by
            // layers: telling colliders in pairs to ignore each other wakes both, and with them whole towers.
            var go = new GameObject("Block" + b.Id) { layer = b.Layer == BlockLayer.Frame ? FrameLayer : b.Layer == BlockLayer.Front ? FrontLayer : 0 };
            go.transform.SetParent(_root.transform, false);
            go.transform.position = new Vector3(b.X * Scale, b.Y * Scale, 0);
            go.transform.rotation = Quaternion.Euler(0, 0, b.Angle * Mathf.Rad2Deg);
            var rb = MakeBody(go);
            var col = go.AddComponent<PolygonCollider2D>();
            var pts = new Vector2[b.Verts.Length];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(b.Verts[i].x * Scale, b.Verts[i].y * Scale);
            col.SetPath(0, pts);
            col.density = Materials.Density(b.Mat);
            col.sharedMaterial = MatFor(b.Mat);
            rb.useAutoMass = true;
            if (b.IsFoam) { rb.linearDamping = FoamDamping; rb.angularDamping = FoamSpin; rb.sleepMode = RigidbodySleepMode2D.StartAwake; }
            var contact = go.AddComponent<Contact>();
            contact.Block = b; contact.Lookup = _lookup;
            _lookup[col] = b;
            b.View = new Handle { Go = go, Body = rb, Collider = col, Block = b };

        }

        static Rigidbody2D MakeBody(GameObject go)
        {
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            // Discrete: continuous (bullet) mode makes tightly packed stacks pop apart.
            rb.collisionDetectionMode = CollisionDetectionMode2D.Discrete;
            rb.sleepMode = RigidbodySleepMode2D.StartAsleep;
            rb.interpolation = RigidbodyInterpolation2D.None;
            rb.linearDamping = LinearDamping; rb.angularDamping = AngularDamping;
            rb.useAutoMass = true;
            return rb;
        }

        /// <summary>
        /// Bolts block a on to block b. A joint between two bodies sags under load (the solver is
        /// iterative), so the bolted block becomes a second collider of b's body instead: rigid,
        /// it moves with b until either of them is destroyed.
        /// </summary>
        public void Joint(Block a, Block b, float jointX, float jointY)
        {
            if (!(a.View is Handle ha) || !(b.View is Handle hb) || ha.Parent != null || hb.Parent != null) return;
            Object.DestroyImmediate(ha.Body);
            ha.Go.transform.SetParent(hb.Go.transform, true);
            ha.Body = hb.Body; ha.Parent = hb; hb.Children.Add(ha);
            ha.LocalPos = ha.Go.transform.localPosition;
            ha.LocalAngle = ha.Go.transform.localEulerAngles.z * Mathf.Deg2Rad;
        }

        // ---------------- foam ----------------

        /// <summary>
        /// Foam is held by springy joints between separate bodies. The sag that makes such joints useless
        /// for stairs is just what foam should do; past a limit the seam tears.
        /// </summary>
        public void Weld(Block a, Block b, float x, float y)
        {
            if (!(a.View is Handle ha) || ha.Go == null) return;
            var hb = b?.View as Handle;
            if (b != null && (hb == null || hb.Body == null)) return;
            var p = new Vector2(x * Scale, y * Scale);
            var j = ha.Go.AddComponent<FixedJoint2D>();
            j.autoConfigureConnectedAnchor = false;
            j.connectedBody = hb?.Body;
            j.anchor = ha.Go.transform.InverseTransformPoint(p);
            j.connectedAnchor = hb != null ? (Vector2)hb.Body.transform.InverseTransformPoint(p) : p;
            j.enableCollision = true; // which pairs may overlap is up to PassThrough
            j.frequency = SeamStiffness; j.dampingRatio = SeamDamping;
            j.breakForce = SeamForce; j.breakTorque = SeamTorque;
            if (hb == null) ha.Collider.excludeLayers = 1 << GroundLayer; // it sits in the ground a little
            _seams.Add(new Seam { A = ha, B = hb, Joint = j, At = p });
        }

        public void PassThrough(Block a, Block b)
        {
            if (a.View is Handle ha && b.View is Handle hb && ha.Collider != null && hb.Collider != null) Physics2D.IgnoreCollision(ha.Collider, hb.Collider);
        }

        public void Load(Block b, float mass, bool wet)
        {
            if (!(b.View is Handle h) || h.Body == null || h.Parent != null) return;
            h.Body.gravityScale = 1f + mass / b.Mass;
            h.Body.linearDamping = wet ? WaterDamping : FoamDamping;
            h.Body.angularDamping = wet ? WaterDamping : FoamSpin;
            h.Body.WakeUp();
        }

        /// <summary>Forgets torn seams; what was glued to walls or ground bumps into them again.</summary>
        void CheckSeams()
        {
            for (int i = _seams.Count - 1; i >= 0; i--)
                if (_seams[i].Joint == null) { Loosen(_seams[i]); _seams.RemoveAt(i); }
        }

        void Loosen(Seam s)
        {
            if (s.A.Go == null || s.A.Collider == null) return;
            if (s.B == null) { if (!Anchored(s.A, s)) s.A.Collider.excludeLayers = 0; }
            else if (!s.B.Block.IsFoam && s.B.Collider != null) Physics2D.IgnoreCollision(s.A.Collider, s.B.Collider, false);
            if (s.A.Body != null) s.A.Body.WakeUp();
        }

        bool Anchored(Handle a, Seam except)
        {
            foreach (var s in _seams) if (s != except && s.A == a && s.B == null && s.Joint != null) return true;
            return false;
        }

        /// <summary>Cuts the seams that hold on to a block before it goes, or Unity would pin them to the world.</summary>
        void CutSeams(Handle h)
        {
            for (int i = _seams.Count - 1; i >= 0; i--)
            {
                var s = _seams[i];
                if (s.A != h && s.B != h && (s.B == null || s.B.Body != h.Body || h.Parent != null)) continue;
                if (s.Joint != null) Object.DestroyImmediate(s.Joint);
                _seams.RemoveAt(i);
                if (s.A != h) Loosen(s);
            }
        }

        public void Remove(Block b)
        {
            if (b.View is Handle h && h.Go != null)
            {
                CutSeams(h);
                if (!b.IsFoam) PullNails(b.X, b.Y);
                _lookup.Remove(h.Collider);
                if (h.Parent != null) { h.Parent.Children.Remove(h); h.Body.WakeUp(); }
                // Blocks bolted on to this one fall free with the velocity they had.
                foreach (var c in h.Children)
                {
                    Vector2 p = c.Go.transform.position;
                    Vector2 v = h.Body.GetPointVelocity(p);
                    float w = h.Body.angularVelocity;
                    c.Go.transform.SetParent(_root.transform, true);
                    c.Parent = null;
                    c.Body = MakeBody(c.Go);
                    c.Body.linearVelocity = v; c.Body.angularVelocity = w;
                    c.Body.WakeUp();
                }
                h.Children.Clear();
                Object.DestroyImmediate(h.Go);
            }
            b.View = null;
            b.Awake = false; b.VX = b.VY = b.W = 0;
        }

        /// <summary>
        /// Bodies that hardly move are held back a little, as if by static friction. Without this a tall
        /// tower, once woken, wandered on its thin posts and now and then fell over from a mere touch;
        /// anything really falling is past this speed at once.
        /// </summary>
        const float StillDamping = 8f, StillSpeed = 0.15f, StillSpin = 12f;

        public void Step(float dt)
        {
            foreach (var b in _lookup.Values)
            {
                if (b.IsFoam || !(b.View is Handle h) || h.Parent != null || h.Body == null || !h.Body.IsAwake()) continue;
                bool still = h.Body.linearVelocity.sqrMagnitude < StillSpeed * StillSpeed && Mathf.Abs(h.Body.angularVelocity) < StillSpin;
                if (still == h.Still) continue;
                h.Still = still;
                h.Body.linearDamping = still ? StillDamping : LinearDamping;
                h.Body.angularDamping = still ? StillDamping : AngularDamping;
            }
            Physics2D.Simulate(dt);
            if (_seams.Count > 0) CheckSeams();
        }

        public void Settle(int steps, float dt)
        {
            // Buildings only sink on to each other, straight down: free to turn and slide, a tight stack now and
            // then threw out a wall or a floor, and the match began with a crooked tower. It is slow as if in
            // thick syrup, so nothing gathers speed on the way.
            foreach (var b in _lookup.Values)
                if (b.View is Handle d && d.Body != null && d.Parent == null)
                {
                    d.Body.linearDamping = SettleDamping; d.Body.angularDamping = SettleDamping;
                    d.Body.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;
                }
            for (int i = 0; i < steps; i++) Physics2D.Simulate(dt);
            foreach (var b in _lookup.Values)
                if (b.View is Handle h && h.Body != null && h.Parent == null)
                {
                    h.Body.constraints = RigidbodyConstraints2D.None;
                    h.Body.linearVelocity = Vector2.zero; h.Body.angularVelocity = 0;
                    h.Still = true; h.Body.linearDamping = StillDamping; h.Body.angularDamping = StillDamping;
                    Nail(h);
                    h.Body.Sleep();
                }
        }

        /// <summary>
        /// Nails hold every piece of a building to its place with a small part of its own weight: enough to
        /// keep thin posts from wandering, far too little to hold up anything that has lost its support.
        /// When a piece breaks or shifts, the nails come out of it and of everything it carried.
        /// </summary>
        void Nail(Handle h)
        {
            h.Home = h.Body.position;
            var j = h.Nail = h.Go.AddComponent<TargetJoint2D>();
            j.autoConfigureTarget = false;
            j.anchor = Vector2.zero; j.target = h.Home;
            j.frequency = 2.5f; j.dampingRatio = 1f;
            j.maxForce = h.Body.mass * World.Gravity * Scale * NailHold;
        }

        const float NailHold = 0.2f, NailReach = 0.09f;

        void PullNails(float x, float y)
        {
            foreach (var o in _lookup.Values)
                if (o.View is Handle h && h.Nail != null && o.Y > y - 20f && Mathf.Abs(o.X - x) < 260f) { Object.DestroyImmediate(h.Nail); h.Nail = null; }
        }

        public void Sync(Block b)
        {
            if (!(b.View is Handle h) || h.Body == null) return;
            var rb = h.Body;
            bool awake = rb.IsAwake();
            if (!awake && !b.Awake) return; // nothing has changed since the last time
            if (h.Nail != null && (rb.position - h.Home).sqrMagnitude > NailReach * NailReach) PullNails(b.X, b.Y);
            // A block's pose is its centroid, which is where its game object sits.
            float a = rb.rotation * Mathf.Deg2Rad;
            Vector2 c = rb.position;
            if (h.Parent != null)
            {
                float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                c += new Vector2(h.LocalPos.x * cs - h.LocalPos.y * sn, h.LocalPos.x * sn + h.LocalPos.y * cs);
                a += h.LocalAngle;
            }
            b.X = c.x / Scale; b.Y = c.y / Scale;
            b.Angle = a;
            var v = rb.GetPointVelocity(c);
            b.VX = v.x / Scale; b.VY = v.y / Scale;
            b.W = rb.angularVelocity * Mathf.Deg2Rad;
            b.Awake = awake;
        }

        public void Impulse(Block b, float vx, float vy, float spin)
        {
            if (!(b.View is Handle h) || h.Body == null) return;
            var rb = h.Body;
            rb.WakeUp();
            // A bolted-on block shares its kick with the whole body.
            float share = h.Parent == null && h.Children.Count == 0 ? 1f : Mathf.Clamp01(b.Mass / TotalMass(h.Parent ?? h));
            rb.linearVelocity += new Vector2(vx * Scale, vy * Scale) * share;
            rb.angularVelocity += spin * Mathf.Rad2Deg * share;
        }

        static float TotalMass(Handle root)
        {
            float m = root.Block.Mass;
            foreach (var c in root.Children) m += c.Block.Mass;
            return Mathf.Max(1f, m);
        }

        // ---------------- ground ----------------

        public void GroundChanged(DirtyRect r)
        {
            if (r.IsEmpty) return;
            int c0 = Mathf.Max(0, (r.XMin - 2) / Chunk), c1 = Mathf.Min((_mask.Width - 1) / Chunk, (r.XMax + 1) / Chunk);
            int r0 = Mathf.Max(0, (r.YMin - 2) / Chunk), r1 = Mathf.Min((_mask.Height - 1) / Chunk, (r.YMax + 1) / Chunk);
            for (int cy = r0; cy <= r1; cy++)
                for (int cx = c0; cx <= c1; cx++)
                    BuildChunk(cx, cy);
            // Foam lets go of ground that is no longer there.
            for (int i = _seams.Count - 1; i >= 0; i--)
            {
                var s = _seams[i];
                if (s.B != null || s.Joint == null || Held(s.At)) continue;
                Object.DestroyImmediate(s.Joint);
                _seams.RemoveAt(i);
                Loosen(s);
            }
            // Bodies resting on changed ground must notice.
            foreach (var b in _lookup.Values)
                if (b.View is Handle hh && hh.Body != null
                    && b.X + b.Radius > r.XMin - 8 && b.X - b.Radius < r.XMax + 8 && b.Y + b.Radius > r.YMin - 8 && b.Y - b.Radius < r.YMax + 8)
                    hh.Body.WakeUp();
        }

        bool Held(Vector2 at)
        {
            int x = Mathf.FloorToInt(at.x / Scale), y = Mathf.FloorToInt(at.y / Scale);
            for (int dy = -5; dy <= 5; dy += 2) for (int dx = -5; dx <= 5; dx += 2) if (_mask.Solid(x + dx, y + dy)) return true;
            return false;
        }

        readonly List<Vector2> _segA = new List<Vector2>(), _segB = new List<Vector2>();

        /// <summary>Marching squares over one chunk of the mask → chains of edge colliders.</summary>
        void BuildChunk(int cx, int cy)
        {
            int key = cy * 10000 + cx;
            if (_chunks.TryGetValue(key, out var old)) { Object.DestroyImmediate(old); _chunks.Remove(key); }
            _segA.Clear(); _segB.Clear();
            int x0 = cx * Chunk, y0 = cy * Chunk;
            for (int y = y0; y < y0 + Chunk; y++)
                for (int x = x0; x < x0 + Chunk; x++)
                {
                    // Cell between pixel centres (x,y)..(x+1,y+1).
                    int a = S(x, y), b = S(x + 1, y), c = S(x + 1, y + 1), d = S(x, y + 1);
                    int code = a | (b << 1) | (c << 2) | (d << 3);
                    if (code == 0 || code == 15) continue;
                    float px = x + 0.5f, py = y + 0.5f;
                    var bottom = new Vector2(px + 0.5f, py); var right = new Vector2(px + 1f, py + 0.5f);
                    var topE = new Vector2(px + 0.5f, py + 1f); var left = new Vector2(px, py + 0.5f);
                    switch (code)
                    {
                        case 1: case 14: Seg(left, bottom); break;
                        case 2: case 13: Seg(bottom, right); break;
                        case 3: case 12: Seg(left, right); break;
                        case 4: case 11: Seg(right, topE); break;
                        case 5: Seg(left, topE); Seg(bottom, right); break;
                        case 6: case 9: Seg(bottom, topE); break;
                        case 7: case 8: Seg(left, topE); break;
                        case 10: Seg(left, bottom); Seg(right, topE); break;
                    }
                }
            if (_segA.Count == 0) return;
            var go = new GameObject($"GroundChunk_{cx}_{cy}") { layer = GroundLayer };
            go.transform.SetParent(_groundRoot.transform, false);
            _chunks[key] = go;
            foreach (var chain in Chains())
            {
                var simple = Simplify(chain, 0.8f);
                if (simple.Count < 2) continue;
                var ec = go.AddComponent<EdgeCollider2D>();
                for (int i = 0; i < simple.Count; i++) simple[i] *= Scale;
                ec.SetPoints(simple);
                ec.sharedMaterial = _groundMat;
            }
        }

        int S(int x, int y) => _mask.Solid(x, y) ? 1 : 0;

        void Seg(Vector2 p, Vector2 q) { _segA.Add(p); _segB.Add(q); }

        /// <summary>Joins segments that share end points into polylines.</summary>
        List<List<Vector2>> Chains()
        {
            var result = new List<List<Vector2>>();
            int n = _segA.Count;
            var used = new bool[n];
            var byPoint = new Dictionary<long, List<int>>();
            for (int i = 0; i < n; i++) { AddPt(byPoint, _segA[i], i); AddPt(byPoint, _segB[i], i); }
            for (int i = 0; i < n; i++)
            {
                if (used[i]) continue;
                used[i] = true;
                var line = new List<Vector2> { _segA[i], _segB[i] };
                Extend(line, byPoint, used, true);
                line.Reverse();
                Extend(line, byPoint, used, true);
                result.Add(line);
            }
            return result;
        }

        static long Key(Vector2 p) => ((long)Mathf.RoundToInt(p.x * 2) << 32) ^ (uint)Mathf.RoundToInt(p.y * 2);

        static void AddPt(Dictionary<long, List<int>> d, Vector2 p, int i)
        {
            long k = Key(p);
            if (!d.TryGetValue(k, out var l)) d[k] = l = new List<int>(2);
            l.Add(i);
        }

        void Extend(List<Vector2> line, Dictionary<long, List<int>> byPoint, bool[] used, bool atEnd)
        {
            while (true)
            {
                var end = line[line.Count - 1];
                bool found = false;
                foreach (int s in byPoint[Key(end)])
                {
                    if (used[s]) continue;
                    used[s] = true; found = true;
                    var next = Key(_segA[s]) == Key(end) ? _segB[s] : _segA[s];
                    line.Add(next);
                    break;
                }
                if (!found) return;
            }
        }

        static List<Vector2> Simplify(List<Vector2> pts, float eps)
        {
            if (pts.Count < 3) return new List<Vector2>(pts);
            var keep = new bool[pts.Count];
            keep[0] = keep[pts.Count - 1] = true;
            var stack = new Stack<(int, int)>();
            stack.Push((0, pts.Count - 1));
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop();
                float best = 0; int idx = -1;
                Vector2 pa = pts[a], pb = pts[b], ab = pb - pa;
                float len = ab.magnitude;
                for (int i = a + 1; i < b; i++)
                {
                    float d = len < 1e-5f ? (pts[i] - pa).magnitude : Mathf.Abs(ab.x * (pts[i].y - pa.y) - ab.y * (pts[i].x - pa.x)) / len;
                    if (d > best) { best = d; idx = i; }
                }
                if (idx >= 0 && best > eps) { keep[idx] = true; stack.Push((a, idx)); stack.Push((idx, b)); }
            }
            var r = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++) if (keep[i]) r.Add(pts[i]);
            return r;
        }

        public void Dispose()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }
    }
}
