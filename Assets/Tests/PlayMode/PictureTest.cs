using System.Collections;
using System.Collections.Generic;
using System.IO;
using Krotoboom.Core;
using Krotoboom.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Krotoboom.Tests
{
    /// <summary>
    /// Takes pictures of the game into KROTO_SHOTS (needs a virtual display). KROTO_SCENES picks the scenes,
    /// comma separated; without KROTO_SHOTS the test is skipped.
    /// </summary>
    public class PictureTest
    {
        string _dir;
        GameManager _gm;

        [UnityTest, Timeout(3600000)]
        public IEnumerator Pictures()
        {
            _dir = System.Environment.GetEnvironmentVariable("KROTO_SHOTS");
            Coach.Off = true;
            if (string.IsNullOrEmpty(_dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no KROTO_SHOTS or no display");
            Directory.CreateDirectory(_dir);
            string list = System.Environment.GetEnvironmentVariable("KROTO_SCENES");
            if (string.IsNullOrEmpty(list)) list = "menu,start,aim,boom,sky,weapons,ui";
            Time.captureFramerate = 60;
            for (int i = 0; i < 600 && (_gm == null || !_gm.IsReady); i++) { _gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            Assert.That(_gm != null && _gm.IsReady, "the game has started");
            // A phone's screen, drawn only when a picture is taken.
            _rt = new RenderTexture(2400, 1080, 24) { antiAliasing = 1 };
            _gm.Cam.enabled = false; _gm.Cam.targetTexture = _rt;
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; // as fast as it goes
            var canvas = _gm.HudCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _gm.Cam; canvas.planeDistance = 5; canvas.sortingOrder = 1000;
            yield return null;
            foreach (var s in list.Split(','))
            {
                var parts = s.Trim().Split(':');
                Debug.Log("[pictures] " + s);
                switch (parts[0])
                {
                    case "menu": yield return Menu(parts.Length > 1 ? parts[1] : ""); break;
                    case "start": yield return Begin(); break;
                    case "aim": yield return Aim(); break;
                    case "boom": yield return Boom(); break;
                    case "sky": yield return Sky(); break;
                    case "weapons": yield return Guns(parts.Length > 1 ? parts[1] : ""); break;
                    case "ui": yield return Panels(); break;
                    case "gang": yield return Crew(parts.Length > 1 ? parts[1] : ""); break;
                    case "perf": yield return Perf(); break;
                    case "days": yield return Days(parts.Length > 1 ? parts[1] : ""); break;
                    case "page": yield return Page(); break;
                    case "shapes": yield return Shapes(parts.Length > 1 ? parts[1] : ""); break;
                    case "new": yield return Newcomer(); break;
                    case "late": yield return Late(); break;
                    case "night": yield return Night(parts.Length > 1 ? parts[1] : ""); break;
                    case "bye": yield return Bye(); break;
                    case "strike": yield return Strike(); break;
                    case "edges": yield return Edges(parts.Length > 1 ? parts[1] : ""); break;
                    case "wet": yield return Wet(parts.Length > 1 ? parts[1] : ""); break;
                    case "posters": yield return Posters(); break;
                    case "high": yield return High(parts.Length > 1 ? parts[1] : ""); break;
                    case "hook": yield return Hook(parts.Length > 1 ? parts[1] : "1"); break;
                    case "paws": yield return Paws(); break;
                    case "bat": yield return Bat(parts.Length > 1 ? parts[1] : "4"); break;
                    case "nuke": yield return Nuke(parts.Length > 1 ? parts[1] : ""); break;
                    case "iron": yield return Iron(parts.Length > 1 ? parts[1] : ""); break;
                    case "talk": yield return Chatter(parts.Length > 1 ? parts[1] : "2"); break;
                    case "numbers": yield return Numbers(); break;
                    case "store": yield return Store(parts.Length > 1 ? parts[1] : ""); break;
                    case "postcards": yield return Postcards(parts.Length > 1 ? parts[1] : ""); break;
                }
            }
            Time.captureFramerate = 0; _gm.Cam.targetTexture = null; _gm.Cam.enabled = true;
            Coach.Off = false;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }
        RenderTexture _rt;

        IEnumerator Wait(float s) { int n = Mathf.Max(1, Mathf.RoundToInt(s * 60)); for (int i = 0; i < n; i++) yield return null; }

        /// <summary>Until so much real time has gone by: the menus run by the real clock.</summary>
        IEnumerator Real(float s) { float t = Time.unscaledTime + s; while (Time.unscaledTime < t) yield return null; }

        /// <summary>The same screens on phones and tablets of other shapes, with a camera hole on the left; or in the sizes asked for, e.g. shapes:1200x1080+1080x1170 (half of a screen).</summary>
        IEnumerator Shapes(string only)
        {
            var was = _rt;
            var sizes = new List<(int, int, float)> { (1440, 1080, 0f), (1920, 1080, 0f), (2520, 1080, .045f) };
            if (only != "") { sizes.Clear(); foreach (var q in only.Split('+')) { var wh = q.Split('x'); sizes.Add((int.Parse(wh[0]), int.Parse(wh[1]), 0)); } }
            foreach (var (w, h, hole) in sizes)
            {
                _rt = new RenderTexture(w, h, 24); _gm.Cam.targetTexture = _rt; Hud.TestInsets = new Vector2(hole, 0);
                string n = $"shape{w}_";
                _gm.DebugMenu(); yield return Real(.8f); Shot(n + "menu");
                _gm.MenuView.ShowDays(); yield return Real(1.4f); Shot(n + "days"); _gm.MenuView.ShowCard(Campaign.Days[14]); yield return Real(.6f); Shot(n + "card");
                _gm.DebugMatch(Campaign.Days[14], true, 3); yield return Real(1); Shot(n + "intro"); _gm.DebugEndIntro(); yield return Real(.7f); Shot(n + "turn");
                _gm.DebugDismissCurtain(); yield return Real(.8f); Shot(n + "play"); _gm.DebugWeapon(WeaponType.Rocket, true); yield return Real(.3f); Shot(n + "arsenal"); _gm.DebugWeapon(WeaponType.Rocket, false);
                _gm.DebugPause(true); yield return Real(.1f); Shot(n + "pause"); _gm.DebugSettings(true); yield return Real(.1f); Shot(n + "settings"); _gm.DebugSettings(false); _gm.DebugPause(false);
                var r = new MatchResult { Winner = 0, VsBot = true, Level = Campaign.Days[6], Turns = 5 }; r.Star[0] = r.Star[1] = true;
                _gm.DebugResult(r); yield return Real(1.8f); Shot(n + "result");
            }
            _rt = was; _gm.Cam.targetTexture = _rt; Hud.TestInsets = null;
            _gm.DebugMenu(); yield return null;
        }

        /// <summary>Speech clouds: talk[:day+n day+t day+who], n = at night, t = on a tablet, who = everybody from near.</summary>
        IEnumerator Chatter(string which)
        {
            foreach (var q in which.Split('+'))
            {
                string n = $"talk_{q}_"; var was = _rt; var moods = (Mood[])System.Enum.GetValues(typeof(Mood));
                if (q[0] == 't') { _rt = new RenderTexture(1920, 1440, 24); _gm.Cam.targetTexture = _rt; }
                bool night = q[0] == 'n'; float hour = night ? .74f : .2f; int d = q == "who" ? 2 : int.Parse(q.TrimStart('n', 't'));
                yield return Fresh(Campaign.Days[d - 1], false, 4); _gm.DebugFreezeTimer(); _gm.DebugDayTime(hour); var w = _gm.SimWorld;
                if (q == "who")
                {
                    int k = 0;
                    foreach (var m in w.Moles)
                    {
                        if (m == _gm.ActiveMole) continue;
                        _gm.DebugZoom(120, new Vector3(m.X + 40 * m.Facing, m.Y + 74)); yield return Wait(.3f);
                        var l = _gm.DebugSay(m, m.Facing, 2 + k % 2, moods[k % moods.Length], k % 3 == 2); k++;
                        yield return Wait(l.At(1) + .1f); Shot($"{n}{m.Id}a"); yield return Wait(l.End - l.T - .3f); Shot($"{n}{m.Id}b"); yield return Wait(.8f);
                    }
                }
                else
                {
                    // The life of one cloud, then what the moles make of it themselves.
                    _gm.DebugFollow(); yield return Wait(1); var a = _gm.ActiveMole; Mole near = null;
                    foreach (var m in w.Moles) if (m != a && (near == null || Mathf.Abs(m.X - a.X) + Mathf.Abs(m.Y - a.Y) < Mathf.Abs(near.X - a.X) + Mathf.Abs(near.Y - a.Y))) near = m;
                    var l = _gm.DebugSay(near, a.X > near.X ? 1 : -1, 3, Mood.Chat, false); float at = 0;
                    foreach (var t in new[] { .05f, .1f, .16f, .24f, .34f, .66f, 1.12f, 2f, l.End + .05f, l.End + .12f }) { yield return Wait(t - at); at = t; Shot($"{n}a{t:0.00}"); }
                    yield return Wait(.5f); int said = 0;
                    for (int i = 0; i < 8 && said < 6; i++)
                    {
                        _gm.DebugChat(); for (int f = 0; f < 90 && _gm.TalkView.Lines.Count == 0; f++) yield return null;
                        while (_gm.TalkView.Lines.Count > 0)
                        {
                            var c = _gm.TalkView.Lines[0]; while (c.T < c.At(c.N) + .3f && c.T < c.End) yield return null;
                            Shot($"{n}c{said++}"); while (_gm.TalkView.Lines.Contains(c)) yield return null;
                            for (int f = 0; f < 30 && _gm.TalkView.Lines.Count == 0; f++) yield return null;       // is there an answer?
                        }
                    }
                }
                _gm.DebugFreezeTimer(false); _rt = was; _gm.Cam.targetTexture = _rt;
            }
        }

        /// <summary>A quiet match with Red to move.</summary>
        IEnumerator Fresh(LevelDef level = null, bool bot = false, int seed = 7)
        {
            _gm.DebugMatch(level, bot, seed);
            _gm.DebugDayTime(.2f); _gm.DebugWeather(WeatherKind.Clear); _gm.SimWorld.Wind = 3;
            yield return Wait(.5f);
            if (_gm.Team == 1 && level == null) { _gm.DebugDismissCurtain(); yield return Wait(.2f); _gm.DebugSkip(); yield return Wait(2.6f); }
            _gm.DebugDismissCurtain();
            _gm.DebugDayTime(.2f); _gm.DebugWeather(WeatherKind.Clear); _gm.SimWorld.Wind = 3;
            yield return Wait(.6f);
        }

        /// <summary>The gang: title, page, hats on all three in a fight, the portrait, the pay-sheet. gang[:1920x1080+2400x1080]</summary>
        IEnumerator Crew(string only)
        {
            var was = _rt; var kept = new Dictionary<int, int>(); foreach (var l in Campaign.Days) kept[l.Day] = Progress.Mask(l.Day);
            foreach (var q in (only == "" ? "2400x1080" : only).Split('+'))
            {
                var wh = q.Split('x'); string n = $"gang{wh[0]}_"; _rt = new RenderTexture(int.Parse(wh[0]), int.Parse(wh[1]), 24); _gm.Cam.targetTexture = _rt; var menu = _gm.MenuView;
                Gang.Forget(); Gang.Set(1240, 6); Gang.Set("nyuh", 0, 0); Gang.Set("kopusha", 240, 7); Gang.Set("bur", 60, 0); foreach (var h in new[] { "lamp", "crown", "bucket" }) Gang.Give(h);
                Gang.Rename("bur", "Кувалда");
                _gm.DebugMenu(); yield return Real(1f); Shot(n + "menu");
                menu.ShowGang(); yield return Real(1f); Shot(n + "page0");
                Gang.Wear("kopusha", "crown"); Gang.Wear("nyuh", "lamp"); Gang.Wear("bur", "bucket");
                foreach (var h in new[] { "crown", "tophat", "jester", "fish" }) { menu.DebugLook(1, h); yield return Real(.6f); Shot(n + "try_" + h); }
                menu.DebugLook(0, "nest"); yield return Real(.6f); Shot(n + "nyuh"); menu.DebugLook(2, null); yield return Real(.6f); Shot(n + "bur");
                _gm.DebugMatch(Campaign.Days[0], true, 3); yield return Real(.3f); _gm.DebugEndIntro(); yield return Real(.9f); Shot(n + "turn");
                _gm.DebugDismissCurtain(); yield return Real(.6f); Shot(n + "fight");
                foreach (var m in _gm.SimWorld.Moles) if (m.Team == 0) { _gm.DebugZoom(80, new Vector3(m.X, m.Y + 50)); yield return Real(.3f); Shot(n + "near" + m.Hero); }
                foreach (var l in Campaign.Days) Progress.Forget(l.Day);
                _gm.DebugFinish(0, 5); _gm.DebugSkip();
                for (float end = Time.unscaledTime + 40; Time.unscaledTime < end && !_gm.ResultShown;) yield return null;
                Assert.That(_gm.ResultShown, "the results have come"); yield return Real(1f); Shot(n + "pay0"); yield return Real(2.6f); Shot(n + "pay1");
                var full = new FightFacts { VsBot = true, Won = true, Turns = 7, Wrecked = 73, Alive = 3 }; var all = new Dictionary<string, (bool, int)> { ["nyuh"] = (true, 2), ["kopusha"] = (true, 0), ["bur"] = (true, 1) };
                Gang.Forget(); Gang.Set(900, 9); Gang.Set("kopusha", 170, 3); Gang.Give("crown"); Gang.Wear("kopusha", "crown");
                var r = new MatchResult { Winner = 0, VsBot = true, Level = Campaign.Days[6], Turns = 7, Pay = Gang.Settle(full, Campaign.Days[6], 7, all, 2) }; r.Star[0] = r.Star[1] = r.Star[2] = true;
                _gm.DebugResult(r); yield return Real(3.6f); Shot(n + "pay_full");
                _gm.DebugResult(new MatchResult { Winner = 1, VsBot = true, Turns = 7, Place = Campaign.Days[4], Pay = Gang.Settle(new FightFacts { VsBot = true, Turns = 7, Wrecked = 12 }, null, 0, all, 0) }); yield return Real(3f); Shot(n + "pay_lost");
                _gm.DebugResult(new MatchResult { Winner = 1, Turns = 7, Place = Campaign.Days[4], Pay = Gang.Settle(new FightFacts { Turns = 7 }, null, 0, all, 0) }); yield return Real(3f); Shot(n + "pay_two");
            }
            Gang.Forget(); foreach (var k in kept) Progress.Set(k.Key, k.Value);
            _rt = was; _gm.Cam.targetTexture = _rt; _gm.DebugMenu(); yield return null;
        }

        /// <summary>The title screen; menu:1920x1440 = on a screen of that size.</summary>
        IEnumerator Menu(string size)
        {
            var was = _rt; string n = "menu_";
            if (size != "") { var wh = size.Split('x'); _rt = new RenderTexture(int.Parse(wh[0]), int.Parse(wh[1]), 24); _gm.Cam.targetTexture = _rt; n += size + "_"; }
            _gm.DebugMenu();
            yield return Wait(.1f); Shot(n + "0"); yield return Wait(2.6f); Shot(n + "1");
            yield return Wait(2.2f); Shot(n + "2");
            var talk = _gm.MenuView.Stage.Clouds;
            for (int i = 0; i < 6; i++)
            {
                for (float end = Time.unscaledTime + 12; Time.unscaledTime < end && talk.Lines.Count == 0;) yield return null;      // the menus run by the real clock
                if (talk.Lines.Count == 0) break;
                var l = talk.Lines[0]; while (l.T < l.At(l.N) + .3f) yield return null;
                Shot($"{n}say{i}"); while (talk.Lines.Contains(l)) yield return null;
            }
            _rt = was; _gm.Cam.targetTexture = _rt;
        }

        /// <summary>The page with the days, fresh and half way through, a card, the opening of a day, the results and the next lock coming off.</summary>
        IEnumerator Page()
        {
            var kept = new Dictionary<int, int>();
            foreach (var l in Campaign.Days) { kept[l.Day] = Progress.Mask(l.Day); Progress.Forget(l.Day); }
            _gm.DebugMenu(); yield return Wait(.3f);
            _gm.MenuView.ShowDays(); yield return Wait(1.6f); Shot("page_new");
            int[] mask = { 7, 7, 3, 5, 1, 7 };
            for (int i = 0; i < mask.Length; i++) Progress.Set(i + 1, mask[i]);
            _gm.MenuView.ShowDays(); yield return Wait(.25f); Shot("page_pop"); yield return Wait(1.5f); Shot("page_half");
            foreach (int d in new[] { 1, 3, 4, 5, 6, 7, 10, 11, 13, 14, 15, 16 }) { _gm.MenuView.ShowCard(Campaign.Days[d - 1]); yield return Real(.6f); Shot($"page_card{d:00}"); }
            foreach (int d in new[] { 15, 2 })
            {
                _gm.DebugMatch(Campaign.Days[d - 1], true, 3); yield return Wait(.2f); Shot($"page_intro{d}a"); yield return Wait(.9f); Shot($"page_intro{d}b"); yield return Wait(1.7f); Shot($"page_intro{d}c");
                _gm.DebugEndIntro(); yield return Wait(.12f); Shot($"page_intro{d}d"); yield return Wait(.7f); Shot($"page_intro{d}e");
            }
            _gm.DebugDismissCurtain(); yield return Wait(.3f); _gm.DebugWeapon(WeaponType.Rocket, true); yield return Wait(.2f); Shot("page_arsenal"); _gm.DebugWeapon(WeaponType.Rocket, false);
            var r = new MatchResult { Winner = 0, VsBot = true, Level = Campaign.Days[6], Turns = 5, First = true }; r.Star[0] = r.Star[2] = true;
            Progress.Set(7, 5);
            _gm.DebugResult(r); yield return Real(1.1f); Shot("page_result0"); yield return Real(1.6f); Shot("page_result1");
            _gm.MenuView.ShowNext(8);
            foreach (float t in new[] { .8f, .25f, .15f, .5f, .9f }) { yield return Real(t); Shot($"page_next{(int)(t * 100)}"); }
            _gm.DebugResult(new MatchResult { Winner = 1, VsBot = true, Level = Campaign.Days[6], Turns = 5 }); yield return Real(2f); Shot("page_lost");
            var e = new MatchResult { Winner = 0, VsBot = true, Level = Campaign.Days[15], Turns = 9 }; e.Star[0] = e.Star[1] = e.Star[2] = true;
            _gm.DebugResult(e); yield return Real(2.4f); Shot("page_final");
            _gm.DebugResult(new MatchResult { Winner = 0, VsBot = false, Turns = 7 }); yield return Real(1.4f); Shot("page_two");
            _gm.DebugResult(new MatchResult { Winner = 1, VsBot = true, Turns = 7 }); yield return Real(1.4f); Shot("page_bot");
            foreach (var k in kept) Progress.Set(k.Key, k.Value);
            _gm.DebugMenu(); yield return null;
        }

        /// <summary>What there is besides the campaign: a glove that teaches, the places for a free match, a word about the game, the way out.</summary>
        IEnumerator Newcomer()
        {
            _gm.DebugMenu(); yield return Real(.8f); Shot("new_title"); _gm.DebugLeave(); yield return Real(.4f); Shot("new_leave");
            _gm.MenuView.ShowPlaces(true); yield return Real(1.5f); Shot("new_places");
            _gm.DebugSettings(true); yield return Real(.1f); Shot("new_settings"); _gm.DebugAbout(0); yield return Real(.1f); Shot("new_about"); _gm.DebugAbout(1); yield return Real(.1f); Shot("new_reset"); _gm.DebugAbout(-1); _gm.DebugSettings(false);
            Coach.Off = false; Coach.Forget();
            _gm.DebugMatch(Campaign.Days[0], true, 3); _gm.DebugDismissCurtain(); yield return Wait(1.2f);
            for (int i = 0; i < 6; i++) { Shot("new_aim" + i); yield return Wait(.5f); }
            Coach.Learned(Coach.Step.Aim); yield return Wait(.6f); Shot("new_arsenal"); Coach.Learned(Coach.Step.Arsenal); yield return Wait(.7f); Shot("new_walk"); yield return Wait(1.6f); Shot("new_walk2");
            Coach.Forget(); Coach.Off = true;
            _gm.DebugFree(Campaign.Days[6], false, 4); yield return Wait(.7f); Shot("new_free0"); _gm.DebugEndIntro(); yield return Wait(.8f); Shot("new_free1");
            _gm.DebugResult(new MatchResult { Winner = 1, VsBot = false, Place = Campaign.Days[6], Turns = 6 }); yield return Real(1.6f); Shot("new_result");
            _gm.DebugMenu(); yield return null;
        }

        /// <summary>What came last: heavy weapons on their way, the temper of the computer, moles in a heap, the moon on the weather plate, results.</summary>
        IEnumerator Late()
        {
            var was = _rt; int nerve = Settings.BotNerve;
            foreach (var (w, h) in new[] { (2400, 1080), (1440, 1080) })
            {
                _rt = new RenderTexture(w, h, 24); _gm.Cam.targetTexture = _rt; string n = $"late{w}_";
                _gm.DebugMenu(); yield return Real(.2f);
                for (int i = 0; i < 3; i++) { Settings.BotNerve = i; _gm.MenuView.ShowPlaces(true); yield return Real(i == 0 ? 1.4f : .3f); Shot(n + "bot" + i); }
                _gm.MenuView.ShowPlaces(false); yield return Real(1.4f); Shot(n + "two");
                _gm.DebugMatch(Campaign.Days[10], false, 7); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); yield return Wait(1f); Shot(n + "moon");
                _gm.DebugWeapon(WeaponType.Rocket, true); yield return Wait(.2f); Shot(n + "arsenal"); _gm.HudView.Refuse(WeaponType.MegaBomb); yield return null; Shot(n + "refused"); _gm.DebugWeapon(WeaponType.Rocket, false);
                var m = _gm.SimWorld.Moles; var to = _gm.ActiveMole;
                foreach (var o in m) if (o != to) { o.X = to.X + (o.Id - 2) * 9; o.Y = to.Y + 4; }
                _gm.DebugFollow(210); yield return Wait(1.2f); Shot(n + "heap");
                for (int i = 0; i < 4; i++) { _gm.DebugDismissCurtain(); yield return Wait(.3f); _gm.DebugSkip(); for (int t = 0; t < 400 && _gm.PhaseName != "Curtain"; t++) yield return null; }
                yield return Wait(.7f); Shot(n + "brought"); _gm.DebugDismissCurtain(); yield return Wait(.3f);
                var r = new MatchResult { Winner = 0, VsBot = true, Level = Campaign.Days[8], Turns = 6 }; r.Star[0] = r.Star[1] = r.Star[2] = true;
                _gm.DebugResult(r); yield return Real(2.4f); Shot(n + "won");
                _gm.DebugResult(new MatchResult { Winner = 1, VsBot = true, Level = Campaign.Days[15], Turns = 9 }); yield return Real(2f); Shot(n + "lost");
                _gm.DebugResult(new MatchResult { Winner = 0, VsBot = false, Place = Campaign.Days[6], Turns = 6 }); yield return Real(2f); Shot(n + "free");
            }
            Settings.BotNerve = nerve; _rt = was; _gm.Cam.targetTexture = _rt; _gm.DebugMenu(); yield return null;
        }

        /// <summary>Every place in the dead of the night and in the rain: is there still something to see?</summary>
        IEnumerator Night(string only)
        {
            foreach (var l in Campaign.Days)
            {
                if (only != "" && System.Array.IndexOf(only.Split('+'), l.Day.ToString()) < 0) continue;
                _gm.DebugMatch(l, false, 7); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.74f); yield return Wait(1.4f); Shot($"night{l.Day:00}_a");
                float W = _gm.Map.Mask.Width, g = _gm.Map.Ground;
                _gm.DebugZoom(360, new Vector3(W * .5f, g + 200)); yield return Wait(.2f); Shot($"night{l.Day:00}_b");
                _gm.DebugWeather(WeatherKind.Rain); yield return Wait(.3f); Shot($"night{l.Day:00}_c");
            }
        }

        /// <summary>How each of them takes leave, the last two of a team together.</summary>
        IEnumerator Bye()
        {
            yield return Fresh(null, false, 7);
            var all = _gm.SimWorld.Moles;
            foreach (int k in new[] { 0, 3, 1, 4, 2 })
            {
                _gm.DebugDismissCurtain(); yield return Wait(.3f);
                _gm.SimWorld.Hurt(all[k], 999); _gm.DebugSkip();
                for (int t = 0; t < 600 && !_gm.Leaving; t++) yield return null;
                for (int f = 0; f < 16; f++) { yield return Wait(.13f); Shot($"bye{k}_{f:00}"); }
                for (int t = 0; t < 900 && _gm.PhaseName is not ("Curtain" or "GameOver"); t++) yield return null;
                Shot($"bye{k}_99");
            }
            yield return Fresh(null, false, 7); all = _gm.SimWorld.Moles;
            all[4].X = all[3].X + 44; all[4].Y = all[3].Y; yield return Wait(.3f);
            _gm.SimWorld.Hurt(all[3], 40); _gm.SimWorld.Hurt(all[4], 999); _gm.SimWorld.Hurt(all[3], 999); _gm.DebugSkip();
            for (int t = 0; t < 600 && !_gm.Leaving; t++) yield return null;
            for (int f = 0; f < 16; f++) { yield return Wait(.13f); Shot($"bye7_{f:00}"); }
        }

        /// <summary>What becomes of posters, lamps and furniture when a house falls over.</summary>
        IEnumerator Posters()
        {
            foreach (int day in new[] { 4, 0 })
            {
                yield return Fresh(day == 0 ? null : Campaign.Days[day - 1], false, 4); _gm.DebugFreezeTimer();
                var w = _gm.SimWorld; var at = new Vector3(_gm.ActiveMole.X, _gm.ActiveMole.Y + 60); _gm.DebugZoom(300, at); yield return Wait(.3f); Shot($"posters{day}_00");
                // The storey below loses its walls: the rest comes down in one piece.
                foreach (var b in w.Blocks.FindAll(b => b.Mat is Mat.Brick or Mat.Concrete or Mat.RConcrete && Mathf.Abs(b.X - at.x) < 420 && b.Y < at.y - 100 && b.Y > at.y - 260 && b.Radius > 40)) w.DamageBlock(b, 99999);
                for (int f = 1; f < 16; f++) { _gm.DebugZoom(300, at); yield return Wait(f < 9 ? .3f : 1f); Shot($"posters{day}_{f:00}"); }
            }
        }

        /// <summary>Hits in quick succession, on one mole and on a neighbour.</summary>
        IEnumerator Numbers()
        {
            yield return Fresh(null, false, 5); _gm.DebugFreezeTimer();
            var foes = _gm.SimWorld.Moles.FindAll(m => m.Team != _gm.Team); foes[1].X = foes[0].X + 40; foes[1].Y = foes[0].Y;
            var at = new Vector3(foes[0].X, foes[0].Y + 60); int[] hits = { 15, 0, 3, 0, 24, 0, 3, 0, 3, 0, 0, 0 };
            _gm.SimWorld.Hurt(foes[1], 38);
            for (int i = 0; i < hits.Length; i++) { if (hits[i] > 0) _gm.SimWorld.Hurt(foes[0], hits[i]); _gm.DebugZoom(185, at); yield return Wait(.2f); Shot($"numbers{i:00}"); }
        }

        /// <summary>Both ends of every place, as far as the camera goes, before and after shells have come down there; and the whole of it.</summary>
        IEnumerator Edges(string only)
        {
            foreach (var l in Campaign.Days)
            {
                if (only != "" && System.Array.IndexOf(only.Split('+'), l.Day.ToString()) < 0) continue;
                yield return Fresh(l, false, 4); _gm.DebugFreezeTimer(); var w = _gm.SimWorld; float W = _gm.Map.Mask.Width; string n = $"edge{l.Day:00}_";
                float Top(float x) { int y = _gm.Map.Mask.Height - 1; while (y > 0 && !_gm.Map.Mask.Solid((int)x, y)) y--; return y; }
                foreach (var (q, x) in new[] { ("l", 0f), ("r", W) })
                {
                    float at = Mathf.Max(Top(Mathf.Clamp(x, 60, W - 60)), w.WaterLevel);
                    _gm.DebugZoom(300, new Vector3(x, at + 60)); yield return Wait(.2f); Shot(n + q + "0");
                    foreach (float d in new[] { 4f, 150f, 330f }) { float bx = Mathf.Abs(x - d); w.Explode(bx, Top(bx), 60, 40, 1f, 2f); }
                    yield return Wait(1.6f); _gm.DebugZoom(300, new Vector3(x, at + 60)); yield return Wait(.1f); Shot(n + q + "1");
                }
                _gm.DebugZoom(5000, new Vector3(W * .5f, _gm.Map.Ground + 300)); yield return Wait(.2f); Shot(n + "w");
            }
        }

        /// <summary>Acid and oil: a flask in a tower, barrels on a roof, pockets of oil that are blown open, moles covered with it.</summary>
        IEnumerator Wet(string only)
        {
            bool Want(string n) => only == "" || System.Array.IndexOf(only.Split('+'), n) >= 0;
            IEnumerator Watch(string name, float x, float y, float size, params float[] at)
            {
                float t = 0;
                foreach (float s in at)
                {
                    while (t < s) { yield return null; t += 1 / 60f; }
                    _gm.DebugZoom(size, new Vector3(x, y)); Shot($"wet_{name}{Mathf.RoundToInt(s * 100):0000}"); yield return null; t += 1 / 60f;
                }
            }
            foreach (var (name, angle) in new[] { ("flask", .9f), ("wall", .2f) })
            {
                if (!Want(name)) continue;
                yield return Fresh(Campaign.Days[7], false, 4); _gm.DebugFreezeTimer(); var m = _gm.ActiveMole;
                _gm.DebugZoom(170, new Vector3(m.X + 60, m.Y - 20)); _gm.SimWorld.Fire(m, WeaponType.Acid, angle, .12f, 0);
                yield return Watch(name, m.X + 60, m.Y - 20, 170, .15f, .4f, .7f, 1.1f, 2f, 4f, 8f, 16f);
            }
            if (Want("rain"))
            {
                yield return Fresh(Campaign.Days[7], false, 4); _gm.DebugFreezeTimer(); var foe = _gm.SimWorld.Moles.Find(q => q.Team != _gm.Team);
                float top = 0; foreach (var b in _gm.SimWorld.Blocks) if (Mathf.Abs(b.X - foe.X) < 200) top = Mathf.Max(top, b.Y);
                _gm.SimWorld.Call(_gm.ActiveMole, WeaponType.AcidRain, foe.X);
                yield return Watch("rain", foe.X, top - 60, 300, 1.6f, 2f, 2.4f, 3f, 4f, 7f, 12f);
            }
            foreach (int d in new[] { 1, 3, 4, 5, 6, 10, 11, 15 })
            {
                if (!Want("oil") && !Want("oil" + d)) continue;
                yield return Fresh(Campaign.Days[d - 1], false, 4); _gm.DebugFreezeTimer(); var w = _gm.SimWorld; var o = _gm.Map.Oil[0];
                float up = o.Y; while (w.SolidAt(o.X, up) || up < o.Y + 40) up++;
                _gm.DebugZoom(240, new Vector3(o.X, up + 60)); yield return Wait(.1f); Shot($"wet_oil{d:00}_0");
                w.Explode(o.X + 14, up, 50, 45, 1f, 2f);
                yield return Watch($"oil{d:00}_", o.X, up + 60, 240, .1f, .3f, .6f, 1f, 1.6f, 2.4f, 4f, 8f);
            }
            foreach (int d in new[] { 1, 3, 4, 5, 6, 10, 11, 15 })
            {
                if (!Want("dig") && !Want("dig" + d)) continue;
                yield return Fresh(Campaign.Days[d - 1], false, 4); _gm.DebugFreezeTimer(); var w = _gm.SimWorld; var o = _gm.Map.Oil[0];
                float up = o.Y; while (w.Mask.Solid((int)o.X, (int)up) || up < o.Y + 40) up++;
                for (float y = up; y > o.Y; y -= 8) { var c = w.Mask.Carve((int)o.X, (int)y, 13, 1f, 2); w.Dirty.Add(c); w.GroundDirty.Add(c); }
                yield return Watch($"dig{d:00}_", o.X, up + 60, 240, .1f, .3f, .6f, 1f, 1.6f, 2.4f, 4f, 8f);
            }
            if (Want("coat"))
            {
                yield return Fresh(Campaign.Days[2], false, 4); _gm.DebugFreezeTimer(); var w = _gm.SimWorld; var m = _gm.ActiveMole;
                for (int i = 0; i < 12; i++) w.Pour(Liquid.Oil, m.X - 20 + i * 4, m.Y + 70 + i * 3, 0, 0);
                yield return Watch("coat", m.X, m.Y + 40, 110, .1f, .3f, .6f, 1.2f); w.SetAlight(m); yield return Watch("torch", m.X, m.Y + 40, 110, .1f, .3f, .6f, 1.2f, 2f);
                w.Fire(m, WeaponType.Soda, -.4f, 1, 0); yield return Watch("soda", m.X, m.Y + 40, 110, .2f, .6f, 1.4f);
            }
        }

        /// <summary>The scaffolds above the clouds: by day, at dusk and at night, a cable cut, a scaffold and a crane coming down.</summary>
        /// <summary>The way of a hook that leads furthest towards the enemies, or as far up as possible.</summary>
        static bool GoodHook(World w, Mole m, bool up, out float angle)
        {
            angle = 0; float best = -1e9f; float foe = 0; int n = 0; foreach (var q in w.Moles) if (q.Team != m.Team) { foe += q.X; n++; }
            int dir = foe / Mathf.Max(1, n) > m.X ? 1 : -1;
            for (int i = -30; i <= 75; i++)
            {
                float a = i * Mathf.Deg2Rad; if (dir < 0) a = Mathf.PI - a;
                if (w.HookPath(m, a, null, out float x, out float y) != HookEnd.Holds) continue;
                float s = up ? y - m.Y : Mathf.Abs(x - m.X) - Mathf.Abs(y - m.Y) * .3f; if (s > best) { best = s; angle = a; }
            }
            return best > 150;
        }

        /// <summary>The grappling hook: hook[:day+day...], u before a day = as high as possible. Aim, flight, bite, the way over, a weapon in the middle, the cable cut.</summary>
        IEnumerator Hook(string which)
        {
            foreach (var q in which.Split('+'))
            {
                bool up = q[0] == 'u'; var l = Campaign.Days[int.Parse(q.TrimStart('u')) - 1]; string n = $"hook_{q}_"; float angle = 0; bool found = false;
                yield return Fresh(l, false, 5); _gm.DebugFreezeTimer(); var w = _gm.SimWorld; w.Wind = 0; var me = _gm.ActiveMole;
                foreach (var m in w.Moles)
                {   // the mole of this team that has the best way
                    if (found || m.Team != me.Team) continue;
                    if (GoodHook(w, m, up, out angle)) { found = true; if (m != me) (me.X, me.Y, m.X, m.Y) = (m.X, m.Y, me.X, me.Y); }
                }
                if (!found) { Debug.Log($"[Pictures] day {q}: no good place for a hook"); continue; }
                yield return Wait(.3f); GoodHook(w, me, up, out angle);
                _gm.DebugWeapon(WeaponType.Grapnel, true); yield return Wait(.1f); if (q == which.Split('+')[0]) Shot(n + "0menu"); _gm.DebugWeapon(WeaponType.Grapnel, false); yield return Wait(.7f); Shot(n + "1held");
                _gm.DebugAim(angle, 1); yield return Wait(1f); Shot(n + "2aim");
                _gm.DebugFire(WeaponType.Grapnel, angle, 1); HookLine line = null; int f = 0;
                foreach (int at in new[] { 2, 6, 14, 24 }) { while (f < at) { yield return null; f++; } if (w.HookFlies) Shot($"{n}3fly{at:00}"); }
                for (int i = 0; i < 90 && w.Lines.Count == 0; i++) yield return null;
                if (w.Lines.Count == 0) { Debug.Log($"[Pictures] day {q}: it has not bitten"); continue; }
                line = w.Lines[0]; f = 0;
                foreach (int at in new[] { 0, 3, 8, 18, 40 }) { while (f < at) { yield return null; f++; } Shot($"{n}4bite{at:00}"); }
                yield return Wait(.6f); int k = 0; float t = 0; bool stood = false, hung = false; _gm.DebugFollow(150);
                while (t < 26 && (me.Wire != null || t < 3) && k < 14)
                {
                    _gm.DebugWalk(line.Dir, .1f); yield return null; t += 1 / 60f;
                    if (me.WireUnder && !me.WireFirm && !hung) { hung = true; yield return Go(.5f); Shot(n + "6hang1"); yield return Go(.25f); Shot(n + "6hang2"); }
                    if (me.Wire != null && !stood && me.WireAt > line.Dist * .45f) { stood = true; _gm.DebugWeapon(WeaponType.Rocket, false); yield return Wait(1.1f); Shot(n + "7stand"); _gm.DebugAim(line.Dir > 0 ? .4f : 2.74f, .7f); yield return Wait(.6f); Shot(n + "7aim"); _gm.DebugAimOff(); yield return Wait(.3f); }
                    if (t > .5f + k * 1.6f) Shot($"{n}5walk{k++:00}");
                }
                Debug.Log($"[Pictures] day {q}: hook {line.HX:0},{line.HY:0} {line.Dist:0} px; after {t:0.0} s the mole is at {me.X:0},{me.Y:0}, on the cable {me.Wire != null}, hung {hung}");
                // Back on to the middle of it, and it is cut there.
                if (!line.Cut)
                {
                    for (t = 0; t < 12 && !(me.Wire != null && me.WireAt < line.Dist * .6f && me.WireAt > 40); t += 1 / 60f) { _gm.DebugWalk(-line.Dir, .1f); yield return null; }
                    yield return Wait(.4f); line.At(line.Dist * .5f, out float cx, out float cy); _gm.DebugZoom(300, new Vector3(cx, cy));
                    w.DamageBlock(line.Rope.Links[line.Rope.Links.Count / 2], 80); yield return Wait(.5f); Shot(n + "8worn"); w.DamageBlock(line.Rope.Links[line.Rope.Links.Count / 2], 80); f = 0;
                    foreach (int at in new[] { 1, 5, 12, 24, 45, 90, 180 }) { while (f < at) { yield return null; f++; } _gm.DebugZoom(300, new Vector3(cx, cy)); Shot($"{n}9cut{at:000}"); }
                    if (line.Wall != null) { w.DamageBlock(line.Wall, 9999); f = 0; foreach (int at in new[] { 5, 30, 90, 170 }) { while (f < at) { yield return null; f++; } Shot($"{n}99slip{at:000}"); } }
                }
                IEnumerator Go(float s) { for (float z = 0; z < s; z += 1 / 60f) { _gm.DebugWalk(line.Dir, .1f); yield return null; } t += s; }
            }
        }

        /// <summary>The six moles with the launcher and on the cable, one after another.</summary>
        IEnumerator Paws()
        {
            yield return Fresh(Campaign.Days[2], false, 5); _gm.DebugFreezeTimer(); var w = _gm.SimWorld; w.Wind = 0; int k = 0; var all = new List<Mole>(w.Moles);
            foreach (var m in all)
            {
                _gm.DebugPick(m); w.Supply(WeaponType.Grapnel, 9); _gm.DebugFollow(110); string n = $"paws_{k++}{m.Name}_"; int dir = m.Team == 0 ? 1 : -1; m.Facing = dir;
                _gm.DebugWeapon(WeaponType.Grapnel, false); yield return Wait(.9f); Shot(n + "0held");
                _gm.DebugAim(dir > 0 ? .75f : Mathf.PI - .75f, 1); yield return Wait(.5f); _gm.DebugFollow(110); Shot(n + "1up"); _gm.DebugAim(dir > 0 ? -.5f : Mathf.PI + .5f, 1); yield return Wait(.5f); _gm.DebugFollow(110); Shot(n + "2down"); _gm.DebugAimOff();
                if (!GoodHook(w, m, false, out float a)) { Debug.Log($"[Pictures] {m.Name}: no good place for a hook"); continue; }
                _gm.DebugFire(WeaponType.Grapnel, a, 1); for (int i = 0; i < 200 && (w.Lines.Count == 0 || w.Lines[w.Lines.Count - 1].MoleId != m.Id); i++) yield return null;
                if (w.Lines.Count == 0) continue;
                var line = w.Lines[w.Lines.Count - 1]; yield return Wait(.4f); int p = 0; _gm.DebugWeapon(WeaponType.Rifle, false);
                for (float t = 0; t < 9 && p < 3; t += 1 / 60f) { _gm.DebugFollow(110); _gm.DebugWalk(line.Dir, .1f); yield return null; if (m.Wire != null && m.WireAt > 70 + p * 9) Shot($"{n}3walk{p++}"); }
                yield return Wait(1f); _gm.DebugFollow(110); yield return Wait(.3f); Shot(n + "4stand"); _gm.DebugAim(line.Dir > 0 ? .5f : Mathf.PI - .5f, .6f); yield return Wait(.5f); _gm.DebugFollow(110); Shot(n + "5aim"); _gm.DebugAimOff();
                w.DamageBlock(line.Rope.Links[0], 999); yield return Wait(.12f); _gm.DebugFollow(110); Shot(n + "6fall"); yield return Wait(2);
            }
        }

        static bool Stands(World w, float x, float y)
        {
            for (int i = -6; i <= 6; i += 3) for (int j = 0; j <= 44; j += 4) if (w.SolidAt(x + i, y + j + .5f)) return false;
            return w.SolidAt(x, y - 1) || w.SolidAt(x - 5, y - 1) || w.SolidAt(x + 5, y - 1);
        }

        /// <summary>The club among the kegs: bat[:day+day...].</summary>
        IEnumerator Bat(string which)
        {
            foreach (var q in which.Split('+'))
            {
                yield return Fresh(Campaign.Days[int.Parse(q) - 1], false, 5); _gm.DebugFreezeTimer(); var w = _gm.SimWorld; w.Wind = 0; var me = _gm.ActiveMole; var pile = new List<Block>();
                float bx = 0, by = 0, angle = 0, best = 0; int dir = 1;             // the blow that goes furthest
                foreach (var keg in w.Kegs) foreach (int side in new[] { 1, -1 })
                {
                    bool ok = false; if (keg.Broken) continue;
                    for (int d = 20; d < 34 && !ok; d++) for (int y = -20; y < 24 && !ok; y++) if (Stands(w, keg.X - side * d, keg.Y + y)) { me.X = keg.X - side * d; me.Y = keg.Y + y; ok = true; }
                    for (float a = .3f; ok && a < 1.1f; a += .1f)
                    {
                        float b = side > 0 ? a : Mathf.PI - a;
                        if (w.KegPath(me, b, 6, null, pile, out float ex, out _) && Mathf.Abs(ex - me.X) > best) { best = Mathf.Abs(ex - me.X); bx = me.X; by = me.Y; angle = b; dir = side; }
                    }
                }
                Debug.Log($"[Pictures] day {q}: the furthest blow goes {best:0} px");
                if (best < 1) continue;
                me.X = bx; me.Y = by; me.Facing = dir; string n = $"bat_{q}_"; _gm.DebugFollow(200); _gm.DebugWeapon(WeaponType.Club, false); yield return Wait(1f); Shot(n + "0held"); _gm.DebugAim(angle, 1); yield return Wait(.8f); Shot(n + "1aim");
                w.KegsInReach(me, angle, pile); Debug.Log($"[Pictures] day {q}: {pile.Count} kegs in reach"); _gm.DebugFire(WeaponType.Club, angle, 1); int f = 0;
                foreach (int at in new[] { 1, 4, 9, 18, 30, 45, 60, 80, 100, 130 }) { while (f < at) { yield return null; f++; } Shot($"{n}2hit{at:000}"); }
            }
        }

        IEnumerator High(string only)
        {
            bool Want(string n) => only == "" || System.Array.IndexOf(only.Split('+'), n) >= 0;
            var l = Campaign.Days[12];
            if (Want("look"))
            {
                _gm.DebugMatch(l, false, 7); yield return Wait(.8f); Shot("high_intro"); yield return Fresh(l, false, 7); _gm.DebugFreezeTimer();
                float W = _gm.Map.Mask.Width; int i = 0;
                foreach (var hour in new[] { .3f, .52f, .75f })
                {
                    _gm.DebugDayTime(hour); yield return Wait(1.2f);
                    foreach (var (n, x, y, h) in new[] { ("a", 1080f, 900f, 230f), ("b", 700f, 560f, 330f), ("c", 1250f, 330f, 300f), ("d", W * .5f, 800f, 780f), ("e", 900f, 1250f, 260f) }) { _gm.DebugZoom(h, new Vector3(x, y)); yield return Wait(.12f); Shot($"high_{i}{n}"); }
                    i++;
                }
            }
            IEnumerator Watch(string name, float x, float y, float size, params float[] at)
            {
                float t = 0;
                foreach (float s in at)
                {
                    while (t < s) { yield return null; t += 1 / 60f; }
                    _gm.DebugZoom(size, new Vector3(x, y)); Shot($"high_{name}{Mathf.RoundToInt(s * 100):0000}"); yield return null; t += 1 / 60f;
                }
            }
            void Hit(World w, string pic, float x, float y) { Block best = null; float d = 1e9f; foreach (var b in w.Blocks) if (b.Pic == pic && !b.Broken) { float q = Mathf.Abs(b.X - x) + Mathf.Abs(b.Y - y); if (q < d) { d = q; best = b; } } if (best != null) w.Explode(best.X, best.Y, 60, 50, 1f, 2.2f); }
            if (Want("cable"))
            {
                yield return Fresh(l, false, 7); _gm.DebugFreezeTimer(); var w = _gm.SimWorld;
                for (int n = 0; n < 3; n++) { Hit(w, "cable", 900, 1200); yield return Watch("cut" + n + "_", 1080, 1040, 330, .1f, .35f); yield return Wait(.6f); }
                for (int n = 0; n < 3; n++) { Hit(w, "cable", 1026, 1200); yield return Wait(.4f); }
                yield return Watch("fall", 1100, 700, 620, .1f, .8f, 1.6f, 2.6f, 3.6f, 5f, 7f, 9f);
            }
            // From one scaffold at the cables of the other, as the player sees it.
            foreach (var (t, name) in new[] { (WeaponType.Rocket, "rocket"), (WeaponType.MachineGun, "burst"), (WeaponType.AntiTank, "round"), (WeaponType.Acid, "acid"), (WeaponType.Rifle, "chain") })
            {
                if (!Want(name)) continue;
                yield return Fresh(l, false, 7); _gm.DebugFreezeTimer(false); var w = _gm.SimWorld; w.Wind = 0; w.Supply(t, 9); _gm.DebugWeapon(t, false); var me = _gm.ActiveMole;
                var top = w.Moles.Find(m => m.Team == me.Team && m.Y > 1000); if (top != null && top != me) (me.X, me.Y, top.X, top.Y) = (top.X, top.Y, me.X, me.Y);
                yield return Wait(1.4f); float middle = w.Mask.Width * .5f; Block link = null; Rope cable = null; bool chain = name == "chain";
                foreach (var b in w.Blocks) if (!b.Broken && b.Rope != null && b.X > middle && b.Thin == chain && Mathf.Abs(b.Y - 1200) < 45 && (link == null || b.X < link.X)) { link = b; cable = b.Rope; }
                float angle = Mathf.Atan2(link.Y - me.Y - World.HandY, link.X - me.X), power = 1, best = 1e9f;
                if (!Weapons.Straight(t))
                    for (int a = 0; a <= 70; a++) for (int p = 8; p <= 20; p++)
                        if (w.SimulateShot(me, t, a * .01745f, p * .05f, 3, out float x, out float y) && Mathf.Abs(x - link.X) + Mathf.Abs(y - link.Y) is var d && d < best) { best = d; angle = a * .01745f; power = p * .05f; }
                for (int n = 0; n < 3 && !cable.Cut; n++)
                {
                    _gm.DebugAim(angle, power); yield return Wait(.7f); Shot($"high_{name}{n}a"); float was = cable.Left;
                    if (n == 0) _gm.DebugFire(t, angle, power); else w.Fire(me, t, angle, power, 3);
                    for (int i = 0; i < 600 && cable.Left >= was; i++) yield return null;
                    foreach (var (s, q) in new[] { ("b", .04f), ("c", .25f), ("d", .35f), ("e", .5f) }) { yield return Wait(q); Shot($"high_{name}{n}{s}"); }
                    Debug.Log($"[Pictures] {name} {n}: from {was:0.00} to {cable.Left:0.00}, cut {cable.Cut}"); yield return Wait(.8f);
                }
                yield return Wait(1.5f); Shot($"high_{name}9");
            }
            if (Want("crane"))
            {
                yield return Fresh(l, false, 7); _gm.DebugFreezeTimer(); var w = _gm.SimWorld;
                int whole = w.Blocks.FindAll(b => b.Pic == "mast" && !b.Broken).Count;
                for (int n = 0; n < 14 && w.Blocks.FindAll(b => b.Pic == "mast" && !b.Broken).Count == whole; n++) { Hit(w, "mast", 580, 900); yield return Wait(.25f); }
                yield return Watch("crane", 1000, 800, 720, .1f, .8f, 1.6f, 2.6f, 3.6f, 5f, 7f);
            }
        }

        /// <summary>
        /// The great bomb from the arsenal to the new sun, on the places asked for: nuke:2+14+n9+t2+f2+grid+roof, where n = at night, t = on a tablet,
        /// f = every single frame of it in small, to count the flashes (Tools/art/flashes.py), grid = the arsenal with it, roof = refused under a ceiling.
        /// </summary>
        IEnumerator Nuke(string only)
        {
            foreach (var q in (only == "" ? "grid+roof+2" : only).Split('+'))
            {
                string n = $"nuke_{q}_"; var was = _rt;
                if (q == "grid")
                {
                    yield return Fresh(Campaign.Days[1], false, 4); _gm.SimWorld.Supply(WeaponType.Nuke, 1); _gm.DebugWeapon(WeaponType.Nuke, true); yield return Wait(.3f); Shot(n + "0"); _gm.DebugWeapon(WeaponType.Nuke, false);
                    yield return Fresh(Campaign.Days[5], false, 4); _gm.DebugWeapon(WeaponType.Rocket, true); _gm.HudView.Refuse(WeaponType.Nuke); yield return Wait(.3f); Shot(n + "mine"); _gm.DebugWeapon(WeaponType.Rocket, false); continue;
                }
                if (q == "roof")
                {
                    yield return Fresh(Campaign.Days[3], false, 4); _gm.DebugFreezeTimer(); _gm.SimWorld.Supply(WeaponType.Nuke, 1); _gm.DebugWeapon(WeaponType.Nuke, false);
                    _gm.DebugAim(1.3f, .8f); yield return Wait(1.6f); Shot(n + "0"); _gm.DebugFire(WeaponType.Nuke, 1.3f, .8f); yield return Wait(.2f); Shot(n + "1"); continue;
                }
                bool night = q[0] == 'n', film = q[0] == 'f'; var day = Campaign.Days[int.Parse(q.TrimStart('n', 't', 'f')) - 1];
                if (q[0] == 't') { _rt = new RenderTexture(1920, 1440, 24); _gm.Cam.targetTexture = _rt; }
                yield return Fresh(day, false, 4); _gm.DebugFreezeTimer(false); if (night) _gm.DebugDayTime(.74f);
                var w = _gm.SimWorld; w.Supply(WeaponType.Nuke, 2); _gm.DebugWeapon(WeaponType.Nuke, false);
                yield return Wait(1.8f); Shot(n + "a0");
                float a = 9; foreach (float g in new[] { 1.3f, 1.57f, 1.1f, 1.84f, .9f, 2.05f, .72f, 2.4f }) if (w.SkyOpen(_gm.ActiveMole, g, out _, out _)) { a = g; break; }
                var at = _gm.ActiveMole; float ax = at.X;
                for (int i = 1; i < 60 && a > 8; i++)
                {   // to the nearest place under the open sky
                    float x = ax + (i % 2 == 0 ? 1 : -1) * i * 20, y = w.High; if (x < 100 || x > w.Mask.Width - 100) continue;
                    while (y > w.WaterLevel + 10 && !w.SolidAt(x, y)) y -= 3;
                    at.X = x; at.Y = y + 3; if (y > w.WaterLevel + 12 && w.SkyOpen(at, 1.3f, out _, out _)) a = 1.3f;
                }
                _gm.DebugAim(a, .8f); yield return Wait(1f); Shot(n + "a1");
                var v = _gm.GreatBomb;
                if (film)
                {
                    _gm.DebugFire(WeaponType.Nuke, a, .8f); yield return Film(n + "out", 40, () => _gm.PhaseName == "Curtain");
                    for (int k = 0; k < 12 && w.Dark > 1; k++) { _gm.DebugDismissCurtain(); yield return Wait(.2f); _gm.DebugSkip(); yield return Wait(.2f); for (int i = 0; i < 1500 && _gm.PhaseName != "Curtain"; i++) yield return null; }
                    _gm.DebugDismissCurtain(); yield return Wait(.2f); _gm.DebugSkip(); yield return Film(n + "back", 30, () => w.Dark == 0 && v.Dead <= 0 && v.SunT > 2.5f, () => { if (w.Dark == 0) _gm.DebugDismissCurtain(); }); continue;
                }
                _gm.DebugFire(WeaponType.Nuke, a, .8f); yield return Wait(.12f); Shot(n + "b0"); yield return Wait(.5f); Shot(n + "b1"); yield return Wait(.5f); Shot(n + "b2");
                for (int i = 0; i < 400 && v.T < 0; i++) yield return null;
                foreach (float t in new[] { .02f, .14f, .24f, .4f, .7f, 1f, 1.3f, 1.6f, 1.9f, 2.13f, 2.25f, 2.45f, 2.75f, 3.2f, 4f, 5f, 6f, 7f, 7.9f, 8.6f, 9.6f, 11f })
                {
                    for (int i = 0; i < 400 && v.T < t && v.T >= 0; i++) yield return null;
                    Shot($"{n}c{Mathf.RoundToInt(t * 100):0000}");
                }
                for (int i = 0; i < 1500 && _gm.PhaseName != "Curtain"; i++) yield return null;
                yield return Wait(.5f); Shot(n + "d0"); _gm.DebugDismissCurtain(); yield return Wait(1.2f); Shot(n + "d1");
                _gm.DebugAim(.6f, .8f); yield return Wait(.8f); Shot(n + "d2"); _gm.DebugFire(WeaponType.Rocket, .6f, .8f); yield return Wait(.5f); Shot(n + "d3");
                _gm.DebugZoom(5000, new Vector3(w.Mask.Width * .5f, _gm.Map.Ground + 300)); yield return Wait(.1f); Shot(n + "d4");
                for (int k = 0; k < 12 && w.Dark > 0; k++)
                {
                    for (int i = 0; i < 1500 && _gm.PhaseName != "Curtain"; i++) yield return null;
                    if (w.Dark == 0) { Shot(n + "e000"); _gm.DebugDismissCurtain(); yield return null; yield return null; break; }
                    _gm.DebugDismissCurtain(); yield return Wait(.2f); _gm.DebugSkip(); yield return Wait(.2f);
                }
                foreach (float t in new[] { .1f, .3f, .6f, .9f, 1.4f }) { for (int i = 0; i < 200 && v.SunT < t; i++) yield return null; Shot($"{n}e{Mathf.RoundToInt(t * 100):000}"); }
                _rt = was; _gm.Cam.targetTexture = _rt;
            }
        }

        /// <summary>
        /// The cyborg from the parachute to the scrap heap, on the days asked for: iron:2+n5+t8+grid, where n = at night, t = on a tablet, grid = the arsenal with him.
        /// Goes the way of a real match: two turns are over, the crate comes, somebody walks up to it, taps twice, and he takes the next turn of his team.
        /// </summary>
        IEnumerator Iron(string only)
        {
            foreach (var q in (only == "" ? "grid+2" : only).Split('+'))
            {
                string n = $"iron_{q}_"; var was = _rt;
                if (q == "grid")
                {
                    yield return Fresh(Campaign.Days[1], false, 4); _gm.DebugWeapon(WeaponType.Rocket, true); yield return Wait(.3f); Shot(n + "0"); _gm.HudView.Refuse(WeaponType.Cyborg); yield return Wait(.2f); Shot(n + "1");
                    _gm.SimWorld.Supply(WeaponType.Cyborg, 1); _gm.DebugWeapon(WeaponType.Cyborg, true); yield return Wait(.3f); Shot(n + "2"); _gm.DebugWeapon(WeaponType.Rocket, false); continue;
                }
                if (q[0] == 't') { _rt = new RenderTexture(1920, 1440, 24); _gm.Cam.targetTexture = _rt; }
                bool night = q[0] == 'n'; float hour = night ? .74f : .2f; var day = Campaign.Days[int.Parse(q.TrimStart('n', 't')) - 1];
                void Set() { _gm.DebugDayTime(hour); _gm.DebugWeather(WeatherKind.Clear); _gm.SimWorld.Wind = 3; }
                IEnumerator Phase(string name) { for (int i = 0; i < 1500 && _gm.PhaseName != name; i++) yield return null; }
                IEnumerator Next() { yield return Phase("Curtain"); _gm.DebugDismissCurtain(); yield return Phase("Play"); Set(); }
                _gm.DebugMatch(day, false, 4, 1); Set(); yield return Wait(.5f); _gm.DebugEndIntro(); var w = _gm.SimWorld;
                yield return Next(); yield return Wait(.2f); _gm.DebugSkip(); yield return Next(); yield return Wait(.2f); _gm.DebugSkip();
                for (int i = 0; i < 1500 && w.Crate == null; i++) yield return null;
                if (w.Crate == null) { Debug.LogError("no crate on day " + day.Day); continue; }
                var c = w.Crate; int f = 0;
                for (; c.Chute && f < 60 * 12; f++) { if (f is 6 or 30 || f % 60 == 0 && f > 0) Shot($"{n}a{f / 60f:00.0}"); yield return null; }
                Shot(n + "b0"); yield return null; yield return null; Shot(n + "b1"); yield return Wait(.2f); Shot(n + "b2"); yield return Wait(.5f); Shot(n + "b3");
                yield return Next(); _gm.DebugFreezeTimer(); yield return Wait(1.2f); Shot(n + "c0");
                // The way to it: seen over it, and at the edge of the picture when it is out of sight.
                var me = _gm.ActiveMole; _gm.DebugZoom(260, new Vector3(c.X + (c.X > w.Mask.Width / 2 ? -620 : 620), c.Y + 60)); yield return Wait(.5f); Shot(n + "c1");
                _gm.DebugZoom(150, new Vector3(c.X, c.Y + 60)); yield return Wait(.5f); Shot(n + "c2");
                me.X = c.X - 74; me.Y = c.Y + 60; me.Grounded = false; for (int i = 0; i < 200 && !me.Grounded; i++) yield return null;
                _gm.DebugFollow(230); _gm.DebugWalk(1, 2f); int found = w.Left(me.Team, WeaponType.Cyborg); for (int i = 0; i < 200 && w.Left(me.Team, WeaponType.Cyborg) == found; i++) yield return null;
                _gm.DebugWalk(0, 0);
                yield return Wait(.06f); Shot(n + "d0"); yield return Wait(.3f); Shot(n + "d1"); yield return Wait(1.6f); Shot(n + "d2");
                // Where he is to stand: the best place in front of the finder.
                float bx = 0, by = 0; for (int k = 0; k < 40 && bx == 0; k++) { float x = me.X + (k % 2 == 0 ? 1 : -1) * (90 + k * 9); if (x > 80 && x < w.Mask.Width - 80 && w.IronSpot(x, me.Y + 90, out float fx, out float fy) && Mathf.Abs(fy - me.Y) < 60) { bx = fx; by = fy; } }
                if (bx == 0) { Debug.LogError("no place for him on day " + day.Day); continue; }
                _gm.DebugTryIron(bx, by + 30); yield return Wait(.5f); Shot(n + "e0"); _gm.DebugZoom(130, new Vector3((bx + me.X) / 2, by + 60)); yield return Wait(.3f); Shot(n + "e1");
                _gm.DebugTryIron(bx + 6, by + 40); Mole iron = null;
                for (f = 0; f < 60 * 4; f++) { if (iron == null) iron = w.Moles.Find(m => m.Iron); if (f == 8) _gm.DebugZoom(130, new Vector3((bx + me.X) / 2, by + 60)); if (f % 10 == 9 && f < 125 || f % 20 == 9) Shot($"{n}f{f:000}"); yield return null; }
                if (iron == null) { Debug.LogError("not built on day " + day.Day); continue; }
                if (_gm.PhaseName != "Play" || _gm.ShotFired) Debug.LogError("his mole may not go on");
                _gm.DebugFollow(); yield return Wait(.5f); Shot(n + "f_on"); _gm.DebugFreezeTimer(false); _gm.DebugSkip(); yield return Next(); yield return Wait(.3f); _gm.DebugSkip(); yield return Phase("Curtain"); yield return Wait(.5f); Shot(n + "g0"); yield return Next(); _gm.DebugFreezeTimer(); yield return Wait(1.4f); Shot(n + "g1");
                if (_gm.ActiveMole != iron) Debug.LogError("it is not his turn");
                _gm.DebugWeapon(WeaponType.Rocket, false); _gm.DebugAim(iron.Facing > 0 ? .6f : 2.54f, .8f); yield return Wait(.6f); Shot(n + "g2"); _gm.DebugFire(WeaponType.Rocket, iron.Facing > 0 ? .6f : 2.54f, .8f); yield return Wait(.1f); Shot(n + "g3");
                _gm.DebugFreezeTimer(false); yield return Next(); _gm.DebugFreezeTimer();
                // Acid, and the end of him.
                _gm.DebugZoom(150, new Vector3(iron.X, iron.Y + 60)); for (int i = 0; i < 26; i++) w.Pour(Liquid.Acid, iron.X - 24 + i * 2, iron.Y + 90 + i * 2, 0, 0);
                foreach (float s in new[] { .3f, .4f, .5f, .8f }) { yield return Wait(s); Shot($"{n}h{Mathf.RoundToInt(s * 10)}"); }
                w.Hurt(iron, 900); _gm.DebugSkip();
                for (int i = 0; i < 600 && iron.Alive; i++) yield return null;
                _gm.DebugZoom(150, new Vector3(iron.X, iron.Y + 60)); foreach (int s in new[] { 2, 5, 10, 15, 25, 40, 80 }) { for (int i = 0; i < s; i++) yield return null; Shot($"{n}i{s:00}"); }
                _rt = was; _gm.Cam.targetTexture = _rt;
            }
        }

        /// <summary>What the camera shows with a weapon that strikes where the map is tapped, on every place.</summary>
        IEnumerator Strike()
        {
            foreach (var day in Campaign.Days)
            {
                yield return Fresh(day, true, 4); _gm.DebugFreezeTimer();
                _gm.DebugWeapon(WeaponType.Airstrike, false); yield return Wait(3f); Shot($"strike{day.Day:00}");
            }
        }

        IEnumerator Begin()
        {
            _gm.DebugMatch(null, false, 7);
            yield return Wait(.12f); Shot("start_banner0"); yield return Wait(.5f); Shot("start_banner1");
            _gm.DebugDismissCurtain(); yield return Wait(1f); Shot("start_play");
            _gm.DebugFreezeTimer();
            yield return Wait(4f); _gm.DebugZoom(110, new Vector3(_gm.ActiveMole.X, _gm.ActiveMole.Y + 40)); yield return Wait(.1f); Shot("start_close");
            _gm.DebugZoom(560, new Vector3(_gm.Map.Mask.Width * .2f, 1100)); yield return Wait(.2f); Shot("start_tower");
            _gm.DebugZoom(1280, new Vector3(_gm.Map.Mask.Width * .5f, 1280)); yield return Wait(.2f); Shot("start_map");
            _gm.DebugZoom(300, new Vector3(_gm.Map.Mask.Width * .5f, 300)); yield return Wait(.2f); Shot("start_water");
        }

        IEnumerator Aim()
        {
            yield return Fresh();
            _gm.DebugFreezeTimer();
            foreach (var w in new[] { WeaponType.Rocket, WeaponType.Grenade, WeaponType.Rifle })
            {
                _gm.DebugWeapon(w, false); _gm.DebugAim(.5f, .75f);
                yield return Wait(.8f); Shot("aim_" + w);
            }
            _gm.DebugWalk(1, 2f); _gm.DebugAim(0, 0); yield return null;
        }

        IEnumerator Boom()
        {
            yield return Fresh();
            _gm.DebugFreezeTimer();
            float tx = _gm.Map.Mask.Width - _gm.Map.Side - 330 - 220;
            foreach (var (r, y) in new[] { (30, 900f), (60, 1150f), (95, 900f) })
            {
                _gm.DebugZoom(330, new Vector3(tx - 60, 1000));
                yield return Wait(.3f);
                _gm.SimWorld.Explode(tx - 200, y, r, 40, 1f, 2f);
                int[] at = { 1, 4, 8, 14, 22, 40, 80 }; int f = 0;
                foreach (int a in at) { while (f < a) { f++; yield return null; } Shot($"boom_{r}_{a:00}"); }
                yield return Wait(3f);
            }
        }

        IEnumerator Sky()
        {
            yield return Fresh();
            _gm.DebugFreezeTimer();
            float x = _gm.Map.Mask.Width * .3f;
            _gm.DebugZoom(520, new Vector3(x, 1150));
            void Set(float hour, WeatherKind k) { _gm.DebugDayTime(hour); _gm.DebugWeather(k); }
            Set(.52f, WeatherKind.Clear); yield return Wait(.4f); Shot("sky_dusk");
            Set(.74f, WeatherKind.Clear); yield return Wait(.4f); Shot("sky_night");
            _gm.DebugZoom(230, new Vector3(_gm.ActiveMole.X + 60, _gm.ActiveMole.Y + 60)); yield return Wait(.2f); Shot("sky_night_close");
            _gm.DebugZoom(420, new Vector3(x, 1050));
            Set(.2f, WeatherKind.Rain); yield return Wait(1f); Shot("sky_rain");
            Set(.2f, WeatherKind.Storm); yield return Wait(.6f); _gm.DebugStrike(x - 100); yield return Wait(.05f); Shot("sky_storm"); yield return Wait(1.5f);
            Set(.2f, WeatherKind.Snow); yield return Wait(1f); Shot("sky_snow");
            Set(.2f, WeatherKind.Fog); yield return Wait(1f); Shot("sky_fog");
        }

        /// <summary>Every weapon: held at rest, aimed, just fired, and what it does on the other side.</summary>
        IEnumerator Guns(string only)
        {
            var all = new List<WeaponType>(Weapons.Arsenal) { WeaponType.Dig, WeaponType.Teleport, WeaponType.Soda };
            foreach (var w in all)
            {
                if (only != "" && System.Array.IndexOf(only.Split('+'), w.ToString()) < 0) continue;
                yield return Fresh();
                _gm.DebugFreezeTimer();
                var m = _gm.ActiveMole; float x = _gm.Map.Mask.Width - _gm.Map.Side - 330 - 330, a = w is WeaponType.Dig ? -1.2f : w is WeaponType.Club or WeaponType.Flamethrower or WeaponType.Soda ? .1f : .42f;
                _gm.DebugWeapon(w, false);
                _gm.DebugZoom(125, new Vector3(m.X + 60, m.Y + 55)); yield return Wait(.6f); Shot($"gun_{w}_0");
                if (Weapons.Aimed(w)) _gm.DebugAim(a, .8f);
                yield return Wait(.4f); Shot($"gun_{w}_1");
                if (Weapons.Targeted(w)) { if (w == WeaponType.Teleport) _gm.DebugCall(w, _gm.Map.Side + 1200, 1300); else _gm.DebugCall(w, x, 1200); }
                else _gm.DebugFire(w, a, .92f);
                _gm.DebugZoom(125, new Vector3(m.X + 60, m.Y + 55)); yield return Wait(.07f); Shot($"gun_{w}_2"); yield return Wait(.12f); Shot($"gun_{w}_3"); _gm.DebugFollow();
                yield return Wait(.6f); Shot($"gun_{w}_4"); yield return Wait(.9f); Shot($"gun_{w}_5"); yield return Wait(.6f); Shot($"gun_{w}_6"); yield return Wait(1.4f); Shot($"gun_{w}_7");
            }
        }

        IEnumerator Panels()
        {
            yield return Fresh();
            _gm.DebugWeapon(WeaponType.Tesla, true); yield return Wait(.2f); Shot("ui_arsenal"); _gm.DebugWeapon(WeaponType.Grenade, false); yield return Wait(.2f); Shot("ui_grenade");
            _gm.DebugPause(true); yield return null; yield return null; Shot("ui_pause");
            _gm.DebugSettings(true); yield return null; yield return null; Shot("ui_settings"); _gm.DebugSettings(false); _gm.DebugPause(false);
            var r = new MatchResult { Winner = 0, VsBot = true, Level = Campaign.Days[0], Turns = 5 }; r.Star[0] = r.Star[1] = true;
            _gm.DebugResult(r); yield return Wait(2f); Shot("ui_result");
            _gm.DebugResult(new MatchResult { Winner = 1, VsBot = true, Turns = 5 }); yield return Wait(2f); Shot("ui_lost");
        }

        /// <summary>Milliseconds per frame of every part of the game: idle, at night, and during a collapse.</summary>
        IEnumerator Perf()
        {
            string[] names = { "Kroto.Step", "Kroto.Events", "Kroto.Moles", "Kroto.Blocks", "Kroto.Ground", "Kroto.Shots", "Kroto.Fx", "Kroto.Scenery", "Kroto.Light", "Kroto.Hud", "UGUI.Rendering.UpdateBatches", "GC.Alloc" };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _gm.DebugMatch(null, false, 7);
            Debug.Log($"[perf] new match {sw.ElapsedMilliseconds} ms");
            yield return Wait(.3f); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.2f);
            yield return Wait(1f);
            for (int k = 0; k < 3; k++)
            {
                if (k == 1) _gm.DebugDayTime(.74f);
                if (k == 2) { _gm.DebugDayTime(.2f); float x = _gm.Map.Mask.Width - _gm.Map.Side - 330 - 220; for (int i = -3; i <= 3; i++) _gm.SimWorld.Explode(x + i * 70, _gm.Map.Ground + 40, 75, 50, 1f, 14f); }
                var rec = new Unity.Profiling.ProfilerRecorder[names.Length];
                for (int i = 0; i < names.Length; i++) rec[i] = Unity.Profiling.ProfilerRecorder.StartNew(i == names.Length - 1 ? Unity.Profiling.ProfilerCategory.Memory : Unity.Profiling.ProfilerCategory.Scripts, i == names.Length - 1 ? "GC Allocated In Frame" : names[i], 400);
                sw.Restart(); const int frames = 180; for (int i = 0; i < frames; i++) yield return null;
                string line = $"[perf] {(k == 0 ? "idle" : k == 1 ? "night" : "collapse")}: frame {sw.ElapsedMilliseconds / (float)frames:0.0} ms;";
                for (int i = 0; i < names.Length; i++)
                {
                    long sum = 0, max = 0; for (int j = 0; j < rec[i].Count; j++) { long v = rec[i].GetSample(j).Value; sum += v; max = System.Math.Max(max, v); }
                    line += i == names.Length - 1 ? $" garbage {sum / 1024f / Mathf.Max(1, rec[i].Count):0.0} KB" : $" {names[i].Replace("Kroto.", "")} {sum / 1e6f / Mathf.Max(1, rec[i].Count):0.00} (max {max / 1e6f:0.0});"; rec[i].Dispose();
                }
                Debug.Log(line);
            }
        }

        IEnumerator Days(string only)
        {
            foreach (var l in Campaign.Days)
            {
                if (only != "" && System.Array.IndexOf(only.Split('+'), l.Day.ToString()) < 0) continue;
                string n = $"day{l.Day:00}_";
                _gm.DebugMatch(l, false, 7);
                yield return Wait(.8f); Shot(n + "a");
                _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); yield return Wait(1.6f); Shot(n + "b");
                float W = _gm.Map.Mask.Width, h = Mathf.Min(_gm.Map.Mask.Height * .5f, W * .5f / _gm.Cam.aspect), g = _gm.Map.Ground;
                _gm.DebugZoom(h, new Vector3(W * .5f, g + h * .3f)); yield return Wait(.2f); Shot(n + "c");
                foreach (var (q, x) in new[] { ("d", .22f), ("e", .5f), ("f", .78f) }) { _gm.DebugZoom(300, new Vector3(W * x, g + 190)); yield return Wait(.15f); Shot(n + q); }
                if (l.Event == DayEvent.None) continue;
                _gm.DebugEvent(); _gm.DebugFollow(300); yield return Wait(.7f); Shot(n + "g");
                yield return Wait(1.5f); Shot(n + "h"); yield return Wait(1f); Shot(n + "i"); yield return Wait(1.4f); Shot(n + "j");
            }
        }

        /// <summary>Raw pictures for the page with the days: each place as a whole, then close with something going on. Tools/art/panels.py cuts them.</summary>
        IEnumerator Postcards(string only)
        {
            // Where to look (middle and half the height) and what blows up there.
            var views = new (float x, float y, float h, float bx, float by, int r)[]
            {
                (1100, 560, 270, 1010, 392, 46), (1200, 450, 340, 1160, 575, 50), (830, 505, 250, 0, 0, 0), (1150, 670, 370, 1300, 430, 50), (1020, 430, 280, 0, 0, 0),
                (1200, 640, 380, 1200, 790, 50), (620, 560, 330, 745, 505, 50), (555, 1290, 560, 735, 1450, 85), (520, 440, 240, 670, 420, 46), (930, 500, 290, 718, 560, 60),
                (1300, 610, 330, 0, 0, 0), (1950, 560, 420, 0, 0, 0), (860, 985, 350, 0, 0, 0), (1445, 670, 300, 0, 0, 0), (2050, 640, 390, 1960, 485, 50), (1500, 720, 330, 0, 0, 0),
            };
            foreach (var l in Campaign.Days)
            {
                if (only != "" && System.Array.IndexOf(only.Split('+'), l.Day.ToString()) < 0) continue;
                string n = $"card{l.Day:00}_";
                _gm.DebugMatch(l, false, 7); _gm.DebugEndIntro(); _gm.HudCanvas.enabled = false;
                _gm.DebugWeather(l.Day == 5 ? WeatherKind.Fog : l.Day == 9 ? WeatherKind.Snow : l.Day == 12 ? WeatherKind.Rain : WeatherKind.Clear);
                float W = _gm.Map.Mask.Width, size = (W * .5f - (l.Day == 13 ? 0 : _gm.Map.Side)) / _gm.Cam.aspect, g = _gm.Map.Ground;
                _gm.DebugZoom(size, new Vector3(W * .5f, l.Day == 8 ? 1290 : l.Day == 6 ? 700 : g + size * .38f)); yield return Wait(1.6f); Shot(n + "w");
                var v = views[l.Day - 1]; var w = _gm.SimWorld; int S = _gm.Map.Side;   // (the numbers count from the left end of the place itself)
                _gm.DebugZoom(v.h, new Vector3(S + v.x, v.y)); yield return Wait(.3f); Shot(n + "0");
                if (l.Day == 3) { w.DropKeg(S + 700, 700); w.DropKeg(S + 925, 640); }
                else if (l.Day == 12) { w.Happen(DayEvent.Flood, _gm.Map, 1); yield return Wait(4); w.Happen(DayEvent.Flood, _gm.Map, 1); yield return Wait(4); _gm.DebugStrike(S + 1500); }
                else if (l.Day == 13) { foreach (var b in w.Blocks.FindAll(b => b.Pic == "cable" && b.X > S + 900 && b.X < S + 1070 && b.Y > 1130 && b.Y < 1200)) w.BreakBlock(b); w.Explode(S + 1052, 1125, 50, 0, 1f, .4f); }
                else if (l.Event != DayEvent.None) w.Happen(l.Event, _gm.Map, 4);
                else if (v.r > 0) w.Explode(S + v.bx, v.by, v.r, 50, 1f, 3f);
                if (l.Day == 5) { yield return Wait(2.6f); w.Explode(S + 1075, 330, 40, 20, 1f, 2f); }
                int first = l.Day switch { 3 => 60, 10 => 40, 11 => 30, 13 => 10, 14 => 90, 16 => 60, _ => 4 }, step = l.Day switch { 3 => 12, 10 => 14, 11 => 30, 13 => 8, 14 => 14, 16 => 14, _ => 5 };
                for (int f = 0, i = 1; i <= 15; f++) { if (f == first + step * (i - 1)) Shot(n + i++); yield return null; }
                _gm.HudCanvas.enabled = true;
            }
        }

        /// <summary>Raw pictures for the page in a store: the wide title and 1920 x 1080 scenes with a lot going on. Tools/art/store.py finishes them.</summary>
        IEnumerator Store(string only)
        {
            bool Want(string n) => only == "" || System.Array.IndexOf(only.Split('+'), n) >= 0;
            var was = _rt; const int S = GameMap.Margin;   // the numbers of the scenes count from the left end of the place itself
            void Size(int w, int h) { _rt = new RenderTexture(w, h, 24); _gm.Cam.targetTexture = _rt; }
            if (Want("title"))
            {
                Size(2048, 1000); _gm.DebugMenu(); yield return Real(.4f);
                var main = _gm.HudCanvas.transform.Find("Menus/Main"); var off = new List<GameObject>();
                for (int i = 1; i < main.childCount; i++) if (main.GetChild(i).gameObject.activeSelf) { off.Add(main.GetChild(i).gameObject); main.GetChild(i).gameObject.SetActive(false); }
                main.GetChild(0).localScale = Vector3.one * 1.22f; var logo = (RectTransform)main.GetChild(0); var at = logo.anchoredPosition; logo.anchoredPosition = new Vector2(0, -290);
                var st = _gm.MenuView.Stage; st.Clear(); st.Strip = 46;
                st.Add("bur", -742, 34, 1); st.Add("kopusha", -955, 28, 1); st.Add("nyuh", -520, 24, 1); st.Add("hvost", 742, 34, -1); st.Add("yamka", 955, 28, -1); st.Add("lopuh", 520, 24, -1);
                for (int i = 0; i < 8; i++) { yield return Real(.5f); Shot("store_title" + i); }
                foreach (var g in off) g.SetActive(true);
                logo.localScale = Vector3.one; logo.anchoredPosition = at;
            }
            string size = System.Environment.GetEnvironmentVariable("KROTO_SIZE"); var wh = (string.IsNullOrEmpty(size) ? "1920x1080" : size).Split('x'); // (other shapes for foldable phones)
            Size(int.Parse(wh[0]), int.Parse(wh[1]));
            // Day and hour; where to look; who stands where before it starts; what happens; which frames to keep.
            IEnumerator Scene(string name, int day, float hour, Vector3 look, System.Action<World> before, System.Action<World> act, int first, int step, int shots)
            {
                if (!Want(name)) yield break;
                _gm.DebugMatch(Campaign.Days[day - 1], false, 7); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.HudCanvas.enabled = false;
                _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(hour); yield return Wait(1f);
                before?.Invoke(_gm.SimWorld); _gm.DebugZoom(look.z, new Vector3(look.x, look.y)); yield return Wait(1f);
                _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(hour); _gm.DebugZoom(look.z, new Vector3(look.x, look.y)); yield return null;
                act?.Invoke(_gm.SimWorld);
                for (int f = 0, i = 0; i < shots; f++) { _gm.DebugZoom(look.z, new Vector3(look.x, look.y)); if (f == first + step * i) Shot($"store_{name}{i++}"); yield return null; }
                _gm.HudCanvas.enabled = true;
            }
            void Put(World w, int team, int n, float x, float y) { foreach (var m in w.Moles) if (m.Team == team && n-- == 0) { m.X = x; m.Y = y; m.VX = m.VY = 0; return; } }
            yield return Scene("towers", 8, .2f, new Vector3(S + 690, 1470, 300), w => { Put(w, 0, 0, S + 690, 1420); Put(w, 0, 1, S + 560, 1600); }, w => { w.Explode(S + 745, 1400, 85, 40, 1f, 6f); w.Explode(S + 700, 1290, 60, 40, 1f, 6f); }, 5, 5, 14);
            yield return Scene("volcano", 16, .52f, new Vector3(S + 1500, 860, 330), w => { Put(w, 0, 0, S + 1300, 900); Put(w, 1, 0, S + 1700, 900); }, w => w.Happen(DayEvent.Eruption, _gm.Map, 6), 60, 14, 14);
            yield return Scene("fair", 11, .74f, new Vector3(S + 1330, 620, 300), w => { Put(w, 0, 0, S + 1240, 380); Put(w, 1, 0, S + 1440, 380); }, w => w.Explode(S + 1500, 420, 60, 40, 1f, 5f), 4, 8, 20);
            yield return Scene("moon", 14, .25f, new Vector3(S + 1445, 660, 320), w => { Put(w, 0, 0, S + 1200, 640); Put(w, 1, 0, S + 1690, 640); }, w => { w.Happen(DayEvent.Meteors, _gm.Map, 4); w.Lob(WeaponType.Meteor, S + 1000, 1500, S + 1445, 760, 1.7f, .6f); }, 50, 8, 20);
            yield return Scene("frigate", 15, .3f, new Vector3(S + 2010, 665, 330), null, w => { w.Explode(S + 1960, 485, 60, 40, 1f, 4f); w.Explode(S + 2160, 520, 50, 40, 1f, 4f); }, 4, 6, 12);
            yield return Scene("powder", 4, .45f, new Vector3(S + 1430, 620, 320), w => { Put(w, 0, 0, S + 1290, 700); Put(w, 1, 0, S + 1590, 400); }, w => w.Explode(S + 1300, 430, 50, 40, 1f, 3f), 4, 6, 14);
            yield return Scene("high", 13, .3f, new Vector3(S + 860, 985, 350), null, w =>
            {
                foreach (var b in w.Blocks.FindAll(b => b.Pic == "cable" && b.X > S + 900 && b.X < S + 1070 && b.Y > 1130 && b.Y < 1200)) w.BreakBlock(b);
                w.Explode(S + 1052, 1125, 50, 0, 1f, .4f);
            }, 10, 8, 8);
            yield return Scene("oil", 5, .3f, new Vector3(S + 1300, 430, 270), null, w => { var o = _gm.Map.Oil[0]; float up = o.Y; while (w.SolidAt(o.X, up) || up < o.Y + 40) up++; w.Explode(o.X + 14, up, 50, 45, 1f, 2f); }, 10, 12, 12);
            if (Want("nuke"))
            {
                _gm.DebugMatch(Campaign.Days[1], false, 7); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.HudCanvas.enabled = false; _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f);
                var w = _gm.SimWorld; w.Supply(WeaponType.Nuke, 1); _gm.DebugWeapon(WeaponType.Nuke, false); yield return Wait(1.6f);
                _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f); _gm.DebugAim(1.3f, .8f); yield return Wait(.6f); _gm.DebugFire(WeaponType.Nuke, 1.3f, .8f);
                var v = _gm.GreatBomb; int n = 0;
                foreach (float t in new[] { 1.3f, 1.6f, 1.9f, 2.13f, 2.6f, 3.2f, 4f, 5f, 6f, 7f }) { for (int i = 0; i < 900 && v.T < t; i++) yield return null; Shot($"store_nuke{n++}"); }
                _gm.HudCanvas.enabled = true;
            }
            if (Want("iron"))
            {   // set down on the bridge, and his first burst
                _gm.DebugMatch(Campaign.Days[1], false, 7); _gm.DebugDismissCurtain(); _gm.HudCanvas.enabled = false; _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f);
                var w = _gm.SimWorld; w.Supply(WeaponType.Cyborg, 1); yield return Wait(1f); var me = _gm.ActiveMole; float bx = 0, by = 0;
                for (int k = 0; k < 40 && bx == 0; k++) if (w.IronSpot(me.X + 70 + k * 9, me.Y + 90, out float fx, out float fy) && Mathf.Abs(fy - me.Y) < 60) { bx = fx; by = fy; }
                var look = new Vector3((bx + me.X) / 2 + 60, by + 70); _gm.DebugTryIron(bx, by + 30); yield return Wait(.3f); _gm.DebugTryIron(bx, by + 30);
                for (int f = 0; f < 200; f++) { _gm.DebugZoom(150, look); if (f % 40 == 39) Shot($"store_iron{f / 40}"); yield return null; }
                Mole iron = w.Moles.Find(m => m.Iron);
                for (int i = 0; i < 6000 && _gm.ActiveMole != iron; i++) { if (_gm.PhaseName == "Curtain") { _gm.DebugDismissCurtain(); yield return Wait(.2f); } if (_gm.PhaseName == "Play" && _gm.ActiveMole != iron) _gm.DebugSkip(); yield return null; }
                for (int i = 0; i < 600 && _gm.PhaseName != "Play"; i++) { if (_gm.PhaseName == "Curtain") _gm.DebugDismissCurtain(); yield return null; }
                _gm.DebugFreezeTimer(); _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f); _gm.DebugWeapon(WeaponType.MachineGun, false); _gm.DebugAim(.3f, .8f); yield return Wait(1f);
                _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f); look = new Vector3(iron.X + 90, iron.Y + 60); _gm.DebugFire(WeaponType.MachineGun, .3f, .8f);
                for (int f = 0; f < 60; f++) { _gm.DebugZoom(150, look); if (f % 6 == 3) Shot($"store_iron{5 + f / 6}"); yield return null; }
                _gm.HudCanvas.enabled = true;
            }
            if (Want("wire"))
            {   // a hook in the neighbour's mill, and over the cable to him
                _gm.DebugMatch(Campaign.Days[0], false, 7); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.HudCanvas.enabled = false; _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f); yield return Wait(1f);
                var w = _gm.SimWorld; w.Wind = 0; var m = _gm.ActiveMole; int n = 0;
                if (GoodHook(w, m, false, out float a))
                {
                    _gm.DebugWeapon(WeaponType.Grapnel, false); yield return Wait(.6f); w.HookPath(m, a, null, out float hx, out float hy); _gm.DebugFire(WeaponType.Grapnel, a, 1);
                    for (int f = 0; f < 240 && w.Lines.Count == 0; f++) { _gm.DebugZoom(210, new Vector3((m.X + hx) / 2, (m.Y + hy) / 2 + 20)); if (f % 5 == 4 && n < 8) Shot($"store_wire{n++}"); yield return null; }
                    n = 8; yield return Wait(.8f); _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f);
                    for (int f = 0; f < 900 && n < 24 && w.Lines.Count > 0; f++) { _gm.DebugWalk(w.Lines[0].Dir, .1f); _gm.DebugZoom(165, new Vector3(m.X + 50, m.Y + 45)); if (f % 26 == 25) Shot($"store_wire{n++}"); yield return null; }
                }
                _gm.HudCanvas.enabled = true;
            }
            if (Want("salvo"))
                foreach (var (day, hour, gun, n) in new[] { (3, .3f, WeaponType.Salvo, 0), (1, .3f, WeaponType.Flamethrower, 1), (7, .5f, WeaponType.MachineGun, 2), (10, .4f, WeaponType.Rocket, 3) })
                {
                    _gm.DebugMatch(Campaign.Days[day - 1], false, 7); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.HudCanvas.enabled = false; _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(hour);
                    _gm.DebugWeapon(gun, false); yield return Wait(1.6f);
                    var m = _gm.ActiveMole; var look = new Vector3(m.X + 130, m.Y + 60); _gm.DebugZoom(150, look); _gm.DebugAim(.5f, .8f); yield return Wait(.6f);
                    _gm.DebugFire(gun, .5f, .8f);
                    for (int f = 0; f < 60; f++) { _gm.DebugZoom(150, look); if (f % 6 == 3) Shot($"store_salvo{n}_{f / 6}"); yield return null; }
                    _gm.HudCanvas.enabled = true;
                }
            if (Want("aim"))
            {
                _gm.DebugMatch(Campaign.Days[1], true, 7); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f); yield return Wait(1.4f);
                _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f); _gm.DebugWeapon(WeaponType.Rocket, false); _gm.DebugZoom(250, new Vector3(_gm.ActiveMole.X + 230, _gm.ActiveMole.Y + 90)); _gm.DebugAim(.62f, .78f); yield return Wait(.9f); Shot("store_aim0");
                _gm.DebugFree(Campaign.Days[1], false, 7); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f); yield return Wait(1.4f); // (everything is there from the start)
                _gm.DebugWeather(WeatherKind.Clear); _gm.DebugDayTime(.3f); _gm.DebugWeapon(WeaponType.Rocket, true); yield return Real(.4f); Shot("store_arsenal0"); _gm.DebugWeapon(WeaponType.Rocket, false);
            }
            if (Want("page"))
            {
                var kept = new Dictionary<int, int>();
                foreach (var l in Campaign.Days) kept[l.Day] = Progress.Mask(l.Day);
                int[] mask = { 7, 7, 7, 3, 7, 5, 7, 7, 3 };
                for (int i = 0; i < Campaign.Days.Length; i++) Progress.Set(i + 1, i < mask.Length ? mask[i] : 0);
                _gm.DebugMenu(); yield return Real(.3f); _gm.MenuView.ShowDays(); yield return Real(2f); Shot("store_page0");
                var r = new MatchResult { Winner = 0, VsBot = true, Level = Campaign.Days[8], Turns = 5, First = true }; r.Star[0] = r.Star[1] = r.Star[2] = true;
                _gm.DebugResult(r); yield return Real(2.6f); Shot("store_result0");
                foreach (var k in kept) Progress.Set(k.Key, k.Value);
            }
            _rt = was; _gm.Cam.targetTexture = _rt; _gm.DebugMenu(); yield return null;
        }

        /// <summary>Every frame as 200 x 90 pixels, three bytes each, one after the other in one file.</summary>
        IEnumerator Film(string name, float seconds, System.Func<bool> until, System.Action each = null)
        {
            var was = _rt; var big = new RenderTexture(800, 360, 24); var half = new RenderTexture(400, 180, 0); var small = new RenderTexture(200, 90, 0); var tex = new Texture2D(200, 90, TextureFormat.RGB24, false);
            _gm.Cam.targetTexture = big; yield return null;
            using (var f = File.Create(Path.Combine(_dir, name + ".rgb")))
                for (int i = 0; i < seconds * 60 && !until(); i++)
                {
                    each?.Invoke(); Canvas.ForceUpdateCanvases(); _gm.Cam.Render(); Graphics.Blit(big, half); Graphics.Blit(half, small);
                    RenderTexture.active = small; tex.ReadPixels(new Rect(0, 0, 200, 90), 0, 0); tex.Apply(); RenderTexture.active = null;
                    var b = tex.GetRawTextureData(); f.Write(b, 0, b.Length); yield return null;
                }
            _gm.Cam.targetTexture = _rt = was;
        }

        void Shot(string name)
        {
            Canvas.ForceUpdateCanvases();
            _gm.Cam.Render();
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            Object.Destroy(tex);
        }
    }
}
