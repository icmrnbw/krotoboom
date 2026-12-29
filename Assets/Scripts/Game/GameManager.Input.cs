using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Krotoboom.Game
{
    /// <summary>Fingers, mouse and keys: aiming like a slingshot, moving the camera, pressing plates.</summary>
    public sealed partial class GameManager
    {
        /// <summary>Lost = the phone took the finger away (a call, the bar with notices, a swipe back): nothing it was about to do is done.</summary>
        struct Ptr { public int Id; public Vector2 Pos; public bool Began, Ended, Lost; }
        readonly List<Ptr> _ptrs = new List<Ptr>(), _free = new List<Ptr>();
        readonly HashSet<int> _uiPointers = new HashSet<int>();
        int _aimPointer = int.MinValue, _panPointer = int.MinValue, _tapPointer = int.MinValue;
        bool _aiming, _pulled;
        Vector2? _aimFrom;   // where the finger went down: the picture moves while it aims, the shot must not
        float _aimAngle, _aimPower, _pinchDist, _tapStartTime, _lastJumpTap = -1;
        Vector2 _lastPan, _tapStart;
        int _walkDir;
        bool _jumpQueued, _flipQueued;

        void CollectPointers()
        {
            _ptrs.Clear();
            foreach (var t in Touch.activeTouches)
            {
                var ph = t.phase;
                _ptrs.Add(new Ptr
                {
                    Id = t.touchId, Pos = ph == UnityEngine.InputSystem.TouchPhase.Began ? t.startScreenPosition : t.screenPosition, // a quick finger is on its way already
                    Began = ph == UnityEngine.InputSystem.TouchPhase.Began,
                    Ended = ph == UnityEngine.InputSystem.TouchPhase.Ended || ph == UnityEngine.InputSystem.TouchPhase.Canceled,
                    Lost = ph == UnityEngine.InputSystem.TouchPhase.Canceled
                });
            }
            if (_ptrs.Count == 0 && Mouse.current != null)
            {
                var m = Mouse.current;
                if (m.leftButton.isPressed || m.leftButton.wasReleasedThisFrame)
                    _ptrs.Add(new Ptr { Id = -1, Pos = m.position.ReadValue(), Began = m.leftButton.wasPressedThisFrame, Ended = m.leftButton.wasReleasedThisFrame });
                float scroll = m.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > .01f) _zoom = Mathf.Clamp(_zoom * (scroll > 0 ? .9f : 1.1f), 120f, Widest);
            }
        }

        /// <summary>
        /// The Back key of a phone, which arrives as Escape. An action and not Keyboard.current: a phone may get its keyboard
        /// only with the first press, and a swipe from the edge presses and lets go within one frame.
        /// </summary>
        readonly InputAction _back = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
        void OnEnable() => _back.Enable();
        void OnDisable() => _back.Disable();

        void HandleInput()
        {
            CollectPointers();
            _walkDir = 0;
            var kb = Keyboard.current;
            bool back = _back.WasPressedThisFrame();
            if (HandlePanels(back)) return;
            if (_menu.Open) { HandleMenu(back); return; }
            if (_phase == Phase.GameOver) return;
            if (_phase == Phase.Intro)
            {
                bool on = back || kb != null && kb.spaceKey.wasPressedThisFrame;
                foreach (var p in _ptrs) if (p.Began) on = true;
                if (on && _introT > .35f) { EndIntro(); Sound.Ui("click", .6f); }
                return;
            }
            if (back) { if (_hud.WeaponMenuGo.activeSelf) { _hud.WeaponMenuGo.SetActive(false); Sound.Ui("click"); } else SetPaused(true); return; }

            if (_phase == Phase.Curtain)
            {
                foreach (var p in _ptrs) if (p.Began) { if (_hud.BtnPause.Tap(p.Pos)) SetPaused(true); else { LiftCurtain(); Sound.Ui("click", .6f); } break; }
                if (kb != null && kb.spaceKey.wasPressedThisFrame) LiftCurtain();
                return;
            }

            bool canAct = (_phase == Phase.Play || _phase == Phase.Retreat) && !BotTurn;
            bool pouring = canAct && Bursting;

            // Pinch zoom with two fingers that press nothing.
            _free.Clear();
            foreach (var p in _ptrs) if (!_uiPointers.Contains(p.Id) && p.Id != _aimPointer && !(p.Began && IsOverUi(p.Pos))) _free.Add(p);
            if (_free.Count >= 2)
            {
                float d = Vector2.Distance(_free[0].Pos, _free[1].Pos); Vector2 mid = (_free[0].Pos + _free[1].Pos) * .5f;
                if (_pinchDist > 0)
                {
                    ZoomAt(mid, Mathf.Clamp(_zoom * _pinchDist / Mathf.Max(1, d), 120f, Widest));
                    Pan(mid - _lastPan);
                }
                _pinchDist = d; _lastPan = mid;
                _panPointer = _tapPointer = int.MinValue;
            }
            else _pinchDist = 0;

            foreach (var p in _ptrs)
            {
                if (p.Began)
                {
                    bool near = canAct && CanFire && _aimPointer == int.MinValue && NearActive(p.Pos);
                    if (IsOverUi(p.Pos)) { _uiPointers.Add(p.Id); OnUiTap(p.Pos); }
                    else if (pouring && _aimPointer == int.MinValue) { _aimPointer = p.Id; _aimFrom = null; } // the hose is still running: swing it round
                    else if (near && _hud.WeaponMenuGo.activeSelf) _hud.WeaponMenuGo.SetActive(false);
                    else if (near && Weapons.Placed(_weapon)) Fire();       // put it down at the mole's feet
                    else if (near && Weapons.Aimed(_weapon)) { _aimPointer = p.Id; _aimFrom = p.Pos; _aiming = true; _pulled = false; _aimPower = 0; _hud.WeaponMenuGo.SetActive(false); }
                    else if (_free.Count < 2)
                    {
                        _panPointer = p.Id; _lastPan = p.Pos;
                        _tapPointer = p.Id; _tapStart = p.Pos; _tapStartTime = Time.unscaledTime;
                    }
                }

                if (_uiPointers.Contains(p.Id))
                {
                    if (canAct && !p.Ended && _hud.BtnLeft.Hit(p.Pos)) _walkDir = -1;
                    if (canAct && !p.Ended && _hud.BtnRight.Hit(p.Pos)) _walkDir = 1;
                }
                else if (p.Id == _aimPointer)
                {
                    UpdateAim(p.Pos);
                    if (!_aiming && pouring && _aimPower > .06f) _world.Steer(_active, _aimAngle, _aimPower);
                    if (p.Ended)
                    {
                        _aimPointer = int.MinValue;
                        bool shoot = _aiming && !p.Lost && _aimPower > .06f && _phase == Phase.Play;
                        if (_aiming && !shoot && !_pulled && !p.Lost) Say("Тяните от крота назад, чтобы прицелиться", 2.4f);
                        _aiming = false;
                        if (shoot) { Fire(); Teach(Coach.Step.Aim); Coach.Shot(); }
                    }
                }
                else if (p.Id == _panPointer && _free.Count < 2)
                {
                    Vector2 delta = p.Pos - _lastPan;
                    if (_followUser || (p.Pos - _tapStart).magnitude > Screen.height * .012f) { Pan(delta); _lastPan = p.Pos; }
                }

                if (p.Ended && p.Id == _tapPointer)
                {
                    _tapPointer = int.MinValue;
                    if (!p.Lost && Vector2.Distance(p.Pos, _tapStart) < Screen.height * .03f && Time.unscaledTime - _tapStartTime < .5f) OnMapTap(p.Pos, canAct);
                }
                if (p.Ended)
                {
                    _uiPointers.Remove(p.Id);
                    if (p.Id == _panPointer) _panPointer = int.MinValue;
                }
            }
            if (_ptrs.Count == 0) { _uiPointers.Clear(); _panPointer = _tapPointer = int.MinValue; if (_aimPointer != int.MinValue) { _aimPointer = int.MinValue; _aiming = false; } }

            // Keyboard (editor and desktop testing)
            if (kb != null && canAct)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) _walkDir = -1;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) _walkDir = 1;
                if (kb.enterKey.wasPressedThisFrame) _jumpQueued = true;
                if (kb.backspaceKey.wasPressedThisFrame) _flipQueued = true;
            }
            if (_active != null && _active.Iron) _walkDir = 0;
            // Whoever walks wants to see where.
            if (_walkDir != 0) { if (_walkWas == 0) _followUser = false; _movedAt = Time.time; _watchUntil = 0; }
            _walkWas = _walkDir;
        }

        int _walkWas; float _movedAt = -9;

        void Pan(Vector2 pixels)
        {
            float k = _cam.orthographicSize * 2f / Screen.height;
            _at -= pixels * k; _followUser = true; _glide = null;
        }

        void ZoomAt(Vector2 screen, float zoom)
        {
            // What is under the fingers stays there.
            Vector2 off = (screen - new Vector2(Screen.width, Screen.height) * .5f) * (2f / Screen.height);
            _at += off * (_cam.orthographicSize - zoom);
            _zoom = zoom; _cam.orthographicSize = zoom; _followUser = true; _glide = null;
        }

        bool IsOverUi(Vector2 s)
        {
            if (_hud.WeaponMenuGo.activeSelf && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_hud.WeaponMenuGo.transform, s, Ui.HitCamera)) return true;
            return OnButton(s) || _hud.OnBadge(s, out bool edge) && edge;
        }
        bool OnButton(Vector2 s) => _hud.BtnLeft.Hit(s) || _hud.BtnRight.Hit(s) || _hud.BtnJump.Hit(s) || _hud.BtnWeapon.Hit(s) || _hud.BtnFuse.Hit(s) || _hud.BtnSkip.Hit(s) || _hud.BtnPause.Hit(s);

        void OnMapTap(Vector2 screen, bool canAct)
        {
            if (_hud.WeaponMenuGo.activeSelf) { _hud.WeaponMenuGo.SetActive(false); return; }
            if (!canAct || !CanFire || !Weapons.Targeted(_weapon) || _seeking) return;
            var w = _cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10));
            if (_weapon == WeaponType.Teleport && CrateUnder(screen, w) && _world.BesideCrate(out float bx, out float by)) CallAt(bx, by);
            else if (_weapon == WeaponType.Cyborg) TryIron(w.x, w.y); else CallAt(w.x, w.y);
        }

        void OnUiTap(Vector2 s)
        {
            if (_hud.BtnPause.Tap(s)) { SetPaused(true); return; }
            if (BotTurn) return;
            if (_hud.WeaponMenuGo.activeSelf)
            {
                for (int i = 0; i < _hud.BtnWeapons.Length; i++)
                    if (_hud.BtnWeapons[i].Tap(s) && CanFire)
                    {
                        if (!AllowedWeapon(Hud.MenuWeapons[i])) { _hud.Refuse(Hud.MenuWeapons[i], _active.Iron); Sound.Ui("deny"); return; }
                        Take(Hud.MenuWeapons[i]); _hud.WeaponMenuGo.SetActive(false); Sound.Ui("select");
                        _followUser = false; _movedAt = -9; return; // back to the mole, or over to the enemies if they are to be tapped
                    }
            }
            bool canAct = _phase == Phase.Play || _phase == Phase.Retreat;
            if (canAct && _hud.BtnJump.Tap(s))
            {
                if (_active != null && _active.Grounded) Sound.At("jump", new Vector2(_active.X, _active.Y), .7f);
                if (Time.time - _lastJumpTap < .3f) _flipQueued = true; else _jumpQueued = true;
                _lastJumpTap = _movedAt = Time.time; _followUser = false;
            }
            if (canAct) { _hud.BtnLeft.Tap(s); _hud.BtnRight.Tap(s); }
            if (CanFire && _hud.BtnWeapon.Tap(s))
            {
                if (_hud.WeaponMenuGo.activeSelf) _hud.WeaponMenuGo.SetActive(false); else { _hud.OpenArsenal(LeftOf, Weapons.Def(_weapon).Hint); Teach(Coach.Step.Arsenal); }
                Sound.Ui("pop"); return;
            }
            if (_phase == Phase.Play && _hud.BtnFuse.Tap(s)) { _fuse = _fuse % 5 + 1; Sound.Ui("click"); }
            if (CanFire && _hud.BtnSkip.Tap(s)) { Settle(); Sound.Ui("click"); }
            else if (canAct && !OnButton(s) && _hud.OnBadge(s, out bool edge) && edge) { _hud.WeaponMenuGo.SetActive(false); Glide(_crateAt + new Vector2(0, 30)); Sound.Ui("click"); }
        }

        /// <summary>A cyborg neither digs nor jumps through space.</summary>
        bool Rooted(WeaponType w) => _active != null && _active.Iron && w is WeaponType.Dig or WeaponType.Teleport;
        bool AllowedWeapon(WeaponType w) => _world.Has(_team, w) && !Rooted(w);
        /// <summary>Shots left, -1 = as many as one likes, and the turn that brings the weapon if it is not there yet.</summary>
        (int left, int turn) LeftOf(WeaponType w) => Rooted(w) ? (0, 0) : (_world.Left(_team, w), _world.Wait(_team, w) is var wait && wait > 0 ? _turns[_team] + wait : 0);

        bool NearActive(Vector2 screen)
        {
            if (_active == null || !_active.Alive) return false;
            Vector2 ms = _cam.WorldToScreenPoint(new Vector3(_active.X, _active.Y + World.HandY, 0));
            return Vector2.Distance(ms, screen) < Screen.height * Mathf.Max(.12f, 23 / _cam.orthographicSize); // a generous finger, or all of the mole when it is seen close up
        }

        void UpdateAim(Vector2 finger)
        {
            Vector2 from = _aimFrom ?? (Vector2)_cam.WorldToScreenPoint(new Vector3(_active.X, _active.Y + World.HandY, 0));
            Vector2 pull = from - finger; // slingshot: pull back to shoot forward
            float len = pull.magnitude;
            if (len < Screen.height * .03f) { _aimPower = 0; return; } // a mere tap, or a change of mind
            _pulled = true;
            _aimAngle = Mathf.Atan2(pull.y, pull.x);
            if (Weapons.Upward(_weapon)) _aimAngle = World.Skyward(_aimAngle);
            // Near the edge of the screen a shorter pull is enough: all of the power stays within reach.
            float room = Mathf.Min(Mathf.Abs(pull.x) < 1 ? 1e6f : (pull.x > 0 ? from.x : Screen.width - from.x) / Mathf.Abs(pull.x), Mathf.Abs(pull.y) < 1 ? 1e6f : (pull.y > 0 ? from.y : Screen.height - from.y) / Mathf.Abs(pull.y)) * len;
            _aimPower = Mathf.Clamp01(len / Mathf.Clamp(room * .95f, Screen.height * .16f, Screen.height * .32f));
            Face(_aimAngle);
        }

        void Face(float angle) { if (Mathf.Abs(Mathf.Cos(angle)) > .05f) _active.Facing = Mathf.Cos(angle) > 0 ? 1 : -1; }

        // ---------------- menu, pause, settings ----------------

        void ShowMenu()
        {
            _phase = Phase.Menu;
            _menu.ShowMain();
            Sound.I?.PlayMusic("menu");
        }

        void HandleMenu(bool back)
        {
            var act = MenuAct.None;
            foreach (var p in _ptrs) if (p.Began) { act = _menu.Tap(p.Pos); break; }
            if (back && !_menu.Back()) act = _menu.OnDays || _menu.OnResult || _menu.OnGang ? MenuAct.Home : MenuAct.Quit;
            if (act == MenuAct.None) return;
            Sound.Ui("click");
            int seed = System.Environment.TickCount;
            switch (act)
            {
                case MenuAct.Settings: OpenSettings(false); break;
                case MenuAct.Campaign: _menu.ShowDays(); break;
                case MenuAct.Levels: if (_setup.Free) _menu.ShowPlaces(_setup.VsBot); else _menu.ShowDays(); break;
                case MenuAct.VsBot: _menu.ShowPlaces(true); break;
                case MenuAct.HotSeat: _menu.ShowPlaces(false); break;
                case MenuAct.Place: Open(new MatchSetup { VsBot = _menu.FreeBot, Free = true, Nerve = Settings.BotNerve, Seed = seed, Level = _menu.Picked }, false); break;
                case MenuAct.Play: Open(new MatchSetup { VsBot = true, Seed = seed, Level = _menu.Picked }, false); break;
                case MenuAct.Again: Open(new MatchSetup { VsBot = _setup.VsBot, Free = _setup.Free, Nerve = _setup.Nerve, Seed = seed, Level = Level }, false); break;
                case MenuAct.Gang: _menu.ShowGang(); break;
                case MenuAct.Quit: Leave(); break;
                case MenuAct.Next: _menu.ShowNext(Level.Day + 1); break;
                case MenuAct.Home: if (_phase == Phase.Menu) _menu.ShowMain(); else Open(new MatchSetup { VsBot = true, Seed = seed }, true); break;
            }
        }

        /// <summary>The Back key on the title: once is a slip of the finger, twice (while the words about it are there) means it.</summary>
        void Leave()
        {
            const string ask = "Нажмите «Назад» ещё раз, чтобы выйти";
            if (_menu.Says(ask)) Application.Quit(); else _menu.Toast(ask);
        }

        bool _settingsFromPause;

        void OpenSettings(bool fromPause)
        {
            _settingsFromPause = fromPause;
            _hud.PauseGo.SetActive(false);
            _hud.RefreshSettings();
            _hud.SettingsGo.SetActive(true);
            Sound.Ui("pop");
        }
        void CloseSettings() { _hud.SettingsGo.SetActive(false); if (_settingsFromPause) _hud.PauseGo.SetActive(true); Sound.Ui("click"); }

        int _resetStage;
        void ShowAbout(bool on)
        {
            _hud.AboutGo.SetActive(on); _hud.SettingsGo.SetActive(!on);
            _resetStage = 0; _hud.AskReset(0); Sound.Ui(on ? "pop" : "click");
        }

        void SetPaused(bool on)
        {
            _hud.PauseGo.SetActive(on);
            Time.timeScale = on ? 0f : 1f;
            _aiming = false; _aimPointer = int.MinValue; _uiPointers.Clear();
            Sound.Ui(on ? "pop" : "click");
        }

        void OnApplicationPause(bool away)
        {
            if (away && _world != null && !_menu.Open && _phase is Phase.Curtain or Phase.Play or Phase.Retreat or Phase.Settle && !_hud.PauseGo.activeSelf && !_hud.SettingsGo.activeSelf) SetPaused(true);
        }

        /// <summary>Taps on the pause or settings panel. Returns true when one of them is open.</summary>
        bool HandlePanels(bool back)
        {
            if (!_hud.SettingsGo.activeSelf && !_hud.PauseGo.activeSelf && !_hud.AboutGo.activeSelf) return false;
            if (back) { if (_hud.AboutGo.activeSelf) ShowAbout(false); else if (_hud.SettingsGo.activeSelf) CloseSettings(); else SetPaused(false); return true; }
            foreach (var p in _ptrs)
            {
                if (!p.Began) continue;
                var s = p.Pos;
                if (_hud.AboutGo.activeSelf)
                {
                    if (_hud.BtnAboutDone.Tap(s)) ShowAbout(false);
                    else if (_hud.BtnReset.Tap(s) && _resetStage < 2)
                    {
                        _hud.AskReset(++_resetStage);
                        if (_resetStage == 2) { Progress.Reset(); if (_menu.OnMain) _menu.ShowMain(); else if (_menu.OnDays) _menu.ShowDays(); Sound.Ui("explosion_small", .8f); Sound.Vibrate(60, .7f); } else Sound.Ui("deny");
                    }
                }
                else if (_hud.SettingsGo.activeSelf)
                {
                    bool changed = true;
                    if (_hud.BtnMusic.Tap(s)) Settings.Music = !Settings.Music;
                    else if (_hud.BtnSfx.Tap(s)) Settings.Sfx = !Settings.Sfx;
                    else if (_hud.BtnVibro.Tap(s)) { Settings.Vibration = !Settings.Vibration; Sound.Vibrate(); }
                    else if (_hud.BtnShake.Tap(s)) Settings.Shake = !Settings.Shake;
                    else if (_hud.BtnHints.Tap(s)) Settings.Hints = !Settings.Hints;
                    else if (_hud.BtnMusicMinus.Tap(s)) Settings.MusicVolume = Mathf.Round(Settings.MusicVolume * 10 - 1) / 10f;
                    else if (_hud.BtnMusicPlus.Tap(s)) Settings.MusicVolume = Mathf.Round(Settings.MusicVolume * 10 + 1) / 10f;
                    else if (_hud.BtnSfxMinus.Tap(s)) Settings.SfxVolume = Mathf.Round(Settings.SfxVolume * 10 - 1) / 10f;
                    else if (_hud.BtnSfxPlus.Tap(s)) Settings.SfxVolume = Mathf.Round(Settings.SfxVolume * 10 + 1) / 10f;
                    else if (_hud.BtnAbout.Tap(s)) { ShowAbout(true); changed = false; }
                    else if (_hud.BtnSettingsDone.Tap(s)) { CloseSettings(); changed = false; }
                    else changed = false;
                    if (changed) { _hud.RefreshSettings(); Sound.Ui("click"); }
                }
                else if (_hud.BtnResume.Tap(s)) SetPaused(false);
                else if (_hud.BtnPauseSettings.Tap(s)) OpenSettings(true);
                else if (_hud.BtnRestart.Tap(s)) { SetPaused(false); Open(new MatchSetup { VsBot = _setup.VsBot, Free = _setup.Free, Nerve = _setup.Nerve, Seed = System.Environment.TickCount, Level = Level }, false); }
                else if (_hud.BtnToMenu.Tap(s)) { SetPaused(false); Open(new MatchSetup { VsBot = true, Seed = System.Environment.TickCount }, true); }
                break;
            }
            return true;
        }
    }
}
