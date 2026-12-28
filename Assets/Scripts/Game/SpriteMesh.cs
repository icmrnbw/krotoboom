using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Krotoboom.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Krotoboom.Game
{
    /// <summary>A flat transform: x' = A x + B y + X, y' = C x + D y + Y.</summary>
    public struct M2
    {
        public float A, B, C, D, X, Y;
        public static M2 At(float x, float y, float deg, float sx, float sy)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new M2 { A = c * sx, B = -s * sy, C = s * sx, D = c * sy, X = x, Y = y };
        }
        public static M2 operator *(in M2 p, in M2 q) => new M2
        {
            A = p.A * q.A + p.B * q.C, B = p.A * q.B + p.B * q.D, C = p.C * q.A + p.D * q.C, D = p.C * q.B + p.D * q.D,
            X = p.A * q.X + p.B * q.Y + p.X, Y = p.C * q.X + p.D * q.Y + p.Y,
        };
        public Vector2 Mul(float x, float y) => new Vector2(A * x + B * y + X, C * x + D * y + Y);
    }

    /// <summary>
    /// Many pictures of one atlas in one mesh, rebuilt every frame: one draw call however many there are.
    /// Clear, add, Flush.
    /// </summary>
    public sealed class SpriteMesh
    {
        [StructLayout(LayoutKind.Sequential)] struct V { public Vector3 P; public Color32 C; public Vector2 T; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        V[] _v = new V[256]; ushort[] _i = new ushort[384];
        int _nv, _ni, _capV, _capI;
        readonly Mesh _mesh;
        public readonly MeshRenderer Renderer;
        public readonly GameObject Go;
        public int Quads => _ni / 6;

        public SpriteMesh(string name, Transform parent, Material mat, int order)
        {
            Go = new GameObject(name);
            Go.transform.SetParent(parent, false);
            _mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            Go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            Renderer = Go.AddComponent<MeshRenderer>();
            Renderer.sharedMaterial = mat;
            Renderer.sortingOrder = order;
            Renderer.shadowCastingMode = ShadowCastingMode.Off; Renderer.receiveShadows = false;
            Renderer.lightProbeUsage = LightProbeUsage.Off; Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Renderer.enabled = false;
        }

        public void Destroy() { if (_mesh != null) UnityEngine.Object.Destroy(_mesh); if (Go != null) UnityEngine.Object.Destroy(Go); }

        public void Clear() { _nv = _ni = 0; }

        void Room(int v, int i)
        {
            if (_nv + v > _v.Length) Array.Resize(ref _v, Math.Max(_v.Length * 2, _nv + v));
            if (_ni + i > _i.Length) Array.Resize(ref _i, Math.Max(_i.Length * 2, _ni + i));
        }

        void Vert(Vector2 p, float u, float v, Color32 c) { ref var q = ref _v[_nv++]; q.P = new Vector3(p.x, p.y, 0); q.C = c; q.T = new Vector2(u, v); }

        void Tri(int a, int b, int c) { _i[_ni++] = (ushort)a; _i[_ni++] = (ushort)b; _i[_ni++] = (ushort)c; }

        /// <summary>One picture under a transform.</summary>
        public void Add(Spr s, in M2 m, Color32 c)
        {
            if (_nv > 65000) return;
            Room(4, 6);
            int n = _nv;
            Vert(m.Mul(s.X0, s.Y0), s.U0, s.V0, c); Vert(m.Mul(s.X1, s.Y0), s.U1, s.V0, c);
            Vert(m.Mul(s.X1, s.Y1), s.U1, s.V1, c); Vert(m.Mul(s.X0, s.Y1), s.U0, s.V1, c);
            Tri(n, n + 2, n + 1); Tri(n, n + 3, n + 2);
        }

        public void Add(Spr s, float x, float y, float deg, float sx, float sy, Color32 c) => Add(s, M2.At(x, y, deg, sx, sy), c);
        public void Add(Spr s, float x, float y, float deg = 0, float k = 1) => Add(s, M2.At(x, y, deg, k, k), White);
        public static readonly Color32 White = new Color32(255, 255, 255, 255);

        /// <summary>A plain rectangle of a picture that repeats (uv in repeats).</summary>
        public void Rect(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, Color32 c)
        {
            Room(4, 6);
            int n = _nv;
            Vert(new Vector2(x0, y0), u0, v0, c); Vert(new Vector2(x1, y0), u1, v0, c); Vert(new Vector2(x1, y1), u1, v1, c); Vert(new Vector2(x0, y1), u0, v1, c);
            Tri(n, n + 2, n + 1); Tri(n, n + 3, n + 2);
        }

        /// <summary>A straight line of the given width, drawn with a plain picture (the middle of it).</summary>
        public void Line(Spr s, Vector2 a, Vector2 b, float w, Color32 c, float w2 = -1)
        {
            if (_nv > 65000) return;
            var d = b - a; float l = d.magnitude;
            if (l < 1e-4f) return;
            if (w2 < 0) w2 = w;
            var n = new Vector2(-d.y, d.x) / l;
            float u = (s.U0 + s.U1) * .5f, v = (s.V0 + s.V1) * .5f;
            Room(4, 6);
            int k = _nv;
            Vert(a - n * (w * .5f), u, v, c); Vert(b - n * (w2 * .5f), u, v, c); Vert(b + n * (w2 * .5f), u, v, c); Vert(a + n * (w * .5f), u, v, c);
            Tri(k, k + 2, k + 1); Tri(k, k + 3, k + 2);
        }

        /// <summary>A broken line whose corners are joined: lightning, ropes. The width may change towards the end.</summary>
        public void Path(Spr s, List<Vector2> p, float w, Color32 c, float w2 = -1)
        {
            int n = p.Count;
            if (n < 2 || _nv > 64000) return;
            if (w2 < 0) w2 = w;
            float u = (s.U0 + s.U1) * .5f, v = (s.V0 + s.V1) * .5f;
            Room(n * 2, n * 6);
            var before = (p[1] - p[0]).normalized;
            for (int i = 0; i < n; i++)
            {
                var after = i + 1 < n ? (p[i + 1] - p[i]).normalized : before;
                if (after == Vector2.zero) after = before;
                var t = before + after; if (t.sqrMagnitude < .02f) t = new Vector2(-after.y, after.x);
                t.Normalize();
                var side = new Vector2(-t.y, t.x);
                float k = Mathf.Lerp(w, w2, i / (n - 1f)) * .5f / Mathf.Max(.45f, side.x * -after.y + side.y * after.x);
                Vert(p[i] - side * k, u, v, c); Vert(p[i] + side * k, u, v, c);
                if (i > 0) { int q = _nv - 4; Tri(q, q + 1, q + 2); Tri(q + 1, q + 3, q + 2); }
                before = after;
            }
        }

        /// <summary>An upright picture that repeats without a joint, laid along evenly spaced points: a cable. Its left side stays on top.</summary>
        /// <param name="each">How many pieces of the line one picture covers.</param>
        /// <param name="spare">How much of the picture at either end is there twice.</param>
        public void Cord(Spr s, List<Vector2> p, int each, float spare, Color32 c)
        {
            int n = p.Count;
            if (n < 2 || _nv > 64000) return;
            Room((n - 1) * 4, (n - 1) * 6);
            float lo = Mathf.Lerp(s.V0, s.V1, spare), hi = Mathf.Lerp(s.V0, s.V1, 1 - spare);
            bool turned = p[n - 1].x < p[0].x; float x0 = turned ? -s.X1 : s.X0, x1 = turned ? -s.X0 : s.X1, u0 = turned ? s.U1 : s.U0, u1 = turned ? s.U0 : s.U1;
            var side = Across(p, 0);
            for (int i = 0; i + 1 < n; i++)
            {
                var next = Across(p, i + 1); int q = i % each, k = _nv;
                float v0 = Mathf.Lerp(lo, hi, q / (float)each), v1 = Mathf.Lerp(lo, hi, (q + 1f) / each);
                Vert(p[i] + side * x0, u0, v0, c); Vert(p[i] + side * x1, u1, v0, c); Vert(p[i + 1] + next * x1, u1, v1, c); Vert(p[i + 1] + next * x0, u0, v1, c);
                Tri(k, k + 2, k + 1); Tri(k, k + 3, k + 2);
                side = next;
            }
        }

        /// <summary>To the right of the way along the points.</summary>
        static Vector2 Across(List<Vector2> p, int i)
        {
            var d = p[Mathf.Min(p.Count - 1, i + 1)] - p[Mathf.Max(0, i - 1)]; float l = d.magnitude;
            return l < 1e-4f ? Vector2.right : new Vector2(d.y, -d.x) / l;
        }

        /// <summary>A filled triangle in one colour.</summary>
        public void Triangle(Spr s, Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            if (_nv > 65000) return;
            float u = (s.U0 + s.U1) * .5f, v = (s.V0 + s.V1) * .5f;
            Room(3, 3);
            int k = _nv;
            Vert(a, u, v, col); Vert(b, u, v, col); Vert(c, u, v, col);
            Tri(k, k + 1, k + 2);
        }

        /// <summary>Four corners, each with its own colour.</summary>
        public void Quad(Spr s, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            if (_nv > 65000) return;
            float u = (s.U0 + s.U1) * .5f, v = (s.V0 + s.V1) * .5f;
            Room(4, 6);
            int k = _nv;
            Vert(a, u, v, ca); Vert(b, u, v, cb); Vert(c, u, v, cc); Vert(d, u, v, cd);
            Tri(k, k + 1, k + 2); Tri(k, k + 2, k + 3);
        }

        /// <summary>The soft rim of a filled shape along one piece of its edge; the shape lies to the left of it.</summary>
        public void Fringe(Spr s, Vector2 a, Vector2 b, Color32 c, float w)
        {
            float x = b.x - a.x, y = b.y - a.y, l = Mathf.Sqrt(x * x + y * y);
            if (l < 1e-3f) return;
            var o = new Vector2(y / l * w, -x / l * w);
            var none = c; none.a = 0;
            Quad(s, a, a + o, b + o, b, c, none, none, c);
        }

        /// <summary>A filled shape without dents.</summary>
        public void Fan(Spr s, Vector2[] p, int n, Color32 c)
        {
            if (n < 3 || _nv > 65000) return;
            float u = (s.U0 + s.U1) * .5f, v = (s.V0 + s.V1) * .5f;
            Room(n, (n - 2) * 3);
            int k = _nv;
            for (int i = 0; i < n; i++) Vert(p[i], u, v, c);
            for (int i = 2; i < n; i++) Tri(k, k + i - 1, k + i);
        }

        // ---------------- pictures bent along a line ----------------

        static readonly float[] _len = new float[16];

        /// <summary>
        /// Bends a horizontal picture along the points: its pivot sits at the first point, both ends run on
        /// straight beyond the line. The sides are softened a little, so elbows come out round.
        /// </summary>
        public void Strip(Spr s, V2[] p, int count, float width, in M2 m, Color32 c, int columns = 20)
        {
            if (count < 2) return;
            _len[0] = 0;
            for (int i = 1; i < count; i++) _len[i] = _len[i - 1] + Mathf.Max(1e-4f, (p[i] - p[i - 1]).Len);
            float L = _len[count - 1], u0 = s.X0 * width, u1 = Mathf.Max(s.X1 * width, L + .01f), top = s.Y1 * width, bot = s.Y0 * width;
            Room((columns + 3) * 2, (columns + 2) * 6);
            int first = _nv;
            for (int k = -1; k <= columns + 1; k++)
            {
                float u = k < 0 ? u0 : k > columns ? u1 : L * k / columns;
                At(p, count, L, u, out var q, out var t);
                At(p, count, L, u - 1.5f, out _, out var t0); At(p, count, L, u + 1.5f, out _, out var t1);
                t = t + t0 + t1; float tl = Mathf.Max(1e-5f, t.Len);
                float nx = -t.Y / tl, ny = t.X / tl;
                float uu = s.U0 + (s.U1 - s.U0) * Mathf.Clamp01((u / width - s.X0) / s.W);
                Vert(m.Mul(q.X + nx * bot, q.Y + ny * bot), uu, s.V0, c); Vert(m.Mul(q.X + nx * top, q.Y + ny * top), uu, s.V1, c);
                if (k < 0) continue;
                int n = _nv - 4;
                Tri(n, n + 1, n + 2); Tri(n + 1, n + 3, n + 2);
            }
        }

        static void At(V2[] p, int count, float L, float u, out V2 q, out V2 t)
        {
            int i = 0;
            if (u >= L) i = count - 2; else while (i < count - 2 && u > _len[i + 1]) i++;
            float seg = _len[i + 1] - _len[i];
            t = (p[i + 1] - p[i]) * (1f / seg);
            q = p[i] + t * (u - _len[i]);
        }

        // ---------------- to the graphics card ----------------

        public void Flush()
        {
            bool any = _ni > 0;
            if (Renderer.enabled != any) Renderer.enabled = any;
            if (!any) return;
            if (_nv > _capV) { _capV = Mathf.NextPowerOfTwo(_nv); _mesh.SetVertexBufferParams(_capV, Layout); }
            if (_ni > _capI) { _capI = Mathf.NextPowerOfTwo(_ni); _mesh.SetIndexBufferParams(_capI, IndexFormat.UInt16); }
            _mesh.SetVertexBufferData(_v, 0, 0, _nv, 0, Quiet);
            _mesh.SetIndexBufferData(_i, 0, 0, _ni, Quiet);
            _mesh.subMeshCount = 1;
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, _ni) { vertexCount = _nv, bounds = _mesh.bounds }, Quiet);
        }
    }
}
