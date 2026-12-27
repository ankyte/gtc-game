using System.Collections;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Looks at every kind of street as a walker sees it, and measures what the ground costs.</summary>
    public partial class AutoTest
    {
        IEnumerator StreetTest()
        {
            var g = Game.I; var p = g.player; g.day.hour = 10.5f; g.day.Skip(1); var w = g.world; Check("every kind of street is there", System.Enum.GetValues(typeof(Surface)).Cast<Surface>().Take(4).All(k => w.edges.Any(e => e.kind == k)), string.Join(", ", w.edges.GroupBy(e => e.kind).Select(q => $"{q.Key} {q.Count()}")));
            int agree = 0, seen = 0; foreach (var e in w.edges) if (!e.foot) { seen++; if (w.Under(((w.nodes[e.a].p + w.nodes[e.b].p) / 2).X0Z()) == e.kind) agree++; } Check("the ground map knows the streets", agree > seen * .8f, $"{agree} of {seen}");
            foreach (var kind in new[] { Surface.Asphalt, Surface.Broken, Surface.Concrete, Surface.Earth })
            {
                var list = Enumerable.Range(0, w.edges.Length).Where(i => w.edges[i].kind == kind && !w.edges[i].foot && w.nodes[w.edges[i].a].main && g.roads.Length(i) > 14).OrderBy(i => Mathf.PerlinNoise(i * .37f, (int)kind + .5f)).ToList(); int shot = 0; foreach (int i in list)
                {
                    if (shot >= 3) break; var e = w.edges[i]; Vector2 a = w.nodes[e.a].p, b = w.nodes[e.b].p, d = (b - a).normalized, n = new(-d.y, d.x); if (!WorldData.Inside(w.region, a) || WorldData.Inside(w.region, a) != WorldData.Inside(w.region, b)) continue; var eye = (a + d * 2 + n * (e.width * .18f)).X0Z(1.62f); var to = eye + d.X0Z() * 9 + Vector3.down * 1.15f; if (Physics.Linecast(eye, eye + d.X0Z() * 10, Layers.WorldMask) || Physics.CheckSphere(eye, .4f, Layers.SolidMask)) continue;
                    p.Teleport((a - d * 3).X0Z(.1f)); yield return new WaitForSeconds(1.2f); Clear2(eye, 16); yield return Snap($"S_{kind}{shot}", eye, to, 62, 6); var low = (a + d * 5 + n * (e.width * .5f - .9f)).X0Z(.75f); yield return Snap($"S_{kind}{shot}_side", low, (a + d * 9.5f + n * (e.width * .5f + .35f)).X0Z(-.05f), 58, 3); if (kind is Surface.Concrete or Surface.Earth) foreach (int sd in new[] { 1, -1 }) { var ed_ = a + d * 6 + n * (sd * (e.width * .5f - .55f)); yield return Snap($"S_{kind}{shot}_gut{(sd > 0 ? 0 : 1)}", ed_.X0Z(1.35f), (a + d * 7.6f + n * (sd * (e.width * .5f + .34f))).X0Z(-.1f), 60, 2); } shot++;
                } g.cam.enabled = true; Check($"pictures of {kind}", shot > 0, $"{shot}");
            }
            var road = Enumerable.Range(0, w.edges.Length).Where(i => w.edges[i].kind == Surface.Earth && w.edges[i].width > 4 && g.roads.Length(i) > 12).First(); var ea = w.nodes[w.edges[road].a].p; var ed = (w.nodes[w.edges[road].b].p - ea).normalized; p.Teleport((ea + ed * 2).X0Z(.1f)); p.Face(ed.X0Z()); g.cam.yaw = Quaternion.LookRotation(ed.X0Z()).eulerAngles.y; g.cam.pitch = 12; yield return new WaitForSeconds(3); rec = true; yield return new WaitForSeconds(4); Perf("standing in a lane"); yield return Shot("S_play"); GameInput.BotMove = Vector2.up; rec = true; yield return new WaitForSeconds(4); Perf("walking down a lane"); GameInput.BotMove = Vector2.zero; yield return Shot("S_play2");
            g.day.hour = 21; g.day.Skip(1); yield return new WaitForSeconds(1.5f); yield return Shot("S_night");
        }
    }
}
