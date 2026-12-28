using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Krotoboom.Core
{
    public sealed class BotPlan
    {
        public WeaponType Weapon;
        public float Angle, Power;
        public int Fuse = 3;
        public float TargetX;       // for what comes from the sky
        public float Score;
        public float HitX, HitY;
        /// <summary>When no shot is worth taking: walk this way first (-1/1), then plan again.</summary>
        public int WalkDir;
        /// <summary>First of all to the crate, before somebody else gets there.</summary>
        public List<World.Leg> Way;
        /// <summary>The weapon is of use from this place only: go there first. NaN = from where it stands.</summary>
        public float StandX = float.NaN, StandY;
    }

    /// <summary>
    /// Computer opponent. Tries a fan of shots for each kind of flight by flying them through the
    /// current world (wind included), looks along straight lines for the guns and up for the bombers,
    /// scores what every weapon would do there, powder and water included, and adds a little aiming error.
    /// Pure read-only work on the world, so it can run off the main thread.
    /// </summary>
    public sealed partial class Bot
    {
        /// <summary>A weapon as the bot sees it: the blast it gets in the end, bomblets and fire included.</summary>
        readonly struct Pick
        {
            public readonly WeaponType Weapon; public readonly int Radius, Damage;
            public Pick(WeaponType w, int r, int d) { Weapon = w; Radius = r; Damage = d; }
        }

        // Weapons in one row fly the same way, so one simulated shot answers for all of them.
        static readonly Pick[][] Flights =
        {
            new[] { new Pick(WeaponType.Rocket, 60, 50), new Pick(WeaponType.Salvo, 70, 42) },
            new[] { new Pick(WeaponType.Mortar, 54, 52), new Pick(WeaponType.Cluster, 78, 40), new Pick(WeaponType.Vacuum, 84, 42), new Pick(WeaponType.Gas, 88, 30), new Pick(WeaponType.Molotov, 46, 30), new Pick(WeaponType.Acid, 60, 28) },
            new[] { new Pick(WeaponType.Grenade, 55, 45) },
            new[] { new Pick(WeaponType.Sticky, 72, 55) },
            new[] { new Pick(WeaponType.Drill, 50, 45) },
            new[] { new Pick(WeaponType.MegaBomb, 260, 62) },
        };

        /// <summary>The day of the campaign on which the computer has learnt to use a weapon.</summary>
        static int Since(WeaponType t) => t switch
        {
            WeaponType.Molotov or WeaponType.Salvo or WeaponType.Cluster or WeaponType.MachineGun or WeaponType.Flamethrower => 2,
            WeaponType.Harpoon or WeaponType.Cannonball or WeaponType.Sticky or WeaponType.Airstrike => 3,
            WeaponType.Rat or WeaponType.Slab or WeaponType.Gas => 4,
            WeaponType.Drill or WeaponType.Acid or WeaponType.AntiTank => 5,
            WeaponType.Vacuum or WeaponType.Homing or WeaponType.Napalm => 6,
            WeaponType.AcidRain or WeaponType.Barrage => 7,
            WeaponType.Tesla or WeaponType.Blaster or WeaponType.Nuke => 8,
            WeaponType.MegaBomb => 9,
            WeaponType.Orbital => 10,
            WeaponType.Grapnel => 3,
            _ => 1,
        };

        /// <summary>
        /// How badly it aims, in radians, on its n-th turn. It zeroes in like a gunner: the first shots go wide, wider
        /// still on the first days, so that a newcomer has time to find out how things work.
        /// </summary>
        /// <param name="own">What is left of the error once it has found the range.</param>
        public static float AimError(float own, int day, int turn) => own * (1f + Math.Max(.35f, 2.3f - .16f * day) * (float)Math.Pow(.5, Math.Max(0, turn - 1)));

        /// <summary>The computer of a free match: 0 = kind, 1 = usual, 2 = mean. How badly it aims, how it starts and what it knows, as if it were that day of the campaign.</summary>
        public static (float error, int day, int knows) Temper(int nerve) => nerve switch { 0 => (.075f, 1, 4), 2 => (.012f, 15, 99), _ => (.034f, 9, 99) };

        /// <param name="recent">What it has used in its last turns: it likes a change.</param>
        /// <param name="day">Day of the campaign; the later, the more weapons it knows.</param>
        /// <param name="opening">The first turns of a free fight, where everything lies ready from the start: nobody wants to lose before he has had a shot.</param>
        /// <param name="hook">There is time enough to go over a cable.</param>
        public static BotPlan Plan(World w, Mole me, Random rng, float aimError = 0.025f, bool allowWalk = true, IEnumerable<WeaponType> recent = null, int day = 99, bool opening = false, bool hook = false)
            => new Bot(w, me, rng, day, recent, aimError, opening).Think(aimError, allowWalk, hook);

        readonly World _w; readonly Mole _me; readonly Random _rng;
        readonly float _error;                             // how badly it aims: it knows that a rifle far away is a lottery
        readonly float[] _taste = new float[64]; // likes something else every turn; 0 = cannot use it
        readonly BotPlan _best;
        /// <summary>Kegs that go up together and what that would be worth.</summary>
        sealed class Pile { public readonly List<Block> Kegs = new List<Block>(); public float Worth; }
        readonly List<Pile> _piles = new List<Pile>();
        readonly List<Block> _hulls = new List<Block>();   // of the ships and floes the other side stands on
        readonly List<(Block link, float worth, bool saw)> _ropes = new List<(Block, float, bool)>(); // cables that the other side hangs on or walks on (less than 0: we do), and whether its shots hit them
        readonly bool _sly;                                // has thought of the powder and the oil of the others
        readonly bool[,] _drowns;                          // by mole and side: would it land in the water?
        float _worth = float.MinValue;                     // the best that any shot from here would do, likes aside

        Bot(World w, Mole me, Random rng, int day, IEnumerable<WeaponType> recent, float error, bool opening = false)
        {
            _w = w; _me = me; _rng = rng; _error = error; _sly = day >= 3;
            _best = new BotPlan { Score = float.MinValue, Weapon = WeaponType.Rocket, Angle = me.Facing > 0 ? 0.6f : (float)Math.PI - 0.6f, Power = 0.8f };
            bool wild = rng.NextDouble() < 0.22, great = rng.NextDouble() < 0.4;   // does not reach for the biggest things every time
            for (int i = 0; i < _taste.Length; i++)
            {
                var t = (WeaponType)i; float like = 0.72f + 0.56f * (float)rng.NextDouble();
                if (t is WeaponType.MegaBomb or WeaponType.Orbital && !wild || t == WeaponType.Nuke && !great || t == WeaponType.Teleport && me.Iron) like = 0;
                if (opening && t is WeaponType.MegaBomb or WeaponType.Orbital or WeaponType.Nuke) like = 0;
                _taste[i] = day >= Since(t) && w.Has(me.Team, t) ? like : 0;
            }
            if (recent != null) foreach (var t in recent) _taste[(int)t] *= 0.5f;
            _drowns = new bool[w.Moles.Count, 2];
            foreach (var m in w.Moles) if (m.Alive) for (int s = 0; s < 2; s++) _drowns[m.Id, s] = w.WaterBeside(m, s == 0 ? -1 : 1);
            FindPiles(); FindHulls(); FindRopes(); FindWires(); FindOil();
            if (!_sly)      // only keeps away from its own powder and oil, has not thought of ours yet
            {
                foreach (var p in _piles) p.Worth = Math.Min(p.Worth, 0f);
                for (int i = 0; i < _burns.Length; i++) _burns[i] = Math.Min(_burns[i], 0f);
            }
        }

        /// <summary>True when this is the best so far.</summary>
        bool Offer(WeaponType weapon, float score, float angle, float power, float x, float y)
        {
            float like = _taste[(int)weapon];
            if (like <= 0) return false;
            _worth = Math.Max(_worth, score);
            if (score > 0) score *= like;
            if (score <= _best.Score) return false;
            _best.Score = score; _best.Weapon = weapon; _best.Angle = angle; _best.Power = power; _best.HitX = x; _best.HitY = y; _best.TargetX = x; _best.StandX = float.NaN;
            return true;
        }

        BotPlan Think(float aimError, bool allowWalk, bool hook)
        {
            // The water comes before it is this mole's turn again: away from here.
            int friends = 0; foreach (var m in _w.Moles) if (m.Alive && m.Team == _me.Team) friends++;
            if (_me.Y < _w.WaterY + _w.Rise * friends + 8f && _taste[(int)WeaponType.Teleport] > 0 && Refuge(out float rx, out float ry))
                return new BotPlan { Weapon = WeaponType.Teleport, TargetX = rx, HitX = rx, HitY = ry, Score = 999 };

            // Which way are they? Only lobs towards them unless they are on both sides.
            int left = 0, right = 0; float ex = 0;
            foreach (var m in _w.Moles) if (m.Alive && m.Team != _me.Team) { ex += m.X; if (m.X < _me.X + 40) left++; if (m.X > _me.X - 40) right++; }
            int from = right > 0 ? -24 : 26, to = left > 0 ? 84 : 34;      // steps of 3 degrees
            Lobs(from, to);
            foreach (var foe in _w.Moles) if (foe.Alive && foe.Team != _me.Team) { Aim(foe); Sky(foe); }
            foreach (var p in _piles) if (p.Worth > 20f) Shoot(p);
            foreach (var (link, worth, saw) in _ropes) if (saw && worth > (link.Pic == "wire" ? 8f : 24f)) Saw(link, worth);
            Bats(allowWalk); Rats(); Great();
            if (hook && Swing(out var over)) return over;

            // Nothing useful from here: take a walk towards the enemy and think again.
            if (allowWalk && _best.Score < 9f && left + right > 0)
            {
                int dir = right > left || right == left && ex / Math.Max(1, right) > _me.X ? 1 : -1;
                if (_w.SafeAhead(_me, dir)) _best.WalkDir = dir;
            }

            // Shut in among walls or its own powder: a jump through space to where there is something to shoot at, or nothing at all.
            if (_best.WalkDir == 0 && _worth < 4f && left + right > 0)
            {
                if (_taste[(int)WeaponType.Teleport] > 0 && Perch(out float px, out float py)) return new BotPlan { Weapon = WeaponType.Teleport, TargetX = px, HitX = px, HitY = py, Score = _worth };
                if (_worth < 0) return new BotPlan { Weapon = WeaponType.Skip, Score = _worth };
            }

            // Humans miss a little; so does the bot. But it looks where the shot would go and does not hit its own roof.
            if (Weapons.Straight(_best.Weapon)) aimError *= 1.3f;
            if (_w.Dark > 0) aimError *= 1.4f;                                 // it does not see any better in the dark than we do
            float angle = _best.Angle, power = _best.Power, planned = Backfire(_best.Weapon, angle, power);
            for (int i = 0; i < 9; i++, aimError *= .8f)
            {
                _best.Angle = angle + (float)((_rng.NextDouble() * 2 - 1) * aimError);
                _best.Power = Math.Min(1f, Math.Max(0.1f, power * (1f + (float)((_rng.NextDouble() * 2 - 1) * aimError * .7))));
                if (Backfire(_best.Weapon, _best.Angle, _best.Power) < planned + 4f) break;
                if (i == 8) { _best.Angle = angle; _best.Power = power; }
            }
            _best.TargetX += (float)(_rng.NextDouble() * 2 - 1) * aimError * 1000f;                                // (jumps are planned before and stay exact)
            return _best;
        }

        /// <summary>What a shot would cost its own side if it flew like this, its spread included.</summary>
        float Backfire(WeaponType t, float angle, float power)
        {
            if (Weapons.Upward(t)) return _w.SkyOpen(_me, angle, out _, out _) ? 0f : 200f;
            if (t == WeaponType.Club)
            {
                var from = float.IsNaN(_best.StandX) ? _me : new Mole { Id = _me.Id, Team = _me.Team, X = _best.StandX, Y = _best.StandY };
                if (_w.KegPath(from, angle, World.FuseSeconds, null, _pile, out float kx, out float ky)) return Harm(kx, ky, World.KegRadius, World.KegDamage);
            }
            if (Weapons.Straight(t)) return PowderAhead(angle, 2600f, 0.01f) ? 100f : 0f;
            if (Weapons.Targeted(t) || t == WeaponType.Rat) return 0f;
            int radius = Weapons.Radius(t), damage = Weapons.Damage(t); float worst = 0, spread = Weapons.Def(t).SpreadAngle;
            foreach (var f in Flights) foreach (var pick in f) if (pick.Weapon == t) { radius = pick.Radius; damage = pick.Damage; }
            for (int i = spread > 0 ? -1 : 0; i <= (spread > 0 ? 1 : 0); i++)
                if (Lands(t, angle + i * spread, power, out float x, out float y)) worst = Math.Max(worst, Harm(x, y, radius, damage, Hot(t)));
            return worst;
        }

        struct Shot { public float Score, Angle, Power, X, Y; }

        /// <summary>
        /// Everything that flies in an arc: a coarse fan first, then closer round the best shot. That is thousands of
        /// flights, so they are shared out over the threads; nothing is written to the world on the way.
        /// </summary>
        void Lobs(int from, int to)
        {
            var kinds = new List<int>();
            for (int f = 0; f < Flights.Length; f++) foreach (var pick in Flights[f]) if (_taste[(int)pick.Weapon] > 0) { kinds.Add(f); break; }
            int rows = to - from + 1;
            var fan = new Shot[kinds.Count * rows][];
            Share(fan.Length, i =>
            {
                var best = fan[i] = Nothing(Flights[kinds[i / rows]]);
                for (int p = 0; p < 9; p++) Try(kinds[i / rows], (from + i % rows) * (float)Math.PI / 60f, 0.28f + p * 0.09f, best);
            });
            var near = new Shot[kinds.Count][];
            Share(near.Length, k =>
            {
                var best = near[k] = Nothing(Flights[kinds[k]]);
                var top = new Shot { Score = 4f };
                for (int i = k * rows; i < (k + 1) * rows; i++)
                    for (int n = 0; n < best.Length; n++)
                    {
                        if (fan[i][n].Score > best[n].Score) best[n] = fan[i][n];
                        if (fan[i][n].Score > top.Score) top = fan[i][n];
                    }
                if (top.Power <= 0) return;
                for (int a = -2; a <= 2; a++)
                    for (int p = -2; p <= 2; p++) if (a != 0 || p != 0) Try(kinds[k], top.Angle + a * 0.018f, Math.Min(1f, top.Power + p * 0.03f), best);
            });
            for (int k = 0; k < near.Length; k++)
                for (int n = 0; n < near[k].Length; n++)
                {
                    var s = near[k][n]; var pick = Flights[kinds[k]][n];
                    if (s.Score == float.MinValue || _taste[(int)pick.Weapon] <= 0) continue;
                    float stray = Weapons.Def(pick.Weapon).SpreadAngle > 0 ? Backfire(pick.Weapon, s.Angle, s.Power) - Harm(s.X, s.Y, pick.Radius, pick.Damage, Hot(pick.Weapon)) : 0f; // some of a salvo go astray
                    Offer(pick.Weapon, s.Score - Math.Max(0f, stray), s.Angle, s.Power, s.X, s.Y);
                }
        }

        static Shot[] Nothing(Pick[] flight) { var s = new Shot[flight.Length]; for (int i = 0; i < s.Length; i++) s[i].Score = float.MinValue; return s; }

        /// <summary>One shot, scored for every weapon that flies like this; the best for each stays in the list.</summary>
        void Try(int kind, float angle, float power, Shot[] best)
        {
            var flight = Flights[kind];
            if (!Lands(flight[0].Weapon, angle, power, out float x, out float y)) return;
            for (int n = 0; n < flight.Length; n++)
            {
                float s = Score(x, y, flight[n].Radius, flight[n].Damage, OnIron(flight[n].Weapon), Hot(flight[n].Weapon));
                if (s > best[n].Score) best[n] = new Shot { Score = s, Angle = angle, Power = power, X = x, Y = y };
            }
        }

        /// <summary>Where a shot goes off; false when it flies away or sinks.</summary>
        bool Lands(WeaponType t, float angle, float power, out float x, out float y)
        {
            if (!_w.SimulateShot(_me, t, angle, power, 3, out x, out y, out var p)) return false;
            if (t == WeaponType.Drill) { x += p.VX * World.DrillTime; y += p.VY * World.DrillTime; } // goes off inside
            return t != WeaponType.Drill || y >= _w.WaterY;
        }

        /// <summary>Runs small jobs side by side; two cores are left to the picture.</summary>
        static void Share(int count, Action<int> job) =>
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 2)) }, job);

        /// <summary>Guns and other things that go straight at somebody.</summary>
        void Aim(Mole foe)
        {
            float tx = foe.X, ty = foe.Y + 25f;
            float cost = _w.LineCost(_me, tx, ty, 100f, out float angle, out float dist);
            int away = foe.X > _me.X ? 1 : 0;                              // the side it would fly to when pushed
            float wetAway = _drowns[foe.Id, away] ? 45f : 0, wetHere = _drowns[foe.Id, 1 - away] ? 45f : 0;
            bool powder = PowderAhead(angle, dist, 1.3f * _error);
            void Gun(WeaponType t, float energy, float damage, float reach, float extra = 0, float wide = 24f)
            {
                if (dist > reach || cost >= energy || powder) return;
                damage *= Math.Min(1f, 1.25f - cost / energy);
                float sure = Math.Min(1f, wide / (1.3f * _error * dist + 1f));
                Offer(t, (damage + extra + (damage >= foe.Hp ? 40f : 0f)) * (.3f + .7f * sure), angle, 1f, tx, ty);
            }
            Gun(WeaponType.Rifle, 14f, 34f, 2600f);
            Gun(WeaponType.MachineGun, 5.5f, 34f, 1500f, 0, 34f);
            Gun(WeaponType.AntiTank, 75f, 42f, 2600f, 0, 46f);
            Gun(WeaponType.Blaster, 100f, 42f, 2600f);
            Gun(WeaponType.Shotgun, 5f, 52f, 200f, wetAway);
            Gun(WeaponType.Flamethrower, 2f, foe.Iron ? 22f : 44f, 190f, Fuel(foe));
            Gun(WeaponType.Club, 0.5f, 60f, 34f, wetAway);
            if (powder) return;
            if (dist < 480f) Offer(WeaponType.Tesla, 36f + (foe.Hp <= 36 ? 40f : 0f), angle, 1f, tx, ty);
            if (dist < 760f && cost < 9f && Arc(WeaponType.Cannonball, tx, ty, out float flat)) Offer(WeaponType.Cannonball, 44f + wetAway + (foe.Hp <= 44 ? 40f : 0f), flat, 1f, tx, ty);
            if (dist < 1100f && Arc(WeaponType.Harpoon, tx, ty, out float hook) && _w.SimulateShot(_me, WeaponType.Harpoon, hook, 1f, 3, out float hx, out float hy) && Math.Abs(hx - tx) < 22f && Math.Abs(hy - ty) < 34f)
                Offer(WeaponType.Harpoon, 25f + wetHere + (foe.Hp <= 25 ? 40f : 0f), hook, 1f, tx, ty);
        }

        /// <summary>The low arc through a point at full power, without wind.</summary>
        bool Arc(WeaponType t, float tx, float ty, out float angle)
        {
            float v = Weapons.Speed(t, 1f), g = _w.G * Weapons.Def(t).Gravity, dx = Math.Abs(tx - _me.X), dy = ty - (_me.Y + World.HandY);
            float q = v * v * v * v - g * (g * dx * dx + 2 * dy * v * v);
            angle = 0;
            if (q < 0 || dx < 1f) return false;
            angle = (float)Math.Atan2(v * v - Math.Sqrt(q), g * dx);
            if (tx < _me.X) angle = (float)Math.PI - angle;
            return true;
        }

        /// <summary>What comes from above reaches those who have little over their heads; slabs and acid work their way down.</summary>
        void Sky(Mole foe)
        {
            float tx = foe.X, ty = foe.Y + 25f, away = Math.Abs(tx - _me.X), sky = _w.SkyCost(tx, ty, 160f);
            if (away > 260f && _taste[(int)WeaponType.Homing] > 0)
                foreach (float up in new[] { 0.9f, 1.25f, 0.5f })              // out through the window, not into the ceiling
                {
                    float angle = _me.X < tx ? up : (float)Math.PI - up;
                    if (Lands(WeaponType.Homing, angle, 0.7f, out float hx, out float hy) && Harm(hx, hy, 50, 42) > 6f) continue;
                    Offer(WeaponType.Homing, (sky < 25f ? 30f : 13f) + (foe.Hp <= 34 && sky < 25f ? 20f : 0f), angle, 0.7f, tx, ty); break;
                }
            if (away < 220f) return;
            float mates = 0, fuel = Fuel(foe); foreach (var m in _w.Moles) if (m.Alive && m.Team == _me.Team && Math.Abs(m.X - tx) < 170f) mates += 20f;
            if (foe.Iron) Offer(WeaponType.AcidRain, (sky < 25f ? 62f : 40f) - mates, 0, 1f, tx, ty);
            if (sky < 25f)
            {
                Offer(WeaponType.Airstrike, 46f + fuel - sky - mates, 0, 1f, tx, ty);
                Offer(WeaponType.Barrage, 38f + fuel - sky * 0.6f - mates, 0, 1f, tx, ty);
                Offer(WeaponType.Napalm, 34f + fuel - sky * 0.4f - mates, 0, 1f, tx, ty);
                Offer(WeaponType.AcidRain, 32f - mates, 0, 1f, tx, ty);
            }
            else if (sky < 158f)
            {
                Offer(WeaponType.Slab, 27f - mates, 0, 1f, tx, ty);
                Offer(WeaponType.AcidRain, 22f - mates, 0, 1f, tx, ty);
                Offer(WeaponType.Barrage, 20f - mates, 0, 1f, tx, ty);
                Offer(WeaponType.Airstrike, 19f - mates, 0, 1f, tx, ty);
            }
            if (sky < 140f) Offer(WeaponType.Orbital, 48f + fuel - mates + (foe.Hp <= 60 ? 30f : 0f), 0, 1f, tx, ty);
        }

        /// <summary>A bullet into a cable that carries more than its share: worth as much as it takes of what that still holds. Too high or too low hardly matters.</summary>
        void Saw(Block link, float worth)
        {
            float cost = _w.LineCost(_me, link.X + (link.X > _me.X ? -9f : 9f), link.Y, 60f, out float angle, out float dist);
            if (cost >= 60f || PowderAhead(angle, dist, 1.3f * _error)) return;
            bool wire = link.Pic == "wire"; float across = Math.Abs((float)Math.Sin(angle - link.Angle - Math.PI / 2)), more = wire ? 1.45f : 1f;       // (thinner than what a scaffold hangs on)
            float sure = .3f + .7f * Math.Min(1f, (wire ? 8f + 60f * across : 80f * Math.Abs((float)Math.Cos(angle))) / (1.3f * _error * dist + 1f));
            void Gun(WeaponType t, float energy, float part) { if (cost < energy) Offer(t, worth * sure * Math.Min(1f, more * part * link.MaxHp / link.Hp), angle, 1f, link.X, link.Y); }
            Gun(WeaponType.Rifle, 5f, .38f); Gun(WeaponType.AntiTank, 30f, .54f); Gun(WeaponType.Blaster, 40f, .45f);
            if (dist < 1500f) Gun(WeaponType.MachineGun, 3f, .45f);
        }

        /// <summary>A bullet into the powder.</summary>
        void Shoot(Pile p)
        {
            foreach (var k in p.Kegs)
            {
                float cost = _w.LineCost(_me, k.X, k.Y, 60f, out float angle, out float dist);
                if (PowderAhead(angle, dist, 1.3f * _error)) continue;
                if (cost < 14f) Offer(WeaponType.Rifle, p.Worth, angle, 1f, k.X, k.Y);
                if (cost < 60f) Offer(WeaponType.Blaster, p.Worth * 0.9f, angle, 1f, k.X, k.Y);
            }
        }

        /// <summary>The great bomb over the place where most of them stand without a roof, if its own people have one.</summary>
        void Great()
        {
            if (_taste[(int)WeaponType.Nuke] <= 0) return;
            var open = new float[_w.Moles.Count];
            foreach (var m in _w.Moles) if (m.Alive) open[m.Id] = 1f - Math.Min(1f, _w.SkyCost(m.X, m.Y + 50f, 30f) / 30f);
            for (int i = -6; i <= 6; i++)
            {
                float angle = (float)Math.PI / 2 + i * World.SkyCone / 6;
                if (!_w.SkyOpen(_me, angle, out float x, out float y)) continue;
                float score = 0;
                foreach (var m in _w.Moles)
                {
                    if (!m.Alive) continue;
                    float d = (m.X - x) / 190f, hurt = open[m.Id] * (9f + 40f * (float)Math.Exp(-.5f * d * d)) + (1f - open[m.Id]) * 3f;
                    if (m == _me && !m.Iron) hurt *= .5f;                      // it runs for the nearest roof
                    if (m.Team == _me.Team) score -= 1.4f * hurt + (hurt >= m.Hp ? 40f : 0f); else score += Math.Min(hurt, m.Hp) + (hurt >= m.Hp ? 30f : 0f);
                }
                Offer(WeaponType.Nuke, score, angle, 1f, x, y);
            }
        }

        void Rats()
        {
            if (_taste[(int)WeaponType.Rat] <= 0) return;
            for (int s = 0; s < 2; s++)
            {
                float angle = s == 0 ? 0 : (float)Math.PI;
                if (_w.SimulateShot(_me, WeaponType.Rat, angle, 1f, 3, out float x, out float y)) Offer(WeaponType.Rat, Score(x, y, 66, 52) - 2f, angle, 1f, x, y);
            }
        }

        // ---------------- what a blast is worth ----------------

        /// <summary>How a weapon does against the cyborg, compared with a mole of flesh.</summary>
        static float OnIron(WeaponType t) => t switch { WeaponType.Acid => World.AcidOnIron, WeaponType.Gas => 0f, WeaponType.Molotov => 0.5f, _ => 1f };

        /// <summary>Damage to enemies minus harm to its own side, plus a pull towards the enemy.</summary>
        float Score(float x, float y, int radius, int damage, float iron = 1f, bool hot = true)
        {
            float score = 0, nearest = float.MaxValue, reach = radius + 10f;
            foreach (var m in _w.Moles)
            {
                if (!m.Alive || m.Team == _me.Team) continue;
                float d = World.BlastDistance(m, x, y);
                nearest = Math.Min(nearest, d);
                if (d >= reach) continue;
                float dmg = damage * (1f - d / reach) * (m.Iron ? iron : 1f);
                score += dmg + (dmg >= m.Hp || dmg > 8f && _drowns[m.Id, m.X > x ? 1 : 0] ? 40f : 0f);
            }
            foreach (var p in _piles)
                if (p.Worth > 0) foreach (var k in p.Kegs)
                    if ((k.X - x) * (k.X - x) + (k.Y - y) * (k.Y - y) < radius * radius * 0.55f) { score += p.Worth; break; }
            foreach (var b in _hulls)
                if ((b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y) < (b.Radius * 0.7f + radius * 0.5f) * (b.Radius * 0.7f + radius * 0.5f)) { score += 11f; break; }
            float rope = 0;
            foreach (var (link, worth, _) in _ropes) if (worth > rope) rope = Math.Max(rope, worth * World.Share(link, x, y, radius, damage));
            score += rope;
            if (hot) score += Burning(Lit(x, y, radius), true);
            // Blasting the way through to the enemy is worth a bit even without a hit.
            if (nearest < 1200f) score += 10f * (1f - nearest / 1200f) + (nearest < 220f ? 4f * (1f - nearest / 220f) : 0f);
            return score - Harm(x, y, radius, damage, hot);
        }

        /// <summary>What a blast costs its own side: moles hurt, powder beside them that goes up, the walls and the roof round them.</summary>
        float Harm(float x, float y, int radius, int damage, bool hot = true)
        {
            float harm = hot ? -Burning(Lit(x, y, radius), false) : 0f, reach = radius + 10f; bool? house = null, rock = null;
            foreach (var m in _w.Moles)
            {
                if (!m.Alive || m.Team != _me.Team) continue;
                float d = World.BlastDistance(m, x, y);
                if (d < reach)
                {
                    float dmg = damage * (1f - d / reach);
                    harm += (m == _me ? 2.5f : 1.5f) * dmg + (dmg >= m.Hp || dmg > 8f && _drowns[m.Id, m.X > x ? 1 : 0] ? 80f : 0f);
                }
                // What stands round it falls on its head, and so does the ceiling of a cave.
                if (d < 260f && ((house ??= _w.HouseAt(x, y)) || y > m.Y + 40f && Math.Abs(m.X - x) < 100f && (rock ??= _w.RockAt(x, y))))
                    harm += (m == _me ? 30f : 20f) * (1f - d / 260f) * Math.Min(2f, radius / 50f);
            }
            foreach (var p in _piles)
            {
                if (p.Worth >= 0) continue;
                float calm = 1f; foreach (var k in p.Kegs) calm *= 1f - _w.Lights(k, x, y, radius, damage);
                harm -= p.Worth * (1f - calm);
            }
            float road = 0;
            foreach (var (link, worth, _) in _ropes) if (-worth > road) road = Math.Max(road, -worth * World.Share(link, x, y, radius, damage));
            return harm + road;
        }

        /// <summary>Is its own powder in the line of fire?</summary>
        /// <param name="spread">How far a shot may stray, in radians.</param>
        bool PowderAhead(float angle, float dist, float spread)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            foreach (var p in _piles)
                if (p.Worth < 0) foreach (var k in p.Kegs)
                {
                    float dx = k.X - _me.X, dy = k.Y - _me.Y - World.HandY, along = dx * c + dy * s;
                    if (along > -10f && along < dist && Math.Abs(dy * c - dx * s) < 20f + spread * along) return true;
                }
            return false;
        }

        void FindPiles()
        {
            var seen = new HashSet<int>();
            foreach (var first in _w.Kegs)
            {
                if (first.Broken || !seen.Add(first.Id)) continue;
                var p = new Pile(); p.Kegs.Add(first);
                for (int i = 0; i < p.Kegs.Count; i++)
                    foreach (var k in _w.Kegs)
                        if (!k.Broken && !seen.Contains(k.Id) && (k.X - p.Kegs[i].X) * (k.X - p.Kegs[i].X) + (k.Y - p.Kegs[i].Y) * (k.Y - p.Kegs[i].Y) < 74f * 74f) { seen.Add(k.Id); p.Kegs.Add(k); }
                foreach (var m in _w.Moles)
                {
                    if (!m.Alive) continue;
                    float a = 0, b = 0, side = 0;                          // the two worst blasts; after that it has flown off
                    foreach (var k in p.Kegs)
                    {
                        float hurt = World.KegDamage * (1f - World.BlastDistance(m, k.X, k.Y) / (World.KegRadius + 10f));
                        if (hurt > a) { b = a; a = hurt; side = m.X - k.X; } else if (hurt > b) b = hurt;
                    }
                    float all = a + b * 0.6f;
                    if (all <= 0) continue;
                    bool kills = all >= m.Hp || a > 8f && _drowns[m.Id, side > 0 ? 1 : 0];
                    p.Worth += m.Team != _me.Team ? all + (kills ? 40f : 0f) : -(m == _me ? 2.5f : 1.5f) * all - (kills ? 80f : 0f);
                }
                _piles.Add(p);
            }
        }

        void FindHulls()
        {
            foreach (var b in _w.Blocks)
            {
                if (b.Broken || !b.Loose || b.Wet < 0.15f || b.Layer != BlockLayer.Beam) continue;
                bool foe = false, friend = false;
                foreach (var m in _w.Moles) if (m.Alive && Math.Abs(m.X - b.X) < 380f && m.Y > b.Y) { if (m.Team == _me.Team) friend = true; else foe = true; }
                if (foe && !friend) _hulls.Add(b);
            }
        }

        /// <summary>The more a cable has to carry already, the sooner everything comes down with it.</summary>
        void FindRopes()
        {
            foreach (var b in _w.Cables)
            {
                if (b.Broken || b.Rope.Cut || b.Pic == "wire") continue;
                bool foe = false, friend = false;
                foreach (var m in _w.Moles) if (m.Alive && Math.Abs(m.X - b.X) < 430f && m.Y < b.Y + 40f) { if (m.Team == _me.Team) friend = true; else foe = true; }
                float strained = b.Pull / World.Holds(b);
                if (foe && !friend) _ropes.Add((b, 14f + 64f * Math.Min(1f, strained * strained), true));
            }
        }

        // ---------------- getting away ----------------

        /// <summary>Where to set the cyborg down: as good a place for shooting as the bot can find anywhere on the map.</summary>
        public static bool Post(World w, Mole me, Random rng, out float x, out float y) => new Bot(w, me, rng, 99, null, 0.03f).Perch(out x, out y, iron: true);

        /// <summary>A place under the open sky from where it can reach somebody: not on something that gives way, not beside powder.</summary>
        /// <param name="iron">For the cyborg: anywhere on the map, also in the depths of a mine or on a deck, but high enough, because he will not get away from the water.</param>
        bool Perch(out float x, out float y, bool iron = false)
        {
            x = y = 0; float best = float.MinValue; var spots = new List<(float s, float x, float y)>();
            for (int i = 0; i < 160; i++)
            {
                float tx = iron ? (float)_rng.NextDouble() * _w.Mask.Width : _me.X + ((float)_rng.NextDouble() * 2 - 1) * 520f, q = _w.Mask.Height - 10;
                if (tx < 60 || tx > _w.Mask.Width - 60) continue;
                if (iron && (_w.Cave || _w.SolidAt(tx, q))) q = Hollow(tx, q);
                while (q > _w.WaterY && !_w.SolidAt(tx, q)) q -= 6f;
                bool floats = iron && _w.Carries(tx, q);
                if (q < _w.WaterY + (floats ? 4f : _w.Rise * (iron ? 8f : 2f) + 40f) || !floats && _w.Shaky(tx, q) || Math.Abs(tx - _me.X) < 40f && Math.Abs(q - _me.Y) < 60f) continue;
                float s = (float)_rng.NextDouble() * 10f - Math.Abs(tx - _me.X) * (iron ? 0.006f : 0.02f);
                foreach (var m in _w.Moles)
                {
                    if (!m.Alive || m == _me) continue;
                    float d = Math.Abs(m.X - tx) + Math.Abs(m.Y - q);
                    if (d < (m.Team == _me.Team ? 80f : 320f)) s -= 60f;
                }
                foreach (var k in _w.Kegs) if (!k.Broken && Math.Abs(k.X - tx) + Math.Abs(k.Y - q) < 170f) s -= 60f;
                foreach (var n in _w.Mines) if (Math.Abs(n.X - tx) + Math.Abs(n.Y - q) < 90f) s -= 60f;
                if (s > (iron ? -75f : -20f) && (iron ? _w.IronSpot(tx, q + 8f + Mole.H * 0.5f, out _, out _) : _w.TeleportSpot(tx, q + 8f + Mole.H * 0.5f, out _, out _))) spots.Add((s, tx, q + 8f));
            }
            spots.Sort((a, b) => b.s.CompareTo(a.s));
            for (int i = 0; i < Math.Min(iron ? 16 : 10, spots.Count); i++)
            {
                float hit = Prospect(spots[i].x, spots[i].y);
                if ((iron || hit > 8f) && spots[i].s + hit > best) { best = spots[i].s + hit; x = spots[i].x; y = spots[i].y + Mole.H * 0.5f; }
            }
            return best > float.MinValue;
        }

        /// <summary>The floor of one of the hollows that lie under each other in the rock.</summary>
        float Hollow(float x, float q)
        {
            float floor = 0; int n = 0;
            while (q > _w.WaterY && !_w.SolidAt(x, q)) q -= 6f;                       // (the hill on top is none of them)
            while (true)
            {
                while (q > _w.WaterY && _w.SolidAt(x, q)) q -= 6f;
                float roof = q;
                while (q > _w.WaterY && !_w.SolidAt(x, q)) q -= 6f;
                if (q <= _w.WaterY) return floor;
                if (roof - q > 66f && _rng.Next(++n) == 0) floor = q;
            }
        }

        /// <summary>A dry place high above the water, not too near the enemy.</summary>
        bool Refuge(out float x, out float y)
        {
            x = y = 0; float best = float.MinValue, floor = _w.WaterY + _w.Rise * 4f + 40f;
            for (int i = 0; i < 140; i++)
            {
                float tx = _me.X + ((float)_rng.NextDouble() * 2 - 1) * 640f;
                if (tx < 40 || tx > _w.Mask.Width - 40) continue;
                float free = 0;
                for (float q = Math.Min(_w.Mask.Height - 10, _me.Y + 900f); q > floor; q -= 6f)
                {
                    if (!_w.SolidAt(tx, q)) { free += 6f; continue; }
                    if (free > 54f && !_w.Shaky(tx, q))
                    {
                        float s = Math.Min(q - floor, 420f) * 0.12f - Math.Abs(tx - _me.X) * 0.03f + (float)_rng.NextDouble() * 12f;
                        foreach (var m in _w.Moles)
                        {
                            if (!m.Alive || m == _me) continue;
                            float d = Math.Abs(m.X - tx) + Math.Abs(m.Y - q);
                            if (m.Team != _me.Team && d < 260f) s -= 60f;
                            if (m.Team == _me.Team && d < 60f) s -= 40f;
                        }
                        if (s > best && _w.TeleportSpot(tx, q + 8f + Mole.H * 0.5f, out _, out _)) { best = s; x = tx; y = q + 8f + Mole.H * 0.5f; }
                    }
                    free = 0;
                }
            }
            return best > float.MinValue;
        }
    }
}
