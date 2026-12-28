using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Krotoboom.Game
{
    /// <summary>Everything on top of the battle: plates with bars and buttons, name tags, the arsenal, the turn banner, pause and settings.</summary>
    public sealed class Hud
    {
        public static readonly WeaponType[] MenuWeapons = Menu();
        static WeaponType[] Menu()
        {
            var l = new List<WeaponType>(Weapons.Arsenal) { WeaponType.Dig, WeaponType.Teleport, WeaponType.Grapnel, WeaponType.Soda, WeaponType.Cyborg };
            return l.ToArray();
        }

        /// <summary>Name of a weapon's picture in the interface atlas.</summary>
        public static string Icon(WeaponType w) => "wp_" + w switch
        {
            WeaponType.Rocket => "rocket", WeaponType.Mortar => "mortar", WeaponType.Salvo => "salvo", WeaponType.Homing => "seeker", WeaponType.Drill => "drill", WeaponType.Harpoon => "harpoon",
            WeaponType.Cannonball => "cannon", WeaponType.MegaBomb => "megabomb", WeaponType.Nuke => "nuke", WeaponType.Rifle => "rifle", WeaponType.MachineGun => "machinegun", WeaponType.Shotgun => "shotgun", WeaponType.AntiTank => "antitank",
            WeaponType.Flamethrower => "flamer", WeaponType.Blaster => "blaster", WeaponType.Tesla => "tesla", WeaponType.Club => "club", WeaponType.Grenade => "grenade", WeaponType.Cluster => "cluster",
            WeaponType.Molotov => "molotov", WeaponType.Acid => "acid", WeaponType.Sticky => "sticky", WeaponType.Gas => "gascan", WeaponType.Vacuum => "vacuum", WeaponType.FoamGun => "foamgun",
            WeaponType.Dynamite => "dynamite", WeaponType.Mine => "mine", WeaponType.Rat => "rat", WeaponType.Airstrike => "plane", WeaponType.Napalm => "napalm", WeaponType.AcidRain => "acidrain",
            WeaponType.Barrage => "howitzer", WeaponType.Slab => "slab", WeaponType.Orbital => "satellite", WeaponType.Dig => "shovel", WeaponType.Teleport => "teleport", WeaponType.Soda => "soda", WeaponType.Grapnel => "grapnel", WeaponType.Cyborg => "cyborg", _ => "rocket",
        };

        public static readonly string[] TeamNames = { "Красные", "Синие" };
        public static string WeatherIcon(WeatherKind k) => k switch
        {
            WeatherKind.Windy => "ic_windy", WeatherKind.Rain => "ic_rain", WeatherKind.Storm => "ic_storm", WeatherKind.Snow => "ic_snow", WeatherKind.Fog => "ic_fog", _ => "ic_clear",
        };

        public readonly RectTransform Root;
        /// <summary>Plates and buttons of the match; hidden behind the menu.</summary>
        public readonly RectTransform Match;
        /// <summary>The screens around the match go here.</summary>
        public readonly RectTransform Menus;
        /// <summary>Buttons at the bottom: slide away when there is nothing to press.</summary>
        public readonly RectTransform Controls;
        readonly RectTransform _tags, _pops;
        public Btn BtnLeft, BtnRight, BtnJump, BtnWeapon, BtnFuse, BtnSkip, BtnPause;
        public readonly Btn[] BtnWeapons = new Btn[MenuWeapons.Length];
        public GameObject WeaponMenuGo, Curtain, PauseGo, SettingsGo, AboutGo, LoadingGo;

        Text _timer, _wind, _turn, _center, _menuTitle, _menuHint; Image _windArrow, _weather, _centerPlate, _timerPlate, _flash;
        readonly Image[] _bars = new Image[2], _ghosts = new Image[2]; readonly Text[] _teams = new Text[2]; readonly RectTransform[] _teamPlates = new RectTransform[2];
        readonly float[] _barAt = { 1, 1 }, _ghostAt = { 1, 1 }; float _barWidth = 300;
        float _timerPop;

        public Hud()
        {
            var go = new GameObject("HUD");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // a tablet sees more above and below
            Root = go.GetComponent<RectTransform>();
            _tags = Ui.Fill(Root, "Tags"); _pops = Ui.Fill(Root, "Popups");
            Match = Ui.Fill(Root, "Match"); Controls = Ui.Fill(Match, "Controls");
            BuildTop(); BuildButtons(); BuildArsenal(); BuildCurtain(); BuildNews(); BuildTitle(); BuildPointer();
            _flash = Ui.Cover(Root, "Flash", new Color(1, .97f, .88f, 0));
            Menus = Ui.Fill(Root, "Menus");
            Frame();
            BuildPause(); BuildSettings(); BuildAbout();
        }

        /// <summary>Called when everything else is on the canvas, so that it covers it all.</summary>
        public void BuildLoading()
        {
            var c = Ui.Cover(Root, "Loading", Comic.Ink);
            Ui.Pic(c.transform, "logo", Ui.Mid, new Vector2(0, 60), new Vector2(1100, 436));
            Ui.Label(c.transform, "Заряжаем…", 44, Ui.Mid, new Vector2(0, -250), new Vector2(800, 80), Comic.Bone);
            LoadingGo = c.gameObject;
        }

        /// <summary>The ink border of the page.</summary>
        void Frame()
        {
            var f = Ui.Fill(Root, "Frame");
            const float w = 11;
            void Side(Vector2 a, Vector2 b, Vector2 min, Vector2 max)
            {
                var r = Ui.Pic(f, null, Ui.Mid, Vector2.zero, Vector2.zero, Comic.Ink).rectTransform;
                r.anchorMin = a; r.anchorMax = b; r.offsetMin = min; r.offsetMax = max;
            }
            Side(new Vector2(0, 0), new Vector2(0, 1), new Vector2(-40, -40), new Vector2(w, 40)); Side(new Vector2(1, 0), new Vector2(1, 1), new Vector2(-w, -40), new Vector2(40, 40));
            Side(new Vector2(0, 0), new Vector2(1, 0), new Vector2(-40, -40), new Vector2(40, w)); Side(new Vector2(0, 1), new Vector2(1, 1), new Vector2(-40, -w), new Vector2(40, 40));
        }

        // ---------------- top ----------------

        void BuildTop()
        {
            var top = new Vector2(.5f, 1);
            for (int t = 0; t < 2; t++)
            {
                var plate = Ui.Pic(Match, "plate", new Vector2(t, 1), new Vector2(t == 0 ? 34 : -34, -30), new Vector2(560, 78), new Color(1, 1, 1, .93f), new Vector2(t, 1)).rectTransform;
                _teamPlates[t] = plate;
                _teams[t] = Ui.Label(plate, TeamNames[t].ToUpper(), 31, new Vector2(t, .5f), new Vector2(t == 0 ? 26 : -26, 1), new Vector2(190, 60), Comic.Cream, t == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, pivot: new Vector2(t, .5f));
                Image Bar(Color c)
                {
                    var b = Ui.Pic(plate, "bar", new Vector2(1 - t, .5f), new Vector2(t == 0 ? -24 : 24, 0), new Vector2(300, 26), c, new Vector2(1 - t, .5f));
                    b.rectTransform.pivot = new Vector2(t, .5f);
                    return b;
                }
                Bar(new Color(.10f, .06f, .06f)).name = "Slot";
                _ghosts[t] = Bar(Comic.Bone); _bars[t] = Bar(Comic.Team(t));
            }
            _timerPlate = Ui.Pic(Match, "plate", top, new Vector2(0, -26), new Vector2(172, 104), null, top);
            _timer = Ui.Label(_timerPlate.transform, "45", 66, Ui.Mid, new Vector2(0, 2), new Vector2(170, 90), Comic.Cream, TextAnchor.MiddleCenter, true);
            var w = Ui.Pic(Match, "plate", top, new Vector2(-195, -34), new Vector2(206, 76), new Color(1, 1, 1, .93f), top).transform;
            _weather = Ui.Pic(w, "ic_clear", new Vector2(0, .5f), new Vector2(46, 0), new Vector2(56, 54));
            _windArrow = Ui.Pic(w, "ic_wind", new Vector2(0, .5f), new Vector2(112, 0), new Vector2(62, 44));
            _wind = Ui.Label(w, "0", 34, new Vector2(1, .5f), new Vector2(-34, 1), new Vector2(60, 50), Comic.Cream);
            var u = Ui.Pic(Match, "plate", top, new Vector2(161, -34), new Vector2(138, 76), new Color(1, 1, 1, .93f), top).transform;
            _turn = Ui.Fit(Ui.Label(u, "", 28, Ui.Mid, new Vector2(0, 1), new Vector2(118, 50), Comic.Cream), 18);
            BtnPause = Ui.Button(Match, top, new Vector2(280, -72), new Vector2(88, 76), icon: "ic_pause", iconSize: .56f, alpha: .93f);

            _centerPlate = Ui.Pic(Match, "tag", top, new Vector2(0, -186), new Vector2(700, 54), new Color(1, 1, 1, .88f));
            _center = Ui.Label(_centerPlate.transform, "", 30, Ui.Mid, new Vector2(0, 1), new Vector2(1400, 50), Comic.Cream);
            _centerPlate.gameObject.SetActive(false);
        }

        Vector2 _size, _safe = new Vector2(-1, -1);
        /// <summary>For the tests: a make-believe camera hole, parts of the width on the left and on the right.</summary>
        public static Vector2? TestInsets;

        /// <summary>Fits the plates to the shape of the screen and keeps them out from under its camera hole.</summary>
        void Layout()
        {
            var s = Root.rect.size;
            if (s.x < 10) return;
            var a = Screen.safeArea; float sw = Mathf.Max(1, Screen.width);
            var safe = (TestInsets ?? new Vector2(Mathf.Clamp(a.xMin / sw, 0, .12f), Mathf.Clamp(1 - a.xMax / sw, 0, .12f))) * s.x;
            if (s == _size && safe == _safe) return;
            _size = s; _safe = safe;
            foreach (var r in new[] { Match, Menus }) { r.offsetMin = new Vector2(safe.x, 0); r.offsetMax = new Vector2(-safe.y, 0); }
            s.x -= safe.x + safe.y;
            LayoutArsenal(s);
            float w = Mathf.Clamp((s.x - 750) * .5f - 44, 380, 640);
            _barWidth = w - 236;
            foreach (var p in _teamPlates) p.sizeDelta = new Vector2(w, 78);
            for (int t = 0; t < 2; t++)
                foreach (Transform c in _teamPlates[t])
                    if (c.GetComponent<Image>() is Image b)
                    {
                        // Red shrinks towards the middle of the screen, blue the other way round.
                        b.rectTransform.anchorMin = b.rectTransform.anchorMax = new Vector2(t, .5f);
                        b.rectTransform.anchoredPosition = new Vector2(t == 0 ? 210 : -210, 0);
                        b.rectTransform.sizeDelta = new Vector2(_barWidth, 26);
                    }
        }

        float _slide = 1;
        /// <summary>Whoever stands in a tub of concrete needs no buttons for walking.</summary>
        public void ShowFeet(bool on) { BtnLeft.Show(on); BtnRight.Show(on); BtnJump.Show(on); }

        /// <summary>Brings the buttons in or sends them away.</summary>
        public void ShowControls(bool on, float dt)
        {
            _slide = Mathf.MoveTowards(_slide, on ? 0 : 1, dt * 4.5f);
            if (Controls.gameObject.activeSelf != _slide < 1) Controls.gameObject.SetActive(_slide < 1);
            float y = -330 * _slide * _slide * (3 - 2 * _slide);
            Controls.offsetMin = new Vector2(0, y); Controls.offsetMax = new Vector2(0, y);
        }

        public void SetTeams(float red, float blue) { _barAt[0] = red; _barAt[1] = blue; }

        int _lastSec = -1; bool _waiting;
        static readonly Color Urgent = Comic.Hex("ff6a4a");
        public void SetTimer(int seconds, bool urgent, bool waiting)
        {
            if (waiting != _waiting || seconds != _lastSec) _timer.text = waiting ? "…" : seconds.ToString();
            _timer.color = urgent ? Urgent : Comic.Cream;
            if (seconds != _lastSec && urgent && !waiting) _timerPop = 1;
            _lastSec = seconds; _waiting = waiting;
        }

        int _windWas = -99; string _weatherWas;
        /// <param name="night">A clear sky then has a moon, not a sun.</param>
        public void SetWind(float wind, WeatherKind k, bool night, bool dead = false)
        {
            int w = Mathf.RoundToInt(wind);
            if (w != _windWas)
            {
                _windWas = w; _wind.text = Mathf.Abs(w).ToString();
                _windArrow.enabled = w != 0;
                float s = .72f + .04f * Mathf.Abs(w);
                _windArrow.rectTransform.localScale = new Vector3(w < 0 ? -s : s, s, 1);
            }
            string icon = dead ? "ic_dead" : night && k == WeatherKind.Clear ? "ic_night" : WeatherIcon(k);
            if (icon != _weatherWas) { _weatherWas = icon; _weather.sprite = Comic.Get(icon).Sprite; }
        }
        int _turnWas = -1, _ofWas = -1;
        /// <param name="of">The turns to win a star, 0 = nobody counts. Once they are gone nobody counts any more.</param>
        public void SetTurn(int n, int of)
        {
            if (n > of) of = 0;
            if (n == _turnWas && of == _ofWas) return;
            _turnWas = n; _ofWas = of; _turn.text = of > 0 ? $"ХОД {n}/{of}" : $"ХОД {n}";
        }

        string _hint = null;
        /// <summary>A line of advice under the clock.</summary>
        public void SetHint(string s)
        {
            if (s == _hint) return;
            _hint = s;
            _centerPlate.gameObject.SetActive(!string.IsNullOrEmpty(s));
            _center.text = s ?? "";
            _centerPlate.rectTransform.sizeDelta = new Vector2(_center.preferredWidth + 54, 56);
        }

        // ---------------- buttons ----------------

        Image _weaponIcon; Text _weaponName, _weaponNote;
        void BuildButtons()
        {
            Vector2 bl = Vector2.zero, br = new Vector2(1, 0);
            BtnLeft = Ui.Button(Controls, bl, new Vector2(112, 112), new Vector2(156, 156), icon: "ic_left", iconSize: .5f, alpha: .88f);
            BtnRight = Ui.Button(Controls, bl, new Vector2(284, 112), new Vector2(156, 156), icon: "ic_right", iconSize: .5f, alpha: .88f);
            BtnJump = Ui.Button(Controls, br, new Vector2(-112, 112), new Vector2(156, 156), icon: "ic_up", iconSize: .54f, alpha: .88f);
            BtnWeapon = Ui.Button(Controls, br, new Vector2(-398, 99), new Vector2(392, 130), alpha: .93f);
            _weaponIcon = Ui.Pic(BtnWeapon.Rt, "wp_rocket", new Vector2(0, .5f), new Vector2(96, 0), new Vector2(148, 86));
            _weaponName = Ui.Fit(Ui.Label(BtnWeapon.Rt, "", 31, new Vector2(1, .5f), new Vector2(-114, 0), new Vector2(180, 96), Comic.Cream, TextAnchor.MiddleLeft), 18);
            _weaponNote = Ui.Label(BtnWeapon.Rt, "", 27, new Vector2(1, 0), new Vector2(-34, 24), new Vector2(60, 40), Comic.Yellow, TextAnchor.MiddleRight, true);
            BtnSkip = Ui.Button(Controls, br, new Vector2(-90, 246), new Vector2(112, 88), icon: "ic_skip", iconSize: .58f, alpha: .88f);
            BtnFuse = Ui.Button(Controls, br, new Vector2(-470, 212), new Vector2(248, 76), "Таймер 3 с", 30, alpha: .93f);
        }

        WeaponType _shownWeapon = (WeaponType)(-1);
        public void SetWeapon(WeaponType w, string note)
        {
            if (w != _shownWeapon)
            {
                _shownWeapon = w;
                _weaponName.text = Weapons.Name(w).ToUpper();
                _weaponIcon.sprite = Comic.Get(Icon(w)).Sprite;
                for (int i = 0; i < BtnWeapons.Length; i++) Cell(i);
            }
            if (_weaponNote.text != note) _weaponNote.text = note;
        }
        int _fuseWas = 3;
        public void SetFuse(int s, bool on) { BtnFuse.Show(on); if (s != _fuseWas) { _fuseWas = s; BtnFuse.Label.text = $"Таймер {s} с"; } }

        // ---------------- arsenal ----------------

        System.Func<WeaponType, (int left, int turn)> _left;
        readonly Text[] _cellName = new Text[MenuWeapons.Length], _cellLeft = new Text[MenuWeapons.Length];
        RectTransform _arsenal;
        void BuildArsenal()
        {
            _arsenal = Ui.Pic(Match, "plate", new Vector2(.5f, 0), new Vector2(0, 200), new Vector2(100, 100), null, new Vector2(.5f, 0)).rectTransform;
            _menuTitle = Ui.Label(_arsenal, "ЧЕМ БАБАХНЕМ?", 40, new Vector2(0, 1), new Vector2(38, -42), new Vector2(500, 54), Comic.Yellow, TextAnchor.MiddleLeft, true, 0, new Vector2(0, .5f));
            _menuHint = Ui.Label(_arsenal, "", 28, new Vector2(1, 1), new Vector2(-38, -42), new Vector2(1100, 54), Comic.Bone, TextAnchor.MiddleRight, false, 0, new Vector2(1, .5f));
            for (int i = 0; i < MenuWeapons.Length; i++)
            {
                var b = BtnWeapons[i] = Ui.Button(_arsenal, new Vector2(.5f, 1), Vector2.zero, new Vector2(100, 100), plate: "plate_dim");
                b.Icon = Ui.Pic(b.Rt, Icon(MenuWeapons[i]), Ui.Mid, new Vector2(0, 19), new Vector2(118, 64));
                _cellName[i] = Ui.Fit(Ui.Label(b.Rt, Weapons.Name(MenuWeapons[i]), 23, new Vector2(.5f, 0), new Vector2(0, 29), new Vector2(100, 44), Comic.Cream), 14);
                _cellLeft[i] = Ui.Label(b.Rt, "", 27, new Vector2(1, 1), new Vector2(-14, -24), new Vector2(80, 36), Comic.Yellow, TextAnchor.MiddleRight, true, 2, new Vector2(1, .5f));
            }
            WeaponMenuGo = _arsenal.gameObject; WeaponMenuGo.SetActive(false);
        }

        /// <summary>The arsenal takes the whole width it can get, so that the names stay readable on a phone.</summary>
        void LayoutArsenal(Vector2 screen)
        {
            const int cols = 10; const float gap = 7, ch = 146;
            float cw = Mathf.Clamp((screen.x - 170) / cols - gap, 120, 212);
            _arsenal.sizeDelta = new Vector2(cols * (cw + gap) + 48, 4 * (ch + gap) + 102);
            float k = Mathf.Min(1.42f, cw / 126f);
            for (int i = 0; i < BtnWeapons.Length; i++)
            {
                int c = i % cols, r = i / cols, inRow = Mathf.Min(cols, BtnWeapons.Length - r * cols); var b = BtnWeapons[i];     // the last row is shorter and stands in the middle
                b.Rt.anchoredPosition = new Vector2((c - (inRow - 1) * .5f) * (cw + gap), -78 - ch * .5f - r * (ch + gap)); b.Rt.sizeDelta = new Vector2(cw, ch);
                b.Icon.rectTransform.sizeDelta = new Vector2(118, 64) * k;
                _cellName[i].rectTransform.sizeDelta = new Vector2(cw - 16, 46);
            }
        }

        void Cell(int i)
        {
            var (left, turn) = _left?.Invoke(MenuWeapons[i]) ?? (-1, 0);
            bool sel = MenuWeapons[i] == _shownWeapon, ok = left != 0 && turn == 0;
            _cellLeft[i].text = turn > 0 ? "ход " + turn : left > 0 ? "×" + left : "";
            BtnWeapons[i].Plate.sprite = Comic.Get(sel ? "plate_red" : "plate_dim").Sprite;
            BtnWeapons[i].Icon.color = ok ? Color.white : new Color(.12f, .10f, .10f, .85f);
            _cellName[i].color = ok ? Comic.Cream : new Color(.45f, .41f, .38f);
        }

        /// <summary>This place lies under the ground.</summary>
        public bool NoSky;
        /// <summary>Why this one cannot be had now.</summary>
        /// <param name="iron">The one who asks is the cyborg.</param>
        public void Refuse(WeaponType w, bool iron = false)
        {
            var (_, turn) = _left?.Invoke(w) ?? (-1, 0);
            _menuHint.text = Weapons.Name(w) + (iron && w is WeaponType.Dig or WeaponType.Teleport ? ": киборг врос в бетон, он с места не сойдёт" : w == WeaponType.Cyborg ? ": прилетает в ящике на парашюте, успейте первым"
                : turn > 0 ? $": подвезут к ходу {turn}" : Weapons.Upward(w) && NoSky ? ": под землёй неба не видно" : ": больше нет");
        }

        /// <summary>Opens the arsenal: counted weapons show how many shots are left, or the turn that brings them; those that cannot be had are dark.</summary>
        public void OpenArsenal(System.Func<WeaponType, (int left, int turn)> left, string note)
        {
            _left = left; _menuHint.text = note;
            for (int i = 0; i < BtnWeapons.Length; i++) Cell(i);
            WeaponMenuGo.SetActive(true);
        }

        // ---------------- name tags ----------------

        public sealed class Tag { public RectTransform Rt; public Text Name, Hp; public Image Stripe, Plate; public int ShownHp = -1; public float Pop, Ghost, Lift, Y; public Vector2 At; }
        readonly Dictionary<int, Tag> _tag = new Dictionary<int, Tag>();

        public Tag TagOf(int id, string name, int team)
        {
            if (_tag.TryGetValue(id, out var t)) return t;
            t = new Tag();
            t.Plate = Ui.Pic(_tags, "tag", Ui.Mid, Vector2.zero, new Vector2(150, 36), new Color(1, 1, 1, .9f));
            t.Rt = t.Plate.rectTransform;
            t.Name = Ui.Label(t.Rt, name, 23, new Vector2(0, .5f), new Vector2(18, 1), new Vector2(120, 34), Comic.Cream, TextAnchor.MiddleLeft, pivot: new Vector2(0, .5f));
            t.Hp = Ui.Label(t.Rt, "", 25, new Vector2(1, .5f), new Vector2(-10, 1), new Vector2(60, 34), Comic.Yellow, TextAnchor.MiddleRight, true, pivot: new Vector2(1, .5f));
            t.Stripe = Ui.Pic(t.Rt, null, new Vector2(0, .5f), new Vector2(5, 0), new Vector2(9, 36), Comic.Team(team));
            return _tag[id] = t;
        }
        public void ClearTags() { foreach (var t in _tag.Values) Object.Destroy(t.Rt.gameObject); _tag.Clear(); foreach (var p in _popups) Object.Destroy(p.T.gameObject); _popups.Clear(); }

        public void PlaceTag(Tag t, int hp, Camera cam, Vector3 world, bool show, float scale)
        {
            if (t.Rt.gameObject.activeSelf != show) t.Rt.gameObject.SetActive(show);
            if (!show) return;
            if (hp != t.ShownHp)
            {
                if (t.ShownHp >= 0) t.Pop = 1;
                t.ShownHp = hp; t.Hp.text = hp.ToString();
                t.Rt.sizeDelta = new Vector2(t.Name.preferredWidth + t.Hp.preferredWidth + 46, 36);
            }
            t.Pop = Mathf.Max(0, t.Pop - Time.deltaTime * 3);
            t.Hp.color = Color.Lerp(Comic.Yellow, Comic.Hex("ff5a3c"), Mathf.Max(t.Pop, hp <= 25 ? .75f : 0));
            float s = scale * (1 + .22f * Mathf.Sin(t.Pop * Mathf.PI));
            t.Rt.localScale = new Vector3(s, s, 1);
            PlaceAt(t.Rt, cam, world); t.At = t.Rt.anchoredPosition;
        }

        readonly List<Tag> _row = new List<Tag>();
        /// <summary>Where moles stand in one heap, their plates go one above the other.</summary>
        public void StackTags(float dt)
        {
            _row.Clear();
            foreach (var t in _tag.Values)
            {
                if (!t.Rt.gameObject.activeSelf) { t.Lift = 0; continue; }
                int i = _row.Count; _row.Add(t);
                for (; i > 0 && _row[i - 1].At.y > t.At.y; i--) _row[i] = _row[i - 1];
                _row[i] = t;
            }
            for (int i = 0; i < _row.Count; i++)
            {
                var t = _row[i]; float w = t.Rt.sizeDelta.x * t.Rt.localScale.x, h = 40 * t.Rt.localScale.y; t.Y = t.At.y;
                for (int j = 0; j < i; j++)
                {
                    var o = _row[j];
                    if (Mathf.Abs(t.At.x - o.At.x) < (w + o.Rt.sizeDelta.x * o.Rt.localScale.x) * .5f && Mathf.Abs(t.Y - o.Y) < h) t.Y = o.Y + h;
                }
                t.Lift = Mathf.Lerp(t.Lift, t.Y - t.At.y, 1 - Mathf.Exp(-14 * dt));
                t.Rt.anchoredPosition = new Vector2(t.At.x, t.At.y + t.Lift);
            }
        }

        public void PlaceAt(RectTransform rt, Camera cam, Vector3 world)
        {
            var v = cam.WorldToViewportPoint(world); var s = Root.rect.size;
            rt.anchoredPosition = new Vector2((v.x - .5f) * s.x, (v.y - .5f) * s.y);
        }

        // ---------------- where the crate lies ----------------

        RectTransform _pointer, _pointerTip; CanvasGroup _pointerFade; float _pointerIn; bool _pointerAtEdge;
        void BuildPointer()
        {
            _pointer = Ui.Node(_tags, "Crate", Ui.Mid, Vector2.zero, new Vector2(116, 84));
            _pointerFade = _pointer.gameObject.AddComponent<CanvasGroup>(); _pointerFade.interactable = _pointerFade.blocksRaycasts = false;
            _pointerTip = Ui.Pic(_pointer, "ic_right", Ui.Mid, Vector2.zero, new Vector2(46, 46)).rectTransform;
            Ui.Pic(_pointer, "plate_bone", Ui.Mid, Vector2.zero, new Vector2(116, 84)); Ui.Pic(_pointer, "wp_cyborg", Ui.Mid, new Vector2(0, 2), new Vector2(92, 62));
            _pointer.gameObject.SetActive(false);
        }

        /// <summary>A badge over a point of the map; when the point is out of the picture it waits at the edge and shows the way.</summary>
        /// <param name="show">How clearly, 0..1.</param>
        public void PointAt(Vector3 world, float show, Camera cam, float dt)
        {
            _pointerIn = Mathf.MoveTowards(_pointerIn, show > 0 ? 1 : 0, dt * 4);
            if (_pointer.gameObject.activeSelf != _pointerIn > 0) _pointer.gameObject.SetActive(_pointerIn > 0);
            if (_pointerIn <= 0) return;
            if (show > 0) _pointerFade.alpha = Mathf.MoveTowards(_pointerFade.alpha, show, dt * 4);
            PlaceAt(_pointer, cam, world);
            Vector2 at = _pointer.anchoredPosition, half = Root.rect.size * .5f; float t = Time.unscaledTime, bob = Mathf.Abs(Mathf.Sin(t * 3.4f)) * 12;
            at.y += 62;                                                            // it stands on its tip
            var room = new Rect(-half.x + Mathf.Max(0, _safe.x) + 84, -half.y + 400, half.x * 2 - 168 - Mathf.Max(0, _safe.x) - Mathf.Max(0, _safe.y), half.y * 2 - 400 - 196);   // clear of the bars and the buttons, a finger's breadth over the one that ends the turn
            float aim = -90; _pointerAtEdge = !room.Contains(at);
            if (!_pointerAtEdge) at.y += bob;
            else
            {
                var edge = new Vector2(Mathf.Clamp(at.x, room.xMin, room.xMax), Mathf.Clamp(at.y, room.yMin, room.yMax)); var d = at - new Vector2(0, 62) - edge;
                aim = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; at = edge + d.normalized * (bob * .7f - 8);
            }
            _pointer.anchoredPosition = at;
            float s = _pointerIn * (2 - _pointerIn), r = aim * Mathf.Deg2Rad;
            _pointer.localScale = new Vector3(s, s, 1);
            _pointerTip.anchoredPosition = new Vector2(Mathf.Cos(r) * 68, Mathf.Sin(r) * 53); _pointerTip.localRotation = Quaternion.Euler(0, 0, aim);
        }

        /// <summary>Is a finger on the badge? At the edge of the picture it is a button (come and have a look), otherwise it belongs to what it stands over.</summary>
        public bool OnBadge(Vector2 screen, out bool atEdge)
        {
            atEdge = _pointerAtEdge;
            return _pointerIn > .5f && RectTransformUtility.ScreenPointToLocalPointInRectangle(_pointer, screen, Ui.HitCamera, out var at) && Mathf.Abs(at.x) < 80 && Mathf.Abs(at.y) < 62;
        }
        public Vector2 BadgeAt => RectTransformUtility.WorldToScreenPoint(Ui.HitCamera, _pointer.position);

        // ---------------- flying numbers ----------------

        const float PopLife = 1.35f;
        sealed class Pop { public Text T; public float Age, X, Y, Lift; public Vector2 Half; public Vector3 World; }
        readonly List<Pop> _popups = new List<Pop>();
        public void Popup(string text, Vector3 world, Color c, int size = 50)
        {
            var t = Ui.Label(_pops, text, size, Ui.Mid, Vector2.zero, new Vector2(300, 80), c, TextAnchor.MiddleCenter, true, 3.4f);
            _popups.Add(new Pop { T = t, World = world, X = Random.Range(-14f, 14f), Half = new Vector2(t.preferredWidth * .5f, size * .42f) });
            if (_popups.Count > 26) { Object.Destroy(_popups[0].T.gameObject); _popups.RemoveAt(0); }
        }

        /// <summary>Takes labels away that are no longer true.</summary>
        public void Unsay(string begins)
        {
            foreach (var p in _popups) if (p.T.text.StartsWith(begins, System.StringComparison.Ordinal)) p.Age = Mathf.Max(p.Age, PopLife - .12f);
        }

        /// <summary>Hits that come one after another pile up: a new number pushes the older ones away instead of covering them.</summary>
        void StackPopups(float dt)
        {
            for (int i = _popups.Count - 2; i >= 0; i--)
            {
                var p = _popups[i]; var rt = p.T.rectTransform; float x = rt.anchoredPosition.x, y = p.Y;
                for (int k = i + 1; k < _popups.Count; k++)
                {
                    var q = _popups[k]; var at = q.T.rectTransform.anchoredPosition; float room = p.Half.y + q.Half.y;
                    if (Mathf.Abs(x - at.x) < p.Half.x + q.Half.x && Mathf.Abs(y - at.y) < room) y = at.y + (p.Y >= q.Y ? room : -room);
                }
                p.Lift = Mathf.Lerp(p.Lift, y - p.Y, 1 - Mathf.Exp(-22 * dt));
                rt.anchoredPosition = new Vector2(x, p.Y + p.Lift);
            }
        }

        /// <summary>Where the flying numbers are, for the tests.</summary>
        public List<Rect> Numbers => _popups.FindAll(p => p.Age > .15f).ConvertAll(p => new Rect(p.T.rectTransform.anchoredPosition - p.Half, p.Half * 2));

        // ---------------- every frame ----------------

        public void Flash(float strength) { var c = _flash.color; c.a = Mathf.Max(c.a, strength); _flash.color = c; }

        float _curtainT;
        public void Tick(Camera cam, float dt)
        {
            float un = Time.unscaledDeltaTime;
            Layout(); Ui.Tick();
            if (_flash.color.a > 0) { var c = _flash.color; c.a = Mathf.Max(0, c.a - un * 2.6f); _flash.color = c; }
            _flash.enabled = _flash.color.a > 0;
            for (int t = 0; t < 2; t++)
            {
                _ghostAt[t] = _ghostAt[t] < _barAt[t] ? _barAt[t] : Mathf.MoveTowards(_ghostAt[t], _barAt[t], dt * .28f);
                float a = Mathf.MoveTowards(_bars[t].rectTransform.sizeDelta.x / _barWidth, _barAt[t], dt * 2.5f);
                _bars[t].rectTransform.sizeDelta = new Vector2(_barWidth * a, 26); _ghosts[t].rectTransform.sizeDelta = new Vector2(_barWidth * Mathf.Max(a, _ghostAt[t]), 26);
                _bars[t].enabled = a > .004f; _ghosts[t].enabled = _ghostAt[t] > .004f;
            }
            _timerPop = Mathf.Max(0, _timerPop - dt * 3.5f);
            float ts = 1 + .16f * Mathf.Sin(_timerPop * Mathf.PI); _timerPlate.rectTransform.localScale = new Vector3(ts, ts, 1);

            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i]; p.Age += dt;
                const float life = PopLife;
                if (p.Age > life) { Object.Destroy(p.T.gameObject); _popups.RemoveAt(i); continue; }
                PlaceAt(p.T.rectTransform, cam, p.World);
                float u = p.Age / life, s = p.Age < .09f ? Mathf.Lerp(.3f, 1.35f, p.Age / .09f) : p.Age < .2f ? Mathf.Lerp(1.35f, 1, (p.Age - .09f) / .11f) : u > .8f ? Mathf.Max(.01f, (1 - u) / .2f) : 1;
                p.T.rectTransform.anchoredPosition += new Vector2(p.X * u * 2, 74 * Mathf.Sqrt(u));
                p.T.rectTransform.localScale = new Vector3(s, s, 1); p.Y = p.T.rectTransform.anchoredPosition.y;
            }
            StackPopups(dt);
            TickCurtain(un); TickNews(un); TickTitle(un);
        }

        // ---------------- what the place is up to ----------------

        RectTransform _news; Text _newsText; Image _newsA, _newsB; float _newsT = 9, _newsY;
        void BuildNews()
        {
            _news = Ui.Pic(Root, null, Ui.Mid, new Vector2(0, 210), new Vector2(3400, 150), Comic.Ink).rectTransform;
            _news.localRotation = Quaternion.Euler(0, 0, -1.6f);
            _newsA = Ui.Pic(_news, null, new Vector2(.5f, 1), new Vector2(0, -9), new Vector2(3400, 8), Comic.Yellow); _newsB = Ui.Pic(_news, null, new Vector2(.5f, 0), new Vector2(0, 9), new Vector2(3400, 8), Comic.Yellow);
            _newsText = Ui.Label(_news, "", 76, Ui.Mid, new Vector2(0, 2), new Vector2(1700, 110), Comic.Yellow, TextAnchor.MiddleCenter, true);
            _news.gameObject.SetActive(false);
        }

        /// <summary>A band across the page that says what the place itself does now.</summary>
        public void Announce(string text, Color c, float y = 210)
        {
            _newsY = y; _newsText.text = text; _newsText.color = _newsA.color = _newsB.color = c; _newsT = 0;
            _news.gameObject.SetActive(true); TickNews(0);
        }

        public bool NewsOn => _news.gameObject.activeSelf;
        public void HideNews() => _news.gameObject.SetActive(false);
        void TickNews(float dt)
        {
            if (!_news.gameObject.activeSelf) return;
            _newsT += dt;
            float a = Mathf.Clamp01(_newsT / .2f), b = Mathf.Clamp01((_newsT - 1.7f) / .22f);
            _news.anchoredPosition = new Vector2(2700 * (1 - a) * (1 - a) * (1 - a) - 2700 * b * b, _newsY);
            _newsText.rectTransform.anchoredPosition = new Vector2(500 * Mathf.Pow(1 - Mathf.Clamp01((_newsT - .06f) / .3f), 3) - 14 * _newsT, 2);
            if (b >= 1) _news.gameObject.SetActive(false);
        }

        // ---------------- the title of a day ----------------

        RectTransform _titleRoot, _titleBox, _barA, _barB; Text _titleDay, _titleName; Image _titleLine; float _titleT; bool _titleOut;
        void BuildTitle()
        {
            _titleRoot = Ui.Fill(Root, "Title");
            _barA = Ui.Pic(_titleRoot, null, new Vector2(.5f, 1), Vector2.zero, new Vector2(3600, 400), Comic.Ink, new Vector2(.5f, 0)).rectTransform; _barB = Ui.Pic(_titleRoot, null, new Vector2(.5f, 0), Vector2.zero, new Vector2(3600, 400), Comic.Ink, new Vector2(.5f, 1)).rectTransform;
            _titleBox = Ui.Node(_titleRoot, "Box", new Vector2(0, 0), new Vector2(0, 0), new Vector2(10, 10));
            var left = new Vector2(0, .5f);
            var tag = Ui.Pic(_titleBox, "plate_bone", Ui.Mid, new Vector2(110, 350), new Vector2(236, 88), Comic.Yellow, left).rectTransform;
            tag.localRotation = Quaternion.Euler(0, 0, 2.2f);
            _titleDay = Ui.Label(tag, "", 48, Ui.Mid, new Vector2(0, 1), new Vector2(230, 70), Comic.Ink, TextAnchor.MiddleCenter, true);
            _titleName = Ui.Label(_titleBox, "", 150, Ui.Mid, new Vector2(104, 226), new Vector2(1900, 180), Comic.Cream, TextAnchor.MiddleLeft, true, 7, left);
            _titleName.rectTransform.localRotation = Quaternion.Euler(0, 0, 1.2f);
            _titleLine = Ui.Pic(_titleBox, null, Ui.Mid, new Vector2(112, 136), new Vector2(900, 12), Comic.Red, left);
            _titleLine.rectTransform.localRotation = Quaternion.Euler(0, 0, 1.2f);
            _titleRoot.gameObject.SetActive(false);
        }

        public void ShowTitle(string day, string name)
        {
            _titleDay.text = day; _titleName.text = name; _titleT = 0; _titleOut = false;
            ((RectTransform)_titleDay.transform.parent).sizeDelta = new Vector2(Mathf.Max(236, _titleDay.preferredWidth + 56), 88);
            _titleLine.rectTransform.sizeDelta = new Vector2(_titleName.preferredWidth + 10, 12);
            _titleRoot.gameObject.SetActive(true); TickTitle(0);
        }
        public void HideTitle(bool now = false) { if (now) _titleRoot.gameObject.SetActive(false); else if (!_titleOut) { _titleOut = true; _titleT = 0; } }

        void TickTitle(float dt)
        {
            if (!_titleRoot.gameObject.activeSelf) return;
            _titleT += dt;
            float Ease(float at, float len) { float q = 1 - Mathf.Clamp01((_titleT - at) / len); return 1 - q * q * q; }
            float a = _titleOut ? 1 - Ease(0, .28f) : Ease(0, .45f), b = _titleOut ? a : Ease(.18f, .4f);
            _barA.anchoredPosition = new Vector2(0, -84 * a); _barB.anchoredPosition = new Vector2(0, 84 * a);
            _titleBox.anchoredPosition = new Vector2(Mathf.Max(0, _safe.x) - 2200 * (1 - b) + (_titleOut ? 0 : 7 * _titleT), 0);
            if (_titleOut && _titleT > .3f) _titleRoot.gameObject.SetActive(false);
        }

        // ---------------- whose turn ----------------

        RectTransform _band; Image _face, _edgeA, _edgeB; Text _title, _name, _sky, _tap; Image _dim;
        void BuildCurtain()
        {
            var root = Ui.Fill(Root, "Turn");
            _dim = Ui.Cover(root, "Dim", new Color(.05f, .04f, .045f, .5f));
            _band = Ui.Pic(root, null, Ui.Mid, Vector2.zero, new Vector2(3400, 330), Comic.Ink).rectTransform;
            _band.localRotation = Quaternion.Euler(0, 0, 2.2f);
            _edgeA = Ui.Pic(_band, null, new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(3400, 12), Comic.Red); _edgeB = Ui.Pic(_band, null, new Vector2(.5f, 0), new Vector2(0, 14), new Vector2(3400, 12), Comic.Red);
            _face = Ui.Pic(_band, "face_nyuh", Ui.Mid, new Vector2(-430, 26), new Vector2(430, 330));
            _title = Ui.Label(_band, "", 96, Ui.Mid, new Vector2(170, 62), new Vector2(900, 120), Comic.Cream, TextAnchor.MiddleCenter, true);
            _name = Ui.Label(_band, "", 50, Ui.Mid, new Vector2(170, -30), new Vector2(900, 60), Comic.Yellow);
            _sky = Ui.Label(_band, "", 29, Ui.Mid, new Vector2(170, -92), new Vector2(900, 44), Comic.Bone);
            _tap = Ui.Label(root, "Нажмите, чтобы начать", 36, new Vector2(.5f, 0), new Vector2(0, 170), new Vector2(900, 60), Comic.Cream, TextAnchor.MiddleCenter, false, 2.5f);
            Curtain = root.gameObject; Curtain.SetActive(false);
        }

        public void ShowTurn(int team, string title, string who, string name, string sky, bool wait)
        {
            Curtain.SetActive(true); _curtainT = 0;
            _dim.color = new Color(.05f, .04f, .045f, wait ? .5f : .22f);
            _edgeA.color = _edgeB.color = Comic.Team(team);
            _title.text = title; _name.text = name; _sky.text = sky; _face.sprite = Comic.Get("face_" + who).Sprite;
            _tap.gameObject.SetActive(wait);
            TickCurtain(0);
        }

        void TickCurtain(float dt)
        {
            if (!Curtain.activeSelf) return;
            _curtainT += dt;
            float u = Mathf.Clamp01(_curtainT / .22f), k = 1 - (1 - u) * (1 - u) * (1 - u);
            _band.anchoredPosition = new Vector2(Mathf.Lerp(-2600, 0, k), 30);
            _face.rectTransform.anchoredPosition = new Vector2(-430 - 500 * Mathf.Pow(1 - Mathf.Clamp01((_curtainT - .08f) / .28f), 3), 26);
            _tap.color = Comic.A(Comic.Cream, .65f + .35f * Mathf.Sin(_curtainT * 5));
        }

        // ---------------- pause and settings ----------------

        public Btn BtnResume, BtnPauseSettings, BtnToMenu, BtnRestart;
        public Btn BtnMusic, BtnSfx, BtnVibro, BtnShake, BtnHints, BtnMusicMinus, BtnMusicPlus, BtnSfxMinus, BtnSfxPlus, BtnSettingsDone, BtnAbout, BtnAboutDone, BtnReset;
        Image[] _musicBars, _sfxBars;

        RectTransform Panel(string name, Vector2 size, string title, out RectTransform card)
        {
            var dim = Ui.Cover(Root, name, new Color(.05f, .04f, .045f, .72f)).rectTransform;
            card = Ui.Pic(dim, "plate", Ui.Mid, Vector2.zero, size).rectTransform;
            Ui.Label(card, title, 66, new Vector2(.5f, 1), new Vector2(0, -72), new Vector2(size.x, 90), Comic.Yellow, TextAnchor.MiddleCenter, true);
            return dim;
        }

        void BuildPause()
        {
            PauseGo = Panel("Pause", new Vector2(660, 700), "ПЕРЕДЫШКА", out var c).gameObject;
            BtnResume = Ui.Button(c, Ui.Mid, new Vector2(0, 140), new Vector2(500, 116), "Продолжить", 42, plate: "plate_red");
            BtnRestart = Ui.Button(c, Ui.Mid, new Vector2(0, 10), new Vector2(500, 104), "Начать заново", 36, plate: "plate_dim");
            BtnPauseSettings = Ui.Button(c, Ui.Mid, new Vector2(0, -110), new Vector2(500, 104), "Настройки", 36, plate: "plate_dim");
            BtnToMenu = Ui.Button(c, Ui.Mid, new Vector2(0, -230), new Vector2(500, 104), "Выйти в меню", 36, plate: "plate_dim");
            PauseGo.SetActive(false);
        }

        void BuildSettings()
        {
            SettingsGo = Panel("Settings", new Vector2(1060, 980), "НАСТРОЙКИ", out var c).gameObject;
            float y = 300;
            Btn Toggle(string label)
            {
                Ui.Label(c, label, 38, Ui.Mid, new Vector2(-190, y), new Vector2(560, 80), Comic.Cream, TextAnchor.MiddleLeft);
                var b = Ui.Button(c, Ui.Mid, new Vector2(300, y), new Vector2(220, 82), "", 34);
                y -= 98; return b;
            }
            void Volume(string label, out Btn minus, out Btn plus, out Image[] bars)
            {
                Ui.Label(c, label, 32, Ui.Mid, new Vector2(-190, y), new Vector2(560, 80), Comic.Bone, TextAnchor.MiddleLeft);
                minus = Ui.Button(c, Ui.Mid, new Vector2(56, y), new Vector2(84, 76), "–", 46, plate: "plate_dim"); plus = Ui.Button(c, Ui.Mid, new Vector2(446, y), new Vector2(84, 76), "+", 46, plate: "plate_dim");
                bars = new Image[10];
                for (int i = 0; i < 10; i++) bars[i] = Ui.Pic(c, null, Ui.Mid, new Vector2(122 + i * 28.7f, y - 24), new Vector2(19, 14 + i * 4), Color.white, new Vector2(.5f, 0));
                y -= 98;
            }
            BtnMusic = Toggle("Музыка"); Volume("Громкость музыки", out BtnMusicMinus, out BtnMusicPlus, out _musicBars);
            BtnSfx = Toggle("Звуки"); Volume("Громкость звуков", out BtnSfxMinus, out BtnSfxPlus, out _sfxBars);
            BtnVibro = Toggle("Вибрация"); BtnShake = Toggle("Тряска экрана"); BtnHints = Toggle("Подсказки");
            BtnAbout = Ui.Button(c, Ui.Mid, new Vector2(-292, -412), new Vector2(360, 100), "Об игре", 36, plate: "plate_dim"); BtnAbout.Label.rectTransform.anchoredPosition = new Vector2(38, 0);
            Ui.Pic(BtnAbout.Rt, "ic_info", new Vector2(0, .5f), new Vector2(66, 0), new Vector2(66, 66));
            BtnSettingsDone = Ui.Button(c, Ui.Mid, new Vector2(196, -412), new Vector2(512, 100), "Готово", 40, plate: "plate_red");
            SettingsGo.SetActive(false);
        }

        Text _reset;
        void BuildAbout()
        {
            AboutGo = Panel("About", new Vector2(1180, 980), "ОБ ИГРЕ", out var c).gameObject;
            Ui.Pic(c, "logo", Ui.Mid, new Vector2(0, 262), new Vector2(560, 220));
            void Line(string s, float y, float h, int size, Color col)
            {
                var t = Ui.Label(c, s, size, Ui.Mid, new Vector2(0, y), new Vector2(1060, h), col); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.lineSpacing = 1.05f;
            }
            Line($"Версия {Application.version}", 132, 40, 30, Comic.Yellow);
            Line("Игра про кротов, порох и добрососедские отношения. Ни один крот не пострадал: каждый потом выбрался и потребовал реванша.", 58, 90, 31, Comic.Cream);
            Line("Игра не собирает никаких данных и не выходит в интернет. Прогресс и настройки хранятся на этом устройстве и в вашей резервной копии Android, если она включена.", -52, 90, 31, Comic.Bone);
            Line("Сделано на Unity. Шрифт Rubik (The Rubik Project Authors, SIL Open Font License 1.1). Звуковой банк FluidR3 GM (Frank Wen, лицензия MIT).", -170, 120, 27, Comic.Hex("b5a68a"));
            BtnReset = Ui.Button(c, Ui.Mid, new Vector2(-250, -412), new Vector2(560, 100), "", 32, plate: "plate_dim"); _reset = BtnReset.Label;
            BtnAboutDone = Ui.Button(c, Ui.Mid, new Vector2(296, -412), new Vector2(440, 100), "Готово", 40, plate: "plate_red");
            AboutGo.SetActive(false);
        }

        /// <param name="stage">0 = offers to forget the progress, 1 = asks again, 2 = done.</param>
        public void AskReset(int stage)
        {
            _reset.text = stage == 0 ? "Сбросить прогресс" : stage == 1 ? "Точно? Звёзды пропадут!" : "Начинаем с нуля";
            _reset.color = stage == 1 ? Comic.Yellow : Comic.Cream; BtnReset.Plate.sprite = Comic.Get(stage == 1 ? "plate_red" : "plate_dim").Sprite;
        }

        /// <summary>Shows the current settings on the panel's buttons.</summary>
        public void RefreshSettings()
        {
            void Set(Btn b, bool on) { b.Label.text = on ? "Да" : "Нет"; b.Label.color = on ? Comic.Ink : Comic.Hex("9b8f80"); b.Plate.sprite = Comic.Get(on ? "plate_bone" : "plate_dim").Sprite; }
            Set(BtnMusic, Settings.Music); Set(BtnSfx, Settings.Sfx); Set(BtnVibro, Settings.Vibration); Set(BtnShake, Settings.Shake); Set(BtnHints, Settings.Hints);
            for (int i = 0; i < 10; i++)
            {
                _musicBars[i].color = i < Mathf.RoundToInt(Settings.MusicVolume * 10) ? Comic.Yellow : new Color(.24f, .20f, .19f);
                _sfxBars[i].color = i < Mathf.RoundToInt(Settings.SfxVolume * 10) ? Comic.Yellow : new Color(.24f, .20f, .19f);
            }
        }
    }
}
