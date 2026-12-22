using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Art from Kenney's CC0 packs (www.kenney.nl): block textures, particles, clouds and trees.
    /// Stored as PNG bytes in Resources/Kenney so they load readable without importer setup.
    /// </summary>
    public static class Kenney
    {
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> _spr = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Color32[]> _px = new Dictionary<string, Color32[]>();

        public static Texture2D Tex(string name)
        {
            if (_tex.TryGetValue(name, out var t)) return t;
            var a = Resources.Load<TextAsset>("Kenney/" + name);
            if (a != null)
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                if (!t.LoadImage(a.bytes, false)) t = null;
            }
            else Debug.LogWarning("[Krotoboom] Missing Kenney asset " + name);
            _tex[name] = t;
            return t;
        }

        /// <summary>A sprite of the image, <paramref name="units"/> world units wide.</summary>
        public static Sprite Sprite(string name, float units = 1f, float pivotY = 0.5f)
        {
            string key = name + "@" + units + "@" + pivotY;
            if (_spr.TryGetValue(key, out var s)) return s;
            var t = Tex(name);
            s = t == null ? Art.Soft : UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, pivotY), t.width / units, 0, SpriteMeshType.FullRect);
            _spr[key] = s;
            return s;
        }

        static Color32[] Pixels(string name, out int w, out int h)
        {
            var t = Tex(name);
            w = t != null ? t.width : 0; h = t != null ? t.height : 0;
            if (t == null) return null;
            if (!_px.TryGetValue(name, out var p)) { p = t.GetPixels32(0); _px[name] = p; }
            return p;
        }

        public static readonly string[] Smokes = { "fx_smoke_03", "fx_smoke_04", "fx_smoke_01", "fx_smoke_02", "fx_smoke_07" };
        public static Sprite SmokeSprite => Sprite(Smokes[Random.Range(0, Smokes.Length)]);
        public static Sprite FireSprite => Sprite(Random.value < 0.5f ? "fx_fire_01" : "fx_smoke_07");
        public static Sprite Flare => Sprite("fx_flare_01");
        public static Sprite Twinkle => Sprite("fx_star_04");

        /// <summary>
        /// A material's texture source (a 220 x 70 Kenney element, long axis horizontal), plus a tint.
        /// Returns false for materials that keep the procedural look (straw, stairs).
        /// </summary>
        public static bool BlockSource(byte mat, bool cracked, out Color32[] px, out int w, out int h, out Color tint)
        {
            string n; tint = Color.white;
            switch (mat)
            {
                case Mat.Wood: n = "wood"; tint = new Color(1.12f, 0.98f, 0.82f); break;
                case Mat.Concrete: n = "stone"; tint = new Color(1.08f, 1.02f, 0.9f); break;
                case Mat.RConcrete: n = "stone"; tint = new Color(0.8f, 0.8f, 0.84f); break;
                case Mat.Brick: n = "stone"; tint = new Color(1.4f, 0.62f, 0.42f); break;
                case Mat.Steel: n = "metal"; tint = new Color(0.72f, 0.9f, 1.2f); break;
                case Mat.Glass: n = "glass"; break;
                default: px = null; w = h = 0; return false;
            }
            px = Pixels("block_" + n + (cracked ? "_cracked" : ""), out w, out h);
            return px != null;
        }
    }
}
