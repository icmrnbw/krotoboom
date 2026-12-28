using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>Turns the small happenings of a mole's body (a puff, a step, a glint) into effects and sounds.</summary>
    public static class Cues
    {
        static readonly Color SmokePale = Comic.Hex("cdbfa6"), SmokeDark = Comic.Hex("8d8171"), Brass = Comic.Hex("e0a83c"), Dust = Comic.Hex("b59a78"), Soot = Comic.Hex("5a5149"), Volt = Comic.Hex("8fd0ff");

        public static void Play(MoleView v, Vfx fx, int face, bool loud)
        {
            var list = v.Rig.Events;
            for (int n = 0; n < list.Count; n++)
            {
                var e = list[n]; var p = v.At(e.X, e.Y); float k = Mathf.Max(.2f, e.Power <= 0 ? 1 : e.Power), u = v.Unit;
                switch (e.Cue)
                {
                    case RigCue.Puff:
                        fx.Puff(p.x, p.y, 17 * k * u, n % 2 == 0 ? SmokePale : SmokeDark, face * Random.Range(14f, 34f), Random.Range(16f, 34f), 1.5f, Vfx.Mid, .6f); break;
                    case RigCue.Ring:
                        fx.Ring(p.x, p.y, 7 * u, 30 * u, 1.3f, SmokePale, Vfx.Mid); break;
                    case RigCue.Snort:
                        fx.Puff(p.x, p.y, 12 * k * u, SmokePale, face * 60, -8, .5f, Vfx.Mid); Say("snort", p, .35f, loud); break;
                    case RigCue.Glint:
                        fx.Stamp(Comic.Get("ember"), p.x, p.y, 0, 15 * u, .16f, Color.white, Vfx.Front, .2f); fx.Stamp(Comic.Get("ember"), p.x, p.y, 45, 9 * u, .2f, Comic.Yellow, Vfx.Front, .2f); Say("glint", p, .3f, loud); break;
                    case RigCue.Step:
                        if (loud && v.Rig.OnWire) Say("wire_step", p, .4f * k, true, .16f);
                        else if (loud) { fx.Puff(p.x, p.y + 1, 7 * k, Dust, Random.Range(-14f, 14f), 7, .35f); Say("step", p, .22f * k, true, .16f); }
                        break;
                    case RigCue.Grab: Say("wire_step", p, .5f, loud, .12f); Say("catch", p, .2f, loud); break;
                    case RigCue.Land:
                        fx.Thud(p.x, p.y, 22 + 26 * k, Dust, k > .9f ? .18f : 0); Say("land", p, Mathf.Clamp(.25f + k * .4f, .2f, .8f), loud); break;
                    case RigCue.Spark: fx.Sparks(p.x, p.y, (int)(5 * k), 160, 8); Say("match", p, .3f, loud); break;
                    case RigCue.Match: fx.Sparks(p.x, p.y, 6, 120, 8); fx.Flames(p.x, p.y + 4 * u, 2, 12 * u, 1); Say("match", p, .4f, loud); break;
                    case RigCue.Ouch: fx.Sparks(p.x, p.y, 7, 200, 9); fx.Puff(p.x, p.y, 13 * u, SmokeDark, 0, 26, .7f); Say("ouch", p, .4f, loud); break;
                    case RigCue.Flick: Say("flick", p, .25f * Mathf.Min(k, 1.2f), loud); break;
                    case RigCue.Catch: Say("catch", p, .25f, loud); break;
                    case RigCue.Crack: fx.Stamp(Comic.Get("lines"), p.x, p.y, 0, 16 * u, .12f, Comic.Cream, Vfx.Mid, 1.6f); Say("crack", p, .45f, loud); break;
                    case RigCue.Hone: fx.Sparks(p.x, p.y, 4, 190, 9, face > 0 ? .7f : 2.4f, .4f); Say("hone", p, .3f, loud); break;
                    case RigCue.Shell: fx.Chunks(p.x, p.y, 1, Brass, 190 * k, 7, 1, _shell ??= new[] { Comic.Get("splinter0") }); Say("shell", p, .35f, loud); break;
                    case RigCue.Bolt: Say("bolt", p, .5f, loud); break;
                    case RigCue.Whoosh: Say("whoosh", p, .6f, loud); break;
                    case RigCue.Cough: fx.Puff(p.x, p.y, 9 * u, Comic.Hex("a7ad3a"), face * 40, 8, .5f, Vfx.Mid); Say("cough", p, .4f, loud, .5f); break;
                    case RigCue.Hop: Say("hop", p, .3f, loud); break;
                    case RigCue.Draw: Say("draw", p, .35f, loud, .3f); break;
                    // The cyborg is a noisy neighbour.
                    case RigCue.Smoke: fx.Puff(p.x, p.y, 11 * k * u, n % 2 == 0 ? Soot : SmokeDark, Random.Range(-7f, 7f), Random.Range(30f, 46f), 1.25f, Vfx.Back, .5f); break;
                    case RigCue.Clang:
                        fx.Sparks(p.x, p.y, (int)(3 + 5 * k), 190, 9); fx.Stamp(Comic.Get("lines"), p.x, p.y, Random.Range(0, 90), 20 * k * u, .1f, Comic.Cream, Vfx.Mid, 1.5f);
                        Say("clank", p, Mathf.Clamp(.2f + .35f * k, .2f, .75f), loud, .02f); break;
                    case RigCue.Whirr: Say("drill", p, .4f * Mathf.Min(k, 1.2f), loud, .5f); break;
                    case RigCue.Short:
                        fx.Sparks(p.x, p.y, (int)(9 * k), 230, 10, 0, 3.2f, Volt); fx.Arc(new[] { p + new Vector2(-9, 5) * u, p, p + new Vector2(11, 9) * u }, 2.4f * u, Color.white, Volt, .22f);
                        Say("short", p, .5f * k, loud, .1f); break;
                    case RigCue.Beep: Say("blip", p, .3f * k, loud); break;
                    case RigCue.Steam:
                        for (int i = 0; i < 3; i++) fx.Puff(p.x, p.y, (10 + 4 * i) * k * u, SmokePale, face * -(26 + 20 * i), 18 + 10 * i, .55f, Vfx.Mid, .6f);
                        Say("steam", p, .35f * k, loud, .12f); break;
                }
            }
            list.Clear();
        }
        static Spr[] _shell;

        static void Say(string name, Vector2 at, float vol, bool loud, float gap = .05f) { if (loud) Sound.At(name, at, vol, .1f, gap); }
    }
}
