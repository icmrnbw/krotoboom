using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>Which of the moles opens his mouth, when, and at whom.</summary>
    public sealed partial class GameManager
    {
        Talk _talk;
        float _chatT = 5;               // until somebody feels like a chat
        Mole _spoke;                    // who had the first word last time
        bool _judged;                   // the shot of this turn has been talked about
        float _bored;                   // for so long nobody has touched the screen

        /// <summary>Somebody has a reason to say something in a moment, if he gets the chance.</summary>
        sealed class Urge { public Mole M, To; public Mood Mood; public bool Loud; public float In, Patience; }
        readonly List<Urge> _urges = new List<Urge>();

        void Wish(Mole m, Mood mood, float delay, bool loud, Mole to = null, float patience = 2.2f)
        {
            if (m != null && _urges.Count < 4 && !_urges.Exists(u => u.M == m)) _urges.Add(new Urge { M = m, To = to, Mood = mood, Loud = loud, In = delay, Patience = patience });
        }

        /// <summary>A cloud is as big on the screen from near and from afar.</summary>
        float TalkScale => Mathf.Clamp(_cam.orthographicSize / Tall / 225f, .74f, 1.7f);

        /// <summary>Stands there with nothing better to do.</summary>
        bool CanTalk(Mole m)
        {
            if (!m.Alive || m.Hp <= 0 || !m.Grounded || m.Knocked || m.Climbing || m.DigTime > 0 || m.Blaze > 0 || _leaving.Contains(m)) return false;
            if (m == _active && _phase is Phase.Play or Phase.Retreat && _bored < 5) return false;
            var r = _views[m].Rig;
            return r.Calm && !(m.Iron && r.BootT < MoleRig.AwakeAt);
        }

        void UpdateTalk(float dt)
        {
            _bored = _ptrs.Count == 0 && _walkDir == 0 && !BotTurn && _phase == Phase.Play && !_shotFired ? _bored + dt : 0;
            bool over = InMenu || _phase == Phase.Intro || _phase == Phase.GameOver && _overShown;
            if (over) _urges.Clear();
            foreach (var l in _talk.Lines) if (over || _aiming || !CanTalk(_world.Moles[l.Who])) _talk.Hush(l);
            _talk.Update(dt, TalkScale, !_menu.Open);
            if (over || _aiming) return;
            for (int i = _urges.Count - 1; i >= 0; i--)
            {
                var u = _urges[i];
                if ((u.In -= dt) > 0 || _hud.NewsOn) continue;      // not behind the band of an announcement
                if (_talk.Lines.Count < 2 && Speak(u.M, u.Mood, u.Loud, u.To) || (u.Patience -= dt) < 0 || !u.M.Alive) _urges.RemoveAt(i);
            }
            if (_phase != Phase.Play || _shotFired || _hud.WeaponMenuGo.activeSelf || _hud.NewsOn || _talk.Lines.Count > 0 || _urges.Count > 0) return;
            if ((_chatT -= dt) <= 0) _chatT = Chat() ? Random.Range(7f, 12f) : .8f;
        }

        /// <summary>Is there still something to read before the turn may pass on?</summary>
        bool Listening => _talk.Lines.Exists(l => l.T < l.At(l.N) + .6f && l.T < l.End);

        /// <summary>A word between neighbours while somebody else takes aim. Every other time there is an answer.</summary>
        bool Chat()
        {
            Mole who = null, to = null; int side = 1, n = Random.value < .55f ? 3 : 2; float top = float.MinValue;
            foreach (var m in _world.Moles)
            {
                if (!CanTalk(m)) continue;
                var near = Neighbour(m, 430);
                int want = near == null ? m.Facing : near.X > m.X ? 1 : -1;
                for (int s = -1; s <= 1; s += 2)
                {
                    if (m == _active && s != m.Facing || !Fits(m, s, n, out int hides)) continue;       // whoever is about to shoot does not turn round
                    float v = Random.value + (s == want ? .7f : 0) - hides * .5f - (m == _spoke ? .9f : 0) - (m == _active ? .5f : 0);
                    if (v > top) { top = v; who = m; to = near; side = s; }
                }
            }
            if (who == null) return false;
            var l = Say(who, side, n, Mood.Chat, false); _spoke = who;
            if (to != null && Random.value < .6f) { bool cross = Random.value < .3f; Wish(to, cross ? Mood.Hurt : Mood.Chat, l.End + .12f, cross, who, 1); }
            return true;
        }

        /// <summary>Says it if there is room for the cloud, on the side of the one it is meant for if that can be.</summary>
        bool Speak(Mole m, Mood mood, bool loud, Mole to)
        {
            if (!CanTalk(m) || _talk.Of(_views[m]) != null) return false;
            int side = to != null && to != m ? to.X > m.X ? 1 : -1 : m.Facing, n = Random.value < .5f ? 3 : 2;
            for (int i = 0; i < 4; i++)
            {
                if (i == 2) { side = -side; n = 5 - n; }
                if (Fits(m, side, n, out _)) { Say(m, side, n, mood, loud); return true; }
                n = 5 - n;
            }
            return false;
        }

        Talk.Line Say(Mole m, int side, int n, Mood mood, bool loud)
        {
            var l = _talk.Begin(_views[m], side, n, mood, loud, !_menu.Open); l.Who = m.Id;
            return l;
        }

        Mole Neighbour(Mole m, float within) => Nearest(m.X, m.Y, within, o => o != m);
        Mole Nearest(float x, float y, float within, System.Predicate<Mole> which)
        {
            Mole best = null; within *= within;
            foreach (var o in _world.Moles)
            {
                if (!o.Alive || o.Hp <= 0 || !which(o)) continue;
                float d = (o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y) * 3;
                if (d < within) { within = d; best = o; }
            }
            return best;
        }

        /// <summary>Would the whole cloud be in the picture, clear of the buttons, of other clouds and of the one whose turn it is? Counts the others it would hide.</summary>
        bool Fits(Mole m, int side, int n, out int hides)
        {
            hides = 0;
            float k = TalkScale, h = _cam.orthographicSize, w = h * _cam.aspect, px = 2 * h / Mathf.Max(1080, _hud.Root.rect.height);
            var c = _cam.transform.position; var r = Talk.Area(new Vector2(m.X, m.Y) + Talk.Mouth(_views[m], side), side, n, k);
            if (r.xMin < c.x - w + 8 * px || r.xMax > c.x + w - 8 * px || r.yMax > c.y + h - 116 * px || r.yMin < c.y - h + 8 * px) return false;
            if (r.yMin < c.y - h + 198 * px && (r.xMin < c.x - w + 376 * px || r.xMax > c.x + w - 606 * px)) return false;
            foreach (var l in _talk.Lines) { var o = _world.Moles[l.Who]; if (r.Overlaps(Talk.Area(new Vector2(o.X, o.Y) + Talk.Mouth(l.V, l.Side), l.Side, l.N, k))) return false; }
            foreach (var o in _world.Moles)
            {
                if (o == m || !o.Alive) continue;
                if (r.Overlaps(new Rect(o.X - 15, o.Y + 4, 30, 50))) { if (o == _active) return false; hides++; }
                else if (o == _active && r.Overlaps(new Rect(o.X - 45 * k, o.Y + 54, 90 * k, 60 * k))) hides++;       // his name and the mark over it
            }
            return true;
        }

        /// <summary>Whoever talks turns to the side he talks to; for the picture only.</summary>
        int Faces(Mole m) => _talk.Of(_views[m]) is Talk.Line l && l.T < l.End ? l.Side : m.Facing;

        // ---------------- what gives them a reason ----------------

        void Ouch(Mole m, int hp, Harm by)
        {
            if (hp < 8 || m.Hp <= 0 || Random.value > .3f + hp * .01f) return;
            Wish(m, by == Harm.Acid ? Mood.Eaten : by == Harm.Fire ? Mood.Burnt : Mood.Hurt, Random.Range(.55f, .95f), true, _active != null && _active.Team != m.Team ? _active : null, 3.5f);
        }

        /// <summary>A grave has just come up. The next one to it has something to say, depending on whose side he is on.</summary>
        void Buried(Mole dead)
        {
            var by = Nearest(dead.X, dead.Y, 620, o => CanTalk(o));
            if (by != null && Random.value < .6f) Wish(by, by.Team == dead.Team ? Mood.Grief : Mood.Gloat, Random.Range(.45f, .8f), by.Team != dead.Team && Random.value < .6f, dead, 1);
        }

        /// <summary>The shot is over and nobody of the others is hurt: the shooter hides his eyes, and somebody finds it very funny.</summary>
        void Judge()
        {
            _judged = true;
            if (!_shotFired || _hurtFoes > 0 || _active == null || _weapon is WeaponType.Skip or WeaponType.Dig or WeaponType.Teleport or WeaponType.Soda or WeaponType.Foam or WeaponType.Cyborg or WeaponType.Nuke or WeaponType.Acid or WeaponType.AcidRain) return;
            if (_active.Alive && _active.Hp > 0 && !_active.Iron) _views[_active].Rig.Shame();
            var at = Time.time - _lastBlastTime < 6 ? _lastBlast : new Vector2(_active.X, _active.Y);
            var foe = Nearest(at.x, at.y, 700, o => o.Team != _active.Team && CanTalk(o));
            if (foe != null && Random.value < .55f) Wish(foe, Mood.Gloat, Random.Range(.05f, .3f), Random.value < .5f, _active, .8f);
        }

        /// <summary>Something has turned up: whoever stands next to it has an opinion.</summary>
        void Remark(float x, float y, Mood mood, float delay, bool loud = false) => Wish(Nearest(x, y, 900, o => o != _active || _phase == Phase.Settle), mood, delay, loud, null, 4);
    }
}
