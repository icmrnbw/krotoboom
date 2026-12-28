using System;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Acid and oil. All the drops of one kind are drawn as one smooth shape (Slick): an outline of ink, a dark rim,
    /// the body and the light along its upper edge.
    /// </summary>
    public sealed partial class ShotView
    {
        struct Blot { public bool On, Top; public float X, Y, X2, Y2, R, R2, Deg, Dice; }
        readonly Blot[] _blot = new Blot[World.MostDrops];
        readonly float[] _flat = new float[World.MostDrops], _slope = new float[World.MostDrops], _heat = new float[World.MostDrops];
        readonly Slick _slick = new Slick();
        readonly Func<float, float, Color32> _sheen, _swirl;
        SpriteMesh _wet;
        float _bub, _soot, _glow;

        static readonly Color32 AcidDark = Comic.Hex("55861b"), AcidLight = Comic.Hex("dcf88c"), AcidGlint = Comic.Hex("fbffe9"),
            OilRim = Comic.Hex("877b94"), OilBody = Comic.Hex("141018"), OilGlint = Comic.Hex("e4deef"), Molten = Comic.Hex("ef6f24"), Hottest = Comic.Hex("ffd16e"), Soda = Comic.Hex("f2f6ee"), SodaDark = Comic.Hex("a9b5b4");
        static readonly Color[] Rainbow = { Comic.Hex("6a4c9a"), Comic.Hex("3f6ea8"), Comic.Hex("3c9a94"), Comic.Hex("b0823f"), Comic.Hex("a04a7c") };

        /// <summary>The colours of a film of oil at a place; they drift slowly.</summary>
        Color32 Sheen(float x, float y, float k)
        {
            float u = Mathf.Repeat(x * .009f + y * .013f + .35f * Mathf.Sin(x * .021f + _glow) + .3f * Mathf.Sin(y * .037f - _glow * .7f), 1) * Rainbow.Length;
            int i = (int)u;
            return Color.Lerp(OilBody, Color.Lerp(Rainbow[i % Rainbow.Length], Rainbow[(i + 1) % Rainbow.Length], u - i), k);
        }

        void Liquids(float dt, float t)
        {
            int n = _w.DropCount;
            float soft = 1 - Mathf.Exp(-dt * 22);
            int burning = 0, acid = 0, oil = 0, foamed = 0;
            float x0 = View.xMin - 20, x1 = View.xMax + 20, y0 = View.yMin - 20, y1 = View.yMax + 20;
            for (int i = 0; i < n; i++)
            {
                ref var d = ref _w.Drops[i]; ref var b = ref _blot[i];
                bool lies = d.On != World.InAir;
                _flat[i] += ((lies ? 1 : 0) - _flat[i]) * soft; _heat[i] = d.Fire > 0 ? Mathf.Min(1, _heat[i] + dt * 3) : 0;
                b.On = d.X > x0 && d.X < x1 && d.Y > y0 && d.Y < y1;
                if (!b.On) continue;
                b.Top = d.Above == 0; b.Dice = Hash(i * 7 + 3);
                if (d.Fire > 0 && b.Top) burning++;
                if (d.Foam > 0) foamed++;
                if (d.Kind == Liquid.Acid) acid++; else oil++;
                float r = (1.5f + 3.6f * Mathf.Sqrt(d.Left)) * (.9f + .2f * b.Dice);
                if (_flat[i] > .5f)
                {
                    // It lies: wide and low, close to what it lies on.
                    float k = _flat[i] * 2 - 1, to = lies ? Mathf.Atan2(d.NY, d.NX) * Mathf.Rad2Deg - 90 : _slope[i];
                    _slope[i] += Mathf.DeltaAngle(_slope[i], to) * soft; b.Deg = _slope[i];
                    float a = b.Deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a), w = r * 1.25f * k, low = 1.2f * k;
                    b.R = b.R2 = r * (1 - .22f * k);
                    b.X = d.X + s * low - c * w; b.Y = d.Y - c * low - s * w; b.X2 = b.X + 2 * c * w; b.Y2 = b.Y + 2 * s * w;
                }
                else
                {
                    // It flies: a drop with a tail behind it.
                    float v = Mathf.Sqrt(d.Speed2), k = 1 - _flat[i] * 2, tail = Mathf.Min(17, v * 1.9f) * k;
                    _slope[i] = b.Deg = v < .3f ? 0 : Mathf.Atan2(d.VY, d.VX) * Mathf.Rad2Deg;
                    b.X = d.X; b.Y = d.Y; b.R = r * (1 - Mathf.Min(.2f, v * .02f) * k); b.R2 = Mathf.Lerp(b.R, r * .25f, tail / 9);
                    b.X2 = d.X - (v > .1f ? d.VX / v * tail : 0); b.Y2 = d.Y - (v > .1f ? d.VY / v * tail : 0);
                }
            }
            for (int i = n; i < World.MostDrops && _flat[i] != 0; i++) _flat[i] = 0;

            float px = View.height / Mathf.Max(1, Screen.height), cell = px < .6f ? 3.2f : px < 1f ? 4.2f : 5.6f, edge = Mathf.Clamp(px * 1.3f, .5f, 1.6f);
            _glow = t * .35f;
            if (oil > 0)
            {
                Gather(n, cell, 0);
                _slick.Fill(_wet, _disc, -2f, .3f, -.3f, OilRim, edge);
                _slick.Fill(_wet, _disc, 0, 0, 0, OilBody, edge);
                _slick.Fill(_wet, _disc, .9f, 0, 0, OilRim, edge, _sheen);
                _slick.Fill(_wet, _disc, 1.5f, .3f, -.8f, OilBody, edge, _swirl);
                if (burning > 0)
                {
                    Gather(n, cell, 1);
                    _slick.Fill(_wet, _disc, .2f, 0, .4f, Molten, edge);
                    _slick.Fill(_wet, _disc, 1.9f, 0, .9f, Hottest, edge);
                }
                if (foamed > 0)
                {
                    Gather(n, cell, 2);
                    _slick.Fill(_wet, _disc, -.8f, 0, 1.2f, SodaDark, edge);
                    _slick.Fill(_wet, _disc, .6f, 0, 1.9f, Soda, edge);
                }
            }
            if (acid > 0)
            {
                Gather(n, cell, 3);
                _slick.Fill(_wet, _disc, -2.1f, .3f, -.4f, Ink, edge);
                _slick.Fill(_wet, _disc, 0, 0, 0, AcidDark, edge);
                _slick.Fill(_wet, _disc, 1f, 0, .1f, AcidLight, edge);
                _slick.Fill(_wet, _disc, 1.9f, .5f, -1f, AcidC, edge);
            }
            // Here and there it glints.
            for (int i = 0; i < n; i++)
            {
                ref var b = ref _blot[i];
                if (!b.On || !b.Top || b.Dice > .3f || b.R < 3) continue;
                ref var d = ref _w.Drops[i];
                if (d.Fire > 0 || d.Foam > 0) continue;
                _wet.Add(_disc, (b.X + b.X2) * .5f - 1, (b.Y + b.Y2) * .5f + b.R * .42f, b.Deg, 5.2f - 6 * b.Dice, 1.9f, d.Kind == Liquid.Acid ? AcidGlint : OilGlint);
            }

            for (int i = 0; i < n; i++)
            {
                ref var b = ref _blot[i]; ref var d = ref _w.Drops[i];
                if (!b.On || !b.Top || d.Fire <= 0 || burning > 90 && b.Dice < .4f) continue;
                float k = (17 + 21 * b.Dice) * (.5f + .5f * Mathf.Sqrt(d.Left)) * (.25f + .75f * _heat[i]);
                if (d.On == World.InAir && d.Speed2 > 9) _fire.Add(_flame[(int)(t * 14 + b.Dice * 40) & 3], b.X, b.Y, Mathf.Atan2(-d.VY, -d.VX) * Mathf.Rad2Deg - 90, k * .8f, k * 1.25f, White);
                else Flame(b.X, b.Y - 4, k, t, b.Dice);
            }
            if (burning > 0)
            {
                _soot = Mathf.Min(3, _soot + dt * Mathf.Min(26, 2 + burning * .35f));
                for (int tries = 0; _soot >= 1 && tries < 40; tries++)
                {
                    int i = UnityEngine.Random.Range(0, n);
                    if (!_blot[i].On || !_blot[i].Top || _w.Drops[i].Fire <= 0) continue;
                    _soot--;
                    _vfx.Smoke(_blot[i].X, _blot[i].Y + 16, UnityEngine.Random.Range(20f, 38f), UnityEngine.Random.Range(-12, 12), UnityEngine.Random.Range(80, 130), UnityEngine.Random.Range(1.2f, 2.1f));
                    if (UnityEngine.Random.value < .3f) _vfx.Embers(_blot[i].X, _blot[i].Y + 12, 1, 8, 110, 7);
                }
            }

            // Acid bubbles and smokes, also where it has only wetted something.
            _bub += dt;
            if (_bub < .07f) return;
            _bub = 0;
            foreach (var b in _w.Blocks)
                if (!b.Broken && b.Acid > .12f && UnityEngine.Random.value < .22f)
                {
                    b.World(UnityEngine.Random.Range(0, b.Verts.Length), out float vx, out float vy);
                    float u = UnityEngine.Random.value, x = Mathf.Lerp(b.X, vx, u), y = Mathf.Lerp(b.Y, vy, u);
                    _vfx.Puff(x, y, 6 + 6 * b.Acid, UnityEngine.Random.value < .5f ? AcidC : Steam, 0, 38, .6f, Vfx.Mid);
                }
            for (int k = Mathf.Min(5, 1 + acid / 14); k > 0 && acid > 0; k--)
            {
                int i = UnityEngine.Random.Range(0, n);
                if (!_blot[i].On || !_blot[i].Top || _w.Drops[i].Kind != Liquid.Acid || _w.Drops[i].On == World.InAir) continue;
                if (UnityEngine.Random.value < .7f) _vfx.Stamp(_bubble, _blot[i].X + UnityEngine.Random.Range(-3, 3), _blot[i].Y + 4, 0, UnityEngine.Random.Range(2f, 3.4f), .26f, AcidLight, Vfx.Mid, 1.8f, 0, 12);
                else _vfx.Puff(_blot[i].X, _blot[i].Y + 5, 8, UnityEngine.Random.value < .5f ? AcidC : Steam, 0, 30, .6f, Vfx.Mid);
            }
        }

        /// <summary>Puts some of the drops together into one shape: 0 all oil, 1 what burns of it, 2 what foam covers of it, 3 acid.</summary>
        void Gather(int n, float cell, int what)
        {
            _slick.Clear(cell);
            for (int i = 0; i < n; i++)
            {
                ref var b = ref _blot[i];
                if (!b.On) continue;
                ref var d = ref _w.Drops[i];
                bool of = what switch { 0 => d.Kind == Liquid.Oil, 1 => d.Fire > 0 && b.Top, 2 => d.Foam > 0 && b.Top, _ => d.Kind == Liquid.Acid };
                if (of) _slick.Add(b.X, b.Y, b.R, b.X2, b.Y2, b.R2);
            }
            _slick.Close();
        }

        /// <summary>Moles black with oil drip; those that have caught fire are torches.</summary>
        void Smeared(float dt, float t)
        {
            foreach (var m in _w.Moles)
            {
                if (!m.Alive || m.Drowned || m.X < View.xMin - 40 || m.X > View.xMax + 40) continue;
                if (m.Blaze > 0)
                {
                    float end = Mathf.Clamp01(m.Blaze / .8f);
                    for (int j = 0; j < 7; j++)
                    {
                        float h = Hash(m.Id * 31 + j * 17);
                        Flame(m.X + (h - .5f) * (j < 5 ? 26 : 14), m.Y - 3 + j * 7.6f, (15 + 13 * h) * end, t + j * .37f, h);
                    }
                    if (UnityEngine.Random.value < dt * 11) _vfx.Smoke(m.X + UnityEngine.Random.Range(-8, 8), m.Y + 58, UnityEngine.Random.Range(16f, 26f), 0, 95, 1.2f);
                    if (UnityEngine.Random.value < dt * 9) _vfx.Embers(m.X, m.Y + 34, 1, 16, 90, 7);
                }
                else if (m.Oil > .12f && UnityEngine.Random.value < dt * 3.2f * m.Oil) _vfx.Drip(m.X + UnityEngine.Random.Range(-10, 10), m.Y + UnityEngine.Random.Range(12, 34), 7, OilBody);
            }
        }
    }
}
