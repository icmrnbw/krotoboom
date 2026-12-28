using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>The days of the campaign in order.</summary>
    public static class Campaign
    {
        public static readonly LevelDef[] Days =
        {
            new LevelDef
            {
                Day = 1, Title = "Соседи", Story = "Сосед поставил у забора мельницу, качает нефть и копит порох. Сам напросился.",
                Won = "Мельница больше не мелет. Соседи тоже.",
                Build = Maps.Neighbours, Look = "City", Reds = 2, Blues = 2, BlueHp = 60, Turns = 4, BotError = .075f, Hour = .12f, HourStep = .05f,
                Weather = new[] { WeatherKind.Clear },
            },
            new LevelDef
            {
                Day = 2, Title = "Мост", Story = "Кто-то расставил порох под каждой опорой. Кто-то забыл, на какой стороне стоит.",
                Won = "Мост закрыт на ремонт. Навсегда.",
                Build = Maps.Bridge, Look = "Sea", BlueHp = 55, Turns = 7, BotError = .07f, Hour = .2f, HourStep = .05f,
                Weather = new[] { WeatherKind.Clear, WeatherKind.Windy },
            },
            new LevelDef
            {
                Day = 3, Title = "Голые холмы", Story = "Ни стен, ни крыш. Зато под ногами мины и нефть, а с неба идёт гуманитарная помощь: порох.",
                Won = "Холмы стали ещё голее.",
                Build = Maps.BareHills, Look = "Hills", BlueHp = 70, Turns = 8, BotError = .075f, Hour = .42f, HourStep = .05f, Event = DayEvent.Kegs,
                Weather = new[] { WeatherKind.Clear, WeatherKind.Windy, WeatherKind.Rain }, Music = "carnival",
            },
            new LevelDef
            {
                Day = 4, Title = "Пороховой завод", Story = "Двадцать две бочки, две трубы, нефть под полом и табличка «С огнём не входить». Нюх не умеет читать.",
                Won = "Завод выполнил годовой план. За один вечер.",
                Build = Maps.PowderWorks, Look = "Powder", BlueHp = 80, Turns = 7, BotError = .06f, Hour = .3f, HourStep = .06f,
                Weather = new[] { WeatherKind.Clear, WeatherKind.Windy },
            },
            new LevelDef
            {
                Day = 5, Title = "Болото", Story = "Болото булькает газом, под кочками нефть. Одна искра, и хутор поедет к соседям по воздуху.",
                Won = "Болото довольно рыгнуло.",
                Build = Maps.Swamp, Look = "Swamp", BlueHp = 85, Turns = 5, BotError = .055f, Hour = .45f, HourStep = .04f, Event = DayEvent.MarshGas,
                Weather = new[] { WeatherKind.Fog, WeatherKind.Clear },
            },
            new LevelDef
            {
                Day = 6, Title = "Шахта", Story = "Авиация сюда не долетит. Зато долетит всё, что висит под потолком.",
                Won = "Свет в конце туннеля оказался взрывом.",
                Build = Maps.Mine, Look = "Iron", BlueHp = 75, Turns = 6, BotError = .055f, Hour = .3f, HourStep = .02f, Darkness = .5f, NoSky = true,
                Weather = new[] { WeatherKind.Clear },
            },
            new LevelDef
            {
                Day = 7, Title = "Баржи", Story = "Две баржи, один канал и никакой страховки. Кто первый пробьёт дно?",
                Won = "Груз доставлен. На дно.",
                Build = Maps.Barges, Look = "Sea", BlueHp = 90, Turns = 9, BotError = .052f, Hour = .5f, HourStep = .03f,
                Weather = new[] { WeatherKind.Clear, WeatherKind.Windy, WeatherKind.Rain },
            },
            new LevelDef
            {
                Day = 8, Title = "Две башни", Story = "Классика. Шесть этажей у них, шесть у нас, и порох на складе. К вечеру этажей будет меньше.",
                Won = "Осталась одна башня. Ну, почти.",
                Build = Maps.OldTowers, Look = "City", BlueHp = 80, Turns = 12, BotError = .05f, Hour = .15f, HourStep = .07f,
            },
            new LevelDef
            {
                Day = 9, Title = "Ледоход", Story = "Лёд тронулся. Крыша у Хвоста тронулась ещё раньше.",
                Won = "Лёд тронулся, а с ним и противник.",
                Build = Maps.IceFloes, Look = "Frost", BlueHp = 70, Turns = 8, BotError = .07f, Hour = .25f, HourStep = .04f,
                Weather = new[] { WeatherKind.Snow, WeatherKind.Clear }, Music = "carnival", MayLoseOne = true,
            },
            new LevelDef
            {
                Day = 10, Title = "Домино", Story = "Толкни одну плиту и отойди. Дальше всё сделает физика.",
                Won = "Партия! Кто следующий?",
                Build = Maps.Domino, Look = "Powder", BlueHp = 100, Turns = 9, BotError = .046f, Hour = .52f, HourStep = .03f,
                Weather = new[] { WeatherKind.Clear, WeatherKind.Windy },
            },
            new LevelDef
            {
                Day = 11, Title = "Чёртово колесо", Story = "Ночь, ярмарка, салют. Билет в один конец: колесо держится на одном болте.",
                Won = "Аттракцион закрыт, билеты не возвращаем.",
                Build = Maps.Fair, Look = "Hills", BlueHp = 90, Turns = 8, BotError = .055f, Hour = .74f, HourStep = 0f, Darkness = .62f, Music = "carnival",
                Weather = new[] { WeatherKind.Clear },
            },
            new LevelDef
            {
                Day = 12, Title = "Потоп", Story = "Вода прибывает каждый ход. Кто живёт на первом этаже, тот учится плавать.",
                Won = "Кто не умел плавать, тот научился.",
                Build = Maps.Flood, Look = "Sea", BlueHp = 100, Turns = 7, BotError = .042f, Hour = .4f, HourStep = .03f, Event = DayEvent.Flood, Teleports = 6,
                Weather = new[] { WeatherKind.Rain, WeatherKind.Storm }, MayLoseOne = true,
            },
            new LevelDef
            {
                Day = 13, Title = "Высотные работы", Story = "Два крана, восемь тросов и ни одной страховки. Прораб велел вниз не смотреть.",
                Won = "Стройка сдана. В облака.", Key = "day_high",
                Build = Maps.Scaffolds, Look = "High", BlueHp = 95, Turns = 8, BotError = .046f, Hour = .3f, HourStep = .045f,
                Weather = new[] { WeatherKind.Clear, WeatherKind.Windy, WeatherKind.Windy }, MayLoseOne = true,
            },
            new LevelDef
            {
                Day = 14, Key = "day13", Title = "Лунная ночь", Story = "Притяжения почти нет, ветра нет совсем, совести тоже. Снаряды летят вдвое дальше, кроты за ними.",
                Won = "Маленький шаг для крота, большой бабах для Луны.",
                Build = Maps.Moon, Look = "Moon", BlueHp = 95, Turns = 10, BotError = .046f, Hour = .25f, HourStep = 0f, Music = "night", Event = DayEvent.Meteors,
                Weather = new[] { WeatherKind.Clear }, MayLoseOne = true,
            },
            new LevelDef
            {
                Day = 15, Key = "day14", Title = "Крепость и фрегат", Story = "Лопух украл военный корабль. У нас каменные стены и плохое настроение.",
                Won = "Фрегат переведён в подводный флот.",
                Build = Maps.Siege, Look = "Sea", BlueHp = 135, Turns = 6, BotError = .024f, Hour = .5f, HourStep = .05f,
                Weather = new[] { WeatherKind.Clear, WeatherKind.Windy, WeatherKind.Rain, WeatherKind.Storm }, MayLoseOne = true,
            },
            new LevelDef
            {
                Day = 16, Key = "day15", Title = "Вулкан", Story = "Хвост построил замок на вулкане. Вулкан против. Мы за вулкан.",
                Won = "Карнавал окончен. Завтра начнём сначала.",
                Build = Maps.Volcano, Look = "Blood", RedHp = 135, BlueHp = 85, BossHp = 140, Turns = 10, BotError = .055f, Hour = .52f, HourStep = .04f, Event = DayEvent.Eruption,
                Weather = new[] { WeatherKind.Clear, WeatherKind.Windy }, MayLoseOne = true,
            },
        };
    }

    /// <summary>The places of the campaign, one function for each day.</summary>
    public static partial class Maps
    {
        const byte Straw = Mat.Straw, Wood = Mat.Wood, Glass = Mat.Glass, Brick = Mat.Brick, Concrete = Mat.Concrete, Steel = Mat.Steel, Rc = Mat.RConcrete, Stone = Mat.Stone, Ice = Mat.Ice;
        static byte[] B(params byte[] m) => m;

        /// <summary>Land that goes up at both ends, so that nobody walks off the map.</summary>
        static float Rim(float x, int w, float h, float width = 190) => h * (1f - MapKit.Step(x, 10, width) + MapKit.Step(x, w - width, w - 10));

        /// <summary>Bales of straw: three, two on top, one on top of that.</summary>
        static void Bales(MapKit k, float x, float y, int bottom)
        {
            for (int r = 0; r < bottom; r++)
                for (int i = 0; i < bottom - r; i++) { float cx = x + (i - (bottom - r - 1) * 0.5f) * 53f; k.Spec(k.Box(Straw, cx - 26, y + r * 36, cx + 26, y + r * 36 + 36)).Pic = "bale"; }
        }

        static void Crates(MapKit k, float x, float y, int bottom, int rows)
        {
            for (int r = 0; r < rows; r++)
                for (int i = 0; i < bottom - r; i++) k.Crate(x + (i - (bottom - r - 1) * 0.5f) * 38f, y + r * 36f);
        }

        /// <summary>Stands a team in turn: the first spot is that of its first mole, and so on.</summary>
        static void Team(MapKit k, int team, int count, params (float x, float y)[] at)
        {
            for (int i = 0; i < count && i < at.Length; i++) k.Stand(team, at[i].x, at[i].y);
        }

        // ---------------- 1. two sheds and a windmill ----------------

        public static GameMap Neighbours(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2200, 1400, 70);
            k.Land(x => 330 + Rim(x, k.W, 210) + 40 * MapKit.Bump(x, 1100, 230), 40, 10);
            int a = k.Flat(300, 900), b = k.Flat(1300, 1900), c = k.Flat(960, 1240);
            k.Paint(40);
            k.Oil(1100, c - 74, 66, 24);                        // what the mill really pumps
            var ours = k.Build(330, 690, a, B(Brick, Brick), B(Wood), true, Wood, 110, false); // the clever one of the three little pigs
            var theirs = k.Build(1510, 1870, b, B(Wood, Wood), B(Wood), false, Straw, 110, false);
            Bales(k, 810, a, 2); Bales(k, 1362, b, 2);
            k.Kegs(1690, theirs.FloorY(0), 2, 2); k.Keg(1480, b);
            // The windmill between them; its sails turn round one bolt.
            int body = k.Stack(Brick, 1100, c, 124, 80, 84, 3);
            int cap = k.Bolt(k.Poly(Wood, (1052, c + 252), (1148, c + 252), (1128, c + 284), (1072, c + 284)), body);
            k.Bolt(k.Poly(Wood, (1072, c + 284), (1128, c + 284), (1100, c + 306)), cap);
            Sails(k, 1100, c + 262, 124, cap);
            k.Kegs(1006, c, 2, 1); k.Kegs(1194, c, 2, 1);
            Team(k, 0, l.Reds, (ours.Spot(1, 90), ours.FloorY(1)), (ours.Spot(0, 40), ours.FloorY(0)));
            Team(k, 1, l.Blues, (theirs.Spot(1, 90), theirs.FloorY(1)), (1437, b)); // the other one keeps watch between the hay and the powder
            return k.Map.Widen();
        }

        /// <summary>Four sails on a hub that turns on a bolt.</summary>
        static void Sails(MapKit k, float x, float y, float r, int to)
        {
            int hub = k.Loose(k.Pole(Wood, x - 9, y - 9, x + 9, y + 9));
            for (int i = 0; i < 4; i++)
            {
                double t = 0.42 + i * Math.PI / 2; float c = (float)Math.Cos(t), s = (float)Math.Sin(t);
                int arm = k.Loose(k.Bolt(k.Strut(Wood, x + c * 7, y + s * 7, x + c * r, y + s * r, 9, 7), hub));
                k.Loose(k.Bolt(k.Strut(Straw, x + c * r * .3f - s * 13, y + s * r * .3f + c * 13, x + c * r * .97f - s * 13, y + s * r * .97f + c * 13, 21, 25), arm));
            }
            k.Pin(hub, to, x, y);
        }

        // ---------------- 2. the bridge ----------------

        public static GameMap Bridge(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2600, 1700, 160);
            const int deck = 620;
            k.Land(x => { float g = MapKit.Step(x, 760, 840) * (1f - MapKit.Step(x, 1760, 1840)); return deck * (1f - g) + 84 * g + Rim(x, k.W, 150); }, 46, 12);
            k.Flat(300, 770, deck, 26); k.Flat(1830, 2300, deck, 26);
            k.Paint(80);
            // Abutments, footings, pillars with powder under the deck.
            foreach (int x in new[] { 755, 1795 }) { k.Fill(x, deck - 26, x + 50, deck + 60, Mat.Air); k.Fill(x, 380, x + 50, deck - 26, Mat.Stone); }
            k.Fill(740, deck - 26, 780, deck, Mat.Stone); k.Fill(1820, deck - 26, 1860, deck, Mat.Stone);
            for (int i = 0; i < 4; i++)
            {
                float x = 1000 + i * 200;
                k.Fill(x - 56, 0, x + 56, 112, Mat.Stone);
                int top = k.Stack(Stone, x, 112, 62, 44, 84, 5);                       // up to 532
                int cap = k.Bolt(k.Poly(Stone, (x - 30, 532), (x + 30, 532), (x + 70, 553), (x - 70, 553)), top);
                k.Bolt(k.Box(Stone, x - 21, 553, x + 21, deck - 26), cap);
                k.Keg(x - 43, 553); k.Keg(x + 43, 553);
            }
            for (int i = 0; i < 5; i++) k.Beam(i % 2 == 0 ? Concrete : Rc, i == 0 ? 781 : 800 + i * 200, deck - 26, i == 4 ? 1819 : 1000 + i * 200, deck);
            // Something to hide behind on the way over.
            foreach (float x in new[] { 1000f, 1600f }) { k.Crate(x - 19, deck); k.Crate(x + 19, deck); }
            k.Box(Concrete, 1270, deck, 1330, deck + 34);
            var ours = k.Build(330, 650, deck, B(Stone, Brick), B(Concrete, Wood), true, Wood, 80, false);
            var theirs = k.Build(1950, 2270, deck, B(Stone, Brick), B(Concrete, Wood), false, Wood, 80, false);
            Team(k, 0, l.Reds, (900, deck), (ours.Spot(1), ours.FloorY(1)), (ours.Spot(0), ours.FloorY(0)));
            Team(k, 1, l.Blues, (1700, deck), (theirs.Spot(1), theirs.FloorY(1)), (theirs.Spot(0), theirs.FloorY(0)));
            return k.Map.Widen();
        }

        // ---------------- 3. bare hills ----------------

        public static GameMap BareHills(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2600, 1500, 110);
            float p = k.Rnd(0, 6.28f);
            k.Land(x => 350 + 104 * (float)Math.Sin(x * 0.0074f + p) + 46 * (float)Math.Sin(x * 0.017f + p * 2) + Rim(x, k.W, 260), 60, 14);
            var at = new List<float>();
            for (int i = 0; i < l.Reds + l.Blues; i++) { float x = 330 + i * 388f + k.Rnd(-40, 40); at.Add(x); k.Flat(x - 30, x + 30, -1, 46); }
            var trees = new List<float>();
            for (int i = 0; i < 6; i++) { float x = 520 + i * 330f + k.Rnd(-60, 60); if (!Near(at, x, 70)) { trees.Add(x); k.Flat(x - 15, x + 15, -1, 24); } }
            k.Paint(90);
            for (int i = 0; i < l.Reds + l.Blues - 1; i += i == 1 ? 2 : 1) { float x = (at[i] + at[i + 1]) * .5f; k.Oil(x, Lowest(k, x, 70) - 58, 54, 22); }
            foreach (float x in trees) k.Tree(x, k.Rnd(150, 250), k.Rnd(-26, 26));
            var mines = new List<float>(at);
            for (int i = 0; i < 200 && mines.Count < at.Count + 11; i++)
            {
                float x = k.Rnd(240, k.W - 240);
                if (!Near(mines, x, 95)) { mines.Add(x); k.Mine(x); }
            }
            for (int i = 0; i < at.Count; i++) k.Stand(i % 2, at[i], k.Floor(at[i]));
            return k.Map.Widen();
        }

        /// <summary>The lowest point of the surface near an x.</summary>
        static float Lowest(MapKit k, float x, float r) { float y = 1e9f; for (float d = -r; d <= r; d += 4) y = Math.Min(y, k.Top(x + d)); return y; }

        static bool Near(List<float> list, float x, float d) { foreach (float q in list) if (Math.Abs(q - x) < d) return true; return false; }

        // ---------------- 4. the powder works ----------------

        public static GameMap PowderWorks(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2800, 1600, 60);
            k.Land(x => 330 + Rim(x, k.W, 240), 50, 10);
            int y = k.Flat(230, 2570, 350);
            k.Paint(70);
            k.Oil(1010, y - 66, 60, 24); k.Oil(1790, y - 66, 60, 24); k.Oil(1400, y - 118, 92, 26);
            var ours = k.Build(270, 710, y, B(Brick, Brick), B(Concrete, Wood), true, 0, 0, false);
            k.Saw(Steel, 262, 718, (int)ours.Top, 64, 4, true);
            var theirs = k.Build(2090, 2530, y, B(Brick, Brick), B(Concrete, Wood), false, 0, 0, false);
            k.Saw(Steel, 2082, 2538, (int)theirs.Top, 64, 4, false);
            // The store in the middle: brick below, glass above, powder everywhere.
            var store = k.Build(1190, 1610, y, B(Brick, Glass), B(Concrete, Wood), true, 0, 0, false, true);
            k.Saw(Wood, 1182, 1618, (int)store.Top, 60, 4, true);
            k.Kegs(1255, store.FloorY(0), 2, 2); k.Kegs(1492, store.FloorY(0), 2, 1); k.Kegs(1500, store.FloorY(1), 3, 2);  // (never under the foot of the stairs)
            k.Kegs(604, ours.FloorY(0), 1); k.Kegs(2196, theirs.FloorY(0), 1); k.Kegs(2420, theirs.FloorY(1), 2);
            // Chimneys fall in one piece, whichever way they are told to.
            foreach (float x in new[] { 930f, 1870f })
            {
                int top = k.Stack(Brick, x, y, 72, 44, 104, 6);
                k.Bolt(k.Box(Brick, x - 29, y + 624, x + 29, y + 642), top);
                k.Kegs(x + (x < 1400 ? 74 : -74), y, 2, 1);
            }
            Crates(k, 1080, y, 2, 2); Crates(k, 1720, y, 2, 2);
            k.Cart(800, y, 2); k.Cart(2000, y, 2);
            // (whoever stands in front goes first: no friend in the line of fire)
            Team(k, 0, l.Reds, (ours.X1 - 60, ours.FloorY(1)), (ours.Spot(0), ours.FloorY(0)), (ours.X0 + 64, ours.FloorY(1)));
            Team(k, 1, l.Blues, (theirs.X0 + 60, theirs.FloorY(1)), (theirs.Spot(0), theirs.FloorY(0)), (theirs.Spot(1, 100), theirs.FloorY(1)));
            return k.Map.Widen();
        }

        // ---------------- 5. the swamp ----------------

        public static GameMap Swamp(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2600, 1500, 240);
            k.Land(x => 150 + 150 * MapKit.Bump(x, 1300, 150) + 60 * MapKit.Bump(x, 640, 60) + 60 * MapKit.Bump(x, 1960, 60) + Rim(x, k.W, 170, 150), 40, 16);
            int isle = k.Flat(1240, 1360, 306, 40);
            foreach (float x in new[] { 340f, 850f, 1750f, 2260f }) k.Flat(x - 150, x + 150, 252, 40);   // mud just above the water: whoever falls off gets dirty, not drowned
            k.Paint(30);
            k.Oil(1300, isle - 39, 59, 17);                     // above the water, and a thin roof over it
            int Stilts(float cx, int top)
            {
                foreach (float x in new[] { cx - 146, cx, cx + 146 }) k.Pole(Wood, x - 10, k.Floor(x), x + 10, top - 22);
                k.Beam(Wood, cx - 164, top - 22, cx, top);
                return k.Beam(Wood, cx, top - 22, cx + 164, top);
            }
            float[] cxs = { 340, 850, 1750, 2260 }; int[] tops = { 420, 452, 452, 420 };
            var right = new int[4];
            for (int i = 0; i < 4; i++)
            {
                bool ours = i < 2;
                right[i] = Stilts(cxs[i], tops[i]);
                k.Hut(cxs[i] + (ours ? -140 : -70), cxs[i] + (ours ? 70 : 140), tops[i], Wood, Wood, ours, 104, Straw, 74);
            }
            // Bridges of rope from hut to hut and down to the island.
            k.Rope(cxs[0] + 164, tops[0] - 4, cxs[1] - 164, tops[1] - 4, right[0], right[1] - 1);
            k.Rope(cxs[2] + 164, tops[2] - 4, cxs[3] - 164, tops[3] - 4, right[2], right[3] - 1);
            k.Rope(cxs[1] + 164, tops[1] - 4, 1236, isle + 2, right[1], -1);
            k.Rope(1364, isle + 2, cxs[2] - 164, tops[2] - 4, -1, right[2] - 1);
            k.Tree(1300, 230, 18);
            k.Kegs(1262, isle, 1); k.Kegs(1338, isle, 1);
            k.Kegs(cxs[1] + 130, tops[1], 1, 1); k.Kegs(cxs[2] - 130, tops[2], 1, 1); k.Kegs(cxs[3] - 100, tops[3], 1, 1);
            foreach (float x in new[] { 1130f, 1480f, 2010f }) k.Loose(k.Keg(x, 232)); // adrift
            Team(k, 0, l.Reds, (cxs[1] - 40, tops[1]), (cxs[0] - 60, tops[0]), (cxs[0] + 110, tops[0]));
            Team(k, 1, l.Blues, (cxs[2] + 40, tops[2]), (cxs[3] + 60, tops[3]), (cxs[3] - 30, tops[3]));
            return k.Map.Widen();
        }

        // ---------------- 6. the mine ----------------

        public static GameMap Mine(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2400, 1750, 300);
            k.Land(x => 1330 + Rim(x, k.W, 60), 80, 16);
            int day = k.Flat(1080, 1320, 1340);
            k.Paint(170, true);
            k.Cave(600, 330, 1800, 1020, 34);                               // the great hall
            k.Bowl(1064, 1336, 332, 110);                                   // with a lake
            k.Cave(120, 502, 860, 640, 8); k.Cave(1540, 502, 2280, 640, 8); // lower galleries
            k.Cave(170, 802, 860, 940, 8); k.Cave(1540, 802, 2230, 940, 8); // upper ones
            k.Tunnel(31, (270, 540), (520, 800)); k.Tunnel(31, (2130, 540), (1880, 800));
            k.Fill(1160, 960, 1240, day + 40, Mat.Air);                     // the shaft
            foreach (float q in new[] { 0f, 1f }) { k.Oil(q == 0 ? 300 : k.W - 300, 724, 56, 22); k.Oil(q == 0 ? 800 : k.W - 800, 1092, 66, 24); }   // over the galleries and over the hall
            var ours = k.Build(645, 1031, 330, B(Wood, Wood, Wood), B(Wood), true, 0, 0, true, true);
            var theirs = k.Build(1369, 1755, 330, B(Wood, Wood, Wood), B(Wood), false, 0, 0, true, true);
            foreach (float q in new[] { 667f, 1733f }) k.Box(Stone, q - 20, ours.Top, q + 20, ours.Top + 38);   // the stairs hang on the other end of that floor
            k.Rope(1058, 330, 1342, 330);
            // Props in the galleries.
            foreach (var (x, y) in new[] { (250f, 502f), (390f, 502f), (524f, 502f), (300f, 802f), (598f, 802f) })
                foreach (float q in new[] { x, k.W - x })
                {
                    float f = 0; for (int i = -50; i <= 50; i += 2) f = Math.Max(f, k.Floor(q + i, y + 60));
                    k.Fill(q - 50, f - 9, q + 50, f, Mat.Stone);            // stands on a slab, for the floor is rough
                    k.Pole(Wood, q - 46, f, q - 34, f + 84); k.Pole(Wood, q + 34, f, q + 46, f + 84); k.Beam(Wood, q - 56, f + 84, q + 56, f + 98);
                }
            // Powder hangs from the ceiling.
            float roof = 0; for (float q = 1100; q < 1300; q += 4) if (Math.Abs(q - 1200) > 45) roof = Math.Max(roof, k.Floor(q, 700) > 700 ? 0 : Ceiling(k, q, 700));
            float cl = Ceiling(k, 1110, 700), cr = Ceiling(k, 1290, 700);
            int la = k.Chain(1110, cl, cl - 770, 5), lb = k.Chain(1290, cr, cr - 770, 5);
            int tray = k.Loose(k.Beam(Wood, 1100, 754, 1300, 770));
            k.Pin(tray, la, 1110, 770); k.Pin(tray, lb, 1290, 770);
            for (int i = 0; i < 4; i++) k.Loose(k.Keg(1158 + i * 28, 770));
            // A winding tower over the shaft.
            int foot = k.Strut(Wood, 1110, day, 1172, day + 210, 16, 12), other = k.Bolt(k.Strut(Wood, 1290, day, 1228, day + 210, 16, 12), foot);
            k.Bolt(k.Pole(Wood, 1150, day + 206, 1250, day + 222), foot); k.Bolt(k.Pole(Wood, 1132, day + 90, 1268, day + 102), other);
            k.Cart(412, k.Floor(412, 860), 2); k.Cart(1988, k.Floor(1988, 860), 2);
            k.Kegs(990, ours.FloorY(1), 1); k.Kegs(1410, theirs.FloorY(1), 1); k.Kegs(1700, theirs.FloorY(0), 2);
            Team(k, 0, l.Reds, (740, ours.Top), (600, k.Floor(600, 860)), (430, k.Floor(430, 560)));
            Team(k, 1, l.Blues, (1660, theirs.Top), (1800, k.Floor(1800, 860)), (1970, k.Floor(1970, 560)));
            return k.Map.Widen();
        }

        /// <summary>The first solid height above a point.</summary>
        static float Ceiling(MapKit k, float x, float y) { int q = (int)y; while (q < k.H - 1 && k.M.Data[q * k.W + (int)x] == 0) q++; return q; }

        // ---------------- 7. barges ----------------

        public static GameMap Barges(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2600, 1500, 420);
            k.Land(x => 110 + Rim(x, k.W, 420, 110), 50, 14);
            k.Paint(40);
            void Barge(float cx, int dir)
            {
                var hull = k.Hull(Steel, cx, 780, 124, 52, 520);
                float y = hull.Deck;
                // Bridge at the stern, two rooms one above the other.
                float a = cx - dir * 330, b = cx - dir * 150; float x0 = Math.Min(a, b), x1 = Math.Max(a, b);
                int c = k.Hut(x0, x1, y, Steel, Wood, dir > 0, 104, 0, 0, hull.At((x0 + x1) / 2));
                float x2 = dir > 0 ? x0 + 4 : x0 + 60, x3 = x2 + 116;
                k.Hut(x2, x3, y + 122, Wood, Wood, dir > 0, 92, 0, 0, c);
                float fx = dir > 0 ? x2 + 8 : x3 - 34; k.Loose(k.Bolt(k.Pole(Steel, fx, y + 232, fx + 26, y + 300), k.M.BlockSpecs.Count - 1));
                // Cargo.
                for (int i = 0; i < 3; i++) k.Loose(k.Crate(cx - dir * 40 + (i - 1) * 40, y, 38));
                for (int i = 0; i < 2; i++) k.Loose(k.Crate(cx - dir * 40 + (i - .5f) * 40, y + 38, 38));
                for (int i = 0; i < 2; i++) k.Loose(k.Keg(cx + dir * 96 + (i - .5f) * 29, y));
                k.Loose(k.Keg(cx + dir * 96, y + 35));
                foreach (int s in new[] { -1, 1 }) { float q = cx + s * 366; k.Loose(k.Bolt(k.Box(Steel, q - 6, y, q + 6, y + 22), hull.At(q))); }
                Team(k, dir > 0 ? 0 : 1, dir > 0 ? l.Reds : l.Blues, (cx + dir * 250, y), ((x0 + x1) / 2 + dir * 20, y), ((x2 + x3) / 2 + dir * 18, y + 232));
                k.Trim(hull);
            }
            Barge(620, 1); Barge(1980, -1);
            // A raft with something nice on it drifts in between.
            var raft = k.Hull(Wood, 1300, 220, 46, 16, 160, false, 3);
            for (int i = 0; i < 4; i++) k.Loose(k.Keg(1300 + (i - 1.5f) * 29, raft.Deck));
            for (int i = 0; i < 3; i++) k.Loose(k.Keg(1300 + (i - 1) * 29, raft.Deck + 35));
            k.Trim(raft);
            return k.Map.Widen();
        }

        // ---------------- 8. the two towers ----------------

        /// <summary>The towers of the free match, with powder stored on some of the floors.</summary>
        public static GameMap OldTowers(int seed, LevelDef l)
        {
            var map = Towers(seed, l.Reds);
            float first = map.Ground + TwoTowersMap.Slab;
            void Keg(int floor, float fromEnemy)            // counted from the side that looks at the other tower
            {
                float y = first + floor * TwoTowersMap.FloorHeight + 17.5f, x = 330 + TwoTowersMap.TowerWidth - fromEnemy;
                map.Mask.BlockSpecs.Add(World.Keg(x, y)); map.Mask.BlockSpecs.Add(World.Keg(TwoTowersMap.Width - x, y));
            }
            Keg(5, 46); Keg(5, 75); Keg(3, 46); Keg(2, 380); Keg(2, 351); Keg(1, 46);
            return map.Widen();
        }

        // ---------------- 9. ice floes ----------------

        public static GameMap IceFloes(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2600, 1500, 380);
            k.Land(x => 100 + Rim(x, k.W, 200, 90), 50, 14);
            k.Paint(30);
            float y = k.Water + 20;
            float[] at = { 215, 570, 925, 1300, 1675, 2030, 2385 }, wide = { 290, 330, 300, 340, 300, 330, 290 };
            var floe = new MapKit.Ship[7];
            for (int i = 0; i < 7; i++) floe[i] = k.Hull(Ice, at[i], wide[i], 96, 20, 420, false, 3);
            foreach (int i in new[] { 1, 5 })
            {
                bool ours = i == 1; float x0 = at[i] + (ours ? -110 : -50);
                k.Hut(x0, x0 + 160, y, Wood, Wood, ours, 100, Ice, 46, floe[i].Seg[1]);
                k.Loose(k.Keg(at[i] + (ours ? 100 : -100), y));
            }
            foreach (int i in new[] { 0, 6 }) for (int r = 0; r < 3; r++) { float x = at[i] + (i == 0 ? 35 : -35); k.Loose(k.Box(Ice, x - 25 + r * 4, y + r * 40, x + 25 - r * 4, y + r * 40 + 40)); } // cover for the last mole
            // Walls of ice in the middle, and a barrel for whoever gets there first.
            for (int r = 0; r < 3; r++) for (int i = 0; i < 2; i++) k.Loose(k.Box(Ice, at[3] - 52 + i * 52, y + r * 34, at[3] - 1 + i * 52, y + r * 34 + 34));
            foreach (float d in new[] { -100f, -71f, 71f, 100f }) k.Loose(k.Keg(at[3] + d, y));
            foreach (int i in new[] { 2, 4 }) k.Loose(k.Box(Ice, at[i] - 24, y, at[i] + 24, y + 44));
            Team(k, 0, l.Reds, (at[2] - 90, y), (at[1] - 40, y), (at[0] - 60, y));
            Team(k, 1, l.Blues, (at[4] + 90, y), (at[5] + 40, y), (at[6] + 60, y));
            foreach (var f in floe) { f.First = floe[6].First; k.Trim(f); }
            return k.Map.Widen();
        }

        // ---------------- 10. dominoes ----------------

        public static GameMap Domino(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2800, 1700, 60);
            k.Land(x => 340 + 330 * (1f - MapKit.Step(x, 60, 330) + MapKit.Step(x, 2470, 2740)), 24, 8);
            int y = k.Flat(330, 2470, 340, 20);
            // Shelves for the boulders.
            int up = k.Flat(20, 170, 700, 60); k.Flat(2630, 2780, 700, 60);
            k.Paint(60);
            k.Oil(1020, y - 68, 62, 24); k.Oil(1780, y - 68, 62, 24); k.Oil(1400, y - 78, 74, 26);
            // The slabs taper towards the foot and are lighter than they look: any good hit sends the row down.
            for (int i = 0; i < 13; i++)
            {
                float x = 740 + i * 108;
                k.Loose(k.Poly(i % 3 == 1 ? Stone : Rc, (x + 6, y), (x + 22, y), (x + 28, y + 236), (x, y + 236)), 1.4f);
            }
            var ours = k.Build(350, 660, y, B(Concrete, Concrete), B(Rc), true, 0, 0, false);
            var theirs = k.Build(2140, 2450, y, B(Concrete, Concrete), B(Rc), false, 0, 0, false);
            k.Merlons(Concrete, ours, 34, 34); k.Merlons(Concrete, theirs, 34, 34);
            foreach (float x in new[] { 697f, 2103f }) { k.Keg(x, y); k.Keg(x, y + 35); }
            foreach (int s in new[] { 0, 1 })
            {
                float x = s == 0 ? 112 : 2688, d = s == 0 ? 1 : -1;
                k.Boulder(x, up + 48, 47);
                k.Poly(Wood, (x + d * 31, up), (x + d * 85, up), (x + d * 53, up + 44)); // a wedge holds it
            }
            Team(k, 0, l.Reds, (ours.Spot(1, 80), ours.FloorY(1)), (ours.Spot(0), ours.FloorY(0)), (505, ours.Top));
            Team(k, 1, l.Blues, (theirs.Spot(1, 80), theirs.FloorY(1)), (theirs.Spot(0), theirs.FloorY(0)), (2295, theirs.Top));
            return k.Map.Widen();
        }

        // ---------------- 11. the fair ----------------

        public static GameMap Fair(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2600, 1600, 60);
            k.Land(x => 330 + Rim(x, k.W, 220), 40, 10);
            int y = k.Flat(230, 2370, 340);
            k.Paint(60); k.Map.Horizon = "front_fair";
            k.Oil(1300, y - 74, 80, 26); k.Oil(1010, y - 66, 50, 22); k.Oil(1590, y - 66, 50, 22);
            const float R = 226; float cx = 1300, cy = y + R + 74;
            // Legs in depth, the hub on one bolt.
            int leg = k.Strut(Steel, cx - 170, y, cx, cy + 6, 24, 16), leg2 = k.Bolt(k.Strut(Steel, cx + 170, y, cx, cy + 6, 24, 16), leg);
            k.Bolt(k.Pole(Steel, cx - 104, y + 92, cx + 104, y + 106), leg2);
            int hub = k.Loose(k.Pole(Steel, cx - 15, cy - 15, cx + 15, cy + 15), 1.2f);
            const int n = 8; var node = new (float x, float y)[n]; var rim = new int[n];
            for (int i = 0; i < n; i++) { double t = (i + .5) * Math.PI * 2 / n; node[i] = (cx + (float)Math.Cos(t) * R, cy + (float)Math.Sin(t) * R); }
            for (int i = 0; i < n; i++)
            {
                int spoke = k.Loose(k.Bolt(k.Strut(Steel, cx, cy, node[i].x, node[i].y, 9, 7), hub), 1.2f, 160);
                var q = node[(i + 1) % n];
                rim[i] = k.Loose(k.Bolt(k.Strut(Steel, node[i].x, node[i].y, q.x, q.y, 13, 13, BlockLayer.Front), spoke), 1.2f, 200);
            }
            k.Pin(hub, leg, cx, cy);
            for (int i = 0; i < n; i++)
            {
                var (nx, ny) = node[i];
                int cab = k.Add(new BlockSpec { Mat = Wood, X = nx, Y = ny - 30, Layer = BlockLayer.Frame, Pic = "cabin", Loose = true, Hp = 70, Verts = new[] { (-22f, -20f), (22f, -20f), (22f, 14f), (-22f, 14f) } });
                k.Pin(cab, rim[i], nx, ny);
            }
            foreach (float d in new[] { -230f, 230f }) k.Kegs(cx + d, y, 3, 2);   // fireworks
            // Stalls and a stage for each side.
            foreach (int s in new[] { -1, 1 })
            {
                bool ours = s < 0; float a = cx + s * 520, x0 = ours ? 250 : 1950, x1 = x0 + 400;
                k.Hut(a - 95, a + 95, y, Wood, Wood, ours, 104, Straw, 86);
                var st = k.Build((int)x0, (int)x1, y, B(Wood, Wood), B(Wood), ours, Straw, 96, false);
                k.Kegs((x0 + x1) / 2 + s * 20, st.FloorY(0), ours ? 1 : 2);
                Team(k, ours ? 0 : 1, ours ? l.Reds : l.Blues, (a, y), (st.Spot(1, 90), st.FloorY(1)), (st.Spot(0), st.FloorY(0)));
            }
            return k.Map.Widen();
        }

        // ---------------- 12. the flood ----------------

        public static GameMap Flood(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2600, 1700, 200);
            k.Land(x => 120 + 250 * (1f - MapKit.Step(x, 700, 1060)) + 250 * MapKit.Step(x, 1540, 1900) + Rim(x, k.W, 120), 44, 12);
            int a = k.Flat(250, 720), b = k.Flat(1880, 2350);
            k.Paint(70);
            k.Map.FloodStep = 46;
            var ours = k.Build(270, 660, a, B(Stone, Brick, Wood), B(Concrete, Wood), true, Straw, 100, false);
            var theirs = k.Build(1940, 2330, b, B(Stone, Brick, Wood), B(Concrete, Wood), false, Straw, 100, false);
            // A raft for each and a wreck between them; they come up with the water.
            foreach (float x in new[] { 1130f, 1470f }) k.Trim(k.Hull(Wood, x, 200, 40, 14, 160, false, 3));
            var wreck = k.Hull(Wood, 1300, 100, 40, 14, 120, false, 3);
            for (int i = 0; i < 2; i++) k.Loose(k.Keg(1300 + (i - .5f) * 30, wreck.Deck));
            k.Trim(wreck);
            Crates(k, 700, a, 1, 1); Bales(k, 1894, b, 1);
            k.Kegs(ours.X1 - 60, ours.FloorY(2), 1); k.Kegs(theirs.X0 + 60, theirs.FloorY(2), 1); k.Kegs(2195, theirs.FloorY(1), 1);
            Team(k, 0, l.Reds, (ours.Spot(1), ours.FloorY(1)), (ours.Spot(0), ours.FloorY(0)), (ours.Spot(2), ours.FloorY(2)));
            Team(k, 1, l.Blues, (theirs.Spot(1), theirs.FloorY(1)), (theirs.Spot(0), theirs.FloorY(0)), (theirs.Spot(2), theirs.FloorY(2)));
            return k.Map.Widen();
        }

        // ---------------- 14. the moon ----------------

        public static GameMap Moon(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2900, 2000, 50);
            k.Land(x =>
            {
                float h = 430 + Rim(x, k.W, 260, 230);
                h += 330 * MapKit.Bump(x, 1010, 46) + 420 * MapKit.Bump(x, 1870, 52) + 150 * MapKit.Bump(x, 1440, 60);   // spires
                foreach (var (cx, r) in new[] { (860f, 90f), (1220f, 130f), (1650f, 120f), (2060f, 90f) })                        // craters with a rim
                { float d = Math.Abs(x - cx) / r; h += d < 1 ? -96 * (1 - d * d) : 34 * MapKit.Bump(d, 1.12f, .24f); }
                return h;
            }, 60, 16);
            int a = k.Flat(270, 740), b = k.Flat(2160, 2630), c = k.Flat(1395, 1485);
            k.Paint(110);
            k.Map.Gravity = .42f; k.Map.Space = true; k.Map.Horizon = "front_moon";
            foreach (int s in new[] { 0, 1 })
            {
                bool ours = s == 0; int x0 = ours ? 300 : 2230, y = ours ? a : b;
                var h = k.Build(x0, x0 + 370, y, B(Steel, Glass), B(Steel, Steel), ours, 0, 0, false);
                float t = h.Top, m = (h.X0 + h.X1) / 2f;
                k.Poly(Glass, (m - 130, t), (m, t), (m, t + 92), (m - 86, t + 64)); k.Poly(Glass, (m, t), (m + 130, t), (m + 86, t + 64), (m, t + 92)); // a dome
                float q = ours ? h.X1 + 44 : h.X0 - 44;
                int mast = k.Stack(Steel, q, y, 20, 8, 80, 4); k.Bolt(k.Strut(Steel, q - 40, y + 300, q + 34, y + 338, 10, 10), mast);
                k.Kegs(m, h.FloorY(0), ours ? 1 : 2);
                Team(k, s, ours ? l.Reds : l.Blues, (h.Spot(1, 90), h.FloorY(1)), (h.Spot(0), h.FloorY(0)), (ours ? 860 : 2060, k.Floor(ours ? 860 : 2060)));
            }
            // Somebody forgot his landing craft: full tanks.
            int leg = k.Strut(Steel, 1406, c, 1428, c + 52, 9, 9, BlockLayer.Front), leg2 = k.Strut(Steel, 1474, c, 1452, c + 52, 9, 9, BlockLayer.Front);
            int deck = k.Beam(Steel, 1396, c + 50, 1484, c + 64); k.Bolt(leg, deck); k.Bolt(leg2, deck);
            k.Kegs(1440, c + 64, 3, 1); k.Beam(Steel, 1396, c + 99, 1484, c + 109); k.Poly(Steel, (1404, c + 109), (1476, c + 109), (1456, c + 160), (1424, c + 160));
            return k.Map.Widen();
        }

        // ---------------- 15. the fortress and the frigate ----------------

        public static GameMap Siege(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 2900, 1900, 360);
            k.Land(x => 90 + 500 * (1f - MapKit.Step(x, 980, 1080)) + Rim(x, k.W, 60) * (x < 500 ? 1 : 0), 40, 12);
            int y = k.Flat(230, 975, 600, 22);
            k.Paint(80);
            k.Fill(975, 200, 1015, 592, Mat.Stone); // the quay
            k.Oil(840, y - 92, 84, 26);              // runs out into the sea when somebody finds it
            var keep = k.Build(260, 650, y, B(Stone, Stone, Brick), B(Concrete, Wood, Concrete), true, 0, 0);
            k.Merlons(Stone, keep);
            var wall = k.Build(690, 950, y, B(Stone), B(Concrete), true, 0, 0);
            k.Merlons(Stone, wall);
            k.Kegs(560, keep.FloorY(0), 1); k.Kegs(840, wall.FloorY(0), 1);
            Frigate(k, 2080, l);
            Team(k, 0, l.Reds, (820, wall.Top), (keep.Spot(1), keep.FloorY(1)), (keep.Spot(2), keep.FloorY(2)));
            return k.Map.Widen();
        }

        static void Frigate(MapKit k, float cx, LevelDef l)
        {
            const float L = 900, over = 84; float y = k.Water + over, x0 = cx - L / 2;
            var hull = k.Hull(Wood, cx, L, 176, over, 520, true, 9);
            int Seg(float x) => hull.At(x);
            // The stern: two cabins; the bow: a raised deck.
            int c = k.Hut(cx + 190, cx + 420, y, Wood, Wood, false, 104, 0, 0, Seg(cx + 300));
            int top = k.Hut(cx + 280, cx + 424, y + 122, Wood, Wood, false, 92, 0, 0, c);
            int fore = k.Loose(k.Bolt(k.Box(Wood, x0 + 24, y, x0 + 96, y + 34), Seg(x0 + 60)));
            k.Loose(k.Bolt(k.Strut(Wood, x0 + 40, y + 20, x0 - 130, y + 96, 14, 6), fore)); // bowsprit
            // Masts with sails: they burn, and go over the side when cut.
            foreach (var (x, n) in new[] { (cx - 262, 5), (cx - 40, 6), (cx + 146, 4) })
            {
                int last = Seg(x);
                for (int i = 0; i < n; i++)
                {
                    float w = 19 - i * 2;
                    int p = k.Loose(k.Bolt(k.Pole(Wood, x - w / 2, y + i * 84, x + w / 2, y + i * 84 + 84), last)); last = p;
                    if (i == 0 || i == n - 1 && n == 5) continue;
                    float half = 78 - i * 7; int yard = k.Loose(k.Bolt(k.Pole(Wood, x - half - 8, y + i * 84 + 74, x + half + 8, y + i * 84 + 82), p));
                    k.Loose(k.Bolt(k.Add(new BlockSpec
                    {
                        Mat = Straw, X = x, Y = y + i * 84 + 38, Layer = BlockLayer.Frame, Pic = "sail", Verts = new[] { (-half - 6, -34f), (half + 6, -34f), (half, 35f), (-half, 35f) },
                    }), yard), .06f, 40);
                }
            }
            for (int i = 0; i < 2; i++) k.Loose(k.Keg(cx - 116 + (i - .5f) * 29, y));
            k.Loose(k.Keg(cx - 116, y + 35));
            for (int i = 0; i < 2; i++) k.Loose(k.Crate(cx + 80 + i * 38, y));
            Team(k, 1, l.Blues, (cx - 300, y), (cx + 330, y), (cx + 350, y + 232));
            k.Trim(hull, 160);
        }

        // ---------------- 16. the volcano ----------------

        public static GameMap Volcano(int seed, LevelDef l)
        {
            var k = new MapKit(seed, 3000, 2100, 150);
            k.Land(x =>
            {
                float d = Math.Abs(x - 1500), cone = 600 * (float)Math.Pow(MapKit.Clamp01(1f - Math.Max(d, 76) / 560f), 1.35f), mouth = 120 * (1f - MapKit.Step(d, 40, 82));
                float sea = 240 * (MapKit.Bump(x, 950, 88) + MapKit.Bump(x, 2050, 88));                                // lava on both sides of it
                return 300 + 120 * MapKit.Step(d, 700, 860) + cone - mouth - sea + Rim(x, k.W, 170);
            }, 40, 14);
            int a = k.Flat(270, 800), b = k.Flat(2200, 2760);
            k.Paint(120);
            k.Map.Lava = true; k.Map.CraterX = 1500; k.Map.CraterY = k.Floor(1500) + 30;
            var ours = k.Build(300, 690, a, B(Concrete, Brick), B(Rc, Concrete), true, Steel, 60, false);
            var keep = k.Build(2320, 2720, b, B(Rc, Steel, Rc), B(Rc, Steel, Rc), false, 0, 0);
            k.Merlons(Rc, keep, 36, 36);
            Crates(k, 760, a, 2, 2); Crates(k, 2240, b, 2, 2);
            k.Kegs(600, ours.FloorY(0), 1); k.Kegs(2424, keep.FloorY(2), 1);
            foreach (float x in new[] { 1230f, 1770f }) { float s = x < 1500 ? -1 : 1; k.Boulder(x, SlopeTop(k, x, 40) + 41, 40); k.Poly(Wood, (x + s * 20, k.Floor(x + s * 20)), (x + s * 66, k.Floor(x + s * 66)), (x + s * 40, k.Floor(x + s * 20) + 34)); }
            Team(k, 0, l.Reds, (ours.X1 - 60, ours.FloorY(1)), (ours.Spot(0), ours.FloorY(0)), (ours.X0 + 64, ours.FloorY(1)));
            Team(k, 1, l.Blues, (keep.Spot(1), keep.FloorY(1)), (keep.Spot(0), keep.FloorY(0)), (2665, keep.Top));
            return k.Map.Widen();
        }

        static float SlopeTop(MapKit k, float x, float r) { float y = 0; for (float d = -r; d <= r; d += 2) y = Math.Max(y, k.Floor(x + d) - r + (float)Math.Sqrt(r * r - d * d)); return y; }
    }
}
