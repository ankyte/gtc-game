using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GheeTown
{
    /// <summary>What hangs over the lanes: neon signs, strings of bulbs from house to house, tarpaulins on bamboo. And after dark the glow of every lamp in the thick air.</summary>
    public class Bazaar : MonoBehaviour
    {
        struct Sign { public Vector3 at, glow; public Matrix4x4 m; public int kind; public Color c; } struct Tarp { public Vector3 at; public Matrix4x4 m; public int c; }
        readonly List<Sign> signs = new(); readonly List<Tarp> tarps = new(); readonly List<(Vector3 at, Color c, int run)> bulbs = new(); readonly List<(Vector3 mid, int from, int n)> runs = new(); Mesh[] shapes; Mesh cloth, wire, card; RenderParams neon, glow, dark; RenderParams[] cloths; readonly Matrix4x4[] halo = new Matrix4x4[500]; int halos; Light[] lights; float t; public int Signs => signs.Count; public int Tarps => tarps.Count; public int Strings => runs.Count; public Vector3 SignAt(int i) => signs[i].at; public Vector3 TarpAt(int i) => tarps[i].at; public Quaternion SignTurn(int i) => signs[i].m.rotation; public Vector3 StringAt(int i) => runs[i].mid; public int LightsOn { get; private set; }
        static readonly Color Pink = new(1, .16f, .5f), Cyan = new(.12f, .8f, 1), Amber = new(1, .55f, .1f), Green = new(.2f, 1, .38f), Red = new(1, .16f, .1f), Blue = new(.25f, .4f, 1), Violet = new(.65f, .26f, 1), Yellow = new(1, .82f, .2f);
        static readonly Color[] Of = { Pink, Violet, Green, Red, Green, Pink, Cyan, Blue, Cyan, Amber, Amber, Cyan, Red, Cyan, Violet, Red };

        public void Init(WorldData w)
        {
            if (!w.neon) return; shapes = new Mesh[16]; for (int i = 0; i < 16; i++) shapes[i] = Shape(i); cloth = Cloth(); card = Card(); var all = new Bounds(Vector3.zero, Vector3.one * 9000); neon = new RenderParams(w.neon) { shadowCastingMode = ShadowCastingMode.Off, worldBounds = all }; glow = new RenderParams(w.halo) { shadowCastingMode = ShadowCastingMode.Off, worldBounds = all }; dark = new RenderParams(w.tarps[^1]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = all };
            cloths = System.Array.ConvertAll(w.tarps, m => new RenderParams(m) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = all }); Hang(w); lights = new Light[10]; for (int i = 0; i < lights.Length; i++) { var g = new GameObject("NeonLight" + i); g.transform.parent = transform; var l = lights[i] = g.AddComponent<Light>(); l.type = LightType.Point; l.range = 13; l.intensity = 0; l.enabled = false; }
        }

        // ---------------------------------------------------------------- where there is a wall to hang things on
        void Hang(WorldData w)
        {
            Physics.SyncTransforms(); var sw = System.Diagnostics.Stopwatch.StartNew(); var boards = new HashSet<Vector2Int>(); for (int i = 0; i < w.items.Length; i++) { string n = w.kitNames[w.items[i].asset]; if (n.StartsWith("P_") || n.StartsWith("B_") || n.StartsWith("D_")) { var p = w.items[i].pos; for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) boards.Add(new Vector2Int(Mathf.RoundToInt(p.x / 2) + x, Mathf.RoundToInt(p.z / 2) + z)); } }
            bool Free(Vector3 p) => !boards.Contains(new Vector2Int(Mathf.RoundToInt(p.x / 2), Mathf.RoundToInt(p.z / 2))); var r = new System.Random(77); float R() => (float)r.NextDouble(); int Solidish = 1 << Layers.World | 1 << Layers.Prop; var wires = new List<Vector3>(); var home = w.home.door; var pts = Game.I.roads; Vector3 last = Vector3.one * 1e6f;
            // a flat piece of wall at this height, wide enough for the thing
            bool Wall(Vector3 from, Vector3 side, float reach, float half, float up, float down, out RaycastHit h) { if (!Physics.Raycast(from, side, out h, reach, Layers.WorldMask) || Mathf.Abs(h.normal.y) > .12f || Vector3.Dot(h.normal, -side) < .95f) return false; var along = Vector3.Cross(Vector3.up, side); foreach (var o in new[] { along * half, -along * half, Vector3.up * up, Vector3.down * down }) if (!Physics.Raycast(from + o, side, out var q, reach, Layers.WorldMask) || Mathf.Abs(q.distance - h.distance) > .14f) return false; return true; }
            for (int e = 0; e < w.edges.Length; e++)
            {
                var ed = w.edges[e]; if (ed.width < 2.4f) continue; Vector2 a = pts.P(ed.a), b = pts.P(ed.b); float L = (b - a).magnitude; if (L < 9) continue; var d = ((b - a) / L).X0Z(); bool wide = ed.width >= WorldData.Wide; float y0 = 0;
                for (float s = 4 + R() * 6; s < L - 4; s += 7 + R() * 7)
                {
                    var c = (a + (b - a) * (s / L)).X0Z(); if (Game.I.rail && Game.I.rail.Off(c.XZ()) < 9 || (c - home).sqrMagnitude < 81) continue; if (Physics.Raycast(c + Vector3.up * 2, Vector3.down, out var fl, 4, Layers.WorldMask)) y0 = fl.point.y;
                    if (ed.width is > 2.4f and < 6.4f && R() < .2f && (last - c).sqrMagnitude > 200)
                    {   // bulbs right across the lane
                        var from = c + Vector3.up * (y0 + 4.7f + R() * .7f); var sd = Vector3.Cross(Vector3.up, d); if (Physics.Raycast(from, sd, out var h1, 7, Layers.WorldMask) && Physics.Raycast(from + d * (R() * 3 - 1.5f), -sd, out var h2, 7, Layers.WorldMask) && h1.distance + h2.distance is > 3 and < 12)
                        { last = c; Vector3 p = h1.point, q = h2.point; float len = (p - q).magnitude; int n = Mathf.RoundToInt(len / .42f); int mix = r.Next(3); runs.Add(((p + q) / 2, bulbs.Count, n - 1)); var was = p; for (int i = 1; i <= n; i++) { float k = i / (float)n; var x = Vector3.Lerp(p, q, k) + Vector3.down * (4 * k * (1 - k) * len * .085f); wires.Add(was); wires.Add(x); was = x; if (i < n) bulbs.Add((x + Vector3.down * .05f, mix == 0 ? new Color(1, .68f, .34f) : mix == 1 ? new[] { Pink, Yellow, Cyan, Green }[i % 4] : new[] { Amber, Red }[i % 2], runs.Count - 1)); } }
                    }
                    foreach (int sg in new[] { -1, 1 })
                    {
                        var side = Vector3.Cross(Vector3.up, d) * sg; float reach = ed.width / 2 + 3.6f; double q = R();
                        if (q < .34 && ed.width >= 3.6f)
                        {
                            float hi = y0 + 3.55f + R() * .8f; var from = c + Vector3.up * hi; if (!Wall(from, side, reach, .3f, .5f, .5f, out var h) || h.distance < 1.7f || !Free(h.point)) continue; float size = (wide ? 1.15f : .9f) + R() * .25f; var at = h.point - side * (size * .5f + .28f); var rot = Quaternion.LookRotation(Vector3.Cross(side, Vector3.up)); if (Physics.CheckBox(at, new Vector3(size * .5f, size * .55f, .3f), rot, Solidish) || Near(at, 10)) continue; int kind = r.Next(8);
                            signs.Add(new Sign { at = at, glow = at, kind = kind, m = Matrix4x4.TRS(at, rot, Vector3.one * size), c = Of[kind] });
                        }
                        else if (q < .46 && ed.width >= 3.6f)
                        {
                            float hi = y0 + 3.2f + R() * .7f; if (!Wall(c + Vector3.up * hi, side, reach, 1.35f, .4f, .4f, out var h) || h.distance < 2 || !Free(h.point)) continue; var at = h.point - side * .07f; var rot = Quaternion.LookRotation(-side); if (Physics.CheckBox(at - side * .3f, new Vector3(1.25f, .3f, .12f), rot, Solidish) || Near(at, 10)) continue; int kind = 8 + r.Next(8); signs.Add(new Sign { at = at, glow = at - side * .5f, kind = kind, m = Matrix4x4.TRS(at, rot, Vector3.one * (.85f + R() * .15f)), c = Of[kind] });
                        }
                        else if (q < .68)
                        {
                            float hi = y0 + 2.62f; if (!Wall(c + Vector3.up * hi, side, reach, 1.25f, .1f, .6f, out var h) || h.distance < (wide ? ed.width / 2 + 1 : 1.75f) || !Free(h.point)) continue; var rot = Quaternion.LookRotation(-side); var at = h.point; if (Physics.CheckBox(at - side * .85f + Vector3.down * .3f, new Vector3(1.3f, .32f, .65f), rot, Solidish)) continue; bool clash = false; foreach (var o in tarps) if ((o.at - at).sqrMagnitude < 10) { clash = true; break; } if (clash || Near(at, 2.4f)) continue; double k = R(); tarps.Add(new Tarp { at = at, m = Matrix4x4.TRS(at, rot, new Vector3(1, 1, .92f + R() * .12f)), c = k < .5 ? 0 : k < .76 ? 1 : k < .9 ? 2 : 3 });
                        }
                    }
                }
            }
            wire = Wires(wires); Debug.Log($"Bazaar: {signs.Count} neon signs, {runs.Count} strings of bulbs, {tarps.Count} tarpaulins, {sw.ElapsedMilliseconds} ms");
        }
        bool Near(Vector3 p, float r) { foreach (var s in signs) if ((s.at - p).sqrMagnitude < r * r) return true; return false; }

        // ---------------------------------------------------------------- shapes
        class Build
        {
            public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector2> uv = new(); public readonly List<int> t = new(), t2 = new();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect u, List<int> to) { int k = v.Count; var nn = Vector3.Cross(b - a, d - a).normalized; v.AddRange(new[] { a, b, c, d }); for (int i = 0; i < 4; i++) n.Add(nn); uv.AddRange(new[] { new Vector2(u.xMin, u.yMin), new Vector2(u.xMin, u.yMax), new Vector2(u.xMax, u.yMax), new Vector2(u.xMax, u.yMin) }); to.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            /// <summary>A square bar from one point to another.</summary>
            public void Bar(Vector3 p, Vector3 q, float w, Rect u, List<int> to) { var f = (q - p).normalized; var s = Vector3.Cross(Mathf.Abs(f.y) > .9f ? Vector3.right : Vector3.up, f).normalized * w; var o = Vector3.Cross(f, s); Vector3[] c = { -s - o, -s + o, s + o, s - o }; for (int i = 0; i < 4; i++) { var a = c[i]; var b = c[(i + 1) % 4]; Quad(p + a, q + a, q + b, p + b, u, to); } }
            public Mesh Done(string name) { var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = t2.Count > 0 ? 2 : 1; m.SetTriangles(t, 0); if (t2.Count > 0) m.SetTriangles(t2, 1); m.RecalculateBounds(); return m; }
        }
        static readonly Rect Black = new(.0008f, .7502f, .0004f, .0004f);
        static Mesh Shape(int i)
        {
            var b = new Build(); if (i < 8)
            {
                var u = new Rect(i % 4 * .25f, .75f - i / 4 * .25f, .25f, .25f); const float h = .5f, z = .055f; b.Quad(new(h, -h, z), new(h, h, z), new(-h, h, z), new(-h, -h, z), u, b.t); b.Quad(new(-h, -h, -z), new(-h, h, -z), new(h, h, -z), new(h, -h, -z), u, b.t);
                b.Quad(new(-h, -h, z), new(-h, h, z), new(-h, h, -z), new(-h, -h, -z), Black, b.t); b.Quad(new(h, -h, -z), new(h, h, -z), new(h, h, z), new(h, -h, z), Black, b.t); b.Quad(new(-h, h, -z), new(-h, h, z), new(h, h, z), new(h, h, -z), Black, b.t); b.Quad(new(-h, -h, z), new(-h, -h, -z), new(h, -h, -z), new(h, -h, z), Black, b.t); foreach (float y in new[] { -.3f, .3f }) b.Bar(new(h, y, 0), new(h + .32f, y, 0), .016f, Black, b.t);
            }
            else { int k = i - 8; var u = new Rect(k % 2 * .5f, .375f - k / 2 * .125f, .5f, .125f); const float w = 1.35f, h = .3375f; b.Quad(new(w, -h, .05f), new(w, h, .05f), new(-w, h, .05f), new(-w, -h, .05f), u, b.t); foreach (int s in new[] { -1, 1 }) { b.Bar(new(-w, h * s, .02f), new(w, h * s, .02f), .03f, Black, b.t); b.Bar(new(w * s, -h, .02f), new(w * s, h, .02f), .03f, Black, b.t); } }
            return b.Done("Neon" + i);
        }
        /// <summary>A tarpaulin tied to the wall, its front edge on a bamboo that two struts hold up.</summary>
        static Mesh Cloth()
        {
            var b = new Build(); const int X = 10, Z = 6; const float W = 1.3f, D = 1.4f; Vector3 P(int i, int j) { float x = i / (float)X * 2 - 1, z = j / (float)Z; float sag = (1 - x * x) * Mathf.Sin(z * Mathf.PI) * .11f + Mathf.Sin(x * 9 + z * 4) * .012f; return new Vector3(x * W, -.17f * z - sag, .02f + z * D); }
            for (int j = 0; j <= Z; j++) for (int i = 0; i <= X; i++) { b.v.Add(P(i, j)); var du = P(Mathf.Min(i + 1, X), j) - P(Mathf.Max(i - 1, 0), j); var dv = P(i, Mathf.Min(j + 1, Z)) - P(i, Mathf.Max(j - 1, 0)); b.n.Add(Vector3.Cross(dv, du).normalized); b.uv.Add(new Vector2(i / (float)X, j / (float)Z)); }
            int Id(int i, int j) => j * (X + 1) + i; for (int j = 0; j < Z; j++) for (int i = 0; i < X; i++) b.t.AddRange(new[] { Id(i, j), Id(i, j + 1), Id(i + 1, j + 1), Id(i, j), Id(i + 1, j + 1), Id(i + 1, j) });
            // the hem hangs down in front
            var full = new Rect(0, 0, 1, 1); for (int i = 0; i < X; i++) { Vector3 p = P(i, Z), q = P(i + 1, Z); float h1 = .17f + .04f * Mathf.Sin(i * 2.1f), h2 = .17f + .04f * Mathf.Sin((i + 1) * 2.1f); b.Quad(q + Vector3.down * h2, q, p, p + Vector3.down * h1, full, b.t); }
            foreach (int s in new[] { -1, 1 }) { b.Bar(new(s * 1.18f, -.19f, 1.38f), new(s * 1.18f, -1.0f, .02f), .021f, full, b.t2); } b.Bar(new(-1.36f, -.20f, 1.39f), new(1.36f, -.20f, 1.39f), .023f, full, b.t2); return b.Done("Tarpaulin");
        }
        static Mesh Card() { var m = new Mesh { name = "Card" }; m.vertices = new Vector3[] { new(-.5f, -.5f), new(-.5f, .5f), new(.5f, .5f), new(.5f, -.5f) }; m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.bounds = new Bounds(Vector3.zero, Vector3.one * 50); return m; }
        static Mesh Wires(List<Vector3> l) { var b = new Build(); for (int i = 0; i < l.Count; i += 2) b.Bar(l[i], l[i + 1], .009f, new Rect(0, 0, 1, 1), b.t); return b.Done("Strings"); }

        // ---------------------------------------------------------------- drawing
        void Halo(Vector3 p, float size, Color c, float k, float cone = 0) { halo[halos++] = Glow(p, size, c, k, cone); if (halos == halo.Length) Flush(); }
        void Flush() { if (halos == 0) return; Graphics.RenderMeshInstanced(glow, card, 0, halo, halos); halos = 0; }
        // what hangs near enough and in front, chosen five times a second or when the camera has moved on. Going through all signs, sheets and bulbs for every picture took half a millisecond
        readonly Matrix4x4[][] signNow = new Matrix4x4[16][], tarpNow = new Matrix4x4[8][]; readonly int[] signN = new int[16], tarpN = new int[8]; readonly List<Matrix4x4> still = new(); Vector3 chosenAt = Vector3.one * 1e6f, chosenTo; float chooseT, wasOn; readonly Matrix4x4[] part = new Matrix4x4[500];
        void Choose(Vector3 cp, Vector3 f, Game g, float on, float haze)
        {
            bool See(Vector3 p, float far, float size = 7) { var d = p - cp; float q = d.sqrMagnitude; return q < far * far && (q < 225 || Vector3.Dot(d, f) > -size); } System.Array.Clear(signN, 0, 16); System.Array.Clear(tarpN, 0, 8); still.Clear();
            foreach (var s in signs) if (See(s.at, 170)) { var l = signNow[s.kind] ??= new Matrix4x4[120]; if (signN[s.kind] < l.Length) l[signN[s.kind]++] = s.m; } foreach (var s in tarps) if (See(s.at, 105, 14)) { var l = tarpNow[s.c] ??= new Matrix4x4[200]; if (tarpN[s.c] < l.Length) l[tarpN[s.c]++] = s.m; }
            if (on <= 0) return; void Keep(Vector3 p, float size, Color c, float k, float cone = 0) => still.Add(Glow(p, size, c, k, cone)); foreach (var s in signs) if (See(s.at, 120)) Keep(s.glow, s.kind < 8 ? 3.4f : 4.4f, s.c, .20f * on * haze); foreach (var (mid, from, n) in runs) if (See(mid, 75, 11)) for (int i = 0; i < n; i++) { var b = bulbs[from + i]; Keep(b.at, .34f, b.c, 1.5f * on); }
            foreach (var p in g.render.lamps) if (See(p, 130)) { Keep(p, 3.2f, new Color(1, .7f, .38f), .42f * on * haze); if ((p - cp).sqrMagnitude < 70 * 70) Keep(p, 7.5f, new Color(1, .7f, .4f), .13f * on * haze, 7.2f); }
        }
        static Matrix4x4 Glow(Vector3 p, float size, Color c, float k, float cone) { var m = Matrix4x4.zero; m.m00 = size; m.m01 = c.r * k; m.m11 = c.g * k; m.m21 = c.b * k; m.m22 = cone; m.m03 = p.x; m.m13 = p.y; m.m23 = p.z; m.m33 = 1; return m; }
        void LateUpdate()
        {
            var g = Game.I; if (shapes == null || !g || !g.day || !g.cam || g.home.Shown) { if (lights != null) foreach (var l in lights) l.enabled = false; return; } var cp = g.cam.transform.position; var f = g.cam.transform.forward; float night = Mathf.Max(g.day.Night, g.day.Cloud > .95f ? g.day.Rain * .55f : 0), haze = Prefs.Cinema switch { 0 => .35f, 1 => .7f, _ => 1 }, on = night > .12f ? Mathf.InverseLerp(.12f, .5f, night) : 0;
            if ((chooseT -= Time.unscaledDeltaTime) <= 0 || (cp - chosenAt).sqrMagnitude > 9 || Vector3.Dot(f, chosenTo) < .96f || on > 0 != wasOn > 0) { chooseT = .2f; chosenAt = cp; chosenTo = f; wasOn = on; Choose(cp, f, g, on, haze); }
            for (int k = 0; k < 16; k++) if (signN[k] > 0) Graphics.RenderMeshInstanced(neon, shapes[k], 0, signNow[k], signN[k]); for (int k = 0; k < cloths.Length - 1; k++) if (tarpN[k] > 0) { Graphics.RenderMeshInstanced(cloths[k], cloth, 0, tarpNow[k], tarpN[k]); Graphics.RenderMeshInstanced(cloths[^1], cloth, 1, tarpNow[k], tarpN[k]); } if (wire) Graphics.RenderMesh(dark, wire, 0, Matrix4x4.identity);
            if (on > 0)
            {
                for (int i = 0; i < still.Count; i += 500) { int n = Mathf.Min(500, still.Count - i); still.CopyTo(i, part, 0, n); Graphics.RenderMeshInstanced(glow, card, 0, part, n); }
                bool See(Vector3 p) { var d = p - cp; float q = d.sqrMagnitude; return q < 150 * 150 && (q < 100 || Vector3.Dot(d, f) > -2); } foreach (var c in g.traffic.cars) if (See(c.pos)) Lamps(c.transform, c.Fwd, c.half, c.len, c.Two, c.speed < .6f, c.id, c.GetHashCode(), cp, on * haze); foreach (var v in Vehicle.All) if ((v.driven || v.ai) && !v.wreck && See(v.transform.position)) Lamps(v.transform, v.transform.forward, v.model.bounds.extents.x, v.model.bounds.extents.z, v.spec.twoWheel, v.driven && GameInput.Throttle < -.1f || v.rb.linearVelocity.sqrMagnitude < .5f, v.id, 0, cp, on * haze); foreach (var c in g.wanted.cars) if (c && c.Beacon is { k: > 0 } b && See(b.at)) Halo(b.at, 3.4f, b.c, .8f * b.k * on); Flush();
            }
            if ((t -= Time.unscaledDeltaTime) > 0) return; t = .3f; LightsOn = 0; var at = g.FocusPoint; var best = new (float d, int i)[lights.Length]; for (int i = 0; i < best.Length; i++) best[i] = (night > .15f ? 48 * 48 : 0, -1); if (night > .15f) for (int i = 0; i < signs.Count + runs.Count; i++) { float d = ((i < signs.Count ? signs[i].at : runs[i - signs.Count].mid) - at).sqrMagnitude; if (d >= best[^1].d) continue; int j = best.Length - 1; while (j > 0 && best[j - 1].d > d) { best[j] = best[j - 1]; j--; } best[j] = (d, i); }
            for (int i = 0; i < lights.Length; i++) { var l = lights[i]; l.enabled = best[i].i >= 0; if (!l.enabled) continue; float dusk = Mathf.InverseLerp(.15f, .6f, night) * Mathf.InverseLerp(48, 38, Mathf.Sqrt(best[i].d)); if (best[i].i >= signs.Count) { l.transform.position = runs[best[i].i - signs.Count].mid + Vector3.down * .5f; l.color = new Color(1, .70f, .40f); l.intensity = 9 * dusk; LightsOn++; continue; } var s = signs[best[i].i]; var hung = s.m.rotation * (s.kind < 8 ? Vector3.left * 1.1f : Vector3.forward * 1.1f); l.transform.position = s.glow + hung + Vector3.down * .5f; l.color = Color.Lerp(s.c, Color.white, .22f); l.intensity = 12 * dusk; LightsOn++; }
        }
        void Lamps(Transform tr, Vector3 fwd, float half, float len, bool two, bool stop, string id, int seed, Vector3 cp, float on)
        {
            var p = tr.position; var to = (cp - p).normalized; float d = Vector3.Dot(to, fwd), h = id is "Bus" or "Truck" ? 1.02f : two ? .86f : .74f; var r = tr.right; if (d > .05f) { var c = new Color(1, .9f, .72f) * (.72f * Mathf.Pow(d, 1.5f) * on); if (two) Halo(p + fwd * len + Vector3.up * h, 1.35f, c, 1); else { Halo(p + fwd * len + r * (half * .68f) + Vector3.up * h, 1.4f, c, 1); Halo(p + fwd * len - r * (half * .68f) + Vector3.up * h, 1.4f, c, 1); } }
            else if (d < -.05f) { var c = new Color(1, .06f, .03f) * ((stop ? 1.15f : .62f) * Mathf.Pow(-d, .8f) * on); if (two) Halo(p - fwd * len + Vector3.up * h, .65f, c, 1); else { Halo(p - fwd * len + r * (half * .78f) + Vector3.up * (h + .06f), .8f, c, 1); Halo(p - fwd * len - r * (half * .78f) + Vector3.up * (h + .06f), .8f, c, 1); } }
            if (id == "AutoRickshaw" && seed % 3 == 0) Halo(p + Vector3.up * 1.42f - fwd * .3f, 1.7f, (Mathf.Abs(seed) / 3 % 3) switch { 0 => Pink, 1 => Cyan, _ => Green }, .30f * on);
        }
    }
}
