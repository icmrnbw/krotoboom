using System;
using System.Collections.Generic;
using System.Globalization;

namespace Krotoboom.Core
{
    public struct V2
    {
        public float X, Y;
        public V2(float x, float y) { X = x; Y = y; }
        public static V2 operator +(V2 a, V2 b) => new V2(a.X + b.X, a.Y + b.Y);
        public static V2 operator -(V2 a, V2 b) => new V2(a.X - b.X, a.Y - b.Y);
        public static V2 operator *(V2 a, float k) => new V2(a.X * k, a.Y * k);
        public float Len => (float)Math.Sqrt(X * X + Y * Y);
        /// <summary>Turned by an angle in degrees.</summary>
        public V2 Rot(float deg)
        {
            double r = deg * Math.PI / 180; float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            return new V2(X * c - Y * s, X * s + Y * c);
        }
        public static V2 Lerp(V2 a, V2 b, float k) => new V2(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k);
        public float Angle => (float)(Math.Atan2(Y, X) * 180 / Math.PI);
    }

    /// <summary>The joints of one character (Resources/Comic/cast.txt), in mole units: a mole is 100 units tall.</summary>
    public sealed class MoleBody
    {
        public string Name;
        public int Team;
        public float Size = 1f;
        readonly Dictionary<string, float[]> _v = new Dictionary<string, float[]>();

        public V2 Neck, ShN, ShF, HipN, HipF, Eye, EyeR, Eye2, Eye2R, Brow, Jaw, Hat, Mouth, Band, Pack, Hang, Patch;
        public float FootN, FootF, Pupil, ArmA, ArmB, LegA, LegB, ItemX, ItemY, ItemR;
        public bool HasEye2, HasItem, HasBand, HasPack, HasHang, HasPatch, HasTail;

        V2 P(string k) => _v.TryGetValue(k, out var a) ? new V2(a[0], a.Length > 1 ? a[1] : 0) : default;
        float F(string k, int i = 0) => _v.TryGetValue(k, out var a) && a.Length > i ? a[i] : 0;

        /// <summary>Lines "mole joint number number ...".</summary>
        public static Dictionary<string, MoleBody> Load(string text)
        {
            var all = new Dictionary<string, MoleBody>();
            foreach (var line in text.Split('\n'))
            {
                var w = line.Trim().Split(' ');
                if (w.Length < 3 || w[0] == "gear") continue;
                if (!all.TryGetValue(w[0], out var b)) all[w[0]] = b = new MoleBody { Name = w[0] };
                var n = new float[w.Length - 2];
                for (int i = 0; i < n.Length; i++) n[i] = float.Parse(w[i + 2], CultureInfo.InvariantCulture);
                b._v[w[1]] = n;
            }
            foreach (var b in all.Values) b.Bind();
            return all;
        }

        void Bind()
        {
            Team = (int)F("team"); Size = F("size");
            Neck = P("neck"); ShN = P("shN"); ShF = P("shF"); HipN = P("hipN"); HipF = P("hipF"); Eye = P("eye"); EyeR = P("eyeR"); Eye2 = P("eye2"); Eye2R = P("eye2R");
            Brow = P("brow"); Jaw = P("jaw"); Hat = P("hat"); Mouth = P("mouth"); Band = P("band"); Pack = P("pack"); Hang = P("hang"); Patch = P("patch");
            FootN = F("footN"); FootF = F("footF"); Pupil = F("pupil"); ArmA = F("arm"); ArmB = F("arm", 1); LegA = F("leg"); LegB = F("leg", 1);
            ItemX = F("item"); ItemY = F("item", 1); ItemR = F("item", 2);
            HasEye2 = _v.ContainsKey("eye2"); HasItem = _v.ContainsKey("item"); HasBand = _v.ContainsKey("band"); HasPack = _v.ContainsKey("pack");
            HasHang = _v.ContainsKey("hang"); HasPatch = _v.ContainsKey("patch"); HasTail = _v.ContainsKey("tail");
            if (!_v.ContainsKey("brow")) Brow = new V2(12, 82);
        }
    }

    /// <summary>A weapon as it lies in the paws: where to grip it, where the shot comes out.</summary>
    public sealed class Gear
    {
        public string Name, Load;           // Load: the projectile that sits in the muzzle until the shot
        public V2 Near, Far, Muzzle, LoadAt;

        public static Dictionary<string, Gear> Parse(string text)
        {
            var all = new Dictionary<string, Gear>();
            foreach (var line in text.Split('\n'))
            {
                var w = line.Trim().Split(' ');
                if (w.Length < 8 || w[0] != "gear") continue;
                float N(int i) => float.Parse(w[i], CultureInfo.InvariantCulture);
                var g = new Gear { Name = w[1], Near = new V2(N(2), N(3)), Far = new V2(N(4), N(5)), Muzzle = new V2(N(6), N(7)) };
                if (w.Length >= 11) { g.Load = w[8]; g.LoadAt = new V2(N(9), N(10)); }
                all[g.Name] = g;
            }
            return all;
        }
    }

    /// <summary>What the pictures of a mole are made of, from back to front.</summary>
    public enum Slot
    {
        Ribbon2, Ribbon, ArmF, HandFBack, Pack, Tail, LegF, BootF, LegN, BootN, Torso, Jaw, Eye2, Pupil2, Item, Ember, Head, Eye, Pupil, Patch, Brow, Hat, Collar, Hang,
        PropQ, HandF, Load, Weapon, PropP, ArmN, HandN, Glint, Count
    }

    public struct RigPart { public bool On; public string Sprite; public float X, Y, R, SX, SY; }

    /// <summary>A sleeve, a trouser leg or a ribbon: a picture bent along points.</summary>
    public sealed class RigStrip { public bool On; public string Sprite; public readonly V2[] P = new V2[12]; public int N; public float Width = 1f; }

    public enum RigCue { Puff, Ring, Snort, Glint, Step, Land, Spark, Match, Ouch, Flick, Catch, Crack, Hone, Shell, Bolt, Whoosh, Cough, Hop, Draw, Smoke, Clang, Whirr, Short, Beep, Steam, Grab }
    /// <summary>Something for the effects and the sound, at a point of the figure.</summary>
    public struct RigEvent { public RigCue Cue; public float X, Y, Power; }

    /// <summary>What the game tells the mole's body every frame. Angles in degrees, as if it looked to the right.</summary>
    public struct MoleInput
    {
        public float X, Y, VX, VY;              // world pixels
        public float Unit;                      // world pixels per mole unit
        public int Facing;
        public bool Grounded, Knocked, Climbing, Walking, Digging, Active, Aiming, Armed, Firing, InFire, InGas, Dance, Bye;
        public WeaponType Weapon;
        public float Aim, Charge, DigAngle;
        public float Wind;                      // -10..10, to the right of the world
        public float LookX, LookY, LookW;       // where something interesting is (unit vector) and how interesting
        public float Fear;                      // 0..1
        public float GroundN, GroundF;          // ground under each foot, mole units above the mole's own feet
        public bool Wire, Dangling;             // on a cable; hanging from it by the paws
        public float Rise, Over;                // how steeply the cable goes up to the front (its tangent), how far above the feet it is (mole units)
    }

    /// <summary>Pose channels. Paws and props live in the frame of the torso; the weapon hangs on the near shoulder.</summary>
    static class Ch
    {
        public const int HipX = 0, HipY = 1, Lean = 2, Breath = 3, HeadR = 4, HeadX = 5, HeadY = 6, Jaw = 7, Lid = 8, LookX = 9, LookY = 10, BrowY = 11, BrowR = 12,
            NX = 13, NY = 14, NR = 15, FX = 16, FY = 17, FR = 18,
            HX = 19, HY = 20, HR = 21, HB = 22, GX = 23, GY = 24, GR = 25, GB = 26,
            WX = 27, WY = 28, WR = 29, WS = 30, LockN = 31, LockF = 32,
            PX = 33, PY = 34, PR = 35, PS = 36, QX = 37, QY = 38, QR = 39, QS = 40, QF = 41,
            Out = 42, Glow = 43, Patch = 44, HatR = 45, HatY = 46, ItemR = 47, Glint = 48, GlintS = 49, Look2X = 50, Look2Y = 51, Count = 52;
    }

    /// <summary>
    /// A mole's body: takes what is going on in the game and works out where every cut-out part goes.
    /// Knows nothing about Unity, so it can be previewed and tested on its own.
    /// Figure space: x to the front of the mole, y up, origin between the feet, mole units.
    /// </summary>
    public sealed partial class MoleRig
    {
        public readonly MoleBody B;
        public readonly RigPart[] Parts = new RigPart[(int)Slot.Count];
        public readonly RigStrip[] Strips = new RigStrip[(int)Slot.Count];
        public readonly List<RigEvent> Events = new List<RigEvent>();
        /// <summary>Whole-figure transform: turn about the belly, stretch about the feet, offset.</summary>
        public float RootR, RootSX = 1, RootSY = 1, RootX, RootY;
        /// <summary>Smouldering tip in the figure and how bright it glows (0 = no tip).</summary>
        public V2 Tip; public float TipGlow;
        /// <summary>Where shots leave the weapon, and its angle.</summary>
        public V2 MuzzleAt; public float WeaponAngle;
        public bool WeaponOut => _c[Ch.WS] > 0.5f;

        readonly Dictionary<string, Gear> _gear;
        readonly Random _rnd;
        readonly float[] _c = new float[Ch.Count];      // the finished pose
        readonly float[] _a = new float[Ch.Count];      // legs and body
        readonly float[] _b = new float[Ch.Count];      // arms and head
        readonly float[] _fromA = new float[Ch.Count], _fromB = new float[Ch.Count], _lastA = new float[Ch.Count], _lastB = new float[Ch.Count];
        float _mixA = 1, _mixB = 1, _mixTimeA = .15f, _mixTimeB = .2f;
        float _t;                                       // own clock

        // Things a pose decides at once, without blending.
        string _handN = "fist", _handF = "fist", _p, _q, _eye;
        int _pAt, _qAt;                                 // 0 = in the torso frame, 1 = near paw, 2 = far paw
        bool _farBack;                                  // the far paw is behind the body
        string _weaponName; Gear _g;
        bool _loaded = true;

        public MoleRig(MoleBody body, Dictionary<string, Gear> gear, int seed)
        {
            B = body; _gear = gear; _rnd = new Random(seed);
            for (int i = 0; i < Strips.Length; i++) Strips[i] = new RigStrip();
            _t = (float)_rnd.NextDouble() * 10f;
            _who = body.Name.StartsWith("iron", StringComparison.Ordinal) ? Iron : Array.IndexOf(Names, body.Name);
            _idleT = -(float)_rnd.NextDouble() * 3f;
            _blink = 1f + (float)_rnd.NextDouble() * 3f;
            for (int i = 0; i < _rib.Length; i++) { _rib[i] = _ribPrev[i] = B.Band + new V2(-i * 6f, -i); _rib2[i] = _rib2Prev[i] = B.Band + new V2(-i * 3f, -i * 5f); }
            _c[Ch.Lid] = 1;
        }

        public static readonly string[] Names = { "nyuh", "kopusha", "bur", "lopuh", "yamka", "hvost" };
        public const int Nyuh = 0, Kopusha = 1, Bur = 2, Lopuh = 3, Yamka = 4, Hvost = 5;
        readonly int _who;

        // ---------------- little maths ----------------

        internal static float Clamp01(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        internal static float Clamp(float x, float a, float b) => x < a ? a : x > b ? b : x;
        internal static float Smooth(float x) { x = Clamp01(x); return x * x * (3 - 2 * x); }
        internal static float Step(float a, float b, float x) => Smooth((x - a) / (b - a));
        /// <summary>Up between a and b, down between c and d.</summary>
        internal static float Bump(float a, float b, float c, float d, float x) => Step(a, b, x) * (1 - Step(c, d, x));
        internal static float Lerp(float a, float b, float k) => a + (b - a) * k;
        internal static float Sin(float x) => (float)Math.Sin(x);
        internal static float Cos(float x) => (float)Math.Cos(x);
        /// <summary>Keys "time value time value ..." with eased moves between them.</summary>
        internal static float Key(float t, float[] k)
        {
            if (t <= k[0]) return k[1];
            for (int i = 2; i < k.Length; i += 2)
                if (t < k[i]) return Lerp(k[i - 1], k[i + 1], Smooth((t - k[i - 2]) / (k[i] - k[i - 2])));
            return k[k.Length - 1];
        }
        /// <summary>Keys "time station time station ...": eased moves from station to station.</summary>
        internal static V2 Path(float t, float[] k, V2[] st)
        {
            if (t <= k[0]) return st[(int)k[1]];
            for (int i = 2; i < k.Length; i += 2)
                if (t < k[i]) return V2.Lerp(st[(int)k[i - 1]], st[(int)k[i + 1]], Smooth((t - k[i - 2]) / (k[i] - k[i - 2])));
            return st[(int)k[k.Length - 1]];
        }
        /// <summary>Restless noise around zero.</summary>
        float Jitter(float speed, float seed) => Sin(_t * speed + seed) * .5f + Sin(_t * speed * 1.7f + seed * 2.3f) * .3f + Sin(_t * speed * 3.1f + seed * .7f) * .2f;
        internal static void Spring(ref float x, ref float v, float target, float freq, float damp, float dt)
        {
            float w = freq * 6.2832f;
            // implicit step: stable for any frame time
            float f = 1 + 2 * dt * damp * w, oo = w * w, hoo = dt * oo, hhoo = dt * hoo, inv = 1f / (f + hhoo);
            float nx = (f * x + dt * v + hhoo * target) * inv;
            v = (v + hoo * (target - x)) * inv; x = nx;
        }
        bool Crossed(float before, float now, float at) => before < at && now >= at;
        void Cue(RigCue c, V2 at, float power = 1f) => Events.Add(new RigEvent { Cue = c, X = at.X, Y = at.Y, Power = power });

        // ---------------- the frame ----------------

        MoleInput _in;
        /// <summary>On a cable: steps sound different there.</summary>
        public bool OnWire => _in.Wire;
        float _vx, _vy, _lastVX, _lastVY;           // mole units per second, to the front
        float _ax, _ay;

        public void Update(float dt, in MoleInput input)
        {
            dt = Math.Min(dt, .05f);
            if (dt <= 0) return;
            _in = input;
            _t += dt; BootT += dt;
            float u = Math.Max(.01f, input.Unit);
            float vx = input.VX * input.Facing / u, vy = input.VY / u;
            // Turning round must not look like a push.
            if (input.Facing != _facing) { _facing = input.Facing; _lastVX = vx; FlipRibbons(); }
            _ax = Clamp((vx - _lastVX) / dt, -6000, 6000); _ay = Clamp((vy - _lastVY) / dt, -9000, 9000);
            _lastVX = _vx = vx; _lastVY = _vy = vy;

            StepLegs(dt);
            StepBody(dt);
            // Fade from the last pose into the new one.
            Mix(_a, _fromA, _lastA, ref _mixA, _mixTimeA, dt);
            Mix(_b, _fromB, _lastB, ref _mixB, _mixTimeB, dt);
            Combine();
            Overlays(dt);
            Solve();
            StepSprings(dt);
            Attach();
        }
        int _facing = 1;

        static void Mix(float[] now, float[] from, float[] last, ref float mix, float time, float dt)
        {
            if (mix < 1)
            {
                mix = Math.Min(1, mix + dt / time);
                float k = Smooth(mix);
                for (int i = 0; i < now.Length; i++) now[i] = Lerp(from[i], now[i], k);
            }
            Array.Copy(now, last, now.Length);
        }

        void FadeA(float time) { Array.Copy(_lastA, _fromA, _lastA.Length); _mixA = 0; _mixTimeA = time; }
        void FadeB(float time) { Array.Copy(_lastB, _fromB, _lastB.Length); _mixB = 0; _mixTimeB = time; }

        /// <summary>Legs and upper body together: offsets add up, the rest belongs to the upper body.</summary>
        void Combine()
        {
            Array.Copy(_b, _c, _b.Length);
            for (int i = 0; i <= Ch.Lean; i++) _c[i] = _a[i] + _b[i];
            _c[Ch.HeadR] = _b[Ch.HeadR] + _a[Ch.HeadR];
            _c[Ch.HeadX] = _b[Ch.HeadX] + _a[Ch.HeadX];
            _c[Ch.HeadY] = _b[Ch.HeadY] + _a[Ch.HeadY];
            float still = 1 - _walk;
            for (int i = Ch.NX; i <= Ch.FR; i++) _c[i] = _a[i] + _b[i] * still;
            // Free paws swing with the walk.
            _c[Ch.HX] += _a[Ch.HX]; _c[Ch.HY] += _a[Ch.HY]; _c[Ch.GX] += _a[Ch.GX]; _c[Ch.GY] += _a[Ch.GY];
            _c[Ch.WY] += _a[Ch.WY]; _c[Ch.WR] += _a[Ch.WR];
        }

        // ---------------- from the pose to the pictures ----------------

        V2 _hip; float _lean;
        V2 T(V2 p) => _hip + new V2((p.X) * _torsoSX, (p.Y - 18f) * _torsoSY).Rot(_lean);
        V2 _neck; float _headR;
        V2 Hd(V2 p) => _neck + (p - B.Neck).Rot(_headR);
        float _torsoSX = 1, _torsoSY = 1;

        void Part(Slot s, string sprite, V2 at, float r = 0, float sx = 1, float sy = 1)
        {
            ref var p = ref Parts[(int)s];
            p.On = sprite != null; p.Sprite = sprite; p.X = at.X; p.Y = at.Y; p.R = r; p.SX = sx; p.SY = sy;
        }
        void Off(Slot s) { Parts[(int)s].On = false; }

        V2 _handNAt, _handFAt; float _handNR, _handFR;

        void Solve()
        {
            var c = _c;
            _lean = c[Ch.Lean];
            _hip = IsIron ? new V2(c[Ch.HipX] * .5f, 18f + Clamp(c[Ch.HipY], -3, 8)) : new V2(c[Ch.HipX], 18f + c[Ch.HipY]);
            _torsoSY = 1 + c[Ch.Breath] + _jelly; _torsoSX = 1 - (c[Ch.Breath] * .4f + _jelly * .8f);
            _headR = _lean * .55f + c[Ch.HeadR];
            _neck = T(B.Neck) + new V2(c[Ch.HeadX], c[Ch.HeadY]);

            // legs
            if (IsIron) TubLegs();
            else
            {
                Leg(Slot.LegF, Slot.BootF, B.HipF, B.FootF, 1.2f, c[Ch.FX], c[Ch.FY], c[Ch.FR], _in.GroundF);
                Leg(Slot.LegN, Slot.BootN, B.HipN, B.FootN, 0, c[Ch.NX], c[Ch.NY], c[Ch.NR], _in.GroundN);
            }
            Part(Slot.Torso, "torso", _hip, _lean, _torsoSX, _torsoSY);
            Part(Slot.Collar, "collar", _hip, _lean, _torsoSX, _torsoSY);

            // head
            float jaw = Clamp(c[Ch.Jaw], -2, 42);
            Part(Slot.Head, "head", _neck, _headR);
            Part(Slot.Jaw, "jaw", Hd(B.Jaw), _headR - jaw);
            Part(Slot.Hat, "hat", Hd(B.Hat + new V2(0, c[Ch.HatY] + Math.Max(0, _hatY))), _headR + c[Ch.HatR] + _hatR);
            string shape = _eye ?? (c[Ch.Lid] < .22f ? "shut" : c[Ch.Lid] < .72f ? "half" : c[Ch.Lid] > 1.08f ? "wide" : "open");
            bool ball = shape == "open" || shape == "half" || shape == "wide";
            EyeParts(Slot.Eye, Slot.Pupil, "eye_", shape, ball, B.Eye, B.EyeR, c[Ch.LookX], c[Ch.LookY], 1f);
            if (IsIron) { shape = LivingEye(shape); ball = shape == "open" || shape == "half" || shape == "wide"; }
            if (B.HasEye2) EyeParts(Slot.Eye2, Slot.Pupil2, "eye2_", shape, ball, B.Eye2, B.Eye2R, c[Ch.Look2X], c[Ch.Look2Y], .85f);
            Part(Slot.Brow, "brow", Hd(B.Brow + new V2(0, c[Ch.BrowY] + (shape == "wide" ? 1.5f : shape == "shut" ? -1f : 0))), _headR + c[Ch.BrowR]);
            if (B.HasPatch) Part(Slot.Patch, "patch", Hd(B.Patch + new V2(-2, 12) * c[Ch.Patch]), _headR + 28 * c[Ch.Patch]);

            // the weapon hangs on the near shoulder and points where it wants
            var shN = T(B.ShN); var shF = T(B.ShF);
            var g = _g;
            float ws = c[Ch.WS];
            WeaponAngle = c[Ch.WR] + _kickR;
            var w = shN + new V2(c[Ch.WX] - _kick, c[Ch.WY]).Rot(WeaponAngle);
            bool show = g != null && ws > .02f;
            if (show) Part(Slot.Weapon, g.Name, w, WeaponAngle, ws, ws); else Off(Slot.Weapon);
            if (show && g.Load != null && _loaded) Part(Slot.Load, g.Load, w + g.LoadAt.Rot(WeaponAngle) * ws, WeaponAngle, ws, ws); else Off(Slot.Load);
            MuzzleAt = show ? w + g.Muzzle.Rot(WeaponAngle) : shN + new V2(26, -10);

            // paws
            var hn = T(new V2(c[Ch.HX], c[Ch.HY])); var hf = T(new V2(c[Ch.GX], c[Ch.GY]));
            float ln = show ? Clamp01(c[Ch.LockN]) : 0, lf = show ? Clamp01(c[Ch.LockF]) : 0;
            if (g != null) { hn = V2.Lerp(hn, w + g.Near.Rot(WeaponAngle), ln); hf = V2.Lerp(hf, w + g.Far.Rot(WeaponAngle), lf); }
            if (_in.Grounded && !_in.Digging) { hn.Y = Math.Max(hn.Y, 6); hf.Y = Math.Max(hf.Y, 6); }   // never into the ground
            _handNR = Lerp(0, WeaponAngle + 20, ln); _handFR = Lerp(0, WeaponAngle + 32, lf);
            _handNAt = Limb(Slot.ArmN, "armN", shN, hn, B.ArmA, B.ArmB, Lerp(c[Ch.HB], -1, ln), out float an);
            _handFAt = Limb(Slot.ArmF, "armF", shF, hf, B.ArmA, B.ArmB, Lerp(c[Ch.GB], -1, lf), out float af);
            _handNR = Lerp(an + c[Ch.HR], _handNR, ln); _handFR = Lerp(af + c[Ch.GR], _handFR, lf);
            Part(Slot.HandN, Hand(_handN), _handNAt, _handNR);
            bool back = _farBack && lf < .5f;
            Part(back ? Slot.HandFBack : Slot.HandF, Hand(_handF), _handFAt, _handFR);
            Off(back ? Slot.HandF : Slot.HandFBack);

            Prop(Slot.PropP, _p, _pAt, c[Ch.PX], c[Ch.PY], c[Ch.PR], c[Ch.PS], 1);
            Prop(Slot.PropQ, _q, _qAt, c[Ch.QX], c[Ch.QY], c[Ch.QR], c[Ch.QS], c[Ch.QF]);
        }

        static string Hand(string s) => s == "open" ? "hand_open" : s == "point" ? "hand_point" : "hand_fist";

        void EyeParts(Slot eye, Slot pup, string prefix, string shape, bool ball, V2 at, V2 r, float lx, float ly, float k)
        {
            Part(eye, EyeName(prefix, shape), Hd(at), _headR);
            if (!ball) { Off(pup); return; }
            float l = (float)Math.Sqrt(lx * lx + ly * ly);
            if (l > 1) { lx /= l; ly /= l; }
            float y = ly * .6f - (shape == "half" ? .3f : 0);
            if (shape == "half") y = Math.Min(y, -.12f);
            float p = shape == "wide" ? .8f : 1f;
            Part(pup, IsIron && pup == Slot.Pupil ? "spot" : "pupil", Hd(at + new V2(lx * r.X * .6f, y * r.Y)), _headR, k * p, k * p);
        }

        static string EyeName(string prefix, string shape)
        {
            bool one = prefix == "eye_";
            switch (shape)
            {
                case "open": return one ? "eye_open" : "eye2_open";
                case "half": return one ? "eye_half" : "eye2_half";
                case "wide": return one ? "eye_wide" : "eye2_wide";
                case "shut": return one ? "eye_shut" : "eye2_shut";
                case "joy": return one ? "eye_joy" : "eye2_joy";
                default: return one ? "eye_pain" : "eye2_pain";
            }
        }

        void Prop(Slot s, string name, int at, float x, float y, float r, float scale, float flip)
        {
            if (name == null || scale < .02f) { Off(s); return; }
            if (at == 0) { Part(s, name, T(new V2(x, y)), r, scale, scale * flip); return; }
            var h = at == 1 ? _handNAt : _handFAt;
            Part(s, name, h + new V2(x, y).Rot(r), r, scale, scale * flip);
        }

        void Leg(Slot leg, Slot boot, V2 hip, float foot, float lift, float dx, float dy, float rot, float ground)
        {
            var ankle = new V2(foot + dx, 9f + lift + dy + Clamp(ground, -9, 9));
            var h = T(new V2(hip.X, hip.Y + 3f));
            var end = Limb(leg, "leg", h, ankle, B.LegA, B.LegB, 1, out _);
            // In the air a short leg pulls the boot along; on the ground the trouser simply stretches a little.
            if (!_in.Grounded || _in.Knocked) ankle = V2.Lerp(ankle, end, .75f);
            var st = Strips[(int)leg];
            st.P[st.N - 1] = ankle;
            Part(boot, "boot", ankle, rot);
        }

        /// <summary>Two bones from a towards b; the strip gets a rounded elbow. Returns where the paw really ends up.</summary>
        V2 Limb(Slot s, string sprite, V2 a, V2 b, float l1, float l2, float bend, out float endAngle)
        {
            var d = b - a; float D = Math.Max(.5f, d.Len), max = (l1 + l2) * .998f;
            if (D > max) { b = a + d * (max / D); d = b - a; D = max; }
            if (D < Math.Abs(l1 - l2) + 3f) D = Math.Abs(l1 - l2) + 3f;
            float x = (l1 * l1 - l2 * l2 + D * D) / (2 * D);
            float h = (float)Math.Sqrt(Math.Max(0, l1 * l1 - x * x));
            float dl = Math.Max(.001f, d.Len);
            var t = d * (1f / dl);
            var m = a + t * x + new V2(-t.Y, t.X) * (h * bend);
            var st = Strips[(int)s]; st.On = true; st.Sprite = sprite; st.Width = 1;
            // round corner
            var ma = a - m; var mb = b - m;
            float la = Math.Max(.01f, ma.Len), lb = Math.Max(.01f, mb.Len);
            var p = m + ma * (Math.Min(9f, la * .62f) / la); var q = m + mb * (Math.Min(9f, lb * .62f) / lb);
            st.P[0] = a; int n = 1;
            for (int i = 0; i <= 6; i++)
            {
                float k = i / 6f;
                st.P[n++] = p * ((1 - k) * (1 - k)) + m * (2 * k * (1 - k)) + q * (k * k);
            }
            st.P[n++] = b; st.N = n;
            endAngle = (b - q).Angle;
            return b;
        }

        // ---------------- everything that dangles ----------------

        float _hatY, _hatV, _hatR, _hatRV, _hangR, _hangV, _packR, _packV, _jelly, _jellyV, _headVY, _lastHeadY, _lastHandR;
        readonly V2[] _rib = new V2[6], _ribPrev = new V2[6], _rib2 = new V2[6], _rib2Prev = new V2[6];

        void StepSprings(float dt)
        {
            // The hat lags behind the head and hops when the head stops.
            float headY = _neck.Y, hv = (headY - _lastHeadY) / dt + _vy, ha = Clamp((hv - _headVY) / dt, -5000, 5000);
            _lastHeadY = headY; _headVY = hv;
            _hatV += (-ha * .16f - _hatY * 420f - _hatV * 16f) * dt; _hatY += _hatV * dt;
            if (_hatY < 0) { _hatY = 0; _hatV = Math.Abs(_hatV) * .35f; }
            if (_hatY > 16) { _hatY = 16; _hatV = 0; }
            _hatRV += (-_ax * .05f - _hatR * 260f - _hatRV * 14f) * dt; _hatR = Clamp(_hatR + _hatRV * dt, -14, 14);
            // Chain, hook, fuse: a pendulum.
            _hangV += (-(_hangR - 0) * 90f - _ax * .55f - _hangV * 3.2f + _lean * 0f) * dt; _hangR = Clamp(_hangR + _hangV * dt, -70, 70);
            _packV += (-_packR * 300f - _ay * .10f - _ax * .06f - _packV * 12f) * dt; _packR = Clamp(_packR + _packV * dt, -22, 22);
            // Bellies wobble.
            float soft = _who == Hvost ? .000085f : _who == Bur ? .00005f : .00003f;
            _jellyV += (-_jelly * 520f - Clamp(_ay, -5000, 5000) * soft * 60f - _jellyV * 11f) * dt; _jelly = Clamp(_jelly + _jellyV * dt, -.12f, .12f);

            if (B.HasBand)
            {
                var anchor = _who == Yamka ? T(B.Band) : Hd(B.Band + new V2(0, Math.Max(0, _hatY) * .5f));
                float len = _who == Yamka ? 8.4f : 6.4f;
                Ribbon(_rib, _ribPrev, anchor, len, dt, 0); Ribbon(_rib2, _rib2Prev, anchor, _who == Yamka ? 6f : 4.8f, dt, 1.7f);
            }
        }

        void Ribbon(V2[] p, V2[] prev, V2 anchor, float len, float dt, float phase)
        {
            // Air rushes past: wind plus the mole's own speed.
            float wx = _in.Wind * _in.Facing * 16f - _vx, wy = -_vy;
            float flutter = Sin(_t * 9f + phase) * 60f + Sin(_t * 5.3f + phase * 2) * 40f;
            var acc = new V2(Clamp(wx, -500, 500) * 5.5f - 130f, -520f + Clamp(wy, -500, 500) * 5f + flutter * (1.2f + Math.Abs(wx) * .02f));
            for (int i = 1; i < p.Length; i++)
            {
                var v = (p[i] - prev[i]) * .93f;
                prev[i] = p[i];
                p[i] = p[i] + v + acc * (dt * dt);
            }
            p[0] = prev[0] = anchor;
            for (int k = 0; k < 4; k++)
                for (int i = 1; i < p.Length; i++)
                {
                    var d = p[i] - p[i - 1]; float l = Math.Max(.01f, d.Len);
                    if (i == 1) p[1] = p[0] + d * (len / l);
                    else { var e = d * ((l - len) / l * .5f); p[i - 1] = p[i - 1] + e; p[i] = p[i] - e; }
                }
            p[0] = anchor;
            for (int i = 1; i < p.Length; i++)
            {
                var d = p[i] - p[i - 1]; float l = Math.Max(.01f, d.Len);
                p[i] = p[i - 1] + d * (len / l);
                // never in front of the face
                float lim = anchor.X + 1f - i * .8f;
                if (p[i].X > lim) p[i].X = lim;
            }
        }

        void FlipRibbons()
        {
            for (int i = 0; i < _rib.Length; i++) { _ribPrev[i] = _rib[i]; _rib2Prev[i] = _rib2[i]; }
        }

        /// <summary>Things that hang on the finished skeleton.</summary>
        void Attach()
        {
            if (B.HasPack) Part(Slot.Pack, "pack", T(B.Pack), _lean + _packR); else Off(Slot.Pack);
            if (IsIron) IronNose();
            else if (B.HasHang)
            {
                bool onHead = _who == Lopuh;
                Part(Slot.Hang, "hang", onHead ? Hd(B.Hang) : T(B.Hang), (onHead ? _headR * .4f : _lean * .3f) + _hangR);
            }
            else Off(Slot.Hang);
            if (B.HasBand) { RibbonStrip(Slot.Ribbon, _rib, _who == Yamka ? .8f : .82f); RibbonStrip(Slot.Ribbon2, _rib2, _who == Yamka ? .62f : .66f); }
            else { Strips[(int)Slot.Ribbon].On = Strips[(int)Slot.Ribbon2].On = false; }
            if (B.HasTail)
            {
                var st = Strips[(int)Slot.Tail]; st.On = true; st.Sprite = "tail"; st.Width = 1; st.N = 8;
                var at = T(new V2(-25, 17)); float a = 188 + _lean * .4f;
                float amp = 7 + _tailWag * 9;
                for (int i = 0; i < 8; i++)
                {
                    st.P[i] = at;
                    a += -9 + Sin(_t * (2.2f + _tailWag * 5) - i * .75f) * amp - Clamp(_vy * .02f, -8, 8);
                    at = at + new V2(5.6f, 0).Rot(a);
                }
            }

            // the roll-up or the cigar: between the teeth or in the paw
            TipGlow = 0;
            if (B.HasItem)
            {
                float o = Smooth(_c[Ch.Out]);
                var m = Hd(new V2(B.ItemX, B.ItemY)); float mr = _headR + B.ItemR + _c[Ch.ItemR] - Clamp(_c[Ch.Jaw], 0, 30) * .35f;
                float hr = 14 + _c[Ch.ItemR]; var h = _handNAt + new V2(-9, 1).Rot(hr);
                var at = V2.Lerp(m, h, o); float r = Lerp(mr, hr, o);
                Part(Slot.Item, "item", at, r);
                Tip = at + (_who == Nyuh ? new V2(37.6f, 7f) : new V2(32f, 0)).Rot(r);
                TipGlow = .35f + .65f * _c[Ch.Glow] + .12f * Sin(_t * 11f);
                float gs = (_who == Nyuh ? .62f : .5f) * (.55f + TipGlow * .8f);
                Part(Slot.Ember, "idle_ember", Tip, _t * 40f, gs, gs);
            }
            else { Off(Slot.Item); Off(Slot.Ember); }

            if (_c[Ch.GlintS] > .02f)
            {
                V2 at;
                if (_glintOnProp) at = _handNAt + new V2(Lerp(20, 41, _c[Ch.Glint]), -6).Rot(_c[Ch.PR]);
                else at = Hd(V2.Lerp(new V2(19, 59), new V2(38.5f, 59.5f), _c[Ch.Glint]));
                Part(Slot.Glint, "idle_glint", at, _t * 25f, _c[Ch.GlintS], _c[Ch.GlintS]);
            }
            else Off(Slot.Glint);
        }
        bool _glintOnProp;
        float _tailWag;

        static void RibbonShape(RigStrip st, V2[] p, float width)
        {
            st.On = true; st.Sprite = "ribbon"; st.Width = width; st.N = p.Length;
            for (int i = 0; i < p.Length; i++) st.P[i] = p[i];
        }
        void RibbonStrip(Slot s, V2[] p, float width) => RibbonShape(Strips[(int)s], p, width);
    }
}
