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
        readonly SpriteRenderer _sr;
        readonly Texture2D _tex;
        readonly int _w, _h;
        readonly float _ox, _oy; // texture origin relative to the block centre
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
            _ox = Mathf.Floor(minX) - 1; _oy = Mathf.Floor(minY) - 1;
            _w = Mathf.CeilToInt(maxX - _ox) + 2; _h = Mathf.CeilToInt(maxY - _oy) + 2;
            _tex = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var go = new GameObject("BlockView" + b.Id);
            go.transform.SetParent(parent, false);
            _sr = go.AddComponent<SpriteRenderer>();
            _sr.sortingOrder = b.Background ? -2 : 2;
            var pivot = new Vector2(-_ox / _w, -_oy / _h);
            _sr.sprite = Sprite.Create(_tex, new Rect(0, 0, _w, _h), pivot, 1f, 0, SpriteMeshType.FullRect);
            Redraw();
            Update();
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
            int d = (int)(_b.Damage01 * 5), c = (int)(_b.Charred * 5);
            if (d != _dmgStep || c != _charStep) Redraw();
        }

        void Redraw()
        {
            _dmgStep = (int)(_b.Damage01 * 5); _charStep = (int)(_b.Charred * 5);
            var px = new Color32[_w * _h];
            float dmg = _b.Damage01, ch = _b.Charred;
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    float lx = x + 0.5f + _ox, ly = y + 0.5f + _oy;
                    float d = Inside(lx, ly);
                    if (d < 0) continue;
                    Color32 col;
                    if (d < 1.6f) col = _b.Mat == Mat.Glass ? new Color32(70, 110, 130, 255) : new Color32(38, 24, 18, 255);
                    else
                    {
                        // Texture in block space so patterns move with the block.
                        int tx = x + (_b.Id * 37) % 64, ty = y;
                        col = _b.IsStairs ? Stairs(lx, ly) : TerrainRenderer.Base(_b.Mat, tx, ty);
                        if (col.a == 0) continue;
                        if (dmg > 0.15f && TerrainRenderer.Crack(_b.Id + 1, tx, ty, dmg)) col = TerrainRenderer.Shade(col, -0.6f);
                        if (ch > 0) col = Color32.Lerp(col, new Color32(34, 24, 20, col.a), Mathf.Min(0.85f, ch));
                    }
                    if (_b.Background) col = new Color32((byte)(col.r * 0.55f), (byte)(col.g * 0.55f), (byte)(col.b * 0.6f), col.a);
                    px[y * _w + x] = col;
                }
            _tex.SetPixels32(px);
            _tex.Apply(false, false);
        }

        /// <summary>Distance inside the outline (negative outside).</summary>
        float Inside(float x, float y)
        {
            var v = _b.Verts;
            float best = float.MaxValue;
            for (int i = 0; i < v.Length; i++)
            {
                var a = v[i]; var b = v[(i + 1) % v.Length];
                float ex = b.x - a.x, ey = b.y - a.y, len = Mathf.Sqrt(ex * ex + ey * ey) + 1e-6f;
                float side = ((x - a.x) * ey - (y - a.y) * ex) / len; // > 0 outside for CCW
                best = Mathf.Min(best, -side);
            }
            return best;
        }

        /// <summary>The ramp is drawn as steps with a stringer underneath.</summary>
        Color32 Stairs(float lx, float ly)
        {
            var v = _b.Verts;
            // Bottom edge runs from vertex 0 to 1 (counter-clockwise ramp): treads every 8 px along x.
            float x0 = Mathf.Min(v[0].x, v[1].x), x1 = Mathf.Max(v[0].x, v[1].x);
            float t = (lx - x0) / Mathf.Max(1f, x1 - x0);
            int step = (int)((lx - x0) / 8f);
            bool seam = ((int)(lx - x0) % 8) == 0 || ((int)ly % 6) == 0;
            float n = (step * 13 % 7) / 7f;
            var c = new Color32((byte)(170 + n * 14), (byte)(116 + n * 10), (byte)(64 + n * 6), 255);
            return seam ? new Color32(96, 62, 34, 255) : c;
        }
    }
}
