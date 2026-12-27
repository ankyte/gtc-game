using System.Collections;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Visits every kind of scene in the street, and counts how many people are busy with what.</summary>
    public partial class AutoTest
    {
        IEnumerator LifeTest(int half)
        {
            var g = Game.I; var p = g.player; var life = StreetLife.I; g.day.hour = 9.5f; g.day.Skip(1); g.traffic.target = 14; yield return new WaitForSeconds(half == 0 ? 7 : 3); string Now() => string.Join(", ", life.Live.GroupBy(s => s.kind).OrderByDescending(s => s.Count()).Select(s => $"{s.Count()} {s.Key}")); string early = $"{life.Cast} of {g.crowd.people.Count}"; yield return new WaitForSeconds(half == 0 ? 6 : 0); int busy = life.Cast, all = g.crowd.people.Count; if (half == 0) Check("many people are busy with something", busy > all * .28f, $"{busy} of {all}: {Now()}; {life.Why}; six seconds before {early}; left:{life.Lost}"); int pairs = g.crowd.people.Count(w => w.mate), run = g.crowd.people.Count(w => w.job == null && w.idle <= 0 && w.flee <= 0 && w.pace > 2.5f), load = g.crowd.people.Count(w => w.job == null && w.GetComponentsInChildren<MeshRenderer>(true).Length > 0); Check("walkers differ", pairs > 3 && run > 1 && load > 5, $"{pairs} walk with somebody, {run} jog, {load} carry something"); rec = true; yield return new WaitForSeconds(4); Perf("street life");
            foreach (string kind in half == 0 ? new[] { "Stall", "Bench", "Drivers", "Mechanic", "Picker", "Builders", "Loaders", "Rest", "Talk" } : new[] { "Cricket", "Chai", "Phone", "Owner", "Cards", "Squat", "Wash", "Sweeper", "Stretch" })
            {
                int seen = 0; foreach (var s in life.All.Where(q => q.kind == kind).OrderBy(q => (q.seed * 7919L) % 1000).Take(14))
                {
                    if (seen >= 2) break; var f = s.face == Vector3.zero ? Vector3.forward : s.face; if (kind is "Stretch" && g.day.hour > 10.3f) { g.day.hour = 8; g.day.Skip(1); } Vector3 at = s.at.XZ().X0Z(); p.Teleport(at + Vector3.Cross(Vector3.up, f) * 12 + Vector3.up * .3f); float t = 0; while (t < 5 && !s.on) { t += Time.deltaTime; yield return null; } if (!s.on || s.cast.Count == 0) continue; yield return new WaitForSeconds(kind == "Cricket" ? 2.2f : 1.6f); if (s.cast.Count == 0) continue; var mid = s.cast.Aggregate(Vector3.zero, (a, w) => a + w.transform.position) / s.cast.Count; float far = kind == "Cricket" ? 9.5f : 3.6f; if (kind is "Builders" or "Loaders") mid = s.cast[0].transform.position; Vector3 eye = default; foreach (float an in new[] { 35f, -35, 70, -70, 115, -115, 160 }) { var e = mid + Quaternion.Euler(0, an, 0) * (kind is "Stall" ? f : s.cast[0].transform.forward) * far + Vector3.up * (kind == "Cricket" ? 2.6f : 1.55f); if (!Physics.Linecast(mid + Vector3.up * 1.1f, e, Layers.SolidMask) && !Physics.CheckSphere(e, .3f, Layers.SolidMask)) { eye = e; break; } } if (kind == "Cricket") { eye = s.at - s.face * 2.2f + Vector3.Cross(Vector3.up, s.face) * 1.3f + Vector3.up * 1.6f; mid = s.at + s.face * (seen == 0 ? -6.2f : 6.2f) - Vector3.Cross(Vector3.up, s.face) * .3f; } if (eye == default) continue;
                    if (kind == "Cricket") { for (int i = 0; i < 8; i++) { yield return Snap($"L_Cricket{seen}{i}", eye, mid + Vector3.up * .5f, 58, 1); yield return new WaitForSeconds(.35f); } } else yield return Snap($"L_{kind}{seen}", eye, mid + Vector3.up * .85f, 50, 2); g.cam.enabled = true; seen++;
                } if (seen == 0) Say($"INFO no picture of {kind}, {life.All.Count(q => q.kind == kind)} places"); else Check($"{kind} goes on", true, $"{seen} seen, {life.All.Count(q => q.kind == kind)} places");
            }
            if (half != 0) yield break;
            // what it costs: with and without the things in their hands, by turns
            { p.Teleport(new Vector3(54.2f, .3f, 8.6f)); yield return new WaitForSeconds(4); float[] ms = new float[2]; int[] n = new int[2]; StreetLife.Cost.Reset(); int frames = 0; for (int k = 0; k < 8; k++) { StreetLife.NoProps = k % 2 == 1; yield return new WaitForSeconds(.3f); float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 1.5f) { yield return null; ms[k % 2] += Time.unscaledDeltaTime * 1000; n[k % 2]++; } } frames = n[0] + n[1]; StreetLife.NoProps = false; double cost = StreetLife.Cost.Elapsed.TotalMilliseconds / (frames * 1.2f); Check("street life is cheap", cost < .5f, $"{cost:0.00} ms of code per frame; frame {ms[0] / n[0]:0.0} ms with things, {ms[1] / n[1]:0.0} ms without"); }
            // trouble: everybody drops what they are doing
            var any = life.All.Where(q => q.kind == "Talk").OrderBy(q => (q.at - p.Pos).sqrMagnitude).First(); p.Teleport(any.at + any.face * 7 + Vector3.up * .2f); yield return new WaitForSeconds(4); var cast = life.Live.Where(q => (q.at - p.Pos).magnitude < 22).SelectMany(q => q.cast).ToList(); g.combat.Shoot(Gun.Of("Pistol"), p.Pos + Vector3.up * 1.4f, Vector3.up, p.Pos + Vector3.up * 1.4f, null, 0); yield return new WaitForSeconds(1.5f); int gone = cast.Count(w => !w || w.flee > 0 || !w.gameObject.activeSelf); Check("a shot ends every scene nearby", cast.Count > 0 && gone >= cast.Count * .9f, $"{gone} of {cast.Count} run"); g.wanted.Clear();
        }
    }
}
