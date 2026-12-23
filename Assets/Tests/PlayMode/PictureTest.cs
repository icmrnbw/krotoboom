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
            var canvas = _gm.HudCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _gm.Cam; canvas.planeDistance = 5; canvas.sortingOrder = 1000;
            yield return null;
            foreach (var s in list.Split(','))
            {
                var parts = s.Trim().Split(':');
                Debug.Log("[pictures] " + s);
                switch (parts[0])
                {
                    case "menu": yield return Menu(); break;
                    case "start": yield return Begin(); break;
                    case "aim": yield return Aim(); break;
                    case "boom": yield return Boom(); break;
                    case "sky": yield return Sky(); break;
                    case "weapons": yield return Guns(parts.Length > 1 ? parts[1] : ""); break;
                    case "ui": yield return Panels(); break;
                    case "days": yield return Days(parts.Length > 1 ? parts[1] : ""); break;
                }
            }
            Time.captureFramerate = 0; _gm.Cam.targetTexture = null; _gm.Cam.enabled = true;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }
        RenderTexture _rt;

        IEnumerator Wait(float s) { int n = Mathf.Max(1, Mathf.RoundToInt(s * 60)); for (int i = 0; i < n; i++) yield return null; }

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

        IEnumerator Menu()
        {
            _gm.DebugMenu();
            yield return Wait(.1f); Shot("menu_0"); yield return Wait(2.6f); Shot("menu_1");
            yield return Wait(2.2f); Shot("menu_2");
            _gm.MenuView.ShowDays(); yield return Wait(1.3f); Shot("menu_days");
            _gm.MenuView.ShowCard(Campaign.Days[0]); yield return Wait(.2f); Shot("menu_card");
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
            float tx = _gm.Map.Mask.Width - 330 - 220;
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

        IEnumerator Guns(string only)
        {
            var all = new List<WeaponType>(Weapons.Arsenal) { WeaponType.Dig, WeaponType.Teleport, WeaponType.Soda };
            foreach (var w in all)
            {
                if (only != "" && System.Array.IndexOf(only.Split('+'), w.ToString()) < 0) continue;
                yield return Fresh();
                var m = _gm.ActiveMole; float x = _gm.Map.Mask.Width - 330 - 330;
                _gm.DebugWeapon(w, false);
                if (Weapons.Aimed(w)) { _gm.DebugAim(w is WeaponType.Dig ? -1.2f : .42f, .8f); }
                yield return Wait(.7f); Shot($"gun_{w}_a");
                if (Weapons.Targeted(w)) { if (w == WeaponType.Teleport) _gm.DebugCall(w, 1200, 1300); else _gm.DebugCall(w, x, 1200); }
                else _gm.DebugFire(w, w is WeaponType.Dig ? -1.2f : w is WeaponType.Club or WeaponType.Flamethrower or WeaponType.Soda ? .1f : .42f, .92f);
                yield return Wait(.1f); Shot($"gun_{w}_b"); yield return Wait(.35f); Shot($"gun_{w}_c"); yield return Wait(.8f); Shot($"gun_{w}_d"); yield return Wait(1.2f); Shot($"gun_{w}_e");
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

        IEnumerator Days(string only)
        {
            foreach (var l in Campaign.Days)
            {
                if (only != "" && System.Array.IndexOf(only.Split('+'), l.Day.ToString()) < 0) continue;
                _gm.DebugMatch(l, true, 7);
                yield return Wait(.8f); Shot($"day{l.Day:00}_a");
                _gm.DebugDismissCurtain(); yield return Wait(1.2f); Shot($"day{l.Day:00}_b");
                float h = Mathf.Min(_gm.Map.Mask.Height * .5f, _gm.Map.Mask.Width * .5f / _gm.Cam.aspect);
                _gm.DebugZoom(h, new Vector3(_gm.Map.Mask.Width * .5f, _gm.Map.Ground + h * .3f)); yield return Wait(.2f); Shot($"day{l.Day:00}_c");
            }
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
