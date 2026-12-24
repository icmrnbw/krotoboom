using UnityEngine;

namespace Krotoboom.Game
{
    /// <summary>
    /// The last thing every sound goes through. A salvo or an air raid adds up to more than a loudspeaker can take, and the
    /// tops would be cut off with a crackle. The limiter hears a blast coming a few thousandths of a second ahead, turns
    /// everything down for it and then lets it come up again.
    /// </summary>
    public sealed class Limiter : MonoBehaviour
    {
        const int Ahead = 128;                               // samples, 2.7 ms
        public const float Top = .92f;
        const float Down = .036f, Up = .00016f;              // a sample: down within the time ahead, up again in an eighth of a second
        readonly float[] _late = new float[Ahead * 2];
        int _at, _held;
        float _gain = 1, _want = 1, _next = 1;

        /// <summary>Unity calls this on the sound thread with the finished mix.</summary>
        void OnAudioFilterRead(float[] data, int channels) => Run(data, channels);

        public void Run(float[] data, int channels)
        {
            if (channels != 2) return;
            for (int i = 0; i + 1 < data.Length; i += 2)
            {
                float l = data[i], r = data[i + 1], peak = Mathf.Max(Mathf.Abs(l), Mathf.Abs(r)), want = peak > Top ? Top / peak : 1;
                if (want <= _want) { _want = want; _next = 1; _held = Ahead; }
                else
                {
                    if (want < _next) _next = want;
                    if (--_held <= 0) { _want = _next; _next = 1; _held = Ahead; }
                }
                _gain += (_want - _gain) * (_want < _gain ? Down : Up);
                data[i] = _late[_at] * _gain; data[i + 1] = _late[_at + 1] * _gain;
                _late[_at] = l; _late[_at + 1] = r; _at = (_at + 2) % _late.Length;
            }
        }
    }
}
