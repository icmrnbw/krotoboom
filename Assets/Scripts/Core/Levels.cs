using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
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
        /// <summary>Where a volcano spits from, and how far the water rises each time.</summary>
        public float CraterX, CraterY, FloodStep;
        /// <summary>Lava instead of water.</summary>
        public bool Lava;
        /// <summary>Pull of the place compared with the earth.</summary>
        public float Gravity = 1f;
        /// <summary>Height of the soil behind caves at every x, before anything was dug (null: caves show the sky).</summary>
        public float[] Back;

        /// <summary>The world of this place, with its mines; the blocks have no physics yet and there is nobody in it.</summary>
        public World Open()
        {
            var w = new World(Mask, Water) { G = World.Gravity * Gravity, Rise = FloodStep, Airless = Space };
            foreach (var (x, y) in Mines) w.Mines.Add(new LandMine { X = x, Y = y });
            return w;
        }
    }

    /// <summary>One day of the campaign.</summary>
    public sealed class LevelDef
    {
        public int Day;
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
            (WeaponType.MegaBomb, 1), (WeaponType.Orbital, 1), (WeaponType.Airstrike, 2), (WeaponType.Napalm, 2), (WeaponType.AcidRain, 2), (WeaponType.Barrage, 2),
            (WeaponType.Slab, 3), (WeaponType.Homing, 3), (WeaponType.Vacuum, 3), (WeaponType.Tesla, 3), (WeaponType.Blaster, 3),
        };
        /// <summary>The two that can end a day with one shot come with the third turn.</summary>
        const int Late = 3;
        public void Arm(World w)
        {
            foreach (var (t, n) in Heavy) w.Supply(t, n, t is WeaponType.MegaBomb or WeaponType.Orbital ? Late : 0);
            w.Supply(WeaponType.Teleport, Teleports);
        }

        /// <summary>Health of a mole at the start, by its place in the team.</summary>
        public int Hp(int team, int index) => team == 0 ? RedHp : BossHp > 0 && index == Blues - 1 ? BossHp : BlueHp;
    }

    public static partial class Maps
    {
        /// <summary>The first map of the game: two mirrored towers with an island between them.</summary>
        public static GameMap TwoTowers(int seed, int molesPerTeam)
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
