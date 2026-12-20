using System;

namespace Krotoboom.Core
{
    public sealed class BotPlan
    {
        public WeaponType Weapon;
        public float Angle, Power;
        public int Fuse = 3;
        public float Score;
        public float HitX, HitY;
        /// <summary>When no shot is worth taking: walk this way first (-1/1), then plan again.</summary>
        public int WalkDir;
    }

    /// <summary>
    /// Computer opponent. Tries a fan of shots for each weapon by flying them through the current
    /// world (wind included), scores where they blow up, and adds a little aiming error.
    /// Pure read-only work on the world, so it can run off the main thread.
    /// </summary>
    public static class Bot
    {
        public static BotPlan Plan(World w, Mole me, Random rng, float aimError = 0.025f, bool allowWalk = true)
        {
            var best = new BotPlan { Score = float.MinValue, Weapon = WeaponType.Rocket, Angle = me.Team == 0 ? 0.6f : (float)Math.PI - 0.6f, Power = 0.8f };
            foreach (var weapon in new[] { WeaponType.Rocket, WeaponType.Grenade })
            {
                int radius = weapon == WeaponType.Rocket ? World.RocketRadius : World.GrenadeRadius;
                int damage = weapon == WeaponType.Rocket ? World.RocketDamage : World.GrenadeDamage;
                for (int a = 0; a < 120; a++)
                {
                    float angle = (float)(a * Math.PI * 2 / 120);
                    for (int pi = 0; pi < 16; pi++)
                    {
                        float power = 0.25f + pi * 0.05f;
                        if (!w.SimulateShot(me, weapon, angle, power, 3, out float x, out float y)) continue;
                        float score = Score(w, me, x, y, radius, damage);
                        if (score > best.Score)
                        {
                            best.Score = score; best.Weapon = weapon; best.Angle = angle; best.Power = power;
                            best.HitX = x; best.HitY = y;
                        }
                    }
                }
            }

            // Nothing useful from here: take a walk towards the enemy and think again.
            if (allowWalk && best.Score < 9f)
            {
                float ex = 0; int n = 0;
                foreach (var m in w.Moles) if (m.Alive && m.Team != me.Team) { ex += m.X; n++; }
                best.WalkDir = n > 0 && ex / n > me.X ? 1 : -1;
            }

            // Humans miss a little; so does the bot.
            best.Angle += (float)((rng.NextDouble() * 2 - 1) * aimError);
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
                float dx = m.X - x, dy = m.CenterY - y;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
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
