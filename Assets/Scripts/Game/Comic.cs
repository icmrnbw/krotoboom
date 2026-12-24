using System;
using System.Collections.Generic;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>One picture of an atlas: where it is and how big it is around its pivot.</summary>
    public sealed class Spr
    {
        public string Name;
        public Texture2D Tex;
        public float X0, Y0, X1, Y1;            // the rectangle around the pivot, in the picture's own units
        public float U0, V0, U1, V1;
        public float Ppu;
        public Rect Rect; public Vector2 Pivot; public Vector4 Border;   // pixels
        Sprite _sprite;

        public float W => X1 - X0;
        public float H => Y1 - Y0;

        /// <summary>The same picture as a Unity sprite, for the interface.</summary>
        public Sprite Sprite => _sprite != null ? _sprite
            : _sprite = UnityEngine.Sprite.Create(Tex, Rect, new Vector2(Pivot.x / Rect.width, Pivot.y / Rect.height), Ppu, 0, SpriteMeshType.FullRect, Border);
    }

    /// <summary>
    /// The pictures, materials, fonts and colours of the game. Everything drawn comes from Resources/Comic,
    /// which Tools/art renders.
    /// </summary>
    public static class Comic
    {
        [Serializable] sealed class SpriteData { public string n; public int x, y, w, h; public float px, py, ppu; public float[] b; }
        [Serializable] sealed class AtlasData { public string name; public SpriteData[] sprites; }
        [Serializable] sealed class Manifest { public AtlasData[] atlases; }

        static Dictionary<string, Spr> _sprites;
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        static Font _bold, _black;

        // ---------------- colours ----------------

        public static readonly Color Ink = Hex("0d0b0c"), Bone = Hex("ecd9ae"), Cream = Hex("f4e6c4"), Yellow = Hex("ffd16e"), Red = Hex("d2342a"), Blue = Hex("2b74c4"),
            Orange = Hex("f0972e"), Fire = Hex("fbe08a"), Acid = Hex("9fd83c"), Mud = Hex("6b5a49"), Water = Hex("1d1718");
        public static Color Team(int t) => t == 0 ? Red : Blue;

        public static Color Hex(string s)
        {
            int v = Convert.ToInt32(s, 16);
            return s.Length == 8 ? new Color32((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v) : new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        }
        public static Color A(Color c, float a) { c.a = a; return c; }

        // ---------------- pictures ----------------

        /// <summary>The used part of the skylines and of the airship: they lie in the corner of the next power of two, or a phone could not keep them packed.</summary>
        public const float BandV = 672f / 1024, ShipU = 920f / 1024, ShipV = 360f / 512;

        static void Load()
        {
            _sprites = new Dictionary<string, Spr>();
            var man = JsonUtility.FromJson<Manifest>(Resources.Load<TextAsset>("Comic/atlas").text);
            foreach (var a in man.atlases)
            {
                var tex = Tex(a.name);
                if (tex == null) continue;
                float w = tex.width, h = tex.height;
                foreach (var s in a.sprites)
                    _sprites[s.n] = new Spr
                    {
                        Name = s.n, Tex = tex, Ppu = s.ppu, Rect = new Rect(s.x, s.y, s.w, s.h), Pivot = new Vector2(s.px, s.py),
                        X0 = -s.px / s.ppu, Y0 = -s.py / s.ppu, X1 = (s.w - s.px) / s.ppu, Y1 = (s.h - s.py) / s.ppu,
                        U0 = s.x / w, V0 = s.y / h, U1 = (s.x + s.w) / w, V1 = (s.y + s.h) / h,
                        Border = s.b != null && s.b.Length == 4 ? new Vector4(s.b[0], s.b[1], s.b[2], s.b[3]) : Vector4.zero,
                    };
            }
        }

        public static bool Has(string name) { if (_sprites == null) Load(); return _sprites.ContainsKey(name); }

        public static Spr Get(string name)
        {
            if (_sprites == null) Load();
            if (_sprites.TryGetValue(name, out var s)) return s;
            Debug.LogWarning("[Krotoboom] no picture " + name);
            return _sprites[name] = _sprites["white"];
        }

        /// <summary>Numbered pictures: boom0, boom1, ...</summary>
        public static Spr[] Set(string name, int count)
        {
            var r = new Spr[count];
            for (int i = 0; i < count; i++) r[i] = Get(name + i);
            return r;
        }

        public static Texture2D Tex(string name)
        {
            if (!_tex.TryGetValue(name, out var t)) _tex[name] = t = Resources.Load<Texture2D>("Comic/" + name);
            return t;
        }

        // ---------------- materials ----------------

        static Shader Shader(string name) => Resources.Load<Shader>("Shaders/" + name);

        /// <summary>A new material of one of our shaders.</summary>
        public static Material NewMaterial(string shader) => new Material(Shader(shader)) { hideFlags = HideFlags.DontSave };

        /// <summary>The shared material that draws one atlas or picture.</summary>
        public static Material Mat(string texture)
        {
            if (_mats.TryGetValue(texture, out var m) && m != null) return m;
            m = NewMaterial("ComicSprite");
            m.mainTexture = Tex(texture);
            return _mats[texture] = m;
        }

        // ---------------- fonts ----------------

        public static Font Bold => _bold != null ? _bold : _bold = Resources.Load<Font>("Fonts/Rubik-Bold");
        public static Font Black => _black != null ? _black : _black = Resources.Load<Font>("Fonts/Rubik-Black");
    }

    /// <summary>What is drawn over what.</summary>
    public static class Order
    {
        public const int Sky = -100, City0 = -96, Smoke = -95, Airship = -94, City1 = -93, Front = -92, Specks = -91,
            Cave = -14, Shade = -12, Posts = -10, ThingsBack = -9, PropsBack = -8, Stairs = -6, Grass = -1, Ground = 0, Walls = 2, Beams = 3, Things = 4, Foam = 5, PropsFront = 6,
            Moles = 10, Active = 18, Shots = 20, FxBack = 24, FxMid = 30, Water = 34, FxFront = 36, Marks = 38, Rain = 40, Night = 50, FxTop = 54, Fog = 56, Words = 60, Flash = 70;
    }
}
