using System.Collections;
using System.Linq;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Films getting in, getting out, throwing a driver out, falls and driving, a picture every few frames, and measures what can be measured.</summary>
    public partial class AutoTest
    {
        Vector3 filmFrom, filmAt; bool filming; Transform filmOn; Vector3 filmOff;
        /// <summary>Walks a way in the world, wherever the filming camera looks.</summary>
        Vector3 head; void Steer() { if (head == Vector3.zero) return; var f = Vector3.ProjectOnPlane(Game.I.cam.transform.forward, Vector3.up).normalized; GameInput.BotMove = new Vector2(Vector3.Dot(head, Vector3.Cross(Vector3.up, f)), Vector3.Dot(head, f)); }
        void LateUpdate() { if (!filming) return; var c = Game.I.cam.transform; var at = filmOn ? filmOn.position : filmAt; c.position = at + filmFrom; c.LookAt(at + filmOff); }
        void Film(Vector3 at, Vector3 from, float up, float fov, Transform on = null) { Game.I.cam.enabled = false; Game.I.cam.cam.fieldOfView = fov; filming = true; filmAt = at; filmFrom = from; filmOn = on; filmOff = Vector3.up * up; }
        void Cut() { filming = false; Game.I.cam.enabled = true; Game.I.cam.Snap(); }
        IEnumerator Strip(string n, int frames, float gap) { for (int i = 0; i < frames; i++) { yield return Shot($"{n}_{i:00}"); yield return new WaitForSeconds(gap); } }
        void Clear2(Vector3 p, float r) { var g = Game.I; foreach (var c in g.traffic.cars.Where(c => (c.pos - p).magnitude < r).ToArray()) { g.traffic.cars.Remove(c); Destroy(c.gameObject); } foreach (var w in g.crowd.people.Where(w => (w.transform.position - p).magnitude < r).ToArray()) { g.crowd.people.Remove(w); Destroy(w.gameObject); } }

        /// <summary>Waits until the player has finished with a door or a vehicle.</summary>
        IEnumerator Done(float limit = 8) { yield return null; yield return null; for (float t = 0; t < limit && (Game.I.player.Handling || Game.I.home.Busy); t += Time.unscaledDeltaTime) yield return null; yield return null; }

        IEnumerator RealTest(string only)
        {
            var g = Game.I; bool H(string s) => only == "real" || only == "real_" + s; Shore.Stage = true; g.day.hour = 10; g.traffic.target = 0; g.crowd.target = 0; var (at, dir) = Open(30); Clear2(at, 80); g.car.transform.position = g.car.rb.position = new Vector3(700, .5f, 0); g.car.rb.isKinematic = true; g.auto.transform.position = g.auto.rb.position = new Vector3(710, .5f, 0); g.auto.rb.isKinematic = true; var street = at; var streetDir = dir; if (only is not ("real" or "real_stand" or "real_drive" or "real_door")) { var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.layer = Layers.World; floor.transform.localScale = new Vector3(400, 1, 400); floor.transform.position = new Vector3(-2500, -.5f, 0); floor.GetComponent<Renderer>().sharedMaterial = System.Array.Find(g.world.cells, c => c.groundMats is { Length: > 0 }).groundMats[0]; at = new Vector3(-2500, 0, 0); dir = Vector3.forward; g.traffic.enabled = false; } var right = Vector3.Cross(Vector3.up, dir);
            if (H("stand"))
            {   // a row of people, standing, walking, running
                var ids = Enumerable.Range(0, g.world.people.Length).Where(i => !g.world.people[i].Safe).Take(12).Append(g.world.player).ToArray(); var rigs = new System.Collections.Generic.List<HumanRig>(); g.player.Teleport(at - dir * 25); foreach (var (id, k) in ids.Select((x, k) => (x, k))) { var r = HumanRig.Create(g.world.people[id], transform); r.transform.SetPositionAndRotation(at + right * ((k % 7 - 3) * .95f) + dir * (k / 7 * 1.6f), Quaternion.LookRotation(-dir + right * .3f)); r.Stand(new[] { "Idle", "LookAround", "Talk", "Argue", "Call", "Ask", "Idle" }[k % 7]); rigs.Add(r); }
                Film(at, -dir * 5.2f + Vector3.up * 1.5f, .95f, 52); yield return new WaitForSeconds(1.2f); yield return Strip("R_stand", 3, .7f); foreach (var r in rigs) r.speed = 1.4f; yield return new WaitForSeconds(1); yield return Strip("R_walk", 3, .13f); foreach (var r in rigs) r.speed = 6; yield return new WaitForSeconds(1); yield return Strip("R_run", 3, .09f); foreach (var r in rigs) Destroy(r.gameObject);
            }
            foreach (var id in new[] { "Alto", "AutoRickshaw", "Vespa", "Fortuner" }) if (H("enter") || H(id))
            {
                g.traffic.target = 0; Clear2(at, 90);   // nobody may run into the parked car, or stop beside it
                var v = Vehicle.Spawn(id, at, Quaternion.LookRotation(dir)); v.visual.Number(3); yield return new WaitForSeconds(.6f); g.player.Teleport(at + right * 1.95f - dir * .9f + Vector3.up * .1f); g.player.Face(-right); g.cam.yaw = Quaternion.LookRotation(-right).eulerAngles.y; yield return new WaitForSeconds(.5f);
                Film(at, right * 5.2f + dir * 2.2f + Vector3.up * 1.7f, .75f, 45); GameInput.BotUse = true; float t = Time.time; StartCoroutine(Strip("R_in_" + id, 16, .13f)); float w = 0; while (!g.player.vehicle && w < 9) { w += Time.deltaTime; yield return null; } Check($"gets into the {id}", g.player.vehicle == v, $"{Time.time - t:0.0} s"); yield return new WaitForSeconds(1);
                GameInput.BotUse = true; t = Time.time; StartCoroutine(Strip("R_out_" + id, 14, .13f)); yield return new WaitForSeconds(.3f); w = 0; while (g.player.Handling && w < 8) { w += Time.deltaTime; yield return null; } Check($"gets out of the {id}", !g.player.vehicle && !g.player.Handling && g.player.Pos.y < .5f, $"{Time.time - t:0.0} s, {(g.player.Pos - v.transform.position).XZ().magnitude:0.0} m away"); yield return new WaitForSeconds(1); Cut(); Destroy(v.gameObject); yield return null;
            }
            if (H("jack")) g.traffic.enabled = false; if (H("jack")) foreach (var id in new[] { "Dzire", "AutoRickshaw" })
            {
                var c = TrafficCar.Create(id, g.traffic.transform); c.transform.position = c.pos = at + Vector3.up * .045f; c.transform.rotation = Quaternion.LookRotation(dir); g.traffic.cars.Add(c); yield return new WaitForSeconds(.6f); var o = c.transform; Vector3 cr = o.right, cf = o.forward, cp = o.position; g.player.Teleport(cp + cr * 1.9f - cf * .6f + Vector3.up * .1f); g.player.Face(-cr); yield return new WaitForSeconds(.3f); Say($"INFO prompt: {g.player.prompt}");
                Film(cp, cr * 5.4f - cf * 3.2f + Vector3.up * 1.9f, .7f, 48); GameInput.BotUse = true; float t = Time.time; StartCoroutine(Strip("R_jack_" + id, 26, .13f)); float w = 0; while (!g.player.vehicle && w < 11) { w += Time.deltaTime; yield return null; } Check($"driver thrown out of the {id}", g.player.vehicle, $"{Time.time - t:0.0} s, {g.crowd.people.Count} people"); yield return new WaitForSeconds(3.5f); var who = g.crowd.people.FirstOrDefault(); Check("the driver is on the feet again", who && !who.rig.Limp && !who.Flying, who ? $"{(who.transform.position - cp).magnitude:0.0} m away, down {who.down:0.0}" : "nobody"); if (g.player.vehicle) g.player.Exit(true); Cut(); Clear2(at, 200); foreach (var v in Vehicle.All.Where(v => !v.owned).ToArray()) Destroy(v.gameObject); yield return null;
            }
            if (H("fall"))
            {
                g.player.Teleport(at + Vector3.up * .1f); g.player.Face(dir); yield return new WaitForSeconds(.4f); Film(at, right * 5 + Vector3.up * 1.6f, .6f, 55, g.player.transform); g.player.Thrown(dir * 6 + Vector3.up * 2.4f, 5); float t = Time.time; StartCoroutine(Strip("R_fall", 20, .16f)); yield return new WaitForSeconds(.5f); float low = 9; while (g.player.stun > 0 && Time.time - t < 12) { low = Mathf.Min(low, g.player.rig.Hip.y); yield return null; } Check("falls and gets up", g.player.stun <= 0 && !g.player.rig.Limp && low > 0, $"{Time.time - t:0.0} s, hips never lower than {low:0.00} m"); yield return new WaitForSeconds(.6f); yield return Shot("R_fall_up");
                g.arms.Take(Gun.All[0]); var f = Fighter.Spawn(Side.Gang, g.world.Person("Gangster"), g.player.Pos + g.player.transform.forward * 1.25f, Quaternion.LookRotation(-g.player.transform.forward), "Fists", 60); Film(at, right * 3.6f + Vector3.up * 1.4f, .9f, 50, g.player.transform); GameInput.BotFire = true; StartCoroutine(Strip("R_punch", 18, .1f)); t = Time.time; while (f && !f.dead && Time.time - t < 9) { g.player.hp = 100; yield return null; } GameInput.BotFire = false; Check("a fist fight ends", f && f.dead, $"{Time.time - t:0.0} s"); yield return new WaitForSeconds(1.5f); yield return Shot("R_punch_end"); Cut();
                GameInput.BotMove = Vector2.up; GameInput.BotSprint = true; yield return new WaitForSeconds(1.2f); GameInput.BotJump = true; Film(at, right * 5 + Vector3.up * 1.3f, .9f, 50, g.player.transform); yield return Strip("R_jump", 9, .06f); GameInput.BotMove = Vector2.zero; GameInput.BotSprint = false; yield return new WaitForSeconds(1); Cut();
            }
            if (only is "real" or "real_door")
            {   // in through the front door, seen from the side, and out again
                var D = g.home.Door; var F = g.home.Facing; var R = Vector3.Cross(Vector3.up, F); g.player.Teleport(D + F * .7f + Vector3.up * .2f); g.player.Face(-F); g.cam.yaw = Quaternion.LookRotation(-F).eulerAngles.y; yield return new WaitForSeconds(.8f); Film(D, F * 3.6f + R * 2.4f + Vector3.up * 1.7f, 1.05f, 52); GameInput.BotUse = true; StartCoroutine(Strip("R_door", 14, .12f)); yield return Done(); yield return new WaitForSeconds(1.4f); Cut(); Check("in through the front door", g.home.AtHome, $"{g.player.Pos}"); yield return new WaitForSeconds(.5f); yield return Shot("R_door_in"); g.player.Teleport(g.home.Exit); yield return new WaitForSeconds(.4f); GameInput.BotUse = true; yield return Done(); yield return new WaitForSeconds(.5f); Check("out through it again", !g.home.Inside && g.player.Pos.y > -1); yield return Shot("R_door_out");
            }
            if (H("drive"))
            {
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cube); pad.layer = Layers.World; pad.transform.localScale = new Vector3(900, 1, 900); pad.transform.position = new Vector3(-2500, -.5f, 0); var o = new Vector3(-2500, .1f, -300);
                foreach (var id in new[] { "Alto", "Virtus", "Fortuner", "Taxi", "AutoRickshaw", "Truck", "PoliceCar" })
                {
                    g.player.Teleport(o + Vector3.right * 4); var v = Vehicle.Spawn(id, o, Quaternion.identity); yield return new WaitForSeconds(.5f); g.player.Board(v); g.cam.Retarget(); yield return new WaitForSeconds(1.5f); float y0 = v.transform.position.y; GameInput.BotMove = Vector2.up; float t = 0, t40 = 0, top = 0, nose = 0; while (t < 13) { t += Time.fixedDeltaTime; yield return new WaitForFixedUpdate(); if (t40 == 0 && v.Kmh > 40) t40 = t; top = Mathf.Max(top, v.Kmh); nose = Mathf.Min(nose, Mathf.DeltaAngle(0, v.transform.eulerAngles.x)); }
                    float before = v.Kmh; var p0 = v.transform.position; GameInput.BotMove = Vector2.down; t = 0; float dive = 0; while (v.Speed > .6f && t < 9) { t += Time.fixedDeltaTime; dive = Mathf.Max(dive, Mathf.DeltaAngle(0, v.transform.eulerAngles.x)); yield return new WaitForFixedUpdate(); } float stop = (v.transform.position - p0).magnitude, st = t; GameInput.BotMove = Vector2.zero;
                    // a bend with the throttle on, then the handbrake
                    v.rb.position = o; v.rb.rotation = Quaternion.identity; v.rb.linearVelocity = Vector3.forward * Mathf.Min(14, before / 3.6f * .8f); v.rb.angularVelocity = Vector3.zero; yield return new WaitForSeconds(.3f); GameInput.BotMove = new Vector2(1, .5f); t = 0; float roll = 0, g0 = 0, worst = 1, sq = 0; while (t < 4) { t += Time.fixedDeltaTime; var a = v.rb.angularVelocity.y * v.rb.linearVelocity.magnitude / 9.81f; if (t > 1) g0 = Mathf.Max(g0, a); roll = Mathf.Max(roll, Mathf.Abs(Mathf.DeltaAngle(0, v.transform.eulerAngles.z))); worst = Mathf.Min(worst, v.transform.up.y); sq = Mathf.Max(sq, v.Squeal); yield return new WaitForFixedUpdate(); if (id == "Alto" && Mathf.Abs(t - 2) < .01f) yield return Shot("R_bend"); }
                    v.rb.linearVelocity = v.transform.forward * Mathf.Min(15, before / 3.6f * .85f); yield return new WaitForSeconds(.2f); GameInput.BotMove = new Vector2(1, 0); GameInput.BotBrake = true; float yaw0 = v.transform.eulerAngles.y; yield return new WaitForSeconds(1.1f); float spun = Mathf.DeltaAngle(yaw0, v.transform.eulerAngles.y); if (id is "Alto" or "Virtus") yield return Shot("R_slide_" + id); GameInput.BotBrake = false; GameInput.BotMove = Vector2.zero; yield return new WaitForSeconds(1); worst = Mathf.Min(worst, v.transform.up.y);
                    Say($"DRIVE {id}: 0 to 40 in {t40:0.0} s, top {top:0} km/h, squat {-nose:0.0}, stops from {before:0} km/h in {stop:0} m and {st:0.0} s, dive {dive:0.0}, bend {g0:0.00} g with {roll:0.0} degrees roll, squeal {sq:0.00}, handbrake turns {spun:0}, rests at {y0:0.000}"); Check($"{id} stays on its wheels", worst > .8f, $"{worst:0.00}"); g.player.Exit(true); Destroy(v.gameObject); yield return null;
                }
                Destroy(pad);
            }
        }
    }
}
