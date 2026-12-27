using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>
    /// What goes on in the street. Every scene grows out of something that stands there: a stall has a seller and customers, a parked rickshaw its drivers over a glass of tea, a heap of sand its labourers, a quiet lane a game of cricket.
    /// Scenes near the player are filled with people from the crowd and given up again further away. Whoever is frightened, hit or hurt drops everything and is a passer-by like any other.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class StreetLife : MonoBehaviour
    {
        public static StreetLife I; public class Scene { public string kind; public Vector3 at, face; public int seed, need; public bool on; public float t, wait, until; public int step; public readonly List<Walker> cast = new(); public readonly List<GameObject> set = new(); public Vector3 a, b; public object data; public float big = 1; }
        class Held { public Walker w; public Transform t; public string how; }
        readonly List<Scene> all = new(); readonly List<Scene> live = new(); readonly List<Held> held = new(); readonly System.Random rnd = new(21); float tick; bool ready; Crowd crowd; float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        public int Cast { get { int n = 0; foreach (var s in live) n += s.cast.Count; return n; } } public IEnumerable<Scene> Live => live; public IEnumerable<Scene> All => all;
        /// <summary>How many of the crowd should be busy with something, and how many of those places are still to be filled.</summary>
        int Wanted => Mathf.RoundToInt(crowd.target * .42f); public int Open => Mathf.Clamp(Mathf.Min(Wanted - Cast, begun ? spare : 110), 0, 110); int spare; public string Why = "", Lost = "";

        void Awake() { I = this; crowd = GetComponent<Crowd>(); }
        static float Hash(float x) { x = Mathf.Sin(x * 12.9898f) * 43758.5453f; return x - Mathf.Floor(x); }

        // ---------------------------------------------------------------- where something can go on
        void Plan()
        {
            var w = Game.I.world; ready = true; void Add(string kind, Vector3 at, Vector3 face, int seed, int need, float big = 1) => all.Add(new Scene { kind = kind, at = at, face = face.XZ().X0Z().normalized, seed = seed, need = need, big = big });
            for (int i = 0; i < w.items.Length; i++)
            {
                var it = w.items[i]; string n = WorldData.Kind(w.kitNames[it.asset]); float h = Hash(i + .37f); var rot = Quaternion.Euler(0, it.yaw, 0); var f = rot * Vector3.forward; var b = w.kit[it.asset].bounds; float side = b.extents.x * it.scale, deep = b.extents.z * it.scale; if (n.StartsWith("Soil") && !n.Contains("Heap")) continue;
                switch (n)
                {
                    case "ThelaFruit": case "ThelaVeg": case "ThelaFlowers": case "ThelaSacks": case "IceCream": case "Lumpia": case "Panipuri": case "Paan": case "Stall": case "FruitCart": if (h < .62f) Add("Stall", it.pos, f, i, h < .3f ? 3 : 2, deep); break;
                    case "IronBench": case "Bench": if (h < .75f) Add("Bench", it.pos, n == "IronBench" ? -f : f, i, h < .4f ? 2 : 1, b.max.y * it.scale); break;
                    case "AutoRickshaw": if (h < .34f) Add("Drivers", it.pos + rot * new Vector3(0, 0, 0), rot * Vector3.right, i, h < .17f ? 3 : 2, Mathf.Min(side, deep)); break;
                    case "Scooter": case "Motorbike": case "Vespa": case "Ola": if (h < .045f) Add("Mechanic", it.pos, side < deep ? rot * Vector3.right : f, i, h < .02f ? 2 : 1, Mathf.Min(side, deep)); else if (h < .085f) Add("Owner", it.pos, side < deep ? rot * Vector3.right : f, i, 1, Mathf.Min(side, deep)); break;
                    case "Rubbish": case "Bins": case "Skip": if (h < .13f) Add("Picker", it.pos, f, i, 1, deep); break;
                    case "SoilSandHeapA": case "SoilSandHeapB": case "SoilGravelHeapA": case "SoilGravelHeapB": case "BrickPile": if (h < .7f) Add("Builders", it.pos, f, i, h < .35f ? 3 : 2, Mathf.Max(side, deep)); break;
                    case "Sacks": case "Crates": case "CoffeeBags": case "Drums": if (h < .10f) Add("Loaders", it.pos, f, i, 2, Mathf.Max(side, deep)); break;
                    case "Handcart": case "WoodCart": if (h < .12f) Add("Rest", it.pos, side < deep ? rot * Vector3.right : f, i, 1, Mathf.Min(side, deep)); break;
                }
            }
            // and along the streets themselves
            for (int e = 0; e < w.edges.Length; e++)
            {
                var ed = w.edges[e]; if (ed.foot && ed.width < 1.7f) continue; Vector2 a = w.nodes[ed.a].p, d = w.nodes[ed.b].p - a; float len = d.magnitude; if (len < 6) continue; d /= len; var n = new Vector2(-d.y, d.x); bool wide = ed.width >= WorldData.Wide; for (float s = 3 + 9 * Hash(e * 3.1f); s < len - 2; s += wide ? 9 : 7)
                {
                    float h = Hash(e * 7.7f + s), sg = Hash(e + s * 1.7f) < .5f ? 1 : -1; var o = a + d * s + n * (sg * (wide ? ed.width / 2 + 1.0f : ed.width / 2 - .30f)); var inw = (-n * sg).X0Z(); int seed = (int)(e * 131 + s * 17); var at = o.X0Z(.02f); if (!WorldData.Inside(w.region, o)) continue; float shore = wide ? Shore.Dist(o, out _, out _) : -99;
                    if (shore > -9 && shore < -1) { if (h < .16f) Add("Stretch", at, inw, seed, h < .06f ? 2 : 1); else if (h < .34f) Add("Talk", at, inw, seed, 2); else if (h < .42f) Add("Phone", at, inw, seed, 1); continue; }
                    if (!wide && ed.width > 4.0f && ed.kind != Surface.Asphalt && h > .972f && len > 24) { Add("Cricket", (a + d * s).X0Z(.02f), d.X0Z(), seed, 5); continue; }
                    if (h < .20f) Add("Talk", at, inw, seed, h < .08f ? 3 : h < .1f ? 4 : 2); else if (h < .26f) Add("Phone", at, inw, seed, 1); else if (!wide && h < .33f) Add("Cards", at, inw, seed, h < .30f ? 4 : 3); else if (h < .37f) Add("Squat", at, inw, seed, h < .345f ? 2 : 1); else if (h < .41f) Add("Sweeper", at, d.X0Z(), seed, 1); else if (!wide && h < .45f) Add("Wash", at, inw, seed, h < .425f ? 2 : 1); else if (h < .49f) Add("Chai", at, inw, seed, h < .46f ? 3 : 2);
                }
            }
            Debug.Log("street life: " + string.Join(", ", all.GroupBy(q => q.kind).OrderByDescending(q => q.Count()).Select(q => $"{q.Count()} {q.Key}")));
        }
        /// <summary>Whether this is done at this hour and in this weather.</summary>
        static bool Hour(string k) { float h = Game.I.day.hour; bool rain = Game.I.day.Rain > .25f, light = h > 6.3f && h < 19.3f; return k switch { "Stretch" => !rain && (h > 5.3f && h < 10.5f || h > 16.5f && h < 20), "Cricket" => !rain && h > 7 && h < 19, "Builders" or "Loaders" or "Mechanic" or "Wash" => !rain && light, "Sweeper" or "Picker" => !rain && h > 5 && h < 20.5f, "Cards" or "Squat" => !rain && h > 7 && h < 23, "Stall" => h > 6.5f && h < 23.5f, _ => !rain || k == "Phone" }; }

        // ---------------------------------------------------------------- filling them with people
        static readonly string[] Labour = { "Farmer", "Tshirt", "Striped", "Kurta", "Polo", "SouthKurta" }, Women = { "Saree", "SouthSaree", "SouthKurta", "Modern" }, Kids = { "Teen", "Student", "Shorts" }, Sport = { "Jersey", "Tshirt", "Hoodie" }, Men = { "Kurta", "Pattern", "Polo", "Striped", "Tshirt", "PinkKurta", "LongKurta", "Dad", "Suit", "Jersey", "Alex" };
        string Of(string[] l) => l[rnd.Next(l.Length)];
        static bool Free(Vector3 p, float r = .26f) => !Physics.CheckCapsule(p + Vector3.up * .55f, p + Vector3.up * 1.5f, r, Layers.SolidMask);
        Walker Put(Scene s, Vector3 at, Vector3 face, string clip, string who, bool check = true) { if (check && !Free(at)) return null; var m = Game.I.world.Person(who); if (m == null) return null; var w = crowd.Enlist(m, at, face, clip); if (!w) return null; w.job = s; s.cast.Add(w); return w; }
        /// <summary>Gives somebody a thing to hold. how: which way it goes with the hands.</summary>
        void Hold(Walker w, string what, string how) { var t = Things.Make(what).transform; t.SetParent(w.transform, false); held.Add(new Held { w = w, t = t, how = how }); }
        /// <summary>Takes everything out of somebody's hands: they run, they fall, or they are needed elsewhere.</summary>
        public void Strip(Walker w) { for (int i = held.Count - 1; i >= 0; i--) if (held[i].w == w) { if (held[i].t) Destroy(held[i].t.gameObject); held.RemoveAt(i); } w.rig.carrying = false; w.rig.calling = 0; }
        void Prop(Scene s, string what, Vector3 at, float yaw = 0) { var g = Things.Make(what); g.transform.SetParent(transform, false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); s.set.Add(g); }
        static float Yaw(Vector3 f) => Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;

        bool Fill(Scene s)
        {
            Vector3 f = s.face, r = Vector3.Cross(Vector3.up, f), at = s.at; at.y = 0; bool dusk = Game.I.day.Night > .5f; s.step = 0; s.t = R(0, 4); s.wait = 0; switch (s.kind)
            {
                case "Stall":
                    {   // the seller behind or beside it, customers in front
                        Vector3 back = at - f * (s.big + .42f), beside = at + r * (s.seed % 2 == 0 ? 1.25f : -1.25f) + f * .15f; var spot = Free(back) ? back : Free(beside) ? beside : Free(at - r * 1.3f) ? at - r * 1.3f : default; if (spot == default) return false; bool front = spot == back; var seller = Put(s, spot, front ? f : (at + f * .8f - spot), front ? s.seed % 3 == 0 ? "Stir" : "Serve" : "Ask", Of(s.seed % 4 == 0 ? Women : Labour)); if (seller && front && s.seed % 3 == 0) Hold(seller, "Ladle", "right down"); if (!seller) return false;
                        for (int i = 1; i < s.need; i++) { var c = at + f * (s.big + .62f) + r * (i == 1 ? -.35f : .42f); Put(s, c, -f + r * R(-.25f, .25f), i == 1 ? "Ask" : Of(new[] { "Idle", "LookAround", "Text" }), Of(i == 1 && rnd.Next(2) == 0 ? Women : Men)); } break;
                    }
                case "Bench": { for (int i = 0; i < s.need; i++) { bool talk = s.need > 1; string c = talk ? i == 0 ? "SitTalk" : "Sit" : s.seed % 3 == 0 ? "SitPhone" : "Sit"; var w = Put(s, at + r * (s.need > 1 ? (i - .5f) * .62f : R(-.25f, .25f)) + f * .08f, f, c, Of(i == 1 && rnd.Next(3) == 0 ? Women : Men), false); if (w) w.settled = true; if (w && c == "SitPhone") Hold(w, "Phone", "both"); } break; }
                case "Drivers": { var c = at + f * (s.big + 1.0f); if (!Free(c)) { f = -f; c = at + f * (s.big + 1.0f); } Circle(s, c, s.need, .62f, dusk ? new[] { "Talk", "Idle", "Ask" } : new[] { "Chai", "Talk", "Chai", "Ask" }, Labour); break; }
                case "Mechanic": { var c = at + f * (s.big + .34f); if (!Free(c)) { f = -f; c = at + f * (s.big + .34f); } var w = Put(s, c, -f, "Repair", Of(Labour)); if (!w) return false; Hold(w, "Spanner", "right"); Prop(s, "Toolbox", c + Vector3.Cross(Vector3.up, f) * .55f, Yaw(f) + 20); if (s.need > 1) Put(s, c + f * .55f + Vector3.Cross(Vector3.up, f) * .7f, -f, Of(new[] { "Idle", "Ask", "LookAround" }), Of(Men)); break; }
                case "Owner": { var c = at + f * (s.big + .36f); if (!Free(c)) { f = -f; c = at + f * (s.big + .36f); } var w = Put(s, c, f, rnd.Next(2) == 0 ? "Call" : "Text", Of(Men)); if (w) Hold(w, "Phone", "right"); break; }
                case "Picker": { var c = at + f * (s.big + .45f); if (!Free(c)) { f = -f; c = at + f * (s.big + .45f); } var w = Put(s, c, -f, "Pick", Of(Women.Take(2).Concat(Labour.Take(2)).ToArray())); if (!w) return false; Prop(s, "SackBig", c + Vector3.Cross(Vector3.up, f) * .6f, s.seed % 360); break; }
                case "Builders":
                    {
                        Vector3 c = default; foreach (var q in new[] { f, -f, r, -r }) if (Free(at + q * (s.big + .55f))) { c = at + q * (s.big + .55f); f = -q; break; } if (c == default) return false; var w = Put(s, c, f, "Dig", Of(Labour)); if (!w) return false; Hold(w, "Hoe", "two"); Vector3 side = Vector3.Cross(Vector3.up, f), far = default; foreach (float k in new[] { 1f, -1 }) for (float dd = 9; dd >= 5; dd -= 1) if (far == default && Clear(c - f * .6f + side * (k * .9f), c - f * .6f + side * (k * dd))) far = c - f * .6f + side * (k * dd); if (far == default || s.need < 2) { if (s.need > 1) Put(s, c + side * .9f, f, "Idle", Of(Labour)); break; }
                        s.a = c + side * (Mathf.Sign(Vector3.Dot(far - c, side)) * .9f) - f * .25f; s.b = far; for (int i = 1; i < s.need; i++) { var h = Put(s, i == 1 ? s.a : s.b, f, "Idle", Of(i == 2 ? Women : Labour)); if (h) h.stage = i * 2; } Prop(s, "Spill", s.b + f * .5f, s.seed % 360); break;
                    }
                case "Loaders":
                    {
                        Vector3 c = default; foreach (var q in new[] { f, -f, r, -r }) if (Free(at + q * (s.big + .5f))) { c = at + q * (s.big + .5f); f = -q; break; } if (c == default) return false; Vector3 side = Vector3.Cross(Vector3.up, f), far = default; foreach (float k in new[] { 1f, -1 }) for (float dd = 12; dd >= 6; dd -= 1) if (far == default && Clear(c, c + side * (k * dd))) far = c + side * (k * dd); if (far == default) return false; s.a = c; s.b = far; for (int i = 0; i < s.need; i++) { var h = Put(s, Vector3.Lerp(s.a, s.b, i * .6f), f, "Idle", Of(Labour)); if (h) h.stage = i * 2; } Prop(s, "Crates", s.b + f * .55f, Yaw(f)); break;
                    }
                case "Rest": { var c = at + f * (s.big + .24f); if (!Free(c + f * .1f)) { f = -f; c = at + f * (s.big + .24f); } if (Put(s, c, f, "LeanWall", Of(Labour), false) is { } lw) lw.settled = true; break; }
                case "Talk": { bool women = s.seed % 5 == 0; Circle(s, at + f * .25f, s.need, s.need > 3 ? .78f : .60f, new[] { "Talk", "Idle", "Ask", s.seed % 7 == 0 ? "Argue" : "LookAround" }, women ? Women : Men); break; }
                case "Chai": Circle(s, at + f * .25f, s.need, .62f, new[] { "Chai", "Talk", "Chai" }, Men); break;
                case "Phone": { var w = Put(s, at, f + r * R(-.6f, .6f), rnd.Next(2) == 0 ? "Call" : "Text", Of(rnd.Next(3) == 0 ? Women : Men)); if (w) Hold(w, "Phone", "right"); break; }
                case "Cards": Circle(s, at + f * .55f, s.need, .62f, new[] { "Cards", "Squat", "Cards", "Cards" }, rnd.Next(3) == 0 ? Kids : Labour); if (s.cast.Count > 1) Prop(s, "CardsLaid", s.cast.Aggregate(Vector3.zero, (a, w) => a + w.transform.position) / s.cast.Count, s.seed % 360); break;
                case "Squat": for (int i = 0; i < s.need; i++) Put(s, at + r * (i * .75f), f + r * (i == 0 ? .3f : -.3f), "Squat", Of(Labour)); break;
                case "Wash": for (int i = 0; i < s.need; i++) { var c = at + r * (i * 1.3f); var w = Put(s, c, f, i == 0 ? "Wash" : "Pump", Of(Women)); if (w && i == 0) Prop(s, "WashStone", c + f * .5f, Yaw(f)); if (w) Prop(s, "Bucket", c + f * .44f + r * (i == 0 ? .34f : -.02f), 0); } break;
                case "Sweeper": { bool city = s.seed % 2 == 0; var w = Put(s, at, f, city ? "Broom" : "Sweep", Of(Women.Take(2).Concat(new[] { "Farmer", "Striped" }).ToArray())); if (!w) return false; Hold(w, city ? "Broom" : "Jhadu", city ? "pole" : "right down"); break; }
                case "Stretch": for (int i = 0; i < s.need; i++) { var w = Put(s, at + r * (i * 1.7f), -f, "Stretch", Of(Sport)); if (w) w.rig.Stand("Stretch"); } break;
                case "Cricket": return Teams(s);
            }
            return s.cast.Count > 0;
        }
        static bool Clear(Vector3 a, Vector3 b) { a.y = b.y = 0; var d = b - a; return Free(b) && !Physics.SphereCast(a + Vector3.up * .9f, .28f, d.normalized, out _, d.magnitude, Layers.SolidMask); }
        /// <summary>People who face each other. The first in the list of clips has the word.</summary>
        void Circle(Scene s, Vector3 c, int n, float rad, string[] clips, string[] who)
        {
            float a0 = s.seed % 360; bool Room(Vector3 q, float a) { for (int i = 0; i < n; i++) if (!Free(q + Quaternion.Euler(0, a + i * 360f / n, 0) * Vector3.forward * rad)) return false; return true; }
            bool found = false; for (; n >= 2 && !found; n--) { foreach (float inw in new[] { 0, .35f, .7f, -.3f, 1.05f }) { for (int k = 0; k < 4 && !found; k++) if (Room(c + s.face * inw, a0 + k * 90f / n)) { c += s.face * inw; a0 += k * 90f / n; found = true; } if (found) break; } if (found) break; } if (!found) return;   // nobody chats alone
            for (int i = 0; i < n; i++) { var d = Quaternion.Euler(0, a0 + i * 360f / n + R(-6, 6), 0) * Vector3.forward; string clip = clips[i % clips.Length]; var w = Put(s, c + d * rad, -d, clip, Of(who)); if (w && clip == "Chai") Hold(w, "Glass", "cup"); } s.wait = R(4, 9);
        }

        // ---------------------------------------------------------------- keeping them going
        public static bool NoProps; public static readonly System.Diagnostics.Stopwatch Cost = new();
        void Update() { Cost.Start(); Tick(); Cost.Stop(); }
        void LateUpdate() { Cost.Start(); Carry(); Cost.Stop(); }
        void Tick()
        {
            var g = Game.I; if (!g || g.state == GameState.Loading || !crowd) return; if (!ready) Plan(); float dt = Time.deltaTime; if (dt <= 0) return; var pp = g.FocusPoint; pp.y = 0; bool start = !begun;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var s = live[i]; for (int k = s.cast.Count - 1; k >= 0; k--) { var w = s.cast[k]; if (!w || !w.gameObject.activeSelf || w.job != s || w.flee > 0 || w.outcold || w.Flying || w.scripted) { if (w && w.job == s) { Lost += $" {s.kind}:{(w.flee > 0 ? "flee" : w.outcold ? "out" : w.scripted ? "scripted" : "gone")}"; w.job = null; w.goal = null; if (w.idle > 20) w.idle = 0; Strip(w); } s.cast.RemoveAt(k); } } float d = (s.at - pp).XZ().magnitude; bool over = d > 101 || Wanted == 0 || !Hour(s.kind) && !g.InView(s.at, 3); if (over || s.cast.Count == 0) { Leave(s); live.RemoveAt(i); continue; } if (d < 60) Go(s, dt);
            }
            if ((tick -= dt) > 0 && !start) return; tick = .3f; begun = true; int want = Wanted; if (Cast >= want) return; int tries = 0; near.Clear(); foreach (var s in all) { if (s.on || s.until > Time.time) continue; float q = (s.at - pp).XZ().sqrMagnitude; if (q < 90 * 90) near.Add((q * (.6f + .8f * Hash(s.seed)), s)); } near.Sort((a, b) => a.Item1.CompareTo(b.Item1)); int full = 0, close = 0, hour = 0, bad = 0; spare = 0;
            foreach (var (q, s) in near) { if (Cast >= want) break; float d = (s.at - pp).XZ().magnitude; if (!Hour(s.kind)) { hour++; continue; } if (!start && d < 46 && g.InView(s.at, 2.5f) || d < 3.5f) { close++; continue; } if (live.Exists(o => (o.at - s.at).XZ().sqrMagnitude < (o.kind == "Cricket" || s.kind == "Cricket" ? 120 : 7))) { full++; continue; } if (!start && tries >= 3) { spare += s.need; continue; } tries++; if (Fill(s)) { s.on = true; live.Add(s); } else { Leave(s); s.until = Time.time + 40; bad++; } }
            if (start || bad + full > 0) Why = $"{near.Count} places near, {hour} not now, {close} in view, {full} too close to others, {bad} no room, {spare} people more could be placed"; if (start) Debug.Log("street life start: " + Why);
        }
        bool begun; readonly List<(float, Scene)> near = new();
        void Leave(Scene s) { s.on = false; foreach (var w in s.cast) if (w && w.job == s) { Strip(w); w.job = null; w.goal = null; crowd.Dismiss(w); } s.cast.Clear(); foreach (var o in s.set) if (o) Destroy(o); s.set.Clear(); s.data = null; s.t = 0; }

        void Go(Scene s, float dt)
        {
            s.t += dt; switch (s.kind)
            {
                case "Talk": case "Drivers": case "Chai":   // the word goes round
                    if ((s.wait -= dt) > 0 || s.cast.Count < 2) return; s.wait = R(4, 9); s.step++; for (int i = 0; i < s.cast.Count; i++) { var w = s.cast[i]; if (w.rig.Habit == "Chai") continue; w.rig.Stand(i == s.step % s.cast.Count ? Of(new[] { "Talk", "Ask", "Talk", s.seed % 7 == 0 ? "Argue" : "Ask" }) : rnd.Next(4) == 0 ? "LookAround" : "Idle"); } return;
                case "Sweeper": { var w = s.cast[0]; if (w.goal != null || w.dodge > 0) return; var q = w.post + w.transform.forward * (.16f * dt); if (Physics.CheckSphere(q + w.transform.forward * .5f + Vector3.up * .8f, .3f, Layers.SolidMask) || (q - s.at).XZ().magnitude > 9) { w.postFace = -w.transform.forward; w.transform.position += w.postFace * .05f; return; } w.post = q; w.transform.position = new Vector3(q.x, w.transform.position.y, q.z); return; }
                case "Builders": case "Loaders": foreach (var w in s.cast) if (s.kind == "Loaders" || w != s.cast[0] || w.rig.Habit != "Dig") Haul(s, w, dt); return;
                case "Cricket": Over(s, dt); return;
            }
        }
        /// <summary>To the heap, bend down, up with the load, over to the other side, put it down, and back.</summary>
        void Haul(Scene s, Walker w, float dt)
        {
            if (s.a == default || w.goal != null || w.dodge > 0) return; w.stageT -= dt; if (w.stageT > 0) return; switch (w.stage % 4)
            {
                case 0: w.Errand(s.a, w.job is Scene c && c.kind == "Loaders" ? s.at - s.a : s.at - s.a); w.stage++; break;
                case 1: w.rig.Play("Pick", 2.4f, .06f, .60f, false, false, .25f); w.stageT = 2.1f; w.stage++; break;
                case 2: { bool head = s.kind == "Builders"; Hold(w, head ? "Basket" : w.GetHashCode() % 2 == 0 ? "Sack" : "Box", head ? "head" : "front"); w.rig.carrying = !head; w.Errand(s.b, s.b - s.a); w.stage++; break; }
                case 3: Strip(w); w.rig.Play("Pick", 2.8f, .06f, .55f, false, false, .2f); w.stageT = 1.7f; w.stage++; break;
            }
        }

        // ---------------------------------------------------------------- gully cricket
        class Match { public Transform ball; public Vector3 from, to, bat; public float t = -1, secs, up; public int phase; public Walker field; }
        bool Teams(Scene s)
        {
            Vector3 f = s.face, r = Vector3.Cross(Vector3.up, f), c = s.at; const float L = 6.2f; if (!Clear(c - f * L, c + f * (L + 1)) || !Free(c - f * (L + .55f)) || !Free(c - f * (L + 2.2f) + r * .2f) || Physics.CheckBox(c + Vector3.up, new Vector3(1.4f, .6f, L + 1.2f), Quaternion.LookRotation(f), Layers.SolidMask)) return false; var bats = Put(s, c - f * L - r * .35f, r, "BatWait", Of(Kids)); var bowls = Put(s, c + f * L, -f, "Idle", Of(Kids)); if (!bats || !bowls) return false; bats.postFace = bats.transform.forward = f; Hold(bats, "Bat", "two"); foreach (var q in new[] { c + f * (L * .35f) + r * 1.5f, c - f * (L * .1f) - r * 1.6f, c + f * (L + 3) + r * .8f }) Put(s, q, (c - f * L - q), "Ready", Of(Kids)); Put(s, c - f * (L + 2.2f) + r * .2f, f, "Ready", Of(Kids)); Prop(s, "Stumps", c - f * (L + .55f), Yaw(f)); var ball = Things.Make("Ball").transform; ball.SetParent(transform, false); s.set.Add(ball.gameObject); s.data = new Match { ball = ball, phase = 0 }; s.wait = 2; return s.cast.Count >= 4;
        }
        void Over(Scene s, float dt)
        {
            if (s.data is not Match m || !m.ball) return; Walker bat = s.cast.FirstOrDefault(w => w.rig.Habit == "BatWait"), bowl = s.cast.FirstOrDefault(w => (w.post - (s.at + s.face * 6.2f)).XZ().sqrMagnitude < 1); if (!bat || !bowl) { m.ball.gameObject.SetActive(false); s.data = null; foreach (var w in s.cast) w.rig.Stand("Idle"); return; }
            Vector3 Hand(Walker w) => PalmWorld(w.rig, 1); void Fly(Vector3 to, float secs, float up) { m.from = m.ball.position; m.to = to; m.secs = secs; m.up = up; m.t = 0; } bool there = true; if (m.t >= 0) { m.t += dt / m.secs; float k = Mathf.Clamp01(m.t); m.ball.position = Vector3.Lerp(m.from, m.to, k) + Vector3.up * (m.up * 4 * k * (1 - k)); m.ball.Rotate(400 * dt, 0, 0); there = k >= 1; if (there) m.t = -1; } if ((s.wait -= dt) > 0) { if (m.phase == 0 && m.t < 0) m.ball.position = Hand(bowl); return; }
            switch (m.phase)
            {
                case 0: if (bat.dodge > 0 || bowl.dodge > 0) return; m.ball.position = Hand(bowl); bowl.rig.Play("Bowl", 1.1f, 0, 1, false, false, .2f); s.wait = .74f; m.phase = 1; break;
                case 1: { var bh = held.Find(h => h.w == bat && h.t && h.t.name == "Bat"); m.bat = bh != null ? bh.t.position + bh.t.forward * .38f : bat.transform.position + bat.transform.forward * .65f + Vector3.up * .58f; m.bat.y = Mathf.Clamp(m.bat.y, .35f, .95f); m.ball.position = Hand(bowl); var pitch = Vector3.Lerp(m.ball.position, m.bat, .72f); pitch.y = .05f; Fly(pitch, .42f, .12f); } m.phase = 2; s.wait = .22f; break;
                case 2: bat.rig.Play("BatHit", 1.25f, .06f, 1, false, false, .1f); m.phase = 3; s.wait = .20f; break;
                case 3: if (!there) return; { var bh = held.Find(h => h.w == bat && h.t && h.t.name == "Bat"); if (bh != null) { m.bat = bh.t.position + bh.t.forward * .36f; m.bat.y = Mathf.Clamp(m.bat.y, .32f, 1.05f); } } Fly(m.bat, .17f, .04f); m.phase = 4; break;
                case 4: { if (!there) return; var bh = held.Find(h => h.w == bat && h.t && h.t.name == "Bat"); if (bh != null) m.ball.position = m.bat = bh.t.position + bh.t.forward * .36f; var fs = s.cast.Where(w => w != bat && w != bowl && w.rig.Habit == "Ready").ToList(); m.field = fs.Count > 0 ? fs[rnd.Next(fs.Count)] : bowl; var to = m.field.post + new Vector3(R(-1.1f, 1.1f), .04f, R(-.8f, .8f)); bool big = rnd.Next(3) == 0; Game.I.combat.Sound(Synth.Click, m.bat, .5f, 24); Fly(to, big ? 1.1f : .8f, big ? 2.4f : .25f); if (big) { s.step = 1; } m.phase = 5; break; }
                case 5: if (!there) return; if (s.step == 1) { s.step = 0; bat.rig.Play("Cheer", 1, 0, 1, false, false, .25f); } if (m.field && m.field != bowl) m.field.Errand(m.ball.position.XZ().X0Z(), m.field.post - bowl.post, 2.6f); m.phase = 6; s.wait = .2f; break;
                case 6: if (m.field && m.field.goal != null) return; if (m.field) m.field.rig.Play("Pick", 3.2f, .12f, .5f, false, false, .15f); m.phase = 7; s.wait = 1.0f; break;
                case 7: if (m.field) { m.field.Look(bowl.transform.position - m.field.transform.position, 1); m.field.rig.Play("Jab", 1.3f, .15f, .85f, false, false, .12f); m.ball.position = Hand(m.field); } Fly(bowl.transform.position + Vector3.up * 1.1f, .8f, 1.2f); if (m.field && m.field != bowl) m.field.Errand(m.field.post, bat.transform.position - m.field.post, 1.6f, true); m.phase = 8; break;
                case 8: if (!there) return; m.phase = 0; s.wait = R(1.6f, 3.4f); break;
            }
        }

        static readonly Dictionary<PersonModel, Vector3[]> palmCache = new();
        static Vector3 PalmOffset(PersonModel m, int side, float k)
        {
            if (m != null && !palmCache.TryGetValue(m, out var cached))
            {
                cached = new Vector3[2];
                var v = m.near && m.near.isReadable ? m.near.vertices : null;
                var bw = v != null ? m.near.boneWeights : null;
                for (int s = 0; s < 2; s++)
                {
                    int bone = s == 0 ? Skeleton.FArmL : Skeleton.FArmR;
                    Vector3 def = new Vector3(s == 0 ? .024f : -.024f, -.27f, .01f) * k;
                    if (v != null && bw != null && bw.Length == v.Length)
                    {
                        var J = m.joints[bone]; Vector3 sum = Vector3.zero; float maxD = 0;
                        for (int i = 0; i < v.Length; i++) if (bw[i].boneIndex0 == bone && bw[i].weight0 > .5f) maxD = Mathf.Max(maxD, (v[i] - J).magnitude);
                        int n = 0; float lo = Mathf.Max(.12f, maxD - .09f), hi = Mathf.Max(.14f, maxD - .025f);
                        for (int i = 0; i < v.Length; i++) if (bw[i].boneIndex0 == bone && bw[i].weight0 > .5f) { var d = v[i] - J; float mag = d.magnitude; if (mag >= lo && mag <= hi) { sum += d; n++; } }
                        cached[s] = n > 8 ? sum / n : def;
                    }
                    else cached[s] = def;
                }
                palmCache[m] = cached;
            }
            return m != null && palmCache.TryGetValue(m, out var res) ? res[side] : new Vector3(side == 0 ? .024f : -.024f, -.27f, .01f) * k;
        }
        static Vector3 PalmWorld(HumanRig rig, int side) => rig.Bone(side == 0 ? Skeleton.FArmL : Skeleton.FArmR).TransformPoint(PalmOffset(rig.Model, side, rig.HipHeight / .95f));

        // ---------------------------------------------------------------- things in hands
        void Carry()
        {
            var cam = Game.I && Game.I.cam ? Game.I.cam.transform.position : Vector3.zero; for (int i = held.Count - 1; i >= 0; i--)
            {
                var h = held[i]; if (!h.t || !h.w) { if (h.t) Destroy(h.t.gameObject); held.RemoveAt(i); continue; }
                bool cupHidden = h.how == "cup" && (h.w.rig.Acting || h.w.dodge > 0 || h.w.yield_ > 0 || h.w.rig.speed > .25f || h.w.rig.Habit != "Chai");
                bool near_ = !cupHidden && (h.w.transform.position - cam).sqrMagnitude < 45 * 45 && h.w.gameObject.activeSelf && !NoProps; if (h.t.gameObject.activeSelf != near_) h.t.gameObject.SetActive(near_); if (!near_) continue; var rig = h.w.rig; float k = rig.HipHeight / .95f; Vector3 R_ = PalmWorld(rig, 1), L_ = PalmWorld(rig, 0), f = h.w.transform.forward, up = Vector3.up, side = h.w.transform.right;
                switch (h.how)
                {
                    case "pole": case "two":
                        if (h.t.name == "Bat")
                        {
                            var mid = Vector3.Lerp(R_, L_, .45f);
                            var raw = (R_ + L_ - rig.Bone(Skeleton.FArmL).position - rig.Bone(Skeleton.FArmR).position).normalized;
                            bool swinging = rig.Act == "BatHit";
                            Vector3 d;
                            if (swinging)
                            {
                                float x = Mathf.Clamp01(rig.ActAt);
                                var backDir = (-up * .55f + side * .65f - f * .5f).normalized;
                                var hitDir = (-up * .68f + f * .70f + side * .22f).normalized;
                                var thruDir = (up * .48f + f * .62f - side * .62f).normalized;
                                d = x < .5f ? Vector3.Slerp(backDir, hitDir, Mathf.SmoothStep(0, 1, x / .5f)) : Vector3.Slerp(hitDir, thruDir, Mathf.SmoothStep(0, 1, (x - .5f) / .5f));
                            }
                            else d = Vector3.Slerp((-up * .85f + f * .45f + side * .25f).normalized, raw.y < 0 ? raw : (-up * .8f + f * .5f).normalized, .35f);
                            var faceUp = Vector3.ProjectOnPlane(f, d); if (faceUp.sqrMagnitude < .01f) faceUp = Vector3.Cross(d, side);
                            h.t.SetPositionAndRotation(mid, Quaternion.LookRotation(d, faceUp.normalized));
                        }
                        else { var d = h.how == "pole" ? (R_ - L_).normalized : (L_ - R_).normalized; h.t.SetPositionAndRotation(h.how == "pole" ? L_ : R_, Quaternion.LookRotation(d, Vector3.Cross(d, side))); }
                        break;
                    case "right down": { var d = (f * .62f - up * .78f).normalized; h.t.SetPositionAndRotation(R_, Quaternion.LookRotation(d, f)); break; }
                    case "right": { var fa = rig.Bone(Skeleton.FArmR); h.t.SetPositionAndRotation(R_, Quaternion.LookRotation(fa.TransformDirection(new Vector3(-.25f, -.35f, .9f)), fa.up)); break; }
                    case "cup": h.t.SetPositionAndRotation(R_ - up * .025f, Quaternion.LookRotation(f, up)); break;
                    case "both": { var c = (R_ + L_) / 2; h.t.SetPositionAndRotation(c + up * .01f, Quaternion.LookRotation((rig.Bone(Skeleton.Head).position + up * .08f - c).normalized, up)); break; }
                    case "front": h.t.SetPositionAndRotation((R_ + L_) / 2 + up * .10f + f * .04f, Quaternion.LookRotation(f, up)); break;
                    case "head": { var hd = rig.Bone(Skeleton.Head); var top = hd.position + up * (.215f * k); h.t.SetPositionAndRotation(top, Quaternion.LookRotation(f, up)); var ua = rig.Bone(Skeleton.UArmR); var fa = rig.Bone(Skeleton.FArmR); var goal = top + side * .20f + up * .04f; Reach(ua, fa, goal, side - f * .2f, k); break; }
                }
            }
        }
        /// <summary>Brings the hand of a simple arm to a point, after the walk has moved it.</summary>
        static void Reach(Transform ua, Transform fa, Vector3 goal, Vector3 pole, float k) { float A = fa.localPosition.magnitude, B = .27f * k; var s = ua.position; var d = goal - s; float m = Mathf.Clamp(d.magnitude, .08f, (A + B) * .99f); d.Normalize(); float x = (A * A + m * m - B * B) / (2 * m); var p = Vector3.ProjectOnPlane(pole, d).normalized; var elbow = s + d * x + p * Mathf.Sqrt(Mathf.Max(0, A * A - x * x)); ua.rotation = Quaternion.FromToRotation(ua.TransformDirection(fa.localPosition), elbow - s) * ua.rotation; fa.rotation = Quaternion.FromToRotation(fa.TransformDirection(new Vector3(-.024f, -.27f, .01f)), goal - fa.position) * fa.rotation; }
        /// <summary>Somebody on the way gets a load, a phone, or a friend.</summary>
        public void Outfit(Walker w, int what) { switch (what) { case 0: Hold(w, "Phone", "right"); w.rig.calling = 1; break; case 1: Hold(w, "Box", "front"); w.rig.carrying = true; break; case 2: Hold(w, "Sack", "front"); w.rig.carrying = true; break; case 3: Hold(w, "Basket", "head"); break; case 4: Hold(w, "SackHead", "head"); break; } }
    }

    /// <summary>Small things of daily life, put together from simple shapes.</summary>
    static class Things
    {
        static readonly Dictionary<string, GameObject> made = new(); static readonly Dictionary<Color, Material> mats = new(); static Mesh cube, tube, ball;
        static Material Mat(Color c, float shine = .2f) { if (mats.TryGetValue(c, out var m) && m) return m; m = new Material(Game.I.world.tarps[4]) { name = "Thing" }; m.DisableKeyword("GTC_CUT"); m.DisableKeyword("GTC_WALL"); m.SetFloat("_ClearCoatMask", 0); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", shine); m.enableInstancing = true; return mats[c] = m; }
        static readonly Color Wood = new(.46f, .32f, .17f), Straw = new(.62f, .50f, .26f), Steel = new(.42f, .43f, .45f), Iron = new(.16f, .16f, .17f), Jute = new(.55f, .45f, .30f), Cane = new(.50f, .36f, .20f), Blue = new(.10f, .28f, .62f), Red = new(.62f, .10f, .08f), Tea = new(.42f, .22f, .09f), Card = new(.58f, .42f, .26f), Sand = new(.55f, .47f, .36f);
        public static GameObject Make(string n)
        {
            if (!made.TryGetValue(n, out var p) || !p) { p = Build(n); p.name = n; p.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(p); made[n] = p; } var g = UnityEngine.Object.Instantiate(p); g.name = n; g.SetActive(true); return g;
        }
        static GameObject Build(string n)
        {
            if (!cube) { Mesh M(PrimitiveType t) { var g0 = GameObject.CreatePrimitive(t); var m = g0.GetComponent<MeshFilter>().sharedMesh; UnityEngine.Object.Destroy(g0); return m; } cube = M(PrimitiveType.Cube); tube = M(PrimitiveType.Cylinder); ball = M(PrimitiveType.Sphere); }
            var root = new GameObject(n); void P(Mesh m, Vector3 at, Vector3 size, Color c, Quaternion? q = null, float shine = .2f) { var t = new GameObject("p"); t.transform.SetParent(root.transform, false); t.transform.localPosition = at; t.transform.localRotation = q ?? Quaternion.identity; t.transform.localScale = size; t.AddComponent<MeshFilter>().sharedMesh = m; var r = t.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(c, shine); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } var along = Quaternion.Euler(90, 0, 0);   // sticks go along +z from the hand
            switch (n)
            {
                case "Broom": P(tube, new(0, 0, .42f), new(.026f, .80f, .026f), Wood, along); P(cube, new(0, 0, 1.24f), new(.42f, .05f, .10f), Straw); P(cube, new(0, -.02f, 1.36f), new(.44f, .035f, .18f), Straw * .85f); break;
                case "Jhadu": P(tube, new(0, 0, .08f), new(.035f, .12f, .035f), Straw * .8f, along); P(cube, new(0, 0, .34f), new(.10f, .04f, .34f), Straw); P(cube, new(0, 0, .52f), new(.19f, .03f, .20f), Straw * .9f); break;
                case "Hoe": P(tube, new(0, 0, .22f), new(.034f, .46f, .034f), Wood, along); P(cube, new(0, -.11f, .68f), new(.20f, .24f, .012f), Steel, Quaternion.Euler(-24, 0, 0), .5f); break;
                case "Ladle": P(tube, new(0, 0, .14f), new(.012f, .20f, .012f), Steel, along, .7f); P(ball, new(0, 0, .35f), new(.08f, .03f, .08f), Steel, null, .7f); break;
                case "Spanner": P(cube, new(0, 0, .07f), new(.018f, .008f, .19f), Steel, null, .7f); P(cube, new(0, 0, .17f), new(.036f, .010f, .034f), Steel, null, .7f); break;
                case "Glass": P(tube, new(0, .035f, 0), new(.050f, .038f, .050f), Tea, null, .85f); P(tube, new(0, .078f, 0), new(.053f, .006f, .053f), new(.80f, .82f, .80f), null, .9f); break;
                case "Phone": P(cube, new(0, .04f, 0), new(.072f, .148f, .009f), Iron, null, .75f); break;
                case "Box": P(cube, new(0, .02f, .06f), new(.42f, .28f, .30f), Card); P(cube, new(0, .163f, .06f), new(.43f, .004f, .05f), new(.72f, .60f, .42f)); break;
                case "Sack": P(ball, new(0, .06f, .06f), new(.60f, .30f, .36f), Jute); break; case "SackHead": P(ball, new(0, .13f, .02f), new(.40f, .28f, .66f), Jute); P(ball, new(0, .02f, 0), new(.20f, .06f, .20f), Red); break; case "SackBig": P(ball, new(0, .30f, 0), new(.56f, .74f, .50f), new Color(.70f, .70f, .66f)); P(ball, new(.03f, .66f, .02f), new(.20f, .18f, .20f), new Color(.62f, .62f, .58f)); break;
                case "Basket": P(tube, new(0, .06f, 0), new(.48f, .055f, .48f), Iron, null, .35f); P(ball, new(0, .10f, 0), new(.42f, .17f, .42f), Sand); P(ball, new(0, 0, 0), new(.20f, .06f, .20f), Red); break;
                case "Bucket": P(tube, new(0, .15f, 0), new(.27f, .15f, .27f), Blue, null, .45f); P(tube, new(0, .295f, 0), new(.25f, .004f, .25f), new(.30f, .36f, .38f), null, .95f); P(tube, new(0, .30f, 0), new(.29f, .010f, .29f), Blue * 1.2f, null, .45f); P(tube, new(0, .302f, 0), new(.245f, .011f, .245f), new(.24f, .30f, .32f), null, .95f); break;
                case "WashStone": P(cube, new(0, .05f, 0), new(.46f, .10f, .34f), new(.36f, .35f, .33f)); P(ball, new(-.02f, .11f, .02f), new(.30f, .07f, .20f), new(.55f, .20f, .30f)); break;
                case "Toolbox": P(cube, new(0, .09f, 0), new(.38f, .17f, .18f), Red, null, .4f); P(cube, new(.05f, .012f, .26f), new(.20f, .012f, .03f), Steel, Quaternion.Euler(0, 30, 0), .6f); P(tube, new(-.16f, .03f, .28f), new(.09f, .03f, .09f), Iron); break;
                case "CardsLaid": P(cube, new(0, .006f, 0), new(.50f, .006f, .42f), new(.66f, .62f, .52f)); for (int i = 0; i < 9; i++) P(cube, new(Mathf.Sin(i * 2.4f) * .15f, .012f + i * .0006f, Mathf.Cos(i * 2.1f) * .13f), new(.058f, .001f, .088f), i % 3 == 0 ? Red : new(.90f, .89f, .84f), Quaternion.Euler(0, i * 47, 0)); break;
                case "Spill": P(ball, new(0, .02f, 0), new(1.1f, .34f, .95f), Sand); break; case "Crates": P(cube, new(0, .15f, 0), new(.46f, .30f, .34f), Card); P(cube, new(.50f, .15f, .02f), new(.46f, .30f, .34f), Card * .92f, Quaternion.Euler(0, 6, 0)); P(cube, new(.24f, .45f, .01f), new(.46f, .30f, .34f), Card * 1.06f, Quaternion.Euler(0, -5, 0)); break;
                case "Bat": P(tube, new(0, 0, -.02f), new(.030f, .14f, .030f), Red, along); P(cube, new(0, 0, .40f), new(.105f, .038f, .56f), new(.74f, .60f, .38f)); break; case "Ball": P(ball, Vector3.zero, Vector3.one * .072f, new(.72f, .80f, .16f), null, .3f); break;
                case "Stumps": for (int i = -1; i <= 1; i++) P(tube, new(i * .10f, .35f, 0), new(.032f, .35f, .032f), Wood * 1.2f); P(cube, new(0, .71f, 0), new(.23f, .02f, .02f), Wood); break;
            }
            return root;
        }
    }
}
