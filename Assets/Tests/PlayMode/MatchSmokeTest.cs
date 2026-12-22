using System.Collections;
using System.IO;
using Krotoboom.Core;
using Krotoboom.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Krotoboom.Tests
{
    /// <summary>
    /// Starts a match, fires, knocks down the enemy tower base and saves screenshots
    /// (when a GPU/virtual display is available) to KROTO_SHOTS.
    /// </summary>
    public class MatchSmokeTest
    {
        string _dir;

        [UnityTest]
        public IEnumerator PlayAFewTurns()
        {
            _dir = System.Environment.GetEnvironmentVariable("KROTO_SHOTS");
            GameManager gm = null;
            for (int i = 0; i < 600 && (gm == null || !gm.IsReady); i++)
            {
                gm = Object.FindAnyObjectByType<GameManager>();
                yield return null;
            }
            Assert.That(gm != null && gm.IsReady, "match started");
            Shot(gm, "01_curtain");
            gm.DebugDismissCurtain();
            yield return Wait(1f);
            Shot(gm, "02_turn_start");

            var me = gm.ActiveMole;
            float dir = me.Team == 0 ? 0f : Mathf.PI;
            gm.DebugAim(dir + (me.Team == 0 ? 0.35f : -0.35f), 0.75f);
            yield return Wait(0.3f);
            Shot(gm, "03_aiming");

            gm.DebugFire(WeaponType.Rocket, dir + (me.Team == 0 ? 0.2f : -0.2f), 0.95f);
            yield return Wait(0.25f);
            Shot(gm, "04_rocket_flight");
            yield return Wait(4f);
            Shot(gm, "05_after_shot");

            // Blow up the base of the enemy tower to test collapse.
            var w = gm.SimWorld;
            int enemy = 1 - me.Team;
            float towerX = enemy == 1 ? TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f : 330 + TwoTowersMap.TowerWidth / 2f;
            float baseY = 0;
            foreach (var m in w.Moles) if (m.Team == enemy) baseY = baseY == 0 ? m.Y : Mathf.Min(baseY, m.Y);
            gm.DebugZoom(900, new Vector3(towerX, 1300, 0));
            for (int i = -3; i <= 3; i++) w.Explode(towerX + i * 70, baseY + 40, 75, 50, 1f, 14f);
            yield return Wait(0.6f);
            Shot(gm, "06_collapse_start");
            yield return Wait(2.5f);
            Shot(gm, "07_collapse_end");

            gm.DebugZoom(1280, new Vector3(TwoTowersMap.Width / 2f, 1280, 0));
            yield return Wait(0.5f);
            Shot(gm, "08_whole_map");

            gm.DebugFollow();
            yield return Wait(8f);
            Shot(gm, "09_next_turn");
            Assert.That(w.Moles.Count, Is.EqualTo(6));

            // Versus the bot: it has to take its turn on its own.
            gm.DebugNewMatch(vsBot: true);
            yield return Wait(0.5f);
            if (!gm.IsBotTurn) { gm.DebugDismissCurtain(); yield return Wait(0.3f); gm.DebugSkip(); }
            float until = Time.time + 30f;
            bool fired = false, aimShot = false;
            while (Time.time < until && !fired)
            {
                if (gm.IsBotTurn && gm.IsAiming && !aimShot) { yield return Wait(0.6f); Shot(gm, "10_bot_aiming"); aimShot = true; }
                fired = gm.IsBotTurn && gm.ShotFired;
                yield return null;
            }
            Assert.That(fired, "the bot took its shot");
            yield return Wait(3f);
            Shot(gm, "11_after_bot_shot");

            // New weapons: megabomb on the enemy tower, then an airstrike.
            gm.DebugNewMatch(vsBot: false);
            yield return Wait(0.3f);
            gm.DebugDismissCurtain();
            yield return Wait(0.5f);
            var a = gm.ActiveMole;
            float fdir = a.Team == 0 ? 0f : Mathf.PI;
            gm.DebugZoom(700, new Vector3(TwoTowersMap.Width / 2f, 1200, 0));
            gm.DebugFollow();
            gm.DebugFire(WeaponType.MegaBomb, fdir + (a.Team == 0 ? 0.7f : -0.7f), 1f);
            yield return Wait(2.2f);
            Shot(gm, "12_megabomb");
            yield return Wait(2.5f);
            Shot(gm, "13_megabomb_after");

            // Weather: rain, storm with a lightning strike on a tower, snow, fog.
            gm.DebugNewMatch(vsBot: false);
            yield return Wait(0.3f);
            gm.DebugDismissCurtain();
            yield return Wait(0.3f);
            float lx = 330 + TwoTowersMap.TowerWidth / 2f;
            gm.DebugZoom(520, new Vector3(lx + 300, 1400, 0));
            gm.DebugWeather(WeatherKind.Rain);
            yield return Wait(0.6f);
            Shot(gm, "14_rain");
            gm.DebugWeather(WeatherKind.Storm);
            yield return Wait(0.3f);
            gm.DebugStrike(lx + 60);
            yield return Wait(0.06f);
            Shot(gm, "15_storm_lightning");
            yield return Wait(1.5f);
            Shot(gm, "16_storm_after");
            gm.DebugWeather(WeatherKind.Snow);
            yield return Wait(1.0f);
            Shot(gm, "17_snow");
            gm.DebugWeather(WeatherKind.Fog);
            yield return Wait(0.6f);
            Shot(gm, "18_fog");

            // New arsenal: weapon menu, blaster in the paws, its beam, orbital laser, Molotov.
            gm.DebugNewMatch(vsBot: false);
            yield return Wait(0.3f);
            gm.DebugDismissCurtain();
            yield return Wait(0.5f);
            gm.DebugWeather(WeatherKind.Clear);
            var b = gm.ActiveMole;
            float bdir = b.Team == 0 ? 0.25f : Mathf.PI - 0.25f;
            gm.DebugWeapon(WeaponType.Blaster, menu: true);
            gm.DebugZoom(420, new Vector3(b.X + (b.Team == 0 ? 200 : -200), b.Y + 80, 0));
            yield return Wait(0.4f);
            Shot(gm, "19_weapon_menu");
            gm.DebugWeapon(WeaponType.Blaster, menu: false);
            gm.DebugAim(bdir, 0.5f);
            yield return Wait(0.3f);
            Shot(gm, "20_blaster_aim");
            gm.DebugFire(WeaponType.Blaster, bdir, 1f);
            yield return Wait(0.12f);
            Shot(gm, "21_blaster_beam");
            yield return Wait(4f);

            gm.DebugNewMatch(vsBot: false);
            yield return Wait(0.3f);
            gm.DebugDismissCurtain();
            yield return Wait(0.5f);
            gm.DebugWeather(WeatherKind.Clear);
            float ex = TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f;
            gm.DebugZoom(700, new Vector3(ex, 1300, 0));
            gm.DebugOrbital(ex);
            yield return Wait(0.15f);
            Shot(gm, "22_orbital");
            yield return Wait(3f);
            Shot(gm, "23_orbital_after");

            // Time of day: night with lamps and helmet lights, then sunset.
            gm.DebugNewMatch(vsBot: false);
            yield return Wait(0.3f);
            gm.DebugDismissCurtain();
            yield return Wait(0.3f);
            gm.DebugWeather(WeatherKind.Clear);
            gm.DebugDayTime(0.74f);
            var n = gm.ActiveMole;
            gm.DebugFire(WeaponType.Molotov, n.Team == 0 ? 0.3f : Mathf.PI - 0.3f, 0.3f);
            yield return Wait(2.0f);
            gm.DebugZoom(260, new Vector3(n.X, n.Y + 40, 0));
            yield return Wait(0.3f);
            Shot(gm, "26_night");
            gm.DebugDayTime(0.52f);
            yield return Wait(0.5f);
            Shot(gm, "27_sunset");

            gm.DebugPause(true);
            yield return null; yield return null;
            Shot(gm, "24_pause");
            gm.DebugSettings(true);
            yield return null; yield return null;
            Shot(gm, "25_settings");
            gm.DebugSettings(false);
            gm.DebugPause(false);
            yield return Wait(0.2f);
        }

        static IEnumerator Wait(float s)
        {
            float end = Time.time + s;
            while (Time.time < end) yield return null;
        }

        void Shot(GameManager gm, string name)
        {
            if (string.IsNullOrEmpty(_dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            Directory.CreateDirectory(_dir);
            int w = Screen.width, h = Screen.height; // same size as the screen, or post-processing buffers misalign
            var rt = new RenderTexture(w, h, 24);
            var cam = gm.Cam;
            var canvas = gm.HudCanvas;
            var prevMode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam; canvas.planeDistance = 5;
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            canvas.renderMode = prevMode;
            Object.Destroy(tex); rt.Release();
        }
    }
}
