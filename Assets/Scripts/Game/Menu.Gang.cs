using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Krotoboom.Game
{
    /// <summary>The page of the player's own gang, and the pay-sheet beside the results.</summary>
    public sealed partial class Menu
    {
        static readonly Color Dark = Comic.Hex("171011"), Faint = Comic.Hex("8b7f70"), Track = Comic.Hex("3a2a28");

        /// <summary>1240 as "1 240", the way it is written in Russian.</summary>
        static string Coins(int n) => n < 1000 ? n.ToString() : $"{n / 1000}\u00a0{n % 1000:000}";

        /// <summary>How far a mole is to its next rank.</summary>
        sealed class Bar
        {
            readonly RectTransform _fill; readonly float _w;
            public Bar(Transform parent, Vector2 anchor, Vector2 pos, float w, float h)
            {
                _w = w; var back = Ui.Pic(parent, null, anchor, pos, new Vector2(w, h), Track).rectTransform;
                _fill = Ui.Pic(back, null, new Vector2(0, .5f), Vector2.zero, new Vector2(0, h), Comic.Red, new Vector2(0, .5f)).rectTransform;
            }
            public Color Color { set => _fill.GetComponent<Image>().color = value; }
            public void Set(int xp) => _fill.sizeDelta = new Vector2(_w * Ranks.Share(xp), _fill.sizeDelta.y);
        }

        // ---------------- the pay-sheet ----------------

        sealed class PayRow { public RectTransform Rt; public Portrait Face; public Text Name, Rank, More; public Bar Bar; public bool Raised; }
        const float PayWide = 560, PayHalf = (1000 + 20 + PayWide) * .5f;
        RectTransform _payBox, _payFoot; Text _payTotal; Btn _payGang; Payday _pay; bool _payRang;
        readonly Text[] _payWhat = new Text[7], _payCoins = new Text[7];
        readonly PayRow[] _payMole = new PayRow[3];

        void BuildPay()
        {
            var top = new Vector2(.5f, 1); var left = new Vector2(0, .5f);
            _payBox = Ui.Pic(_result, null, Ui.Mid, Vector2.zero, new Vector2(PayWide, 900), Dark).rectTransform;
            var f = Ui.Pic(_payBox, "frame", Ui.Mid, Vector2.zero, Vector2.zero).rectTransform;
            f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.offsetMin = new Vector2(-6, -6); f.offsetMax = new Vector2(6, 6);
            Ui.Label(_payBox, "ПОЛУЧКА", 60, top, new Vector2(0, -62), new Vector2(520, 80), Comic.Yellow, TextAnchor.MiddleCenter, true, 3);
            for (int i = 0; i < _payWhat.Length; i++)
            {
                _payWhat[i] = Ui.Label(_payBox, "", 30, top, Vector2.zero, new Vector2(400, 44), Comic.Cream, TextAnchor.MiddleLeft, pivot: left);
                _payCoins[i] = Ui.Label(_payBox, "", 32, top, Vector2.zero, new Vector2(140, 44), Comic.Yellow, TextAnchor.MiddleRight, pivot: new Vector2(1, .5f));
            }
            _payFoot = Ui.Node(_payBox, "Foot", top, Vector2.zero, new Vector2(PayWide, 10));
            Ui.Pic(_payFoot, null, Ui.Mid, new Vector2(0, -2), new Vector2(PayWide - 80, 3), Comic.Hex("5c4a42"));
            Ui.Label(_payFoot, "Всего", 42, Ui.Mid, new Vector2(-PayWide * .5f + 40, -42), new Vector2(240, 60), Comic.Cream, TextAnchor.MiddleLeft, true, pivot: left);
            _payTotal = Ui.Label(_payFoot, "", 50, Ui.Mid, new Vector2(PayWide * .5f - 40, -42), new Vector2(240, 60), Comic.Yellow, TextAnchor.MiddleRight, true, pivot: new Vector2(1, .5f));
            _payPurse = Ui.Pic(_payFoot, "ic_coin", Ui.Mid, new Vector2(80, -43), new Vector2(56, 56));
            for (int i = 0; i < 3; i++)
            {
                var r = _payMole[i] = new PayRow { Rt = Ui.Node(_payFoot, "Mole", Ui.Mid, new Vector2(0, -130 - i * 98), new Vector2(PayWide - 60, 92)) };
                r.Face = new Portrait(r.Rt, left, new Vector2(62, 0), new Vector2(116, 88));
                r.Name = Ui.Label(r.Rt, "", 30, left, new Vector2(136, 26), new Vector2(200, 40), Comic.Cream, TextAnchor.MiddleLeft, pivot: left);
                r.More = Ui.Label(r.Rt, "", 26, new Vector2(1, .5f), new Vector2(-10, 26), new Vector2(200, 40), Faint, TextAnchor.MiddleRight, pivot: new Vector2(1, .5f));
                r.Rank = Ui.Label(r.Rt, "", 26, left, new Vector2(136, -6), new Vector2(340, 36), Faint, TextAnchor.MiddleLeft, pivot: left);
                r.Bar = new Bar(r.Rt, left, new Vector2(136 + 177, -33), 354, 10);
            }
            _payGang = Ui.Button(_payBox, new Vector2(.5f, 0), new Vector2(0, 80), new Vector2(PayWide - 80, 104), "Банда", 40);
        }
        Image _payPurse;

        void ShowPay(Payday p, bool level)
        {
            _pay = p; _payRang = false;
            _payBox.gameObject.SetActive(p != null);
            _resBox.anchoredPosition = Vector2.zero;
            if (p == null) return;
            var rows = new List<(string what, string coins)>();
            foreach (var l in p.Lines) rows.Add((l.what, l.coins > 0 ? "+" + l.coins : ""));
            if (p.Gift != null) rows.Add(($"Новая шапка: {p.Gift.Name}", ""));
            const float step = 42; float y = -136;
            for (int i = 0; i < _payWhat.Length; i++)
            {
                bool on = i < rows.Count; _payWhat[i].enabled = _payCoins[i].enabled = on;
                if (!on) continue;
                _payWhat[i].text = rows[i].what; _payCoins[i].text = rows[i].coins; _payWhat[i].color = p.Gift != null && i == rows.Count - 1 ? Comic.Yellow : Comic.Cream;
                _payWhat[i].rectTransform.anchoredPosition = new Vector2(-PayWide * .5f + 40, y); _payCoins[i].rectTransform.anchoredPosition = new Vector2(PayWide * .5f - 40, y);
                y -= step;
            }
            _payFoot.anchoredPosition = new Vector2(0, y + 8);
            bool grew = false; foreach (var m in p.Moles) grew |= m.After > m.Before;
            for (int i = 0; i < 3; i++)
            {
                var r = _payMole[i]; bool on = grew && i < p.Moles.Count; r.Rt.gameObject.SetActive(on); r.Raised = false;
                if (!on) continue;
                var m = p.Moles[i];
                r.Face.Show(m.Who); r.Name.text = Gang.NameOf(m.Who); r.More.text = "+" + (m.After - m.Before) + " опыта";
                r.Rank.text = Ranks.Name(m.Before); r.Rank.color = Faint; r.Bar.Set(m.Before);
            }
            float need = -y + 88 + (grew ? 98 * p.Moles.Count + 6 : 0) + 142;
            _payBox.sizeDelta = new Vector2(PayWide, Mathf.Max(need, level ? 900 : 0));
            _payGang.Label.text = "Банда";
            TickPay();
        }

        /// <summary>Both cards stand side by side, moved as a pair.</summary>
        void LayPay(float shift)
        {
            _resBox.anchoredPosition = new Vector2(shift - PayHalf + 500, 0); _payBox.anchoredPosition = new Vector2(shift + PayHalf - PayWide * .5f, 0);
        }

        void TickPay()
        {
            if (_pay == null) return;
            float s = Bounce(_t - .12f); _payBox.localScale = new Vector3(s, s, 1);
            float u = Mathf.Clamp01((_t - .5f) / 1.1f), e = 1 - (1 - u) * (1 - u);
            _payTotal.text = Coins(Mathf.RoundToInt(_pay.Total * e));
            _payPurse.rectTransform.anchoredPosition = new Vector2(PayWide * .5f - 40 - _payTotal.preferredWidth - 42, -43);
            if (u >= 1 && !_payRang) { _payRang = true; if (_pay.Total > 0) Sound.Ui("clang", .5f, 1.6f); if (_pay.Gift != null) Sound.Ui("star"); }
            for (int i = 0; i < 3 && i < _pay.Moles.Count; i++)
            {
                var r = _payMole[i]; var m = _pay.Moles[i];
                if (!r.Rt.gameObject.activeSelf) continue;
                float q = Mathf.Clamp01((_t - 1.6f - i * .25f) / .7f); int xp = Mathf.RoundToInt(Mathf.Lerp(m.Before, m.After, q));
                r.Bar.Set(xp);
                if (r.Raised || Ranks.Of(xp) == Ranks.Of(m.Before)) continue;
                r.Raised = true; r.Rank.text = "Новое звание: " + Ranks.Name(m.After); r.Rank.color = Comic.Yellow;
                Sound.Ui("star", 1, 1.2f); Sound.Vibrate(40, .6f);
            }
        }

        // ---------------- the page of the gang ----------------

        sealed class HatCell { public Btn B; public Hat Hat; public Image Pic, Coin; public Text Price; }
        sealed class Plate { public Btn B; public Text Name, Rank, Run; public Bar Bar; public MoleView V; }
        RectTransform _gang, _gangSide; Btn _gangBack, _gangDo, _gangName; Text _gangCoins, _gangHat; Image _gangPurse, _doCoin; RectTransform _gangCoinPlate;
        readonly List<HatCell> _hats = new List<HatCell>(); readonly Plate[] _plates = new Plate[3];
        int _who; string _look;     // whose looks are being chosen, and the hat that is tried on (null = its own)
        const float SideWide = 790, SideEdge = 30;
        public bool OnGang => _gang.gameObject.activeSelf;

        void BuildGang()
        {
            _gang = Ui.Fill(_hud.Menus, "Gang");
            var tl = new Vector2(0, 1); var tr = new Vector2(1, 1); var low = new Vector2(.5f, 0);
            _gangBack = Ui.Button(_gang, tl, new Vector2(98, -80), new Vector2(124, 104), icon: "ic_left", iconSize: .5f);
            Ui.Label(_gang, "БАНДА", 76, tl, new Vector2(190, -80), new Vector2(500, 100), Comic.Yellow, TextAnchor.MiddleLeft, true, 4, new Vector2(0, .5f));
            _gangSide = Ui.Node(_gang, "Side", new Vector2(1, .5f), new Vector2(-SideEdge, 0), new Vector2(SideWide, 1080), new Vector2(1, .5f));
            _gangCoinPlate = Ui.Pic(_gang, "plate", tr, new Vector2(-SideEdge, -80), new Vector2(300, 104), null, new Vector2(1, .5f)).rectTransform;
            _gangPurse = Ui.Pic(_gangCoinPlate, "ic_coin", new Vector2(0, .5f), new Vector2(64, 0), new Vector2(60, 60));
            _gangCoins = Ui.Label(_gangCoinPlate, "", 46, new Vector2(0, .5f), new Vector2(106, 1), new Vector2(180, 70), Comic.Yellow, TextAnchor.MiddleLeft, true, pivot: new Vector2(0, .5f));

            const float w = 190, h = 164, gap = 10;
            for (int i = 0; i <= Hats.All.Length; i++)
            {
                var c = new HatCell { Hat = i == 0 ? null : Hats.All[i - 1] };
                c.B = Ui.Button(_gangSide, new Vector2(0, 1), new Vector2(w * .5f + i % 4 * (w + gap), -152 - h * .5f - i / 4 * (h + gap)), new Vector2(w, h), plate: null);
                c.B.Plate.color = Comic.Hex("241617");
                Ui.Pic(c.B.Rt, "frame_dim", Ui.Mid, Vector2.zero, new Vector2(w, h));
                c.Pic = Ui.Pic(c.B.Rt, c.Hat == null ? "nyuh_hat" : "hat_" + c.Hat.Id, new Vector2(.5f, 1), new Vector2(0, -66), new Vector2(146, 98)); c.Pic.type = Image.Type.Simple; c.Pic.preserveAspect = true;
                c.Coin = Ui.Pic(c.B.Rt, "ic_coin", low, new Vector2(-40, 30), new Vector2(32, 32));
                c.Price = Ui.Label(c.B.Rt, "", 25, low, new Vector2(0, 30), new Vector2(w - 20, 36), Comic.Yellow);
                _hats.Add(c);
            }
            _gangHat = Ui.Label(_gangSide, "", 36, low, new Vector2(0, 192), new Vector2(SideWide, 50), Comic.Cream);
            _gangDo = Ui.Button(_gangSide, low, new Vector2(-132, 98), new Vector2(526, 124), "", 48, plate: "plate_red");
            _doCoin = Ui.Pic(_gangDo.Rt, "ic_coin", Ui.Mid, Vector2.zero, new Vector2(54, 54));
            _gangName = Ui.Button(_gangSide, low, new Vector2(269, 98), new Vector2(252, 124), "Имя", 40);

            for (int i = 0; i < 3; i++)
            {
                var p = _plates[i] = new Plate { B = Ui.Button(_gang, new Vector2(0, 0), Vector2.zero, new Vector2(320, 178), plate: "plate_dim") };
                var top = new Vector2(.5f, 1);
                p.Name = Ui.Label(p.B.Rt, "", 38, top, new Vector2(0, -36), new Vector2(300, 50), Comic.Cream, TextAnchor.MiddleCenter, true);
                p.Rank = Ui.Label(p.B.Rt, "", 27, top, new Vector2(0, -76), new Vector2(300, 40), Comic.Bone);
                p.Bar = new Bar(p.B.Rt, top, new Vector2(0, -108), 240, 12);
                p.Run = Ui.Label(p.B.Rt, "", 23, top, new Vector2(0, -141), new Vector2(300, 34), Comic.Hex("b5a68a"));
            }
            _gang.gameObject.SetActive(false);
        }

        public void ShowGang()
        {
            Hide(); _t = 0;
            _gang.gameObject.SetActive(true);
            _look = Gang.HatOf(Gang.Heroes[_who]);
            LayGang(); DressGang();
        }

        /// <summary>For pictures: this one tries on that hat.</summary>
        public void DebugLook(int who, string hat) { _who = who; _look = hat; DressGang(); }

        /// <summary>The three stand in what the shop leaves of the screen.</summary>
        void LayGang()
        {
            _wide = _hud.Root.rect.width;
            float left = 40, right = _wide - SideWide - SideEdge - 40, step = Mathf.Min(420, (right - left) / 3), mid = (left + right) * .5f;
            Stage.Clear(); Stage.Strip = 236; Stage.Dim = .45f; Stage.Show(true);
            for (int i = 0; i < 3; i++)
            {
                float x = mid + (i - 1) * step;
                _plates[i].B.Rt.anchoredPosition = new Vector2(x - Mathf.Max(0, (_hud.Root.rect.width - _gang.rect.width) * .5f), 122); _plates[i].B.Rt.sizeDelta = new Vector2(step - 14, 178);
                _plates[i].V = Stage.Add(Gang.Heroes[i], x - _wide * .5f, 218, 1);
                _plates[i].V.Zoom = i == _who ? 1.22f : .94f;
            }
            _plates[_who].V.Wear(_look);
        }

        void DressGang()
        {
            string me = Gang.Heroes[_who], worn = Gang.HatOf(me);
            _gangCoins.text = Coins(Gang.Coins);
            float cw = 106 + _gangCoins.preferredWidth + 44; _gangCoinPlate.sizeDelta = new Vector2(Mathf.Max(220, cw), 104);
            for (int i = 0; i < 3; i++)
            {
                var p = _plates[i]; string who = Gang.Heroes[i]; int xp = Gang.Xp(who), run = Gang.Run(who);
                p.B.Plate.sprite = Comic.Get(i == _who ? "plate_red" : "plate_dim").Sprite;
                p.Name.text = Gang.NameOf(who); p.Name.color = i == _who ? Comic.Yellow : Comic.Cream;
                p.Rank.text = Ranks.Name(xp); p.Bar.Set(xp); p.Bar.Color = i == _who ? Comic.Yellow : Comic.Red;
                p.Run.text = run > 1 ? $"цел {run} {Plural(run, "бой", "боя", "боёв")} подряд" : run == 1 ? "цел 1 бой" : xp > 0 ? "в прошлом бою погиб" : "ещё не воевал";
                p.V.Wear(i == _who ? _look : Gang.HatOf(who));
            }
            _hats[0].Pic.sprite = Comic.Get(me + "_hat").Sprite;
            foreach (var c in _hats)
            {
                string id = c.Hat?.Id; bool has = Gang.Has(id), on = worn == id;
                var frame = c.B.Rt.GetChild(0).GetComponent<Image>();
                frame.sprite = Comic.Get(_look == id ? "frame_red" : on ? "frame" : "frame_dim").Sprite;
                c.Pic.color = has || c.Hat.Drown == 0 ? Color.white : new Color(.45f, .43f, .42f);
                bool sale = !has && c.Hat.Price > 0; c.Coin.enabled = sale;
                c.Price.text = on ? "надета" : has ? "есть" : sale ? Coins(c.Hat.Price) : $"{Mathf.Min(Gang.Sunk, c.Hat.Drown)} из {c.Hat.Drown}";
                c.Price.color = on ? Comic.Yellow : has ? Faint : sale ? Gang.Coins >= c.Hat.Price ? Comic.Yellow : Comic.Hex("c98a5a") : Comic.Hex("ff8a6a");
                c.Price.rectTransform.anchoredPosition = new Vector2(sale ? 19 : 0, 30);
                c.Coin.rectTransform.anchoredPosition = new Vector2(19 - c.Price.preferredWidth * .5f - 22, 30);
            }
            var h = Hats.Find(_look); bool mine = Gang.Has(_look), buy = !mine && h.Price > 0, can = mine ? _look != worn : buy && Gang.Coins >= h.Price;
            _gangHat.text = h == null ? "Своя шапка" : mine || buy ? h.Name : $"{h.Name}: утопите врагов, {Mathf.Min(Gang.Sunk, h.Drown)} из {h.Drown}";
            _gangDo.Label.text = mine ? _look == worn ? "Надета" : "Надеть" : buy ? can ? "Купить: " + Coins(h.Price) : "Не хватает " + Coins(h.Price - Gang.Coins) : "Не продаётся";
            _gangDo.Label.fontSize = buy ? 42 : 48;
            _gangDo.Plate.sprite = Comic.Get(can ? "plate_red" : "plate_dim").Sprite; _gangDo.Label.color = can ? Comic.Cream : Faint;
            _doCoin.enabled = buy; _gangDo.Label.rectTransform.anchoredPosition = new Vector2(buy ? -34 : 0, 0);
            _doCoin.rectTransform.anchoredPosition = new Vector2(_gangDo.Label.preferredWidth * .5f, 0);
        }

        MenuAct TapGang(Vector2 p)
        {
            if (_keys != null) return MenuAct.None;     // the letters lie over the page
            if (_gangBack.Tap(p)) return MenuAct.Home;
            for (int i = 0; i < 3; i++)
                if (_plates[i].B.Tap(p) || OnMole(i, p)) { if (_who != i) { _who = i; _look = Gang.HatOf(Gang.Heroes[i]); DressGang(); Sound.Ui("select"); } return MenuAct.None; }
            foreach (var c in _hats)
                if (c.B.Tap(p)) { _look = c.Hat?.Id; DressGang(); Sound.Ui("select"); return MenuAct.None; }
            if (_gangName.Tap(p)) { AskName(); return MenuAct.None; }
            if (!_gangDo.Tap(p)) return MenuAct.None;
            string me = Gang.Heroes[_who];
            if (Gang.Has(_look))
            {
                if (Gang.HatOf(me) == _look) { Sound.Ui("deny"); return MenuAct.None; }
                Gang.Wear(me, _look); Sound.Ui("pop");
            }
            else if (Gang.Buy(Hats.Find(_look))) { Gang.Wear(me, _look); Sound.Ui("clang", .6f, 1.5f); Sound.Ui("star"); Sound.Vibrate(40, .6f); }
            else Sound.Ui("deny");
            DressGang(); return MenuAct.None;
        }

        bool OnMole(int i, Vector2 p)
        {
            var rt = _plates[i].B.Rt; RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, p, Ui.HitCamera, out var l);
            return Mathf.Abs(l.x) < rt.rect.width * .5f && l.y > rt.rect.yMax && l.y < rt.rect.yMax + 420;
        }

        void TickGang(float dt)
        {
            for (int i = 0; i < 3; i++) { var v = _plates[i].V; v.Zoom = Mathf.Lerp(v.Zoom, i == _who ? 1.22f : .94f, 1 - Mathf.Exp(-dt * 14)); }
            if (_keys == null) return;
            if (_keys.status == TouchScreenKeyboard.Status.Visible) return;
            if (_keys.status == TouchScreenKeyboard.Status.Done) { Gang.Rename(_named, _keys.text); Sound.Ui("pop"); }
            _keys = null; DressGang();
        }

        // ---------------- names ----------------

        TouchScreenKeyboard _keys; string _named;
        static readonly string[] Nicks = { "Штырь", "Фугас", "Косой", "Шнур", "Кирпич", "Ржавый", "Гвоздь", "Лом", "Шрам", "Капсюль", "Бугор", "Сапёр" };

        void AskName()
        {
            _named = Gang.Heroes[_who]; Sound.Ui("click");
            if (TouchScreenKeyboard.isSupported)
            {
                _keys = TouchScreenKeyboard.Open(Gang.NameOf(_named), TouchScreenKeyboardType.Default, false, false, false, false, "Имя крота, до 10 букв", MoleNames.Longest);
                return;
            }
            string n; do n = Nicks[Random.Range(0, Nicks.Length)]; while (n == Gang.NameOf(_named));     // no letters to tap here: chance gives the name
            Gang.Rename(_named, n); DressGang();
        }
    }
}
