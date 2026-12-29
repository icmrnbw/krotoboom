using System;
using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// One mole on the screen: the rig works out the pose, this turns it into one mesh of cut-out parts.
    /// Used in the match and on the menu screens.
    /// </summary>
    public sealed class MoleView
    {
        static Dictionary<string, MoleBody> _bodies;
        static Dictionary<string, Gear> _gear;

        /// <summary>World pixels per mole unit for a mole of ordinary size.</summary>
        public const float Scale = .6375f;

        public readonly MoleRig Rig;
        public readonly string Who;
        readonly SpriteMesh _mesh;
        readonly Spr[] _spr = new Spr[(int)Slot.Count];
        readonly string[] _name = new string[(int)Slot.Count];
        readonly Spr _grave;
        Spr _hat; string _worn; (float x, float y, float k) _fit;
        /// <summary>Bigger than life on the page of the gang.</summary>
        public float Zoom = 1;
        M2 _m;
        float _flip, _foot0, _foot1, _y = float.NaN, _hurt = 9;
        /// <summary>Seconds since death, or less than zero while alive.</summary>
        public float Dead = -1;
        /// <summary>How black with oil it is, 0..1.</summary>
        public float Oil;
        /// <summary>Only a picture of somebody who may stand here soon: everything in this colour, nothing happens.</summary>
        public Color? Ghost;
        float _hatX, _hatY, _hatA;

        public float Unit => Scale * Rig.B.Size * Zoom;
        public SpriteMesh Mesh => _mesh;

        /// <summary>Which of the six characters bears this name.</summary>
        public static string WhoIs(string name, int team, int index) => name switch
        {
            "Нюх" => "nyuh", "Копуша" => "kopusha", "Бур" => "bur", "Лопух" => "lopuh", "Ямка" => "yamka", "Хвост" => "hvost",
            _ => MoleRig.Names[team * 3 + index % 3],
        };

        static void Load()
        {
            if (_bodies != null) return;
            string t = Resources.Load<TextAsset>("Comic/cast").text;
            _bodies = MoleBody.Load(t); _gear = Gear.Parse(t);
        }
        public static MoleBody Body(string who) { Load(); return _bodies[who]; }

        /// <summary>Puts on a hat from the shop; null = its own.</summary>
        public void Wear(string hat)
        {
            _worn = hat; _fit = Hats.Fit(Who); _name[(int)Slot.Hat] = null;
            _hat = Comic.Get(hat != null ? "hat_" + hat : Who + "_hat");
        }

        public MoleView(string who, Transform parent, int order, int seed, int facing)
        {
            Load();
            Who = who;
            Rig = new MoleRig(_bodies[who], _gear, seed);
            _mesh = new SpriteMesh(who, parent, Comic.Mat("cast"), order);
            _grave = Comic.Get(Rig.IsIron ? "scrap" : "grave"); Wear(Gang.HatOf(who));
            _flip = facing;
        }

        /// <summary>From the mole's own figure to the world.</summary>
        public Vector2 At(float u, float v) => _m.Mul(u, v);
        public Vector2 Muzzle => _m.Mul(Rig.MuzzleAt.X, Rig.MuzzleAt.Y);
        /// <summary>Middle of the body.</summary>
        public Vector2 Middle => _m.Mul(0, 40);

        public void Hurt(float amount, float fromFront) { _hurt = 0; Rig.Hurt(amount, fromFront); }

        /// <summary>One frame of a living mole. The input's position is where its feet are.</summary>
        public void Update(float dt, ref MoleInput i, Func<float, float, bool> solid)
        {
            float k = Unit;
            i.Unit = k;
            // Steps of the stairs and bumps of the ground are walked over smoothly.
            if (float.IsNaN(_y) || !i.Grounded || Mathf.Abs(_y - i.Y) > 14) _y = i.Y;
            else _y = Mathf.Lerp(_y, i.Y, 1 - Mathf.Exp(-dt * 22));
            if (i.Wire)
            {   // both boots on the cable, one in front of the other
                float e = 1 - Mathf.Exp(-dt * 16), slope = i.Dangling ? 0 : Mathf.Clamp(i.Rise, -1.2f, 1.2f);
                _foot0 = Mathf.Lerp(_foot0, slope * Rig.B.FootN * k, e); _foot1 = Mathf.Lerp(_foot1, slope * Rig.B.FootF * k, e);
            }
            else if (solid != null && i.Grounded && !i.Digging)
            {
                float e = 1 - Mathf.Exp(-dt * 16);
                _foot0 = Mathf.Lerp(_foot0, Ground(solid, i.X + i.Facing * Rig.B.FootN * k, i.Y), e);
                _foot1 = Mathf.Lerp(_foot1, Ground(solid, i.X + i.Facing * Rig.B.FootF * k, i.Y), e);
            }
            else _foot0 = _foot1 = 0;
            i.GroundN = _foot0 / k; i.GroundF = _foot1 / k;
            float was = Rig.BootT;
            Rig.Update(dt, i);
            if (Ghost != null) Rig.Events.Clear();
            Draw(dt, i.X, _y, i.Facing);
            if (Rig.IsIron && Ghost == null && was < MoleRig.LampAt) Knit(was, Rig.BootT);
        }

        // ---------------- putting a cyborg together ----------------

        /// <summary>When every part of him gets to its place, in seconds. They come flying from all sides, the tub first and the pan last.</summary>
        static readonly float[] Arrives = BuildArrivals();
        const float Flight = .36f, From = 330;
        static float[] BuildArrivals()
        {
            var a = new float[(int)Slot.Count];
            void Set(float t, params Slot[] s) { foreach (var k in s) a[(int)k] = t; }
            Set(.36f, Slot.BootN); Set(.54f, Slot.LegF, Slot.LegN); Set(.68f, Slot.Torso); Set(.80f, Slot.Pack); Set(.90f, Slot.ArmF); Set(.98f, Slot.ArmN); Set(1.05f, Slot.HandF, Slot.HandFBack); Set(1.11f, Slot.HandN);
            Set(1.16f, Slot.Collar); Set(1.26f, Slot.Head, Slot.Eye2, Slot.Pupil2); Set(1.34f, Slot.Jaw); Set(1.40f, Slot.Eye, Slot.Pupil); Set(1.46f, Slot.Brow); Set(1.53f, Slot.Hang); Set(1.64f, Slot.Hat);
            return a;
        }

        /// <summary>Where a part is on its way: pulled in like iron to a magnet. False while it has not come into the picture.</summary>
        bool Coming(int slot, out M2 way, out float spin)
        {
            way = M2.At(0, 0, 0, 1, 1); spin = 0;
            float t = Rig.BootT, at = Arrives[slot];
            if (Ghost != null || !Rig.IsIron || t >= at) return true;
            float u = (t - at + Flight) / Flight;
            if (u <= 0) return false;
            float dir = (slot == (int)Slot.BootN ? 90 : 25 + slot * 47 % 130) * Mathf.Deg2Rad, far = From * (1 - u * u);
            way = M2.At(Mathf.Cos(dir) * far, Mathf.Sin(dir) * far, 0, 1, 1); spin = (1 - u) * (slot % 2 == 0 ? 260 : -260);
            return true;
        }

        /// <summary>A knock for every part that has just fallen into place.</summary>
        void Knit(float was, float now)
        {
            for (int s = 0; s < Arrives.Length; s++)
            {
                if (Arrives[s] <= was || Arrives[s] > now || (Slot)s is Slot.LegF or Slot.HandFBack or Slot.Eye2 or Slot.Pupil2 or Slot.Pupil) continue;
                ref var p = ref Rig.Parts[s]; var strip = Rig.Strips[s];
                float x = strip.On ? strip.P[strip.N / 2].X : p.X, y = strip.On ? strip.P[strip.N / 2].Y : p.Y;
                if ((Slot)s == Slot.Torso) y += 24; else if ((Slot)s == Slot.Head) { x += 6; y += 22; }
                Rig.Events.Add(new RigEvent { Cue = RigCue.Clang, X = x, Y = y, Power = (Slot)s is Slot.Torso or Slot.Head or Slot.Hat ? 1 : .5f });
                if ((Slot)s == Slot.BootN) Rig.Events.Add(new RigEvent { Cue = RigCue.Land, Power = 1.3f });
                Rig.Squash((Slot)s is Slot.Torso or Slot.Head or Slot.Hat ? -1.1f : -.5f);
            }
        }

        static float Ground(Func<float, float, bool> solid, float x, float y)
        {
            if (solid(x, y + 6)) return 0;                      // a wall, not a floor
            for (int d = 5; d > -7; d--) if (solid(x, y + d - .5f)) return d;
            return 0;                                           // over the edge: the boot hangs level
        }

        void Draw(float dt, float x, float y, int facing)
        {
            // Turning round is a flip of a paper cut-out.
            _flip = Mathf.MoveTowards(_flip, facing, dt * 15);
            float f = Mathf.Abs(_flip) < .15f ? (_flip < 0 ? -.15f : .15f) : _flip;
            float k = Unit, a = Rig.RootR * Mathf.Deg2Rad, co = Mathf.Cos(a), si = Mathf.Sin(a);
            const float py = 42;
            _m = new M2 { A = f * k, D = k, X = x, Y = y } * new M2 { A = co, B = -si, C = si, D = co, X = si * py + Rig.RootX, Y = py - co * py + Rig.RootY } * new M2 { A = Rig.RootSX, D = Rig.RootSY };

            _hurt += dt;
            Color near = Color.white;
            if (_hurt < .3f && (int)(_hurt * 20) % 2 == 0) near = new Color(1f, .42f, .36f);
            if (Oil > .01f) near *= Color.Lerp(Color.white, new Color(.27f, .24f, .31f), Mathf.Sqrt(Oil) * .94f);
            Color32 c0 = near, c1 = near * new Color(.68f, .66f, .70f, 1);
            if (Ghost is Color tint) c0 = c1 = tint;
            _mesh.Clear();
            for (int s = 0; s < (int)Slot.Count; s++)
            {
                var strip = Rig.Strips[s];
                if (!Coming(s, out var way, out float spin)) continue;
                bool far = s is (int)Slot.ArmF or (int)Slot.HandF or (int)Slot.HandFBack or (int)Slot.LegF or (int)Slot.BootF;
                if (_worn != null && Who == "nyuh" && (s == (int)Slot.Ribbon || s == (int)Slot.Ribbon2)) continue;       // the ends of the rag he has taken off
                if (strip.On) _mesh.Strip(Pic(s, strip.Sprite), strip.P, strip.N, strip.Width, _m * way, far ? c1 : c0);
                ref var p = ref Rig.Parts[s];
                if (!p.On) continue;
                var at = _m * way * M2.At(p.X, p.Y, p.R + spin, p.SX, p.SY);
                if (s == (int)Slot.Hat && _worn != null) at = at * M2.At(_fit.x, _fit.y, 0, _fit.k, _fit.k);
                _mesh.Add(Pic(s, p.Sprite), at, far ? c1 : c0);
            }
            _mesh.Flush();
        }

        Spr Pic(int slot, string name)
        {
            if (ReferenceEquals(_name[slot], name)) return _spr[slot];
            _name[slot] = name;
            string full = slot == (int)Slot.Hat && _worn != null ? "hat_" + _worn : slot == (int)Slot.Weapon ? "arm_" + name : slot == (int)Slot.Load || name.StartsWith("idle_", StringComparison.Ordinal) ? name
                : (Rig.IsIron && name is not ("hat" or "torso" or "armN") ? "iron" : Who) + "_" + name;     // a cyborg shows his team only here and there
            return _spr[slot] = Comic.Get(full);
        }

        // ---------------- the end ----------------

        public void Die() { if (Dead < 0) Dead = 0; }

        /// <summary>The hat flies up, a cross shoots out of the ground and catches it. In the water only the hat stays; after a fall through the clouds it comes sailing down last.</summary>
        public void UpdateDead(float dt, float x, float y, bool drowned, float water, bool sky = false)
        {
            Dead += dt;
            float k = Unit, t = Dead;
            _mesh.Clear();
            if (drowned && sky)
            {
                float down = water + 250 - (t - .3f) * 66, s = Mathf.Sin(t * 2.5f);
                if (t > .3f && down > water - 60) { _mesh.Add(_hat, x + 46 * Mathf.Sin(t * 2.5f - 1.1f), down + 9 * s * s, s * 30, k, k, SpriteMesh.White); _mesh.Renderer.sortingOrder = Order.Water - 1; }
                _mesh.Flush();
                return;
            }
            if (drowned)
            {
                float b = Mathf.Sin(Time.time * 1.7f + x) * 2.2f;
                float up = t < .7f ? Mathf.Lerp(-40, 3, t / .7f) : 3;
                _mesh.Add(_hat, x + Mathf.Sin(Time.time * .4f + x) * 7, water + up + b, 6 + Mathf.Sin(Time.time * 1.3f + x) * 9, k, k, SpriteMesh.White);
                _mesh.Renderer.sortingOrder = Order.Water - 1;
                _mesh.Flush();
                return;
            }
            float g = t < .18f ? 0 : t < .3f ? Mathf.Lerp(0, 1.18f, (t - .18f) / .12f) : t < .42f ? Mathf.Lerp(1.18f, 1f, (t - .3f) / .12f) : 1;
            if (g > 0) _mesh.Add(_grave, x, y, 0, k * (2 - g), k * g, SpriteMesh.White);
            float land = .95f, top = Rig.IsIron ? 24 : 57;
            float hy, ha;
            if (t < land) { float u = t / land; hy = Mathf.Lerp(74, top, u) + 4 * 62 * u * (1 - u); ha = u * 720 + 8; }
            else { float u = t - land; hy = top + Mathf.Abs(Mathf.Sin(u * 11)) * 7 * Mathf.Exp(-u * 5); ha = 8 + Mathf.Sin(u * 14) * 10 * Mathf.Exp(-u * 4); }
            _mesh.Add(_hat, x, y + hy * k, ha, k * Mathf.Sign(_flip), k, SpriteMesh.White);
            _mesh.Flush();
        }

        public void Destroy() => _mesh.Destroy();
    }
}
