using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>Handles for the automatic tests and for taking pictures.</summary>
    public sealed partial class GameManager
    {
        public bool IsReady => _phase != Phase.Loading && _world != null;
        public World SimWorld => _world;
        public GameMap Map => _map;
        public Camera Cam => _cam;
        public Hud HudView => _hud;
        public Menu MenuView => _menu;
        public Canvas HudCanvas => _hud.Root.GetComponent<Canvas>();
        public Mole ActiveMole => _active;
        public bool IsBotTurn => BotTurn;
        /// <summary>Told about every plan of the computer, and whether it was allowed to think of a hook.</summary>
        public System.Action<BotPlan, bool> BotPlanned;
        public bool ShotFired => _shotFired;
        public bool IsAiming => _aiming;
        public float AimPower => _aimPower;
        public float AimAngle => _aimAngle;
        public bool IsOver => _phase == Phase.GameOver;
        public bool Leaving => _leaving.Count > 0;
        public string PhaseName => _phase.ToString();
        public int Team => _team;
        public Vfx Fx => _vfx;
        public Scenery Things => _scenery;
        public NukeView GreatBomb => _nuke;
        public MoleView ViewOf(Mole m) => _views[m];

        /// <param name="crate">After which round the crate with the cyborg comes, 0 = never.</param>
        public void DebugMatch(LevelDef level, bool vsBot, int seed = 1, int crate = 0) => NewMatch(new MatchSetup { Level = level, VsBot = vsBot, Seed = seed, Crate = crate }, false);
        /// <summary>The computer against itself, in the real game.</summary>
        public void DebugDemo(LevelDef level, int seed, int crate = 0) => NewMatch(new MatchSetup { Level = level, VsBot = true, Demo = true, Seed = seed, Crate = crate }, false);
        public void DebugFree(LevelDef place, bool vsBot, int seed, int crate = 0) => NewMatch(new MatchSetup { Level = place, Free = true, VsBot = vsBot, Seed = seed, Crate = crate }, false);
        public int TurnsOf(int team) => _turns[team];
        public bool ResultShown => _phase == Phase.GameOver && _overShown;
        public WeaponType Weapon => _weapon;
        public void DebugNewMatch(bool vsBot) => DebugMatch(null, vsBot, System.Environment.TickCount);
        public void DebugMenu() => NewMatch(new MatchSetup { VsBot = true, Seed = 5 }, true);
        /// <summary>The fight is over now, and the paymaster comes as he would.</summary>
        public void DebugFinish(int winner, int turns) { _turns[0] = _turns[1] = turns; foreach (var m in _world.Moles) if (m.Team != winner) m.Hp = 0; }
        public void DebugDismissCurtain()
        {
            if (_phase == Phase.Menu) { _setup.VsBot = false; _menu.Hide(); BeginTurn(); JumpCamera(); }
            EndIntro(); LiftCurtain();
        }
        public void DebugEndIntro() => EndIntro();
        public void DebugSkip() { if (_phase == Phase.Play) Settle(); }
        public void DebugAim(float angle, float power) { _aiming = true; _aimAngle = angle; _aimPower = power; if (_active != null) Face(angle); }
        public void DebugAimOff() => _aiming = false;
        public void DebugFire(WeaponType w, float angle, float power) { _weapon = w; _aimAngle = angle; _aimPower = power; _aiming = false; if (_active != null) Face(angle); Fire(); }
        public void DebugCall(WeaponType w, float x, float y) { _weapon = w; _aiming = false; CallAt(x, y); }
        /// <summary>Drops the crate now; puts the cyborg into the paws of the active team; tries a place out as a finger would.</summary>
        public void DebugCrate() { _crateRound = 1; _crateTries = 3; _crateTried = -1; _crateFirst = 1 - _team; Settle(); CrateComes(); }
        public void DebugIron() { _world.Supply(WeaponType.Cyborg, 1); Take(WeaponType.Cyborg); }
        public void DebugTryIron(float x, float y) => TryIron(x, y);
        public bool GhostOn => _ghostOn;
        public void DebugWeapon(WeaponType w, bool menu) { Take(w); if (menu) _hud.OpenArsenal(LeftOf, Weapons.Def(w).Hint); else _hud.WeaponMenuGo.SetActive(false); }
        public void DebugZoom(float size, Vector3 at) { _zoom = size; _cam.orthographicSize = size; _followUser = true; _at = at; }
        public void DebugFollow(float zoom = 185) { _followUser = false; _zoom = zoom; }
        public void DebugSettings(bool open) { if (open) OpenSettings(false); else _hud.SettingsGo.SetActive(false); }
        public void DebugPause(bool on) => SetPaused(on);
        public void DebugLeave() => Leave();
        /// <summary>The panel about the game with the button for a fresh start at this stage; -1 closes it.</summary>
        public void DebugAbout(int stage) { ShowAbout(stage >= 0); if (stage > 0) _hud.AskReset(stage); }
        public void DebugDayTime(float c) { _dayClock = c; DayTargets(c, out _night, out _dusk); }
        public void DebugWeather(WeatherKind k) { _world.Weather = k; _weather.Set(k, true); }
        public void DebugStrike(float x) => _world.Strike(x);
        public void DebugWalk(int dir, float seconds) { _debugWalk = dir; _debugWalkUntil = Time.time + seconds; }
        int _debugWalk; float _debugWalkUntil;
        public void DebugJump() => _jumpQueued = true;
        public void DebugResult(MatchResult r) { _phase = Phase.GameOver; _overShown = true; _winner = r.Winner; _hud.Curtain.SetActive(false); _menu.ShowResult(r); }
        /// <summary>Lets the place have its turn now.</summary>
        public void DebugEvent() { _acted = false; _turns[0] = _turns[1] = 2; _shotFired = true; Settle(); PlaceActs(); }
        public void DebugFreezeTimer(bool on = true) => _frozen = on;
        /// <summary>Lets somebody say something, whether there is room for it or not.</summary>
        public Talk.Line DebugSay(Mole m, int side, int n, Mood mood, bool loud) => Say(m, side, n, mood, loud);
        public void DebugChat() => _chatT = 0;
        public Talk TalkView => _talk;
        bool _frozen;
        public void DebugPick(Mole m) { _team = m.Team; _active = m; }
        public void DebugTurn(int team) { _team = team; _active = _world.Moles.Find(m => m.Team == team && m.Alive); }
    }
}
