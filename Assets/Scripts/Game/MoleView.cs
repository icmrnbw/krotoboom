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
        readonly Spr _grave, _hat;
        M2 _m;
        float _flip, _foot0, _foot1, _y = float.NaN, _hurt = 9;
        /// <summary>Seconds since death, or less than zero while alive.</summary>
        public float Dead = -1;
        /// <summary>How black with oil it is, 0..1.</summary>
        public float Oil;
        float _hatX, _hatY, _hatA;

        public float Unit => Scale * Rig.B.Size;
        public SpriteMesh Mesh => _mesh;

        /// <summary>Which of the six characters bears this name.</summary>
        public static string WhoIs(string name, int team, int index) => name switch
        {
            "Нюх" => "nyuh", "Копуша" => "kopusha", "Бур" => "bur", "Лопух" => "lopuh", "Ямка" => "yamka", "Хвост" => "hvost",
            _ => MoleRig.Names[team * 3 + index % 3],
        };

        public MoleView(string who, Transform parent, int order, int seed, int facing)
        {
            if (_bodies == null)
            {
                string t = Resources.Load<TextAsset>("Comic/cast").text;
                _bodies = MoleBody.Load(t); _gear = Gear.Parse(t);
            }
            Who = who;
            Rig = new MoleRig(_bodies[who], _gear, seed);
            _mesh = new SpriteMesh(who, parent, Comic.Mat("cast"), order);
            _grave = Comic.Get("grave"); _hat = Comic.Get(who + "_hat");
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
            if (solid != null && i.Grounded && !i.Digging)
            {
                float e = 1 - Mathf.Exp(-dt * 16);
                _foot0 = Mathf.Lerp(_foot0, Ground(solid, i.X + i.Facing * Rig.B.FootN * k, i.Y), e);
                _foot1 = Mathf.Lerp(_foot1, Ground(solid, i.X + i.Facing * Rig.B.FootF * k, i.Y), e);
            }
            else _foot0 = _foot1 = 0;
            i.GroundN = _foot0 / k; i.GroundF = _foot1 / k;
            Rig.Update(dt, i);
            Draw(dt, i.X, _y, i.Facing);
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
            _mesh.Clear();
            for (int s = 0; s < (int)Slot.Count; s++)
            {
                var strip = Rig.Strips[s];
                bool far = s is (int)Slot.ArmF or (int)Slot.HandF or (int)Slot.HandFBack or (int)Slot.LegF or (int)Slot.BootF;
                if (strip.On) _mesh.Strip(Pic(s, strip.Sprite), strip.P, strip.N, strip.Width, _m, far ? c1 : c0);
                ref var p = ref Rig.Parts[s];
                if (p.On) _mesh.Add(Pic(s, p.Sprite), _m * M2.At(p.X, p.Y, p.R, p.SX, p.SY), far ? c1 : c0);
            }
            _mesh.Flush();
        }

        Spr Pic(int slot, string name)
        {
            if (ReferenceEquals(_name[slot], name)) return _spr[slot];
            _name[slot] = name;
            string full = slot == (int)Slot.Weapon ? "arm_" + name : slot == (int)Slot.Load || name.StartsWith("idle_", StringComparison.Ordinal) ? name : Who + "_" + name;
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
            float land = .95f, top = 57;
            float hy, ha;
            if (t < land) { float u = t / land; hy = Mathf.Lerp(74, top, u) + 4 * 62 * u * (1 - u); ha = u * 720 + 8; }
            else { float u = t - land; hy = top + Mathf.Abs(Mathf.Sin(u * 11)) * 7 * Mathf.Exp(-u * 5); ha = 8 + Mathf.Sin(u * 14) * 10 * Mathf.Exp(-u * 4); }
            _mesh.Add(_hat, x, y + hy * k, ha, k * Mathf.Sign(_flip), k, SpriteMesh.White);
            _mesh.Flush();
        }

        public void Destroy() => _mesh.Destroy();
    }
}
