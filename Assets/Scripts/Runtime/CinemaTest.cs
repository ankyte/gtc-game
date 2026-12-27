using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace GheeTown
{
    /// <summary>The filmed look: pictures through the day, against the sun and under the neon.</summary>
    public partial class AutoTest
    {
        IEnumerator CinemaTest()
        {
            var g = Game.I; g.balance = false; int was = Prefs.Cinema; Prefs.Cinema = 2; var bz = g.bazaar; Check("neon signs hang in the lanes", bz.Signs > 80, bz.Signs.ToString()); Check("tarpaulins over the stalls", bz.Tarps > 100, bz.Tarps.ToString()); Check("strings of bulbs", bz.Strings > 15, bz.Strings.ToString());
            // nothing hangs where a head or a bus roof would go
            int low = 0; for (int i = 0; i < bz.Signs; i++) if (Physics.Raycast(bz.SignAt(i), Vector3.down, out var h, 6, Layers.WorldMask) && h.distance < 2.3f) low++; Check("signs hang clear of people", low == 0, low.ToString());
            // a wide road that runs towards the evening sun
            Sky(17.6f, 1); yield return null; yield return null; var sun = Shader.GetGlobalVector("_GtcSun"); var sd = new Vector3(sun.x, 0, sun.z).normalized; var road = g.roads.driveEdges.Where(e => g.world.edges[e].width >= WorldData.Wide && g.roads.Length(e) > 24).Select(e => { Vector3 a = g.roads.P(g.world.edges[e].a).X0Z(), b = g.roads.P(g.world.edges[e].b).X0Z(); var d = (b - a).normalized; return Vector3.Dot(d, sd) > 0 ? (a, d) : (b, -d); }).Where(r => g.rail == null || g.rail.Off(r.Item1.XZ()) > 40).OrderByDescending(r => Vector3.Dot(r.Item2, sd) - r.Item1.magnitude * .0004f).First(); Vector3 at = road.Item1 + road.Item2 * 3, dir = road.Item2, side = Vector3.Cross(Vector3.up, dir);
            yield return Go(at + side * 1.5f, dir); yield return new WaitForSeconds(4); g.cam.pitch = -2; yield return new WaitForSeconds(1); var flare = Object.FindAnyObjectByType<LensFlareComponentSRP>(); Check("the sun makes rings in the lens", flare && flare.enabled && flare.intensity > .3f, flare ? flare.intensity.ToString("0.00") : "none");
            foreach (var (hour, n) in new[] { (7f, "c_1_morning"), (12.5f, "c_2_noon"), (16.6f, "c_3_afternoon"), (17.8f, "c_4_golden"), (18.4f, "c_5_sunset"), (19.2f, "c_6_blue"), (21.5f, "c_7_night") }) { Sky(hour, 1); g.cam.Snap(); yield return new WaitForSeconds(.8f); yield return Shot(n); }
            Sky(17.4f, 1); yield return null; yield return null; sun = Shader.GetGlobalVector("_GtcSun"); yield return Snap("c_8_sun", at + Vector3.up * 5, at + Vector3.up * 5 + (Vector3)sun * 50, 62, 6); yield return Snap("c_9_roofs", at + Vector3.up * 17 - dir * 10, at + sd * 60 + Vector3.up * 14, 60, 6);
            Prefs.Cinema = 0; yield return Snap("c_9_roofs_off", at + Vector3.up * 17 - dir * 10, at + sd * 60 + Vector3.up * 14, 60, 6); Prefs.Cinema = 2; g.cam.enabled = true;
            // neon and tarpaulins from close by
            var home = g.home.Door; var signs = Enumerable.Range(0, bz.Signs).OrderBy(i => (bz.SignAt(i) - home).sqrMagnitude).Take(4).ToArray(); Sky(21.5f, 1); int k = 0; foreach (int i in signs) { var p = bz.SignAt(i); g.roads.Nearest(p.XZ(), false, out _, out var on); yield return Go(on.X0Z(), p - on.X0Z()); yield return new WaitForSeconds(2.5f); var f = bz.SignTurn(i) * Vector3.forward; var eye = on.X0Z() + Vector3.up * 1.7f + (k < 2 ? f : -f) * 7; yield return Snap("c_neon" + k++, eye, p + Vector3.down * .9f, 60, 6); if (k == 1) Check("neon lights the street", bz.LightsOn > 0, bz.LightsOn.ToString()); g.cam.enabled = true; }
            if (bz.Strings > 0) { int i = Enumerable.Range(0, bz.Strings).OrderBy(j => (bz.StringAt(j) - home).sqrMagnitude).First(); var p = bz.StringAt(i); g.roads.Nearest(p.XZ(), false, out int e, out var on); var d = (g.roads.P(g.world.edges[e].b) - g.roads.P(g.world.edges[e].a)).normalized.X0Z(); yield return Go(on.X0Z() - d * 5, d); yield return new WaitForSeconds(2.5f); yield return Shot("c_string"); }
            Sky(17, 1); k = 0; foreach (int i in Enumerable.Range(0, bz.Tarps).OrderBy(i => (bz.TarpAt(i) - home).sqrMagnitude).Take(3)) { var p = bz.TarpAt(i); g.roads.Nearest(p.XZ(), false, out int e, out var on); var d = (g.roads.P(g.world.edges[e].b) - g.roads.P(g.world.edges[e].a)).normalized.X0Z(); yield return Go(on.X0Z(), p - on.X0Z()); yield return new WaitForSeconds(2.5f); yield return Snap("c_tarp" + k++, on.X0Z() + Vector3.up * 1.7f - d * 5, p + Vector3.down * .5f, 60, 6); g.cam.enabled = true; }
            // wide picture, and the look in rain at night
            // the police jeep, parked by day and on a chase at night: one red beacon that flashes
            {
                Sky(16.8f, 1); yield return Go(at + side * 1.5f, dir); yield return new WaitForSeconds(2); foreach (var c in g.traffic.cars.ToArray()) if ((c.transform.position - at).sqrMagnitude < 900) c.gameObject.SetActive(false); var p = at + dir * 9 - side * 1.2f; var jeep = Vehicle.Spawn("PoliceCar", p, Quaternion.LookRotation(dir)); yield return new WaitForSeconds(.8f); p = jeep.transform.position; foreach (var (n, f, r) in new[] { ("c_jeep_back", -4.4f, 3.2f), ("c_jeep_side", .3f, 5.2f), ("c_jeep_front", 4.6f, 2.8f) }) yield return Snap(n, p + dir * f + side * r + Vector3.up * 1.75f, p + Vector3.up * .95f, 58, 6); Destroy(jeep.gameObject);
                Sky(21.5f, 1); g.cam.enabled = true; yield return null; var cop = CopCar.Create("PoliceCar", p, Quaternion.LookRotation(-dir), 0); g.wanted.Set(2); cop.crew = 2; bool lit = false, dark = false; for (float t = 0; t < 1.2f; t += Time.deltaTime) { cop.v.rb.linearVelocity = Vector3.zero; var b = cop.Beacon; if (b.k > .9f && !lit) { lit = true; var q = cop.transform; yield return Snap("c_jeep_night", q.position + q.forward * 5 + q.right * 2.6f + Vector3.up * 1.7f, q.position + Vector3.up * 1.1f, 58, 1); } else if (b.k > 0 && b.k < .5f) dark = true; yield return null; } Check("the jeep's red beacon flashes", lit && dark && cop.Beacon.c.r > cop.Beacon.c.b * 3); g.wanted.Clear(); if (cop) Destroy(cop.gameObject); g.cam.enabled = true;
            }
            Sky(21.5f, 2); yield return Go(at + side * 1.5f, dir); yield return new WaitForSeconds(3); g.hud.Wide(3); g.hud.Banner("Test", "Cinema bars"); yield return new WaitForSeconds(1.2f); yield return Shot("c_wide_rain"); Prefs.Cinema = was; Sky(10, 1);
        }
    }
}
