using System;

namespace Krotoboom.Core
{
    public static partial class Maps
    {
        // ---------------- 13. up among the cranes ----------------

        /// <summary>
        /// Two skyscrapers stick out of the clouds. On each roof stands a crane, and from its arm hangs a scaffold on
        /// four cables with a whole team on it. Cables, scaffolds and cranes can all be shot to pieces, but it takes
        /// more than one hit: a scaffold hangs on by what is left of it, and two cables lost on one side tip it over.
        /// A team shoots past its own cables and its own crane; those of the others are in the way of every shot.
        /// </summary>
        public static GameMap Scaffolds(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2900, 1950, 170);
            k.Map.Sky = true; k.Map.Horizon = "front_sky"; k.Map.Ground = Roof;
            Skyscraper(k, false, l.Reds); Skyscraper(k, true, l.Blues);
            return k.Map.Widen();
        }

        /// <summary>Heights in this place: the roofs, the lowest deck of the scaffolds, the arms of the cranes.</summary>
        const int Roof = 470;
        const float Deck = 742, Arm = 1296;

        static void Skyscraper(MapKit k, bool right, int moles)
        {
            float X(float x) => right ? k.W - x : x;
            void Fill(float x0, float y0, float x1, float y1, byte mat) => k.Fill(Math.Min(X(x0), X(x1)), y0, Math.Max(X(x0), X(x1)), y1, mat);
            int Put(byte mat, BlockLayer layer, float x0, float y0, float x1, float y1, float density = 0, float hp = 0, string pic = null)
            {
                var s = BlockSpec.Box(mat, Math.Min(X(x0), X(x1)), y0, Math.Max(X(x0), X(x1)), y1);
                s.Layer = layer; s.Density = density; s.Hp = hp; s.Pic = pic;
                return k.Add(s);
            }
            int Tie(byte mat, float x0, float y0, float x1, float y1, float w, float density, float hp) { int i = k.Strut(mat, X(x0), y0, X(x1), y1, w); k.Spec(i).Density = density; k.Spec(i).Hp = hp; return i; }

            // The house itself: windows below, a slab of stone for a roof, a low wall round it.
            Fill(60, 0, 820, Roof - 22, Mat.Dirt);
            Fill(60, Roof - 22, 820, Roof, Mat.Stone);
            Fill(48, Roof - 40, 832, Roof - 22, Mat.Stone);
            Fill(60, Roof, 76, Roof + 15, Mat.Stone); Fill(804, Roof, 820, Roof + 15, Mat.Stone);

            // The crane: a foot of concrete that stands in the roof like a tooth, and all the rest bolted on to it.
            const BlockLayer deep = BlockLayer.Frame;
            int foot = Put(Rc, BlockLayer.Front, 266, Roof, 394, Roof + 36); k.Spec(foot).Rooted = true;
            float piece = (Arm - Roof - 36) / 5f; int last = foot;
            for (int i = 0; i < 5; i++) last = k.Bolt(Put(Steel, deep, 302, Roof + 36 + i * piece, 358, Roof + 36 + (i + 1) * piece, .35f, 700, "mast"), last);
            int top = k.Bolt(Put(Steel, deep, 294, Arm, 366, Arm + 42, .8f, 800, "slew"), last);
            int apex = k.Bolt(Tie(Steel, 306, Arm + 40, 330, Arm + 158, 8, .8f, 200), top), leg = k.Bolt(Tie(Steel, 354, Arm + 40, 330, Arm + 158, 8, .8f, 200), top, apex);
            var arm = new int[5]; last = top;
            for (int i = 0; i < 5; i++) { arm[i] = k.Bolt(Put(Steel, deep, 366 + i * 166, Arm, 366 + (i + 1) * 166, Arm + 36, .3f, 650, "arm"), last); last = arm[i]; }
            int back = k.Bolt(Put(Steel, deep, 128, Arm, 294, Arm + 36, .3f, 650, "arm"), top);
            k.Bolt(Put(Rc, deep, 134, Arm - 64, 206, Arm + 4, 0, 500), back);
            k.Bolt(Put(Steel, deep, 368, Arm - 62, 426, Arm - 2, .5f, 250, "crane_cab"), arm[0], top);
            k.Bolt(Tie(Steel, 330, Arm + 154, 940, Arm + 32, 5, .8f, 160), apex, leg, arm[3], arm[2]);
            k.Bolt(Tie(Steel, 330, Arm + 154, 160, Arm + 32, 5, .8f, 160), apex, leg, back);

            int side = right ? 2 : 1;
            for (int i = foot + 1; i < k.M.BlockSpecs.Count; i++) k.Spec(i).Of = side;

            // A shed, crates and powder on the roof, right where things come down.
            k.Hut(Math.Min(X(452), X(576)), Math.Max(X(452), X(576)), Roof, Brick, Concrete, !right, 104, 0, 0);
            Crates(k, X(140), Roof, 2, 2);
            k.Kegs(X(716), Roof, 3, 2);

            Hanging(k, X, Put, Tie, arm, right);

            // A pallet of powder on a chain beside the scaffold.
            float px = X(1118), low = Deck + 176;
            int link = k.Chain(px, Arm, Arm - low, 5, side);
            // (the first link of a chain is pinned to the ground: here it is pinned to the arm)
            for (int i = 0; i < k.M.Links.Count; i++) { var q = k.M.Links[i]; if (q.B == -1 && q.A == link - 4) { q.B = arm[4]; k.M.Links[i] = q; } }
            int pallet = k.Loose(k.Beam(Wood, px - 37, low - 64, px + 37, low - 54));
            int sling = k.Loose(k.Bolt(k.Strut(Steel, px - 33, low - 56, px, low, 4), pallet), 0, 60);
            k.Loose(k.Bolt(k.Strut(Steel, px + 33, low - 56, px, low, 4), pallet), 0, 60); k.Spec(sling + 1).Also = new[] { sling };
            for (int i = 0; i < 2; i++) { var s = k.Spec(sling + i); s.Of = side; s.Thin = true; s.Pic = "chain"; }
            k.Pin(sling, link, px, low);
            for (int i = -1; i <= 1; i += 2) k.Loose(k.Bolt(k.Keg(px + i * 14.5f, low - 54), pallet));

            float back0 = 640;
            Team(k, right ? 1 : 0, moles, (X(back0 + 326), Deck + 300), (X(back0 + 344), Deck + 150), (X(back0 + 84), Deck));
        }

        delegate int Placer(byte mat, BlockLayer layer, float x0, float y0, float x1, float y1, float density = 0, float hp = 0, string pic = null);

        /// <summary>
        /// A scaffold of two storeys, 420 px long, on four cables. Everything is bolted together at several places,
        /// so that it comes apart piece by piece.
        /// </summary>
        static void Hanging(MapKit k, Func<float, float> X, Placer put, Func<byte, float, float, float, float, float, float, float, int> tie, int[] arm, bool right)
        {
            const float x0 = 640, y0 = Deck, y1 = Deck + 150, y2 = Deck + 300, head = y2 + 54;
            const BlockLayer deep = BlockLayer.Frame, beam = BlockLayer.Beam;
            int Own(int i) { var s = k.Spec(i); s.Loose = true; s.Sway = 2.8f; s.Treated = s.Mat is Wood or Mat.Stairs; return i; }
            int Plank(float a, float b, float y) => Own(put(Wood, beam, x0 + a, y - MapKit.Slab, x0 + b, y, .5f, 200));
            int Tube(float a, float ya, float b, float yb, float hp) => Own(put(Steel, deep, x0 + a, ya, x0 + b, yb, .5f, hp));
            int Stairs(float a, float b, float floor)
            {
                float up = floor + MapKit.Storey;
                return Own(k.Poly(Mat.Stairs, (X(x0 + a), floor + 14f), (X(x0 + b), up - 40f), (X(x0 + b), up), (X(x0 + a), floor + 26f)));
            }
            var at = new[] { 10f, 136f, 284f, 410f };
            int[] Posts(float ya, float yb, float hp) { var p = new int[4]; for (int i = 0; i < 4; i++) p[i] = Tube(at[i] - 5, ya, at[i] + 5, yb, hp); return p; }

            int s0 = Plank(0, 146, y2), s1 = Plank(236, 420, y2), m0 = Plank(0, 184, y1), m1 = Plank(274, 420, y1), b0 = Plank(0, 210, y0), b1 = Plank(210, 420, y0);
            var top = Posts(y2, head, 200); var upper = Posts(y1, y2 - MapKit.Slab, 160); var lower = Posts(y0, y1 - MapKit.Slab, 160);
            int r2 = Tube(3, y2 + 36, 417, y2 + 42, 140), r1 = Tube(3, y1 + 36, 417, y1 + 42, 120), r0 = Tube(3, y0 + 36, 417, y0 + 42, 120);
            int stairs1 = Stairs(36, 236, y1), stairs0 = Stairs(384, 184, y0);

            // What hangs on what: everything has a second support where there would be one.
            k.Bolt(top[2], s1); k.Bolt(top[3], s1); k.Bolt(r2, top[2], top[3], top[1], top[0]);
            k.Bolt(top[1], r2); k.Bolt(top[0], r2); k.Bolt(s0, top[1], top[0]);
            k.Bolt(upper[0], s0); k.Bolt(upper[1], s0); k.Bolt(upper[2], s1); k.Bolt(upper[3], s1);
            k.Bolt(r1, upper[2], upper[3], upper[1], upper[0]);
            k.Bolt(m0, upper[1], upper[0]); k.Bolt(m1, upper[2], upper[3]);
            k.Bolt(lower[0], m0); k.Bolt(lower[1], m0); k.Bolt(lower[2], m1); k.Bolt(lower[3], m1);
            k.Bolt(r0, lower[2], lower[3], lower[1], lower[0]);
            k.Bolt(b0, lower[1], lower[0]); k.Bolt(b1, lower[2], lower[3], b0);
            k.Bolt(stairs1, s1, m0); k.Bolt(stairs0, m0, b1);
            k.Bolt(Own(tie(Steel, x0 + 12, y0 + 4, x0 + 134, y1 - 26, 5, .5f, 110)), b0, m0);
            k.Bolt(Own(tie(Steel, x0 + 408, y1 + 4, x0 + 286, y2 - 26, 5, .5f, 110)), m1, s1);
            // Low boards at the ends, and nets that catch fire sooner than they catch a mole.
            foreach (var (y, a, b) in new[] { (y2, s0, s1), (y1, m0, m1), (y0, b0, b1) })
            {
                k.Bolt(Own(put(Wood, BlockLayer.Front, x0, y, x0 + 7, y + 10, .5f, 50)), a);
                k.Bolt(Own(put(Wood, BlockLayer.Front, x0 + 413, y, x0 + 420, y + 10, .5f, 50)), b);
            }
            k.Bolt(Own(put(Straw, deep, x0 + 16, y0 + 2, x0 + 130, y1 - 24, .05f, 40, "net")), lower[0], lower[1]);
            k.Bolt(Own(put(Straw, deep, x0 + 290, y1 + 2, x0 + 404, y2 - 24, .05f, 40, "net")), upper[3], upper[2]);

            for (int i = 0; i < 4; i++)
            {
                const int n = 3; int rope = k.NewRope(); float x = X(x0 + at[i]), step = (Arm - head) / n; int last = arm[(int)((x0 + at[i] - 366) / 166)];
                for (int q = 0; q < n; q++)
                {
                    float y = Arm - q * step;
                    int link = k.Loose(k.Pole(Steel, x - 4, y - step + 1, x + 4, y - 1), 2.2f, 240); var s = k.Spec(link); s.Pic = "cable"; s.Sway = 1.6f; s.Holds = 24; s.Of = right ? 2 : 1; s.Rope = rope;
                    k.Pin(link, last, x, y); last = link;
                }
                k.Pin(top[i], last, x, head);
            }
        }
    }
}
