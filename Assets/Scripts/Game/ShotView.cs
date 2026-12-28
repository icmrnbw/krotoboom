using System;
using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Draws what flies, lies in wait, burns and flows: projectiles with their trails, mines, acid,
    /// flames on blocks and ground, harpoon lines, gas, whirls, the aiming marks and the plane.
    /// </summary>
    public sealed partial class ShotView
    {
        sealed class Shown { public float OX, OY, T, Spin, Trail; public Spr S; public bool Seen; }

        readonly World _w;
        readonly Vfx _vfx;
        readonly SpriteMesh _things, _fire, _aim, _plane, _mist;
        readonly Dictionary<Projectile, Shown> _shown = new Dictionary<Projectile, Shown>();
        readonly List<Projectile> _gone = new List<Projectile>();
        /// <summary>Where a mole's weapon ends right now; shots start there.</summary>
        public Func<int, Vector2?> MuzzleOf;

        readonly Spr[] _flame = Comic.Set("flame", 4), _dust = Comic.Set("dust", 3), _rat = Comic.Set("shot_rat", 3), _foam = Comic.Set("foam", 3);
        readonly Spr _foamInk = Comic.Get("foam_ink"), _bubble = Comic.Get("bubble"), _mine = Comic.Get("shot_mine"), _harpoon = Comic.Get("shot_harpoon"),
            _white = Comic.Get("white"), _disc = Comic.Get("disc"), _ember = Comic.Get("ember"), _dot = Comic.Get("aimdot"), _marker = Comic.Get("marker"), _ring = Comic.Get("ring"), _lines = Comic.Get("lines"),
            _planeSpr = Comic.Get("wp_plane"), _sat = Comic.Get("wp_satellite");
        static readonly Color32 White = SpriteMesh.White, Ink = Comic.Ink, Pale = Comic.Hex("f4e6c4"), AcidC = Comic.Hex("a6e03f"), GasC = Comic.Hex("a7ad3a"), Steam = Comic.Hex("cdbfa6"), Soot = Comic.Hex("6f6257"), Wisp = Comic.Hex("e6ffb0");

        public ShotView(World w, Vfx vfx, Transform parent)
        {
            _w = w; _vfx = vfx;
            _sheen = (x, y) => Sheen(x, y, .85f); _swirl = (x, y) => Sheen(x, y, .16f);
            _wet = new SpriteMesh("Acid and oil", parent, Comic.Mat("fx"), Order.PropsFront + 2);
            _mist = new SpriteMesh("Marsh gas", parent, Comic.Mat("fx"), Order.PropsFront + 1);
            _things = new SpriteMesh("Shots", parent, Comic.Mat("world"), Order.Shots);
            _fire = new SpriteMesh("Fire", parent, Comic.Mat("fx"), Order.Shots + 1);
            _aim = new SpriteMesh("Aim", parent, Comic.Mat("fx"), Order.Marks);
            _plane = new SpriteMesh("Plane", parent, Comic.Mat("ui"), Order.Marks + 1);
        }

        public void Destroy() { _mist.Destroy(); _wet.Destroy(); _things.Destroy(); _fire.Destroy(); _aim.Destroy(); _plane.Destroy(); }

        static Spr Picture(WeaponType t) => Comic.Get(t switch
        {
            WeaponType.Rocket => "shot_rocket", WeaponType.AirMissile or WeaponType.Shell => "shot_shell", WeaponType.Mortar => "shot_mshell", WeaponType.Salvo => "shot_minirocket", WeaponType.Homing => "shot_seeker",
            WeaponType.Drill => "shot_drill", WeaponType.MegaBomb => "shot_megabomb", WeaponType.Nuke => "shot_nuke", WeaponType.Cinder => "lava", WeaponType.Harpoon => "shot_harpoon", WeaponType.Cannonball => "shot_ball", WeaponType.Cluster => "shot_cluster",
            WeaponType.Bomblet => "shot_bomblet", WeaponType.Molotov => "shot_molotov", WeaponType.Acid => "shot_acid", WeaponType.AcidBarrel => "shot_acidbarrel", WeaponType.Sticky => "shot_sticky", WeaponType.Gas => "shot_gascan",
            WeaponType.Vacuum => "shot_vacuum", WeaponType.Dynamite => "shot_dynamite", WeaponType.NapalmTank => "shot_napalm", WeaponType.Rat => "shot_rat0", WeaponType.LavaBomb => "lava", WeaponType.Meteor => "meteor", _ => "shot_grenade",
        });

        static bool Powered(WeaponType t) => t is WeaponType.Rocket or WeaponType.Salvo or WeaponType.Homing or WeaponType.Drill or WeaponType.MegaBomb or WeaponType.Nuke;
        static bool Pointed(WeaponType t) => Powered(t) || t is WeaponType.AirMissile or WeaponType.Shell or WeaponType.Mortar or WeaponType.Harpoon or WeaponType.NapalmTank;

        public void Update(float dt)
        {
            float t = Time.time;
            _wet.Clear(); _things.Clear(); _fire.Clear(); _mist.Clear();
            Fires(t);
            Liquids(dt, t);
            Smeared(dt, t);
            foreach (var n in _w.Mines)
            {
                _things.Add(_mine, n.X, n.Y - 1);
                bool on = n.Beep >= 0 ? (int)(t * 16) % 2 == 0 : n.Arm <= 0 && (t * .8f + n.X * .01f) % 1f < .12f;
                if (on) { _fire.Add(_disc, n.X, n.Y + 11, 0, 8f, 8f, Ink); _fire.Add(_disc, n.X, n.Y + 11, 0, 5.5f, 5.5f, Comic.Red); }
            }
            foreach (var p in _w.Projectiles) if (p.Type != WeaponType.Grapnel) Projectile(p, dt, t);      // (hooks: see WireView)
            _gone.Clear();
            foreach (var kv in _shown) { if (!kv.Value.Seen) _gone.Add(kv.Key); kv.Value.Seen = false; }
            foreach (var p in _gone) _shown.Remove(p);
            Ropes();
            Gas(t);
            Whirls(dt, t);
            DrawPlane(dt);
            _wet.Flush(); _things.Flush(); _fire.Flush(); _mist.Flush();
        }

        void Projectile(Projectile p, float dt, float t)
        {
            if (!_shown.TryGetValue(p, out var s))
            {
                _shown[p] = s = new Shown { S = p.Type is WeaponType.Flame or WeaponType.Foam or WeaponType.FoamBlob ? null : Picture(p.Type), Spin = UnityEngine.Random.Range(0f, 360f) };
                // It leaves the barrel, not the middle of the mole.
                if (p.Age < .2f && p.Type != WeaponType.Bomblet && MuzzleOf?.Invoke(p.OwnerId) is Vector2 m && (m - new Vector2(p.X, p.Y)).sqrMagnitude < 90 * 90) { s.OX = m.x - p.X; s.OY = m.y - p.Y; }
            }
            s.Seen = true; s.T += dt;
            float o = Mathf.Clamp01(1 - s.T / .16f), x = p.X + s.OX * o, y = p.Y + s.OY * o, a = p.Angle * Mathf.Rad2Deg, speed = Mathf.Sqrt(p.VX * p.VX + p.VY * p.VY);
            s.Trail += dt;
            switch (p.Type)
            {
                case WeaponType.Flame:
                {
                    // A roaring jet: narrow and pale at the nozzle, wide, red and sooty at the end.
                    float u = Mathf.Clamp01(p.Age / .6f), k = Mathf.Lerp(11, 46, Mathf.Sqrt(u)) * (u > .82f ? 1 - (u - .82f) * 3.4f : 1), wob = Mathf.Sin(t * 26 + s.Spin) * 9;
                    _fire.Add(_flame[((int)(t * 16 + s.Spin)) & 3], x, y, a - 90 + wob, k * .92f, k * 1.25f, White);
                    if (s.Trail > .16f && u > .3f) { s.Trail = -.1f; _vfx.Smoke(x, y + 6, 12 + 14 * u, p.VX * .12f, 46, .7f); if (UnityEngine.Random.value < .5f) _vfx.Embers(x, y, 1, 6, 70, 6); }
                    return;
                }
                case WeaponType.Foam:
                {
                    float k = 8 + 12 * Mathf.Clamp01(p.Age * 3) + s.Spin * .02f;
                    _fire.Add(_dust[(int)s.Spin % 3], x, y, s.Spin * .1f, k, k, White);
                    return;
                }
                case WeaponType.FoamBlob:
                {
                    float k = 5.5f + 2.5f * Mathf.Clamp01(p.Age * 3), w = Mathf.Sin(t * 20 + s.Spin) * .1f;
                    _things.Add(_foamInk, x, y, a, (k + 1.8f) * 1.14f * (1 + w), (k + 1.8f) * 1.14f * (1 - w), White); _things.Add(_foam[(int)s.Spin % 3], x, y, 0, k * 1.32f * (1 + w), k * 1.32f * (1 - w), White);
                    return;
                }
                case WeaponType.Rat:
                {
                    int f = p.Running ? (int)(s.T * 14) & 1 : 2;
                    float tilt = p.Running ? 0 : Mathf.Clamp(p.VY * .08f, -30, 34) * p.Dir;
                    _things.Add(_rat[f], x, y, tilt, p.Dir * .82f, .82f, White);
                    if (s.Trail > .05f) { s.Trail = 0; _vfx.Sparks(x - p.Dir * 5, y + 19, 1, 90, 8); }
                    if (p.Running && (int)(s.T * 9) != (int)((s.T - dt) * 9)) _vfx.Puff(x - p.Dir * 12, y + 2, 7, Soot, -p.Dir * 20, 8, .35f);
                    return;
                }
                case WeaponType.Cinder:
                {
                    // One burning scrap of the rain: seen from far away, so it is drawn larger than it is.
                    float k = .19f * Mathf.Clamp(View.height / 760f, 1f, 1.75f), r = 50 * k, back = Mathf.Atan2(-p.VY, -p.VX) * Mathf.Rad2Deg, dx = p.VX / Mathf.Max(1, speed), dy = p.VY / Mathf.Max(1, speed);
                    s.Spin -= Mathf.Sign(p.VX) * 420 * dt;
                    _fire.Add(_flame[((int)(t * 17 + s.Spin)) & 3], x - dx * r * .3f, y - dy * r * .3f, back - 90, r * 2.5f, r * 6.4f * (1 + .15f * Mathf.Sin(t * 33 + s.Spin)), White);
                    _fire.Add(_flame[((int)(t * 15 + s.Spin) + 2) & 3], x - dx * r * .3f, y - dy * r * .3f, back - 90, -r * 1.7f, r * 4f, White);
                    _things.Add(s.S, x, y, s.Spin, k, k, White);
                    if (s.Trail > .085f) { s.Trail = 0; _vfx.Smoke(x - dx * r * 6, y - dy * r * 6, 17 * k / .19f, 0, 16, .5f); if (UnityEngine.Random.value < .5f) _vfx.Embers(x - dx * r * 3, y - dy * r * 3, 1, r, 60, 8 * k / .19f); }
                    return;
                }
                case WeaponType.LavaBomb: case WeaponType.Meteor:
                {
                    // A glowing stone with its flames streaming off behind.
                    bool star = p.Type == WeaponType.Meteor;
                    float k = star ? .48f : .34f, r = 50 * k, back = Mathf.Atan2(-p.VY, -p.VX) * Mathf.Rad2Deg, dx = p.VX / Mathf.Max(1, speed), dy = p.VY / Mathf.Max(1, speed);
                    s.Spin -= Mathf.Sign(p.VX) * (star ? 150 : 330) * dt;
                    _things.Add(s.S, x, y, s.Spin, k, k, White);
                    for (int i = -1; i <= 1; i++)
                        _fire.Add(_flame[((int)(t * 17 + s.Spin) + i) & 3], x - dx * r * .62f - dy * r * .5f * i, y - dy * r * .62f + dx * r * .5f * i, back - 90 - i * 9, r * 1.5f,
                            r * (i == 0 ? (star ? 4.4f : 3f) : (star ? 2.8f : 1.9f)) * (1 + .15f * Mathf.Sin(t * 33 + i * 2)), White);
                    if (s.Trail > .032f)
                    {
                        s.Trail = 0;
                        _vfx.Smoke(x - dx * r * 3, y - dy * r * 3, star ? 26 : 15, 0, 16, star ? 1.1f : .8f); _vfx.Embers(x - dx * r, y - dy * r, 1, r * .7f, 70, star ? 9 : 7);
                    }
                    return;
                }
                case WeaponType.Dynamite:
                    _things.Add(s.S, x, y - 6, Mathf.Clamp(-p.VX * .1f, -20, 20));
                    if (s.Trail > .035f) { s.Trail = 0; _vfx.Sparks(x + 4, y + 25, 1, 110, 9); if (UnityEngine.Random.value < .25f) _vfx.Smoke(x + 3, y + 28, 8, 0, 30, .5f); }
                    return;
            }

            if (Pointed(p.Type))
            {
                float shake = p.Burrow >= 0 ? Mathf.Sin(t * 90) * 7 : 0, roll = p.Type == WeaponType.Drill && p.Burrow >= 0 ? .8f + .2f * Mathf.Sin(t * 70) : 1;
                float bulk = p.Type == WeaponType.MegaBomb ? 1.15f : p.Type == WeaponType.Nuke ? Mathf.Lerp(1.05f, 2.3f, p.Age * 1.1f) : 1;     // the great one grows while the camera goes back
                _things.Add(s.S, x, y, a + shake, bulk, roll * bulk * (Mathf.Cos(p.Angle) < 0 ? -1 : 1), White);
                var back = new Vector2(-Mathf.Cos(p.Angle), -Mathf.Sin(p.Angle));
                if (Powered(p.Type) && p.Burrow < 0)
                {
                    float big = p.Type == WeaponType.Nuke ? 2.1f * bulk : p.Type == WeaponType.MegaBomb ? 1.7f : p.Type == WeaponType.Salvo ? .7f : 1f, len = s.S.W * .42f * bulk;
                    float k = (14 + 5 * Mathf.Sin(t * 60 + s.Spin)) * big;
                    _fire.Add(_flame[(int)(t * 20) & 3], x + back.x * len, y + back.y * len, a + 90, k * .8f, k * 1.35f, White);
                    if (s.Trail > .028f / big) { s.Trail = 0; _vfx.Smoke(x + back.x * (len + 9), y + back.y * (len + 9), (9 + UnityEngine.Random.value * 5) * big, back.x * 40, back.y * 40 + 12, .55f + .3f * big); }
                }
                else if (p.Burrow >= 0)
                {
                    if (s.Trail > .03f) { s.Trail = 0; _vfx.Chunks(x, y, 2, Comic.Mud, 190, 7, 6); _vfx.Sparks(x, y, 2, 260, 10); _vfx.Shake = Mathf.Max(_vfx.Shake, .18f); }
                }
                else if (p.Type == WeaponType.NapalmTank && s.Trail > .05f) { s.Trail = 0; _vfx.Flames(x + back.x * 14, y + back.y * 14, 1, 14, 2); }
                else if (p.Type is WeaponType.AirMissile or WeaponType.Shell && s.Trail > .06f) { s.Trail = 0; _vfx.Smoke(x + back.x * 14, y + back.y * 14, 6, 0, 10, .4f); }
                return;
            }

            // Everything else tumbles.
            if (!p.Stuck) s.Spin += (-Mathf.Sign(p.VX) * (90 + speed * 1.15f)) * dt;
            if (p.Type == WeaponType.Cannonball) s.Spin += -p.VX * dt * 5f;
            float kk = p.Type == WeaponType.Bomblet ? .95f : 1;
            _things.Add(s.S, x, y, s.Spin, kk, kk, White);
            switch (p.Type)
            {
                case WeaponType.Molotov when s.Trail > .04f: s.Trail = 0; _vfx.Flames(x, y + 4, 1, 13, 3); _vfx.Sparks(x, y, 1, 70, 7); break;
                case WeaponType.Acid or WeaponType.AcidBarrel when s.Trail > .06f: s.Trail = 0; _vfx.Puff(x, y, 7, AcidC, 0, 4, .45f); break;
                case WeaponType.Gas when s.Trail > .05f: s.Trail = 0; _vfx.Puff(x, y, 9, GasC, 0, 14, .5f); break;
                case WeaponType.Cluster or WeaponType.Bomblet or WeaponType.Vacuum when s.Trail > .05f && speed > 60: s.Trail = 0; _vfx.Puff(x, y, 6, Steam, 0, 8, .35f); break;
                case WeaponType.Sticky or WeaponType.Grenade when p.Fuse < 1.5f || p.Stuck:
                    if ((int)(t * (p.Fuse < .8f ? 18 : 9)) % 2 == 0) { _fire.Add(_disc, x, y, 0, 8, 8, Ink); _fire.Add(_disc, x, y, 0, 5.5f, 5.5f, Comic.Red); }
                    break;
                case WeaponType.Grenade when s.Trail > .07f && speed > 90: s.Trail = 0; _vfx.Smoke(x, y, 6, 0, 10, .4f); break;
            }
        }

        // ---------------- fire ----------------

        void Fires(float t)
        {
            foreach (var b in _w.Blocks)
            {
                if (b.Broken || !b.Burning) continue;
                float lx0 = float.MaxValue, lx1 = float.MinValue, ly0 = float.MaxValue, ly1 = float.MinValue;
                foreach (var v in b.Verts) { lx0 = Mathf.Min(lx0, v.x); lx1 = Mathf.Max(lx1, v.x); ly0 = Mathf.Min(ly0, v.y); ly1 = Mathf.Max(ly1, v.y); }
                bool wide = lx1 - lx0 > ly1 - ly0;
                float len = wide ? lx1 - lx0 : ly1 - ly0, thick = wide ? ly1 - ly0 : lx1 - lx0;
                int n = Mathf.Clamp(Mathf.RoundToInt(len / 24f), 1, 9);
                float k = Mathf.Clamp(20 + thick * .32f, 20, 46) * (b.IsFoam ? .8f : 1);
                for (int j = 0; j < n; j++)
                {
                    float h = Hash(b.Id * 13 + j * 7), g = Hash(b.Id * 5 + j * 31), u = (j + .25f + .5f * h) / n, c = (g - .5f) * thick * .55f;
                    float lx = wide ? Mathf.Lerp(lx0, lx1, u) : c, ly = wide ? c : Mathf.Lerp(ly0, ly1, u);
                    if (b.Verts.Length == 3) { lx *= .55f; ly = Mathf.Lerp(ly0, ly0 + (ly1 - ly0) * .5f, g); }
                    float x = b.X + lx * b.C - ly * b.S, y = b.Y + lx * b.S + ly * b.C;
                    Flame(x, y - k * .35f, k * (.75f + .5f * h), t, h);
                }
                if (Hash(b.Id + (int)(t * 5)) < .06f * n * Time.timeScale) _vfx.Smoke(b.X + UnityEngine.Random.Range(-.4f, .4f) * (wide ? len : thick), b.Y + 24, 26, UnityEngine.Random.Range(-10, 10), 75, 1.5f);
                if (UnityEngine.Random.value < .10f) _vfx.Embers(b.X + UnityEngine.Random.Range(-.4f, .4f) * (wide ? len : thick), b.Y + 10, 1, 6, 80, 6);
            }
            for (int i = 0; i < _w.GroundFires.Count; i++)
            {
                var f = _w.GroundFires[i];
                float h = Hash((int)(f.X * 3)), k = Mathf.Lerp(12, 30, Mathf.Clamp01(f.Life / 2.5f)) * (.75f + .5f * h);
                Flame(f.X, f.Y - 5, k, t, h);
                if (UnityEngine.Random.value < .008f) _vfx.Smoke(f.X, f.Y + 14, 16, 0, 70, 1.1f);
            }
        }

        void Flame(float x, float y, float k, float t, float h)
        {
            float sway = Mathf.Sin(t * 5 + h * 40) * 6 - _w.Wind * 1.6f, s = 1 + .13f * Mathf.Sin(t * 17 + h * 60);
            _fire.Add(_flame[(int)(t * 11 + h * 40) & 3], x, y, sway, k * (h > .5f ? 1 : -1), k * s, White);
        }

        static float Hash(int n) { unchecked { uint h = (uint)n * 374761393u + 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        // ---------------- ropes, gas, whirls ----------------

        void Ropes()
        {
            foreach (var p in _w.Projectiles) if (p.Type == WeaponType.Harpoon && MuzzleOf?.Invoke(p.OwnerId) is Vector2 m) Rope(m, new Vector2(p.X, p.Y), 5);
            foreach (var g in _w.Tugs)
            {
                if (!(MuzzleOf?.Invoke(g.OwnerId) is Vector2 m)) continue;
                World.TugPoint(g, out float x, out float y);
                var e = new Vector2(x, y); var d = e - m;
                Rope(m, e, 0);
                _things.Add(_harpoon, x, y, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
        }

        void Rope(Vector2 a, Vector2 b, float sag)
        {
            const int n = 8;
            var p = a; float t = Time.time;
            for (int i = 1; i <= n; i++)
            {
                float u = i / (float)n;
                var q = Vector2.Lerp(a, b, u) + new Vector2(0, -Mathf.Sin(u * Mathf.PI) * sag * 3 + Mathf.Sin(u * 9 + t * 60) * (sag > 0 ? 0 : 1.6f) * Mathf.Sin(u * Mathf.PI));
                _fire.Line(_white, p, q, 4.6f, Ink); _fire.Line(_white, p, q, 2f, Steam);
                p = q;
            }
        }

        void Gas(float t)
        {
            foreach (var g in _w.GasClouds)
            {
                if (g.Marsh) { Marsh(g, t); continue; }
                float end = Mathf.Clamp01(g.Life / .9f);
                for (int i = 0; i < 11; i++)
                {
                    float h = Hash((int)(g.Life * 0) + i * 17), a = i * 2.39996f + t * (.25f + .2f * h) * (i % 2 == 0 ? 1 : -1), r = g.R * .82f * Mathf.Sqrt((i + .4f) / 11f);
                    float k = g.R * (.62f + .25f * h) * (1 + .08f * Mathf.Sin(t * 2.4f + i)) * end;
                    Color c = GasC; c *= .8f + .3f * h; c.a = 1;
                    _fire.Add(_dust[i % 3], g.X + Mathf.Cos(a) * r * 1.15f, g.Y + Mathf.Sin(a) * r * .8f, Mathf.Sin(t + i) * 10, k, k, c);
                }
            }
        }

        /// <summary>Marsh gas hangs low in wisps, with a will-o'-the-wisp in it now and then: it is waiting for a spark.</summary>
        void Marsh(GasCloud g, float t)
        {
            int id = (int)(g.Y * 7);
            // One outline round all the puffs, then the body, then the light side.
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < 9; i++)
                {
                    float h = Hash(id + i * 17), a = i * 2.39996f + t * (.12f + .1f * h) * (i % 2 == 0 ? 1 : -1), r = g.R * .74f * Mathf.Sqrt((i + .3f) / 9f), k = g.R * (.46f + .36f * h) * (1 + .09f * Mathf.Sin(t * 1.4f + i * 2));
                    float x = g.X + Mathf.Cos(a) * r * 1.35f, y = g.Y + Mathf.Sin(a) * r * .62f + Mathf.Sin(t * .8f + i) * 4;
                    if (pass == 0) _mist.Add(_disc, x, y, 0, k * 1.22f + 4.4f, k + 4.4f, Ink);
                    else if (pass == 1) _mist.Add(_disc, x, y, 0, k * 1.22f, k, MarshDark);
                    else _mist.Add(_disc, x - k * .10f, y + k * .12f, 0, k * .92f, k * .70f, i % 2 == 0 ? MarshMid : MarshLight);
                }
            for (int i = 0; i < 2; i++)
            {
                float u = t * .33f + Hash(id + i * 71), n = Mathf.Floor(u), f = u - n, h = Hash(id + (int)n * 13 + i);
                if (h > .62f) continue;
                float k = 17 * Mathf.Sin(f * Mathf.PI) * (1 + .15f * Mathf.Sin(t * 24));
                _mist.Add(_flame[(int)(t * 9 + i * 2) & 3], g.X + (h * 3.2f - 1) * g.R * .6f + Mathf.Sin(t * 2 + i) * 7, g.Y + (Hash(id + (int)n * 29) - .5f) * g.R * .8f + f * 16, 0, k * .8f, k, Wisp);
            }
        }
        static readonly Color32 MarshLight = Comic.Hex("a9ad55"), MarshMid = Comic.Hex("9da04c"), MarshDark = Comic.Hex("6f7236");

        void Whirls(float dt, float t)
        {
            foreach (var v in _w.Vortices)
            {
                float u = 1 - Mathf.Clamp01(v.Left / .8f), r = Mathf.Lerp(16, 46, Mathf.Sqrt(u)) * (u > .85f ? 1 - (u - .85f) * 4 : 1);
                for (int i = 0; i < 4; i++)
                {
                    float q = 1 - (t * 1.7f + i * .25f) % 1f;
                    _fire.Add(_lines, v.X, v.Y, t * 400 + i * 50, 30 + 190 * q, 30 + 190 * q, Pale);
                }
                _fire.Add(_ring, v.X, v.Y, -t * 500, r * 3.4f, r * 3.4f, Comic.Bone);
                _fire.Add(_disc, v.X, v.Y, 0, r * 2.2f, r * 2.2f, Comic.Red); _fire.Add(_disc, v.X, v.Y, 0, r * 1.9f, r * 1.9f, Ink);
                _vfx.Shake = Mathf.Max(_vfx.Shake, .25f * u);
                for (int i = 0; i < 2; i++)
                {
                    float a = UnityEngine.Random.value * 6.283f, d = UnityEngine.Random.Range(120, 220);
                    float cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                    _vfx.Sparks(v.X + cx * d, v.Y + cy * d, 1, 620, 13, a + Mathf.PI, .1f);
                }
            }
        }

        // ---------------- aiming marks ----------------

        /// <summary>The way up ends here, at a ceiling.</summary>
        public Vector2? AimStop;
        /// <summary>Dots along the path, the wedge of power behind the mole, the triangle over whoever plays.</summary>
        public void DrawAim(bool aiming, Vector2 from, float angle, float power, bool straight, List<(float x, float y)> path, Vector2? marker, Color team, float zoom)
        {
            _aim.Clear();
            float t = Time.time, z = Mathf.Clamp(zoom / 230f, .8f, 2.6f);
            if (aiming)
            {
                int n = path.Count, step = Mathf.Max(1, n / 34);
                float run = (t * 9) % 3f / 3f;
                for (int i = 0; i < n; i += step)
                {
                    float u = i / (float)Mathf.Max(1, n);
                    float k = Mathf.Lerp(8.5f, 3.6f, u) * z * (straight ? .8f : 1) * (1 + .18f * Mathf.Sin((u * 12 - t * 9)));
                    _aim.Add(_dot, path[i].x, path[i].y, 0, k, k, White);
                }
                if (!straight && power > .02f)
                {
                    // Ten bars, from bone through yellow to red, opposite to the shot: under the finger's pull.
                    var d = new Vector2(-Mathf.Cos(angle), -Mathf.Sin(angle)); var q = new Vector2(-d.y, d.x);
                    float r0 = 30 * z, len = 86 * z;
                    int on = Mathf.CeilToInt(power * 10);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = r0 + len * i / 10f, b = r0 + len * (i + .74f) / 10f, w0 = (5 + 2.0f * i) * z, w1 = (5 + 2.0f * (i + .74f)) * z;
                        Color c = i < on ? (i < 5 ? Color.Lerp(Comic.Bone, Comic.Yellow, i / 4f) : Color.Lerp(Comic.Orange, Comic.Red, (i - 5) / 4f)) : new Color(.14f, .11f, .11f, .75f);
                        _aim.Line(_white, from + d * (a - 1.6f * z), from + d * (b + 1.6f * z), w0 + 3.6f * z, Ink, w1 + 3.6f * z);
                        _aim.Line(_white, from + d * a, from + d * b, w0, c, w1);
                    }
                }
            }
            if (aiming && AimStop is Vector2 stop)
            {   // here a ceiling is in the way
                float r = (15 + 2.5f * Mathf.Sin(t * 9)) * z;
                for (int pass = 0; pass < 2; pass++)
                    for (int s = -1; s <= 1; s += 2) _aim.Line(_white, stop + new Vector2(-r, -r * s), stop + new Vector2(r, r * s), (pass == 0 ? 10 : 5.4f) * z, pass == 0 ? Ink : (Color32)Comic.Red);
            }
            if (marker is Vector2 m) { float b = Mathf.Abs(Mathf.Sin(t * 4)) * 5 * z; _aim.Add(_marker, m.x, m.y + b, 0, 17 * z, 17 * z, White); }
            _aim.Flush();
        }

        // ---------------- a plane over the field ----------------

        float _planeT = 9, _planeDir = 1; bool _planeSat; float _satX;
        public Rect View;
        public void Fly(float dir) { _planeT = 0; _planeDir = dir; _planeSat = false; }
        public void Satellite(float x) { _planeT = 0; _planeSat = true; _satX = x; }

        void DrawPlane(float dt)
        {
            _plane.Clear();
            if (_planeT < 2f)
            {
                _planeT += dt;
                float h = View.height;
                if (_planeSat)
                {
                    float u = Mathf.Clamp01(_planeT / .35f), dn = _planeT > 1.3f ? (_planeT - 1.3f) * 2 : 0;
                    float x = Mathf.Clamp(_satX, View.xMin + h * .15f, View.xMax - h * .15f);
                    _plane.Add(_sat, x, View.yMax - h * (.13f * u - dn * .4f), Mathf.Sin(_planeT * 3) * 4, h * .3f, h * .3f, White);
                }
                else
                {
                    float u = _planeT / 1.5f, x = Mathf.LerpUnclamped(_planeDir > 0 ? View.xMin - h * .3f : View.xMax + h * .3f, _planeDir > 0 ? View.xMax + h * .3f : View.xMin - h * .3f, u);
                    _plane.Add(_planeSpr, x, View.yMax - h * .17f + Mathf.Sin(u * 9) * h * .012f, Mathf.Sin(u * 7) * 3, h * .3f * _planeDir, h * .3f, White);
                }
            }
            _plane.Flush();
        }
    }
}
