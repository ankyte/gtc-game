using UnityEngine;

namespace GheeTown
{
    public partial class Player : MonoBehaviour
    {
        public Vehicle vehicle; public HumanRig rig; CharacterController cc; float vy, spd, airT; Vector3 stepDir; int steps; Vector3 face = Vector3.forward; AudioSource au; public bool aiming, down; public float hp = 100, hurtT = 99; public Vector3 hurtFrom; Vector3 shove, fly; public float stun; float safe; public int falls; public object candidate; public string prompt = "";
        public Vector3 Pos => vehicle ? vehicle.transform.position : Spot; public Vector3 Forward => vehicle ? vehicle.transform.forward : transform.forward; public float SpeedNow => vehicle ? vehicle.rb.linearVelocity.magnitude : spd;

        public static Player Create(Vector3 pos, Quaternion rot)
        {
            var g = new GameObject("Player") { layer = Layers.Player }; g.transform.SetPositionAndRotation(pos, rot); var p = g.AddComponent<Player>(); p.cc = g.AddComponent<CharacterController>(); p.cc.radius = .27f; p.cc.height = 1.72f; p.cc.center = new Vector3(0, .9f, 0); p.cc.stepOffset = .32f; p.cc.skinWidth = .04f;
            p.rig = HumanRig.Create(Game.I.world.people[Game.I.world.player], g.transform); p.au = g.AddComponent<AudioSource>(); p.au.volume = .5f; p.face = rot * Vector3.forward; return p;
        }

        public void Face(Vector3 dir) { face = dir; transform.rotation = Quaternion.LookRotation(dir); }
        public void Teleport(Vector3 p) { seekT = 0; if (vehicle) { vehicle.rb.position = p; vehicle.transform.position = p; return; } if (Handling) Drop(); if (Gliding) Fold(true); if (Swimming) { OutOfWater(); rig.Whole(); } if (rig.Limp || rig.Acting) { rig.Whole(); stun = 0; rising = false; } rig.transform.localPosition = Vector3.zero; rig.transform.localRotation = Quaternion.identity; cc.enabled = false; transform.position = p; cc.enabled = true; vy = 0; }

        public Vector3 Muzzle(Vector3 dir) => vehicle ? vehicle.transform.position + Vector3.up * Mathf.Min(1.15f, vehicle.model.bounds.max.y * .75f) + dir * (vehicle.model.bounds.extents.x + .35f) : rig.Gun != null ? rig.Muzzle : transform.position + Vector3.up * 1.4f + dir * .5f;
        /// <summary>Faces the way the camera looks, or aligns and steps in toward the nearest melee target.</summary>
        public void Turn()
        {
            var f = Vector3.ProjectOnPlane(Game.I.cam.transform.forward, Vector3.up).normalized; float b = 2.7f; bool found = false;
            foreach (var q in Fighter.All) { var d = q.transform.position - transform.position; d.y = 0; if (!q.dead && d.magnitude < b) { b = d.magnitude; f = d.normalized; found = true; } }
            if (!found) foreach (var w in Game.I.crowd.people) { if (w.Safe || w.outcold) continue; var d = w.transform.position - transform.position; d.y = 0; if (d.magnitude < b) { b = d.magnitude; f = d.normalized; found = true; } }
            Face(f);
            if (found && cc.enabled && b > 1.05f && b < 2.4f) { float step = Mathf.Min(b - .95f, .55f); cc.Move(f * step); }
        }

        /// <summary>Takes damage, armour first. In a closed car the body work has already taken its share.</summary>
        public void Hurt(float dmg, Vector3 dir)
        {
            var g = Game.I; if (down || !g.Playing || g.home.Shown || g.home.Busy) return; dmg *= Prefs.DamageShare; float a = Mathf.Min(g.save.armour, dmg * .7f); g.save.armour -= a; hp -= dmg - a; hurtT = 0; hurtFrom = -dir; if (!vehicle) { shove += dir.XZ().X0Z() * Mathf.Min(2.4f, dmg * .05f); if (hp > 0 && dmg > 10 && stun <= 0 && !Handling && !Afloat && !aiming && !rig.Acting && !rig.Limp) rig.Play(dmg > 24 ? "HitGut" : "HitLight", 1.3f, .08f, .78f, Random.value < .5f, false, .08f); } g.cam.Shake(Mathf.Clamp01(dmg / 60) * .3f); if (hp <= 0) { hp = 0; g.Wasted(); }
        }
        /// <summary>Mid-range blast reaction: radial stumble and flinch without full ragdoll.</summary>
        public void Stagger(Vector3 away, float strength)
        {
            if (down || stun > 0 || vehicle || Afloat || Handling) return;
            shove += away.XZ().X0Z().normalized * Mathf.Lerp(1.8f, 4.2f, strength);
            if (!rig.Acting && !rig.Limp) rig.Play(strength > .5f ? "HitGut" : "HitLight", 1.1f, .06f, .86f, false, false, .1f);
            Game.I.cam.Dip(.08f * strength);
        }
        /// <summary>Off the bike, or off the feet: through the air and flat on the road for a moment.</summary>
        public void Thrown(Vector3 vel, float dmg)
        {
            if (down || stun > 0 || safe > 0 || Swimming) return; if (Gliding) Fold(true); Drop(); var yaw = transform.rotation; if (vehicle) { var v = vehicle; var at = v.transform.TransformPoint(Seat(v)) + Vector3.up * .25f; bool shut = v.visual.Doored; if (shut) at = v.ExitPoint() + Vector3.up * .5f; yaw = v.transform.rotation; Exit(true); transform.SetPositionAndRotation(at - Vector3.up * (shut ? 0 : rig.HipHeight), yaw); } falls++; stun = 9; rising = false; spd = 0; aiming = rig.aiming = false; cc.enabled = false; rig.speed = 0; rig.GoLimp(vel, vel * .35f + Vector3.up * .4f); Game.I.combat.Sound(Sounds.Any("BodyHit"), transform.position, 1, 40); Hurt(dmg, vel.normalized);
        }
        /// <summary>Anything heavy that comes at speed knocks you over.</summary>
        void Mind(Game g, float dt)
        {
            safe -= dt; if (g.home.Shown || safe > 0) return; var p = transform.position; foreach (var c in g.traffic.cars) { if ((c.pos - p).sqrMagnitude > 90) continue; var v = c.Loose ? c.Body.linearVelocity : c.Fwd * c.speed; if (v.sqrMagnitude > 16 && c.Reach(p) < .42f && Vector3.Dot(v, p - c.transform.position) > 0) { Thrown(v * .6f + Vector3.up * 2.4f, Mathf.Min(55, v.magnitude * 3.2f)); return; } }
            foreach (var q in Vehicle.All) { var v = q.rb.linearVelocity; if (v.sqrMagnitude < 16 || (q.transform.position - p).sqrMagnitude > 90 || Vector3.Dot(v, p - q.transform.position) < 0) continue; var l = q.transform.InverseTransformPoint(p); var b = q.model.bounds.extents; if (Mathf.Max(Mathf.Abs(l.x) - b.x, Mathf.Abs(l.z) - b.z) < .45f) { Thrown(v * .6f + Vector3.up * 2.4f, Mathf.Min(55, v.magnitude * 3.2f)); return; } }
        }
        public void Fall() { Drop(); if (Gliding) Fold(true); if (Swimming) { down = true; stun = 0; drowned = true; return; } stun = 0; rising = false; down = true; if (vehicle) { var v = vehicle; Exit(true); if (v.wreck) rig.gameObject.SetActive(true); } var was = face.normalized * spd; spd = 0; aiming = rig.aiming = false; rig.speed = 0; if (!Game.I.wanted.busted) { cc.enabled = false; Unpack(); rig.GoLimp(was * .8f - hurtFrom * 1.6f, -hurtFrom * 1.2f, Random.value < .5f ? Skeleton.Chest : Skeleton.Head); } }
        bool drowned; public void Rise() { drowned = false; OutOfWater(); rig.Whole(); cc.enabled = true; down = false; stun = 0; rising = false; hp = 100; hurtT = 99; shove = Vector3.zero; rig.transform.localRotation = Quaternion.identity; rig.transform.localPosition = Vector3.zero; }

        void Update()
        {
            var g = Game.I; float dt = Time.deltaTime; au.volume = .5f * Prefs.Effects; hurtT += dt; if (hp > 0 && hurtT > 7 && hp < 50) hp = Mathf.Min(50, hp + 6 * dt); if (down && drowned) { candidate = null; prompt = ""; transform.position += Vector3.down * (.22f * dt); return; } if (down) { candidate = null; prompt = ""; rig.pose = Pose.Move; rig.speed = 0; if (rig.Limp) Lying(dt); else if (cc.enabled) cc.Move(Vector3.down * 4 * dt); return; }
            if (stun > 0) { stun -= dt; Lying(dt); if (stun <= 0 && (rig.Limp || rising)) stun = .1f; return; }
            if (Swimming) { Swim(g, dt); return; } if (Gliding) { Glide(g, dt); return; } Drip(dt); if (Handling) { candidate = null; prompt = ""; return; } if (!vehicle && !cc.enabled) cc.enabled = true;
            if (!vehicle) { Mind(g, dt); if (stun > 0) return; if (!rig.Acting && rig.transform.localPosition != Vector3.zero) { rig.transform.localRotation = Quaternion.Slerp(rig.transform.localRotation, Quaternion.identity, dt * 7); rig.transform.localPosition = Vector3.MoveTowards(rig.transform.localPosition, Vector3.zero, dt * 1.6f); if (rig.transform.localPosition == Vector3.zero) rig.transform.localRotation = Quaternion.identity; } }
            bool use = g.Playing && GameInput.Use; if (use || (seekT -= dt) <= 0) { seekT = .1f; FindCandidate(); }   // ten looks round in a second are enough, and one more when the key goes down
            if (use) { if (vehicle) { var vv = vehicle.rb.linearVelocity; if (vv.magnitude < 3.2f) Begin(GetOut(vehicle)); else { var side = vehicle.transform.right * (Free(vehicle.transform.TransformPoint(new Vector3(vehicle.model.bounds.extents.x + .7f, .1f, 0))) ? 1 : -1); float quick = vv.magnitude; if (vehicle.visual.Doored) { Sound("CarDoorOpen", vehicle, .8f); } Thrown(vv * .85f + side * 2.6f + Vector3.up * .6f, Mathf.Max(0, quick - 5) * 2.4f); } } else if (candidate != null) Enter(); }
            if (Handling || stun > 0 || down) return;
            if (vehicle) { transform.position = vehicle.transform.position; return; }
            var inp = g.Playing && !g.home.Busy ? GameInput.Move : Vector2.zero; var cam = g.cam.transform; var f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized; var r = Vector3.Cross(Vector3.up, f); var want = f * inp.y + r * inp.x; float mag = Mathf.Clamp01(want.magnitude);
            // the paces of the recordings: a walk, a run, and after a moment a sprint. Speed and direction have weight: both take a little time to change
            bool fast = GameInput.Sprint && !aiming; sprintT = fast && mag > .1f ? sprintT + dt : 0; float target = mag * (aiming ? 1.45f : fast ? sprintT > 1.3f ? 5.3f : 4.1f : 1.55f); var faceWas = face; if (aiming) { if (mag > .1f) stepDir = Vector3.Slerp(stepDir == Vector3.zero ? want.normalized : stepDir, want.normalized, 1 - Mathf.Exp(-12 * dt)); } else stepDir = Vector3.zero;
            string doing = rig.Act; if (doing != null && (HumanRig.Carries(doing) || doing == "Land")) { Carried(g, doing, want, mag, dt); return; }
            bool ground = cc.isGrounded, back = mag > .1f && Vector3.Angle(want, face) > 128; if (ground && rig.Hero && !aiming && spd > 3.5f && (mag < .1f || back) && doing == null && airT <= 0) { bool turn = back && fast; if (turn || mag < .1f) { rig.Play(turn ? "Turn180" : "RunStop", turn ? 1.12f : 1.1f, 0, turn ? 1 : .8f, rig.Phase < .5f, true, .12f); slip = spd; turned = turn; if (turn) au.PlayOneShot(Sounds.Any("Cloth"), .3f); Carried(g, rig.Act, want, mag, dt); return; } }
            spd = Mathf.MoveTowards(spd, target, dt * (!ground ? 2.5f : target > spd ? spd < 1.5f ? 5.5f : 5 : spd > 2 ? 7.5f : 5)); if (aiming) face = Vector3.Slerp(face, Quaternion.Euler(0, g.cam.yaw, 0) * Vector3.forward, 1 - Mathf.Exp(-16 * dt)); else if (mag > .1f) { float yaw = Quaternion.LookRotation(face).eulerAngles.y; yaw = Mathf.SmoothDampAngle(yaw, Quaternion.LookRotation(want).eulerAngles.y, ref yawV, ground ? spd > 3 ? .17f : .12f : .4f, 620, dt); face = Quaternion.Euler(0, yaw, 0) * Vector3.forward; } else yawV = 0; face.y = 0; if (face.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(face); if (dt > 0) rig.bank = Mathf.Lerp(rig.bank, aiming ? 0 : Mathf.Clamp(Vector3.SignedAngle(faceWas, face, Vector3.up) / dt * spd * .013f, -14, 14), 1 - Mathf.Exp(-7 * dt));
            if (cc.isGrounded)
            {
                if (airT > .28f) { Landed(g); if (rig.Act is "Land" or "Roll") { airT = 0; vy = -3; return; } } airT = 0; if (vy < 0) vy = -3;
                if (g.Playing && GameInput.Jump) { fast_ = spd > 3; vy = 4.7f; if (fast_) rig.Play("Leap", .98f, .07f, .84f, rig.Phase < .5f, false, .1f); else rig.Play("Jump", 1.3f, .34f, .84f, false, false, .09f); au.PlayOneShot(Sounds.Any("Cloth"), .35f); }
            }
            else
            {
                airT += dt; float high = airT > .3f ? Clearance() : 0; bool dropping = high > 7 && !g.home.Inside; vy -= (Packed && dropping ? 9.8f : 13) * dt; if (Packed) vy *= 1 - .0045f * Mathf.Abs(vy) * dt;
                if (Packed && !g.home.Inside && high > 3.5f)
                {   // free fall, on the stomach, arms out: the keys steer, and the parachute is one press away
                    prompt = $"{GameInput.Name(Act.Accept)}   Open the parachute"; if (dropping && airT > .55f && rig.Act != "Skydive") rig.Play("Skydive", 1, 0, 1e9f, false, false, .6f); if (mag > .1f && airT > .5f) spd = Mathf.MoveTowards(spd, 7, dt * 4); if (g.Playing && airT > .3f && (GameInput.Accept || GameInput.Jump)) { OpenChute(); return; }
                }
                else if (dropping) { if (!rig.Acting || rig.Act is not ("FallIdle" or "Leap" or "Jump")) rig.Play("FallIdle", 1, 0, 1e9f, false, false, .3f); } else if (rig.Act is "FallIdle" or "Skydive" && high < 2) rig.StopAct(.15f);
                float sd = !g.home.Inside ? Shore.Dist(transform.position.XZ(), out _, out _) : -9; if (sd > Shore.Rocks - .8f && transform.position.y < Shore.Water(transform.position, sd) + .18f) { IntoWater(face * spd + Vector3.up * vy); return; } if (vy < -11.5f && high < 2.5f && airT > .3f) { Thrown(face * spd + Vector3.up * vy, (-vy - 9) * 7); return; }
            }
            var before = transform.position; shove = Vector3.MoveTowards(shove, Vector3.zero, dt * 9); cc.Move(((stepDir != Vector3.zero ? stepDir : face.normalized) * spd + shove + Vector3.up * vy) * dt); float moved = Vector3.Distance(before.XZ(), transform.position.XZ()) / Mathf.Max(dt, 1e-4f); if (spd > 1 && moved < spd * .4f) spd = Mathf.Lerp(spd, moved, .5f);
            rig.heading = stepDir != Vector3.zero ? Vector3.SignedAngle(face, stepDir, Vector3.up) : 0; rig.feet = cc.isGrounded || airT < .12f; rig.speed = stepDir != Vector3.zero && Vector3.Dot(stepDir, face) < -.3f ? -spd : spd; rig.pose = airT > .2f && !rig.Acting ? Pose.Air : Pose.Move; rig.carrying = false; if (cc.isGrounded) { if (rig.Steps != steps) { steps = rig.Steps; au.pitch = Random.Range(.93f, 1.07f); au.PlayOneShot(Sounds.Step(transform.position), spd > 4.5f ? 1 : .62f); } }
            if (!g.home.Inside && !Afloat && transform.position.y < -8) Teleport(new Vector3(transform.position.x, 1, transform.position.z));
        }

        bool fast_, turned; float sprintT, yawV, slip;
        /// <summary>A recording moves the body over the ground: braking out of a run, turning on the spot at full speed, rolling off after a fall, or taking the shock with the knees.</summary>
        void Carried(Game g, string what, Vector3 want, float mag, float dt)
        {
            rig.pose = Pose.Move; rig.speed = 0; rig.bank = Mathf.Lerp(rig.bank, 0, dt * 8); rig.feet = false; slip *= Mathf.Exp(-9 * dt); var go = transform.rotation * rig.Went; var step = go.normalized * Mathf.Max(go.magnitude, what == "RunStop" ? slip * dt * .6f : 0); vy = cc.isGrounded ? -3 : vy - 13 * dt; airT = cc.isGrounded ? 0 : airT + dt; cc.Move(step + Vector3.up * vy * dt); float x = rig.ActAt;
            if (airT > .25f) { spd = slip; rig.StopAct(.2f); return; } bool go_on = mag > .1f;
            if (rig.ActDone && turned) { turned = false; face = -transform.forward; var p = transform.position; rig.Shift(transform, p, Quaternion.LookRotation(face)); rig.StopAct(.16f); spd = go_on ? 3.6f : 1; yawV = 0; steps = rig.Steps; }
            else if (rig.ActDone || !turned && go_on && x > (what == "RunStop" ? .3f : what == "Roll" ? .74f : .5f)) { rig.StopAct(rig.ActDone ? .35f : .24f); spd = go_on ? what == "Roll" ? 2.6f : 1.2f : 0; }
            if (what == "RunStop" && stepped != 1 && x > .18f || what == "Turn180" && stepped != 2 && x > .27f) { stepped = what == "RunStop" ? 1 : 2; au.pitch = .9f; au.PlayOneShot(Sounds.Step(transform.position), 1); } if (x < .1f) stepped = 0;
        }
        int stepped;
        /// <summary>Feet down: the knees give, and it is heard.</summary>
        void Landed(Game g)
        {
            float hard = Mathf.InverseLerp(-3, -10, vy); au.PlayOneShot(Sounds.Step(transform.position), 1); if (hard > .3f) au.PlayOneShot(Sounds.Any("Cloth"), .4f); g.cam.Dip(.05f + hard * .16f); slip = 0; turned = false;
            if (rig.Hero && vy < -7.6f) { bool roll = spd > 2.4f; rig.Play(roll ? "Roll" : "Land", roll ? 1.35f : 1.25f, roll ? .07f : .24f, roll ? .86f : .95f, false, true, .1f); if (!roll) spd = 0; Sound3("BodyFall", roll ? .3f : .15f); return; }
            if (rig.Act is "Leap" or "Jump" or "JumpRun" or "FallIdle" or "Skydive") rig.StopAct(.15f); if (!fast_) spd *= .6f;
        }

        void OnControllerColliderHit(ControllerColliderHit h) { var rb = h.rigidbody; if (rb && !rb.isKinematic && h.moveDirection.y > -.3f) rb.AddForceAtPosition(h.moveDirection * Mathf.Min(rb.mass * 1.6f, 130), h.point, ForceMode.Force); }

        float seekT; static readonly Collider[] about = new Collider[32];
        void FindCandidate()
        {
            candidate = null; prompt = ""; if (vehicle || !Game.I.Playing) return; if (Game.I.home.Use(transform.position) is var (text, act)) { candidate = act; prompt = "E   " + text; return; } if (Game.I.home.Inside) return; if (Game.I.roofs && Game.I.roofs.Use(this) is var (rt, ra)) { candidate = ra; prompt = "E   " + rt; return; } if (Game.I.places.Use(transform.position, true) is var (s0, a0)) { candidate = a0; prompt = "E   " + s0; return; } float best = 1e9f; var p = transform.position; string nm = "";
            foreach (var v in Vehicle.All) { if (v.wreck || v.Crewed) continue; if ((v.transform.position - p).sqrMagnitude > 170) continue; float d = (v.Box.ClosestPoint(p + Vector3.up * .8f) - p - Vector3.up * .8f).magnitude; if (d < 1.9f && d < best) { best = d; candidate = v; nm = v.model.label; } }
            int found = Physics.OverlapSphereNonAlloc(p + Vector3.up * .8f, 1.7f, about, 1 << Layers.Prop); for (int i = 0; i < found; i++) if (about[i] is var c && c.TryGetComponent<PropRef>(out var r) && r.kind == PropKind.Vehicle) { float d = (c.ClosestPoint(p + Vector3.up * .8f) - p - Vector3.up * .8f).magnitude; if (d < best) { best = d; candidate = r; nm = Game.I.world.Vehicle(r.asset).label; } }
            foreach (var c in Game.I.traffic.cars)
            {   // anything on the road: a hand up stops it, then the door is yours
                var to = c.transform.position - p; if (c.runner || to.sqrMagnitude > 110) continue; float d = Mathf.Max(0, c.Reach(p)); bool still = c.speed < 1.2f && !c.Loose; if (still ? d > 1.6f || d >= best : d > 5.5f || candidate != null || c.halt > 0) continue; if (still) best = d; candidate = c; nm = Game.I.world.Vehicle(c.id).label;
            }
            if (candidate == null && AtShore() is var (sh, sa)) { candidate = sa; prompt = "E   " + sh; return; }
            if (candidate is TrafficCar tc) { prompt = tc.speed < 1.2f ? GetIn("the", nm) : "Press E to stop the " + nm.ToLower(); return; }
            if (candidate == null && Game.I.places.Use(p, false) is var (say, does)) { candidate = does; prompt = "E   " + say; return; }
            if (candidate is Vehicle { owned: true } mine) prompt = GetIn("your", mine.model.label); else if (candidate != null) prompt = GetIn("the", nm);
        }

        /// <summary>What kind of vehicle it is, never the make.</summary>
        static string GetIn(string whose, string what) => $"Press E to get {(what is "Bike" or "Scooter" ? "on" : "into")} {whose} {what.ToLower()}";
        void Enter() { if (candidate is System.Action act) { act(); return; } if (candidate is TrafficCar c) { if (c.speed < 1.2f) Jack(c); else { c.halt = 5; c.Honk(); Game.I.hud.Toast($"“{Slang.Pick(Slang.Halt)}”"); } return; } var v = candidate as Vehicle; if (candidate is PropRef r) { v = Game.I.Promote(r); if (v) Game.I.wanted.Crime("Gaadi chori", .15f, transform.position); } if (v) Begin(GetIn(v)); }
        /// <summary>Pulls the driver out of a car in traffic and takes the wheel.</summary>
        public void Jack(TrafficCar c)
        {
            var g = Game.I; string id = c.id; var at = c.transform.position; var rot = c.transform.rotation; var who = c.DriverModel; var v = g.traffic.Take(c); if (!v) return; var look = c.RiderLook; bool fights = !who.Safe && who.moves && Random.value < .12f; v.rb.linearVelocity = Vector3.zero; if (c.second) { var side = v.ExitPoint(); g.crowd.Throw(c.second.Model, side + v.transform.forward * -1.2f, false, (side - at).normalized, c.second.Looks); }
            if (v.id is "Bus" or "Truck" or "Jcb" or "PoliceVan") { Eject(v, who, look, fights, 1); Begin(GetIn(v)); } else Begin(GetIn(v, who, look, fights)); g.wanted.Crime("Gaadi chori", .55f, at); g.hud.Toast(fights ? $"“{Slang.Pick(Slang.Fight)}”" : $"Ab ye {v.model.label.ToLower()} apun ki");
        }
        public void Board(Vehicle v, bool calm = false)
        {
            if (Handling && !calm) Drop(); if (rig.Limp || rig.Acting) { rig.Whole(); rising = false; }
            if (v.id.StartsWith("Police")) Game.I.wanted.Crime("Mama ki gaadi uda li", 2, v.transform.position, 2);
            stun = 0; rig.transform.localPosition = Vector3.zero; rig.transform.localRotation = Quaternion.identity; vehicle = v; v.SetDriver(true); rig.gameObject.SetActive(false); cc.enabled = false; spd = 0; rig.bank = 0; v.rb.WakeUp(); if (!calm) Sound(v.visual.Doored ? "CarDoorClose" : "Hood", v, .7f); Game.I.cam.Retarget(calm);
        }
        public void Exit(bool thrown = false)
        {
            var v = vehicle; if (!v) return; Game.I.jobs.LeftVehicle(v); vehicle = null; var p = v.ExitPoint(); v.SetDriver(false); transform.position = p; face = Vector3.ProjectOnPlane(v.transform.forward, Vector3.up).normalized; cc.enabled = true; vy = 0; rig.gameObject.SetActive(true); if (!thrown) Sound(v.visual.Doored ? "CarDoorClose" : "Hood", v, .7f); Game.I.cam.Retarget();
        }
    }

    [DefaultExecutionOrder(100)]
    public class CameraRig : MonoBehaviour
    {
        public static bool cut = true; public static Vector3 seen; public static float reach; public Camera cam; public float yaw, pitch = 14; float dist = 4, idle, shake; int view; Vector3 focus; bool snap = true, homely; float lift; readonly RaycastHit[] hits = new RaycastHit[16]; float titleT;
        public static CameraRig Create()
        {
            var g = new GameObject("MainCamera") { tag = "MainCamera" }; var c = g.AddComponent<CameraRig>(); c.cam = g.AddComponent<Camera>(); c.cam.nearClipPlane = .18f; c.cam.farClipPlane = 3800; c.cam.fieldOfView = 62; g.AddComponent<AudioListener>(); return c;
        }
        public void Retarget(bool soft = false) { idle = 5; var p = Game.I.player; if (!p.vehicle) return; if (soft) swing = p.vehicle.transform.eulerAngles.y; else yaw = p.vehicle.transform.eulerAngles.y; }
        float? swing; float wantS = 4, dip, dipV, bob, sway, fovPunch; Vector3 lastVel, imp, impV; public void Dip(float a) => dipV -= a * 9;
        public void Impulse(Vector3 worldDir, float strength) { strength = Mathf.Clamp01(strength); if (strength <= .02f) return; impV += worldDir * (strength * 3.2f); dipV -= strength * 2.2f; fovPunch = Mathf.Min(4.5f, fovPunch + strength * 3.8f); }
        public void Snap() { snap = true; shotT = -1; } float kick; bool aim; public void Kick(float a) { kick += a; yaw += Random.Range(-.3f, .3f) * a; }
        /// <summary>Tilt of the view, for the arms that follow it.</summary>
        public float AimPitch => Mathf.DeltaAngle(0, transform.eulerAngles.x);
        /// <summary>Where a shot starts and goes: along the middle of the screen, from level with the player so that nothing behind them is hit.</summary>
        public (Vector3 from, Vector3 dir) Sight() { var p = Game.I.player; var f = transform.forward; float ahead = Mathf.Max(0, Vector3.Dot(p.Pos + Vector3.up * 1.4f - transform.position, f)) + (p.vehicle ? .4f : .25f); return (transform.position + f * ahead, f); } public void Shake(float a) => shake = Mathf.Min(.5f, shake + a);

        /// <summary>How far back the camera can go before a wall, or a vehicle other than ours.</summary>
        float Clear(Vector3 start, Vector3 to, Vehicle v) => Clear(start, to, v, out _);
        /// <summary>wall: the same without the vehicles. A wall stops the camera at once, a bus that drives by only moves it in.</summary>
        float Clear(Vector3 start, Vector3 to, Vehicle v, out float wall)
        {
            var d = to - start; float len = d.magnitude, best = len; wall = len; int mask = v ? 1 << Layers.World | 1 << Layers.Vehicle | 1 << Layers.Prop : Layers.WorldMask | 1 << Layers.Prop;
            int n = Physics.SphereCastNonAlloc(start, .22f, d / len, hits, len, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].distance <= 0 || v && hits[i].rigidbody == v.rb) continue;
                int layer = hits[i].collider.gameObject.layer; bool softOnly = layer == Layers.Vehicle;
                if (layer == Layers.Prop && hits[i].collider.TryGetComponent<PropRef>(out var pr))
                {
                    if (pr.kind == PropKind.Light) continue;
                    if (pr.kind == PropKind.Vehicle || pr.asset.StartsWith("Tree") || pr.asset is "Palm" or "Mango" or "MangoTree" or "ElectricPole" or "SeaLamp") softOnly = true;
                }
                float q = Mathf.Max(.55f, hits[i].distance - .05f); best = Mathf.Min(best, q);
                if (!softOnly) wall = Mathf.Min(wall, q);
            }
            return best;
        }
        /// <summary>Goes after a point that moves from was to to during this frame. The gap depends only on how fast the point is, not on how long the frame took: a late frame no longer makes the car jump forward and back in the picture. k: how closely it follows.</summary>
        static Vector3 Trail(Vector3 at, Vector3 was, Vector3 to, float k, float dt) { if (dt <= 0) return at; var lag = (to - was) / (dt * k); return to - lag + (at - was + lag) * Mathf.Exp(-k * dt); }
        Vector3 targetWas; float distV, liftTo, liftV, liftHold, shaky;

        // ---- waking up somewhere: a look from the front, with the building behind, then round to the usual place
        Vector3 shotEye, shotAim; float shotT = -1, shotFov, turn; const float Hold = 4.2f, Swing = 1.3f; public bool Showing => shotT >= 0; public Vector3 Sign { get; private set; }
        /// <summary>Shows the player from the front with this name board in the picture. best: how far off the camera likes to stand.</summary>
        public void Reveal(Vector3 sign, float best)
        {
            var p = Game.I.player.Pos; var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var r = Vector3.Cross(Vector3.up, f); int solid = 1 << Layers.World | 1 << Layers.Prop | 1 << Layers.Vehicle; var chest = p + Vector3.up * 1.2f; Sign = sign; shotT = 0; float top = -1; shotEye = p + f * 3.4f + r * 1.2f + Vector3.up * 1.8f;
            for (float d = best + 2; d >= 3; d -= .75f) foreach (float s in new[] { 1.6f, -1.6f, 0, 3, -3 }) foreach (float h in new[] { 1.55f, 2.3f })
            {
                var e = p + f * d + r * s + Vector3.up * h; if (Physics.CheckSphere(e, .35f, solid) || Physics.Linecast(e, chest, solid)) continue; float good = 10 - Mathf.Abs(d - best) - (h > 2 ? .4f : 0) - Mathf.Abs(Mathf.Abs(s) - 1.6f) * .2f; if (Physics.Linecast(e, sign + f * .6f, 1 << Layers.World)) good -= 5; if (good > top) { top = good; shotEye = e; }
            }
            // tilt and width so that both the feet and the board are in the picture
            float Up(Vector3 q) { var o = q - shotEye; return Mathf.Atan2(o.y, o.XZ().magnitude) * Mathf.Rad2Deg; } float lo = Up(p), hi = Up(sign + Vector3.up * 1.2f), mid = (lo + hi) / 2; shotFov = Mathf.Clamp(hi - lo + 13, 46, 74); var way = Vector3.Slerp((p - shotEye).XZ().X0Z().normalized, (sign - shotEye).XZ().X0Z().normalized, .5f); float far = (sign - shotEye).XZ().magnitude; shotAim = shotEye + way * far + Vector3.up * (Mathf.Tan(mid * Mathf.Deg2Rad) * far); turn = Vector3.Dot(shotEye - p, r) >= 0 ? 1 : -1;
        }
        void Show(Player p, float dt)
        {
            if (Game.I.Playing) { shotT += dt; if (shotT > 1.2f && shotT < Hold && (GameInput.Move.sqrMagnitude > .1f || GameInput.Look.sqrMagnitude > 1)) shotT = Hold; } float k = Mathf.SmoothStep(0, 1, (shotT - Hold) / Swing); if (k >= 1 || p.vehicle || p.down || Game.I.home.Shown) { shotT = -1; return; } reach = 0;
            var mid = p.transform.position + Vector3.up * 1.2f; Vector3 a = shotEye - mid, b = transform.position - mid; a *= 1 - .012f * Mathf.Min(shotT, Hold); float a0 = Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, d = Mathf.DeltaAngle(a0, Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg); if (Mathf.Abs(d) > 90 && Mathf.Sign(d) != turn) d += 360 * turn;
            var pos = mid + Quaternion.Euler(0, a0 + d * k, 0) * Vector3.forward * Mathf.Lerp(a.XZ().magnitude, b.XZ().magnitude, k) + Vector3.up * Mathf.Lerp(a.y, b.y, k); if (k > 0) pos = mid + (pos - mid).normalized * Clear(mid, pos, null); var look = Vector3.Lerp(shotAim, transform.position + transform.forward * 7, k) - pos; transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look)); cam.fieldOfView = Mathf.Lerp(shotFov, 62, k);
        }

        /// <summary>A camera that somebody carries: it breathes, bobs with the steps, sinks on a hard landing, and shudders on a rough road, more the faster it goes. Never while aiming.</summary>
        (Vector3, Quaternion) Feel(Player p, Vehicle v, float dt)
        {
            float sdt = Mathf.Min(dt, .033f);
            dipV += (-dip * 190 - dipV * 17) * sdt; dip += dipV * sdt;
            impV += (-imp * 140 - impV * 16) * sdt; imp += impV * sdt;
            fovPunch = Mathf.MoveTowards(fovPunch, 0, dt * 14);
            if (Time.timeScale == 0) return (Vector3.up * dip + imp, Quaternion.identity);
            float t = Time.unscaledTime; float N(float f, int k) => Mathf.PerlinNoise(t * f, k * 7.3f) - .5f;
            var hitPos = Vector3.up * dip + imp + new Vector3(N(24, 9), N(26, 10), N(23, 11)) * (shake * .42f);
            var hitRot = Quaternion.Euler(N(19, 5) * shake * 9, N(17, 7) * shake * 7, N(21, 8) * shake * 7);
            if (Prefs.Cinema == 0) return (hitPos, hitRot);
            float still = aim ? .25f : 1; float roll = 0; var o = hitPos; float s = v ? v.rb.linearVelocity.magnitude : p.SpeedNow;
            if (v) { shaky = Mathf.Lerp(shaky, v.grounded ? Game.I.world.Under(v.transform.position) switch { Surface.Asphalt => .3f, Surface.Concrete => .45f, Surface.Broken => .8f, _ => 1 } : .2f, 1 - Mathf.Exp(-3 * dt)); float rough = Mathf.Clamp01(s / 30) * shaky; o += transform.up * (N(11, 1) * .05f * rough) + transform.right * (N(9, 2) * .035f * rough); if (dt > 0) { var a = (v.rb.linearVelocity - lastVel) / dt; lastVel = v.rb.linearVelocity; sway = Mathf.Lerp(sway, Mathf.Clamp(Vector3.Dot(a, transform.right) * -.13f, -1.8f, 1.8f), 1 - Mathf.Exp(-4 * dt)); } roll = sway + N(6, 3) * .5f * rough; }
            else { lastVel = Vector3.zero; sway = Mathf.Lerp(sway, 0, dt * 4); float w = p.rig ? p.rig.Phase * Mathf.PI * 4 : 0; bob = Mathf.Lerp(bob, p.rig.Acting || p.rig.Limp ? 0 : Mathf.InverseLerp(.5f, 6, s), 1 - Mathf.Exp(-5 * dt)); o += transform.up * (Mathf.Sin(w) * .028f * bob * still) + transform.right * (Mathf.Sin(w / 2) * .02f * bob * still); roll = Mathf.Sin(w / 2) * .35f * bob * still; }
            var q = Quaternion.Euler(N(.55f, 4) * .7f * still + N(19, 5) * shake * 9, N(.45f, 6) * .8f * still + N(17, 7) * shake * 7, roll + N(21, 8) * shake * 7); return (o, q);
        }

        static readonly int[] Sides = { -1, 1 };
        void LateUpdate()
        {
            var g = Game.I; float dt = Time.unscaledDeltaTime; if (g.state == GameState.Title) { reach = 0; titleT += dt; cam.cullingMask &= ~2; if (g.hud.HomeShot) { var (eye, look) = g.HomeView(titleT); transform.SetPositionAndRotation(eye, look); cam.fieldOfView = 42; snap = true; g.traffic.KeepClear(eye, !homely); homely = true; return; } homely = false; float a = titleT * 2.2f + 40; var ctr = g.titleFocus; transform.position = ctr + Quaternion.Euler(0, a, 0) * new Vector3(0, 27, -72); transform.LookAt(ctr + Vector3.up * 4); cam.fieldOfView = 50; snap = true; return; }
            cam.cullingMask |= 2; var p = g.player; var v = p.vehicle; if (g.Playing) { var l = GameInput.Look; aim = p.aiming && GameInput.Aim; float sens = Prefs.Look * (aim ? Prefs.AimLook : 1); yaw += l.x * sens; float kk = Mathf.Min(kick, dt * 40); kick -= kk; pitch = Mathf.Clamp(pitch - l.y * sens * (Prefs.Invert ? -1 : 1) - kk, -45, 72); if (aim) idle = 0; if (l.sqrMagnitude > .0004f) idle = 0; else idle += dt; if (GameInput.View) view = (view + 1) % 3; }
            float want, h; float fov = Prefs.Fov; Vector3 target;
            if (v)
            {
                float fs = v.Speed; if (idle > 1.1f && Mathf.Abs(fs) > 1.2f) { float back = fs < -1.5f ? 180 : 0; yaw = Mathf.LerpAngle(yaw, v.transform.eulerAngles.y + back, 1 - Mathf.Exp(-3.4f * dt)); pitch = Mathf.Lerp(pitch, 11, 1 - Mathf.Exp(-2 * dt)); }
                want = v.spec.camDist * (view == 1 ? 1.5f : view == 2 ? .72f : 1); h = v.spec.camHeight; fov += Mathf.Clamp01(Mathf.Abs(fs) / 34) * 16; target = v.transform.position + Vector3.up * h; if (aim) fov = Prefs.Fov - 12;
            }
            else { bool room = g.home.Shown, rig_ = p.rig.Limp; want = (view == 1 ? 5 : view == 2 ? 1.9f : 3.1f) * (room ? .68f : 1); h = room ? 1.5f : 1.62f; target = p.Spot + Vector3.up * (rig_ ? .75f : h) + Quaternion.Euler(0, yaw, 0) * Vector3.right * (aim ? .5f : .32f); if (p.SpeedNow > 5) fov += 5; if (p.Swimming) { want = view == 1 ? 6 : view == 2 ? 2.6f : 3.7f; h = .62f; target = p.Spot + Vector3.up * .62f; } if (p.Gliding) { want = view == 1 ? 15 : view == 2 ? 6.5f : 10.5f; h = 2.6f; target = p.transform.position + Vector3.up * 2.6f; fov += Mathf.Clamp(p.AirSpeed - 9, 0, 5) * 1.6f; if (idle > 1.4f) { yaw = Mathf.LerpAngle(yaw, p.transform.eulerAngles.y, 1 - Mathf.Exp(-1.7f * dt)); pitch = Mathf.Lerp(pitch, 15, 1 - Mathf.Exp(-1.2f * dt)); } } if (aim) { want = 1.55f; fov = Prefs.Fov - 14; } }
            if (swing is { } sw) { yaw = Mathf.LerpAngle(yaw, sw, 1 - Mathf.Exp(-3.6f * dt)); if (GameInput.Look.sqrMagnitude > .01f || Mathf.Abs(Mathf.DeltaAngle(yaw, sw)) < 1.5f) swing = null; } wantS = snap ? want : Mathf.Lerp(wantS, want, 1 - Mathf.Exp(-(aim ? 12 : 4.5f) * dt)); want = wantS; var tgt = target; focus = snap ? tgt : Trail(focus, targetWas, tgt, v ? 29 : 21, Time.timeScale > 0 ? Time.deltaTime : dt); targetWas = tgt; float up = 0;
            if (v) { float need = Mathf.Min(want, v.model.bounds.extents.z + .7f), most = -1; for (float a = 0; a <= 60 && pitch + a < 80; a += 10) { float f = Clear(focus, focus + Quaternion.Euler(pitch + a, yaw, 0) * Vector3.back * want, v); if (f > most + .05f) { most = f; up = a; } if (f >= need) break; } }   // no room behind: look down from above instead
            if (snap || up > liftTo) { liftTo = up; liftHold = .7f; } else if ((liftHold -= dt) <= 0) liftTo = up; if (snap) liftV = 0; lift = snap ? up : Mathf.SmoothDamp(lift, liftTo, ref liftV, liftTo > lift ? .13f : .38f, 220, dt); var rot = Quaternion.Euler(pitch + lift, yaw, v && !aim ? -v.Lean * .13f : 0); var dir = rot * Vector3.back;
            var start = v ? focus : p.Spot + Vector3.up * (p.rig.Limp ? .75f : p.Swimming ? .35f : p.Gliding ? 2.6f : h); float free = Clear(start, focus + dir * want, v, out float wall), soft = free;
            if (!snap) foreach (int side in Sides) soft = Mathf.Min(soft, Mathf.Lerp(Clear(start, focus + rot * Quaternion.Euler(0, side * (v ? 13 : 8), 0) * Vector3.back * want, v), want, .45f)); if (snap) { dist = free; distV = 0; } else { dist = Mathf.SmoothDamp(dist, soft, ref distV, soft < dist ? .09f : .3f, 60, dt); if (dist > wall) { dist = wall; distV = Mathf.Min(distV, 0); } } shake = Mathf.MoveTowards(shake, 0, dt * 1.1f); var pos = focus + dir * dist; if (p.Swimming) { float dd = Shore.Dist(pos.XZ(), out _, out _), wl = Shore.Water(pos, dd); if (dd < 4.5f) pos.y = Mathf.Max(pos.y, .6f - .4f * dd); float sub = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1.15f, p.SubDepth)); pos.y = Mathf.Lerp(Mathf.Max(pos.y, wl + .30f), Mathf.Clamp(pos.y, Shore.Bed(dd) + .35f, wl - .28f), sub); } else if (!g.home.Shown) pos.y = Mathf.Max(pos.y, Shore.Dist(pos.XZ(), out _, out _) > 2 ? -.9f : .25f);
            var see = v ? v.transform.position + Vector3.up * (v.model.bounds.max.y * .6f) : p.Spot + Vector3.up * 1.15f; float gone = (see - pos).magnitude; Shader.SetGlobalVector("_GtcFocus", new Vector4(see.x, see.y, see.z, g.home.Shown ? 0 : Mathf.Clamp01(1 - (v ? v.model.bounds.extents.z + .5f : .55f) / Mathf.Max(gone, .1f)))); seen = see; reach = cut && !g.home.Shown ? Mathf.Clamp01(1 - (v ? v.model.bounds.extents.z + .5f : .55f) / Mathf.Max(gone, .1f)) : 0;   // awnings and poles in between turn see-through
            var (jolt, tiltR) = Feel(p, v, dt); jolt *= Prefs.Motion; tiltR = Quaternion.Slerp(Quaternion.identity, tiltR, Prefs.Motion); transform.SetPositionAndRotation(pos + jolt, rot * tiltR); float targetFov = fov + fovPunch * Prefs.Motion; cam.fieldOfView = snap ? targetFov : Mathf.Lerp(cam.fieldOfView, targetFov, 1 - Mathf.Exp(-(aim ? 12 : 4) * dt)); if (!v && p.rig) p.rig.Skin.enabled = dist > .8f || Showing; snap = false; if (Showing) Show(p, dt);
        }
    }
}
