using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Draws the weather: rain streaks, snowflakes, fog banks, a darker or paler sky, lightning bolts
    /// and flashes. Changes fade in over a couple of seconds. Purely visual.
    /// </summary>
    public sealed class WeatherView : MonoBehaviour
    {
        const int Drops = 260, Flakes = 180, FogBanks = 7, BoltSegs = 18;

        Camera _cam;
        SpriteRenderer _sky, _sun;
        readonly List<SpriteRenderer> _hills = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> _clouds = new List<SpriteRenderer>();
        readonly SpriteRenderer[] _drops = new SpriteRenderer[Drops];
        readonly Vector2[] _dropPos = new Vector2[Drops];
        readonly SpriteRenderer[] _flakes = new SpriteRenderer[Flakes];
        readonly Vector3[] _flakePos = new Vector3[Flakes]; // z = phase
        readonly SpriteRenderer[] _fog = new SpriteRenderer[FogBanks];
        readonly SpriteRenderer[] _bolt = new SpriteRenderer[BoltSegs];
        SpriteRenderer _overlay, _flash;
        float _boltLife;

        // Current (faded) amounts.
        float _rain, _snow, _fogK, _dark;
        WeatherKind _kind;
        public float Wind;
        /// <summary>Time of day from the game: 0 = day, 1 = night; Dusk = sunset/sunrise glow.</summary>
        public float Night, Dusk;
        readonly List<SpriteRenderer> _stars = new List<SpriteRenderer>();
        readonly List<Vector2> _starPos = new List<Vector2>();

        public void Init(Camera cam, SpriteRenderer sky, SpriteRenderer sun, IEnumerable<SpriteRenderer> hills, IEnumerable<SpriteRenderer> clouds)
        {
            _cam = cam; _sky = sky; _sun = sun; _hills.AddRange(hills); _clouds.AddRange(clouds);
            for (int i = 0; i < Drops; i++) { _drops[i] = Sr("Drop", Art.White, 54); _drops[i].enabled = false; }
            for (int i = 0; i < Flakes; i++) { _flakes[i] = Sr("Flake", Art.Circle, 54); _flakes[i].enabled = false; }
            for (int i = 0; i < FogBanks; i++) { _fog[i] = Sr("Fog", Art.Soft, 56); _fog[i].enabled = false; }
            for (int i = 0; i < BoltSegs; i++) { _bolt[i] = Sr("Bolt", Art.White, 57); _bolt[i].enabled = false; }
            for (int i = 0; i < 70; i++)
            {
                var st = Sr("Star", Art.Circle, -98); st.enabled = false;
                st.transform.localScale = Vector3.one * Random.Range(1.5f, 3.5f);
                _stars.Add(st); _starPos.Add(new Vector2(Random.value, Random.value));
            }
            _overlay = Sr("WeatherTint", Art.White, 55);
            _flash = Sr("Flash", Art.White, 58);
            _flash.color = new Color(1, 1, 1, 0);
            _overlay.color = new Color(0, 0, 0, 0);
            Scatter(true);
        }

        SpriteRenderer Sr(string name, Sprite s, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sortingOrder = order;
            return sr;
        }

        public void SetWeather(WeatherKind k, bool instant = false)
        {
            _kind = k;
            if (!instant) return;
            _rain = TargetRain(k); _snow = k == WeatherKind.Snow ? 1f : 0f; _fogK = k == WeatherKind.Fog ? 1f : 0f; _dark = TargetDark(k);
        }

        /// <summary>A bolt from the sky down to (x, y), with a white flash.</summary>
        public void Lightning(float x, float y)
        {
            float top = y + 1600f;
            Vector2 a = new Vector2(x + Random.Range(-150f, 150f), top);
            for (int i = 0; i < BoltSegs; i++)
            {
                float t = (i + 1f) / BoltSegs;
                Vector2 b = i == BoltSegs - 1 ? new Vector2(x, y) : new Vector2(Mathf.Lerp(a.x, x, 1f / (BoltSegs - i)) + Random.Range(-40f, 40f), Mathf.Lerp(top, y, t));
                var sr = _bolt[i];
                Vector2 d = b - a;
                sr.transform.position = (a + b) * 0.5f;
                sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                sr.transform.localScale = new Vector3(d.magnitude + 4f, Random.Range(5f, 9f), 1);
                sr.color = new Color(1f, 1f, 0.85f, 1f);
                sr.enabled = true;
                a = b;
            }
            _boltLife = 0.35f;
            _flash.color = new Color(1, 1, 1, 0.65f);
        }

        void Scatter(bool all)
        {
            Rect r = View();
            for (int i = 0; i < Drops; i++)
                if (all) _dropPos[i] = new Vector2(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax));
            for (int i = 0; i < Flakes; i++)
                if (all) _flakePos[i] = new Vector3(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax), Random.value * 6f);
            for (int i = 0; i < FogBanks; i++)
                _fog[i].transform.position = new Vector3(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax), 0);
        }

        Rect View()
        {
            float h = _cam.orthographicSize, w = h * _cam.aspect;
            var p = _cam.transform.position;
            return new Rect(p.x - w - 60, p.y - h - 60, 2 * w + 120, 2 * h + 120);
        }

        static float TargetRain(WeatherKind k) => k == WeatherKind.Storm ? 1f : k == WeatherKind.Rain ? 0.6f : 0f;
        static float TargetDark(WeatherKind k) => k switch
        {
            WeatherKind.Storm => 0.42f, WeatherKind.Rain => 0.22f, WeatherKind.Fog => 0.1f, WeatherKind.Snow => 0.05f, _ => 0f,
        };

        void LateUpdate()
        {
            if (_cam == null) return;
            float dt = Time.deltaTime;
            float f = 1f - Mathf.Exp(-dt * 0.8f); // fade over a couple of seconds
            _rain = Mathf.Lerp(_rain, TargetRain(_kind), f);
            _snow = Mathf.Lerp(_snow, _kind == WeatherKind.Snow ? 1f : 0f, f);
            _fogK = Mathf.Lerp(_fogK, _kind == WeatherKind.Fog ? 1f : 0f, f);
            _dark = Mathf.Lerp(_dark, TargetDark(_kind), f);

            Rect r = View();
            var cp = _cam.transform.position;

            // Screen-wide tint: grey-blue for rain and storm, milky for fog, cold for snow.
            Color tint = Color.Lerp(new Color(0.08f, 0.1f, 0.18f), new Color(0.8f, 0.84f, 0.88f), _fogK / Mathf.Max(0.01f, _fogK + _dark * 2f));
            float alpha = Mathf.Max(_dark * 0.75f, _fogK * 0.45f);
            _overlay.color = new Color(tint.r, tint.g, tint.b, alpha);
            _overlay.transform.position = new Vector3(cp.x, cp.y, 0);
            _overlay.transform.localScale = new Vector3(r.width * 3f, r.height * 3f, 1);
            _cam.backgroundColor = Color.Lerp(new Color(0.55f, 0.8f, 0.97f), new Color(tint.r, tint.g, tint.b), alpha);

            // Sky, hills and clouds go grey.
            Color skyTint = Color.Lerp(Color.white, new Color(0.55f, 0.6f, 0.68f), Mathf.Clamp01(_dark * 2.2f));
            skyTint = Color.Lerp(skyTint, new Color(0.88f, 0.9f, 0.93f), _fogK * 0.6f);
            // Time of day: warm sunset, deep blue night.
            Color dayTint = Color.Lerp(Color.white, new Color(1f, 0.72f, 0.58f), Dusk);
            dayTint = Color.Lerp(dayTint, new Color(0.16f, 0.2f, 0.4f), Night);
            Color hillTint = Color.Lerp(Color.white, new Color(0.66f, 0.52f, 0.68f), Dusk);  // hills sink into a violet haze, towers stay in front
            hillTint = Color.Lerp(hillTint, new Color(0.17f, 0.2f, 0.34f), Night);
            if (_sky != null) _sky.color = skyTint * dayTint;
            foreach (var h in _hills) h.color = Color.Lerp(skyTint, new Color(0.85f, 0.88f, 0.9f), _fogK * 0.5f) * hillTint;
            if (_sun != null)
            {
                // The sun turns orange at sunset and becomes a pale moon at night.
                Color sc = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.3f), Dusk);
                sc = Color.Lerp(sc, new Color(0.85f, 0.9f, 1f), Night);
                sc.a = Mathf.Clamp01(1f - _dark * 2.5f - _fogK * 0.8f);
                _sun.color = sc;
            }
            foreach (var c in _clouds) c.color = Color.Lerp(Color.white, new Color(0.5f, 0.53f, 0.6f, 1f), Mathf.Clamp01(_dark * 2.2f)) * Color.Lerp(dayTint, Color.white, 0.3f);
            float starA = Night * Mathf.Clamp01(1f - _dark * 2.5f - _fogK);
            for (int i = 0; i < _stars.Count; i++)
            {
                var st = _stars[i];
                st.enabled = starA > 0.02f;
                if (!st.enabled) continue;
                var sp = _starPos[i];
                st.transform.position = new Vector3(r.xMin + sp.x * r.width, r.yMin + (0.35f + 0.65f * sp.y) * r.height, 0);
                st.color = new Color(1f, 1f, 0.92f, starA * (0.6f + 0.4f * Mathf.Sin(Time.time * (1.5f + i % 5) + i)));
            }
            _cam.backgroundColor *= dayTint;

            // Rain.
            int drops = Mathf.RoundToInt(Drops * _rain);
            float slant = Mathf.Clamp(Wind * 0.06f, -0.6f, 0.6f);
            float fall = 1300f;
            for (int i = 0; i < Drops; i++)
            {
                var sr = _drops[i];
                if (i >= drops) { sr.enabled = false; continue; }
                var p = _dropPos[i];
                p += new Vector2(slant * fall, -fall) * dt;
                if (p.y > r.yMax + 200 || p.y < r.yMin - 200 || p.x < r.xMin - 200 || p.x > r.xMax + 200)
                    p = new Vector2(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax)); // camera jumped
                else if (p.y < r.yMin || p.x < r.xMin || p.x > r.xMax) p = new Vector2(Random.Range(r.xMin, r.xMax), r.yMax - Random.Range(0f, 80f));
                _dropPos[i] = p;
                sr.enabled = true;
                sr.transform.position = new Vector3(p.x, p.y, 0);
                sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(-1f, slant) * Mathf.Rad2Deg);
                sr.transform.localScale = new Vector3(34f, 2.5f, 1);
                sr.color = new Color(0.8f, 0.88f, 1f, 0.55f);
            }

            // Snow.
            int flakes = Mathf.RoundToInt(Flakes * _snow);
            for (int i = 0; i < Flakes; i++)
            {
                var sr = _flakes[i];
                if (i >= flakes) { sr.enabled = false; continue; }
                var p = _flakePos[i];
                p.z += dt;
                p.x += (Wind * 9f + Mathf.Sin(p.z * 1.7f + i) * 30f) * dt;
                p.y -= (70f + (i % 5) * 12f) * dt;
                bool far = p.y > r.yMax + 200 || p.x < r.xMin - 200 || p.x > r.xMax + 200 || p.y < r.yMin - 200; // camera jumped
                if (far) { p.x = Random.Range(r.xMin, r.xMax); p.y = Random.Range(r.yMin, r.yMax); }
                else if (p.y < r.yMin) { p.y = r.yMax; p.x = Random.Range(r.xMin, r.xMax); }
                else if (p.x < r.xMin) { p.x = r.xMax; p.y = Random.Range(r.yMin, r.yMax); }
                else if (p.x > r.xMax) { p.x = r.xMin; p.y = Random.Range(r.yMin, r.yMax); }
                _flakePos[i] = p;
                sr.enabled = true;
                sr.transform.position = new Vector3(p.x, p.y, 0);
                float s = 5f + (i % 4) * 1.5f;
                sr.transform.localScale = new Vector3(s, s, 1);
                sr.color = new Color(1f, 1f, 1f, 0.9f);
            }

            // Fog banks drifting with the wind.
            for (int i = 0; i < FogBanks; i++)
            {
                var sr = _fog[i];
                sr.enabled = _fogK > 0.02f;
                if (!sr.enabled) continue;
                var p = sr.transform.position;
                p.x += (Wind * 6f + 12f) * dt;
                if (p.x > r.xMax + 300) p.x = r.xMin - 300; else if (p.x < r.xMin - 300) p.x = r.xMax + 300;
                if (p.y < r.yMin - 200 || p.y > r.yMax + 200) p.y = Random.Range(r.yMin, r.yMax);
                sr.transform.position = p;
                sr.transform.localScale = new Vector3(r.width * 0.7f, r.height * 0.45f, 1);
                sr.color = new Color(0.92f, 0.94f, 0.96f, 0.45f * _fogK);
            }

            // Lightning.
            if (_boltLife > 0)
            {
                _boltLife -= dt;
                float a = Mathf.Clamp01(_boltLife / 0.35f);
                foreach (var b in _bolt) { var c = b.color; c.a = (Random.value < 0.7f ? 1f : 0.3f) * a; b.color = c; b.enabled = _boltLife > 0; }
            }
            var fc = _flash.color; fc.a = Mathf.Max(0, fc.a - dt * 2.5f); _flash.color = fc;
            _flash.transform.position = new Vector3(cp.x, cp.y, 0);
            _flash.transform.localScale = new Vector3(r.width * 3f, r.height * 3f, 1);
        }
    }
}
