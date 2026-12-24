using Krotoboom.Game;
using NUnit.Framework;
using UnityEngine;

namespace Krotoboom.Tests
{
    public class SoundTests
    {
        [Test]
        public void TheLimiterTakesTheTopsAndLeavesTheRestAlone()
        {
            var ear = new GameObject("Ear"); var limiter = ear.AddComponent<Limiter>(); var rnd = new System.Random(1);
            float[] Block(float loud) { var b = new float[2048]; for (int i = 0; i < b.Length; i++) b[i] = ((float)rnd.NextDouble() * 2 - 1) * loud; return b; }
            float Loudest(float[] b) { float m = 0; foreach (float v in b) m = Mathf.Max(m, Mathf.Abs(v)); return m; }
            void Same(string why)
            {
                float[] was = Block(.8f), now = (float[])was.Clone(); limiter.Run(now, 2);
                for (int i = 256; i < now.Length; i++) Assert.That(now[i], Is.EqualTo(was[i - 256]).Within(.01f), why);
            }
            Same("what fits passes as it is, 128 samples later");
            for (int n = 0; n < 50; n++)
            {
                var b = Block(n % 7 < 3 ? 3 : .1f); limiter.Run(b, 2);   // blasts that come and go
                Assert.That(Loudest(b), Is.LessThan(1), "three times too loud still fits");
                if (n % 7 == 2) Assert.That(Loudest(b), Is.GreaterThan(.8f), "and stays loud");
            }
            for (int n = 0; n < 50; n++) limiter.Run(Block(.1f), 2);
            Same("a second later everything is as loud as before");
            Object.DestroyImmediate(ear);
        }
    }
}
