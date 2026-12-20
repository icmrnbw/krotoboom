using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>Building material properties.</summary>
    public static class Materials
    {
        /// <summary>Hit points of a block.</summary>
        public static int Hp(byte m) => m switch
        {
            Mat.Straw => 40, Mat.Wood => 120, Mat.Stairs => 120, Mat.Glass => 12, Mat.Brick => 220,
            Mat.Concrete => 380, Mat.Steel => 520, Mat.RConcrete => 650, _ => 200,
        };
        /// <summary>Mass per pixel.</summary>
        public static float Density(byte m) => m switch
        {
            Mat.Straw => 0.3f, Mat.Wood => 0.6f, Mat.Stairs => 0.6f, Mat.Glass => 1.0f, Mat.Brick => 1.6f,
            Mat.Concrete => 2.0f, Mat.Steel => 3.0f, Mat.RConcrete => 2.4f, _ => 1.5f,
        };
        /// <summary>How much mass a joint can hold per pixel of contact (glued or bolted to a neighbour).</summary>
        public static float Glue(byte m) => m switch
        {
            Mat.Straw => 40f, Mat.Wood => 320f, Mat.Stairs => 320f, Mat.Glass => 60f, Mat.Brick => 450f,
            Mat.Concrete => 1300f, Mat.Steel => 1800f, Mat.RConcrete => 1800f, _ => 300f,
        };
        /// <summary>Impact damage multiplier: glass shatters, steel shrugs it off.</summary>
        public static float Fragility(byte m) => m switch
        {
            Mat.Straw => 0.5f, Mat.Wood => 0.8f, Mat.Stairs => 0.8f, Mat.Glass => 3f, Mat.Brick => 1f,
            Mat.Concrete => 0.8f, Mat.Steel => 0.3f, Mat.RConcrete => 0.5f, _ => 1f,
        };
        /// <summary>Chance to catch fire (0 = never).</summary>
        public static float Flammability(byte m) => m switch
        {
            Mat.Straw => 1f, Mat.Wood => 0.45f, Mat.Stairs => 0.45f, _ => 0f,
        };
        /// <summary>Hit points lost per second while burning.</summary>
        public static float BurnRate(byte m) => m switch
        {
            Mat.Straw => 4f, Mat.Wood => 3f, Mat.Stairs => 3f, _ => 0f,
        };
        public static string Name(byte m) => m switch
        {
            Mat.Straw => "солома", Mat.Wood => "дерево", Mat.Stairs => "лестница", Mat.Glass => "стекло", Mat.Brick => "кирпич",
            Mat.Concrete => "бетон", Mat.Steel => "сталь", Mat.RConcrete => "железобетон", _ => "?",
        };
    }

    /// <summary>
    /// One building element (beam, slab piece, wall block, stairs...). While it stands it lives in the
    /// terrain mask (pixels tagged with its id); when it loses support it becomes a rigid body and is
    /// written back into the mask when it comes to rest.
    /// </summary>
    public sealed class Block
    {
        public int Id;
        public byte Mat;
        public float Hp, MaxHp;
        public bool Broken;
        public bool Rubble;          // came to rest after falling: only holds on to what is under it
        public int Releases;         // times it was knocked loose (stops endless settle loops)
        public bool Burning;
        public float Charred;        // 0..1, how much it has burnt
        public FallingIsland Body;   // non-null while moving
        public List<int> Pixels = new List<int>(); // mask indices while static
        public int XMin, YMin, XMax, YMax;          // bounds while static (inclusive)
        public float Mass;
        public float HitCooldown;
        public bool Static => Body == null && !Broken;
        public float Damage01 => MaxHp <= 0 ? 0 : 1f - Math.Max(0, Hp) / MaxHp;
    }

    public struct BreakEvent { public float X, Y, Size; public byte Mat; }

    public sealed partial class World
    {
        public readonly List<Block> Blocks = new List<Block> { null }; // index = id
        public readonly List<BreakEvent> Breaks = new List<BreakEvent>();
        readonly Random _rng = new Random(20261220);
        bool _structureDirty;

        void InitBlocks()
        {
            if (Mask.Owner == null) return;
            for (int id = 1; id < Mask.BlockMats.Count; id++)
            {
                byte m = Mask.BlockMats[id];
                Blocks.Add(new Block { Id = id, Mat = m, Hp = Materials.Hp(m), MaxHp = Materials.Hp(m) });
            }
            for (int i = 0; i < Mask.Owner.Length; i++)
            {
                int o = Mask.Owner[i];
                if (o != 0 && o < Blocks.Count) Blocks[o].Pixels.Add(i);
            }
            foreach (var b in Blocks) if (b != null) RefreshBounds(b);
        }

        void RefreshBounds(Block b)
        {
            b.XMin = b.YMin = int.MaxValue; b.XMax = b.YMax = int.MinValue;
            foreach (int i in b.Pixels)
            {
                int x = i % Mask.Width, y = i / Mask.Width;
                if (x < b.XMin) b.XMin = x; if (x > b.XMax) b.XMax = x;
                if (y < b.YMin) b.YMin = y; if (y > b.YMax) b.YMax = y;
            }
            b.Mass = b.Pixels.Count * Materials.Density(b.Mat);
            if (b.Pixels.Count == 0 && b.Body == null) b.Broken = true;
        }

        DirtyRect BlockRect(Block b) => new DirtyRect { XMin = b.XMin, YMin = b.YMin, XMax = b.XMax + 1, YMax = b.YMax + 1 };

        /// <summary>Centre of a block (static or moving).</summary>
        public void BlockCenter(Block b, out float x, out float y)
        {
            if (b.Body != null) { x = b.Body.X; y = b.Body.Y; }
            else { x = (b.XMin + b.XMax) * 0.5f; y = (b.YMin + b.YMax) * 0.5f; }
        }

        /// <summary>Distance from a point to the block (0 if inside its bounds).</summary>
        float DistanceTo(Block b, float px, float py)
        {
            if (b.Body != null)
            {
                float dx = px - b.Body.X, dy = py - b.Body.Y;
                return Math.Max(0, (float)Math.Sqrt(dx * dx + dy * dy) - b.Body.Radius * 0.6f);
            }
            float cx = Math.Max(b.XMin, Math.Min(b.XMax, px)), cy = Math.Max(b.YMin, Math.Min(b.YMax, py));
            float ex = px - cx, ey = py - cy;
            return (float)Math.Sqrt(ex * ex + ey * ey);
        }

        /// <summary>Hurts a block; it breaks into particles when out of hit points.</summary>
        public void DamageBlock(Block b, float dmg)
        {
            if (b == null || b.Broken || dmg <= 0) return;
            float before = b.Damage01;
            b.Hp -= dmg;
            if (b.Hp <= 0) { BreakBlock(b); return; }
            // Redraw cracks when they change visibly.
            if (b.Static && (int)(b.Damage01 * 4) != (int)(before * 4)) Dirty.Add(BlockRect(b));
        }

        public void BreakBlock(Block b)
        {
            if (b.Broken) return;
            b.Broken = true;
            BlockCenter(b, out float x, out float y);
            if (b.Body != null)
            {
                Breaks.Add(new BreakEvent { X = x, Y = y, Mat = b.Mat, Size = b.Body.Island.Count });
                b.Body.Done = true; b.Body = null;
                return;
            }
            Breaks.Add(new BreakEvent { X = x, Y = y, Mat = b.Mat, Size = b.Pixels.Count });
            foreach (int i in b.Pixels) { Mask.Data[i] = Mat.Air; Mask.Owner[i] = 0; }
            Dirty.Add(BlockRect(b));
            b.Pixels.Clear();
            _structureDirty = true;
        }

        /// <summary>Blast damage, knock-back and fire for blocks near an explosion.</summary>
        void ExplodeBlocks(float x, float y, int radius, int maxDamage, float power)
        {
            float reach = radius + 15f;
            for (int id = 1; id < Blocks.Count; id++)
            {
                var b = Blocks[id];
                if (b.Broken) continue;
                float d = DistanceTo(b, x, y);
                // Fire reaches a bit further than the blast.
                float fireReach = reach * 1.5f + 20f;
                if (d < fireReach && Materials.Flammability(b.Mat) > 0
                    && _rng.NextDouble() < Materials.Flammability(b.Mat) * (0.5 + 0.5 * (1f - d / fireReach)) * FireFactor)
                    Ignite(b);
                if (d >= reach) continue;
                float k = 1f - d / reach;
                DamageBlock(b, maxDamage * power * k);
                if (b.Broken) continue;
                // A block built into the structure stays put unless destroyed; loose ones get thrown.
                if (b.Body == null) continue;
                float kick = 9000f * maxDamage * k / (b.Mass + 1500f);
                BlockCenter(b, out float bx, out float by);
                float dx = bx - x, dy = by - y; float dl = (float)Math.Sqrt(dx * dx + dy * dy) + 1f;
                var f = b.Body;
                f.VX += dx / dl * kick; f.VY += dy / dl * kick + kick * 0.25f;
                f.W += (dx > 0 ? -1 : 1) * kick * 0.012f;
            }
        }

        void Ignite(Block b)
        {
            if (b.Broken || b.Burning || Materials.Flammability(b.Mat) <= 0) return;
            b.Burning = true;
        }

        /// <summary>Turns a standing block into a moving rigid body.</summary>
        void Release(Block b)
        {
            if (!b.Static || b.Pixels.Count == 0) return;
            if (Islands.Count >= MaxDebris) return; // too busy: it stays for now
            int w = b.XMax - b.XMin + 1, h = b.YMax - b.YMin + 1;
            var isl = new Island { OriginX = b.XMin, OriginY = b.YMin, Width = w, Height = h, Pixels = new byte[w * h], Count = b.Pixels.Count };
            foreach (int i in b.Pixels)
            {
                int x = i % Mask.Width - b.XMin, y = i / Mask.Width - b.YMin;
                isl.Pixels[y * w + x] = Mask.Data[i];
                Mask.Data[i] = Mat.Air; Mask.Owner[i] = 0;
            }
            Dirty.Add(BlockRect(b));
            b.Pixels.Clear();
            b.Releases++;
            var f = MakeRigid(isl, 0, b);
            if (f == null) { b.Broken = true; Breaks.Add(new BreakEvent { X = isl.OriginX + w * 0.5f, Y = isl.OriginY + h * 0.5f, Mat = b.Mat, Size = isl.Count }); }
            _structureDirty = true;
            foreach (var m in Moles) if (m.Grounded && !m.Drowned && !GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y; }
        }

        // ---------------- support ----------------

        enum Joint : byte { Rests = 0, Side = 1, Hangs = 2 }

        struct Edge { public int From, To, Len; public Joint Kind; }

        /// <summary>
        /// Works out which standing blocks are still held up. A block is held if a chain of joints
        /// reaches the ground. Resting on something is always strong; side and hanging joints are glue
        /// that snaps when the weight hanging on it is more than the material can hold. Anything not
        /// held starts to fall.
        /// </summary>
        public void UpdateSupport()
        {
            _structureDirty = false;
            if (Mask.Owner == null || Blocks.Count <= 1) return;
            int n = Blocks.Count;
            // Contacts between neighbours.
            var edges = new Dictionary<long, Edge>();
            int W = Mask.Width;
            for (int id = 1; id < n; id++)
            {
                var b = Blocks[id];
                if (!b.Static) continue;
                foreach (int i in b.Pixels)
                {
                    int x = i % W, y = i / W;
                    if (y == 0) { AddEdge(edges, 0, id, Joint.Rests); continue; }
                    Touch(edges, id, i - W, Joint.Rests);
                    if (y + 1 < Mask.Height) Touch(edges, id, i + W, Joint.Hangs);
                    if (x > 0) Touch(edges, id, i - 1, Joint.Side);
                    if (x + 1 < W) Touch(edges, id, i + 1, Joint.Side);
                }
            }
            foreach (var (la, lb) in Mask.Links)
            {
                if (la >= n || lb >= n) continue;
                var A = Blocks[la]; var B = Blocks[lb];
                if (!A.Static || !B.Static || A.Rubble || B.Rubble) continue;
                AddEdge(edges, la, lb, Joint.Rests);
            }
            var into = new List<Edge>[n];
            foreach (var e in edges.Values)
            {
                (into[e.To] ??= new List<Edge>()).Add(e);
            }
            var banned = new HashSet<long>();
            var dist = new int[n]; var parent = new Edge[n]; var order = new List<int>(n); var done = new bool[n];
            var load = new float[n];
            for (int pass = 0; pass < 80; pass++)
            {
                // Dijkstra from the ground (node 0); resting costs 1, glue costs 4.
                for (int i = 0; i < n; i++) { dist[i] = int.MaxValue; done[i] = false; }
                dist[0] = 0; order.Clear();
                var outOf = BuildOut(into, n);
                while (true)
                {
                    int best = -1, bd = int.MaxValue;
                    for (int i = 0; i < n; i++) if (!done[i] && dist[i] < bd) { bd = dist[i]; best = i; }
                    if (best < 0) break;
                    done[best] = true; order.Add(best);
                    if (outOf[best] == null) continue;
                    foreach (var e in outOf[best])
                    {
                        if (done[e.To] || banned.Contains(Key(e.From, e.To, e.Kind))) continue;
                        var tb = Blocks[e.To];
                        if (e.Kind != Joint.Rests && tb.Rubble) continue; // loose rubble only rests on things
                        int c = bd + (e.Kind == Joint.Rests ? 1 : 4);
                        if (c < dist[e.To]) { dist[e.To] = c; parent[e.To] = e; }
                    }
                }
                // Weight carried through each joint.
                for (int i = 0; i < n; i++) load[i] = 0;
                // Only the most overloaded joint snaps per pass: the load then finds another way
                // (each floor can hang from its own slab), which is how real frames share weight.
                float worst = 1f; long worstKey = -1;
                for (int k = order.Count - 1; k >= 1; k--)
                {
                    int id = order[k];
                    load[id] += Blocks[id].Mass;
                    var e = parent[id];
                    if (e.Kind != Joint.Rests)
                    {
                        byte ma = Blocks[id].Mat, mb = e.From == 0 ? Mat.RConcrete : Blocks[e.From].Mat;
                        float cap = Math.Min(Materials.Glue(ma), Materials.Glue(mb)) * e.Len;
                        float ratio = load[id] / Math.Max(1f, cap);
                        if (ratio > worst) { worst = ratio; worstKey = Key(e.From, e.To, e.Kind); }
                    }
                    load[e.From] += load[id];
                }
                if (worstKey < 0) break;
                banned.Add(worstKey);
            }
            for (int id = 1; id < n; id++)
            {
                var b = Blocks[id];
                if (!b.Static || dist[id] != int.MaxValue) continue;
                if (b.Rubble && b.Releases > 3) continue; // give up on it: it stays where it is
                Release(b);
            }
        }

        static long Key(int from, int to, Joint k) => ((long)from << 34) | ((long)to << 2) | (long)k;

        static List<Edge>[] BuildOut(List<Edge>[] into, int n)
        {
            var o = new List<Edge>[n];
            for (int i = 0; i < n; i++)
                if (into[i] != null)
                    foreach (var e in into[i]) (o[e.From] ??= new List<Edge>()).Add(e);
            return o;
        }

        void Touch(Dictionary<long, Edge> edges, int id, int j, Joint kind)
        {
            if ((Mask.Data[j] & Mat.TypeMask) == 0) return;
            int o = Mask.Owner[j];
            if (o == id) return;
            if (o != 0 && !Blocks[o].Static) return;
            AddEdge(edges, o, id, kind);
        }

        static void AddEdge(Dictionary<long, Edge> edges, int from, int to, Joint kind)
        {
            long key = Key(from, to, kind);
            if (edges.TryGetValue(key, out var e)) { e.Len++; edges[key] = e; }
            else edges[key] = new Edge { From = from, To = to, Kind = kind, Len = 1 };
        }

        // ---------------- fire ----------------

        /// <summary>Burning blocks lose hit points, char, set neighbours alight and scorch moles.</summary>
        void StepFire()
        {
            bool spread = Tick % 30 == 0;
            for (int id = 1; id < Blocks.Count; id++)
            {
                var b = Blocks[id];
                if (b.Broken || !b.Burning) continue;
                if (b.Body != null && b.Body.Y < WaterLevel + 4) { b.Burning = false; continue; }
                float rate = Materials.BurnRate(b.Mat);
                b.Charred = Math.Min(1f, b.Charred + rate * Dt / b.MaxHp);
                DamageBlock(b, rate * Dt);
                if (b.Broken) continue;
                if (spread && DouseChance > 0 && _rng.NextDouble() < DouseChance) { b.Burning = false; continue; } // rain puts it out
                if (spread)
                {
                    if (b.Static) Dirty.Add(BlockRect(b)); // charring
                    BlockBounds(b, out float x0, out float y0, out float x1, out float y1);
                    for (int j = 1; j < Blocks.Count; j++)
                    {
                        var o = Blocks[j];
                        if (o.Broken || o.Burning || Materials.Flammability(o.Mat) <= 0) continue;
                        BlockBounds(o, out float a0, out float b0, out float a1, out float b1);
                        if (a0 > x1 + 4 || a1 < x0 - 4 || b0 > y1 + 4 || b1 < y0 - 4) continue;
                        if (_rng.NextDouble() < Materials.Flammability(o.Mat) * 0.35 * FireFactor) Ignite(o);
                    }
                    if (Tick % 60 == 0)
                        foreach (var m in Moles)
                        {
                            if (!m.Alive) continue;
                            if (m.X + Mole.HalfW < x0 - 4 || m.X - Mole.HalfW > x1 + 4 || m.Y + Mole.H < y0 - 4 || m.Y > y1 + 6) continue;
                            Hurt(m, 3);
                        }
                }
            }
        }

        void BlockBounds(Block b, out float x0, out float y0, out float x1, out float y1)
        {
            if (b.Body != null)
            {
                x0 = b.Body.X - b.Body.Radius; x1 = b.Body.X + b.Body.Radius;
                y0 = b.Body.Y - b.Body.Radius; y1 = b.Body.Y + b.Body.Radius;
            }
            else { x0 = b.XMin; y0 = b.YMin; x1 = b.XMax; y1 = b.YMax; }
        }

        /// <summary>True while any block is on fire (for the camera and HUD).</summary>
        public bool AnyFire()
        {
            for (int id = 1; id < Blocks.Count; id++) if (!Blocks[id].Broken && Blocks[id].Burning) return true;
            return false;
        }
    }
}
