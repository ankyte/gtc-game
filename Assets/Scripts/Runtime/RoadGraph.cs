using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    public struct Hop { public int from, to, edge; }

    /// <summary>Street network: spawning, traffic turns and shortest routes.</summary>
    public class RoadGraph
    {
        public readonly WorldData w; readonly List<Hop>[] all; readonly float[] cost; readonly int[] prev; readonly int[] stamp; int tick; public readonly List<int> driveEdges = new(), walkEdges = new();

        public RoadGraph(WorldData data)
        {
            w = data; int n = w.nodes.Length; all = new List<Hop>[n]; for (int i = 0; i < n; i++) all[i] = new(); cost = new float[n]; prev = new int[n]; stamp = new int[n]; guess = new float[n];
            for (int i = 0; i < w.edges.Length; i++) { var e = w.edges[i]; all[e.a].Add(new Hop { from = e.a, to = e.b, edge = i }); all[e.b].Add(new Hop { from = e.b, to = e.a, edge = i }); if (Length(i) > 3) { walkEdges.Add(i); if (Traffic(i)) driveEdges.Add(i); } }
        }

        public bool[] blocked; const int Solid = 1 << Layers.World | 1 << Layers.Prop; static readonly Vector3 Half = new(.68f, .5f, 1.3f);
        /// <summary>True when a rickshaw-sized box fits somewhere across the road at this point.</summary>
        public static bool Fits(Vector2 c, Vector2 dir, float width) { var side = new Vector2(-dir.y, dir.x); var rot = Quaternion.LookRotation(dir.X0Z()); float m = Mathf.Max(0, width / 2 - Half.x); for (float o = 0; o <= m + .01f; o += .3f) for (int k = -1; k <= 1; k += 2) if (!Physics.CheckBox((c + side * o * k).X0Z(.85f), Half, rot, Solid)) return true; return false; }

        /// <summary>Clears bikes, drums and carts that plug a lane, then marks streets still shut by walls so nothing is routed into them.</summary>
        public int Scan(WorldRenderer r)
        {
            int cleared = 0; blocked = new bool[w.edges.Length]; Physics.SyncTransforms();
            void Unplug(bool any)
            {
                for (int i = 0; i < w.edges.Length; i++)
                {
                    var e = w.edges[i]; if (e.foot || !w.nodes[e.a].main) continue; Vector2 a = P(e.a), d = P(e.b) - a; float len = d.magnitude; d.Normalize();
                    for (float t = 1; t < len && !blocked[i]; t += 2)
                    {
                        var c = a + d * t; if (Fits(c, d, e.width)) continue;
                        foreach (var h in Physics.OverlapBox(c.X0Z(.85f), Half, Quaternion.LookRotation(d.X0Z()), 1 << Layers.Prop)) { var p = h.GetComponent<PropRef>(); if (p && (p.kind == PropKind.Light || p.asset is "Scooter" or "Motorbike" || any && p.kind != PropKind.Fixed)) { r.Hide(p.index); cleared++; } }
                        Physics.SyncTransforms(); if (!Fits(c, d, e.width)) blocked[i] = true;
                    }
                }
            }
            Unplug(false);
            driveEdges.RemoveAll(i => blocked[i]); int lanes = 0, moved = 0; var seen = new Dictionary<string, int>();
            foreach (int i in driveEdges)
            {   // nothing loose or parked may stand in a lane that carries traffic
                var e = w.edges[i]; Vector2 a = P(e.a), d = P(e.b) - a; float len = d.magnitude; d.Normalize(); var side = new Vector2(-d.y, d.x); var rot = Quaternion.LookRotation(d.X0Z());
                for (float t = 1; t < len; t += 2) foreach (int l in new[] { 0, 1 })
                {
                    float o = Lane(i, l); if (!e.oneway && l == 1) o = -o;
                    foreach (var h in Physics.OverlapBox((a + d * t + side * o).X0Z(.85f), new Vector3(.68f, .5f, 1.3f), rot, 1 << Layers.Prop)) { var p = h.GetComponent<PropRef>(); if (!p || p.kind == PropKind.Fixed || !p.gameObject.activeSelf || p.asset == "Rubbish") continue; 
                        // too good to lose: slide it to the kerb if there is room
                        var bc = p.GetComponent<BoxCollider>(); var sc = p.transform.localScale.x; Vector3 mid = p.transform.TransformPoint(bc.center), rt = p.transform.right, fw = p.transform.forward, sd = side.X0Z(); float wide = (Mathf.Abs(Vector3.Dot(rt, sd)) * bc.size.x + Mathf.Abs(Vector3.Dot(fw, sd)) * bc.size.z) * sc / 2, x = Vector2.Dot(mid.XZ() - a, side), need = Mathf.Abs(o) + .7f + wide - Mathf.Abs(x); if (need <= 0) continue;
                        if (need < 1.7f) { var by = sd * (Mathf.Sign(x) * need); p.gameObject.layer = Layers.Debris; bool free = !Physics.CheckBox(mid + by, bc.size * (sc * .43f), p.transform.rotation, Solid); p.gameObject.layer = Layers.Prop; if (free) { r.Shift(p.index, by); Physics.SyncTransforms(); moved++; continue; } }
                        r.Hide(p.index); lanes++; seen[p.asset] = seen.GetValueOrDefault(p.asset) + 1; }
                }
            }
            Unplug(true); driveEdges.RemoveAll(i => blocked[i]);   // what was moved out of one lane may have plugged the next
            Debug.Log($"{moved} things moved to the kerb. Lanes cleared of {lanes}: " + string.Join(", ", seen.Select(x => x.Key + " " + x.Value))); return cleared + lanes;
        }

        /// <summary>Streets near a point, picked in proportion to their length and how busy they should be.</summary>
        public class Near
        {
            readonly List<(int e, float upTo)> l = new(); Vector2 at = Vector2.one * 1e6f; float all; readonly RoadGraph g; readonly List<int> from; readonly float radius; readonly System.Func<RoadEdge, float> busy;
            public Near(RoadGraph graph, List<int> edges, float r, System.Func<RoadEdge, float> weight) { g = graph; from = edges; radius = r; busy = weight; }
            public int Pick(Vector2 p, System.Random r)
            {
                if ((p - at).sqrMagnitude > 18 * 18) { at = p; l.Clear(); all = 0; foreach (int e in from) { var q = g.w.edges[e]; Vector2 a = g.P(q.a), d = g.P(q.b) - a; float k = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude), m = (a + d * k - p).magnitude; if (m > radius) continue; all += d.magnitude * busy(q) * Mathf.Lerp(1.7f, .6f, m / radius); l.Add((e, all)); } }
                if (l.Count == 0) return -1; float x = (float)r.NextDouble() * all; int lo = 0, hi = l.Count - 1; while (lo < hi) { int mid = (lo + hi) / 2; if (l[mid].upTo < x) lo = mid + 1; else hi = mid; } return l[lo].e;
            }
        }
        public Vector2 P(int node) => w.nodes[node].p;
        public float Length(int e) => (P(w.edges[e].a) - P(w.edges[e].b)).magnitude;
        public bool Traffic(int e) => !w.edges[e].foot && w.edges[e].width >= 4.6f && w.nodes[w.edges[e].a].main;
        public string Name(int e) => w.roadNames[w.edges[e].name];
        public List<Hop> From(int node) => all[node];

        /// <summary>Lane centre offset to the left of travel, as India drives on the left.</summary>
        public float Lane(int e, int lane) { var q = w.edges[e]; if (!q.oneway) return q.width * (q.width < WorldData.Wide ? .2f : .235f); return q.width >= WorldData.Wide ? (lane == 0 ? .215f : -.215f) * q.width : 0; }

        /// <summary>Narrow two-way lanes have a direction that most drivers keep to, so that they seldom meet nose to nose.</summary>
        public bool Against(int e, int from) { var q = w.edges[e]; return !q.oneway && q.width < WorldData.Wide && q.a != from; }

        public bool NextHop(Hop h, System.Random r, float minWidth, bool walk, out Hop next)
        {
            next = default; float total = 0; Vector2 d = (P(h.to) - P(h.from)).normalized;
            foreach (var o in all[h.to])
            {
                if (o.to == h.from && o.edge == h.edge) continue; var e = w.edges[o.edge]; if (!walk && (!Traffic(o.edge) || blocked[o.edge] || e.width < minWidth || (e.oneway && e.a != o.from))) continue;
                float dot = Vector2.Dot(d, (P(o.to) - P(o.from)).normalized), k = walk ? 1 : dot < -.75f ? .02f : .35f + Mathf.Max(0, dot) * 1.6f; if (!walk && e.width < WorldData.Wide) k *= .3f; if (!walk && Against(o.edge, o.from)) k *= .06f; total += k;   // most traffic keeps to the wide roads
                if (r.NextDouble() * total < k) next = o;
            }
            return total > 0;
        }

        public bool Nearest(Vector2 p, bool foot, out int edge, out Vector2 on)
        {
            if (squares == null) Sort(); edge = -1; on = p; float best = 1e9f; int cx = Mathf.Clamp(Mathf.FloorToInt((p.x - corner.x) / Square), 0, wide - 1), cy = Mathf.Clamp(Mathf.FloorToInt((p.y - corner.y) / Square), 0, high - 1);
            for (int r = 0; r < Mathf.Max(wide, high); r++)
            {   // from the square under the point outwards, ring by ring
                for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(high - 1, cy + r); y++) for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(wide - 1, cx + r); x++)
                {
                    if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy)) != r || squares[y * wide + x] is not { } l) continue; foreach (int i in l)
                    {
                        var e = w.edges[i]; if (!foot && (e.foot || !w.nodes[e.a].main || blocked[i])) continue; var a = P(e.a); var d = P(e.b) - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude); var c = a + d * t; float q = (c - p).sqrMagnitude; if (q < best || q == best && i < edge) { best = q; edge = i; on = c; }
                    }
                }
                // what lies outside the rings seen so far is at least this far away
                float left = cx - r <= 0 ? 1e6f : p.x - corner.x - (cx - r) * Square, right = cx + r >= wide - 1 ? 1e6f : corner.x + (cx + r + 1) * Square - p.x, low = cy - r <= 0 ? 1e6f : p.y - corner.y - (cy - r) * Square, top = cy + r >= high - 1 ? 1e6f : corner.y + (cy + r + 1) * Square - p.y, safe = Mathf.Min(Mathf.Min(left, right), Mathf.Min(low, top)); if (safe > 0 && best < safe * safe) break;
            }
            return edge >= 0;
        }
        // the streets sorted into squares of 40 m: one search used to go through all two thousand of them
        const float Square = 40; Vector2 corner; int wide, high; List<int>[] squares;
        void Sort()
        {
            Vector2 lo = w.nodes[0].p, hi = lo; foreach (var n in w.nodes) { lo = Vector2.Min(lo, n.p); hi = Vector2.Max(hi, n.p); } corner = lo; wide = (int)((hi.x - lo.x) / Square) + 1; high = (int)((hi.y - lo.y) / Square) + 1; var s = new List<int>[wide * high];
            for (int i = 0; i < w.edges.Length; i++) { Vector2 a = P(w.edges[i].a) - lo, b = P(w.edges[i].b) - lo; for (int y = (int)(Mathf.Min(a.y, b.y) / Square); y <= (int)(Mathf.Max(a.y, b.y) / Square); y++) for (int x = (int)(Mathf.Min(a.x, b.x) / Square); x <= (int)(Mathf.Max(a.x, b.x) / Square); x++) (s[y * wide + x] ??= new()).Add(i); } squares = s;
        }

        /// <summary>A* route. Driving against a one-way street is allowed but costs three times as much, and tight lanes a little more. Returns the length in metres.</summary>
        public float Route(Vector2 from, Vector2 to, bool foot, List<Vector2> path)
        {
            path?.Clear(); if (!Nearest(from, foot, out int e0, out var p0) || !Nearest(to, foot, out int e1, out var p1)) return -1;
            if (e0 == e1) { path?.AddRange(new[] { from, p0, p1 }); return (p0 - p1).magnitude; }
            tick++; waiting = 0; var A = w.edges[e0]; var Z = w.edges[e1];
            void Push(int n, float c, int pr) { if (stamp[n] == tick && cost[n] <= c) return; stamp[n] = tick; cost[n] = c; prev[n] = pr; Put(guess[n] = c + (P(n) - p1).magnitude, n); }
            Push(A.a, (P(A.a) - p0).magnitude * (A.oneway && !foot ? 3 : 1), -1); Push(A.b, (P(A.b) - p0).magnitude, -1); int end = -1; float bestEnd = 1e9f;
            while (waiting > 0)
            {
                var (f, n) = Next(); if (f != guess[n]) continue; if (f > bestEnd) break;   // the first case: a better way to this corner was found since
                if (n == Z.a || n == Z.b) { float c = cost[n] + (P(n) - p1).magnitude; if (c < bestEnd) { bestEnd = c; end = n; } }
                foreach (var o in all[n]) { var e = w.edges[o.edge]; if (!foot && e.foot) continue; Push(o.to, cost[n] + (P(o.to) - P(n)).magnitude * (foot ? 1 : blocked[o.edge] ? 50 : (e.oneway && e.a != o.from ? 3 : 1) * (e.width < 4.6f ? 1.4f : 1)), n); }
            }
            if (end < 0) return -1; float real = (P(end) - p1).magnitude; for (int n = end; n >= 0; n = prev[n]) real += (P(n) - (prev[n] >= 0 ? P(prev[n]) : p0)).magnitude; if (path == null) return real; path.Add(p1); for (int n = end; n >= 0; n = prev[n]) path.Add(P(n)); path.Add(p0); path.Reverse(); return real;
        }
        // the corners still to be looked at, the most promising on top. Made once and used for every search: this runs several times a second during a chase
        float[] first = new float[256]; int[] corners = new int[256]; int waiting; readonly float[] guess;
        void Put(float f, int n) { if (waiting == first.Length) { System.Array.Resize(ref first, waiting * 2); System.Array.Resize(ref corners, waiting * 2); } int i = waiting++; while (i > 0) { int u = (i - 1) / 2; if (f > first[u] || f == first[u] && n >= corners[u]) break; first[i] = first[u]; corners[i] = corners[u]; i = u; } first[i] = f; corners[i] = n; }
        (float, int) Next()
        {
            var top = (first[0], corners[0]); float f = first[--waiting]; int n = corners[waiting], i = 0; while (true) { int k = i * 2 + 1; if (k >= waiting) break; if (k + 1 < waiting && (first[k + 1] < first[k] || first[k + 1] == first[k] && corners[k + 1] < corners[k])) k++; if (f < first[k] || f == first[k] && n <= corners[k]) break; first[i] = first[k]; corners[i] = corners[k]; i = k; } first[i] = f; corners[i] = n; return top;
        }
    }
}
