using System.Collections;
using Krotoboom.Core;
using Krotoboom.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Krotoboom.Tests
{
    /// <summary>Starts the real game and plays: a shot, a collapsing tower, a turn of the bot, pause and menus.</summary>
    public class MatchSmokeTest
    {
        [UnityTest, Timeout(1200000)]
        public IEnumerator PlayAFewTurns()
        {
            Time.captureFramerate = 60;
            GameManager gm = null;
            for (int i = 0; i < 600 && (gm == null || !gm.IsReady); i++) { gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            Assert.That(gm != null && gm.IsReady, "the game has started");
            gm.Cam.enabled = false;
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; // as fast as it goes

            gm.DebugMatch(null, false, 3);
            yield return Wait(.3f);
            gm.DebugDismissCurtain();
            yield return Wait(.5f);
            var me = gm.ActiveMole;
            gm.DebugAim(me.Team == 0 ? .35f : Mathf.PI - .35f, .75f);
            yield return Wait(.3f);
            Assert.That(gm.IsAiming);
            gm.DebugFire(WeaponType.Rocket, me.Team == 0 ? .2f : Mathf.PI - .2f, .95f);
            Assert.That(gm.ShotFired);
            yield return Wait(4f);

            // Blow up the base of the enemy tower.
            var w = gm.SimWorld;
            float x = me.Team == 0 ? TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f : 330 + TwoTowersMap.TowerWidth / 2f, y = float.MaxValue;
            foreach (var m in w.Moles) if (m.Team != me.Team) y = Mathf.Min(y, m.Y);
            for (int i = -3; i <= 3; i++) w.Explode(x + i * 70, y + 40, 75, 50, 1f, 14f);
            yield return Wait(3f);
            Assert.That(w.Moles.Count, Is.EqualTo(6));

            // Versus the bot: it has to take its turn on its own.
            gm.DebugNewMatch(vsBot: true);
            yield return Wait(.3f);
            if (!gm.IsBotTurn) { gm.DebugDismissCurtain(); yield return Wait(.2f); gm.DebugSkip(); }
            bool fired = false;
            for (int i = 0; i < 60 * 60 && !fired; i++) { fired = gm.IsBotTurn && gm.ShotFired; yield return null; }
            Assert.That(fired, "the bot took its shot");
            yield return Wait(3f);

            gm.DebugPause(true); yield return null; Assert.That(Time.timeScale, Is.EqualTo(0));
            gm.DebugSettings(true); yield return null; gm.DebugSettings(false); gm.DebugPause(false); yield return null;
            Assert.That(Time.timeScale, Is.GreaterThan(0));
            gm.DebugMenu(); yield return Wait(.5f);
            Assert.That(gm.MenuView.Open);
            gm.MenuView.ShowDays(); yield return Wait(.2f); gm.MenuView.ShowCard(Campaign.Days[0]); yield return Wait(.2f);
            Time.captureFramerate = 0; gm.Cam.enabled = true;
        }

        static IEnumerator Wait(float s) { int n = Mathf.RoundToInt(s * 60); for (int i = 0; i < n; i++) yield return null; }
    }
}
