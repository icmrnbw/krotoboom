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
        /// <summary>The first victory on this day: the next one opens.</summary>
        public bool First;
        /// <summary>The day of the campaign, null after a free match.</summary>
        public LevelDef Level;
        /// <summary>Where it was fought, null = the towers.</summary>
        public LevelDef Place;
        public readonly bool[] Star = new bool[3];
        /// <summary>What the gang has got for it, null = nobody is paid.</summary>
        public Payday Pay;
    }

    /// <summary>Stars earned in the campaign, kept between launches. Every star is a goal of its own and stays once it is won.</summary>
    public static class Progress
    {
        static string Key(int day) => Campaign.Days[day - 1].Key ?? "day" + day;
        public static int Mask(int day) => PlayerPrefs.GetInt(Key(day), 0);
        public static int Stars(int day) { int m = Mask(day); return (m & 1) + (m >> 1 & 1) + (m >> 2 & 1); }
        public static bool Won(int day) => (Mask(day) & 1) != 0;
        /// <summary>A day opens with the victory on the one before. One that has been won stays open, whatever has been put in front of it since.</summary>
        public static bool Open(int day) => day <= 1 || Won(day - 1) || Won(day);
        public static void Forget(int day) => PlayerPrefs.DeleteKey(Key(day));
        /// <summary>For tests and pictures: the stars of a day just so.</summary>
        public static void Set(int day, int mask) { if (mask == 0) Forget(day); else PlayerPrefs.SetInt(Key(day), mask); }
        public static int Total { get { int n = 0; foreach (var l in Campaign.Days) n += Stars(l.Day); return n; } }

        public static int Save(int day, bool[] star)
        {
            int m = Mask(day);
            for (int i = 0; i < 3; i++) if (star[i]) m |= 1 << i;
            PlayerPrefs.SetInt(Key(day), m); PlayerPrefs.Save();
            return m;
        }

        /// <summary>Forgets every star and lets the hand show again how to play.</summary>
        public static void Reset()
        {
            foreach (var l in Campaign.Days) Forget(l.Day);
            Coach.Forget(); PlayerPrefs.Save();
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
        /// <summary>They chat in speech clouds, clear of these boxes (interface units from the middle of the screen); null = they keep quiet.</summary>
        public Rect[] Chat;
        const float Cloud = .58f;       // size of the clouds
        readonly Talk _talk; public Talk Clouds => _talk;
        Actor _spoke, _next; float _chatT;

        public Stage(Transform parent)
        {
            _root = new GameObject("Stage").transform; _root.SetParent(parent, false);
            _floor = new SpriteMesh("Strip", _root, Comic.Mat("fx"), 199);
            _fx = new Vfx(_root, 200 - Order.FxBack);
            _paper = new SpriteMesh("Confetti", _root, Comic.Mat("fx"), 260);
            _talk = new Talk(_root, 240, System.Environment.TickCount) { OnStage = true };
        }

        public void Clear() { foreach (var a in _cast) a.V.Destroy(); _cast.Clear(); _fx.Clear(); _bits.Clear(); _paper.Clear(); _paper.Flush(); _talk.Clear(); Chat = null; _spoke = _next = null; _chatT = 2.2f; }

        // Scraps of coloured paper that sail down after a victory. Two cannons first, then a steady fall.
        struct Bit { public float X, Y, VX, VY, Turn, Spin, Flip, W, H; public Color32 C; }
        readonly List<Bit> _bits = new List<Bit>();
        readonly SpriteMesh _paper;
        static readonly Color32[] Papers = { Comic.Red, Comic.Yellow, Comic.Cream, Comic.Blue, Comic.Orange, Comic.Hex("4f9d69") };

        public void Confetti(int count)
        {
            for (int i = 0; i < count; i++)
            {
                bool shot = i % 5 < 3; float side = i % 2 == 0 ? -1 : 1;
                var b = new Bit
                {
                    Turn = Random.value * 360, Spin = Random.Range(-260f, 260f), Flip = Random.value * 6, W = Random.Range(2.2f, 3.8f), H = Random.Range(3.4f, 6.2f), C = Papers[i % Papers.Length],
                    X = shot ? side * 1000 : Random.Range(-1f, 1f) * 260, Y = shot ? 0 : 240 + Random.value * 420,
                };
                if (shot) { float a = Random.Range(48f, 82f) * Mathf.Deg2Rad, v = Random.Range(190f, 430f); b.VX = -side * Mathf.Cos(a) * v; b.VY = Mathf.Sin(a) * v; }
                _bits.Add(b);
            }
        }

        void TickPaper(float dt, float wide, float half)
        {
            if (_bits.Count == 0) return;
            _paper.Clear();
            for (int i = 0; i < _bits.Count; i++)
            {
                var b = _bits[i];
                if (Mathf.Abs(b.X) > 900) { b.X = Mathf.Sign(b.X) * (wide - 14); b.Y = -half + 14; }    // the cannons stand in the corners
                b.Flip += dt * 7; b.Turn += b.Spin * dt;
                float drag = Mathf.Exp(-dt * 1.5f);
                b.VX *= drag; b.VY = Mathf.Max(-34 - b.H * 2, b.VY * drag - 160 * dt);
                b.X += (b.VX + 14 * Mathf.Sin(b.Flip * .6f)) * dt; b.Y += b.VY * dt;
                if (b.Y < -half - 12) { b.Y = half + 10 + Random.value * 60; b.X = Random.Range(-wide, wide); b.VX = 0; }
                _bits[i] = b;
                float thin = Mathf.Max(.14f, Mathf.Abs(Mathf.Cos(b.Flip)));
                _paper.Add(_white, b.X, b.Y, b.Turn, b.W * thin + .9f, b.H + .9f, Comic.Ink);
                _paper.Add(_white, b.X, b.Y, b.Turn, b.W * thin, b.H, b.C);
            }
            _paper.Flush();
        }
        public bool Empty => _cast.Count == 0;

        /// <param name="x">From the middle of the screen, in interface units.</param>
        public MoleView Add(string who, float x, float y, int face, bool dance = false)
        {
            var v = new MoleView(who, _root, 201 + _cast.Count, who.GetHashCode() & 1023, face);
            _cast.Add(new Actor { V = v, X = x / K, Y = y / K, Face = face, Dance = dance });
            return v;
        }

        public void Show(bool on) { if (_root.gameObject.activeSelf != on) _root.gameObject.SetActive(on); }

        /// <param name="height">Height of the screen in interface units.</param>
        public void Update(float dt, Camera cam, float height)
        {
            if (!_root.gameObject.activeSelf) return;
            float mid = height * .5f;
            var p = cam.transform.position; float h = cam.orthographicSize, k = h / mid * K, half = mid / K;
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
                var says = _talk.Of(a.V); int face = says != null && says.T < says.End ? says.Side : a.Face;
                var i = new MoleInput { X = a.X, Y = a.Y - half, Facing = face, Grounded = true, Dance = a.Dance, Wind = -2 };
                if (says == null && _talk.Lines.Count > 0) { var to = _talk.Lines[0].V.At(10, 60) - new Vector2(a.X, a.Y - half + 40); to.Normalize(); i.LookX = to.x * face; i.LookY = to.y; i.LookW = .8f; }
                a.V.Update(dt, ref i, null);
                Cues.Play(a.V, _fx, face, false);
            }
            if (Chat != null) Chatter(dt, w - 20, half);
            _talk.Update(dt, Cloud, true);
            _fx.Update(dt);
            TickPaper(dt, w, half);
        }

        /// <summary>Now and then one of them says something, and mostly the next one has an answer to it.</summary>
        void Chatter(float dt, float w, float half)
        {
            if (_talk.Lines.Count > 0 || (_chatT -= dt) > 0) return;
            Actor who = null; int side = 1, n = Random.value < .55f ? 3 : 2; float top = float.MinValue;
            foreach (var a in _cast)
                for (int s = -1; s <= 1; s += 2)
                {
                    var r = Talk.Area(new Vector2(a.X, a.Y - half) + Talk.Mouth(a.V, s), s, n, Cloud); r = new Rect(r.position * K, r.size * K);
                    if (!a.V.Rig.Calm || r.xMin < -w * K + 12 || r.xMax > w * K - 12 || System.Array.Exists(Chat, b => b.Overlaps(r))) continue;
                    float v = Random.value + (a == _next ? 3 : a == _spoke ? -1 : 0);
                    if (v > top) { top = v; who = a; side = s; }
                }
            _chatT = .7f;
            if (who == null) return;
            bool answer = who == _next; _next = null; _spoke = who;
            _talk.Begin(who.V, side, n, answer && Random.value < .35f ? Mood.Hurt : Mood.Chat, answer && Random.value < .3f, true);
            if (Random.value < (answer ? .3f : .75f))
            {   // whoever stands nearest on the side he talks to
                float near = 1e9f; foreach (var a in _cast) { float d = Mathf.Abs(a.X - who.X) + ((a.X - who.X) * side < 0 ? 60 : 0); if (a != who && d < near) { near = d; _next = a; } }
                _chatT = .25f;
            }
            else _chatT = Random.Range(4f, 8f);
        }

        void Quad(float x0, float y0, float x1, float y1, Color c)
        {
            _floor.Triangle(_white, new Vector2(x0, y0), new Vector2(x1, y1), new Vector2(x1, y0), c); _floor.Triangle(_white, new Vector2(x0, y0), new Vector2(x0, y1), new Vector2(x1, y1), c);
        }
    }

    public enum MenuAct { None, Campaign, VsBot, HotSeat, Settings, Home, Play, Again, Next, Levels, Place, Quit, Gang }

    /// <summary>The screens around the match: title, the days of the campaign, the card of a day and the results.</summary>
    public sealed partial class Menu
    {
        readonly Hud _hud;
        readonly RectTransform _main, _days, _card, _result;
        Text _purse; Btn _band, _campaign, _bot, _hot, _settings, _daysBack, _cardGo, _cardBack, _again, _next, _home;
        public Stage Stage;
        /// <summary>The day whose card is open or the place chosen for a free match.</summary>
        public LevelDef Picked;
        float _t;

        public Menu(Hud hud)
        {
            _hud = hud;
            _main = Ui.Fill(hud.Menus, "Main"); _days = Ui.Fill(hud.Menus, "Days"); _card = Ui.Fill(hud.Menus, "Day card"); _result = Ui.Fill(hud.Menus, "Result");
            BuildMain(); BuildDays(); BuildCard(); BuildResult(); BuildPay(); BuildGang(); BuildToast();
            Hide();
        }

        public bool Open => _main.gameObject.activeSelf || _days.gameObject.activeSelf || _result.gameObject.activeSelf || OnGang;

        public void Hide()
        {
            _main.gameObject.SetActive(false); _days.gameObject.SetActive(false); _card.gameObject.SetActive(false); _result.gameObject.SetActive(false); _gang.gameObject.SetActive(false);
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
            _band = Ui.Button(_main, Ui.Mid, new Vector2(0, -274), new Vector2(560, 112), "Банда", 40); _band.Label.rectTransform.anchoredPosition = new Vector2(-120, 0);
            Ui.Pic(_band.Rt, "ic_coin", Ui.Mid, new Vector2(56, 0), new Vector2(54, 54));
            _purse = Ui.Label(_band.Rt, "", 38, Ui.Mid, new Vector2(94, 1), new Vector2(180, 60), Comic.Yellow, TextAnchor.MiddleLeft, pivot: new Vector2(0, .5f));
            _settings = Ui.Button(_main, new Vector2(1, 1), new Vector2(-92, -86), new Vector2(112, 104), icon: "ic_cog", iconSize: .6f);
        }

        public void ShowMain()
        {
            Hide(); _t = 0;
            _main.gameObject.SetActive(true);
            _total.text = $"звёзд: {Progress.Total} из {Campaign.Days.Length * 3}";
            _purse.text = Coins(Gang.Coins);
            Gather();
            int old = Gang.OldWages();
            if (old > 0) Toast($"За прежние звёзды банде выдали монеты: {old}", 6);
        }

        float _wide;    // the width of the screen everything has been laid out for: it changes when a phone is unfolded

        /// <summary>All six on the title screen.</summary>
        void Gather()
        {
            _wide = _hud.Root.rect.width; float w = _wide * .5f, d = Mathf.Min(250, (w - 330) / 3.2f);
            Stage.Clear(); Stage.Strip = 96; Stage.Dim = 0; Stage.Show(true);
            Stage.Add("bur", -w + d * 1.75f, 84, 1); Stage.Add("kopusha", -w + d * .72f, 78, 1); Stage.Add("nyuh", -w + d * 2.75f, 74, 1);
            Stage.Add("hvost", w - d * 1.75f, 84, -1); Stage.Add("yamka", w - d * .72f, 78, -1); Stage.Add("lopuh", w - d * 2.75f, 74, -1);
            Stage.Chat = new[] { new Rect(-290, -340, 580, 424), new Rect(-505, _hud.Root.rect.height * .5f - 425, 1010, 400) };      // the buttons and the title
        }

        // ---------------- the days: a page of a comic ----------------

        sealed class Cell { public Btn B; public RawImage Photo; public Image Frame, Lock, Badge, Bar; public Text Number, Name; public readonly Image[] Star = new Image[3]; public LevelDef Level; public float Tilt; }
        readonly List<Cell> _cells = new List<Cell>();
        Text _daysTotal, _daysTitle, _daysMode; Image _daysStar; Btn _dice, _nerve;
        /// <summary>The page serves to choose the place of a free match, against the computer or not.</summary>
        bool _free; public bool FreeBot { get; private set; }
        /// <summary>How many panels stand in each strip of the page.</summary>
        static readonly int[] Strips = { 6, 5, 5 };
        const float CellH = 284;

        void BuildDays()
        {
            Ui.Cover(_days, "Paper", new Color(.06f, .042f, .045f, .86f));
            _daysTitle = Ui.Label(_days, "", 76, new Vector2(.5f, 1), new Vector2(0, -78), new Vector2(1200, 100), Comic.Yellow, TextAnchor.MiddleCenter, true, 4);
            _daysBack = Ui.Button(_days, new Vector2(0, 1), new Vector2(98, -80), new Vector2(124, 104), icon: "ic_left", iconSize: .5f);
            _daysMode = Ui.Label(_days, "", 34, new Vector2(0, 1), new Vector2(186, -80), new Vector2(380, 60), Comic.Bone, TextAnchor.MiddleLeft, pivot: new Vector2(0, .5f));
            _nerve = Ui.Button(_days, new Vector2(0, 1), new Vector2(334, -80), new Vector2(300, 104), "", 34, plate: "plate_dim");
            _daysStar = Ui.Pic(_days, "ic_star1", new Vector2(1, 1), new Vector2(-232, -76), new Vector2(76, 76));
            _dice = Ui.Button(_days, new Vector2(1, 1), new Vector2(-196, -80), new Vector2(320, 104), "Наугад", 38); _dice.Label.rectTransform.anchoredPosition = new Vector2(42, 0);
            Ui.Pic(_dice.Rt, "ic_dice", new Vector2(0, .5f), new Vector2(66, 1), new Vector2(74, 74));
            _daysTotal = Ui.Label(_days, "", 44, new Vector2(1, 1), new Vector2(-116, -80), new Vector2(160, 60), Comic.Cream, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < Campaign.Days.Length; i++)
            {
                const float w = 334, h = CellH;     // the page gives them their places and widths
                var cell = new Cell { Level = Campaign.Days[i], Tilt = ((i * 7 + i / 5) % 5 - 2) * .28f };
                cell.B = Ui.Button(_days, Ui.Mid, Vector2.zero, new Vector2(w, h), plate: null);
                cell.B.Plate.color = Comic.Ink; cell.B.Rt.localRotation = Quaternion.Euler(0, 0, cell.Tilt);
                cell.Photo = Ui.Photo(cell.B.Rt, null, Ui.Mid, Vector2.zero, new Vector2(w - 14, h - 14));
                cell.Bar = Ui.Pic(cell.B.Rt, null, new Vector2(.5f, 0), new Vector2(0, 33), new Vector2(w - 16, 46), new Color(.05f, .04f, .045f, .84f));
                cell.Frame = Ui.Pic(cell.B.Rt, "frame", Ui.Mid, Vector2.zero, new Vector2(w, h));
                cell.Name = Ui.Fit(Ui.Label(cell.B.Rt, cell.Level.Title, 27, new Vector2(.5f, 0), new Vector2(0, 32), new Vector2(w - 44, 40), Comic.Cream), 16);
                cell.Badge = Ui.Pic(cell.B.Rt, "plate_bone", new Vector2(0, 1), new Vector2(43, -37), new Vector2(82, 66));
                cell.Number = Ui.Label(cell.Badge.rectTransform, (i + 1).ToString(), 43, Ui.Mid, new Vector2(0, 1), new Vector2(80, 60), Comic.Ink, TextAnchor.MiddleCenter, true);
                cell.Lock = Ui.Pic(cell.B.Rt, "ic_lock", Ui.Mid, new Vector2(0, 12), new Vector2(122, 122));
                for (int s = 0; s < 3; s++) cell.Star[s] = Ui.Pic(cell.B.Rt, "ic_star0", new Vector2(.5f, 0), new Vector2((s - 1) * 66, 78 + (s == 1 ? -4 : 2)), new Vector2(66, 66));
                _cells.Add(cell);
            }
        }

        /// <summary>Lays the panels out like the page of a comic: strips of the same height and length, some with more panels than others.</summary>
        void Lay()
        {
            const float gx = 20, gy = 16, h = CellH; _wide = _hud.Root.rect.width;
            float page = Mathf.Min(_days.rect.width - 150, 2104);
            for (int i = 0, r = 0, first = 0; i < _cells.Count; i++)
            {
                if (i - first == Strips[r]) { first = i; r++; }
                var c = _cells[i]; int n = Strips[r]; float w = (page - (n - 1) * gx) / n;
                c.B.Rt.anchoredPosition = new Vector2((i - first - (n - 1) * .5f) * (w + gx), 236 - r * (h + gy));
                c.B.Rt.sizeDelta = c.Frame.rectTransform.sizeDelta = new Vector2(w, h); c.Photo.rectTransform.sizeDelta = new Vector2(w - 14, h - 14);
                c.Bar.rectTransform.sizeDelta = new Vector2(w - 16, 46); c.Name.rectTransform.sizeDelta = new Vector2(w - 44, 40);
                if (c.Photo.texture == null) continue;
                // the picture fills its panel and loses what sticks out
                float q = (w - 14) / (h - 14) * c.Photo.texture.height / c.Photo.texture.width;
                c.Photo.uvRect = q < 1 ? new Rect((1 - q) * .5f, 0, q, 1) : new Rect(0, (1 - 1 / q) * .5f, 1, 1 / q);
            }
        }

        int _fresh; float _freshT;      // the day that has just been opened: its lock comes off before one's eyes
        LevelDef _now;

        /// <param name="fresh">The day that has just been won open, 0 = none; its card comes up by itself.</param>
        public void ShowDays(int fresh = 0) { _free = false; Page(fresh); }

        /// <summary>The same page for a free match: every place is open and there are no stars to win.</summary>
        public void ShowPlaces(bool bot) { _free = true; FreeBot = bot; Page(0); }

        void Page(int fresh)
        {
            Hide(); _t = 0; _now = null;
            _days.gameObject.SetActive(true);
            _daysTitle.text = _free ? "ГДЕ ВОЮЕМ?" : "ДНИ КАРНАВАЛА"; _daysTitle.fontSize = _free ? 64 : 76; _daysMode.text = _free && !FreeBot ? "Вдвоём" : ""; _nerve.Show(_free && FreeBot); NameNerve();
            _daysStar.enabled = _daysTotal.enabled = !_free; _dice.Show(_free);
            _daysTotal.text = $"{Progress.Total}/{Campaign.Days.Length * 3}";
            _fresh = fresh; _freshT = 0;
            foreach (var c in _cells)
            {
                int day = c.Level.Day;
                bool open = _free || Progress.Open(day);
                if (c.Photo.texture == null) { c.Photo.texture = Comic.Tex($"day{day:00}"); c.Photo.enabled = c.Photo.texture != null; }
                if (open && !_free && !Progress.Won(day) && _now == null) _now = c.Level;
                Dress(c, open && day != fresh);
            }
            Lay();
        }

        void NameNerve() => _nerve.Label.text = Settings.BotNerve switch { 0 => "Бот: добрый", 2 => "Бот: злой", _ => "Бот: обычный" };

        /// <summary>The day after a victory: opens before one's eyes if it was closed until now, else its card comes up at once.</summary>
        public void ShowNext(int day)
        {
            bool fresh = !Progress.Won(day) && _res != null && _res.First;
            ShowDays(fresh ? day : 0);
            if (!fresh) ShowCard(Campaign.Days[day - 1]);
        }

        void Dress(Cell c, bool open)
        {
            bool now = open && c.Level == _now;
            c.Frame.sprite = Comic.Get(now ? "frame_red" : open ? "frame" : "frame_dim").Sprite;
            c.Photo.color = open ? Color.white : new Color(.24f, .215f, .21f);
            c.Badge.color = now ? Comic.Yellow : open ? Color.white : new Color(.42f, .38f, .33f);
            c.Name.color = open ? Comic.Cream : Comic.Hex("776a5c");
            c.Lock.enabled = !open; c.Lock.color = Color.white; c.Lock.rectTransform.localScale = Vector3.one; c.Lock.rectTransform.localRotation = Quaternion.identity;
            int n = Progress.Stars(c.Level.Day);
            c.Badge.gameObject.SetActive(!_free);
            for (int s = 0; s < 3; s++) { c.Star[s].enabled = open && !_free; c.Star[s].sprite = Comic.Get(s < n ? "ic_star1" : "ic_star0").Sprite; }
        }

        void TickDays(float dt)
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                var c = _cells[i]; float s = 1;
                if (_t < 1.2f) s = Bounce(_t - i * .022f);
                else if (c.Level == _now && _fresh == 0) s = 1 + .018f * Mathf.Max(0, Mathf.Sin(_t * 4.2f));
                else if (c.B.Press > 0) continue;       // springs under the finger
                c.B.Rt.localScale = new Vector3(s, s, 1);
            }
            if (_fresh == 0) return;
            var f = _cells[_fresh - 1]; float was = _freshT; _freshT += dt;
            const float shake = .55f, off = .95f, card = 1.75f;
            var lk = f.Lock.rectTransform;
            if (_freshT < shake) return;
            if (was < shake) Sound.Ui("clang", .7f);
            if (_freshT < off) { lk.localRotation = Quaternion.Euler(0, 0, 16 * Mathf.Sin(_freshT * 52)); return; }
            if (was < off) { Dress(f, true); f.Lock.enabled = true; Sound.Ui("explosion_small", .8f); Sound.Ui("star", .8f); Sound.Vibrate(60, .7f); }
            float u = Mathf.Clamp01((_freshT - off) / .4f), k = 1 + 1.5f * u;
            lk.localScale = new Vector3(k, k, 1); lk.localRotation = Quaternion.Euler(0, 0, -40 * u); f.Lock.color = new Color(1, 1, 1, 1 - u);
            float pop = 1 + .10f * Mathf.Sin(Mathf.Clamp01((_freshT - off) / .3f) * Mathf.PI); f.B.Rt.localScale = new Vector3(pop, pop, 1);
            if (_freshT > card) { _fresh = 0; f.Lock.enabled = false; ShowCard(f.Level); Sound.Ui("pop"); }
        }

        // ---------------- the card of a day ----------------

        Text _cardDay, _cardTitle, _cardStory; readonly Text[] _goal = new Text[3]; readonly Image[] _goalStar = new Image[3]; RawImage _cardPhoto; RectTransform _cardBox;

        void BuildCard()
        {
            Ui.Cover(_card, "Dim", new Color(.05f, .04f, .045f, .78f));
            var c = _cardBox = Ui.Pic(_card, null, Ui.Mid, Vector2.zero, new Vector2(1200, 1000), Comic.Hex("171011")).rectTransform;
            var top = new Vector2(.5f, 1);
            _cardPhoto = Ui.Photo(c, null, top, new Vector2(0, -224), new Vector2(1184, 432));
            Ui.Pic(c, "frame", Ui.Mid, Vector2.zero, new Vector2(1212, 1012));
            Ui.Pic(c, null, top, new Vector2(0, -442), new Vector2(1186, 7), Comic.Ink); Ui.Pic(c, null, top, new Vector2(0, -447), new Vector2(1186, 4), Comic.Cream);
            var tag = Ui.Pic(c, "plate_bone", new Vector2(0, 1), new Vector2(136, -58), new Vector2(214, 78), Comic.Yellow).rectTransform;
            _cardDay = Ui.Label(tag, "", 42, Ui.Mid, new Vector2(0, 1), new Vector2(210, 60), Comic.Ink, TextAnchor.MiddleCenter, true);
            _cardTitle = Ui.Label(c, "", 92, top, new Vector2(0, -432), new Vector2(1160, 120), Comic.Yellow, TextAnchor.MiddleCenter, true, 5);
            _cardStory = Ui.Label(c, "", 35, top, new Vector2(0, -548), new Vector2(1080, 110), Comic.Cream);
            _cardStory.horizontalOverflow = HorizontalWrapMode.Wrap; _cardStory.lineSpacing = .95f;
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 366;
                _goalStar[i] = Ui.Pic(c, "ic_star0", top, new Vector2(x, -668), new Vector2(100, 100));
                _goal[i] = Ui.Fit(Ui.Label(c, "", 30, top, new Vector2(x, -762), new Vector2(340, 84), Comic.Bone), 20);
            }
            _cardBack = Ui.Button(c, new Vector2(.5f, 0), new Vector2(-290, 100), new Vector2(280, 118), "Назад", 38, plate: "plate_dim");
            _cardGo = Ui.Button(c, new Vector2(.5f, 0), new Vector2(150, 100), new Vector2(520, 130), "В БОЙ!", 62, plate: "plate_red"); _cardGo.Label.font = Comic.Black;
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

        float _cardT;
        public void ShowCard(LevelDef l)
        {
            Picked = l; _cardT = 0;
            _card.gameObject.SetActive(true);
            _cardPhoto.texture = Comic.Tex($"day{l.Day:00}w"); _cardPhoto.enabled = _cardPhoto.texture != null;
            _cardDay.text = $"ДЕНЬ {l.Day}"; _cardTitle.text = l.Title.ToUpper(); _cardStory.text = l.Story;
            var g = Goals(l); int m = Progress.Mask(l.Day);
            for (int i = 0; i < 3; i++) { _goal[i].text = g[i]; _goalStar[i].sprite = Comic.Get((m >> i & 1) != 0 ? "ic_star1" : "ic_star0").Sprite; }
            TickCard(0);
        }

        void TickCard(float dt)
        {
            _cardT += dt;
            float s = Bounce(_cardT); _cardBox.localScale = new Vector3(s, s, 1);
            if (_cardT > .4f) { float k = 1 + .02f * Mathf.Max(0, Mathf.Sin(_cardT * 4)); if (_cardGo.Press <= 0) _cardGo.Rt.localScale = new Vector3(k, k, 1); }
        }

        // ---------------- results ----------------

        Text _resTitle, _resLine, _resSub; readonly Image[] _resStar = new Image[3]; readonly Text[] _resGoal = new Text[3]; RectTransform _resBox; RawImage _resPhoto; readonly Image[] _resRule = new Image[2];
        MatchResult _res; int _popped; Btn _list;
        static readonly string[] Lost =
        {
            "Враг танцует. Это надо прекратить.", "Лопух уже хвастается на весь квартал.", "Кроты отряхнулись и требуют реванша.", "План был хороший. Просто не наш.",
        };

        void BuildResult()
        {
            var top = new Vector2(.5f, 1);
            _resBox = Ui.Pic(_result, null, Ui.Mid, Vector2.zero, new Vector2(1000, 900), Comic.Hex("171011")).rectTransform;
            _resPhoto = Ui.Photo(_resBox, null, top, new Vector2(0, -138), new Vector2(984, 260)); _resPhoto.uvRect = new Rect(0, .17f, 1, .723f);
            var f = Ui.Pic(_resBox, "frame", Ui.Mid, Vector2.zero, Vector2.zero).rectTransform;
            f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.offsetMin = new Vector2(-6, -6); f.offsetMax = new Vector2(6, 6);
            for (int i = 0; i < 2; i++) _resRule[i] = Ui.Pic(_resBox, null, top, Vector2.zero, Vector2.zero, Comic.Cream);
            _resTitle = Ui.Label(_resBox, "", 118, top, new Vector2(0, -258), new Vector2(980, 140), Comic.Yellow, TextAnchor.MiddleCenter, true, 6);
            _resLine = Ui.Fit(Ui.Label(_resBox, "", 36, top, new Vector2(0, -362), new Vector2(920, 56), Comic.Cream), 22);
            _resSub = Ui.Label(_resBox, "", 28, top, new Vector2(0, -408), new Vector2(900, 50), Comic.Hex("b5a68a"));
            for (int i = 0; i < 3; i++)
            {
                _resStar[i] = Ui.Pic(_resBox, "ic_star0", top, new Vector2((i - 1) * 250, -531 + (i == 1 ? 5 : 0)), new Vector2(i == 1 ? 188 : 172, i == 1 ? 188 : 172));
                _resGoal[i] = Ui.Fit(Ui.Label(_resBox, "", 27, top, new Vector2((i - 1) * 300, -666), new Vector2(280, 76), Comic.Cream), 18);
            }
            var low = new Vector2(.5f, 0);
            _home = Ui.Button(_resBox, low, new Vector2(-350, 104), new Vector2(150, 132), icon: "ic_home", iconSize: .58f, plate: "plate_dim");
            _list = Ui.Button(_resBox, low, new Vector2(-184, 104), new Vector2(150, 132), icon: "ic_grid", iconSize: .58f, plate: "plate_dim");
            _again = Ui.Button(_resBox, low, new Vector2(-18, 104), new Vector2(150, 132), icon: "ic_again", iconSize: .58f, plate: "plate_dim");
            _next = Ui.Button(_resBox, low, new Vector2(248, 104), new Vector2(350, 132), "Дальше", 50, plate: "plate_red");
        }

        /// <summary>What the big button does after this match.</summary>
        static MenuAct After(MatchResult r) => r.Level == null || r.Winner != 0 ? MenuAct.Again : r.Level.Day < Campaign.Days.Length ? MenuAct.Next : MenuAct.Levels;

        public void ShowResult(MatchResult r)
        {
            Hide(); _t = 0; _res = r; _popped = 0;
            _result.gameObject.SetActive(true);
            var place = r.Place ?? r.Level;
            bool level = r.Level != null, won = r.Winner == 0, last = level && won && r.Level.Day == Campaign.Days.Length, two = r.Winner >= 0 && !level && !r.VsBot;
            _resTitle.text = r.Winner < 0 ? "НИЧЬЯ" : last ? "ЭТО ФИНАЛ!" : two ? won ? "ПОБЕДИЛИ КРАСНЫЕ" : "ПОБЕДИЛИ СИНИЕ" : won ? "ПОБЕДА!" : "РАЗГРОМ";
            _resTitle.fontSize = two ? 72 : 118;
            _resTitle.color = r.Winner < 0 ? Comic.Cream : won || two ? Comic.Yellow : Comic.Hex("ff6a4a");
            _resLine.text = r.Winner < 0 ? "Победила физика." : level && won ? r.Level.Won : two ? "Проигравшие готовят закуску." : won ? "Бот просит передышку." : Lost[(r.Turns + (place?.Day ?? 0)) % Lost.Length];
            string turns = $"{r.Turns} {Plural(r.Turns, "ход", "хода", "ходов")}";
            _resSub.text = level ? $"День {r.Level.Day}. {r.Level.Title}. Сделано {turns}" + (last ? $". Звёзд {Progress.Total} из {Campaign.Days.Length * 3}" : "") : (place != null ? place.Title + ". " : "") + $"Сыграно {turns}";
            _resPhoto.gameObject.SetActive(place != null);
            float half = _resTitle.preferredWidth * .5f + 18, rest = Mathf.Max(0, 493 - half); // the line under the picture stops on both sides of the title
            for (int i = 0; i < 2; i++) { _resRule[i].enabled = place != null; _resRule[i].rectTransform.sizeDelta = new Vector2(rest, 7); _resRule[i].rectTransform.anchoredPosition = new Vector2((i * 2 - 1) * (half + rest * .5f), -270); }
            if (place != null) { _resPhoto.texture = Comic.Tex($"day{place.Day:00}w"); _resPhoto.enabled = _resPhoto.texture != null; _resPhoto.color = won || two ? Color.white : new Color(.55f, .5f, .5f); }
            float up = place != null ? 0 : 160;
            _resTitle.rectTransform.anchoredPosition = new Vector2(0, -258 + up); _resLine.rectTransform.anchoredPosition = new Vector2(0, -362 + up); _resSub.rectTransform.anchoredPosition = new Vector2(0, -408 + up);
            for (int i = 0; i < 3; i++)
            {
                _resStar[i].gameObject.SetActive(level); _resGoal[i].gameObject.SetActive(level);
                _resStar[i].sprite = Comic.Get("ic_star0").Sprite; _resStar[i].rectTransform.localScale = Vector3.one;
                if (level) { _resGoal[i].text = Goals(r.Level)[i]; _resGoal[i].color = r.Star[i] ? Comic.Cream : Comic.Hex("8b7f70"); }
            }
            _resBox.sizeDelta = new Vector2(1000, (level ? 900 : 640) - up);
            var act = After(r);
            _next.Label.text = act == MenuAct.Next ? "Дальше" : act == MenuAct.Levels ? "К дням" : "Ещё раз";
            // A victory offers to do it better, a defeat to choose another day.
            bool redo = act == MenuAct.Again;
            _again.Show(!redo);
            float x0 = redo ? -300 : -350, wide = redo ? 460 : 350;
            _home.Rt.anchoredPosition = new Vector2(x0, 104); _list.Rt.anchoredPosition = new Vector2(x0 + 166, 104);
            _next.Rt.sizeDelta = new Vector2(wide, 132); _next.Rt.anchoredPosition = new Vector2(x0 + (redo ? 166 : 332) + 91 + wide * .5f, 104);
            ShowPay(r.Pay, level);
            Winners();
            if (won || two) Stage.Confetti(last ? 260 : 170);
        }

        /// <summary>The winners dance on both sides of the results.</summary>
        void Winners()
        {
            var r = _res; _wide = _hud.Root.rect.width; float w = _wide * .5f, x = Mathf.Min(w - 170, 500 + (w - 500) * .46f);
            bool pay = r.Pay != null, tight = pay && w < 1150;       // on a short screen the pay-sheet takes the place of the dancers on the right
            if (pay) { x = (w + PayHalf) * .5f; LayPay(tight ? w - 24 - PayHalf : 0); if (tight) x = w - (w * 2 - 24 - PayHalf * 2) * .5f; }
            Stage.Clear(); Stage.Strip = 96; Stage.Dim = .5f; Stage.Show(true);
            if (r.Winner >= 0)
                for (int i = 0; i < 3; i++)
                {
                    bool left = i % 2 == 0;
                    if (w < (pay ? 1420 : 1050) && i == 2) break;
                    if (tight && !left) continue;
                    Stage.Add(MoleRig.Names[r.Winner * 3 + i], (left ? -1 : 1) * (i == 2 ? x + 175 : x), 78 + (i == 2 ? 26 : 0), left ? 1 : -1, true);
                }
        }

        // ---------------- touches and frames ----------------

        public MenuAct Tap(Vector2 p)
        {
            if (_card.gameObject.activeSelf) { if (_cardGo.Tap(p)) return MenuAct.Play; if (_cardBack.Tap(p)) { _card.gameObject.SetActive(false); Sound.Ui("click"); } return MenuAct.None; }
            if (_days.gameObject.activeSelf)
            {
                if (_fresh > 0) { var l = _cells[_fresh - 1]; _fresh = 0; Dress(l, true); ShowCard(l.Level); Sound.Ui("pop"); return MenuAct.None; }
                if (_daysBack.Tap(p)) return MenuAct.Home;
                if (_free)
                {
                    LevelDef was = Picked, to = null;
                    if (_nerve.Tap(p)) { Settings.BotNerve = (Settings.BotNerve + 1) % 3; NameNerve(); Sound.Ui("select"); return MenuAct.None; }
                    if (_dice.Tap(p)) { do to = Campaign.Days[Random.Range(0, Campaign.Days.Length)]; while (to == was); }
                    foreach (var c in _cells) if (to == null && c.B.Tap(p)) to = c.Level;
                    if (to == null) return MenuAct.None;
                    Picked = to; return MenuAct.Place;
                }
                foreach (var c in _cells)
                    if (c.B.Tap(p)) { if (Progress.Open(c.Level.Day)) { ShowCard(c.Level); Sound.Ui("pop"); } else Sound.Ui("deny"); break; }
                return MenuAct.None;
            }
            if (OnGang) return TapGang(p);
            if (_result.gameObject.activeSelf)
            {
                if (_payGang.Tap(p)) return MenuAct.Gang;
                if (_home.Tap(p)) return MenuAct.Home;
                if (_again.Tap(p)) return MenuAct.Again;
                if (_list.Tap(p)) return MenuAct.Levels;
                if (_next.Tap(p)) return After(_res);
                return MenuAct.None;
            }
            if (_main.gameObject.activeSelf)
            {
                if (_campaign.Tap(p)) return MenuAct.Campaign;
                if (_bot.Tap(p)) return MenuAct.VsBot;
                if (_hot.Tap(p)) return MenuAct.HotSeat;
                if (_band.Tap(p)) return MenuAct.Gang;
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
        public bool OnMain => _main.gameObject.activeSelf;

        // ---------------- a word at the bottom ----------------

        Image _toast; Text _toastText; float _toastT;
        void BuildToast()
        {
            _toast = Ui.Pic(_hud.Menus, "tag", new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(700, 70));
            _toastText = Ui.Label(_toast.transform, "", 34, Ui.Mid, new Vector2(0, 1), new Vector2(1400, 60), Comic.Cream);
            _toast.gameObject.SetActive(false);
        }
        public void Toast(string s, float seconds = 2.2f)
        {
            _toastText.text = s; _toastT = seconds; _toast.gameObject.SetActive(true); _toast.transform.SetAsLastSibling();
            _toast.rectTransform.sizeDelta = new Vector2(_toastText.preferredWidth + 80, 70);
        }
        public bool Says(string s) => _toastT > 0 && _toastText.text == s;
        public bool OnResult => _result.gameObject.activeSelf;

        static float Bounce(float t) => t <= 0 ? 0 : t < .16f ? Mathf.Lerp(.2f, 1.16f, t / .16f) : t < .28f ? Mathf.Lerp(1.16f, 1, (t - .16f) / .12f) : 1;

        public void Tick(float dt, Camera cam)
        {
            float un = Mathf.Min(Time.unscaledDeltaTime, .1f);   // a long frame (loading, coming back to the game) swallows nothing
            _t += un;
            if (Open && Mathf.Abs(_hud.Root.rect.width - _wide) > 2) { if (OnMain) Gather(); else if (OnDays) Lay(); else if (OnResult) Winners(); else if (OnGang) LayGang(); }
            if (_toastT > 0 && (_toastT -= un) <= 0) _toast.gameObject.SetActive(false);
            Stage?.Update(Mathf.Min(un, .05f), cam, Mathf.Max(1080, _hud.Root.rect.height));
            if (_main.gameObject.activeSelf)
            {
                float s = Bounce(_t) * (1 + .012f * Mathf.Sin(_t * 2.1f));
                _logo.localScale = new Vector3(s, s, 1); _logo.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_t * 1.3f) * .8f);
            }
            if (_card.gameObject.activeSelf) TickCard(un);
            else if (_days.gameObject.activeSelf) TickDays(un);
            if (OnGang) TickGang(un);
            if (_result.gameObject.activeSelf)
            {
                TickPay();
                float s = Bounce(_t); _resBox.localScale = new Vector3(s, s, 1);
                if (_res.Level != null)
                    for (int i = 0; i < 3; i++)
                    {
                        float t = _t - .55f - i * .38f;
                        if (!_res.Star[i] || t < 0) continue;
                        if (_popped <= i) { _popped = i + 1; _resStar[i].sprite = Comic.Get("ic_star1").Sprite; Sound.Ui("star", 1, 1 + i * .122f); Sound.Vibrate(30, .5f); }
                        float k = t < .12f ? Mathf.Lerp(2.1f, .88f, t / .12f) : t < .24f ? Mathf.Lerp(.88f, 1, (t - .12f) / .12f) : 1;
                        _resStar[i].rectTransform.localScale = new Vector3(k, k, 1);
                    }
            }
        }
    }
}
