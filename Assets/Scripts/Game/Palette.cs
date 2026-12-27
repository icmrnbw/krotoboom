using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>The colours of a place at a certain hour and weather. A handful of flat inks, like a cheap print.</summary>
    public struct Palette
    {
        public Color Low, High, Disc, City0, City1, Front, Mud, Water;
        public float DiscA, DiscR, Moon;
        /// <summary>No air: always a black sky, whatever the hour.</summary>
        public bool Space;

        static Color H(string s) => Comic.Hex(s);

        public static Palette Lerp(in Palette a, in Palette b, float t) => new Palette
        {
            Low = Color.Lerp(a.Low, b.Low, t), High = Color.Lerp(a.High, b.High, t), Disc = Color.Lerp(a.Disc, b.Disc, t), City0 = Color.Lerp(a.City0, b.City0, t), City1 = Color.Lerp(a.City1, b.City1, t),
            Front = Color.Lerp(a.Front, b.Front, t), Mud = Color.Lerp(a.Mud, b.Mud, t), Water = Color.Lerp(a.Water, b.Water, t),
            DiscA = Mathf.Lerp(a.DiscA, b.DiscA, t), DiscR = Mathf.Lerp(a.DiscR, b.DiscR, t), Moon = Mathf.Lerp(a.Moon, b.Moon, t),
        };

        static Palette Make(string low, string high, string disc, string city0, string city1, string front, string mud = "ffffff", string water = "ffffff", float discR = .22f) => new Palette
        {
            Low = H(low), High = H(high), Disc = H(disc), City0 = H(city0), City1 = H(city1), Front = H(front), Mud = H(mud), Water = H(water), DiscA = 1, DiscR = discR,
        };

        // ---------------- places ----------------

        /// <summary>The burning city of the sample picture.</summary>
        public static readonly Palette City = Make("c9563a", "7a221c", "ecd9ae", "a8432f", "5c1f1c", "1d1415");
        /// <summary>Mustard haze of the powder works.</summary>
        public static readonly Palette Powder = Make("d79a3c", "7d4416", "f6e3ad", "a8702a", "5a3515", "1c1510", "f3e6cf");
        /// <summary>Cold green sea.</summary>
        public static readonly Palette Sea = Make("5f9a8c", "1c4148", "e9dfb6", "3d6f6a", "1c3b41", "0f1b1f", "e2e6e0", "c8f0ee");
        /// <summary>Poisonous swamp light.</summary>
        public static readonly Palette Swamp = Make("a3a647", "3f4c1f", "eee6b0", "6f7a33", "38431f", "161b10", "dfe6c4", "d8e6a8");
        /// <summary>Violet hills.</summary>
        public static readonly Palette Hills = Make("b06a86", "4a2348", "f3dcc0", "84456a", "43213f", "1b1020", "ece0e6");
        /// <summary>Iron-grey of the mine.</summary>
        public static readonly Palette Iron = Make("9c8a78", "443a38", "e8dcc0", "716257", "3a3230", "171314", "d8d2cc");
        /// <summary>Snow and steel.</summary>
        public static readonly Palette Frost = Make("9fb2bd", "44586a", "f3eedd", "6f8593", "384856", "141b23", "e6ecf2", "d8e8f4");
        /// <summary>Above the clouds: a cold blue sky with the sunrise under it. City0 is the colour of the clouds.</summary>
        public static readonly Palette Heights = Make("f2b26c", "36587c", "fff1c4", "d9a288", "8d6a78", "3a2c38", "efe7dd", "fff3e4", .24f);
        /// <summary>The last day.</summary>
        public static readonly Palette Blood = Make("d23a22", "4d0d12", "ffd16e", "8f2018", "430f10", "160a0b", "f0dcd2", "ffd2c8", .27f);

        /// <summary>Grey dust under a black sky.</summary>
        public static readonly Palette Lunar = Airless("1b2030", "05060b", "4d515e", "c6d3e6");

        static Palette Airless(string low, string high, string front, string water)
        {
            var p = Make(low, high, "000000", front, front, front, "ffffff", water);
            p.Mud = new Color(1.02f, 1.17f, 1.45f); p.DiscA = 0; p.Space = true;
            return p;
        }

        static readonly Palette Dusk = Make("dd7434", "471428", "f5b45a", "93383a", "401624", "180d14");
        /// <summary>Moonlight: blue, but light enough to see who stands where.</summary>
        static readonly Palette Night = Make("6680cc", "26336e", "eef1e2", "42528c", "2b3768", "161a30", "d2d8f2", "bccaf0", .15f);

        /// <summary>After the great bomb: the sun has burnt out, and what light there is comes from the fires.</summary>
        static readonly Palette Dead = Make("8e2f1c", "12070a", "0d0709", "4c1712", "280e0e", "0f0809", "cfa496", "a46656");
        static readonly Color DeadSpace = H("2a0c0e");

        /// <summary>Every place looks different in the evening, at night, in rain, snow and fog. dead: the sun is out, 0..1.</summary>
        public static Palette At(in Palette day, float dusk, float night, float rain, float fog, float snow, float dead = 0)
        {
            if (day.Space)
            {
                var s = day;
                s.Low = Color.Lerp(day.Low, DeadSpace, dead); s.Mud = Color.Lerp(day.Mud, new Color(1.05f, .82f, .80f), dead);
                return s;
            }
            var p = Lerp(day, Dusk, dusk * .72f);
            var n = Night; n.Low = Color.Lerp(n.Low, day.High, .14f); n.City0 = Color.Lerp(n.City0, day.City1, .16f);
            p = Lerp(p, n, night);
            p.Moon = Mathf.Clamp01(night * 2 - .6f);
            Color dark = Color.Lerp(Color.white, new Color(.70f, .80f, 1.18f), night); // clouds, fog and snow are blue at night
            Color grey = new Color(.40f, .37f, .37f) * dark, greyHigh = new Color(.15f, .135f, .145f) * dark;
            p.Low = Color.Lerp(p.Low, grey, rain * .72f); p.High = Color.Lerp(p.High, greyHigh, rain * .8f);
            p.City0 = Color.Lerp(p.City0, grey * .72f, rain * .7f); p.City1 = Color.Lerp(p.City1, greyHigh * .95f, rain * .6f);
            p.DiscA *= 1 - Mathf.Clamp01(rain * 1.5f);
            Color mist = Color.Lerp(new Color(.72f, .66f, .56f) * dark, p.Low, .25f), mistHigh = Color.Lerp(new Color(.52f, .47f, .41f) * dark, p.High, .25f);
            p.Low = Color.Lerp(p.Low, mist, fog); p.High = Color.Lerp(p.High, mistHigh, fog); p.City0 = Color.Lerp(p.City0, mist * .90f, fog * .95f); p.City1 = Color.Lerp(p.City1, mist * .66f, fog * .9f); p.Front = Color.Lerp(p.Front, mist * .32f, fog * .7f);
            p.DiscA *= 1 - .75f * fog;
            Color cold = new Color(.66f, .69f, .73f) * dark, coldHigh = new Color(.36f, .40f, .46f) * dark;
            p.Low = Color.Lerp(p.Low, cold, snow * .55f); p.High = Color.Lerp(p.High, coldHigh, snow * .55f); p.City0 = Color.Lerp(p.City0, cold * .72f, snow * .45f);
            p.Mud = Color.Lerp(p.Mud, new Color(.93f, .96f, 1f), snow * .6f);
            if (dead > 0) { var d = Dead; d.Low = Color.Lerp(d.Low, day.High, .16f); d.City0 = Color.Lerp(d.City0, day.City1, .2f); d.DiscR = p.DiscR; d.Moon = p.Moon; p = Lerp(p, d, dead); }
            p.Low.a = p.High.a = p.City0.a = p.City1.a = p.Front.a = p.Mud.a = p.Water.a = 1;
            return p;
        }
    }
}
