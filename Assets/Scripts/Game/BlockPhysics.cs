using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Moves building blocks with Unity's 2D physics (Box2D, the engine physics puzzle games use).
    /// Every block is a Rigidbody2D that is always alive; the ground mask gets polygon colliders that are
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
            public Rigidbody2D Body;          // the body that moves this block (its own, or that of the root it is bolted to)
            public Collider2D Collider;
            public Block Block;
            public Handle Parent;             // what it is bolted to; that one may be bolted to another
            public Vector2 LocalPos;          // pose relative to the body
            public float LocalAngle;
            public readonly List<Handle> Children = new List<Handle>();
            public readonly List<Handle> Also = new List<Handle>(); // more bolts, either way round: they hold it when its support breaks
            public bool Rooted;               // stands in the ground and does not move at all
            public bool Fresh;                // its damping has to be set again
            public bool Still;                // held back a little because it hardly moves
            public TargetJoint2D Nail;        // holds it where it was built, weakly
            public Vector2 Home;
            public float Swim;                // damping it has now because of water or a parachute
            public int Calm; public bool Restless; // ticks it has lain still in the water; may not fall asleep yet
            public float Rust;                // how badly the hinges of this body turn
            public float Load, LoadX, LoadWas, LoadXWas; // moles standing on it: sum of weights, and weight times place
            public float LoadV, Push;         // how fast the place they stand on moved at the last step, and how hard they pressed
        }

        /// <summary>Hinges, so that they can be cut before a block goes.</summary>
        sealed class Pin { public Handle A, B; public HingeJoint2D Joint; public Vector2 At; }
        readonly List<Pin> _pins = new List<Pin>();
        readonly float _g;                    // pull of the place, px/s²
        float _water = -1e6f;                 // surface of the water, px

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

        public BlockPhysics(TerrainMask mask, Transform parent = null, float gravity = World.Gravity)
        {
            _mask = mask; _g = gravity;
            _root = new GameObject("BlockPhysics");
            if (parent != null) _root.transform.SetParent(parent, false);
            _groundRoot = new GameObject("Ground");
            _groundRoot.transform.SetParent(_root.transform, false);
            Physics2D.simulationMode = SimulationMode2D.Script;
            Physics2D.gravity = new Vector2(0, -gravity * Scale);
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

        PhysicsMaterial2D _grip;
        /// <summary>The crate with the cyborg has claws at its corners: it does not slide down a hill, nor off a floe.</summary>
        PhysicsMaterial2D Grip => _grip ??= new PhysicsMaterial2D("grip") { friction = 3f, bounciness = 0f };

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
            col.density = b.Density;
            col.sharedMaterial = b.Pic == "crate" ? Grip : MatFor(b.Mat);
            rb.useAutoMass = true;
            if (b.IsFoam) { rb.linearDamping = FoamDamping; rb.angularDamping = FoamSpin; rb.sleepMode = RigidbodySleepMode2D.StartAwake; }
            var contact = go.AddComponent<Contact>();
            contact.Block = b; contact.Lookup = _lookup;
            _lookup[col] = b;
            if (b.Rooted) rb.bodyType = RigidbodyType2D.Static;
            var h = new Handle { Go = go, Body = rb, Collider = col, Block = b, Rooted = b.Rooted };
            if (b.Rooted) _rooted.Add(h);
            b.View = h;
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
        /// it moves with b until either of them is destroyed. Whole trees can be built like this (a mast on a
        /// hull): when a piece goes, everything that was bolted on to it comes off in one piece.
        /// </summary>
        public void Joint(Block a, Block b, float jointX, float jointY)
        {
            if (!(a.View is Handle ha) || !(b.View is Handle hb) || ha.Parent != null || Root(hb) == ha) return;
            Object.DestroyImmediate(ha.Body);
            ha.Go.transform.SetParent(hb.Go.transform, true);
            ha.Parent = hb; hb.Children.Add(ha);
            Attach(ha, hb.Body);
        }

        public void Brace(Block a, Block b)
        {
            if (!(a.View is Handle ha) || !(b.View is Handle hb) || ha == hb || ha.Also.Contains(hb)) return;
            ha.Also.Add(hb); hb.Also.Add(ha);
        }

        // Pieces that have just lost what they were bolted to, each with all that hangs on it.
        readonly List<Handle> _orphans = new List<Handle>();

        /// <summary>Finds an orphan that has another bolt to something that is still held, and hangs it on that. False when there is none.</summary>
        bool Rehang()
        {
            for (int i = 0; i < _orphans.Count; i++)
            {
                var top = _orphans[i];
                if (!OtherHold(top, out var piece, out var hold)) continue;
                _orphans.RemoveAt(i);
                // The piece with that bolt becomes the top of its tree: every bolt from it up to the old top turns round.
                for (Handle child = piece, up = piece.Parent; up != null;)
                {
                    var next = up.Parent;
                    up.Children.Remove(child); up.Parent = child; child.Children.Add(up);
                    child = up; up = next;
                }
                piece.Parent = hold; hold.Children.Add(piece);
                bool moves = piece.Body != hold.Body;
                Under(piece, hold.Body.transform);
                Attach(piece, hold.Body);
                if (moves) MovePins(piece);
                hold.Body.WakeUp();
                return true;
            }
            return false;
        }

        bool OtherHold(Handle h, out Handle piece, out Handle hold)
        {
            foreach (var o in h.Also)
                if (o.Body != null && !_orphans.Contains(Root(o))) { piece = h; hold = o; return true; }
            foreach (var c in h.Children) if (OtherHold(c, out piece, out hold)) return true;
            piece = hold = null; return false;
        }

        /// <summary>Puts the objects of a whole tree right under a body, out of the object of the piece that is going.</summary>
        static void Under(Handle h, Transform body)
        {
            h.Go.transform.SetParent(body, true);
            foreach (var c in h.Children) Under(c, body);
        }

        /// <summary>Brings the objects of a tree under that of its top where they are not there already.</summary>
        static void Gather(Handle h, Transform top)
        {
            foreach (var c in h.Children)
            {
                if (!c.Go.transform.IsChildOf(top)) c.Go.transform.SetParent(top, true);
                Gather(c, top);
            }
        }

        static Handle Root(Handle h) { while (h.Parent != null) h = h.Parent; return h; }

        /// <summary>Tells a block and all that hangs on it which body moves them.</summary>
        static void Attach(Handle h, Rigidbody2D body)
        {
            h.Body = body;
            if (body.bodyType == RigidbodyType2D.Dynamic) h.Collider.density = h.Block.Density; // forgotten each time a collider changes bodies
            var t = body.transform;
            h.LocalPos = t.InverseTransformPoint(h.Go.transform.position);
            h.LocalAngle = Mathf.DeltaAngle(t.eulerAngles.z, h.Go.transform.eulerAngles.z) * Mathf.Deg2Rad;
            foreach (var c in h.Children) Attach(c, body);
        }

        // ---------------- hinges ----------------

        /// <summary>Lets block a turn round a point of block b, or of the world when b is null.</summary>
        public void Hinge(Block a, Block b, float x, float y, float strength)
        {
            if (!(a.View is Handle ha) || ha.Body == null) return;
            var hb = b?.View as Handle;
            if (b != null && (hb == null || hb.Body == null || hb.Body == ha.Body)) return;
            var p = new Vector2(x * Scale, y * Scale);
            var j = ha.Body.gameObject.AddComponent<HingeJoint2D>();
            j.autoConfigureConnectedAnchor = false;
            j.connectedBody = hb?.Body;
            j.anchor = ha.Body.transform.InverseTransformPoint(p);
            j.connectedAnchor = hb != null ? (Vector2)hb.Body.transform.InverseTransformPoint(p) : p;
            j.enableCollision = false;
            // A beam of 100 x 20 px of wood weighs 0.12 kg.
            if (strength > 0) j.breakForce = strength * 0.12f * _g * Scale;
            // Chains and planks soon hang still; a big wheel goes on turning for a while.
            var root = Root(ha); root.Rust = RustOf(ha); root.Fresh = true;
            if (hb != null && hb.Block.Loose) { root = Root(hb); if (root.Rust == 0) { root.Rust = RustOf(hb); root.Fresh = true; } }
            _pins.Add(new Pin { A = ha, B = hb, Joint = j, At = p });
        }

        /// <summary>Finds out what pulls at the links of cables, evened out over a few ticks. Every link looks at the hinge it hangs on.</summary>
        void Weigh(float dt)
        {
            foreach (var p in _pins)
            {
                var link = p.A.Block;
                if (link.Holds <= 0 || p.Joint == null || !p.A.Body.IsAwake()) continue;
                link.Pull += (p.Joint.GetReactionForce(dt).magnitude / (0.12f * _g * Scale) - link.Pull) * 0.12f;
            }
        }

        static float RustOf(Handle h) => h.Block.Sway > 0 ? h.Block.Sway : h.Body.mass > 4500f * Scale * Scale ? 0.35f : 1.6f;

        /// <summary>What hangs on nothing any more falls freely.</summary>
        void Unhang(Handle h)
        {
            if (h == null || h.Block.Sway <= 0 || h.Body == null) return;
            var root = Root(h);
            if (root.Rust == 0) return;
            foreach (var p in _pins) if (p.Joint != null && (Root(p.A) == root || p.B != null && Root(p.B) == root)) return;
            root.Rust = 0; root.Fresh = true;
        }

        /// <summary>Takes out the hinges of a block that is about to go; Unity would pin the other half to the world.</summary>
        void CutPins(Handle h)
        {
            for (int i = _pins.Count - 1; i >= 0; i--)
            {
                var p = _pins[i];
                if (p.A != h && p.B != h) continue;
                _pins.RemoveAt(i); Unpin(p);
            }
        }

        /// <summary>Undoes a hinge that is off the list already.</summary>
        void Unpin(Pin p)
        {
            if (p.Joint != null) Object.DestroyImmediate(p.Joint);
            if (p.A.Body != null) p.A.Body.WakeUp();
            if (p.B != null && p.B.Body != null) p.B.Body.WakeUp();
            Unhang(p.A); Unhang(p.B);
        }

        /// <summary>A piece with a hinge got a body of its own: the hinge has to move over to it.</summary>
        void MovePins(Handle h)
        {
            for (int i = _pins.Count - 1; i >= 0; i--)
            {
                var p = _pins[i];
                if (!(Within(p.A, h) || p.B != null && Within(p.B, h))) continue;
                _pins.RemoveAt(i);
                if (p.Joint == null) continue;
                float strength = float.IsInfinity(p.Joint.breakForce) ? 0 : p.Joint.breakForce / (0.12f * _g * Scale);
                Vector2 at = p.Joint.transform.TransformPoint(p.Joint.anchor);
                Object.DestroyImmediate(p.Joint);
                Hinge(p.A.Block, p.B?.Block, at.x / Scale, at.y / Scale, strength);
            }
        }
        static bool Within(Handle h, Handle root) { for (; h != null; h = h.Parent) if (h == root) return true; return false; }

        // ---------------- water ----------------

        // What the water holds up: the weight of a block of density 1 as big as the part of it below the surface.
        const float WaterDensity = 1f, SwimDamping = 2.6f, ChuteDamping = 4f;

        public void Water(float level)
        {
            bool rises = level > _water;
            _water = level;
            foreach (var b in _lookup.Values)
                if (b.View is Handle h && h.Parent == null && h.Body != null && b.Y - 400f < level && (rises && b.Y - b.Radius < level + 2f || b.Wet > 0)) h.Body.WakeUp();
        }

        readonly Dictionary<Rigidbody2D, float> _wet = new Dictionary<Rigidbody2D, float>();
        static readonly Vector2[] Clip = new Vector2[10];

        /// <summary>Pushes up everything that is awake and in the water, and slows it down.</summary>
        void Buoyancy()
        {
            _wet.Clear();
            foreach (var b in _lookup.Values)
            {
                if (b.Y - b.Radius > _water || b.IsFoam || !(b.View is Handle h) || h.Body == null || !h.Body.IsAwake()) continue;
                float area = Under(b, h, out Vector2 c);
                if (area <= 0) continue;
                h.Body.AddForceAtPosition(new Vector2(0, area * WaterDensity * _g * Scale), c);
                _wet.TryGetValue(h.Body, out float sum); _wet[h.Body] = sum + area * b.Density;
            }
        }

        /// <summary>How much of a block is below the surface (in square metres) and the middle of that part.</summary>
        float Under(Block b, Handle h, out Vector2 c)
        {
            float level = _water * Scale, a = h.Body.rotation * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector2 at = h.Body.position; float turn = a;
            if (h.Parent != null) { at += new Vector2(h.LocalPos.x * cs - h.LocalPos.y * sn, h.LocalPos.x * sn + h.LocalPos.y * cs); turn += h.LocalAngle; cs = Mathf.Cos(turn); sn = Mathf.Sin(turn); }
            int n = 0, count = b.Verts.Length;
            Vector2 Corner(int i) { var v = b.Verts[i % count]; return new Vector2(at.x + (v.x * cs - v.y * sn) * Scale, at.y + (v.x * sn + v.y * cs) * Scale); }
            var p = Corner(0);
            for (int i = 1; i <= count; i++)
            {
                var q = Corner(i);
                if (p.y <= level) Clip[n++] = p;
                if (p.y <= level != q.y <= level) { float t = (level - p.y) / (q.y - p.y); Clip[n++] = new Vector2(p.x + (q.x - p.x) * t, level); }
                p = q;
            }
            c = at;
            if (n < 3) return 0;
            float area = 0, cx = 0, cy = 0; var o = Clip[0];
            for (int i = 1; i < n - 1; i++)
            {
                Vector2 e = Clip[i] - o, f = Clip[i + 1] - o; float x = (e.x * f.y - e.y * f.x) * .5f;
                area += x; cx += x * (e.x + f.x) / 3f; cy += x * (e.y + f.y) / 3f;
            }
            if (area <= 1e-6f) return 0;
            c = new Vector2(o.x + cx / area, o.y + cy / area);
            return area;
        }

        readonly List<Handle> _loaded = new List<Handle>();
        // No step of theirs may move a thing faster than this (m/s): it could lose its hold at that very moment, and what
        // comes down on something at 1 m/s bounces (Physics2D.bounceThreshold); its ends move up to 1.5 times as fast.
        const float Kick = .55f;

        public void Press(Block b, float x, float y, float mass)
        {
            if (!(b.View is Handle h) || h.Body == null || b.IsFoam) return;
            h = Root(h);
            if (h.Load == 0 && h.LoadWas == 0) _loaded.Add(h);
            h.Load += mass; h.LoadX += mass * x;
        }

        /// <summary>
        /// Moles are no bodies of this engine; on things that float, swing or tip their weight counts all the same. It
        /// presses like something that has a mass: what gives way under a mole gets no more than keeps the two together.
        /// (The whole weight as a bare force made a light board shoot away from under the paws and come back, for ever.)
        /// </summary>
        void PressDown(float dt)
        {
            for (int i = _loaded.Count - 1; i >= 0; i--)
            {
                var h = _loaded[i]; var body = h.Body;
                if (body == null || h.Load == 0) { if (body != null && h.LoadWas > 0) body.WakeUp(); h.Load = h.LoadX = h.LoadWas = h.Push = 0; _loaded.RemoveAt(i); continue; }
                float x = h.LoadX / h.Load;
                if (!body.IsAwake() && (Mathf.Abs(h.Load - h.LoadWas) > 1f || Mathf.Abs(x - h.LoadXWas) > 4f)) body.WakeUp();
                if (body.IsAwake())
                {
                    float mass = h.Load * Scale * Scale, g = _g * Scale, arm = x * Scale - body.worldCenterOfMass.x;
                    float v = body.linearVelocity.y + body.angularVelocity * Mathf.Deg2Rad * arm;
                    float gives = 1f / Mathf.Max(1e-4f, body.mass) + (body.inertia > 0 ? arm * arm / body.inertia : 0);
                    // What this place would do without them, out of what it did at the last step under what they pressed then.
                    float free = (h.LoadWas > 0 ? (v - h.LoadV) / dt : 0) + gives * h.Push;
                    h.Push = Mathf.Clamp(mass * (g + free) / (1f + mass * gives), 0, Mathf.Min(mass * g, Kick / (gives * dt)));
                    h.LoadXWas = x; h.LoadWas = h.Load; h.LoadV = v;
                    body.AddForceAtPosition(new Vector2(0, -h.Push), new Vector2(x * Scale, h.Block.Y * Scale));
                }
                h.Load = h.LoadX = 0;
            }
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
                CutSeams(h); CutPins(h);
                if (!b.IsFoam && !b.Loose) PullNails(b.X, b.Y);
                _lookup.Remove(h.Collider);
                if (h.Parent != null) { h.Parent.Children.Remove(h); h.Body.WakeUp(); }
                h.Rooted = false;
                foreach (var o in h.Also) o.Also.Remove(h);
                h.Also.Clear();
                // Blocks bolted on to this one fall free with the velocity they had, together with all that is bolted on
                // to them, unless another bolt holds them.
                _orphans.Clear(); _orphans.AddRange(h.Children); h.Children.Clear();
                foreach (var c in _orphans) c.Parent = null;
                while (_orphans.Count > 0)
                {
                    if (Rehang()) continue;
                    var c = _orphans[0]; _orphans.RemoveAt(0);
                    Vector2 p = c.Go.transform.position;
                    Vector2 v = h.Body.GetPointVelocity(p);
                    float w = h.Body.angularVelocity;
                    c.Go.transform.SetParent(_root.transform, true);
                    var body = MakeBody(c.Go);
                    Gather(c, c.Go.transform);
                    Attach(c, body);
                    MovePins(c);
                    body.linearVelocity = v; body.angularVelocity = w;
                    body.WakeUp();
                }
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
            if (_loaded.Count > 0) PressDown(dt);
            Buoyancy();
            foreach (var b in _lookup.Values)
            {
                if (b.IsFoam || !(b.View is Handle h) || h.Parent != null || h.Rooted || h.Body == null || !h.Body.IsAwake()) continue;
                float swim = b.Chute ? ChuteDamping : _wet.TryGetValue(h.Body, out float wet) ? Mathf.Round(Mathf.Clamp01(wet / h.Body.mass * 1.6f) * 8f) / 8f * SwimDamping : 0;
                bool still = !b.Loose && swim == 0 && h.Body.linearVelocity.sqrMagnitude < StillSpeed * StillSpeed && Mathf.Abs(h.Body.angularVelocity) < StillSpin;
                // What bobs stands still for a moment at the lowest and highest points and must not fall asleep there.
                h.Calm = h.Body.linearVelocity.sqrMagnitude < .03f * .03f && Mathf.Abs(h.Body.angularVelocity) < 2f ? h.Calm + 1 : 0;
                bool restless = (swim > 0 || h.Rust > 0 && b.Sway > 0) && !b.Chute && h.Calm < 50;
                if (restless != h.Restless) { h.Restless = restless; h.Body.sleepMode = restless ? RigidbodySleepMode2D.NeverSleep : RigidbodySleepMode2D.StartAwake; }
                if (still == h.Still && swim == h.Swim && !h.Fresh) continue;
                h.Still = still; h.Swim = swim; h.Fresh = false;
                h.Body.linearDamping = Mathf.Max(still ? StillDamping : LinearDamping, Mathf.Max(swim, h.Rust * .4f));
                h.Body.angularDamping = Mathf.Max(still ? StillDamping : AngularDamping, Mathf.Max(swim, h.Rust));
            }
            Physics2D.Simulate(dt);
            Weigh(dt);
            if (_seams.Count > 0) CheckSeams();
            for (int i = _pins.Count - 1; i >= 0; i--) if (_pins[i].Joint == null) { var p = _pins[i]; _pins.RemoveAt(i); Unpin(p); } // torn off
        }

        public void Settle(int steps, float dt)
        {
            // Buildings only sink on to each other, straight down: free to turn and slide, a tight stack now and
            // then threw out a wall or a floor, and the match began with a crooked tower. It is slow as if in
            // thick syrup, so nothing gathers speed on the way.
            foreach (var b in _lookup.Values)
                if (b.View is Handle d && d.Body != null && d.Parent == null && !d.Rooted)
                {
                    d.Body.linearDamping = d.Body.angularDamping = b.Loose ? 3f : SettleDamping;
                    if (!b.Loose) d.Body.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;
                }
            for (int i = 0; i < steps; i++) { Buoyancy(); Physics2D.Simulate(dt); }
            foreach (var b in _lookup.Values)
                if (b.View is Handle h && h.Body != null && h.Parent == null && !h.Rooted)
                {
                    h.Body.constraints = RigidbodyConstraints2D.None;
                    h.Body.linearVelocity = Vector2.zero; h.Body.angularVelocity = 0;
                    h.Still = !b.Loose; h.Swim = 0;
                    h.Body.linearDamping = b.Loose ? Mathf.Max(LinearDamping, h.Rust * .4f) : StillDamping; h.Body.angularDamping = b.Loose ? Mathf.Max(AngularDamping, h.Rust) : StillDamping;
                    if (!b.Loose) Nail(h);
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
            j.maxForce = h.Body.mass * _g * Scale * NailHold;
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
            if (rb.bodyType == RigidbodyType2D.Static) return;
            rb.WakeUp();
            if (h.Parent == null && h.Children.Count == 0)
            {
                rb.linearVelocity += new Vector2(vx * Scale, vy * Scale);
                rb.angularVelocity += spin * Mathf.Rad2Deg;
                return;
            }
            // A bolted-on block gives its kick to the whole body, at the place where it sits.
            float m = b.Mass * Scale * Scale;
            rb.AddForceAtPosition(new Vector2(vx * Scale, vy * Scale) * m, new Vector2(b.X * Scale, b.Y * Scale), ForceMode2D.Impulse);
            rb.angularVelocity += spin * Mathf.Rad2Deg * Mathf.Clamp01(m / Mathf.Max(1e-6f, rb.mass));
        }

        // ---------------- ground ----------------

        public void GroundChanged(DirtyRect r)
        {
            if (r.IsEmpty) return;
            int c0 = Mathf.Max(0, (r.XMin - Lap - 2) / Chunk), c1 = Mathf.Min((_mask.Width - 1) / Chunk, (r.XMax + Lap + 2) / Chunk);
            int r0 = Mathf.Max(0, (r.YMin - Lap - 2) / Chunk), r1 = Mathf.Min((_mask.Height - 1) / Chunk, (r.YMax + Lap + 2) / Chunk);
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
            // So does whatever is hinged to it.
            for (int i = _pins.Count - 1; i >= 0; i--)
                if (_pins[i].B == null && Changed(r, _pins[i].At) && !Held(_pins[i].At)) { var p = _pins[i]; _pins.RemoveAt(i); Unpin(p); }
            // A crane whose footing hangs in the air is a crane no more.
            foreach (var h in _rooted)
                if (h.Rooted && h.Go != null && h.Block.X + h.Block.Radius > r.XMin && h.Block.X - h.Block.Radius < r.XMax && h.Block.Y - h.Block.Radius - 12 < r.YMax && Footing(h.Block) < 0.4f) Uproot(h);
            // Bodies resting on changed ground must notice.
            foreach (var b in _lookup.Values)
                if (b.View is Handle hh && hh.Body != null
                    && b.X + b.Radius > r.XMin - 8 && b.X - b.Radius < r.XMax + 8 && b.Y + b.Radius > r.YMin - 8 && b.Y - b.Radius < r.YMax + 8)
                    hh.Body.WakeUp();
        }

        readonly List<Handle> _rooted = new List<Handle>();

        /// <summary>How much of the ground right under a block is still there, 0..1.</summary>
        float Footing(Block b)
        {
            float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f; int all = 0, there = 0;
            foreach (var (x, y) in b.Verts) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); }
            for (float x = x0 + 2; x < x1; x += 4) { all++; if (_mask.Solid((int)(b.X + x), (int)(b.Y + y0) - 5)) there++; }
            return all == 0 ? 1 : there / (float)all;
        }

        void Uproot(Handle h)
        {
            h.Rooted = false;
            h.Body.bodyType = RigidbodyType2D.Dynamic;
            Attach(h, h.Body);               // the weights of the pieces are forgotten, too
            h.Body.WakeUp();
            foreach (var p in _pins) if (p.A.Body == h.Body || p.B != null && p.B.Body == h.Body) { p.A.Body?.WakeUp(); p.B?.Body?.WakeUp(); }
        }

        static bool Changed(DirtyRect r, Vector2 at) => at.x / Scale > r.XMin - 8 && at.x / Scale < r.XMax + 8 && at.y / Scale > r.YMin - 8 && at.y / Scale < r.YMax + 8;

        bool Held(Vector2 at)
        {
            int x = Mathf.FloorToInt(at.x / Scale), y = Mathf.FloorToInt(at.y / Scale);
            for (int dy = -5; dy <= 5; dy += 2) for (int dx = -5; dx <= 5; dx += 2) if (_mask.Solid(x + dx, y + dy)) return true;
            return false;
        }

        // The ground is solid, not a mere line: a line pushes a block that has sunk into it from both sides at once,
        // and the solver then throws it off like a rocket. Every chunk of the mask becomes a polygon of its own,
        // overlapping its neighbours a little.
        const int Lap = 3, Side = Chunk + 2 * Lap + 2;
        readonly byte[] _cell = new byte[Side * Side];
        readonly int[] _linkA = new int[Side * Side * 2], _linkB = new int[Side * Side * 2], _stamp = new int[Side * Side * 2];
        readonly List<int> _ends = new List<int>();
        readonly List<List<Vector2>> _rings = new List<List<Vector2>>(); // used again and again
        readonly List<Vector2> _ring = new List<Vector2>();
        readonly Dictionary<int, ulong> _was = new Dictionary<int, ulong>(); // what each chunk was built from
        int _stampNow, _ringCount;

        /// <summary>Marching squares over one chunk of the mask, with a margin of air around it: closed rings.</summary>
        void BuildChunk(int cx, int cy)
        {
            int x0 = cx * Chunk - Lap - 1, y0 = cy * Chunk - Lap - 1, solid = 0; ulong print = 14695981039346656037UL;
            for (int j = 0; j < Side; j++)
            {
                int y = y0 + j; bool rim = j == 0 || j == Side - 1 || y < 0 || y >= _mask.Height;
                for (int i = 0; i < Side; i++)
                {
                    int x = x0 + i;
                    byte v = rim || i == 0 || i == Side - 1 || x < 0 || x >= _mask.Width || _mask.Data[y * _mask.Width + x] == 0 ? (byte)0 : (byte)1;
                    _cell[j * Side + i] = v; solid += v; print = (print ^ v) * 1099511628211UL;
                }
            }
            int key = cy * 10000 + cx;
            if (_was.TryGetValue(key, out ulong was) && was == print) return; // only the soot on it has changed
            _was[key] = print;
            _chunks.TryGetValue(key, out var go);
            if (solid == 0) { if (go != null) { Object.DestroyImmediate(go); _chunks.Remove(key); } return; }

            _stampNow++; _ends.Clear();
            for (int j = 0; j < Side - 1; j++)
                for (int i = 0, q = j * Side; i < Side - 1; i++, q++)
                {
                    // Cell between the centres of four pixels; its sides are named by the pixel they start from.
                    int code = _cell[q] | _cell[q + 1] << 1 | _cell[q + Side + 1] << 2 | _cell[q + Side] << 3;
                    if (code == 0 || code == 15) continue;
                    int bottom = q * 2, top = (q + Side) * 2, left = q * 2 + 1, right = (q + 1) * 2 + 1;
                    switch (code)
                    {
                        case 1: case 14: Seg(left, bottom); break;
                        case 2: case 13: Seg(bottom, right); break;
                        case 3: case 12: Seg(left, right); break;
                        case 4: case 11: Seg(right, top); break;
                        case 5: Seg(left, bottom); Seg(right, top); break;     // two corners that only touch stay apart
                        case 6: case 9: Seg(bottom, top); break;
                        case 7: case 8: Seg(left, top); break;
                        case 10: Seg(left, top); Seg(bottom, right); break;
                    }
                }
            _ringCount = 0;
            foreach (int start in _ends)
            {
                if (_stamp[start] != _stampNow) continue;
                _ring.Clear(); int at = start, from = -1;
                do
                {
                    int p = at / 2, i = p % Side, j = p / Side;
                    _ring.Add(new Vector2(x0 + i + 0.5f + (at % 2 == 0 ? 0.5f : 0), y0 + j + 0.5f + (at % 2 == 1 ? 0.5f : 0)));
                    _stamp[at] = -1;
                    int next = _linkA[at] == from ? _linkB[at] : _linkA[at];
                    from = at; at = next;
                } while (at != start && at >= 0 && _stamp[at] == _stampNow);
                if (_ring.Count < 6) continue;
                if (_ringCount == _rings.Count) _rings.Add(new List<Vector2>());
                var ring = _rings[_ringCount];
                Thin(_ring, 0.8f, ring);
                if (ring.Count < 3 || Mathf.Abs(RingArea(ring)) < 5f) continue;
                for (int i = 0; i < ring.Count; i++) ring[i] *= Scale;
                _ringCount++;
            }
            if (_ringCount == 0) { if (go != null) { Object.DestroyImmediate(go); _chunks.Remove(key); } return; }
            PolygonCollider2D pc;
            if (go == null)
            {
                go = new GameObject($"GroundChunk_{cx}_{cy}") { layer = GroundLayer };
                go.SetActive(false);
                go.transform.SetParent(_groundRoot.transform, false);
                _chunks[key] = go;
                pc = go.AddComponent<PolygonCollider2D>();
                pc.sharedMaterial = _groundMat;
            }
            else { go.SetActive(false); pc = go.GetComponent<PolygonCollider2D>(); }
            pc.pathCount = _ringCount;
            for (int i = 0; i < _ringCount; i++) pc.SetPath(i, _rings[i]);
            go.SetActive(true);
        }

        void Seg(int p, int q) { Link(p, q); Link(q, p); }
        void Link(int p, int q)
        {
            if (_stamp[p] != _stampNow) { _stamp[p] = _stampNow; _linkA[p] = q; _linkB[p] = -1; _ends.Add(p); }
            else _linkB[p] = q;
        }

        static float RingArea(List<Vector2> r) { float a = 0; for (int i = 0, j = r.Count - 1; i < r.Count; j = i++) a += r[j].x * r[i].y - r[i].x * r[j].y; return a * .5f; }

        bool[] _keep = new bool[512];
        readonly Stack<(int, int)> _todo = new Stack<(int, int)>();

        /// <summary>A closed line with the points left out that hardly matter.</summary>
        void Thin(List<Vector2> r, float eps, List<Vector2> to)
        {
            int n = r.Count;
            if (_keep.Length < n) _keep = new bool[n * 2];
            System.Array.Clear(_keep, 0, n);
            // Cut it at two points far from each other and thin out both halves.
            int far = 0; float best = 0;
            for (int i = 1; i < n; i++) { float d = (r[i] - r[0]).sqrMagnitude; if (d > best) { best = d; far = i; } }
            _keep[0] = _keep[far] = true;
            _todo.Clear(); _todo.Push((0, far)); _todo.Push((far, n));
            while (_todo.Count > 0)
            {
                var (a, b) = _todo.Pop();
                int idx = -1; best = eps;
                Vector2 pa = r[a], pb = r[b == n ? 0 : b], ab = pb - pa;
                float len = ab.magnitude;
                for (int i = a + 1; i < b; i++)
                {
                    float d = len < 1e-5f ? (r[i] - pa).magnitude : Mathf.Abs(ab.x * (r[i].y - pa.y) - ab.y * (r[i].x - pa.x)) / len;
                    if (d > best) { best = d; idx = i; }
                }
                if (idx >= 0) { _keep[idx] = true; _todo.Push((a, idx)); _todo.Push((idx, b)); }
            }
            to.Clear();
            for (int i = 0; i < n; i++) if (_keep[i]) to.Add(r[i]);
        }

        public void Dispose()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }
    }
}
