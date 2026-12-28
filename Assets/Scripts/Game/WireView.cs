using System;
using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Grappling hooks: the hook on its way with the cable whipping behind it, the winch with the taut cable to the hook
    /// in the wall, and what is left of a cable that has parted: ends that swing, fall down and lie there.
    /// </summary>
    public sealed class WireView
    {
        /// <summary>On its way the hook springs open and is far bigger than what was in the barrel.</summary>
        const float Big = 1.6f;
        // How far behind its point a hook that has bitten has its middle and its eye, and the same for one that flies.
        const float Middle = 23f, Eye = Middle + Tail * Big, Behind = 40f, Tail = 25f;
        const float Piece = 16f, Spare = 8f / 272f; const int Each = 4; // the cable is drawn in pieces, four to a picture; see seamless() in Tools/art/hook.py

        readonly World _w;
        readonly Vfx _vfx;
        readonly SpriteMesh _struts, _mesh;
        readonly Spr _white = Comic.Get("white"), _winch = Comic.Get("shot_winch"), _peg = Comic.Get("shot_peg"), _hook = Comic.Get("shot_grapnel"), _bitten = Comic.Get("shot_bitten"), _cracks = Comic.Get("shot_cracks");
        readonly Spr[] _cable = Comic.Set("wire", 3);
        readonly List<Vector2> _p = new List<Vector2>();
        static readonly Color32 Iron = Comic.Hex("77726b");

        /// <summary>Where the weapon of a mole ends right now.</summary>
        public Func<int, Vector2?> MuzzleOf;
        /// <summary>How pale the cables of a team are, see BlocksView.Past.</summary>
        public Func<int, float> Pale;
        /// <summary>The hook that is being aimed would end up here.</summary>
        public (Vector2 At, float Angle)? Ghost;

        /// <summary>A hook on its way back with nothing.</summary>
        sealed class Reel { public Vector2 From; public float Angle, T, Time; public int Mole; }
        readonly List<Reel> _reels = new List<Reel>();

        /// <summary>A piece of a cable that has come loose, from the side of the winch to the side of the hook.</summary>
        sealed class Loose
        {
            public HookLine L; public Vector2[] P, Q; public bool Winch, Hook;      // what is still tied to its ends
            public float T, Free, Still, WinchTurn, HookTurn; public int Look;
            public bool Fixed0 => Winch && L.Near;
            public bool Fixed1 => Hook && L.Far;
        }
        readonly List<Loose> _loose = new List<Loose>();
        float _acc;

        public WireView(World w, Vfx vfx, Transform parent)
        {
            _w = w; _vfx = vfx;
            _struts = new SpriteMesh("Winches", parent, Comic.Mat("fx"), Order.Moles - 2);
            _mesh = new SpriteMesh("Hooks", parent, Comic.Mat("world"), Order.Moles - 1);
        }

        public void Destroy() { _struts.Destroy(); _mesh.Destroy(); }

        static Vector2 Way(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        // ---------------- what has happened ----------------

        public void On(HookEvent e)
        {
            switch (e.Beat)
            {
                case HookBeat.Miss: case HookBeat.Short:
                {
                    var from = new Vector2(e.X, e.Y) - Way(e.Angle) * Behind; float far = MuzzleOf?.Invoke(e.MoleId) is Vector2 m ? (from - m).magnitude : 300;
                    _reels.Add(new Reel { From = from, Angle = e.Angle, Mole = e.MoleId, Time = Mathf.Clamp(far / 2600f, .16f, .5f) });
                    break;
                }
                case HookBeat.Cut: Part(e.Line, e.Line.CutAt); break;
                case HookBeat.Slip:
                    // The end that has let go of an unbroken cable takes all of it along.
                    if (!_loose.Exists(q => q.L == e.Line)) Part(e.Line, -1);
                    break;
            }
        }

        void Part(HookLine l, float at)
        {
            Course(l, 0, out _, out _);
            int look = at < 0 ? Look(l) : Mathf.Max(1, Look(l));
            if (at < 0) { Add(l, _p, 0, _p.Count, true, true, look, -1); return; }
            int k = Mathf.Clamp(Mathf.RoundToInt(at * (_p.Count - 1)), 2, Mathf.Max(2, _p.Count - 3)), n = _p.Count;
            Add(l, _p, 0, k + 1, true, false, look, k); Add(l, _p, k, n, false, true, look, 0);
        }

        /// <param name="torn">Which of the points has just been torn off, -1 = none.</param>
        void Add(HookLine l, List<Vector2> p, int from, int to, bool winch, bool hook, int look, int torn)
        {
            int n = to - from; if (n < 2) return;
            var a = new Loose { L = l, P = new Vector2[n], Q = new Vector2[n], Winch = winch, Hook = hook, Look = look, HookTurn = l.Angle * Mathf.Rad2Deg };
            var away = torn < 0 ? Vector2.zero : (p[torn == 0 ? to - 1 : from] - p[torn == 0 ? from : to - 1]).normalized;
            for (int i = 0; i < n; i++)
            {
                a.P[i] = p[from + i]; float near = torn < 0 ? 0 : torn == 0 ? 1 - i / (n - 1f) : i / (n - 1f);
                // The torn end whips back.
                var v = away * (300 * near * near) + new Vector2(-away.y, away.x) * (UnityEngine.Random.Range(-1f, 1f) * 190 * near * near * near) + Vector2.up * (110 * near * near);
                a.Q[i] = a.P[i] - v * World.Dt;
            }
            _loose.Add(a);
            if (_loose.Count > 14) _loose.RemoveAt(0);
        }

        // ---------------- a taut cable ----------------

        /// <summary>The points of a cable from the wheel of the winch to the eye of the hook.</summary>
        void Course(HookLine l, float t, out Vector2 eye, out float hook)
        {
            _p.Clear();
            // The hook leans a little the way the cable pulls.
            l.At(Mathf.Max(0, l.Dist - Eye - 6), out float ax, out float ay);
            float a = l.Angle * Mathf.Rad2Deg, lean = Mathf.Clamp(Mathf.DeltaAngle(a, Mathf.Atan2(l.HY - ay, l.HX - ax) * Mathf.Rad2Deg), -14, 14);
            hook = a + lean; eye = new Vector2(l.HX, l.HY) - Way(hook * Mathf.Deg2Rad) * Eye;
            float len = Mathf.Max(20, l.Dist - Eye); int n = Mathf.Max(2, Mathf.RoundToInt(len / Piece));
            var side = new Vector2(-(l.HY - l.TY), l.HX - l.TX) / Mathf.Max(1, l.Dist);
            float slack = l.Age < .6f ? Mathf.Exp(-11 * l.Age) * 11 : 0, twang = l.Age < 1.2f ? Mathf.Exp(-5 * l.Age) * Mathf.Min(13, len * .03f) * Mathf.Cos(l.Age * 44) : 0;
            l.At(len, out float ex, out float ey); var miss = eye - new Vector2(ex, ey);
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n, w = u * len, mid = Mathf.Sin(u * Mathf.PI);
                l.At(w, out float x, out float y);
                var q = new Vector2(x, y - 3.2f * Mathf.Clamp01(Mathf.Min(w, len - w) / 26f)) + miss * (u * u * u);        // (the boots stand on it, not in it)
                if (slack > .05f || Mathf.Abs(twang) > .05f) q += side * (Mathf.Sin(w / 21f - t * 38) * slack * Mathf.Min(1, mid * 2) + twang * mid);
                _p.Add(q);
            }
        }

        /// <summary>Which picture shows how much of the cable is left.</summary>
        static int Look(HookLine l)
        {
            float left = 1; foreach (var b in l.Rope.Links) if (b.Hp > 0) left = Mathf.Min(left, b.Hp / b.MaxHp);
            return left < .45f ? 2 : left < .88f ? 1 : 0;
        }

        static float Spring(float t, float time) { if (t >= time) return 1; float u = t / time - 1; return 1 + 2.7f * u * u * u + 1.7f * u * u; }

        void Winch(HookLine l, float k, float turn, Vector2 at, Color32 c)
        {
            float up = Mathf.Atan2(Mathf.Sin(l.Angle), Mathf.Abs(Mathf.Cos(l.Angle))) * Mathf.Rad2Deg;
            _mesh.Add(_winch, at.x, at.y, Mathf.Clamp(up, -32, 40) * l.Dir + turn, l.Dir * k, k, c);
        }

        void Legs(HookLine l, float k)
        {
            var top = Vector2.Lerp(new Vector2(l.FX, l.FY), new Vector2(l.TX, l.TY), k);
            for (int pass = 0; pass < 2; pass++)
                for (int s = -1; s <= 1; s += 2)
                {
                    var foot = new Vector2(l.FX + 10.5f * s, l.FY); float w = pass == 0 ? 7.2f : 3.6f; Color32 c = pass == 0 ? Comic.Ink : Iron;
                    _struts.Line(_white, foot + new Vector2(-4.5f - (pass == 0 ? 1.6f : 0), 1), foot + new Vector2(4.5f + (pass == 0 ? 1.6f : 0), 1), w * .8f, c);
                    _struts.Line(_white, foot, top - new Vector2(3 * l.Dir, 2), w, c);
                }
        }

        void Taut(HookLine l, float t)
        {
            var link = l.Rope.Links[0]; int look = Look(l);
            Color c = Color.white; float over = link.Pull / Mathf.Max(1, World.Holds(link));
            if (over > 1) c = Color.Lerp(c, new Color(1f, .42f, .3f), .55f + .45f * Mathf.Sin(t * 19));
            c.a = 1 - .55f * (Pale?.Invoke(1 + l.Team) ?? 0);
            float k = Spring(l.Age, .24f);
            Legs(l, k);
            // from the peg up to the wheel, the end of the cable that nobody shoots at
            _p.Clear();
            var peg = new Vector2(l.SX + 3 * l.Dir, l.SY + 6); var top = new Vector2(l.TX, l.TY);
            for (int i = 0; i <= 3; i++) _p.Add(Vector2.Lerp(peg, top, i / 3f * k));
            _mesh.Cord(_cable[0], _p, Each, Spare, c);
            _mesh.Add(_peg, l.SX, l.SY, 14 * l.Dir, l.Dir * k, k, SpriteMesh.White);
            Course(l, t, out _, out float hook);
            _mesh.Cord(_cable[look], _p, Each, Spare, c);
            Bitten(l, hook, c);
            Winch(l, k, 0, top, SpriteMesh.White);
        }

        void Bitten(HookLine l, float deg, Color32 c)
        {
            var d = Way(deg * Mathf.Deg2Rad); float jolt = l.Age < .12f ? 1 - l.Age / .12f : 0, up = d.x < 0 ? -1 : 1;
            var tip = new Vector2(l.HX, l.HY); var at = tip - d * (Middle + 12 * jolt);
            // (nothing cracks where there is no wall: it holds on to a post, or to the edge of something)
            if (Wall(tip + d * 20) && Wall(tip + d * 11 + new Vector2(-d.y, d.x) * 18) && Wall(tip + d * 11 - new Vector2(-d.y, d.x) * 18)) _mesh.Add(_cracks, tip.x - d.x * Middle, tip.y - d.y * Middle, deg, Big, up * Big, c);
            _mesh.Add(_bitten, at.x, at.y, deg, Big * (1 + .10f * jolt), up * Big * (1 - .12f * jolt), c);
        }

        bool Wall(Vector2 p) => _w.SolidAt(p.x, p.y);

        // ---------------- on its way ----------------

        void Flying(Projectile p, float t)
        {
            var d = Way(p.Angle); var muzzle = MuzzleOf?.Invoke(p.OwnerId) ?? new Vector2(p.SX, p.SY);
            // It lies in the barrel first, with its spike in front.
            var at = Vector2.Lerp(muzzle + d * 18, new Vector2(p.X, p.Y) - d * Behind, Mathf.Clamp01(p.Way / 110f));
            Trailing(muzzle, at, p.Angle * Mathf.Rad2Deg, t, 1, Mathf.LerpUnclamped(1, Big, Spring(Mathf.Max(0, p.Way - 24), 150)));
        }

        /// <param name="size">Of the hook.</param>
        void Trailing(Vector2 from, Vector2 at, float deg, float t, float wild, float size)
        {
            var d = Way(deg * Mathf.Deg2Rad); var eye = at - d * Tail * size; float len = (eye - from).magnitude;
            if (Vector2.Dot(eye - from, d) > 6)
            {
                _p.Clear(); int n = Mathf.Max(2, Mathf.RoundToInt(len / Piece)); var side = new Vector2(-(eye - from).y, (eye - from).x) / Mathf.Max(1, len);
                float amp = 9 * Mathf.Min(1, len / 240f) * wild;
                for (int i = 0; i <= n; i++)
                {
                    float u = i / (float)n, mid = Mathf.Sin(u * Mathf.PI);
                    _p.Add(Vector2.Lerp(from, eye, u) + side * (Mathf.Sin(u * len / 21f - t * 38) * amp * Mathf.Min(1, mid * 1.6f)) + Vector2.down * (mid * len * .03f));
                }
                _mesh.Cord(_cable[0], _p, Each, Spare, SpriteMesh.White);
            }
            _mesh.Add(_hook, at.x, at.y, deg, size, d.x < 0 ? -size : size, SpriteMesh.White);
        }

        // ---------------- loose ends ----------------

        void Swing(Loose a)
        {
            int n = a.P.Length; float g = _w.G * World.Dt * World.Dt, most = 0;
            bool f0 = a.Fixed0, f1 = a.Fixed1;
            if (f0) a.P[0] = a.Q[0] = new Vector2(a.L.TX, a.L.TY);
            if (f1) a.P[n - 1] = a.Q[n - 1] = new Vector2(a.L.HX, a.L.HY) - Way(a.L.Angle) * Eye;
            for (int i = f0 ? 1 : 0; i < (f1 ? n - 1 : n); i++)
            {
                var p = a.P[i]; var was = a.Q[i]; var v = Vector2.ClampMagnitude((p - was) * .991f, 22);
                var q = p + v; q.y -= g;
                if (_w.SolidAt(q.x, q.y) && !(f1 && i > n - 4))
                {   // it lies on something, or leans against it
                    if (!_w.SolidAt(q.x, p.y)) { q.y = p.y; q.x = p.x + v.x * .55f; }
                    else if (!_w.SolidAt(p.x, q.y)) q.x = p.x;
                    else q = p;
                }
                a.Q[i] = p; a.P[i] = q; most = Mathf.Max(most, (q - p).sqrMagnitude);
            }
            // Heavy iron drags the cable along, not the other way round.
            for (int round = 0; round < 12; round++)
            {
                bool back = (round & 1) == 1;
                for (int k = 0; k < n - 1; k++)
                {
                    int i = back ? n - 2 - k : k; var d = a.P[i + 1] - a.P[i]; float l = d.magnitude;
                    if (l <= Piece || l < 1e-3f) continue;
                    float w0 = i == 0 ? f0 ? 0 : a.Winch ? .12f : 1 : 1, w1 = i + 1 == n - 1 ? f1 ? 0 : a.Hook ? .12f : 1 : 1;
                    if (w0 + w1 <= 0) continue;
                    d *= (l - Piece) / l / (w0 + w1); a.P[i] += d * w0; a.P[i + 1] -= d * w1;
                }
            }
            a.Still = most < .02f ? a.Still + World.Dt : 0;
            if (a.Winch && !f0) a.WinchTurn += Mathf.Clamp((a.P[0].x - a.Q[0].x) * -4, -9, 9);
            if (a.Hook && !f1)
            {   // hangs from the cable by its eye, or falls after it
                var d = a.P[n - 1] - a.P[Mathf.Max(0, n - 3)]; if (d.sqrMagnitude > 1) a.HookTurn = Mathf.LerpAngle(a.HookTurn, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, .14f);
            }
        }

        void Dangling(Loose a, Color32 c)
        {
            int n = a.P.Length; float k = a.Free > 2.2f ? Mathf.Clamp01(1 - (a.Free - 2.2f) / .3f) : 1;
            _p.Clear(); for (int i = 0; i < n; i++) _p.Add(a.P[i]);
            c.a = (byte)(255 * k);
            _mesh.Cord(_cable[a.Look], _p, Each, Spare, c);
            if (!(a.Winch && a.Hook)) { var end = a.P[a.Winch ? n - 1 : 0]; _mesh.Add(_cable[2], end.x, end.y, 90 * n, .8f * k, .22f * k, c); }       // torn strands
            var l = a.L;
            if (a.Winch)
            {
                if (a.Fixed0)
                {
                    Legs(l, 1); _p.Clear(); for (int i = 0; i <= 3; i++) _p.Add(Vector2.Lerp(new Vector2(l.SX + 3 * l.Dir, l.SY + 6), new Vector2(l.TX, l.TY), i / 3f));
                    _mesh.Cord(_cable[0], _p, Each, Spare, SpriteMesh.White); _mesh.Add(_peg, l.SX, l.SY, 14 * l.Dir, l.Dir, 1, SpriteMesh.White);
                }
                Winch(l, k, a.WinchTurn, a.P[0], c);
            }
            if (!a.Hook) return;
            if (a.Fixed1) { Bitten(l, l.Angle * Mathf.Rad2Deg, SpriteMesh.White); return; }
            k *= Big; var d = Way(a.HookTurn * Mathf.Deg2Rad); var at = a.P[n - 1] + d * Tail * k;
            _mesh.Add(_hook, at.x, at.y, a.HookTurn, k, (d.x < 0 ? -1 : 1) * k, c);
        }

        // ---------------- the frame ----------------

        public void Update(float dt)
        {
            float t = Time.time;
            _mesh.Clear(); _struts.Clear();
            _acc = Mathf.Min(_acc + dt, 4 * World.Dt);
            for (; _acc >= World.Dt * .999f; _acc -= World.Dt)
                foreach (var a in _loose) if (a.Still < .6f || a.Free == 0 && !(a.Fixed0 || a.Fixed1)) Swing(a);
            for (int i = _loose.Count - 1; i >= 0; i--)
            {
                var a = _loose[i]; int n = a.P.Length; a.T += dt;
                if (!a.Fixed0 && !a.Fixed1) { if (a.Free == 0) a.Still = 0; a.Free += dt; }
                // What it hangs from has moved.
                if (a.Fixed0 && (a.P[0] - new Vector2(a.L.TX, a.L.TY)).sqrMagnitude > .1f || a.Fixed1 && (a.P[n - 1] + Way(a.L.Angle) * Eye - new Vector2(a.L.HX, a.L.HY)).sqrMagnitude > .1f) a.Still = 0;
                if (a.Free > 2.5f || a.P[0].y < _w.WaterLevel - 60 && a.P[n - 1].y < _w.WaterLevel - 60)
                {
                    if (a.Free > 2.5f && (a.Winch || a.Hook)) { var q = a.P[a.Hook ? n - 1 : 0]; _vfx.Puff(q.x, q.y, 20, Comic.Hex("b59a78")); }
                    _loose.RemoveAt(i); continue;
                }
                Dangling(a, SpriteMesh.White);
            }
            foreach (var l in _w.Lines) if (!l.Cut) Taut(l, t);
            foreach (var p in _w.Projectiles) if (p.Type == WeaponType.Grapnel) Flying(p, t);
            for (int i = _reels.Count - 1; i >= 0; i--)
            {
                var r = _reels[i]; r.T += dt; float u = Mathf.Clamp01(r.T / r.Time);
                var home = (MuzzleOf?.Invoke(r.Mole) ?? r.From) + Way(r.Angle) * 18;
                if (u >= 1) { _reels.RemoveAt(i); continue; }
                Trailing(home - Way(r.Angle) * 18, Vector2.Lerp(r.From, home, u * u * (3 - 2 * u)), r.Angle * Mathf.Rad2Deg, t, 1.3f * (1 - u), Mathf.Lerp(Big, 1, u * u));
            }
            if (Ghost is var g && g != null)
            {
                var (at, angle) = g.Value; float k = Big * (1 + .04f * Mathf.Sin(t * 8)); var o = at - Way(angle) * Middle;
                _mesh.Add(_bitten, o.x, o.y, angle * Mathf.Rad2Deg, k, Mathf.Cos(angle) < 0 ? -k : k, new Color32(255, 255, 255, 165));
            }
            _struts.Flush(); _mesh.Flush();
        }

        /// <summary>Is a hook being wound back?</summary>
        public bool Reeling => _reels.Count > 0;
    }
}
