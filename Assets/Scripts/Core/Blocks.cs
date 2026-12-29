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
            Mat.Concrete => 380, Mat.Steel => 520, Mat.RConcrete => 650, Mat.Foam => 60, Mat.Keg => 30, Mat.Ice => 140, Mat.Stone => 420, _ => 200,
        };
        /// <summary>Mass per pixel (the physics uses it as density).</summary>
        public static float Density(byte m) => m switch
        {
            Mat.Straw => 0.3f, Mat.Wood => 0.6f, Mat.Stairs => 0.6f, Mat.Glass => 1.0f, Mat.Brick => 1.6f,
            Mat.Concrete => 2.0f, Mat.Steel => 3.0f, Mat.RConcrete => 2.4f, Mat.Foam => 0.12f, Mat.Keg => 0.9f, Mat.Ice => 0.8f, Mat.Stone => 2.2f, _ => 1.5f,
        };
        public static float Friction(byte m) => m switch
        {
            Mat.Straw => 0.9f, Mat.Foam => 0.9f, Mat.Glass => 0.35f, Mat.Steel => 0.45f, Mat.Wood => 0.75f, Mat.Stairs => 0.75f, Mat.Ice => 0.08f, _ => 0.7f,
        };
        /// <summary>Impact damage multiplier: glass shatters, steel shrugs it off.</summary>
        public static float Fragility(byte m) => m switch
        {
            Mat.Straw => 0.5f, Mat.Wood => 0.8f, Mat.Stairs => 0.8f, Mat.Glass => 3f, Mat.Brick => 1f,
            Mat.Concrete => 0.8f, Mat.Steel => 0.3f, Mat.RConcrete => 0.5f, Mat.Foam => 0.12f, Mat.Keg => 1.5f, Mat.Ice => 1.2f, Mat.Stone => 0.6f, _ => 1f,
        };
        /// <summary>Chance to catch fire (0 = never).</summary>
        public static float Flammability(byte m) => m switch
        {
            Mat.Straw => 1f, Mat.Foam => 0.9f, Mat.Wood => 0.45f, Mat.Stairs => 0.45f, Mat.Keg => 0.5f, _ => 0f,
        };
        /// <summary>Hit points lost per second while burning.</summary>
        public static float BurnRate(byte m) => m switch
        {
            Mat.Straw => 6f, Mat.Foam => 12f, Mat.Wood => 5f, Mat.Stairs => 5f, Mat.Keg => 21f, _ => 0f,
        };
        public static string Name(byte m) => m switch
        {
            Mat.Straw => "солома", Mat.Wood => "дерево", Mat.Stairs => "лестница", Mat.Glass => "стекло", Mat.Brick => "кирпич",
            Mat.Concrete => "бетон", Mat.Steel => "сталь", Mat.RConcrete => "железобетон", Mat.Foam => "пена", Mat.Keg => "порох", Mat.Ice => "лёд", Mat.Stone => "камень", _ => "?",
        };
    }

    /// <summary>Which blocks touch which: beams touch everything; walls and posts pass through each other.</summary>
    public enum BlockLayer : byte { Front = 0, Frame = 1, Beam = 2 }

    /// <summary>How a map wants a block placed.</summary>
    public sealed class BlockSpec
    {
        public byte Mat;
        public BlockLayer Layer;
        public float X, Y;                 // centre (centroid) in the world
        public (float x, float y)[] Verts; // convex outline around the centre, counter-clockwise
        public bool Background => Layer == BlockLayer.Frame; // post in depth: holds things up, moles and shots pass it
        public int JointTo = -1;           // index of a spec this one is bolted to (stairs to the floor above); breaks off with it
        public float JointX, JointY;       // world point of the bolt
        public int[] Also;                 // other specs it is bolted to; they hold it when the first one breaks
        /// <summary>Set in the ground and stiff as a rock until it breaks or the ground under it is gone (the foot of a crane).</summary>
        public bool Rooted;
        /// <summary>A big thing that hangs: how soon it stops swinging. Moles may rely on it like on a floor. 0 = small or not hanging.</summary>
        public float Sway;
        /// <summary>A link of a cable: the pull it is made for, in weights of a wooden beam of 100 x 20 px. Under more it frays and snaps. 0 = holds anything.</summary>
        public float Holds;
        /// <summary>In depth like a post, but it belongs to somebody (1 + the number of the team), and the shots of the others hit it: cables, cranes. World.Sky = to nobody, everyone's shots hit it. 0 = shots pass it. See World.Meets.</summary>
        public int Of;
        /// <summary>The cable or chain it is a link of, counted from 1. 0 = none.</summary>
        public int Rope;
        /// <summary>A chain: it does not stop a shot, but it does not stay unhurt either.</summary>
        public bool Thin;
        /// <summary>Boards soaked against fire: they burn for a few seconds, get a crust of coal and go out for good. One fire scorches a scaffold, it does not eat it.</summary>
        public bool Treated;
        public float Density, Hp;          // when not the usual ones of the material (hollow hulls)
        public string Pic;                 // drawn as this picture instead of a cut sheet of the material
        /// <summary>Not part of a building that has to stand still: it may swing, float and roll from the start.</summary>
        public bool Loose;

        public static BlockSpec Box(byte mat, float x0, float y0, float x1, float y1, bool background = false)
        {
            float hx = (x1 - x0) * 0.5f, hy = (y1 - y0) * 0.5f;
            return new BlockSpec
            {
                Mat = mat, X = x0 + hx, Y = y0 + hy, Layer = background ? BlockLayer.Frame : BlockLayer.Front,
                Verts = new[] { (-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy) },
            };
        }

        /// <summary>Any convex polygon given in world points (counter-clockwise).</summary>
        public static BlockSpec Poly(byte mat, params (float x, float y)[] pts)
        {
            double sa = 0;
            for (int i = 0; i < pts.Length; i++) { var p = pts[i]; var q = pts[(i + 1) % pts.Length]; sa += p.x * q.y - q.x * p.y; }
            if (sa < 0) { pts = ((float, float)[])pts.Clone(); Array.Reverse(pts); } // make it counter-clockwise
            double a = 0, cx = 0, cy = 0;
            for (int i = 0; i < pts.Length; i++)
            {
                var p = pts[i]; var q = pts[(i + 1) % pts.Length];
                double cr = p.x * q.y - q.x * p.y;
                a += cr; cx += (p.x + q.x) * cr; cy += (p.y + q.y) * cr;
            }
            a *= 0.5; cx /= 6 * a; cy /= 6 * a;
            var v = new (float, float)[pts.Length];
            for (int i = 0; i < pts.Length; i++) v[i] = ((float)(pts[i].x - cx), (float)(pts[i].y - cy));
            return new BlockSpec { Mat = mat, X = (float)cx, Y = (float)cy, Verts = v };
        }
    }

    /// <summary>
    /// A building block: a rigid body that is always alive, like in physics puzzle games. It stands
    /// only because it rests on something; the physics engine (Box2D through the game layer) moves it.
    /// </summary>
    public sealed class Block
    {
        public int Id;
        public byte Mat;
        public float Hp, MaxHp;
        public bool Broken, Background, IsStairs;
        public BlockLayer Layer;
        public bool Burning;
        public float Charred;            // 0..1
        public bool Treated;             // soaked against fire, see BlockSpec
        /// <summary>How black it looks.</summary>
        public float Soot => Treated ? Math.Min(1f, Charred * .75f / Crust) : Charred;
        /// <summary>With so much of it turned to coal, treated wood goes out and does not catch fire any more.</summary>
        public const float Crust = .2f;
        public float Acid, Eaten;        // how wet with acid it is now, and how much it has been eaten away (0..1)
        public float Soak;               // drops of acid that touch it in this tick
        public float Foam;               // seconds of protection left from soda foam
        public float Grow = 1f;          // a bubble of building foam swelling up, 0..1
        public float Load, LoadSent, Standing, Bearing; // extra weight on building foam: moles, minus what the water carries
        public bool IsFoam;              // a bubble of building foam
        public bool Loose;               // swings, floats or rolls: not held in place
        public bool Rooted;              // stands stiff in the ground
        public float Sway;               // part of a big hanging thing, see BlockSpec
        public float Holds, Pull;        // a link of a cable: what it can take, and what pulls at it now
        public int Of;                   // in depth, but the shots of the other side hit it, see BlockSpec
        public Rope Rope;                // the cable or chain it is a link of
        public bool Thin;                // a chain
        public bool Chute;               // hangs on a parachute until it touches something
        public float Lit;                // a keg with a burning fuse: seconds until it goes off
        public int Hanging;              // ticks it has not come down any further
        public float Density;
        public float Wet;                // how much of it is under water, 0..1
        public string Pic;
        public float X, Y, Angle;        // pose (centroid)
        public float VX, VY, W;          // velocity, px/s and rad/s
        public bool Awake;
        public (float x, float y)[] Verts;
        public float Radius, Area, Mass;
        public float HitCooldown;
        public float PendingImpact;      // hardest hit this tick (px/s), set by the physics
        public Block PendingOther;       // what it hit (null = ground)
        public readonly HashSet<int> Crushed = new HashSet<int>();
        public object View;              // physics/render handles, owned by the game layer
        public float C = 1, S;           // cos/sin of Angle

        /// <summary>Pose the block was built in, once the tower has settled.</summary>
        public float HomeX, HomeY, HomeAngle;
        /// <summary>Still standing where it was built, as part of the building.</summary>
        public bool InPlace => Math.Abs(X - HomeX) < 8f && Math.Abs(Y - HomeY) < 8f && Math.Abs(Angle - HomeAngle) < 0.12f;

        public float Damage01 => MaxHp <= 0 ? 0 : 1f - Math.Max(0, Hp) / MaxHp;
        public float Speed => (float)Math.Sqrt(VX * VX + VY * VY) + Math.Abs(W) * Radius;

        public void World(int i, out float x, out float y)
        {
            var v = Verts[i];
            x = X + v.x * C - v.y * S; y = Y + v.x * S + v.y * C;
        }
    }

    /// <summary>The rigid-body engine that moves blocks (Box2D in the game; none in pure simulations).</summary>
    public interface IBlockPhysics
    {
        void Add(Block b);
        /// <summary>Bolts block a to block b at the given world point (breaks under load).</summary>
        void Joint(Block a, Block b, float x, float y);
        /// <summary>One more bolt between two pieces of the same thing: it takes over when what one of them hangs on breaks.</summary>
        void Brace(Block a, Block b);
        /// <summary>Glues a bubble of foam to a block, or to the ground when b is null, at a world point. Bends and tears under load.</summary>
        void Weld(Block a, Block b, float x, float y);
        /// <summary>Lets two blocks overlap without pushing each other apart.</summary>
        void PassThrough(Block a, Block b);
        /// <summary>Extra weight resting on a block (negative: something lifts it), and whether it is in water.</summary>
        void Load(Block b, float mass, bool wet);
        void Remove(Block b);
        void Step(float dt);
        /// <summary>Runs the simulation for a while with nothing else going on, then puts every body to sleep.</summary>
        void Settle(int steps, float dt);
        /// <summary>Copies the body's pose and velocity into the block.</summary>
        void Sync(Block b);
        void Impulse(Block b, float vx, float vy, float spin);
        void GroundChanged(DirtyRect r);
        /// <summary>Lets block a turn round a point of block b, or of the world when b is null. Strength as in LinkSpec.</summary>
        void Hinge(Block a, Block b, float x, float y, float strength);
        /// <summary>Where the surface of the water is. Light things float on it.</summary>
        void Water(float level);
        /// <summary>A weight standing on a block at a point during the next step (moles on things that float).</summary>
        void Press(Block b, float x, float y, float mass);
    }

    public struct BreakEvent { public float X, Y, Size; public byte Mat; public string Pic; }

    public sealed partial class World
    {
        public readonly List<Block> Blocks = new List<Block>();
        public readonly List<BreakEvent> Breaks = new List<BreakEvent>();
        readonly Random _rng = new Random(20261220);
        IBlockPhysics _physics;
        public DirtyRect GroundDirty = DirtyRect.Empty;

        /// <summary>Plugs in the physics engine and creates a body for every block.</summary>
        public IBlockPhysics Physics
        {
            get => _physics;
            set
            {
                _physics = value;
                if (value == null) return;
                value.Water(Abyss ? -1e6f : WaterLevel);
                for (int i = 0; i < Blocks.Count; i++) value.Add(Blocks[i]);
                for (int i = 0; i < Blocks.Count; i++)
                {
                    var spec = Mask.BlockSpecs[i];
                    if (spec.JointTo >= 0) value.Joint(Blocks[i], Blocks[spec.JointTo], spec.JointX, spec.JointY);
                    if (spec.Also != null) foreach (int o in spec.Also) value.Brace(Blocks[i], Blocks[o]);
                }
                foreach (var l in Mask.Links) value.Hinge(Blocks[l.A], l.B < 0 ? null : Blocks[l.B], l.X, l.Y, l.Strength);
                value.GroundChanged(new DirtyRect { XMin = 0, YMin = 0, XMax = Mask.Width, YMax = Mask.Height });
                // Let the stacks take their weight before the match starts, then put them to sleep
                // (as physics puzzle games do), so the towers stand still until something hits them.
                value.Settle(240, Dt);
                foreach (var b in Blocks)
                {
                    b.Awake = true; // so that the pose is read although the body sleeps
                    value.Sync(b);
                    b.C = (float)Math.Cos(b.Angle); b.S = (float)Math.Sin(b.Angle);
                    b.PendingImpact = 0; b.PendingOther = null;
                    b.HomeX = b.X; b.HomeY = b.Y; b.HomeAngle = b.Angle;
                }
                RebuildGrid();
            }
        }

        void InitBlocks()
        {
            foreach (var s in Mask.BlockSpecs) NewBlock(s);
            foreach (var b in Blocks) if (b.Mat == Mat.Ice) _slippery = true;
            RebuildGrid();
        }

        /// <summary>Makes a block out of what the map says about it and puts it on the list.</summary>
        Block NewBlock(BlockSpec s)
        {
            var b = new Block
            {
                Id = Blocks.Count, Mat = s.Mat, Hp = s.Hp > 0 ? s.Hp : Materials.Hp(s.Mat), X = s.X, Y = s.Y, Density = s.Density > 0 ? s.Density : Materials.Density(s.Mat),
                Verts = s.Verts, Background = s.Background, Layer = s.Layer, IsStairs = s.Mat == Mat.Stairs, Loose = s.Loose, Pic = s.Pic,
                Rooted = s.Rooted, Sway = s.Sway, Holds = s.Holds, Of = s.Of, Thin = s.Thin, Treated = s.Treated,
            };
            b.MaxHp = b.Hp;
            double a = 0; float r2 = 0;
            for (int k = 0; k < s.Verts.Length; k++)
            {
                var p = s.Verts[k]; var q = s.Verts[(k + 1) % s.Verts.Length];
                a += p.x * q.y - q.x * p.y;
                r2 = Math.Max(r2, p.x * p.x + p.y * p.y);
            }
            b.Area = (float)Math.Abs(a * 0.5);
            b.Mass = b.Area * b.Density;
            b.Radius = (float)Math.Sqrt(r2);
            Blocks.Add(b);
            if (b.Mat == Mat.Keg) _kegs.Add(b);
            if (b.Holds > 0 || b.Thin || s.Rope > 0) Tie(b, s.Rope);
            return b;
        }

        // ---------------- geometry ----------------

        /// <summary>True if the axis-aligned box overlaps the block (separating axis test).</summary>
        static bool BoxOverlaps(Block b, float x0, float y0, float x1, float y1)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f, hx = (x1 - x0) * 0.5f, hy = (y1 - y0) * 0.5f;
            float dx = b.X - cx, dy = b.Y - cy, rr = b.Radius + hx + hy;
            if (dx * dx + dy * dy > rr * rr) return false;
            int n = b.Verts.Length;
            Span<float> wx = stackalloc float[8]; Span<float> wy = stackalloc float[8];
            float mnx = float.MaxValue, mxx = float.MinValue, mny = float.MaxValue, mxy = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                b.World(i, out float px, out float py);
                wx[i] = px; wy[i] = py;
                if (px < mnx) mnx = px; if (px > mxx) mxx = px;
                if (py < mny) mny = py; if (py > mxy) mxy = py;
            }
            if (mxx <= x0 || mnx >= x1 || mxy <= y0 || mny >= y1) return false;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float ax = wy[j] - wy[i], ay = -(wx[j] - wx[i]); // outward normal for CCW
                float pmin = float.MaxValue, pmax = float.MinValue;
                for (int k = 0; k < n; k++) { float p = wx[k] * ax + wy[k] * ay; if (p < pmin) pmin = p; if (p > pmax) pmax = p; }
                float c = cx * ax + cy * ay, e = hx * Math.Abs(ax) + hy * Math.Abs(ay);
                if (c - e >= pmax || c + e <= pmin) return false;
            }
            return true;
        }

        /// <summary>Signed distance from a point to the block outline (negative inside) and the outward normal of the nearest edge.</summary>
        static float Distance(Block b, float px, float py, out float nx, out float ny)
        {
            int n = b.Verts.Length;
            float best = float.MaxValue, inside = float.MinValue; nx = 0; ny = 1;
            float inx = 0, iny = 1;
            bool isIn = true;
            for (int i = 0; i < n; i++)
            {
                b.World(i, out float ax, out float ay);
                b.World((i + 1) % n, out float bx, out float by);
                float ex = bx - ax, ey = by - ay, len = (float)Math.Sqrt(ex * ex + ey * ey) + 1e-6f;
                float onx = ey / len, ony = -ex / len;
                float side = (px - ax) * onx + (py - ay) * ony;
                if (side > 0) isIn = false;
                if (side > inside) { inside = side; inx = onx; iny = ony; }
                float t = ((px - ax) * ex + (py - ay) * ey) / (len * len);
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                float qx = ax + ex * t - px, qy = ay + ey * t - py, d = (float)Math.Sqrt(qx * qx + qy * qy);
                if (d < best) { best = d; nx = onx; ny = ony; }
            }
            if (isIn) { nx = inx; ny = iny; return inside; }
            return best;
        }

        /// <summary>Solid ground or a block at a point.</summary>
        public bool SolidAt(float x, float y) => Mask.Solid((int)Math.Floor(x), (int)Math.Floor(y)) || BlockAt(x, y, 0) != null;

        /// <summary>Distance from a point to the block (0 inside).</summary>
        static float DistanceTo(Block b, float x, float y) => Math.Max(0, Distance(b, x, y, out _, out _));

        // ---------------- damage ----------------

        public void DamageBlock(Block b, float dmg)
        {
            if (b == null || b.Broken || dmg <= 0) return;
            b.Hp -= dmg;
            if (b.Rope != null && !b.Rope.Cut) Wear(b, dmg);
            if (b.Hp <= 0) BreakBlock(b);
        }

        /// <summary>How many blocks have been broken since the start.</summary>
        public int Wrecked;

        public void BreakBlock(Block b)
        {
            if (b.Broken) return;
            b.Broken = true; b.Burning = false; if (!b.IsFoam) Wrecked++;
            if (b.Rope != null && !b.Rope.Cut) Part(b);
            Breaks.Add(new BreakEvent { X = b.X, Y = b.Y, Mat = b.Mat, Size = b.Area, Pic = b.Pic });
            _physics?.Remove(b);
            if (b.Mat == Mat.Keg) LightKeg(b.X, b.Y);
        }

        /// <summary>Blast damage, push and fire for blocks near an explosion.</summary>
        void ExplodeBlocks(float x, float y, int radius, int maxDamage, float power)
        {
            float reach = radius + 15f;
            float fireReach = reach * 1.5f + 20f;
            _torn.Clear();
            foreach (var b in Blocks)
            {
                if (b.Broken) continue;
                float cdx = b.X - x, cdy = b.Y - y;
                if (cdx * cdx + cdy * cdy > (fireReach + b.Radius) * (fireReach + b.Radius)) continue;
                float d = DistanceTo(b, x, y);
                if (d < fireReach && Burnable(b)
                    && _rng.NextDouble() < Materials.Flammability(b.Mat) * (0.5 + 0.5 * (1f - d / fireReach)) * FireFactor)
                    b.Burning = true;
                if (d >= reach) continue;
                float k = 1f - d / reach;
                // A blast tears at a cable once, where it is closest, however many links are in reach.
                if (b.Rope != null && !b.Rope.Cut)
                {
                    int i = _torn.FindIndex(t => t.link.Rope == b.Rope);
                    if (i < 0) _torn.Add((b, k)); else if (_torn[i].k < k) _torn[i] = (b, k);
                }
                else DamageBlock(b, maxDamage * power * k);
                if (b.Broken) continue;
                // The blast shoves it; light blocks fly.
                float kick = BlastKick * maxDamage * k * (0.5f + power * 0.25f) / (b.Mass + 3000f);
                float dl = (float)Math.Sqrt(cdx * cdx + cdy * cdy) + 1f;
                _physics?.Impulse(b, cdx / dl * kick, cdy / dl * kick + kick * 0.3f, (cdx > 0 ? -1 : 1) * kick * 0.01f);
            }
            foreach (var (link, k) in _torn) { OnLink(link, x, y, out float px, out float py); Strike(link, Torn(link, maxDamage * power * k), px, py); }
        }
        readonly List<(Block link, float k)> _torn = new List<(Block, float)>();

        public static float BlastKick = 14000f;

        // ---------------- per tick ----------------

        const float ImpactSafe = 140f, ImpactDamageK = 0.22f;

        void StepBlocks()
        {
            if (_physics == null) return;
            _physics.Step(Dt);
            bool moved = false;
            foreach (var b in Blocks)
            {
                if (b.Broken) continue;
                bool was = b.Awake;
                _physics.Sync(b);
                if (b.HitCooldown > 0) b.HitCooldown -= Dt;
                if (!b.Awake && !was) continue;
                moved = true;
                b.C = (float)Math.Cos(b.Angle); b.S = (float)Math.Sin(b.Angle);
                Splash(b);
                // What is heavier than water sinks out of sight; light things bob up again. Walls that stand in a flood stay.
                bool floats = b.Density < 0.98f || b.Loose;
                if (b.Y + b.Radius < WaterLevel - (floats ? 140 : 10) && !b.InPlace || b.X < -400 || b.X > Mask.Width + 400)
                {
                    b.Broken = true; b.Burning = false; _physics.Remove(b);
                }
            }
            if (moved) { RebuildGrid(); CarryMoles(); }
            StepCables();
            StepFoam();
            // Hard knocks hurt.
            foreach (var b in Blocks)
            {
                if (b.Broken || b.PendingImpact <= ImpactSafe) { b.PendingImpact = 0; b.PendingOther = null; continue; }
                float e = (b.PendingImpact - ImpactSafe) * ImpactDamageK;
                var o = b.PendingOther;
                b.PendingImpact = 0; b.PendingOther = null;
                if (b.HitCooldown > 0) continue;
                b.HitCooldown = 0.2f;
                // A light thing hitting a heavy one suffers more than the heavy one.
                float self = o == null ? 1f : Math.Min(1.5f, (float)Math.Sqrt(o.Mass / Math.Max(1f, b.Mass)));
                DamageBlock(b, e * Materials.Fragility(b.Mat) * Math.Max(0.4f, self));
            }
            PushMolesByBlocks();
            FindFooting();
        }

        public bool BlocksMoving(float faster = 12f)
        {
            foreach (var b in Blocks) if (!b.Broken && b.Awake && b.Speed > (b.Holds > 0 ? 60f : faster)) return true; // (the stump of a cable may dangle)
            return false;
        }

        /// <summary>Moles caught by moving blocks: crushed when hit hard, otherwise squeezed out.</summary>
        void PushMolesByBlocks()
        {
            foreach (var m in Moles)
            {
                if (m.Drowned) continue;
                float x0 = m.X - Mole.HalfW, x1 = m.X + Mole.HalfW + 1, y0 = m.Y, y1 = m.Y + Mole.H;
                bool pushed = false;
                foreach (var b in Blocks)
                {
                    if (b.Broken || b.Background || b.IsStairs || !b.Awake || b.Lit > 0) continue;     // (a keg from a club goes off instead)
                    if (!BoxOverlaps(b, x0, y0, x1, y1)) continue;
                    pushed = true;
                    float rx = m.X - b.X, ry = m.CenterY - b.Y;
                    float vx = b.VX - b.W * ry, vy = b.VY + b.W * rx;
                    float v = (float)Math.Sqrt(vx * vx + vy * vy);
                    if (v > 110f && !b.IsFoam && b.Crushed.Add(m.Id))
                    {
                        int dmg = (int)Math.Min(40f, v / 12f * Math.Min(1f, 0.3f + b.Mass / 4000f));
                        Hurt(m, dmg);
                        m.Knocked = true; m.Grounded = false; m.FallStartY = m.Y;
                        m.VX = (vx * 0.9f + (rx >= 0 ? 70f : -70f)) * Shove(m);
                        m.VY = (Math.Max(vy, 0) + 160f) * Shove(m);
                    }
                    break;
                }
                // Only a block that moved into the mole squeezes it out (a mole hopping up through
                // a staircase is not stuck).
                if (pushed && BoxHit(m.X, m.Y)) { Unstick(m); if (m.Grounded && !GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y; } }
                else if (m.Grounded && !m.Knocked && m.ClingTick != Tick && !GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y; }
            }
        }

        // ---------------- fire ----------------

        /// <summary>
        /// Somebody is thinking about a turn, or saying goodbye. Meanwhile no house burns down, no fire spreads, and
        /// flames and acid only hurt a mole that walks into them. Rain and foam go on putting fires out.
        /// </summary>
        public bool FireWaits;

        /// <summary>Can it catch fire now? Not what is wet with foam, nor what lies in the water, nor treated wood that has its crust.</summary>
        bool Burnable(Block b) => !b.Broken && b.Foam <= 0 && !Sunk(b) && Materials.Flammability(b.Mat) > 0 && !(b.Treated && b.Charred >= Block.Crust);

        bool Sunk(Block b) => b.Y < WaterLevel + 4;

        /// <summary>Do flames and acid hurt this mole at the moment?</summary>
        bool Feels(Mole m) => m.Alive && (!FireWaits || m.WalkingThisTick);

        void StepFire()
        {
            bool spread = Tick % 30 == 0;
            foreach (var b in Blocks)
            {
                if (b.Broken || !b.Burning) continue;
                if (Sunk(b)) { b.Burning = false; continue; }
                if (!FireWaits)
                {
                    float rate = Materials.BurnRate(b.Mat);
                    b.Charred = Math.Min(1f, b.Charred + rate * Dt / b.MaxHp);
                    DamageBlock(b, rate * Dt);
                    if (b.Treated && b.Charred >= Block.Crust) { b.Burning = false; continue; }
                }
                if (b.Broken || !spread) continue;
                if (DouseChance > 0 && _rng.NextDouble() < DouseChance) { b.Burning = false; continue; } // rain puts it out
                if (!FireWaits) foreach (var o in Blocks)
                {
                    if (o.Burning || !Burnable(o)) continue;
                    float dx = o.X - b.X, dy = o.Y - b.Y, rr = o.Radius + b.Radius + 6f;
                    if (dx * dx + dy * dy > rr * rr) continue;
                    if (Distance(o, b.X, b.Y, out _, out _) > b.Radius + 6f) continue;
                    if (_rng.NextDouble() < Materials.Flammability(o.Mat) * (o.Treated ? 0.2 : 0.35) * FireFactor) o.Burning = true;
                }
                if (Tick % 60 == 0)
                    foreach (var m in Moles)
                    {
                        if (m.Singed == Tick || !Feels(m)) continue; // a room full of flames is no worse than one burning wall
                        float dx = m.X - b.X, dy = m.CenterY - b.Y, rr = b.Radius + 14f;
                        if (dx * dx + dy * dy > rr * rr) continue;
                        if (Distance(b, m.X, m.CenterY, out _, out _) < 14f) { m.Singed = Tick; Hurt(m, 3, Harm.Fire); }
                    }
            }
        }

        public bool AnyFire()
        {
            foreach (var b in Blocks) if (!b.Broken && b.Burning) return true;
            return false;
        }
    }
}
