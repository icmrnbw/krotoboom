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
        public readonly List<SpawnPoint> Spawns = new List<SpawnPoint>();
        /// <summary>Mines lying in wait from the start.</summary>
        public readonly List<(float x, float y)> Mines = new List<(float, float)>();
        /// <summary>Where a volcano spits from, and how far the water rises each time.</summary>
        public float CraterX, CraterY, FloodStep = 40f;
        /// <summary>Lava instead of water.</summary>
        public bool Lava;
        /// <summary>Pull of the place compared with the earth.</summary>
        public float Gravity = 1f;
        /// <summary>Height of the soil behind caves at every x, before anything was dug (null: caves show the sky).</summary>
        public float[] Back;
    }

    /// <summary>One day of the campaign.</summary>
    public sealed class LevelDef
    {
        public int Day;
        public string Title, Story;
        /// <summary>Name of the set of colours, see Palette.</summary>
        public string Look = "City";
        /// <summary>Music of the day: battle, carnival or night.</summary>
        public string Music = "battle";
        public Func<int, LevelDef, GameMap> Build;
        public int Reds = 3, Blues = 3, RedHp = 100, BlueHp = 100;
        /// <summary>Third star: win in this many turns of one's own.</summary>
        public int Turns = 8;
        /// <summary>Second star: nobody lost, or at most one on the hard days.</summary>
        public bool MayLoseOne;
        /// <summary>Time of day at the start, 0..1 (0.1 morning, 0.52 sunset, 0.74 night), and how fast it goes on.</summary>
        public float Hour = .15f, HourStep = 1f / 14f;
        /// <summary>Weather that may come; null = anything.</summary>
        public WeatherKind[] Weather;
        /// <summary>How badly the other side aims, radians.</summary>
        public float BotError = .03f;
    }

    /// <summary>The days of the campaign in order.</summary>
    public static class Campaign
    {
        public static readonly LevelDef[] Days = { new LevelDef { Day = 1, Title = "Две башни", Story = "Башня против башни.", Build = (seed, l) => Maps.TwoTowers(seed, 3) } };
    }

    public static class Maps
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
