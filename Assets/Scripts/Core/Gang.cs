using System;
using System.Collections.Generic;
using System.Text;

namespace Krotoboom.Core
{
    /// <summary>What a mole of the player's gang is called for its experience. A rank is never taken away.</summary>
    public static class Ranks
    {
        public static readonly string[] Names = { "Салага", "Копатель", "Подрывник", "Бывалый", "Сорвиголова", "Гроза тоннелей", "Кротовый барон", "Легенда" };
        public static readonly int[] Need = { 0, 25, 75, 175, 350, 600, 1000, 1600 };

        public static int Of(int xp) { int r = 0; while (r + 1 < Need.Length && xp >= Need[r + 1]) r++; return r; }
        public static string Name(int xp) => Names[Of(xp)];
        /// <summary>How far it is on the way to the next rank, 0..1; 1 with the highest one.</summary>
        public static float Share(int xp) { int r = Of(xp); return r + 1 >= Need.Length ? 1 : (float)(xp - Need[r]) / (Need[r + 1] - Need[r]); }
    }

    /// <summary>A hat from the shop. It changes nothing but the looks.</summary>
    public sealed class Hat
    {
        /// <summary>Its picture is "hat_" and this.</summary>
        public string Id, Name;
        public int Price;
        /// <summary>Not for sale: given to whoever has drowned so many enemies.</summary>
        public int Drown;
    }

    public static class Hats
    {
        public static readonly Hat[] All =
        {
            new Hat { Id = "pot", Name = "Кастрюля", Price = 200 }, new Hat { Id = "paper", Name = "Вчерашняя газета", Price = 200 },
            new Hat { Id = "bucket", Name = "Мятое ведро", Price = 200 }, new Hat { Id = "lamp", Name = "Шахтёрская каска", Price = 200 },
            new Hat { Id = "cone", Name = "Дорожный конус", Price = 500 }, new Hat { Id = "nest", Name = "Гнездо с жильцами", Price = 500 },
            new Hat { Id = "cactus", Name = "Кактус в горшке", Price = 500 }, new Hat { Id = "tophat", Name = "Простреленный цилиндр", Price = 500 },
            new Hat { Id = "viking", Name = "Рогатый шлем", Price = 1200 }, new Hat { Id = "tricorn", Name = "Капитанская треуголка", Price = 1200 },
            new Hat { Id = "jester", Name = "Карнавальный колпак", Price = 1200 }, new Hat { Id = "crown", Name = "Корона из гильз", Price = 3000 },
            new Hat { Id = "fish", Name = "Рыба", Drown = 10 },
        };
        public static Hat Find(string id) => Array.Find(All, h => h.Id == id);

        /// <summary>The hats are drawn on Копуша: how much each head has to shift them (mole units) and how much bigger they are on it.</summary>
        public static (float x, float y, float k) Fit(string who) => who == "bur" ? (4, -3, 1.03f) : (0, 0, 1);
    }

    /// <summary>What the paymaster wants to know about a fight.</summary>
    public struct FightFacts
    {
        public bool VsBot, Won;
        /// <summary>A day of the campaign that had been won before.</summary>
        public bool Repeat;
        /// <summary>The first victory of the calendar day.</summary>
        public bool FirstToday;
        public int Turns, Wrecked, Alive, NewStars;
    }

    /// <summary>Coins and experience for a fight.</summary>
    public static class Wages
    {
        public const int Win = 100, Again = 60, Loss = 40, MostBlocks = 40, PerMole = 10, PerStar = 50, Daily = 100;
        /// <summary>Whoever gives up before this turn is not paid.</summary>
        public const int LeastTurns = 4;

        public static List<(string what, int coins)> Pay(in FightFacts f)
        {
            var l = new List<(string, int)>();
            if (Idle(f)) { l.Add(("Бой вышел слишком коротким", 0)); return l; }
            if (!f.VsBot) { l.Add(("Бой вдвоём", Loss)); return l; }
            l.Add(f.Won ? f.Repeat ? ("Повторная победа", Again) : ("Победа", Win) : ("За старание", Loss));
            if (f.Wrecked > 0) l.Add(($"Разрушено блоков: {f.Wrecked}", Math.Min(MostBlocks, f.Wrecked)));
            if (!f.Won) return l;
            if (f.Alive > 0) l.Add(($"Целых кротов: {f.Alive}", PerMole * f.Alive));
            if (f.NewStars > 0) l.Add(($"Новых звёзд: {f.NewStars}", PerStar * f.NewStars));
            if (f.FirstToday) l.Add(("Первая победа за день", Daily));
            return l;
        }

        static bool Idle(in FightFacts f) => f.Turns < LeastTurns && (!f.Won || !f.VsBot);

        public static int Xp(in FightFacts f, bool alive, int beaten) => !f.VsBot || Idle(f) ? 0 : 10 + (f.Won ? 10 : 0) + 5 * beaten + (f.Won && alive ? 10 : 0);
    }

    public static class MoleNames
    {
        public const int Longest = 10;

        /// <summary>A name the way it can be shown: one line, no signs that mean something to the text on the screen. Null if nothing is left of it.</summary>
        public static string Clean(string s)
        {
            if (s == null) return null;
            var b = new StringBuilder();
            foreach (char c in s.Trim())
            {
                if (b.Length >= Longest) break;
                if (char.IsLetterOrDigit(c) || c is '-' or '.' or '!') b.Append(c);
                else if (char.IsWhiteSpace(c) && b.Length > 0 && b[b.Length - 1] != ' ') b.Append(' ');
            }
            string r = b.ToString().Trim();
            return r.Length == 0 ? null : r;
        }
    }
}
