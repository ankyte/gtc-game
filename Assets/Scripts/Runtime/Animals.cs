using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace GheeTown
{
    /// <summary>One animal: a set of poses that flow into each other close to the camera and are simply swapped farther off.</summary>
    public class Beast : MonoBehaviour
    {
        public AnimalModel m; public float phase, pace, idle, side, flee, y, patience, probe, nextCall; public Hop hop; public int doing; public Vector3 vel, goal, from; public float t, up, r, spin; public bool still; /// <summary>Resting in the middle of the road with the legs folded; up counts the getting to its feet.</summary>
        public bool lying, rests; MeshFilter mf; MeshRenderer mr; Mesh soft; static readonly Dictionary<Mesh, (NativeArray<Vector3> v, NativeArray<Vector3> n)> kept = new();
        public static Beast Create(AnimalModel m, Transform root) { var g = new GameObject(m.id); g.transform.parent = root; var b = g.AddComponent<Beast>(); b.m = m; b.mf = g.AddComponent<MeshFilter>(); b.mr = g.AddComponent<MeshRenderer>(); b.mr.sharedMaterials = m.mats; return b; }
        static (NativeArray<Vector3> v, NativeArray<Vector3> n) Of(Mesh q) { if (!kept.TryGetValue(q, out var a)) kept[q] = a = (new NativeArray<Vector3>(q.vertices, Allocator.Persistent), new NativeArray<Vector3>(q.normals, Allocator.Persistent)); return a; }
        /// <summary>Somewhere between two poses, corner by corner.</summary>
        [BurstCompile] struct Between : IJob { [ReadOnly] public NativeArray<float3> a, b, an, bn; [WriteOnly] public NativeArray<float3> v, n; public float f; public void Execute() { for (int i = 0; i < v.Length; i++) { v[i] = math.lerp(a[i], b[i], f); n[i] = math.lerp(an[i], bn[i], f); } } }
        /// <summary>Shows a moment of a movement: at runs from 0 to 1 over the whole cycle.</summary>
        public void Show(Mesh[] near, Mesh[] far, float at, float dist)
        {
            if (near.Length == 0) return; at = Mathf.Repeat(at, 1) * near.Length; int i = Mathf.Min((int)at, near.Length - 1), k = (i + 1) % near.Length; float f = at - i; if (dist > 42 && far.Length == near.Length) { mf.sharedMesh = far[i]; return; } if (dist > 21 || near.Length == 1) { mf.sharedMesh = near[i]; return; }
            if (!soft) { soft = Instantiate(near[0]); soft.MarkDynamic(); } var (a, an) = Of(near[i]); var (b, bn) = Of(near[k]); if (mf.sharedMesh == soft && dist > 11 && (Time.frameCount + GetHashCode() & 1) == 0) return; var v = new NativeArray<float3>(a.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory); var n = new NativeArray<float3>(a.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            new Between { a = a.Reinterpret<float3>(), b = b.Reinterpret<float3>(), an = an.Reinterpret<float3>(), bn = bn.Reinterpret<float3>(), v = v, n = n, f = f }.Run(); soft.SetVertices(v); soft.SetNormals(n); v.Dispose(); n.Dispose(); mf.sharedMesh = soft;
        }
        public void One(Mesh q) { if (mf.sharedMesh != q) mf.sharedMesh = q; }
        void OnDestroy() { if (soft) Destroy(soft); }
    }

    /// <summary>Street animals: cows that stand where they like, dogs, cats, crows on the rubbish, and kites over the roofs.</summary>
    public class Animals : MonoBehaviour
    {
        public readonly List<Beast> ground = new(), birds = new(), Big = new(); readonly System.Random rnd = new(21); RoadGraph.Near local; float t; AudioSource voice; Vector3 sky; float quiet; static readonly (string id, int n)[] Herd = { ("CowBrown", 2), ("CowBlack", 1), ("Dog", 7), ("Puppy", 3), ("Cat", 5) };
        const float Far = 100; float R01 => (float)rnd.NextDouble();

        void Start()
        {
            int cows = 0; var w = Game.I.world; foreach (var (id, n) in Herd) for (int i = 0; i < n; i++) { var b = Beast.Create(w.Animal(id), transform); b.gameObject.SetActive(false); float s = id.StartsWith("Cow") ? .94f + R01 * .12f : .9f + R01 * .2f; b.transform.localScale = Vector3.one * s; ground.Add(b); if (!id.StartsWith("Cow")) continue; b.rests = cows++ != 1; b.gameObject.layer = Layers.Prop; var c = b.gameObject.AddComponent<BoxCollider>(); var z = b.m.size; c.center = new Vector3(0, z.y * .52f, 0); c.size = new Vector3(z.x * .85f, z.y * .8f, z.z * .88f); var rb = b.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; }
            for (int i = 0; i < 14; i++) { var b = Beast.Create(w.Animal("Crow"), transform); b.gameObject.SetActive(false); b.doing = -1; b.side = i / 5; birds.Add(b); } for (int i = 0; i < 6; i++) { var b = Beast.Create(w.Animal("Kite"), transform); b.doing = 9; b.r = 22 + R01 * 48; b.up = 34 + R01 * 34; b.spin = (R01 < .5f ? -1 : 1) * (6.5f + R01 * 2.5f) / b.r; b.t = R01 * 6.28f; b.transform.localScale = Vector3.one * (1 + R01 * .15f); birds.Add(b); }
            for (int i = 0; i < 7; i++) { var b = Beast.Create(w.Animal("Crow"), transform); b.doing = 8; b.r = 62 + R01 * 9; b.up = 19 + R01 * 5; b.spin = .125f; b.t = i * .055f + R01 * .02f; birds.Add(b); } voice = gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0;
        }

        /// <summary>Everything that hears a shot or a crash makes off. Cows stay calm and only slowly rise if right next to danger.</summary>
        public void Scare(Vector3 at, float r) { foreach (var b in ground) if (b.gameObject.activeSelf && (b.transform.position - at).sqrMagnitude < r * r) { if (b.m.id.StartsWith("Cow")) { if (b.lying && (b.transform.position - at).sqrMagnitude < 12 * 12) b.patience = 6; } else { b.flee = 5 + R01 * 4; b.from = at; b.idle = 0; } } foreach (var b in birds) if (b.doing == 0 && (b.transform.position - at).sqrMagnitude < r * r) Lift(b); }
        /// <summary>A horn behind a cow has some effect, though not at once.</summary>
        public void MakeWay(Vehicle v) { foreach (var b in Big) { var q = v.transform.InverseTransformPoint(b.transform.position); if (q.z > 0 && q.z < 13 && Mathf.Abs(q.x) < 2.6f) b.patience += 1.6f; } }
        void Call(Beast b, AudioClip c, float v, float far) { if (Time.time < quiet) return; quiet = Time.time + .7f; Game.I.combat.Sound(c, b.transform.position, v, far); }

        void Update()
        {
            var g = Game.I; if (!g || g.state == GameState.Loading) return; float dt = Time.deltaTime; if (dt <= 0) return; var pp = g.FocusPoint; if (g.home.Shown) pp.y = 0; var eye = g.cam.transform.position;
            Big.Clear(); foreach (var b in ground) { if (!b.gameObject.activeSelf) continue; var d = (b.transform.position - pp).sqrMagnitude; if (d > Far * Far) { b.gameObject.SetActive(false); continue; } if (b.m.id[0] == 'C' && b.m.id[1] == 'o') Big.Add(b); Walk(b, g, dt, (b.transform.position - eye).magnitude); }
            sky = Vector3.Lerp(sky == default ? pp : sky, pp, dt * .12f); foreach (var b in birds) Bird(b, g, dt, eye, pp); if ((t -= dt) > 0) return; t = .15f; foreach (var b in ground) if (!b.gameObject.activeSelf) { if (Place(b, pp)) break; }
        }

        bool Place(Beast b, Vector3 pp)
        {
            var R = Game.I.roads; local ??= new RoadGraph.Near(R, R.walkEdges, 95, e => e.width >= WorldData.Wide ? 2.4f : 1); bool cow = b.m.id.StartsWith("Cow"); for (int k = 0; k < 14; k++)
            {
                int e = local.Pick(pp.XZ(), rnd); if (e < 0) return false; var ed = Game.I.world.edges[e]; if (cow && ed.width < (b.rests ? WorldData.Wide : 4)) continue; Vector2 a = R.P(ed.a), c = R.P(ed.b), d = (c - a).normalized; bool rev = R01 < .5f; b.hop = rev ? new Hop { from = ed.b, to = ed.a, edge = e } : new Hop { from = ed.a, to = ed.b, edge = e }; if (rev) d = -d; b.side = b.rests ? (R01 - .5f) * .5f : Side(b, ed); if (b.rests && (c - a).magnitude < 15) continue; var p = Vector2.Lerp(a, c, b.rests ? .3f + R01 * .4f : R01) + new Vector2(-d.y, d.x) * b.side; float m = (p - pp.XZ()).magnitude; if (m > 90 || m < 7 || Time.timeSinceLevelLoad > 4 && m < 50 && Game.I.InView(p.X0Z(), 2)) continue;
                if (Physics.CheckSphere(p.X0Z(.9f), cow ? .8f : .3f, Layers.SolidMask) || Game.I.rail.Off(p) < (b.rests ? 16 : 6)) continue;
                if (cow)
                {
                    bool nearCricket = false; if (StreetLife.I) foreach (var sc in StreetLife.I.Live) if (sc.kind == "Cricket" && (sc.at.XZ() - p).sqrMagnitude < 14 * 14) { nearCricket = true; break; }
                    if (nearCricket) continue;
                    bool nearBin = false; foreach (var col in Physics.OverlapSphere(p.X0Z(.8f), 4.2f, 1 << Layers.Prop)) if (col.TryGetComponent<PropRef>(out var pr) && pr.asset is "Bins" or "Skip") { nearBin = true; break; }
                    if (nearBin) continue;
                }
                if (b.rests && ((Game.I.home.Door.XZ() - p).sqrMagnitude < 144 || Big.Exists(q => (q.transform.position.XZ() - p).sqrMagnitude < 400))) continue; b.gameObject.SetActive(true); b.transform.SetPositionAndRotation(p.X0Z(), Quaternion.LookRotation(d.X0Z())); b.idle = cow ? 10 + R01 * 24 : 3 + R01 * 16; b.doing = rnd.Next(3); b.flee = b.patience = 0; b.phase = R01; b.pace = cow ? .28f + R01 * .10f : b.m.id == "Cat" ? .8f : .95f + R01 * .3f; Ground(b); if (cow) { b.lying = b.rests; b.up = 0; Fit(b); if (b.lying) b.transform.Rotate(0, (R01 - .5f) * 44, 0); } return true;
            }
            return false;
        }
        float Side(Beast b, RoadEdge e) { float s = R01 < .5f ? -1 : 1, h = e.width / 2; return b.m.id.StartsWith("Cow") ? s * (R01 < .22f ? h * .35f : Mathf.Max(0, h - .75f)) : s * Mathf.Max(0, h - .2f - R01 * .5f); }
        static void Ground(Beast b) { if (Physics.Raycast(b.transform.position + Vector3.up * 1.1f, Vector3.down, out var h, 2, Layers.WorldMask)) b.y = h.point.y; }

        /// <summary>The box a car runs into: low while the cow lies.</summary>
        static void Fit(Beast b) { var c = b.GetComponent<BoxCollider>(); var z = b.m.size; float h = b.lying ? .56f : .8f; c.center = new Vector3(0, b.lying ? z.y * .28f : z.y * .52f, 0); c.size = new Vector3(z.x * .85f, z.y * h, z.z * (b.lying ? .74f : .88f)); }
        /// <summary>A cow at rest in the road chews on while the traffic finds its way round. Long hooting, or a fright, gets her up.</summary>
        void Rest(Beast b, Game g, float dt, float dist)
        {
            var p = b.transform.position; if (b.up <= 0)
            {
                if ((b.probe -= dt) <= 0) { b.probe = .25f; Ground(b); bool pushed = false; foreach (var c in g.traffic.cars) if (c.stuck > 5 && (c.pos - p).sqrMagnitude < 70 && Vector3.Dot(p - c.pos, c.Fwd) > 0) pushed = true; b.patience = pushed ? b.patience + .25f : Mathf.Max(0, b.patience - .03f); if (Time.time > b.nextCall) { b.nextCall = Time.time + 16 + R01 * 34; if (dist < 38) Call(b, Synth.Moo, .45f, 45); } }
                b.phase += dt * .16f; b.Show(b.m.sit, b.m.sitFar, b.phase, dist); p.y = b.y; b.transform.position = p; if (b.patience < 6 && b.flee <= 0) return; b.up = .001f; b.patience = 0; Call(b, Synth.Moo, .8f, 45);
            }
            b.up += dt / (b.flee > 0 ? 1 : 1.7f); if (b.up < 1) { float k = Mathf.SmoothStep(0, 1, b.up); b.Show(new[] { b.m.sit[0], b.m.stand[0] }, new[] { b.m.sitFar[0], b.m.standFar[0] }, k * .4999f, Mathf.Min(dist, 40)); return; }
            b.lying = false; b.up = 0; b.idle = b.flee > 0 ? 0 : .8f; b.doing = 0; Fit(b); var e = g.world.edges[b.hop.edge]; b.side = (b.side < 0 ? -1 : 1) * Mathf.Max(.2f, e.width / 2 - .6f);
        }
        void Walk(Beast b, Game g, float dt, float dist)
        {
            if (b.lying) { Rest(b, g, dt, dist); return; }
            var R = g.roads; var tr = b.transform; var p = tr.position; bool cow = b.m.id.StartsWith("Cow"); float pace = b.pace; if ((b.probe -= dt) <= 0)
            {   // looks around a few times a second
                b.probe = .22f; Ground(b); bool pushed = false; foreach (var v in Vehicle.All) { var u = v.rb.linearVelocity; float sp = u.magnitude; if (sp < 2.5f || (v.transform.position - p).sqrMagnitude > 200) continue; var rel = p - v.transform.position; float z = Vector3.Dot(rel, u / sp), x = Vector3.Cross(u / sp, rel).y; if (z < 0 || z > sp * 1.1f + 2 || Mathf.Abs(x) > 1.8f) continue; if (cow) { if (z < 3.4f) { b.flee = 3; b.from = v.transform.position; Call(b, Synth.Moo, .8f, 45); } } else { b.flee = Mathf.Max(b.flee, 1.6f); b.from = p - new Vector3(u.z, 0, -u.x).normalized * (x >= 0 ? 1 : -1) * 3; } }
                if (cow) { foreach (var c in g.traffic.cars) if (c.speed < 1 && (c.pos - p).sqrMagnitude < 56 && Vector3.Dot(p - c.pos, c.Fwd) > 0) pushed = true; b.patience = pushed ? b.patience + .22f : Mathf.Max(0, b.patience - .05f); if (b.patience > 2.6f) { b.patience = 0; b.idle = 0; var e0 = g.world.edges[b.hop.edge]; b.side = Mathf.Sign(b.side) * Mathf.Max(.2f, e0.width / 2 - .5f); } if (StreetLife.I) foreach (var sc in StreetLife.I.Live) if (sc.kind == "Cricket" && (sc.at - p).XZ().sqrMagnitude < 10 * 10) { b.flee = Mathf.Max(b.flee, 2.2f); b.from = sc.at; break; } }
                else if (!g.player.vehicle && (g.player.Pos - p).sqrMagnitude < 5 && g.player.SpeedNow > 3.5f && b.flee <= 0) { b.flee = 2; b.from = g.player.Pos; if (b.m.id != "Cat") Call(b, Synth.Bark, .55f, 40); else Call(b, Synth.Meow, .5f, 25); }
                if (Time.time > b.nextCall) { b.nextCall = Time.time + 14 + R01 * 34; if (dist < 38) { if (cow) Call(b, Synth.Moo, .5f, 45); else if (b.m.id == "Cat") Call(b, Synth.Meow, .3f, 20); else if (R01 < .6f) Call(b, Synth.Bark, .4f, 45); } }
            }
            if (b.flee > 0)
            {
                b.flee -= dt; pace = cow ? .42f : 4.6f; var away = cow ? tr.forward : (p - b.from).XZ().X0Z().normalized; if (away == Vector3.zero) away = tr.forward; var to = p + away * pace * dt; bool wall = Physics.CheckSphere(p + away * (cow ? 1.3f : .5f) + Vector3.up * .55f, cow ? .5f : .22f, Layers.SolidMask & ~(cow ? 1 << Layers.Prop : 0)); if (wall) { if (cow) { b.flee = 0; b.idle = 10 + R01 * 12; pace = 0; } else b.from = p - Vector3.Cross(Vector3.up, away) * (R01 < .5f ? 2 : -2) + away * .5f; to = p; } Step(b, to, away, pace, dt, dist); return;
            }
            if (b.idle > 0)
            {
                b.idle -= dt; bool graze = b.doing > 0 && b.m.eat.Length > 1; b.phase += dt * (graze ? .33f : .25f); float w = b.phase; if (graze) { w = Mathf.PingPong(b.phase * 2, 1) * (b.m.eat.Length - 1) / b.m.eat.Length; b.Show(b.m.eat, b.m.eatFar, w, dist); } else b.Show(b.m.stand, b.m.standFar, w, dist); p.y = b.y; tr.position = p; return;
            }
            Vector2 a = R.P(b.hop.from), c1 = R.P(b.hop.to), d = c1 - a; float len = d.magnitude; d /= len; var nrm = new Vector2(-d.y, d.x); float s = Vector2.Dot(p.XZ() - a, d); if (s > len - .5f) { float keep = Mathf.Sign(b.side); if (!R.NextHop(b.hop, rnd, 0, true, out var nx) || cow && (g.world.edges[nx.edge].width < 4 || Vector2.Dot(d, (R.P(nx.to) - R.P(nx.from)).normalized) < .45f)) { if (cow) { b.idle = 14 + R01 * 20; b.doing = rnd.Next(3); b.hop = new Hop { from = b.hop.to, to = b.hop.from, edge = b.hop.edge }; b.side = -b.side; return; } b.hop = new Hop { from = b.hop.to, to = b.hop.from, edge = b.hop.edge }; b.side = -b.side; } else { b.hop = nx; b.side = Mathf.Abs(Side(b, g.world.edges[nx.edge])) * keep; } if (R01 < (cow ? .75f : .5f)) { b.idle = (cow ? 12 : 4) + R01 * (cow ? 22 : 18); b.doing = rnd.Next(3); } return; }
            if (g.rail.Off(p.XZ()) is < 9 and > 4 && g.rail.Hold(p, d.X0Z(), 1) < 2) { b.idle = 2; b.doing = 0; return; } if (rnd.NextDouble() < dt * (cow ? .055f : .035f)) { b.idle = (cow ? 12 : 5) + R01 * 20; b.doing = rnd.Next(3); }
            Vector3 dir;
            if (cow) { float lat = b.side - Vector2.Dot(p.XZ() - a, nrm); dir = (d + nrm * Mathf.Clamp(lat * .08f, -.12f, .12f)).normalized.X0Z(); }
            else dir = ((a + d * Mathf.Min(s + 2.2f, len) + nrm * b.side) - p.XZ()).X0Z().normalized;
            var next = p + dir * pace * dt; if (Physics.CheckSphere(p + dir * (cow ? 1.35f : .45f) + Vector3.up * .55f, cow ? .4f : .18f, 1 << Layers.World | 1 << Layers.Vehicle | (cow ? 0 : 1 << Layers.Prop))) { b.patience += dt; next = p; if (b.patience > 1.2f) { b.patience = 0; if (cow) { b.idle = 10 + R01 * 16; b.doing = rnd.Next(3); } else { b.hop = new Hop { from = b.hop.to, to = b.hop.from, edge = b.hop.edge }; b.side *= -.6f; } } pace = 0; } Step(b, next, dir, pace, dt, dist);
        }
        void Step(Beast b, Vector3 to, Vector3 dir, float pace, float dt, float dist) { bool cow = b.m.id.StartsWith("Cow"); to.y = Mathf.MoveTowards(b.transform.position.y, b.y, dt * 1.5f); b.transform.SetPositionAndRotation(to, Quaternion.Slerp(b.transform.rotation, Quaternion.LookRotation(dir), 1 - Mathf.Exp(-(cow ? 1.1f : b.flee > 0 ? 9f : 2.6f) * dt))); b.phase += pace * dt / (b.m.stride * b.transform.localScale.x); if (pace > 0) b.Show(b.m.walk, b.m.walkFar, b.phase, dist); else b.Show(b.m.stand, b.m.standFar, 0, dist); }

        // ---- birds: doing -1 hidden, 0 on the ground, 1 flying to a new place, 8 a flock overhead, 9 a kite
        void Lift(Beast b) { b.doing = 1; b.t = 0; b.goal = Spot(b.transform.position, 24, 60); if (R01 < .4f) Call(b, Synth.Caw, .5f, 50); }
        Vector3 Spot(Vector3 near, float lo, float hi) { var R = Game.I.roads; for (int k = 0; k < 8; k++) { float a = R01 * 6.28f, r = lo + (hi - lo) * R01; var q = near.XZ() + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; if (R.Nearest(q, true, out int e, out var on)) { var ed = Game.I.world.edges[e]; var d = (R.P(ed.b) - R.P(ed.a)).normalized; return (on + new Vector2(-d.y, d.x) * (ed.width / 2 - .4f) * (R01 < .5f ? 1 : -1)).X0Z(); } } return near; }
        Vector3 flock; readonly Vector3[] flocks = new Vector3[4];
        void Bird(Beast b, Game g, float dt, Vector3 eye, Vector3 pp)
        {
            bool dark = g.day.Night > .55f || g.day.Rain > .5f, room = g.home.Shown; var tr = b.transform; if (b.doing >= 8) { if (b.gameObject.activeSelf == (dark || room)) b.gameObject.SetActive(!dark && !room); if (dark || room) return; b.t += b.spin * dt; float a = b.t; var at = sky + new Vector3(Mathf.Cos(a) * b.r, b.up + Mathf.Sin(a * 2.3f + b.r) * 2.2f, Mathf.Sin(a) * b.r); var fwd = new Vector3(-Mathf.Sin(a), .02f * Mathf.Cos(a * 2.3f), Mathf.Cos(a)) * Mathf.Sign(b.spin); tr.SetPositionAndRotation(at, Quaternion.LookRotation(fwd) * Quaternion.Euler(0, 0, b.doing == 9 ? -Mathf.Sign(b.spin) * 16 : -6)); b.phase += dt * (b.doing == 9 ? 1.5f : 3.4f); float dist = (at - eye).magnitude * (b.doing == 9 ? .45f : .7f); if (b.doing == 9 && Mathf.Repeat(b.t * 1.7f + b.r, 6.28f) > 1.3f && b.m.glide) b.One(dist > 42 ? b.m.glideFar : b.m.glide); else b.Show(b.m.fly, b.m.flyFar, b.phase, dist); return; }
            if (b.doing == -1 || (tr.position - pp).sqrMagnitude > 85 * 85 || dark)
            {
                if (dark || room) { b.doing = -1; b.gameObject.SetActive(false); return; } int k = (int)b.side; if (flocks[k] == default || (flocks[k] - pp).sqrMagnitude > 80 * 80) { var s = Spot(pp, Time.timeSinceLevelLoad < 4 ? 12 : 40, 62); if (Time.timeSinceLevelLoad > 4 && g.InView(s, 3)) return; flocks[k] = s; }
                var q = flocks[k] + new Vector3(R01 - .5f, 0, R01 - .5f) * 3.2f; if (!Physics.Raycast(q + Vector3.up * 2, Vector3.down, out var h, 3, Layers.WorldMask) || Physics.CheckSphere(h.point + Vector3.up * .5f, .25f, Layers.SolidMask)) return; b.doing = 0; b.gameObject.SetActive(true); tr.SetPositionAndRotation(h.point, Quaternion.Euler(0, R01 * 360, 0)); b.phase = R01; return;
            }
            float ds = (tr.position - eye).magnitude * 1.8f; if (b.doing == 0)
            {
                b.phase += dt * .55f; b.Show(b.m.stand, b.m.standFar, b.phase, ds); if (rnd.NextDouble() < dt * .5) tr.Rotate(0, (R01 - .5f) * 120, 0); if ((b.t -= dt) > 0) return; b.t = .2f; var p = tr.position; bool off = (g.player.Pos - p).sqrMagnitude < (g.player.SpeedNow > 2.6f ? 30 : 6); if (!off) foreach (var c in g.traffic.cars) if (c.speed > 1.5f && (c.pos - p).sqrMagnitude < 14) { off = true; break; } if (!off) foreach (var w in g.crowd.people) if ((w.transform.position - p).sqrMagnitude < .8f) { off = true; break; } if (off) { int k = (int)b.side; flocks[k] = default; Lift(b); } return;
            }
            b.t += dt; { var p = tr.position; var to = b.goal - p; float flat = to.XZ().magnitude; float high = flat > 12 ? 9 + b.side * 2 : 0; var want = to.XZ().X0Z().normalized * Mathf.Min(8.5f, 1.2f + flat) + Vector3.up * Mathf.Clamp(high + b.goal.y - p.y, -3.2f, 4.5f); b.vel = Vector3.Lerp(b.t < .1f ? want : b.vel, want, dt * 2.4f); p += b.vel * dt; tr.position = p; if (b.vel.XZ().sqrMagnitude > .1f) tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(b.vel), dt * 6); b.phase += dt * 4.2f; b.Show(b.m.fly, b.m.flyFar, b.phase, ds); if (flat < .8f && p.y < b.goal.y + .25f || b.t > 26) { b.doing = 0; b.t = 1; tr.rotation = Quaternion.Euler(0, tr.eulerAngles.y, 0); if (Physics.Raycast(p + Vector3.up, Vector3.down, out var h, 4, Layers.WorldMask)) tr.position = h.point; } }
        }
    }
}
