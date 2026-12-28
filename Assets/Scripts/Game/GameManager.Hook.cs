using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>The grappling hook and the club among powder kegs: how they are shot, looked at, heard and talked about.</summary>
    public sealed partial class GameManager
    {
        HookEnd _hookEnd;       // of the shot that is being aimed

        /// <summary>Shows where the hook would bite, or that it would not.</summary>
        void AimHook()
        {
            _hookEnd = _world.HookPath(_active, _aimAngle, _pred, out float x, out float y); var at = new Vector2(x, y);
            if (_hookEnd == HookEnd.Holds) _wires.Ghost = (at, _aimAngle); else _shots.AimStop = at;
        }

        /// <summary>A way over and not an attack: the turn goes on.</summary>
        void FireHook()
        {
            if (_world.HookFlies || _wires.Reeling) return;
            if (!_world.Has(_team, WeaponType.Grapnel)) { Say("Крюки кончились"); Sound.Ui("deny"); return; }
            if (!_world.CanHook(_active)) { Say(_active.Wire != null ? "С троса не выстрелить: лебёдке нужен твёрдый пол" : "Сначала встаньте на твёрдое", 2.6f); Sound.Ui("deny"); return; }
            if (_world.HookPath(_active, _aimAngle, null, out float x, out float y) == HookEnd.Short)
            {
                Say("Слишком близко, трос не натянуть", 2.4f); Sound.Ui("deny"); _vfx.Ring(x, y, 70, 22, .4f, Comic.Red, Vfx.Top);
                return;
            }
            _views[_active].Rig.Fire(_weapon, Mirror(_aimAngle * Mathf.Rad2Deg), 1);
            _world.Fire(_active, _weapon, _aimAngle, 1, 0); _followUser = false;
        }

        void Hooked(HookEvent e)
        {
            _wires.On(e);
            var at = new Vector2(e.X, e.Y); var l = e.Line; var d = new Vector2(Mathf.Cos(e.Angle), Mathf.Sin(e.Angle));
            bool mine = _active != null && e.MoleId == _active.Id && _phase == Phase.Play;
            switch (e.Beat)
            {
                case HookBeat.Bite:
                {
                    Sound.At("hook_bite", at, 1f, .04f); Sound.Vibrate(70, .8f); _vfx.Shake = Mathf.Max(_vfx.Shake, .42f);
                    var c = DirtAt(e.X + d.x * 9, e.Y + d.y * 9); float back = Mathf.Atan2(-d.y, -d.x);
                    _vfx.Sparks(e.X, e.Y, 14, 390, 15, back, 1.1f); _vfx.Chunks(e.X - d.x * 6, e.Y - d.y * 6, 8, c, 270, 10); _vfx.Puff(e.X - d.x * 10, e.Y - d.y * 10, 34, Color.Lerp(c, Comic.Cream, .3f), -d.x * 50, 20, .7f, Vfx.Front);
                    _light.Flash(at, 150, new Color(1f, .8f, .45f), .18f, 1.2f);
                    _vfx.Word("cap", e.X - d.x * 30, e.Y + 78, 60, 3, 1.15f);
                    // The winch digs in at the other end, and the cable sings.
                    Sound.At("winch", new Vector2(l.TX, l.TY), .8f, .05f); _vfx.Thud(l.FX, l.FY, 30, DustC, 0);
                    if (!mine) { Noticed(e.X, e.Y); break; }
                    Watch(e.X, e.Y, .95f); if (_weapon == WeaponType.Grapnel) Take(Before());
                    if (!BotTurn && Settings.Hints && Once("wire")) Say("Стрелка ведёт крота по тросу. Прыжок: слезть", 5f);
                    break;
                }
                case HookBeat.Miss: case HookBeat.Short:
                {
                    Sound.At("reel", at, .7f, .05f); if (e.Beat == HookBeat.Short) { Sound.At("clang", at, .7f, .1f); _vfx.Sparks(e.X, e.Y, 8, 300, 12); }
                    var rig = _views[_world.Moles[e.MoleId]].Rig; _vfx.Later(.5f, rig.Reload);
                    if (!mine) break;
                    if (!_world.Has(_team, WeaponType.Grapnel) && _weapon == WeaponType.Grapnel) Take(Before());
                    if (!BotTurn) Say(e.Beat == HookBeat.Short ? "Слишком близко, трос не натянуть" : "Не за что зацепиться. Крюк вернулся", 2.4f);
                    break;
                }
                case HookBeat.Slip:
                    // The winch has lost its floor, or the hook its wall.
                    Sound.At("rattle", at, .9f, .08f); Sound.At("clang", at, .6f, .1f); _vfx.Puff(e.X, e.Y, 30, DustC); _vfx.Sparks(e.X, e.Y, 6, 240, 12); Noticed(e.X, e.Y);
                    break;
                case HookBeat.Cut: Noticed(e.X, e.Y); break;      // see Broken
            }
        }

        /// <summary>What the team fought with before it took up something that only helps.</summary>
        WeaponType Before() => _world.Has(_team, _weaponOf[_team]) ? _weaponOf[_team] : WeaponType.Rocket;

        // ---------------- the club and the powder ----------------

        void Batted(KnockEvent k)
        {
            var at = new Vector2(k.X, k.Y); var d = new Vector2(Mathf.Cos(k.Angle), Mathf.Sin(k.Angle)); Seen(k.X, k.Y); _followUser = false;
            Sound.At("keg_bat", at, 1f, .04f); Sound.Vibrate(60, .8f); _vfx.Shake = Mathf.Max(_vfx.Shake, .4f); SlowMo(.14f);
            _vfx.Lines(k.X, k.Y, 18, 96, .2f, Comic.Cream); _vfx.Splinters(k.X, k.Y, 6, BlocksView.Bits(Mat.Keg), 330, 17); _vfx.Puff(k.X - d.x * 12, k.Y - 10, 30, DustC, -d.x * 40, 14, .6f);
            _vfx.Sparks(k.X, k.Y + 16, 10, 280, 12); _vfx.Word("bac", k.X + d.x * 14, OverHeads(k.X, k.Y, 74), 56 + 5 * k.Kegs, 3, 1.1f);
        }

        float _fuseT; bool _kegsLit;

        /// <summary>Kegs that a club has sent off trail sparks and smoke from their fuses.</summary>
        void Fuses(float dt)
        {
            _fuseT += dt; bool spit = _fuseT > .033f; if (spit) _fuseT = 0;
            _kegsLit = false;
            foreach (var b in _world.Kegs)
            {
                if (b.Broken || b.Lit <= 0) continue;
                _kegsLit = true; float h = 0; foreach (var v in b.Verts) h = Mathf.Max(h, v.y);
                var at = new Vector2(b.X - (h + 4) * b.S, b.Y + (h + 4) * b.C);
                if (_light.On) _light.Add(at, 82, FireC, .9f);
                if (!spit) continue;
                _vfx.Sparks(at.x, at.y, 2, 150, 10); if (Random.value < .6f) _vfx.Smoke(at.x, at.y, 9, b.VX * .1f, 26, .6f); if (b.Speed > 200 && Random.value < .4f) _vfx.Embers(at.x, at.y, 1, 4, 60, 6);
            }
        }
    }
}
