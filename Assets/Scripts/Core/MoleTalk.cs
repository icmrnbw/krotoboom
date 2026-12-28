using System;

namespace Krotoboom.Core
{
    /// <summary>Talking: the mouth goes with every picture that pops up in the speech cloud, and everybody waves his paws in his own way.</summary>
    public sealed partial class MoleRig
    {
        float _sayT = 9, _sayPower = 1, _talkFor;
        int _sayN;

        /// <summary>Neither hurt nor frightened nor busy: it could say something.</summary>
        public bool Calm => _body is Body.Idle or Body.Talk or Body.Hold or Body.Cheer or Body.Dance or Body.Shame;

        /// <summary>For so many seconds it is busy talking: its own little occupation waits.</summary>
        public void Speak(float seconds) => _talkFor = seconds;

        /// <summary>One word: the mouth opens and shuts, the head nods, a paw goes up. Power 1 = said, 1.4 = shouted.</summary>
        public void Say(float power) { _sayT = 0; _sayPower = power; _sayN++; }

        /// <summary>How much of a word is being said right now, 0..power.</summary>
        float Word => Bump(0, .06f, .15f, .4f, _sayT) * _sayPower;

        void TalkPose(float[] b)
        {
            float w = Word, near = (_sayN & 1) == 1 ? w : 0, far = w - near, sway = Sin(_t * 2.6f + _who);
            b[Ch.Breath] = .016f * Sin(_t * 2.1f + _who); b[Ch.LookX] = b[Ch.Look2X] = .9f; b[Ch.LookY] = b[Ch.Look2Y] = .1f; b[Ch.Lid] = 1; b[Ch.HR] = b[Ch.GR] = 0;
            _farBack = false;
            switch (_who)
            {
                case Nyuh:          // raves: now one paw flies up, now the other, and the eyes go where they like
                    Fling(b, near, 12 + 3 * Sin(_t * 8.3f), -21 + 3 * Sin(_t * 11.7f), -17, 23); FlingF(b, far, 17 + 3 * Sin(_t * 7.1f + 1), -19 + 3 * Cos(_t * 10.3f), 28, 21);
                    b[Ch.HeadR] = Jitter(9, 4) * 7; b[Ch.HeadX] = Jitter(11, 2) * 1.4f; b[Ch.Lean] = 5 + 3 * w; b[Ch.Lid] = 1.15f;
                    b[Ch.LookX] = Sin(_t * 3.3f) * .9f; b[Ch.LookY] = Cos(_t * 2.7f) * .6f; b[Ch.Look2X] = Sin(_t * 2.9f + 2.6f) * .9f; b[Ch.Look2Y] = Cos(_t * 3.7f + 1.2f) * .7f;
                    break;
                case Kopusha:       // leans back and taps the air with one claw
                    PawN(b, 23 + 3 * w, -13 + 13 * w); _handN = "point"; b[Ch.HR] = 6 - 22 * w; PawF(b, 1, -25); b[Ch.Lean] = -4 + 5 * w; b[Ch.HeadR] = 4 + 2 * sway; b[Ch.Lid] = .5f; b[Ch.BrowY] = 1.5f;
                    b[Ch.Glint] = Step(.1f, .5f, _sayT); b[Ch.GlintS] = .8f * Bump(.1f, .22f, .34f, .5f, _sayT);
                    break;
                case Bur:           // beats his fist into his palm
                    PawF(b, 15, -21 - 2 * w); _handF = "open"; b[Ch.GR] = 60; PawN(b, 16 + 17 * w, -26 + 7 * (1 - w)); _handN = "fist"; b[Ch.HipY] = -2.2f * w; b[Ch.Lean] = 2 + 5 * w; b[Ch.HeadR] = -4 + sway; b[Ch.Lid] = .6f; b[Ch.BrowR] = -6;
                    break;
                case Lopuh:         // shows how big it was going to be
                    Fling(b, w, 9, -22, -18, 25); FlingF(b, w, 14, -20, 29, 23); b[Ch.HipY] = -2 + 5 * w; b[Ch.Lean] = 4 - 4 * w; b[Ch.HeadR] = 3 * sway; b[Ch.Lid] = 1.15f; b[Ch.BrowY] = 2 * w;
                    break;
                case Yamka:         // gives orders
                    PawF(b, 29 + 2 * w, 2 + 21 * w); _farBack = true; _handF = "point"; b[Ch.GR] = 24 + 18 * w; PawN(b, 3, -24); _handN = "fist"; b[Ch.Lean] = 1 + 6 * w; b[Ch.HeadR] = 2 - 3 * sway; b[Ch.Lid] = .6f; b[Ch.BrowR] = -5 * w;
                    break;
                case Hvost:         // chops the air into portions
                    PawF(b, 31 + 3 * w, 21 - 33 * w); _farBack = true; _handF = "open"; b[Ch.GR] = -10 - 40 * w; PawN(b, 4, -25); b[Ch.HipY] = -2.4f * w; b[Ch.Lean] = 2 + 5 * w; b[Ch.HeadR] = 2 * sway; b[Ch.Lid] = .6f; _tailWag = .6f;
                    break;
                default:            // the cyborg: one claw, the other claw
                    PawN(b, 17, -17 + 17 * near, -.7f); PawF(b, 19, -17 + 17 * far, -.7f); b[Ch.HeadR] = (near > 0 ? 7 : -7) * w; b[Ch.HipY] = 1.6f * w;
                    break;
            }
        }

        /// <summary>The near paw goes from its place in front of the chest (x, y) up behind the head (u, v), round the face and not across it.</summary>
        void Fling(float[] b, float k, float x, float y, float u, float v)
        {
            k = Math.Min(k, 1.15f);
            float out01 = 4 * k * (1 - k) * -9;
            PawN(b, Lerp(x, u, k) + out01, Lerp(y, v, k), Lerp(-1, .7f, Clamp01(k))); _handN = "open";
        }
        /// <summary>The far paw goes from (x, y) up in front of the forehead, behind the head.</summary>
        void FlingF(float[] b, float k, float x, float y, float u, float v)
        {
            k = Math.Min(k, 1.15f);
            PawF(b, Lerp(x, u, k), Lerp(y, v, k), Lerp(-1, -.7f, Clamp01(k))); _handF = "open"; _farBack = true;
        }

        /// <summary>The mouth, over whatever else the mole is doing.</summary>
        void Mouth(float dt)
        {
            _sayT += dt; _talkFor -= dt;
            float w = Word;
            if (w <= 0) return;
            _c[Ch.Jaw] = Math.Max(_c[Ch.Jaw], w * (IsIron ? 13 : 17 + 6 * Sin(_sayT * 44)));
            _c[Ch.HeadR] += 6 * w; _c[Ch.BrowY] += 2 * w; _c[Ch.HatY] += w;
        }
    }
}
