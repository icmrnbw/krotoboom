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
            float x = gm.Map.Side + (me.Team == 0 ? TwoTowersMap.Width - 330 - TwoTowersMap.TowerWidth / 2f : 330 + TwoTowersMap.TowerWidth / 2f), y = float.MaxValue;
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

        /// <summary>Whoever has nothing left takes leave before the next turn, neighbours together; the last one of a team ends the match.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheFallenTakeLeave()
        {
            Time.captureFramerate = 60;
            GameManager gm = null;
            for (int i = 0; i < 600 && (gm == null || !gm.IsReady); i++) { gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            gm.Cam.enabled = false; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            gm.DebugMatch(null, false, 5); yield return Wait(.3f); gm.DebugDismissCurtain(); yield return Wait(.3f);
            var w = gm.SimWorld; int team = gm.Team;
            var foes = w.Moles.FindAll(m => m.Team != team);
            foes[1].X = foes[0].X + 40; foes[1].Y = foes[0].Y;
            w.Hurt(foes[0], 999); w.Hurt(foes[1], 999); gm.DebugSkip();
            for (int i = 0; i < 400 && !gm.Leaving; i++) yield return null;
            Assert.That(gm.Leaving && foes[0].Alive && foes[1].Alive, "both are still there to say goodbye");
            for (int i = 0; i < 600 && gm.Leaving; i++) yield return null;
            Assert.That(!foes[0].Alive && !foes[1].Alive && foes[2].Alive, "both went together");
            for (int i = 0; i < 180 && gm.PhaseName != "Curtain"; i++) yield return null;
            Assert.That(gm.PhaseName, Is.EqualTo("Curtain")); Assert.That(gm.ActiveMole, Is.EqualTo(foes[2]));

            // The active mole drops: its turn is over at once, and so is the match.
            gm.DebugDismissCurtain(); yield return Wait(.3f);
            w.Hurt(foes[2], 999); yield return Wait(.1f);
            Assert.That(gm.PhaseName, Is.EqualTo("Settle"));
            for (int i = 0; i < 900 && !gm.IsOver; i++) yield return null;
            Assert.That(gm.IsOver && !foes[2].Alive, "the match is over");
            for (float until = Time.realtimeSinceStartup + 8; Time.realtimeSinceStartup < until && !gm.ResultShown;) yield return null; // the winners dance by the real clock
            Assert.That(gm.ResultShown, "the results are on the screen");
            gm.DebugMenu(); yield return Wait(.2f);
            Time.captureFramerate = 0; gm.Cam.enabled = true;
        }

        /// <summary>A house on fire does not burn down while the player thinks about the turn, only between the turns.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheFireWaitsForThePlayer()
        {
            Time.captureFramerate = 60;
            GameManager gm = null;
            for (int i = 0; i < 600 && (gm == null || !gm.IsReady); i++) { gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            gm.Cam.enabled = false; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            gm.DebugMatch(Campaign.Days[4], true, 4); yield return Wait(.3f); gm.DebugEndIntro(); yield return Wait(.1f);
            var w = gm.SimWorld; var mine = w.Moles.FindAll(m => m.Team == 0); w.Weather = WeatherKind.Clear;
            var lit = w.Blocks.FindAll(b => b.Mat == Mat.Wood && mine.Exists(m => Mathf.Abs(b.X - m.X) < 150 && Mathf.Abs(b.Y - m.Y) < 90));
            Assert.That(lit.Count, Is.GreaterThan(5)); foreach (var b in lit) b.Burning = true;
            float Wood() { float s = 0; foreach (var b in lit) s += b.Broken ? 0 : b.Hp; return s; }
            int Health() { int s = 0; foreach (var m in mine) s += m.Hp; return s; }
            float wood = Wood(); int health = Health();
            yield return Wait(1f); gm.DebugDismissCurtain(); Assert.That(gm.PhaseName, Is.EqualTo("Play")); yield return Wait(10f);
            Assert.That(gm.PhaseName, Is.EqualTo("Play")); Assert.That(Health(), Is.EqualTo(health), "nobody is hurt while the player thinks"); Assert.That(Wood(), Is.EqualTo(wood).Within(1f));
            gm.DebugSkip(); yield return Wait(3f);
            Assert.That(Health(), Is.LessThan(health), "after the turn the fire goes on"); Assert.That(Wood(), Is.LessThan(wood - 30));
            gm.DebugMenu(); yield return Wait(.2f);
            Time.captureFramerate = 0; gm.Cam.enabled = true;
        }

        /// <summary>Posters do not hang in the air once their walls have fallen: they sway down and lie on something.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PostersComeDownWithTheirWalls()
        {
            Time.captureFramerate = 60;
            GameManager gm = null;
            for (int i = 0; i < 600 && (gm == null || !gm.IsReady); i++) { gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            gm.Cam.enabled = false; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            gm.DebugMatch(Campaign.Days[3], false, 4); yield return Wait(.3f); gm.DebugDismissCurtain(); yield return Wait(2f);
            var w = gm.SimWorld; gm.DebugFreezeTimer();
            Assert.That(gm.Things.Torn, Is.Empty, "they hang on their walls");
            foreach (var b in w.Blocks.FindAll(b => b.Mat == Mat.Brick)) w.DamageBlock(b, 99999);
            yield return Wait(.2f); var flying = new System.Collections.Generic.List<Vector2>(gm.Things.Torn);
            Assert.That(flying, Is.Not.Empty, "torn off");
            yield return Wait(14f); int n = 0;
            foreach (var p in gm.Things.Torn) { Assert.That(w.SolidAt(p.x, p.y - 6), $"a poster hangs in the air at {p}"); n++; }
            Assert.That(n, Is.LessThanOrEqualTo(flying.Count));
            gm.DebugMenu(); yield return Wait(.2f);
            Time.captureFramerate = 0; gm.Cam.enabled = true;
        }

        /// <summary>Hits one after another, or neighbours hit together: every number can be read.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator NumbersDoNotCoverEachOther()
        {
            Time.captureFramerate = 60;
            GameManager gm = null;
            for (int i = 0; i < 600 && (gm == null || !gm.IsReady); i++) { gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            gm.Cam.enabled = false; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            gm.DebugMatch(null, false, 5); yield return Wait(.3f); gm.DebugDismissCurtain(); yield return Wait(.3f);
            var w = gm.SimWorld; var foes = w.Moles.FindAll(m => m.Team != gm.Team); gm.DebugFreezeTimer();
            foes[1].X = foes[0].X + 40; foes[1].Y = foes[0].Y;
            int most = 0; float worst = 0;
            w.Hurt(foes[0], 15); w.Hurt(foes[1], 38);
            for (int i = 0; i < 180; i++)
            {
                if (i % 24 == 20 && i < 130) w.Hurt(foes[0], 3 + i / 24);
                yield return null; var all = gm.HudView.Numbers; most = Mathf.Max(most, all.Count);
                for (int a = 0; a < all.Count; a++) for (int b = 0; b < a; b++)
                {
                    float x = Mathf.Min(all[a].xMax, all[b].xMax) - Mathf.Max(all[a].xMin, all[b].xMin), y = Mathf.Min(all[a].yMax, all[b].yMax) - Mathf.Max(all[a].yMin, all[b].yMin);
                    if (x > 0) worst = Mathf.Max(worst, y / Mathf.Min(all[a].height, all[b].height));
                }
            }
            Assert.That(most, Is.GreaterThanOrEqualTo(4)); Assert.That(worst, Is.LessThan(.3f), "one number covers another");
            gm.DebugMenu(); yield return Wait(.2f);
            Time.captureFramerate = 0; gm.Cam.enabled = true;
        }

        /// <summary>The soda gun costs no turn: once it is empty the weapon from before is back in the paws. What only helps is not in the paws when the next turn begins.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheSodaGunGivesTheWeaponBack()
        {
            Time.captureFramerate = 60;
            GameManager gm = null;
            for (int i = 0; i < 600 && (gm == null || !gm.IsReady); i++) { gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            gm.Cam.enabled = false; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            gm.DebugMatch(null, false, 5); yield return Wait(.3f); gm.DebugDismissCurtain(); yield return Wait(.3f);
            int team = gm.Team; gm.DebugWeapon(WeaponType.Mortar, false);
            for (int i = 0; i < 2; i++)
            {
                gm.DebugFire(WeaponType.Soda, 2.2f, 1); yield return Wait(.6f);
                Assert.That(gm.Weapon, Is.EqualTo(WeaponType.Soda), "it still sprays"); yield return Wait(1f);
                Assert.That(gm.Weapon, Is.EqualTo(i == 0 ? WeaponType.Soda : WeaponType.Mortar));
            }
            Assert.That(gm.PhaseName, Is.EqualTo("Play")); Assert.That(!gm.ShotFired, "the shot is still to come");
            gm.DebugWeapon(WeaponType.Dig, false);
            for (int turn = 0; turn < 2; turn++)
            {
                gm.DebugSkip();
                for (int i = 0; i < 900 && gm.PhaseName != "Curtain"; i++) yield return null;
                gm.DebugDismissCurtain(); yield return Wait(.2f);
            }
            Assert.That(gm.Team, Is.EqualTo(team)); Assert.That(gm.PhaseName, Is.EqualTo("Play")); Assert.That(gm.Weapon, Is.EqualTo(WeaponType.Mortar), "not the shovel");
            gm.DebugMenu(); yield return Wait(.2f);
            Time.captureFramerate = 0; gm.Cam.enabled = true;
        }

        static IEnumerator Wait(float s) { int n = Mathf.RoundToInt(s * 60); for (int i = 0; i < n; i++) yield return null; }
    }
}
