using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Tests for the city itself: pictures of the places, crashes, weather, the gun shop and the hospital.</summary>
    public partial class AutoTest
    {
        IEnumerator Snap(string n, Vector3 eye, Vector3 at, float fov = 55, int settle = 3) { var g = Game.I; g.cam.enabled = false; var c = g.cam.cam; c.fieldOfView = fov; c.transform.position = eye; c.transform.LookAt(at); for (int i = 0; i < settle; i++) yield return null; yield return Shot(n); }
        IEnumerator Go(Vector3 p, Vector3 look) { var g = Game.I; g.cam.enabled = true; g.player.Teleport(p + Vector3.up * .2f); look.y = 0; g.player.Face(look.normalized); g.cam.yaw = Quaternion.LookRotation(look).eulerAngles.y; g.cam.pitch = 7; g.cam.Snap(); yield return null; }
        void Sky(float hour, int mode) { Game.I.day.hour = hour; Game.I.day.Skip(mode); }

        /// <summary>Frame times at fixed places, with and without parts of the picture. Not a pass or fail test.</summary>
        IEnumerator Bench()
        {
            var g = Game.I; g.balance = false; foreach (float hour in new[] { 11f, 21.5f })
            {
                Sky(hour, 1); g.player.Teleport(g.car.ExitPoint()); g.cam.Snap(); yield return new WaitForSeconds(5);
                foreach (var k in new[] { "on", "off", "on", "off" }) { CameraRig.cut = k == "on"; yield return new WaitForSeconds(.6f); rec = true; yield return new WaitForSeconds(3); Perf($"{hour:0} h, see-through {k} ({g.render.seeThrough})"); }
            }
            CameraRig.cut = true;
            // the same place from the driver's seat at night, leaving one thing out at a time
            g.player.Board(g.car); g.car.Unstick(); Sky(21.5f, 1); g.cam.Retarget(); yield return new WaitForSeconds(4);
            foreach (var k in new[] { "everything", "no street lamps", "no headlights", "no lights", "no people", "everything" })
            {
                bool Off(Light l) => l.type != LightType.Directional && (k == "no lights" || k == "no street lamps" && l.type == LightType.Point || k == "no headlights" && l.type == LightType.Spot); int lit = 0;
                IEnumerator Hush(float secs) { for (float t = 0; t < secs; t += Time.unscaledDeltaTime) { lit = 0; foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) { if (Off(l)) l.enabled = false; if (l.enabled) lit++; } g.crowd.gameObject.SetActive(k != "no people"); yield return null; } }
                yield return Hush(.6f); rec = true; yield return Hush(3); Perf($"at the wheel, night, {k} ({lit} lights)");
            }
            g.crowd.gameObject.SetActive(true);
        }

        IEnumerator Tour()
        {
            var g = Game.I; g.balance = false; Sky(10, 1); var (at, dir) = Open(30); var side = Vector3.Cross(Vector3.up, dir); yield return Go(at + side * 2, dir); yield return new WaitForSeconds(5); yield return Shot("t01_road"); g.cam.yaw += 180; g.cam.Snap(); yield return null; yield return Shot("t02_road_back");
            int n9 = 0; foreach (int e in g.roads.driveEdges.Where(e => g.world.edges[e].oneway && g.world.edges[e].width >= WorldData.Wide && g.roads.Length(e) > 18).OrderBy(e => (g.roads.P(g.world.edges[e].a).X0Z() - g.world.station.pos).magnitude).Where((e, i) => i % 5 == 0).Take(4)) { var ed9 = g.world.edges[e]; Vector2 a9 = g.roads.P(ed9.a), b9 = g.roads.P(ed9.b); yield return Go(Vector2.Lerp(a9, b9, .3f).X0Z(), (b9 - a9).X0Z().normalized); yield return new WaitForSeconds(9); yield return Shot($"t0{3 + n9++}m_main"); }
            g.player.Teleport(g.car.ExitPoint()); yield return new WaitForSeconds(1.5f); yield return Shot("t07h_home_lane"); g.player.Board(g.car); g.cam.Snap(); yield return new WaitForSeconds(1.5f); yield return Shot("t08h_in_car"); g.player.Exit(true);
            yield return Go(at + side * 2, dir); var van = Vehicle.Spawn("PoliceVan", at + dir * 9 - side * 1.6f, Quaternion.LookRotation(dir)); yield return new WaitForSeconds(.6f); yield return Snap("t03_van", at + dir * 1.5f + side * 2.2f + Vector3.up * 1.65f, at + dir * 9 - side * 1.2f + Vector3.up * 1.2f, 60); if (van) Destroy(van.gameObject);
            int gully = Enumerable.Range(0, g.world.edges.Length).Where(i => g.world.edges[i].width is > 3 and < 5 && !g.world.edges[i].foot && g.roads.Length(i) > 25 && g.world.nodes[g.world.edges[i].a].main).OrderBy(i => (g.roads.P(g.world.edges[i].a).X0Z() - g.home.Door).magnitude).First(); var ge = g.world.edges[gully]; Vector3 ga = g.roads.P(ge.a).X0Z(), gb = g.roads.P(ge.b).X0Z(); yield return Go(Vector3.Lerp(ga, gb, .25f), gb - ga); yield return new WaitForSeconds(4); yield return Shot("t04_gully");
            foreach (var (n, s) in new[] { ("t05_station", g.world.station), ("t06_shop", g.world.arms), ("t07_hospital", g.world.hospital) }) { var gate = s.At("Gate"); var f = s.Rot * Vector3.forward; yield return Go(gate + f * 1.5f, -f); yield return new WaitForSeconds(3); float back = n == "t07_hospital" ? 15 : n == "t05_station" ? 9 : 6; yield return Snap(n, gate + f * back + s.Rot * Vector3.right * back * .35f + Vector3.up * 2.2f, s.pos + Vector3.up * (n == "t07_hospital" ? 4.5f : 2.4f), 62); g.cam.enabled = true; }
            yield return Go(g.home.Door + g.home.Facing * 2, -g.home.Facing); yield return new WaitForSeconds(2); yield return Snap("t08_home", g.home.Door + g.home.Facing * 7 + Vector3.up * 1.9f + Vector3.Cross(Vector3.up, g.home.Facing) * 3, g.home.Door + Vector3.up * 2.6f, 62); g.cam.enabled = true;
            g.home.Go(2); yield return new WaitForSeconds(1); yield return Shot("t09_shop_in"); Vector3 dk = g.home.ShopMark("Desk"), dl = g.home.ShopMark("Dealer"), en = g.home.ShopMark("Enter"); yield return Snap("t10_counter", dk + (dk - dl).normalized * .7f + Vector3.up * 1.65f, dl + Vector3.up * 1.1f, 68); g.cam.enabled = true; g.home.Go(0);
            // the sea front
            g.cam.enabled = true; var pal = g.world.items.Where(i => WorldData.Kind(g.world.kitNames[i.asset]) == "SeaLamp").OrderBy(i => (i.pos - new Vector3(-300, 0, 0)).magnitude).First().pos; g.roads.Nearest(pal.XZ(), false, out int se, out var on); var out_ = (pal - on.X0Z()).XZ().X0Z().normalized; yield return Go(pal + out_ * .8f, out_); yield return new WaitForSeconds(3); yield return Shot("t11_sea"); var along = Vector3.Cross(Vector3.up, out_); yield return Snap("t12_promenade", pal - out_ * 1.5f + Vector3.up * 2, pal + along * 40 + out_ * 14 + Vector3.up * 1.2f, 62); foreach (var (h, n) in new[] { (17.6f, "t13_sunset"), (18.6f, "t14_dusk"), (19.4f, "t15_twilight"), (23f, "t16_night") }) { Sky(h, 1); yield return Snap(n, pal - out_ * 1.5f + Vector3.up * 2, pal + out_ * 40 + Vector3.up * 6 + along * 8, 66); } Sky(14, 2); yield return new WaitForSeconds(1); yield return Snap("t17_sea_rain", pal - out_ * 1.5f + Vector3.up * 2, pal + out_ * 40 + along * 20 + Vector3.up * 3, 66); g.cam.enabled = true;
            // the same street in all weathers
            yield return Go(at + side * 2, dir); yield return new WaitForSeconds(4); yield return Shot("t18_rain"); yield return Snap("t19_puddles", at + side * 1 + Vector3.up * 1.2f, at + dir * 9, 60); g.cam.enabled = true; foreach (var (h, m, n) in new[] { (7f, 1, "t20_morning"), (18f, 1, "t21_evening"), (21.5f, 1, "t22_night"), (21.5f, 2, "t23_night_rain") }) { Sky(h, m); g.cam.Snap(); yield return new WaitForSeconds(1.2f); yield return Shot(n); }
            Sky(10, 1); yield return Snap("t24_above", at + Vector3.up * 60 - dir * 70, at + dir * 40, 60); yield return Snap("t25_edge", new Vector3(0, 220, -900), new Vector3(0, 0, 0), 60); g.cam.enabled = true;
        }

        TrafficCar Put(string id, Vector3 at, Vector3 dir, float t = .5f)
        {   // stands in the lane until something happens to it
            var g = Game.I; g.roads.Nearest(at.XZ(), false, out int e, out _); var ed = g.world.edges[e]; bool fwd = Vector2.Dot(g.roads.P(ed.b) - g.roads.P(ed.a), dir.XZ()) > 0; var c = TrafficCar.Create(id, g.traffic.transform); c.lane = 0; c.Place(new Hop { from = fwd ? ed.a : ed.b, to = fwd ? ed.b : ed.a, edge = e }, t, g.traffic.rnd); c.speed = 0; c.halt = 60; g.traffic.cars.Add(c); return c;
        }
        void Clear() { var g = Game.I; if (g.player.vehicle) g.player.Exit(true); g.car.transform.position = g.car.rb.position = new Vector3(700, .5f, 0); g.car.rb.isKinematic = true; }
        void Empty() { var g = Game.I; g.balance = false; g.traffic.target = g.crowd.target = 0; foreach (var c in g.traffic.cars.ToArray()) { g.traffic.cars.Remove(c); Destroy(c.gameObject); } foreach (var w in g.crowd.people.ToArray()) { g.crowd.people.Remove(w); Destroy(w.gameObject); } foreach (var v in Vehicle.All.ToArray()) if (!v.owned && !v.driven) Destroy(v.gameObject); }

        IEnumerator Crashes()
        {
            var g = Game.I; Sky(11, 1); g.balance = false; var (at, dir) = Open(46); yield return Go(at, dir); yield return new WaitForSeconds(6);
            // a busy street: nobody inside anybody or anything
            int near = 0, touch = 0, pairs = 0, inCar = 0, inProp = 0, cars = 0, seen = 0; float worst = 0; for (float t = 0; t < 16; t += .25f)
            {
                yield return new WaitForSeconds(.25f); var P = g.crowd.people.Where(w => w.down <= 0 && !w.Flying && (w.transform.position - g.player.Pos).magnitude < 45).ToList(); near += P.Count; for (int i = 0; i < P.Count; i++) { for (int j = 0; j < i; j++) { float d = (P[i].transform.position - P[j].transform.position).XZ().magnitude; pairs++; if (d < .3f) touch++; } if (Solid.Out(P[i].transform.position, .23f, 1 << Layers.Vehicle, out _).magnitude > .12f) inCar++; if (Solid.Out(P[i].transform.position, .23f, 1 << Layers.Prop, out _).magnitude > .12f) inProp++; }
                var C = g.traffic.cars; for (int i = 0; i < C.Count; i++) for (int j = 0; j < i; j++) { if ((C[i].pos - C[j].pos).sqrMagnitude > 200 || C[i].Loose || C[j].Loose) continue; seen++; float d = Solid.Depth(C[i].pos.XZ(), Solid.Flat(C[i].Fwd), C[i].half, C[i].len, C[j].pos.XZ(), Solid.Flat(C[j].Fwd), C[j].half, C[j].len); worst = Mathf.Max(worst, d); if (d > .12f) cars++; }
            }
            Check("people keep apart", touch < near * .02f, $"{touch} close pairs, {near} people seen"); Check("people stay out of cars", inCar < near * .01f, $"{inCar} of {near}"); Check("people walk round carts", inProp < near * .02f, $"{inProp} of {near}"); Check("cars never overlap", cars == 0, $"{cars} of {seen} pairs, deepest {worst:0.00} m"); yield return Shot("c00_street");
            float moved = 0; var was = g.traffic.cars.ToDictionary(c => c, c => c.pos); yield return new WaitForSeconds(12); int still = 0, all = 0; foreach (var (c, p) in was) { if (!c || !c.isActiveAndEnabled || !g.traffic.cars.Contains(c)) continue; float d = (c.pos - p).magnitude; all++; moved += d; if (d < 2) still++; } Check("traffic still flows", still < all * .45f, $"{still} of {all} stood still for 12 s, {moved / Mathf.Max(1, all):0} m on average");
            // into a motorbike
            Empty(); yield return null; Sky(11, 1); int people = 0; IEnumerator Ram(string mine, string other, float speed, string shot, Action<TrafficCar, Vehicle> look)
            {
                Empty(); g.animals.enabled = false; foreach (var b in g.animals.ground) b.gameObject.SetActive(false); foreach (var q in FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude)) if (q.name.StartsWith("Loose_")) Destroy(q.gameObject);   /* a cow or a cart in the way would take the hit */ if (mine != "Alto") Clear(); yield return null; var c = Put(other, at, dir); yield return new WaitForSeconds(.2f); var v = mine == "Alto" ? g.car : Vehicle.Spawn(mine, at, Quaternion.LookRotation(dir)); v.Restore(); var run = c.pos - c.Fwd * 13; v.transform.SetPositionAndRotation(run + Vector3.up * .1f, Quaternion.LookRotation(c.Fwd)); v.rb.position = v.transform.position; v.rb.rotation = v.transform.rotation; if (g.player.vehicle) g.player.Exit(true); g.player.hp = 100; g.player.Board(v); g.cam.Snap(); yield return new WaitForSeconds(.4f); v.rb.linearVelocity = c.Fwd * speed; GameInput.BotMove = Vector2.up; float t = 0; int n0 = v.crashes, f0 = g.player.falls; while (v.crashes == n0 && g.player.falls == f0 && t < 3) { t += Time.deltaTime; yield return null; } GameInput.BotMove = Vector2.zero; GameInput.BotBrake = true; yield return new WaitForSeconds(.22f); Say($"INFO  {mine} into {other}: met {v.met} after {t:0.0} s, {(v.transform.position - run).magnitude:0.0} m on, the {other} was 13 m away, now {(c ? (c.transform.position - v.transform.position).magnitude : 0):0.0} m"); yield return Shot(shot + "a"); yield return new WaitForSeconds(1.2f); yield return Shot(shot + "b"); look(c, v); yield return new WaitForSeconds(2.6f); GameInput.BotBrake = false; people = g.crowd.people.Count; yield return Shot(shot + "c");
            }
            yield return Ram("Alto", "Motorbike", 12, "c01_bike", (c, v) => { var down = Vehicle.All.FirstOrDefault(x => x.fallen); Check("hit bike falls over", down && Mathf.Abs(down.transform.right.y) > .6f, down ? $"tilt {down.transform.right.y:0.00}" : "none"); Check("its rider is thrown off", g.crowd.people.Any(w => w.down > 0), g.crowd.people.Count.ToString()); });
            yield return Ram("Alto", "Taxi", 15, "c02_car", (c, v) => { Check("the car is dented", v.visual.Dented); Check("both take damage", v.hp < 96, $"mine {v.hp:0}"); var o = Vehicle.All.FirstOrDefault(x => x.id == "Taxi"); Check("the other car is wrecked too", o && o.visual.Dented || c.isActiveAndEnabled && c.Visual.Dented); }); Check("its driver gets out", people > 0, people.ToString());
            int falls = g.player.falls; yield return Ram("Motorbike", "Sonata", 13, "c03_me", (c, v) => { Check("a crash throws the player off the bike", g.player.falls > falls && !g.player.vehicle); Check("and the bike lies down", v.fallen); }); yield return new WaitForSeconds(1.5f); Check("the player gets up again", g.player.stun <= 0 && !g.player.down, $"hp {g.player.hp:0}");
            // two strangers
            Clear(); Empty(); yield return null; g.wanted.Clear(); g.player.hp = 100; var a = Put("Brezza", at, dir, .62f); yield return Go(a.pos - dir * 7 + Vector3.Cross(Vector3.up, dir) * -3.4f, dir); var b = Put("Motorbike", at, dir, .4f); b.speed = 13; b.halt = 0; b.panic = 5; var b2 = Put("Nano", at, dir, .28f); b2.speed = 12; b2.halt = 0; b2.panic = 5; float w0 = 0; while (a.crashes == 0 && w0 < 5) { if (b.isActiveAndEnabled) b.speed = Mathf.Max(b.speed, 9); w0 += Time.deltaTime; yield return null; } yield return new WaitForSeconds(.3f); yield return Shot("c04_traffic"); Check("traffic crashes into traffic", a.crashes > 0, $"{w0:0.0} s"); yield return new WaitForSeconds(2); yield return Shot("c05_after");
            // on foot in front of one
            Empty(); yield return null; g.player.hp = 100; var m = Put("Taxi", at, dir, .3f); yield return Go(m.pos + m.Fwd * 12, -dir); m.halt = 0; m.speed = 12; m.panic = 6; int k0 = g.player.falls; for (float t = 0; t < 3 && g.player.falls == k0; t += Time.deltaTime) { m.speed = Mathf.Max(m.speed, 9); yield return null; } yield return new WaitForSeconds(.35f); yield return Shot("c06_hit"); Check("a speeding car knocks the player down", g.player.falls > k0, $"hp {g.player.hp:0}"); yield return new WaitForSeconds(3); g.traffic.target = Traffic.Most; g.crowd.target = Crowd.Most;
        }

        IEnumerator City()
        {
            var g = Game.I; g.balance = false; Sky(12, 0); Check("clear at first", g.day.Rain == 0); Sky(12, 2); yield return new WaitForSeconds(1.5f); Check("rain falls", g.day.Rain > .9f && g.day.Wet > .9f); Check("rain is heard", g.sound.rain.isPlaying && g.sound.rain.volume > .1f, $"{g.sound.rain.volume:0.00}"); g.home.Go(true); yield return new WaitForSeconds(1.5f); Check("quieter indoors", g.sound.rain.volume < .2f, $"{g.sound.rain.volume:0.00}"); g.home.Go(false);
            Sky(12, 0); float wet = g.day.Forecast(6000); Check("the monsoon comes and goes", wet > 2000 && wet < 4200, $"rain for {wet / 60:0}% of the time"); Sky(12, 1);
            // the gun shop
            g.home.Go(false); yield return Go(g.home.ShopDoor + g.world.shop.facing * .4f, -g.world.shop.facing); yield return new WaitForSeconds(.6f); Check("the shop door can be used", g.player.prompt.Contains("Bhangaar"), g.player.prompt); GameInput.BotUse = true; yield return Done(); Check("inside the gun shop", g.home.InShop && Mathf.Abs(g.player.Pos.y - WorldData.RoomY) < 1.5f, $"y {g.player.Pos.y:0.0}");
            var desk = g.home.ShopMark("Desk"); float w = 0; while ((g.player.Pos - desk).XZ().magnitude > 1.2f && w < 8) { var d = desk - g.player.Pos; g.cam.yaw = Quaternion.LookRotation(d.XZ().X0Z()).eulerAngles.y; GameInput.BotMove = Vector2.up; w += Time.deltaTime; yield return null; } GameInput.BotMove = Vector2.zero; Check("the way to the counter is free", w < 8, $"{w:0.0} s, {(g.player.Pos - desk).XZ().magnitude:0.0} m"); yield return new WaitForSeconds(.4f); g.shop.open = true; yield return new WaitForSeconds(.3f); Check("the dealer sells", g.shop.open && g.shop.Near); yield return Shot("k01_shop"); g.save.money = 5000; Check("buy a pistol inside", g.shop.Buy(2)); g.shop.open = false; g.player.Teleport(g.home.ShopMark("Exit")); yield return new WaitForSeconds(.4f); Check("way out", g.player.prompt.Contains("outside"), g.player.prompt); GameInput.BotUse = true; yield return Done(); Check("back in the street", !g.home.Inside && Mathf.Abs(g.player.Pos.y) < 1, $"y {g.player.Pos.y:0.0}");
            // the hospital
            var h = g.world.hospital; g.player.Teleport(h.At("Desk") + Vector3.up * .1f); g.player.hp = 60; yield return new WaitForSeconds(.5f); Check("the hospital treats you", g.player.prompt.Contains("doctor"), g.player.prompt); GameInput.BotUse = true; yield return new WaitForSeconds(.3f); Check("healed", g.player.hp > 99); g.player.Hurt(500, Vector3.forward); yield return new WaitForSeconds(6); Check("wakes up at the hospital", !g.player.down && (g.player.Pos - h.At("Wake")).magnitude < 3, $"{(g.player.Pos - h.At("Wake")).magnitude:0.0} m"); yield return Shot("k02_hospital");
        }
    }
}
