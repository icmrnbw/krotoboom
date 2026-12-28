using System;

namespace Krotoboom.Core
{
    /// <summary>What every mole does while nobody needs it. Each has its own occupation.</summary>
    public sealed partial class MoleRig
    {
        float _idleT, _idleWas;
        int _idleRound;
        readonly V2[] _st = new V2[8];

        bool At(float t) => _idleWas < t && _idleT >= t;
        /// <summary>For previews: the occupation from this second on.</summary>
        public void TestIdle(float t) { _idleT = _idleWas = t; }

        void Idle(float[] b, float dt)
        {
            if (_legs != Legs.Stand && _idleT > 0) _idleT = -.8f; // on the move there is no time for that
            _idleWas = _idleT; _idleT += dt;
            // Quiet breathing and looking around between the acts.
            float br = Sin(_t * 2.1f + _who);
            b[Ch.Breath] = .016f * br; b[Ch.HeadY] = br * .5f;
            float look = Sin(_t * .53f + _who * 2) + Sin(_t * .91f + _who);
            b[Ch.LookX] = Clamp(look * .7f + .3f, -1, 1); b[Ch.LookY] = .25f * Sin(_t * .77f + _who);
            b[Ch.Look2X] = b[Ch.LookX]; b[Ch.Look2Y] = b[Ch.LookY];
            b[Ch.HeadR] = 3.5f * Sin(_t * .53f + _who * 2);
            float t = Math.Max(0, _idleT);
            switch (_who)
            {
                case Nyuh: Smoke(b, t); break;
                case Kopusha: Grin(b, t); break;
                case Bur: Ball(b, t); break;
                case Lopuh: Match(b, t); break;
                case Yamka: Cigar(b, t); break;
                case Hvost: Cleaver(b, t); break;
                case Iron: Tinker(b, t); break;
            }
        }
        void Again(float length) { if (_idleT > length) { _idleT = -.4f - (float)_rnd.NextDouble() * 2.2f; _idleRound++; } }

        // ---------------- Нюх: smokes, blows rings, scratches and twitches ----------------

        static readonly float[] SmokePaw = { 1.2f, 0, 1.75f, 1, 2.75f, 1, 3.3f, 2, 5.7f, 2, 6.2f, 1, 6.45f, 1, 6.9f, 0, 7.5f, 0, 7.8f, 3, 8.9f, 3, 9.3f, 0 };
        static readonly float[] SmokeOut = { 2.7f, 0, 3.0f, 1, 6.0f, 1, 6.3f, 0 };

        void Smoke(float[] b, float t)
        {
            float tw = Jitter(9, 4); // never quite still
            b[Ch.HeadR] += tw * 2.6f; b[Ch.HeadX] = tw * .5f;
            // His eyes have never agreed on anything.
            b[Ch.LookX] = Sin(_t * 1.3f) * .9f; b[Ch.LookY] = Cos(_t * 1.1f) * .7f; b[Ch.Look2X] = Sin(_t * .9f + 2.6f) * .9f; b[Ch.Look2Y] = Cos(_t * 1.7f + 1.2f) * .8f;
            b[Ch.ItemR] = Sin(_t * 3.1f) * 3 + tw * 3;
            _st[0] = new V2(b[Ch.HX], b[Ch.HY]);
            _st[1] = new V2(B.ItemX + 13, B.ItemY - 7); _st[2] = new V2(21, 29 + Sin(_t * 1.8f)); _st[3] = new V2(-7 + 2.4f * Sin(_t * 46), 84 + 2.4f * Cos(_t * 46));
            var p = Path(t, SmokePaw, _st); b[Ch.HX] = p.X; b[Ch.HY] = p.Y;
            b[Ch.Out] = Key(t, SmokeOut);
            float inhale = Bump(1.75f, 2.0f, 2.6f, 2.8f, t), held = Bump(2.8f, 3.2f, 3.9f, 4.1f, t), blow = Bump(4.05f, 4.3f, 5.3f, 5.6f, t), scratch = Bump(7.6f, 7.85f, 8.8f, 9.1f, t);
            b[Ch.Glow] = inhale; b[Ch.Breath] += .07f * inhale + .06f * held - .035f * blow;
            b[Ch.HeadR] += 5 * inhale + 5 * held + 17 * blow - 11 * scratch; b[Ch.HeadX] += held * Jitter(40, 1) * 1.6f;
            b[Ch.Jaw] = 21 * blow; b[Ch.Lid] = inhale > .4f ? .5f : held > .4f ? 1.2f : blow > .5f ? .5f : scratch > .5f ? .1f : 1f;
            if (inhale > .3f) { b[Ch.LookX] = Lerp(b[Ch.LookX], .9f, inhale); b[Ch.LookY] = Lerp(b[Ch.LookY], -.9f, inhale); b[Ch.Look2X] = Lerp(b[Ch.Look2X], .8f, inhale); b[Ch.Look2Y] = Lerp(b[Ch.Look2Y], -.9f, inhale); }
            if (scratch > .3f) { b[Ch.Jaw] = 7; b[Ch.HB] = 1; _handN = "open"; b[Ch.HR] = 0; b[Ch.HatR] = Sin(_t * 46) * 2 * scratch; b[Ch.FY] = 0; }
            b[Ch.Lean] = 4 * held + 5 * blow;
            for (int i = 0; i < 5; i++) if (At(4.25f + i * .19f)) Cue(RigCue.Puff, Hd(B.Mouth + new V2(9, 2)), .8f + i * .12f);
            if (At(5.35f)) Cue(RigCue.Ring, Hd(B.Mouth + new V2(9, 2)));
            Again(9.6f);
        }

        // ---------------- Копуша: beads, the golden grin, the cap ----------------

        void Grin(float[] b, float t)
        {
            float beads = 1 - Bump(3.0f, 3.4f, 8.1f, 8.5f, t), grin = Bump(3.2f, 3.8f, 5.9f, 6.3f, t), cap = Bump(6.5f, 6.9f, 7.7f, 8.1f, t);
            // Runs the beads through his claws, one by one.
            float flick = _t * 1.7f % 1f, f = Bump(0, .16f, .3f, .7f, flick);
            _p = "idle_beads"; _pAt = 1; b[Ch.PS] = .9f * beads; b[Ch.PX] = 4; b[Ch.PY] = -3; b[Ch.PR] = -20 * f * beads + 9 * Sin(_t * 3.4f);
            _st[0] = new V2(B.ShN.X + 20, B.ShN.Y - 21 + 2 * f); _st[1] = new V2(B.ShN.X + 13, B.ShN.Y - 27); _st[2] = new V2(22, 80);
            var p = V2.Lerp(V2.Lerp(_st[1], _st[0], beads), _st[2], cap); b[Ch.HX] = p.X; b[Ch.HY] = p.Y; b[Ch.HR] = Lerp(16, 0, cap);
            // The grin: the glint takes its time.
            b[Ch.Jaw] = 13 * grin; b[Ch.HeadR] += 7 * grin - 5 * cap; b[Ch.Lean] = 4 * grin; b[Ch.LookX] = Lerp(b[Ch.LookX], .9f, grin); b[Ch.LookY] = Lerp(b[Ch.LookY], 0, grin); b[Ch.BrowY] = 2.4f * grin; b[Ch.BrowR] = -4 * grin;
            b[Ch.Glint] = Step(4.0f, 4.9f, t); b[Ch.GlintS] = .5f * Bump(3.95f, 4.1f, 4.6f, 4.8f, t) + 1.15f * Bump(4.72f, 4.88f, 4.98f, 5.25f, t);
            b[Ch.Lid] = t > 5.35f && t < 5.62f ? 0 : .5f;
            if (At(4.82f)) Cue(RigCue.Glint, Hd(new V2(40, 60)));
            b[Ch.HatR] = -5 * cap * Math.Abs(Sin(t * 5)); b[Ch.HatY] = 1.5f * cap;
            PawF(b, 2, -26);
            Again(9.2f);
        }

        // ---------------- Бур: tosses the ball, cracks his neck, snorts ----------------

        void Ball(float[] b, float t)
        {
            const float period = 1.35f;
            float px = 45, py = 27; // the far paw: it reaches out in front of the nose
            bool tossing = t < period * 3;
            float ph = tossing ? t % period / period : 1;
            float spinBall, bx, by;
            _farBack = false; _handF = "open"; b[Ch.GR] = 50; b[Ch.GB] = -1;
            PawN(b, 7, -30); _handN = "fist";
            if (tossing)
            {
                float dip = Bump(0, .12f, .14f, .22f, ph) * -6 + Bump(.8f, .86f, .88f, 1f, ph) * -5, fly = Clamp01((ph - .2f) / .62f);
                bool up01 = fly > 0 && fly < 1;
                float up = up01 ? 4 * fly * (1 - fly) : 0;
                b[Ch.GX] = px; b[Ch.GY] = py + dip + 7 * Bump(.16f, .22f, .26f, .4f, ph);
                bx = px + 6; by = py + 10 + (up01 ? 0 : dip) + up * 62; spinBall = 20 + (up01 ? fly * 720 : 0);
                b[Ch.LookY] = b[Ch.Look2Y] = Lerp(-.3f, 1f, up); b[Ch.LookX] = b[Ch.Look2X] = .8f; b[Ch.HeadR] = 2 + 13 * up; b[Ch.Lid] = .8f; b[Ch.Lean] = 2 * up;
                float fw = _idleWas < 0 ? 0 : _idleWas % period / period;
                if (Crossed(fw, ph, .2f)) Cue(RigCue.Flick, new V2(bx, by));
                if (Crossed(fw, ph, .82f)) Cue(RigCue.Catch, new V2(bx, by));
            }
            else
            {
                // Holds it down by the hip and warms up.
                float k = Step(period * 3, period * 3 + .4f, t) * (1 - Step(8.6f, 9f, t));
                b[Ch.GX] = Lerp(px, 37, k); b[Ch.GY] = Lerp(py, 20, k); bx = b[Ch.GX] + 6; by = b[Ch.GY] + 10; spinBall = Lerp(20, 54, k);
                float left = Bump(4.9f, 5.0f, 5.25f, 5.5f, t), right = Bump(5.7f, 5.8f, 6.05f, 6.3f, t), snort = Bump(7.0f, 7.25f, 7.35f, 7.6f, t), swell = Bump(6.5f, 6.95f, 7.0f, 7.2f, t);
                b[Ch.HeadR] = 17 * left - 19 * right - 7 * snort + 5 * swell; b[Ch.Lid] = left + right > .4f ? 0 : .5f; b[Ch.Jaw] = 7 * snort; b[Ch.Breath] += .06f * swell; b[Ch.Lean] = 4 * left - 4 * right - 6 * snort; b[Ch.LookX] = .8f;
                b[Ch.HeadY] += 1.5f * swell; b[Ch.HeadX] = 2 * snort;
                if (At(4.98f) || At(5.78f)) Cue(RigCue.Crack, _neck);
                if (At(7.05f) || At(7.2f)) Cue(RigCue.Snort, Hd(new V2(50, 58)));
            }
            _q = "idle_rugby"; _qAt = 0; b[Ch.QX] = bx; b[Ch.QY] = by; b[Ch.QR] = spinBall; b[Ch.QS] = 1; b[Ch.QF] = 1;
            Again(9.2f);
        }

        // ---------------- Лопух: plays with matches and burns his fingers ----------------

        static readonly float[] MatchPaw = { .8f, 0, 1.3f, 1, 1.6f, 1, 1.85f, 2, 2.0f, 3, 2.35f, 4, 5.6f, 4, 5.7f, 5, 7.0f, 5, 7.3f, 6, 8.3f, 6, 8.8f, 0 };

        void Match(float[] b, float t)
        {
            float lit = t > 1.98f && t < 5.62f ? 1 : 0, burn = Clamp01((t - 2.3f) / 3.3f), ouch = Bump(5.6f, 5.66f, 6.7f, 7.0f, t), blow = Bump(7.2f, 7.4f, 8.2f, 8.4f, t), stare = Bump(2.1f, 2.5f, 5.5f, 5.62f, t);
            float sh = Sin(_t * 52);
            _st[0] = new V2(b[Ch.HX], b[Ch.HY]); _st[1] = new V2(-10, 78); _st[2] = new V2(26, 24); _st[3] = new V2(33, 34);
            _st[4] = new V2(27 + Jitter(14, 1) * .8f, 47 + Jitter(12, 2) * .8f); _st[5] = new V2(24 + 9 * sh, 50 + 5 * Cos(_t * 47)); _st[6] = new V2(38, 47);
            var p = Path(t, MatchPaw, _st); b[Ch.HX] = p.X; b[Ch.HY] = p.Y; b[Ch.HR] = 22;
            if (t > 1.3f && t < 5.62f)
            {
                _p = "idle_match"; _pAt = 1; b[Ch.PX] = 9; b[Ch.PY] = 1; b[Ch.PS] = 1; b[Ch.PR] = Lerp(-10, 34, Step(1.95f, 2.4f, t)); b[Ch.PS] = Lerp(1f, .55f, burn);
                if (lit > 0)
                {
                    var end = new V2(9 + 19 * b[Ch.PS], 1).Rot(b[Ch.PR]);
                    _q = (int)(_t * 11) % 2 == 0 ? "idle_mflame0" : "idle_mflame1"; _qAt = 1; b[Ch.QX] = end.X; b[Ch.QY] = end.Y; b[Ch.QR] = 0; b[Ch.QS] = .8f + .15f * Sin(_t * 23);
                }
            }
            // Can't take his eyes off it.
            b[Ch.LookX] = Lerp(b[Ch.LookX], .95f, stare); b[Ch.LookY] = Lerp(b[Ch.LookY], -.15f, stare); b[Ch.Look2X] = Lerp(b[Ch.Look2X], .6f, stare); b[Ch.Look2Y] = Lerp(b[Ch.Look2Y], -.6f, stare);
            b[Ch.Lid] = stare > .5f ? 1.15f : 1f; b[Ch.Jaw] = 9 * stare * burn + 22 * ouch + 3 * blow; b[Ch.HeadR] += -5 * stare + 9 * ouch - 4 * blow; b[Ch.HeadX] = 2.5f * stare * burn; b[Ch.Lean] = -4 * stare * burn + 6 * ouch;
            if (ouch > .3f) { _eye = "pain"; float hop = Math.Abs(Sin((t - 5.6f) * 11)); b[Ch.HipY] = 6 * hop * ouch; b[Ch.NY] = 8 * hop * ouch; b[Ch.FY] = 6 * hop * ouch; b[Ch.NR] = -14 * hop; _handN = "open"; }
            if (At(1.98f)) Cue(RigCue.Match, _handNAt);
            if (At(5.64f)) Cue(RigCue.Ouch, _handNAt);
            if (At(7.5f) || At(7.8f) || At(8.1f)) Cue(RigCue.Puff, Hd(B.Mouth + new V2(8, 0)), .5f);
            b[Ch.Breath] += .03f * blow * Sin(t * 20);
            Again(9.4f);
        }

        // ---------------- Ямка: cigar, coin, and the eye under the patch ----------------

        void Cigar(float[] b, float t)
        {
            float draw = Bump(.3f, .7f, 1.3f, 1.6f, t), blow = Bump(1.7f, 1.9f, 2.5f, 2.8f, t);
            b[Ch.Glow] = draw; b[Ch.Breath] += .05f * draw - .02f * blow; b[Ch.ItemR] = 5 * draw - 4 * blow + 1.5f * Sin(_t * 2); b[Ch.Jaw] = 5 * blow; b[Ch.HeadR] += 7 * blow;
            for (int i = 0; i < 4; i++) if (At(1.85f + i * .2f)) Cue(RigCue.Puff, Hd(B.Mouth + new V2(6, 2)), .7f);
            // Two flips of the coin.
            float ph = -1; float c0 = 3.2f, per = 1.25f;
            if (t > c0 && t < c0 + 2 * per) ph = (t - c0) % per / per;
            float show = Bump(2.9f, 3.1f, 6.1f, 6.4f, t);
            float px = 19, py = 30;
            b[Ch.HX] = Lerp(b[Ch.HX], px, show); b[Ch.HY] = Lerp(b[Ch.HY], py, show); b[Ch.HR] = Lerp(6, 36, show);
            if (show > .05f)
            {
                _q = "idle_coin"; _qAt = 0; b[Ch.QS] = Math.Min(1, show * 1.4f); b[Ch.QX] = px + 9; b[Ch.QY] = py + 8; b[Ch.QF] = 1;
                if (ph >= 0)
                {
                    float fly = Clamp01((ph - .16f) / .64f), up = 4 * fly * (1 - fly);
                    b[Ch.HY] += Bump(.08f, .15f, .18f, .3f, ph) * 6 - Bump(.78f, .84f, .86f, 1f, ph) * 3;
                    b[Ch.QY] = py + 8 + up * 58; b[Ch.QX] = px + 9 + up * 5;
                    _handN = "open"; b[Ch.LookY] = Lerp(b[Ch.LookY], 1, up); b[Ch.Look2Y] = Lerp(-.5f, 1f, up); b[Ch.Look2X] = .4f; b[Ch.HeadR] = 12 * up;
                    b[Ch.QF] = up > .02f ? Cos(fly * 31.4f) : 1; if (Math.Abs(b[Ch.QF]) < .12f) b[Ch.QF] = .12f;
                    if (At(c0 + .16f * per) || At(c0 + 1.16f * per)) Cue(RigCue.Flick, new V2(b[Ch.QX], b[Ch.QY]), 1.4f);
                    if (At(c0 + .8f * per) || At(c0 + 1.8f * per)) Cue(RigCue.Catch, new V2(b[Ch.QX], b[Ch.QY]), .5f);
                }
                else { b[Ch.Look2Y] = -.8f; b[Ch.LookY] = -.8f; b[Ch.HeadR] = -5 * show; }
            }
            // Nobody is looking? Lifts the patch: the eye under it is perfectly fine.
            float peek = Bump(6.7f, 7.0f, 8.7f, 8.95f, t);
            b[Ch.Patch] = Bump(6.95f, 7.15f, 8.6f, 8.8f, t);
            if (peek > .01f)
            {
                var e = B.Patch + new V2(3, 9); PawF(b, Lerp(9, e.X - B.ShF.X, peek), Lerp(-28, e.Y - B.ShF.Y, peek), -.7f); _farBack = false; _handF = "point"; b[Ch.GR] = 24;
                float side = t < 7.55f ? 1 : t < 8.05f ? -1 : .6f; b[Ch.LookX] = Lerp(b[Ch.LookX], side, peek); b[Ch.LookY] = 0; b[Ch.Look2X] = b[Ch.LookX]; b[Ch.Look2Y] = 0;
                b[Ch.Lid] = t > 8.25f && t < 8.5f ? .5f : 1; b[Ch.BrowY] = 2 * peek; b[Ch.HeadR] += -3 * peek;
            }
            Again(9.6f);
        }

        // ---------------- Хвост: hones the cleaver and admires it ----------------

        void Cleaver(float[] b, float t)
        {
            float hone = Bump(.4f, .8f, 3.7f, 4.0f, t), admire = Bump(4.0f, 4.5f, 6.4f, 6.8f, t);
            float st = Clamp(t - .8f, 0, 2.9f), ph = st / .72f % 1f, stroke = Smooth(Clamp01(ph / .55f)) - Smooth(Clamp01((ph - .55f) / .45f));
            // steel in the far paw, cleaver in the near one
            _q = "idle_steel"; _qAt = 2; b[Ch.QS] = 1; b[Ch.QF] = 1; b[Ch.QR] = Lerp(20, 58, hone); b[Ch.QX] = 6; b[Ch.QY] = 0;
            PawF(b, Lerp(6, 6, hone), Lerp(-28, -22, hone)); _farBack = false; b[Ch.GR] = 20;
            _p = "idle_cleaver"; _pAt = 1; b[Ch.PS] = 1; b[Ch.PX] = 7; b[Ch.PY] = 0;
            var rest = new V2(B.ShN.X + 17, B.ShN.Y - 25);
            var work = new V2(12 + 13 * stroke, 40 - 11 * stroke); var up = new V2(20, 50 + Sin(_t * 1.6f));
            var p = V2.Lerp(V2.Lerp(rest, work, hone), up, admire); b[Ch.HX] = p.X; b[Ch.HY] = p.Y; b[Ch.HR] = 0;
            b[Ch.PR] = Lerp(Lerp(-24 + 3 * Sin(_t * 1.7f), 14 - 24 * stroke, hone), 66, admire);
            b[Ch.LookY] = b[Ch.Look2Y] = Lerp(b[Ch.LookY], -.7f, Math.Max(hone, admire * .3f)); b[Ch.LookX] = Lerp(b[Ch.LookX], .9f, Math.Max(hone, admire));
            b[Ch.HeadR] += -5 * hone + 5 * admire + 2.4f * Sin(_t * 1.7f); b[Ch.Jaw] = 8 * admire; b[Ch.Lean] = 2.5f * Sin(_t * 1.7f) + 3 * admire - 2 * hone; b[Ch.Breath] += .02f * admire;
            _tailWag = Math.Max(_tailWag, admire);
            _glintOnProp = true; b[Ch.Glint] = Step(4.9f, 5.6f, t); b[Ch.GlintS] = .45f * Bump(4.85f, 5.0f, 5.35f, 5.5f, t) + .95f * Bump(5.42f, 5.58f, 5.7f, 5.95f, t);
            if (At(5.5f)) Cue(RigCue.Glint, _handNAt + new V2(10, 24));
            for (int i = 0; i < 4; i++) if (At(.8f + (i + .28f) * .72f)) Cue(RigCue.Hone, _handFAt + new V2(24, 0).Rot(58), 1f);
            Again(9.4f);
        }
    }
}
