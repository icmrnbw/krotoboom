using System.Collections;
using System.Collections.Generic;
using Krotoboom.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Krotoboom.Game
{
    /// <summary>
    /// Prototype of the «Две башни» match: hot-seat turns, slingshot aiming, rocket and grenade.
    /// Created automatically when the app starts.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        enum Phase { Loading, Menu, Curtain, Play, Retreat, Settle, GameOver }

        const int MolesPerTeam = 3;
        const float TurnTime = 45f, RetreatTime = 3f;
        static readonly string[][] Names =
        {
            new[] { "Копуша", "Бур", "Нюх", "Совок", "Жора", "Тоша" },
            new[] { "Ямка", "Лопух", "Хвост", "Бублик", "Шмыг", "Кротя" },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GameManager>() != null) return;
            new GameObject("GameManager").AddComponent<GameManager>();
        }

        // --- simulation ---
        World _world;
        float _acc;
        Phase _phase = Phase.Loading;
        int _team;
        readonly int[] _nextMole = new int[2];
        Mole _active;
        float _timer, _settleTime, _settleTotal;
        System.Random _rng;
        WeaponType _weapon = WeaponType.Rocket;
        int _fuse = 3;
        bool _shotFired;

        // --- computer opponent (plays the Blue team) ---
        const int BotTeam = 1;
        bool _vsBot;
        bool BotTurn => _vsBot && _team == BotTeam;
        int _botStage;
        float _botT, _botLastX, _curtainAuto;
        int _botStill;
        bool _botWalked;
        BotPlan _botPlan;
        System.Threading.Tasks.Task<BotPlan> _botTask;

        // --- views ---
        Camera _cam;
        TerrainRenderer _terrain;
        Vfx _vfx;
        Hud _hud;
        readonly Dictionary<Mole, SpriteRenderer> _moleViews = new Dictionary<Mole, SpriteRenderer>();
        readonly Dictionary<Projectile, SpriteRenderer> _projViews = new Dictionary<Projectile, SpriteRenderer>();
        readonly Dictionary<FallingIsland, SpriteRenderer> _islandViews = new Dictionary<FallingIsland, SpriteRenderer>();
        readonly List<SpriteRenderer> _aimDots = new List<SpriteRenderer>();
        readonly List<(float x, float y)> _pred = new List<(float, float)>();
        SpriteRenderer _marker, _powerRing, _gun;
        Transform _sky, _hills, _waterFront, _waterBack;
        readonly List<SpriteRenderer> _cloudViews = new List<SpriteRenderer>();
        WeatherView _weather;

        // --- input ---
        bool _aiming;
        Vector2 _aimScreen;
        float _aimAngle, _aimPower;
        bool _panning;
        Vector2 _lastPan;
        float _pinchDist;
        bool _followUser; // user moved the camera manually
        Vector3 _camTarget;
        float _zoom = 185f;
        bool _autoWide; // pull the camera back while a shot flies or debris falls
        int _walkDir;
        bool _jumpQueued, _flipQueued;
        float _lastJumpTap = -1;
        Vector3 _lastBlast;
        float _turnStartTime;
        float _lastBlastTime = -100;
        Vector2 _tapStart; float _tapStartTime; int _tapPointer = int.MinValue;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            EnhancedTouchSupport.Enable();
            _cam = Camera.main;
            if (_cam == null) _cam = new GameObject("Main Camera").AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.55f, 0.8f, 0.97f);
            _cam.nearClipPlane = -100; _cam.farClipPlane = 100;
            SetupPostFx();
            _hud = new Hud();
            Sound.Create().Cam = _cam;
        }

        /// <summary>Soft bloom on bright flashes and fire, a light vignette and a little extra colour.</summary>
        void SetupPostFx()
        {
            var camData = _cam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;
            var vol = new GameObject("PostFx").AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = prof.Add<Bloom>(true);
            bloom.threshold.value = 0.93f; bloom.intensity.value = 0.55f; bloom.scatter.value = 0.65f;
            bloom.tint.value = new Color(1f, 0.92f, 0.8f);
            bloom.highQualityFiltering.value = false;
            var vig = prof.Add<Vignette>(true);
            vig.intensity.value = 0.2f; vig.smoothness.value = 0.45f; vig.color.value = new Color(0.08f, 0.06f, 0.12f);
            var col = prof.Add<ColorAdjustments>(true);
            col.saturation.value = 12f; col.contrast.value = 6f; col.postExposure.value = 0f;
            col.colorFilter.value = Color.white; col.hueShift.value = 0f;
            vol.sharedProfile = prof;
        }

        IEnumerator Start()
        {
            yield return null; // let "Загрузка…" render
            NewMatch(showMenu: true);
        }

        void NewMatch(bool showMenu)
        {
            _physics?.Dispose(); _physics = null;
            foreach (Transform c in transform) Destroy(c.gameObject);
            _blockViews.Clear();
            _moleViews.Clear(); _anims.Clear(); _glints.Clear(); _projViews.Clear(); _islandViews.Clear(); _aimDots.Clear();
            foreach (var l in _hud.MoleLabels.Values) Destroy(l.gameObject);
            _hud.MoleLabels.Clear();

            int seed = System.Environment.TickCount;
            _rng = new System.Random(seed);
            var spawns = new List<SpawnPoint>();
            var mask = TwoTowersMap.Generate(seed, spawns, MolesPerTeam);
            _world = new World(mask, TwoTowersMap.WaterLevel);
            _world.InitWeather(_rng);
            int[] count = new int[2];
            foreach (var s in spawns)
                _world.AddMole(s.Team, Names[s.Team][count[s.Team]++], s.X, s.Y);

            BuildScenery(mask);
            _physics = new BlockPhysics(mask, transform);
            _world.Physics = _physics;
            foreach (var b in _world.Blocks) _blockViews[b] = new BlockView(b, transform);
            AddProps(mask);
            Decorate();
            _terrain = new GameObject("Terrain").AddComponent<TerrainRenderer>();
            _terrain.transform.SetParent(transform, false);
            _terrain.Init(mask);
            _vfx = new GameObject("Vfx").AddComponent<Vfx>();
            _vfx.transform.SetParent(transform, false);
            _weather = new GameObject("Weather").AddComponent<WeatherView>();
            _weather.transform.SetParent(transform, false);
            _weather.Init(_cam, _sky.GetComponent<SpriteRenderer>(), _sun, _hillViews, _cloudViews);
            _light = new GameObject("Lighting").AddComponent<Lighting>();
            _light.transform.SetParent(transform, false);
            _light.Init(_cam);
            _dayClock = (float)_rng.NextDouble() * 0.35f;
            DayTargets(_dayClock, out _night, out _dusk);
            _weather.SetWeather(_world.Weather);

            foreach (var m in _world.Moles)
            {
                var go = new GameObject(m.Name);
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Art.Mole(m.Team, 0); sr.sortingOrder = 20;
                _moleViews[m] = sr;
                _hud.MoleLabel(m.Id, Art.TeamColors[m.Team]);
            }
            _gun = NewSprite("Blaster", Art.Blaster, 21);
            _gun.enabled = false;
            _marker = NewSprite("Marker", Art.Triangle, 25);
            _marker.transform.localScale = new Vector3(16, 18, 1);
            _marker.transform.rotation = Quaternion.Euler(0, 0, -90);
            _powerRing = NewSprite("Power", Art.Circle, 24);
            _powerRing.enabled = false;
            for (int i = 0; i < 40; i++)
            {
                var d = NewSprite("Dot", Art.Circle, 26);
                d.transform.localScale = Vector3.one * 5f; d.enabled = false;
                _aimDots.Add(d);
            }

            _team = _rng.Next(2);
            _nextMole[0] = _nextMole[1] = 0;
            _hud.Loading.gameObject.SetActive(false);
            if (showMenu)
            {
                // Mode choice over the freshly built map.
                _phase = Phase.Menu;
                _active = _world.Moles[0];
                ShowMainMenu("Кротобум", new Color(1f, 0.78f, 0.3f), "Кроты против кротов. Выберите режим игры");
            }
            else
            {
                _hud.RestartGo.SetActive(false);
                BeginTurn();
            }
            _cam.transform.position = new Vector3(_active.X, _active.Y + 60, -10);
        }

        SpriteRenderer NewSprite(string name, Sprite s, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sortingOrder = order;
            return sr;
        }

        // ---------------- scenery ----------------

        void BuildScenery(TerrainMask mask)
        {
            // Sky gradient follows the camera: warm haze at the horizon, deep blue on top.
            var skyTex = new Texture2D(1, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++)
            {
                float t = y / 127f;
                Color c = t < 0.45f ? Color.Lerp(new Color(0.99f, 0.93f, 0.8f), new Color(0.6f, 0.8f, 0.97f), t / 0.45f)
                                    : Color.Lerp(new Color(0.6f, 0.8f, 0.97f), new Color(0.27f, 0.52f, 0.9f), (t - 0.45f) / 0.55f);
                skyTex.SetPixel(0, y, c);
            }
            skyTex.Apply();
            var sky = NewSprite("Sky", Sprite.Create(skyTex, new Rect(0, 0, 1, 128), new Vector2(0.5f, 0.5f), 1f), -100);
            _sky = sky.transform;
            _sun = NewSprite("Sun", Art.Sun, -99);

            // Three layers of hills with parallax and haze: far mountains, mid hills, near woods.
            _layers.Clear();
            _hillViews.Clear();
            // Background colours are muted towards the sky haze so towers and moles stand out in front.
            AddHills(mask, "Mountains", 11, 0.86f, -40f, Mute(new Color(0.56f, 0.64f, 0.82f), 0.45f), Mute(new Color(0.72f, 0.8f, 0.92f), 0.45f), 95, 55, ridged: true, snow: true, trees: 0, order: -95);
            AddHills(mask, "Hills", 23, 0.72f, 40f, Mute(new Color(0.42f, 0.62f, 0.6f), 0.35f), Mute(new Color(0.58f, 0.75f, 0.78f), 0.35f), 60, 35, ridged: false, snow: false, trees: 1, order: -92);
            AddHills(mask, "Woods", 37, 0.58f, 120f, Mute(new Color(0.32f, 0.55f, 0.38f), 0.22f), Mute(new Color(0.46f, 0.66f, 0.54f), 0.22f), 38, 22, ridged: false, snow: false, trees: 2, order: -90);
            _hills = _layers[_layers.Count - 1].T;

            // Water: back layer behind terrain, front layer in front with transparency.
            var wtex = new Texture2D(128, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 128; x++)
                {
                    float crest = 24 + 3 * Mathf.Sin(x / 128f * Mathf.PI * 4) + 1.2f * Mathf.Sin(x / 128f * Mathf.PI * 14);
                    Color c;
                    if (y > crest + 0.5f) c = Color.clear;
                    else if (y > crest - 2.5f) c = new Color(0.92f, 0.98f, 1f);
                    else
                    {
                        float k = (crest - y) / crest;
                        c = Color.Lerp(new Color(0.36f, 0.7f, 0.92f), new Color(0.18f, 0.45f, 0.78f), k);
                        if (Mathf.Abs(y - (crest - 7 - 2 * Mathf.Sin(x * 0.2f))) < 0.8f && Mathf.Sin(x * 0.09f) > 0.2f) c = Color.Lerp(c, Color.white, 0.45f);
                    }
                    wtex.SetPixel(x, y, c);
                }
            wtex.Apply();
            var wsprite = Sprite.Create(wtex, new Rect(0, 0, 128, 32), new Vector2(0.5f, 1f), 1f, 0, SpriteMeshType.FullRect);
            var back = NewSprite("WaterBack", wsprite, -5);
            back.drawMode = SpriteDrawMode.Tiled; back.size = new Vector2(mask.Width + 6000, 32);
            back.color = new Color(0.8f, 0.9f, 1f, 1f);
            back.transform.position = new Vector3(mask.Width / 2f, TwoTowersMap.WaterLevel + 18, 0);
            _waterBack = back.transform;
            var front = NewSprite("WaterFront", wsprite, 50);
            front.drawMode = SpriteDrawMode.Tiled; front.size = new Vector2(mask.Width + 6000, 32);
            front.color = new Color(1, 1, 1, 0.8f);
            front.transform.position = new Vector3(mask.Width / 2f, TwoTowersMap.WaterLevel + 4, 0);
            _waterFront = front.transform;
            var btex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                btex.SetPixel(0, y, Color.Lerp(new Color(0.05f, 0.18f, 0.4f, 0.97f), new Color(0.18f, 0.45f, 0.78f, 0.85f), Mathf.Pow(y / 63f, 3f)));
            btex.Apply();
            var body = NewSprite("WaterBody", Sprite.Create(btex, new Rect(0, 0, 1, 64), new Vector2(0.5f, 1f), 1f), 49);
            body.transform.position = new Vector3(mask.Width / 2f, TwoTowersMap.WaterLevel - 4, 0);
            body.transform.localScale = new Vector3(mask.Width + 6000, 1600f / 64f, 1);

            // Puffy clouds.
            _cloudViews.Clear();
            for (int i = 0; i < 14; i++)
            {
                var c = NewSprite("Cloud", Kenney.Sprite("bg_cloud" + (i % 8 + 1), 200f), -80);
                _cloudViews.Add(c);
                c.transform.position = new Vector3(Random.Range(-500f, mask.Width + 500f), Random.Range(1500f, 2500f), 0);
                c.transform.localScale = Vector3.one * Random.Range(1.1f, 2.2f);
                c.flipX = Random.value < 0.5f;
            }
        }

        struct Prop { public SpriteRenderer Sr; public int X, Y; }
        readonly List<Prop> _props = new List<Prop>();
        static readonly string[] PropNames = { "bg_tree", "bg_treePine", "bg_treeLong", "bg_bush1", "bg_bush2", "bg_bush3", "bg_bushAlt1", "bg_treeSmall_green2", "bg_fence" };

        /// <summary>Trees, bushes and fences on the ground between and around the towers.</summary>
        void AddProps(TerrainMask mask)
        {
            _props.Clear();
            for (int i = 0; i < 26; i++)
            {
                int x = Random.Range(60, mask.Width - 60);
                bool nearTower = false;
                foreach (var b in _world.Blocks) if (Mathf.Abs(b.X - x) < 70f) { nearTower = true; break; }
                if (nearTower) continue;
                int y = mask.Height - 1;
                while (y > TwoTowersMap.WaterLevel && !mask.Solid(x, y)) y--;
                if (y <= TwoTowersMap.WaterLevel + 12) continue;
                string n = PropNames[Random.Range(0, PropNames.Length)];
                bool small = n.Contains("bush") || n.Contains("Small") || n.Contains("fence");
                var tex = Kenney.Tex(n);
                if (tex == null) continue;
                float w = tex.width * (small ? Random.Range(0.45f, 0.6f) : Random.Range(0.5f, 0.75f));
                var sr = NewSprite("Prop", Kenney.Sprite(n, w, 0f), -1);
                sr.transform.position = new Vector3(x, y - 3, 0);
                sr.flipX = Random.value < 0.5f;
                _props.Add(new Prop { Sr = sr, X = x, Y = y });
            }
        }

        readonly List<(Transform t, float phase)> _flags = new List<(Transform, float)>();

        /// <summary>Furniture on the floors, lamps under them and team flags on the roofs.</summary>
        void Decorate()
        {
            _flags.Clear(); _lampGlows.Clear();
            var rnd = new System.Random(_world.Mask.Width + _world.Blocks.Count);
            Sprite[] floorProps = { Art.Table, Art.Chair, Art.Shelf, Art.Plant, Art.Crate };
            var roofTop = new Block[2];
            foreach (var b in _world.Blocks)
            {
                if (b.Broken || !_blockViews.TryGetValue(b, out var v)) continue;
                int team = b.X < _world.Mask.Width / 2f ? 0 : 1;
                if (b.Mat == Mat.Straw && (roofTop[team] == null || b.Y > roofTop[team].Y)) roofTop[team] = b;
                if (b.Layer != BlockLayer.Beam || b.IsStairs) continue;
                float w = v.Right - v.Left, h = v.Top - v.Bottom;
                if (w < h * 3f || w < 80f) continue; // floor slabs only
                // Furniture standing on the slab.
                int n = 1 + rnd.Next(2);
                for (int i = 0; i < n; i++)
                {
                    float x = Mathf.Lerp(v.Left + 30f, v.Right - 30f, (float)rnd.NextDouble());
                    var r = v.AddDecor(floorProps[rnd.Next(floorProps.Length)], new Vector2(x, v.Top - 1f), 1, rnd.Next(2) == 0);
                    r.color = new Color(0.92f, 0.92f, 0.95f);
                }
                // A lamp hanging from its underside, unless it is the ground floor.
                if (b.Y > TwoTowersMap.WaterLevel + 300 && rnd.Next(3) > 0)
                {
                    float lx = Mathf.Lerp(v.Left + 40f, v.Right - 40f, (float)rnd.NextDouble());
                    v.AddDecor(Art.Lamp, new Vector2(lx, v.Bottom), 1);
                    var glow = v.AddDecor(Art.Soft, new Vector2(lx, v.Bottom - 20f), 3);
                    glow.transform.localScale = new Vector3(70f, 60f, 1);
                    glow.color = new Color(1f, 0.85f, 0.45f, 0.22f);
                    _lampGlows.Add(glow);
                }
            }
            for (int team = 0; team < 2; team++)
            {
                var top = roofTop[team];
                if (top == null || !_blockViews.TryGetValue(top, out var v)) continue;
                float cx = (v.Left + v.Right) * 0.5f;
                v.AddDecor(Art.Pole, new Vector2(cx, v.Top - 6f), 1);
                var flag = v.AddDecor(Art.Flag(team), new Vector2(cx + 1.6f, v.Top + 49f), 1);
                _flags.Add((flag.transform, team * 1.7f));
            }
        }

        void WaveFlags()
        {
            float t = Time.time;
            foreach (var (tr, ph) in _flags)
                if (tr != null) tr.localScale = new Vector3(0.85f + 0.15f * Mathf.Sin(t * 5f + ph), 1f + 0.06f * Mathf.Sin(t * 7f + ph), 1);
        }

        // ---------------- time of day and lights ----------------

        Lighting _light;
        readonly List<SpriteRenderer> _glints = new List<SpriteRenderer>();
        float _dayClock, _night, _dusk;
        readonly List<SpriteRenderer> _lampGlows = new List<SpriteRenderer>();

        static float Bump(float c, float at, float width)
        {
            float d = Mathf.Abs(c - at); d = Mathf.Min(d, 1f - d);
            return Mathf.Exp(-d * d / (width * width));
        }

        /// <summary>A day lasts 14 turns: day, sunset, night, dawn.</summary>
        static void DayTargets(float c, out float night, out float dusk)
        {
            night = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 0.65f, c)) * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.86f, 0.94f, c)));
            dusk = Mathf.Clamp01(Bump(c, 0.52f, 0.06f) + Bump(c, 0.96f, 0.045f) * 0.8f) * (1f - night * 0.7f);
        }

        static string TimeOfDayName(float c)
        {
            DayTargets(c, out float n, out float d);
            if (n > 0.5f) return "Ночь";
            if (d > 0.4f) return c > 0.75f || c < 0.1f ? "Рассвет" : "Закат";
            return c < 0.3f ? "Утро" : "День";
        }

        void UpdateDaylight(float dt)
        {
            if (_light == null) return;
            DayTargets(_dayClock, out float nT, out float dT);
            float f = 1f - Mathf.Exp(-dt * 0.7f);
            _night = Mathf.Lerp(_night, nT, f); _dusk = Mathf.Lerp(_dusk, dT, f);
            _light.Night = _night; _light.Dusk = _dusk;
            _weather.Night = _night; _weather.Dusk = _dusk;
            if (_night + _dusk < 0.02f) return;

            Color warm = new Color(1f, 0.78f, 0.42f), fire = new Color(1f, 0.55f, 0.2f);
            foreach (var g in _lampGlows)
            {
                if (g == null || !g.gameObject.activeInHierarchy) continue;
                g.color = new Color(1f, 0.85f, 0.45f, 0.22f + 0.35f * _night);
                _light.Add(g.transform.position, 150f, warm, 1.2f);
            }
            foreach (var b in _world.Blocks) if (!b.Broken && b.Burning) _light.Add(new Vector2(b.X, b.Y), 90f + b.Radius, fire, 1f + 0.15f * Mathf.Sin(Time.time * 13f + b.Id));
            foreach (var g in _world.GroundFires) _light.Add(new Vector2(g.X, g.Y + 10), 75f, fire, 0.9f);
            foreach (var p in _world.Projectiles)
                _light.Add(new Vector2(p.X, p.Y), p.Type is WeaponType.Rocket or WeaponType.AirMissile or WeaponType.Drill or WeaponType.MegaBomb ? 70f : 35f, fire, 0.8f);
            foreach (var m in _world.Moles)
            {
                if (!m.Alive || m.Drowned) continue;
                // The miner's helmet lamp lights the way.
                _light.Add(new Vector2(m.X + m.Facing * 14f, m.Y + 22f), m == _active ? 95f : 55f, new Color(1f, 0.95f, 0.7f), m == _active ? 0.9f : 0.6f);
            }
        }

        /// <summary>Props whose ground was blown away topple into particles.</summary>
        void UpdateProps(DirtyRect d)
        {
            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var p = _props[i];
                if (p.X < d.XMin - 2 || p.X > d.XMax + 2 || p.Y < d.YMin - 2 || p.Y > d.YMax + 2) continue;
                if (_world.Mask.Solid(p.X, p.Y) || _world.Mask.Solid(p.X, p.Y - 1)) continue;
                _vfx.Debris(new Vector2(p.X, p.Y + 20), 14, new Color(0.25f, 0.6f, 0.3f));
                Destroy(p.Sr.gameObject);
                _props.RemoveAt(i);
            }
        }

        struct Layer { public Transform T; public float K, Y; }
        readonly List<Layer> _layers = new List<Layer>();
        readonly List<SpriteRenderer> _hillViews = new List<SpriteRenderer>();
        SpriteRenderer _sun;

        /// <summary>One tiling layer of hills: smooth or ridged profile, hazy towards the foot, snow caps or trees.</summary>
        static Color Mute(Color c, float k)
        {
            float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            var grey = new Color(g, g, g);
            return Color.Lerp(Color.Lerp(c, grey, k * 0.6f), new Color(0.78f, 0.86f, 0.95f), k * 0.6f);
        }

        void AddHills(TerrainMask mask, string name, int seed, float parallax, float yOff, Color top, Color haze,
                      float baseH, float amp, bool ridged, bool snow, int trees, int order)
        {
            const int W = 1024, H = 480, Foot = 280; const float ppu = 0.4f;
            var rnd = new System.Random(seed);
            int[] ks = ridged ? new[] { 2, 3, 5, 7, 11 } : new[] { 1, 2, 3, 5, 8 };
            float[] ph = new float[ks.Length], am = new float[ks.Length];
            for (int i = 0; i < ks.Length; i++) { ph[i] = (float)rnd.NextDouble() * 6.283f; am[i] = 1f / Mathf.Pow(ks[i], ridged ? 1.1f : 1.2f); }
            var hgt = new float[W];
            float mn = float.MaxValue, mx = float.MinValue;
            for (int x = 0; x < W; x++)
            {
                float v = 0;
                for (int i = 0; i < ks.Length; i++)
                {
                    float sn = Mathf.Sin(x * 6.2832f * ks[i] / W + ph[i]);
                    v += am[i] * (ridged ? 1f - Mathf.Abs(sn) : sn);
                }
                hgt[x] = v; mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v);
            }
            for (int x = 0; x < W; x++) hgt[x] = Foot + baseH + amp * 2f * ((hgt[x] - mn) / (mx - mn) - 0.5f);
            // Trees on the ridge: round crowns (woods) or little pines (hills).
            var top2 = (float[])hgt.Clone();
            if (trees > 0)
                for (int x = 0; x < W; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.02f, seed);
                    if (trees == 1 && n > 0.55f && x % 9 == 0)
                    {
                        float th = 14 + 10 * n;
                        for (int dx = -5; dx <= 5; dx++) { int xx = (x + dx + W) % W; top2[xx] = Mathf.Max(top2[xx], hgt[x] + th * (1f - Mathf.Abs(dx) / 5.5f)); }
                    }
                    else if (trees == 2 && n > 0.45f && x % 7 == 0)
                    {
                        float r = 7 + 6 * n;
                        for (int dx = -(int)r; dx <= r; dx++) { int xx = (x + dx + W) % W; top2[xx] = Mathf.Max(top2[xx], hgt[x] + r * 0.8f + Mathf.Sqrt(r * r - dx * dx)); }
                    }
                }
            // Rendered at twice the resolution so ridges stay crisp when the camera is close.
            const int S = 2; int TW = W * S, TH = H * S;
            var px = new Color32[TW * TH];
            for (int X = 0; X < TW; X++)
            {
                float x = X / (float)S; int xi = (int)x; float fx = x - xi; int xn = (xi + 1) % W;
                float hx = Mathf.Lerp(hgt[xi], hgt[xn], fx), sTop = Mathf.Lerp(top2[xi], top2[xn], fx);
                float slope = (hgt[(xi + 8) % W] - hgt[(xi + W - 8) % W]) / 16f;
                float hk = (hx - Foot - baseH + amp) / (2f * amp);   // 0 lowest .. 1 highest peak
                for (int Y = 0; Y < TH; Y++)
                {
                    float y = Y / (float)S;
                    if (y > sTop + 0.5f) continue;
                    float a = Mathf.Clamp01((sTop - y) * S + 0.5f);
                    float t = Mathf.Clamp01((y - Foot) / (baseH + amp));       // 0 at the foot, 1 at the ridge
                    Color c = Color.Lerp(haze, top, Mathf.SmoothStep(0, 1, t));
                    // Slopes facing the sun (left) are lighter.
                    float lit = 1f + Mathf.Clamp(-slope * 0.12f, -0.07f, 0.08f);
                    c = new Color(c.r * lit, c.g * lit, c.b * lit);
                    if (y > hx + 0.5f) c = Color.Lerp(top, new Color(0.18f, 0.36f, 0.28f), 0.3f);  // tree crowns
                    if (snow && hk > 0.55f && y > sTop - (6f + 14f * (hk - 0.55f)) - 3f * Mathf.Sin(x * 0.05f)) c = Color.Lerp(c, new Color(0.96f, 0.97f, 1f), 0.9f);
                    if (y > sTop - 1.2f) c = Color.Lerp(c, Color.white, 0.18f);  // sunlit rim
                    c.a = a;
                    px[Y * TW + X] = c;
                }
            }
            var tex = new Texture2D(TW, TH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px); tex.Apply(false, true);
            var sr = NewSprite(name, Sprite.Create(tex, new Rect(0, 0, TW, TH), new Vector2(0.5f, 0f), ppu * S, 0, SpriteMeshType.FullRect), order);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(mask.Width * 3f, H / ppu);
            _layers.Add(new Layer { T = sr.transform, K = parallax, Y = yOff - Foot / ppu });
            _hillViews.Add(sr);
        }

        // ---------------- turns ----------------

        void BeginTurn()
        {
            _active = PickMole(_team);
            if (_active == null) { GameOver(); return; }
            var before = _world.Weather;
            _world.NextTurnWeather(_rng);
            _weather.SetWeather(_world.Weather);
            _turnStartTime = Time.time;
            _timer = TurnTime;
            _shotFired = false;
            _followUser = false;
            _aiming = false;
            _phase = Phase.Curtain;
            ShowTurnCurtain();
            _hud.Curtain.SetActive(true);
            Sound.Ui("turn");
            Sound.I?.PlayMusic("battle");
            _hud.CurtainTitle.text = $"Ход: {Art.TeamNames[_team]}";
            _hud.CurtainTitle.color = Art.TeamColors[_team];
            _dayClock = (_dayClock + 1f / 14f) % 1f;
            string sky0 = TimeOfDayName(_dayClock);
            string sky = sky0 + ". " + (_world.Weather != before ? $"Погода меняется: {World.WeatherName(_world.Weather).ToLower()}" : $"Погода: {World.WeatherName(_world.Weather).ToLower()}");
            _hud.CurtainHint.text = $"Боец: {_active.Name}. Нажмите, чтобы начать ход\n{sky}. Дальше: {World.WeatherName(_world.Forecast).ToLower()}";
            _hud.RestartGo.SetActive(false);
            if (BotTurn)
            {
                _hud.CurtainTitle.text = $"Ход: {Art.TeamNames[_team]} (бот)";
                _hud.CurtainHint.text = $"Боец: {_active.Name}\n{sky}";
                _curtainAuto = 1.0f;
                _botStage = 0; _botWalked = false; _botTask = null;
            }
        }

        Mole PickMole(int team)
        {
            var list = _world.Moles.FindAll(m => m.Team == team && m.Alive);
            if (list.Count == 0) return null;
            var mole = list[_nextMole[team] % list.Count];
            _nextMole[team]++;
            return mole;
        }

        void EndTurn()
        {
            // Moles knocked to zero health become tombstones.
            foreach (var m in _world.Moles)
                if (m.Alive && m.Hp <= 0) { m.Alive = false; _vfx.Smoke(new Vector3(m.X, m.CenterY), 40); Sound.At("death", new Vector2(m.X, m.Y), 0.9f, 0.05f); }
            bool a = _world.Moles.Exists(m => m.Team == 0 && m.Alive);
            bool b = _world.Moles.Exists(m => m.Team == 1 && m.Alive);
            if (!a || !b) { GameOver(); return; }
            _team = 1 - _team;
            BeginTurn();
        }

        void GameOver()
        {
            _phase = Phase.GameOver;
            bool a = _world.Moles.Exists(m => m.Team == 0 && m.Alive);
            bool b = _world.Moles.Exists(m => m.Team == 1 && m.Alive);
            if (a == b) ShowMainMenu("Ничья!", Color.white, "Сыграем ещё?");
            else { int w = a ? 0 : 1; ShowMainMenu($"Победили {Art.TeamNames[w]}!", Art.TeamColors[w], "Башня соперника пала. Сыграем ещё?"); }
            Sound.Ui("victory");
        }

        void ShowMainMenu(string title, Color color, string hint)
        {
            _hud.Curtain.SetActive(true);
            _hud.Curtain.GetComponent<UnityEngine.UI.Image>().color = new Color(0.08f, 0.06f, 0.12f, 0.55f);
            _hud.CurtainTitle.text = title;
            _hud.CurtainTitle.color = color;
            _hud.CurtainTitle.fontSize = 120;
            _hud.CurtainPortrait.gameObject.SetActive(false);
            _hud.CurtainTitle.rectTransform.anchoredPosition = new Vector2(0, 230);
            _hud.CurtainHint.text = hint;
            _hud.CurtainHint.rectTransform.anchoredPosition = new Vector2(0, 110);
            _hud.RestartGo.SetActive(true);
            Sound.I?.PlayMusic("menu");
        }

        void ShowTurnCurtain()
        {
            _hud.Curtain.GetComponent<UnityEngine.UI.Image>().color = new Color(0.08f, 0.06f, 0.12f, 0.92f);
            _hud.CurtainTitle.fontSize = 90;
            _hud.CurtainPortrait.gameObject.SetActive(true);
            if (_active != null) _hud.CurtainPortrait.sprite = Art.Mole(_active.Team, Art.PoseHappy);
            _hud.CurtainTitle.rectTransform.anchoredPosition = new Vector2(0, 80);
            _hud.CurtainHint.rectTransform.anchoredPosition = new Vector2(0, -60);
        }

        // ---------------- pause and settings ----------------

        bool _settingsFromPause;

        void OpenSettings(bool fromPause)
        {
            _settingsFromPause = fromPause;
            _hud.PauseGo.SetActive(false);
            _hud.RefreshSettings();
            _hud.SettingsGo.SetActive(true);
            Sound.Ui("pop");
        }

        void SetPaused(bool on)
        {
            _hud.PauseGo.SetActive(on);
            Time.timeScale = on ? 0f : 1f;
            _aiming = false; _aimPointer = int.MinValue;
            Sound.Ui(on ? "pop" : "click");
        }

        /// <summary>Taps on the pause or settings panel. Returns true when one of them is open.</summary>
        bool HandlePanels()
        {
            if (!_hud.SettingsGo.activeSelf && !_hud.PauseGo.activeSelf) return false;
            foreach (var p in _ptrs)
            {
                if (!p.Began) continue;
                var s = p.Pos;
                if (_hud.SettingsGo.activeSelf)
                {
                    bool changed = true;
                    if (_hud.Hit(_hud.BtnMusic, s)) Settings.Music = !Settings.Music;
                    else if (_hud.Hit(_hud.BtnSfx, s)) Settings.Sfx = !Settings.Sfx;
                    else if (_hud.Hit(_hud.BtnVibro, s)) { Settings.Vibration = !Settings.Vibration; Sound.Vibrate(); }
                    else if (_hud.Hit(_hud.BtnShake, s)) Settings.Shake = !Settings.Shake;
                    else if (_hud.Hit(_hud.BtnHints, s)) Settings.Hints = !Settings.Hints;
                    else if (_hud.Hit(_hud.BtnMusicMinus, s)) Settings.MusicVolume = Mathf.Round(Settings.MusicVolume * 10 - 1) / 10f;
                    else if (_hud.Hit(_hud.BtnMusicPlus, s)) Settings.MusicVolume = Mathf.Round(Settings.MusicVolume * 10 + 1) / 10f;
                    else if (_hud.Hit(_hud.BtnSfxMinus, s)) Settings.SfxVolume = Mathf.Round(Settings.SfxVolume * 10 - 1) / 10f;
                    else if (_hud.Hit(_hud.BtnSfxPlus, s)) Settings.SfxVolume = Mathf.Round(Settings.SfxVolume * 10 + 1) / 10f;
                    else if (_hud.Hit(_hud.BtnSettingsDone, s))
                    {
                        _hud.SettingsGo.SetActive(false);
                        if (_settingsFromPause) _hud.PauseGo.SetActive(true);
                        changed = false;
                        Sound.Ui("click");
                    }
                    else changed = false;
                    if (changed) { _hud.RefreshSettings(); Sound.Ui("click"); }
                }
                else if (_hud.PauseGo.activeSelf)
                {
                    if (_hud.Hit(_hud.BtnResume, s)) SetPaused(false);
                    else if (_hud.Hit(_hud.BtnPauseSettings, s)) OpenSettings(true);
                    else if (_hud.Hit(_hud.BtnToMenu, s))
                    {
                        SetPaused(false);
                        _hud.Loading.gameObject.SetActive(true);
                        NewMatch(showMenu: true);
                    }
                }
                break;
            }
            return true;
        }

        // ---------------- frame ----------------

        void Update()
        {
            if (_phase == Phase.Loading || _world == null) return;
            UpdateTimeScale();
            float dt = Time.deltaTime;
            HandleInput();
            if (_phase == Phase.Curtain && BotTurn)
            {
                _curtainAuto -= dt;
                if (_curtainAuto <= 0) { _hud.Curtain.SetActive(false); _phase = Phase.Play; }
            }
            if (_phase == Phase.Play && BotTurn && !_shotFired) BotUpdate(dt);

            if (_phase == Phase.Play || _phase == Phase.Retreat)
            {
                _timer -= dt;
                if (_phase == Phase.Play && _timer <= 0) { _phase = Phase.Settle; _settleTime = 0; _aiming = false; }
                if (_phase == Phase.Retreat && _timer <= 0) { _phase = Phase.Settle; _settleTime = 0; }
                // A mole that drops to zero health (a fall, fire, its own blast) dies at once and the turn ends.
                if (_active != null && _active.Alive && _active.Hp <= 0)
                {
                    _active.Alive = false; _active.DigTime = 0;
                    Sound.At("death", new Vector2(_active.X, _active.Y), 0.9f, 0.05f);
                    _vfx.Smoke(new Vector3(_active.X, _active.CenterY), 40);
                }
                if (_active != null && !_active.Alive) { _phase = Phase.Settle; _settleTime = 0; _aiming = false; _aimPointer = int.MinValue; }
            }

            // Fixed-step simulation.
            _acc += Mathf.Min(dt, 0.1f);
            int ticks = 0;
            while (_acc >= World.Dt && ticks < 6)
            {
                bool control = _phase == Phase.Play || _phase == Phase.Retreat;
                int walk = control && !_aiming ? _walkDir : 0;
                _world.Step(control ? _active : null, walk, control && _jumpQueued, control && _flipQueued);
                _jumpQueued = _flipQueued = false;
                _acc -= World.Dt; ticks++;
            }

            if (_phase == Phase.Settle)
            {
                _settleTime = _world.IsSettled() ? _settleTime + dt : 0;
                _settleTotal += dt;
                // Safety net: never let a turn hang, whatever the physics does.
                // Let the player take in the damage before the next turn.
                if (_settleTime > 2.0f || _settleTotal > 14f) { _settleTotal = 0; EndTurn(); }
            }

            ConsumeEvents();
            UpdateViews(dt);
            UpdateCamera(dt);
            UpdateHud(dt);
        }

        void Fire()
        {
            if (_shotFired || _active == null || !_active.Alive || _active.Hp <= 0) return;
            if (_weapon == WeaponType.Dig)
            {
                // Digging is a move, not an attack: the turn goes on.
                if (_active.DigTime <= 0 && _active.Alive) _world.Fire(_active, _weapon, _aimAngle, _aimPower, 0);
                return;
            }
            _world.Fire(_active, _weapon, _aimAngle, _aimPower, _weapon == WeaponType.Dynamite ? 4 : _fuse);
            _hud.WeaponMenuGo.SetActive(false);
            var at = new Vector2(_active.X, _active.CenterY);
            if (_weapon is WeaponType.Rocket or WeaponType.Drill or WeaponType.MegaBomb) Sound.At("launch", at, 0.9f);
            else if (_weapon != WeaponType.Blaster) Sound.At("throw", at, 0.8f);
            _shotFired = true;
            _phase = Phase.Retreat;
            _timer = RetreatTime;
            _followUser = false;
            _vfx.Smoke(new Vector3(_active.X + Mathf.Cos(_aimAngle) * 16, _active.CenterY + Mathf.Sin(_aimAngle) * 16), 20);
        }

        void CallAirstrike(float x)
        {
            if (_shotFired || _active == null || !_active.Alive || _active.Hp <= 0) return;
            if (_weapon == WeaponType.Orbital) _world.OrbitalStrike(_active, x);
            else { _world.Airstrike(_active, x); Sound.Ui("launch", 0.6f); }
            _shotFired = true;
            _phase = Phase.Retreat;
            _timer = RetreatTime;
            _followUser = false;
            _hud.WeaponMenuGo.SetActive(false);
        }

        void ConsumeEvents()
        {
            foreach (var e in _world.Explosions)
            {
                _lastBlast = new Vector3(e.X, e.Y, 0); _lastBlastTime = Time.time;
                Color dirt = TerrainRenderer.ColorAt(_world.Mask, (int)e.X, (int)e.Y - (int)e.Radius - 6);
                if (dirt.a == 0) dirt = new Color(0.55f, 0.38f, 0.22f);
                _vfx.Explosion(new Vector2(e.X, e.Y), e.Radius, dirt);
                string boom = e.Radius < 45 ? "explosion_small" : e.Radius < 120 ? "explosion" : "explosion_big";
                Sound.At(boom, new Vector2(e.X, e.Y), 1f, 0.1f, 0.06f);
                _light?.Flash(new Vector2(e.X, e.Y), e.Radius * 3.2f + 80f, new Color(1f, 0.75f, 0.4f), 0.7f, 1.4f);
                if (e.Radius >= 90) { Sound.Vibrate(); SlowMo(e.Radius >= 200 ? 0.6f : 0.3f); _hud.Flash(e.Radius >= 200 ? 0.6f : 0.3f); }
            }
            _world.Explosions.Clear();

            foreach (var d in _world.Damages)
            {
                var m = _world.Moles[d.MoleId];
                _hud.Popup($"-{d.Amount}", new Vector3(m.X, m.Y + 30), Color.Lerp(Art.TeamColors[m.Team], Color.white, 0.35f));
                if (d.Amount >= 3) Sound.At("hurt", new Vector2(m.X, m.Y), 0.7f, 0.15f, 0.25f);
                Anim(m).HurtUntil = Time.time + 0.7f;
                if (d.Amount >= 40) SlowMo(0.35f);
                if (m.Team != _team && _active != null && _active.Alive) Anim(_active).HappyUntil = Time.time + 1.6f; // got one!
            }
            _world.Damages.Clear();

            foreach (var s in _world.Splashes) { _vfx.Splash(s.X, TwoTowersMap.WaterLevel, s.Size); Sound.At("splash", new Vector2(s.X, TwoTowersMap.WaterLevel), 0.6f + 0.4f * s.Size); }
            _world.Splashes.Clear();

            foreach (var f in _world.NewIslands)
            {
                if (f.Done)
                {   // tiny crumbs: just particles
                    _vfx.Debris(new Vector2(f.X, f.Y), Mathf.Min(20, f.Island.Count / 6 + 3), new Color(0.55f, 0.38f, 0.22f));
                    continue;
                }
                _islandViews[f] = MakeIslandView(f);
            }
            _world.NewIslands.Clear();

            foreach (var f in _world.LandedIslands)
                _vfx.Dust(new Vector2(f.X, f.Y - f.Radius * 0.5f), Mathf.Min(300f, f.Radius * 1.5f),
                    new Color(0.75f, 0.65f, 0.55f), shake: f.Island.Count > 3000);
            _world.LandedIslands.Clear();
            foreach (var b in _world.Breaks)
            {
                var c = TerrainRenderer.MatColor(b.Mat);
                string brk = b.Mat switch { Mat.Glass => "break_glass", Mat.Steel => "break_metal", Mat.Wood or Mat.Stairs or Mat.Straw => "break_wood", _ => "break_stone" };
                Sound.At(brk, new Vector2(b.X, b.Y), 0.8f, 0.12f, 0.08f);
                if (b.Mat == Mat.Glass) _vfx.Shards(new Vector2(b.X, b.Y), Mathf.Clamp((int)(b.Size / 25), 8, 30));
                else
                {
                    int kind = b.Mat is Mat.Wood or Mat.Stairs or Mat.Straw ? 1 : 0;
                    _vfx.Chunks(new Vector2(b.X, b.Y), Mathf.Clamp((int)(b.Size / 90), 6, 22), c, kind, Mathf.Clamp(Mathf.Sqrt(b.Size) * 0.4f, 8f, 40f));
                    _vfx.Dust(new Vector2(b.X, b.Y - 10), Mathf.Clamp(Mathf.Sqrt(b.Size) * 2f, 30f, 200f), Color.Lerp(c, Color.white, 0.4f), shake: false);
                }
            }
            _world.Breaks.Clear();
            foreach (var l in _world.Lightnings)
            {
                _weather.Lightning(l.X, l.Y);
                Sound.At("thunder", new Vector2(l.X, l.Y), 1f, 0.1f, 0.5f);
                _light?.Flash(new Vector2(l.X, l.Y), 900f, new Color(0.85f, 0.9f, 1f), 0.35f, 1.5f);
                _vfx.Shake = Mathf.Max(_vfx.Shake, 0.8f);
                _lastBlast = new Vector3(l.X, l.Y, 0); _lastBlastTime = Time.time;
            }
            _world.Lightnings.Clear();
            foreach (var b in _world.Beams)
            {
                Vector2 a = new Vector2(b.X0, b.Y0), e = new Vector2(b.X1, b.Y1);
                if (b.Orbital) { _vfx.Beam(a, e, 22f, new Color(1f, 0.95f, 0.85f), new Color(1f, 0.35f, 0.25f, 0.7f)); Sound.Ui("orbital"); Sound.Vibrate(); }
                else { _vfx.Beam(a, e, 7f, new Color(0.85f, 1f, 0.97f), new Color(0.2f, 1f, 0.8f, 0.75f)); Sound.At("blaster", a, 0.9f); }
                _lastBlast = new Vector3(b.X1, b.Y1, 0); _lastBlastTime = Time.time;
                Color bc = b.Orbital ? new Color(1f, 0.45f, 0.35f) : new Color(0.35f, 1f, 0.85f);
                float len = (e - a).magnitude;
                for (float d = 0; d <= len; d += 70f) _light?.Flash(Vector2.Lerp(a, e, d / Mathf.Max(1f, len)), b.Orbital ? 140f : 80f, bc, 0.5f, 1.1f);
            }
            _world.Beams.Clear();
            foreach (var d in _world.Digs)
            {
                Color dirt = TerrainRenderer.ColorAt(_world.Mask, (int)d.X, (int)d.Y - 16);
                if (dirt.a == 0) dirt = new Color(0.55f, 0.38f, 0.22f);
                _vfx.DigDust(new Vector2(d.X, d.Y), dirt);
                Sound.At("dig", new Vector2(d.X, d.Y), 0.6f, 0.15f, 0.3f);
            }
            _world.Digs.Clear();
            foreach (var p in _world.Bounces) Sound.At("bounce", new Vector2(p.X, p.Y), 0.6f, 0.15f, 0.06f);
            _world.Bounces.Clear();

            if (!_world.Dirty.IsEmpty) { UpdateProps(_world.Dirty); _terrain.Redraw(_world.Dirty); _world.Dirty = DirtyRect.Empty; }
        }

        SpriteRenderer MakeIslandView(FallingIsland f)
        {
            var isl = f.Island;
            var tmp = new TerrainMask(isl.Width + 6, isl.Height + 6);
            for (int y = 0; y < isl.Height; y++)
                for (int x = 0; x < isl.Width; x++)
                    tmp.Data[(y + 3) * tmp.Width + x + 3] = isl.Pixels[y * isl.Width + x];
            var tex = new Texture2D(tmp.Width, tmp.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[tmp.Width * tmp.Height];
            for (int y = 0; y < tmp.Height; y++)
                for (int x = 0; x < tmp.Width; x++)
                    px[y * tmp.Width + x] = TerrainRenderer.ColorAt(tmp, x, y);
            tex.SetPixels32(px); tex.Apply(false, true);
            // Pivot at the centre of mass so the sprite turns like the body.
            var pivot = new Vector2((f.Cx + 3) / tmp.Width, (f.Cy + 3) / tmp.Height);
            var sr = NewSprite("Island", Sprite.Create(tex, new Rect(0, 0, tmp.Width, tmp.Height), pivot, 1f, 0, SpriteMeshType.FullRect), 1);
            sr.transform.position = new Vector3(f.X, f.Y, 0);
            sr.transform.rotation = Quaternion.Euler(0, 0, f.Angle * Mathf.Rad2Deg);
            return sr;
        }

        /// <summary>Per-mole animation state (view only).</summary>
        sealed class MoleAnim { public float LastWalk = -9, HurtUntil, HappyUntil, NextBlink = 2, LandAt = -9, Spin; public bool WasGrounded = true; public SpriteRenderer Shadow; }
        readonly Dictionary<Mole, MoleAnim> _anims = new Dictionary<Mole, MoleAnim>();
        MoleAnim Anim(Mole m)
        {
            if (!_anims.TryGetValue(m, out var a)) { a = new MoleAnim { NextBlink = Time.time + Random.Range(1f, 4f) }; _anims[m] = a; }
            return a;
        }

        float _fireAcc;
        BlockPhysics _physics;
        readonly Dictionary<Block, BlockView> _blockViews = new Dictionary<Block, BlockView>();

        void UpdateViews(float dt)
        {
            float t = Time.time;
            foreach (var kv in _moleViews)
            {
                var m = kv.Key; var sr = kv.Value;
                if (m.Drowned) { sr.enabled = false; _hud.MoleLabel(m.Id, Color.white).gameObject.SetActive(false); continue; }
                var a = Anim(m);
                float rot = 0, squash = 1f;
                if (!m.Alive) { sr.sprite = Art.Tomb; sr.flipX = false; }
                else
                {
                    // Pick a frame: flying, walking, aiming, moods, blinking.
                    int pose = Art.PoseIdle;
                    if (m.Knocked || (!m.Grounded && m.VY < -150)) pose = Art.PoseScared;
                    else if (!m.Grounded) pose = Art.PoseJump;
                    else if (m.WalkingThisTick || t - a.LastWalk < 0.12f)
                    {
                        if (m.WalkingThisTick) a.LastWalk = t;
                        int f = (int)(t * 10) % 4;
                        pose = f == 0 ? Art.PoseWalk1 : f == 2 ? Art.PoseWalk2 : Art.PoseIdle;
                        rot = (f == 0 ? 3f : f == 2 ? -3f : 0f);
                    }
                    else if (t < a.HurtUntil) pose = Art.PoseHurt;
                    else if (t < a.HappyUntil) pose = Art.PoseHappy;
                    else if (_aiming && m == _active) pose = Art.PoseAim;
                    else if (_aiming && m.Team != _team && Mathf.Abs(m.X - _active.X) < 900) pose = Art.PoseScared; // scared of the aim
                    else if (t > a.NextBlink) { pose = Art.PoseBlink; if (t > a.NextBlink + 0.13f) a.NextBlink = t + Random.Range(2f, 5f); }
                    if (t < a.HurtUntil && pose != Art.PoseScared) pose = Art.PoseHurt;
                    sr.sprite = Art.Mole(m.Team, pose);
                    bool faceRight = m.Facing > 0;
                    if (_aiming && m == _active) faceRight = Mathf.Cos(_aimAngle) >= 0;
                    sr.flipX = !faceRight;
                    if (m.Knocked && !m.Grounded) { a.Spin += -m.VX * dt * 1.6f; rot = a.Spin; } else a.Spin = 0;
                    if (!faceRight) rot = -rot;
                    // Squash on landing, gentle breathing while idle.
                    if (m.Grounded && !a.WasGrounded) a.LandAt = t;
                    float land = t - a.LandAt;
                    squash = land < 0.25f ? 1f - 0.22f * Mathf.Sin(land / 0.25f * Mathf.PI) : 1f + 0.025f * Mathf.Sin(t * 3.2f + m.Id);
                    if (!m.Grounded) squash = 1f + Mathf.Clamp(m.VY / 2500f, -0.08f, 0.1f);
                    // Hurt: shake and flash.
                    sr.color = t < a.HurtUntil && (int)(t * 16) % 2 == 0 ? new Color(1f, 0.6f, 0.6f) : Color.white;
                }
                a.WasGrounded = m.Grounded;
                float shakeX = t < a.HurtUntil - 0.25f ? Mathf.Sin(t * 70f) * 1.5f : 0;
                sr.transform.position = new Vector3(m.X + shakeX, m.Y - 1, 0);
                sr.transform.rotation = Quaternion.Euler(0, 0, rot);
                sr.transform.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1);
                // Blob shadow on whatever is below.
                if (a.Shadow == null) { a.Shadow = NewSprite("MoleShadow", Art.Soft, 19); }
                float gy = m.Y; int guard = 0;
                if (!m.Grounded) while (guard++ < 60 && gy > TwoTowersMap.WaterLevel && !_world.SolidAt(m.X, gy - 1)) gy -= 3f;
                float hgt = m.Y - gy;
                a.Shadow.enabled = m.Alive && hgt < 170f && gy > TwoTowersMap.WaterLevel;
                a.Shadow.transform.position = new Vector3(m.X, gy + 1, 0);
                float sw = 32f * (1f - hgt / 220f);
                a.Shadow.transform.localScale = new Vector3(sw, sw * 0.28f, 1);
                a.Shadow.color = new Color(0.05f, 0.03f, 0.08f, 0.45f * (1f - hgt / 200f));

                var label = _hud.MoleLabel(m.Id, Art.TeamColors[m.Team]);
                label.gameObject.SetActive(m.Alive && _phase != Phase.Curtain);
                label.text = $"{m.Name}\n{m.Hp}";
                _hud.PlaceAtWorld(label.rectTransform, _cam, new Vector3(m.X, m.Y + 68));
            }

            // Active mole marker
            bool showMarker = _active != null && _active.Alive && (_phase == Phase.Play);
            _marker.enabled = showMarker && !_aiming;
            // The blaster is held in the mole's paws, pointing where it aims.
            bool gun = _active != null && _active.Alive && _weapon == WeaponType.Blaster && (_phase == Phase.Play || (_phase == Phase.Retreat && Time.time - _lastBlastTime < 0.6f));
            _gun.enabled = gun;
            if (gun)
            {
                float ang = _aiming || _shotFired ? _aimAngle : (_active.Facing > 0 ? 0f : Mathf.PI);
                bool left = Mathf.Cos(ang) < 0;
                _gun.flipY = left;
                _gun.transform.position = new Vector3(_active.X + Mathf.Cos(ang) * 4f, _active.CenterY + 1f, 0);
                _gun.transform.rotation = Quaternion.Euler(0, 0, ang * Mathf.Rad2Deg);
            }
            if (showMarker)
            {
                _marker.color = Art.TeamColors[_team];
                _marker.transform.position = new Vector3(_active.X, _active.Y + 72 + 6 * Mathf.Sin(t * 5), 0);
            }

            // Projectiles
            foreach (var p in _world.Projectiles)
            {
                if (!_projViews.TryGetValue(p, out var sr))
                {
                    var spr = p.Type switch
                    {
                        WeaponType.Rocket or WeaponType.AirMissile => Art.Rocket,
                        WeaponType.Dynamite => Art.Dynamite,
                        WeaponType.MegaBomb => Art.MegaBomb,
                        WeaponType.Drill => Art.Drill,
                        WeaponType.Molotov => Art.Bottle,
                        WeaponType.Cluster => Art.Cluster,
                        _ => Art.Grenade,
                    };
                    sr = NewSprite("Projectile", spr, 22);
                    if (p.Type == WeaponType.Bomblet) sr.transform.localScale = Vector3.one * 0.6f;
                    _projViews[p] = sr;
                }
                sr.transform.position = new Vector3(p.X, p.Y, 0);
                if (p.Type == WeaponType.Dynamite)
                {
                    sr.transform.rotation = Quaternion.identity;
                    if (Time.frameCount % 3 == 0) _vfx.Smoke(new Vector2(p.X, p.Y + 22), 6); // burning fuse
                }
                else if (p.Type == WeaponType.Rocket || p.Type == WeaponType.AirMissile || p.Type == WeaponType.Drill)
                {
                    sr.transform.rotation = Quaternion.Euler(0, 0, p.Angle * Mathf.Rad2Deg);
                    if (Time.frameCount % 2 == 0) _vfx.Smoke(new Vector2(p.X, p.Y) - new Vector2(Mathf.Cos(p.Angle), Mathf.Sin(p.Angle)) * 12, 10);
                }
                else sr.transform.Rotate(0, 0, -p.VX * dt * 3f);
            }
            var stale = new List<Projectile>();
            foreach (var kv in _projViews) if (!_world.Projectiles.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (var p in stale) { Destroy(_projViews[p].gameObject); _projViews.Remove(p); }

            // Falling islands
            var gone = new List<FallingIsland>();
            foreach (var kv in _islandViews)
            {
                if (kv.Key.Done) { gone.Add(kv.Key); continue; }
                kv.Value.transform.position = new Vector3(kv.Key.X, kv.Key.Y, 0);
                kv.Value.transform.rotation = Quaternion.Euler(0, 0, kv.Key.Angle * Mathf.Rad2Deg);
            }
            foreach (var f in gone) { Destroy(_islandViews[f].gameObject); _islandViews.Remove(f); }

            // Fire on burning blocks.
            _fireAcc += dt;
            if (_fireAcc > 0.06f)
            {
                _fireAcc = 0;
                foreach (var b in _world.Blocks)
                {
                    if (b.Broken || !b.Burning) continue;
                    var at = new Vector2(b.X, b.Y) + Random.insideUnitCircle * b.Radius * 0.6f;
                    _vfx.Flame(at, Mathf.Clamp(Mathf.Sqrt(b.Area) * 0.35f, 14f, 40f));
                }
                foreach (var f in _world.GroundFires)
                    if (Random.value < 0.7f) _vfx.Flame(new Vector2(f.X + Random.Range(-7f, 7f), f.Y + 4), Mathf.Lerp(10f, 22f, Mathf.Clamp01(f.Life / 3f)));
            }

            // Building blocks follow their bodies.
            foreach (var kv in _blockViews) kv.Value.Update();
            WaveFlags();

            // Aim preview
            if (_aiming && _active != null)
            {
                float seconds = (0.35f + 0.25f * _aimPower) * (_world.Weather == WeatherKind.Fog ? 0.55f : 1f); // fog hides the path
                _world.Predict(_active, _weapon, _aimAngle, _aimPower, seconds, _pred);
                for (int i = 0; i < _aimDots.Count; i++)
                {
                    bool on = i < _pred.Count;
                    _aimDots[i].enabled = on;
                    if (on)
                    {
                        _aimDots[i].transform.position = new Vector3(_pred[i].x, _pred[i].y, 0);
                        _aimDots[i].color = new Color(1, 1, 1, 1f - i / (float)_pred.Count * 0.6f);
                    }
                }
                _powerRing.enabled = true;
                _powerRing.color = new Color(1f, 1f - _aimPower, 0.2f, 0.35f);
                float r = 20 + 60 * _aimPower;
                _powerRing.transform.position = new Vector3(_active.X, _active.CenterY, 0);
                _powerRing.transform.localScale = Vector3.one * r * 2;
            }
            else
            {
                foreach (var d in _aimDots) d.enabled = false;
                _powerRing.enabled = false;
            }

            // Water bob
            float wave = Mathf.Sin(t * 1.3f) * 3f;
            _waterFront.position = new Vector3(_world.Mask.Width / 2f + Mathf.Sin(t * 0.7f) * 40f, TwoTowersMap.WaterLevel + 4 + wave, 0);
            _waterBack.position = new Vector3(_world.Mask.Width / 2f - Mathf.Sin(t * 0.5f) * 40f, TwoTowersMap.WaterLevel + 16 - wave, 0);
            // Glints dancing on the water.
            if (_glints.Count == 0)
                for (int i = 0; i < 28; i++) { var g = NewSprite("Glint", Kenney.Twinkle, 51); g.enabled = false; _glints.Add(g); }
            float half = _cam.orthographicSize * _cam.aspect;
            for (int i = 0; i < _glints.Count; i++)
            {
                var g = _glints[i];
                float cycle = 2.2f + (i % 5) * 0.37f, ph = (t + i * 0.61f) % cycle / cycle;
                float gx = _cam.transform.position.x - half + ((i * 0.618f) % 1f) * half * 2f + Mathf.Sin(t * 0.3f + i) * 30f;
                g.enabled = TwoTowersMap.WaterLevel > _cam.transform.position.y - _cam.orthographicSize - 20;
                g.transform.position = new Vector3(gx, TwoTowersMap.WaterLevel - 4 - (i % 4) * 7 + wave * 0.5f, 0);
                float k = Mathf.Sin(ph * Mathf.PI);
                g.transform.localScale = new Vector3(18f * k, 10f * k, 1);
                g.color = new Color(1f, 1f, 1f, 0.75f * k * (1f - _night * 0.6f));
            }
            _vfx.Wind = _world.Wind;
            _weather.Wind = _world.Wind;
            UpdateDaylight(dt);
        }

        // ---------------- camera ----------------

        void UpdateCamera(float dt)
        {
            if (!_followUser)
            {
                Vector3 target = _cam.transform.position;
                // What to watch, most exciting first: shots in the air, falling debris, moles
                // sent flying, then the blast site until the turn is over, then the active mole.
                Vector3? biggest = null; float bigMass = 0;
                foreach (var f in _world.Islands) if (f.Island.Count > bigMass) { bigMass = f.Island.Count; biggest = new Vector3(f.X, f.Y, 0); }
                foreach (var b in _world.Blocks)
                    if (!b.Broken && b.Awake && b.Speed > 80f && b.Mass > bigMass) { bigMass = b.Mass; biggest = new Vector3(b.X, b.Y, 0); }
                var flying = _world.Moles.Find(m => m.Knocked && !m.Grounded && !m.Drowned);
                bool afterShot = _shotFired || _phase == Phase.Settle;
                _autoWide = _world.Projectiles.Count > 0 || biggest != null || flying != null;
                if (_world.Projectiles.Count > 0) { var p = _world.Projectiles[0]; target = new Vector3(p.X, p.Y, 0); }
                else if (biggest != null) target = biggest.Value;
                else if (flying != null) target = new Vector3(flying.X, flying.Y, 0);
                else if (afterShot && _lastBlastTime > _turnStartTime) target = _lastBlast + new Vector3(0, 40, 0);
                else if (_active != null) target = new Vector3(_active.X + (_aiming ? Mathf.Cos(_aimAngle) * 120 : 0), _active.Y + 60, 0);
                _camTarget = target;
                var pos = Vector3.Lerp(_cam.transform.position, new Vector3(target.x, target.y, -10), 1f - Mathf.Exp(-dt * 4f));
                _cam.transform.position = pos;
            }
            float zoom = _autoWide && !_followUser ? Mathf.Max(_zoom, 360f) : _zoom;
            _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, zoom, 1f - Mathf.Exp(-dt * (_autoWide ? 3f : 6f)));
            ClampCamera();

            // Shake (visual only)
            Vector3 basePos = _cam.transform.position;
            if (_vfx.Shake > 0 && Settings.Shake)
            {
                float s = _vfx.Shake * 14f;
                _cam.transform.position = basePos + new Vector3(Random.Range(-s, s), Random.Range(-s, s), 0);
            }

            // Sky and hills follow with parallax.
            float h = _cam.orthographicSize, w = h * _cam.aspect;
            _sky.position = new Vector3(basePos.x, basePos.y, 0);
            _sky.localScale = new Vector3(w * 3f, h * 3f / 128f, 1);
            _sun.transform.position = new Vector3(basePos.x - w * 0.55f, basePos.y + h * 0.55f, 0);
            _sun.transform.localScale = Vector3.one * h * 0.32f;
            foreach (var l in _layers)
                l.T.position = new Vector3(basePos.x * l.K + _world.Mask.Width * (1 - l.K) * 0.5f, basePos.y * l.K + l.Y, 0);
        }

        void ClampCamera()
        {
            float h = _cam.orthographicSize, w = h * _cam.aspect;
            var p = _cam.transform.position;
            float W = _world.Mask.Width, H = _world.Mask.Height;
            p.x = w * 2 >= W + 400 ? W / 2 : Mathf.Clamp(p.x, w - 200, W + 200 - w);
            p.y = h * 2 >= H ? H / 2 : Mathf.Clamp(p.y, h - 60, H - h); // may dip under the sea floor line: more water, less empty sky
            p.z = -10;
            _cam.transform.position = p;
        }

        // ---------------- input ----------------

        struct Ptr { public int Id; public Vector2 Pos; public bool Began, Ended; }
        readonly List<Ptr> _ptrs = new List<Ptr>();

        void CollectPointers()
        {
            _ptrs.Clear();
            foreach (var t in Touch.activeTouches)
            {
                var ph = t.phase;
                _ptrs.Add(new Ptr
                {
                    Id = t.touchId, Pos = t.screenPosition,
                    Began = ph == UnityEngine.InputSystem.TouchPhase.Began,
                    Ended = ph == UnityEngine.InputSystem.TouchPhase.Ended || ph == UnityEngine.InputSystem.TouchPhase.Canceled
                });
            }
            if (_ptrs.Count == 0 && Mouse.current != null)
            {
                var m = Mouse.current;
                if (m.leftButton.isPressed || m.leftButton.wasReleasedThisFrame)
                    _ptrs.Add(new Ptr { Id = -1, Pos = m.position.ReadValue(), Began = m.leftButton.wasPressedThisFrame, Ended = m.leftButton.wasReleasedThisFrame });
                float scroll = m.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) _zoom = Mathf.Clamp(_zoom * (scroll > 0 ? 0.9f : 1.1f), 120f, 1300f);
            }
        }

        int _aimPointer = int.MinValue, _panPointer = int.MinValue;
        readonly HashSet<int> _uiPointers = new HashSet<int>();

        void HandleInput()
        {
            CollectPointers();
            _walkDir = 0;
            var kb = Keyboard.current;
            if (HandlePanels()) return;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && (_phase == Phase.Play || _phase == Phase.Retreat || _phase == Phase.Settle)) { SetPaused(true); return; }

            if (_phase == Phase.Curtain || _phase == Phase.GameOver || _phase == Phase.Menu)
            {
                foreach (var p in _ptrs)
                {
                    if (!p.Began) continue;
                    if (_phase == Phase.Menu || _phase == Phase.GameOver)
                    {
                        if (_hud.Hit(_hud.BtnSettings, p.Pos)) { OpenSettings(false); break; }
                        bool hot = _hud.Hit(_hud.BtnHotseat, p.Pos), bot = _hud.Hit(_hud.BtnVsBot, p.Pos);
                        if (!hot && !bot) continue;
                        Sound.Ui("click");
                        StartMode(bot);
                        break;
                    }
                    if (!BotTurn) { _hud.Curtain.SetActive(false); _phase = Phase.Play; }
                }
                if (_phase == Phase.Curtain && !BotTurn && kb != null && kb.spaceKey.wasPressedThisFrame) { _hud.Curtain.SetActive(false); _phase = Phase.Play; }
                return;
            }

            bool canAct = (_phase == Phase.Play || _phase == Phase.Retreat) && !BotTurn;

            // Pinch zoom with two non-UI fingers.
            var free = _ptrs.FindAll(p => !_uiPointers.Contains(p.Id) && p.Id != _aimPointer);
            if (free.Count >= 2)
            {
                float d = Vector2.Distance(free[0].Pos, free[1].Pos);
                if (_pinchDist > 0) _zoom = Mathf.Clamp(_zoom * _pinchDist / Mathf.Max(1, d), 120f, 1300f);
                _pinchDist = d;
                _panPointer = int.MinValue;
            }
            else _pinchDist = 0;

            foreach (var p in _ptrs)
            {
                if (p.Began)
                {
                    if (IsOverUi(p.Pos)) { _uiPointers.Add(p.Id); OnUiTap(p.Pos); }
                    else if (canAct && _phase == Phase.Play && !_shotFired && _aimPointer == int.MinValue && NearActive(p.Pos) && _weapon == WeaponType.Dynamite)
                        Fire(); // drop the dynamite at the mole's feet
                    else if (canAct && _phase == Phase.Play && !_shotFired && _aimPointer == int.MinValue && NearActive(p.Pos) && Weapons.Aimed(_weapon))
                    { _aimPointer = p.Id; _aiming = true; _aimScreen = p.Pos; _aimPower = 0; _hud.WeaponMenuGo.SetActive(false); }
                    else if (free.Count < 2)
                    {
                        _panPointer = p.Id; _lastPan = p.Pos;
                        _tapPointer = p.Id; _tapStart = p.Pos; _tapStartTime = Time.time;
                    }
                }

                if (_uiPointers.Contains(p.Id))
                {
                    if (canAct && _hud.Hit(_hud.BtnLeft, p.Pos)) _walkDir = -1;
                    if (canAct && _hud.Hit(_hud.BtnRight, p.Pos)) _walkDir = 1;
                }
                else if (p.Id == _aimPointer)
                {
                    UpdateAim(p.Pos);
                    if (p.Ended)
                    {
                        _aimPointer = int.MinValue; _aiming = false;
                        if (_aimPower > 0.06f && _phase == Phase.Play) Fire();
                    }
                }
                else if (p.Id == _panPointer && free.Count < 2)
                {
                    Vector2 delta = p.Pos - _lastPan;
                    if (delta.sqrMagnitude > 4f || _followUser)
                    {
                        float k = _cam.orthographicSize * 2f / Screen.height;
                        _cam.transform.position -= new Vector3(delta.x * k, delta.y * k, 0);
                        _followUser = true;
                        _lastPan = p.Pos;
                    }
                }

                if (p.Ended && p.Id == _tapPointer)
                {
                    _tapPointer = int.MinValue;
                    bool tap = Vector2.Distance(p.Pos, _tapStart) < Screen.height * 0.03f && Time.time - _tapStartTime < 0.5f;
                    if (tap) OnMapTap(p.Pos, canAct);
                }
                if (p.Ended)
                {
                    _uiPointers.Remove(p.Id);
                    if (p.Id == _panPointer) _panPointer = int.MinValue;
                }
            }
            if (_ptrs.Count == 0) { _uiPointers.Clear(); _panPointer = int.MinValue; if (_aimPointer != int.MinValue) { _aimPointer = int.MinValue; _aiming = false; } }

            // Keyboard (editor / desktop testing)
            if (kb != null && canAct)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) _walkDir = -1;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) _walkDir = 1;
                if (kb.enterKey.wasPressedThisFrame) _jumpQueued = true;
                if (kb.backspaceKey.wasPressedThisFrame) _flipQueued = true;
            }
        }

        bool IsOverUi(Vector2 s)
        {
            foreach (var b in _hud.BtnWeapons) if (_hud.Hit(b, s)) return true;
            return _hud.Hit(_hud.BtnLeft, s) || _hud.Hit(_hud.BtnRight, s) || _hud.Hit(_hud.BtnJump, s) ||
                   _hud.Hit(_hud.BtnWeapon, s) || _hud.Hit(_hud.BtnFuse, s) || _hud.Hit(_hud.BtnSkip, s) || _hud.Hit(_hud.BtnPause, s);
        }

        void OnMapTap(Vector2 screen, bool canAct)
        {
            if (_hud.WeaponMenuGo.activeSelf) { _hud.WeaponMenuGo.SetActive(false); return; }
            if (!canAct || _phase != Phase.Play || _shotFired || !Weapons.Targeted(_weapon)) return;
            var w = _cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10));
            CallAirstrike(w.x);
        }

        void OnUiTap(Vector2 s)
        {
            if (_hud.Hit(_hud.BtnPause, s)) { SetPaused(true); return; }
            if (BotTurn) return;
            bool canAct = _phase == Phase.Play || _phase == Phase.Retreat;
            if (_hud.Hit(_hud.BtnJump, s) && canAct)
            {
                if (_active != null && _active.Grounded) Sound.At("jump", new Vector2(_active.X, _active.Y), 0.7f);
                if (Time.time - _lastJumpTap < 0.3f) _flipQueued = true; else _jumpQueued = true;
                _lastJumpTap = Time.time;
            }
            if (_hud.Hit(_hud.BtnWeapon, s) && _phase == Phase.Play && !_shotFired)
            { _hud.WeaponMenuGo.SetActive(!_hud.WeaponMenuGo.activeSelf); Sound.Ui("pop"); return; }
            for (int i = 0; i < _hud.BtnWeapons.Length; i++)
                if (_hud.Hit(_hud.BtnWeapons[i], s) && _phase == Phase.Play && !_shotFired)
                { _weapon = Hud.MenuWeapons[i]; _hud.WeaponMenuGo.SetActive(false); Sound.Ui("select"); return; }
            if (_hud.Hit(_hud.BtnFuse, s) && _phase == Phase.Play)
            { _fuse = _fuse % 5 + 1; Sound.Ui("click"); }
            if (_hud.Hit(_hud.BtnSkip, s) && _phase == Phase.Play)
            { _phase = Phase.Settle; _settleTime = 0; _aiming = false; Sound.Ui("click"); }
        }

        bool NearActive(Vector2 screen)
        {
            if (_active == null || !_active.Alive) return false;
            Vector2 ms = _cam.WorldToScreenPoint(new Vector3(_active.X, _active.CenterY, 0));
            float px = Screen.height * 0.12f; // generous finger radius
            return Vector2.Distance(ms, screen) < px;
        }

        void UpdateAim(Vector2 finger)
        {
            Vector2 ms = _cam.WorldToScreenPoint(new Vector3(_active.X, _active.CenterY, 0));
            Vector2 pull = ms - finger; // slingshot: pull back to shoot forward
            float maxPull = Screen.height * 0.32f;
            float len = pull.magnitude;
            if (len < Screen.height * 0.03f) { _aimPower = 0; return; }
            _aimAngle = Mathf.Atan2(pull.y, pull.x);
            _aimPower = Mathf.Clamp01(len / maxPull);
            if (Mathf.Abs(Mathf.Cos(_aimAngle)) > 0.05f) _active.Facing = Mathf.Cos(_aimAngle) > 0 ? 1 : -1;
        }

        void StartMode(bool vsBot)
        {
            _vsBot = vsBot;
            if (_phase == Phase.Menu) { _hud.RestartGo.SetActive(false); BeginTurn(); }
            else { _hud.Loading.gameObject.SetActive(true); NewMatch(showMenu: false); }
        }

        // ---------------- computer opponent ----------------

        void BotUpdate(float dt)
        {
            switch (_botStage)
            {
                case 0: // think (off the main thread; the world is quiet during the turn)
                    if (!_active.Grounded) return;
                    var world = _world; var me = _active; var rng = new System.Random(_rng.Next()); bool walk = !_botWalked;
                    _botTask = System.Threading.Tasks.Task.Run(() => Bot.Plan(world, me, rng, 0.025f, walk));
                    _botStage = 1; _botT = 0;
                    break;
                case 1:
                    _botT += dt;
                    if (!_botTask.IsCompleted || _botT < 0.7f) return;
                    if (_botTask.IsFaulted) { Debug.LogException(_botTask.Exception); _botTask = null; _phase = Phase.Settle; _settleTime = 0; return; }
                    _botPlan = _botTask.Result; _botTask = null;
                    _botT = 0;
                    if (_botPlan.WalkDir != 0) { _botWalked = true; _botStage = 2; _botStill = 0; _botLastX = _active.X; }
                    else { _botStage = 3; _weapon = _botPlan.Weapon; _fuse = _botPlan.Fuse; }
                    break;
                case 2: // walk towards the enemy until stopped, then think again
                    _walkDir = _botPlan.WalkDir;
                    _botT += dt;
                    _botStill = Mathf.Abs(_active.X - _botLastX) < 0.01f ? _botStill + 1 : 0;
                    _botLastX = _active.X;
                    if (_botT > 4f || _botStill > 10) { _walkDir = 0; _botStage = 0; }
                    break;
                case 3: // show the aim, then shoot
                    _botT += dt;
                    _aiming = true;
                    _aimAngle = _botPlan.Angle;
                    _aimPower = _botPlan.Power * Mathf.Clamp01(_botT / 1.0f);
                    if (Mathf.Abs(Mathf.Cos(_aimAngle)) > 0.05f) _active.Facing = Mathf.Cos(_aimAngle) > 0 ? 1 : -1;
                    if (_botT > 1.3f) { _aiming = false; _aimPower = _botPlan.Power; Fire(); _botStage = 4; }
                    break;
            }
        }

        // ---------------- test hooks ----------------

        public bool IsReady => _phase != Phase.Loading && _world != null;
        public World SimWorld => _world;
        public Camera Cam => _cam;
        public Canvas HudCanvas => _hud.Root.GetComponent<Canvas>();
        public Mole ActiveMole => _active;
        public void DebugDismissCurtain()
        {
            if (_phase == Phase.Menu) StartMode(false);
            if (_phase == Phase.Curtain) { _hud.Curtain.SetActive(false); _phase = Phase.Play; }
        }
        public void DebugStartVsBot() { if (_phase == Phase.Menu) StartMode(true); }
        public bool IsBotTurn => BotTurn;
        public bool ShotFired => _shotFired;
        public bool IsAiming => _aiming;
        public void DebugNewMatch(bool vsBot) { _vsBot = vsBot; NewMatch(showMenu: false); }
        public void DebugSkip() { if (_phase == Phase.Play) { _phase = Phase.Settle; _settleTime = 0; _aiming = false; } }
        public int Team => _team;
        public void DebugAim(float angle, float power) { _aiming = true; _aimAngle = angle; _aimPower = power; }
        public void DebugFire(WeaponType w, float angle, float power) { _weapon = w; _aimAngle = angle; _aimPower = power; _aiming = false; Fire(); }
        public void DebugZoom(float size, Vector3 at) { _zoom = size; _cam.orthographicSize = size; _followUser = true; _cam.transform.position = new Vector3(at.x, at.y, -10); }
        public void DebugFollow() { _followUser = false; }
        public void DebugSettings(bool open) { if (open) OpenSettings(false); else _hud.SettingsGo.SetActive(false); }
        public void DebugPause(bool on) => SetPaused(on);
        public void DebugWeapon(WeaponType w, bool menu) { _weapon = w; _hud.WeaponMenuGo.SetActive(menu); }
        public void DebugOrbital(float x) { _weapon = WeaponType.Orbital; CallAirstrike(x); }
        public void DebugDayTime(float c) { _dayClock = c; DayTargets(c, out _night, out _dusk); }
        public void DebugWeather(WeatherKind k) { _world.Weather = k; _weather.SetWeather(k, instant: true); }
        public void DebugStrike(float x) { _world.Strike(x); }

        // ---------------- HUD ----------------

        void UpdateHud(float dt)
        {
            _hud.Timer.text = _phase == Phase.Settle ? "…" : Mathf.CeilToInt(Mathf.Max(0, _timer)).ToString();
            _hud.Timer.color = _phase == Phase.Retreat ? new Color(1f, 0.5f, 0.4f) : Color.white;
            _hud.TurnLabel.text = _active != null ? $"{Art.TeamNames[_team]}: {_active.Name}" : "";
            _hud.TurnLabel.color = Art.TeamColors[_team];

            float w = _world.Wind / 10f;
            _hud.WindBar.sizeDelta = new Vector2(Mathf.Abs(w) * 130f, 16);
            _hud.WindBar.anchoredPosition = new Vector2(w * 65f, 0);
            _hud.WindArrow.anchoredPosition = new Vector2(w * 130f + Mathf.Sign(w) * 14f, 0);
            _hud.WindArrow.localScale = new Vector3(w < 0 ? -1 : 1, 1, 1);
            _hud.WindArrow.gameObject.SetActive(Mathf.Abs(w) > 0.001f);
            _hud.WindLabel.text = (_world.Wind == 0 ? "Ветра нет" : $"Ветер {Mathf.Abs(_world.Wind)}") + " · " + World.WeatherName(_world.Weather);

            for (int t = 0; t < 2; t++)
            {
                int sum = 0, max = 0;
                foreach (var m in _world.Moles) if (m.Team == t) { max += 100; if (m.Alive) sum += m.Hp; }
                _hud.TeamBars[t].rectTransform.sizeDelta = new Vector2(360f * sum / Mathf.Max(1, max), 26);
                _hud.TeamBarLabels[t].text = $"{Art.TeamNames[t]}  {sum}";
            }

            _hud.WeaponLabel.text = Hud.WeaponName(_weapon);
            _hud.WeaponLabel.fontSize = _hud.WeaponLabel.text.Length > 13 ? 25 : 32;
            _hud.WeaponIcon.sprite = Art.WeaponIcon(_weapon);
            _hud.FuseGo.SetActive(_weapon == WeaponType.Grenade && !_hud.WeaponMenuGo.activeSelf);
            if (_phase != Phase.Play || _shotFired || BotTurn) _hud.WeaponMenuGo.SetActive(false);
            _hud.FuseLabel.text = $"Таймер {_fuse} с";

            string center = "";
            if (_phase == Phase.Play && !_aiming && !_shotFired && !BotTurn)
            {
                if (_weapon == WeaponType.Dynamite) center = "Нажмите на крота, чтобы поставить динамит";
                else if (_weapon == WeaponType.Airstrike) center = "Нажмите на карту, куда бить";
                else if (_weapon == WeaponType.Orbital) center = "Нажмите на карту: лазер ударит с орбиты";
                else if (_weapon == WeaponType.Dig) center = "Потяните от крота, куда копать (ход не кончается)";
                else if (_weapon == WeaponType.Blaster) center = "Луч прожигает дерево легко, бетон — с трудом";
                else if (_timer > TurnTime - 6f) center = "Тяните от крота назад, чтобы прицелиться";
            }
            if (!Settings.Hints) center = "";
            if (_aiming) center = $"Сила {Mathf.RoundToInt(_aimPower * 100)}%";
            if (_phase == Phase.Retreat) center = "Отбегайте!";
            _hud.Center.text = center;

            _hud.UpdatePopups(_cam, dt);
            UpdateAmbience();
        }

        int _lastTickSecond = -1;

        /// <summary>Fire crackle, fuse hiss and the last-seconds clock tick.</summary>
        float _slowUntil;
        /// <summary>A short slow-motion beat on a mighty hit (real seconds).</summary>
        void SlowMo(float seconds) { _slowUntil = Mathf.Max(_slowUntil, Time.unscaledTime + seconds); }

        void UpdateTimeScale()
        {
            if (_hud.PauseGo.activeSelf || _hud.SettingsGo.activeSelf && Time.timeScale == 0f) return;
            Time.timeScale = Time.unscaledTime < _slowUntil ? 0.3f : 1f;
        }

        void UpdateAmbience()
        {
            if (Sound.I == null) return;
            int fires = _world.GroundFires.Count;
            foreach (var b in _world.Blocks) if (!b.Broken && b.Burning) fires++;
            Sound.I.FireLevel = Mathf.Clamp01(fires / 6f) * (_phase == Phase.Menu || _phase == Phase.GameOver ? 0.3f : 1f);
            bool fuse = false;
            foreach (var p in _world.Projectiles) if (p.Type == WeaponType.Dynamite || p.Type == WeaponType.Grenade) { fuse = true; break; }
            Sound.I.FuseLevel = fuse ? 1f : 0f;
            int sec = Mathf.CeilToInt(_timer);
            if (_phase == Phase.Play && !BotTurn && sec <= 5 && sec > 0 && sec != _lastTickSecond) Sound.Ui("tick", 0.8f);
            _lastTickSecond = sec;
        }
    }
}
