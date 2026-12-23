using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Krotoboom.Game
{
    /// <summary>How a match ended.</summary>
    public sealed class MatchResult
    {
        public int Winner, Turns, Lost, Best;
        public bool VsBot;
        public LevelDef Level;
        public readonly bool[] Star = new bool[3];
    }

    /// <summary>Stars earned in the campaign, kept between launches. Every star is a goal of its own and stays once it is won.</summary>
    public static class Progress
    {
        static string Key(int day) => "day" + day;
        public static int Mask(int day) => PlayerPrefs.GetInt(Key(day), 0);
        public static int Stars(int day) { int m = Mask(day); return (m & 1) + (m >> 1 & 1) + (m >> 2 & 1); }
        public static bool Won(int day) => (Mask(day) & 1) != 0;
        public static bool Open(int day) => day <= 1 || Won(day - 1);
        public static int Total { get { int n = 0; foreach (var l in Campaign.Days) n += Stars(l.Day); return n; } }

        public static int Save(int day, bool[] star)
        {
            int m = Mask(day);
            for (int i = 0; i < 3; i++) if (star[i]) m |= 1 << i;
            PlayerPrefs.SetInt(Key(day), m); PlayerPrefs.Save();
            return m;
        }
    }

    /// <summary>Big moles that stand in front of everything on the menu screens and go about their habits.</summary>
    public sealed class Stage
    {
        sealed class Actor { public MoleView V; public float X, Y; public int Face; public bool Dance; }
        const float K = 4.7f;
        readonly Transform _root;
        readonly Vfx _fx;
        readonly SpriteMesh _floor;
        readonly Spr _white = Comic.Get("white");
        readonly List<Actor> _cast = new List<Actor>();
        /// <summary>Height of the black strip they stand on, interface units from the bottom; 0 = none.</summary>
        public float Strip = 96;
        /// <summary>How dark everything behind them is.</summary>
        public float Dim;

        public Stage(Transform parent)
        {
            _root = new GameObject("Stage").transform; _root.SetParent(parent, false);
            _floor = new SpriteMesh("Strip", _root, Comic.Mat("fx"), 199);
            _fx = new Vfx(_root, 200 - Order.FxBack);
        }

        public void Clear() { foreach (var a in _cast) a.V.Destroy(); _cast.Clear(); _fx.Clear(); }
        public bool Empty => _cast.Count == 0;

        /// <param name="x">From the middle of the screen, in interface units.</param>
        public MoleView Add(string who, float x, float y, int face, bool dance = false)
        {
            var v = new MoleView(who, _root, 201 + _cast.Count, who.GetHashCode() & 1023, face);
            _cast.Add(new Actor { V = v, X = x / K, Y = y / K, Face = face, Dance = dance });
            return v;
        }

        public void Show(bool on) { if (_root.gameObject.activeSelf != on) _root.gameObject.SetActive(on); }

        public void Update(float dt, Camera cam)
        {
            if (!_root.gameObject.activeSelf) return;
            var p = cam.transform.position; float h = cam.orthographicSize, k = h / 540f * K, half = 540f / K;
            _root.position = new Vector3(p.x, p.y, 0); _root.localScale = new Vector3(k, k, 1);
            _floor.Clear();
            float w = half * cam.aspect + 20, top = -half + Strip / K;
            if (Dim > 0) Quad(-w, -half - 20, w, half + 20, new Color(.05f, .04f, .045f, Dim));
            if (Strip > 0)
            {
                Quad(-w, -half - 20, w, top + 2.2f, Comic.Ink); Quad(-w, top - .2f, w, top + .7f, Comic.Red);
            }
            _floor.Flush();
            foreach (var a in _cast)
            {
                var i = new MoleInput { X = a.X, Y = a.Y - half, Facing = a.Face, Grounded = true, Dance = a.Dance, Wind = -2 };
                a.V.Update(dt, ref i, null);
                Cues.Play(a.V, _fx, a.Face, false);
            }
            _fx.Update(dt);
        }

        void Quad(float x0, float y0, float x1, float y1, Color c)
        {
            _floor.Triangle(_white, new Vector2(x0, y0), new Vector2(x1, y1), new Vector2(x1, y0), c); _floor.Triangle(_white, new Vector2(x0, y0), new Vector2(x0, y1), new Vector2(x1, y1), c);
        }
    }

    public enum MenuAct { None, Campaign, VsBot, HotSeat, Settings, Home, Play, Again, Next, Levels }

    /// <summary>The screens around the match: title, the days of the campaign, the card of a day and the results.</summary>
    public sealed class Menu
    {
        readonly Hud _hud;
        readonly RectTransform _main, _days, _card, _result;
        Btn _campaign, _bot, _hot, _settings, _daysBack, _cardGo, _cardBack, _again, _next, _home;
        public Stage Stage;
        /// <summary>The day whose card is open.</summary>
        public LevelDef Picked;
        float _t;

        public Menu(Hud hud)
        {
            _hud = hud;
            _main = Ui.Fill(hud.Menus, "Main"); _days = Ui.Fill(hud.Menus, "Days"); _card = Ui.Fill(hud.Menus, "Day card"); _result = Ui.Fill(hud.Menus, "Result");
            BuildMain(); BuildDays(); BuildCard(); BuildResult();
            Hide();
        }

        public bool Open => _main.gameObject.activeSelf || _days.gameObject.activeSelf || _result.gameObject.activeSelf;

        public void Hide()
        {
            _main.gameObject.SetActive(false); _days.gameObject.SetActive(false); _card.gameObject.SetActive(false); _result.gameObject.SetActive(false);
            Stage?.Show(false);
        }

        // ---------------- title ----------------

        RectTransform _logo; Text _total;
        void BuildMain()
        {
            _logo = Ui.Pic(_main, "logo", new Vector2(.5f, 1), new Vector2(0, -232), new Vector2(1010, 400)).rectTransform;
            _campaign = Ui.Button(_main, Ui.Mid, new Vector2(0, -8), new Vector2(560, 150), "КАМПАНИЯ", 62, plate: "plate_red");
            _campaign.Label.font = Comic.Black; _campaign.Label.rectTransform.anchoredPosition = new Vector2(0, 16);
            _total = Ui.Label(_campaign.Rt, "", 27, new Vector2(.5f, 0), new Vector2(0, 34), new Vector2(500, 40), Comic.Yellow);
            _bot = Ui.Button(_main, Ui.Mid, new Vector2(-146, -152), new Vector2(268, 112), "Против бота", 34);
            _hot = Ui.Button(_main, Ui.Mid, new Vector2(146, -152), new Vector2(268, 112), "Вдвоём", 34);
            _settings = Ui.Button(_main, new Vector2(1, 1), new Vector2(-92, -86), new Vector2(112, 104), icon: "ic_cog", iconSize: .6f);
        }

        public void ShowMain()
        {
            Hide(); _t = 0;
            _main.gameObject.SetActive(true);
            _total.text = $"звёзд: {Progress.Total} из {Campaign.Days.Length * 3}";
            float w = _hud.Root.rect.width * .5f, d = Mathf.Min(250, (w - 330) / 3.2f);
            Stage.Clear(); Stage.Strip = 96; Stage.Dim = 0; Stage.Show(true);
            Stage.Add("bur", -w + d * 1.75f, 84, 1); Stage.Add("kopusha", -w + d * .72f, 78, 1); Stage.Add("nyuh", -w + d * 2.75f, 74, 1);
            Stage.Add("hvost", w - d * 1.75f, 84, -1); Stage.Add("yamka", w - d * .72f, 78, -1); Stage.Add("lopuh", w - d * 2.75f, 74, -1);
        }

        // ---------------- the days ----------------

        sealed class Cell { public Btn B; public Text Number, Name; public Image Lock; public readonly Image[] Star = new Image[3]; public LevelDef Level; }
        readonly List<Cell> _cells = new List<Cell>();
        Text _daysTotal;

        void BuildDays()
        {
            Ui.Cover(_days, "Paper", new Color(.075f, .05f, .05f, .80f));
            Ui.Label(_days, "ДНИ КАРНАВАЛА", 76, new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(1200, 100), Comic.Yellow, TextAnchor.MiddleCenter, true, 4);
            _daysBack = Ui.Button(_days, new Vector2(0, 1), new Vector2(98, -92), new Vector2(124, 108), icon: "ic_left", iconSize: .5f);
            Ui.Pic(_days, "ic_star1", new Vector2(1, 1), new Vector2(-232, -88), new Vector2(76, 76));
            _daysTotal = Ui.Label(_days, "", 44, new Vector2(1, 1), new Vector2(-116, -92), new Vector2(160, 60), Comic.Cream, TextAnchor.MiddleCenter, true);
            const int cols = 5; const float w = 300, h = 262, gx = 24, gy = 22;
            for (int i = 0; i < Campaign.Days.Length; i++)
            {
                int c = i % cols, r = i / cols;
                var cell = new Cell { Level = Campaign.Days[i] };
                cell.B = Ui.Button(_days, Ui.Mid, new Vector2((c - (cols - 1) * .5f) * (w + gx), 210 - r * (h + gy)), new Vector2(w, h));
                cell.Number = Ui.Label(cell.B.Rt, (i + 1).ToString(), 116, Ui.Mid, new Vector2(0, 42), new Vector2(w, 130), Comic.Cream, TextAnchor.MiddleCenter, true);
                cell.Name = Ui.Fit(Ui.Label(cell.B.Rt, cell.Level.Title, 27, Ui.Mid, new Vector2(0, -38), new Vector2(w - 34, 40), Comic.Bone), 16);
                cell.Lock = Ui.Pic(cell.B.Rt, "ic_lock", Ui.Mid, new Vector2(0, 40), new Vector2(110, 110));
                for (int s = 0; s < 3; s++) cell.Star[s] = Ui.Pic(cell.B.Rt, "ic_star0", Ui.Mid, new Vector2((s - 1) * 66, -88 + (s == 1 ? -4 : 2)), new Vector2(62, 62));
                _cells.Add(cell);
            }
        }

        public void ShowDays()
        {
            Hide(); _t = 0;
            _days.gameObject.SetActive(true);
            _daysTotal.text = $"{Progress.Total}/{Campaign.Days.Length * 3}";
            bool next = false;
            foreach (var c in _cells)
            {
                bool open = Progress.Open(c.Level.Day), won = Progress.Won(c.Level.Day), now = open && !won && !next;
                if (now) next = true;
                c.B.Plate.sprite = Comic.Get(now ? "plate_red" : open ? "plate" : "plate_dim").Sprite;
                c.Number.enabled = open; c.Lock.enabled = !open;
                c.Name.color = open ? Comic.Bone : Comic.Hex("776a5c");
                int m = Progress.Mask(c.Level.Day), n = Progress.Stars(c.Level.Day);
                for (int s = 0; s < 3; s++) { c.Star[s].enabled = open; c.Star[s].sprite = Comic.Get(s < n ? "ic_star1" : "ic_star0").Sprite; }
            }
        }

        // ---------------- the card of a day ----------------

        Text _cardDay, _cardTitle, _cardStory; readonly Text[] _goal = new Text[3]; readonly Image[] _goalStar = new Image[3];

        void BuildCard()
        {
            Ui.Cover(_card, "Dim", new Color(.05f, .04f, .045f, .74f));
            var c = Ui.Pic(_card, "plate", Ui.Mid, new Vector2(0, 0), new Vector2(1120, 860)).rectTransform;
            _cardDay = Ui.Label(c, "", 40, new Vector2(.5f, 1), new Vector2(0, -66), new Vector2(900, 60), Comic.Bone);
            _cardTitle = Ui.Label(c, "", 82, new Vector2(.5f, 1), new Vector2(0, -146), new Vector2(1060, 100), Comic.Yellow, TextAnchor.MiddleCenter, true);
            _cardStory = Ui.Label(c, "", 34, new Vector2(.5f, 1), new Vector2(0, -268), new Vector2(940, 130), Comic.Cream);
            _cardStory.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int i = 0; i < 3; i++)
            {
                _goalStar[i] = Ui.Pic(c, "ic_star0", new Vector2(0, 1), new Vector2(190, -404 - i * 88), new Vector2(76, 76));
                _goal[i] = Ui.Label(c, "", 37, new Vector2(0, 1), new Vector2(256, -406 - i * 88), new Vector2(760, 70), Comic.Cream, TextAnchor.MiddleLeft, pivot: new Vector2(0, .5f));
            }
            _cardBack = Ui.Button(c, new Vector2(.5f, 0), new Vector2(-270, 92), new Vector2(280, 112), "Назад", 38, plate: "plate_dim");
            _cardGo = Ui.Button(c, new Vector2(.5f, 0), new Vector2(150, 92), new Vector2(500, 124), "В БОЙ!", 58, plate: "plate_red"); _cardGo.Label.font = Comic.Black;
        }

        public static string[] Goals(LevelDef l) => new[]
        {
            "Победить",
            l.MayLoseOne ? "Потерять не больше одного крота" : "Никого не потерять",
            $"Уложиться в {l.Turns} {Plural(l.Turns, "ход", "хода", "ходов")}",
        };
        public static string Plural(int n, string one, string few, string many)
        {
            int a = n % 100, b = n % 10;
            return a >= 11 && a <= 14 ? many : b == 1 ? one : b >= 2 && b <= 4 ? few : many;
        }

        public void ShowCard(LevelDef l)
        {
            Picked = l; _t = 0;
            _card.gameObject.SetActive(true);
            _cardDay.text = $"ДЕНЬ {l.Day}"; _cardTitle.text = l.Title.ToUpper(); _cardStory.text = l.Story;
            var g = Goals(l); int m = Progress.Mask(l.Day);
            for (int i = 0; i < 3; i++) { _goal[i].text = g[i]; _goalStar[i].sprite = Comic.Get((m >> i & 1) != 0 ? "ic_star1" : "ic_star0").Sprite; }
        }

        // ---------------- results ----------------

        Text _resTitle, _resSub; readonly Image[] _resStar = new Image[3]; readonly Text[] _resGoal = new Text[3]; RectTransform _resBox;
        MatchResult _res; int _popped;

        void BuildResult()
        {
            _resBox = Ui.Pic(_result, "plate", Ui.Mid, new Vector2(0, 0), new Vector2(980, 820)).rectTransform;
            _resTitle = Ui.Label(_resBox, "", 88, new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(940, 110), Comic.Yellow, TextAnchor.MiddleCenter, true);
            _resSub = Ui.Label(_resBox, "", 34, new Vector2(.5f, 1), new Vector2(0, -170), new Vector2(900, 60), Comic.Bone);
            for (int i = 0; i < 3; i++)
            {
                _resStar[i] = Ui.Pic(_resBox, "ic_star0", new Vector2(.5f, 1), new Vector2((i - 1) * 250, -306 + (i == 1 ? 14 : 0)), new Vector2(i == 1 ? 214 : 184, i == 1 ? 214 : 184));
                _resGoal[i] = Ui.Fit(Ui.Label(_resBox, "", 27, new Vector2(.5f, 1), new Vector2((i - 1) * 290, -462), new Vector2(270, 90), Comic.Cream), 18);
            }
            _home = Ui.Button(_resBox, new Vector2(.5f, 0), new Vector2(-318, 108), new Vector2(150, 136), icon: "ic_home", iconSize: .58f, plate: "plate_dim");
            _again = Ui.Button(_resBox, new Vector2(.5f, 0), new Vector2(-146, 108), new Vector2(170, 136), icon: "ic_again", iconSize: .58f, plate: "plate_dim");
            _next = Ui.Button(_resBox, new Vector2(.5f, 0), new Vector2(170, 108), new Vector2(430, 136), "Дальше", 50, plate: "plate_red");
        }

        public void ShowResult(MatchResult r)
        {
            Hide(); _t = 0; _res = r; _popped = 0;
            _result.gameObject.SetActive(true);
            bool level = r.Level != null, won = r.Winner == 0;
            _resTitle.text = r.Winner < 0 ? "НИЧЬЯ" : level || r.VsBot ? won ? "ПОБЕДА!" : "РАЗГРОМ" : won ? "ПОБЕДИЛИ КРАСНЫЕ" : "ПОБЕДИЛИ СИНИЕ";
            _resTitle.fontSize = r.Winner >= 0 && !level && !r.VsBot ? 66 : 88;
            _resTitle.color = r.Winner < 0 ? Comic.Cream : won || !level && !r.VsBot ? Comic.Yellow : Comic.Hex("ff6a4a");
            _resSub.text = level ? $"День {r.Level.Day}. {r.Level.Title}" : $"Ходов сыграно: {r.Turns}";
            for (int i = 0; i < 3; i++)
            {
                _resStar[i].gameObject.SetActive(level); _resGoal[i].gameObject.SetActive(level);
                _resStar[i].sprite = Comic.Get("ic_star0").Sprite; _resStar[i].rectTransform.localScale = Vector3.one;
                if (level) { _resGoal[i].text = Goals(r.Level)[i]; _resGoal[i].color = r.Star[i] ? Comic.Cream : Comic.Hex("8b7f70"); }
            }
            _resBox.sizeDelta = new Vector2(980, level ? 820 : 470);
            bool more = level && won && r.Level.Day < Campaign.Days.Length;
            _next.Label.text = level ? more ? "Дальше" : "К дням" : "Ещё раз";
            _again.Show(level);
            float w = _hud.Root.rect.width * .5f, x = Mathf.Min(w - 170, 490 + (w - 490) * .46f);
            Stage.Clear(); Stage.Strip = 96; Stage.Dim = .5f; Stage.Show(true);
            if (r.Winner >= 0)
                for (int i = 0; i < 3; i++)
                {
                    bool left = i % 2 == 0;
                    if (w < 900 && i == 2) break;
                    Stage.Add(MoleRig.Names[r.Winner * 3 + i], (left ? -1 : 1) * (i == 2 ? x + 175 : x), 78 + (i == 2 ? 26 : 0), left ? 1 : -1, true);
                }
        }

        // ---------------- touches and frames ----------------

        public MenuAct Tap(Vector2 p)
        {
            if (_card.gameObject.activeSelf) { if (_cardGo.Tap(p)) return MenuAct.Play; if (_cardBack.Tap(p)) { _card.gameObject.SetActive(false); Sound.Ui("click"); } return MenuAct.None; }
            if (_days.gameObject.activeSelf)
            {
                if (_daysBack.Tap(p)) return MenuAct.Home;
                foreach (var c in _cells)
                    if (c.B.Tap(p)) { if (Progress.Open(c.Level.Day)) { ShowCard(c.Level); Sound.Ui("pop"); } else Sound.Ui("deny"); break; }
                return MenuAct.None;
            }
            if (_result.gameObject.activeSelf)
            {
                if (_home.Tap(p)) return MenuAct.Home;
                if (_res.Level != null && _again.Tap(p)) return MenuAct.Again;
                if (_next.Tap(p)) return _res.Level == null ? MenuAct.Again : _res.Winner == 0 && _res.Level.Day < Campaign.Days.Length ? MenuAct.Next : MenuAct.Levels;
                return MenuAct.None;
            }
            if (_main.gameObject.activeSelf)
            {
                if (_campaign.Tap(p)) return MenuAct.Campaign;
                if (_bot.Tap(p)) return MenuAct.VsBot;
                if (_hot.Tap(p)) return MenuAct.HotSeat;
                if (_settings.Tap(p)) return MenuAct.Settings;
            }
            return MenuAct.None;
        }

        /// <summary>The back key: closes the topmost screen. False if there is nothing to go back to.</summary>
        public bool Back()
        {
            if (_card.gameObject.activeSelf) { _card.gameObject.SetActive(false); return true; }
            return false;
        }
        public bool OnDays => _days.gameObject.activeSelf;
        public bool OnResult => _result.gameObject.activeSelf;

        static float Bounce(float t) => t <= 0 ? 0 : t < .16f ? Mathf.Lerp(.2f, 1.16f, t / .16f) : t < .28f ? Mathf.Lerp(1.16f, 1, (t - .16f) / .12f) : 1;

        public void Tick(float dt, Camera cam)
        {
            float un = Time.unscaledDeltaTime;
            _t += un;
            Stage?.Update(Mathf.Min(un, .05f), cam);
            if (_main.gameObject.activeSelf)
            {
                float s = Bounce(_t) * (1 + .012f * Mathf.Sin(_t * 2.1f));
                _logo.localScale = new Vector3(s, s, 1); _logo.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_t * 1.3f) * .8f);
            }
            if (_days.gameObject.activeSelf && !_card.gameObject.activeSelf)
                for (int i = 0; i < _cells.Count; i++) if (_t < 1.2f) { float s = Bounce(_t - i * .022f); _cells[i].B.Rt.localScale = new Vector3(s, s, 1); }
            if (_result.gameObject.activeSelf)
            {
                float s = Bounce(_t); _resBox.localScale = new Vector3(s, s, 1);
                if (_res.Level != null)
                    for (int i = 0; i < 3; i++)
                    {
                        float t = _t - .55f - i * .38f;
                        if (!_res.Star[i] || t < 0) continue;
                        if (_popped <= i) { _popped = i + 1; _resStar[i].sprite = Comic.Get("ic_star1").Sprite; Sound.Ui("star", 1, 1 + i * .122f); Sound.Vibrate(); }
                        float k = t < .12f ? Mathf.Lerp(2.1f, .88f, t / .12f) : t < .24f ? Mathf.Lerp(.88f, 1, (t - .12f) / .12f) : 1;
                        _resStar[i].rectTransform.localScale = new Vector3(k, k, 1);
                    }
            }
        }
    }
}
