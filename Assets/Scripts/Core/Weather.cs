using System;

namespace Krotoboom.Core
{
    public enum WeatherKind { Clear = 0, Windy = 1, Rain = 2, Storm = 3, Snow = 4, Fog = 5 }

    public struct LightningEvent { public float X, Y; }

    /// <summary>
    /// Weather that changes over a match: it can shift at the start of each turn, following
    /// believable transitions (clouds gather into rain, rain grows into a storm and clears up...).
    /// It sets the wind range, puts out or feeds fires, and a storm throws lightning at the map.
    /// </summary>
    public sealed partial class World
    {
        public WeatherKind Weather = WeatherKind.Clear;
        /// <summary>What is coming next turn (shown to players as a forecast).</summary>
        public WeatherKind Forecast = WeatherKind.Clear;
        public readonly System.Collections.Generic.List<LightningEvent> Lightnings = new System.Collections.Generic.List<LightningEvent>();
        float _lightningTimer = 6f;

        public static string WeatherName(WeatherKind k) => k switch
        {
            WeatherKind.Windy => "Ветрено", WeatherKind.Rain => "Дождь", WeatherKind.Storm => "Гроза",
            WeatherKind.Snow => "Снег", WeatherKind.Fog => "Туман", _ => "Ясно",
        };

        /// <summary>Most likely next weather after k (random draw from a small transition table).</summary>
        static WeatherKind Next(WeatherKind k, Random rng)
        {
            double r = rng.NextDouble();
            switch (k)
            {
                case WeatherKind.Clear: return r < 0.45 ? WeatherKind.Clear : r < 0.65 ? WeatherKind.Windy : r < 0.8 ? WeatherKind.Rain : r < 0.9 ? WeatherKind.Fog : WeatherKind.Snow;
                case WeatherKind.Windy: return r < 0.4 ? WeatherKind.Windy : r < 0.65 ? WeatherKind.Rain : r < 0.8 ? WeatherKind.Storm : WeatherKind.Clear;
                case WeatherKind.Rain: return r < 0.4 ? WeatherKind.Rain : r < 0.7 ? WeatherKind.Storm : r < 0.85 ? WeatherKind.Clear : WeatherKind.Fog;
                case WeatherKind.Storm: return r < 0.45 ? WeatherKind.Storm : r < 0.85 ? WeatherKind.Rain : WeatherKind.Windy;
                case WeatherKind.Snow: return r < 0.55 ? WeatherKind.Snow : r < 0.8 ? WeatherKind.Clear : WeatherKind.Fog;
                case WeatherKind.Fog: return r < 0.45 ? WeatherKind.Fog : r < 0.85 ? WeatherKind.Clear : WeatherKind.Rain;
            }
            return WeatherKind.Clear;
        }

        /// <summary>Starts a match: random first weather and forecast.</summary>
        public void InitWeather(Random rng)
        {
            Weather = rng.NextDouble() < 0.5 ? WeatherKind.Clear : Next(WeatherKind.Clear, rng);
            Forecast = Next(Weather, rng);
            Wind = RollWind(rng);
        }

        /// <summary>Called at the start of a turn: the forecast arrives, a new one is made, wind is rolled.</summary>
        public void NextTurnWeather(Random rng)
        {
            Weather = Forecast;
            Forecast = Next(Weather, rng);
            Wind = RollWind(rng);
            if (Weather == WeatherKind.Storm) _lightningTimer = 3f + (float)rng.NextDouble() * 5f;
        }

        /// <summary>No air, no wind.</summary>
        public bool Airless;

        float RollWind(Random rng)
        {
            if (Airless) return 0;
            int max = Weather switch
            {
                WeatherKind.Clear => 4, WeatherKind.Windy => 10, WeatherKind.Rain => 6, WeatherKind.Storm => 10,
                WeatherKind.Snow => 4, WeatherKind.Fog => 2, _ => 10,
            };
            int min = Weather == WeatherKind.Windy || Weather == WeatherKind.Storm ? 5 : 0;
            int v = rng.Next(min, max + 1);
            return rng.Next(2) == 0 ? -v : v;
        }

        /// <summary>How easily things catch fire in this weather.</summary>
        float FireFactor => Weather switch
        {
            WeatherKind.Rain => 0.3f, WeatherKind.Storm => 0.4f, WeatherKind.Snow => 0.5f, WeatherKind.Windy => 1.4f, _ => 1f,
        };

        /// <summary>Chance per half second that rain puts a burning block out.</summary>
        float DouseChance => Weather switch
        {
            WeatherKind.Rain => 0.12f, WeatherKind.Storm => 0.18f, WeatherKind.Snow => 0.06f, _ => 0f,
        };

        void StepWeather()
        {
            if (Weather == WeatherKind.Storm)
            {
                // Gusts: the wind wanders a little during the turn.
                if (Tick % 90 == 0)
                {
                    Wind += (float)(_rng.NextDouble() - 0.5) * 3f;
                    if (Wind > 10) Wind = 10; if (Wind < -10) Wind = -10;
                    Wind = (float)Math.Round(Wind);
                }
                _lightningTimer -= Dt;
                if (_lightningTimer <= 0)
                {
                    _lightningTimer = 7f + (float)_rng.NextDouble() * 7f;
                    Strike((float)(150 + _rng.NextDouble() * (Mask.Width - 300)));
                }
            }
        }

        /// <summary>Lightning hits the highest solid point at x: a small blast that sets things alight.</summary>
        public void Strike(float x)
        {
            int xi = (int)x, y = Mask.Height - 1;
            while (y > 0 && !SolidAt(x, y)) y -= y > 300 ? 2 : 1;
            // A mole standing out in the open is the tallest thing around.
            foreach (var m in Moles)
                if (m.Alive && !m.Drowned && Math.Abs(m.X - x) < 10 && m.Y + Mole.H > y) { y = (int)(m.Y + Mole.H); break; }
            if (y < WaterLevel) y = WaterLevel;
            Lightnings.Add(new LightningEvent { X = x, Y = y });
            Explode(x, y, 34, 22, 0.6f, 1.5f);
            float reach = 70f;
            foreach (var b in Blocks)
                if (!b.Broken && Materials.Flammability(b.Mat) > 0 && DistanceTo(b, x, y) < reach) b.Burning = true;
        }
    }
}
