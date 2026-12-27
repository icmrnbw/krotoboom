using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    /// <summary>What a place does by itself after both teams have moved.</summary>
    public enum DayEvent : byte { None, Kegs, Eruption, Flood, MarshGas, Meteors, Doom }

    /// <summary>
    /// The dangers of the places: kegs of powder that set each other off, water that rises and carries what is
    /// light, ice, marsh gas, volcanoes and stones from the sky.
    /// </summary>
    public sealed partial class World
    {
        // ---------------- powder kegs ----------------

        /// <summary>Something about to go up. The small delay makes a row of kegs go off one after another.</summary>
        sealed class Powder { public float X, Y, Wait, Power; public int Radius, Damage; public bool Sparks; }
        readonly List<Powder> _powder = new List<Powder>();
        readonly List<Block> _kegs = new List<Block>();
        public IReadOnlyList<Block> Kegs => _kegs;

        public const int KegRadius = 88, KegDamage = 44;
        public const float KegPower = 2.4f;

        void LightKeg(float x, float y) => _powder.Add(new Powder { X = x, Y = y, Wait = 0.05f + 0.13f * (float)_rng.NextDouble(), Radius = KegRadius, Damage = KegDamage, Power = KegPower, Sparks = true });

        /// <summary>How likely a blast is to set off a keg: a hard knock does it at once, the flames often do (for the bot).</summary>
        public float Lights(Block k, float x, float y, int radius, int damage, float power = 2.2f)
        {
            float reach = radius + 15f, fire = reach * 1.5f + 20f, dx = k.X - x, dy = k.Y - y;
            if (dx * dx + dy * dy > (fire + k.Radius) * (fire + k.Radius)) return 0f;
            float d = DistanceTo(k, x, y);
            if (d < reach && damage * power * (1f - d / reach) >= k.Hp) return 1f;
            return d < fire && k.Foam <= 0 ? Materials.Flammability(k.Mat) * (0.5f + 0.5f * (1f - d / fire)) * FireFactor : 0f;
        }

        /// <summary>Is there a part of a building at this point, or right beside it (for the bot)?</summary>
        public bool HouseAt(float x, float y) { var b = BlockAt(x, y, 8f); return b != null && b.Mat != Mat.Keg; }

        /// <summary>Is there earth or stone at this point, or a hand's breadth beside it (for the bot)?</summary>
        public bool RockAt(float x, float y) { int i = (int)x, j = (int)y; return Mask.Solid(i, j) || Mask.Solid(i, j + 9) || Mask.Solid(i - 9, j) || Mask.Solid(i + 9, j); }

        void StepKegs()
        {
            for (int i = _powder.Count - 1; i >= 0; i--)
            {
                var p = _powder[i];
                p.Wait -= Dt;
                if (p.Wait > 0) continue;
                _powder.RemoveAt(i);
                Explode(p.X, p.Y, p.Radius, p.Damage, 0.5f, p.Power);
                if (p.Sparks && _rng.NextDouble() < 0.4) SpillFire(p.X, p.Y, 3);
            }
            for (int i = _chutes.Count - 1; i >= 0; i--) if (StepChute(_chutes[i])) _chutes.RemoveAt(i);
        }

        /// <summary>A keg that will blow up in a moment or is still in the air; null when there is none.</summary>
        string LitKeg()
        {
            if (_powder.Count > 0) return "powder";
            foreach (var b in _kegs) if (!b.Broken && (b.Burning || b.Chute)) return $"keg {(b.Burning ? "burning" : "on its parachute")} at {b.X:0},{b.Y:0}";
            return null;
        }

        /// <summary>The outline of a keg standing upright, 27 x 35 px.</summary>
        public static BlockSpec Keg(float x, float y) => new BlockSpec
        {
            Mat = Mat.Keg, X = x, Y = y, Pic = "keg", Layer = BlockLayer.Front,
            Verts = new[] { (-10f, -17.5f), (10f, -17.5f), (13.5f, -7f), (13.5f, 7f), (10f, 17.5f), (-10f, 17.5f), (-13.5f, 7f), (-13.5f, -7f) },
        };

        // ---------------- parachutes ----------------

        readonly List<Block> _chutes = new List<Block>();

        /// <summary>A keg on a parachute.</summary>
        public Block DropKeg(float x, float y)
        {
            var b = AddBlock(Keg(x, y));
            b.Chute = true; b.Awake = true;
            _chutes.Add(b);
            _physics?.Impulse(b, Wind * 5f, -120f, 0);
            return b;
        }

        /// <summary>Hangs under its parachute and drifts with the wind. True when it is down (or gone).</summary>
        bool StepChute(Block b)
        {
            if (b.Broken) return true;
            if (_physics != null) _physics.Impulse(b, (Wind * 6f - b.VX) * 0.04f, 0, (-b.Angle * 3f - b.W) * 0.1f);
            else { b.Y -= 150f * Dt; }
            // Caught by its side on a slope or on another keg it is down, too.
            b.Hanging = b.VX * b.VX + b.VY * b.VY < 20f * 20f ? b.Hanging + 1 : 0;
            bool down = b.Y < WaterLevel + 14f || b.Hanging > 20 || SolidUnder(b);
            if (down) b.Chute = false;
            if (down && b == Crate) _physics?.Impulse(b, -b.VX, -0.8f * b.VY, -b.W);
            return down;
        }

        bool SolidUnder(Block b)
        {
            for (int i = -1; i <= 1; i++)
            {
                float x = b.X + i * 9f, y = b.Y - 21f;
                if (Mask.Solid((int)x, (int)y)) return true;
                var o = BlockAt(x, y, 0);
                if (o != null && o != b) return true;
            }
            return false;
        }

        // ---------------- water ----------------

        /// <summary>The surface of the water, smoothly.</summary>
        public float WaterY { get; private set; }
        float _waterTo;
        public bool WaterMoving => Math.Abs(_waterTo - WaterY) > 0.01f;

        /// <summary>How far the water comes up after every round here.</summary>
        public float Rise;

        /// <summary>Would a mole land in the water if it were pushed a good step to one side?</summary>
        public bool WaterBeside(Mole m, int side)
        {
            for (int d = 40; d <= 130; d += 30)
            {
                float x = m.X + side * d;
                if (SolidAt(x, m.Y + 14f)) return false;                 // a wall saves it
                bool floor = false;
                for (float y = m.Y + 6f; y > WaterY && !floor; y -= 4f) floor = SolidAt(x, y);
                if (!floor) return true;
            }
            return false;
        }

        /// <summary>Can a mole walk on this way without falling into the water, off a cliff or on a mine?</summary>
        public bool SafeAhead(Mole m, int dir, float ahead = 26f)
        {
            float x = m.X + dir * ahead;
            if (x < 14 || x > Mask.Width - 14) return false;
            foreach (var n in Mines) if (Math.Abs(n.X - x) < 34f && Math.Abs(n.Y - m.Y) < 40f) return false;
            for (float y = m.Y + 14f; y > Math.Max(WaterY, m.Y - 130f); y -= 3f) if (SolidAt(x, y)) return true;
            return false;
        }

        /// <summary>Is what is at this point nothing to rely on: stairs, or a thing that swings or floats?</summary>
        public bool Shaky(float x, float y) { var b = BlockAt(x, y, 0); return b != null && (b.Loose && b.Sway <= 0 || b.IsStairs || b.Burning || b.Mat == Mat.Keg); }

        /// <summary>Is what is at this point a floe, a raft or a deck: it floats and rocks, but it carries.</summary>
        public bool Carries(float x, float y) { var b = BlockAt(x, y, 0); return b != null && b.Loose && b.Sway <= 0 && b.Area > 3000f && b.Speed < 40f && !b.IsStairs && !b.Burning && b.Mat != Mat.Keg; }

        /// <summary>The water begins to rise (or fall) to a new level.</summary>
        public void Flood(float to) => _waterTo = to;

        void StepWater()
        {
            if (!WaterMoving) return;
            float step = 24f * Dt;
            WaterY = Math.Abs(_waterTo - WaterY) <= step ? _waterTo : WaterY + Math.Sign(_waterTo - WaterY) * step;
            int level = (int)Math.Round(WaterY);
            if (level == WaterLevel) return;
            WaterLevel = level;
            if (!Abyss) _physics?.Water(level);
        }

        /// <summary>A block going under splashes once; how much of it is under water is kept for the picture.</summary>
        void Splash(Block b)
        {
            float wet = (WaterLevel - b.Y + b.Radius) / (2f * b.Radius);
            wet = wet < 0 ? 0 : wet > 1 ? 1 : wet;
            if (wet > 0.5f && b.Wet <= 0.5f && b.VY < -60f) Splashes.Add(new SplashEvent { X = b.X, Size = Math.Min(4f, 0.6f + b.Area / 4000f) });
            b.Wet = Abyss ? wet > 0.5f ? 0.51f : 0 : wet;          // (clouds carry nothing)
        }

        // ---------------- cables ----------------

        readonly List<Block> _cables = new List<Block>();
        /// <summary>Places where a cable is just losing its strands.</summary>
        public readonly List<DigEvent> Frays = new List<DigEvent>();

        public IReadOnlyList<Block> Cables => _cables;

        /// <summary>What a link can still carry: one that has been hit gives way sooner.</summary>
        public static float Holds(Block link) => link.Holds * (0.5f + 0.5f * link.Hp / link.MaxHp);

        /// <summary>A cable with more hanging on it than it can carry gives way strand by strand.</summary>
        void StepCables()
        {
            foreach (var b in _cables)
            {
                if (b.Broken || b.Pull <= Holds(b)) continue;
                DamageBlock(b, Math.Min(150f, 45f + 160f * (b.Pull / Holds(b) - 1f)) * Dt);
                if ((Tick + b.Id * 5) % 14 == 0 && Frays.Count < 64) Frays.Add(new DigEvent { X = b.X, Y = b.Y });
            }
        }

        /// <summary>Is a cable about to snap?</summary>
        bool Fraying() { foreach (var b in _cables) if (!b.Broken && b.Pull > Holds(b)) return true; return false; }

        /// <summary>What part of what is left of a block a blast would take, 0..1 (for the bot).</summary>
        public static float Share(Block b, float x, float y, int radius, int damage, float power = 2.2f)
        {
            float dx = b.X - x, dy = b.Y - y, reach = radius + 15f;
            if (dx * dx + dy * dy > (reach + b.Radius) * (reach + b.Radius)) return 0f;
            float d = DistanceTo(b, x, y);
            return d >= reach ? 0f : Math.Min(1f, damage * power * (1f - d / reach) / Math.Max(1f, b.Hp));
        }

        // ---------------- moles on moving things ----------------

        /// <summary>What a mole weighs on things that float, in the units of block masses.</summary>
        public const float MoleWeight = 1000f;

        /// <summary>The block a mole's feet are on.</summary>
        Block Under(Mole m)
        {
            float x0 = m.X - Mole.HalfW, x1 = m.X + Mole.HalfW + 1;
            Block best = null; float near = float.MaxValue;
            var g = _grid.Around(x0, m.Y - 3f, x1, m.Y);
            while (g.Next(out int i))
            {
                var b = Blocks[i];
                if (b.Broken || b.Background || !BoxOverlaps(b, x0, m.Y - 2.5f, x1, m.Y)) continue;
                float d = DistanceTo(b, m.X, m.Y - 2f);
                if (d < near) { near = d; best = b; }
            }
            return best;
        }

        /// <summary>Moles ride on what they stand on: barges, floes, bridges, a wheel that begins to turn.</summary>
        void CarryMoles()
        {
            foreach (var m in Moles)
            {
                var b = m.On;
                if (b == null) continue;
                if (b.Broken || m.Drowned || !m.Grounded || m.Knocked || m.DigTime > 0) { m.On = null; continue; }
                if (!b.Awake) continue;
                float vx = b.VX - b.W * (m.Y - b.Y), vy = b.VY + b.W * (m.X - b.X);
                if (vx * vx + vy * vy > 150f * 150f) continue; // too rough a ride
                float x = m.X + vx * Dt, y = m.Y;
                if (Math.Abs(vx) > 0.01f && !BoxHit(x, y + 2f)) m.X = x;
                for (int i = 0; i < 4 && BoxHit(m.X, m.Y); i++) m.Y += 1f;
                for (int i = 0; i < 4 && !GroundBelow(m); i++) m.Y -= 1f;
                if (!GroundBelow(m) || BoxHit(m.X, m.Y)) m.Y = y;
            }
        }

        /// <summary>Looks what every mole stands on now and lets it feel the weight.</summary>
        void FindFooting()
        {
            foreach (var m in Moles)
            {
                m.On = m.Drowned || !m.Grounded || m.Knocked || m.DigTime > 0 ? null : Under(m);
                if (m.On != null && (m.On.Loose || m.On.Wet > 0 || m.On.Density < 0.98f)) _physics?.Press(m.On, m.X, m.Y, MoleWeight);
            }
        }

        // ---------------- ice ----------------

        bool _slippery;

        /// <summary>
        /// On ice a mole gathers speed slowly, slides on after it has stopped walking, and slips down when
        /// the floe tilts.
        /// </summary>
        void Skid(Mole m, ref int dir)
        {
            m.Skidding = false;
            if (m.On == null || m.On.Broken || m.On.Mat != Mat.Ice) { m.Slide = 0; return; }
            float pull = (float)-Math.Sin(m.On.Angle) * G * 0.4f;
            if (dir != 0 && m.Alive) { m.Facing = dir; m.Slide += (dir * WalkSpeed * 1.15f - m.Slide) * Math.Min(1f, 4f * Dt); }
            else m.Slide -= Math.Sign(m.Slide) * Math.Min(Math.Abs(m.Slide), 46f * Dt);
            if (Math.Abs(pull) > 22f) m.Slide += (pull - Math.Sign(pull) * 22f) * Dt;
            m.Slide = Math.Max(-190f, Math.Min(190f, m.Slide));
            if (Math.Abs(m.Slide) < 2f) { if (dir == 0) m.Slide = 0; return; }
            // Whoever has slid down against something leans there: without this it went on sliding on the spot, and the turn never came to rest.
            if (dir == 0 && Math.Abs(m.Slide) < 20f && WallBeside(m, Math.Sign(m.Slide))) { m.Slide = 0; return; }
            m.Skidding = true;
            if (dir == 0) { dir = Math.Sign(m.Slide); m.Gliding = true; }
        }

        /// <summary>Too high to step up on.</summary>
        bool WallBeside(Mole m, int side)
        {
            for (int up = 0; up <= StepUp; up++) if (!BoxHit(m.X + side, m.Y + up)) return false;
            return true;
        }

        // ---------------- marsh gas ----------------

        /// <summary>Clouds of marsh gas that have just been lit.</summary>
        public readonly List<GasCloud> MarshBangs = new List<GasCloud>();

        /// <summary>One tick of a cloud of marsh gas. True when something has lit it.</summary>
        bool StepMarsh(GasCloud g)
        {
            g.R = Math.Min(92f, g.R + 45f * Dt);
            g.X += Wind * 1.2f * Dt;
            if (g.X < -200 || g.X > Mask.Width + 200) return true;
            bool lit = g.Lit;
            if (!lit && !FireWaits && Tick % 6 == 0)
            {
                foreach (var f in GroundFires) if (In(g, f.X, f.Y, 0.8f)) lit = true;
                foreach (var b in Blocks) if (b.Burning && !b.Broken && In(g, b.X, b.Y, 0.9f)) { lit = true; break; }
                foreach (var p in Projectiles) if (!(p.Type is WeaponType.Foam or WeaponType.FoamBlob or WeaponType.Acid or WeaponType.AcidBarrel or WeaponType.Gas or WeaponType.Harpoon or WeaponType.Cannonball) && In(g, p.X, p.Y, 0.75f)) lit = true;
            }
            if (!lit) return false;
            MarshBangs.Add(g);
            _powder.Add(new Powder { X = g.X, Y = g.Y, Wait = 0.06f + 0.1f * (float)_rng.NextDouble(), Radius = (int)(g.R * 1.12f), Damage = 36, Power = 1.5f, Sparks = true });
            return true;
        }

        static bool In(GasCloud g, float x, float y, float k) => (g.X - x) * (g.X - x) + (g.Y - y) * (g.Y - y) < g.R * g.R * k * k;

        void LightMarshGas(float x, float y, float radius)
        {
            foreach (var g in GasClouds)
                if (g.Marsh && (g.X - x) * (g.X - x) + (g.Y - y) * (g.Y - y) < (radius + g.R * 0.8f) * (radius + g.R * 0.8f)) g.Lit = true;
        }

        /// <summary>A burning ray from one point to another lights what gas it crosses.</summary>
        void LightMarshGas(float x0, float y0, float x1, float y1)
        {
            float dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy + 1e-3f;
            foreach (var g in GasClouds)
            {
                if (!g.Marsh) continue;
                float t = ((g.X - x0) * dx + (g.Y - y0) * dy) / l2; t = t < 0 ? 0 : t > 1 ? 1 : t;
                if (In(g, x0 + dx * t, y0 + dy * t, 0.8f)) g.Lit = true;
            }
        }

        // ---------------- what the place does by itself ----------------

        struct Late { public Projectile P; public float Wait; }
        readonly List<Late> _volley = new List<Late>();
        /// <summary>Lava bombs and meteors that have just set off, for the picture and the sound.</summary>
        public readonly List<ShotEvent> Spits = new List<ShotEvent>();

        void StepVolley()
        {
            for (int i = _volley.Count - 1; i >= 0; i--)
            {
                var v = _volley[i];
                v.Wait -= Dt;
                if (v.Wait > 0) { _volley[i] = v; continue; }
                _volley.RemoveAt(i);
                Projectiles.Add(v.P);
                Spits.Add(new ShotEvent { Type = v.P.Type, X = v.P.X, Y = v.P.Y, Angle = v.P.Angle, MoleId = -1 });
            }
        }

        /// <summary>Throws something from a point so that it comes down at another one after so many seconds.</summary>
        public void Lob(WeaponType type, float x, float y, float tx, float ty, float seconds, float wait)
        {
            float g = G * Weapons.Def(type).Gravity, vx = (tx - x) / seconds, vy = (ty - y) / seconds + 0.5f * g * seconds;
            _volley.Add(new Late { Wait = wait, P = new Projectile { Type = type, X = x, Y = y, VX = vx, VY = vy, OwnerId = -1, Age = 1f, Angle = (float)Math.Atan2(vy, vx) } });
        }

        /// <summary>The place has its turn.</summary>
        public void Happen(DayEvent e, GameMap map, int round)
        {
            float W = Mask.Width - 2 * Side;
            float At(double u) => Side + W * (float)u;          // somewhere in the place itself, not beyond its sides
            switch (e)
            {
                case DayEvent.Kegs:
                {
                    int n = 2 + _rng.Next(2);
                    for (int i = 0; i < n; i++)
                    {
                        float x = At(0.12f + 0.76f * (i + (float)_rng.NextDouble()) / n);
                        DropKeg(x, Math.Min(Mask.Height - 60f, map.Ground + 640f + 60f * i));
                    }
                    break;
                }
                case DayEvent.Eruption:
                {
                    int n = 4 + Math.Min(3, round / 2);
                    for (int i = 0; i < n; i++)
                    {
                        // Half of them come down near a mole, wherever it is; the others anywhere.
                        float tx = At(0.06f + 0.88f * (float)_rng.NextDouble()), ty = map.Ground;
                        if (i % 2 == 0 && Moles.Count > 0)
                        {
                            var m = Moles[_rng.Next(Moles.Count)];
                            if (m.Alive) { tx = m.X + (float)Rnd() * 190f; ty = m.Y; }
                        }
                        if (Math.Abs(tx - map.CraterX) < 170f) tx = map.CraterX + (tx < map.CraterX ? -1 : 1) * (170f + 120f * (float)_rng.NextDouble());
                        Lob(WeaponType.LavaBomb, map.CraterX + (float)Rnd() * 24f, map.CraterY, tx, ty, 2.3f + 0.7f * (float)_rng.NextDouble(), 0.9f + i * 0.32f);
                    }
                    break;
                }
                case DayEvent.Meteors:
                {
                    int n = 2 + _rng.Next(2);
                    for (int i = 0; i < n; i++)
                    {
                        float tx = At(0.1f + 0.8f * (float)_rng.NextDouble()), from = tx + (_rng.Next(2) * 2 - 1) * (420f + 300f * (float)_rng.NextDouble());
                        Lob(WeaponType.Meteor, from, map.Ground + 1100f, tx, map.Ground, 1.7f, 0.5f + i * 0.8f);
                    }
                    break;
                }
                case DayEvent.Doom:
                {
                    // The fight has lasted too long. The sky lends a hand, and every round it throws more.
                    int n = 3 + Math.Min(5, round); float top = 0;
                    foreach (var m in Moles) if (m.Alive) top = Math.Max(top, m.Y);
                    top = Math.Min(Mask.Height - 40f, Math.Max(map.Ground + 1100f, top + 800f));
                    for (int i = 0; i < n; i++)
                    {
                        float tx = At(0.1f + 0.8f * (float)_rng.NextDouble());
                        if (i % 3 != 2) { var m = Moles[_rng.Next(Moles.Count)]; if (m.Alive) tx = m.X + (float)Rnd() * 90f; }
                        Lob(WeaponType.Meteor, tx + (_rng.Next(2) * 2 - 1) * (420f + 300f * (float)_rng.NextDouble()), top, tx, map.Ground, 1.7f, 0.5f + i * 0.6f);
                    }
                    break;
                }
                case DayEvent.Flood: Flood(_waterTo + map.FloodStep); break;
                case DayEvent.MarshGas:
                {
                    GasClouds.RemoveAll(g => g.Marsh && --g.Rounds <= 0);
                    int have = 0; foreach (var g in GasClouds) if (g.Marsh) have++;
                    for (int i = 0; i < 40 && have < 5; i++)
                    {
                        float x = At(0.1f + 0.8f * (float)_rng.NextDouble());
                        if (Mask.Solid((int)x, WaterLevel + 6)) continue;           // bubbles up out of open water only
                        GasClouds.Add(new GasCloud { X = x, Y = WaterLevel + 60f + 50f * (float)_rng.NextDouble(), R = 12f, Marsh = true, Rounds = 3 });
                        have++; if (have >= 5 || _rng.Next(4) == 0) break;
                    }
                    break;
                }
            }
        }
    }
}
