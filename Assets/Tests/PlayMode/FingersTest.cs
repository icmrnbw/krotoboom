using System.Collections;
using System.Collections.Generic;
using Krotoboom.Core;
using Krotoboom.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace Krotoboom.Tests
{
    /// <summary>
    /// Fingers on a touch screen (the other tests press nothing, a mouse has only one finger): first the moves a player
    /// makes, then many seconds of up to four fingers anywhere, the Back key and calls that push the game aside.
    /// </summary>
    public class FingersTest
    {
        Touchscreen _glass; Keyboard _keys; GameManager _gm; int _next = 1;
        InputSettings.BackgroundBehavior _was;
#if UNITY_EDITOR
        InputSettings.EditorInputBehaviorInPlayMode _wasEditor;
#endif

        IEnumerator Open()
        {
            Time.captureFramerate = 60;
            for (int i = 0; i < 600 && (_gm == null || !_gm.IsReady); i++) { _gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            Assert.That(_gm != null && _gm.IsReady, "the game has started");
            _gm.Cam.enabled = false;
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            _was = InputSystem.settings.backgroundBehavior; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _wasEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _glass = InputSystem.AddDevice<Touchscreen>(); _keys = InputSystem.AddDevice<Keyboard>();
            yield return null;
        }

        [TearDown] public void Close()
        {
            if (_glass != null) InputSystem.RemoveDevice(_glass); if (_keys != null) InputSystem.RemoveDevice(_keys);
            _glass = null; _keys = null;
            InputSystem.settings.backgroundBehavior = _was;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _wasEditor;
#endif
            Time.captureFramerate = 0; Time.timeScale = 1;
            if (_gm != null) { _gm.Cam.enabled = true; _gm.Cam.ResetAspect(); }
        }

        void Send(int id, Phase phase, Vector2 at) => InputSystem.QueueStateEvent(_glass, new TouchState { touchId = id, phase = phase, position = at, pressure = 1 });
        int Down(Vector2 at) { int id = _next++; Send(id, Phase.Began, at); return id; }
        void Move(int id, Vector2 at) => Send(id, Phase.Moved, at);
        void Up(int id, Vector2 at) => Send(id, Phase.Ended, at);
        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        static Vector2 Of(RectTransform r) => RectTransformUtility.WorldToScreenPoint(Ui.HitCamera, r.TransformPoint(r.rect.center));
        static Vector2 Of(Btn b) => Of(b.Rt);
        Vector2 OfMole() => _gm.Cam.WorldToScreenPoint(new Vector3(_gm.ActiveMole.X, _gm.ActiveMole.Y + World.HandY, 0));
        IEnumerator Tap(Vector2 at) { int id = Down(at); yield return Frames(4); Up(id, at); yield return Frames(3); }
        void Back(bool down) => InputSystem.QueueStateEvent(_keys, down ? new KeyboardState(Key.Escape) : new KeyboardState());

        /// <summary>A match for two, the curtain lifted, the first mole ready to act.</summary>
        IEnumerator Match(int seed)
        {
            _gm.DebugMatch(null, false, seed); yield return Frames(20);
            for (int i = 0; i < 400 && _gm.PhaseName != "Play"; i++) { if (_gm.PhaseName is "Intro" or "Curtain" && i % 30 == 0) yield return Tap(new Vector2(Screen.width * .5f, Screen.height * .5f)); yield return null; }
            Assert.That(_gm.PhaseName, Is.EqualTo("Play"), "a tap lifts the curtain");
            yield return Frames(40);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryMoveOfTheFingers()
        {
            yield return Open(); yield return Match(3);
            var hud = _gm.HudView; var me = _gm.ActiveMole; int dir = me.Team == 0 ? 1 : -1;

            // One finger walks, another jumps at the same time.
            float x = me.X; int walk = Down(Of(dir > 0 ? hud.BtnRight : hud.BtnLeft)); yield return Frames(30);
            Assert.That((me.X - x) * dir, Is.GreaterThan(8), "a held arrow walks");
            var jump = Of(hud.BtnJump); int second = Down(jump); bool air = false;
            for (int i = 0; i < 12; i++) { yield return null; air |= !me.Grounded; }
            Assert.That(air, "a second finger jumps while the first one walks");
            Up(second, jump); yield return Frames(20);
            x = me.X; yield return Frames(20); Assert.That(Mathf.Abs(me.X - x), Is.GreaterThan(3), "still walking after the jump");
            // The finger slips off the arrow: the mole stops.
            Move(walk, new Vector2(Screen.width * .5f, Screen.height * .7f)); yield return Frames(90);
            x = me.X; yield return Frames(20); Assert.That(Mathf.Abs(me.X - x), Is.LessThan(3), "no finger on the arrow, no walking");
            Up(walk, new Vector2(Screen.width * .5f, Screen.height * .7f)); yield return Frames(5);

            // A tap shorter than one frame still counts (slow phones).
            var w = Of(hud.BtnWeapon); int quick = Down(w); Up(quick, w); yield return Frames(4);
            Assert.That(hud.WeaponMenuGo.activeSelf, "a very short tap opens the arsenal");
            yield return Tap(new Vector2(Screen.width * .5f, Screen.height * .97f));
            if (hud.WeaponMenuGo.activeSelf) yield return Tap(w);
            Assert.That(!hud.WeaponMenuGo.activeSelf, "and it closes again");

            // Two fingers apart: closer; together: further.
            _gm.DebugWeapon(WeaponType.Rocket, false); yield return Frames(40);
            Vector2 mid = new Vector2(Screen.width * .5f, Screen.height * .8f), off = new Vector2(Screen.width * .05f, 0);
            float size = _gm.Cam.orthographicSize; int a = Down(mid - off), b = Down(mid + off); yield return Frames(3);
            for (int i = 1; i <= 20; i++) { Move(a, mid - off * (1 + i * .1f)); Move(b, mid + off * (1 + i * .1f)); yield return null; }
            yield return Frames(3);
            Assert.That(_gm.Cam.orthographicSize, Is.LessThan(size * .75f), "two fingers apart bring the picture closer");
            Up(a, mid - off * 3); Up(b, mid + off * 3); yield return Frames(5);
            _gm.DebugFollow(); yield return Frames(60);

            // The slingshot. The phone takes the finger away: no shot. Then in earnest, with another finger on the glass.
            float pull = Screen.height * .3f; var aim = new Vector2(-dir * .95f, -.3f).normalized * pull;
            int f = Down(OfMole()); yield return Frames(2);
            for (int i = 1; i <= 10; i++) { Move(f, OfMole() + aim * i / 10f); yield return null; }
            Assert.That(_gm.IsAiming, "pulling back from the mole aims");
            Send(f, Phase.Canceled, OfMole() + aim); yield return Frames(4);
            Assert.That(!_gm.IsAiming && !_gm.ShotFired, "a finger that the phone took away does not shoot");
            f = Down(OfMole()); yield return Frames(2);
            for (int i = 1; i <= 10; i++) { Move(f, OfMole() + aim * i / 10f); yield return null; }
            int other = Down(mid); yield return Frames(3); Assert.That(_gm.IsAiming, "another finger does not disturb the aim");
            Up(other, mid); yield return Frames(3); Assert.That(_gm.IsAiming && !_gm.ShotFired, "nor does lifting it");
            Up(f, OfMole() + aim); yield return Frames(4);
            Assert.That(_gm.ShotFired, "letting go shoots");
            yield return Frames(60);
            Assert.That(_gm.SimWorld.Moles.Count, Is.EqualTo(6));
        }

        /// <summary>Touching the mole must not make it shoot at its own feet, and a finger that keeps still keeps its aim while the camera moves.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheAimIsSteady()
        {
            yield return Open(); yield return Match(3);
            float h = Screen.height; int dir = _gm.ActiveMole.Team == 0 ? 1 : -1;
            foreach (var off in new[] { new Vector2(0, .09f), new Vector2(.08f, .02f), new Vector2(-.1f, 0), new Vector2(.03f, -.08f) })
            {
                yield return Tap(OfMole() + off * h); yield return Frames(6);
                Assert.That(!_gm.ShotFired && !_gm.IsAiming, $"a tap on the mole is no shot ({off})");
            }
            // Pulled back and brought home again: a change of mind.
            var at = OfMole(); int f = Down(at); yield return Frames(2); Move(f, at + new Vector2(-dir * .2f, -.05f) * h); yield return Frames(20);
            Assert.That(_gm.AimPower, Is.GreaterThan(.5f)); Move(f, at); yield return Frames(3); Up(f, at); yield return Frames(4);
            Assert.That(!_gm.ShotFired, "the finger came back to where it began");
            // The camera looks ahead while aiming; the aim stays.
            at = OfMole(); f = Down(at); yield return Frames(2);
            Move(f, at + new Vector2(-dir * .24f, -.06f) * h); yield return Frames(3);
            float power = _gm.AimPower, angle = _gm.AimAngle; var mole = OfMole(); yield return Frames(90);
            Assert.That(Vector2.Distance(OfMole(), mole), Is.GreaterThan(h * .03f), "the camera has moved");
            Assert.That(_gm.AimPower, Is.EqualTo(power).Within(.001f)); Assert.That(_gm.AimAngle, Is.EqualTo(angle).Within(.001f));
            Assert.That(power, Is.EqualTo(.247f / .32f).Within(.02f));
            Up(f, at + new Vector2(-dir * .24f, -.06f) * h); yield return Frames(4); Assert.That(_gm.ShotFired, "letting go shoots");
            yield return Frames(30);
        }

        /// <summary>
        /// A phone may have no keyboard until its Back key is pressed for the first time, and that press is over within
        /// one frame. The same goes for the glass and the first touch.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TheVeryFirstPresses()
        {
            yield return Open();
            foreach (var d in InputSystem.devices.ToArray()) if (d is Keyboard or Touchscreen) InputSystem.RemoveDevice(d);
            _keys = null; _glass = null; _gm.DebugMenu(); yield return Frames(40);
            Assert.That(_gm.MenuView.OnMain, "the title is open");
            Text Words(string s) { foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None)) if (t.text == s) return t; return null; }

            var at = Of(Words("КАМПАНИЯ").rectTransform);
            _glass = InputSystem.AddDevice<Touchscreen>(); Up(Down(at), at); yield return Frames(3);
            Assert.That(_gm.MenuView.OnDays, "the first touch opens the page of days");
            _keys = InputSystem.AddDevice<Keyboard>(); Back(true); Back(false); yield return Frames(3);
            Assert.That(!_gm.MenuView.OnDays && _gm.MenuView.OnMain, "the first Back leads to the title");
            Back(true); Back(false); yield return Frames(3);
            Assert.That(Words("Нажмите «Назад» ещё раз, чтобы выйти") != null, "the next one asks whether to leave");
        }

        /// <summary>With a finger from the title to the page of the gang: a hat is bought, worn by another mole, a name is given, and Back leads home. Then somebody fights in it.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator AHatIsBoughtByFinger()
        {
            yield return Open();
            Gang.Forget(); Gang.Set(650); _gm.DebugMenu(); yield return Frames(30);
            // the topmost, and of those the leftmost
            Text Words(string s)
            {
                Text best = null; float Rank(Text t) { var at = Of(t.rectTransform); return at.x - Mathf.Round(at.y) * 100; }
                foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None)) if (t.text == s && (best == null || Rank(t) < Rank(best))) best = t;
                return best;
            }
            IEnumerator Press(string s) { var t = Words(s); Assert.That(t != null, "there is a button " + s); yield return Tap(Of((RectTransform)t.transform.parent)); }

            yield return Press("Банда"); Assert.That(_gm.MenuView.OnGang, "the page is open");
            yield return Press("500"); Assert.That(Words("Дорожный конус") != null, "the first hat for 500 is tried on"); Assert.That(Gang.HatOf("nyuh"), Is.Null);
            yield return Press("Купить: 500"); Assert.That(Gang.Coins, Is.EqualTo(150)); Assert.That(Gang.HatOf("nyuh"), Is.EqualTo("cone"));
            yield return Press("200"); yield return Press("Не хватает 50"); Assert.That(Gang.Coins, Is.EqualTo(150), "nothing on credit"); Assert.That(Gang.HatOf("nyuh"), Is.EqualTo("cone"));
            yield return Press("Бур"); yield return Press("есть"); Assert.That(Gang.HatOf("bur"), Is.Null, "its own is on, the other one only tried"); yield return Press("Надеть"); Assert.That(Gang.HatOf("bur"), Is.EqualTo("cone"));
            yield return Press("Имя"); Assert.That(Gang.NameOf("bur"), Is.Not.EqualTo("Бур")); string name = Gang.NameOf("bur");
            Back(true); yield return Frames(2); Back(false); yield return Frames(3); Assert.That(_gm.MenuView.OnMain, "Back leads to the title");

            _gm.DebugMatch(Campaign.Days[1], true, 3); yield return Frames(5);
            var m = _gm.SimWorld.Moles.Find(q => q.Hero == "bur"); Assert.That(m.Name, Is.EqualTo(name)); Assert.That(_gm.ViewOf(m).Who, Is.EqualTo("bur"), "still himself under another name");
            Gang.Forget();
        }

        /// <summary>
        /// For a weapon that strikes where the map is tapped the camera goes over to the enemies, on every place and for
        /// both teams, and then one tap on one of them is enough.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator StrikesFindTheirTargets([Values(1.33f, 2.22f)] float wide)
        {
            yield return Open(); _gm.Cam.aspect = wide;   // a tablet and a phone
            var bad = new List<string>(); int all = 0, shown = 0;
            var screen = new Rect(Screen.width * .02f, Screen.height * .1f, Screen.width * .96f, Screen.height * .8f);
            foreach (var day in Campaign.Days) for (int team = 0; team < 2; team++)
            {
                _gm.DebugFree(day, false, 4); yield return Frames(4); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.DebugTurn(team); yield return Frames(10);
                _gm.DebugWeapon(WeaponType.Airstrike, false); yield return Frames(200);
                Vector2 best = default; float near = float.MaxValue;
                foreach (var m in _gm.SimWorld.Moles)
                {
                    if (m.Team == team || !m.Alive) continue;
                    Vector2 at = _gm.Cam.WorldToScreenPoint(new Vector3(m.X, m.Y + 25, 0)); all++;
                    if (!screen.Contains(at)) continue;
                    shown++; float d = (at - screen.center).sqrMagnitude; if (d < near) { near = d; best = at; }
                }
                string who = $"day {day.Day}, {(team == 0 ? "red" : "blue")}: ";
                if (near == float.MaxValue) { bad.Add(who + "no enemy in the picture"); continue; }
                yield return Tap(best); yield return Frames(2);
                if (!_gm.ShotFired) bad.Add(who + $"a tap at {best} on an enemy does nothing, {_gm.PhaseName}");
            }

            // Whoever walks sees the own mole again, and a moment later the enemies. The last of them sits at the very
            // edge, where the camera cannot get it into the middle: the tap counts all the same.
            _gm.DebugFree(Campaign.Days[2], false, 4); yield return Frames(4); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.DebugTurn(0); yield return Frames(10);
            var foes = _gm.SimWorld.Moles.FindAll(m => m.Team == 1); var last = foes[2]; foes[0].Alive = foes[1].Alive = false;
            var ground = _gm.SimWorld.Mask; int top = ground.Height - 1; const int edge = World.Brink + 1; while (top > 0 && !ground.Solid(edge, top)) top--;
            last.X = edge; last.Y = top + 3; last.Grounded = false; yield return Frames(120);
            _gm.DebugWeapon(WeaponType.Orbital, false); yield return Frames(200);
            Vector2 There() => _gm.Cam.WorldToScreenPoint(new Vector3(last.X, last.Y + 25, 0));
            if (!last.Alive || !screen.Contains(There())) bad.Add($"the last enemy at the edge is not in the picture: {last.X}, {last.Y} {(last.Alive ? "alive" : "dead")}, on the screen {There()}, camera {_gm.Cam.transform.position} {_gm.Cam.orthographicSize}");
            var arrow = Of(_gm.HudView.BtnRight); int walk = Down(arrow); yield return Frames(60);
            if (!screen.Contains(OfMole())) bad.Add("a mole walks without being seen");
            Up(walk, arrow); yield return Frames(240);
            if (!screen.Contains(There())) bad.Add("the camera does not come back to the enemy");
            yield return Tap(There()); yield return Frames(2);
            if (!_gm.ShotFired) bad.Add($"a tap at {There()} on the enemy at the edge does nothing, {_gm.PhaseName}");
            Debug.Log($"[fingers] strikes: {shown} of {all} enemies in the picture");
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }

        /// <summary>"The same place once more, and he stays there": the finger need not follow him, however much the camera has come closer.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TwoTapsSetTheCyborgDown([Values(1.33f, 2.22f)] float wide)
        {
            yield return Open(); _gm.Cam.aspect = wide;
            var rnd = new System.Random(3); var bad = new List<string>(); int refused = 0, stands = 0; float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            foreach (var day in Campaign.Days) for (int go = 0; go < 2; go++)
            {
                _gm.DebugFree(day, false, 4 + go); yield return Frames(4); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.DebugTurn(go); yield return Frames(10);
                _gm.DebugIron(); yield return Frames(170);
                for (int i = 0; i < 25; i++)
                {
                    var at = new Vector2(Screen.width * R(.15f, .85f), Screen.height * R(.32f, .84f));
                    yield return Tap(at); yield return Frames(2);
                    if (!_gm.GhostOn) { refused++; continue; }
                    int wait = rnd.Next(2, 70); float size = _gm.Cam.orthographicSize; yield return Frames(wait); yield return Tap(at); yield return Frames(3);
                    if (_gm.SimWorld.Moles.Exists(m => m.Iron)) stands++;
                    else bad.Add($"day {day.Day}, team {go}: a second tap at {at} after {wait} frames does nothing, camera {size:0} to {_gm.Cam.orthographicSize:0}, {(_gm.GhostOn ? "he still waits" : "he is gone")}");
                    break;
                }
            }
            Debug.Log($"[fingers] cyborgs set down: {stands}, places refused {refused}");
            Assert.That(bad, Is.Empty, string.Join("\n", bad)); Assert.That(stands, Is.GreaterThan(28));
        }

        /// <summary>The badge at the edge of the picture brings the camera to the crate, and with the teleport one may point at the crate itself.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheBadgeLeadsToTheCrate([Values(1.33f, 2.22f)] float wide)
        {
            yield return Open(); _gm.Cam.aspect = wide; var hud = _gm.HudView; int cell = System.Array.IndexOf(Hud.MenuWeapons, WeaponType.Teleport);
            var bad = new List<string>(); int far = 0, got = 0; string said = "";
            Vector2 Crate() => _gm.Cam.WorldToScreenPoint(new Vector3(_gm.SimWorld.Crate.X, _gm.SimWorld.Crate.Y, 0));
            bool InPicture(Vector2 p) => p.x > Screen.width * .08f && p.x < Screen.width * .92f && p.y > Screen.height * .12f && p.y < Screen.height * .88f;
            foreach (var day in Campaign.Days)
            {
                _gm.DebugFree(day, false, 5); yield return Frames(4); _gm.DebugDismissCurtain(); yield return Frames(20);
                _gm.DebugCrate();
                // (announcements run by the real clock, frames fly by here)
                for (int i = 0; i < 9000 && !(_gm.PhaseName == "Play" && _gm.SimWorld.Crate != null); i++) { if (_gm.PhaseName == "Curtain") _gm.DebugDismissCurtain(); yield return null; }
                if (_gm.SimWorld.Crate == null) { bad.Add($"day {day.Day}: no crate has come"); continue; }
                _gm.DebugFreezeTimer(); yield return Frames(120); string log = $" [{day.Day}:";
                IEnumerator Look()
                {
                    if (!hud.OnBadge(hud.BadgeAt, out bool edge)) { log += " no badge"; yield break; }
                    if (!edge) yield break;
                    far++; log += " far"; yield return Tap(hud.BadgeAt); yield return Frames(80);
                    if (!InPicture(Crate())) bad.Add($"day {day.Day}: the crate is not in the picture after a tap on the badge: {Crate()} of {Screen.width}x{Screen.height}");
                }
                yield return Look();
                yield return Tap(Of(hud.BtnWeapon)); yield return Frames(20); yield return Tap(Of(hud.BtnWeapons[cell])); yield return Frames(100);
                Assert.That(_gm.Weapon, Is.EqualTo(WeaponType.Teleport), $"day {day.Day}: {_gm.PhaseName}, team {_gm.Team}, arsenal {hud.WeaponMenuGo.activeSelf};{said}{log}");
                yield return Look();
                var at = Crate(); int team = _gm.Team;
                yield return Tap(at); yield return Frames(60);
                if (_gm.SimWorld.Left(team, WeaponType.Cyborg) == 1) got++; else bad.Add($"day {day.Day}: a tap on the crate at {at} brings nothing ({_gm.PhaseName}, shot {_gm.ShotFired})");
                said += log + "]";
            }
            Debug.Log($"[fingers] crates out of the picture {far}, fetched by a tap {got};{said}");
            Assert.That(bad, Is.Empty, string.Join("\n", bad)); Assert.That(far, Is.GreaterThan(3));
        }

        /// <summary>Are there kegs between two places that a hook could set off?</summary>
        static bool Powder(World w, float a, float b, float y)
        {
            foreach (var k in w.Kegs) if (!k.Broken && k.X > Mathf.Min(a, b) - 130 && k.X < Mathf.Max(a, b) + 130 && Mathf.Abs(k.Y - y) < 200) return true;
            return false;
        }

        /// <summary>Pulls the slingshot back with a finger and lets go.</summary>
        IEnumerator Shoot(float angle)
        {
            var aim = -new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Screen.height * .3f; var at = OfMole(); int f = Down(at); yield return Frames(2);
            for (int i = 1; i <= 10; i++) { Move(f, at + aim * i / 10f); yield return null; }
            yield return Frames(3); Up(f, at + aim); yield return Frames(3);
        }

        /// <summary>The hook out of the arsenal, shot with the slingshot, over its cable with the arrow, off it with the jump button, and then a shot as ever: on every place, for both teams.</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator OverTheCableByFinger([Values(1.33f, 2.22f)] float wide)
        {
            yield return Open(); _gm.Cam.aspect = wide; var hud = _gm.HudView; int cell = System.Array.IndexOf(Hud.MenuWeapons, WeaponType.Grapnel);
            var bad = new List<string>(); int places = 0, over = 0, off = 0;
            foreach (var day in Campaign.Days) for (int team = 0; team < 2; team++)
            {
                _gm.DebugFree(day, false, 4); yield return Frames(4); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); _gm.DebugTurn(team); yield return Frames(60);
                var w = _gm.SimWorld; w.Wind = 0; Mole me = null; float angle = 0, best = 150; string who = $"day {day.Day}, {(team == 0 ? "red" : "blue")}: ";
                foreach (var m in w.Moles)
                    for (int i = -20; m.Team == team && i <= 40; i++) for (int side = 0; side < 2; side++)
                    {
                        float a = i * Mathf.Deg2Rad; if (side == 1) a = Mathf.PI - a;
                        // (a finger is no protractor: a little higher or lower must do as well)
                        if (w.HookPath(m, a, null, out float x, out float y) == HookEnd.Holds && w.HookPath(m, a - .035f, null, out _, out _) == HookEnd.Holds && w.HookPath(m, a + .035f, null, out _, out _) == HookEnd.Holds && Mathf.Abs(x - m.X) > best && Mathf.Abs(x - m.X) < 520 && !Powder(w, m.X, x, y)) { best = Mathf.Abs(x - m.X); angle = a; me = m; }
                    }
                if (me == null) continue;                  // nothing to hold on to in the open field
                places++; _gm.DebugPick(me); _gm.DebugWeapon(WeaponType.Rocket, false); yield return Frames(60);
                yield return Tap(Of(hud.BtnWeapon)); yield return Frames(20); yield return Tap(Of(hud.BtnWeapons[cell])); yield return Frames(60);
                if (_gm.Weapon != WeaponType.Grapnel) { bad.Add(who + $"the arsenal does not give the hook, {_gm.Weapon}"); continue; }
                int left = w.Left(team, WeaponType.Grapnel); yield return Shoot(angle);
                for (int i = 0; i < 120 && w.Lines.Count == 0; i++) yield return null;
                if (w.Lines.Count == 0) { bad.Add(who + $"no cable from {me.X:0},{me.Y:0} at {angle * Mathf.Rad2Deg:0.0} degrees, shot at {_gm.AimAngle * Mathf.Rad2Deg:0.0}, {w.Left(team, WeaponType.Grapnel)} of {left} hooks left"); continue; }
                if (w.Left(team, WeaponType.Grapnel) != left - 1 || _gm.ShotFired || _gm.Weapon != WeaponType.Rocket) bad.Add(who + $"{left} hooks before and {w.Left(team, WeaponType.Grapnel)} now, turn over {_gm.ShotFired}, in the paws {_gm.Weapon}");
                var line = w.Lines[w.Lines.Count - 1]; yield return Frames(70);
                var arrow = Of(line.Dir > 0 ? hud.BtnRight : hud.BtnLeft); int walk = Down(arrow); bool on = false; float far = 0, x0 = me.X;
                for (int i = 0; i < 1500 && me.Alive && !line.Cut && !(on && me.Wire == null) && far < line.Dist * .6f; i++) { on |= me.Wire == line; if (me.Wire == line) far = me.WireAt; yield return null; }
                Up(walk, arrow); yield return Frames(4);
                if (!on) { bad.Add(who + $"the arrow does not lead on to the cable: from {x0:0} to {me.X:0},{me.Y:0}, winch {line.TX:0},{line.TY:0}"); continue; }
                if (far >= line.Dist * .6f) over++;
                if (me.Wire != null && !me.WireFirm)
                {
                    Vector2 at = OfMole(); if (at.x < 0 || at.x > Screen.width || at.y < 0 || at.y > Screen.height) bad.Add(who + "the mole on the cable is out of the picture");
                    yield return Tap(Of(hud.BtnJump)); yield return Frames(3);
                    if (me.Wire != null) bad.Add(who + "the jump button does not get it off the cable"); else off++;
                }
                for (int i = 0; i < 300 && me.Alive && !(me.Grounded && !me.Knocked); i++) yield return null;
                if (!me.Alive || _gm.PhaseName != "Play") continue;      // (into the water: its own fault)
                yield return Frames(30); yield return Shoot(me.Team == 0 ? .9f : Mathf.PI - .9f);
                if (!_gm.ShotFired) bad.Add(who + $"no shot after the way over: {_gm.PhaseName}, {_gm.Weapon}, at {me.X:0},{me.Y:0} {(me.Wire != null ? "on the cable" : "on the floor")}");
            }
            Debug.Log($"[fingers] hooks on {places} places, over the cable {over}, off it {off}");
            Assert.That(bad, Is.Empty, string.Join("\n", bad)); Assert.That(places, Is.GreaterThan(18)); Assert.That(over, Is.GreaterThan(places * .8f)); Assert.That(off, Is.GreaterThan(8));
        }

        /// <summary>A blow with the club by finger sends a keg off, and it goes up.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheClubKnocksKegsAway()
        {
            yield return Open(); int blows = 0; var bad = new List<string>(); var pile = new List<Block>();
            foreach (var day in Campaign.Days)
            {
                _gm.DebugFree(day, false, 4); yield return Frames(4); _gm.DebugDismissCurtain(); _gm.DebugFreezeTimer(); yield return Frames(60);
                var w = _gm.SimWorld; var me = _gm.ActiveMole; Block keg = null; float angle = 0;
                foreach (var k in w.Kegs) foreach (int side in new[] { 1, -1 })
                    for (int d = 22; keg == null && !k.Broken && d < 32; d++) for (int y = -20; keg == null && y < 24; y++)
                    {
                        bool room = w.SolidAt(k.X - side * d, k.Y + y - 1); for (int i = -8; room && i <= 8; i += 4) for (int j = 0; room && j <= 48; j += 4) room = !w.SolidAt(k.X - side * d + i, k.Y + y + j + .5f);
                        if (!room) continue;
                        me.X = k.X - side * d; me.Y = k.Y + y; angle = side > 0 ? .7f : Mathf.PI - .7f; w.KegsInReach(me, angle, pile); if (pile.Count > 0) keg = pile[0];
                    }
                if (keg == null) continue;
                me.VX = me.VY = 0; _gm.DebugWeapon(WeaponType.Club, false); yield return Frames(60); w.KegsInReach(me, angle, pile); if (pile.Count == 0 || _gm.PhaseName != "Play") continue;
                blows++; keg = pile[0]; float x0 = keg.X; yield return Shoot(angle); bool flew = false;
                for (int i = 0; i < 260 && !keg.Broken; i++) { flew |= w.FlyingKeg != null; yield return null; }
                if (!flew || !keg.Broken) bad.Add($"day {day.Day}: the keg has flown {flew}, {Mathf.Abs(keg.X - x0):0} px, has gone up {keg.Broken}; {_gm.PhaseName}, shot {_gm.ShotFired}");
            }
            Debug.Log($"[fingers] {blows} kegs knocked away"); Assert.That(bad, Is.Empty, string.Join("\n", bad)); Assert.That(blows, Is.GreaterThan(4));
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator FingersAnywhere([Values(1, 2, 3, 4)] int seed)
        {
            yield return Open();
            var rnd = new System.Random(seed); float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            Vector2 Any() => new Vector2(R(0, Screen.width), R(0, Screen.height));
            var graphics = new List<Graphic>();
            Vector2 Somewhere()
            {
                double k = rnd.NextDouble();
                if (k < .25 && _gm.ActiveMole != null) return OfMole() + new Vector2(R(-20, 20), R(-20, 20));
                if (k > .7) return Any();
                graphics.Clear(); foreach (var g in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None)) if (g.isActiveAndEnabled) graphics.Add(g);
                return graphics.Count == 0 ? Any() : Of(graphics[rnd.Next(graphics.Count)].rectTransform);
            }

            var fingers = new List<(int id, Vector2 at, Vector2 step, int left)>();
            var seen = new HashSet<string>(); int away = 0, shots = 0; bool fired = false;
            for (int part = 0; part < 4; part++)
            {
                if (part == 0) _gm.DebugMenu();
                else if (part == 1) _gm.DebugFree(Campaign.Days[rnd.Next(Campaign.Days.Length)], true, seed);
                else if (part == 2) _gm.DebugFree(Campaign.Days[rnd.Next(Campaign.Days.Length)], false, seed + 10);
                else _gm.DebugMatch(Campaign.Days[rnd.Next(Campaign.Days.Length)], true, seed + 20);
                yield return Frames(10);
                for (int n = 0; n < 1500; n++)
                {
                    for (int i = fingers.Count - 1; i >= 0; i--)
                    {
                        var (id, at, step, left) = fingers[i]; at += step; left--;
                        if (left <= 0) { Send(id, rnd.Next(10) == 0 ? Phase.Canceled : Phase.Ended, at); fingers.RemoveAt(i); }
                        else { Move(id, at); fingers[i] = (id, at, step, left); }
                    }
                    if (fingers.Count < 4 && rnd.Next(fingers.Count == 0 ? 6 : 40) == 0)
                    {
                        var at = Somewhere(); int left = rnd.Next(3) == 0 ? rnd.Next(1, 4) : rnd.Next(4, 60);
                        var step = rnd.Next(2) == 0 ? Vector2.zero : new Vector2(R(-1, 1), R(-1, 1)) * Screen.height * .02f;
                        fingers.Add((Down(at), at, step, left));
                    }
                    if (n % 397 == 200) Back(true); if (n % 397 == 203) Back(false);
                    if (n % 611 == 400) { _gm.SendMessage("OnApplicationPause", true); away++; } if (n % 611 == 420) _gm.SendMessage("OnApplicationPause", false);
                    yield return null;
                    if (_gm.ShotFired && !fired) shots++; fired = _gm.ShotFired; seen.Add(_gm.PhaseName);
                }
            }
            foreach (var f in fingers) Up(f.id, f.at);
            yield return Frames(5);
            Time.timeScale = 1; _gm.DebugMenu(); yield return Frames(30);
            Assert.That(_gm.MenuView.Open, "the menu still opens after all that");
            Debug.Log($"[fingers] seed {seed}: {_next - 1} touches, {shots} shots, sent away {away} times, phases {string.Join(", ", seen)}");
            Assert.That(shots, Is.GreaterThan(0), "somebody has fired");
        }
    }
}
