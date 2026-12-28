using System;

namespace Krotoboom.Core
{
    /// <summary>
    /// The body of the cyborg. He stands in a tub, so he has no steps; a furnace in the belly makes him shake and smoke,
    /// the lamp and the living eye look wherever they please, and the drill for a nose turns when he gets excited.
    /// </summary>
    public sealed partial class MoleRig
    {
        public const int Iron = 6;
        public bool IsIron => _who == Iron;

        /// <summary>Seconds since he was put together, see <see cref="Boot"/>.</summary>
        public float BootT { get; private set; } = 99;
        /// <summary>When the lamp comes on after the last part has fallen into place, and when he is himself.</summary>
        public const float LampAt = 1.75f, AwakeAt = 3.1f;
        /// <summary>His parts are only coming together: no fire in him yet.</summary>
        public void Boot() { BootT = 0; _drillV = 0; _rate = 0; }

        /// <summary>Is the lamp on?</summary>
        public bool Lit => Parts[(int)Slot.Eye].On && Parts[(int)Slot.Eye].Sprite != "eye_shut";

        string _eye2;                               // the living eye's own mind
        float _beat, _rate = .9f, _drill, _drillV, _drillWas, _drillWant, _dead;
        int _pipe;

        /// <summary>Legs: only standing, flying and falling are left to him.</summary>
        Legs IronLegs(bool air) => _in.Knocked && air ? Legs.Tumble : air && (_airT > .07f || Math.Abs(_vy) > 220) ? Legs.Air : Legs.Stand;

        /// <summary>The tub stands where it stands; the pipes run down into the concrete.</summary>
        void TubLegs()
        {
            Part(Slot.BootN, "boot", new V2(0, 9)); Off(Slot.BootF);
            Limb(Slot.LegF, "leg", T(B.HipF + new V2(0, 3)), new V2(B.FootF, 15), B.LegA, B.LegB, 1, out _);
            Limb(Slot.LegN, "leg", T(B.HipN + new V2(0, 3)), new V2(B.FootN, 15), B.LegA, B.LegB, 1, out _);
        }

        string LivingEye(string lamp)
        {
            if (_eye is "joy" or "pain") return _eye;
            if (_eye2 != null) return _eye2;
            return _blink < .13f ? "shut" : _in.Fear > .5f || _body == Body.Flail || _body == Body.Boot ? "wide" : _body == Body.Aim ? "half" : "open";
        }

        static readonly V2[] Pipes = { new V2(-36.8f, 80), new V2(-28.6f, 71) };
        V2 Pipe(int i) => T(B.Pack) + (Pipes[i] - B.Pack).Rot(_lean + _packR);

        /// <summary>The furnace, the exhaust and the drill: on top of every pose.</summary>
        void Engine(float dt)
        {
            float rate = _body switch
            {
                Body.Boot => BootT < LampAt ? 0 : 5f, Body.Aim => 1.6f + 2.6f * _in.Charge, Body.Act => 3f, Body.Scared => 3.6f, Body.Cheer or Body.Dance => 2.4f, Body.Flail or Body.Hurt or Body.GetUp => 3.2f,
                Body.Burn => 4f, Body.Hold => 1.3f, _ => .9f,
            } * (1 - _dead);
            _rate = Lerp(_rate, rate, 1 - (float)Math.Exp(-dt * 5));
            int was = (int)Math.Floor(_beat);
            _beat += _rate * dt;
            float ph = _beat - (float)Math.Floor(_beat);
            if ((int)Math.Floor(_beat) != was) { _pipe ^= 1; Cue(RigCue.Smoke, Pipe(_pipe), .7f + _rate * .15f); }
            float thump = Bump(0, .1f, .14f, .5f, ph) * Math.Min(1, _rate);
            _c[Ch.HipY] += 1.3f * thump; _c[Ch.HeadY] -= .9f * thump; _c[Ch.HeadR] += Jitter(31, 6) * .5f * Math.Min(1.4f, _rate); _c[Ch.HatR] += Jitter(27, 2) * .8f * Math.Min(1.4f, _rate);
            _packR += Sin(_t * 71) * 1.1f * thump;

            float want = _body switch { Body.Aim => 3 + 6 * _in.Charge, Body.Act => 9, Body.Cheer => 7, Body.Dance => 6, Body.Flail => 5, Body.Scared => 2, Body.Boot => BootT > LampAt ? 8 * Bump(LampAt, LampAt + .3f, AwakeAt - .7f, AwakeAt, BootT) : 0, _ => _drillWant };
            if (want > 2.5f && _drillWas <= 2.5f) Cue(RigCue.Whirr, Hd(B.Hang), Clamp(want / 7f, .4f, 1.2f));
            _drillWas = want;
            _drillV = Lerp(_drillV, want, 1 - (float)Math.Exp(-dt * (want > _drillV ? 7 : 2.2f)));
            _drill += _drillV * dt;
            _drillWant = 0; _dead = 0;
        }

        static readonly string[] DrillTurns = { "drill0", "drill1", "drill2" };
        void IronNose() => Part(Slot.Hang, DrillTurns[(int)(_drill * 3) % 3], Hd(B.Hang) + new V2(Sin(_t * 90) * .06f * _drillV, 0), _headR);

        // ---------------- idle: scans the place, short-circuits, tries the drill, wants out of the tub ----------------

        void Tinker(float[] b, float t)
        {
            float scan = 1 - Step(2.3f, 2.6f, t) * (1 - Step(9.4f, 9.8f, t)), dead = Bump(2.6f, 2.75f, 4.72f, 4.76f, t), hit = Math.Max(Bump(4.2f, 4.33f, 4.34f, 4.5f, t), Bump(4.55f, 4.7f, 4.71f, 4.95f, t));
            // The lamp sweeps slowly from side to side, like a lighthouse with bad intentions; the living eye has other interests.
            float sweep = Sin(t * 2.62f);
            b[Ch.LookX] = Lerp(b[Ch.LookX], Clamp(sweep * 1.5f, -1, 1), scan); b[Ch.LookY] *= 1 - scan; b[Ch.HeadR] = 2.4f * sweep * scan;
            b[Ch.Look2X] = Sin(_t * .9f + 2.6f) * .9f; b[Ch.Look2Y] = Cos(_t * 1.3f + 1.2f) * .7f;
            if (At(.6f) || At(1.8f) || At(9.5f)) Cue(RigCue.Beep, Hd(B.Eye), .7f);
            _dead = dead;

            // A short circuit: sparks, the head drops, everything goes dark.
            float zap = Bump(2.6f, 2.65f, 3.2f, 3.4f, t);
            if (dead > .1f)
            {
                b[Ch.HeadR] += -13 * dead + Jitter(47, 1) * 9 * zap; b[Ch.HeadX] += Jitter(53, 4) * 1.6f * zap; b[Ch.Lean] = -4 * dead + Jitter(49, 7) * 3 * zap; b[Ch.Jaw] = 15 * dead; b[Ch.HipY] = -1.5f * dead;
                _eye = zap > .2f && Jitter(38, 3) > -.05f ? "wide" : "shut";
                _eye2 = zap > .2f ? "wide" : "open"; b[Ch.Look2X] = -.8f; b[Ch.Look2Y] = -.35f;         // the living eye looks at the lamp: not again
                b[Ch.HX] -= 2 * dead; b[Ch.HR] = 6 + Jitter(44, 9) * 20 * zap; _handN = zap > .3f && Jitter(29, 5) > 0 ? "open" : "fist";
            }
            if (At(2.62f)) Cue(RigCue.Short, Hd(B.Eye), 1f);
            if (At(2.95f)) Cue(RigCue.Short, T(new V2(6, 50)), .7f);
            if (At(3.3f)) Cue(RigCue.Steam, Hd(B.Jaw), .6f);
            // His living paw knows what to do: two good blows on the pan.
            float arm = Bump(3.75f, 4.15f, 5.0f, 5.35f, t);
            if (arm > .01f)
            {
                var up = new V2(16, 33); var blow = new V2(2, 34);
                var p = V2.Lerp(new V2(9, -29.6f), V2.Lerp(up, blow, hit), arm);
                PawF(b, p.X, p.Y, -.8f); _farBack = false; b[Ch.GR] = Lerp(6, 40, arm);
                b[Ch.HeadR] -= 9 * hit; b[Ch.HeadY] -= 2.4f * hit; b[Ch.HatY] = -1.4f * hit; _eye2 = hit > .4f ? "pain" : _eye2;
            }
            if (At(4.33f)) Cue(RigCue.Clang, Hd(new V2(8, 97)), .8f);
            if (At(4.7f)) Cue(RigCue.Clang, Hd(new V2(8, 97)), 1.1f);
            if (t > 4.72f && t < 5.15f) { _eye = "wide"; b[Ch.HeadR] += 7 * Bump(4.72f, 4.82f, 4.95f, 5.15f, t); }
            if (At(4.8f)) Cue(RigCue.Beep, Hd(B.Eye), 1.1f);

            // Tries the drill and the claw.
            float test = Bump(5.3f, 5.55f, 6.7f, 7.0f, t);
            if (test > .01f)
            {
                _drillWant = 6.5f * test;
                b[Ch.LookX] = Lerp(b[Ch.LookX], .95f, test); b[Ch.LookY] = Lerp(b[Ch.LookY], -.5f, test); b[Ch.HeadR] += 5 * test + Jitter(50, 2) * 2.4f * test; b[Ch.Lean] += 2 * test;
                PawN(b, Lerp(5, 25, test), Lerp(-30, -9, test)); b[Ch.HR] = Lerp(6, 30, test); _handN = Sin(t * 19) > 0 ? "open" : "fist"; b[Ch.Look2X] = .5f; b[Ch.Look2Y] = -.9f;
            }

            // Wants out of the tub. Never works.
            float pull = Bump(7.4f, 7.7f, 8.6f, 8.72f, t), give = Bump(8.72f, 8.85f, 9.3f, 9.7f, t);
            if (pull > .01f || give > .01f)
            {
                float j = Jitter(43, 3);
                b[Ch.HipY] = 7.5f * pull + 1.2f * j * pull - 3 * give; b[Ch.Lean] = 7 * Sin(t * 7) * pull - 6 * give; b[Ch.HeadR] += 9 * pull - 13 * give; b[Ch.Jaw] = -2 * pull + 11 * give;
                PawN(b, Lerp(5, 1, pull), Lerp(-30, -34, pull)); PawF(b, Lerp(9, 3, pull), Lerp(-29.6f, -34, pull)); _farBack = pull < .5f;
                _eye2 = pull > .5f ? "pain" : "half"; b[Ch.Lid] = pull > .5f ? 1.15f : .5f; b[Ch.LookY] = Lerp(b[Ch.LookY], -.9f, Math.Max(pull, give)); b[Ch.LookX] = Lerp(b[Ch.LookX], .2f, pull);
                if (pull > .4f) _drillWant = 1.5f;
            }
            if (At(7.9f) || At(8.25f) || At(8.55f)) Cue(RigCue.Steam, _idleT < 8.1f || _idleT > 8.4f ? Hd(new V2(-14, 84)) : T(new V2(24, 48)), .8f);
            if (At(8.74f)) Cue(RigCue.Clang, new V2(0, 12), .55f);
            if (At(8.95f)) Cue(RigCue.Puff, Hd(B.Mouth), 1.1f);
            Again(10.2f);
        }

        // ---------------- moods of his own ----------------

        /// <summary>The living paw covers the living eye, the claw covers the furnace. The lamp goes on looking.</summary>
        void IronScared(float[] b)
        {
            float f = _in.Fear, j = Jitter(38, 3); var e = B.Eye2 - B.ShF;
            PawF(b, e.X - 1 + j * .6f, e.Y - 3, -.9f); _handF = "open"; b[Ch.GR] = 60; _farBack = false;
            PawN(b, 22, -21 + j); _handN = "open"; b[Ch.HR] = 30;
            b[Ch.HipY] = -3; b[Ch.Lean] = 3 + j; b[Ch.HeadR] = -8 + j * 2; b[Ch.Jaw] = 4 + 4 * Sin(_t * 41); b[Ch.Lid] = f > .85f ? 1.2f : 1f; b[Ch.LookX] = .8f; b[Ch.LookY] = .3f; b[Ch.BrowY] = 2; b[Ch.HatY] = 1.2f * Math.Abs(Sin(_t * 41));
        }

        /// <summary>From a heap of parts that has just come together to a fighter: the lamp, the drill, a stretch, a look round.</summary>
        void BootPose(float[] b)
        {
            float t = BootT, on = Step(LampAt, LampAt + .15f, t), up = Bump(LampAt + .05f, LampAt + .3f, AwakeAt - .5f, AwakeAt, t);
            b[Ch.HeadR] = -9 * (1 - on) + 13 * up + Jitter(45, 2) * 3 * up; b[Ch.Lean] = -4 * (1 - on) + 5 * up; b[Ch.HipY] = -2 * (1 - on) + 5 * up; b[Ch.Jaw] = 6 * (1 - on) + 20 * up;
            b[Ch.Lid] = on > .5f ? 1.2f : 0; b[Ch.LookX] = b[Ch.Look2X] = .5f; b[Ch.LookY] = b[Ch.Look2Y] = .3f * up; b[Ch.BrowY] = 3 * up;
            PawN(b, Lerp(5, -17, up), Lerp(-30, 26, up), up > .4f ? .7f : -1); PawF(b, Lerp(9, 27, up), Lerp(-29.6f, 22, up), -.8f); if (up > .5f) _handN = _handF = Sin(t * 21) > 0 ? "open" : "fist"; b[Ch.HR] = b[Ch.GR] = 0;
            _eye2 = on > .5f ? "wide" : "shut";
        }
    }
}
