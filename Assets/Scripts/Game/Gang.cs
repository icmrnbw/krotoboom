using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Krotoboom.Game
{
    /// <summary>What a fight brought the gang, for the results.</summary>
    public sealed class Payday
    {
        public sealed class Row { public string Who; public int Before, After, Run; }
        public List<(string what, int coins)> Lines;
        public int Total;
        public readonly List<Row> Moles = new List<Row>();
        /// <summary>A hat that is not for sale and has just been earned.</summary>
        public Hat Gift;
    }

    /// <summary>The player's own gang: coins, hats, names, experience. Kept between launches on this phone only.</summary>
    public static class Gang
    {
        public static readonly string[] Heroes = { "nyuh", "kopusha", "bur" };
        static readonly string[] Born = { "Нюх", "Копуша", "Бур" };
        static bool Mine(string who) => System.Array.IndexOf(Heroes, who) >= 0;

        public static int Coins { get => PlayerPrefs.GetInt("gang_coins", 0); private set => PlayerPrefs.SetInt("gang_coins", value); }
        public static int Sunk => PlayerPrefs.GetInt("gang_sunk", 0);
        public static int Xp(string who) => PlayerPrefs.GetInt("gang_xp_" + who, 0);
        /// <summary>Fights in a row it came out of alive.</summary>
        public static int Run(string who) => PlayerPrefs.GetInt("gang_run_" + who, 0);

        static string PaidKey(LevelDef l) => "gang_paid_" + (l.Key ?? "day" + l.Day);

        /// <summary>The first launch with a gang: stars won before it existed are paid for now. Returns the coins.</summary>
        public static int Found()
        {
            if (PlayerPrefs.GetInt("gang_born", 0) != 0) return 0;
            foreach (var l in Campaign.Days) PlayerPrefs.SetInt(PaidKey(l), Progress.Mask(l.Day));
            int back = Progress.Total * Wages.PerStar;
            Coins += back;
            PlayerPrefs.SetInt("gang_born", 1); PlayerPrefs.SetInt("gang_back", back); PlayerPrefs.Save();
            return back;
        }
        /// <summary>Coins for old stars the player has not been told about yet; told once.</summary>
        public static int OldWages() { int n = PlayerPrefs.GetInt("gang_back", 0); if (n > 0) { PlayerPrefs.DeleteKey("gang_back"); PlayerPrefs.Save(); } return n; }

        // ---------------- names ----------------

        public static string NameOf(string who)
        {
            int i = System.Array.IndexOf(Heroes, who);
            return i < 0 ? who : PlayerPrefs.GetString("gang_name_" + who, Born[i]);
        }
        /// <summary>Nothing left of the name = the one it was born with.</summary>
        public static void Rename(string who, string name)
        {
            name = MoleNames.Clean(name);
            if (name == null) PlayerPrefs.DeleteKey("gang_name_" + who); else PlayerPrefs.SetString("gang_name_" + who, name);
            PlayerPrefs.Save();
        }

        // ---------------- hats ----------------

        /// <summary>The hat from the shop this mole wears, null = its own.</summary>
        public static string HatOf(string who)
        {
            if (!Mine(who)) return null;
            string id = PlayerPrefs.GetString("gang_hat_" + who, "");
            return id != "" && Hats.Find(id) != null ? id : null;
        }
        public static bool Has(string hat) => hat == null || PlayerPrefs.GetInt("gang_has_" + hat, 0) != 0;
        public static void Wear(string who, string hat)
        {
            if (!Has(hat)) return;
            PlayerPrefs.SetString("gang_hat_" + who, hat ?? ""); PlayerPrefs.Save();
        }
        public static bool Buy(Hat h)
        {
            if (h.Price <= 0 || Has(h.Id) || Coins < h.Price) return false;
            Coins -= h.Price; PlayerPrefs.SetInt("gang_has_" + h.Id, 1); PlayerPrefs.Save();
            return true;
        }

        // ---------------- wages ----------------

        /// <param name="stars">Stars of this fight as a mask, 0 in a free match.</param>
        /// <param name="beaten">Enemies finished off by each of the gang; whoever is not in it was not in the fight.</param>
        public static Payday Settle(FightFacts f, LevelDef day, int stars, Dictionary<string, (bool alive, int beaten)> team, int drowned)
        {
            Found();
            if (day != null)
            {
                int paid = PlayerPrefs.GetInt(PaidKey(day), 0), fresh = stars & ~paid;
                f.NewStars = (fresh & 1) + (fresh >> 1 & 1) + (fresh >> 2 & 1);
                PlayerPrefs.SetInt(PaidKey(day), paid | stars);
            }
            string today = System.DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
            f.FirstToday = f.VsBot && f.Won && PlayerPrefs.GetString("gang_day", "") != today;
            if (f.FirstToday) PlayerPrefs.SetString("gang_day", today);

            var p = new Payday { Lines = Wages.Pay(f) };
            foreach (var l in p.Lines) p.Total += l.coins;
            Coins += p.Total;
            foreach (var who in Heroes)
            {
                if (!team.TryGetValue(who, out var t)) continue;
                int xp = Xp(who), more = Wages.Xp(f, t.alive, t.beaten);
                if (f.VsBot) PlayerPrefs.SetInt("gang_run_" + who, t.alive ? Run(who) + 1 : 0);
                PlayerPrefs.SetInt("gang_xp_" + who, xp + more);
                p.Moles.Add(new Payday.Row { Who = who, Before = xp, After = xp + more, Run = Run(who) });
            }
            if (f.VsBot && drowned > 0)
            {
                PlayerPrefs.SetInt("gang_sunk", Sunk + drowned);
                foreach (var h in Hats.All) if (h.Drown > 0 && Sunk >= h.Drown && !Has(h.Id)) { PlayerPrefs.SetInt("gang_has_" + h.Id, 1); p.Gift = h; }
            }
            PlayerPrefs.Save();
            return p;
        }

        // ---------------- for tests and pictures ----------------

        static IEnumerable<string> Keys()
        {
            foreach (var k in new[] { "coins", "sunk", "born", "back", "day" }) yield return "gang_" + k;
            foreach (var w in Heroes) foreach (var k in new[] { "xp_", "run_", "name_", "hat_" }) yield return "gang_" + k + w;
            foreach (var h in Hats.All) yield return "gang_has_" + h.Id;
            foreach (var l in Campaign.Days) yield return PaidKey(l);
        }
        public static void Forget() { foreach (var k in Keys()) PlayerPrefs.DeleteKey(k); }
        public static void Set(int coins, int sunk = 0) { PlayerPrefs.SetInt("gang_born", 1); Coins = coins; PlayerPrefs.SetInt("gang_sunk", sunk); }
        public static void Set(string who, int xp, int run) { PlayerPrefs.SetInt("gang_xp_" + who, xp); PlayerPrefs.SetInt("gang_run_" + who, run); }
        public static void Give(string hat) => PlayerPrefs.SetInt("gang_has_" + hat, 1);
    }

    /// <summary>The face of a mole on the interface, in the hat it wears.</summary>
    public sealed class Portrait
    {
        readonly Image _face, _hat;
        readonly Vector2 _box;
        readonly RectTransform _root;
        public RectTransform Root => _root;

        public Portrait(Transform parent, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            _box = box; _root = Ui.Node(parent, "Portrait", anchor, pos, box);
            _face = Ui.Pic(_root, "face_nyuh", Ui.Mid, Vector2.zero, box); _hat = Ui.Pic(_root, "hat_pot", Ui.Mid, Vector2.zero, box);
        }

        public void Show(string who)
        {
            string hat = Gang.HatOf(who);
            var whole = Comic.Get("face_" + who);
            _hat.gameObject.SetActive(hat != null);
            float q = Mathf.Min(_box.x / whole.Rect.width, _box.y / whole.Rect.height);     // interface units for a pixel of the face
            var mid = (whole.Pivot - whole.Rect.size * .5f) * q;                            // the point (8, 75) of the mole, see cast.face
            Put(_face, hat == null ? whole : Comic.Get("face_" + who + "_bare"), mid, q);
            if (hat == null) return;
            var fit = Hats.Fit(who); var joint = MoleView.Body(who).Hat; var spr = Comic.Get("hat_" + hat);
            float unit = 2.6f * q;
            Put(_hat, spr, mid + new Vector2(joint.X + fit.x - 8, joint.Y + fit.y - 75) * unit, unit / spr.Ppu * fit.k);
        }

        static void Put(Image i, Spr s, Vector2 at, float k)
        {
            i.sprite = s.Sprite; var rt = i.rectTransform;
            rt.pivot = new Vector2(s.Pivot.x / s.Rect.width, s.Pivot.y / s.Rect.height); rt.sizeDelta = s.Rect.size * k; rt.anchoredPosition = at;
        }
    }
}
