using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>A hollow in the ground full of oil: its middle and how far it reaches.</summary>
    public struct OilPocket { public float X, Y, RX, RY; }

    /// <summary>A place to fight in: the ground with the blocks to be built on it, water and where the moles stand.</summary>
    public sealed class GameMap
    {
        public TerrainMask Mask;
        public int Water;
        /// <summary>Height of the ground that the horizon lines up with.</summary>
        public float Ground;
        /// <summary>Is there a ruined city on the horizon?</summary>
        public bool City = true;
        /// <summary>What stands on the near horizon: the front line, the moon or the fair.</summary>
        public string Horizon = "front";
        /// <summary>No air: a black sky with stars and the earth in it, nothing grows.</summary>
        public bool Space;
        public readonly List<SpawnPoint> Spawns = new List<SpawnPoint>();
        /// <summary>Mines lying in wait from the start.</summary>
        public readonly List<(float x, float y)> Mines = new List<(float, float)>();
        public readonly List<OilPocket> Oil = new List<OilPocket>();
        /// <summary>Where a volcano spits from, and how far the water rises each time.</summary>
        public float CraterX, CraterY, FloodStep;
        /// <summary>Lava instead of water.</summary>
        public bool Lava;
        /// <summary>High above the city: clouds instead of water, the ground is the tops of skyscrapers.</summary>
        public bool Sky;
        /// <summary>Pull of the place compared with the earth.</summary>
        public float Gravity = 1f;
        /// <summary>Height of the soil behind caves at every x, before anything was dug (null: caves show the sky).</summary>
        public float[] Back;
        /// <summary>Width of the land on either side of the place proper. Nothing stands there and nothing is dropped there by itself.</summary>
        public int Side;

        /// <summary>The world of this place, with its mines; the blocks have no physics yet and there is nobody in it.</summary>
        public World Open()
        {
            var w = new World(Mask, Water) { G = World.Gravity * Gravity, Rise = FloodStep, Airless = Space, Abyss = Sky, Cave = Back != null, Side = Side };
            foreach (var (x, y) in Mines) w.Mines.Add(new LandMine { X = x, Y = y });
            float top = 0; foreach (var b in Mask.BlockSpecs) top = Math.Max(top, b.Y);
            w.High = Math.Min(Mask.Height - 60f, Math.Max(Ground + 800f, top + 230f));
            foreach (var o in Oil) w.FillPocket(o.X, o.Y, o.RX, o.RY);
            return w;
        }

        /// <summary>As far as the camera looks past the last thing of a place.</summary>
        public const int Margin = 250;

        /// <summary>
        /// Adds land on both sides, as wide as the camera can look: hills that go on from the edge, or the bed of
        /// the sea. It used to be only drawn there, and shells made no holes in it. Everything moves to the right
        /// by the width of the left side.
        /// </summary>
        public GameMap Widen(int side = Margin)
        {
            var old = Mask; int W = old.Width, H = old.Height, w = W + 2 * side;
            var m = new TerrainMask(w, H);
            for (int y = 0; y < H; y++) Array.Copy(old.Data, y * W, m.Data, y * w + side, W);
            float[] back = null;
            if (Back != null) { back = new float[w]; Array.Copy(Back, 0, back, side, W); }
            foreach (bool right in new[] { false, true })
            {
                int edge = right ? W - 1 : 0, top = H;
                while (top > 0 && !Mat.IsSolid(old.Data[(top - 1) * W + edge])) top--;
                if (top == 0) continue;
                bool land = top > Water + 4;
                var rnd = new Random(top * 7919 + W * 31 + edge);
                float o = (float)rnd.NextDouble() * 1000f, slow = MapKit.Noise(o), grit = MapKit.Noise(o * 2f);
                int At(int d) => right ? side + W - 1 + d : side - d;          // d pixels away from the old edge
                for (int d = 1; d <= side; d++)
                {
                    float t = top + (MapKit.Noise(o + d * 0.006f) - slow) * 60f + (MapKit.Noise(o * 2f + d * 0.022f) - grit) * 12f;
                    t = land ? Math.Max(t, Water + 12) : Math.Max(Math.Min(t - d * 0.08f, Water - 16), Math.Min(top, 30));
                    int x = At(d), n = Math.Max(4, Math.Min(H, (int)t));
                    for (int y = 0; y < n; y++) m.Data[y * w + x] = Mat.Dirt;
                    if (back != null) back[x] = t;
                }
                for (int i = side * top / 16000; i >= 0; i--)                  // stones, as many as elsewhere
                {
                    int r = rnd.Next(9, 28), cx = At(rnd.Next(r + 2, side)), cy = rnd.Next(20, Math.Max(21, top - 24));
                    for (int y = Math.Max(0, cy - r); y <= Math.Min(H - 1, cy + r); y++)
                        for (int x = Math.Max(0, cx - r); x <= Math.Min(w - 1, cx + r); x++)
                            if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r && m.Data[y * w + x] != Mat.Air) m.Data[y * w + x] = Mat.Stone;
                }
            }
            foreach (var b in old.BlockSpecs) { b.X += side; b.JointX += side; m.BlockSpecs.Add(b); }
            foreach (var l in old.Links) { var q = l; q.X += side; m.Links.Add(q); }
            for (int i = 0; i < Spawns.Count; i++) { var s = Spawns[i]; s.X += side; Spawns[i] = s; }
            for (int i = 0; i < Mines.Count; i++) Mines[i] = (Mines[i].x + side, Mines[i].y);
            for (int i = 0; i < Oil.Count; i++) { var o = Oil[i]; o.X += side; Oil[i] = o; }
            if (CraterX > 0) CraterX += side;
            Mask = m; Back = back; Side += side;
            return this;
        }
    }

    /// <summary>One day of the campaign.</summary>
    public sealed class LevelDef
    {
        public int Day;
        /// <summary>Name its stars are kept under, "day" and its number unless given: a day that moved on when a new one came in keeps its old name.</summary>
        public string Key;
        public string Title, Story;
        /// <summary>What the paper writes after a victory.</summary>
        public string Won;
        /// <summary>Name of the set of colours, see Palette.</summary>
        public string Look = "City";
        /// <summary>Music of the day: battle, carnival or night.</summary>
        public string Music = "battle";
        public Func<int, LevelDef, GameMap> Build;
        public int Reds = 3, Blues = 3, RedHp = 100, BlueHp = 100;
        /// <summary>Health of the last mole of the other side when it is a tough one.</summary>
        public int BossHp;
        /// <summary>What the place does after both teams have moved.</summary>
        public DayEvent Event;
        /// <summary>Third star: win in this many turns of one's own.</summary>
        public int Turns = 8;
        /// <summary>Second star: nobody lost, or at most one on the hard days.</summary>
        public bool MayLoseOne;
        /// <summary>Time of day at the start, 0..1 (0.1 morning, 0.52 sunset, 0.74 night), and how fast it goes on.</summary>
        public float Hour = .15f, HourStep = 1f / 14f;
        /// <summary>How dark its night is; 1 = like any other.</summary>
        public float Darkness = 1f;
        /// <summary>Deep under the ground: nothing can be sent up into the sky.</summary>
        public bool NoSky;
        /// <summary>Weather that may come; null = anything.</summary>
        public WeatherKind[] Weather;
        /// <summary>How badly the other side aims, radians.</summary>
        public float BotError = .03f;

        /// <summary>After so many rounds without a winner the sky begins to fall.</summary>
        public const int DoomAfter = 12;

        /// <summary>How often each team may jump through space.</summary>
        public int Teleports = 3;

        /// <summary>The heavy things are counted out in the campaign, the rest is there for the taking.</summary>
        static readonly (WeaponType, int)[] Heavy =
        {
            (WeaponType.MegaBomb, 1), (WeaponType.Orbital, 1), (WeaponType.Nuke, 1), (WeaponType.Airstrike, 2), (WeaponType.Napalm, 2), (WeaponType.AcidRain, 2), (WeaponType.Barrage, 2),
            (WeaponType.Slab, 3), (WeaponType.Homing, 3), (WeaponType.Vacuum, 3), (WeaponType.Tesla, 3), (WeaponType.Blaster, 3),
        };
        /// <summary>The two that can end a day with one shot come with the third turn, the one that puts out the sun with the second.</summary>
        static int From(WeaponType t) => t switch { WeaponType.MegaBomb or WeaponType.Orbital => 3, WeaponType.Nuke => 2, _ => 0 };
        public void Arm(World w)
        {
            foreach (var (t, n) in Heavy) w.Supply(t, n, From(t));
            if (NoSky) w.Supply(WeaponType.Nuke, 0);
            w.Supply(WeaponType.Teleport, Teleports);
        }

        /// <summary>Health of a mole at the start, by its place in the team.</summary>
        public int Hp(int team, int index) => team == 0 ? RedHp : BossHp > 0 && index == Blues - 1 ? BossHp : BlueHp;
    }

    public static partial class Maps
    {
        /// <summary>The first map of the game: two mirrored towers with an island between them.</summary>
        public static GameMap TwoTowers(int seed, int molesPerTeam) => Towers(seed, molesPerTeam).Widen();

        static GameMap Towers(int seed, int molesPerTeam)
        {
            var map = new GameMap { Water = TwoTowersMap.WaterLevel };
            map.Mask = TwoTowersMap.Generate(seed, map.Spawns, molesPerTeam);
            float low = float.MaxValue;
            foreach (var s in map.Spawns) low = Math.Min(low, s.Y);
            map.Ground = low - TwoTowersMap.Slab;
            return map;
        }
    }
}
