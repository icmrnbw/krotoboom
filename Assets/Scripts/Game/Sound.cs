using System.Collections.Generic;
using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>Player settings kept between launches.</summary>
    public static class Settings
    {
        public static bool Music { get => PlayerPrefs.GetInt("music", 1) == 1; set { PlayerPrefs.SetInt("music", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool Sfx { get => PlayerPrefs.GetInt("sfx", 1) == 1; set { PlayerPrefs.SetInt("sfx", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static float MusicVolume { get => PlayerPrefs.GetFloat("musicVol", 0.6f); set { PlayerPrefs.SetFloat("musicVol", Mathf.Clamp01(value)); PlayerPrefs.Save(); } }
        public static float SfxVolume { get => PlayerPrefs.GetFloat("sfxVol", 0.9f); set { PlayerPrefs.SetFloat("sfxVol", Mathf.Clamp01(value)); PlayerPrefs.Save(); } }
        public static bool Vibration { get => PlayerPrefs.GetInt("vibro", 1) == 1; set { PlayerPrefs.SetInt("vibro", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool Shake { get => PlayerPrefs.GetInt("shake", 1) == 1; set { PlayerPrefs.SetInt("shake", value ? 1 : 0); PlayerPrefs.Save(); } }
        /// <summary>The computer of a free match: 0 = kind, 1 = usual, 2 = mean.</summary>
        public static int BotNerve { get => Mathf.Clamp(PlayerPrefs.GetInt("nerve", 1), 0, 2); set { PlayerPrefs.SetInt("nerve", value); PlayerPrefs.Save(); } }
        public static bool Hints { get => PlayerPrefs.GetInt("hints", 1) == 1; set { PlayerPrefs.SetInt("hints", value ? 1 : 0); PlayerPrefs.Save(); } }
    }

    /// <summary>
    /// Music and sound effects. The effects are synthesised by Tools/audio/gen_sfx.py, the music is written as scores in
    /// Tools/audio/gen_music.py and played by the FluidR3 GM sound bank (Frank Wen, MIT licence).
    /// Sounds in the world get quieter and pan with distance from the camera; name_2, name_3 are other takes of the same sound.
    /// </summary>
    public sealed class Sound : MonoBehaviour
    {
        public static Sound I { get; private set; }
        readonly Dictionary<string, AudioClip[]> _clips = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, int> _take = new Dictionary<string, int>();
        readonly List<AudioSource> _pool = new List<AudioSource>();
        readonly Dictionary<string, float> _last = new Dictionary<string, float>();
        AudioSource _musicA, _musicB, _fire, _fuse, _rain, _wind, _waves, _lava;
        string _track;
        float _fade = 1f, _wait, _duck = 1, _duckTo = 1, _duckUntil, _tape = 1;
        public Camera Cam;

        public static Sound Create()
        {
            if (I != null) return I;
            var go = new GameObject("Sound"); // not under the game root: that is cleared on every new match
            I = go.AddComponent<Sound>();
            var ear = Object.FindFirstObjectByType<AudioListener>();
            if (ear == null) ear = new GameObject("Ear").AddComponent<AudioListener>();
            ear.gameObject.AddComponent<Limiter>();
            return I;
        }

        void Awake()
        {
            _musicA = NewSource(true); _musicB = NewSource(true);
            _fire = NewSource(true); _fuse = NewSource(true); _rain = NewSource(true); _wind = NewSource(true); _waves = NewSource(true); _lava = NewSource(true);
            for (int i = 0; i < 24; i++) _pool.Add(NewSource(false));
            Resources.LoadAll<AudioClip>("Audio/Sfx"); // all at once at the start, so that no shot stumbles over loading
        }

        AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0; s.dopplerLevel = 0;
            return s;
        }

        /// <summary>A take of the sound, never the same twice in a row when there are several.</summary>
        AudioClip Clip(string name)
        {
            if (!_clips.TryGetValue(name, out var c))
            {
                var l = new List<AudioClip>();
                var one = Resources.Load<AudioClip>("Audio/Sfx/" + name);
                if (one == null) one = Resources.Load<AudioClip>("Audio/Music/" + name);
                if (one == null) Debug.LogWarning("[Krotoboom] missing sound " + name);
                for (int i = 2; one != null && l.Count < 8; i++) { l.Add(one); one = Resources.Load<AudioClip>($"Audio/Sfx/{name}_{i}"); }
                _clips[name] = c = l.ToArray();
            }
            if (c.Length == 0) return null;
            if (c.Length == 1) return c[0];
            _take.TryGetValue(name, out int was);
            int k = (was + Random.Range(1, c.Length)) % c.Length; _take[name] = k;
            return c[k];
        }

        /// <summary>Plays a UI / global sound.</summary>
        public static void Ui(string name, float vol = 1f, float pitch = 1f) => I?.PlayAt(name, null, vol, pitch);

        /// <summary>Plays a sound at a world point (x, y): quieter and panned when off-centre.</summary>
        public static void At(string name, Vector2 pos, float vol = 1f, float pitchJitter = 0.08f, float minGap = 0.03f, float pitch = 1f)
        {
            if (I == null) return;
            float now = Time.unscaledTime;
            if (I._last.TryGetValue(name, out var t) && now - t < minGap) return; // many at once: play one
            I._last[name] = now;
            I.PlayAt(name, pos, vol, pitch + Random.Range(-pitchJitter, pitchJitter));
        }

        void PlayAt(string name, Vector2? pos, float vol, float pitch)
        {
            if (!Settings.Sfx) return;
            var clip = Clip(name);
            if (clip == null) return;
            float pan = 0, k = 1;
            if (pos.HasValue) k = Near(pos.Value, out pan);
            AudioSource src = null;
            foreach (var s in _pool) if (!s.isPlaying) { src = s; break; }
            if (src == null) { src = _pool[0]; _pool.RemoveAt(0); _pool.Add(src); }
            src.clip = clip; src.pitch = pitch * Slowness(.62f); src.panStereo = pan;
            src.volume = vol * k * Settings.SfxVolume;
            src.Play();
        }

        /// <summary>How well a place is heard: 1 in the middle of the picture, less and less beside it.</summary>
        public float Near(Vector2 pos, out float pan)
        {
            pan = 0; if (Cam == null) return 1;
            Vector2 c = Cam.transform.position; float up = Mathf.Max(1, Cam.orthographicSize);
            float dx = (pos.x - c.x) / (up * Cam.aspect), dy = (pos.y - c.y) / up;
            pan = Mathf.Clamp(dx * .6f, -.8f, .8f);
            return Mathf.Clamp(1.25f - Mathf.Sqrt(dx * dx + dy * dy) * .45f, .15f, 1);
        }

        /// <summary>1 at normal speed, down to `low` in slow motion. The pause does not count.</summary>
        static float Slowness(float low) => Time.timeScale <= 0 ? 1f : Mathf.Lerp(low, 1f, Mathf.InverseLerp(.3f, 1f, Time.timeScale));

        /// <summary>The music steps back for a moment to let a blast through.</summary>
        public static void Duck(float to, float seconds)
        {
            if (I == null) return;
            I._duckTo = Mathf.Min(I._duckUntil > Time.unscaledTime ? I._duckTo : 1, to); I._duckUntil = Mathf.Max(I._duckUntil, Time.unscaledTime + seconds);
        }

        /// <summary>Switches the music track with a short crossfade; the new one may come in later.</summary>
        public void PlayMusic(string track, float wait = 0)
        {
            if (_track == track) return;
            _track = track;
            var next = _to == _musicA ? _musicB : _musicA;
            _from = _to; _to = next; _fromVol = _from != null ? _from.volume : 0;
            _to.Stop(); _to.clip = Clip(track); _to.volume = 0; _to.time = 0;
            _fade = 0; _wait = wait;
        }
        AudioSource _from, _to; float _fromVol;

        /// <summary>Crackling of fires, hiss of a fuse, rain, wind, open water and lava, while there are any.</summary>
        public float FireLevel, FuseLevel, RainLevel, WindLevel, WavesLevel, LavaLevel;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float mv = Settings.Music ? Settings.MusicVolume * 0.8f : 0f;
            _duck = Mathf.MoveTowards(_duck, Time.unscaledTime < _duckUntil ? _duckTo : 1f, dt * (Time.unscaledTime < _duckUntil ? 9f : 1.1f));
            _tape = Mathf.MoveTowards(_tape, Slowness(.7f), dt * 2.4f);
            if (_from != null && _from.isPlaying)
            {
                _from.volume = Mathf.MoveTowards(_from.volume, 0, dt * Mathf.Max(.05f, _fromVol) / .9f);
                if (_from.volume <= 0) _from.Stop();
            }
            if (_to != null)
            {
                if (_wait > 0) _wait -= dt;
                else
                {
                    if (!_to.isPlaying && mv > 0 && _to.clip != null && _to.clip.loadState != AudioDataLoadState.Loading) _to.Play();
                    if (_to.isPlaying) _fade = Mathf.Min(1f, _fade + dt / 1.2f);
                }
                _to.volume = mv * _fade * _duck; _to.pitch = _tape;
            }
            Loop(_fire, "fire_loop", Settings.Sfx ? FireLevel * Settings.SfxVolume * 0.3f : 0f, dt);
            Loop(_fuse, "fuse", Settings.Sfx ? FuseLevel * Settings.SfxVolume * 0.5f : 0f, dt);
            Loop(_rain, "rain_loop", Settings.Sfx ? RainLevel * Settings.SfxVolume * 0.5f : 0f, dt);
            Loop(_wind, "wind_loop", Settings.Sfx ? WindLevel * Settings.SfxVolume * 0.35f : 0f, dt);
            Loop(_waves, "waves_loop", Settings.Sfx ? WavesLevel * Settings.SfxVolume * 0.45f : 0f, dt);
            Loop(_lava, "lava_loop", Settings.Sfx ? LavaLevel * Settings.SfxVolume * 0.2f : 0f, dt);
        }

        void Loop(AudioSource s, string clip, float target, float dt)
        {
            if (target > 0.01f && !s.isPlaying) { s.clip = Clip(clip); s.volume = 0; s.Play(); }
            s.volume = Mathf.MoveTowards(s.volume, target, dt * 2f);
            if (s.isPlaying && s.volume <= 0.001f && target <= 0.01f) s.Stop();
        }

        /// <summary>A short buzz on the phone, if the player allows it: how long in milliseconds and how strong from 0 to 1.</summary>
        public static void Vibrate(int ms = 40, float strength = .5f)
        {
            if (!Settings.Vibration || Application.isEditor) return;
#if UNITY_ANDROID
            try
            {
                if (_buzzer == null)
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var act = player.GetStatic<AndroidJavaObject>("currentActivity");
                    _buzzer = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                using var effects = new AndroidJavaClass("android.os.VibrationEffect"); // Android 8 and later
                using var one = effects.CallStatic<AndroidJavaObject>("createOneShot", (long)Mathf.Clamp(ms, 5, 400), Mathf.Clamp((int)(strength * 255), 1, 255));
                _buzzer.Call("vibrate", one);
            }
            catch (System.Exception) { Handheld.Vibrate(); } // the plain long buzz also makes Unity ask for the permission
#elif UNITY_IOS
            Handheld.Vibrate();
#endif
        }
#if UNITY_ANDROID
        static AndroidJavaObject _buzzer;
#endif
    }
}
