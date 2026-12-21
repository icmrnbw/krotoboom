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
            Emit(Art.Ring, 43, at, Vector2.zero, 0.35f, radius * 0.8f, radius * 4.2f, new Color(1f, 1f, 1f, 0.85f), new Color(1f, 0.95f, 0.85f, 0f));
            // Fireball: soft blobs from white-hot through orange to dark red.
            for (int i = 0; i < 18; i++)
            {
                Vector2 v = Random.insideUnitCircle * 170f * k + Vector2.up * 30f;
                Color c = Color.Lerp(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.5f, 0.12f), Random.value);
                Emit(Art.Soft, 38, at + Random.insideUnitCircle * radius * 0.35f, v, Random.Range(0.35f, 0.6f), radius * 1.1f, radius * 0.4f, c, new Color(0.55f, 0.12f, 0.04f, 0f), drag: 3.5f);
            }
            for (int i = 0; i < 8; i++)
                Emit(Art.Circle, 39, at + Random.insideUnitCircle * radius * 0.3f, Random.insideUnitCircle * 90f * k, Random.Range(0.15f, 0.28f), radius * 0.45f, radius * 0.1f,
                    new Color(1f, 1f, 0.85f), new Color(1f, 0.7f, 0.2f, 0f), drag: 4f);
            // Smoke: dark at first, greyer as it rises and drifts with the wind.
            for (int i = 0; i < 14; i++)
            {
                Vector2 v = Random.insideUnitCircle * 60f * k + Vector2.up * Random.Range(30f, 70f);
                float s0 = radius * Random.Range(0.5f, 0.8f);
                Emit(Art.Soft, 30, at + Random.insideUnitCircle * radius * 0.5f, v, Random.Range(2f, 3.4f), s0, s0 * 2.8f,
                    new Color(0.2f, 0.17f, 0.16f, 0.9f), new Color(0.62f, 0.62f, 0.64f, 0f), drag: 0.8f, windK: 6f);
            }
            // Debris chunks in the colour of the material.
            for (int i = 0; i < 26; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(150f, 420f) * k + Vector2.up * 120f;
                float s = Random.Range(3f, 7f);
                Emit(Art.Square, 35, at, v, Random.Range(0.9f, 1.6f), s, s * 0.8f, dirt, new Color(dirt.r * 0.7f, dirt.g * 0.7f, dirt.b * 0.7f, 0.2f), gravity: 700f, spin: Random.Range(-600f, 600f));
            }
            // Sparks and glowing embers that fall and fade.
            for (int i = 0; i < 22; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(200f, 560f) * k;
                Emit(Art.Circle, 44, at, v, Random.Range(0.4f, 1.1f), Random.Range(2.5f, 4.5f), 1f, new Color(1f, 0.95f, 0.6f), new Color(1f, 0.35f, 0.05f, 0), gravity: 380f, drag: 1.2f);
            }
            Shake = Mathf.Max(Shake, 0.35f + 0.25f * k);
        }

        public void Smoke(Vector2 at, float size)
        {
            Emit(Art.Soft, 29, at, Random.insideUnitCircle * 10f, 0.8f, size, size * 2.5f, new Color(0.8f, 0.8f, 0.8f, 0.6f), new Color(0.6f, 0.6f, 0.6f, 0f), windK: 4f);
        }

        public void Dust(Vector2 at, float width, Color c, bool shake = true)
        {
            for (int i = 0; i < 20; i++)
            {
                Vector2 p = at + new Vector2(Random.Range(-width * 0.5f, width * 0.5f), 0);
                Emit(Art.Soft, 31, p, new Vector2(Random.Range(-60f, 60f), Random.Range(10f, 60f)), Random.Range(1f, 2f), 30f, 80f,
                    new Color(c.r, c.g, c.b, 0.7f), new Color(c.r, c.g, c.b, 0f), drag: 1f, windK: 3f);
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
                Emit(Art.Soft, 29, at + Vector2.up * size * 0.5f, new Vector2(0, Random.Range(30f, 60f)), Random.Range(1.2f, 2f), size * 0.6f, size * 2f,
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
            Shake = Mathf.Max(0, Shake - dt * 1.6f);
        }
    }
}
