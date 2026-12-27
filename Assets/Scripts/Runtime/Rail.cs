using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>The local line: two trains that run through the city, stop at Dabba Junction, and shut the gates of the level crossings on their way.</summary>
    public class Rail : MonoBehaviour
    {
        public class Car { public GameObject g; public Rigidbody rb; public float half, back, wide, high; }
        public class Train { public int dir; public float s, v, wait, length; public bool served; public readonly List<Car> cars = new(); public AudioSource roll, horn; public float hornT; public bool Stopped => v < .05f; public Vector3 Nose; }
        public class Gate { public Crossing c; public float s, away0, away1; public Vector3 dir; public bool shut; public float down, was, drawn = -1, broken; public readonly List<(Transform arm, BoxCollider box, float flip)> arms = new(); public readonly List<Renderer> lamps = new(); public AudioSource bell; public Vector3 At => c.At.X0Z(); }
        public const float Track = 2.1f, Rails = .2f, Top = 21, Halt = 15; public readonly List<Train> trains = new(); public readonly List<Gate> gates = new(); public float Length { get; private set; } public float StationAt { get; private set; }
        Vector2[] p; float[] d; Material red, white, steel; readonly List<Walker> waiting = new(); readonly List<int> waitSide = new(); readonly List<Vector3> waitHome = new(); float crowdT, platScare; Vector3 platThreat; readonly Collider[] near = new Collider[24]; static MaterialPropertyBlock block;

        void Start()
        {
            var g = Game.I; p = g.world.railPath; d = new float[p.Length]; for (int i = 1; i < p.Length; i++) d[i] = d[i - 1] + (p[i] - p[i - 1]).magnitude; Length = d[^1]; StationAt = Along(g.world.rail.At("Mid").XZ()); Material M(Color c, float me, float sm) { var m = new Material(g.world.vehicles[0].mats[0]); m.SetTexture("_BaseMap", null); m.SetTexture("_BumpMap", null); m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", me); m.SetFloat("_Smoothness", sm); return m; }
            red = M(new Color(.62f, .05f, .04f), 0, .35f); white = M(new Color(.82f, .8f, .76f), 0, .35f); steel = M(new Color(.3f, .31f, .32f), .5f, .4f); foreach (var c in g.world.crossings) Build(c); for (int k = 0; k < 2; k++) trains.Add(Make(k == 0 ? 1 : -1, k == 0 ? .30f : .05f));
            foreach (var q in gates) if (q.arms.Count > 0 && Due(q)) { q.shut = true; q.down = q.was = 1; Swing(q); }
        }

        // ---- the line
        public float Along(Vector2 q) { float b = 1e9f, r = 0; for (int i = 0; i + 1 < p.Length; i++) { var e = p[i + 1] - p[i]; float t = Mathf.Clamp01(Vector2.Dot(q - p[i], e) / e.sqrMagnitude), m = (p[i] + e * t - q).sqrMagnitude; if (m < b) { b = m; r = Mathf.Lerp(d[i], d[i + 1], t); } } return r; }
        /// <summary>How far a place is from the middle of the line.</summary>
        public float Off(Vector2 q) { p ??= Game.I.world.railPath; float b = 1e9f; for (int i = 0; i + 1 < p.Length; i++) { var e = p[i + 1] - p[i]; float t = Mathf.Clamp01(Vector2.Dot(q - p[i], e) / e.sqrMagnitude); b = Mathf.Min(b, (p[i] + e * t - q).sqrMagnitude); } return Mathf.Sqrt(b); }
        public Vector2 At(float s, float side) { int i = System.Array.BinarySearch(d, s); if (i < 0) i = ~i - 1; i = Mathf.Clamp(i, 0, p.Length - 2); var e = (p[i + 1] - p[i]) / (d[i + 1] - d[i]); return p[i] + e * (s - d[i]) + new Vector2(-e.y, e.x) * side; }   // beyond the ends the line goes straight on

        Train Make(int dir, float start)
        {
            var g = Game.I; var t = new Train { dir = dir, v = Top }; var root = new GameObject(dir > 0 ? "UpLocal" : "DownLocal").transform; root.parent = transform; float back = 0; for (int i = 0; i < 5; i++)
            {
                var site = i == 0 ? g.world.loco : g.world.coach; var b = site.mesh.bounds; var o = new GameObject(site.name + i) { layer = Layers.World }; o.transform.parent = root; var body = new GameObject("Mesh"); body.transform.SetParent(o.transform, false); body.AddComponent<MeshFilter>().sharedMesh = site.mesh; var r0 = body.AddComponent<MeshRenderer>(); r0.sharedMaterials = site.mats;
                var far = new GameObject("Low"); far.transform.SetParent(o.transform, false); far.AddComponent<MeshFilter>().sharedMesh = site.low; var r1 = far.AddComponent<MeshRenderer>(); r1.sharedMaterials = site.lowMats; r1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var lod = o.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.16f, new Renderer[] { r0 }), new LOD(.012f, new Renderer[] { r1 }) }); lod.RecalculateBounds();
                var rb = o.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate; var bc = o.AddComponent<BoxCollider>(); float hi = Mathf.Min(b.max.y, 3.9f); bc.center = new Vector3(b.center.x, (hi + .3f) / 2, b.center.z); bc.size = new Vector3(b.size.x * .97f, hi - .3f, b.size.z); float half = b.extents.z; t.cars.Add(new Car { g = o, rb = rb, half = half, back = back + half, wide = b.extents.x, high = hi }); back += half * 2 + .35f;
            }
            t.length = back; t.s = dir > 0 ? Length * start : Length * (1 - start); t.roll = Voice(t.cars[1].g, Sounds.TrainRun, 170, true); t.horn = Voice(t.cars[0].g, Sounds.TrainHorn, 330, false); Pose(t, true); return t;
        }
        static AudioSource Voice(GameObject g, AudioClip c, float far, bool loop) { var a = g.AddComponent<AudioSource>(); a.clip = c; a.loop = loop; a.spatialBlend = 1; Sounds.Rolloff(a, 9, far, 56); a.dopplerLevel = .4f; a.playOnAwake = false; a.volume = loop ? 0 : .68f * Prefs.Effects; if (loop) a.Play(); return a; }
        void Pose(Train t, bool jump = false)
        {
            foreach (var c in t.cars)
            {
                float m = t.s - t.dir * c.back, b = c.half * .7f; Vector2 f = At(m + t.dir * b, t.dir * Track), r = At(m - t.dir * b, t.dir * Track), e = f - r; var at = ((f + r) / 2).X0Z(Rails); var q = Quaternion.LookRotation(e.X0Z()); if (jump) { c.g.transform.SetPositionAndRotation(at, q); c.rb.position = at; c.rb.rotation = q; } else { c.rb.MovePosition(at); c.rb.MoveRotation(q); }
            }
            t.Nose = At(t.s, t.dir * Track).X0Z(Rails);
        }

        void FixedUpdate()
        {
            var g = Game.I; if (!g || g.state == GameState.Loading || trains.Count == 0) return; float dt = Time.fixedDeltaTime; foreach (var t in trains)
            {
                // the middle of the train stops at the middle of the platform
                float stop = t.dir * (StationAt - (t.s - t.dir * t.length / 2)), want = Top; if (!t.served && stop > -.5f) want = Mathf.Min(want, Mathf.Sqrt(Mathf.Max(0, 2 * 1.5f * (stop - .15f)))); if (!t.served && stop < .35f && t.v < .7f) { t.v = 0; t.wait += dt; want = 0; if (t.wait > Halt) { t.served = true; t.wait = 0; Toot(t); } } t.v = Mathf.MoveTowards(t.v, want, dt * (want < t.v ? 2.4f : .95f)); t.s += t.dir * t.v * dt;
                if (t.dir > 0 ? t.s > Length + t.length + 260 : t.s < -t.length - 260) { t.s = t.dir > 0 ? -40 : Length + 40; t.served = false; t.v = Top; Pose(t, true); continue; }
                Pose(t); Knock(t, g, dt);
            }
            foreach (var q in gates) Work(q, g, dt);
        }
        public void Toot(Train t) { if (Time.time < t.hornT) return; t.hornT = Time.time + 9; t.horn.volume = .68f * Prefs.Effects; t.horn.Play(); }
        /// <summary>The bars turn with every picture, not only with every step of the physics.</summary>
        static void Swing(Gate q) { float d = Mathf.Lerp(q.was, q.down, Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime)); if (d == q.drawn) return; q.drawn = d; foreach (var (arm, _, side) in q.arms) arm.localRotation = Quaternion.Euler(0, 0, -side * Mathf.Lerp(82, 0, Mathf.SmoothStep(0, 1, d))); }
        void Update() { foreach (var q in gates) Swing(q); foreach (var t in trains) { float k = Mathf.Clamp01(t.v / Top); t.roll.volume = k * .72f * Prefs.Effects; t.roll.pitch = .8f + .22f * k; } if ((crowdT -= Time.deltaTime) > 0 || Game.I.state == GameState.Loading) return; crowdT = .5f; Platform(); }

        /// <summary>Whatever stands on the line is hit: people are thrown aside, vehicles shoved off.</summary>
        void Knock(Train t, Game g, float dt)
        {
            if (t.v < 1.2f || (t.Nose - g.FocusPoint).sqrMagnitude > 320 * 320) return; var me = g.player; foreach (var c in t.cars)
            {
                var tr = c.g.transform; Vector3 f = tr.forward, r = tr.right; bool In(Vector3 q, float pad) { var l = tr.InverseTransformPoint(q); return Mathf.Abs(l.x) < c.wide + pad && Mathf.Abs(l.z) < c.half + pad && l.y > -1 && l.y < c.high - .4f; }
                Vector3 Away(Vector3 q) => f * (t.v * .5f) + r * (Vector3.Dot(q - tr.position, r) >= 0 ? 5 : -5) + Vector3.up * 4; if (!me.vehicle && !me.down && !g.home.Inside && In(me.Pos, .3f)) { var a = Away(me.Pos); me.Thrown(a, Mathf.Min(100, t.v * 7)); g.combat.Sound(Sounds.Any("BodyHit"), me.Pos, 1, 60); }
                if ((tr.position - g.FocusPoint).sqrMagnitude > 130 * 130) continue; for (int i = g.crowd.people.Count - 1; i >= 0; i--) { var w = g.crowd.people[i]; if (w.Flying || w.outcold || !In(w.transform.position, .15f)) continue; if (w.rig.Model.Safe) { w.transform.position += r * (Vector3.Dot(w.transform.position - tr.position, r) >= 0 ? 2.4f : -2.4f); continue; } w.Launch(Away(w.transform.position)); }
                foreach (var q in Fighter.All.ToArray()) if (!q.dead && In(q.transform.position, .2f)) q.Hurt(400, f, false, null); if (c != t.cars[0]) continue; int n = Physics.OverlapBoxNonAlloc(tr.TransformPoint(new Vector3(0, 1.6f, c.half + .5f)), new Vector3(c.wide, 1.4f, 1.2f), near, tr.rotation, 1 << Layers.Vehicle);
                for (int i = 0; i < n; i++) { var rb = near[i].attachedRigidbody; if (!rb) continue; if (rb.TryGetComponent<TrafficCar>(out var tc)) { if (!tc.Loose) { tc.Brace(); rb.linearVelocity = Away(rb.position) * 1.2f; tc.Crumple(near[i].ClosestPoint(tr.position + Vector3.up), f, t.v, false); } } else if (rb.TryGetComponent<Vehicle>(out var v) && Vector3.Dot(rb.linearVelocity, f) < t.v * .5f) { rb.WakeUp(); rb.linearVelocity = Away(rb.position) * 1.25f; rb.angularVelocity = Vector3.up * 3; v.Struck(near[i].ClosestPoint(tr.position + Vector3.up), f, t.v, v.driven); if (v.driven) g.Crash(v, t.v, rb.position); } }
            }
        }

        // ---- the gates
        void Build(Crossing c)
        {
            var g = new GameObject("Phatak").transform; g.parent = transform; g.position = c.At.X0Z(); var q = new Gate { c = c, s = Along(c.At) }; gates.Add(q); if (c.width < 3.4f) return;
            float yaw = 90 - c.yaw * Mathf.Rad2Deg, sinT = Mathf.Max(.45f, Mathf.Abs(Mathf.Sin(c.yaw - c.rail))), cosT = Mathf.Abs(Mathf.Cos(c.yaw - c.rail)), half = c.width / 2 + .35f;
            float baseAway = (5.4f + (half + .65f) * cosT) / sinT;
            g.rotation = Quaternion.Euler(0, yaw, 0); q.dir = g.forward;
            GameObject Box(Transform p0, Vector3 at, Vector3 size, Material m) { var o = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(o.GetComponent<Collider>()); o.transform.SetParent(p0, false); o.transform.localPosition = at; o.transform.localScale = size; o.GetComponent<Renderer>().sharedMaterial = m; return o; }
            for (int k = 0; k < 2; k++)
            {   // one arm on each side of the line, hinged at the kerb on the drivers' left, guaranteed clear of the curved track and train body
                float dirZ = k == 0 ? -1 : 1, ak = baseAway;
                for (int step = 0; step < 30; step++)
                {
                    float minOff = 99f;
                    foreach (float sx in new[] { -half - .6f, -half, 0f, half, half + .6f })
                        minOff = Mathf.Min(minOff, Off(g.TransformPoint(new Vector3(sx, 0, dirZ * ak)).XZ()));
                    if (minOff >= 5.15f) break;
                    ak += .4f;
                }
                if (k == 0) q.away0 = ak; else q.away1 = ak;
                float z = dirZ * ak, side = k == 0 ? -1 : 1; var post = new GameObject("Post").transform; post.SetParent(g, false); post.localPosition = new Vector3(side * half, 0, z); Box(post, new Vector3(0, .55f, 0), new Vector3(.34f, 1.1f, .4f), steel); Box(post, new Vector3(side * .1f, 1.55f, -.05f * side), new Vector3(.09f, 3.1f, .09f), steel); for (int i = 0; i < 2; i++) { var l = Box(post, new Vector3(side * .1f + (i - .5f) * .3f, 2.75f, side * .06f), new Vector3(.2f, .2f, .12f), red); q.lamps.Add(l.GetComponent<Renderer>()); }
                var arm = new GameObject("Arm") { layer = Layers.Prop }.transform; arm.SetParent(post, false); arm.localPosition = new Vector3(0, 1.05f, side * .1f); float L = half * 2 - .2f; int n = Mathf.Max(4, Mathf.RoundToInt(L / .55f)); for (int i = 0; i < n; i++) Box(arm, new Vector3(-side * (i + .5f) * L / n, 0, 0), new Vector3(L / n, .13f, .06f), i % 2 == 0 ? red : white); Box(arm, new Vector3(side * .45f, 0, 0), new Vector3(.6f, .3f, .2f), steel); for (int i = 1; i < n; i += 2) Box(arm, new Vector3(-side * (i + .5f) * L / n, -.33f, 0), new Vector3(.03f, .55f, .02f), white);
                var bc = arm.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(-side * L / 2, -.2f, 0); bc.size = new Vector3(L, .7f, .12f); bc.enabled = false; q.arms.Add((arm, bc, side));
            }
            q.bell = Voice(g.gameObject, Synth.Bell, 75, true); q.bell.volume = .35f; q.bell.Stop();
        }
        /// <summary>Shut when a train will be here within a few seconds, open once its tail has passed.</summary>
        bool Due(Gate q) { foreach (var t in trains) { float ahead = t.dir * (q.s - t.s); if (ahead < -t.length - 5) continue; if (ahead <= 4) return true; float stop = t.dir * (StationAt - (t.s - t.dir * t.length / 2)); if (!t.served && stop > -.6f && stop < ahead) { if (ahead < 30 || (t.wait > Halt - 7 && ahead < 110)) return true; continue; } if (ahead < Mathf.Max(Mathf.Max(t.v, 8) * 11.5f, 110f)) { if (ahead > 20) Toot(t); return true; } } return false; }
        void Work(Gate q, Game g, float dt)
        {
            q.shut = Due(q); if (q.arms.Count == 0) return; q.broken -= dt; q.was = q.down; bool closing = q.shut && q.broken <= 0; q.down = Mathf.MoveTowards(q.down, closing ? 1 : 0, dt / (closing ? 1.35f : 1.8f)); var v = g.player.vehicle; if (v && q.shut && q.broken <= 0 && q.down > .6f && v.rb.linearVelocity.sqrMagnitude > 110) foreach (var a in q.arms) { var l = a.arm.InverseTransformPoint(v.transform.position + v.rb.linearVelocity * .06f); float along = -a.flip * l.x; if (Mathf.Abs(l.z) < v.model.bounds.extents.z + .7f && along > .2f && along < q.c.width + .5f) { q.broken = 25; g.combat.Wreckage(a.arm.position, Vector3.up, 9, Color.red); g.Crash(v, 6, v.transform.position); g.wanted.Crime("Phatak tod diya", .35f, v.transform.position); break; } }   // at speed the bar gives way
            foreach (var (arm, box, side) in q.arms) { bool solid = q.down > .72f; if (solid != box.enabled) { if (!solid) box.enabled = false; else if (!Physics.CheckBox(arm.TransformPoint(box.center), box.size / 2 + Vector3.one * .1f, arm.rotation, 1 << Layers.Vehicle | 1 << Layers.Player)) box.enabled = true; } }
            bool blink = q.shut; for (int i = 0; i < q.lamps.Count; i++) { block ??= new MaterialPropertyBlock(); bool on = blink && Mathf.Repeat(Time.time * 1.6f + i * .5f, 1) < .5f; block.SetColor("_BaseColor", on ? new Color(1, .15f, .1f) * 6 : new Color(.12f, .02f, .02f)); q.lamps[i].SetPropertyBlock(block); } if (q.bell) q.bell.volume = .30f * Prefs.Effects; if (q.shut != q.bell.isPlaying) { if (q.shut) q.bell.Play(); else q.bell.Stop(); }
        }
        /// <summary>Clear distance to a shut crossing ahead of someone, 99 when the way is free.</summary>
        public float Hold(Vector3 at, Vector3 fwd, float len)
        {
            float best = 99; foreach (var q in gates) { if (!q.shut && q.down < .5f) continue; var r = q.At - at; if (r.sqrMagnitude > 45 * 45) continue; float z = Vector3.Dot(r, fwd), x = Mathf.Abs(Vector3.Dot(r, new Vector3(fwd.z, 0, -fwd.x))); if (x > q.c.width / 2 + 2.5f) continue; var rail = new Vector2(Mathf.Cos(q.c.rail), Mathf.Sin(q.c.rail)); float slant = Mathf.Max(.45f, Mathf.Abs(rail.x * fwd.z - rail.y * fwd.x)), trackStop = 5.2f / slant, stop = q.arms.Count > 0 ? ((Vector3.Dot(at - q.At, q.dir) < 0 ? q.away0 : q.away1) + 1.1f) : 4.6f / slant, gap = z - stop - len; if (gap > -1.6f) best = Mathf.Min(best, Mathf.Max(0, gap)); else if (z - trackStop - len > -.8f) best = Mathf.Min(best, Mathf.Max(0, z - trackStop - len)); } return best;
        }
        /// <summary>Close to a shut crossing nobody gets impatient.</summary>
        public bool Patient(Vector3 at) { foreach (var q in gates) if ((q.shut || q.down > .3f) && (q.At - at).sqrMagnitude < 75 * 75) return true; return false; }

        /// <summary>True when a train is approaching or passing near this spot.</summary>
        public bool TrainNear(Vector3 at) { float s = Along(at.XZ()); foreach (var t in trains) { float ahead = t.dir * (s - t.s); if (ahead > -t.length - 8 && ahead < 95) return true; } return false; }
        /// <summary>Platform passengers duck/step back behind the yellow line when shots or blasts happen nearby.</summary>
        public void Scare(Vector3 at, float r) { if (!Game.I || (Game.I.world.rail.pos - at).XZ().sqrMagnitude > (r + 50) * (r + 50)) return; platScare = Mathf.Max(platScare, 8f); platThreat = at; }

        // ---- people on the platforms
        void Platform()
        {
            var g = Game.I; var st = g.world.rail; bool here = (g.FocusPoint - st.pos).sqrMagnitude < 125 * 125 && !g.home.Shown; float mid = st.places[System.Array.IndexOf(st.marks, "Mid")].x;
            if (here && waiting.Count == 0)
            {
                var r = new System.Random(31); for (int i = 0; i < 26; i++)
                {
                    int side = i % 2 == 0 ? -1 : 1; for (int k = 0; k < 8; k++)
                    {
                        var at = st.pos + st.Rot * new Vector3(mid + side * (5.5f + (float)r.NextDouble() * 2.9f), 0, -40 + 80 * (float)r.NextDouble()); if (!Physics.Raycast(at + Vector3.up * 2.4f, Vector3.down, out var h, 2.4f, Layers.WorldMask) || h.point.y - st.pos.y is < .6f or > 1.3f || Physics.CheckCapsule(h.point + Vector3.up * .5f, h.point + Vector3.up * 1.5f, .3f, Layers.SolidMask) || waiting.Any(q => (q.transform.position - h.point).sqrMagnitude < .8f)) continue;
                        var w = Walker.Create(transform, g.world.Passerby(r, true)); w.Wear(NpcLooks.For(w.rig.Model, 900 + i)); w.scripted = true; w.transform.position = h.point; w.transform.rotation = st.Rot * Quaternion.Euler(0, (side < 0 ? 90 : -90) + (float)(r.NextDouble() - .5) * 90, 0); w.rig.pose = GheeTown.Pose.Move; if (i % 5 == 0) w.rig.calling = 1; waiting.Add(w); waitSide.Add(side); waitHome.Add(h.point); break;
                    }
                }
            }
            bool trainPassing = false; foreach (var tr in trains) if (Mathf.Abs(tr.s - StationAt) < 110 && tr.v > 1.5f) trainPassing = true;
            if (platScare > 0) platScare = Mathf.Max(0, platScare - .5f);
            for (int i = 0; i < waiting.Count; i++)
            {
                var w = waiting[i]; if (w.gameObject.activeSelf != here) w.gameObject.SetActive(here);
                if (!here) continue;
                var local = Quaternion.Inverse(st.Rot) * (w.transform.position - st.pos); int side = waitSide[i];
                float minX = trainPassing || platScare > 0 ? 6.0f : 5.45f;
                if (Mathf.Abs(local.x - mid) < minX) { local.x = mid + side * minX; w.transform.position = st.pos + st.Rot * local; }
                w.rig.terrified = platScare > 0;
                if (platScare > 0 && (w.transform.position - platThreat).sqrMagnitude < 45 * 45) w.rig.Stand("LookBehind");
                else if (w.rig.Habit == "LookBehind") w.rig.Stand("Idle");
            }
        }
        public int Waiting => waiting.Count(w => w.gameObject.activeSelf);
    }
}
