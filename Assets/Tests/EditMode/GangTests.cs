using System.Collections.Generic;
using System.Linq;
using Krotoboom.Core;
using Krotoboom.Game;
using NUnit.Framework;

namespace Krotoboom.Tests
{
    /// <summary>What the gang is paid, what it grows into and what it may put on.</summary>
    public class GangTests
    {
        readonly Dictionary<int, int> _stars = new Dictionary<int, int>();
        [SetUp] public void Keep() { Gang.Forget(); foreach (var l in Campaign.Days) { _stars[l.Day] = Progress.Mask(l.Day); Progress.Forget(l.Day); } }
        [TearDown] public void Restore() { Gang.Forget(); foreach (var s in _stars) Progress.Set(s.Key, s.Value); }

        static int Sum(FightFacts f) => Wages.Pay(f).Sum(l => l.coins);
        static readonly Dictionary<string, (bool, int)> Everybody = new Dictionary<string, (bool, int)> { ["nyuh"] = (true, 2), ["kopusha"] = (false, 1), ["bur"] = (true, 0) };
        static FightFacts Victory => new FightFacts { VsBot = true, Won = true, Turns = 6, Wrecked = 25, Alive = 2 };

        [Test]
        public void WagesFollowTheTable()
        {
            var f = Victory;
            Assert.That(Sum(f), Is.EqualTo(100 + 25 + 20));
            f.FirstToday = true; f.NewStars = 2; f.Wrecked = 400;
            Assert.That(Sum(f), Is.EqualTo(100 + 40 + 20 + 100 + 100), "no more than 40 for the blocks");
            f = Victory; f.Repeat = true;
            Assert.That(Sum(f), Is.EqualTo(60 + 25 + 20));
            f = Victory; f.Won = false;
            Assert.That(Sum(f), Is.EqualTo(40 + 25), "whoever has lost is not paid for the living");
            Assert.That(Sum(new FightFacts { Turns = 9, Won = true, Wrecked = 30, Alive = 3 }), Is.EqualTo(40), "two on one phone: always the same");
        }

        [Test]
        public void GivingUpAtOnceIsNotPaid()
        {
            var f = new FightFacts { VsBot = true, Turns = 3, Wrecked = 10 };
            Assert.That(Sum(f), Is.Zero); Assert.That(Wages.Xp(f, true, 1), Is.Zero);
            Assert.That(Sum(new FightFacts { Turns = 2, Won = true }), Is.Zero);
            f.Won = true;
            Assert.That(Sum(f), Is.GreaterThan(100), "a quick victory is a victory");
        }

        [Test]
        public void RanksGrowInOrder()
        {
            Assert.That(Ranks.Names.Length, Is.EqualTo(Ranks.Need.Length));
            for (int i = 1; i < Ranks.Need.Length; i++)
            {
                Assert.That(Ranks.Need[i], Is.GreaterThan(Ranks.Need[i - 1]));
                Assert.That(Ranks.Of(Ranks.Need[i]), Is.EqualTo(i)); Assert.That(Ranks.Of(Ranks.Need[i] - 1), Is.EqualTo(i - 1));
            }
            Assert.That(Ranks.Share(50), Is.EqualTo(.5f)); Assert.That(Ranks.Share(99999), Is.EqualTo(1));
        }

        [Test]
        public void NamesAreFitToBeShown()
        {
            Assert.That(MoleNames.Clean("  Фугас  "), Is.EqualTo("Фугас"));
            Assert.That(MoleNames.Clean("<b>Вася</b>\n"), Is.EqualTo("bВасяb"));
            Assert.That(MoleNames.Clean("Дядя   Степан Великий"), Is.EqualTo("Дядя Степа"));
            Assert.That(MoleNames.Clean(" \n<> "), Is.Null); Assert.That(MoleNames.Clean(null), Is.Null);
            Gang.Rename("bur", "Кувалда"); Assert.That(Gang.NameOf("bur"), Is.EqualTo("Кувалда"));
            Gang.Rename("bur", " "); Assert.That(Gang.NameOf("bur"), Is.EqualTo("Бур"));
        }

        [Test]
        public void AFightIsBookedOnce()
        {
            var day = Campaign.Days[2];
            var p = Gang.Settle(Victory, day, 3, Everybody, 4);
            Assert.That(p.Total, Is.EqualTo(100 + 25 + 20 + 100 + 100), "two new stars and the first victory of the day"); Assert.That(Gang.Coins, Is.EqualTo(p.Total));
            Assert.That(Gang.Xp("nyuh"), Is.EqualTo(40)); Assert.That(Gang.Xp("kopusha"), Is.EqualTo(25)); Assert.That(Gang.Xp("bur"), Is.EqualTo(30));
            Assert.That(Gang.Run("nyuh"), Is.EqualTo(1)); Assert.That(Gang.Run("kopusha"), Is.Zero); Assert.That(Gang.Sunk, Is.EqualTo(4));
            Progress.Reset();       // the stars are gone, the wages for them are not paid twice
            Assert.That(Gang.Settle(Victory, day, 3, Everybody, 0).Total, Is.EqualTo(145)); Assert.That(Gang.Settle(Victory, day, 7, Everybody, 0).Total, Is.EqualTo(195));
        }

        [Test]
        public void OldStarsArePaidForOnce()
        {
            Progress.Set(1, 7); Progress.Set(2, 1);
            Assert.That(Gang.Found(), Is.EqualTo(200)); Assert.That(Gang.Found(), Is.Zero); Assert.That(Gang.Coins, Is.EqualTo(200));
            Assert.That(Gang.OldWages(), Is.EqualTo(200)); Assert.That(Gang.OldWages(), Is.Zero);
            Assert.That(Gang.Settle(Victory, Campaign.Days[0], 7, Everybody, 0).Lines.Any(l => l.what.StartsWith("Новых")), Is.False);
        }

        [Test]
        public void HatsAreBoughtAndWorn()
        {
            Gang.Set(450); var pot = Hats.Find("pot"); var cone = Hats.Find("cone");
            Gang.Wear("nyuh", "pot"); Assert.That(Gang.HatOf("nyuh"), Is.Null, "not bought yet");
            Assert.That(Gang.Buy(cone), Is.False); Assert.That(Gang.Buy(pot), Is.True); Assert.That(Gang.Buy(pot), Is.False); Assert.That(Gang.Coins, Is.EqualTo(250));
            Gang.Wear("nyuh", "pot"); Gang.Wear("bur", "pot");
            Assert.That(Gang.HatOf("nyuh"), Is.EqualTo("pot")); Assert.That(Gang.HatOf("bur"), Is.EqualTo("pot"), "one hat fits them all"); Assert.That(Gang.HatOf("lopuh"), Is.Null);
            Gang.Wear("nyuh", null); Assert.That(Gang.HatOf("nyuh"), Is.Null);
        }

        [Test]
        public void TheFishIsEarned()
        {
            var fish = Hats.Find("fish"); Gang.Set(99999, 8);
            Assert.That(Gang.Buy(fish), Is.False, "not for sale");
            Assert.That(Gang.Settle(Victory, null, 0, Everybody, 1).Gift, Is.Null);
            Assert.That(Gang.Settle(Victory, null, 0, Everybody, 1).Gift, Is.SameAs(fish)); Assert.That(Gang.Has("fish"), Is.True);
            Assert.That(Gang.Settle(Victory, null, 0, Everybody, 1).Gift, Is.Null);
        }

        [Test]
        public void EveryHatIsDrawn()
        {
            Assert.That(Hats.All.Select(h => h.Id).Distinct().Count(), Is.EqualTo(Hats.All.Length));
            foreach (var h in Hats.All) { Assert.That(Comic.Get("hat_" + h.Id).Sprite, Is.Not.Null, h.Id); Assert.That(h.Price > 0 != h.Drown > 0, h.Id); }
            foreach (var w in Gang.Heroes) { Assert.That(Comic.Get("face_" + w + "_bare").Sprite, Is.Not.Null); Assert.That(Comic.Get(w + "_hat").Sprite, Is.Not.Null); }
        }
    }
}
