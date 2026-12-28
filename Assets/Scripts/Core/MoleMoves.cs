using System;

namespace Krotoboom.Core
{
    /// <summary>How the moles walk, jump, tumble, hold and use every weapon, and what they feel about it.</summary>
    public sealed partial class MoleRig
    {
        enum Legs { Stand, Walk, Air, Tumble, Climb, Dig, Sit, Hang }
        enum Body { Idle, Hold, Aim, Act, Flail, Hurt, GetUp, Cheer, Scared, Choke, Burn, Climb, Dig, Dance, Shame, Bye, Boot, Talk, Wire, Hang }

        /// <summary>The ways to hold a weapon.</summary>
        public enum Grip { None, Gun, Tube, Heavy, Toss, Club, Both, Rat, Radio, Binoc, Pendant, Dish, Flare, Tele, Shovel }

        struct Hold { public string Gear; public Grip Grip; public float Kick, KickR, Shove; }
        static readonly Hold[] Holds = BuildHolds();
        static Hold[] BuildHolds()
        {
            var h = new Hold[64];
            void Set(WeaponType t, string g, Grip k, float kick = 0, float up = 0, float shove = 0) => h[(int)t] = new Hold { Gear = g, Grip = k, Kick = kick, KickR = up, Shove = shove };
            Set(WeaponType.Rocket, "rocket", Grip.Tube, 9, 7, 7); Set(WeaponType.Homing, "homing", Grip.Tube, 8, 7, 6); Set(WeaponType.Drill, "drill", Grip.Tube, 9, 7, 7); Set(WeaponType.MegaBomb, "megabomb", Grip.Tube, 15, 14, 14); Set(WeaponType.Nuke, "nuke", Grip.Tube, 15, 14, 16);
            Set(WeaponType.Mortar, "mortar", Grip.Heavy, 9, 12, 8); Set(WeaponType.Salvo, "salvo", Grip.Heavy, 4, 4, 3); Set(WeaponType.Cannonball, "cannon", Grip.Heavy, 17, 18, 18);
            Set(WeaponType.Harpoon, "harpoon", Grip.Gun, 8, 6, 6); Set(WeaponType.Rifle, "rifle", Grip.Gun, 7, 9, 5); Set(WeaponType.MachineGun, "machinegun", Grip.Gun, 4, 3, 2); Set(WeaponType.Shotgun, "shotgun", Grip.Gun, 10, 20, 9);
            Set(WeaponType.Grapnel, "grapnel", Grip.Gun, 17, 15, 16); Set(WeaponType.AntiTank, "antitank", Grip.Gun, 18, 14, 18); Set(WeaponType.Flamethrower, "flamer", Grip.Gun, 1.6f, 1.2f, 1); Set(WeaponType.Blaster, "blaster", Grip.Gun, 6, 5, 4); Set(WeaponType.Tesla, "tesla", Grip.Gun, 7, 6, 6);
            Set(WeaponType.FoamGun, "foamgun", Grip.Gun, 1.8f, 1.4f, .8f); Set(WeaponType.Soda, "soda", Grip.Gun, 1.8f, 1.6f, 1);
            Set(WeaponType.Club, "club", Grip.Club); Set(WeaponType.Grenade, "grenade", Grip.Toss); Set(WeaponType.Cluster, "cluster", Grip.Toss); Set(WeaponType.Molotov, "molotov", Grip.Toss); Set(WeaponType.Acid, "acid", Grip.Toss);
            Set(WeaponType.Sticky, "sticky", Grip.Toss); Set(WeaponType.Gas, "gascan", Grip.Toss); Set(WeaponType.Vacuum, "vacuum", Grip.Toss);
            Set(WeaponType.Dynamite, "dynamite", Grip.Both); Set(WeaponType.Mine, "mine", Grip.Both); Set(WeaponType.Rat, "rat0", Grip.Rat);
            Set(WeaponType.Airstrike, "radio", Grip.Radio); Set(WeaponType.AcidRain, "radio", Grip.Radio); Set(WeaponType.Barrage, "binoc", Grip.Binoc); Set(WeaponType.Slab, "pendant", Grip.Pendant);
            Set(WeaponType.Orbital, "dish", Grip.Dish); Set(WeaponType.Napalm, "flaregun", Grip.Flare, 8, 16, 5); Set(WeaponType.Teleport, "teleporter", Grip.Tele); Set(WeaponType.Dig, "shovel", Grip.Shovel);
            Set(WeaponType.Cyborg, "spanner", Grip.Club);
            return h;
        }
        public static Grip GripOf(WeaponType t) => Holds[(int)t].Grip;

        // ---------------- calls from the game ----------------

        WeaponType _weapon = WeaponType.Skip; Grip _grip; float _drawT = 9;
        float _actT = 9, _actAim, _actCharge; bool _acting;
        float _hurtT = 9, _hurtDir = 1, _cheerT = 9, _shameT = 9, _getUpT = 9, _getUpPower = 1;

        void SetWeapon(WeaponType t)
        {
            var h = Holds[(int)t];
            if (t == _weapon) return;
            _weapon = t; _grip = h.Grip;
            if (h.Gear != null && _gear.TryGetValue(h.Gear, out var g)) { _g = g; _drawT = 0; _loaded = true; Cue(RigCue.Draw, new V2(10, 40)); }
            else { _drawT = 9; }
        }

        /// <summary>The trigger is pulled, the grenade leaves the paw, the button is pressed.</summary>
        public void Fire(WeaponType t, float aim, float charge)
        {
            _acting = true; _actT = 0; _actAim = aim; _actCharge = charge;
            _drawT = 9;
            FadeB(_grip == Grip.Toss || _grip == Grip.Club ? .03f : .08f);
        }

        /// <summary>One shot of a gun: the kick.</summary>
        public void Shot(WeaponType t)
        {
            var h = Holds[(int)t];
            _kickV += h.Kick * 26f; _kickRV += h.KickR * 26f; _shoveV += h.Shove * 14f;
            if (t != WeaponType.Salvo && t != WeaponType.Mortar) _loaded = false;
        }

        public void Hurt(float amount, float fromFront)
        {
            _hurtT = 0; _hurtDir = fromFront >= 0 ? 1 : -1;
            _shoveV += fromFront >= 0 ? 60 : -60;
            _hatV += Math.Min(200, 60 + amount * 4);
        }
        public void Cheer() { if (_cheerT > 1.7f) _cheerT = 0; }
        public void Shame() { if (_shameT > 1.8f) _shameT = 0; }
        /// <summary>A new turn: the weapon is loaded again.</summary>
        public void Reload() { _loaded = true; _acting = false; _actT = 9; }
        public void Squash(float k) { _sqV += k; }

        // ---------------- legs ----------------

        Legs _legs; float _walk, _phase, _airT, _maxFall, _sit;
        // stride, lift, lean, bob, roll, nod
        static readonly float[][] Gait =
        {
            new[] { 11f, 6.5f, -13f, 1.5f, 3f, 5f }, new[] { 12f, 4.5f, 5f, 1.6f, 5f, 3f }, new[] { 13f, 5f, -7f, 2.2f, 7f, 3f },
            new[] { 9.5f, 5.5f, -4f, 1.3f, 4f, 3f }, new[] { 12.5f, 7f, -1f, 2.6f, 3f, 4f }, new[] { 10.5f, 4.5f, 4f, 1.6f, 8f, 2f }, new[] { 10f, 0f, 0f, 0f, 0f, 0f },
        };

        static void Foot(float ph, float a, float lift, out float x, out float y, out float r)
        {
            ph -= (float)Math.Floor(ph);
            if (ph < .5f)
            {
                float s = ph * 2;
                x = a - 2 * a * s;
                r = s < .12f ? Lerp(14, 0, s / .12f) : -26f * Step(.62f, 1f, s);
                y = Ground(r);
            }
            else
            {
                float s = (ph - .5f) * 2;
                x = -a + 2 * a * Smooth(s);
                r = Lerp(-26, 14, Smooth(s));
                y = Math.Max(Ground(r), lift * Sin(s * 3.1416f) + Ground(r) * (1 - Sin(s * 3.1416f)));
            }
        }
        /// <summary>How high the ankle has to rise for a boot turned by r degrees to stand on its toe or heel.</summary>
        static float Ground(float r)
        {
            double q = Math.Abs(r) * Math.PI / 180;
            return (float)((r < 0 ? 15 : 9) * Math.Sin(q) + 9 * Math.Cos(q)) - 9f;
        }

        void StepLegs(float dt)
        {
            bool air = !_in.Grounded;
            _airT = air ? _airT + dt : 0;
            if (air) _maxFall = Math.Min(_maxFall, _vy);
            var want = IsIron ? IronLegs(air) : _in.Digging ? Legs.Dig : _in.Knocked && air ? Legs.Tumble : _in.Dangling ? Legs.Hang : _in.Climbing ? Legs.Climb : air && (_airT > .07f || Math.Abs(_vy) > 220) ? Legs.Air
                : _in.Walking ? Legs.Walk : Legs.Stand;
            if (want != _legs)
            {
                if ((_legs == Legs.Air || _legs == Legs.Tumble) && !air)
                {
                    float hit = Clamp(-_maxFall, 60, 1400);
                    _sqV -= hit * .0085f; Cue(RigCue.Land, new V2(0, 0), hit / 600f);
                    if (_legs == Legs.Tumble || hit > 760) { _getUpT = 0; _getUpPower = Clamp01(hit / 700f); }
                }
                if (want == Legs.Air && _vy > 100) { _sqV += 2.4f; }
                FadeA(want == Legs.Walk ? .1f : want == Legs.Stand ? .14f : .09f);
                _legs = want;
            }
            if (!air) _maxFall = 0;
            _walk = Math.Max(0, Math.Min(1, _walk + (_legs == Legs.Walk ? dt : -dt) * 9f));

            var a = _a; Array.Clear(a, 0, a.Length);
            var g = Gait[Math.Max(0, _who)];
            switch (_legs)
            {
                case Legs.Stand:
                    // Weight goes slowly from one foot to the other.
                    float w = Sin(_t * .8f + _who);
                    a[Ch.HipX] = w * 1.1f; a[Ch.HipY] = -.5f + Sin(_t * 2.1f + _who) * .45f;
                    a[Ch.Lean] = Posture[Math.Max(0, _who)] - w * .8f;
                    break;
                case Legs.Walk:
                {
                    float speed = Math.Abs(_vx);
                    float before = _phase;
                    _phase += Math.Max(speed, 35f) * dt / (4 * g[0]);
                    float ph = _phase - (float)Math.Floor(_phase);
                    if (_who == Lopuh) ph = ph + .05f * Sin(ph * 6.2832f);          // he limps
                    Foot(ph, g[0], g[1], out a[Ch.NX], out a[Ch.NY], out a[Ch.NR]);
                    Foot(ph + .5f, g[0], g[1], out a[Ch.FX], out a[Ch.FY], out a[Ch.FR]);
                    int h0 = (int)Math.Floor(before * 2), h1 = (int)Math.Floor(_phase * 2);
                    if (h1 != h0) Cue(RigCue.Step, new V2(g[0], 0), _who == Bur || _who == Hvost ? 1f : .6f);
                    float s = Sin(ph * 6.2832f), c = Cos(ph * 12.566f);
                    a[Ch.HipY] = -c * g[3] - .6f; a[Ch.Lean] = g[2] + s * g[4]; a[Ch.HipX] = s * .8f;
                    a[Ch.HeadR] = -s * g[4] * .5f + c * g[5] * .4f; a[Ch.HeadX] = c * .8f;
                    a[Ch.HX] = -s * 11; a[Ch.HY] = Math.Abs(s) * 3; a[Ch.GX] = s * 11; a[Ch.GY] = Math.Abs(s) * 3;
                    a[Ch.WY] = -c * 1.1f; a[Ch.WR] = s * 2.2f + c * 1.2f;
                    if (_in.Wire) a[Ch.Lean] -= 15 * Clamp(_in.Rise, -.9f, 1.1f);     // into the slope of the cable, or against it
                    break;
                }
                case Legs.Air:
                {
                    float up = Step(-160, 160, _vy);
                    a[Ch.NX] = Lerp(-6, -10, up); a[Ch.NY] = Lerp(-1, 4, up); a[Ch.NR] = Lerp(10, -30, up);
                    a[Ch.FX] = Lerp(6, 7, up); a[Ch.FY] = Lerp(1, 9, up); a[Ch.FR] = Lerp(-6, -2, up);
                    a[Ch.Lean] = Lerp(7, -9, up); a[Ch.HipY] = 1; a[Ch.HeadR] = Lerp(-9, 8, up);
                    a[Ch.HY] = Lerp(15, 3, up); a[Ch.GY] = Lerp(17, 6, up); a[Ch.HX] = -4; a[Ch.GX] = 6;
                    a[Ch.WY] = Lerp(4, 0, up); a[Ch.WR] = Lerp(8, -4, up);
                    break;
                }
                case Legs.Tumble:
                    a[Ch.NX] = -8 + Sin(_t * 17) * 5; a[Ch.NY] = 6 + Cos(_t * 17) * 4; a[Ch.NR] = -30 + Sin(_t * 15) * 24;
                    a[Ch.FX] = 8 - Sin(_t * 17) * 5; a[Ch.FY] = 7 - Cos(_t * 17) * 4; a[Ch.FR] = 24 - Sin(_t * 15) * 24;
                    a[Ch.HipY] = 2;
                    break;
                case Legs.Hang:
                {   // boots over nothing: they kick at every reach, and swing when it stops
                    float before = _phase;
                    if (_in.Walking) _phase += Math.Max(Math.Abs(_vx), 35f) * dt / (4 * Reach);
                    if (Math.Floor(before * 2) != Math.Floor(_phase * 2)) Cue(RigCue.Grab, new V2(Reach, _in.Over), 1);
                    float s = Sin(_phase * 6.2832f) * (_in.Walking ? 1 : .15f), sway = Sin(_t * 2.7f + _who);
                    a[Ch.NX] = (B.HipN.X - B.FootN) * .6f - 4 + 7 * s + 1.6f * sway; a[Ch.NY] = -3 + 3 * Math.Max(0, -s); a[Ch.NR] = -34 + 16 * s;
                    a[Ch.FX] = (B.HipF.X - B.FootF) * .6f - 1 - 7 * s + 1.2f * sway; a[Ch.FY] = -1 + 3 * Math.Max(0, s); a[Ch.FR] = -26 - 16 * s;
                    a[Ch.HipX] = 2.4f * s; a[Ch.Lean] = 4 * s;
                    break;
                }
                case Legs.Climb:
                {
                    _phase += dt * 2.6f; float s = Sin(_phase * 6.2832f);
                    a[Ch.NX] = 5; a[Ch.NY] = 6 + 5 * s; a[Ch.NR] = 34; a[Ch.FX] = 4; a[Ch.FY] = 8 - 5 * s; a[Ch.FR] = 38;
                    a[Ch.Lean] = -10 + 3 * s; a[Ch.HipX] = 3; a[Ch.HipY] = 2 + Math.Abs(s) * 1.6f; a[Ch.HeadR] = 12;
                    break;
                }
                case Legs.Dig:
                {
                    _phase += dt * 3.4f; float s = Sin(_phase * 6.2832f);
                    a[Ch.NX] = -7 + 7 * s; a[Ch.NY] = 3 + 3 * s; a[Ch.NR] = -24; a[Ch.FX] = -1 - 7 * s; a[Ch.FY] = 3 - 3 * s; a[Ch.FR] = -12;
                    a[Ch.Lean] = -16 + 7 * s; a[Ch.HipY] = -2 + s; a[Ch.HeadR] = 8;
                    break;
                }
            }
        }
        // How each of them stands: the wild one hunches, the gangster leans back.
        static readonly float[] Posture = { -7f, 3.5f, -4f, -3f, 1.5f, 3f, 1f };

        // ---------------- arms, head and feelings ----------------

        Body _body; float _bodyT, _fallT;

        void Rest(float[] b)
        {
            Array.Clear(b, 0, b.Length);
            b[Ch.Lid] = Lids[Math.Max(0, _who)];
            b[Ch.HX] = B.ShN.X + 5; b[Ch.HY] = B.ShN.Y - (B.ArmA + B.ArmB) * .82f; b[Ch.HB] = -1; b[Ch.HR] = 6;
            b[Ch.GX] = B.ShF.X + 9; b[Ch.GY] = B.ShF.Y - (B.ArmA + B.ArmB) * .8f; b[Ch.GB] = -1; b[Ch.GR] = 6;
            b[Ch.QF] = 1; b[Ch.WX] = 14; b[Ch.WY] = -22; b[Ch.WR] = -40;
            _handN = _handF = "fist"; _p = _q = null; _pAt = _qAt = 0; _farBack = true; _eye = _eye2 = null; _glintOnProp = false; _tailWag = Math.Max(0, _tailWag - .02f);
        }
        static readonly float[] Lids = { 1f, .5f, .5f, 1f, 1f, .5f, .6f };

        void StepBody(float dt)
        {
            _drawT += dt; _actT += dt; _hurtT += dt; _cheerT += dt; _shameT += dt; _getUpT += dt; _bodyT += dt;
            bool air = !_in.Grounded;
            _fallT = air && _vy < -330 ? _fallT + dt : 0;
            if (_in.Armed) SetWeapon(_in.Weapon); else if (_c[Ch.WS] < .03f && _weapon != WeaponType.Skip && !_acting) { _weapon = WeaponType.Skip; _grip = Grip.None; _g = null; }
            if (_acting && _actT > ActTime() && !_in.Firing) _acting = false;

            Body want;
            if (_in.Digging) want = Body.Dig;
            else if (IsIron && BootT < AwakeAt) want = Body.Boot;
            else if ((_in.Knocked && air) || _fallT > .22f) want = Body.Flail;
            else if (_in.Bye) want = Body.Bye;
            else if (_getUpT < .95f) want = Body.GetUp;
            else if (_acting) want = Body.Act;
            else if (_in.Dangling && (_in.Walking || !_in.Armed || _grip == Grip.None)) want = Body.Hang;
            else if (_in.InFire && !_in.Aiming && !_in.Walking) want = Body.Burn;
            else if (_hurtT < .6f) want = Body.Hurt;
            else if (_in.Climbing) want = Body.Climb;
            else if (_in.Aiming && _in.Armed) want = Body.Aim;
            else if (Teeters) want = Body.Wire;
            else if (_in.InGas && !_in.Walking && !IsIron) want = Body.Choke;
            else if (_in.Fear > .5f && !_in.Walking && !air) want = Body.Scared;
            else if (_cheerT < 1.7f && !air && !_in.Walking) want = Body.Cheer;
            else if (_shameT < 1.8f && !air && !_in.Walking) want = Body.Shame;
            else if (_in.Dance && !air) want = Body.Dance;
            else if (_in.Armed && _grip != Grip.None) want = Body.Hold;
            else if (_talkFor > 0 && !air && !_in.Walking) want = Body.Talk;
            else want = Body.Idle;
            if (want != _body)
            {
                FadeB(want switch { Body.Flail => .1f, Body.Act => .05f, Body.Hurt => .07f, Body.Aim => .16f, Body.Hold => _body == Body.Aim ? .16f : .24f, Body.Idle => .4f, Body.Scared => .16f, Body.Dig => .12f, _ => .2f });
                if (want == Body.Idle) { _idleT = -1.2f - (float)_rnd.NextDouble() * 1.6f; }
                _body = want; _bodyT = 0;
            }
            Rest(_b);
            switch (_body)
            {
                case Body.Idle: Idle(_b, dt); break;
                case Body.Hold: HoldPose(_b); Draw(_b); break;
                case Body.Aim: AimPose(_b, _in.Aim, _in.Charge); Draw(_b); break;
                case Body.Act: ActPose(_b); break;
                case Body.Flail: Flail(_b); break;
                case Body.Hurt: HurtPose(_b); break;
                case Body.GetUp: GetUp(_b); break;
                case Body.Cheer: CheerPose(_b, dt); break;
                case Body.Shame: ShamePose(_b); break;
                case Body.Scared: if (IsIron) IronScared(_b); else Scared(_b); break;
                case Body.Boot: BootPose(_b); break;
                case Body.Choke: Choke(_b); break;
                case Body.Burn: BurnPose(_b); break;
                case Body.Climb: ClimbPose(_b); break;
                case Body.Wire: WirePose(_b); break;
                case Body.Hang: HangPose(_b); break;
                case Body.Dig: DigPose(_b); break;
                case Body.Dance: DancePose(_b); break;
                case Body.Bye: ByePose(_b); break;
                case Body.Talk: TalkPose(_b); break;
            }
            if (_in.Dangling && _body is Body.Hold or Body.Aim or Body.Act or Body.Hurt) OnePaw(_b);
        }

        /// <summary>Puts the weapon at a point given in the frame of the aim, turned by some more degrees.</summary>
        static void Put(float[] b, float x, float y, float aim, float extra = 0)
        {
            var p = new V2(x, y).Rot(-extra);
            b[Ch.WX] = p.X; b[Ch.WY] = p.Y; b[Ch.WR] = aim + extra;
        }
        void PawN(float[] b, float x, float y, float bend = -1) { b[Ch.HX] = B.ShN.X + x; b[Ch.HY] = B.ShN.Y + y; b[Ch.HB] = bend; }
        void PawF(float[] b, float x, float y, float bend = -1) { b[Ch.GX] = B.ShF.X + x; b[Ch.GY] = B.ShF.Y + y; b[Ch.GB] = bend; }

        /// <summary>A weapon that has just been chosen is pulled out from behind the back.</summary>
        void Draw(float[] b)
        {
            if (_drawT > .34f) return;
            float k = _drawT / .34f, e = 1 + 2.4f * (k - 1) * (k - 1) * (k - 1) + 1.4f * (k - 1) * (k - 1); // overshoots a little
            b[Ch.WS] *= Clamp(e, 0, 1.2f);
            b[Ch.WX] += (1 - k) * (1 - k) * -24; b[Ch.WR] += (1 - k) * (1 - k) * -70;
            b[Ch.Lean] += (1 - k) * 5;
            b[Ch.LookX] = .4f; b[Ch.LookY] = -.5f;
        }

        // Where each kind of weapon sits when aimed along the x axis.
        V2 GunAt()
        {
            // Low enough to leave the face open; the big ones carry their heads lower.
            float d = _who == Bur ? -6 : _who == Hvost ? -3 : 0;
            var p = _weapon switch
            {
                WeaponType.Blaster => new V2(24, -17), WeaponType.Tesla => new V2(25, -18), WeaponType.Shotgun => new V2(28, -18), WeaponType.Flamethrower => new V2(28, -18), WeaponType.AntiTank => new V2(27, -20),
                WeaponType.Soda => new V2(25, -17), WeaponType.FoamGun => new V2(27, -22), WeaponType.MachineGun => new V2(28, -19), WeaponType.Grapnel => new V2(23, -24),
                _ => _grip == Grip.Tube ? new V2(23, -20) : _grip == Grip.Heavy ? new V2(29, -23) : new V2(27, -19),
            };
            return new V2(p.X, p.Y + d);
        }

        void HoldPose(float[] b)
        {
            float t = _t, br = Sin(t * 2.1f + _who);
            b[Ch.WS] = 1; b[Ch.LockN] = 1; b[Ch.LockF] = 1; _farBack = false;
            b[Ch.LookX] = .75f; b[Ch.LookY] = -.05f + .1f * Sin(t * .9f); b[Ch.Look2X] = .7f; b[Ch.Look2Y] = 0;
            b[Ch.Breath] = .012f * br;
            var at = GunAt();
            switch (_grip)
            {
                case Grip.Gun: Put(b, at.X - 3, at.Y - 1 + br * .6f, (_weapon == WeaponType.Grapnel ? 5 : -17) + br * 1.2f); break;
                case Grip.Tube: Put(b, at.X - 3, at.Y - 1 + br * .6f, 9 + br * 1.2f); break;
                case Grip.Heavy: Put(b, at.X - 3, at.Y - 1 + br * .6f, -6 + br); b[Ch.Lean] = 2; break;
                case Grip.Toss:
                {
                    // Weighs it in the paw: small throws straight up.
                    float ph = t * .75f % 1f, toss = _weapon is WeaponType.Acid or WeaponType.Molotov ? 0 : ph < .42f ? Sin(ph / .42f * 3.1416f) : 0;
                    float dip = Bump(.36f, .44f, .5f, .7f, ph) * 2.6f;
                    Put(b, 17, -13 - (toss > 0 ? 0 : dip) + toss * 13, 0, toss > 0 ? -360 * (ph / .42f) : 0);
                    var p = new V2(17, -13 - dip);
                    PawN(b, p.X, p.Y - 3); b[Ch.HR] = 30; b[Ch.LockN] = toss > .01f || toss < 0 ? 0 : _weapon is WeaponType.Acid or WeaponType.Molotov ? 1 : 0;
                    b[Ch.LockF] = 0; _farBack = true; _handN = "open";
                    if (_weapon is WeaponType.Acid or WeaponType.Molotov) { _handN = "fist"; b[Ch.WR] = 6 * Sin(t * 1.7f); }
                    break;
                }
                case Grip.Club: Put(b, 11, -13 + br * .5f, 0, 118 + br * 2); b[Ch.LockF] = 0; _farBack = true; break;
                case Grip.Both: Put(b, 24, -28 + br * .5f, 3 * br); break;
                case Grip.Rat: Put(b, 24, -30 + br * .5f, 5 + 5 * Sin(t * 7)); b[Ch.LookY] = -.6f; break;
                case Grip.Radio: Put(b, 32, -13 + br * .6f, -12 + br * 2); b[Ch.LockF] = 0; _farBack = true; PawF(b, -2, -26); break;
                case Grip.Binoc: Put(b, 39, 17 + br * .3f, 3 * Sin(t * .7f)); b[Ch.HeadR] = 2 * Sin(t * .7f); break;
                case Grip.Pendant: Put(b, 34, -21 + br * .5f, -4); b[Ch.LookY] = -.35f; break;
                case Grip.Dish: Put(b, 32, -22 + br * .6f, -4 + 4 * Sin(t * 1.3f)); b[Ch.LockF] = 0; _farBack = true; b[Ch.LookY] = .2f; break;
                case Grip.Flare: Put(b, 21, -14 + br * .6f, 34 + br * 2); b[Ch.LockF] = 0; _farBack = true; break;
                case Grip.Tele: Put(b, 24, -20 + br * .5f, 2 * br); b[Ch.LookY] = -.5f; break;
                case Grip.Shovel: Put(b, 14, -17 + br * .5f, 0, 122 + br * 1.5f); break;
            }
        }

        void AimPose(float[] b, float aim, float charge)
        {
            var at = GunAt();
            float br = Sin(_t * 3f);
            float up = Clamp(aim, -70, 85);
            b[Ch.WS] = 1; b[Ch.LockN] = 1; b[Ch.LockF] = 1; _farBack = false;
            b[Ch.HeadR] = up * .32f; b[Ch.Lean] = up * .10f;
            b[Ch.LookX] = b[Ch.Look2X] = Cos(up * .01745f); b[Ch.LookY] = b[Ch.Look2Y] = Sin(up * .01745f);
            b[Ch.BrowR] = -5; b[Ch.BrowY] = -.8f; b[Ch.HipY] = -1.6f;
            if (_who != Nyuh && _who != Lopuh) b[Ch.Lid] = .5f;
            float tremble = charge > .85f ? (charge - .85f) * 5f * Jitter(34, 1) : 0;
            switch (_grip)
            {
                case Grip.Toss:
                {
                    // Wound up: the harder the throw, the further back.
                    float k = .45f + .55f * charge;
                    var p = new V2(-10 - 17 * k, 21 + 7 * k).Rot(up);
                    Put(b, -10 - 17 * k + tremble, 21 + 7 * k, up); b[Ch.HB] = 1; b[Ch.LockN] = 0; PawN(b, p.X, p.Y - 3, 1); b[Ch.HR] = 0; _handN = "open";
                    b[Ch.WR] = up; b[Ch.LockF] = 0; _farBack = false; _handF = "point";
                    var f = new V2(27, 2).Rot(up); PawF(b, f.X, f.Y); b[Ch.GR] = 0;
                    b[Ch.Lean] = up * .08f + 4 + 8 * k; b[Ch.HipX] = -3 * k; b[Ch.FX] = 5 * k; b[Ch.FY] = 3.4f * k; b[Ch.FR] = 16 * k;
                    b[Ch.Jaw] = 5 * charge;
                    break;
                }
                case Grip.Club:
                    Put(b, -8, 17, up, 128 + tremble * 3); b[Ch.LockF] = .9f; b[Ch.Lean] = 11; b[Ch.HipX] = -3; b[Ch.FX] = 4; b[Ch.FY] = 3; b[Ch.FR] = 14; b[Ch.Jaw] = 8;
                    break;
                case Grip.Shovel:
                    Put(b, 14 + 3 * br, -14, up); b[Ch.Lean] = -4 + up * .1f;
                    break;
                default:
                    Put(b, at.X - 3 * charge, at.Y + br * .4f + tremble * .5f, up + tremble);
                    b[Ch.Lean] += _grip == Grip.Heavy ? 4 : -3;
                    b[Ch.NX] = -3; b[Ch.FX] = 3;
                    break;
            }
        }

        float ActTime() => _grip switch
        {
            Grip.Toss => .55f, Grip.Club => .62f, Grip.Both => .6f, Grip.Rat => .6f, Grip.Radio => 1.9f, Grip.Binoc => 1.7f, Grip.Pendant => 1.2f, Grip.Dish => 1.8f, Grip.Flare => 1.5f, Grip.Tele => .35f, Grip.Shovel => .05f,
            Grip.Gun => _weapon is WeaponType.Rifle or WeaponType.Shotgun or WeaponType.AntiTank ? 1.25f : .7f, _ => .9f,
        };

        void ActPose(float[] b)
        {
            float t = _actT, aim = Clamp(_actAim, -70, 85);
            if (_in.Firing) aim = Clamp(_in.Aim, -70, 85);
            _farBack = false;
            switch (_grip)
            {
                case Grip.Gun: case Grip.Tube: case Grip.Heavy:
                {
                    AimPose(b, aim, 0);
                    bool pours = _weapon is WeaponType.Flamethrower or WeaponType.Soda or WeaponType.FoamGun or WeaponType.MachineGun;
                    if (_in.Firing)
                    {
                        float j = pours ? 1f : .4f;
                        b[Ch.WX] += Jitter(41, 0) * 1.6f * j; b[Ch.WR] += Jitter(37, 2) * 2.2f * j; b[Ch.HeadX] += Jitter(44, 3) * .8f * j; b[Ch.HeadR] += Jitter(39, 5) * 2 * j;
                        b[Ch.Jaw] = 9 + 5 * Jitter(20, 4); b[Ch.Lid] = _weapon == WeaponType.MachineGun ? 1.15f : .6f; b[Ch.Lean] -= 4;
                        _actT = Math.Min(_actT, .12f);
                        break;
                    }
                    b[Ch.Lid] = t < .1f ? 0 : 1.1f; b[Ch.Jaw] = 10 * Bump(0, .04f, .2f, .5f, t);
                    if (_weapon == WeaponType.Rifle || _weapon == WeaponType.AntiTank)
                    {
                        // Works the bolt.
                        float k = Bump(.42f, .52f, .92f, 1.05f, t), pull = Bump(.55f, .66f, .74f, .86f, t);
                        b[Ch.LockN] = 1 - k; var g = _g.Near; var p = new V2(GunAt().X + g.X + 11 - pull * 9, GunAt().Y + 8 + Bump(.5f, .55f, .86f, .92f, t) * 2).Rot(aim); PawN(b, p.X, p.Y); b[Ch.HR] = 20;
                        b[Ch.WR] += k * 5; b[Ch.HeadR] -= k * 6; b[Ch.LookY] = Lerp(b[Ch.LookY], -.5f, k);
                        if (Crossed(_boltT, t, .64f)) { Cue(RigCue.Bolt, MuzzleAt); Cue(RigCue.Shell, _handNAt); }
                    }
                    else if (_weapon == WeaponType.Shotgun)
                    {
                        // Breaks it open, two shells jump out.
                        float k = Bump(.4f, .56f, .9f, 1.05f, t);
                        b[Ch.WR] -= k * 34; b[Ch.WY] -= k * 4; b[Ch.HeadR] -= k * 10; b[Ch.LookY] = Lerp(b[Ch.LookY], -.7f, k);
                        if (Crossed(_boltT, t, .6f)) { Cue(RigCue.Bolt, MuzzleAt); Cue(RigCue.Shell, _handNAt, 1.4f); Cue(RigCue.Shell, _handNAt, .9f); }
                    }
                    else if (_grip == Grip.Tube || _grip == Grip.Heavy) { b[Ch.Lean] += 7 * Bump(0, .06f, .2f, .6f, t); b[Ch.HipX] -= 3 * Bump(0, .06f, .2f, .6f, t); }
                    _boltT = t;
                    break;
                }
                case Grip.Toss:
                {
                    // Over the head and after it with the whole body.
                    float k = Clamp01(t / .13f), e = 1 - (1 - k) * (1 - k), down = Step(.2f, .55f, t);
                    var p = k < 1 ? V2.Lerp(V2.Lerp(new V2(-26, 27), new V2(2, 41), e), V2.Lerp(new V2(2, 41), new V2(33, 6), e), e).Rot(aim * (1 - .5f * e)) : new V2(33, 6).Rot(aim * .5f);
                    p = V2.Lerp(p, new V2(18, -22), down);
                    PawN(b, p.X, p.Y, Lerp(1, -1, e)); _handN = "open"; b[Ch.HR] = 0; b[Ch.WS] = 0;
                    PawF(b, Lerp(24, -4, e), Lerp(4, -22, e)); _farBack = k > .5f;
                    b[Ch.Lean] = Lerp(12, -17, e) * (1 - down); b[Ch.HipX] = Lerp(-3, 5, e) * (1 - down); b[Ch.NX] = -4 * e; b[Ch.NY] = 3 * e * (1 - down); b[Ch.NR] = -24 * e * (1 - down); b[Ch.FX] = 5 * (1 - down);
                    b[Ch.Jaw] = 16 * (1 - down); b[Ch.HeadR] = aim * .3f; b[Ch.LookX] = 1; b[Ch.LookY] = Sin(aim * .01745f); b[Ch.Lid] = 1.15f; b[Ch.Look2X] = 1; b[Ch.Look2Y] = b[Ch.LookY];
                    break;
                }
                case Grip.Club:
                {
                    float k = Clamp01(t / .11f), e = k * k * (3 - 2 * k), back = Step(.3f, .62f, t);
                    b[Ch.WS] = 1; b[Ch.LockN] = 1; b[Ch.LockF] = .9f * (1 - back);
                    Put(b, Lerp(Lerp(-8, 24, e), 11, back), Lerp(Lerp(17, -2, e), -13, back), aim * (1 - back), Lerp(Lerp(128, -46, e), 118, back));
                    b[Ch.Lean] = Lerp(11, -19, e) * (1 - back); b[Ch.HipX] = Lerp(-3, 7, e) * (1 - back); b[Ch.NR] = -26 * e * (1 - back); b[Ch.NY] = 4 * e * (1 - back); b[Ch.FX] = 7 * e * (1 - back);
                    b[Ch.Jaw] = 18 * (1 - back); b[Ch.Lid] = 1.15f; b[Ch.LookX] = 1; b[Ch.Look2X] = 1; b[Ch.HeadR] = -4 * e;
                    if (Crossed(_boltT, t, .03f)) Cue(RigCue.Whoosh, new V2(30, 40));
                    _boltT = t;
                    break;
                }
                case Grip.Both: case Grip.Rat:
                {
                    // Puts it down and gives it a pat.
                    float down = Bump(0, .13f, .3f, .6f, t);
                    b[Ch.WS] = t < .1f ? 1 : 0; b[Ch.LockN] = b[Ch.LockF] = t < .1f ? 1 : 0; Put(b, 24, Lerp(-28, -46, Clamp01(t / .1f)), 0);
                    PawN(b, 24, -28 - 7 * down); PawF(b, 20, -26 - 7 * down); _handN = _handF = "open"; b[Ch.HR] = -10;
                    b[Ch.HipY] = -8 * down; b[Ch.Lean] = -25 * down; b[Ch.HeadR] = -6 * down; b[Ch.LookY] = b[Ch.Look2Y] = -.9f; b[Ch.LookX] = b[Ch.Look2X] = .5f; b[Ch.Lid] = 1.1f; b[Ch.Jaw] = 6 * down;
                    break;
                }
                case Grip.Radio:
                {
                    float k = Bump(0, .16f, 1.5f, 1.9f, t);
                    b[Ch.WS] = 1; b[Ch.LockN] = 1; Put(b, Lerp(32, 36, k), Lerp(-13, -3, k), Lerp(-12, 6, k));
                    PawF(b, Lerp(12, 29, k) + 2 * Sin(t * 9) * k, Lerp(-22, 26, k)); _handF = "point"; _farBack = true; b[Ch.GR] = 0; b[Ch.LockF] = 0;
                    b[Ch.Jaw] = k * (9 + 9 * Sin(t * 19) * Sin(t * 7.3f)); b[Ch.HeadR] = 6 * k + 2 * Sin(t * 11) * k; b[Ch.LookY] = .9f * k; b[Ch.LookX] = .5f; b[Ch.Look2Y] = .9f * k; b[Ch.Look2X] = .5f; b[Ch.Lid] = 1.05f; b[Ch.BrowR] = -8 * k;
                    break;
                }
                case Grip.Binoc:
                {
                    // The gunner's officer: arm up... and down.
                    float hit = Step(.34f, .46f, t);
                    b[Ch.WS] = 1; b[Ch.LockN] = 1; Put(b, 39, 17, 2); b[Ch.LockF] = 0;
                    float a = t < .34f ? 78 : Lerp(78, -14, hit); var p = new V2(33, 0).Rot(a); PawF(b, p.X * .95f, p.Y, 0); _handF = "point"; b[Ch.GR] = 0;
                    b[Ch.Lean] = t < .34f ? 6 : Lerp(6, -8, hit) * (1 - Step(1f, 1.6f, t)); b[Ch.Jaw] = 26 * Bump(.3f, .38f, .8f, 1.1f, t);
                    break;
                }
                case Grip.Pendant:
                {
                    float press = Bump(.05f, .12f, .3f, .4f, t);
                    b[Ch.WS] = 1; b[Ch.LockN] = 1; b[Ch.LockF] = 1; Put(b, 34, -21 - press * 3, -4);
                    b[Ch.Lean] = -5 * press; b[Ch.LookY] = b[Ch.Look2Y] = t < .3f ? -.6f : 1f; b[Ch.LookX] = b[Ch.Look2X] = .4f; b[Ch.HeadR] = t < .3f ? -4 : 15 * Bump(.3f, .5f, 1f, 1.2f, t); b[Ch.Jaw] = 5 + 8 * Step(.4f, .6f, t); b[Ch.Lid] = 1.1f;
                    break;
                }
                case Grip.Dish:
                {
                    float k = Bump(0, .2f, 1.4f, 1.8f, t);
                    b[Ch.WS] = 1; b[Ch.LockN] = 1; b[Ch.LockF] = 0; Put(b, Lerp(32, 31, k), Lerp(-22, 15, k) + Jitter(40, 2) * k, 10 * k + Jitter(34, 5) * 5 * k);
                    // Shields the eyes from the beam.
                    PawF(b, 16, Lerp(-24, 22, Step(.25f, .45f, t) * k)); _handF = "open"; b[Ch.GR] = 40; b[Ch.Lid] = t > .3f && t < 1.3f ? .3f : 1f; b[Ch.HeadR] = 8 * k; b[Ch.Lean] = 6 * k; b[Ch.LookY] = b[Ch.Look2Y] = 1; b[Ch.Jaw] = 8 * k;
                    break;
                }
                case Grip.Flare:
                {
                    float k = Bump(0, .1f, 1.0f, 1.5f, t);
                    b[Ch.WS] = 1; b[Ch.LockN] = 1; b[Ch.LockF] = 0; Put(b, 32, 0, Lerp(34, 74, k)); b[Ch.HB] = 1;
                    PawF(b, 8, -25); _farBack = true; b[Ch.HeadR] = 14 * k; b[Ch.LookY] = b[Ch.Look2Y] = 1; b[Ch.LookX] = b[Ch.Look2X] = .3f; b[Ch.Lean] = 6 * k; b[Ch.Jaw] = 7 * k; b[Ch.Lid] = 1.1f;
                    break;
                }
                case Grip.Tele:
                {
                    float k = Bump(0, .08f, .3f, .35f, t);
                    b[Ch.WS] = 1; b[Ch.LockN] = 1; b[Ch.LockF] = 0; Put(b, 24, -20 - 3 * k, 0); PawF(b, 5, -10 + 8 * (1 - k)); _handF = "open"; b[Ch.GR] = -60; b[Ch.HipY] = -4 * k; b[Ch.Lid] = 0; b[Ch.Jaw] = -2;
                    break;
                }
                default: HoldPose(b); break;
            }
        }
        float _boltT;

        void Flail(float[] b)
        {
            float w = _t * 19;
            PawN(b, -6 + 17 * Cos(w), 14 + 15 * Sin(w), Cos(w) > 0 ? -.6f : .6f); PawF(b, 8 + 16 * Cos(w + 2.4f), 15 + 14 * Sin(w + 2.4f), .4f);
            _handN = _handF = "open"; _farBack = false; b[Ch.WS] = 0;
            b[Ch.Jaw] = 26 + 6 * Sin(_t * 31); b[Ch.Lid] = 1.2f; b[Ch.HeadR] = Jitter(16, 1) * 14; b[Ch.LookX] = Sin(_t * 23); b[Ch.LookY] = Cos(_t * 21); b[Ch.Look2X] = Sin(_t * 19 + 2); b[Ch.Look2Y] = Cos(_t * 25 + 1); b[Ch.BrowY] = 3; b[Ch.BrowR] = 8;
        }

        void HurtPose(float[] b)
        {
            float t = _hurtT, k = Bump(0, .06f, .3f, .6f, t);
            _eye = t < .42f ? "pain" : null;
            b[Ch.Lean] = 13 * k * _hurtDir; b[Ch.HeadR] = -13 * k * _hurtDir + Jitter(44, 2) * 7 * k; b[Ch.HipY] = -3.4f * k; b[Ch.Jaw] = 15 * k; b[Ch.HipX] = -4 * k * _hurtDir;
            PawN(b, 15, -16); PawF(b, 8, -12); _farBack = false; _handN = "open"; b[Ch.HR] = 50; b[Ch.BrowR] = 12 * k; b[Ch.Lid] = 1;
            if (_in.Armed && _g != null) { b[Ch.WS] = 1; b[Ch.LockN] = 1; b[Ch.LockF] = _grip is Grip.Toss or Grip.Club or Grip.Radio or Grip.Dish or Grip.Flare ? 0 : 1; var at = GunAt(); Put(b, at.X - 6, at.Y - 6, -8 - 10 * k); }
        }

        void GetUp(float[] b)
        {
            // Sits on the ground with stars in the eyes, then scrambles up.
            float t = _getUpT, k = 1 - Step(.42f, .92f, t), wob = Sin(t * 13) * k * _getUpPower;
            b[Ch.HipY] = -11 * k; b[Ch.HipX] = -3 * k; b[Ch.Lean] = 15 * k + wob * 4; b[Ch.HeadR] = wob * 13; b[Ch.Jaw] = 9 * k; b[Ch.Lid] = k > .5f ? 1.15f : .6f;
            b[Ch.LookX] = Cos(t * 17) * k; b[Ch.LookY] = Sin(t * 17) * k; b[Ch.Look2X] = Cos(t * 17 + 3) * k; b[Ch.Look2Y] = Sin(t * 17 + 3) * k;
            b[Ch.NX] = -5 * k; b[Ch.FX] = 9 * k; b[Ch.FR] = 28 * k; b[Ch.FY] = 3 * k; b[Ch.NR] = 12 * k;
            PawN(b, -11, -32 + 4 * (1 - k)); PawF(b, 12, 18 * k - 22 * (1 - k)); _handN = _handF = "open"; b[Ch.HR] = 40; b[Ch.HatR] = wob * 5; b[Ch.HatY] = 2 * k;
            b[Ch.Out] = 0;
        }

        void CheerPose(float[] b, float dt)
        {
            float t = _cheerT, hop = Math.Abs(Sin(t * 9.4f)) * (1 - Step(1.2f, 1.7f, t));
            _eye = "joy"; b[Ch.Jaw] = 20 * (1 - Step(1.35f, 1.7f, t)); b[Ch.HeadR] = 9 + 4 * Sin(t * 9.4f);
            if (_who == Kopusha || _who == Hvost)
            {
                // The cool ones: a fist, a nod and a grin.
                float k = Bump(0, .16f, 1.2f, 1.7f, t); _eye = null; b[Ch.Lid] = .5f; b[Ch.Jaw] = 11 * k;
                PawN(b, 25, -18 + 7 * k + 5 * Sin(t * 12) * k); b[Ch.HR] = 0; b[Ch.HeadR] = 7 + 5 * Sin(t * 12) * k; b[Ch.Lean] = 5 * k; b[Ch.GlintS] = _who == Kopusha ? Bump(.4f, .6f, .75f, .95f, t) * .9f : 0; b[Ch.Glint] = Step(.4f, .95f, t); _tailWag = 1;
                b[Ch.HipY] = Math.Abs(Sin(t * 12)) * 1.4f * k;
                if (Crossed(_boltT, t, .5f) && _who == Kopusha) Cue(RigCue.Glint, _neck + new V2(35, 10));
                _boltT = t;
                return;
            }
            PawN(b, -19 + 4 * Sin(t * 9.4f), 27 + 5 * hop, .7f); PawF(b, 29 - 3 * Sin(t * 9.4f), 23 + 6 * hop, -.7f); _handN = _handF = _who == Bur ? "fist" : "open"; _farBack = true; b[Ch.HR] = b[Ch.GR] = 0;
            b[Ch.HipY] = 7 * hop; b[Ch.NY] = 7 * hop; b[Ch.FY] = 7 * hop; b[Ch.NR] = -16 * hop; b[Ch.FR] = -16 * hop;
        }

        void ShamePose(float[] b)
        {
            // Paw over the eyes: how could I miss?
            float t = _shameT, k = Bump(.1f, .3f, 1.3f, 1.8f, t);
            var e = B.Eye - B.ShN;
            PawN(b, Lerp(5, e.X + 5, k), Lerp(-28, e.Y - 3, k)); _handN = "open"; b[Ch.HR] = 24; b[Ch.HeadR] = -13 * k + 5 * Sin(t * 8) * k; b[Ch.Lean] = -5 * k; b[Ch.HipY] = -2 * k; b[Ch.Lid] = k > .4f ? 0 : 1; b[Ch.Jaw] = 6 * k; b[Ch.BrowR] = 10 * k;
        }

        void Scared(float[] b)
        {
            // Paws over the ears, knees knocking.
            float f = _in.Fear, j = Jitter(38, 3);
            var e = B.Neck - B.ShN;
            PawN(b, e.X - 5 + j * .6f, e.Y + 25, 1); PawF(b, B.Neck.X - B.ShF.X + 14, B.Neck.Y - B.ShF.Y + 27, -1); _handN = _handF = "open"; _farBack = true; b[Ch.HR] = 10;
            b[Ch.HipY] = -5.5f; b[Ch.Lean] = -7 + j; b[Ch.HeadR] = -7 + j * 2; b[Ch.HeadY] = -2.5f; b[Ch.HipX] = j * .8f; b[Ch.Lid] = f > .85f ? 0 : 1.2f; b[Ch.Jaw] = 6 + 4 * Sin(_t * 41); b[Ch.BrowR] = 14; b[Ch.BrowY] = 2;
            b[Ch.NX] = 3; b[Ch.FX] = -3; b[Ch.NR] = -8; b[Ch.LookX] = .8f; b[Ch.LookY] = -.2f; b[Ch.Look2X] = .8f;
        }

        void Choke(float[] b)
        {
            float ph = _t * 1.5f % 1f, c = Bump(0, .1f, .2f, .5f, ph);
            PawN(b, 13, -4); PawF(b, 3, -2); _farBack = false; _handN = "fist"; b[Ch.HR] = 60; b[Ch.Lean] = -10 - 9 * c; b[Ch.HeadR] = -8 * c; b[Ch.Jaw] = 9 + 21 * c; b[Ch.HipY] = -3 - 2 * c; _eye = c > .25f ? "pain" : null; b[Ch.Lid] = .5f; b[Ch.Breath] = .03f * c;
            if (Crossed(_boltT, ph, .06f)) Cue(RigCue.Cough, Hd(B.Mouth));
            _boltT = ph;
        }

        void BurnPose(float[] b)
        {
            float s = Sin(_t * 21), hop = Math.Abs(s);
            PawN(b, -15 + 4 * s, -26, 1); PawF(b, -26 - 4 * s, -24, 1); _handN = _handF = "open"; b[Ch.HipY] = 5 * hop; b[Ch.NY] = 9 * Math.Max(0, s); b[Ch.FY] = 9 * Math.Max(0, -s); b[Ch.Lean] = 9; b[Ch.HeadR] = 11 + 5 * s; b[Ch.Jaw] = 25; b[Ch.Lid] = 1.2f; b[Ch.LookX] = -.9f; b[Ch.LookY] = -.6f; b[Ch.Look2X] = -.7f; b[Ch.BrowY] = 3;
        }

        // ---------------- on a cable ----------------

        /// <summary>How far to the front a paw reaches along a cable.</summary>
        const float Reach = 13f;
        float _teeterT = 9;
        // The gangster and the thief have done this before, the others have not.
        static readonly float[] Teeter = { 1.25f, .6f, 1.5f, 1.35f, .9f, .55f, .4f };

        /// <summary>Arms out: while it walks along a cable, a moment longer, and all the time when it holds nothing.</summary>
        bool Teeters
        {
            get
            {
                if (!_in.Wire || _in.Dangling || !_in.Grounded) return false;
                return _teeterT < .3f || !_in.Armed || _grip == Grip.None;
            }
        }

        /// <summary>How far it is out of balance now, -1..1.</summary>
        float Balance => (Sin(_t * 3.5f + _who) * .65f + Sin(_t * 5.9f + 1) * .35f) * Teeter[Math.Max(0, _who)] * (_in.Walking ? 1f : .6f);

        void WirePose(float[] b)
        {
            float k = Balance;
            PawN(b, -26, 5 + 14 * k, .4f); PawF(b, 29, 5 - 14 * k, -.4f); _handN = _handF = "open"; _farBack = true; b[Ch.HR] = -8; b[Ch.GR] = 8; b[Ch.WS] = 0;
            b[Ch.Lean] = 6 * k; b[Ch.HipX] = -2.6f * k; b[Ch.HipY] = -1.5f - Math.Abs(k); b[Ch.HeadR] = -6 - 5 * k; b[Ch.HatR] = -4 * k;
            b[Ch.LookX] = b[Ch.Look2X] = .55f; b[Ch.LookY] = b[Ch.Look2Y] = -.85f; b[Ch.Lid] = _who is Kopusha or Hvost ? .7f : 1.15f; b[Ch.Jaw] = 4 + 9 * Clamp01(Math.Abs(k) - .4f); b[Ch.BrowY] = 2.4f; b[Ch.BrowR] = 9;
        }

        /// <summary>Hand over hand under the cable.</summary>
        void HangPose(float[] b)
        {
            _farBack = true; b[Ch.WS] = 0; _handN = _handF = "fist"; b[Ch.HR] = b[Ch.GR] = 0;
            Grip1(_phase, out float nx, out float ny); Grip1(_phase + .5f, out float fx, out float fy);
            if (!_in.Walking) { nx = 9; fx = -8; ny = fy = 0; }
            OnCable(nx, ny, out b[Ch.HX], out b[Ch.HY]); OnCable(fx, fy, out b[Ch.GX], out b[Ch.GY]); b[Ch.HB] = -1; b[Ch.GB] = 1;
            float w = Sin(_t * 2.7f + _who);
            b[Ch.HeadR] = 13 + 3 * w; b[Ch.HeadY] = -2; b[Ch.LookX] = b[Ch.Look2X] = .5f; b[Ch.LookY] = b[Ch.Look2Y] = _in.Walking ? .9f : .3f + .6f * w; b[Ch.Lid] = _in.Walking ? .9f : 1.15f;
            b[Ch.Jaw] = _in.Walking ? 3 : 8 + 4 * w; b[Ch.BrowR] = 8; b[Ch.HatR] = 5 * w;
        }

        /// <summary>One paw of a pair: holds on while the body moves past it, then lets go and reaches forward below the cable.</summary>
        static void Grip1(float ph, out float x, out float y)
        {
            ph -= (float)Math.Floor(ph);
            if (ph < .56f) { x = Reach - 2 * Reach * ph / .56f; y = 0; }
            else { float s = (ph - .56f) / .44f; x = -Reach + 2 * Reach * Smooth(s); y = -8 * Sin(s * 3.1416f); }
        }

        /// <summary>A point of the cable over the mole, in the frame of the torso. The whole figure is moved up or down to it, see Overlays.</summary>
        void OnCable(float x, float below, out float px, out float py) { px = x; py = _in.Over - Drawn + below + Clamp(_in.Rise, -2, 2) * x; }

        /// <summary>Arms are not all equally long: how far a hanging mole is drawn up to its cable.</summary>
        float Drawn => Clamp(_in.Over - B.ShN.Y - (B.ArmA + B.ArmB) * .93f, -16, 12);

        /// <summary>Armed, it hangs by the paw that is further away.</summary>
        void OnePaw(float[] b)
        {
            OnCable(2, 0, out b[Ch.GX], out b[Ch.GY]); b[Ch.GB] = 1; b[Ch.GR] = 0; b[Ch.LockF] = 0; _farBack = true; _handF = "fist";
        }

        void ClimbPose(float[] b)
        {
            float s = Sin(_phase * 6.2832f);
            if (_in.Wire)
            {   // up a steep cable, paw over paw
                float k = Math.Max(.7f, _in.Rise), yn = B.ShN.Y + 6 + 13 * s, yf = B.ShF.Y + 6 - 13 * s;
                b[Ch.HX] = yn / k; b[Ch.HY] = yn; b[Ch.GX] = yf / k; b[Ch.GY] = yf; b[Ch.HB] = b[Ch.GB] = -.8f; _handN = _handF = "fist"; _farBack = false; b[Ch.HR] = b[Ch.GR] = 0; b[Ch.WS] = 0;
                b[Ch.LookY] = b[Ch.Look2Y] = .9f; b[Ch.LookX] = .5f; b[Ch.Jaw] = 5;
                return;
            }
            PawN(b, 33, -4 + 15 * s, -.8f); PawF(b, 29, 2 - 15 * s, -.8f); _handN = _handF = "open"; _farBack = false; b[Ch.HR] = b[Ch.GR] = 0; b[Ch.LookY] = .9f; b[Ch.LookX] = .5f; b[Ch.Look2Y] = .9f; b[Ch.Jaw] = 4; b[Ch.WS] = 0;
        }

        void DigPose(float[] b)
        {
            float s = Sin(_phase * 6.2832f * 1.0f);
            b[Ch.WS] = _g != null ? 1 : 0; b[Ch.LockN] = b[Ch.LockF] = 1; _farBack = false;
            Put(b, 15 + 9 * s, -10 + 4 * s, 0, -12 + 26 * s); b[Ch.HeadR] = 6; b[Ch.Lid] = .4f; b[Ch.Jaw] = 5; b[Ch.LookX] = 1; b[Ch.BrowR] = -7;
        }

        void DancePose(float[] b)
        {
            float w = _t * 7.2f, s = Sin(w), c = Math.Abs(Cos(w));
            _eye = "joy"; b[Ch.Jaw] = 12 + 9 * Math.Abs(Sin(w * .5f)); b[Ch.Lean] = 9 * Sin(w * .5f); b[Ch.HeadR] = 9 * s; b[Ch.HipY] = -4 + 7 * c; b[Ch.HipX] = 4 * Sin(w * .5f);
            b[Ch.NY] = 8 * Math.Max(0, Sin(w * .5f)); b[Ch.FY] = 8 * Math.Max(0, -Sin(w * .5f)); b[Ch.NX] = 4 * Sin(w * .5f); b[Ch.FX] = 4 * Sin(w * .5f);
            PawN(b, -19 + 5 * Sin(w * .5f), 23 + 9 * s, .6f); PawF(b, 29 + 5 * Sin(w * .5f), 20 - 9 * s, -.6f); _handN = _handF = "open"; _farBack = true; b[Ch.HR] = b[Ch.GR] = 0; _tailWag = 1;
            if (_who == Kopusha || _who == Bur || _who == Hvost) _handN = _handF = "fist";
        }

        /// <summary>Nothing left to lose: looks up at its own zero, then raises its hat to the public.</summary>
        void ByePose(float[] b)
        {
            float t = _bodyT, see = Bump(0, .1f, .36f, .5f, t), reach = Step(.38f, .56f, t), lift = Step(.58f, .82f, t);
            b[Ch.Lean] = 5 * see - 4 * reach + 2 * Sin(t * 7) * reach; b[Ch.HipY] = -2.5f * reach; b[Ch.HeadR] = 16 * see - 5 * lift;
            b[Ch.Lid] = see > .3f ? 1.2f : .5f; b[Ch.LookX] = b[Ch.Look2X] = .3f + .4f * reach; b[Ch.LookY] = b[Ch.Look2Y] = see; b[Ch.BrowY] = 3 * see; b[Ch.BrowR] = 11; b[Ch.Jaw] = 13 * see + 5 * lift;
            b[Ch.HatY] = 15 * lift; b[Ch.HatR] = 16 * lift;
            var hat = B.Neck + (B.Hat + new V2(15, 3 + b[Ch.HatY]) - B.Neck).Rot(b[Ch.HeadR]) - B.ShN; // the front of the brim
            PawN(b, Lerp(5, hat.X, reach), Lerp(-28, hat.Y, reach), -.8f); _handN = reach > .8f ? "fist" : "open"; b[Ch.HR] = 0;
            PawF(b, 7, -26);
        }

        // ---------------- on top of every pose ----------------

        float _hang, _waver;
        float _kick, _kickV, _kickR, _kickRV, _shove, _shoveV, _sq, _sqV, _blink, _spin, _lookX, _lookY, _lookW, _roll, _rollV;

        void Overlays(float dt)
        {
            Spring(ref _kick, ref _kickV, 0, 5.2f, .55f, dt); Spring(ref _kickR, ref _kickRV, 0, 4.4f, .5f, dt); Spring(ref _shove, ref _shoveV, 0, 2.6f, .5f, dt); Spring(ref _sq, ref _sqV, 0, 3.6f, .32f, dt);
            _shove = Clamp(_shove, -26, 26); _sq = Clamp(_sq, -.42f, .4f); _kick = Clamp(_kick, -6, 24); _kickR = Clamp(_kickR, -16, 46);
            _c[Ch.Lean] += _shove; _c[Ch.HipX] -= _shove * .28f; _c[Ch.HeadR] -= _shove * .3f;

            // Eyes: blink now and then, follow whatever flies by.
            _blink -= dt;
            if (_blink < .13f && _c[Ch.Lid] < 1.1f && !IsIron) _c[Ch.Lid] = 0;
            if (_blink < 0) _blink = 1.4f + (float)_rnd.NextDouble() * 3.6f;
            float k = 1 - (float)Math.Exp(-dt * 11);
            _lookX = Lerp(_lookX, _in.LookX, k); _lookY = Lerp(_lookY, _in.LookY, k); _lookW = Lerp(_lookW, _in.LookW, k);
            _c[Ch.LookX] = Lerp(_c[Ch.LookX], _lookX, _lookW); _c[Ch.LookY] = Lerp(_c[Ch.LookY], _lookY, _lookW);
            _c[Ch.Look2X] = Lerp(_c[Ch.Look2X], _lookX, _lookW * (_who == Nyuh ? .5f : 1)); _c[Ch.Look2Y] = Lerp(_c[Ch.Look2Y], _lookY, _lookW * (_who == Nyuh ? .5f : 1));
            _c[Ch.HeadR] += _lookY * _lookW * 13f;
            if (_lookW > .5f && _body == Body.Idle) _c[Ch.Lid] = Math.Max(_c[Ch.Lid], _who == Kopusha || _who == Hvost || _who == Bur ? .8f : 1.1f);

            Mouth(dt);
            if (IsIron) Engine(dt);

            // The whole figure: spins in the air, lies along the tunnel, squashes on landing.
            float target = 0;
            if (_legs == Legs.Tumble) { _spin += Clamp(-_vx * 1.25f, -520, 520) * dt; }
            else if (_legs == Legs.Dig) { _spin = Lerp(_spin, _in.DigAngle * .75f, 1 - (float)Math.Exp(-dt * 12)); }
            else
            {
                _spin -= 360f * (float)Math.Round(_spin / 360f);
                target = 0; Spring(ref _spin, ref _rollV, target, 3.4f, .8f, dt);
            }
            if (_legs == Legs.Tumble || _legs == Legs.Dig) _rollV = 0;
            // On a cable it wavers over its boots; under it, it swings from its paws.
            _hang = Lerp(_hang, _legs == Legs.Hang ? 1 : 0, 1 - (float)Math.Exp(-dt * 14)); _teeterT = _in.Wire && _in.Walking ? 0 : _teeterT + dt;
            _waver = Lerp(_waver, _in.Wire && _legs is Legs.Stand or Legs.Walk ? 1 : 0, 1 - (float)Math.Exp(-dt * 9));
            float lean = _waver * 3.4f * Balance + _hang * (_in.Walking ? 5.5f * Sin(_phase * 6.2832f) : 5f * Sin(_t * 2.7f + _who));
            RootR = _spin + lean;
            float air = _legs == Legs.Air || _legs == Legs.Tumble ? Clamp(Math.Abs(_vy) * .00016f, 0, .1f) : 0;
            RootSY = 1 + _sq + air; RootSX = 1 / (float)Math.Sqrt(Math.Max(.4f, RootSY));
            float at = (_hang * (_in.Over - 42) - _waver * 42), rad = lean * .017453f;      // turned round the cable, not round the belly
            RootX = Sin(rad) * at; RootY = (1 - Cos(rad)) * at + _hang * Drawn;
        }
    }
}
