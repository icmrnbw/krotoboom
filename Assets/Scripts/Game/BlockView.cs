using Krotoboom.Core;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// A building block's sprite: its material texture in its own outline, with a dark edge, cracks
    /// that spread with damage and soot as it burns. Posts in depth are drawn darker, behind.
    /// </summary>
    public sealed class BlockView
    {
        readonly Block _b;
        readonly SpriteRenderer _sr, _shadow;
        const int Res = 2; // texture pixels per map pixel: crisp edges when zoomed in
        const float Pad = 2.6f; // the chunky ink outline reaches this far outside the collider
        readonly Texture2D _tex;
        readonly int _w, _h;
        readonly float _ox, _oy; // texture origin relative to the block centre
        readonly float _bx0, _by0, _bx1, _by1; // outline bounds (block space)
        readonly bool _rect;                    // a plain rectangle: drawn with a Kenney element texture
        int _dmgStep = -1, _charStep = -1;

        public BlockView(Block b, Transform parent)
        {
            _b = b;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var v in b.Verts)
            {
                minX = Mathf.Min(minX, v.x); minY = Mathf.Min(minY, v.y);
                maxX = Mathf.Max(maxX, v.x); maxY = Mathf.Max(maxY, v.y);
            }
            _bx0 = minX; _by0 = minY; _bx1 = maxX; _by1 = maxY;
            float area = 0;
            for (int i = 0; i < b.Verts.Length; i++) { var a = b.Verts[i]; var c = b.Verts[(i + 1) % b.Verts.Length]; area += a.x * c.y - c.x * a.y; }
            _rect = b.Verts.Length == 4 && !b.IsStairs && Mathf.Abs(area) * 0.5f > (maxX - minX) * (maxY - minY) * 0.97f;
            _ox = Mathf.Floor(minX) - 4; _oy = Mathf.Floor(minY) - 4;
            _w = (Mathf.CeilToInt(maxX - _ox) + 5) * Res; _h = (Mathf.CeilToInt(maxY - _oy) + 5) * Res;
            _tex = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var go = new GameObject("BlockView" + b.Id);
            go.transform.SetParent(parent, false);
            _sr = go.AddComponent<SpriteRenderer>();
            _sr.sortingOrder = b.Background ? -2 : 2;
            var pivot = new Vector2(-_ox * Res / _w, -_oy * Res / _h);
            _sr.sprite = Sprite.Create(_tex, new Rect(0, 0, _w, _h), pivot, Res, 0, SpriteMeshType.FullRect);
            if (!b.Background)
            {
                // A soft drop shadow gives the frame depth against the posts and the sky.
                var sh = new GameObject("Shadow");
                sh.transform.SetParent(go.transform, false);
                sh.transform.localPosition = new Vector3(3f, -3f, 0);
                _shadow = sh.AddComponent<SpriteRenderer>();
                _shadow.sprite = _sr.sprite;
                _shadow.color = new Color(0.05f, 0.04f, 0.08f, 0.28f);
                _shadow.sortingOrder = b.IsStairs ? -3 : 1;
            }
            Redraw();
            Update();
        }

        public float Left => _bx0; public float Right => _bx1; public float Top => _by1; public float Bottom => _by0;
        public Transform Root => _sr.transform;

        /// <summary>A cosmetic sprite riding on the block (furniture, lamps, flags): it moves and vanishes with it.</summary>
        public SpriteRenderer AddDecor(Sprite s, Vector2 local, int order, bool flip = false)
        {
            var go = new GameObject("Decor");
            go.transform.SetParent(_sr.transform, false);
            go.transform.localPosition = new Vector3(local.x, local.y, 0);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s; r.sortingOrder = order; r.flipX = flip;
            return r;
        }

        public void Update()
        {
            if (_b.Broken)
            {
                if (_sr != null && _sr.gameObject.activeSelf) _sr.gameObject.SetActive(false);
                return;
            }
            _sr.transform.position = new Vector3(_b.X, _b.Y, 0);
            _sr.transform.rotation = Quaternion.Euler(0, 0, _b.Angle * Mathf.Rad2Deg);
            // The shadow falls down-right in world space whatever the block's angle.
            if (_shadow != null) _shadow.transform.position = new Vector3(_b.X + 3f, _b.Y - 3f, 0);
            int d = (int)(_b.Damage01 * 5), c = (int)(_b.Charred * 5);
            if (d != _dmgStep || c != _charStep) Redraw();
        }

        static readonly Color32 Ink = new Color32(38, 24, 18, 255);

        void Redraw()
        {
            _dmgStep = (int)(_b.Damage01 * 5); _charStep = (int)(_b.Charred * 5);
            var px = new Color32[_w * _h];
            float dmg = _b.Damage01, ch = _b.Charred;
            Color32[] src = null; int sw = 0, sh = 0; Color tint = Color.white;
            bool kenney = _rect && Kenney.BlockSource(_b.Mat, dmg > 0.45f, out src, out sw, out sh, out tint);
            bool horiz = _bx1 - _bx0 >= _by1 - _by0;
            float len = horiz ? _bx1 - _bx0 : _by1 - _by0, thick = Mathf.Max(1f, horiz ? _by1 - _by0 : _bx1 - _bx0);
            float scale = sh / thick; // source pixels per map pixel
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    float lx = (x + 0.5f) / Res + _ox, ly = (y + 0.5f) / Res + _oy;
                    float d = Inside(lx, ly, out float nx, out float ny);
                    float cov = Mathf.Clamp01((d + Pad) * Res + 0.5f);
                    if (cov <= 0) continue;
                    Color32 col;
                    const float edge = 1.3f;
                    if (d < (kenney ? 0.6f : edge)) col = _b.Mat == Mat.Glass ? new Color32(40, 78, 100, 255) : Ink;
                    else if (kenney)
                    {
                        // 9-slice along the long axis: the ends keep their caps, the middle repeats.
                        float u = (horiz ? lx - _bx0 : _by1 - ly) * scale, v = (horiz ? ly - _by0 : lx - _bx0) * scale;
                        float lenS = len * scale, cap = sh * 0.5f;
                        float su;
                        if (u < cap || lenS <= sw) su = lenS <= sw ? (u < lenS * 0.5f ? u : sw - (lenS - u)) : u;
                        else if (lenS - u < cap) su = sw - (lenS - u);
                        else su = cap + Mathf.Repeat(u - cap, sw - 2 * cap);
                        int sx = Mathf.Clamp((int)su, 0, sw - 1), sy = Mathf.Clamp((int)v, 0, sh - 1);
                        col = src[sy * sw + sx];
                        if (col.a < 8) continue;
                        col = new Color32((byte)Mathf.Min(255, col.r * tint.r), (byte)Mathf.Min(255, col.g * tint.g), (byte)Mathf.Min(255, col.b * tint.b), col.a);
                        int tx = Mathf.FloorToInt(lx - _ox), ty = Mathf.FloorToInt(ly - _oy);
                        // Cracks grow in stages: hairlines first, then the cracked texture, then deep splits.
                        if (dmg > 0.2f && TerrainRenderer.Crack(_b.Id + 1, tx, ty, dmg * (dmg > 0.7f ? 1f : 0.75f))) col = TerrainRenderer.Shade(col, dmg > 0.7f ? -0.6f : -0.4f);
                        if (ch > 0) col = Color32.Lerp(col, new Color32(34, 24, 20, col.a), Mathf.Min(0.85f, ch));
                    }
                    else
                    {
                        // Texture in block space so patterns move with the block.
                        int tx = Mathf.FloorToInt(lx - _ox) + (_b.Id * 37) % 64, ty = Mathf.FloorToInt(ly - _oy);
                        col = _b.IsStairs ? Stairs(lx, ly) : TerrainRenderer.Base(_b.Mat, tx, ty);
                        if (col.a == 0) continue;
                        // Bevel: edges facing the light (upper left) are lit, the others in shade.
                        float bevel = 4.5f;
                        if (d < edge + bevel)
                        {
                            float f = 1f - (d - edge) / bevel;
                            float light = -nx * 0.55f + ny * 0.85f;   // outward normal towards the light
                            col = TerrainRenderer.Shade(col, f * f * (light > 0 ? 0.35f * light : 0.45f * light));
                        }
                        // Soft top-to-bottom gradient.
                        col = TerrainRenderer.Shade(col, ((ly - _oy) / (_h / (float)Res) - 0.5f) * 0.12f);
                        if (dmg > 0.15f && TerrainRenderer.Crack(_b.Id + 1, tx, ty, dmg)) col = TerrainRenderer.Shade(col, -0.6f);
                        if (ch > 0) col = Color32.Lerp(col, new Color32(34, 24, 20, col.a), Mathf.Min(0.85f, ch));
                        // A thin bright line just inside the ink on the lit side.
                        if (d < edge + 1f && -nx * 0.55f + ny * 0.85f > 0.3f) col = TerrainRenderer.Shade(col, 0.25f);
                    }
                    if (_b.Background) col = new Color32((byte)(col.r * 0.5f + 20), (byte)(col.g * 0.52f + 24), (byte)(col.b * 0.58f + 34), col.a);
                    col.a = (byte)(col.a * cov);
                    px[y * _w + x] = col;
                }
            _tex.SetPixels32(px);
            _tex.Apply(false, false);
        }

        /// <summary>Distance inside the outline (negative outside) and the outward normal of the nearest edge.</summary>
        float Inside(float x, float y, out float nx, out float ny)
        {
            var v = _b.Verts;
            float best = float.MaxValue; nx = 0; ny = 1;
            for (int i = 0; i < v.Length; i++)
            {
                var a = v[i]; var b = v[(i + 1) % v.Length];
                float ex = b.x - a.x, ey = b.y - a.y, len = Mathf.Sqrt(ex * ex + ey * ey) + 1e-6f;
                float side = ((x - a.x) * ey - (y - a.y) * ex) / len; // > 0 outside for CCW
                if (-side < best) { best = -side; nx = ey / len; ny = -ex / len; }
            }
            return best;
        }

        /// <summary>The ramp is drawn as wide wooden treads with a darker stringer underneath.</summary>
        Color32 Stairs(float lx, float ly)
        {
            var v = _b.Verts;
            float x0 = Mathf.Min(v[0].x, v[1].x), x1 = Mathf.Max(v[0].x, v[1].x);
            // Height of the lower edge here, so the stringer follows the slope.
            float t = Mathf.Clamp01((lx - x0) / Mathf.Max(1f, x1 - x0));
            float yb0 = v[0].x < v[1].x ? v[0].y : v[1].y, yb1 = v[0].x < v[1].x ? v[1].y : v[0].y;
            float above = ly - Mathf.Lerp(yb0, yb1, t);
            int step = Mathf.FloorToInt((lx - x0) / 18f);
            float u = (lx - x0) - step * 18f;
            float n = (step * 13 % 5) / 5f;
            var tread = new Color32((byte)(204 + n * 16), (byte)(134 + n * 10), (byte)(66 + n * 6), 255);
            if (above < 5f) return new Color32(132, 80, 40, 255);           // stringer
            if (u < 1.6f) return new Color32(96, 56, 28, 255);              // gap between treads
            if (u < 4f) return TerrainRenderer.Shade(tread, 0.18f);           // lit front edge
            return tread;
        }
    }
}
