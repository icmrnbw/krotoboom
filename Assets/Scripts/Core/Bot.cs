using System;
using System.Collections.Generic;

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
    }

    /// <summary>
    /// Computer opponent. Tries a fan of shots for each kind of flight by flying them through the
    /// current world (wind included), looks along straight lines for the guns and up for the bombers,
    /// scores what every weapon would do there, and adds a little aiming error.
    /// Pure read-only work on the world, so it can run off the main thread.
    /// </summary>
    public static class Bot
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
        };

        public static BotPlan Plan(World w, Mole me, Random rng, float aimError = 0.025f, bool allowWalk = true, ICollection<WeaponType> recent = null)
        {
            var best = new BotPlan { Score = float.MinValue, Weapon = WeaponType.Rocket, Angle = me.Team == 0 ? 0.6f : (float)Math.PI - 0.6f, Power = 0.8f };
            var taste = new float[64]; // likes something else every turn
            for (int i = 0; i < taste.Length; i++) taste[i] = 0.72f + 0.56f * (float)rng.NextDouble();
            if (recent != null) foreach (var t in recent) taste[(int)t] *= 0.55f;

            void Offer(WeaponType weapon, float score, float angle, float power, float x, float y)
            {
                if (score > 0) score *= taste[(int)weapon];
                if (score <= best.Score) return;
                best.Score = score; best.Weapon = weapon; best.Angle = angle; best.Power = power; best.HitX = x; best.HitY = y; best.TargetX = x;
            }

            foreach (var flight in Flights)
                for (int a = 0; a < 90; a++)
                {
                    float angle = (float)(a * Math.PI * 2 / 90);
                    for (int pi = 0; pi < 13; pi++)
                    {
                        float power = 0.28f + pi * 0.06f;
                        if (!w.SimulateShot(me, flight[0].Weapon, angle, power, 3, out float x, out float y)) continue;
                        foreach (var pick in flight) Offer(pick.Weapon, Score(w, me, x, y, pick.Radius, pick.Damage), angle, power, x, y);
                    }
                }

            foreach (var foe in w.Moles)
            {
                if (!foe.Alive || foe.Team == me.Team) continue;
                float tx = foe.X, ty = foe.Y + 25f;
                float cost = w.LineCost(me, tx, ty, 100f, out float angle, out float dist);
                void Gun(WeaponType t, float energy, float damage, float reach)
                {
                    if (dist > reach || cost >= energy) return;
                    damage *= Math.Min(1f, 1.25f - cost / energy);
                    Offer(t, damage + (damage >= foe.Hp ? 40f : 0f), angle, 1f, tx, ty);
                }
                Gun(WeaponType.Rifle, 14f, 34f, 2600f);
                Gun(WeaponType.MachineGun, 5.5f, 34f, 1500f);
                Gun(WeaponType.AntiTank, 75f, 42f, 2600f);
                Gun(WeaponType.Blaster, 100f, 42f, 2600f);
                Gun(WeaponType.Shotgun, 5f, 52f, 200f);
                Gun(WeaponType.Flamethrower, 2f, 44f, 190f);
                Gun(WeaponType.Club, 0.5f, 60f, 34f);
                if (dist < 480f) Offer(WeaponType.Tesla, 36f + (foe.Hp <= 36 ? 40f : 0f), angle, 1f, tx, ty);
                if (dist > 260f) Offer(WeaponType.Homing, 24f + (foe.Hp <= 30 ? 20f : 0f), me.X < tx ? 0.9f : (float)Math.PI - 0.9f, 0.7f, tx, ty);

                // Bombs only reach those who have little over their heads.
                float sky = w.SkyCost(tx, ty, 60f);
                if (sky < 25f && Math.Abs(tx - me.X) > 220f)
                {
                    Offer(WeaponType.Airstrike, 46f - sky, 0, 1f, tx, ty);
                    Offer(WeaponType.Barrage, 38f - sky * 0.6f, 0, 1f, tx, ty);
                    Offer(WeaponType.Napalm, 34f - sky * 0.4f, 0, 1f, tx, ty);
                    Offer(WeaponType.AcidRain, 32f, 0, 1f, tx, ty);
                }
                else if (sky < 60f && Math.Abs(tx - me.X) > 220f) Offer(WeaponType.Slab, 30f, 0, 1f, tx, ty);
            }

            // Nothing useful from here: take a walk towards the enemy and think again.
            if (allowWalk && best.Score < 9f)
            {
                float ex = 0; int n = 0;
                foreach (var m in w.Moles) if (m.Alive && m.Team != me.Team) { ex += m.X; n++; }
                best.WalkDir = n > 0 && ex / n > me.X ? 1 : -1;
            }

            // Humans miss a little; so does the bot.
            if (Weapons.Straight(best.Weapon)) aimError *= 1.3f;
            best.Angle += (float)((rng.NextDouble() * 2 - 1) * aimError);
            best.TargetX += (float)(rng.NextDouble() * 2 - 1) * aimError * 1000f;
            best.Power = Math.Min(1f, Math.Max(0.1f, best.Power * (1f + (float)((rng.NextDouble() * 2 - 1) * aimError))));
            return best;
        }

        /// <summary>Damage to enemies minus (weighted) damage to friends, plus a pull towards the enemy.</summary>
        public static float Score(World w, Mole me, float x, float y, int radius, int damage)
        {
            float score = 0, nearest = float.MaxValue;
            foreach (var m in w.Moles)
            {
                if (!m.Alive) continue;
                float d = World.BlastDistance(m, x, y);
                if (m.Team != me.Team && d < nearest) nearest = d;
                float reach = radius + 10f;
                if (d >= reach) continue;
                float dmg = damage * (1f - d / reach);
                bool kills = dmg >= m.Hp;
                if (m.Team != me.Team) score += dmg + (kills ? 40f : 0f);
                else score -= (m == me ? 2.5f : 1.5f) * dmg + (kills ? 80f : 0f);
            }
            // Blasting the way through to the enemy is worth a bit even without a hit.
            if (nearest < 1200f) score += 10f * (1f - nearest / 1200f);
            return score;
        }
    }
}
