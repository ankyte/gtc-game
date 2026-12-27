using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Crimes, stars and the police answer to them.</summary>
    public class Wanted : MonoBehaviour
    {
        public float heat, unseen, bust; public bool busted, spotted; public int stars; public readonly List<CopCar> cars = new(); public string last = ""; float spawnT, noiseT, look, quiet; readonly System.Random rnd = new(); readonly List<Fighter> guards = new(); readonly List<Vehicle> parked = new(); public Vector3 seenAt; Light[] lamps;
        static readonly int[] Fleet = { 0, 1, 2, 3, 4, 5 }; public float HideTime => 11 + stars * 5; public float Hidden => stars == 0 ? 0 : Mathf.Clamp01(unseen / HideTime); int calm;

        /// <summary>Adds to the heat. A crime can bring a least number of stars of its own.</summary>
        public void Crime(string what, float h, Vector3 at, int least = 0)
        {
            var g = Game.I; if (g.player.down || g.state != GameState.Playing || Time.time < fresh) return; bool witness = Fighter.All.Any(f => f.side == Side.Police && !f.dead && (f.transform.position - at).sqrMagnitude < 40 * 40); if (witness) h = Mathf.Max(h * 1.6f, 1.01f - (stars > 0 ? .4f : 0)); last = what; quiet = 0; Set(Mathf.Max(Mathf.Min(5.5f, heat + h * (stars >= 3 ? .55f : 1)), least));
        }
        public void Set(float h) { if (Game.I.player.down && h > heat) return; int was = stars; heat = Mathf.Clamp(h, 0, 5.5f); stars = Mathf.Min(5, Mathf.FloorToInt(heat + .001f)); if (stars > was) { unseen = 0; seenAt = Game.I.player.Pos; if (was == 0) { spawnT = 2.5f; Game.I.hud.Toast(last == "" ? "Mama log dhoond rahe hai tereko" : last + ". Mama log aa rahe hai!"); Game.I.Sound(Synth.Blip, .7f); } } }
        public void Clear() { murders.Clear(); packed = false; heat = stars = 0; bust = unseen = 0; last = ""; spotted = false; } float fresh = -1;
        /// <summary>After the hospital or a night in the cell the slate is clean: no stars, no police on the way, and nothing that is still burning somewhere is put on the player's account.</summary>
        public void Wipe()
        {
            Clear(); fresh = Time.time + 6; foreach (var c in cars) if (c && !c.v.driven) Destroy(c.gameObject); cars.Clear(); foreach (var f in Fighter.All.ToArray()) if (f.side == Side.Police && !f.guard) Destroy(f.gameObject); foreach (var v in Vehicle.All) v.byPlayer = false; spawnT = 2.5f; beatT = 9;
        }
        /// <summary>How many people on their feet can see this place.</summary>
        public static int Watching(Vector3 at, Walker but = null)
        {
            int n = 0; foreach (var w in Game.I.crowd.people) if (w != but && !w.outcold && w.gameObject.activeSelf && (w.transform.position - at).sqrMagnitude < 26 * 26 && !Physics.Linecast(at + Vector3.up * 1.5f, w.transform.position + Vector3.up * 1.5f, Layers.WorldMask)) n++; return n;
        }
        public const int Few = 2, Busy = 7; public int seenBy; readonly List<float> murders = new();
        /// <summary>The player has killed a bystander. In an empty lane it may go unnoticed. With people about it is a star at once, in a busy street two, and every further killing within a minute and a half brings more.</summary>
        public void Killed(Walker who)
        {
            var g = Game.I; var at = who.transform.position; seenBy = Watching(at, who); murders.RemoveAll(t => Time.time - t > 90); bool open = seenBy >= Few || murders.Count > 0;
            if (!open) { Crime("Public pe hamla", .8f, at); return; }
            if (g.player.down || Time.time < fresh) return; murders.Add(Time.time); int was = stars, n = murders.Count, more = n < 2 ? 0 : n < 3 ? 1 : n < 5 ? 2 : 3; string what = seenBy >= Busy ? "Bheed mein khoon" : "Sabke saamne khoon"; Crime(what, .8f, at, Mathf.Min(5, (seenBy >= Busy || murders.Count > 1 && packed ? 2 : 1) + more)); if (n == 1) packed = seenBy >= Busy; else packed |= seenBy >= Busy;
            g.crowd.Scare(at, 30); if (stars > was) { spawnT = Mathf.Min(spawnT, 1.5f); if (was > 0) g.hud.Toast($"{what}! Ab {stars} star"); }
            Walker near = null; float best = 26 * 26; foreach (var w in g.crowd.people) { if (w == who || w.scripted || w.outcold || w.down > 0 || w.rig.Model.Safe) continue; float d = (w.transform.position - at).sqrMagnitude; if (d < best && g.InView(w.transform.position, 1)) { best = d; near = w; } }
            if (near && Time.time > cryT) { cryT = Time.time + 6; g.hud.Say(near.rig.Model.female ? "Ek didi" : "Ek bhidu", Slang.Pick(Slang.Khoon)); }
        }
        bool packed; float cryT;
        /// <summary>Gunfire in the street. Someone always calls it in.</summary>
        public void Heard(Vector3 at, float loud) { if (Time.time < noiseT) return; noiseT = Time.time + 1.2f; Crime("Goli chali", Game.I.gangs.InTurf(at) != null ? .12f : .34f, at); }

        void Update()
        {
            var g = Game.I; if (!g.Playing) return; float dt = Time.deltaTime; Station(); quiet += dt; if (stars == 0) { if (quiet > 8) heat = Mathf.MoveTowards(heat, 0, dt * .04f); bust = 0; Disperse(dt); return; } var p = g.player.Pos;
            if ((look -= dt) <= 0)
            {
                look = .25f; spotted = false; foreach (var f in Fighter.All) if (f.side == Side.Police && !f.dead && f.sees && (f.transform.position - p).sqrMagnitude < 62 * 62) spotted = true;
                foreach (var c in cars) if (c.crew > 0 && (c.v.transform.position - p).sqrMagnitude < 65 * 65 && !Physics.Linecast(c.v.transform.position + Vector3.up * 1.5f, p + Vector3.up * 1.3f, Layers.WorldMask)) spotted = true; if (g.home.Inside || g.player.Below) spotted = false; if (spotted) seenAt = p;
            }
            if (spotted) { if (unseen > 4) g.hud.Toast($"“{Slang.Pick(Slang.Police)}”"); unseen = 0; } else unseen += dt; if (unseen > HideTime) { Clear(); g.hud.Toast("Mama log ko chakma! Nikal liya apun"); g.story.Lost(); return; }
            Arrest(dt); cars.RemoveAll(c => !c); int active = cars.Count(c => c.crew > 0 || c.Out > 0); if ((spawnT -= dt) <= 0) { spawnT = Mathf.Lerp(8, 4, stars / 5f); if (active < Fleet[stars] && !g.home.Inside && spotted | unseen < 9) Dispatch(); }
            // on foot in the lanes: when no car gets through, constables on the beat come running
            if (g.player.vehicle || g.home.Inside || !(spotted | unseen < 6)) { beatT = Mathf.Max(beatT, 5); return; } int walking = 0; foreach (var f in Fighter.All) if (f.side == Side.Police && !f.guard && !f.dead && (f.transform.position - p).sqrMagnitude < 50 * 50) walking++;
            if ((beatT -= dt) <= 0) { beatT = 6; if (walking < Mathf.Min(6, stars * 2 - 1)) Beat(Mathf.Min(2, stars)); }
        }
        float beatT = 9;
        void Beat(int n)
        {
            var g = Game.I; var p = g.player.Pos; var R = g.roads; for (int i = 0; i < 160; i++)
            {
                int e = R.walkEdges[rnd.Next(R.walkEdges.Count)]; var ed = g.world.edges[e]; var c = Vector2.Lerp(R.P(ed.a), R.P(ed.b), .2f + .6f * (float)rnd.NextDouble()).X0Z(.1f); float d = (c - p).magnitude; if (d < 24 || d > 58 || g.InView(c, 3) && !Physics.Linecast(p + Vector3.up * 1.6f, c + Vector3.up * 1.2f, Layers.WorldMask) || R.Route(c.XZ(), p.XZ(), true, null) > 95) continue;
                for (int k = 0; k < n; k++) { var at = c + new Vector3(k * .8f, 0, k * .5f); if (Physics.CheckCapsule(at + Vector3.up * .5f, at + Vector3.up * 1.5f, .3f, Layers.SolidMask)) continue; string gun = stars >= 4 ? Random.value < .4f ? "Rifle" : "Smg" : stars == 3 && Random.value < .3f ? "Shotgun" : "Pistol"; var f = Fighter.Spawn(Side.Police, g.world.Person("Police"), at, Quaternion.LookRotation((p - at).XZ().X0Z()), gun, 80); f.angry = true; }
                return;
            }
        }

        void Arrest(float dt)
        {
            var g = Game.I; var pl = g.player; if (pl.down || g.home.Shown || pl.Afloat) return; bool slow = pl.vehicle ? pl.vehicle.Speed is < 1.3f and > -1.3f : pl.SpeedNow < 1.6f && !pl.aiming; bool close = false; foreach (var f in Fighter.All) if (f.side == Side.Police && !f.dead && f.stun <= 0 && (f.transform.position - pl.Pos).magnitude < (pl.vehicle ? pl.vehicle.model.bounds.extents.x + 1.6f : 2)) close = true;
            bust = Mathf.MoveTowards(bust, close && slow ? 1 : 0, dt / (close && slow ? stars > 1 ? 2.6f : 1.9f : 1.2f)); if (bust >= 1) { bust = 0; g.Busted(); }
        }

        /// <summary>A place on the road out of the player's sight, ahead of them when they are driving.</summary>
        public bool Spot(float lo, float hi, out Vector3 pos, out Quaternion rot)
        {
            var g = Game.I; var R = g.roads; var p = g.player.Pos; var ahead = g.player.vehicle && g.player.SpeedNow > 6 ? g.player.vehicle.rb.linearVelocity.normalized : Vector3.zero; pos = default; rot = default; float best = -1e9f;
            for (int i = 0; i < 420; i++)
            {
                if (i > 260 && best > -1e8f) break; bool any = i > 260;   // first a place with a short way to the player, then any place
                int e = R.driveEdges[rnd.Next(R.driveEdges.Count)]; var ed = g.world.edges[e]; if (ed.width < 4.6f) continue; Vector2 a = R.P(ed.a), b = R.P(ed.b); float t = .2f + .6f * (float)rnd.NextDouble(); var c = Vector2.Lerp(a, b, t).X0Z(.05f); float d = (c - p).magnitude; if (d < lo || d > hi || g.InView(c, 4) && d < 150) continue; float s = -Mathf.Abs(d - (lo + hi) / 2) * .02f + Vector3.Dot((c - p) / d, ahead) + (float)rnd.NextDouble() * .4f; if (s <= best) continue;
                var dir = (b - a).normalized; if (Vector2.Dot(dir, (p - c).XZ()) < 0) dir = -dir; var side = new Vector2(-dir.y, dir.x) * Mathf.Min(1.4f, ed.width / 2 - 1.2f); var at = c + side.X0Z(); var q = Quaternion.LookRotation(dir.X0Z()); if (Physics.CheckBox(at + Vector3.up * 1.1f, new Vector3(1.1f, .7f, 2.9f), q, Layers.SolidMask)) continue; if (!any && R.Route(c.XZ(), p.XZ(), false, null) > hi * 1.8f) continue; best = s; pos = at; rot = q;
            }
            return best > -1e8f;
        }
        void Dispatch() { if (!Spot(65, 135, out var p, out var r)) return; bool van = stars >= 4 && cars.Count(c => c.v.id == "PoliceVan") < 1; CopCar.Create(van ? "PoliceVan" : "PoliceCar", p, r, van ? 4 : 2); }

        /// <summary>Whoever is left goes home once the chase is over.</summary>
        void Disperse(float dt)
        {
            if ((look -= dt) > 0) return; look = 1; var g = Game.I; cars.RemoveAll(c => !c); foreach (var c in cars.ToArray()) if (c.Out == 0 && !g.InView(c.v.transform.position, 5) && (c.v.transform.position - g.player.Pos).magnitude > 45) { if (!c.v.driven) Destroy(c.gameObject); cars.Remove(c); }
            foreach (var f in Fighter.All.ToArray()) if (f.side == Side.Police && !f.guard && !f.dead && (!f.car || f.car.v.wreck || f.car.v.driven) && !g.InView(f.transform.position, 2)) Destroy(f.gameObject);
        }

        // ---- the station
        void Station()
        {
            var g = Game.I; var s = g.world.station; float d = (s.pos - g.player.Pos).magnitude; if (lamps == null) { lamps = new Light[3]; for (int i = 0; i < 3; i++) { var l = new GameObject("StationLamp").AddComponent<Light>(); l.type = LightType.Point; l.range = i == 0 ? 17 : 12; l.color = new Color(1, .86f, .66f); l.intensity = i == 0 ? 60 : 32; l.transform.position = i == 0 ? Vector3.Lerp(s.At("Gate"), s.At("Desk"), .45f) + Vector3.up * 5.2f : s.At("Gate") + s.Rot * new Vector3(i == 1 ? -3.6f : 3.6f, 3.1f, .8f); lamps[i] = l; } } bool lit = d < 190 && g.day.Night > .25f; if (lamps[0].enabled != lit) foreach (var l in lamps) l.enabled = lit; guards.RemoveAll(f => !f); parked.RemoveAll(v => !v); if (d < 150 && calm == 0)
            {
                calm = 1; for (int i = 0; i < 3; i++) { string[] who = { "Police", "Guard", "Police" }, arm = { "Lathi", "Rifle", "Pistol" }; var at = s.At("Guard" + i); var f = Fighter.Spawn(Side.Police, g.world.Person(who[i]), at, s.Rot * Quaternion.Euler(0, new[] { 25, -20, 0 }[i], 0), arm[i], 90); f.guard = true; f.Arm(arm[i] == "Lathi" ? "Pistol" : arm[i]); guards.Add(f); }
                for (int i = 0; i < 2; i++) { var at = s.At("Park" + i); if (!Physics.CheckBox(at + Vector3.up * 1.2f, new Vector3(1, .7f, 2.4f), s.Rot, 1 << Layers.Vehicle)) parked.Add(Vehicle.Spawn("PoliceCar", at, s.Rot)); }
            }
            else if (d > 185 && calm == 1) { calm = 0; foreach (var f in guards) Destroy(f.gameObject); foreach (var v in parked) if (!v.driven && (v.transform.position - s.pos).magnitude < 30) Destroy(v.gameObject); guards.Clear(); parked.Clear(); }
            if (d < 40 && stars == 0 && g.player.aiming) foreach (var f in guards) if (!f.dead && f.sees && (f.transform.position - g.player.Pos).magnitude < 22) { Crime("Thane mein ghoda nikala", 1, g.player.Pos, 1); break; }
        }
        public int Fine => 200 * stars * stars;
    }

    /// <summary>A police car and its crew: drives to the player along the roads, rams a car on the run, and lets the crew out when the player is on foot or has stopped.</summary>
    public class CopCar : MonoBehaviour
    {
        public Vehicle v; public int crew; readonly List<Fighter> outs = new(); readonly List<Vector2> path = new(); BoxCollider box; bool ghost; float ghostT, lag, best = 1e9f; int i; float routeT, back, still, pull, side, outT, sirenT, alone; int jams; AudioSource siren; AudioLowPassFilter sirenLow; static int turn; Renderer red, blue; Light glow; /// <summary>Where the light on the roof is and how bright, for the glow round it at night.</summary>
        public (Vector3 at, Color c, float k) Beacon => (glow.transform.position + Vector3.down * .5f, glow.color, glow.enabled ? red.enabled || red != blue ? 1 : .2f : 0); public int Out { get { outs.RemoveAll(f => !f || f.dead); return outs.Count; } }

        public static CopCar Create(string id, Vector3 p, Quaternion r, int crew)
        {
            var v = Vehicle.Spawn(id, p, r); var c = v.gameObject.AddComponent<CopCar>(); c.v = v; c.crew = crew; v.SetAI(true); v.rb.linearVelocity = r * Vector3.forward * 7;
            var sg = new GameObject("Siren"); sg.transform.SetParent(v.transform, false); sg.transform.localPosition = new Vector3(0, 2f, 0);
            c.siren = sg.AddComponent<AudioSource>(); c.siren.clip = Sounds.Siren(crew > 2, turn++); c.siren.loop = true; c.siren.spatialBlend = 1; Sounds.Rolloff(c.siren, 7, 110, 32); c.siren.volume = .28f * Prefs.Effects; c.siren.dopplerLevel = .55f; c.siren.time = Random.value * c.siren.clip.length * .9f; c.sirenLow = sg.AddComponent<AudioLowPassFilter>(); c.sirenLow.cutoffFrequency = 14000; c.siren.Play();
            bool van = id == "PoliceVan"; float y = van ? 2.6f : 1.94f, z = van ? 2 : .17f, x = van ? .5f : .117f; Renderer Lamp(float sx, Material m) { var g = GameObject.CreatePrimitive(van ? PrimitiveType.Cube : PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(v.visual.body, false); g.transform.localPosition = new Vector3(sx * x, y, z); g.transform.localScale = van ? new Vector3(.7f, .1f, .17f) : new Vector3(.20f, .22f, .20f); var q = g.GetComponent<Renderer>(); q.sharedMaterial = m; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return q; }
            c.red = Lamp(-1, Game.I.world.sirenRed); c.blue = van ? Lamp(1, Game.I.world.sirenBlue) : c.red;   // the jeep has the one red beacon
            c.glow = new GameObject("SirenGlow").AddComponent<Light>(); c.glow.transform.SetParent(v.visual.body, false); c.glow.transform.localPosition = new Vector3(0, y + .7f, z); c.glow.type = LightType.Point; c.glow.range = 13; Game.I.wanted.cars.Add(c); return c;
        }

        public void Shot(bool mine) { if (mine) Game.I.wanted.Crime("Mama log pe goli chalayi", .3f, transform.position, 2); }
        public void Lost(Fighter f) => outs.Remove(f);
        /// <summary>The car is gone, and whoever was still in it.</summary>
        public void Lost(bool mine) { if (mine && crew > 0) Game.I.wanted.Crime("Mama log ko thoka", 1, transform.position, 3); crew = 0; siren.Stop(); red.enabled = blue.enabled = glow.enabled = false; }
        public void Aboard(Fighter f) { if (!outs.Remove(f)) return; crew++; Destroy(f.gameObject); }
        void OnDestroy() { foreach (var f in outs) if (f && !f.dead) f.car = null; }

        void Update()
        {
            var g = Game.I; if (!g.Playing || v.wreck) return; float dt = Time.deltaTime; bool chase = g.wanted.stars > 0; bool on = crew > 0 || Out > 0; bool blink = on && chase; float ph = Time.time * 3.4f % 1; red.enabled = blink && ph < .5f; if (blue != red) blue.enabled = blink && ph >= .5f; glow.enabled = blink; if (blink) { glow.color = ph < .5f || blue == red ? new Color(1, .12f, .1f) : new Color(.15f, .3f, 1); glow.intensity = (g.day.Night > .3f ? 22 : 7) * (blue == red && ph >= .5f ? .15f : 1); }
            if (blink != siren.isPlaying) { if (blink) siren.Play(); else siren.Stop(); }
            if (blink)
            {
                int active = 0; foreach (var q in g.wanted.cars) if (q && q.siren && q.siren.isPlaying) active++;
                float targetVol = (crew > 0 ? .28f : .08f) * Prefs.Effects / Mathf.Sqrt(Mathf.Max(1, active));
                siren.volume = Mathf.MoveTowards(siren.volume, targetVol, dt * .5f);
                bool inside = g.home.Shown, closed = g.player && g.player.vehicle && !g.player.vehicle.spec.showRider;
                sirenLow.cutoffFrequency = Mathf.Lerp(sirenLow.cutoffFrequency, inside ? 850f : closed ? 2400f : 14000f, dt * 6f);
                if ((transform.position - g.FocusPoint).sqrMagnitude < 35 * 35) g.sound?.Duck(.20f, .25f);
            }
            if (v.driven) { crew = 0; return; } if (crew <= 0) { if (v.ai) v.SetAI(false); return; } if (!v.ai) v.SetAI(true); Drive(g, chase, dt);
        }

        void Drive(Game g, bool chase, float dt)
        {
            var p = v.transform.position; var pl = g.player; var pp = pl.Pos; float fs = v.Speed, d = (pp - p).magnitude, half = v.model.bounds.extents.x; bool sight = d < 48 && !Physics.Linecast(p + Vector3.up * 1.1f, pp + Vector3.up * 1.1f, Layers.WorldMask);
            var goal = chase ? g.wanted.spotted || g.wanted.unseen < 3 ? pp : g.wanted.seenAt : p + v.transform.forward * 40; if ((sirenT -= dt) <= 0) { sirenT = .5f; g.traffic.PullOver(p, v.transform.forward); }
            // out of the player's sight a police car slips through the traffic; in sight it is as solid as everything else
            if ((ghostT -= dt) <= 0) { ghostT = .2f; if (!box) box = GetComponent<BoxCollider>(); bool unseen = d > 26 && !g.InView(p, 5); if (unseen != ghost && (unseen || !Touching(g, p, half))) { ghost = unseen; box.excludeLayers = ghost ? 1 << Layers.Vehicle : 0; } }
            if (!chase || d < best - 6 || d < 17) { best = d; lag = 0; } else { lag += dt; if (d > best + 25) best = d; }   // no nearer for a while: jammed
            if (lag > 9 && d > 32 && g.wanted.unseen < 6 && !g.InView(p, 5)) { lag = 0; best = 1e9f; alone = 1; }
            alone = alone >= 1 || d > 210 || jams >= 3 ? alone + dt : 0; if (alone > .5f && chase && !g.InView(p, 5) && g.wanted.Spot(48, 105, out var np, out var nr)) { alone = 0; jams = 0; v.rb.position = v.transform.position = np + Vector3.up * .05f; v.rb.rotation = v.transform.rotation = nr; v.rb.linearVelocity = nr * Vector3.forward * 7; v.rb.angularVelocity = Vector3.zero; path.Clear(); routeT = 0; back = still = 0; return; }
            // let the crew out near someone on foot or in a stopped car
            bool stopped = !pl.vehicle || pl.SpeedNow < 2.2f; if (chase && stopped && (d < 17 && (sight || d < 8) || d < 75 && lag > 5) && !g.home.Inside) { v.aiThrottle = 0; v.aiSteer = 0; v.aiBrake = true; if (Mathf.Abs(fs) < 1.2f && (outT -= dt) <= 0) { outT = .45f; Deploy(g); } return; }
            v.aiBrake = false; outT = .1f; if (!chase) { v.aiThrottle = fs > 5 ? 0 : .35f; }
            Vector2 tgt; bool ram = sight && pl.vehicle && d < 30; float want;
            if (ram) { var lead = pp + pl.vehicle.rb.linearVelocity * Mathf.Clamp(d / 22, 0, .9f); tgt = lead.XZ(); want = Mathf.Max(8, pl.SpeedNow + 6); }
            else
            {
                if ((routeT -= dt) <= 0) { routeT = 1.3f; g.roads.Route(p.XZ(), goal.XZ(), false, path); i = 1; } if (path.Count < 2) { v.aiThrottle = 0; return; }
                while (i < path.Count - 1 && (path[i] - p.XZ()).magnitude < 4.5f + fs * .4f) i++; tgt = path[i]; var pr = path[i - 1]; var sd = (tgt - pr).normalized; g.roads.Nearest(p.XZ(), false, out int e, out _); float room = e >= 0 ? Mathf.Max(0, g.world.edges[e].width / 2 - half - .25f) : 0, wish = Mathf.Min(1.4f, room); want = ghost && d > 45 ? 25 : 19;   // far behind and out of sight: make up the ground
                if (!ghost) foreach (var c in g.traffic.cars) { var q = v.transform.InverseTransformPoint(c.pos); if (q.z < 1 || q.z > 9 + fs * 1.1f || Mathf.Abs(q.x) > 2.4f) continue; wish = -Mathf.Min(2.4f, room); if (Mathf.Abs(q.x) < half + c.half + .15f && q.z < 8 + fs * .4f) want = Mathf.Min(want, Mathf.Max(4.5f, c.speed + 2)); }   // swing out around traffic
                side = Mathf.MoveTowards(side, wish, dt * 4); tgt += new Vector2(-sd.y, sd.x) * side; if ((tgt - p.XZ()).magnitude > 14 + fs) { float s = Mathf.Clamp(Vector2.Dot(p.XZ() - pr, sd) + 7 + fs * .5f, 0, (path[i] - pr).magnitude); tgt = pr + sd * s + new Vector2(-sd.y, sd.x) * side; }
            }
            var lp = v.transform.InverseTransformPoint(tgt.X0Z()); float ang = Mathf.Atan2(lp.x, lp.z) * Mathf.Rad2Deg; if (!ram) { float fast = ghost && d > 45 ? 25 : 19; want = Mathf.Min(want, Mathf.Lerp(fast, 4.2f, Mathf.InverseLerp(7, 58, Mathf.Abs(ang)))); if (i < path.Count - 1) { float turn = Vector2.Angle(path[i] - path[i - 1], path[i + 1] - path[i]), dist = (path[i] - p.XZ()).magnitude; want = Mathf.Min(want, Mathf.Lerp(fast, 5, Mathf.InverseLerp(15, 75, turn)) + dist * .32f); } if (!pl.vehicle && d < 45) want = Mathf.Min(want, 5 + d * .22f); }
            if (back > 0) { back -= dt; v.aiThrottle = -1; v.aiSteer = -Mathf.Sign(ang); return; } if (Mathf.Abs(fs) < .8f) { still += dt; if (still > 1.5f) { still = 0; back = 1.4f; jams++; side = -side; routeT = 0; } } else { still = Mathf.Max(0, still - dt); if (fs > 7) jams = 0; }
            v.aiSteer = Mathf.Clamp(ang / 22, -1, 1); v.aiThrottle = fs < want ? 1 : fs > want + 2 ? -.7f : 0;
        }

        bool Touching(Game g, Vector3 p, float half) { foreach (var c in g.traffic.cars) { var q = v.transform.InverseTransformPoint(c.pos); if (Mathf.Abs(q.x) < half + c.len && Mathf.Abs(q.z) < v.model.bounds.extents.z + c.len + .3f) return true; } return false; }
        void Deploy(Game g)
        {
            bool van = v.id == "PoliceVan"; int s = g.wanted.stars; string gun = van || s >= 4 ? Random.value < .5f ? "Rifle" : "Smg" : s >= 3 && Random.value < .4f ? "Shotgun" : "Pistol"; var at = v.ExitPoint(); crew--; var f = Fighter.Spawn(Side.Police, g.world.Person(Random.value < .55f ? "Police" : "Guard"), at, v.transform.rotation, gun, van ? 110 : 80); f.car = this; f.angry = true; outs.Add(f); g.combat.Sound(Synth.Door, at, .7f, 30);
        }
    }
}
