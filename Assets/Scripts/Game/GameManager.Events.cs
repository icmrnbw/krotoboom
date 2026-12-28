using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>What has just happened in the simulation becomes effects, sounds, words and numbers.</summary>
    public sealed partial class GameManager
    {
        static readonly Color SteamC = Comic.Hex("e6dcc4"), AcidC = Comic.Hex("a6e03f"), DustC = Comic.Hex("b59a78"), RayC = Comic.Hex("5fe0e6"), VoltC = Comic.Hex("8fd0ff");
        Vector2 _lastBlast; float _lastBlastTime = -100;

        /// <summary>Hits on one mole that come close together are shown as one number.</summary>
        sealed class HurtSum { public int Sum; public float First, Last; public Harm By; }
        readonly Dictionary<Mole, HurtSum> _hurt = new Dictionary<Mole, HurtSum>();

        /// <summary>Something worth looking at happened here.</summary>
        void Seen(float x, float y) { _lastBlast = new Vector2(x, y); _lastBlastTime = Time.time; }
        /// <summary>Something smaller: looked at if nothing better has just happened.</summary>
        void Noticed(float x, float y) { if (_shotFired && Time.time - _lastBlastTime > .6f) Seen(x, y); }

        Vector2 _watch; float _watchUntil;
        /// <summary>Something to look at in the middle of a turn. Whoever walks, aims or moves the map goes on at once.</summary>
        void Watch(float x, float y, float seconds) { _watch = new Vector2(x, y); _watchUntil = Time.time + seconds; _movedAt = _watchUntil; _followUser = false; }
        /// <summary>Where a ray ended, unless it went off into the sky.</summary>
        void SeenHit(Vector2 e, Vector2 d) { if (_world.SolidAt(e.x + d.x * 8, e.y + d.y * 8) || _world.Moles.Exists(m => m.Alive && Mathf.Abs(m.X - e.x) < 40 && Mathf.Abs(m.CenterY - e.y) < 50)) Seen(e.x, e.y); }

        /// <summary>Colour of whatever flies up when something hits this place.</summary>
        Color DirtAt(float x, float y)
        {
            byte t = Mat.Type(_world.Mask.Get((int)x, (int)y));
            if (t == Mat.Dirt) return _map.Sky ? Comic.Hex("a08d7c") : Color.Lerp(Comic.Mud, Color.white, .12f) * _scenery.Now.Mud;
            if (t == Mat.Stone) return Comic.Hex("8d867a");
            Block near = null; float best = 60 * 60;
            foreach (var b in _world.Blocks)
            {
                if (b.Broken || b.IsFoam || b.Pic == "wire") continue;
                float d = (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y) - b.Radius * b.Radius * .5f;
                if (d < best) { best = d; near = b; }
            }
            return near != null ? BlocksView.Bits(near.Mat) : DustC;
        }

        void ConsumeEvents()
        {
            var w = _world;
            foreach (var m in w.Built) Assembled(m);                   // first of all: he must have a body before anything happens to him
            w.Built.Clear();
            foreach (var e in w.Explosions)
            {
                Seen(e.X, e.Y);
                _vfx.Explosion(e.X, e.Y, e.Radius, DirtAt(e.X, e.Y - e.Radius * .8f - 4), e.Radius > 30 || !w.Raining || Random.value < .22f);
                _scenery.Blast(e.X, e.Y, e.Radius);
                Sound.At(e.Radius < 45 ? "explosion_small" : e.Radius < 120 ? "explosion" : "explosion_big", new Vector2(e.X, e.Y), 1f, .1f, .06f); Sound.Duck(e.Radius < 45 ? .75f : e.Radius < 120 ? .5f : .3f, e.Radius < 120 ? .35f : .9f);
                _light.Flash(new Vector2(e.X, e.Y), e.Radius * 3.4f + 90f, new Color(1f, .74f, .38f), .7f, 1.5f);
                if (e.Radius >= 40) Sound.Vibrate((int)Mathf.Clamp(e.Radius * .6f, 25, 160), Mathf.Clamp(e.Radius / 160f, .25f, 1f));
                if (e.Radius >= 90) { SlowMo(e.Radius >= 200 ? .55f : .22f); _hud.Flash(e.Radius >= 200 ? .7f : .3f); }
            }
            w.Explosions.Clear();

            foreach (var d in w.Damages)
            {
                var m = w.Moles[d.MoleId];
                if (!_hurt.TryGetValue(m, out var s)) _hurt[m] = s = new HurtSum { First = Time.time };
                s.Sum += d.Amount; s.Last = Time.time; s.By = d.By;
                float front = _lastBlastTime > Time.time - .3f ? (_lastBlast.x - m.X) * m.Facing : m.VX * m.Facing > 0 ? -1 : 1;
                if (d.Amount >= 2) { _views[m].Hurt(d.Amount, front); Sound.At(m.Iron ? "iron_hurt" : "hurt", new Vector2(m.X, m.Y), .7f, .15f, .25f); }
                if (m.Iron && d.By == Harm.Acid && Random.value < .5f) { _vfx.Puff(m.X + Random.Range(-9f, 9f), m.Y + Random.Range(10f, 46f), 15, AcidC, 0, 40, .6f, Vfx.Mid); Sound.At("hiss", new Vector2(m.X, m.Y + 30), .5f, .15f, .2f); }
                if (d.Amount >= 40) SlowMo(.35f);
                Noticed(m.X, m.Y + 40);
                if (_active != null && m.Team != _active.Team) { _hurtFoes += d.Amount; if (_active.Alive && d.Amount >= 5) _views[_active].Rig.Cheer(); }
                else if (m.Team == _team) _hurtFriends += d.Amount;
            }
            w.Damages.Clear();

            foreach (var s in w.Splashes)
            {
                if (_map.Sky) { _vfx.IntoTheClouds(s.X, s.Size); if (s.Size >= 1) Sound.At("falling", new Vector2(s.X, w.WaterLevel), .55f + .1f * s.Size, .1f, .5f); continue; }
                _vfx.Splash(s.X, s.Size); Sound.At("splash", new Vector2(s.X, w.WaterLevel), .5f + .4f * s.Size, .1f, .06f);
                if (s.Size >= 1) _vfx.Word("plyuh", s.X, w.WaterLevel + 60 + 20 * s.Size, 26 + 8 * s.Size, s.Size >= 2 ? 2 : 1);
            }
            w.Splashes.Clear();

            foreach (var f in w.NewIslands)
                if (f.Done) _vfx.Chunks(f.X, f.Y, Mathf.Min(12, f.Island.Count / 9 + 2), DirtAt(f.X, f.Y), 120, 8, 8); // tiny crumbs
                else _ground.AddLump(f);
            w.NewIslands.Clear();
            foreach (var f in w.LandedIslands)
            {
                _vfx.Thud(f.X, f.Y - f.Radius * .5f, Mathf.Min(300f, f.Radius * 1.5f), DustC, f.Island.Count > 3000 ? .35f : .1f);
                Sound.At("thud", new Vector2(f.X, f.Y), Mathf.Clamp01(.3f + f.Island.Count / 6000f), .1f, .08f);
            }
            w.LandedIslands.Clear();

            foreach (var b in w.Breaks) Broken(b);
            w.Breaks.Clear();
            foreach (var f in w.Finds) Found(f);
            w.Finds.Clear();
            foreach (var q in w.Twangs) Twanged(q);
            w.Twangs.Clear();
            foreach (var h in w.Hooks) Hooked(h);
            w.Hooks.Clear();
            foreach (var k in w.Knocks) Batted(k);
            w.Knocks.Clear();
            foreach (var f in w.Frays) { _vfx.Sparks(f.X, f.Y, 3, 210, 10); Sound.At("fray", new Vector2(f.X, f.Y), .5f, .18f, .16f); }
            w.Frays.Clear();

            foreach (var l in w.Lightnings)
            {
                _weather.Lightning(l.X, l.Y);
                Sound.At("thunder", new Vector2(l.X, l.Y), 1f, .1f, .5f);
                _light.Flash(new Vector2(l.X, l.Y), 900f, new Color(.85f, .9f, 1f), .35f, 1.5f);
                _vfx.Shake = Mathf.Max(_vfx.Shake, .8f); _vfx.Word("trah", l.X, l.Y + 70, 60, 4);
                Seen(l.X, l.Y);
            }
            w.Lightnings.Clear();

            foreach (var b in w.Beams) Beamed(b);
            w.Beams.Clear();
            foreach (var a in w.Arcs)
            {
                var pts = new Vector2[a.Points.Length];
                for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(a.Points[i].x, a.Points[i].y);
                if (_active != null) pts[0] = _views[_active].Muzzle;
                _vfx.Arc(pts, 5, Color.white, VoltC, .5f);
                for (int i = 1; i < pts.Length; i++) { _vfx.Sparks(pts[i].x, pts[i].y, 12, 340, 13, 0, 3.2f, VoltC); _light.Flash(pts[i], 170, VoltC, .5f, 1.3f); SeenHit(pts[i], (pts[i] - pts[i - 1]).normalized); }
                _vfx.Word("bzzz", pts[pts.Length - 1].x, pts[pts.Length - 1].y + 60, 46, 2);
            }
            w.Arcs.Clear();

            foreach (var s in w.Shots) Shot(s);
            w.Shots.Clear();
            foreach (var s in w.Spits) Spat(s);
            w.Spits.Clear();
            foreach (var g in w.MarshBangs)
            {
                for (int i = 0; i < 6; i++) _vfx.Puff(g.X + Random.Range(-.6f, .6f) * g.R, g.Y + Random.Range(-.4f, .5f) * g.R, g.R * Random.Range(.4f, .7f), i % 2 == 0 ? LavaC : MarshC, Random.Range(-60, 60), Random.Range(20, 90), .5f, Vfx.Front);
                Sound.At("flame", new Vector2(g.X, g.Y), 1f, .1f, .05f);
            }
            w.MarshBangs.Clear();
            foreach (var n in w.NukeBeats) Great(n);
            w.NukeBeats.Clear();

            foreach (var d in w.Digs) { _vfx.Dirt(d.X, d.Y, DirtAt(d.X, d.Y - 14)); Sound.At("dig", new Vector2(d.X, d.Y), .6f, .15f, .22f); }
            w.Digs.Clear();
            foreach (var p in w.Bounces)
            {
                float v = Mathf.Sqrt(p.VX * p.VX + p.VY * p.VY);
                bool iron = p.Type is WeaponType.Cannonball or WeaponType.MegaBomb;
                Sound.At(iron ? "clang" : "bounce", new Vector2(p.X, p.Y), Mathf.Clamp01(.25f + v / 700f), .15f, .06f);
                _vfx.Puff(p.X, p.Y - 5, iron ? 20 : 11, DustC, 0, 14, .4f);
                if (iron && v > 200) { _vfx.Sparks(p.X, p.Y - 6, 5, 240, 11); _vfx.Shake = Mathf.Max(_vfx.Shake, .14f); }
            }
            w.Bounces.Clear();
            foreach (var n in w.Beeps) { Sound.At("beep", new Vector2(n.X, n.Y), .8f, 0, .02f); _vfx.Ring(n.X, n.Y + 8, 10, 60, .35f, Comic.Red, Vfx.Mid); }
            w.Beeps.Clear();
            foreach (var b in w.NewBlocks) { _blocks.Add(b); if (b.IsFoam) Sound.At("foam_pop", new Vector2(b.X, b.Y), .35f, .25f, .07f); }
            w.NewBlocks.Clear();
            foreach (var t in w.Teleports) Teleported(t);
            w.Teleports.Clear();
            foreach (var a in w.AcidHits) { Noticed(a.X, a.Y); if (Random.value < .5f) _vfx.Puff(a.X, a.Y + 3, 12, AcidC, 0, 36, .5f, Vfx.Mid); Sound.At("hiss", new Vector2(a.X, a.Y), .35f, .15f, .18f); }
            w.AcidHits.Clear();
            Splashes();
            foreach (var a in w.FoamHits) _vfx.Puff(a.X + Random.Range(-6f, 6f), a.Y + Random.Range(-3f, 6f), Random.Range(16f, 30f), SteamC, 0, 12, Random.Range(.6f, 1.2f), Vfx.Mid, .4f);
            w.FoamHits.Clear();
            foreach (var a in w.FoamPuffs) _vfx.Puff(a.X, a.Y, 15, BlocksView.Bits(Mat.Foam), 0, 10, .45f, Vfx.Mid);
            w.FoamPuffs.Clear();

            if (!w.Dirty.IsEmpty) { _scenery.GroundGone(w.Dirty, _vfx); _ground.Redraw(w.Dirty); w.Dirty = DirtyRect.Empty; }
            foreach (var (p, lamp) in _scenery.Lost)
                if (lamp) { _vfx.Shards(p.x, p.y, 5, Comic.Cream, 170, 8); Sound.At("break_glass", p, .22f, .1f, .12f); }
                else { _vfx.Splinters(p.x, p.y + 20, 4, Comic.Hex("6a5138"), 200, 16); _vfx.Puff(p.x, p.y + 10, 24, DustC); }
            _scenery.Lost.Clear();
        }

        /// <summary>Acid and oil splash, oil gushes and catches fire, and so do those who are covered with it.</summary>
        void Splashes()
        {
            var w = _world;
            foreach (var s in w.Splats)
            {
                var at = new Vector2(s.X, s.Y); Noticed(s.X, s.Y);
                bool acid = s.Kind == Liquid.Acid;
                Sound.At("splat", at, Mathf.Clamp(.12f + s.Hard * .05f, .15f, .6f), .2f, .07f);
                if (acid) Sound.At("hiss", at, .3f, .15f, .22f);
                if (Random.value < .3f) _vfx.Drops(s.X, s.Y + 3, 2, 30 + s.Hard * 14, acid ? AcidC : OilC);
                if (acid && Random.value < .22f) _vfx.Puff(s.X, s.Y + 4, 13, AcidC, 0, 36, .5f, Vfx.Mid);
            }
            w.Splats.Clear();
            foreach (var g in w.Gushers)
            {
                Seen(g.VentX, g.VentY + 90); _followUser = false;
                Sound.At("gush", new Vector2(g.VentX, g.VentY), 1f, .05f, .5f); Sound.Vibrate(220, .6f); _vfx.Shake = Mathf.Max(_vfx.Shake, .6f);
                _vfx.Word("bulk", g.VentX, g.VentY + 150, 62, 4, 1.3f); Remark(g.VentX, g.VentY, Mood.Oil, 1.4f);
            }
            w.Gushers.Clear();
            foreach (var o in w.OilLit)
            {
                Noticed(o.X, o.Y); Sound.At("ignite", new Vector2(o.X, o.Y), .8f, .12f, .3f);
                if (Random.value < .5f) _vfx.Flames(o.X, o.Y + 6, 1, 26, 5);
                if (Random.value < .2f) _light.Flash(new Vector2(o.X, o.Y + 10), 170, FireC, .4f, 1.2f);
            }
            w.OilLit.Clear();
            foreach (var m in w.Torches)
            {
                Seen(m.X, m.Y + 40); Sound.At("ignite", new Vector2(m.X, m.Y + 30), 1f, .08f, .1f);
                _vfx.Flames(m.X, m.Y + 26, 8, 34, 14); _vfx.Word("vuh", m.X, m.Y + 86, 42, 2); _light.Flash(new Vector2(m.X, m.Y + 30), 240, FireC, .5f, 1.5f);
            }
            w.Torches.Clear();
        }
        static readonly Color OilC = Comic.Hex("1d1822");

        static readonly Color LavaC = Comic.Hex("ff8a2a"), MarshC = Comic.Hex("9ccf5a");

        /// <summary>The place takes its turn: a band with its name, a sound, and a look at where it begins.</summary>
        void PlaceSays(DayEvent e, string say)
        {
            _hud.Announce(say, e switch { DayEvent.Eruption or DayEvent.Meteors or DayEvent.Doom => LavaC, DayEvent.Flood => Comic.Hex("8fc7d6"), DayEvent.MarshGas => MarshC, _ => Comic.Yellow });
            _followUser = false;
            switch (e)
            {
                case DayEvent.Eruption: Sound.Ui("eruption"); Sound.Vibrate(300, .7f); _vfx.Shake = 1; Seen(_map.CraterX, _map.CraterY + 60); break;
                case DayEvent.Meteors: Sound.Ui("meteor", .8f); break;
                case DayEvent.Doom: Sound.Ui("eruption", .8f); Sound.Vibrate(200, .6f); _vfx.Shake = .6f; break;
                case DayEvent.Flood: Sound.Ui("flood", .9f); Seen(_at.x, _world.WaterY + 90); break;   // look at the water rising
                case DayEvent.MarshGas:
                    Sound.Ui("marsh", .9f);
                    var gas = _world.GasClouds.FindLast(g => g.Marsh); if (gas != null) Seen(gas.X, gas.Y + 50);
                    break;
                case DayEvent.Kegs: Sound.Ui("plane", .6f); break;
            }
        }

        bool _moonDied, _lightDue;     // what has burned out; a new one is ready and waits until everybody can see it

        /// <summary>The great bomb, step by step.</summary>
        void Great(NukeEvent n)
        {
            switch (n.Beat)
            {
                case NukeBeat.Blast:
                    _nuke.Blast(n.X, n.Y); _weather.Set(WeatherKind.Clear); _followUser = false;
                    _hud.Flash(.92f); SlowMo(.55f); Sound.Ui("nuke"); Sound.Duck(.06f, 4.2f); Sound.Vibrate(400, 1f);
                    break;
                case NukeBeat.Wave: Sound.Vibrate(260, .7f); break;
                case NukeBeat.SunOut:
                    _nuke.SunGoes(); Sound.Ui("sun_out"); Sound.Duck(.1f, 2.4f); _moonDied = _night > .5f; _lightDue = false;
                    Remark(_at.x, _at.y, Mood.Dark, 3.2f);
                    _vfx.Later(.5f, () => _hud.Announce(_map.Space ? "ЗЕМЛЮ ОТКЛЮЧИЛИ" : _moonDied ? "ЛУНА ПЕРЕГОРЕЛА" : "СОЛНЦЕ ПЕРЕГОРЕЛО", LavaC, -190));       // below the skull
                    break;
                case NukeBeat.SunBack: _lightDue = true; break;
            }
        }

        /// <summary>Lava bombs and meteors set off.</summary>
        void Spat(ShotEvent s)
        {
            var at = new Vector2(s.X, s.Y);
            if (s.Type == WeaponType.Cinder) { Sound.At("meteor", at, .42f, .2f, .3f); return; }
            if (s.Type == WeaponType.Meteor) { Sound.At("meteor", at, .7f, .12f, .25f); return; }
            Sound.At("mortar", at, 1f, .1f, .08f);
            _vfx.Muzzle(s.X, s.Y, s.Angle * Mathf.Rad2Deg, 2.2f); _vfx.Sparks(s.X, s.Y, 14, 520, 18, s.Angle, .9f, LavaC); _vfx.Smoke(s.X, s.Y + 20, 60, 0, 90, 1.6f);
            _light.Flash(at, 420, LavaC, .5f, 1.6f); _vfx.Shake = Mathf.Max(_vfx.Shake, .35f);
        }

        /// <summary>What one cable has taken in quick succession: a burst makes one label.</summary>
        sealed class TwangSum { public float Took, Left, First, Last; public Vector2 At; }
        readonly Dictionary<Rope, TwangSum> _twangs = new Dictionary<Rope, TwangSum>();
        readonly Dictionary<Rope, float> _ropeTold = new Dictionary<Rope, float>();     // the strength that was written there last
        float _cableHit = -9;

        /// <summary>A cable or a chain has been hit: it rings, and strands of a cable fly off.</summary>
        void Twanged(TwangEvent q)
        {
            var at = new Vector2(q.X, q.Y); bool chain = q.Rope.Links[0].Thin; Noticed(q.X, q.Y);
            Sound.At(chain ? "rattle" : "twang", at, q.Brushed ? .6f : Mathf.Clamp(.4f + 1.5f * q.Took, .4f, 1f), .1f, .07f);
            _vfx.Sparks(q.X, q.Y, 3 + (int)(16 * q.Took), 330, 13);
            if (chain) return;
            _cableHit = Time.time;
            _vfx.Splinters(q.X, q.Y, 1 + (int)(7 * q.Took), BlocksView.Bits(Mat.Steel), 250, 15);
            if (!_twangs.TryGetValue(q.Rope, out var s)) _twangs[q.Rope] = s = new TwangSum { First = Time.time };
            s.Took += q.Took; s.Left = q.Left; s.Last = Time.time; s.At = at;
        }

        /// <summary>
        /// How much strength a cable has left: once the blows that belong together are over, and again and again while acid
        /// or a heavy load wears it down. One that has parted says so itself.
        /// </summary>
        void CountTwangs()
        {
            for (int i = 0; i < _world.Ropes.Count; i++)
            {
                var r = _world.Ropes[i]; bool hit = _twangs.TryGetValue(r, out var q); var link = r.Links[0];
                if (r.Cut || link.Thin) { if (hit) _twangs.Remove(r); continue; }
                if (hit && Time.time - q.Last < .24f && Time.time - q.First < 1.6f) continue;
                float left = r.Left; if (!_ropeTold.TryGetValue(r, out float told)) told = 1;
                if (hit) _twangs.Remove(r);
                if (told - left < (hit ? .03f : .2f)) continue;
                foreach (var b in r.Links) if (b.Acid > link.Acid || b.Acid == link.Acid && b.Pull > link.Pull) link = b;
                var at = hit ? q.At : new Vector2(link.X, link.Y); _ropeTold[r] = left;
                _hud.Popup($"ТРОС {Mathf.CeilToInt(left * 100)}%", new Vector3(at.x, at.y - 62, 0), Color.Lerp(Comic.Hex("ff6a4a"), Comic.Yellow, left * 1.25f), 50);
                if (hit && q.Took >= .12f) _vfx.Word("dzyn", at.x, OverHeads(at.x, at.y, 60), 38, 2);
            }
        }

        /// <summary>The height for a word above a place: over the name of whoever stands there, not across the face.</summary>
        float OverHeads(float x, float y, float up)
        {
            foreach (var m in _world.Moles) if (m.Alive && Mathf.Abs(m.X - x) < 74 && m.Y > y - 60 && m.Y < y + up + 16) up = Mathf.Max(up, m.Y - y + 124);
            return y + up;
        }

        void Broken(BreakEvent b)
        {
            var at = new Vector2(b.X, b.Y); var c = BlocksView.Bits(b.Mat); float r = Mathf.Sqrt(b.Size);
            if (b.Pic is "cable" or "wire")
            {
                Seen(b.X, b.Y - (b.Pic == "wire" ? 0 : 120)); _vfx.Sparks(b.X, b.Y, 18, 420, 17); _vfx.Splinters(b.X, b.Y, 4, c, 260, 16); _vfx.Word("tren", b.X, OverHeads(b.X, b.Y, 44), 46, 3); _hud.Unsay("ТРОС");
                _light.Flash(at, 210, new Color(1f, .8f, .45f), .25f, 1.3f); _vfx.Shake = Mathf.Max(_vfx.Shake, .4f); Sound.At("snap", at, 1f, .08f, .1f); Sound.Vibrate(60, .6f);
                return;
            }
            if (b.Pic == "crate") { Uncrated(at); return; }
            if (b.Pic == "chain")
            {
                Seen(b.X, b.Y - 120); _vfx.Sparks(b.X, b.Y, 10, 320, 14); _vfx.Chunks(b.X, b.Y, 5, c, 240, 8, 12); _vfx.Word("tren", b.X, b.Y + 40, 38, 2);
                Sound.At("snap", at, .75f, .08f, .1f, 1.35f); Sound.At("rattle", at, .9f, .1f, .07f);
                return;
            }
            string sound = b.Mat switch { Mat.Glass => "break_glass", Mat.Ice => "break_ice", Mat.Keg => "break_wood", Mat.Steel => "break_metal", Mat.Wood or Mat.Stairs or Mat.Straw => "break_wood", Mat.Foam => "foam_pop", _ => "break_stone" };
            Sound.At(sound, at, Mathf.Clamp(.45f + r / 120f, .4f, .95f), .12f, .08f);
            if (b.Size > 900) Noticed(b.X, b.Y);
            switch (b.Mat)
            {
                case Mat.Glass:
                    _vfx.Shards(b.X, b.Y, Mathf.Clamp((int)(b.Size / 45), 6, 18), c, 290, 13);
                    if (b.Size > 900) _vfx.Word("dzyn", b.X, b.Y + 46, 38);
                    break;
                case Mat.Ice:
                    _vfx.Shards(b.X, b.Y, Mathf.Clamp((int)(b.Size / 90), 8, 22), c, 300, 20); _vfx.Chunks(b.X, b.Y, Mathf.Clamp((int)(b.Size / 400), 3, 10), c, 220, 15, r * .3f); _vfx.Puff(b.X, b.Y, Mathf.Clamp(r, 24, 70), Color.white, 0, 20, .7f);
                    if (b.Size > 1500) _vfx.Word("hryas", b.X, b.Y + 50, 42);
                    break;
                case Mat.Keg:
                    _vfx.Splinters(b.X, b.Y, 8, c, 380, 20);
                    break;
                case Mat.Wood or Mat.Stairs or Mat.Straw:
                    _vfx.Splinters(b.X, b.Y, Mathf.Clamp((int)(b.Size / 150), 4, 14), c, 270, Mathf.Clamp(r * .5f, 12, 34)); _vfx.Puff(b.X, b.Y, Mathf.Clamp(r, 20, 60), DustC);
                    if (b.Size > 2200 && Random.value < .5f) _vfx.Word("hryas", b.X, b.Y + 50, 40);
                    break;
                case Mat.Foam:
                    _vfx.Puff(b.X, b.Y, 24, c, 0, 14, .5f, Vfx.Mid); _vfx.Chunks(b.X, b.Y, 3, c, 120, 7, 8);
                    break;
                default:
                    _vfx.Chunks(b.X, b.Y, Mathf.Clamp((int)(b.Size / 170), 4, 16), c, 240, Mathf.Clamp(r * .34f, 8, 26), r * .3f);
                    for (int i = 0; i < Mathf.Clamp(b.Size / 1800f, 1, 5); i++) _vfx.Puff(b.X + Random.Range(-.4f, .4f) * r, b.Y + Random.Range(-.3f, .3f) * r, Mathf.Clamp(r * .8f, 24, 80), Color.Lerp(c, Comic.Cream, .3f), Random.Range(-40, 40), Random.Range(0, 40), .9f);
                    if (b.Mat == Mat.Steel) _vfx.Sparks(b.X, b.Y, 8, 300, 13);
                    else if (b.Size > 2600 && Random.value < .5f) _vfx.Word("hryas", b.X, b.Y + 50, 42);
                    break;
            }
        }

        void Beamed(BeamEvent b)
        {
            Vector2 a = new Vector2(b.X0, b.Y0), e = new Vector2(b.X1, b.Y1), d = (e - a).normalized;
            if (b.Orbital)
            {
                _vfx.Beam(new Vector2(a.x, _vfx.View.yMax + 200), e, 26f, Color.white, Comic.Hex("ff7a3a"), .5f);
                Sound.Vibrate(90, .8f); _vfx.Shake = 1; _hud.Flash(.4f); _vfx.Word("babah", e.x, e.y + 90, 90, 4);
                for (float y = e.y; y < e.y + 1200; y += 110) _light.Flash(new Vector2(e.x, y), 190f, new Color(1f, .55f, .35f), .6f, 1.3f);
                Seen(e.x, e.y); return;
            }
            var v = _active != null ? _views[_active] : null;
            if (v != null && v.Rig.WeaponOut && (v.Muzzle - a).magnitude < 70) a = v.Muzzle;
            float len = (e - a).magnitude;
            if (b.Type == WeaponType.Blaster)
            {
                _vfx.Beam(a, e, 8f, Color.white, RayC, .3f);
                for (float q = 0; q <= Mathf.Min(len, 1800); q += 90f) _light.Flash(a + d * q, 90f, RayC, .5f, 1.1f);
                _vfx.Sparks(e.x, e.y, 16, 380, 15, 0, 3.2f, RayC); _vfx.Word("vzhuh", a.x + d.x * 90, a.y + 60, 40, 2);
                SeenHit(e, d); return;
            }
            float k = b.Type == WeaponType.AntiTank ? 3.4f : b.Type == WeaponType.Rifle ? 2.2f : 1.5f;
            _vfx.Beam(a, e, k, Comic.Cream, Comic.Orange, b.Type == WeaponType.AntiTank ? .16f : .075f);
            bool hit = e.x > 0 && e.x < _world.Mask.Width && (b.Type != WeaponType.Shotgun || len < 395) && len < 2500;
            if (hit)
            {
                _vfx.Sparks(e.x, e.y, (int)(3 * k), 260, 11, Mathf.Atan2(-d.y, -d.x), 1f); _vfx.Puff(e.x - d.x * 4, e.y - d.y * 4, 9 + 6 * k, DustC, -d.x * 50, -d.y * 50 + 20, .45f);
                if (Random.value < .4f) Sound.At("ricochet", e, .4f, .2f, .12f);
            }
            if (b.Type != WeaponType.Shotgun) SeenHit(e, d);
        }

        void Teleported(BeamEvent t)
        {
            void Pop(float x, float y, bool there)
            {
                _vfx.Ring(x, y, there ? 20 : 110, there ? 130 : 14, .4f, RayC, Vfx.Front); _vfx.Lines(x, y, there ? 40 : 120, there ? 130 : 20, .22f, Comic.Cream);
                _vfx.Sparks(x, y, 18, 320, 14, 0, 3.2f, RayC); _vfx.Stamp(Comic.Get("disc"), x, y, 0, 62, .07f, Color.white, Vfx.Front, .3f);
                _light.Flash(new Vector2(x, y), 170, RayC, .6f, 1.4f);
            }
            Pop(t.X0, t.Y0 + 12, false); Pop(t.X1, t.Y1 + 12, true);
            _vfx.Word("vzhuh", t.X1, t.Y1 + 80, 48, 3); Sound.At("teleport", new Vector2(t.X1, t.Y1), 1f, .03f);
            Seen(t.X1, t.Y1); _followUser = false;
        }

        void Shot(ShotEvent s)
        {
            var m = _world.Moles[s.MoleId]; var v = _views[m];
            float deg = s.Angle * Mathf.Rad2Deg; var d = new Vector2(Mathf.Cos(s.Angle), Mathf.Sin(s.Angle));
            var at = new Vector2(s.X, s.Y); var z = v.Rig.WeaponOut && (v.Muzzle - at).magnitude < 70 ? v.Muzzle : at;
            v.Rig.Shot(s.Type);
            void Bang(string sound, float k, float shake, float vol = 1, float gap = .03f)
            {
                if (k > 0) { _vfx.Muzzle(z.x, z.y, deg, k); _light.Flash(z, 130 * k, new Color(1f, .8f, .45f), .12f, 1.2f); }
                if (shake > 0) _vfx.Shake = Mathf.Max(_vfx.Shake, shake);
                Sound.At(sound, z, vol, .07f, gap);
            }
            bool first = Time.time - _burstWas > .4f; _burstWas = Time.time;
            switch (s.Type)
            {
                case WeaponType.Rocket or WeaponType.Homing or WeaponType.Drill or WeaponType.MegaBomb or WeaponType.Nuke or WeaponType.Salvo:
                {
                    bool great = s.Type == WeaponType.Nuke;
                    float k = s.Type == WeaponType.MegaBomb || great ? 1.6f : s.Type == WeaponType.Salvo ? .7f : 1f;
                    Bang(s.Type == WeaponType.Salvo ? "katyusha" : s.Type == WeaponType.MegaBomb || great ? "launch_big" : "launch", k, .16f * k, s.Type == WeaponType.Salvo ? .6f : .9f);
                    if (great) { _nuke.Rises(s.X + d.x / Mathf.Max(.3f, d.y) * (_world.High - s.Y)); Sound.Ui("siren", .8f); Sound.Duck(.35f, 2f); }
                    for (int i = 0; i < 4 * k; i++) _vfx.Smoke(z.x - d.x * (52 + i * 7), z.y - d.y * (52 + i * 7), 17 * k + i * 2, -d.x * (110 - i * 14), -d.y * 100 + 16, .8f);
                    break;
                }
                case WeaponType.Mortar: Bang("mortar", .9f, .2f); _vfx.Smoke(z.x, z.y + 8, 20, d.x * 40, 60, .9f); break;
                case WeaponType.Cannonball: Bang("cannon", 1.5f, .35f); for (int i = 0; i < 5; i++) _vfx.Smoke(z.x + d.x * i * 9, z.y + d.y * i * 9, 22, d.x * (120 - i * 16), d.y * 90 + 20, 1f); break;
                case WeaponType.Harpoon: Bang("harpoon", 0, .1f); _vfx.Puff(z.x, z.y, 22, SteamC, d.x * 60, d.y * 60, .5f); break;
                case WeaponType.Grapnel:
                    Bang("hook_shot", .7f, .24f); _vfx.Word("vzhuh", z.x + d.x * 80, z.y + 62, 40, 2);
                    for (int i = 0; i < 4; i++) _vfx.Puff(z.x - d.x * i * 6, z.y - d.y * i * 6, 24 + 3 * i, SteamC, d.x * (130 - i * 30), d.y * (130 - i * 30) + 12, .6f);
                    break;
                case WeaponType.Rifle: Bang("rifle", .8f, .14f); break;
                case WeaponType.MachineGun: Bang("mg", .65f, .1f, .8f, .05f); _vfx.Chunks(z.x - d.x * 24, z.y + 3, 1, Comic.Hex("e0a83c"), 170, 6, 1); if (first) _vfx.Word("ratata", z.x + d.x * 60, z.y + 54, 36, 2, 1.1f); break;
                case WeaponType.Shotgun: Bang("shotgun", 1.25f, .26f); break;
                case WeaponType.AntiTank: Bang("antitank", 1.7f, .45f); for (int i = 0; i < 4; i++) _vfx.Smoke(z.x - d.x * i * 8, z.y, 22, (i % 2 == 0 ? 60 : -60) * d.y + d.x * 60, (i % 2 == 0 ? 60 : -60) * d.x + 20, .8f); break;
                case WeaponType.Flamethrower: Sound.At("flame", z, .7f, .08f, .16f); if (Random.value < .5f) _light.Flash(z + d * 60, 150, new Color(1f, .6f, .25f), .25f, 1f); if (first) _vfx.Word("pshsh", z.x + d.x * 40, z.y + 60, 38, 2); break;
                case WeaponType.Blaster: Bang("blaster", 0, .16f); _vfx.Stamp(Comic.Get("disc"), z.x, z.y, 0, 30, .06f, RayC, Vfx.Front, .4f); break;
                case WeaponType.Tesla: Bang("tesla", 0, .3f); _vfx.Sparks(z.x, z.y, 8, 220, 12, 0, 3.2f, VoltC); break;
                case WeaponType.Club: _vfx.Slash(s.X - d.x * 8, s.Y, Mathf.Clamp(Mathf.DeltaAngle(0, d.x < 0 ? 180 - deg : deg), -40, 40) * (d.x < 0 ? -1 : 1), d.x < 0, 1.1f); Sound.At("whoosh", z, .9f); break;
                case WeaponType.FoamGun: Sound.At("foam", z, .6f, .1f, .14f); break;
                case WeaponType.Soda: Sound.At("soda", z, .6f, .1f, .14f); if (first) _vfx.Word("pshsh", z.x + d.x * 40, z.y + 60, 38, 2); break;
                case WeaponType.Dynamite or WeaponType.Mine: Sound.At("place", at, .8f); _vfx.Puff(at.x, m.Y + 2, 14, DustC); break;
                case WeaponType.Rat: Sound.At("rat", at, .9f); break;
                case WeaponType.Airstrike or WeaponType.Napalm or WeaponType.AcidRain: _shots.Fly(m.X < s.X ? 1 : -1); Sound.Ui("plane", .6f); break;
                case WeaponType.Barrage: Sound.Ui("howitzer", .9f); break;
                case WeaponType.Slab: Sound.Ui("crane", .8f); break;
                case WeaponType.Orbital: _shots.Satellite(s.X); Sound.Ui("orbital"); break;
                default: Sound.At("throw", at, .8f); break;
            }
        }
        float _burstWas = -9;
    }
}
