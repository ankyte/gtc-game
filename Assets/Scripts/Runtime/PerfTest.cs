using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GheeTown
{
    /// <summary>Stopwatches round every step of Unity's own loop, so that a slow frame can say what was slow in it. Only the tests put them in.</summary>
    public static class LoopClock
    {
        static readonly List<string> names = new(); static double[] now, before, sum; static long[] at; static int frames; static readonly double Ms = 1000.0 / Stopwatch.Frequency; public static bool In => now != null;
        public static void Install()
        {
            if (In) return; var loop = PlayerLoop.GetCurrentPlayerLoop(); for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                ref var top = ref loop.subSystemList[i]; if (top.subSystemList == null) continue; var l = new List<PlayerLoopSystem>(); if (i == 0) l.Add(new PlayerLoopSystem { type = typeof(LoopClock), updateDelegate = Flip });
                foreach (var s in top.subSystemList) { int id = names.Count; names.Add(top.type.Name + "." + s.type.Name); l.Add(new PlayerLoopSystem { type = typeof(LoopClock), updateDelegate = () => at[id] = Stopwatch.GetTimestamp() }); l.Add(s); l.Add(new PlayerLoopSystem { type = typeof(LoopClock), updateDelegate = () => now[id] += (Stopwatch.GetTimestamp() - at[id]) * Ms }); } top.subSystemList = l.ToArray();
            }
            int n = names.Count; now = new double[n]; before = new double[n]; sum = new double[n]; at = new long[n]; PlayerLoop.SetPlayerLoop(loop);
        }
        static void Flip() { (now, before) = (before, now); Array.Clear(now, 0, now.Length); for (int i = 0; i < sum.Length; i++) sum[i] += before[i]; frames++; }
        public static void Reset() { Array.Clear(sum, 0, sum.Length); frames = 0; }
        /// <summary>What took longest in the frame before this one.</summary>
        public static string Worst(int n) => string.Join("; ", Enumerable.Range(0, before.Length).OrderByDescending(i => before[i]).Take(n).Select(i => $"{names[i]} {before[i]:0.0}"));
        public static IEnumerable<(string name, double ms)> Mean() => Enumerable.Range(0, sum.Length).Select(i => (names[i], sum[i] / Mathf.Max(1, frames))).OrderByDescending(q => q.Item2);
    }

    /// <summary>Runs last in every frame and writes down how it went. It can also take over the ticking of all scripts, to time them kind by kind.</summary>
    [DefaultExecutionOrder(32000)]
    public class FrameProbe : MonoBehaviour
    {
        public class Tick { public string name; public Action go; public MonoBehaviour who; public int order; } public class Bill { public double ms; public long bytes; public int calls; }
        public readonly List<Tick>[] ticks = { new(), new(), new() }; public readonly Dictionary<string, Bill> bills = new(); public int billed; readonly FrameTiming[] ft = new FrameTiming[1]; int steps; public double cpu, main, render, gpu, dtSum; public int n; public List<string> rows; public Func<(Vector3 at, float speed)> subject; public Action load; int gcWas;
        public void Zero() { cpu = main = render = gpu = dtSum = 0; n = 0; } public string Mean => n == 0 ? "no data" : $"frame {dtSum / n:0.00}  main {main / n:0.00}  render {render / n:0.00}  gpu {gpu / n:0.00} ms";
        void Do(int k) { var sw = Stopwatch.GetTimestamp(); foreach (var t in ticks[k]) { if (!t.who || !t.who.gameObject.activeInHierarchy) continue; long a = Stopwatch.GetTimestamp(), m = GC.GetAllocatedBytesForCurrentThread(); t.go(); if (!bills.TryGetValue(t.name, out var b)) bills[t.name] = b = new Bill(); b.ms += (Stopwatch.GetTimestamp() - a) * 1000.0 / Stopwatch.Frequency; b.bytes += GC.GetAllocatedBytesForCurrentThread() - m; b.calls++; } }
        void FixedUpdate() { steps++; Do(0); } void Update() { load?.Invoke(); Do(1); }
        void LateUpdate()
        {
            Do(2); if (ticks[1].Count > 0) billed++; FrameTimingManager.CaptureFrameTimings(); bool got = FrameTimingManager.GetLatestTimings(1, ft) > 0; var f = ft[0]; if (got) { cpu += f.cpuFrameTime; main += f.cpuMainThreadFrameTime; render += f.cpuRenderThreadFrameTime; gpu += f.gpuFrameTime; } dtSum += Time.unscaledDeltaTime * 1000; n++; int gc = GC.CollectionCount(0);
            if (rows != null) { var c = Game.I.cam.transform; var (p, v) = subject(); var w = Game.I.cam.cam.WorldToViewportPoint(p); float dt = Time.unscaledDeltaTime * 1000; var e = c.eulerAngles; rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1:0.000},{2:0.000},{3},{4:0.00},{5:0.00},{6:0.00},{7:0.0000},{8:0.0000},{9:0.0000},{10:0.000},{11:0.000},{12:0.0000},{13:0.0000},{14:0.0000},{15:0.00000},{16:0.00000},{17:0.0000},{18:0.00},{19},{20},{21:0.00}", Time.frameCount, dt, Time.deltaTime * 1000, steps, f.cpuMainThreadFrameTime, f.cpuRenderThreadFrameTime, f.gpuFrameTime, c.position.x, c.position.y, c.position.z, e.y, e.x, p.x, p.y, p.z, w.x, w.y, w.z, v, gc - gcWas, dt > 21 ? LoopClock.Worst(4) : "", f.cpuMainThreadPresentWaitTime)); }
            gcWas = gc; steps = 0;
        }
        public const string Head = "frame,dt,delta,steps,main,render,gpu,cx,cy,cz,yaw,pitch,px,py,pz,vx,vy,vz,speed,gc,slow,wait";
    }

    /// <summary>Where the time of a frame goes. "costs" prices every script and every part of the picture with the brakes off. "pace" plays with vsync, as the player does, and writes down every single frame.</summary>
    public partial class AutoTest
    {
        FrameProbe probe; static UniversalRenderPipelineAsset Pipe => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        void Clocks() { LoopClock.Install(); probe = new GameObject("Probe").AddComponent<FrameProbe>(); Say($"INFO  {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height} {Screen.fullScreenMode}, {Screen.currentResolution.refreshRateRatio.value:0.##} Hz, battery {SystemInfo.batteryStatus} {SystemInfo.batteryLevel:0.00}, frame timing {FrameTimingManager.IsFeatureEnabled()}, display link {Environment.GetEnvironmentVariable("UNITY_USE_METAL_DISPLAY_LINK") ?? "as built"}"); }
        /// <summary>The longest stretch of wide road that a car can follow without a sharp turn, or of narrow lanes for someone on foot.</summary>
        List<Vector2> LongRoad(bool lane = false)
        {
            var g = Game.I; var R = g.roads; var W = g.world; List<Vector2> best = null; float most = 0; bool Ok(int e) => lane ? W.edges[e].width is > 1.8f and < 4.4f && WorldData.Inside(W.region, R.P(W.edges[e].a)) && g.rail.Off(R.P(W.edges[e].a)) > 30 : W.edges[e].width >= WorldData.Wide && !R.blocked[e] && R.Traffic(e); foreach (int e0 in lane ? R.walkEdges : R.driveEdges) foreach (bool rev in new[] { false, true })
            {
                var q = W.edges[e0]; if (!Ok(e0) || rev && q.oneway) continue; int a = rev ? q.b : q.a, b = rev ? q.a : q.b; var l = new List<Vector2> { R.P(a), R.P(b) }; float len = R.Length(e0); var seen = new HashSet<int> { e0 }; while (true) { var d = (R.P(b) - R.P(a)).normalized; int to = -1, by = -1; float turn = lane ? 62 : 24; foreach (var h in R.From(b)) { if (seen.Contains(h.edge) || !Ok(h.edge) || W.edges[h.edge].oneway && W.edges[h.edge].a != b) continue; float x = Vector2.Angle(d, R.P(h.to) - R.P(b)); if (x < turn) { turn = x; to = h.to; by = h.edge; } } if (to < 0) break; seen.Add(by); len += R.Length(by); a = b; b = to; l.Add(R.P(b)); } if (len > most) { most = len; best = l; }
            }
            Say($"INFO  long {(lane ? "lane" : "road")} {most:0} m, {best.Count} corners, from {best[0]} to {best[^1]}"); return best;
        }
        static Vector2 Along(List<Vector2> l, float s, out Vector2 dir) { for (int i = 0; i + 1 < l.Count; i++) { float m = (l[i + 1] - l[i]).magnitude; dir = (l[i + 1] - l[i]) / Mathf.Max(m, .01f); if (s <= m || i == l.Count - 2) return l[i] + dir * s; s -= m; } dir = Vector2.up; return l[^1]; }
        static float Where(List<Vector2> l, Vector2 p) { float best = 1e9f, r = 0, s = 0; for (int i = 0; i + 1 < l.Count; i++) { var d = l[i + 1] - l[i]; float t = Mathf.Clamp01(Vector2.Dot(p - l[i], d) / d.sqrMagnitude), q = (l[i] + d * t - p).sqrMagnitude, m = d.magnitude; if (q < best) { best = q; r = s + m * t; } s += m; } return r; }

        // ---------------------------------------------------------------- costs
        IEnumerator Costs()
        {
            var g = Game.I; Clocks(); g.balance = false; var road = LongRoad(); Along(road, 40, out var d0); var p0 = Along(road, 40, out d0); var lanes = LongRoad(true); var q0 = Along(lanes, 20, out var e0);
            Sky(13, 1); yield return Go(q0.X0Z(), e0.X0Z()); yield return new WaitForSeconds(4); yield return Prices("lane, on foot", true);
            Sky(11, 1); yield return Go((p0 + new Vector2(-d0.y, d0.x) * 2.4f).X0Z(), d0.X0Z()); yield return new WaitForSeconds(4); yield return Shot("P_day"); yield return Ticks("day, on foot"); yield return Prices("day, on foot");
            g.player.Board(g.car); var v = g.car; v.rb.position = v.transform.position = (p0 + new Vector2(-d0.y, d0.x) * 1.4f).X0Z(.2f); v.rb.rotation = v.transform.rotation = Quaternion.LookRotation(d0.X0Z()); v.rb.linearVelocity = Vector3.zero; g.cam.Retarget(); Sky(21.5f, 1); yield return new WaitForSeconds(4); yield return Shot("P_night"); yield return Ticks("night, at the wheel"); yield return Prices("night, at the wheel");
        }
        /// <summary>Ticks every script by hand for a few seconds and lists what each kind takes.</summary>
        IEnumerator Ticks(string place)
        {
            string[] kinds = { "FixedUpdate", "Update", "LateUpdate" }; var all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include).Where(m => m.GetType().Namespace == "GheeTown" && m is not (AutoTest or FrameProbe) && m.enabled).ToArray(); var mine = new List<MonoBehaviour>();
            foreach (var m in all) { bool any = false; for (int k = 0; k < 3; k++) { var f = m.GetType().GetMethod(kinds[k], BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null); if (f == null) continue; any = true; probe.ticks[k].Add(new FrameProbe.Tick { name = m.GetType().Name + "." + kinds[k], go = (Action)Delegate.CreateDelegate(typeof(Action), m, f), who = m, order = m.GetType().GetCustomAttribute<DefaultExecutionOrder>()?.order ?? 0 }); } if (any) { m.enabled = false; mine.Add(m); } }
            for (int k = 0; k < 3; k++) { var s = probe.ticks[k].OrderBy(t => t.order).ToList(); probe.ticks[k].Clear(); probe.ticks[k].AddRange(s); }
            yield return new WaitForSecondsRealtime(.5f); probe.bills.Clear(); probe.billed = 0; LoopClock.Reset(); probe.Zero(); yield return new WaitForSecondsRealtime(3); foreach (var l in probe.ticks) l.Clear(); foreach (var m in mine) if (m) m.enabled = true;
            Say($"SCRIPTS  {place}  {probe.Mean}, people {g_.crowd.people.Count}, cars {g_.traffic.cars.Count}, instances {g_.render.drawnInstances}"); foreach (var (n, b) in probe.bills.OrderByDescending(q => q.Value.ms).Take(26)) Say($"   {b.ms / probe.billed:0.000} ms  {b.bytes / 1024.0 / probe.billed:0.00} KB  x{b.calls / (float)probe.billed:0.0}  {n}"); Say($"   all scripts {probe.bills.Sum(q => q.Value.ms) / probe.billed:0.00} ms, {probe.bills.Sum(q => q.Value.bytes) / 1024.0 / probe.billed:0.0} KB");
            yield return new WaitForSecondsRealtime(.5f); LoopClock.Reset(); probe.Zero(); yield return new WaitForSecondsRealtime(2); Say($"LOOP  {place}  {probe.Mean}"); foreach (var (n, ms) in LoopClock.Mean().Where(q => q.ms > .03).Take(24)) Say($"   {ms:0.00} ms  {n}");
        }
        Game g_ => Game.I;
        /// <summary>Leaves out one part of the picture at a time.</summary>
        IEnumerator Prices(string place, bool brief = false)
        {
            var g = Game.I; var pipe = Pipe; var extra = g.cam.cam.GetUniversalAdditionalCameraData(); var sun = RenderSettings.sun; var vol = new GameObject("PerfVolume").AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 100; var ao = vol.profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(); foreach (var q in ao.parameters) q.overrideState = false; vol.enabled = false; var canvases = g.hud.GetComponentsInChildren<Canvas>(true); int msaa = pipe.msaaSampleCount; float scale = pipe.renderScale, far = pipe.shadowDistance; int casc = pipe.shadowCascadeCount;
            IEnumerator Price(string n, Action off, Action on) { off?.Invoke(); yield return new WaitForSecondsRealtime(.35f); probe.Zero(); yield return new WaitForSecondsRealtime(.9f); Say($"PRICE  {place}  {n,-22}  {probe.Mean}"); on?.Invoke(); }
            yield return Price("everything", null, null);
            yield return Price("no ambient occlusion", () => { ao.parameters[2].overrideState = true; ao.intensity = 0; vol.enabled = true; }, () => vol.enabled = false);
            yield return Price("no sun shadows", () => sun.shadows = LightShadows.None, () => sun.shadows = LightShadows.Soft);
            yield return Price("two shadow cascades", () => pipe.shadowCascadeCount = 2, () => pipe.shadowCascadeCount = casc);
            yield return Price("no antialiasing", () => pipe.msaaSampleCount = 1, () => pipe.msaaSampleCount = msaa);
            yield return Price("quarter of the pixels", () => pipe.renderScale = .5f, () => pipe.renderScale = scale); if (brief) { Destroy(vol.gameObject); yield break; }
            yield return Price("no post effects", () => extra.renderPostProcessing = false, () => extra.renderPostProcessing = true);
            yield return Price("no lens and shafts", () => Prefs.Cinema = 0, () => Prefs.Cinema = 2);
            yield return Price("no city", () => g.render.enabled = false, () => g.render.enabled = true);
            yield return Price("no neon and tarps", () => g.bazaar.enabled = false, () => g.bazaar.enabled = true);
            yield return Price("no people", () => g.crowd.gameObject.SetActive(false), () => g.crowd.gameObject.SetActive(true));
            yield return Price("no traffic", () => g.traffic.gameObject.SetActive(false), () => g.traffic.gameObject.SetActive(true));
            yield return Price("no interface", () => { g.hud.enabled = false; foreach (var c in canvases) c.enabled = false; }, () => { g.hud.enabled = true; foreach (var c in canvases) c.enabled = true; });
            yield return Price("everything", null, null); Destroy(vol.gameObject);
        }

        // ---------------------------------------------------------------- sights
        /// <summary>The same places in the same light, to lay two versions of the game side by side.</summary>
        IEnumerator Sights()
        {
            var g = Game.I; g.balance = false; var road = LongRoad(); var lane = LongRoad(true); int n = 0; IEnumerator See(List<Vector2> way, float s, float side, float hour, int sky, float turn = 0, float pitch = 7) { var p = Along(way, s, out var d); var f = Quaternion.Euler(0, turn, 0) * d.X0Z(); Sky(hour, sky); yield return Go((p + new Vector2(-d.y, d.x) * side).X0Z(), f); g.cam.pitch = pitch; yield return new WaitForSeconds(1.1f); yield return Shot($"V{n++}{Tag}"); }
            yield return See(road, 40, 2.4f, 11, 1); yield return See(road, 900, 2, 16.8f, 1, 180); yield return See(lane, 20, 0, 13, 1); yield return See(lane, 160, 0, 9, 1); yield return See(road, 40, 2.4f, 21.5f, 1); yield return See(road, 1500, 2, 21.5f, 2); yield return See(lane, 90, 0, 22, 1); yield return See(road, 2200, 2, 12, 2, 40);
            if (g.roofs && g.roofs.spots.Count > 0) { var r = g.roofs.spots[0]; Sky(10, 1); g.player.Teleport(r.roof + Vector3.up * .3f); g.cam.yaw = 200; g.cam.pitch = 14; g.cam.Snap(); yield return new WaitForSeconds(1.2f); yield return Shot($"V{n++}{Tag}"); }
            Sky(11, 1); g.home.Go(true); yield return new WaitForSeconds(1.2f); yield return Shot($"V{n++}{Tag}"); g.home.Go(false);
        }

        // ---------------------------------------------------------------- strain
        /// <summary>Holds the game up on purpose, first the graphics chip and then the main thread, and looks whether <see cref="Game.Balance"/> gives way in the right place and comes back afterwards.</summary>
        IEnumerator Strain()
        {
            var g = Game.I; Screen.SetResolution(1440, 900, FullScreenMode.MaximizedWindow); yield return new WaitForSecondsRealtime(1); Clocks(); QualitySettings.vSyncCount = 1; Application.targetFrameRate = -1; var road = LongRoad(); var p = Along(road, 40, out var d); Sky(11, 1); yield return Go((p + new Vector2(-d.y, d.x) * 2.4f).X0Z(), d.X0Z()); g.SetState(GameState.Playing); g.patience = 4; g.balance = true; RenderTexture a = new(2560, 1600, 0, RenderTextureFormat.ARGBFloat), b = new(a.descriptor); var sw = new Stopwatch(); int copies = 2, even = 0;
            {   // noise, because the chip squeezes even areas and copies them for next to nothing
                var noise = new Texture2D(512, 512, TextureFormat.RGBAFloat, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point }; var dots = new Vector4[512 * 512]; for (int i = 0; i < dots.Length; i++) dots[i] = new Vector4(UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value); noise.SetPixelData(dots, 0); noise.Apply(); Graphics.Blit(noise, a, new Vector2(5, 3.125f), Vector2.zero); Graphics.Blit(noise, b, new Vector2(5, 3.125f), Vector2.one * .3f);
            }
            IEnumerator Watch(string n, float secs, Func<bool> done) { float t = 0; probe.Zero(); while (t < secs && !done()) { yield return new WaitForSecondsRealtime(.5f); t += .5f; } Say($"INFO  {n}: after {t:0.0} s late {g.Health.late:P0}, scripts {g.Health.main:0.00}; {probe.Mean}; sharpness {Prefs.Auto:0.00}, city {g.Full:0.00}, {g.crowd.people.Count} people, scale {Pipe.renderScale:0.00}"); }
            yield return Watch("left alone", 9, () => false); Check("nothing gives way without need", Prefs.Auto > .99f && g.Full > .99f);
            probe.load = () => { even = Time.unscaledDeltaTime < .02f ? even + 1 : 0; if (even > 10) { even = 0; copies++; } for (int i = 0; i < copies; i++) Graphics.Blit(i % 2 == 0 ? a : b, i % 2 == 0 ? b : a); }; yield return Watch("chip held up", 20, () => Prefs.Auto < .75f); Say($"INFO  {copies} large copies for every picture"); Check("a busy chip costs sharpness", Prefs.Auto < .95f, $"{Prefs.Auto:0.00}"); Check("and not the crowd", g.Full > .95f, $"{g.Full:0.00}"); probe.load = null; g.patience = 4; yield return Watch("free again", 26, () => Prefs.Auto > .99f); Check("the sharpness comes back", Prefs.Auto > .99f, $"{Prefs.Auto:0.00}");
            probe.load = () => { sw.Restart(); while (sw.Elapsed.TotalMilliseconds < 17) { } }; yield return Watch("main thread held up", 8, () => g.Full < .85f); Check("a busy processor thins out the crowd", g.Full < .95f, $"{g.Full:0.00}"); Check("and not the sharpness", Prefs.Auto > .95f, $"{Prefs.Auto:0.00}"); probe.load = null; g.patience = 4; yield return Watch("free again", 14, () => g.Full > .97f); Check("people come back", g.Full > .9f, $"{g.Full:0.00}"); g.balance = false; a.Release(); b.Release();
        }

        // ---------------------------------------------------------------- pace
        IEnumerator Pace()
        {
            var g = Game.I; Screen.SetResolution(1440, 900, FullScreenMode.MaximizedWindow); yield return new WaitForSecondsRealtime(2); Clocks(); g.balance = false; var wide = LongRoad(); var road = wide; var p0 = Along(road, 12, out var d0); QualitySettings.vSyncCount = 1; Application.targetFrameRate = -1; Sky(16.2f, 1);
            yield return Go((p0 + new Vector2(-d0.y, d0.x) * 1.4f).X0Z(), d0.X0Z()); yield return new WaitForSeconds(3); probe.subject = () => (g.player.Spot + Vector3.up, g.player.SpeedNow); GameInput.BotSprint = true; IEnumerator Run(float secs) { for (float t = 0; t < secs; t += Time.deltaTime) { Head(road, g.player.Spot.XZ(), 5); yield return null; } } yield return Run(2.5f); probe.rows = new List<string>(); LoopClock.Reset(); yield return Run(5); Report("foot"); var lanes = LongRoad(true); var q0 = Along(lanes, 3, out var e0); yield return Go(q0.X0Z(), e0.X0Z()); yield return new WaitForSeconds(2); road = lanes; right = 0; yield return Run(1.5f); probe.rows = new List<string>(); LoopClock.Reset(); yield return Run(11); Report("lane"); head = Vector3.zero; GameInput.BotSprint = false; GameInput.BotMove = Vector2.zero; road = wide; right = 1.4f;
            g.player.Board(g.car); var v = g.car; p0 = Along(road, 6, out d0); v.rb.position = v.transform.position = (p0 + new Vector2(-d0.y, d0.x) * 1.4f).X0Z(.2f); v.rb.rotation = v.transform.rotation = Quaternion.LookRotation(d0.X0Z()); v.rb.linearVelocity = Vector3.zero; g.cam.Retarget(); g.cam.Snap(); yield return new WaitForSeconds(1.5f); probe.subject = () => (v.transform.position + Vector3.up * .7f, v.Kmh);
            IEnumerator Roll(float secs) { float clear = 0; for (float t = 0; t < secs; t += Time.deltaTime) { float s = Where(road, v.transform.position.XZ()); var tg = Along(road, s + 7 + v.Speed * .35f, out var d); var lp = v.transform.InverseTransformPoint((tg + new Vector2(-d.y, d.x) * 1.4f).X0Z()); GameInput.BotMove = new Vector2(Mathf.Clamp(Mathf.Atan2(lp.x, lp.z) * Mathf.Rad2Deg / 24, -1, 1), v.Speed < 14 ? .9f : 0); if ((clear -= Time.deltaTime) <= 0) { clear = .3f; g.traffic.Away(v.transform, 46, 3.4f); foreach (var b in g.animals.Big) if ((b.transform.position - v.transform.position).sqrMagnitude < 3000) b.gameObject.SetActive(false); if (g.wanted.stars > 0) g.wanted.Clear(); } yield return null; } }
            yield return Roll(4); probe.rows = new List<string>(); LoopClock.Reset(); yield return Roll(8); Report("drive"); yield return Shot("P_pace"); Sky(21.5f, 2); yield return Roll(3); probe.rows = new List<string>(); LoopClock.Reset(); yield return Roll(9); Report("night"); GameInput.BotMove = Vector2.zero; yield return Shot("P_pace_night");
        }
        float right = 1.4f; void Head(List<Vector2> road, Vector2 p, float ahead) { var tg = Along(road, Where(road, p) + ahead, out var d); var to = tg + new Vector2(-d.y, d.x) * right - p; head = to.normalized.X0Z(); Game.I.cam.yaw = Mathf.LerpAngle(Game.I.cam.yaw, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 1 - Mathf.Exp(-2 * Time.deltaTime)); }
        void Report(string n)
        {
            var rows = probe.rows; probe.rows = null; File.WriteAllLines(Path.Combine(dir, $"pace_{n}{Tag}.csv"), rows.Prepend(FrameProbe.Head)); var dt = rows.Select(r => double.Parse(r.Split(',')[1], System.Globalization.CultureInfo.InvariantCulture)).OrderBy(x => x).ToList(); var st = rows.Select(r => int.Parse(r.Split(',')[3])).ToList(); double avg = dt.Average();
            Say($"PACE  {n}  {dt.Count} frames, avg {avg:0.00} ms, median {dt[dt.Count / 2]:0.00}, p95 {dt[(int)(dt.Count * .95)]:0.00}, p99 {dt[(int)(dt.Count * .99)]:0.00}, max {dt[^1]:0.0}, late {dt.Count(x => x > 21)} ({100.0 * dt.Count(x => x > 21) / dt.Count:0.0} %), over 40 ms {dt.Count(x => x > 40)}, spread {Math.Sqrt(dt.Average(x => (x - avg) * (x - avg))):0.00} ms, physics steps 0/1/2/3+ {st.Count(x => x == 0)}/{st.Count(x => x == 1)}/{st.Count(x => x == 2)}/{st.Count(x => x > 2)}");
            foreach (var (m, ms) in LoopClock.Mean().Where(q => q.ms > .12).Take(12)) Say($"   {ms:0.00} ms  {m}");
        }
        static string Tag { get { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tag"); return i >= 0 && i + 1 < a.Length ? "_" + a[i + 1] : ""; } }
    }
}
