using System.Collections;
using UnityEngine;

namespace GheeTown
{
    /// <summary>What the player does with doors and vehicles, step by step: walk up, take the handle, open, sit down, shut the door. Also pulling a driver out, and getting out again.</summary>
    public partial class Player
    {
        Coroutine job; float jobT; public bool Handling { get; private set; } CarDoorUse open; struct CarDoorUse { public Vehicle v; public int side; }
        /// <summary>Where the body is, also while it is ahead of the point it started from, or lying somewhere.</summary>
        public Vector3 Spot { get { if (vehicle || !rig || !(rig.Limp || rig.Acting)) return transform.position; var h = rig.Hip; return new Vector3(h.x, rig.Limp ? Mathf.Min(h.y, transform.position.y + .1f) : transform.position.y, h.z); } }
        void Begin(IEnumerator e) { if (job != null) StopCoroutine(job); Handling = true; job = StartCoroutine(Run(e)); }
        IEnumerator Run(IEnumerator e) { while (e.MoveNext()) yield return e.Current; Handling = false; job = null; }
        /// <summary>Breaks off whatever the hands are doing: something has hit us.</summary>
        void Drop() { if (job != null) StopCoroutine(job); job = null; Handling = false; if (open.v && !vehicle) open.v.visual.Door(open.side, false, .8f); open.v = null; }

        static bool Free(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * .5f, p + Vector3.up * 1.5f, .24f, Layers.WorldMask | 1 << Layers.Vehicle);
        /// <summary>The driver's side is the right one here. The other is used when a wall is in the way.</summary>
        static int SideOf(Vehicle v, float away, int not = 0) { var b = v.model.bounds; bool Ok(int s) => Free(v.transform.TransformPoint(new Vector3(s * (b.extents.x + away), .1f, Seat(v).z)).XZ().X0Z(v.transform.position.y)); return not != 1 && Ok(1) ? 1 : not != -1 && Ok(-1) ? -1 : 0; }
        /// <summary>Where the hips of the driver go, for the right-hand side.</summary>
        static Vector3 Seat(Vehicle v) { var b = v.model.bounds; if (v.visual.Doored) return DoorCut.Of(v.id).Seat(b.extents.x); if (v.spec.showRider) return v.spec.seat * v.model.scale; return new Vector3(b.extents.x - .45f, 1.25f, b.max.z - (v.id == "Jcb" ? 3.1f : v.id == "PoliceVan" ? 2.1f : 1.3f)); }

        /// <summary>Walks to a place next to the vehicle, round its corners if need be. Gives up after a while.</summary>
        IEnumerator WalkTo(Vehicle v, Vector3 goal, float limit = 3.2f)
        {
            float t = 0, idle = 0; var last = transform.position; while (t < limit)
            {
                var p = transform.position; idle = (p - last).XZ().magnitude < Time.deltaTime * .5f && t > .25f ? idle + Time.deltaTime : 0; last = p; if (idle > .4f) break; var to = (goal - p).XZ(); if (to.magnitude < .16f) break; float dt = Time.deltaTime; t += dt; var aim = goal; if (v)
                {
                    var e = v.model.bounds; Vector3 a = v.transform.InverseTransformPoint(p), g = v.transform.InverseTransformPoint(goal); float x = e.extents.x + .42f, z0 = e.min.z - .42f, z1 = e.max.z + .42f; bool round = Mathf.Abs(a.x) < x - .06f || Mathf.Sign(a.x) != Mathf.Sign(g.x);
                    if (round) { float front = Mathf.Abs(a.z - z1) + Mathf.Abs(g.z - z1), rear = Mathf.Abs(a.z - z0) + Mathf.Abs(g.z - z0), z = front < rear ? z1 : z0; bool past = front < rear ? a.z > z1 - .15f : a.z < z0 + .15f; aim = v.transform.TransformPoint(new Vector3(past ? Mathf.Sign(g.x) * (x + .1f) : Mathf.Sign(a.x) * (x + .1f), a.y, z + (front < rear ? .12f : -.12f))); }
                }
                var d = (aim - p).XZ().X0Z().normalized; float far = to.magnitude, want = far > 2.2f || aim != goal ? 4.2f : Mathf.Clamp(far * 3.2f, .9f, 2.4f); spd = Mathf.MoveTowards(spd, want, dt * 12); face = Vector3.Slerp(face, d, 1 - Mathf.Exp(-10 * dt)); transform.rotation = Quaternion.LookRotation(face); cc.Move((d * spd + Vector3.down * 3) * dt); rig.pose = Pose.Move; rig.speed = spd; Footfall(); yield return null;
            }
        }
        void Footfall() { if (rig.Steps == steps) return; steps = rig.Steps; au.pitch = Random.Range(.93f, 1.07f); au.PlayOneShot(Sounds.Step(transform.position), spd > 4.5f ? 1 : .62f); }

        /// <summary>Puts the player where a clip has to start so that it ends with the hips on the seat.</summary>
        void Lay(Vehicle v, string clip, float at, bool mirror, int side, Vector3 seat, Vector3 hipShare, out Vector3 pos, out Quaternion rot)
        {
            var h = rig.HipIn(clip, at, mirror, out float yaw); rot = Quaternion.Euler(0, v.transform.eulerAngles.y - yaw, 0); var s = v.transform.TransformPoint(new Vector3(seat.x * side + hipShare.x * side, 0, seat.z + hipShare.z)); var o = rot * h; pos = new Vector3(s.x - o.x, v.transform.position.y, s.z - o.z);
        }
        static float Ease(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        /// <summary>Opens the door and sits down at the wheel. thief: somebody is still sitting there.</summary>
        IEnumerator GetIn(Vehicle v, PersonModel who = null, Look? look = null, bool fights = false)
        {
            aiming = rig.aiming = false; if (v.spec.twoWheel) { var m = Mount(v, who, look, fights); while (m.MoveNext()) yield return m.Current; yield break; }
            int side = SideOf(v, .5f); if (side == 0) { if (who != null) Eject(v, who, look, fights, 1); Board(v); yield break; } bool mir = side > 0, doored = v.visual.Doored; var seat = Seat(v); if (v.id == "AutoRickshaw") seat.x = .02f; float half = v.model.bounds.extents.x, x0 = doored ? .12f : .37f, reach = doored ? Mathf.Clamp(half - seat.x + .02f - .64f, -.25f, .4f) : 0;   // the recorded car was wider: stand closer, then move over while sitting down
            var gap = new Vector3(reach, 0, 0); Lay(v, "EnterCar", .92f, mir, side, seat, gap, out var pos, out var rot); var h0 = rig.HipIn("EnterCar", x0, mir, out float y0); var stand = pos + rot * h0; stand.y = transform.position.y; var walk = WalkTo(v, stand); while (walk.MoveNext()) yield return walk.Current; if (!v || v.wreck) yield break;
            if ((transform.position - stand).XZ().magnitude > 1.1f)
            {   // something is in the way: try the other door, and if that cannot be reached either, get in from here
                int other = SideOf(v, .5f, side); if (other != 0) { side = other; mir = side > 0; Lay(v, "EnterCar", .92f, mir, side, seat, gap, out pos, out rot); stand = pos + rot * rig.HipIn("EnterCar", x0, mir, out y0); stand.y = transform.position.y; walk = WalkTo(v, stand, 2.4f); while (walk.MoveNext()) yield return walk.Current; if (!v || v.wreck) yield break; }
                if ((transform.position - stand).XZ().magnitude > 1.1f) { if ((transform.position - v.transform.position).XZ().magnitude > v.model.bounds.extents.z + 3) yield break; if (who != null) Eject(v, who, look, fights, side); Board(v); yield break; }
            }
            Lay(v, "EnterCar", .92f, mir, side, seat, gap, out pos, out rot); cc.enabled = false; spd = 0; rig.speed = 0; open.v = v; open.side = side; float x = x0;
            if (who != null)
            {   // open the door fully, get hold of the driver, heave
                if (doored) { rig.Shift(transform, pos, rot); rig.Play("EnterCar", 2.1f, x0, .31f, mir, true, .22f); while (rig.ActAt < .19f) yield return null; Sound("CarHandle", v, .5f); Sound("CarDoorOpen", v, .8f); v.visual.Door(side, true, .34f); while (!rig.ActDone) yield return null; while (v && v.visual.DoorOn(side) is { } dr && dr.Open < .92f) yield return null; }
                var w = Game.I.crowd.DropOff(who, v.transform.position, look); if (w) { w.scripted = true; w.col.enabled = false; w.idle = 0; var hv = w.rig.HipIn("PulledOut", .28f, !mir, out _); var sv = v.transform.TransformPoint(new Vector3(seat.x * side, 0, seat.z)); var ov = v.transform.rotation * hv; w.transform.SetPositionAndRotation(new Vector3(sv.x - ov.x, v.transform.position.y + seat.y - hv.y, sv.z - ov.z), v.transform.rotation); w.rig.Whole(); w.rig.Play("PulledOut", 1.05f, .28f, .6f, !mir, true, .01f); }
                // stand cleanly outside the open doorway, facing the seat
                var inward = -v.transform.right * side; var hp = rig.HipIn("PullOut", .34f, mir, out float yp); var at = v.transform.TransformPoint(new Vector3((half + .38f) * side, 0, seat.z - .02f)); var turn = Quaternion.LookRotation(inward) * Quaternion.Euler(0, mir ? 6 : -6, 0); var op = turn * hp; rig.Shift(transform, new Vector3(at.x - op.x, pos.y, at.z - op.z), turn); rig.Play("PullOut", 1.65f, .35f, .66f, mir, true, .24f);
                Grunt(who, .9f); while (rig.ActAt < .43f) yield return null; Sound("Cloth", v, .7f); while (w && !w.rig.ActDone && !rig.ActDone) yield return null;
                if (w)
                {
                    var out_ = v.transform.right * side;
                    var clearSpot = v.transform.TransformPoint(new Vector3((half + .62f) * side, 0, seat.z - .28f));
                    clearSpot.y = v.transform.position.y + .05f;
                    w.scripted = false; w.col.enabled = true; w.rig.Shift(w.transform, clearSpot, w.transform.rotation); w.rig.StopAct(.08f);
                    w.fights = fights; w.flee = 13; w.from = v.transform.position; w.Launch(out_ * 2.8f - v.transform.forward * 1.4f + Vector3.up * .45f);
                }
                Game.I.cam.Shake(.06f); while (rig.ActAt < .62f) yield return null; Lay(v, "EnterCar", .92f, mir, side, seat, gap, out pos, out rot); x = .37f; rig.Shift(transform, pos, rot); rig.Play("EnterCar", 2.05f, x, .92f, mir, true, .26f);
            }
            else { rig.Shift(transform, pos, rot); rig.Play("EnterCar", 1.85f, x0, .92f, mir, true, .2f); }
            // sit down: over to the real seat, which is lower than the recorded one
            var end = rig.HipIn("EnterCar", .92f, mir, out _); var from = v.transform.position; bool opened = who != null && doored, shut = false; while (!rig.ActDone)
            {
                if (!v || v.wreck || (v.transform.position - from).sqrMagnitude > .6f) { rig.transform.localPosition = Vector3.zero; rig.Settle(transform, transform.position.y); cc.enabled = true; if (v) v.visual.Door(side, false); open.v = null; yield break; }
                x = rig.ActAt; if (doored && !opened && x > .19f) { opened = true; Sound("CarHandle", v, .5f); Sound("CarDoorOpen", v, .8f); v.visual.Door(side, true, .45f); } if (doored && !shut && x > .77f) { shut = true; v.visual.Door(side, false, .26f); StartCoroutine(Later(.2f, () => { if (v) Sound(v.model.bounds.size.y > 2.3f ? "TruckDoorClose" : "CarDoorClose", v, .9f); })); }
                float k = Ease(.42f, .64f, x); var over = v.transform.TransformPoint(new Vector3(seat.x * side, seat.y, seat.z)) - (transform.position + transform.rotation * end); if (v.id == "AutoRickshaw") { } rig.transform.position = transform.position + new Vector3(over.x * k, over.y * k, over.z * k); if (!doored && !v.spec.showRider && x > .66f) break; if (v.spec.showRider && x > .7f) break; yield return null;
            }
            open.v = null; rig.transform.localPosition = Vector3.zero; rig.StopAct(.01f); Board(v, true);
        }
        IEnumerator Later(float t, System.Action a) { yield return new WaitForSeconds(t); a(); }
        void Sound(string set, Vehicle v, float vol) => Game.I.combat.Sound(Sounds.Any(set), v.transform.position + Vector3.up, vol, 32);
        static void Grunt(PersonModel m, float vol) => Game.I.combat.Sound(m.female ? Sounds.Any("ScreamWoman") : Sounds.Any("Grunt"), Game.I.player.transform.position + Vector3.up, vol, 40);
        void Eject(Vehicle v, PersonModel who, Look? look, bool fights, int side) { var at = v.ExitPoint(); Game.I.crowd.Throw(who, at, fights, (at - v.transform.position).normalized, look); }

        /// <summary>Two wheels: a leg over the saddle. Whoever sits there is shoved off first.</summary>
        IEnumerator Mount(Vehicle v, PersonModel who, Look? look, bool fights)
        {
            var me = v.transform.InverseTransformPoint(transform.position); int side = me.x >= 0 ? 1 : -1; var seat = Seat(v); var stand = v.transform.TransformPoint(new Vector3(side * .62f, 0, seat.z)); stand.y = transform.position.y; var walk = WalkTo(v, stand, 2.2f); while (walk.MoveNext()) yield return walk.Current; if (!v || v.wreck || (transform.position - stand).XZ().magnitude > 2) { if (v && who != null) Eject(v, who, look, fights, side); yield break; }
            cc.enabled = false; spd = 0; rig.speed = 0; if (who != null)
            {
                face = -v.transform.right * side; transform.rotation = Quaternion.LookRotation(face); rig.Play("Cross", 1.7f, .32f, .8f, side < 0, false, .12f); yield return new WaitForSeconds(.22f); var w = Game.I.crowd.DropOff(who, v.transform.TransformPoint(new Vector3(-side * .25f, 0, seat.z)), look); if (w) { w.idle = 0; w.fights = fights; w.flee = 13; w.from = transform.position; w.transform.rotation = v.transform.rotation; w.Launch(-v.transform.right * side * 3.4f + Vector3.up * .8f); } Game.I.combat.Sound(Sounds.Any("Punch"), v.transform.position + Vector3.up, .8f, 40); Grunt(who, .8f); yield return new WaitForSeconds(.3f);
            }
            var p0 = transform.position; var r0 = transform.rotation; rig.pose = v.spec.pose; rig.Sway(.5f); Sound("Cloth", v, .45f); for (float t = 0; t < 1; t += Time.deltaTime / .55f) { if (!v) yield break; float k = Mathf.SmoothStep(0, 1, t); var hip = v.transform.TransformPoint(seat) - Vector3.up * rig.HipHeight; rig.mount = Mathf.Sin(t * Mathf.PI) * side; transform.SetPositionAndRotation(Vector3.Lerp(p0, hip, k) + Vector3.up * (.16f * Mathf.Sin(t * Mathf.PI)), Quaternion.Slerp(r0, v.transform.rotation, Mathf.Clamp01(k * 1.6f))); yield return null; }
            rig.mount = 0; rig.pose = Pose.Move; Board(v, true); if (v) Sound("Hood", v, .25f);
        }

        /// <summary>Opens the door, steps out and shuts it. Moving on early leaves the door to fall shut by itself.</summary>
        IEnumerator GetOut(Vehicle v)
        {
            if (v.spec.twoWheel)
            {
                int s = Free(v.transform.TransformPoint(new Vector3(-.7f, .1f, 0))) ? -1 : 1; var seat2 = Seat(v); var hip = v.transform.TransformPoint(seat2) - Vector3.up * rig.HipHeight; Leave(v); cc.enabled = false; transform.SetPositionAndRotation(hip, v.transform.rotation); rig.pose = v.spec.pose; rig.Sway(.01f); yield return null; rig.pose = Pose.Move; rig.speed = 0; rig.Sway(.45f); Sound("Cloth", v, .45f);
                var goal = v.transform.TransformPoint(new Vector3(s * .68f, 0, seat2.z)); goal.y = v.transform.position.y + .02f; for (float t = 0; t < 1; t += Time.deltaTime / .45f) { rig.mount = Mathf.Sin(t * Mathf.PI) * s; transform.position = Vector3.Lerp(hip, goal, Mathf.SmoothStep(0, 1, t)) + Vector3.up * (.12f * Mathf.Sin(t * Mathf.PI)); yield return null; } rig.mount = 0; transform.position = goal; face = transform.forward; cc.enabled = true; vy = 0; yield break;
            }
            int side = SideOf(v, 1.1f); if (side == 0) { Exit(); yield break; } bool mir = side > 0, doored = v.visual.Doored; var seat = Seat(v); if (v.id == "AutoRickshaw") seat.x = .02f; float x0 = doored ? .1f : .3f; Leave(v); cc.enabled = false; open.v = v; open.side = side;
            var h = rig.HipIn("ExitCar", x0, mir, out _); var rot = Quaternion.Euler(0, v.transform.eulerAngles.y, 0); var s0 = v.transform.TransformPoint(new Vector3(seat.x * side, seat.y, seat.z)); var o = rot * h; transform.SetPositionAndRotation(new Vector3(s0.x - o.x, v.transform.position.y + .02f, s0.z - o.z), rot); rig.Play("ExitCar", 1.95f, x0, .8f, mir, true, .01f); float low = s0.y - (transform.position.y + h.y); bool opened = false, shut = false;
            while (!rig.ActDone)
            {
                float x = rig.ActAt; rig.transform.position = transform.position + Vector3.up * (low * (1 - Ease(.3f, .5f, x))); if (doored && !opened && x > .13f) { opened = true; Sound("CarHandle", v, .5f); Sound("CarDoorOpen", v, .8f); v.visual.Door(side, true, .4f); } if (doored && !shut && x > .68f) { shut = true; v.visual.Door(side, false, .28f); StartCoroutine(Later(.24f, () => { if (v) Sound("CarDoorClose", v, .9f); })); }
                if (x > .56f && (GameInput.Move.sqrMagnitude > .1f || GameInput.Aim || !doored)) break; yield return null;
            }
            rig.transform.localPosition = Vector3.zero; rig.Settle(transform, transform.position.y, .3f); face = transform.forward; cc.enabled = true; vy = 0; if (doored && !shut && v) { var vv = v; StartCoroutine(Later(.5f, () => { if (vv && !vv.driven) { vv.visual.Door(side, false, .4f); Sound("CarDoorClose", vv, .7f); } })); } open.v = null;
        }
        /// <summary>The wheel is let go: the vehicle is nobody's, and the body is back in the room.</summary>
        void Leave(Vehicle v) { Game.I.jobs.LeftVehicle(v); vehicle = null; v.SetDriver(false); vy = 0; rig.gameObject.SetActive(true); Game.I.cam.Retarget(); }

        // ---- on the ground
        bool rising; /// <summary>The body lies where it fell. The player stays with it, gets up when it has come to rest, and is back in control.</summary>
        void Lying(float dt)
        {
            candidate = null; prompt = ""; if (rig.Limp) { var h = rig.Hip; float g = Physics.Raycast(h + Vector3.up * .4f, Vector3.down, out var hit, 6, Layers.WorldMask) ? hit.point.y : transform.position.y; transform.position = new Vector3(h.x, g, h.z); float sd = !Game.I.home.Inside ? Shore.Dist(h.XZ(), out _, out _) : -9; if (sd > Shore.Rocks - .8f && h.y < Shore.Water(h, sd) + .18f) { var v = rig.LimpSpeed; bool dead = down; IntoWater(v); if (dead) drowned = true; return; } if (!down && rig.AtRest) { stun = Mathf.Max(.1f, rig.GetUp(transform)); rising = true; Game.I.combat.Sound(Sounds.Any("Cloth"), h, .5f, 20); } return; }
            if (rising && rig.ActDone) { rising = false; stun = 0; safe = 1.2f; rig.Settle(transform, transform.position.y, .35f); face = transform.forward; cc.enabled = true; vy = 0; spd = 0; }
        }

        // ---- the front door of a house or a shop
        /// <summary>Takes the handle, pushes the door open and goes through. then: what waits behind it.</summary>
        public void Through(Vector3 knob, Vector3 into, System.Action<float> swing, System.Action then) => Begin(Door(knob, into, swing, then));
        IEnumerator Door(Vector3 knob, Vector3 into, System.Action<float> swing, System.Action then)
        {
            into = into.XZ().X0Z().normalized; var rot = Quaternion.LookRotation(into); const float X0 = .2f; float k = rig.HipHeight / .92f; var hand = new Vector3(.36f, 0, .62f) * k; var root = (knob - rot * hand).XZ().X0Z(transform.position.y);
            var walk = WalkTo(null, root + rot * rig.HipIn("DoorIn", X0, false, out _).XZ().X0Z(), 1.6f); while (walk.MoveNext()) yield return walk.Current;
            root.y = transform.position.y; cc.enabled = false; spd = 0; rig.speed = 0; rig.Shift(transform, root, rot); rig.Play("DoorIn", 1.55f, X0, .70f, false, true, .22f);
            bool click = false, gone = false; float camYaw = rot.eulerAngles.y;
            while (!rig.ActDone)
            {
                float x = rig.ActAt;
                if (Game.I && Game.I.cam) Game.I.cam.yaw = Mathf.LerpAngle(Game.I.cam.yaw, camYaw, 1 - Mathf.Exp(-5.5f * Time.deltaTime));
                if (!click && x > .28f) { click = true; Game.I.combat.Sound(Sounds.Any("DoorOpen"), knob, .8f, 25); }
                swing?.Invoke(Ease(.30f, .52f, x));
                if (!gone && x > .58f) { gone = true; then(); }
                yield return null;
            }
            if (!gone) { swing?.Invoke(1f); then(); }
            // the room behind is somewhere else: from here on the fade has taken over
            while (Game.I.home.Busy) yield return null; rig.StopAct(.01f); rig.transform.localPosition = Vector3.zero; cc.enabled = true; vy = 0;
        }
    }
}
