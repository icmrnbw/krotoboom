using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>What somebody has in mind: the first picture of the cloud is about it, the others are whatever comes next.</summary>
    public enum Mood { Chat, Hurt, Burnt, Eaten, Grief, Gloat, Dark, Iron, Oil }

    /// <summary>
    /// The moles talk like the people in The Sims: a cloud of torn paper jumps out of somebody's mouth, two or three grim little pictures
    /// pop up in it one after another, and each of them is a grumble. Who talks, when and at whom is decided in GameManager.Talk.cs.
    /// </summary>
    public sealed class Talk
    {
        /// <summary>The names of the pictures, talk_... in the atlas.</summary>
        public static readonly string[] Pictures =
        {
            "rad", "bones", "ak", "boom", "bomb", "knife", "grave", "fist", "bolt", "poison", "coffin", "grenade", "flame", "mush", "grin",
            "axe", "bullet", "rocket", "aim", "mask", "bio", "tank", "clock", "saw", "swear", "bat", "acid", "robot", "dark",
        };
        static readonly Dictionary<Mood, string[]> About = new Dictionary<Mood, string[]>
        {
            [Mood.Chat] = new string[0], [Mood.Hurt] = new[] { "swear", "fist", "swear", "knife" }, [Mood.Burnt] = new[] { "flame", "swear" }, [Mood.Eaten] = new[] { "acid", "mask", "poison" },
            [Mood.Grief] = new[] { "grave", "coffin", "bones" }, [Mood.Gloat] = new[] { "grin", "aim", "grin", "coffin" }, [Mood.Dark] = new[] { "dark", "rad", "mush" }, [Mood.Iron] = new[] { "robot" },
            [Mood.Oil] = new[] { "flame", "boom" },
        };

        /// <summary>
        /// The pictures come from a shuffled pack: none comes back before all the others have been shown, so every cloud is a new one.
        /// </summary>
        public sealed class Deck
        {
            readonly System.Random _r; readonly List<int> _left = new List<int>(); readonly int[] _last = { -1, -1, -1 };
            readonly Dictionary<Mood, int> _turn = new Dictionary<Mood, int>();
            public Deck(int seed) { _r = new System.Random(seed); }

            /// <summary>Two or three different pictures, indices into Pictures.</summary>
            public int[] Draw(int n, Mood mood = Mood.Chat)
            {
                var to = new int[n]; int at = 0; var about = About[mood];
                if (about.Length > 0)
                {
                    if (!_turn.TryGetValue(mood, out int k)) k = _r.Next(about.Length);
                    _turn[mood] = k + 1; to[at++] = System.Array.IndexOf(Pictures, about[k % about.Length]); _left.Remove(to[0]);
                }
                while (at < n)
                {
                    if (_left.Count == 0) Shuffle(to, at);
                    to[at++] = _left[_left.Count - 1]; _left.RemoveAt(_left.Count - 1);
                }
                for (int i = 0; i < 3; i++) _last[i] = i < n ? to[i] : -1;
                return to;
            }

            /// <summary>All but those of the last cloud and of the one that is being filled.</summary>
            void Shuffle(int[] to, int at)
            {
                for (int i = 0; i < Pictures.Length; i++) if (System.Array.IndexOf(_last, i) < 0 && System.Array.IndexOf(to, i, 0, at) < 0) _left.Add(i);
                for (int i = _left.Count - 1; i > 0; i--) { int j = _r.Next(i + 1); (_left[i], _left[j]) = (_left[j], _left[i]); }
            }
        }

        /// <summary>One cloud.</summary>
        public sealed class Line
        {
            public MoleView V; public int Who = -1, Side, N; public bool Loud; public Mood Mood;
            public readonly Spr[] Pics = new Spr[3];
            public float T;                 // seconds since it jumped out
            internal int Said; internal Vector2 Tip; internal float Shut = 1e9f;
            float Gap => Loud ? .29f : .43f;
            public float At(int word) => .17f + word * Gap;
            public float End => Mathf.Min(Shut, At(N) + (Loud ? 1.35f : 1.7f));
        }

        const float Pop = .27f, Fade = .18f, Step = 40;     // Step: from picture to picture, as in Tools/art/talk.py
        static Vector2 Middle(int n) => new Vector2(n * Step * .5f + 1, 71);

        readonly SpriteMesh _mesh; readonly Deck _deck; readonly Dictionary<string, Spr> _spr = new Dictionary<string, Spr>();
        public readonly List<Line> Lines = new List<Line>();
        /// <summary>How many clouds there have been so far, by what they were about.</summary>
        public readonly int[] Count = new int[System.Enum.GetValues(typeof(Mood)).Length];
        /// <summary>On the title screen: they mumble quietly, from nowhere in particular.</summary>
        public bool OnStage;
        bool _drawn;

        public Talk(Transform parent, int order, int seed) { _mesh = new SpriteMesh("Talk", parent, Comic.Mat("talk"), order); _deck = new Deck(seed); }
        public void Destroy() => _mesh.Destroy();
        public void Clear() { Lines.Clear(); }

        Spr Get(string name) => _spr.TryGetValue(name, out var s) ? s : _spr[name] = Comic.Get(name);

        /// <summary>Where the tail of the cloud points: just off the mouth, seen from the feet.</summary>
        public static Vector2 Mouth(MoleView v, int side)
        {
            var m = v.Rig.B.Mouth; if (m.X < 5) m = new V2(33, 54);
            return new Vector2(side * (m.X + 8) * v.Unit, (m.Y + 13) * v.Unit);
        }

        /// <summary>The place a cloud takes up when its tail points at the tip.</summary>
        public static Rect Area(Vector2 tip, int side, int n, float k)
        {
            float back = 22 * k, front = (n * Step + 26) * k;
            return new Rect(side > 0 ? tip.x - back : tip.x - front, tip.y, back + front, 120 * k);
        }

        public Line Of(MoleView v) { foreach (var l in Lines) if (l.V == v) return l; return null; }

        /// <summary>Somebody opens his mouth.</summary>
        public Line Begin(MoleView v, int side, int n, Mood mood, bool loud, bool heard)
        {
            var l = new Line { V = v, Side = side, N = n, Loud = loud, Mood = mood }; Count[(int)mood]++;
            var p = _deck.Draw(n, mood);
            for (int i = 0; i < n; i++) l.Pics[i] = Get("talk_" + Pictures[p[i]]);
            Lines.Add(l); v.Rig.Speak(l.At(n) + .5f);
            if (heard) Play("cloud", v.Middle, .35f, .1f, 1);
            return l;
        }

        /// <summary>He has other worries now, or somebody wants a clear view.</summary>
        public void Hush(Line l) { if (l.T < l.End) { l.Shut = l.T; l.V.Rig.Speak(0); } }

        /// <summary>Overshoots a little and comes back to 1.</summary>
        static float Over(float u) { if (u <= 0) return 0; if (u >= 1) return 1; u -= 1; return 1 + 3.3f * u * u * u + 2.3f * u * u; }

        /// <param name="k">World pixels per pixel of the cloud: they are as big on the screen from near and from afar.</param>
        public void Update(float dt, float k, bool heard)
        {
            if (Lines.Count == 0) { if (_drawn) { _mesh.Clear(); _mesh.Flush(); _drawn = false; } return; }
            _mesh.Clear(); _drawn = true;
            for (int i = Lines.Count - 1; i >= 0; i--)
            {
                var l = Lines[i]; bool first = l.T == 0;
                l.T += dt;
                if (l.T > l.End + Fade) { Lines.RemoveAt(i); continue; }
                if (l.Said < l.N && l.T >= l.At(l.Said) && l.T < l.End) { l.Said++; Word(l, heard); }
                var m = l.V.Rig.B.Mouth; if (m.X < 5) m = new V2(33, 54);
                var tip = l.V.At(m.X + 8, m.Y + 13);
                l.Tip = first ? tip : Vector2.Lerp(l.Tip, tip, 1 - Mathf.Exp(-dt * 14));
                float gone = Mathf.Clamp01((l.T - l.End) / Fade), s = k * Over(l.T / Pop) * (1 - gone) * (1 - gone), tilt = l.Side * ((Mathf.Clamp01(l.T / Pop) - 1) * 18 - gone * 14) + 1.1f * Mathf.Sin(l.T * 2.3f);
                float x = l.Tip.x, y = l.Tip.y;
                if (l.Loud && l.T < .55f) { float q = (1 - l.T / .55f) * 3.2f * k; x += Mathf.Sin(l.T * 87) * q; y += Mathf.Cos(l.T * 71) * q; }
                _mesh.Add(Get(l.Loud ? l.N == 2 ? "yell2" : "yell3" : l.N == 2 ? "say2" : "say3"), M2.At(x, y, tilt, s * l.Side, s), SpriteMesh.White);
                var page = M2.At(x, y, tilt, s, s); var mid = Middle(l.N);
                for (int p = 0; p < l.Said; p++)
                {
                    float t = l.T - l.At(p), q = Over(t / .22f), swing = 13 * Mathf.Exp(-t * 5) * Mathf.Cos(t * 17) * (p % 2 == 0 ? 1 : -1) + 2.2f * Mathf.Sin(l.T * 2.9f + p * 2.1f);
                    _mesh.Add(l.Pics[p], page * M2.At(l.Side * mid.x + (p - (l.N - 1) * .5f) * Step, mid.y + 1.2f * Mathf.Sin(l.T * 3.4f + p * 1.7f), swing, q, q), SpriteMesh.White);
                }
            }
            _mesh.Flush();
        }

        // Everybody has a throat of his own.
        static readonly (string say, string shout, float pitch)[] Throats =
        {
            ("talk_high", "shout_high", 1.06f), ("talk_mid", "shout_mid", 1), ("talk_low", "shout_low", .94f), ("talk_high", "shout_high", .9f), ("talk_mid", "shout_mid", .88f), ("talk_low", "shout_low", 1.1f),
        };

        void Word(Line l, bool heard)
        {
            l.V.Rig.Say(l.Loud ? 1.4f : 1);
            if (!heard) return;
            if (l.V.Rig.IsIron) { Play("blip", l.Tip, l.Loud ? .5f : .32f, .12f, l.Loud ? 1.15f : 1); return; }
            int who = System.Array.IndexOf(MoleRig.Names, l.V.Who); var (say, shout, pitch) = Throats[Mathf.Max(0, who)];
            Play(l.Loud ? shout : say, l.Tip, l.Loud ? .62f : .42f, .07f, pitch);
        }

        void Play(string name, Vector2 at, float vol, float jitter, float pitch)
        {
            if (OnStage) Sound.Ui(name, vol * .5f, pitch * Random.Range(1 - jitter, 1 + jitter)); else Sound.At(name, at, vol, jitter, 0, pitch);
        }
    }
}
