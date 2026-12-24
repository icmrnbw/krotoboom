using UnityEngine;
using UnityEngine.UI;

namespace Krotoboom.Game
{
    /// <summary>
    /// Teaches a newcomer with a glove that does what a finger should do: first the slingshot, then the arsenal,
    /// then walking. Each thing is shown until it has been done once and never again.
    /// </summary>
    public sealed class Coach
    {
        public enum Step { None = 0, Aim = 1, Arsenal = 2, Walk = 4 }

        static int _done = -1;
        static int Done { get { if (_done < 0) _done = PlayerPrefs.GetInt("coach", 0); return _done; } }
        /// <summary>For the tests: nobody needs lessons.</summary>
        public static bool Off;
        public static bool Knows(Step s) => Off || (Done & (int)s) != 0;
        public static void Learned(Step s) { if (Knows(s)) return; _done = Done | (int)s; PlayerPrefs.SetInt("coach", _done); PlayerPrefs.Save(); }
        static int _told;
        /// <summary>One more turn with the lesson about walking on the screen: whoever keeps ignoring it knows better.</summary>
        public static void ToldToWalk() { if (++_told > 3) Learned(Step.Walk); }
        public static void Forget() { _done = _shots = _told = 0; PlayerPrefs.DeleteKey("coach"); PlayerPrefs.DeleteKey("shots"); }

        static int _shots = -1; const int Enough = 6;
        static int Shots { get { if (_shots < 0) _shots = PlayerPrefs.GetInt("shots", 0); return _shots; } }
        /// <summary>Has aimed so often that the line about how to aim is only in the way.</summary>
        public static bool Skilled => Off || Shots >= Enough;
        public static void Shot() { if (Skilled) return; _shots = Shots + 1; PlayerPrefs.SetInt("shots", _shots); PlayerPrefs.Save(); }

        readonly Hud _hud;
        readonly RectTransform _root, _plate, _hand;
        readonly Text _text; readonly Image _glove;
        readonly Image[] _band = new Image[7], _arc = new Image[8];
        Step _step; float _t, _show;

        public Coach(Hud hud)
        {
            _hud = hud;
            _root = Ui.Fill(hud.Match, "Coach"); _root.SetSiblingIndex(0);
            for (int i = 0; i < _band.Length; i++) _band[i] = Ui.Pic(_root, "aimdot", Ui.Mid, Vector2.zero, new Vector2(22, 22), Comic.Cream);
            for (int i = 0; i < _arc.Length; i++) _arc[i] = Ui.Pic(_root, "aimdot", Ui.Mid, Vector2.zero, new Vector2(30, 30) * (1 - i * .055f), Comic.Yellow);
            _glove = Ui.Pic(_root, "ic_hand", Ui.Mid, Vector2.zero, new Vector2(150, 150), null, new Vector2(.42f, .93f)); // turns about its fingertip
            _hand = _glove.rectTransform;
            _plate = Ui.Pic(_root, "plate_bone", new Vector2(.5f, 1), new Vector2(0, -206), new Vector2(700, 84)).rectTransform;
            _text = Ui.Label(_plate, "", 38, Ui.Mid, new Vector2(0, 1), new Vector2(1500, 70), Comic.Ink);
            _root.gameObject.SetActive(false);
        }

        /// <summary>Is the hand on the screen, so that the usual line of advice may step back?</summary>
        public bool Busy => _step != Step.None;

        /// <param name="step">What to show now, None = nothing.</param>
        /// <param name="mole">Where the active mole holds its weapon.</param>
        /// <param name="foe">1 if the enemy is on the right, -1 if on the left.</param>
        public void Tick(Step step, Camera cam, Vector3 mole, int foe, float dt)
        {
            if (step != _step)
            {
                _step = step; _t = 0;
                if (step != Step.None)
                {
                    _show = 0; _root.gameObject.SetActive(true);
                    _text.text = step switch { Step.Aim => "Потяните от крота назад и отпустите", Step.Arsenal => "Здесь целый арсенал. Выбирайте погромче", _ => "Кроты умеют ходить и прыгать" };
                    _plate.sizeDelta = new Vector2(_text.preferredWidth + 84, 84);
                }
            }
            _t += dt;
            _show = Mathf.MoveTowards(_show, step == Step.None ? 0 : 1, dt * 5);
            if (_show <= 0) { if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false); return; }
            if (step == Step.None) { _plate.localScale = new Vector3(_show, _show, 1); Hide(); return; }
            float pop = _show < 1 ? Mathf.Lerp(.3f, 1.08f, _show) : 1 + .012f * Mathf.Sin(_t * 4);
            _plate.localScale = new Vector3(pop, pop, 1);
            switch (step)
            {
                case Step.Aim: Pull(cam, mole, foe); break;
                case Step.Arsenal: Point(_hud.BtnWeapon.Rt, 0); break;
                default: Point(Mathf.Repeat(_t, 3.2f) < 1.6f ? _hud.BtnRight.Rt : _hud.BtnLeft.Rt, 0); break;
            }
        }

        void Hide() { _glove.enabled = false; foreach (var d in _band) d.enabled = false; foreach (var d in _arc) d.enabled = false; }

        /// <summary>The slingshot: down on the mole, back, a moment of rest, off it goes.</summary>
        void Pull(Camera cam, Vector3 mole, int foe)
        {
            const float press = .45f, pull = 1.0f, rest = .45f, fly = .75f;
            float t = Mathf.Repeat(_t, press + pull + rest + fly + .35f);
            var v = cam.WorldToViewportPoint(mole); var s = _hud.Root.rect.size;
            Vector2 at = new Vector2((v.x - .5f) * s.x - (_hud.Match.offsetMin.x + _hud.Match.offsetMax.x) * .5f, (v.y - .5f) * s.y);
            float u = Mathf.Clamp01((t - press) / pull); u = u * u * (3 - 2 * u);
            var back = new Vector2(-foe * 270, -118) * u;
            bool gone = t > press + pull + rest; float f = Mathf.Clamp01((t - press - pull - rest) / fly);
            _glove.enabled = !gone || f < .5f;
            float a = t < .25f ? t / .25f : gone ? 1 - f * 2 : 1, lift = t < press ? 34 * (1 - Mathf.Clamp01(t / press)) : gone ? 40 * f : 0;
            _glove.color = new Color(1, 1, 1, Mathf.Clamp01(a));
            _hand.anchoredPosition = at + back + new Vector2(0, -lift);
            _hand.localRotation = Quaternion.Euler(0, 0, 24); float k = t < press || gone ? 1.06f : .96f; _hand.localScale = new Vector3(k, k, 1);
            for (int i = 0; i < _band.Length; i++)
            {
                float q = (i + .5f) / _band.Length;
                _band[i].enabled = u > .12f && !gone; _band[i].rectTransform.anchoredPosition = at + back * q;
            }
            // Where it will fly: grows with the pull; when the finger lets go the dots run along it.
            for (int i = 0; i < _arc.Length; i++)
            {
                float q = (i + 1) / (float)_arc.Length + (gone ? f * .5f : 0);
                _arc[i].enabled = u > .2f && (!gone || f < .95f);
                _arc[i].rectTransform.anchoredPosition = at + new Vector2(foe * 520 * q * u, 227 * q * u - 190 * q * q * u);
                _arc[i].color = Comic.A(Comic.Yellow, gone ? 1 - f : Mathf.Clamp01(u * 1.4f - q * .5f));
            }
        }

        /// <summary>Taps a button from above.</summary>
        void Point(RectTransform to, float shift)
        {
            foreach (var d in _band) d.enabled = false;
            foreach (var d in _arc) d.enabled = false;
            _glove.enabled = true; _glove.color = Color.white;
            Vector2 at = _root.InverseTransformPoint(to.TransformPoint(to.rect.center));
            float knock = Mathf.Abs(Mathf.Sin(_t * 3.4f));
            _hand.anchoredPosition = at + new Vector2(shift, 44 + 46 * knock); _hand.localRotation = Quaternion.Euler(0, 0, 168); _hand.localScale = Vector3.one * (1.02f - .06f * (1 - knock));
        }
    }
}
