using System.Collections;
using System.Collections.Generic;
using System.IO;
using Krotoboom.Core;
using Krotoboom.Game;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;

namespace Krotoboom.Tests
{
    /// <summary>
    /// The computer plays every day of the campaign against itself in the real game, from the title to the results.
    /// Any error or exception fails the test; warnings are listed. With KROTO_SHOTS set it also takes a picture now and then.
    /// KROTO_DAYS picks the days, e.g. "1+5+9"; KROTO_CRATE is the round in which a crate with a cyborg comes down.
    /// </summary>
    public class CampaignTest
    {
        static string Env(string n) => System.Environment.GetEnvironmentVariable(n);

        [UnityTest, Timeout(3600000)]
        public IEnumerator EveryDayPlaysToTheEnd()
        {
            string only = Env("KROTO_DAYS"), dir = Env("KROTO_SHOTS");
            if (string.IsNullOrEmpty(only)) Assert.Ignore("no KROTO_DAYS");
            var warnings = new Dictionary<string, int>();
            Application.LogCallback log = (s, _, t) => { if (t == LogType.Warning) { warnings.TryGetValue(s, out int n); warnings[s] = n + 1; } };
            Application.logMessageReceived += log;
            var kept = new Dictionary<int, int>();
            foreach (var l in Campaign.Days) kept[l.Day] = Progress.Mask(l.Day);
            Coach.Off = true;
            GameManager gm = null;
            for (int i = 0; i < 600 && (gm == null || !gm.IsReady); i++) { gm = Object.FindAnyObjectByType<GameManager>(); yield return null; }
            Assert.That(gm != null && gm.IsReady, "the game has started");
            bool draw = !string.IsNullOrEmpty(dir) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            var rt = new RenderTexture(1200, 540, 24); gm.Cam.enabled = false; gm.Cam.targetTexture = rt;
            var canvas = gm.HudCanvas; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = gm.Cam; canvas.planeDistance = 5; canvas.sortingOrder = 1000;
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; Time.captureFramerate = 60;
            string[] marks = { "Kroto.Step", "Kroto.Events", "Kroto.Moles", "Kroto.Blocks", "Kroto.Ground", "Kroto.Shots", "Kroto.Fx", "Kroto.Scenery", "Kroto.Light", "Kroto.Hud" };
            foreach (var part in only.Split('+'))
            {
                var day = Campaign.Days[int.Parse(part) - 1];
                int seed = int.TryParse(Env("KROTO_SEED"), out int sd) ? sd : 11;
                int.TryParse(Env("KROTO_CRATE"), out int crate); gm.DebugDemo(day, seed, crate);
                var rec = new ProfilerRecorder[marks.Length]; for (int i = 0; i < marks.Length; i++) rec[i] = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, marks[i], 1);
                var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
                double[] sum = new double[marks.Length], max = new double[marks.Length]; int[] when = new int[marks.Length];
                double garbage = 0, total = 0, worst = 0; int worstAt = 0, slow = 0, f = 0; string worstIs = "", used = ""; bool was = false;
                var seen = new HashSet<Talk.Line>(); int clouds = 0, bats = 0; bool flew = false;
                var lines = new Dictionary<HookLine, (float far, int ticks, bool cut)>();
                int plans = 0, may = 0; string thought = ""; gm.BotPlanned = (p, h) => { plans++; if (h) may++; thought += $" {(p.Way != null ? "crate" : p.WalkDir != 0 ? "walk" : p.Weapon.ToString())}{(h ? "+" : "")}:{p.Score:0}"; };
                yield return null; yield return null;
                for (; f < 60 * 60 * 14 && !gm.ResultShown; f++)
                {
                    if (gm.ShotFired && !was) used += gm.Weapon + " ";
                    was = gm.ShotFired;
                    foreach (var l in gm.SimWorld.Lines)
                    {
                        if (!lines.TryGetValue(l, out var way)) { used += $"[hook {l.Dist:0}] "; if (draw) Shot(gm, rt, Path.Combine(dir, $"hook{day.Day:00}_{lines.Count:00}.png")); }
                        if (l.Cut && !way.cut) used += "[cable gone] ";
                        way.cut |= l.Cut; foreach (var m in gm.SimWorld.Moles) if (m.Wire == l) { way.far = Mathf.Max(way.far, m.WireAt / l.Dist); way.ticks++; if (draw && way.ticks % 200 == 100) Shot(gm, rt, Path.Combine(dir, $"wire{day.Day:00}_{lines.Count:00}_{way.ticks:0000}.png")); }
                        lines[l] = way;
                    }
                    bool flies = gm.SimWorld.FlyingKeg != null; if (flies && !flew) { bats++; used += "[keg] "; if (draw) Shot(gm, rt, Path.Combine(dir, $"keg{day.Day:00}_{bats:00}.png")); }
                    flew = flies;
                    if (draw && f % 420 == 200) Shot(gm, rt, Path.Combine(dir, $"play{day.Day:00}_{f / 420:00}.png"));
                    foreach (var l in gm.TalkView.Lines) if (l.T > l.At(l.N) && l.T < l.End && seen.Add(l)) { clouds++; if (draw) Shot(gm, rt, Path.Combine(dir, $"say{day.Day:00}_{clouds:00}{l.Mood}.png")); }
                    yield return null;
                    double all = 0; string line = "";
                    for (int i = 0; i < marks.Length; i++)
                    {
                        double ms = rec[i].LastValue / 1e6; all += ms; sum[i] += ms; line += $" {marks[i].Substring(6)} {ms:0.0}";
                        if (ms > max[i]) { max[i] = ms; when[i] = f; }
                    }
                    garbage += gc.LastValue; total += all; if (all > 16) slow++;
                    if (all > worst) { worst = all; worstAt = f; worstIs = line; }
                }
                Assert.That(gm.ResultShown, $"day {day.Day} came to an end, now {gm.PhaseName} after {gm.TurnsOf(0)}+{gm.TurnsOf(1)} turns; unrest: {gm.SimWorld.Unrest(20)}");
                string text = $"[campaign] day {day.Day}: {gm.TurnsOf(0)}+{gm.TurnsOf(1)} turns, {f / 60f:0} s, {total / f:0.00} ms a frame, {slow} frames over 16 ms, worst {worst:0.0} at {worstAt} ({worstIs} ), garbage {garbage / 1024 / f:0.0} KB a frame; max:";
                for (int i = 0; i < marks.Length; i++) { text += $" {marks[i].Substring(6)} {sum[i] / f:0.00}/{max[i]:0.0}"; rec[i].Dispose(); }
                gc.Dispose();
                string said = $"; {clouds} clouds read:"; for (int i = 0; i < gm.TalkView.Count.Length; i++) said += $" {(Mood)i} {gm.TalkView.Count[i]}";
                text += said + $"; {gm.SimWorld.Moles.FindAll(m => m.Iron).Count} cyborgs; {bats} kegs batted; {plans} plans, {may} of them with hooks:{thought}; {lines.Count} hooks:";
                foreach (var l in lines) text += $" {l.Key.Dist:0} px walked {l.Value.far * 100:0}% {l.Value.ticks / 60f:0} s{(l.Value.cut ? " cut" : "")},";
                Debug.Log(text + "; " + used); TestContext.WriteLine(text + "; " + used);
                float end = Time.unscaledTime + 1.6f; while (Time.unscaledTime < end) yield return null;
                if (draw) Shot(gm, rt, Path.Combine(dir, $"play{day.Day:00}_end.png"));
            }
            foreach (var k in kept) Progress.Set(k.Key, k.Value);
            Application.logMessageReceived -= log;
            foreach (var w in warnings) TestContext.WriteLine($"warning x{w.Value}: {w.Key}");
            Time.captureFramerate = 0; Coach.Off = false; gm.Cam.targetTexture = null; gm.Cam.enabled = true; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        static void Shot(GameManager gm, RenderTexture rt, string file)
        {
            gm.Cam.Render();
            var was = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
            RenderTexture.active = was; File.WriteAllBytes(file, t.EncodeToPNG()); Object.Destroy(t);
        }
    }
}
