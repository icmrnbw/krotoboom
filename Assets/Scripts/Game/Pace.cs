using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Krotoboom.Game
{
    /// <summary>
    /// Keeps the game fluent on a weak phone. When the frames come too slowly although the game itself is quick, it is the
    /// millions of dots on the screen that take so long. Then the scene, never the words and buttons, is drawn a little
    /// coarser. Later it tries finer again: the phone may only have been busy with something else.
    /// </summary>
    public sealed class Pace
    {
        public static readonly float[] Scales = { 1, .85f, .72f, .6f };
        const float Look = 2f, Slow = 1 / 50f;          // seconds; two looks in a row decide
        readonly System.Action<float> _apply;
        readonly float[] _each = new float[Scales.Length];
        float _time, _work;
        int _n, _step, _slow, _fluent, _rest, _patience = 15, _pause = 60;

        public Pace(System.Action<float> apply) => _apply = apply;
        public float Scale => Scales[_step];

        /// <summary>Once a frame: how long the last one took, and how much of that the game itself was at work.</summary>
        public void Tick(float frame, float work)
        {
            if (frame > .25f) return;                   // loading, or back from another app
            _time += frame; _work += work; _n++;
            if (_time < Look) return;
            float each = _time / _n, own = _work / _n; _time = _work = _n = 0;
            if (_rest > 0) { _rest--; return; }
            if (own > each * .5f) { _slow = 0; return; } // houses fall: a coarser picture would not help
            if (each < Slow) Fluent(); else if (++_slow == 2) TooSlow(each);
        }

        void TooSlow(float each)
        {
            _slow = _fluent = 0; _each[_step] = each;
            if (_step < Scales.Length - 1) { Set(_step + 1); return; }
            // As coarse as it gets. Back to the finest one that was about as quick: all the way if none of them helped.
            float least = Mathf.Min(_each); int best = 0;
            while (_each[best] > least * 1.06f) best++;
            Set(best); _rest = _pause; _pause *= 2;
        }

        void Fluent()
        {
            _slow = 0;
            if (_step == 0 || ++_fluent < _patience) return;
            _fluent = 0; _patience *= 2; Set(_step - 1);
        }

        void Set(int step) { _step = step; _apply(Scale); }

        /// <summary>The scene is drawn with this many dots per dot of the screen; the interface is laid over it in full.</summary>
        public static void Draw(float scale) { if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a) a.renderScale = scale; }
    }
}
