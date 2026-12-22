using System.Collections.Generic;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// Pooled sprite particles: flash, fireball, smoke, debris, sparks, splashes.
    /// Purely visual: nothing here touches the simulation.
    /// </summary>
    public sealed class Vfx : MonoBehaviour
    {
        sealed class P
        {
            public SpriteRenderer Sr;
            public Vector2 Pos, Vel;
            public float Life, MaxLife, Size0, Size1, Gravity, Drag, Spin, WindK;
            public Color C0, C1;
            public bool Active;
        }

        readonly List<P> _pool = new List<P>();
        int _cursor;
        const int MaxParticles = 900;

        public float Wind;
        public float Shake;

        P Get(Sprite sprite, int order)
        {
            P p = null;
            if (_pool.Count < MaxParticles)
            {
                var go = new GameObject("p");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                p = new P { Sr = sr };
                _pool.Add(p);
            }
            else
            {
                for (int i = 0; i < _pool.Count; i++)
                {
                    _cursor = (_cursor + 1) % _pool.Count;
                    if (!_pool[_cursor].Active) { p = _pool[_cursor]; break; }
                }
                if (p == null) p = _pool[_cursor = (_cursor + 1) % _pool.Count];
            }
            p.Sr.sprite = sprite; p.Sr.sortingOrder = order; p.Sr.enabled = true;
            p.Active = true; p.Gravity = 0; p.Drag = 0; p.Spin = 0; p.WindK = 0;
            p.Sr.transform.rotation = Quaternion.identity;
            return p;
        }

        void Emit(Sprite s, int order, Vector2 pos, Vector2 vel, float life, float size0, float size1, Color c0, Color c1, float gravity = 0, float drag = 0, float spin = 0, float windK = 0)
        {
            var p = Get(s, order);
            p.Pos = pos; p.Vel = vel; p.Life = p.MaxLife = life; p.Size0 = size0; p.Size1 = size1;
            p.C0 = c0; p.C1 = c1; p.Gravity = gravity; p.Drag = drag; p.Spin = spin; p.WindK = windK;
            p.Sr.transform.position = new Vector3(pos.x, pos.y, 0);
            p.Sr.transform.localScale = Vector3.one * size0;
            p.Sr.color = c0;
        }

        public void Explosion(Vector2 at, float radius, Color dirt)
        {
            float k = radius / 60f;
            // Flash, a glow that lingers, a cartoon star and a shock wave.
            Emit(Art.Soft, 42, at, Vector2.zero, 0.25f, radius * 4f, radius * 5.5f, new Color(1f, 0.97f, 0.85f, 0.9f), new Color(1f, 0.7f, 0.3f, 0f));
            Emit(Art.Circle, 40, at, Vector2.zero, 0.1f, radius * 1.3f, radius * 2.2f, Color.white, new Color(1, 1, 1, 0));
            Emit(Art.Star, 41, at, Vector2.zero, 0.2f, radius * 1.6f, radius * 2.3f, new Color(1f, 0.96f, 0.65f), new Color(1f, 0.8f, 0.3f, 0), spin: 200);
            Emit(Kenney.Flare, 44, at, Vector2.zero, 0.3f, radius * 3f, radius * 4.5f, new Color(1f, 0.95f, 0.8f, 0.9f), new Color(1f, 0.6f, 0.2f, 0f));
            Emit(Art.Ring, 43, at, Vector2.zero, 0.35f, radius * 0.8f, radius * 4.2f, new Color(1f, 1f, 1f, 0.85f), new Color(1f, 0.95f, 0.85f, 0f));
            // Fireball: soft blobs from white-hot through orange to dark red.
            for (int i = 0; i < 18; i++)
            {
                Vector2 v = Random.insideUnitCircle * 170f * k + Vector2.up * 30f;
                Color c = Color.Lerp(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.5f, 0.12f), Random.value);
                Emit(i % 2 == 0 ? Art.Soft : Kenney.FireSprite, 38, at + Random.insideUnitCircle * radius * 0.35f, v, Random.Range(0.35f, 0.6f), radius * (i % 2 == 0 ? 1.1f : 1.5f), radius * 0.5f, c, new Color(0.55f, 0.12f, 0.04f, 0f), drag: 3.5f, spin: Random.Range(-90f, 90f));
            }
            for (int i = 0; i < 8; i++)
                Emit(Art.Circle, 39, at + Random.insideUnitCircle * radius * 0.3f, Random.insideUnitCircle * 90f * k, Random.Range(0.15f, 0.28f), radius * 0.45f, radius * 0.1f,
                    new Color(1f, 1f, 0.85f), new Color(1f, 0.7f, 0.2f, 0f), drag: 4f);
            // Smoke: dark at first, greyer as it rises and drifts with the wind.
            for (int i = 0; i < 14; i++)
            {
                Vector2 v = Random.insideUnitCircle * 60f * k + Vector2.up * Random.Range(30f, 70f);
                float s0 = radius * Random.Range(0.5f, 0.8f);
                Emit(Kenney.SmokeSprite, 30, at + Random.insideUnitCircle * radius * 0.5f, v, Random.Range(2f, 3.4f), s0 * 1.4f, s0 * 3.6f,
                    new Color(0.25f, 0.21f, 0.2f, 0.95f), new Color(0.62f, 0.62f, 0.64f, 0f), drag: 0.8f, spin: Random.Range(-40f, 40f), windK: 6f);
            }
            // Debris chunks in the colour of the material.
            for (int i = 0; i < 26; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(150f, 420f) * k + Vector2.up * 120f;
                float s = Random.Range(3f, 7f);
                Emit(Art.Rock, 35, at, v, Random.Range(0.9f, 1.6f), s * 1.4f, s * 1.1f, dirt, new Color(dirt.r * 0.7f, dirt.g * 0.7f, dirt.b * 0.7f, 0.2f), gravity: 700f, spin: Random.Range(-600f, 600f));
            }
            // Sparks and glowing embers that fall and fade.
            for (int i = 0; i < 22; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(200f, 560f) * k;
                Emit(Art.Circle, 44, at, v, Random.Range(0.4f, 1.1f), Random.Range(2.5f, 4.5f), 1f, new Color(1f, 0.95f, 0.6f), new Color(1f, 0.35f, 0.05f, 0), gravity: 380f, drag: 1.2f);
            }
            if (radius >= 80) SmokeColumn(at, radius);
            Shake = Mathf.Max(Shake, 0.35f + 0.25f * k);
        }

        public void Smoke(Vector2 at, float size)
        {
            Emit(Kenney.SmokeSprite, 29, at, Random.insideUnitCircle * 10f, 0.8f, size * 1.3f, size * 3f, new Color(0.85f, 0.85f, 0.85f, 0.7f), new Color(0.6f, 0.6f, 0.6f, 0f), spin: Random.Range(-60f, 60f), windK: 4f);
        }

        public void Dust(Vector2 at, float width, Color c, bool shake = true)
        {
            for (int i = 0; i < 20; i++)
            {
                Vector2 p = at + new Vector2(Random.Range(-width * 0.5f, width * 0.5f), 0);
                Emit(Kenney.SmokeSprite, 31, p, new Vector2(Random.Range(-60f, 60f), Random.Range(10f, 60f)), Random.Range(1f, 2f), 40f, 110f,
                    new Color(c.r, c.g, c.b, 0.8f), new Color(c.r, c.g, c.b, 0f), drag: 1f, spin: Random.Range(-30f, 30f), windK: 3f);
            }
            if (shake) Shake = Mathf.Max(Shake, 0.5f);
        }

        /// <summary>A licking flame with a wisp of smoke, for burning blocks.</summary>
        public void Flame(Vector2 at, float size)
        {
            Color c0 = Color.Lerp(new Color(1f, 0.9f, 0.3f), new Color(1f, 0.45f, 0.1f), Random.value);
            Emit(Art.Circle, 37, at, new Vector2(Random.Range(-15f, 15f), Random.Range(50f, 110f)), Random.Range(0.35f, 0.6f), size * 0.7f, size * 0.15f,
                c0, new Color(0.8f, 0.15f, 0.05f, 0f), drag: 1f, windK: 3f);
            if (Random.value < 0.35f)
                Emit(Kenney.SmokeSprite, 29, at + Vector2.up * size * 0.5f, new Vector2(0, Random.Range(30f, 60f)), Random.Range(1.2f, 2f), size * 0.8f, size * 2.6f,
                    new Color(0.25f, 0.22f, 0.2f, 0.5f), new Color(0.4f, 0.4f, 0.4f, 0f), drag: 0.5f, windK: 5f);
        }

        /// <summary>Glass splinters.</summary>
        public void Shards(Vector2 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float s = Random.Range(2f, 6f);
                Emit(Art.Square, 36, at + Random.insideUnitCircle * 10f, Random.insideUnitCircle * 220f + Vector2.up * 80f, Random.Range(0.6f, 1.2f), s, s * 0.5f,
                    new Color(0.85f, 0.97f, 1f, 0.95f), new Color(0.7f, 0.9f, 1f, 0f), gravity: 800f, spin: Random.Range(-900f, 900f));
            }
        }

        /// <summary>Pieces of a broken block in its own material: rocks, splinters, shards.</summary>
        public void Chunks(Vector2 at, int count, Color c, int kind, float spread = 14f)
        {
            var spr = kind == 1 ? Art.Splinter : Art.Rock;
            for (int i = 0; i < count; i++)
            {
                float s = kind == 1 ? Random.Range(9f, 18f) : Random.Range(5f, 12f);
                var tint = c * Random.Range(0.85f, 1.1f); tint.a = 1;
                Emit(spr, 36, at + Random.insideUnitCircle * spread, Random.insideUnitCircle * 230f + Vector2.up * 140f, Random.Range(1.0f, 1.8f), s, s * 0.85f,
                    tint, new Color(tint.r, tint.g, tint.b, 0f), gravity: 720f, spin: Random.Range(-720f, 720f));
            }
            // A puff of dust in the material's colour.
            Color d = Color.Lerp(c, Color.white, 0.45f);
            for (int i = 0; i < 4; i++)
                Emit(Kenney.SmokeSprite, 31, at + Random.insideUnitCircle * spread, Random.insideUnitCircle * 40f + Vector2.up * 20f, Random.Range(1f, 1.8f), 30f, 70f,
                    new Color(d.r, d.g, d.b, 0.6f), new Color(d.r, d.g, d.b, 0f), drag: 1.2f, spin: Random.Range(-40f, 40f), windK: 3f);
        }

        /// <summary>A slow column of dark smoke that lingers over a big blast.</summary>
        public void SmokeColumn(Vector2 at, float radius)
        {
            for (int i = 0; i < 10; i++)
            {
                float s0 = radius * Random.Range(0.7f, 1.1f);
                Emit(Kenney.SmokeSprite, 28, at + new Vector2(Random.Range(-radius, radius) * 0.4f, Random.Range(0f, radius * 0.5f)),
                    new Vector2(Random.Range(-12f, 12f), Random.Range(25f, 55f)), Random.Range(4f, 6.5f), s0, s0 * 3.2f,
                    new Color(0.16f, 0.14f, 0.14f, 0.7f), new Color(0.5f, 0.5f, 0.52f, 0f), drag: 0.4f, spin: Random.Range(-15f, 15f), windK: 5f);
            }
        }

        public void Debris(Vector2 at, int count, Color c)
        {
            for (int i = 0; i < count; i++)
            {
                float s = Random.Range(3f, 8f);
                Emit(Art.Square, 35, at + Random.insideUnitCircle * 10f, Random.insideUnitCircle * 120f + Vector2.up * 60f, Random.Range(0.8f, 1.6f), s, s, c, new Color(c.r, c.g, c.b, 0.2f), gravity: 700f, spin: Random.Range(-500f, 500f));
            }
        }

        public void Splash(float x, float waterY, float size)
        {
            for (int i = 0; i < 18 * size + 6; i++)
            {
                Vector2 v = new Vector2(Random.Range(-90f, 90f) * size, Random.Range(150f, 380f) * Mathf.Sqrt(size));
                float s = Random.Range(4f, 10f);
                Emit(Art.Circle, 45, new Vector2(x, waterY), v, Random.Range(0.6f, 1.1f), s, s * 0.5f, new Color(0.75f, 0.9f, 1f), new Color(0.6f, 0.8f, 1f, 0f), gravity: 800f);
            }
        }

        sealed class BeamFx { public SpriteRenderer Glow, Core; public float Life, MaxLife, Width; public Color Gc, Cc; }
        readonly List<BeamFx> _beams = new List<BeamFx>();

        /// <summary>An energy beam from a to b that flashes and fades, with sparks and a glow at the end.</summary>
        public void Beam(Vector2 a, Vector2 b, float width, Color core, Color glow)
        {
            var fx = new BeamFx { Life = 0.55f, MaxLife = 0.55f, Width = width, Gc = glow, Cc = core };
            fx.Glow = MakeStrip("beamGlow", Art.SoftStrip, 46, a, b, width * 4f, glow);
            fx.Core = MakeStrip("beamCore", Art.SoftStrip, 47, a, b, width, core);
            _beams.Add(fx);
            float len = (b - a).magnitude;
            Vector2 dir = len > 0 ? (b - a) / len : Vector2.right;
            for (float d = 0; d < len; d += 28f)
            {
                Vector2 p = a + dir * d;
                Emit(Art.Circle, 45, p, Random.insideUnitCircle * 60f, Random.Range(0.2f, 0.5f), width * 0.5f, 1f, core, new Color(glow.r, glow.g, glow.b, 0f), drag: 2f);
            }
            Emit(Art.Soft, 46, b, Vector2.zero, 0.4f, width * 10f, width * 16f, new Color(core.r, core.g, core.b, 0.9f), new Color(glow.r, glow.g, glow.b, 0f));
            for (int i = 0; i < 16; i++)
                Emit(Art.Circle, 45, b, Random.insideUnitCircle.normalized * Random.Range(120f, 320f), Random.Range(0.3f, 0.7f), 3.5f, 1f, core, new Color(glow.r, glow.g, glow.b, 0), gravity: 300f, drag: 1.5f);
            Shake = Mathf.Max(Shake, 0.25f + 0.1f * width);
        }

        SpriteRenderer MakeStrip(string name, Sprite s, int order, Vector2 a, Vector2 b, float width, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sortingOrder = order; sr.color = c;
            Vector2 mid = (a + b) * 0.5f, d = b - a;
            go.transform.position = new Vector3(mid.x, mid.y, 0);
            go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(d.magnitude, width, 1);
            return sr;
        }

        /// <summary>Dirt flying out of a tunnel being dug.</summary>
        public void DigDust(Vector2 at, Color dirt)
        {
            for (int i = 0; i < 3; i++)
                Emit(Art.Square, 35, at + Random.insideUnitCircle * 6f, Random.insideUnitCircle * 140f + Vector2.up * 90f, Random.Range(0.5f, 0.9f), Random.Range(2.5f, 5f), 1.5f,
                    dirt, new Color(dirt.r, dirt.g, dirt.b, 0.2f), gravity: 600f, spin: Random.Range(-400f, 400f));
            Emit(Art.Soft, 31, at, new Vector2(Random.Range(-20f, 20f), 25f), 0.9f, 14f, 36f, new Color(dirt.r, dirt.g, dirt.b, 0.45f), new Color(dirt.r, dirt.g, dirt.b, 0f), drag: 1f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var p in _pool)
            {
                if (!p.Active) continue;
                p.Life -= dt;
                if (p.Life <= 0) { p.Active = false; p.Sr.enabled = false; continue; }
                float t = 1f - p.Life / p.MaxLife;
                p.Vel.y -= p.Gravity * dt;
                p.Vel.x += Wind * p.WindK * dt;
                p.Vel *= 1f / (1f + p.Drag * dt);
                p.Pos += p.Vel * dt;
                var tr = p.Sr.transform;
                tr.position = new Vector3(p.Pos.x, p.Pos.y, 0);
                tr.localScale = Vector3.one * Mathf.Lerp(p.Size0, p.Size1, t);
                if (p.Spin != 0) tr.Rotate(0, 0, p.Spin * dt);
                p.Sr.color = Color.Lerp(p.C0, p.C1, t);
            }
            for (int i = _beams.Count - 1; i >= 0; i--)
            {
                var b = _beams[i];
                b.Life -= dt;
                if (b.Life <= 0) { Destroy(b.Glow.gameObject); Destroy(b.Core.gameObject); _beams.RemoveAt(i); continue; }
                float k = b.Life / b.MaxLife, flick = 0.85f + 0.15f * Mathf.Sin(Time.time * 60f);
                b.Glow.color = new Color(b.Gc.r, b.Gc.g, b.Gc.b, b.Gc.a * k * flick);
                b.Core.color = new Color(b.Cc.r, b.Cc.g, b.Cc.b, b.Cc.a * Mathf.Min(1f, k * 1.6f));
                var sc = b.Core.transform.localScale; b.Core.transform.localScale = new Vector3(sc.x, b.Width * (0.4f + 0.6f * k), 1);
            }
            Shake = Mathf.Max(0, Shake - dt * 1.6f);
        }
    }
}
