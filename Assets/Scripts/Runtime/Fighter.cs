using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    public enum Side { Police, Gang }

    /// <summary>Anyone on foot who fights: constables, gang members, angry drivers. Walks around obstacles, keeps to the lanes when it cannot see its target, and shoots in bursts that miss more at range and at speed.</summary>
    public class Fighter : MonoBehaviour
    {
        public static readonly List<Fighter> All = new(); public Side side; public float hp, maxHp, stun; public Gun gun; public HumanRig rig; public bool dead, angry, sees; public Vector3 post; public Quaternion postRot; public CopCar car; public string group; public int loot; public bool guard;
        CharacterController cc; float vy, think, lost = 99, fireT, routeT, deadT, turnT, dodgeT, still, react, near; float keep, flinch, meleeT; Gun meleeGun; Vector3 meleeDir; bool meleeRival, rising; int burst, step; readonly List<Vector2> path = new(); int at; Vector3 lastSeen, dodge; Fighter rival; AudioSource au;
        public float Seen => lost; public void Calm() { angry = false; rival = null; sees = false; lost = 99; Draw(); }

        public static Fighter Spawn(Side side, PersonModel m, Vector3 p, Quaternion rot, string gun, float hp)
        {
            var g = new GameObject(side + "_" + m.id) { layer = Layers.Fighter }; g.transform.SetPositionAndRotation(p + Vector3.up * .05f, rot); var f = g.AddComponent<Fighter>(); f.side = side; f.hp = f.maxHp = hp; f.gun = Gun.Of(gun); f.post = p; f.postRot = rot; f.cc = g.AddComponent<CharacterController>(); f.cc.radius = .27f; f.cc.height = 1.72f; f.cc.center = new Vector3(0, .9f, 0); f.cc.stepOffset = .32f; f.cc.skinWidth = .04f; f.rig = HumanRig.Create(m, g.transform); f.think = Random.value * .2f; f.au = g.AddComponent<AudioSource>(); f.au.spatialBlend = 1; Sounds.Rolloff(f.au, 2, 25, 140); f.au.volume = .45f * Prefs.Effects; f.Draw(); All.Add(f); return f;
        }
        void OnDestroy() => All.Remove(this);
        /// <summary>Weapons stay out of sight until there is trouble, except the lathi.</summary>
        void Draw() => rig.Hold(gun.id != "Fists" && (angry || gun.id == "Lathi" || side == Side.Police && guard && gun.two) ? Game.I.world.Gun(gun.id) : null);
        public void Arm(string id) { gun = Gun.Of(id); Draw(); } public void Enrage() { if (angry) return; angry = true; react = Random.Range(.25f, .9f); Draw(); }

        public void Hurt(float dmg, Vector3 dir, bool byPlayer, Fighter by)
        {
            if (dead) return; hp -= dmg; if (dmg > 40) stun = Mathf.Max(stun, .45f); meleeT = 0; if (hp > 0 && dmg > 5 && !rig.Limp && !rising && Time.time > flinch) { flinch = Time.time + .24f; rig.Play(dmg > 25 ? "HitHead" : Random.value < .5f ? "HitGut" : "HitLight", 1.3f, .06f, .82f, Random.value < .5f, false, .06f); if (cc.enabled) cc.Move(dir.XZ().X0Z().normalized * Mathf.Clamp(dmg * .008f, .06f, .24f)); if (Random.value < .4f) Game.I.combat.Sound(Sounds.Any(rig.Model.female ? "ScreamWoman" : "Grunt"), transform.position + Vector3.up * 1.5f, .5f, 35); } if (by) rival = by; var g = Game.I; if (byPlayer) { if (side == Side.Police) g.wanted.Crime("Mama se haathapai", .7f, transform.position, 2); else { Enrage(); g.gangs.Provoked(this); } } if (hp > 0) return;
            dead = true; cc.enabled = false; rig.aiming = false; rig.Hold(null); rig.StopAct(.01f); if (near < 60 && HumanRig.Down < 10) rig.GoLimp(transform.forward * rig.speed * .6f + dir * .5f, dir * Mathf.Min(6, 1.4f + dmg * .05f) + Vector3.up * .3f, Random.value < .3f ? Skeleton.Head : Skeleton.Chest); dodge = dir.XZ().X0Z().normalized; if (side == Side.Police) { if (byPlayer) g.wanted.Crime("Mama ko thoka", 1, transform.position, 3); } if (car) car.Lost(this); if (Random.value < .8f || loot > 0) g.places.Drop(transform.position + transform.right * .7f, "cash", loot > 0 ? loot : Random.Range(20, 110)); if (!gun.melee) g.places.Drop(transform.position - transform.right * .6f, gun.id, gun.clip); g.gangs.Fell(this, byPlayer); g.story.Fell(this);
        }

        void Update()
        {
            var g = Game.I; if (!g.Playing) return; float dt = Time.deltaTime; var p = transform.position;
            if (dead && rig.Limp) { deadT += dt; var h = rig.Hip; transform.position = new Vector3(h.x, transform.position.y, h.z); if (rig.AtRest) rig.Freeze(); if (deadT > 45 || deadT > 14 && !g.InView(p, 1.5f)) Destroy(gameObject); return; }
            if (rig.Limp) { var h = rig.Hip; transform.position = new Vector3(h.x, Mathf.Max(0, transform.position.y), h.z); if (rig.AtRest) { rig.GetUp(transform); rising = true; } return; } if (rising) { stun = 0; if (!rig.ActDone) return; rising = false; rig.Settle(transform, transform.position.y, .3f); cc.enabled = true; vy = 0; return; }
            if (dead) { deadT += dt; rig.pose = Pose.Down; rig.speed = 0; Lie(dt); if (deadT < .5f) transform.position += dodge * dt * 1.6f; if (deadT > 45 || deadT > 14 && !g.InView(p, 1.5f)) Destroy(gameObject); return; }
            Traffic(p, dt); if (dead) return;
            if (meleeT > 0 && (meleeT -= dt) <= 0)
            {
                if (meleeRival) { if (rival && !rival.dead && (rival.transform.position - p).magnitude < meleeGun.range + .4f) rival.Hurt(meleeGun.damage, meleeDir, false, this); }
                else if (g.player.vehicle) { if (g.player.vehicle.spec.showRider && (g.player.Pos - p).magnitude < meleeGun.range + 1.4f) g.player.Hurt(meleeGun.damage * .4f, meleeDir); }
                else g.combat.Blow(meleeGun, p, meleeDir, this, .6f);
            }
            if (stun > 0) { stun -= dt; burst = 0; rig.pose = Pose.Move; rig.speed = 0; rig.aiming = false; Walk(Vector3.zero, 0, dt); return; }
            if (rig.Acting && rig.Act is "HitHead" or "HitGut" or "HitLight") { burst = 0; rig.aiming = false; Walk(Vector3.zero, 0, dt); return; }
            rig.transform.localRotation = Quaternion.Slerp(rig.transform.localRotation, Quaternion.identity, dt * 6); rig.transform.localPosition = Vector3.Lerp(rig.transform.localPosition, Vector3.zero, dt * 6); rig.pose = Pose.Move;
            if ((think -= dt) <= 0) { think = .2f; Look(p); } lost += dt; if (sees) lost = 0; react -= dt; rig.aiming = false; if (rival && rival.dead) rival = null;
            bool hunting = !g.player.down && (side == Side.Police ? g.wanted.stars > 0 && near < 95 && !(guard && lost > 8) : angry && near < 110); bool atRival = rival && !hunting;
            if (!hunting && !atRival) burst = 0; if (hunting || atRival) Hunt(atRival ? rival.transform.position : g.player.Pos, atRival, p, dt); else Rest(p, dt);
        }

        void Lie(float dt) { rig.transform.localRotation = Quaternion.Slerp(rig.transform.localRotation, Quaternion.Euler(-84, 0, 0), dt * 9); rig.transform.localPosition = Vector3.Lerp(rig.transform.localPosition, new Vector3(0, .16f, .6f), dt * 9); }
        void Look(Vector3 p)
        {
            var g = Game.I; var to = g.player.Pos + Vector3.up * 1.2f - (p + Vector3.up * 1.55f); near = to.magnitude; sees = near < 75 && !Physics.Linecast(p + Vector3.up * 1.55f, g.player.Pos + Vector3.up * 1.3f, Layers.WorldMask); if (sees) lastSeen = g.player.Pos;
            if (side == Side.Police && !rival) foreach (var f in All) if (f.side == Side.Gang && f.angry && !f.dead && (f.transform.position - p).sqrMagnitude < 28 * 28) { rival = f; break; }
        }

        void Hunt(Vector3 goal, bool atRival, Vector3 p, float dt)
        {
            var g = Game.I; bool vis = atRival ? !Physics.Linecast(p + Vector3.up * 1.5f, goal + Vector3.up * 1.2f, Layers.WorldMask) : sees; float d = (goal - p).magnitude; bool gentle = side == Side.Police && !atRival && g.wanted.stars < 2; var use = gentle ? Gun.Of("Lathi") : gun; if (use != gun && rig.Gun?.id != "Lathi") rig.Hold(g.world.Gun("Lathi")); else if (use == gun && gun.id != "Fists" && rig.Gun?.id != gun.id) rig.Hold(g.world.Gun(gun.id));
            var flat = (goal - p).XZ().X0Z(); if (use.melee)
            {   // run up and strike; at one star the police only want to make an arrest
                bool car_ = !atRival && g.player.vehicle; float reach = gentle || car_ ? 1.35f : use.range * .8f; if (d > reach + (car_ ? 1.2f : 0)) { Go(goal, vis, gentle ? 5.3f : 5.1f, p, dt); return; } Face(flat, dt * 2); Walk(Vector3.zero, 0, dt); if (gentle && g.wanted.bust > .05f && g.player.SpeedNow < 1.5f) return; if ((fireT -= dt) <= 0) { fireT = 1 / use.rate + Random.Range(.25f, .6f); if (use.id == "Fists") rig.Play(Random.value < .5f ? "Jab" : "Hook", 1.4f, .2f, .9f, false, false, .08f); else rig.swing = 1; meleeT = .22f; meleeGun = use; meleeDir = flat.normalized; meleeRival = atRival; } return;
            }
            float ideal = gun.id == "Shotgun" ? 9 : gun.id == "Rifle" ? 24 : 15; if (vis && d < gun.range * .72f && react <= 0)
            {
                Face(flat, dt * 2.4f); rig.aiming = true; rig.aimPitch = -Mathf.Atan2(goal.y + 1.15f - p.y - 1.45f, Mathf.Max(.5f, flat.magnitude)) * Mathf.Rad2Deg; if ((dodgeT -= dt) <= 0) { dodgeT = Random.Range(1.2f, 3); dodge = Random.value < .45f ? Vector3.zero : transform.right * (Random.value < .5f ? 1 : -1); }
                var step_ = d > ideal * 1.35f ? flat.normalized : d < ideal * .4f ? -flat.normalized : dodge; Walk(step_, step_ == Vector3.zero ? 0 : 1.9f, dt);
                if ((fireT -= dt) <= 0 && Vector3.Angle(transform.forward, flat) < 14)
                {
                    if (burst <= 0 && !atRival) { int busy = 0; foreach (var o in All) if (o != this && !o.dead && o.burst > 0) busy++; if (busy >= 3) { fireT = Random.Range(.25f, .7f); return; } }   // three at a time, the rest wait for their moment
                    if (burst <= 0) burst = gun.auto ? Random.Range(3, 7) : Random.Range(1, 4); burst--; fireT = burst > 0 ? 1 / gun.rate * (gun.auto ? 1.1f : 1.5f) : Random.Range(.7f, 1.7f); var from = p + Vector3.up * 1.45f + transform.forward * .35f; bool fast = !atRival && g.player.SpeedNow > 3.4f; var aim = (goal + Vector3.up * (g.player.vehicle && !atRival ? .85f : 1.1f) - from).normalized; rig.Kick(gun.id == "Shotgun" ? 1 : .6f); g.combat.Shoot(gun, from, aim, rig.Muzzle, this, 2.1f + (fast ? 2.6f : 0), side == Side.Police ? .3f : .34f); Face(flat, 1);
                }
                return;
            }
            burst = 0; Go(goal, vis, 4.9f, p, dt);
        }

        void Rest(Vector3 p, float dt)
        {
            if (side == Side.Police && rig.Gun != null && rig.Gun.id != "Lathi" && !guard) rig.Hold(null); if (car && !car.v.wreck && !guard) { var d = car.v.transform.position - p; if (d.sqrMagnitude < 3.2f * 3.2f) { car.Aboard(this); return; } if (d.sqrMagnitude < 60 * 60) { Go(car.v.transform.position, true, 3.6f, p, dt); return; } }
            var to = post - p; to.y = 0; if (to.sqrMagnitude > 1.2f) Go(post, false, 1.7f, p, dt); else { transform.rotation = Quaternion.Slerp(transform.rotation, postRot, dt * 3); Walk(Vector3.zero, 0, dt); }
        }

        /// <summary>Straight at a goal in plain sight, along the lanes otherwise.</summary>
        void Go(Vector3 goal, bool straight, float speed, Vector3 p, float dt)
        {
            Vector3 dir = (goal - p).XZ().X0Z(); if (!straight && dir.sqrMagnitude > 9)
            {
                if ((routeT -= dt) <= 0) { routeT = 1.4f + Random.value * .6f; Game.I.roads.Route(p.XZ(), goal.XZ(), true, path); at = 1; } while (at < path.Count - 1 && (path[at] - p.XZ()).sqrMagnitude < 2.2f) at++; if (path.Count > 1 && at < path.Count) dir = (path[at] - p.XZ()).X0Z();
            }
            if (dir.sqrMagnitude < .01f) { Walk(Vector3.zero, 0, dt); return; } dir.Normalize(); if (turnT > 0) { turnT -= dt; dir = dodge; }
            else if (Physics.SphereCast(p + Vector3.up * .9f, .24f, dir, out var h, 1.5f, 1 << Layers.Vehicle | 1 << Layers.Prop | 1 << Layers.World)) { var s = Vector3.Cross(Vector3.up, h.normal).normalized; dir = Vector3.Dot(s, dir) < 0 ? -s : s; dir.y = 0; }   // slide along whatever is in the way
            var was = transform.position; Face(dir, dt); Walk(dir, speed, dt); float moved = (transform.position - was).magnitude / Mathf.Max(dt, 1e-4f); still = moved < speed * .3f ? still + dt : 0; if (still > .8f) { still = 0; turnT = .7f; dodge = Quaternion.Euler(0, Random.value < .5f ? 80 : -80, 0) * dir; }
        }
        void Face(Vector3 d, float dt) { d.y = 0; if (d.sqrMagnitude > .001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1 - Mathf.Exp(-9 * dt)); }
        void Walk(Vector3 dir, float speed, float dt)
        {
            if (!cc.enabled) return;   // knocked over by a vehicle in this very frame
            vy = cc.isGrounded ? -3 : vy - 14.5f * dt; cc.Move((dir * speed + Vector3.up * vy) * dt); rig.speed = Vector3.Dot(dir, transform.forward) < -.3f ? -speed : speed; if (transform.position.y < -5) { cc.enabled = false; transform.position = new Vector3(transform.position.x, .3f, transform.position.z); cc.enabled = true; vy = 0; }
            if (rig.Steps != step) { step = rig.Steps; if (near < 25) { au.volume = .45f * Prefs.Effects; au.pitch = Random.Range(.85f, 1.1f); au.PlayOneShot(Sounds.Step(transform.position)); } }
        }

        /// <summary>Struck by a vehicle at speed.</summary>
        void Traffic(Vector3 p, float dt)
        {
            foreach (var v in Vehicle.All)
            {
                float s = v.rb.linearVelocity.magnitude; if (s < 3.2f || (v.transform.position - p).sqrMagnitude > 64 || (car && car.v == v)) continue; var l = v.transform.InverseTransformPoint(p); var b = v.model.bounds; if (Mathf.Abs(l.x) > b.extents.x + .25f || Mathf.Abs(l.z - b.center.z) > b.extents.z + .3f || l.y > b.max.y) continue; if (v.ai && side == Side.Police) continue;
                if (stun <= 0) { Game.I.combat.Sound(Sounds.Any("BodyHit"), p, .9f, 40); var d = v.rb.linearVelocity.normalized; stun = 1.6f; Hurt(s * 6.5f, d, v.driven, null); if (!dead && near < 60 && HumanRig.Down < 10) { rig.StopAct(.01f); rig.Hold(null); cc.enabled = false; rig.GoLimp(v.rb.linearVelocity * .7f + Vector3.up * (1 + s * .12f), d * 1.5f, Skeleton.Hips); return; } if (cc.enabled) cc.Move((d * .3f + v.transform.right * Mathf.Sign(l.x) * .6f)); return; }
            }
            if (!cc.enabled || (keep -= dt) > 0) return; keep = near < 40 ? .03f : .2f; var o = Solid.Out(transform.position, .26f, 1 << Layers.Vehicle, out var by); if (o == Vector3.zero || by && car && by == car.v.rb && stun > 0) return; cc.Move(o);
        }
    }
}
