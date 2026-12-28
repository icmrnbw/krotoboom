using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>The computer opponent: it plays the Blue team.</summary>
    public sealed partial class GameManager
    {
        const int BotTeam = 1;
        bool BotTurn => (_setup.VsBot && _team == BotTeam || _setup.Demo) && _phase != Phase.Menu;
        int _botStage, _botStill, _botWalks, _botSlips;
        float _botT, _botLastX, _curtainAuto;
        bool _botWashed;
        float _botHide;     // where it runs to
        int _botFetch;      // how many times it may still set off for the crate in this turn
        bool _botJumps;     // it would spend a teleport on the crate if there is no way on foot
        int _botIrons;      // how many times it may still try to set a cyborg up
        bool _botHook;      // it may go over a cable in this turn
        bool _botMay;       // the plan it is making may be a hook
        HookLine _botLine; bool _botOn;     // its cable, and whether it is on it
        readonly List<Block> _botKegs = new List<Block>();
        Footwork _botFeet;
        BotPlan _botPlan;
        System.Threading.Tasks.Task<BotPlan> _botTask;
        readonly Queue<WeaponType> _botRecent = new Queue<WeaponType>();

        /// <summary>The nearest place with something over it that a mole can walk to in three seconds; 0 = it stays.</summary>
        float NearestRoof(Mole m)
        {
            if (m.Iron || _world.SkyCost(m.X, m.Y + 50, 30) >= 30) return 0;
            for (int d = 20; d < 190; d += 15)
                for (int s = -1; s <= 1; s += 2)
                    if (_world.SkyCost(m.X + s * d, m.Y + 50, 30) >= 30 && _world.SafeAhead(m, s)) return m.X + s * (d + 14);
            return 0;
        }

        void BotUpdate(float dt)
        {
            switch (_botStage)
            {
                case 0: // think (off the main thread; the world is quiet during the turn)
                    if (!_active.Grounded || Bursting) return;
                    if (!_botWashed && _world.Has(_team, WeaponType.Soda) && (_world.FireNear(_active, out float wash) || _world.AcidNear(_active, out wash) || _world.Smeared(_active, out wash)))
                    {
                        _botWashed = true; _weapon = WeaponType.Soda;
                        _botPlan = new BotPlan { Weapon = WeaponType.Soda, Angle = wash, Power = 1 }; _botStage = 3; _botT = 0;
                        return;
                    }
                    var world = _world; var me = _active; var rng = new System.Random(_rng.Next()); bool walk = _botWalks < 2;
                    var recent = _botRecent.ToArray(); bool post = _botIrons > 0 && _world.Has(_team, WeaponType.Cyborg), fetch = !me.Iron && _botFetch > 0 && _timer > 26 && _crateOut && !_crateHung && _turns[0] + _turns[1] >= _crateFree, jump = fetch && _botJumps && _world.Has(_team, WeaponType.Teleport);
                    bool hook = _botHook && !me.Iron && _timer > 30 && _world.CanHook(me) && !_botRecent.Contains(WeaponType.Grapnel);
                    walk &= !me.Iron;
                    var (own, like, day) = Today != null ? (Today.BotError, Today.Day, Today.Day) : Bot.Temper(_setup.Nerve); float error = Bot.AimError(own, like, _turns[_team]); bool opening = Today == null && _turns[_team] < 3;
                    _botTask = System.Threading.Tasks.Task.Run(() =>
                    {
                        if (post && Bot.Post(world, me, rng, out float px, out float py)) return new BotPlan { Weapon = WeaponType.Cyborg, TargetX = px, HitX = px, HitY = py };
                        if (fetch && world.WayToCrate(me, 14f) is { Count: > 0 } way) return new BotPlan { Way = way };
                        if (jump && world.BesideCrate(out float bx, out float by)) return new BotPlan { Weapon = WeaponType.Teleport, TargetX = bx, HitX = bx, HitY = by };
                        return Bot.Plan(world, me, rng, error, walk, recent, day, opening, hook);
                    });
                    _botStage = 1; _botT = 0; _botMay = hook;
                    break;
                case 1:
                    _botT += dt;
                    if (!_botTask.IsCompleted || _botT < .6f) return;
                    if (_botTask.IsFaulted) // something moved under its hands (a wall fell while it was counting): it thinks again
                    {
                        if (++_botSlips > 3) Debug.LogException(_botTask.Exception);
                        _botTask = null; _botStage = 0;
                        if (_botSlips > 3) Settle();
                        return;
                    }
                    _botPlan = _botTask.Result; _botTask = null; _botT = 0; BotPlanned?.Invoke(_botPlan, _botMay);
                    if (_botPlan.Way != null) { _botFetch--; _botFeet = new Footwork(_botPlan.Way); _botStage = 5; }
                    else if (_botPlan.WalkDir != 0) { _botWalks++; _botStage = 2; _botStill = 0; _botLastX = _active.X; }
                    else
                    {
                        _botStage = float.IsNaN(_botPlan.StandX) ? 3 : 8; _botStill = 0; _botLastX = _active.X;
                        _weapon = _botPlan.Weapon; _fuse = Mathf.Max(1, _botPlan.Fuse); Sound.Ui("select", .6f);
                    }
                    break;
                case 2: // walk towards the enemy until stopped, then think again
                    _walkDir = _botPlan.WalkDir;
                    _botT += dt;
                    _botStill = Mathf.Abs(_active.X - _botLastX) < .01f ? _botStill + 1 : 0;
                    _botLastX = _active.X;
                    if (_botT > 3.5f || _botStill > 10 || !_world.SafeAhead(_active, _walkDir)) { _walkDir = 0; _botStage = 0; }
                    break;
                case 3: // show the weapon and the aim, then shoot
                    _botT += dt;
                    if (_botT < .5f) return;
                    float t = _botT - .5f;
                    if (Weapons.Aimed(_weapon))
                    {
                        // Swings on to the target like a person would: a bit past it, then back.
                        float from = _active.Facing > 0 ? .25f : Mathf.PI - .25f, u = Mathf.Clamp01(t / .8f), s = 1 - Mathf.Pow(1 - u, 3) * Mathf.Cos(u * 5);
                        _aiming = true;
                        _aimAngle = Mathf.LerpUnclamped(from, from + Mathf.DeltaAngle(from * Mathf.Rad2Deg, _botPlan.Angle * Mathf.Rad2Deg) * Mathf.Deg2Rad, s);
                        _aimPower = Weapons.Straight(_weapon) ? .6f : _botPlan.Power * Mathf.Clamp01(t / .95f);
                        Face(_aimAngle);
                    }
                    if (t < 1.15f) return;
                    _aiming = false; _aimAngle = _botPlan.Angle; _aimPower = _botPlan.Power;
                    if (_weapon == WeaponType.Soda) { Fire(); _botStage = 0; _botT = 0; return; }
                    if (_weapon == WeaponType.Grapnel)
                    {
                        _botHook = false; _botRecent.Enqueue(_weapon); if (_botRecent.Count > 3) _botRecent.Dequeue();
                        Face(_aimAngle); Fire(); _botStage = 7; _botT = 0; _botLine = null; _botOn = false; _botStill = 0; return;
                    }
                    if (_weapon == WeaponType.Cyborg) { _botIrons--; CallAt(_botPlan.TargetX, _botPlan.HitY); _botStage = 6; _botT = 0; return; }
                    _botRecent.Enqueue(_weapon); if (_botRecent.Count > 3) _botRecent.Dequeue();
                    if (Weapons.Targeted(_weapon)) CallAt(_botPlan.TargetX, _botPlan.HitY); else { Face(_aimAngle); Fire(); }
                    if (_weapon == WeaponType.Skip) Say($"{Hud.TeamNames[_team]} пропускают ход");
                    if (!_shotFired) Settle();
                    _botStage = 4; _botHide = Weapons.Upward(_weapon) ? NearestRoof(_active) : 0; _botLastX = _active.X;
                    break;
                case 4: // whoever has sent something up into the sky does not wait for it in the open
                    if (_botHide == 0 || _phase != Phase.Retreat) return;
                    int dir = _botHide > _active.X ? 1 : -1;
                    if (Mathf.Abs(_botHide - _active.X) < 6 || !_world.SafeAhead(_active, dir)) _botHide = 0; else _walkDir = dir;
                    break;
                case 5: // off to the crate; once it has the cyborg, or cannot get any further, it thinks again
                    _botT += dt;
                    if (!_crateOut || _botT > 19 || _botFeet.Done || _botFeet.Lost)
                    {
                        if (!_active.Grounded) return;
                        if (_botT > 19) _botFetch = 0;
                        _botStage = 0; _botT = 0; return;
                    }
                    _botFeet.Next(_active, out _walkDir, out bool hop);
                    if (hop) { _jumpQueued = true; Sound.At("jump", new Vector2(_active.X, _active.Y), .7f); }
                    break;
                case 7: // over its cable as far as that goes; then it looks round from there
                    _botT += dt;
                    if (_world.HookFlies || _botT < .4f) return;
                    if (_botLine == null)
                    {
                        foreach (var l in _world.Lines) if (l.MoleId == _active.Id && !l.Cut && l.Age < 3) _botLine = l;
                        if (_botLine == null) { _botStage = 0; _botT = 0; return; }
                        _botT = -.6f; return;                               // (the cable is drawn tight first)
                    }
                    bool on = _active.Wire == _botLine; _botOn |= on;
                    float at = on ? _active.WireAt + _active.WireOff * .01f : _active.X; _botStill = Mathf.Abs(at - _botLastX) < .01f ? _botStill + 1 : 0; _botLastX = at;
                    if (_botOn && !on || on && _active.WireAt > _botLine.Dist - 14 || _botLine.Cut || _botStill > 26 || _botT > 22 || _timer < 13)
                    {
                        if (!_active.Grounded) return;
                        _botStage = 0; _botT = 0; return;
                    }
                    _walkDir = _botLine.Dir;
                    break;
                case 8: // a few steps to the keg, and then the club
                    _botT += dt;
                    float off = _botPlan.StandX - _active.X; _botStill = Mathf.Abs(_active.X - _botLastX) < .01f ? _botStill + 1 : 0; _botLastX = _active.X;
                    if (Mathf.Abs(off) < 1.3f && _active.Grounded)
                    {
                        _world.KegsInReach(_active, _botPlan.Angle, _botKegs);
                        if (_botKegs.Count > 0) _botStage = 3; else { _botWalks++; _botStage = 0; }
                        _botT = 0; return;
                    }
                    if (_botT > 5 || _botStill > 10) { _botWalks++; _botStage = 0; _botT = 0; return; }
                    _walkDir = off > 0 ? 1 : -1;
                    break;
                case 6: // everybody watches the cyborg get up; then it goes on with its turn
                    _botT += dt;
                    if (_botT > (_world.Has(_team, WeaponType.Cyborg) ? .4f : MoleRig.AwakeAt + .3f)) { _botStage = 0; _botT = 0; }
                    break;
            }
        }
    }
}
