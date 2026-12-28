using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// The rare guest. Now and then a crate with a cyborg comes down between the teams, and whoever gets to it first may
    /// set him down where it likes. This part decides when the crate comes, shows where it lies, lets a finger try a place
    /// out before he is left there for good, puts him together in front of everybody and sees him off.
    /// </summary>
    public sealed partial class GameManager
    {
        static readonly string[][] IronNames = { new[] { "Болт", "Чайник", "Гвоздь" }, new[] { "Шуруп", "Утюг", "Гайка" } };
        static readonly string[] Rusty = { "сдан в металлолом", "ушёл на перезагрузку", "списан в утиль", "разобран на запчасти" }, RustyWet = { "ржавеет на дне", "коротит и идёт ко дну" };
        static readonly Color IronC = Comic.Hex("c9d3da"), LampC = Comic.Hex("ff4a30");

        // ---------------- when the crate comes ----------------

        int _crateRound, _crateFirst, _crateFor;     // in which round it comes (0 = not at all), who moves next then, whom it should rather be near to (-1 = see below)
        int _crateFree;                              // before this many turns the computer keeps its paws off it
        int _crateTries, _crateTried;                // how many times a place may still be looked for, and after which turn that was done last
        bool _crateCame, _crateHung, _crateOut;      // it has come in this match; it hangs on its parachute; it is somewhere on the map
        Vector2 _crateAt; World.DropSpot _crateSpot;
        System.Threading.Tasks.Task<World.DropSpot> _dropTask;

        /// <summary>The first time the crate comes as soon as it can, later in every third match or so. Nobody knows when.</summary>
        void PlanCrate(bool menu)
        {
            _crateRound = 0; _crateTries = 4; _crateTried = -1; _crateCame = _crateHung = _crateOut = false; _ironWaits[0] = _ironWaits[1] = false;
            _crateFirst = _team; _crateFor = -1;
            if (menu || _setup.Crate == 0) return;
            if (_setup.Crate > 0) { _crateRound = _setup.Crate; return; }
            if (Today != null && Today.Day == 1 && !Progress.Won(1)) return;                    // there is enough to learn on the first day
            bool met = PlayerPrefs.GetInt("crate_met", 0) != 0;
            if (met && _rng.NextDouble() > .2f + .15f * PlayerPrefs.GetInt("crate_dry", 0)) return;
            _crateRound = met ? _rng.Next(1, 4) : 1;
            if (!met && _setup.VsBot) _crateFirst = _crateFor = 0;                              // the very first one is a present
            else _crateFirst = _rng.NextDouble() < (_setup.VsBot ? .65 : .5) ? 0 : 1;
        }

        /// <summary>One more match without the crate makes the next one more likely to have it.</summary>
        void CountCrates()
        {
            if (_setup.Crate >= 0 || _crateCame || Today != null && Today.Day == 1) return;
            PlayerPrefs.SetInt("crate_dry", PlayerPrefs.GetInt("crate_dry", 0) + 1); PlayerPrefs.Save();
        }

        /// <summary>
        /// After a turn, when the time has come: a place for it is looked for beside the picture, and everybody waits.
        /// It comes down nearer to those who are clearly behind, or else to those who do not have the first chance to get it.
        /// </summary>
        bool CrateComes()
        {
            if (_dropTask != null) return true;
            int turns = _turns[0] + _turns[1];
            if (_crateRound == 0 || turns < 2 * _crateRound - 1 || 1 - _team != _crateFirst || _crateTried == turns) return false;
            _crateTried = turns;
            int good = _crateFor >= 0 ? _crateFor : Behind() is var weak && weak >= 0 ? weak : 1 - _crateFirst;
            var world = _world; var rng = new System.Random(_rng.Next());
            _dropTask = System.Threading.Tasks.Task.Run(() => world.FindDrop(rng, good));
            return true;
        }

        /// <summary>The team that is clearly behind, -1 if neither is.</summary>
        int Behind()
        {
            var left = new float[2]; foreach (var m in _world.Moles) if (m.Alive && m.Hp > 0) left[m.Team] += m.Hp / (float)Mathf.Max(1, _fullHp[m.Team]);
            return left[0] < left[1] - .15f ? 0 : left[1] < left[0] - .15f ? 1 : -1;
        }

        /// <summary>The place is found: a crate on a parachute. If there is none (or something has moved in the meantime) it comes another time.</summary>
        void DropIt()
        {
            var at = _dropTask.IsFaulted ? default : _dropTask.Result; _dropTask = null;
            if (_phase != Phase.Settle || !_world.DropCrate(at)) { if (--_crateTries <= 0) _crateRound = 0; return; }
            _crateRound = 0; _crateSpot = at;
            _crateFree = _crateFor == 0 ? _turns[0] + _turns[1] + 5 : 0;                        // a present is a present: there are three turns to find out what it is
            _crateCame = _crateHung = _crateOut = true;
            if (_setup.Crate < 0) { PlayerPrefs.SetInt("crate_met", 1); PlayerPrefs.SetInt("crate_dry", 0); PlayerPrefs.Save(); }
            _hud.Announce("ЯЩИК С КИБОРГОМ", IronC); _followUser = false; Seen(_world.Crate.X, _world.Crate.Y);
            if (_map.Back == null) { _shots.Fly(_world.Crate.X < _map.Mask.Width * .5f ? 1 : -1); Sound.Ui("plane", .6f); }
        }

        /// <summary>What there is to say about it to those whose turn begins.</summary>
        string CrateWords()
        {
            if (_ironWaits[_team] && _world.Has(_team, WeaponType.Cyborg)) return "Киборг готов к сборке. Нажмите, где ему стоять";
            if (!_crateOut) return null;
            bool feet = (_team == 0 ? _crateSpot.Red : _crateSpot.Blue) < World.Far;
            if (feet) return Once("crate") ? "Кто первым дойдёт до ящика, поставит себе киборга" : null;
            return _world.Has(_team, WeaponType.Teleport) && Once("crate_far") ? "Пешком до ящика не дойти. Зато есть телепорт" : null;
        }

        /// <summary>The crate on its way, on the ground and gone.</summary>
        void UpdateCrate(float dt)
        {
            if (_dropTask != null && _dropTask.IsCompleted) DropIt();
            var c = _world.Crate;
            if (c != null && !c.Broken)
            {
                _crateAt = new Vector2(c.X, c.Y); _crateOut = true;
                if (_crateHung && !c.Chute)
                {
                    _crateHung = false; Seen(c.X, c.Y + 34);
                    _vfx.Thud(c.X, c.Y - 18, 96, DirtAt(c.X, c.Y - 24), .34f); _vfx.Sparks(c.X, c.Y - 16, 9, 260, 11);
                    Sound.At("crate", _crateAt, 1f, .04f); Sound.Vibrate(70, .6f); Remark(c.X, c.Y, Mood.Iron, .5f);
                }
            }
            else if (_crateOut)
            {   // nobody has found it
                _crateOut = false;
                Say(_crateAt.y < _world.WaterLevel + 40 ? "Ящик с киборгом утонул. Не судьба" : "Ящик с киборгом разнесли. Не судьба", 2.8f);
            }
            bool show = _crateOut && !_crateHung && _phase is Phase.Play or Phase.Retreat or Phase.Settle && _leaving.Count == 0 && !(_nuke.T >= 0 && _nuke.T < 11);
            _hud.PointAt(new Vector3(_crateAt.x, _crateAt.y + 20), show ? _aiming || BotTurn ? .4f : 1 : 0, _cam, dt);
        }

        /// <summary>With the teleport in the paws one may point at the crate itself, or at the badge over it.</summary>
        bool CrateUnder(Vector2 screen, Vector2 at) => _crateOut && !_crateHung && (_hud.OnBadge(screen, out bool edge) && !edge || Mathf.Abs(at.x - _crateAt.x) < 24 && Mathf.Abs(at.y - _crateAt.y) < 26);

        // ---------------- somebody has got to it ----------------

        readonly bool[] _ironWaits = new bool[2];    // the next turn of the team begins with him in the paws, once

        void Uncrated(Vector2 at)
        {
            _vfx.Chunks(at.x, at.y, 9, BlocksView.Bits(Mat.Steel), 330, 20, 14); _vfx.Sparks(at.x, at.y, 16, 380, 14); _vfx.Shake = Mathf.Max(_vfx.Shake, .3f);
            for (int i = 0; i < 5; i++) _vfx.Puff(at.x + Random.Range(-18f, 18f), at.y + Random.Range(-10f, 14f), Random.Range(26f, 44f), SteamC, Random.Range(-70, 70), Random.Range(20, 70), .8f, Vfx.Mid);
            Sound.At("break_metal", at, 1f, .1f, .08f); Sound.At("steam", at, .8f, .1f, .1f);
        }

        void Found(FindEvent f)
        {
            var m = _world.Moles[f.MoleId];
            _crateOut = _crateHung = false;
            _hud.Announce($"{m.Name.ToUpper()} НАШЁЛ КИБОРГА", m.Team == 0 ? Comic.Hex("ff6a4a") : Comic.Hex("6fb4ff"));
            Sound.Ui("found"); Sound.Duck(.5f, 1.2f); Sound.Vibrate(90, .6f); _views[m].Rig.Cheer(); _light.Flash(new Vector2(f.X, f.Y), 220, LampC, .5f, 1.4f);
            _ironWaits[m.Team] = true;
            if (m.Team != _team || _phase != Phase.Play || _shotFired || BotTurn) { Noticed(f.X, f.Y + 30); return; }
            // It is in his paws already, and there is time enough to choose a place.
            Take(WeaponType.Cyborg); _aiming = false; _aimPointer = int.MinValue; _hud.WeaponMenuGo.SetActive(false);
            _timer = Mathf.Max(_timer, 25f); _movedAt = Time.time + 1.4f; _followUser = false;
        }

        // ---------------- setting him down ----------------

        bool _ghostHeld; Vector2 _ghostOff;     // he stays where he is on the screen while the camera comes closer: the second tap hits the same place
        MoleView _ghost; bool _ghostOn; float _ghostX, _ghostY, _builtAt = -99;

        /// <summary>The first tap shows him there, the second one on the same place leaves him there for good.</summary>
        void TryIron(float x, float y)
        {
            float near = Mathf.Max(40, _cam.orthographicSize * .14f); bool fits = _world.IronSpot(x, y, out float fx, out float fy);
            // The same place once more: a finger on him, or anywhere over him, so that he would come down where he stands already.
            if (_ghostOn && (Mathf.Abs(x - _ghostX) < near && y > _ghostY - near && y < _ghostY + 60 + near || fits && Mathf.Abs(fx - _ghostX) < near && Mathf.Abs(fy - _ghostY) < 12)) { SetIron(_ghostX, _ghostY + 2); return; }
            if (!fits) { NoPlace(x, y); return; }
            _ghostOn = true; _ghostX = fx; _ghostY = fy; Sound.Ui("select", .7f);
            _ghostHeld = true; _ghostOff = (new Vector2(fx, fy) - _at) / _cam.orthographicSize;
        }

        void NoPlace(float x, float y) { Say("Здесь ему не встать"); Sound.Ui("deny"); _vfx.Ring(x, y, 60, 20, .3f, Comic.Red, Vfx.Top); }

        void SetIron(float x, float y)
        {
            int n = 0; foreach (var m in _world.Moles) if (m.Iron && m.Team == _team) n++;
            var iron = _world.Build(_active, IronNames[_team][n % 3], x, y);
            if (iron == null) { NoPlace(x, y); return; }
            if (Mathf.Abs(iron.X - _active.X) > 4) _active.Facing = iron.X > _active.X ? 1 : -1;
            _views[_active].Rig.Fire(WeaponType.Cyborg, 0, 1);
            _ghostOn = false; _builtAt = Time.time; _timer = Mathf.Max(_timer, 22f);           // that was not a shot: the turn goes on
        }

        /// <summary>He is being put together, and the turn goes on: what the mole held before is back in its paws.</summary>
        void PutSpannerAway()
        {
            if (_weapon != WeaponType.Cyborg || BotTurn || Time.time - _builtAt is < 1.4f or > 9f || _world.Has(_team, _weapon)) return;
            Take(_world.Has(_team, _weaponOf[_team]) ? _weaponOf[_team] : WeaponType.Rocket);
            Say($"Ход продолжается, в лапах снова {Weapons.Name(_weapon).ToLower()}", 3.4f); Sound.Ui("select", .6f);
        }

        /// <summary>How he would stand there, see-through, looking at the enemy.</summary>
        void DrawGhost(float dt)
        {
            bool on = _ghostOn && _weapon == WeaponType.Cyborg && _phase == Phase.Play && !_shotFired && !BotTurn;
            if (on && !_world.IronSpot(_ghostX, _ghostY + 2, out _, out _)) _ghostOn = on = false;                 // the floor has gone, or somebody has walked in
            if (!on) { if (_ghost != null) { _ghost.Mesh.Clear(); _ghost.Mesh.Flush(); } return; }
            string who = "iron" + _team;
            if (_ghost != null && _ghost.Who != who) { _ghost.Destroy(); _ghost = null; }
            _ghost ??= new MoleView(who, _root, Order.Active + 1, 1, 1);
            var c = Color.Lerp(Comic.Team(_team), Color.white, .45f); c.a = .5f + .16f * Mathf.Sin(Time.time * 6); _ghost.Ghost = c;
            var i = new MoleInput { X = _ghostX, Y = _ghostY, Facing = _world.Towards(_team, _ghostX), Grounded = true, Weapon = WeaponType.Skip };
            _ghost.Update(dt, ref i, null);
            if (Random.value < dt * 14) _vfx.Stamp(Comic.Get("ember"), _ghostX + Random.Range(-22f, 22f), _ghostY + Random.Range(0f, 50f), 0, 5, .5f, c, Vfx.Front, .3f, 0, 46);
        }

        /// <summary>His parts come flying from all sides; then the lamp lights up, and there is one fighter more.</summary>
        void Assembled(Mole m)
        {
            var v = _views[m] = new MoleView("iron" + m.Team, _root, Order.Moles + m.Id % 7, _setup.Seed + m.Id * 7, m.Facing);
            v.Rig.Boot(); _fullHp[m.Team] += m.Hp; Watch(m.X, m.Y + 64, MoleRig.AwakeAt + .2f);
            Sound.At("boot", new Vector2(m.X, m.Y + 40), 1f, 0); Sound.Duck(.45f, 2.6f);
            _vfx.Later(MoleRig.LampAt, () =>
            {
                if (!m.Alive) return;
                _light.Flash(v.At(20, 75), 260, LampC, .7f, 1.6f); _vfx.Ring(m.X + 14 * m.Facing, m.Y + 50, 12, 120, .4f, LampC, Vfx.Front); _vfx.Shake = Mathf.Max(_vfx.Shake, .2f); Sound.Vibrate(80, .6f);
                _hud.Announce($"{m.Name.ToUpper()} В СТРОЮ", m.Team == 0 ? Comic.Hex("ff6a4a") : Comic.Hex("6fb4ff"));
            });
        }

        // ---------------- his end ----------------

        void Scrap(Mole m)
        {
            _world.BurstBoiler(m);
            var at = new Vector2(m.X, m.Y + 34);
            _vfx.Chunks(at.x, at.y, 12, BlocksView.Bits(Mat.Steel), 420, 17, 14); _vfx.Sparks(at.x, at.y, 24, 460, 15); _vfx.Embers(at.x, at.y, 14, 20, 220, 8);
            for (int i = 0; i < 6; i++) _vfx.Puff(at.x + Random.Range(-20f, 20f), at.y + Random.Range(-14f, 20f), Random.Range(26f, 46f), i % 2 == 0 ? SteamC : Comic.Hex("4a423c"), Random.Range(-60, 60), Random.Range(30, 90), 1.2f, Vfx.Mid);
            Sound.At("iron_death", at, 1f, .04f);
        }
    }
}
