using System.Collections;
using System.Collections.Generic;
using Krotoboom.Core;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.Rendering.Universal;

namespace Krotoboom.Game
{
    /// <summary>What to play: a day of the campaign or a free match.</summary>
    public sealed class MatchSetup
    {
        public LevelDef Level;
        /// <summary>The place is only borrowed for a free match: no goals, no stars, everybody equally strong, no counting of shots.</summary>
        public bool Free;
        public bool VsBot;
        /// <summary>The computer of a free match: 0 = kind, 1 = usual, 2 = mean.</summary>
        public int Nerve = 1;
        /// <summary>The computer plays both teams (for the tests).</summary>
        public bool Demo;
        /// <summary>After which round the crate with the cyborg comes: -1 = left to chance, 0 = not at all.</summary>
        public int Crate = -1;
        public int Seed;
    }

    /// <summary>
    /// Runs the whole game: turns, shots, winning and losing. The other parts of this class take care of
    /// touches (Input), the computer opponent (Bot), what the simulation reports (Events), the picture (View)
    /// and the tests (Debug). Created automatically when the app starts.
    /// </summary>
    public sealed partial class GameManager : MonoBehaviour
    {
        enum Phase { Loading, Menu, Intro, Curtain, Play, Retreat, Settle, GameOver }

        const int MolesPerTeam = 3;
        const float TurnTime = 45f, RetreatTime = 3f;
        static readonly string[][] Names =
        {
            new[] { "Копуша", "Бур", "Нюх", "Совок", "Жора", "Тоша" },
            new[] { "Ямка", "Лопух", "Хвост", "Бублик", "Шмыг", "Кротя" },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GameManager>() != null) return;
            new GameObject("GameManager").AddComponent<GameManager>();
        }

        // --- the match ---
        MatchSetup _setup = new MatchSetup();
        /// <summary>The place where the match is, null = the towers.</summary>
        LevelDef Level => _setup.Level;
        /// <summary>The day of the campaign that is being played, null in a free match.</summary>
        LevelDef Today => _setup.Free ? null : _setup.Level;
        string _dayTune = "battle";
        GameMap _map;
        World _world;
        BlockPhysics _physics;
        float _acc;
        Phase _phase = Phase.Loading;
        int _team, _winner = -1;
        readonly int[] _turns = new int[2];
        Mole _active;
        float _timer, _settleTime, _settleTotal, _turnStart;
        System.Random _rng;
        readonly WeaponType[] _weaponOf = { WeaponType.Rocket, WeaponType.Rocket };
        WeaponType _weapon = WeaponType.Rocket;
        int _fuse = 3;
        bool _shotFired;
        int _hurtFoes, _hurtFriends;       // by the shot of this turn

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            EnhancedTouchSupport.Enable();
            _cam = Camera.main;
            if (_cam == null) _cam = new GameObject("Main Camera").AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Comic.Ink;
            _cam.nearClipPlane = -100; _cam.farClipPlane = 100;
            var data = _cam.GetUniversalAdditionalCameraData();
            if (data != null) { data.renderPostProcessing = false; data.renderShadows = false; }
            _cam.allowHDR = false;   // straight onto the screen: no picture in between, less work for a phone, cleaner colours
            _hud = new Hud();
            Gang.Found();
            _menu = new Menu(_hud);
            _hud.BuildLoading();
            Sound.Create().Cam = _cam;
            if (Application.isMobilePlatform) _pace = new Pace(Pace.Draw);
        }
        Pace _pace; readonly System.Diagnostics.Stopwatch _work = new System.Diagnostics.Stopwatch();

        IEnumerator Start()
        {
            yield return null; yield return null; // let the title picture show first
            NewMatch(new MatchSetup { VsBot = true, Seed = System.Environment.TickCount }, showMenu: true);
        }

        /// <summary>Shows the loading picture for a moment and builds the next match behind it.</summary>
        void Open(MatchSetup setup, bool showMenu) => StartCoroutine(OpenSoon(setup, showMenu));
        IEnumerator OpenSoon(MatchSetup setup, bool showMenu)
        {
            _phase = Phase.Loading;
            _hud.LoadingGo.SetActive(true);
            yield return null; yield return null;
            NewMatch(setup, showMenu);
        }

        bool _covered;   // the loading picture stays until everything behind it has taken its place: see the end of Update

        void NewMatch(MatchSetup setup, bool showMenu)
        {
            CloseMatch();
            _setup = setup;
            LevelDef lv = setup.Level, today = Today;
            _rng = new System.Random(setup.Seed);
            _map = lv != null ? lv.Build(setup.Seed, lv) : Maps.TwoTowers(setup.Seed, MolesPerTeam);
            _world = _map.Open();
            _world.InitWeather(_rng);
            if (lv != null) _world.Weather = _world.Forecast = lv.Weather?[0] ?? WeatherKind.Clear; // the first turn shows a place as it is meant to look
            var count = new int[2];
            foreach (var s in _map.Spawns)
            {
                int k = count[s.Team]++;
                string who = k < 3 ? MoleView.WhoIs(Names[s.Team][k], s.Team, k) : null;
                var m = _world.AddMole(s.Team, s.Team == 0 && who != null ? Gang.NameOf(who) : Names[s.Team][k], s.X, s.Y);
                m.Hero = who;
                if (today != null) m.Hp = today.Hp(s.Team, k);
            }
            today?.Arm(_world);
            _hud.NoSky = lv != null && lv.NoSky; if (_hud.NoSky) _world.Supply(WeaponType.Nuke, 0);
            foreach (var m in _world.Moles) _fullHp[m.Team] += m.Hp;

            _root = new GameObject("Match").transform;
            _physics = new BlockPhysics(_map.Mask, _root, _world.G);
            _world.Physics = _physics;
            _dayClock = lv != null ? lv.Hour : (float)_rng.NextDouble() * .35f;
            BuildViews();

            _team = today != null ? 0 : _rng.Next(2);
            _dayTune = lv != null ? lv.Music : _rng.Next(3) == 0 ? "carnival" : "battle";
            _winner = -1;
            _turns[0] = _turns[1] = 0; _wrecked = _wreckMark = _drowned = 0; _beaten.Clear();
            _weaponOf[0] = _weaponOf[1] = _weapon = WeaponType.Rocket;
            _active = _world.Moles.Find(m => m.Team == _team);
            _covered = true;
            PlanCrate(showMenu);
            if (showMenu) ShowMenu();
            else { _menu.Hide(); if (lv != null) Introduce(); else BeginTurn(); }
            JumpCamera();
        }

        float _introT;
        const float IntroTime = 3.1f;

        /// <summary>A day opens with a look at the whole place and its name; a tap goes on.</summary>
        void Introduce()
        {
            _phase = Phase.Intro; _introT = 0;
            _hud.ShowTitle(!_setup.Free ? $"ДЕНЬ {Level.Day}" : _setup.VsBot ? "ПРОТИВ БОТА" : "ВДВОЁМ", Level.Title.ToUpper());
            Sound.Ui("whoosh"); Sound.I?.PlayMusic(_dayTune);
        }

        void EndIntro()
        {
            if (_phase != Phase.Intro) return;
            _hud.HideTitle(); BeginTurn();
        }

        void CloseMatch()
        {
            Time.timeScale = 1f; _slowUntil = 0;
            _physics?.Dispose(); _physics = null;
            DropViews();
            if (_root != null) Destroy(_root.gameObject);
            _hud.ClearTags(); _hud.Curtain.SetActive(false); _hud.HideTitle(true); _hud.HideNews(); _hud.WeaponMenuGo.SetActive(false);
            _hud.PauseGo.SetActive(false); _hud.SettingsGo.SetActive(false); _hud.AboutGo.SetActive(false);
            _ghost?.Destroy(); _ghost = null; _ghostOn = false;
            _acc = 0; _settleTime = _settleTotal = 0; _leaving.Clear(); _twangs.Clear(); _ropeTold.Clear(); _cableHit = -9; _shotFired = _aiming = false; _aimPointer = _panPointer = int.MinValue; _botTask = null; _dropTask = null; _watchUntil = 0; _builtAt = -99;
            _fullHp[0] = _fullHp[1] = 0; _hurt.Clear();
        }

        WeatherKind Allowed(WeatherKind k)
        {
            var w = Level?.Weather;
            return w == null || System.Array.IndexOf(w, k) >= 0 ? k : w[_rng.Next(w.Length)];
        }

        // ---------------- turns ----------------

        readonly List<WeaponType> _brought = new List<WeaponType>();

        void BeginTurn()
        {
            _active = _world.NextMole(_team);
            if (_active == null) { GameOver(); return; }
            var before = _world.Weather;
            _world.NextTurnWeather(_rng);
            if (Level?.Weather != null) { _world.Weather = Allowed(_world.Weather); _world.Forecast = Allowed(_world.Forecast); }
            _weather.Set(_world.Weather);
            _turnStart = Time.time; _acted = false;
            _timer = TurnTime;
            _turns[_team]++; _brought.Clear(); bool wasDark = _world.Dark > 0; _world.TakeTurn(_team, _brought);
            if (_world.Dark > 0) { _world.Weather = WeatherKind.Clear; _weather.Set(WeatherKind.Clear); }    // the great bomb has swept the sky
            _shotFired = _aiming = _followUser = false; _aimPower = 0;
            _hurtFoes = _hurtFriends = 0; _judged = false; _chatT = BotTurn ? Random.Range(.4f, 2.6f) : Random.Range(2.4f, 5.5f);
            _weapon = _weaponOf[_team];
            if (!_world.Has(_team, _weapon)) _weapon = WeaponType.Rocket;
            if (_ironWaits[_team] && _world.Has(_team, WeaponType.Cyborg)) _weapon = WeaponType.Cyborg;     // somebody has found him and there was no time to set him up
            _phase = Phase.Curtain;
            _views[_active].Rig.Reload();
            if (_turns[0] + _turns[1] > 1) _dayClock = (_dayClock + (Level?.HourStep ?? 1f / 14f)) % 1f;
            bool first = _turns[0] + _turns[1] == 1, steady = Level?.Weather != null && Level.Weather.Length == 1;
            string sky = TimeOfDayName(_dayClock);
            sky += _world.Weather != before && !first ? $". Погода меняется: {World.WeatherName(_world.Weather).ToLower()}" : $". {World.WeatherName(_world.Weather)}";
            if (!BotTurn && !steady) sky += $". Дальше {World.WeatherName(_world.Forecast).ToLower()}";
            if (_map.Space) sky = "Луна. Ни ветра, ни совести";
            if (_world.Dark > 0) sky = _map.Space ? $"Темно. Землю включат {InTurns(_world.Dark)}" : $"{(_moonDied ? "Луна перегорела. Новую" : "Солнце перегорело. Новое")} ввернут {InTurns(_world.Dark)}";
            else if (wasDark) sky = _map.Space ? "Землю включили. Снова видно, кто где" : "Свет дали! Лампочку поменяли";
            if (_brought.Count > 0) sky = (wasDark && _world.Dark == 0 ? "Свет дали! " : "") + "Подвезли тяжёлое: " + string.Join(", ", _brought.ConvertAll(w => Weapons.Name(w).ToLower()));
            bool wait = !_setup.VsBot || first;
            _hud.ShowTurn(_team, _team == 0 ? "ХОД КРАСНЫХ" : "ХОД СИНИХ", _views[_active].Who, _active.Name, sky, wait && !BotTurn);
            _curtainAuto = wait && !BotTurn ? 1e9f : BotTurn ? 1.15f : 1.5f;
            Sound.Ui("turn");
            DayTargets(_dayClock, out float dark, out _);
            Sound.I?.PlayMusic(Level == null && dark > .6f || _world.Dark > 0 ? "night" : _dayTune);
            bool early = Today != null && Today.Day < 4;
            _botStage = 0; _botWalks = _botSlips = 0; _botWashed = false; _botHook = true; _botTask = null; _botHide = 0; _botFetch = _rng.NextDouble() < (early ? .55f : .9f) ? 3 : 0; _botJumps = !early && _rng.NextDouble() < .5f; _botIrons = 2;
            _ghostOn = false;
        }

        static string InTurns(int n) => n <= 1 ? "к следующему ходу" : n < 5 ? $"через {n} хода" : $"через {n} ходов";

        void LiftCurtain()
        {
            if (_phase != Phase.Curtain) return;
            _hud.Curtain.SetActive(false); _phase = Phase.Play;
            _movedAt = Time.time + .5f; // a look at the mole whose turn it is before the camera goes over to the enemies
            string words = BotTurn ? null : CrateWords(); _ironWaits[_team] = false;
            if (BotTurn || !Settings.Hints) return;
            var mine = _world.Moles.FindAll(m => m.Alive && m.Team == _team);
            string alarm = !_world.Has(_team, WeaponType.Soda) ? null : mine.Exists(m => _world.FireNear(m, out _)) ? "Горим! Содомёт погасит и не займёт ход"
                : mine.Exists(m => _world.AcidNear(m, out _)) ? "Кислота! Содомёт смоет и не займёт ход" : mine.Exists(m => m.Oil > .4f) ? "Крот в нефти. Содомёт отмоет, пока никто не поджёг" : null;
            alarm ??= words;
            if (alarm == null && _world.Moles.Exists(m => m.Iron && m.Alive && m.Team != _team) && Once("iron")) alarm = "Железо боится кислоты: киборга она ест втрое быстрее";
            if (alarm == null && _world.Wells.Count > 0 && Once("oil")) alarm = "Чёрные пятна под землёй это нефть. Взорвите, и ударит фонтан";
            if (alarm == null && _world.Cables.Count > 0) alarm = Once("ropes") ? "Чужой трос рвётся с двух-трёх попаданий. Цельтесь!" : Once("ropes_own") ? "Свои тросы пропускают ваши снаряды, чужие ловят" : null;
            if (alarm != null) { Say(alarm, 4.5f); _movedAt = Time.time + 3.4f; }
        }

        /// <summary>Something that is worth telling once in a lifetime: true the first time.</summary>
        static bool Once(string what)
        {
            if (Coach.Off || PlayerPrefs.GetInt("told_" + what, 0) != 0) return false;
            PlayerPrefs.SetInt("told_" + what, 1); PlayerPrefs.Save();
            return true;
        }

        void Settle() { _phase = Phase.Settle; _settleTime = 0; _aiming = false; _aimPointer = int.MinValue; _hud.WeaponMenuGo.SetActive(false); }

        bool _acted;
        /// <summary>When both teams have moved the place itself has its turn: kegs from the sky, a flood, an eruption.</summary>
        bool PlaceActs()
        {
            var e = Level?.Event ?? DayEvent.None;
            int over = _turns[0] - LevelDef.DoomAfter;
            foreach (var m in _world.Moles) if (m.Alive && m.Hp <= 0) Kill(m);
            if (Beaten(0) || Beaten(1)) return false;
            if (CrateComes()) return true;
            if (_turns[0] != _turns[1] || _acted || e == DayEvent.None && over < 0) return false;
            _acted = true;
            if (e != DayEvent.None) _world.Happen(e, _map, _turns[0]);
            if (over >= 0) _world.Happen(e = DayEvent.Doom, _map, over);
            string say = e switch
            {
                DayEvent.Kegs => "ПОСЫЛКА С НЕБА", DayEvent.Eruption => "ВУЛКАН ПЛЮЁТСЯ", DayEvent.Flood => "ВОДА ПРИБЫВАЕТ",
                DayEvent.MarshGas => "БОЛОТО БУЛЬКАЕТ", DayEvent.Meteors => "ЗВЕЗДОПАД", DayEvent.Doom => over == 0 ? "НЕБЕСАМ НАДОЕЛО ЖДАТЬ" : "НЕБО ПАДАЕТ", _ => "",
            };
            PlaceSays(e, say);
            return true;
        }

        void EndTurn()
        {
            Tally();
            // Moles knocked to zero health become tombstones.
            foreach (var m in _world.Moles) if (m.Alive && m.Hp <= 0) Kill(m);
            Take(_weapon);
            if (Beaten(0) || Beaten(1)) { GameOver(); return; }
            _team = 1 - _team;
            BeginTurn();
        }

        bool Beaten(int team) => !_world.Moles.Exists(m => m.Team == team && m.Alive);

        // Those who have nothing left take leave in front of everybody, one group of neighbours after another.
        const float ByeTime = .98f, GraveTime = 1.35f, Stagger = .16f;
        readonly List<Mole> _leaving = new List<Mole>(); float _leaveT, _leaveWait;
        bool Doomed => _world.Moles.Exists(m => m.Alive && m.Hp <= 0);

        /// <summary>Is somebody saying goodbye? The turn does not go on until the graves stand.</summary>
        bool Farewell(float dt)
        {
            if (_leaving.Count == 0)
            {
                foreach (var m in _world.Moles) if (m.Alive && m.Hp <= 0 && (_leaving.Count == 0 || Mathf.Abs(m.X - _leaving[0].X) < 300 && Mathf.Abs(m.Y - _leaving[0].Y) < 170)) _leaving.Add(m);
                _leaveT = _leaveWait = 0; _followUser = false;
                return _leaving.Count > 0;
            }
            // First the camera comes over.
            if (_leaveT == 0 && (_leaveWait += dt) < 1.5f && (LeavingAt - _at).sqrMagnitude > 170 * 170) return true;
            float was = _leaveT; _leaveT += dt;
            if (was < ByeTime && _leaveT >= ByeTime) Say(LastWords());
            for (int i = 0; i < _leaving.Count; i++) if (was < ByeTime + i * Stagger && _leaveT >= ByeTime + i * Stagger && _leaving[i].Alive) Kill(_leaving[i]);
            if (_leaveT > ByeTime + (_leaving.Count - 1) * Stagger + GraveTime) { _leaving.Clear(); _settleTime = 1.5f; }
            return true;
        }

        Vector2 LeavingAt { get { Vector2 at = default; foreach (var m in _leaving) at += new Vector2(m.X, m.Y + 54); return at / Mathf.Max(1, _leaving.Count); } }

        static readonly string[] One = { "сдаёт лопату", "уходит в подполье", "отправляется к червям", "покидает карнавал", "теперь часть пейзажа", "роет уже на том свете", "больше не копает", "бабахнет в другой раз" },
            Many = { "сдают лопаты", "уходят в подполье", "отправляются к червям", "покидают карнавал", "теперь часть пейзажа" }, Wet = { "идёт ко дну", "пускает пузыри", "кормит рыб" },
            Hot = { "принимает горячую ванну", "теперь с хрустящей корочкой", "идёт на переплавку" }, Void = { "выходит в открытый космос" },
            High = { "изучает облака изнутри", "спускается без лифта", "сдаёт объект досрочно", "проверяет, есть ли парашют" };
        int _wordsAt = -1;
        int NextWords { get { if (_wordsAt < 0) _wordsAt = Random.Range(0, 100); return ++_wordsAt; } }
        string SunkWords(Mole m) { var s = m.Iron && !_map.Lava && !_map.Sky && !_map.Space ? RustyWet : _map.Lava ? Hot : _map.Space ? Void : _map.Sky ? High : Wet; return m.Name + " " + s[NextWords % s.Length]; }
        string LastWords()
        {
            int at = NextWords;
            string who = _leaving[0].Name;
            for (int i = 1; i < _leaving.Count; i++) who += (i == _leaving.Count - 1 ? " и " : ", ") + _leaving[i].Name;
            if (_leaving.Count == 1 && _leaving[0].Iron) return who + " " + Rusty[at % Rusty.Length];
            return who + " " + (_leaving.Count == 1 ? One[at % One.Length] : Many[at % Many.Length]);
        }

        void Kill(Mole m)
        {
            m.Alive = false; m.DigTime = 0;
            if (m.Iron) { Scrap(m); return; }
            Sound.At("death", new Vector2(m.X, m.Y), .9f, .05f);
            _vfx.Vanish(m.X, m.Y, DirtAt(m.X, m.Y - 6));
            _vfx.Word("grob", m.X, m.Y + 108, 40, 3, 1.3f); Buried(m);
        }

        void GameOver()
        {
            _phase = Phase.GameOver; Tally();
            bool a = Beaten(0), b = Beaten(1);
            _winner = a == b ? -1 : a ? 1 : 0;
            _hud.WeaponMenuGo.SetActive(false);
            _overT = 0; _overShown = false; _followUser = false; CountCrates();
            SlowMo(.5f);
            bool lost = _setup.VsBot && _winner != 0;
            Sound.I?.PlayMusic("menu", lost ? 5.2f : 4.6f); Sound.Ui(lost ? "defeat" : "victory");
        }

        float _overT; bool _overShown;

        /// <summary>The winners dance for a moment, then the results come up.</summary>
        void UpdateOver()
        {
            float was = _overT; _overT += Time.unscaledDeltaTime;
            if (was < .55f && _overT >= .55f && _winner >= 0) Wish(_world.Moles.Find(m => m.Alive && m.Team == _winner && Fits(m, m.Facing, 3, out _)), Mood.Gloat, 0, true);
            if (_overShown || _overT < 2.2f) return;
            _overShown = true;
            _menu.ShowResult(BuildResult());
        }

        // ---------------- what the gang is paid for ----------------

        int _wrecked, _wreckMark, _drowned;
        readonly Dictionary<Mole, int> _beaten = new Dictionary<Mole, int>();

        /// <summary>At the end of a turn: what broke while the reds had theirs is their work.</summary>
        void Tally() { if (_team == 0) _wrecked += _world.Wrecked - _wreckMark; _wreckMark = _world.Wrecked; }

        /// <summary>Somebody is gone. In a turn of the reds it goes down to whoever had it.</summary>
        void Fallen(Mole m)
        {
            if (m.Team == 0 || m.Iron || _team != 0 || _active == null || _active.Team != 0) return;
            _beaten.TryGetValue(_active, out int n); _beaten[_active] = n + 1;
            if (m.Drowned && !_map.Lava && !_map.Sky && !_map.Space) _drowned++;
        }

        Payday PayGang(MatchResult r, bool repeat)
        {
            if (_setup.Demo) return null;
            var team = new Dictionary<string, (bool, int)>();
            int alive = 0, stars = 0;
            foreach (var m in _world.Moles)
            {
                if (m.Team != 0 || m.Hero == null || m.Iron) continue;
                if (m.Alive) alive++;
                _beaten.TryGetValue(m, out int n); team[m.Hero] = (m.Alive, n);
            }
            for (int i = 0; i < 3; i++) if (r.Star[i]) stars |= 1 << i;
            return Gang.Settle(new FightFacts { VsBot = _setup.VsBot, Won = _winner == 0, Repeat = repeat, Turns = _turns[0], Wrecked = _wrecked, Alive = alive }, Today, stars, team, _drowned);
        }

        MatchResult BuildResult()
        {
            bool repeat = Today != null && Progress.Won(Today.Day);
            Gang.Found();       // before the first stars are kept
            var r = new MatchResult { Winner = _winner, VsBot = _setup.VsBot, Level = Today, Place = Level, Turns = Today != null ? _turns[0] : Mathf.Max(_turns[0], _turns[1]) };
            int lost = 0;
            foreach (var m in _world.Moles) if (m.Team == 0 && !m.Alive && !m.Iron) lost++;     // a cyborg is not one of the family
            r.Lost = lost;
            if (Today != null)
            {
                r.Star[0] = _winner == 0;
                r.Star[1] = _winner == 0 && lost <= (Level.MayLoseOne ? 1 : 0);
                r.Star[2] = _winner == 0 && _turns[0] <= Level.Turns;
                r.First = _winner == 0 && !Progress.Won(Level.Day);
                r.Best = Progress.Save(Level.Day, r.Star);
            }
            r.Pay = PayGang(r, repeat);
            return r;
        }

        // ---------------- shots ----------------

        bool CanFire => !_shotFired && _phase == Phase.Play && _active != null && _active.Alive && _active.Hp > 0;

        /// <summary>The shovel, the teleport, the soda gun, the hook and the cyborg only help: the team remembers what it fights with.</summary>
        void Take(WeaponType w)
        {
            _weapon = w; _ghostOn = false;
            if (!(w is WeaponType.Dig or WeaponType.Teleport or WeaponType.Soda or WeaponType.Grapnel or WeaponType.Cyborg)) _weaponOf[_team] = w;
        }

        /// <summary>The last of the soda foam is out and the turn goes on: what the mole held before is back in its paws.</summary>
        void PutSodaAway()
        {
            if (_weapon != WeaponType.Soda || BotTurn || _aiming || Bursting || _world.Has(_team, _weapon)) return;
            Take(Before());
            _movedAt = Time.time + .5f;
            Say($"Пена кончилась, в лапах снова {Weapons.Name(_weapon).ToLower()}"); Sound.Ui("select", .6f);
        }

        void Fire()
        {
            if (!CanFire) return;
            float deg = _aimAngle * Mathf.Rad2Deg;
            var rig = _views[_active].Rig;
            if (_weapon == WeaponType.Dig)
            {
                // Digging is a move, not an attack: the turn goes on.
                if (_active.DigTime <= 0) _world.Fire(_active, _weapon, _aimAngle, _aimPower, 0);
                return;
            }
            if (_weapon == WeaponType.Soda)
            {
                if (!_world.Has(_team, _weapon)) { Say("Содовая пена кончилась"); return; }
                rig.Fire(_weapon, Mirror(deg), 1);
                _world.Fire(_active, _weapon, _aimAngle, 1, 0);
                return;
            }
            if (_weapon == WeaponType.Grapnel) { FireHook(); return; }
            if (Weapons.Targeted(_weapon) || _weapon == WeaponType.Skip) return;
            if (Weapons.Upward(_weapon) && !_world.SkyOpen(_active, _aimAngle, out float cx, out float cy))
            {
                Say(_map.Back != null ? "Под землёй неба не видно" : "Мешает крыша. Выйдите под открытое небо", 2.8f); Sound.Ui("deny"); _vfx.Ring(cx, cy, 90, 26, .45f, Comic.Red, Vfx.Top);
                return;
            }
            rig.Fire(_weapon, Mirror(deg), _aimPower);
            _world.Fire(_active, _weapon, _aimAngle, _aimPower, _weapon == WeaponType.Dynamite ? 4 : _fuse);
            Fired();
            if (Weapons.Upward(_weapon)) _timer = 4.2f;                 // a little longer to get under a roof
        }

        /// <summary>Everything that is chosen by tapping the map.</summary>
        void CallAt(float x, float y)
        {
            if (!CanFire || !Weapons.Targeted(_weapon)) return;
            var rig = _views[_active].Rig;
            if (_weapon == WeaponType.Cyborg) { SetIron(x, y); return; }
            if (_weapon == WeaponType.Teleport)
            {
                if (!_world.TeleportSpot(x, y, out _, out _)) { Say("Сюда нельзя"); Sound.Ui("deny"); _vfx.Ring(x, y, 60, 20, .3f, Comic.Red, Vfx.Top); return; }
                rig.Fire(_weapon, 0, 1);
                _world.Teleport(_active, x, y);
                Fired(); _timer = 1.2f;
                return;
            }
            if (Mathf.Abs(x - _active.X) > 4) _active.Facing = x > _active.X ? 1 : -1;
            rig.Fire(_weapon, 0, 1);
            _world.Call(_active, _weapon, x);
            Fired();
        }

        void Fired()
        {
            _shotFired = true; _phase = Phase.Retreat; _timer = RetreatTime; _followUser = false; _shotAt = Time.time;
            _hud.WeaponMenuGo.SetActive(false);
        }
        float _shotAt;

        bool Bursting => _active != null && _world.Bursts.Exists(b => b.OwnerId == _active.Id);

        // ---------------- frame ----------------

        /// <summary>The screen stays on while somebody plays; in the menu, in a pause and while a turn waits for a tap the phone may fall asleep.</summary>
        void KeepAwake()
        {
            bool idle = _phase == Phase.Menu || _phase == Phase.GameOver && _overShown || _phase == Phase.Curtain && _curtainAuto > 60 || _hud.PauseGo.activeSelf || _hud.SettingsGo.activeSelf || _hud.AboutGo.activeSelf;
            int want = idle ? SleepTimeout.SystemSetting : SleepTimeout.NeverSleep;
            if (_awake != want) Screen.sleepTimeout = _awake = want;
        }
        int _awake = SleepTimeout.NeverSleep;

        void Update()
        {
            if (_phase == Phase.Loading || _world == null) { _hud.Tick(_cam, Time.deltaTime); return; }
            _pace?.Tick(Time.unscaledDeltaTime, (float)_work.Elapsed.TotalSeconds); _work.Restart();
            UpdateTimeScale();
            float dt = _covered ? World.Dt : Time.deltaTime;       // the time of loading is not a part of the match
            if (Mathf.Abs(dt - World.Dt) < .004f) dt = World.Dt;   // a steady picture on a steady screen
            HandleInput();
            if (_phase == Phase.Loading) return;
            if (Time.time < _debugWalkUntil) _walkDir = _debugWalk;
            if (_phase == Phase.Intro) { _introT += dt; if (_introT > IntroTime) EndIntro(); }
            if (_phase == Phase.Curtain) { _curtainAuto -= dt; if (_curtainAuto <= 0) LiftCurtain(); }
            if (BotTurn && (_phase == Phase.Play && !_shotFired || _phase == Phase.Retreat && _botHide != 0)) BotUpdate(dt);

            if (_phase == Phase.Play || _phase == Phase.Retreat)
            {
                if (_phase == Phase.Retreat && Bursting) _timer = Mathf.Max(_timer, RetreatTime * .8f);
                else if (!_frozen) _timer -= dt;
                if (_timer <= 0) Settle();
                else if (_phase == Phase.Play) { PutSodaAway(); PutSpannerAway(); }
                // The turn ends at once for a mole that has nothing left (a fall, fire, its own blast).
                if (_active != null && (!_active.Alive || _active.Hp <= 0)) { _active.DigTime = 0; Settle(); }
            }

            // Fixed-step simulation. Fire and acid wait while somebody is thinking, says goodbye or dances.
            _world.FireWaits = _phase is Phase.Intro or Phase.Curtain or Phase.Play or Phase.GameOver || _leaving.Count > 0;
            _acc += Mathf.Min(dt, .1f);
            int ticks = 0;
            while (_acc >= World.Dt * .999f && ticks < 6)
            {
                bool control = _phase == Phase.Play || _phase == Phase.Retreat;
                using (StepTime.Auto()) _world.Step(control ? _active : null, control && !_aiming ? _walkDir : 0, control && _jumpQueued, control && _flipQueued);
                _jumpQueued = _flipQueued = false;
                _acc -= World.Dt; ticks++;
            }
            if (ticks == 6) _acc = 0;

            if (_phase == Phase.Settle)
            {
                if (_leaving.Count == 0) _settleTime = _world.IsSettled(_settleTotal) ? _settleTime + dt : 0;
                _settleTotal += dt;
                if (!_judged && _settleTime > .3f) Judge();
                // Let the player take in the damage before the next turn, but never let a turn hang.
                if (_leaving.Count > 0 || _settleTime > (Doomed ? .7f : 1.4f) && !_hud.NewsOn && !Listening || _settleTotal > 16f)
                    if (!Farewell(dt)) { _settleTotal = _settleTime = 0; if (!PlaceActs()) EndTurn(); }
            }
            if (_phase == Phase.GameOver) UpdateOver();

            using (EventTime.Auto()) ConsumeEvents();
            UpdateViews(dt);
            using (HudTime.Auto()) UpdateHud(dt);
            KeepAwake();
            if (_covered) { _covered = false; _hud.LoadingGo.SetActive(false); }
        }

        void LateUpdate() => _work.Stop();

        // Shown by the profiler; next to nothing in a release build.
        static readonly ProfilerMarker StepTime = new ProfilerMarker("Kroto.Step"), EventTime = new ProfilerMarker("Kroto.Events"), HudTime = new ProfilerMarker("Kroto.Hud"),
            MoleTime = new ProfilerMarker("Kroto.Moles"), BlockTime = new ProfilerMarker("Kroto.Blocks"), GroundTime = new ProfilerMarker("Kroto.Ground"), ShotTime = new ProfilerMarker("Kroto.Shots"),
            FxTime = new ProfilerMarker("Kroto.Fx"), SceneTime = new ProfilerMarker("Kroto.Scenery"), LightTime = new ProfilerMarker("Kroto.Light");
    }
}
