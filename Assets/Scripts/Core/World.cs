using System;
using System.Collections.Generic;

namespace Krotoboom.Core
{
    public sealed class Mole
    {
        public int Id, Team;
        public string Name;
        /// <summary>Which of the characters it is, whatever it is called; null = by its place in the team.</summary>
        public string Hero;
        public float X, Y;          // feet centre
        public float VX, VY;
        public int Hp = 100;
        public bool Alive = true, Drowned;
        public bool Grounded;
        public bool Knocked;        // flying from an explosion: bounces, can't walk
        public int Facing = 1;
        public float FallStartY;
        public float WalkAcc;
        public bool WalkingThisTick;
        public float StillTime;
        public float DigTime, DigDX, DigDY;   // digging a tunnel: seconds left and direction
        public int ClingTick = -9;            // last tick it climbed foam with its claws
        public int Singed = -1;               // last tick a burning block hurt it
        public int Bitten = -99;              // last tick a drop of acid hurt it
        public float Oil, Blaze;              // how black with oil it is, 0..1, and how many seconds it goes on burning
        public float Scorched;                // seconds in which the last remains of burning oil cannot set it alight again
        public bool Climbing, Skidding, Gliding;
        public float Slide;                   // speed left from walking on ice
        public Block On;                      // the block it stands on, null on the ground
        public bool Iron;                     // the cyborg: fights like the others but never leaves its place
        public HookLine Wire;                 // the cable of a grappling hook it is on, and how far along, see HookLine.At
        public float WireAt, WireOff, WireDip; // ... how far above it the feet are (below: still climbing up), and how much of its weight the cable feels
        public int WireClimb = -9;            // last tick it pulled itself up or let itself down in one place
        public bool WireUnder, WireFirm;      // hangs from the cable by its paws: there is no room above it; has something firm under its feet all the same
        public bool LetGo;                    // has hopped off a cable and does not land on it again if there is a floor below

        public const int HalfW = 6, H = 22;         // the box that walks and bumps into things
        public const int HitHalfW = 13, HitH = 50;  // the body that shots can hit
        public float CenterY => Y + H * 0.5f;
    }

    public sealed class Projectile
    {
        public WeaponType Type;
        public float X, Y, VX, VY;
        public float Fuse;          // seconds, grenades
        public float Age;
        public int OwnerId;
        public float Burrow = -1;   // mega bomb: seconds left drilling through terrain before it goes off
        public bool Dead;
        public float Angle;
        public int TargetId = -1;   // homing rocket
        public bool Stuck, Loose;   // sticky bomb: stuck to something, or fell off with the fuse still burning
        public Mole StuckMole;
        public Block StuckBlock;
        public float SX, SY;        // where on it
        public int By = World.Sky;  // whose it is: it flies past the cables and cranes of its own side, see World.By
        public bool Fresh;          // not yet clear of what the shooter stands in front of
        public int Dir = 1, Blocked; // rat: which way it runs, how often it got stuck
        public bool Running;
        public float Way, StandX, StandY; // grappling hook: how far it has flown, and where whoever shot it stood
        public bool Did;            // ... and whether it has done anything
        HashSet<object> _met;
        /// <summary>The first time that it touches this one.</summary>
        public bool Meet(object o) => (_met ??= new HashSet<object>()).Add(o);
        HashSet<int> _struck;
        public HashSet<int> Struck => _struck ??= new HashSet<int>(); // moles a cannonball has already hit
    }

    /// <summary>
    /// A lump of ground knocked loose: a rigid body (position, angle, spin) that slides and tumbles
    /// until it comes to rest, then is baked back into the mask.
    /// </summary>
    public sealed class FallingIsland
    {
        public Island Island;
        public float Cx, Cy;        // centre of mass in island pixels
        public float X, Y;          // centre of mass in the world
        public float Angle;         // radians
        public float VX, VY, W;     // velocity and spin (rad/s)
        public float Mass, InvMass, InvInertia, Radius;
        public float Impact;        // this tick
        public int Generation;      // 0 = cut from the terrain, 1+ = shattered piece
        public float SleepTime, Age, RestX, RestY, RestAngle;
        public bool Done, Sunk;
        public readonly List<(float x, float y)> Hull = new List<(float, float)>(); // solid edge pixels, relative to centre
        public readonly List<(float x, float y)> PairHull = new List<(float, float)>(); // fewer of them, for body-body tests
        public readonly HashSet<int> Crushed = new HashSet<int>();
    }

    public struct ExplosionEvent { public float X, Y, Radius; public int Damage; }
    public struct DamageEvent { public int MoleId; public int Amount; public Harm By; }
    public struct SplashEvent { public float X; public float Size; }

    /// <summary>
    /// The game simulation: terrain, moles, projectiles and falling islands at a fixed 60 ticks/s.
    /// No UnityEngine dependency. (Prototype uses floats; the plan is fixed-point for online.)
    /// </summary>
    public sealed partial class World
    {
        public const float Dt = 1f / 60f;
        /// <summary>The usual pull of the earth, px/s².</summary>
        public const float Gravity = 620f;
        /// <summary>The pull at this place (weaker on the moon). Set before the physics is plugged in.</summary>
        public float G = Gravity;
        /// <summary>Land on either side that is there to be looked at and blown up; what falls from the sky by itself falls between them.</summary>
        public int Side;
        public const float WalkSpeed = 70f;
        public const int StepUp = 6;
        public const float WindAccel = 14f;

        public readonly TerrainMask Mask;
        public int WaterLevel { get; private set; }
        /// <summary>No water here but clouds, far above the ground: what falls into them is gone, and nothing floats on them.</summary>
        public bool Abyss;
        /// <summary>Everybody lives in the hollows under a hill.</summary>
        public bool Cave;
        public readonly List<Mole> Moles = new List<Mole>();
        public readonly List<Projectile> Projectiles = new List<Projectile>();
        public readonly List<FallingIsland> Islands = new List<FallingIsland>();
        public float Wind;          // -10..10
        public int Tick;

        // Events for the presentation layer, cleared by the consumer.
        public readonly List<ExplosionEvent> Explosions = new List<ExplosionEvent>();
        public readonly List<DamageEvent> Damages = new List<DamageEvent>();
        public readonly List<SplashEvent> Splashes = new List<SplashEvent>();
        public readonly List<FallingIsland> NewIslands = new List<FallingIsland>();
        public readonly List<FallingIsland> LandedIslands = new List<FallingIsland>();
        public readonly List<Projectile> Bounces = new List<Projectile>();
        public DirtyRect Dirty = DirtyRect.Empty;

        /// <summary>Shots left by team and weapon; -1 = as many as one likes. The heaviest things are brought only by a later turn.</summary>
        readonly int[,] _left = new int[2, 64];
        readonly int[] _from = new int[64], _taken = new int[2];
        public int Left(int team, WeaponType t) => _left[team, (int)t];
        /// <summary>How many turns of its own a team still has to wait for a weapon.</summary>
        public int Wait(int team, WeaponType t) => _left[team, (int)t] == 0 ? 0 : Math.Max(0, _from[(int)t] - _taken[team]);
        public bool Has(int team, WeaponType t) => _left[team, (int)t] != 0 && Wait(team, t) == 0;
        /// <summary>Gives both teams so many shots of a weapon, to be had from their n-th turn on.</summary>
        public void Supply(WeaponType t, int shots, int from = 0) { _left[0, (int)t] = _left[1, (int)t] = shots; _from[(int)t] = from; }
        readonly int[] _moved = { -1, -1 };
        readonly Mole[] _new = new Mole[2], _extra = new Mole[2];     // a cyborg that has just been built, and the one that has had a turn out of the order
        /// <summary>Whose turn it is in a team: the moles go one after another, the fallen are passed over, nobody goes twice in a row while a friend is waiting. A cyborg that has just been built goes first.</summary>
        public Mole NextMole(int team)
        {
            var fresh = _new[team]; _new[team] = null;
            if (fresh != null && fresh.Alive) return _extra[team] = fresh;
            int n = Moles.Count; Mole again = null;
            for (int i = 1; i <= n; i++)
            {
                int k = (_moved[team] + i) % n; var m = Moles[k];
                if (m.Team != team || !m.Alive) continue;
                if (m == _extra[team]) { again = m; continue; }
                _extra[team] = null; _moved[team] = k; return m;
            }
            return again;
        }
        /// <summary>A team begins its turn. What has just been brought to it goes into the list.</summary>
        public void TakeTurn(int team, List<WeaponType> brought = null)
        {
            int n = ++_taken[team];
            MendTheSun();
            if (brought != null) for (int i = 0; i < 64; i++) if (_from[i] == n && n > 1 && _left[team, i] != 0) brought.Add((WeaponType)i);
        }
        void Spend(int team, WeaponType t) { if (_left[team, (int)t] > 0) _left[team, (int)t]--; }

        public World(TerrainMask mask, int waterLevel)
        {
            Mask = mask; WaterLevel = waterLevel; WaterY = _waterTo = waterLevel; High = mask.Height - 60f;
            for (int i = 0; i < 64; i++) _left[0, i] = _left[1, i] = -1;
            Supply(WeaponType.Soda, 2);
            Supply(WeaponType.Grapnel, 3);
            Supply(WeaponType.Cyborg, 0);
            InitBlocks();
        }

        public Mole AddMole(int team, string name, float x, float y)
        {
            var m = new Mole { Id = Moles.Count, Team = team, Name = name, X = x, Y = y, FallStartY = y, Facing = team == 0 ? 1 : -1 };
            Moles.Add(m);
            Unstick(m);
            return m;
        }

        // ---------------- tick ----------------

        /// <param name="active">Mole controlled this tick (may be null).</param>
        /// <param name="walkDir">-1, 0, 1</param>
        public void Step(Mole active, int walkDir, bool jump, bool backflip)
        {
            Tick++;
            bool busy = active != null && (Bursting(active) || HookFlies); // stands still while the gun is firing
            foreach (var m in Moles)
            {
                int dir = m == active && !busy ? walkDir : 0;
                StepMole(m, dir, m == active && jump && !busy, m == active && backflip && !busy);
            }
            StepBursts();
            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                StepProjectile(Projectiles[i]);
                if (Projectiles[i].Dead) Projectiles.RemoveAt(i);
            }
            StepTugs();
            StepVortices();
            StepWater();
            StepBlocks();
            StepHooks();
            StepBodies();
            StepFire();
            StepGroundFires();
            StepGas();
            StepLiquid();
            StepAcid();
            StepOil();
            StepMines();
            StepKegs();
            StepCrate();
            StepVolley();
            StepNuke();
            StepWeather();
            Islands.RemoveAll(f => f.Done);
            _dug = GroundDirty;
            if (!GroundDirty.IsEmpty) { _physics?.GroundChanged(GroundDirty); GroundDirty = DirtyRect.Empty; }
        }

        /// <param name="waited">Seconds waited already: the longer, the less it minds things that sway and roll slowly.</param>
        public bool IsSettled(float waited = 0) => Unrest(waited) == null;

        /// <summary>What the turn still waits for; null when everything has come to rest.</summary>
        public string Unrest(float waited = 0)
        {
            if (Projectiles.Count > 0) return "shots";
            if (Islands.Count > 0) return "falling ground";
            if (BlocksMoving(12f + 7f * Math.Max(0, waited - 3f))) return "blocks";
            if (Fraying()) return "a cable";
            var lit = LitKeg();
            if (lit != null) return lit;
            if (Crate != null && !Crate.Broken && Crate.Chute) return "the crate";
            if (WaterMoving) return "water";
            if (_volley.Count > 0) return "volley";
            if (_fallout != null) return "the great bomb";
            if (Bursts.Count > 0) return "bursts";
            if (Vortices.Count > 0) return "vortex";
            if (Tugs.Count > 0) return "tug";
            foreach (var g in GasClouds) if (!g.Marsh) return "gas";
            if (waited < 7f && Flowing) return "liquid";
            foreach (var n in Mines) if (n.Beep >= 0) return "mine";
            foreach (var m in Moles)
            {
                if (!m.Alive && m.Drowned) continue;
                if (!m.Grounded) return "mole in the air";
                if (m.Knocked || m.DigTime > 0 || m.Gliding) return "mole busy";
            }
            return null;
        }

        // ---------------- moles ----------------

        /// <summary>The sides of the map are walls for moles, that far in: all of a mole stays in the picture.</summary>
        public const int Brink = 26;

        /// <summary>
        /// Mole collision box. Wood (stairs) only counts at the feet row, so moles walk up stairs
        /// but pass under and jump through them; nothing can get boxed in beneath a staircase.
        /// </summary>
        bool BoxHit(float x, float y, bool woodAtFeet = true, bool foam = true)
        {
            int xi = (int)Math.Round(x), yi = (int)Math.Round(y);
            if (xi < Brink || xi > Mask.Width - 1 - Brink) return true;
            for (int py = yi; py <= yi + Mole.H - 1; py++)
                for (int px = xi - Mole.HalfW; px <= xi + Mole.HalfW; px++)
                {
                    if (!Mask.InBounds(px, py)) continue;
                    byte t = Mat.Type(Mask.Data[py * Mask.Width + px]);
                    if (t == Mat.Air) continue;
                    if (t == Mat.Stairs && (py != yi || !woodAtFeet)) continue;
                    return true;
                }
            float x0 = xi - Mole.HalfW, x1 = xi + Mole.HalfW + 1, y0 = yi, y1 = yi + Mole.H;
            var near = _grid.Around(x0, y0, x1, y1);
            while (near.Next(out int i))
            {
                var b = Blocks[i];
                if (b.Broken || b.Background || (b.IsFoam && !foam)) continue;
                if (b.IsStairs) { if (woodAtFeet && BoxOverlaps(b, x0, y0, x1, y0 + 1)) return true; continue; }
                if (BoxOverlaps(b, x0, y0, x1, y1)) return true;
            }
            return false;
        }

        // Must agree exactly with the landing test in StepMole, otherwise a mole on a ledge
        // flips between "landed" and "falling" every tick and the turn never settles.
        bool GroundBelow(Mole m) => m.Wire != null || BoxHit(m.X, m.Y - 1);

        void StepMole(Mole m, int dir, bool jump, bool backflip)
        {
            if (m.Drowned) { OffWire(m); return; }
            m.WalkingThisTick = m.Gliding = false;
            if (m.Iron) { dir = 0; jump = backflip = false; }
            m.Climbing = m.ClingTick >= Tick - 1 && dir != 0;
            if (m.Wire != null && (!m.Grounded || m.Knocked || m.DigTime > 0)) OffWire(m);
            if (m.DigTime > 0) { StepDig(m); return; }

            if (m.Wire != null) Ride(m, dir, jump, backflip);
            else if (m.Grounded && !m.Knocked)
            {
                if (_slippery) Skid(m, ref dir);
                if (!GroundBelow(m) && !m.Climbing) { m.Grounded = false; m.FallStartY = m.Y; }
                else if (m.Alive && (jump || backflip))
                {
                    m.Grounded = false; m.FallStartY = m.Y;
                    if (backflip) { m.VX = -m.Facing * 45f; m.VY = 290f; }
                    else { m.VX = m.Facing * 110f; m.VY = 215f; }
                }
                else if (m.Alive && dir != 0)
                {
                    if (!m.Skidding) m.Facing = dir;
                    m.WalkAcc += m.Skidding ? m.Slide * Dt : dir * WalkSpeed * (1f - 0.3f * m.Oil) * Dt; // oil sticks
                    while (Math.Abs(m.WalkAcc) >= 1f)
                    {
                        int s = Math.Sign(m.WalkAcc); m.WalkAcc -= s;
                        if (m.Climbing && ClimbFoam(m, s)) { m.WalkingThisTick = true; continue; }
                        if (!WalkStep(m, s))
                        {
                            if (ClimbFoam(m, s)) { m.WalkingThisTick = true; continue; }
                            m.WalkAcc = 0; PushBlocksAhead(m, s); if (m.Gliding) { m.Slide = 0; m.Gliding = false; } break;
                        }
                        m.WalkingThisTick = true;
                        if (!m.Grounded) break;
                    }
                    if (m.Gliding) m.WalkingThisTick = false;
                }
                if (m.Grounded) { m.VX = 0; m.VY = 0; }
            }

            if (!m.Grounded)
            {
                if (Fly(m)) Land(m);
                if (m.Y > m.FallStartY) m.FallStartY = m.Y;
            }

            // Water and map edges.
            if (m.Y < WaterLevel - 6 || m.X < -50 || m.X > Mask.Width + 50)
            {
                if (m.Y < WaterLevel - 6) Splashes.Add(new SplashEvent { X = m.X, Size = 1f });
                Kill(m, drowned: true);
            }

            float v = Math.Abs(m.VX) + Math.Abs(m.VY);
            m.StillTime = (m.Grounded && v < 1f) ? m.StillTime + Dt : 0;
        }

        /// <summary>One tick through the air. True when it has come down on something.</summary>
        bool Fly(Mole m)
        {
            m.VY -= G * Dt;
            if (m.VY < -900f) m.VY = -900f;
            float dx = m.VX * Dt, dy = m.VY * Dt;
            int n = (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)));
            if (n < 1) n = 1;
            float sx = dx / n, sy = dy / n;
            for (int i = 0; i < n; i++)
            {
                if (sx != 0)
                {
                    if (!BoxHit(m.X + sx, m.Y)) m.X += sx;
                    else if (!BoxHit(m.X + sx, m.Y + 2)) { m.X += sx; m.Y += 2; }
                    // What stands right in front only holds a hop back until the feet are above it: a box, a kerb,
                    // the low end of a staircase. So a jump from right beside it still gets over it or on to it.
                    else if (!m.Knocked && (m.VY > 0 || !BoxHit(m.X + sx, m.Y, woodAtFeet: false))) sx = 0;
                    else { m.VX = m.Knocked ? -m.VX * 0.35f : 0; sx = m.Knocked ? -sx * 0.35f : 0; }
                }
                if (sy != 0)
                {
                    if ((int)Math.Round(m.Y + sy) == (int)Math.Round(m.Y) || !BoxHit(m.X, m.Y + sy, woodAtFeet: sy < 0)) { m.Y += sy; if (sy < 0 && _lines.Length > 0 && !m.Knocked && Catch(m, m.Y - sy)) return true; }
                    else if (sy < 0)
                    {
                        float speed = (float)Math.Sqrt(m.VX * m.VX + m.VY * m.VY);
                        if (m.Knocked && speed > 170f)
                        {
                            m.VY = -m.VY * 0.3f; m.VX *= 0.55f; sy = -sy * 0.3f; sx *= 0.55f;
                        }
                        else return true;
                    }
                    else { m.VY = 0; sy = 0; }
                }
            }
            return false;
        }

        bool WalkStep(Mole m, int s)
        {
            if (_lines.Length > 0) { if (m.Wire != null) return WireStep(m, s); if (StepOnWire(m, s)) return true; }
            float nx = m.X + s;
            int most = StepUp;
            for (int up = 0; up <= most; up++)
            {
                // Bubbles of foam are lumpy but easy to clamber over.
                if (up == StepUp && BoxHit(nx, m.Y + up) && !BoxHit(nx, m.Y + up, true, foam: false)) most = 17;
                if (!BoxHit(nx, m.Y + up))
                {
                    m.X = nx; m.Y += up;
                    // Follow the slope down.
                    int down = 0;
                    while (down < StepUp && !GroundBelow(m)) { m.Y -= 1; down++; }
                    if (!GroundBelow(m))
                    {
                        if (m.Climbing) { m.Y += down; m.ClingTick = Tick; return true; }
                        m.Grounded = false; m.FallStartY = m.Y + down; m.VX = s * WalkSpeed * 0.6f; m.VY = 0;
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>Pressed against foam, a mole digs its claws in and climbs, round small overhangs too.</summary>
        bool ClimbFoam(Mole m, int s)
        {
            if (!FoamIn(m.X + (m.Climbing ? 8 : 2) * s, m.Y + 2)) return false;
            for (int back = 0; back <= 8; back++)
            {
                if (back > 0 && BoxHit(m.X - back * s, m.Y)) return false;
                if (BoxHit(m.X - back * s, m.Y + 1)) continue;
                m.X -= back * s; m.Y += 1;
                m.ClingTick = Tick; m.Climbing = true;
                return true;
            }
            return false;
        }

        /// <summary>Is there building foam in a mole's box standing here?</summary>
        bool FoamIn(float x, float y)
        {
            if (_foam.Count == 0) return false;
            float x0 = x - Mole.HalfW, x1 = x + Mole.HalfW + 1, y1 = y + Mole.H;
            var near = _grid.Around(x0, y, x1, y1);
            while (near.Next(out int i))
                if (Blocks[i].IsFoam && !Blocks[i].Broken && BoxOverlaps(Blocks[i], x0, y, x1, y1)) return true;
            return false;
        }

        void Land(Mole m)
        {
            float fall = m.FallStartY - m.Y;
            if (m.Wire != null) { fall *= 0.5f; m.Wire.SwaySpeed += Math.Min(260f, 0.6f * Math.Abs(m.VY)); }       // it gives
            m.Grounded = true; m.Knocked = m.LetGo = false; m.VX = 0; m.VY = 0;
            if (m.Wire == null) m.Y = (float)Math.Round(m.Y);
            float heights = fall / 24f;
            if (heights > 4f) Hurt(m, (int)(heights * 2f));
            m.FallStartY = m.Y;
        }

        public void Hurt(Mole m, int dmg, Harm by = Harm.Blow)
        {
            if (m.Iron) dmg = OnIron(dmg, by);
            if (!m.Alive || dmg <= 0) return;
            m.Hp -= dmg;
            if (m.Hp < 0) m.Hp = 0;
            Damages.Add(new DamageEvent { MoleId = m.Id, Amount = dmg, By = by });
        }

        public void Kill(Mole m, bool drowned)
        {
            if (drowned) { m.Drowned = true; m.Grounded = true; m.VX = m.VY = 0; }
            if (m.Alive && m.Hp > 0 && drowned) Damages.Add(new DamageEvent { MoleId = m.Id, Amount = m.Hp });
            m.Alive = false; m.Hp = 0;
        }

        /// <summary>Pushes a mole out of solid terrain (after islands land or at spawn).</summary>
        public void Unstick(Mole m)
        {
            if (m.Drowned || !BoxHit(m.X, m.Y)) return;
            for (int d = 1; d <= 60; d++)
            {
                if (!BoxHit(m.X, m.Y + d)) { m.Y += d; return; }
                if (d <= 30 && !BoxHit(m.X - d, m.Y)) { m.X -= d; return; }
                if (d <= 30 && !BoxHit(m.X + d, m.Y)) { m.X += d; return; }
            }
        }

        // ---------------- weapons ----------------

        public Projectile Fire(Mole shooter, WeaponType type, float angle, float power, float fuse)
        {
            if (type == WeaponType.Skip || !Has(shooter.Team, type) || shooter.Iron && type == WeaponType.Dig || type == WeaponType.Grapnel && (!CanHook(shooter) || HookPath(shooter, angle, null, out _, out _) == HookEnd.Short)) return null;
            if (Weapons.Upward(type))
            {
                angle = Skyward(angle);
                if (!SkyOpen(shooter, angle, out _, out _)) return null;     // stays in the paws until there is a sky above
            }
            Spend(shooter.Team, type);
            if (type == WeaponType.Soda) Wash(shooter);          // the first puff goes over itself
            switch (type)
            {
                case WeaponType.Dig: StartDig(shooter, angle); return null;
                case WeaponType.Blaster: FireBlaster(shooter, angle); return null;
                case WeaponType.Rifle: Bullet(shooter, type, angle, 14f, 2600f, 3, 3f, 130f, 40f); return null;
                case WeaponType.Shotgun: FireShotgun(shooter, angle); return null;
                case WeaponType.AntiTank: FireAntiTank(shooter, angle); return null;
                case WeaponType.Tesla: FireTesla(shooter, angle); return null;
                case WeaponType.Club: SwingClub(shooter, angle); return null;
                case WeaponType.Mine: PlaceMine(shooter); return null;
                case WeaponType.Grapnel: return ThrowHook(shooter, angle);
            }
            if (Weapons.Def(type).Shots > 1) { StartBurst(shooter, type, angle, power, fuse); return null; }
            Launch(shooter, type, angle, power, fuse, type);
            return Projectiles[Projectiles.Count - 1];
        }

        public Projectile MakeProjectile(Mole shooter, WeaponType type, float angle, float power, float fuse)
        {
            // power 0..1
            float speed = Weapons.Speed(type, power);
            if (type == WeaponType.Dynamite || type == WeaponType.Rat)
                return new Projectile
                {
                    Type = type, X = shooter.X + shooter.Facing * 8f, Y = shooter.Y + (type == WeaponType.Rat ? 2 : 6),
                    Fuse = type == WeaponType.Rat ? 5f : fuse, OwnerId = shooter.Id, Dir = shooter.Facing, By = 0,       // (on the ground a mast is in depth for them as it is for moles)
                };
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            Muzzle(shooter, dx, dy, out float x, out float y);
            return new Projectile { Type = type, X = x, Y = y, VX = dx * speed, VY = dy * speed, Fuse = type == WeaponType.Cannonball ? 7f : fuse, OwnerId = shooter.Id, Angle = angle, By = type is WeaponType.Flame or WeaponType.Foam ? 0 : By(shooter), Fresh = true };
        }

        /// <summary>Five missiles dropped from the sky in a line across targetX (wind drifts them).</summary>
        public void Airstrike(Mole caller, float targetX)
        {
            Bombs(caller, WeaponType.AirMissile, targetX, 5, 38f);
        }

        /// <summary>
        /// Flies a shot through the current world without changing anything (for the bot).
        /// Returns true and the blast centre if it explodes; false if it drowns or leaves the map.
        /// </summary>
        public bool SimulateShot(Mole shooter, WeaponType type, float angle, float power, float fuse, out float x, out float y) => SimulateShot(shooter, type, angle, power, fuse, out x, out y, out _);

        public bool SimulateShot(Mole shooter, WeaponType type, float angle, float power, float fuse, out float x, out float y, out Projectile p)
        {
            p = MakeProjectile(shooter, type, angle, power, fuse);
            if (type == WeaponType.Rat) p.Dir = Math.Cos(angle) > 0 ? 1 : -1;
            for (int t = 0; t < 60 * 8; t++)
            {
                int r = Integrate(p, false);
                if (r == 1) { x = p.X; y = p.Y; return true; }
                if (r == 2) break;
            }
            x = p.X; y = p.Y;
            return false;
        }

        /// <summary>
        /// Beam energy it takes to get from the shooter's paws to a point, and the distance (for the bot).
        /// Friends in the way count as a wall.
        /// </summary>
        public float LineCost(Mole shooter, float tx, float ty, float giveUp, out float angle, out float dist)
        {
            angle = (float)Math.Atan2(ty - (shooter.Y + HandY), tx - shooter.X);
            Muzzle(shooter, (float)Math.Cos(angle), (float)Math.Sin(angle), out float x0, out float y0);
            float dx = tx - x0, dy = ty - y0;
            dist = (float)Math.Sqrt(dx * dx + dy * dy) + 1e-3f; dx /= dist; dy /= dist;
            angle = (float)Math.Atan2(dy, dx);
            float cost = 0; int by = Outside(x0, y0, 0, By(shooter));
            for (float d = 0; d < dist && cost < giveUp; d += 2f)
            {
                float x = x0 + dx * d, y = y0 + dy * d;
                int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
                if (Mask.Solid(xi, yi)) cost += 2f * BeamResist(Mat.Type(Mask.Data[yi * Mask.Width + xi]));
                if (by == 0) by = Outside(x, y, 0, By(shooter));
                var b = BlockAt(x, y, 0, by);
                if (b != null) cost += 2f * BeamResist(b.Mat) * (b.Rope != null ? CableResist : 1f);
                foreach (var m in Moles)
                    if (m.Alive && m != shooter && m.Team == shooter.Team && Math.Abs(x - m.X) < Mole.HitHalfW && y > m.Y && y < m.Y + Mole.HitH) return giveUp;
            }
            return cost;
        }

        /// <summary>How much stands between the sky and a point, in beam energy (for the bot).</summary>
        public float SkyCost(float x, float y, float giveUp)
        {
            float cost = 0;
            for (float yy = Mask.Height; yy > y && cost < giveUp; yy -= 3f)
            {
                int xi = (int)Math.Floor(x), yi = (int)Math.Floor(yy);
                if (Mask.Solid(xi, yi)) cost += 3f * BeamResist(Mat.Type(Mask.Data[yi * Mask.Width + xi]));
                var b = BlockAt(x, yy, 0, Sky);
                if (b != null) cost += 3f * BeamResist(b.Mat);
            }
            return cost;
        }

        /// <summary>Same physics as StepProjectile, used for the aiming preview.</summary>
        public void Predict(Mole shooter, WeaponType type, float angle, float power, float seconds, List<(float x, float y)> outPts)
        {
            outPts.Clear();
            if (type == WeaponType.Club && KegPath(shooter, angle, seconds * 2.2f, outPts, _pile, out _, out _)) return;      // where the powder goes
            float speed = Weapons.Speed(type, power);
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            Muzzle(shooter, dx, dy, out float x, out float y);
            float vx = dx * speed, vy = dy * speed, g = G * Weapons.Def(type).Gravity;
            int ticks = (int)(seconds / Dt);
            if (Weapons.Straight(type))
            {
                float len = Weapons.Def(type).Reach;
                for (float d = 0; d < len; d += 9f) outPts.Add((x + dx * d, y + dy * d));
                return;
            }
            int by = 0;
            for (int t = 0; t < ticks; t++)
            {
                if (by == 0) by = Outside(x, y, 2, By(shooter));
                vy -= g * Dt;
                if (Weapons.Windy(type)) vx += Wind * WindAccel * Dt;
                x += vx * Dt; y += vy * Dt;
                if (Mask.Solid((int)x, (int)y) || BlockAt(x, y, 0) != null || BlockAt(x, y, 8, by) is { Background: true }) break;       // (a cable is thinner than a step)
                if (t % 3 == 0) outPts.Add((x, y));
            }
        }

        bool HitsTerrain(float x, float y, int r, int by)
        {
            int xi = (int)Math.Round(x), yi = (int)Math.Round(y);
            xi = xi < 0 ? 0 : xi >= Mask.Width ? Mask.Width - 1 : xi;       // beyond the map the ground goes on as it is at its edge
            return Mask.Solid(xi, yi) || Mask.Solid(xi + r, yi) || Mask.Solid(xi - r, yi) || Mask.Solid(xi, yi + r) || Mask.Solid(xi, yi - r)
                || BlockAt(x, y, r, by) != null;
        }

        Mole HitsMole(Projectile p, float x, float y)
        {
            foreach (var m in Moles)
            {
                if (!m.Alive) continue;
                if (m.Id == p.OwnerId && (p.Age < 0.3f || p.Type == WeaponType.Flame || p.Type == WeaponType.Foam)) continue;
                if (x > m.X - Mole.HitHalfW && x < m.X + Mole.HitHalfW && y > m.Y && y < m.Y + Mole.HitH) return m;
            }
            return null;
        }

        void StepProjectile(Projectile p)
        {
            float x0 = p.X, y0 = p.Y;
            int r = Integrate(p, true);
            if (r == 0 && _chains.Count > 0 && p.By != 0) BrushChains(p, x0, y0);
            if (r == 1)
            {
                if (p.Type == WeaponType.Acid) SplashAcid(p.X, p.Y, FlaskDrops, 160f, p.VX, p.VY);
                else if (p.Type == WeaponType.AcidBarrel) SplashAcid(p.X, p.Y, BarrelDrops, 190f, p.VX, p.VY);
                else if (p.Type == WeaponType.Vacuum) Vortices.Add(new Vortex { X = p.X, Y = p.Y, Left = 0.8f });
                else if (p.Type == WeaponType.Nuke) BurstInTheSky(p.X, p.Y);
                else ExplodeAs(p.Type, p.X, p.Y);
                if (p.Type == WeaponType.Cluster) SpawnBomblets(p);
                if (p.Type == WeaponType.Molotov) SpillFire(p.X, p.Y);
                if (p.Type == WeaponType.NapalmTank) SpillFire(p.X, p.Y, 4);
                if (p.Type == WeaponType.LavaBomb) SpillFire(p.X, p.Y, 5);
                if (p.Type == WeaponType.Cinder) Kindle(p.X, p.Y);
                if (p.Type == WeaponType.Gas) GasClouds.Add(new GasCloud { X = p.X, Y = p.Y + 16, R = 40, Life = 5.5f });
            }
            if (r != 0) p.Dead = true;
        }

        /// <summary>One tick of projectile flight. 0 = flying, 1 = explodes at (p.X, p.Y), 2 = gone.</summary>
        int Integrate(Projectile p, bool events)
        {
            var def = Weapons.Def(p.Type);
            p.Age += Dt;
            if (p.Type == WeaponType.Rat) return StepRat(p, events);
            if (p.Type == WeaponType.Nuke) return Climb(p, events);
            if (p.Type == WeaponType.Grapnel) return events ? StepHook(p) : 2;
            if (p.Stuck) return StepStuck(p);
            if (p.Type == WeaponType.Flame && p.Age > 0.6f) return 2;
            if (p.Type == WeaponType.Homing) { Steer(p); if (p.Age > 7f) return 1; }
            else p.VY -= G * def.Gravity * Dt;
            if (def.Windy) p.VX += Wind * WindAccel * Dt;
            float dx = p.VX * Dt, dy = p.VY * Dt;
            int n = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy))));
            float sx = dx / n, sy = dy / n;
            int r = (int)def.Size;
            int by = p.By;
            if (p.Fresh && by != 0) { by = Outside(p.X, p.Y, r, by); p.Fresh = by == 0; }
            if (p.Type == WeaponType.Foam && events && WetCable(p.X, p.Y, 9f) != null) { FoamHit(p.X, p.Y); return 2; }
            if (p.Type == WeaponType.Drill && p.Burrow >= 0)
            {
                if (!events) return 1;
                StepDrill(p);
                return p.Burrow <= 0 ? 1 : 0;
            }
            if (p.Type == WeaponType.MegaBomb && p.Burrow >= 0)
            {
                // Drilling: no collisions, slows down, goes off when the timer ends.
                p.X += dx * 0.6f; p.Y += dy * 0.6f;
                p.Burrow -= Dt;
                if (p.Burrow <= 0) return 1;
                return 0;
            }
            for (int i = 0; i < n; i++)
            {
                float nx = p.X + sx, ny = p.Y + sy;
                var mole = p.Type == WeaponType.Dynamite || p.Type == WeaponType.FoamBlob ? null : HitsMole(p, nx, ny);
                bool terrain = HitsTerrain(nx, ny, r, by);
                if (p.Type == WeaponType.Drill && (mole != null || terrain))
                {
                    p.X = nx; p.Y = ny; p.Burrow = DrillTime;
                    float l = (float)Math.Sqrt(p.VX * p.VX + p.VY * p.VY) + 1e-3f;
                    p.VX = p.VX / l * DrillSpeed; p.VY = p.VY / l * DrillSpeed;
                    return 0;
                }
                if (p.Type == WeaponType.MegaBomb && (mole != null || terrain))
                {
                    p.X = nx; p.Y = ny; p.Burrow = 0.4f; return 0; // bunker buster: bores in first
                }
                if (def.Impact && (mole != null || terrain))
                {
                    p.X = nx; p.Y = ny;
                    if (p.Type != WeaponType.Harpoon && p.Type != WeaponType.Flame && p.Type != WeaponType.Foam && p.Type != WeaponType.FoamBlob) return 1;
                    if (!events) return 1;
                    var hit = mole == null ? BlockAt(nx, ny, r, by) : null;
                    if (p.Type == WeaponType.Harpoon) HarpoonHit(p, mole, hit);
                    else if (p.Type == WeaponType.Foam) FoamHit(nx, ny);
                    else if (p.Type == WeaponType.FoamBlob) FoamStick(hit, nx, ny, Math.Sign(p.VX));
                    else FlameHit(p, mole, hit);
                    return 2;
                }
                if (terrain || mole != null)
                {
                    float nxn, nyn;
                    var blk = terrain ? BlockAt(nx, ny, r, by) : null;
                    if (p.Type == WeaponType.Sticky && !p.Loose)
                    {
                        p.X = nx; p.Y = ny;
                        if (!events) return 1;
                        Stick(p, mole, blk);
                        return 0;
                    }
                    if (p.Type == WeaponType.Cannonball && events && BallHit(p, mole, blk, nx, ny)) break;
                    if (blk != null) Distance(blk, nx, ny, out nxn, out nyn);
                    else if (terrain) Mask.Normal(nx, ny, 6, out nxn, out nyn);
                    else { nxn = p.X - mole.X; nyn = p.Y - mole.CenterY; float l = (float)Math.Sqrt(nxn * nxn + nyn * nyn) + 1e-4f; nxn /= l; nyn /= l; }
                    float vn = p.VX * nxn + p.VY * nyn;
                    if (vn < 0)
                    {
                        float e = p.Type == WeaponType.Dynamite ? 0.05f : blk?.Rope != null ? 0.1f : 0.45f;       // (a cable gives way: things drop off it)
                        p.VX -= (1 + e) * vn * nxn; p.VY -= (1 + e) * vn * nyn;
                        // tangential friction
                        float tx = -nyn, ty = nxn; float vt = p.VX * tx + p.VY * ty;
                        p.VX -= vt * 0.15f * tx; p.VY -= vt * 0.15f * ty;
                        if (events && Math.Abs(vn) > 60f) Bounces.Add(p);
                    }
                    // nudge out of the surface
                    if (terrain && HitsTerrain(p.X, p.Y, r, by)) { p.X += nxn; p.Y += nyn; }
                    break;
                }
                else { p.X = nx; p.Y = ny; }
            }
            p.Angle = (float)Math.Atan2(p.VY, p.VX);

            if (p.Type == WeaponType.Grenade || p.Type == WeaponType.Dynamite || p.Loose)
            {
                p.Fuse -= Dt;
                if (p.Fuse <= 0) return 1;
            }
            if (p.Type == WeaponType.Cannonball)
            {
                // Rolls to a stop and lies there for a moment.
                bool slow = Math.Abs(p.VX) + Math.Abs(p.VY) < 45f;
                p.Fuse -= slow ? Dt * 8f : Dt;
                if (p.Fuse <= 0) { if (events) Digs.Add(new DigEvent { X = p.X, Y = p.Y }); return 2; }
            }
            if (p.Type == WeaponType.FoamBlob && p.Y < WaterLevel + 2 && !Abyss)
            {
                if (events) FoamStick(null, p.X, WaterLevel, Math.Sign(p.VX)); // foam floats
                return 2;
            }
            if (p.Y < WaterLevel - 8)
            {
                if (events) Splashes.Add(new SplashEvent { X = p.X, Size = 0.5f });
                return 2;
            }
            if (p.X < -300 || p.X > Mask.Width + 300) return 2;
            return 0;
        }

        /// <summary>Distance from a blast to the nearest part of a mole's body.</summary>
        public static float BlastDistance(Mole m, float x, float y)
        {
            float dx = m.X - x, dy = Math.Max(m.Y + 8f, Math.Min(m.Y + 30f, y)) - y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        void ExplodeAs(WeaponType t, float x, float y) => Explode(x, y, Weapons.Radius(t), Weapons.Damage(t), Weapons.StoneFactor(t), Weapons.BlockPower(t));

        public void Explode(float x, float y, int radius, int maxDamage, float stoneFactor = 0.6f, float blockPower = 2.2f)
        {
            Explosions.Add(new ExplosionEvent { X = x, Y = y, Radius = radius, Damage = maxDamage });
            int cx = (int)Math.Round(x), cy = (int)Math.Round(y);
            var carved = Mask.Carve(cx, cy, radius, stoneFactor);
            Dirty.Add(carved); GroundDirty.Add(carved);

            foreach (var m in Moles)
            {
                if (m.Drowned) continue;
                float d = BlastDistance(m, x, y);
                float reach = radius + 10f;
                if (d >= reach) continue;
                float k = 1f - d / reach;
                int dmg = (int)Math.Round(maxDamage * k);
                if (m.Alive) Hurt(m, dmg);
                float ddx = m.X - x, ddy = m.Y + 22f - y, dc = (float)Math.Sqrt(ddx * ddx + ddy * ddy);
                float nx = dc > 0.01f ? ddx / dc : 0, ny = dc > 0.01f ? ddy / dc : 1;
                ny += 0.6f; float l = (float)Math.Sqrt(nx * nx + ny * ny); nx /= l; ny /= l;
                float speed = (90f + maxDamage * 7.5f * k) * Shove(m);
                m.VX = nx * speed; m.VY = ny * speed;
                m.Grounded = false; m.Knocked = true; m.FallStartY = m.Y;
            }

            ExplodeBlocks(x, y, radius, maxDamage, blockPower);
            ShakeMines(x, y, radius);
            LightMarshGas(x, y, radius);
            BlastDrops(x, y, radius);
            LightOil(x, y, radius * 1.1f + 12f);

            foreach (var isl in Mask.DetachIslands(cx, cy, radius))
            {
                Dirty.Add(Rect(isl)); GroundDirty.Add(Rect(isl));
                var f = MakeRigid(isl, 0);
                if (f == null) continue;
                // A kick from the blast: away from the centre, with some spin.
                float ddx = f.X - x, ddy = f.Y - y; float dl = (float)Math.Sqrt(ddx * ddx + ddy * ddy) + 1f;
                float kick = 2000f * maxDamage / (f.Island.Count + 2000f);
                f.VX += ddx / dl * kick; f.VY += ddy / dl * kick;
                f.W += (ddx > 0 ? -1 : 1) * kick * 0.004f;
            }
            // Ground may have vanished under anyone.
            foreach (var m in Moles) if (m.Grounded && !m.Drowned && !GroundBelow(m)) { m.Grounded = false; m.FallStartY = m.Y; }
        }

        static DirtyRect Rect(Island isl) => new DirtyRect { XMin = isl.OriginX, YMin = isl.OriginY, XMax = isl.OriginX + isl.Width, YMax = isl.OriginY + isl.Height };

    }
}
