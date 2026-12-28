using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>
    /// A cable or a chain: links that hang one under the other and wear out together, whichever of them is hit.
    /// It parts where the last hit was.
    /// </summary>
    public sealed class Rope
    {
        public readonly List<Block> Links = new List<Block>();
        public bool Cut;
        internal int Eaten = -1;        // the last tick in which acid ate at it
        /// <summary>What is left of its strength, 0..1.</summary>
        public float Left { get { if (Cut) return 0; float k = 1f; foreach (var b in Links) k = Math.Min(k, b.Hp / b.MaxHp); return Math.Max(0, k); } }
    }

    /// <summary>A cable or a chain has been hit: where, how much of its strength that took, and how much is left.</summary>
    public struct TwangEvent { public Rope Rope; public float X, Y, Took, Left; /* only brushed by something that flies on */ public bool Brushed; }

    /// <summary>What hangs: who hits it, how it wears out and how it parts.</summary>
    public sealed partial class World
    {
        readonly List<Block> _cables = new List<Block>(), _chains = new List<Block>();
        readonly List<Rope> _ropes = new List<Rope>();
        /// <summary>Places where a cable is just losing its strands.</summary>
        public readonly List<DigEvent> Frays = new List<DigEvent>();
        public readonly List<TwangEvent> Twangs = new List<TwangEvent>();

        public IReadOnlyList<Block> Cables => _cables;
        public IReadOnlyList<Rope> Ropes => _ropes;

        void Tie(Block b, int rope)
        {
            if (b.Holds > 0) _cables.Add(b);
            if (b.Thin) _chains.Add(b);
            if (rope <= 0) return;
            while (_ropes.Count < rope) _ropes.Add(new Rope());
            b.Rope = _ropes[rope - 1]; b.Rope.Links.Add(b);
        }

        // ---------------- whose shots hit it ----------------

        /// <summary>
        /// Whose shot it is, as far as cables and cranes are concerned: 1 + the number of the team, Sky for what falls
        /// from above, 0 for what passes everything in depth. A team shoots past its own cables: nobody cuts the rope
        /// over his own head by mistake. Those of the others are in the way of every shot, from near and from afar.
        /// </summary>
        public const int Sky = 3;
        public static int By(Mole m) => m.Team + 1;
        static bool Meets(Block b, int by) => by != 0 && b.Of != 0 && b.Of != by;

        /// <summary>A shot does not hit what the shooter stands in front of: a mast or a cable behind the muzzle does not count until the shot has come out of it.</summary>
        int Outside(float x, float y, float r, int by) => by != 0 && BlockAt(x, y, r, by) is { Background: true } ? 0 : by;

        // ---------------- hits ----------------

        /// <summary>What a direct hit does to a cable, compared with what it does to a mole.</summary>
        public const float Bite = 2.7f;
        const float Brush = 12f;
        /// <summary>What a blast does to a cable: the strands shrug a weak one off, however many of them there are.</summary>
        static float Torn(Block link, float dmg) => link.Thin ? dmg : Math.Max(0, dmg - 18f) * 1.15f;
        float _hitX = float.NaN, _hitY;

        /// <summary>Damage at a certain point of a block.</summary>
        void Strike(Block b, float dmg, float x, float y) { _hitX = x; _hitY = y; DamageBlock(b, dmg); _hitX = float.NaN; }

        /// <summary>The other links have lost as much as the one that was hit.</summary>
        void Wear(Block b, float dmg)
        {
            var r = b.Rope;
            foreach (var q in r.Links) if (q != b && !q.Broken) q.Hp = Math.Min(q.Hp, Math.Max(1f, b.Hp));
            if (dmg < b.MaxHp * 0.02f || Twangs.Count >= 64) return;           // (rust, acid and a heavy load do it without a sound)
            bool known = !float.IsNaN(_hitX);
            Twangs.Add(new TwangEvent { Rope = r, X = known ? _hitX : b.X, Y = known ? _hitY : b.Y, Took = Math.Min(1f, dmg / b.MaxHp), Left = Math.Max(0, b.Hp / b.MaxHp), Brushed = _brushed });
        }

        /// <summary>It has parted: the ends dangle and are in nobody's way any more.</summary>
        void Part(Block at)
        {
            var r = at.Rope; r.Cut = true;
            foreach (var q in r.Links) { q.Of = 0; q.Acid = 0; if (q != at) q.Hp = Math.Max(q.Hp, q.MaxHp * 0.35f); }
        }

        /// <summary>The point of a link that is nearest to another point.</summary>
        static void OnLink(Block b, float x, float y, out float px, out float py)
        {
            float half = 0; foreach (var v in b.Verts) half = Math.Max(half, v.y);
            float t = -(x - b.X) * b.S + (y - b.Y) * b.C; t = Math.Max(-half, Math.Min(half, t));
            px = b.X - t * b.S; py = b.Y + t * b.C;
        }

        /// <summary>A chain is too thin to stop a shell: it clanks, swings and loses a little of its strength when one brushes past.</summary>
        void BrushChains(Projectile p, float x0, float y0)
        {
            float dx = p.X - x0, dy = p.Y - y0, r = Weapons.Def(p.Type).Size; int n = 1 + (int)(Math.Max(Math.Abs(dx), Math.Abs(dy)) / 3f);
            foreach (var b in _chains)
            {
                if (b.Broken || !Meets(b, p.By) || Math.Abs(b.X - p.X) > b.Radius + 40f) continue;
                for (int i = 1; i <= n; i++)
                {
                    float x = x0 + dx * i / n, y = y0 + dy * i / n;
                    if (DistanceTo(b, x, y) > r) continue;
                    if (!p.Meet((object)b.Rope ?? b)) break;
                    float v = Math.Min(1f, 260f / (Math.Abs(p.VX) + Math.Abs(p.VY) + 1f));
                    _physics?.Impulse(b, p.VX * v, p.VY * v * 0.4f, 0);
                    _brushed = true; Strike(b, Brush, x, y); _brushed = false;
                    break;
                }
            }
        }
        bool _brushed;

        /// <summary>The chain that a bullet or a beam goes through at a point.</summary>
        Block ChainAt(float x, float y, int by)
        {
            foreach (var b in _chains)
                if (!b.Broken && Math.Abs(b.X - x) < b.Radius && Math.Abs(b.Y - y) < b.Radius + 1f && Meets(b, by) && DistanceTo(b, x, y) <= 0) return b;
            return null;
        }

        /// <summary>A cable that is wet with acid at a point: soda foam sticks to it, whosever it is.</summary>
        Block WetCable(float x, float y, float r)
        {
            foreach (var b in _cables) if (!b.Broken && b.Acid > 0.03f && Math.Abs(b.X - x) < b.Radius + r && DistanceTo(b, x, y) < r) return b;
            return null;
        }

        // ---------------- load ----------------

        /// <summary>What a link can still carry: one that has been hit gives way sooner.</summary>
        public static float Holds(Block link) => link.Holds * (0.5f + 0.5f * link.Hp / link.MaxHp);

        /// <summary>A cable with more hanging on it than it can carry gives way strand by strand.</summary>
        void StepCables()
        {
            foreach (var r in _ropes)
            {
                if (r.Cut) continue;
                Block worst = null; float most = 1f;
                foreach (var b in r.Links) if (b.Holds > 0 && !b.Broken && b.Pull / Holds(b) > most) { worst = b; most = b.Pull / Holds(b); }
                if (worst == null) continue;
                DamageBlock(worst, Math.Min(150f, 45f + 160f * (most - 1f)) * Dt);
                if ((Tick + worst.Id * 5) % 14 == 0 && Frays.Count < 64) Frays.Add(new DigEvent { X = worst.X, Y = worst.Y });
            }
        }

        /// <summary>Is a cable about to snap?</summary>
        bool Fraying() { foreach (var b in _cables) if (!b.Broken && !b.Rope.Cut && b.Pull > Holds(b)) return true; return false; }
    }
}
