using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    public enum JobKind { Ride, Parcel }
    public class Job { public JobKind kind; public string from, to; public Vector3 dest; public float dist, time, limit, comfort = 1; public int pay; public PersonModel who; }
    public class RideOffer { public Walker walker; public Vector3 stop; public bool boarding; }

    /// <summary>A marker ring that goes away while the camera is inside it, so that it never tints the whole picture.</summary>
    public class Ring : MonoBehaviour { MeshRenderer mr; float r, h; public void Set(MeshRenderer m, float radius, float high) { mr = m; r = radius; h = high; } void LateUpdate() { var g = Game.I; if (!g || !g.cam) return; var d = g.cam.transform.position - transform.position; bool on = d.XZ().magnitude > r + .5f || d.y > h + .5f; if (mr.enabled != on) mr.enabled = on; } }

    /// <summary>Passenger rides, parcel runs, discoveries and the garage.</summary>
    public class Jobs : MonoBehaviour
    {
        public Job job; /// <summary>Taxi work is a side job: people only wave once the player is on duty.</summary>
        public bool duty; public readonly List<RideOffer> rides = new(); public Poi nearPoi; public bool garageOpen; Poi parcelTo; float parcelDist; int parcelPay; float t; readonly System.Random rnd = new(); GameObject beacon; readonly List<GameObject> marks = new(); public List<Vector2> route = new(); float routeT; public Vector3? waypoint; readonly Dictionary<string, float> cool = new();
        static readonly Dictionary<string, string> Goods = new() { ["Matkewadi Potters"] = "clay pots", ["Ghee Town Leather Works"] = "leather bags", ["Vada Pav Centre"] = "hot vada pav", ["Papad Collective"] = "fresh papad", ["Recycling Yard"] = "sorted plastic", ["A-1 Tailors"] = "stitched shirts", ["Baba's Tapri"] = "a chai flask", ["Embroidery House"] = "embroidered cloth", ["Biryani House"] = "a biryani handi", ["Soap Works"] = "soap bars" };
        public static bool IsSource(Poi p) => Goods.ContainsKey(p.name); static T Pick<T>(IList<T> l) => l[UnityEngine.Random.Range(0, l.Count)];
        public static string Rs(int v) => "₹" + v.ToString("N0");

        /// <summary>Places of today's map that have been found; a save may know old names as well.</summary>
        public static int Found => Game.I.world.pois.Count(p => Game.I.save.found.Contains(p.name));
        void Start() { beacon = Beacon(new Color(1, .74f, .15f, .5f), 3.2f, 26); beacon.SetActive(false); foreach (var p in Game.I.world.pois) if (IsSource(p) || p.kind == PoiKind.Garage) { var b = Beacon(p.kind == PoiKind.Garage ? new Color(.3f, .75f, 1, .34f) : new Color(1, .5f, .16f, .34f), 1.5f, 3.2f); b.transform.position = p.stop; marks.Add(b); } }

        public static GameObject Beacon(Color c, float r, float h)
        {
            var g = new GameObject("Beacon") { layer = 1 }; var m = new Mesh(); const int n = 28; var v = new Vector3[(n + 1) * 2]; var uv = new Vector2[v.Length]; var tr = new int[n * 6]; for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n; v[i * 2] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); v[i * 2 + 1] = v[i * 2] + Vector3.up * h; uv[i * 2] = new Vector2(.5f, .01f); uv[i * 2 + 1] = new Vector2(.5f, .99f); if (i < n) { int k = i * 2, q = i * 6; tr[q] = k; tr[q + 1] = k + 1; tr[q + 2] = k + 2; tr[q + 3] = k + 2; tr[q + 4] = k + 1; tr[q + 5] = k + 3; } }
            m.vertices = v; m.uv = uv; m.triangles = tr; m.RecalculateBounds(); g.AddComponent<MeshFilter>().mesh = m; var mr = g.AddComponent<MeshRenderer>(); mr.material = Game.I.world.beacon; mr.material.SetColor("_BaseColor", c); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; g.AddComponent<Ring>().Set(mr, r, h); return g;
        }

        void Update()
        {
            var g = Game.I; if (g.state != GameState.Playing) return; float dt = Time.deltaTime; var p = g.player.Pos; var v = g.player.vehicle; if (GameInput.Duty && v && v.spec.passenger) Shift(!duty); t -= dt; if (t <= 0) { t = 1; if (duty) Rides(p); }
            foreach (var b in marks) b.SetActive((b.transform.position - p).sqrMagnitude > 9);   // never around the player's own head
            nearPoi = null; float bd = 1e9f; foreach (var q in g.world.pois) { float d = (q.stop - p).magnitude; if (d < 7 && d < bd) { bd = d; nearPoi = q; } if (d < 26 && !g.save.found.Contains(q.name)) { g.save.found.Add(q.name); g.Earn(50); g.hud.Banner(q.name, $"Naya adda mila, +{Rs(50)}    {Found} of {g.world.pois.Length}"); g.Sound(Synth.Blip); } }
            if (nearPoi == null || nearPoi.kind != PoiKind.Garage) garageOpen = false; Garage(v);
            if (job == null) { if (duty && v && v.spec.passenger) Pickup(v); if (nearPoi != null && IsSource(nearPoi) && GameInput.Accept) TakeParcel(nearPoi); }
            else
            {
                job.time += dt; float d = (job.dest - p).magnitude; bool slow = !v || v.rb.linearVelocity.magnitude < 1.6f; if (d < (v ? 6.5f : 3.2f) && slow) Finish(); else if (GameInput.Cancel) { g.hud.Toast(job.kind == JobKind.Ride ? "Ride cancel" : "Parcel wapas"); End(); }
            }
            if (job == null && g.story.now != null && GameInput.Cancel) g.story.Fail("Tune hi haath khade kar diye"); Route(p, dt); beacon.SetActive(Target.HasValue && (Target.Value - p).sqrMagnitude > 12 && (job != null || !g.story.Fighting)); if (job != null) beacon.transform.position = job.dest; else if (g.story.target.HasValue) beacon.transform.position = g.story.target.Value; else if (waypoint.HasValue) { beacon.transform.position = waypoint.Value; if ((waypoint.Value - p).magnitude < 9) { waypoint = null; g.hud.Toast("Pahunch gaya, bhidu"); } }
        }

        public Vector3? Target => job != null ? job.dest : Game.I.story.target ?? waypoint;
        /// <summary>Starts or ends a taxi shift.</summary>
        public void Shift(bool on)
        {
            var g = Game.I; if (on && g.story.now != null) { g.hud.Toast("Pehle mission nipta"); return; } if (on && g.wanted.stars > 0) { g.hud.Toast("Pehle mama log se peecha chhuda"); return; } if (!on && job != null && job.kind == JobKind.Ride) { g.hud.Toast("Pehle sawari utaar, ya X daba"); return; }
            if (on == duty) return; duty = on; t = 0; g.Sound(Synth.Blip); g.hud.Toast(on ? "Meter down! Green dots pe sawari khadi hai" : "Meter up, duty khatam"); if (!on) { foreach (var r in rides) { g.crowd.DropOff(r.walker.rig.Model, r.walker.transform.position); Destroy(r.walker.gameObject); } rides.Clear(); }
        }
        /// <summary>Everything stops, for an arrest or worse.</summary>
        public void Drop() { if (job != null) End(); if (duty) Shift(false); garageOpen = false; waypoint = null; }
        void Route(Vector3 p, float dt) { routeT -= dt; if (routeT > 0) return; routeT = .7f; if (Target.HasValue) Game.I.roads.Route(p.XZ(), Target.Value.XZ(), !Game.I.player.vehicle, route); else route.Clear(); }

        // ---- people hailing a ride at the kerb
        void Rides(Vector3 p)
        {
            for (int i = rides.Count - 1; i >= 0; i--) if (!rides[i].boarding && (rides[i].stop - p).magnitude > 330) { Destroy(rides[i].walker.gameObject); rides.RemoveAt(i); }
            if (rides.Count >= 5) return; var g = Game.I; var R = g.roads; for (int k = 0; k < 30; k++)
            {
                int e = R.driveEdges[rnd.Next(R.driveEdges.Count)]; var ed = g.world.edges[e]; Vector2 a = R.P(ed.a), b = R.P(ed.b), d = (b - a).normalized, left = new(-d.y, d.x), c = Vector2.Lerp(a, b, .5f); float q = (c.X0Z() - p).magnitude; if (q < 45 || q > 260 || rides.Any(r => (r.stop - c.X0Z()).magnitude < 60)) continue;
                var at = (c + left * (ed.width / 2 + (ed.width >= WorldData.Wide ? .5f : -.35f))).X0Z(.05f); if (Physics.CheckSphere(at + Vector3.up, .5f, Layers.SolidMask)) continue; var w = Walker.Create(transform, g.world.Passerby(rnd, true)); w.scripted = true; w.transform.position = at; w.transform.rotation = Quaternion.LookRotation(-left.X0Z()); w.Ground(); at.y = w.y; w.transform.position = at; w.rig.pose = Pose.Hail; rides.Add(new RideOffer { walker = w, stop = at }); return;
            }
        }

        void Pickup(Vehicle v)
        {
            foreach (var r in rides)
            {
                var w = r.walker; var to = v.transform.position - w.transform.position; to.y = 0; float d = to.magnitude; if (d > 7.5f || v.rb.linearVelocity.magnitude > 1.4f) { if (r.boarding) { r.boarding = false; w.rig.pose = Pose.Hail; w.rig.speed = 0; } continue; }
                r.boarding = true; w.rig.pose = Pose.Move; w.rig.speed = 2.4f; w.Look(to, Time.deltaTime); w.transform.position += to.normalized * 2.4f * Time.deltaTime; if (d > v.model.bounds.extents.x + .75f && !(v.GetComponent<BoxCollider>().ClosestPoint(w.transform.position + Vector3.up) - w.transform.position - Vector3.up).magnitude.Equals(0) && (v.GetComponent<BoxCollider>().ClosestPoint(w.transform.position + Vector3.up) - w.transform.position - Vector3.up).magnitude > .5f) return;
                var g = Game.I; var from = v.transform.position; var opts = g.world.pois.Where(q => { float m = (q.stop - from).magnitude; return m > 180 && m < 850; }).ToList(); if (opts.Count == 0) opts = g.world.pois.Where(q => (q.stop - from).magnitude > 120).ToList(); var dst = GameInput.Bot ? opts.OrderBy(q => (q.stop - from).sqrMagnitude).First() : Pick(opts); float dist = Mathf.Max(100, g.roads.Route(from.XZ(), dst.stop.XZ(), false, null));
                job = new Job { kind = JobKind.Ride, to = dst.name, dest = dst.stop, dist = dist, limit = 32 + dist / 4f, pay = Mathf.RoundToInt((35 + dist * .16f) / 5) * 5, who = w.rig.Model }; v.SetPassenger(job.who); rides.Remove(r); Destroy(w.gameObject); routeT = 0; g.Sound(Synth.Door); g.hud.Banner("To " + dst.name, $"“{Slang.Pick(Slang.Hello)}”"); return;
            }
        }

        // ---- parcels
        public (string what, string to, int pay)? ParcelAt(Poi p)
        {
            if (p == null || !IsSource(p) || job != null || Game.I.story.now != null || Game.I.wanted.stars > 0) return null; if (cool.TryGetValue(p.name, out float until) && Time.time < until) return null; if (parcelTo == null || parcelFrom != p) { parcelFrom = p; var o = Game.I.world.pois.Where(q => q != p && (q.stop - p.stop).magnitude > 160 && q.kind != PoiKind.Garage).ToList(); parcelTo = Pick(o); parcelDist = Mathf.Max(100, Game.I.roads.Route(p.stop.XZ(), parcelTo.stop.XZ(), false, null)); parcelPay = Mathf.RoundToInt((45 + parcelDist * .19f) / 5) * 5; }
            return (Goods[p.name], parcelTo.name, parcelPay);
        }
        Poi parcelFrom;
        public void TakeParcel(Poi p)
        {
            var o = ParcelAt(p); if (o == null) return; bool hot = p.kind == PoiKind.Food; job = new Job { kind = JobKind.Parcel, from = p.name, to = parcelTo.name, dest = parcelTo.stop, dist = parcelDist, limit = 30 + parcelDist / (hot ? 5.2f : 4.3f), pay = parcelPay }; cool[p.name] = Time.time + 40; parcelTo = null; routeT = 0; Game.I.Sound(Synth.Blip); Game.I.hud.Banner("Deliver " + o.Value.what, "To " + job.to);
        }

        void Finish()
        {
            var g = Game.I; bool late = job.time > job.limit; int tip = late ? 0 : Mathf.RoundToInt(job.pay * .5f * Mathf.Clamp01(1 - job.time / job.limit) * job.comfort / 5) * 5; int pay = late ? Mathf.RoundToInt(job.pay * .6f / 5) * 5 : job.pay; float stars = Mathf.Clamp((late ? 3 : 5) - (1 - job.comfort) * 3, 1, 5);
            g.save.jobs++; g.save.rating = Mathf.Lerp(g.save.rating, stars, .15f); g.Earn(pay + tip); g.Sound(Synth.Cash); g.hud.Banner($"+{Rs(pay + tip)}", late ? "Late ho gaya, isliye bhaada kata" : tip > 0 ? $"Includes {Rs(tip)} tip.  “{Slang.Pick(Slang.Happy)}”" : "Kaam ho gaya"); if (job.kind == JobKind.Ride && g.player.vehicle) g.crowd.DropOff(job.who, g.player.vehicle.ExitPoint()); End(); g.Save();
        }
        void End() { if (Game.I.player.vehicle) Game.I.player.vehicle.SetPassenger(null); job = null; route.Clear(); routeT = 0; }
        public void LeftVehicle(Vehicle v) { if (job != null && job.kind == JobKind.Ride) { Game.I.hud.Toast("Sawari utar ke nikal gayi"); v.SetPassenger(null); job = null; route.Clear(); } if (duty) Shift(false); }
        public void Bump(float v) { if (job == null) return; job.comfort = Mathf.Max(0, job.comfort - Mathf.Clamp(v * .018f, .04f, .35f)); if (job.kind == JobKind.Ride && v > 4) Game.I.hud.Toast($"“{Slang.Pick(Slang.Ouch)}”"); }

        // ---- garage
        public static readonly string[] Up = { "Engine", "Tyres", "Brakes" }; public int Price(int i) { int l = i == 0 ? Game.I.save.engine : i == 1 ? Game.I.save.tyres : Game.I.save.brakes; return l >= 3 ? -1 : new[] { 400, 300, 250 }[i] * (l + 1) * (l + 1); }
        void Garage(Vehicle v)
        {
            if (nearPoi == null || nearPoi.kind != PoiKind.Garage) return; var g = Game.I; if (!garageOpen) { if (GameInput.Accept) { garageOpen = true; g.Sound(Synth.Blip); } return; }
            if (GameInput.Accept) { garageOpen = false; return; } int d = GameInput.Digit; if (d == 0) return;
            if (d <= 3) { int pr = Price(d - 1); if (pr < 0) { g.hud.Toast("Raju ke paas isse upar kuch nahi"); return; } if (!g.Spend(pr)) return; if (d == 1) g.save.engine++; else if (d == 2) g.save.tyres++; else g.save.brakes++; g.Sound(Synth.Cash); g.hud.Toast(Up[d - 1] + " ab ekdum raapchik"); }
            else if (d == 4) { if (!g.Spend(150)) return; g.save.paint = (g.save.paint + 1) % Game.Paints.Length; g.Repaint(); g.Sound(Synth.Cash); g.hud.Toast("Naya colour, jhakaas!"); }
            else if (d == 5) { if (g.car && !g.car.driven) { g.BringCar(nearPoi.stop); g.hud.Toast("Gaadi bahar khadi hai"); } }
            g.Save();
        }
    }
}
