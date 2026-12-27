using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Krotoboom.Core;
using Krotoboom.Game;
using NUnit.Framework;
using UnityEngine;

namespace Krotoboom.Tests
{
    /// <summary>The speech clouds, and whether everything the code asks for by name is there.</summary>
    public class TalkTests
    {
        [Test]
        public void EveryCloudHasTwoOrThreeDifferentPictures()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var deck = new Talk.Deck(seed); var rnd = new System.Random(seed); int[] was = new int[0]; var seen = new int[Talk.Pictures.Length];
                for (int i = 0; i < 300; i++)
                {
                    var mood = rnd.NextDouble() < .7 ? Mood.Chat : (Mood)rnd.Next(1, System.Enum.GetValues(typeof(Mood)).Length); int n = rnd.Next(2, 4);
                    var now = deck.Draw(n, mood);
                    Assert.That(now.Length, Is.EqualTo(n)); Assert.That(now.Distinct().Count(), Is.EqualTo(n), "no picture twice in a cloud");
                    if (mood == Mood.Chat) Assert.That(now.Intersect(was), Is.Empty, "a chat never repeats what has just been said");
                    foreach (int p in now) seen[p]++;
                    was = now;
                }
                Assert.That(seen.Min(), Is.GreaterThan(15), "nothing is forgotten: " + string.Join(" ", seen));
            }
        }

        [Test]
        public void TheWholePackIsShownBeforeAnythingComesBack()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var deck = new Talk.Deck(seed); var seen = new HashSet<int>();
                for (int i = 0; i < 9; i++) foreach (int p in deck.Draw(3)) Assert.That(seen.Add(p), Is.True, Talk.Pictures[p] + " again");     // 27 of 29
            }
        }

        [Test]
        public void EveryPictureOfTheCloudsIsThere()
        {
            Assert.That(Talk.Pictures.Length, Is.GreaterThan(24)); Assert.That(Talk.Pictures.Distinct().Count(), Is.EqualTo(Talk.Pictures.Length));
            foreach (var p in Talk.Pictures) Assert.That(Comic.Has("talk_" + p), Is.True, p);
            foreach (var c in new[] { "say2", "say3", "yell2", "yell3" }) Assert.That(Comic.Has(c), Is.True, c);
            foreach (Mood m in System.Enum.GetValues(typeof(Mood))) for (int i = 0; i < 8; i++) foreach (int p in new Talk.Deck(i).Draw(2, m)) Assert.That(p, Is.InRange(0, Talk.Pictures.Length - 1), m.ToString());
        }

        static IEnumerable<(string file, string text)> Code() => Directory.GetFiles(Application.dataPath + "/Scripts", "*.cs", SearchOption.AllDirectories).Select(f => (Path.GetFileName(f), File.ReadAllText(f)));
        static bool Sounds(string name) => Resources.Load<AudioClip>("Audio/Sfx/" + name) != null || Resources.Load<AudioClip>("Audio/Music/" + name) != null;

        [Test]
        public void EverySoundTheCodeNamesIsThere()
        {
            var missing = new List<string>(); int n = 0;
            foreach (var (file, text) in Code())
                foreach (Match m in Regex.Matches(text, @"(?:Sound\.(?:At|Ui)|\bPlay)\(([^;]*?),"))        // the first argument, which may be a choice between names
                    foreach (Match s in Regex.Matches(Regex.Replace(m.Groups[1].Value, @"(==|is|or) *""[^""]*""", ""), @"(?<!\$)""([a-z][a-z0-9_]*)"""))
                    { n++; if (!Sounds(s.Groups[1].Value)) missing.Add(file + ": " + s.Groups[1].Value); }
            foreach (var s in new[] { "talk_high", "talk_mid", "talk_low", "shout_high", "shout_mid", "shout_low", "blip", "cloud" }) if (!Sounds(s)) missing.Add("Talk: " + s);
            Assert.That(missing, Is.Empty); Assert.That(n, Is.GreaterThan(60), "sounds found in the code");
        }

        [Test]
        public void EveryPictureTheCodeNamesIsThere()
        {
            var missing = new List<string>(); int n = 0;
            foreach (var (file, text) in Code())
            {
                foreach (Match m in Regex.Matches(text, @"Comic\.Get\(([^;]*?)\)"))
                    foreach (Match s in Regex.Matches(m.Groups[1].Value, @"(?<!\$|\+ *|is *|== *)""([a-z][a-z0-9_]*)""(?! *\+)")) { n++; if (!Comic.Has(s.Groups[1].Value)) missing.Add(file + ": " + s.Groups[1].Value); }
                foreach (Match m in Regex.Matches(text, @"Comic\.Set\(""([a-z0-9_]+)"", (\d+)\)"))
                    for (int i = 0; i < int.Parse(m.Groups[2].Value); i++) { n++; if (!Comic.Has(m.Groups[1].Value + i)) missing.Add(file + ": " + m.Groups[1].Value + i); }
                foreach (Match m in Regex.Matches(text, @"\bWord\(""([a-z]+)""")) { n++; if (!Comic.Has("word_" + m.Groups[1].Value)) missing.Add(file + ": word_" + m.Groups[1].Value); }
            }
            Assert.That(missing, Is.Empty); Assert.That(n, Is.GreaterThan(110), "pictures found in the code");
        }

        [TestCase("nyuh")]
        [TestCase("kopusha")]
        [TestCase("bur")]
        [TestCase("lopuh")]
        [TestCase("yamka")]
        [TestCase("hvost")]
        [TestCase("iron0")]
        public void WhoeverTalksOpensHisMouthAndGoesBackToHisBusiness(string who)
        {
            var go = new GameObject("Stage"); var v = new MoleView(who, go.transform, 0, 3, 1);
            void Go(float seconds) { for (int i = 0; i < seconds * 60; i++) { var at = new MoleInput { X = 100, Y = 50, Facing = 1, Grounded = true }; v.Update(1 / 60f, ref at, null); v.Rig.Events.Clear(); } }
            float Gap() { var p = v.Rig.Parts[(int)Slot.Jaw]; return p.R - v.Rig.Parts[(int)Slot.Head].R; }
            Go(5); Assert.That(v.Rig.Calm, Is.True); float shut = Gap(), most = 0;
            v.Rig.Speak(1.6f);
            for (int w = 0; w < 3; w++) { v.Rig.Say(w == 2 ? 1.4f : 1); for (int f = 0; f < 26; f++) { Go(1 / 60f); most = Mathf.Max(most, Mathf.Abs(Mathf.DeltaAngle(shut, Gap()))); } }
            Assert.That(most, Is.GreaterThan(5), "the jaw goes down with a word"); Assert.That(v.Rig.Calm, Is.True, "still calm");
            foreach (var p in v.Rig.Parts) Assert.That(float.IsNaN(p.X + p.Y + p.R), Is.False);
            Go(4); Assert.That(v.Rig.Calm, Is.True);
            Object.DestroyImmediate(go);
        }
    }
}
