using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>The picture: moles, blocks, ground, sky, camera, daylight and the plates on top.</summary>
    public sealed partial class GameManager
    {
        Camera _cam;
        Transform _root;
        Hud _hud;
        Menu _menu;
        Vfx _vfx;
        BlocksView _blocks;
        GroundView _ground;
        ShotView _shots;
        WireView _wires;
        Scenery _scenery;
        Lighting _light;
        WeatherView _weather;
        NukeView _nuke;
        readonly Dictionary<Mole, MoleView> _views = new Dictionary<Mole, MoleView>();
        readonly Dictionary<Mole, float> _walked = new Dictionary<Mole, float>(), _hpShown = new Dictionary<Mole, float>();
        readonly List<(float x, float y)> _pred = new List<(float, float)>();
        readonly int[] _fullHp = new int[2];

        static readonly Dictionary<string, Palette> Looks = new Dictionary<string, Palette>
        {
            ["City"] = Palette.City, ["Powder"] = Palette.Powder, ["Sea"] = Palette.Sea, ["Swamp"] = Palette.Swamp, ["Hills"] = Palette.Hills, ["Iron"] = Palette.Iron, ["Frost"] = Palette.Frost, ["Blood"] = Palette.Blood, ["Moon"] = Palette.Lunar, ["High"] = Palette.Heights,
        };

        void BuildViews()
        {
            var look = Looks[Level?.Look ?? "City"];
            _scenery = new Scenery(_world, _root, _map, look, _setup.Seed);
            _blocks = new BlocksView(_root) { Middle = _map.Mask.Width * .5f };
            foreach (var b in _world.Blocks) _blocks.Add(b);
            _ground = _map.Sky ? new GroundView(_map.Mask, _root, _map.Water - 130, look.Mud, "sheet_facade") : new GroundView(_map.Mask, _root, _map.Water, look.Mud);
            if (_map.Back != null) _ground.CaveWalls(_map.Back);
            _world.Dirty = DirtyRect.Empty;
            _vfx = new Vfx(_root) { Solid = _world.SolidAt, WaterLevel = _map.Water, Lava = _map.Lava };
            _shots = new ShotView(_world, _vfx, _root) { MuzzleOf = MuzzleOf };
            _wires = new WireView(_world, _vfx, _root) { MuzzleOf = MuzzleOf, Pale = _blocks.Pale };
            _light = new Lighting(_root);
            _weather = new WeatherView(_root, _map.Ground);
            _weather.Set(_world.Weather, true);
            _nuke = new NukeView(_world, _map, _root, _vfx, _scenery, _light); _lightDue = false; _above = 0;
            _talk = new Talk(_root, Order.Words - 1, _setup.Seed); _urges.Clear(); _spoke = null;
            DayTargets(_dayClock, out _night, out _dusk);
            var count = new int[2];
            foreach (var m in _world.Moles)
                _views[m] = new MoleView(m.Hero ?? MoleView.WhoIs(m.Name, m.Team, count[m.Team]++), _root, Order.Moles + m.Id % 7, _setup.Seed + m.Id * 7, m.Facing);
            _menu.Stage = new Stage(_root);
            _menu.Stage.Show(false);
        }

        void DropViews()
        {
            foreach (var v in _views.Values) v.Destroy();
            _views.Clear(); _walked.Clear(); _hpShown.Clear();
            _menu.Stage?.Clear(); _menu.Stage = null;
            _shots?.Destroy(); _wires?.Destroy(); _vfx?.Destroy(); _blocks?.Destroy(); _ground?.Destroy(); _scenery?.Destroy(); _light?.Destroy(); _weather?.Destroy(); _nuke?.Destroy(); _talk?.Destroy();
            _shots = null; _wires = null; _vfx = null; _blocks = null; _ground = null; _scenery = null; _light = null; _weather = null; _nuke = null; _talk = null;
        }

        Vector2? MuzzleOf(int mole)
        {
            if (mole < 0) return null;
            var v = _views[_world.Moles[mole]];
            return v.Rig.WeaponOut ? v.Muzzle : (Vector2?)null;
        }

        float Mirror(float deg) { if (_active.Facing < 0) deg = 180 - deg; return Mathf.DeltaAngle(0, deg); }

        void UpdateViews(float dt)
        {
            UpdateAim();
            using (MoleTime.Auto()) foreach (var m in _world.Moles) UpdateMole(m, dt);
            DrawGhost(dt);
            _blocks.Past = _aiming && !BotTurn && _active != null ? World.By(_active) : 0;
            using (BlockTime.Auto()) _blocks.Update();
            using (GroundTime.Auto()) { _ground.MoveLumps(_world.Islands); _ground.Update(); }
            UpdateCamera(dt);
            bool named = _phase != Phase.Curtain && _phase != Phase.Menu && !(_phase == Phase.GameOver && _overShown);
            foreach (var m in _world.Moles) Tagged(m, _views[m], named && m.Alive && !(m.Iron && _views[m].Rig.BootT < MoleRig.LampAt));   // after the camera, or they would trail behind it
            _hud.StackTags(dt); UpdateCrate(dt); UpdateTalk(dt);
            var c = _cam.transform.position; float h = _cam.orthographicSize, w = h * _cam.aspect;
            _vfx.View = _shots.View = new Rect(c.x - w, c.y - h, w * 2, h * 2);
            _vfx.Wind = _weather.Wind = _blocks.Wind = _world.Wind; _vfx.WaterLevel = _weather.Water = _world.WaterLevel;
            if (_lightDue && _phase != Phase.Curtain) { _lightDue = false; _nuke.SunComesBack(); Sound.Ui("sun_back"); }
            _nuke.Update(dt);
            float dead = _nuke.Dead;
            _scenery.Dead = _light.Dead = dead;
            _scenery.Night = _weather.Night = Mathf.Max(_night, dead * .92f); _scenery.Dusk = _light.Dusk = _dusk * (1 - dead);
            _scenery.Flash = Mathf.Clamp01(Mathf.Max(_weather.Flash * 1.6f - .3f, _nuke.White)); _light.Night = Mathf.Max(_night * (Level?.Darkness ?? 1f), dead * .92f) * (1 - _scenery.Flash * .8f);
            _scenery.Rain = _weather.Rain; _scenery.Fog = _weather.Fog; _scenery.Snow = _weather.Snow; _light.Gloom = _weather.Rain * .8f + _weather.Fog * .25f;
            using (ShotTime.Auto()) { _shots.Update(dt); _wires.Update(dt); Fuses(dt); }
            UpdateDaylight(dt);
            using (FxTime.Auto()) _vfx.Update(dt);
            using (SceneTime.Auto()) { _scenery.Update(dt, _cam, _at); _weather.Update(dt, _cam); }
            foreach (var b in _scenery.Bangs) Sound.Ui("firework", b * .34f, Random.Range(.85f, 1.15f));
            _scenery.Bangs.Clear();
            if (_map.Lava) Seethe(dt);
            using (LightTime.Auto()) _light.Update(dt, _cam);
            if (_weather.Flash > .8f) _hud.Flash(_weather.Flash * .22f);
            _menu.Tick(dt, _cam);
        }

        /// <summary>Sparks and bubbles over the lava, a glow and a breath of smoke over the crater.</summary>
        void Seethe(float dt)
        {
            float y = _world.WaterLevel; var v = _vfx.View;
            if (y > v.yMin - 20 && y < v.yMax && Random.value < dt * 9)
            {
                float x = Random.Range(v.xMin, v.xMax);
                if (!_map.Mask.Solid((int)x, (int)y - 6)) { _vfx.Embers(x, y - 4, 2, 8, 90, 7); if (Random.value < .35f) _vfx.Puff(x, y, 12, LavaC, 0, 24, .5f, Vfx.Front); }
            }
            if (_map.CraterX > v.xMin - 80 && _map.CraterX < v.xMax + 80 && Random.value < dt * 7) _vfx.Embers(_map.CraterX + Random.Range(-40f, 40f), _map.CraterY + 10, 1, 14, 170, 9);
        }

        // ---------------- moles ----------------

        void UpdateMole(Mole m, float dt)
        {
            var v = _views[m];
            bool active = m == _active;
            if (!m.Alive)
            {
                if (v.Dead < 0)
                {
                    v.Die(); Fallen(m);
                    if (m.Drowned) { Say(SunkWords(m), 3.4f); Seen(m.X, _world.WaterLevel + 46); if (_phase == Phase.Settle) _followUser = false; } // nobody is lost unseen
                }
                v.UpdateDead(dt, m.X, m.Y, m.Drowned, _world.WaterLevel, _map.Sky);
                return;
            }
            bool bye = _leaving.Contains(m), turn = active && !bye && (_phase == Phase.Play || _phase == Phase.Retreat || _phase == Phase.Settle && Time.time - _shotAt < 1.4f);
            _walked.TryGetValue(m, out float walked);
            walked = m.WalkingThisTick ? .1f : Mathf.Max(0, walked - dt); _walked[m] = walked;
            var i = new MoleInput
            {
                X = m.X, Y = m.Y, VX = m.VX, VY = m.VY, Facing = Faces(m), Grounded = m.Grounded, Knocked = m.Knocked, Climbing = m.Climbing, Walking = walked > 0,
                Digging = m.DigTime > 0, Active = active, Aiming = active && _aiming, Armed = turn && _weapon != WeaponType.Skip, Firing = active && Bursting,
                Dance = _phase == Phase.GameOver && m.Team == _winner, Bye = bye && _leaveT > 0, Weapon = active ? _weapon : WeaponType.Skip, Wind = _world.Wind,
            };
            if (active) { i.Aim = Mirror(_aimAngle * Mathf.Rad2Deg); i.Charge = _aimPower; }
            if (m.DigTime > 0) i.DigAngle = Mathf.Atan2(m.DigDY, m.DigDX * m.Facing) * Mathf.Rad2Deg;
            if (m.Wire is HookLine l && !m.Knocked)
            {
                float up = l.Rise(m.WireAt) * l.Dir * i.Facing;
                i.Wire = true; i.Dangling = m.WireUnder && !m.WireFirm; i.Rise = up / Mathf.Sqrt(Mathf.Max(.04f, 1 - up * up)); i.Over = -m.WireOff / v.Unit;
            }
            Surroundings(m, ref i);
            v.Mesh.Renderer.sortingOrder = active ? Order.Active : Order.Moles + m.Id % 7;
            v.Oil = Mathf.MoveTowards(v.Oil, m.Oil, dt * 2.5f);
            v.Update(dt, ref i, _world.SolidAt);
            Cues.Play(v, _vfx, i.Facing, !_menu.Open);
        }

        /// <summary>What the mole sees and feels: fire, gas, bombs flying at it, a barrel pointed its way.</summary>
        void Surroundings(Mole m, ref MoleInput i)
        {
            float cy = m.Y + 28, best = 900 * 900, fear = 0;
            Vector2 look = default; float lookW = 0;
            foreach (var g in _world.GroundFires) if (Mathf.Abs(g.X - m.X) < 15 && Mathf.Abs(g.Y - m.Y) < 26) i.InFire = true;
            i.InFire |= m.Blaze > 0 || _world.OnFire(m);
            foreach (var g in _world.GasClouds) if ((g.X - m.X) * (g.X - m.X) + (g.Y - cy) * (g.Y - cy) < g.R * g.R) i.InGas = true;
            foreach (var p in _world.Projectiles)
            {
                if (p.Type is WeaponType.Foam or WeaponType.FoamBlob) continue;
                float dx = p.X - m.X, dy = p.Y - cy, d = dx * dx + dy * dy;
                if (d < best) { best = d; look = new Vector2(dx, dy); lookW = 1; }
                bool coming = dx * p.VX + dy * p.VY < 0;
                if (p.OwnerId != m.Id || p.Age > .6f)
                    if (d < 150 * 150 || coming && d < 420 * 420 && Mathf.Abs(dx * p.VY - dy * p.VX) < 150 * Mathf.Sqrt(p.VX * p.VX + p.VY * p.VY)) fear = 1;
            }
            foreach (var n in _world.Mines) if (n.Beep >= 0 && Mathf.Abs(n.X - m.X) < 130 && Mathf.Abs(n.Y - m.Y) < 90) fear = 1;
            if (_nuke.Ducks(m.X, m.Y)) fear = 1;
            if (lookW == 0 && _nuke.Stares) { look = (Vector2)_scenery.Disc - new Vector2(m.X, cy); lookW = 1; }
            if (_aiming && m != _active)
            {
                if (lookW == 0) { look = new Vector2(_active.X - m.X, _active.Y - m.Y); lookW = .8f; }
                foreach (var q in _pred) if (Mathf.Abs(q.x - m.X) < 46 && Mathf.Abs(q.y - cy) < 60) { fear = 1; break; }
            }
            else if (lookW == 0 && m == _active && _aiming) { look = new Vector2(Mathf.Cos(_aimAngle), Mathf.Sin(_aimAngle)); lookW = .9f; }
            else if (lookW == 0 && Time.time - _lastBlastTime < 1.2f) { look = _lastBlast - new Vector2(m.X, cy); lookW = .8f; }
            else if (lookW == 0 && _talk.Lines.Count > 0 && _talk.Lines[0] is var l && l.Who != m.Id && _views.Count > l.Who) { look = l.V.At(10, 60) - new Vector2(m.X, m.Y + 40); lookW = look.sqrMagnitude < 520 * 520 ? .8f : 0; }
            if (lookW > 0 && look.sqrMagnitude > 1) { look.Normalize(); i.LookX = look.x * i.Facing; i.LookY = look.y; i.LookW = lookW; }
            i.Fear = fear;
        }

        void Tagged(Mole m, MoleView v, bool show)
        {
            var tag = _hud.TagOf(m.Id, m.Name, m.Team);
            if (!_hpShown.TryGetValue(m, out float hp)) hp = m.Hp;
            hp = Mathf.MoveTowards(hp, Mathf.Max(0, m.Hp), Time.deltaTime * Mathf.Max(40, Mathf.Abs(hp - m.Hp) * 3)); _hpShown[m] = hp;
            float scale = Mathf.Clamp(230f / _cam.orthographicSize, .62f, 1.05f);
            _hud.PlaceTag(tag, Mathf.CeilToInt(hp), _cam, new Vector3(m.X, m.Y + v.Unit * 108 + 9 * _cam.orthographicSize / 230f, 0), show, scale);
        }

        // ---------------- aiming ----------------

        void UpdateAim()
        {
            _pred.Clear();
            bool on = _aiming && _active != null && _aimPower > .02f, straight = Weapons.Straight(_weapon);
            _shots.AimStop = null; _wires.Ghost = null;
            if (on && _weapon == WeaponType.Grapnel) AimHook();
            else if (on && Weapons.Upward(_weapon))
            {   // all the way up, or as far as the first ceiling
                bool open = _world.SkyOpen(_active, _aimAngle, out float ex, out float ey, _pred); var e = new Vector2(ex, ey);
                if (!open) _shots.AimStop = e;
            }
            else if (on)
            {
                float seconds = (.35f + .25f * _aimPower) * (_world.Weather == WeatherKind.Fog ? .55f : 1f); // fog hides the path
                _world.Predict(_active, _weapon, _aimAngle, _aimPower, seconds, _pred);
            }
            Vector2? mark = null;
            if (_active != null && _active.Alive && _phase == Phase.Play && !_aiming)
                mark = new Vector2(_active.X, _active.Y + _views[_active].Unit * 108 + 40 * Mathf.Clamp(_cam.orthographicSize / 230f, .8f, 2.6f));
            var from = _active != null ? new Vector2(_active.X, _active.Y + World.HandY) : Vector2.zero;
            _shots.DrawAim(on, from, _aimAngle, _aimPower, straight, _pred, mark, Comic.Team(_team), _cam.orthographicSize);
        }

        // ---------------- time of day and lights ----------------

        float _dayClock, _night, _dusk;

        static float Bump(float c, float at, float width)
        {
            float d = Mathf.Abs(c - at); d = Mathf.Min(d, 1f - d);
            return Mathf.Exp(-d * d / (width * width));
        }

        /// <summary>A day lasts 14 turns: day, sunset, night, dawn.</summary>
        static void DayTargets(float c, out float night, out float dusk)
        {
            night = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .65f, c)) * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.86f, .94f, c)));
            dusk = Mathf.Clamp01(Bump(c, .52f, .06f) + Bump(c, .96f, .045f) * .8f) * (1f - night * .7f);
        }

        static string TimeOfDayName(float c)
        {
            DayTargets(c, out float n, out float d);
            if (n > .5f) return "Ночь";
            if (d > .4f) return c > .75f || c < .1f ? "Рассвет" : "Закат";
            return c < .3f ? "Утро" : "День";
        }

        static readonly Color Warm = new Color(1f, .78f, .42f), FireC = new Color(1f, .55f, .2f);

        void UpdateDaylight(float dt)
        {
            DayTargets(_dayClock, out float nT, out float dT);
            float f = 1f - Mathf.Exp(-dt * .7f);
            _night = Mathf.Lerp(_night, nT, f); _dusk = Mathf.Lerp(_dusk, dT, f);
            if (!_light.On) return;
            if (_scenery.Moon.z > 0 && MoonShows(_scenery.Moon) is var open && open > 0) _light.Add(_scenery.Moon, _scenery.Moon.z * 1.5f, new Color(.80f, .84f, .92f), 3f * _night * open);
            foreach (var p in _scenery.Lamps) _light.Add(p, 165f, Warm, 1.15f);
            foreach (var g in _scenery.Glows) _light.Add(g.At, g.R, g.C, g.I);
            foreach (var b in _world.Blocks) if (!b.Broken && b.Burning) _light.Add(new Vector2(b.X, b.Y), 90f + b.Radius, FireC, 1f + .15f * Mathf.Sin(Time.time * 13f + b.Id));
            foreach (var g in _world.GroundFires) _light.Add(new Vector2(g.X, g.Y + 10), 78f, FireC, .9f);
            for (int i = 0; i < _world.DropCount; i++)
            {
                ref var d = ref _world.Drops[i];
                if (d.Fire > 0) { if (d.Above == 0 && i % 5 == 0) _light.Add(new Vector2(d.X, d.Y + 12), 88f, FireC, .55f); }
                else if (d.Kind == Liquid.Acid && i % 9 == 0) _light.Add(new Vector2(d.X, d.Y + 4), 46f, AcidC, .4f);
            }
            foreach (var m in _world.Moles) if (m.Blaze > 0) _light.Add(new Vector2(m.X, m.Y + 30), 150f, FireC, 1.2f);
            foreach (var p in _world.Projectiles) if (!(p.Type is WeaponType.FoamBlob or WeaponType.Foam or WeaponType.Grapnel)) _light.Add(new Vector2(p.X, p.Y), p.Type == WeaponType.Flame ? 60 : 75f, FireC, .8f);
            foreach (var m in _world.Moles)
            {
                if (!m.Alive || m.Drowned) continue;
                _light.Add(new Vector2(m.X + m.Facing * 14f, m.Y + 34f), m == _active ? 130f : 92f, new Color(1f, .95f, .75f), m == _active ? 1.25f : 1.1f);
                if (m.Iron && _views[m].Rig.Lit && _views[m].Rig.BootT > MoleRig.LampAt) { _light.Add(_views[m].At(24, 77), 74f, LampC, 1.1f); _light.Add(_views[m].At(10, 34), 62f, FireC, .7f + .12f * Mathf.Sin(Time.time * 11)); }
            }
            if (_crateOut) _light.Add(_crateAt, 96f, LampC, .75f + .5f * Mathf.Sin(Time.time * 5));                 // his lamp blinks behind the slot
        }

        /// <summary>How much of the moon looks over the ground, 0..1: it does not shine through a hill or into a mine.</summary>
        float MoonShows(Vector3 moon)
        {
            int open = 0;
            for (int i = 0; i < 9; i++)
            {
                float a = i * .785f, r = i == 8 ? 0 : moon.z * .75f, x = moon.x + Mathf.Cos(a) * r, y = moon.y + Mathf.Sin(a) * r;
                if (_map.Mask.Solid((int)x, (int)y)) continue;
                if (_map.Back != null && x >= 0 && x < _map.Back.Length && y < _map.Back[(int)x]) continue;
                open++;
            }
            return open / 9f;
        }

        // ---------------- camera ----------------

        Vector2 _at;                    // where the camera is without the shaking
        bool _followUser, _autoWide;    // the player moved the camera; a shot or falling debris needs a wider view
        float _zoom = 185f, _wide = 360f;
        /// <summary>Half of a split screen is higher than wide: the camera steps back so that there is still something to see at the sides.</summary>
        float Tall => Mathf.Max(1f, 1.3f / _cam.aspect);
        bool InMenu => _phase == Phase.Menu;

        void JumpCamera()
        {
            _followUser = false; _zoom = 185f * Tall; _autoWide = false; _wide = 360;
            _at = _active != null ? new Vector2(_active.X, _active.Y + 60) : new Vector2(_map.Mask.Width * .5f, _map.Ground + 200);
            _cam.orthographicSize = InMenu ? 430 : 260;
            if (InMenu) _at = new Vector2(_map.Mask.Width * .5f, _map.Ground + 230);
            if (_phase == Phase.Intro) LookAtAll();
            _cam.transform.position = new Vector3(_at.x, _at.y, -10);
        }

        /// <summary>The whole place in one picture, coming slowly closer.</summary>
        void LookAtAll()
        {
            float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
            foreach (var s in _map.Mask.BlockSpecs) { x0 = Mathf.Min(x0, s.X); x1 = Mathf.Max(x1, s.X); if (s.Y > _map.Water - 40) y0 = Mathf.Min(y0, s.Y); y1 = Mathf.Max(y1, s.Y); }
            foreach (var m in _world.Moles) { x0 = Mathf.Min(x0, m.X); x1 = Mathf.Max(x1, m.X); y0 = Mathf.Min(y0, m.Y); y1 = Mathf.Max(y1, m.Y + 60); }
            if (_map.Sky) y0 = Mathf.Min(y0, _map.Water);          // how high up it is
            float size = Mathf.Max((x1 - x0 + 420) * .5f / _cam.aspect, (y1 - y0) * .5f + 190);
            _cam.orthographicSize = size * (1.04f - .05f * Mathf.SmoothStep(0, 1, _introT / IntroTime));
            _at = new Vector2((x0 + x1) * .5f, (y0 + y1) * .5f + size * .02f);
        }

        Vector2? _glide;
        /// <summary>Flies over to something that the player wants to see, and stays there.</summary>
        void Glide(Vector2 to) { _glide = to; _followUser = true; _watchUntil = 0; }

        void UpdateCamera(float dt)
        {
            if (InMenu)
            {
                // A slow drift over the burning city.
                float t = Time.time * .035f;
                _at = new Vector2(_map.Mask.Width * .5f + Mathf.Sin(t) * 330, _map.Ground + 235 + Mathf.Sin(t * 1.7f) * 26);
                _cam.orthographicSize = 430; _cam.transform.position = new Vector3(_at.x, _at.y, -10);
                return;
            }
            if (_phase == Phase.Intro) { LookAtAll(); ClampCamera(); _cam.transform.position = new Vector3(_at.x, _at.y, -10); return; }
            float want = _zoom = Mathf.Min(_zoom, Widest); _seeking = false; var was = _at; bool hold = false;
            if (!_followUser)
            {
                // What to watch, most exciting first: shots in the air, falling debris, moles
                // sent flying, then the blast site until the turn is over, then the active mole.
                Vector2 target = _at; Vector2? biggest = null; float bigMass = 0;
                bool cable = _cableHit > _turnStart;           // then it is the cable that matters, not what falls off a chain on the way
                // Right after a hit only what happens around it counts: burnt stairs coming down at the other end of the place must not steal the picture.
                bool hit = _shotFired && _lastBlastTime > _turnStart && Time.time - _lastBlastTime < (cable ? 1.9f : 1.2f);
                bool Counts(float x, float y) => !hit || (new Vector2(x, y) - _lastBlast).sqrMagnitude < 560f * 560f;
                foreach (var f in _world.Islands) if (f.Island.Count > bigMass && Counts(f.X, f.Y)) { bigMass = f.Island.Count; biggest = new Vector2(f.X, f.Y); }
                foreach (var b in _world.Blocks) if (!b.Broken && b.Awake && b.Speed > 80f && b.Mass > bigMass && !(cable && b.Radius < 45f) && Counts(b.X, b.Y)) { bigMass = b.Mass; biggest = new Vector2(b.X, b.Y); }
                var flying = _world.Moles.Find(m => m.Knocked && !m.Grounded && !m.Drowned && m.Alive && Counts(m.X, m.Y));
                Projectile shot = null;
                foreach (var p in _world.Projectiles)
                {
                    if (p.Type is WeaponType.Flame or WeaponType.Foam or WeaponType.FoamBlob) continue;
                    if (_phase == Phase.Retreat && p.Type == WeaponType.Dynamite && p.VX * p.VX + p.VY * p.VY < 900) continue; // it lies there: run!
                    shot = p; break;
                }
                foreach (var v in _world.Vortices) Seen(v.X, v.Y);
                var great = _world.Projectiles.Find(p => p.Type == WeaponType.Nuke);
                var keg = _world.FlyingKeg;                    // somebody has hit it with a club
                bool afterShot = _shotFired || _phase is Phase.Settle or Phase.GameOver;
                _autoWide = shot != null || keg != null || biggest != null || flying != null;
                _wide = 360;
                if (great != null || _nuke.T >= 0 && _nuke.T < 11 && (_nuke.T < 3.2f || _world.Raining))
                {
                    // The great bomb: the whole place and the sky over it in one picture, or first the sky and then the place.
                    float h = Widest, top = _world.High + 365 - h * .8f, low = 1e9f;                    // the upper tenth is covered by the bars
                    foreach (var m in _world.Moles) if (m.Alive) low = Mathf.Min(low, m.Y + h * .7f);
                    target = new Vector2(_map.Mask.Width * .5f, top <= low ? (top + low) * .5f : Mathf.Lerp(top, low, Mathf.SmoothStep(0, 1, (_nuke.T - 2.6f) / 1.7f)));
                    shot = null; want = Widest; _above = Mathf.Max(_above, target.y + h - _map.Mask.Height); _autoWide = false;
                }
                else if (_leaving.Count > 0)
                {
                    target = LeavingAt; want = 160 * Tall; _autoWide = false;
                }
                else if (shot != null)
                {
                    float v = Mathf.Sqrt(shot.VX * shot.VX + shot.VY * shot.VY);
                    // Looks a little ahead of the shot; bombers are waited for near the ground.
                    target = new Vector2(shot.X + shot.VX * .16f, shot.Y + shot.VY * .10f);
                    if (shot.Y > _map.Mask.Height - 200) target.y = Mathf.Min(target.y, _at.y + 260);
                    _wide = Mathf.Lerp(330, 430, v / 900f);
                }
                else if (keg != null) { target = new Vector2(keg.X + keg.VX * .16f, keg.Y + keg.VY * .08f); _wide = 390; }
                else if (biggest != null) { target = biggest.Value; _wide = 400; }
                else if (flying != null) target = new Vector2(flying.X, flying.Y);
                else if (_phase == Phase.GameOver && _winner >= 0) { var m = _world.Moles.Find(q => q.Team == _winner && q.Alive); if (m != null) { target = new Vector2(m.X, m.Y + 50); want = 150; } }
                else if (Time.time < _watchUntil && !_aiming) { target = _watch; want = Mathf.Min(_zoom, 165 * Tall); }
                else if (afterShot && _lastBlastTime > _turnStart && !Bursting) target = _lastBlast + new Vector2(0, 40);
                else if (_active != null)
                {
                    target = new Vector2(_active.X, _active.Y + 60);
                    if (!BotTurn && _phase == Phase.Play && Weapons.Upward(_weapon) && Time.time - _movedAt > .7f)
                    {   // it needs to see the sky
                        want = Mathf.Max(_zoom, 430 * Tall); target.y += want * .42f;
                    }
                    else if (_aiming || Bursting) { target += new Vector2(Mathf.Cos(_aimAngle) * 140, Mathf.Sin(_aimAngle) * 80) * Mathf.Clamp01(_aimPower * 2); want = Mathf.Lerp(_zoom, Mathf.Max(_zoom, 255 * Tall), Mathf.Clamp01(_aimPower * 1.6f)); }
                    else if (_phase == Phase.Play && !BotTurn && Weapons.Targeted(_weapon) && Time.time - _movedAt > 1.1f)
                    {
                        Targets(ref target, ref want);
                        hold = _ghostOn && _ghostHeld; _seeking = !hold;
                    }
                }
                if (_autoWide) want = Mathf.Max(_zoom, _wide * Tall);
                _at = Vector2.Lerp(_at, target, 1f - Mathf.Exp(-dt * (shot != null || keg != null ? 5.5f : 4f))); _glide = null;
            }
            else if (_glide is Vector2 there) { _at = Vector2.Lerp(_at, there, 1f - Mathf.Exp(-dt * 6f)); _seeking = true; }
            _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, Mathf.Min(want, Widest), 1f - Mathf.Exp(-dt * (_autoWide ? 3f : 5f)));
            if (hold) _at = new Vector2(_ghostX, _ghostY) - _ghostOff * Mathf.Min(_cam.orthographicSize, Widest); else _ghostHeld = false;
            ClampCamera();
            if (_glide != null && (_at - was).sqrMagnitude < 50 * 50 * dt * dt) _glide = null;
            if (_seeking) _seeking = (_at - was).sqrMagnitude > 440 * 440 * dt * dt;   // by its speed: it may never get to an enemy at the edge of the place

            // Shake (visual only): grows with its square, so small knocks stay small.
            Vector2 off = default;
            if (_vfx.Shake > .01f && Settings.Shake)
            {
                float s = _vfx.Shake * _vfx.Shake * _cam.orthographicSize * .055f, t = Time.unscaledTime * 31f;
                off = new Vector2(Mathf.PerlinNoise(t, 1.7f) - .5f, Mathf.PerlinNoise(4.1f, t) - .5f) * (2 * s);
            }
            _cam.transform.position = new Vector3(_at.x + off.x, _at.y + off.y, -10);
        }

        float _above;    // how far over the top of the place the camera may look: the great bomb bursts there
        bool _seeking;   // the camera is on its way to the enemies: a tap would hit something else than was meant

        /// <summary>For a weapon that strikes where the map is tapped: all the enemies in one picture, or the nearest if they are far apart. For a jump with the teleport: more of the surroundings.</summary>
        void Targets(ref Vector2 at, ref float want)
        {
            if (_weapon is WeaponType.Teleport or WeaponType.Cyborg) { want = Mathf.Max(want, (_ghostOn ? 230 : 330) * Tall); if (_ghostOn) at = new Vector2(_ghostX, _ghostY + 60); return; }
            float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f; Mole near = null;
            foreach (var m in _world.Moles)
            {
                if (!m.Alive || m.Team == _team) continue;
                x0 = Mathf.Min(x0, m.X); x1 = Mathf.Max(x1, m.X); y0 = Mathf.Min(y0, m.Y); y1 = Mathf.Max(y1, m.Y + 70);
                if (near == null || Mathf.Abs(m.X - _active.X) < Mathf.Abs(near.X - _active.X)) near = m;
            }
            if (near == null) return;
            float all = Mathf.Max(((x1 - x0) * .5f + 260) / _cam.aspect, (y1 - y0) * .5f + 130), most = _cam.aspect < 1.6f ? 600 : 430; // no smaller than a finger can hit
            if (all <= most) { want = Mathf.Max(want, all); at = new Vector2((x0 + x1) * .5f, (y0 + y1) * .5f + want * .12f); } // the upper ones not under the line of the hint
            else { at = new Vector2(near.X, near.Y + 40); want = Mathf.Max(want, 270 * Tall); }
        }

        /// <summary>As far back as the camera goes: the whole place from side to side. All the ground there is can be blown up, so no more is shown.</summary>
        float Widest => _map.Mask.Width * .5f / _cam.aspect;

        void ClampCamera()
        {
            float h = _cam.orthographicSize = Mathf.Min(_cam.orthographicSize, Widest), w = h * _cam.aspect, W = _world.Mask.Width, H = _world.Mask.Height;
            _at.x = Mathf.Clamp(_at.x, w, Mathf.Max(w, W - w));
            _above = Mathf.MoveTowards(_above, 0, Time.deltaTime * 260); H += _above;
            float low = Mathf.Max(h - 60, _world.WaterY - h * .3f);   // nothing lives under water: the surface stays in the picture
            _at.y = h * 2 >= H + 60 ? H / 2 : Mathf.Clamp(_at.y, low, Mathf.Max(low, H - h));
        }

        // ---------------- plates ----------------

        string _said; float _saidUntil;
        /// <summary>A short remark in the hint line.</summary>
        void Say(string s, float seconds = 1.8f) { _said = s; _saidUntil = Time.time + seconds; }

        void UpdateHud(float dt)
        {
            bool match = _phase is not (Phase.Menu or Phase.Loading or Phase.Intro) && !(_phase == Phase.GameOver && _overShown);
            if (_hud.Match.gameObject.activeSelf != match) _hud.Match.gameObject.SetActive(match);
            bool mine = !BotTurn && _phase is Phase.Play or Phase.Retreat && !BotTurn;
            _hud.ShowControls(mine, Time.unscaledDeltaTime); if (mine && _active != null) _hud.ShowFeet(!_active.Iron);
            _hud.SetTimer(Mathf.CeilToInt(Mathf.Max(0, _timer)), _phase == Phase.Retreat || _timer <= 6, _phase is Phase.Settle or Phase.GameOver);
            _hud.SetWind(_world.Wind, _world.Weather, _night > .5f || _map.Space, _nuke.Dead > .5f);
            _hud.SetTurn(Today != null ? _turns[0] : Mathf.Max(_turns[0], _turns[1]), Today?.Turns ?? 0);
            int red = 0, blue = 0;
            foreach (var m in _world.Moles) if (m.Alive) { if (m.Team == 0) red += Mathf.Max(0, m.Hp); else blue += Mathf.Max(0, m.Hp); }
            _hud.SetTeams(red / (float)Mathf.Max(1, _fullHp[0]), blue / (float)Mathf.Max(1, _fullHp[1]));

            if (_phase != Phase.Play || _shotFired || BotTurn) _hud.WeaponMenuGo.SetActive(false);
            _hud.SetWeapon(_weapon, _world.Left(_team, _weapon) is var left && left >= 0 ? "×" + left : "");
            _hud.SetFuse(_fuse, _weapon == WeaponType.Grenade && !_hud.WeaponMenuGo.activeSelf && _phase == Phase.Play);
            UpdateCoach(dt);
            _hud.SetHint(_coach.Busy && Time.time >= _saidUntil ? null : Hint());

            // Hits on one mole add up for a moment before the number flies off.
            foreach (var m in _world.Moles)
            {
                if (!_hurt.TryGetValue(m, out var h) || h.Sum == 0) continue;
                if (Time.time - h.Last < .16f && Time.time - h.First < .7f) continue;
                _hud.Popup("-" + h.Sum, new Vector3(m.X, m.Y + 74, 0), h.Sum >= 40 ? Comic.Hex("ff6a4a") : Comic.Yellow, h.Sum >= 40 ? 78 : h.Sum >= 20 ? 62 : 48);
                Ouch(m, h.Sum, h.By); _hurt.Remove(m);
            }
            CountTwangs();
            _hud.Tick(_cam, dt);
            UpdateAmbience();
        }

        Coach _coach;
        /// <summary>Which trick to show the player, if there is one that has not been tried yet: one on each turn.</summary>
        void UpdateCoach(float dt)
        {
            _coach ??= new Coach(_hud);
            var step = NextStep();
            int foe = 1;
            if (step == Coach.Step.Aim) { float best = 1e9f; foreach (var m in _world.Moles) if (m.Alive && m.Team != _active.Team && Mathf.Abs(m.X - _active.X) < best) { best = Mathf.Abs(m.X - _active.X); foe = m.X > _active.X ? 1 : -1; } }
            _coach.Tick(step, _cam, _active == null ? Vector3.zero : new Vector3(_active.X, _active.Y + World.HandY), foe, Time.unscaledDeltaTime);
            if (!BotTurn && _phase == Phase.Play && Mathf.Abs(_walkDir) > 0 && !Coach.Knows(Coach.Step.Walk)) Teach(Coach.Step.Walk);
        }
        Coach.Step NextStep()
        {
            if (_phase != Phase.Play || BotTurn || _shotFired || _aiming || _active == null || !Settings.Hints || _hud.WeaponMenuGo.activeSelf || Time.time - _turnStart < 1f) return Coach.Step.None;
            bool aimed = Weapons.Aimed(_weapon); // the others have a line of their own, see Hint
            if (!Coach.Knows(Coach.Step.Aim)) return aimed ? Coach.Step.Aim : Coach.Step.None;
            if (_lesson == _turns[0] + _turns[1]) return Coach.Step.None;
            if (!Coach.Knows(Coach.Step.Arsenal)) return Coach.Step.Arsenal;
            if (!aimed || _active.Iron || Coach.Knows(Coach.Step.Walk)) return Coach.Step.None;
            if (_walkLesson != _turns[0] + _turns[1]) { _walkLesson = _turns[0] + _turns[1]; Coach.ToldToWalk(); }
            return Coach.Step.Walk;
        }
        int _walkLesson = -1;
        int _lesson = -1; // the turn on which something was learned: enough for this turn
        void Teach(Coach.Step s) { if (Coach.Knows(s) || _setup.Demo) return; Coach.Learned(s); _lesson = _turns[0] + _turns[1]; }

        string Hint()
        {
            if (Time.time < _saidUntil) return _said;
            if (_menu.Open || _phase is Phase.Intro or Phase.Curtain or Phase.Settle or Phase.GameOver) return null;
            if (_phase == Phase.Retreat) return BotTurn || _active.Iron || _weapon is WeaponType.Teleport or WeaponType.Cyborg ? null : Weapons.Upward(_weapon) ? _nuke.T < 0 || _nuke.T > 14 ? "Прячьтесь под крышу!" : null : Bursting && _weapon is WeaponType.Flamethrower or WeaponType.FoamGun or WeaponType.MachineGun ? "Ведите пальцем, струя пойдёт следом" : "Отбегайте!";
            if (BotTurn) return null;
            if (_aiming && _weapon == WeaponType.Grapnel) return _aimPower <= .02f || _hookEnd == HookEnd.Holds ? null : _hookEnd == HookEnd.Short ? "Слишком близко, трос не натянуть" : "Здесь не за что зацепиться";
            if (_aiming) return Weapons.Straight(_weapon) ? null : $"Сила {Mathf.RoundToInt(_aimPower * 100)}%";
            if (!Settings.Hints || _hud.WeaponMenuGo.activeSelf) return null;
            if (_ghostOn) return "Ещё раз туда же, и он останется здесь навсегда";
            if (Weapons.Targeted(_weapon) || Weapons.Placed(_weapon) || Weapons.Upward(_weapon) || _weapon is WeaponType.Dig or WeaponType.Soda or WeaponType.Grapnel) return Weapons.Def(_weapon).Hint;
            if (_timer > TurnTime - 6f && !Coach.Skilled) return "Тяните от крота назад, чтобы прицелиться";
            return null;
        }

        // ---------------- time and background sounds ----------------

        float _slowUntil, _nextCreak;
        int _lastTickSecond = -1;
        /// <summary>A short slow-motion beat on a mighty hit (real seconds).</summary>
        void SlowMo(float seconds) { _slowUntil = Mathf.Max(_slowUntil, Time.unscaledTime + seconds); }

        void UpdateTimeScale()
        {
            if (_hud.PauseGo.activeSelf || _hud.SettingsGo.activeSelf && Time.timeScale == 0f) return;
            Time.timeScale = Time.unscaledTime < _slowUntil ? .3f : 1f;
        }

        /// <summary>How much open water (or lava) there is in the picture or just below it, from 0 to 1.</summary>
        float OpenWater()
        {
            var v = _vfx.View; int y = _world.WaterLevel - 6, open = 0;
            if (y < 0 || y > v.yMax) return 0;
            for (int i = 0; i < 9; i++) { int x = (int)(v.xMin + v.width * (i + .5f) / 9); if (x < 0 || x >= _map.Mask.Width || !_map.Mask.Solid(x, y)) open++; }
            return open / 9f * Mathf.Clamp01(1 - (v.yMin - y) / v.height);
        }

        void UpdateAmbience()
        {
            if (Sound.I == null) return;
            float fires = 0; foreach (var g in _world.GroundFires) fires += Sound.I.Near(new Vector2(g.X, g.Y), out _);
            for (int i = 0; i < _world.DropCount; i += 3) if (_world.Drops[i].Fire > 0) fires += .4f * Sound.I.Near(new Vector2(_world.Drops[i].X, _world.Drops[i].Y), out _);
            foreach (var m in _world.Moles) if (m.Blaze > 0) fires += 2 * Sound.I.Near(new Vector2(m.X, m.Y), out _);
            int falling = 0; Block heavy = null;
            foreach (var b in _world.Blocks)
            {
                if (b.Broken) continue;
                if (b.Burning) fires += Sound.I.Near(new Vector2(b.X, b.Y), out _);
                if (b.Awake && !b.IsFoam && b.Speed > 26f && b.Speed < 420f && b.Mass > 600f) { falling++; if (heavy == null || b.Mass > heavy.Mass) heavy = b; }
            }
            if (falling >= 5 && Time.time > _nextCreak && !_menu.Open) { _nextCreak = Time.time + Random.Range(1.1f, 2.2f); Sound.At("creak", new Vector2(heavy.X, heavy.Y), Mathf.Clamp(.35f + falling * .02f, .35f, .8f), .18f); }
            Sound.I.FireLevel = Mathf.Sqrt(Mathf.Clamp01(fires / 8)) * (_menu.Open ? .3f : 1f);
            Sound.I.RainLevel = _menu.Open ? 0 : _weather.Rain; Sound.I.WindLevel = _menu.Open ? .25f : Mathf.Clamp01(Mathf.Abs(_world.Wind) / 10f);
            bool fuse = _kegsLit;
            foreach (var p in _world.Projectiles) if (p.Type is WeaponType.Dynamite or WeaponType.Grenade or WeaponType.Rat or WeaponType.Molotov) { fuse = true; break; }
            Sound.I.FuseLevel = fuse ? 1f : 0f;
            float wet = _menu.Open ? 0 : OpenWater();
            Sound.I.WavesLevel = _map.Lava || _map.Sky ? 0 : wet; Sound.I.LavaLevel = _map.Lava ? wet : 0;
            if (_map.Sky && !_menu.Open) Sound.I.WindLevel = Mathf.Max(Sound.I.WindLevel, .42f);
            int sec = Mathf.CeilToInt(_timer);
            if (_phase == Phase.Play && !BotTurn && sec <= 5 && sec > 0 && sec != _lastTickSecond) Sound.Ui("tick", .8f);
            _lastTickSecond = sec;
        }
    }
}
