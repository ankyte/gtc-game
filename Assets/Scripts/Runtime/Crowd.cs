using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    public class Walker : MonoBehaviour
    {
        public HumanRig rig; public Hop hop; public float side, pace, idle, down, dodge, probe, y, shift; public Vector3 dodgeDir; public CapsuleCollider col; public bool scripted;
        public float hp = 40, flee, outT; public bool outcold, purse; public Vector3 from; /// <summary>Never a target: people of school age, and anyone the game needs.</summary>
        public bool Safe => scripted || rig.Model.Safe; /// <summary>Gets up angry. rising: on the way back to the feet.</summary>
        public bool fights, rising;
        /// <summary>What the player on foot does to somebody: pressing for how long, seconds left of turning towards them, of giving way, and until the next bump counts.</summary>
        public float press, face, yield_, bump, wait; /// <summary>How soon somebody notices a car, whether they are lost in thought, and how fast they get out of the way.</summary>
        public float nerve, hurry = 2.6f; public bool dreamy;
        /// <summary>Busy with something, see StreetLife: where they stand and look while at it, and where they are just going. stage: how far they are with their work.</summary>
        public object job; public Vector3 post, postFace; public Vector3? goal; public float goalPace, stageT; public int stage; bool stay; /// <summary>Sits or leans on something solid, which must not push them away.</summary>
        public bool settled; public float leaning, curve, way; /// <summary>Walks beside somebody.</summary>
        public Walker mate; public float beside;
        /// <summary>Far from the player people move every second or third picture: the time they are owed, whose turn it is, and whether nothing is happening to them.</summary>
        public float owed; public readonly int turn = made++ % 6; static int made; public bool Calm => !Flying && !rising && !outcold && down <= 0 && dodge <= 0 && flee <= 0;
        /// <summary>Goes somewhere on business. keep: the place where they belong stays the same.</summary>
        public void Errand(Vector3 to, Vector3 face, float pace_ = 1.25f, bool keep = false) { goal = to; goalPace = pace_; stay = !keep; if (stay) { post = to; } postFace = face.XZ().X0Z().normalized; goalT = 0; }
        float goalT; public bool OnErrand(ref Vector3 p, float lean, float slow, float dt)
        {
            var to = (goal.Value - p).XZ(); float m = to.magnitude; if (m < .12f || (goalT += dt) > 14) { goal = null; rig.speed = 0; return true; }
            var d = (to / m).X0Z();
            if (Physics.SphereCast(p + Vector3.up * .85f, .24f, d, out var oh, Mathf.Min(1.2f, m), 1 << Layers.Prop | 1 << Layers.World))
            {
                var sideV = new Vector3(d.z, 0, -d.x);
                d = (d + sideV * (Vector3.Dot(oh.point - p, sideV) >= 0 ? -1.1f : 1.1f)).normalized;
            }
            if (lean != 0) d = (d + new Vector3(d.z, 0, -d.x) * Mathf.Clamp(lean * .8f, -1, 1)).normalized; float v = Mathf.Min(goalPace, .5f + m * 1.6f) * slow;
            var next = p + d * (v * dt); if (!Physics.CheckSphere(next + Vector3.up * .95f, .2f, Layers.SolidMask)) p = next;
            p.y = Mathf.MoveTowards(p.y, y, dt * 1.5f); transform.position = p; Look(d, dt); rig.speed = v; return true;
        }
        public void Fresh() { hp = 40; owed = 0; nerve = Random.value; dreamy = Random.value < .14f; hurry = 2.6f; dodgeDir = Vector3.zero; job = null; goal = null; mate = null; stage = 0; stageT = 0; settled = false; if (StreetLife.I) StreetLife.I.Strip(this); press = face = yield_ = bump = wait = 0; flee = outT = still = keep = 0; Flying = purse = fights = rising = false; rig.Whole(); rig.terrified = false; last = Vector2.zero; tries = 0; rig.transform.localRotation = Quaternion.identity; rig.transform.localPosition = Vector3.zero; outcold = false; col.enabled = true; rig.Hold(null); }
        public void Hurt(float dmg, Vector3 dir, bool mine = true)
        {
            if (Safe || outcold) return; hp -= dmg; from = transform.position - dir * 4; flee = 14; idle = 0; var g = Game.I; if (hp > 0) { if (!rig.Limp && !rising) rig.Play(dmg > 20 ? "HitHead" : Random.value < .5f ? "HitGut" : "HitLight", 1.2f, .08f, .9f, Random.value < .5f, false, .07f); down = Mathf.Max(down, .001f); Cry(.5f); if (mine) g.wanted.Crime("Maar-peet", .3f, transform.position); return; }
            outcold = true; down = 1e9f; outT = 0; col.enabled = false; dodgeDir = dir.XZ().X0Z().normalized; dodge = .5f; Cry(.35f); if (Loose) { rig.GoLimp(transform.forward * rig.speed * .7f + dir * .5f, dir * Mathf.Min(5, 1.2f + dmg * .05f) + Vector3.up * .3f); Flying = true; } if (mine) g.wanted.Killed(this); purse = true; g.places.Drop(transform.position, "cash", Random.Range(20, 90), this);
        }
        /// <summary>Through the air after a crash: bounces, slides and lies still for a while.</summary>
        public bool Flying; public Vector3 fly; public float spin, still, keep; public Vector2 last; public int tries;
        /// <summary>Whether this body may be handed to physics: near enough to matter, and not too many at once.</summary>
        bool Loose => !Safe && HumanRig.Down < 9 && (transform.position - Game.I.FocusPoint).sqrMagnitude < 55 * 55;
        void Cry(float chance) { if (!rig.Model.Safe && Random.value < chance) Game.I.combat.Sound(Sounds.Any(rig.Model.female ? "ScreamWoman" : Random.value < .5f ? "ScreamMan" : "Grunt"), transform.position + Vector3.up * 1.5f, .55f, 45); }
        public void Launch(Vector3 vel) { if (Loose || rig.Limp) { Flying = true; idle = dodge = 0; rising = false; if (!outcold) { down = 9; Cry(.55f); } flee = Mathf.Max(flee, 11); rig.GoLimp(vel, vel * .3f + Vector3.up * .3f, vel.sqrMagnitude > 9 ? Skeleton.Hips : Skeleton.Chest); return; } Flying = true; fly = vel; spin = Random.Range(-260f, 260f); idle = dodge = 0; if (!outcold) down = Random.Range(2.8f, 5); flee = Mathf.Max(flee, 11); }
        public bool Soar(float dt)
        {
            if (rig.Limp)
            {   // the body is on its own; this only keeps up with it
                var h = rig.Hip; transform.position = new Vector3(h.x, transform.position.y, h.z); Ground(); transform.position = new Vector3(h.x, y, h.z); if (!rig.AtRest) return true; if (outcold) { rig.Freeze(); Flying = false; return true; } if (rig.LimpFor < rest) return true;
                Flying = false; down = rig.GetUp(transform) + .1f; rising = true; dodge = 0; return true;
            }
            fly.y -= 13 * dt; var p = transform.position; var q = p + fly * dt; if (Physics.CheckSphere(q + Vector3.up * .6f, .28f, Layers.WorldMask)) { fly.x *= -.25f; fly.z *= -.25f; q = new Vector3(p.x, q.y, p.z); } transform.position = q; Ground(); transform.Rotate(0, spin * dt, 0); rig.pose = Pose.Down; rig.speed = 0; Lie(dt);
            if (q.y > y || fly.y > 0) return true; q.y = y; transform.position = q; if (fly.y < -3.4f) { fly = new Vector3(fly.x * .5f, -fly.y * .24f, fly.z * .5f); spin *= .4f; Game.I.combat.Sound(Sounds.Any("BodyHit"), q, .5f, 35); return true; } Flying = false; dodge = .55f; dodgeDir = new Vector3(fly.x, 0, fly.z) * .3f; return true;
        }
        float rest => 1.2f + (GetHashCode() & 15) * .12f;
        public void Lie(float dt) { if (rig.Limp || rising) return; rig.transform.localRotation = Quaternion.Slerp(rig.transform.localRotation, Quaternion.Euler(-84, 0, 0), dt * 9); rig.transform.localPosition = Vector3.Lerp(rig.transform.localPosition, new Vector3(0, .16f, .6f), dt * 9); }
        /// <summary>A driver is waiting: out of the lane.</summary>
        public void StepAside(Vector3 fwd, Vector3 car) { if (scripted || down > 0 || dodge > 0) return; var r = new Vector3(fwd.z, 0, -fwd.x); dodge = .7f; hurry = 2.2f; dodgeDir = r * (Vector3.Dot(transform.position - car, r) >= 0 ? 1 : -1); }
        public static Walker Create(Transform root, PersonModel model)
        {
            var w = Game.I.world; var g = new GameObject("Person") { layer = Layers.People }; g.transform.parent = root; var p = g.AddComponent<Walker>(); p.rig = HumanRig.Create(model, g.transform); p.col = g.AddComponent<CapsuleCollider>(); p.col.center = new Vector3(0, .85f, 0); p.col.height = 1.7f; p.col.radius = .22f; var rb = g.AddComponent<Rigidbody>(); rb.isKinematic = true; p.Wear(p.rig.Looks); return p;
        }
        /// <summary>Puts on a look and fits the capsule to it.</summary>
        public void Wear(Look l) { rig.Wear(l); col.height = 1.7f * l.size.y; col.center = new Vector3(0, .85f * l.size.y, 0); col.radius = .22f * l.size.x; }
        public void Look(Vector3 dir, float dt) { dir.y = 0; if (dir.sqrMagnitude > .001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1 - Mathf.Exp(-7 * dt)); }
        public void Ground() { if (Physics.Raycast(transform.position + Vector3.up * 1.2f, Vector3.down, out var h, 2, Layers.WorldMask)) y = h.point.y; }
    }

    public class Crowd : MonoBehaviour
    {
        public const int Most = 230; public int target = Most; RoadGraph.Near local; public readonly List<Walker> people = new(); readonly System.Random rnd = new(9); bool first = true; float t; readonly Stack<Walker> pool = new();

        void Awake() => gameObject.AddComponent<StreetLife>();
        float SideFor(Hop h) { var q = Game.I.world.edges[h.edge]; float s = rnd.Next(2) == 0 ? 1 : -1; if (q.oneway && q.width >= WorldData.Wide) s = h.from == q.a ? 1 : -1; if (q.foot || q.width < 3) return s * .25f; if (q.width >= 7 && rnd.Next(10) < 3) return s * (q.width / 2 - .15f - (float)rnd.NextDouble() * .7f); if (q.width >= WorldData.Wide) return s * (q.width / 2 + .45f + (float)rnd.NextDouble() * .55f); return s * (q.width / 2 - .4f - (float)rnd.NextDouble() * .35f); }

        void Update()
        {
            var g = Game.I; if (!g || g.state == GameState.Loading) return; float dt = Time.deltaTime; if (dt <= 0) return; var pp = g.FocusPoint; if (g.home.Shown) pp.y = 0;
            Solid.Gather(people); Roll(); int beat = Time.frameCount; for (int i = people.Count - 1; i >= 0; i--)
            {
                var w = people[i]; if (w.scripted) continue; float d = (w.transform.position - pp).sqrMagnitude, step = dt + w.owed; bool gone = d > (w.job != null ? 112 * 112 : 104 * 104);
                float far = d * HumanRig.Zoom; int every = far < 42 * 42 ? 1 : far < 64 * 64 ? 2 : 3; if (every > 1 && !gone && w.Calm && (beat + w.turn) % every != 0) { w.owed = Mathf.Min(step, .15f); continue; }   // from here on the steps of a walker stay under a pixel
                w.owed = 0; if (gone || !Move(w, step)) { w.gameObject.SetActive(false); people.RemoveAt(i); pool.Push(w); }
            }
            Banter(pp, dt); t -= dt; if (t > 0 && !first) return; t = .1f; int n = first ? target : 3; int room = target - (StreetLife.I ? StreetLife.I.Open : 0); for (int k = 0; k < n && people.Count < room; k++) Spawn(pp); first = false;
        }

        /// <summary>Now and then somebody passing by says what the street is thinking.</summary>
        float talkT = 9; void Banter(Vector3 pp, float dt) { var g = Game.I; if (!Prefs.Talk || !g.Playing || g.player.vehicle || g.player.Afloat || g.home.Inside || g.wanted.stars > 0 || g.story.now != null && g.story.Fighting || (talkT -= dt) > 0) return; talkT = 1; foreach (var w in people) if (!w.scripted && !w.rig.Model.Cameo && w.flee <= 0 && w.down <= 0 && (w.transform.position - pp).sqrMagnitude < 9 && g.InView(w.transform.position, 1)) { g.hud.Say(w.rig.Model.female ? "Ek didi" : w.rig.Model.Young ? "Chhokra" : "Ek bhidu", Slang.Pick(Slang.Street)); talkT = 22 + (float)rnd.NextDouble() * 22; return; } }

        void Spawn(Vector3 pp)
        {
            var R = Game.I.roads; local ??= new RoadGraph.Near(R, R.walkEdges, 95, e => e.width >= WorldData.Wide ? 3 : e.width >= 4.6f ? 1.5f : .7f); for (int tries = 0; tries < 30; tries++)
            {
                int e = local.Pick(pp.XZ(), rnd); if (e < 0) return; var ed = Game.I.world.edges[e]; var h = rnd.Next(2) == 0 ? new Hop { from = ed.a, to = ed.b, edge = e } : new Hop { from = ed.b, to = ed.a, edge = e }; var p = Vector2.Lerp(R.P(h.from), R.P(h.to), (float)rnd.NextDouble()); float d = (p - pp.XZ()).magnitude; if (d > 92 || d < (first ? 5 : 18) || (!first && d < 55 && Game.I.InView(p.X0Z(), 1.5f))) continue;
                var w = pool.Count > 0 ? pool.Pop() : Walker.Create(transform, Game.I.world.people[0]); w.gameObject.SetActive(true); w.Fresh(); var pm = Game.I.world.Passerby(rnd); w.rig.SetModel(pm); w.Wear(NpcLooks.For(pm, rnd.Next())); w.hop = h; w.side = SideFor(h); w.pace = 1.05f + (float)rnd.NextDouble() * .55f; w.idle = rnd.Next(3) == 0 ? 6 + (float)rnd.NextDouble() * 22 : 0; w.rig.Stand(w.idle > 0 ? Ways[rnd.Next(Ways.Length)] : "Idle"); w.down = w.dodge = w.shift = 0; w.probe = (float)rnd.NextDouble() * .4f; var dir = (R.P(h.to) - R.P(h.from)).normalized; w.transform.position = (p + new Vector2(-dir.y, dir.x) * w.side).X0Z(.05f); w.transform.rotation = Quaternion.LookRotation(w.idle > 0 ? new Vector3(dir.y, 0, -dir.x) * Mathf.Sign(w.side) : dir.X0Z()); w.transform.localScale = Vector3.one; w.Ground(); people.Add(w); Vary(w, ed); return;
            }
        }

        static readonly HashSet<string> Fit_ = new() { "Jersey", "Tshirt", "Hoodie", "Teen", "Alex" }, Hard = new() { "Farmer", "Tshirt", "Striped", "Kurta", "Polo", "SouthKurta" }, Lady = new() { "Saree", "SouthSaree" };
        /// <summary>Not everybody just walks: some run for their health, some carry something, some are on the phone, and many are not alone.</summary>
        void Vary(Walker w, RoadEdge ed)
        {
            if (w.idle > 0 || !StreetLife.I || w.rig.Model.Cameo) return; string id = w.rig.Model.id; float h = Game.I.day.hour, u = (float)rnd.NextDouble(); bool cool = h > 5 && h < 10.5f || h > 16.5f && h < 21;
            if (Fit_.Contains(id) && u < (cool ? .46f : .14f)) { w.pace = 2.75f + (float)rnd.NextDouble() * .5f; return; } if (Lady.Contains(id) && u < .34f || Hard.Contains(id) && u < .22f) { StreetLife.I.Outfit(w, Lady.Contains(id) ? rnd.Next(2) == 0 ? 3 : 4 : rnd.Next(3) == 0 ? 4 : 1 + rnd.Next(2)); w.pace = Mathf.Min(w.pace, 1.2f); return; } if (u > .90f) { StreetLife.I.Outfit(w, 0); w.pace *= .86f; return; } if (u < .56f || ed.width < 2.2f || people.Count >= target) return;
            // a friend, a cousin, husband and wife
            var m = Game.I.world.Passerby(rnd); if (m.Cameo) return; var q = pool.Count > 0 ? pool.Pop() : Walker.Create(transform, m); q.gameObject.SetActive(true); q.Fresh(); q.rig.SetModel(m); q.Wear(NpcLooks.For(m, rnd.Next())); q.hop = w.hop; q.mate = w; q.beside = -Mathf.Sign(w.side) * .62f; q.side = w.side + q.beside; q.pace = w.pace = Mathf.Min(w.pace, 1.25f); q.idle = 0; q.down = q.dodge = q.shift = 0; q.rig.Stand("Idle"); q.transform.SetPositionAndRotation(w.transform.position + w.transform.right * (Vector3.Dot(w.transform.right, Vector3.Cross(w.transform.forward, Vector3.up)) > 0 ? .62f : -.62f), w.transform.rotation); q.transform.localScale = Vector3.one; q.Ground(); people.Add(q);
        }
        /// <summary>Somebody for a scene in the street, and back into the crowd's reserve.</summary>
        public Walker Enlist(PersonModel m, Vector3 at, Vector3 face, string clip) { var w = DropOff(m, at.XZ().X0Z(.3f), NpcLooks.For(m, rnd.Next())); if (!w) return null; w.idle = 1e6f; w.post = w.transform.position; w.postFace = face.XZ().X0Z().normalized; if (w.postFace == Vector3.zero) w.postFace = Vector3.forward; w.transform.rotation = Quaternion.LookRotation(w.postFace); w.transform.position = new Vector3(at.x, w.y, at.z); w.pace = 1.2f; w.rig.Stand(clip); return w; }
        public void Dismiss(Walker w) { if (!w || !people.Remove(w)) return; w.gameObject.SetActive(false); w.job = null; pool.Push(w); }

        /// <summary>What people do who stand about: wait, look round, talk with their hands, argue, make a call.</summary>
        static readonly string[] Ways = { "Idle", "Idle", "LookAround", "LookAround", "Talk", "Talk", "Ask", "Argue", "Call" };

        /// <summary>People near trouble run from it.</summary>
        public void Scare(Vector3 at, float r) { Game.I.animals.Scare(at, r); Game.I.rail.Scare(at, r); foreach (var w in people) if (!w.scripted && !w.outcold) { float d2 = (w.transform.position - at).sqrMagnitude; if (d2 < r * r) { if (w.flee <= 0 || d2 < 18 * 18) Away(w, at); w.flee = Mathf.Max(w.flee, 7 + (float)rnd.NextDouble() * 6); w.idle = 0; w.from = at; } } }
        void Away(Walker w, Vector3 at) { var R = Game.I.roads; var d = R.P(w.hop.to) - R.P(w.hop.from); if (Vector2.Dot(d, w.transform.position.XZ() - at.XZ()) < 0) { w.hop = new Hop { from = w.hop.to, to = w.hop.from, edge = w.hop.edge }; w.side = -w.side; w.shift = -w.shift; } }
        /// <summary>A driver pulled out of a car: runs off, or puts the fists up.</summary>
        public void Throw(PersonModel m, Vector3 at, bool fights, Vector3 dir, Look? look = null)
        {
            if (fights) { var f = Fighter.Spawn(Side.Gang, m, at, Quaternion.LookRotation(-dir), "Fists", 60); if (look is { } fl) f.rig.Wear(fl); f.angry = true; f.stun = .9f; return; }
            var w = DropOff(m, at, look); if (!w) return; w.idle = 0; w.flee = 13; Away(w, at - dir * 3); w.Launch(dir.XZ().X0Z().normalized * 2.4f + Vector3.up * .4f);
        }
        /// <summary>A rider comes off: through the air, and hard hit ones stay down.</summary>
        public void Fling(PersonModel m, Vector3 at, Vector3 vel, float hit, Look? look = null) { var w = DropOff(m, at, look); if (!w) return; w.transform.rotation = Quaternion.LookRotation(vel.XZ().sqrMagnitude > .1f ? vel.XZ().X0Z() : Vector3.forward); w.idle = 0; if (hit > 8.5f && !w.Safe) { w.outcold = w.purse = true; w.down = 1e9f; w.outT = 0; w.col.enabled = false; Game.I.places.Drop(at, "cash", Random.Range(20, 90), w); } w.Launch(vel); }
        /// <summary>Takes away people over the limit, out of sight ones only.</summary>
        public void Thin() { for (int i = people.Count - 1; i >= 0 && people.Count > target; i--) { var w = people[i]; if (w.scripted || w.down > 0 || Game.I.InView(w.transform.position, 2)) continue; w.gameObject.SetActive(false); people.RemoveAt(i); pool.Push(w); } }
        /// <summary>People ahead of a horn step off the road.</summary>
        public void MakeWay(Vehicle v) { foreach (var w in people) { if (w.scripted || w.down > 0) continue; var q = v.transform.InverseTransformPoint(w.transform.position); if (q.z < 0 || q.z > 12 || Mathf.Abs(q.x) > v.model.bounds.extents.x + .8f) continue; w.dodge = .7f; w.hurry = 2.8f; w.dodgeDir = v.transform.right * (q.x >= 0 ? 1 : -1); } }
        /// <summary>A passenger gets out and joins the crowd.</summary>
        public Walker DropOff(PersonModel m, Vector3 at, Look? look = null)
        {
            if (!Game.I.roads.Nearest(at.XZ(), true, out int e, out _)) return null; var ed = Game.I.world.edges[e]; var w = pool.Count > 0 ? pool.Pop() : Walker.Create(transform, m); w.gameObject.SetActive(true); w.Fresh(); w.rig.SetModel(m); w.Wear(look ?? w.rig.Looks); w.hop = new Hop { from = ed.a, to = ed.b, edge = e }; w.side = SideFor(w.hop); w.pace = 1.4f; w.idle = 1.6f; w.down = w.dodge = w.shift = 0; w.transform.position = at; w.transform.localScale = Vector3.one; w.Ground(); people.Add(w); return w;
        }

        /// <summary>
        /// The player is a person like any other: people stay where they stand, and those who walk go round without a fuss. Whoever is leaned on for a while makes a little room, and whoever is run into stumbles and says so.
        /// Running away is for shots, blows and killings only, see Scare.
        /// </summary>
        Vector3 Manners(Walker w, Vector3 p, float dt, bool walking, Vector2 fwd, ref float lean, ref float slow)
        {
            var g = Game.I; var me = g.player; w.bump -= dt; w.yield_ -= dt; w.face -= dt; if (me.vehicle || me.Afloat || me.down || g.home.Shown) return p; var gap = p - me.Spot; if (Mathf.Abs(gap.y) > 1.5f) return p; gap.y = 0; float m = gap.magnitude; if (m > 3.4f) { w.wait = w.way = 0; return p; }
            var off = m > .05f ? gap / m : w.transform.right; bool Free(Vector3 q) => !Physics.CheckSphere(q + Vector3.up * .95f, .2f, Layers.WorldMask); if (w.flee > 0) return p;
            // somebody is in the way: a small curve in good time, slower when it gets tight, a short wait if there is no way round
            if (walking) { var to = -new Vector2(gap.x, gap.z); float z = Vector2.Dot(to, fwd), x = Vector2.Dot(to, new Vector2(fwd.y, -fwd.x)); if (z > .05f && Mathf.Abs(x) < .72f) { if (w.way == 0) { float nat = x >= -.04f ? -1 : 1; var rt = new Vector3(fwd.y, 0, -fwd.x); bool Shut(float sd) => Physics.SphereCast(p + Vector3.up * .8f + rt * (sd * .55f), .3f, fwd.X0Z(), out _, z + 2.4f, 1 << Layers.Prop | 1 << Layers.World | 1 << Layers.Vehicle); w.way = Shut(nat) && !Shut(-nat) ? -nat : nat; } lean += w.way * 1.15f * (1 - z / 3.5f) * Mathf.InverseLerp(.72f, .35f, Mathf.Abs(x)); if (z < 1.3f && Mathf.Abs(x) < .42f) { slow = Mathf.Lerp(.3f, 1, Mathf.InverseLerp(.5f, 1.3f, z)); if ((w.wait += dt) < 2.5f) w.still = 0; } } else w.wait = 0; }
            // touching
            bool into = Vector3.Dot(me.Forward, off) > .45f && GameInput.Move.sqrMagnitude > .05f; if (m < .64f && into)
            {
                if (me.SpeedNow > 3.2f && w.bump <= 0) { w.bump = 2.5f; w.yield_ = .4f; w.face = 1.8f; if (!w.rig.Model.Safe && !w.rig.Acting) w.rig.Play("HitLight", 1.25f, .1f, .85f, Random.value < .5f, false, .1f); g.combat.Sound(Sounds.Any("Cloth"), p + Vector3.up, .6f, 14); g.cam.Dip(.04f); if (Prefs.Talk && !w.rig.Model.Cameo && !w.rig.Model.Young && Time.time > bumpSay) { bumpSay = Time.time + 7; g.hud.Say(w.rig.Model.female ? "Ek didi" : "Ek bhidu", Slang.Pick(Slang.Knocked)); } }
                if ((w.press += dt) > .3f && w.yield_ <= 0) { w.yield_ = .35f; w.face = Mathf.Max(w.face, .9f); }
            }
            else w.press = Mathf.Max(0, w.press - dt * 2);
            if (w.yield_ > 0 && m < .95f) { var side = new Vector3(me.Forward.z, 0, -me.Forward.x); side *= Vector3.Dot(gap, side) >= 0 ? 1 : -1; var q = p + (side * .8f + off * .45f).normalized * (.8f * dt); if (!Free(q)) q = p + off * (.5f * dt); if (Free(q)) w.transform.position = p = q; }
            if (m < .45f) { var q = p + off * Mathf.Min(.45f - m, dt * 1.2f); if (Free(q)) w.transform.position = p = q; }   // never one inside the other
            if (w.face > 0 && !walking) w.Look(-off, dt * .8f); return p;
        }
        float bumpSay;

        /// <summary>The vehicles that somebody could be hit by, looked up once for everybody.</summary>
        (Vehicle v, Vector3 at, Vector3 vel)[] roll = new (Vehicle, Vector3, Vector3)[16]; int rolling;
        void Roll() { rolling = 0; foreach (var v in Vehicle.All) { if (!v.driven && !v.ai) continue; var vel = v.rb.linearVelocity; if (vel.sqrMagnitude < 2.2f) continue; if (rolling == roll.Length) System.Array.Resize(ref roll, rolling * 2); roll[rolling++] = (v, v.transform.position, vel); } }

        bool Move(Walker w, float dt)
        {
            var g = Game.I; var R = g.roads; var p = w.transform.position; w.rig.stride = w.pace < 1.2f ? .94f : 1;
            if (w.outcold && ((w.outT += dt) > (w.purse ? Places.Stay : 60) || !w.purse && w.outT > 18 && !g.InView(p, 1.5f))) { w.down = 0; w.rig.transform.localRotation = Quaternion.identity; w.rig.transform.localPosition = Vector3.zero; return false; }
            if (w.Flying) return w.Soar(dt); if (w.outcold && w.rig.Limp) return true; if (w.rising) { w.down -= dt; if (!w.rig.ActDone) return true; w.rising = false; w.down = w.dodge = 0; w.rig.Settle(w.transform, w.y, .3f); if (w.fights) { var f = Fighter.Spawn(Side.Gang, w.rig.Model, w.transform.position, w.transform.rotation, "Fists", 60); f.rig.Wear(w.rig.Looks); f.angry = true; return false; } return true; }
            if (w.rig.Acting && w.idle <= 0 && w.dodge <= 0) { w.down = 0; w.rig.pose = Pose.Move; w.rig.speed = 0; return true; } if (w.down > 0) { w.down -= dt; w.rig.pose = Pose.Down; w.rig.speed = 0; w.Lie(dt); if (w.dodge > 0) { w.dodge -= dt; w.transform.position += w.dodgeDir * 3.2f * dt * w.dodge; } return true; }
            w.rig.pose = Pose.Move; { var body = w.rig.transform; var tilt = body.localRotation; if (tilt != Quaternion.identity) body.localRotation = Quaternion.Slerp(tilt, Quaternion.identity, dt * 5); var off = body.localPosition; if (off != Vector3.zero) body.localPosition = Vector3.Lerp(off, Vector3.zero, dt * 5); }
            // a vehicle is coming. Only those it would really hit move, each when they notice it: some early, some late, a few not at all. Beside its path people stay, and lean back a little when it is fast
            for (int n = 0; n < rolling; n++)
            {
                var (v, at, vel) = roll[n]; var rel = p - at; if (rel.sqrMagnitude > 900) continue; vel.y = 0; float sp = Mathf.Max(vel.magnitude, .1f); var f = vel / sp; var right = new Vector3(f.z, 0, -f.x); float z = Vector3.Dot(rel, f), x = Vector3.Dot(rel, right), half = v.model.bounds.extents.x, L = v.model.bounds.extents.z, need = half + .30f - Mathf.Abs(x), left = (z - L) / sp; if (z < -L - .2f || Mathf.Abs(rel.y) > 2.5f || left > 2) continue;
                bool spared = v.ai || w.rig.Model.Safe, touch = z < L + .25f && Mathf.Abs(x) < half + .12f; if (need > 0)
                {
                    float notice = spared ? 1.8f : w.dreamy ? .13f : Mathf.Lerp(.8f, 1.4f, w.nerve) * (Vector3.Dot(w.transform.forward, f) > .3f ? .72f : 1); if (sp < 5) notice = Mathf.Max(notice, 1.1f);   // nobody has eyes in the back of the head
                    if (left < notice)
                    {
                        float way = x >= 0 ? 1 : -1; if (z > L && Physics.CheckSphere(p + right * (way * (need + .1f)) + Vector3.up * .95f, .22f, Layers.WorldMask)) way = -way; if (w.dodge <= 0 || w.dodgeDir == Vector3.zero) w.dodgeDir = right * way;
                        w.dodge = Mathf.Max(w.dodge, .16f); w.hurry = Mathf.Clamp(need / Mathf.Max(left - .1f, .1f), 1.3f, spared ? 9 : sp < 5 ? 2.2f : 3.9f); if (spared && touch) { w.transform.position = p + w.dodgeDir * Mathf.Min(sp + 1, 11) * dt; w.rig.speed = 5; return true; }
                        if (!spared && sp > 8 && left < .5f && Prefs.Talk && Time.time > bumpSay && !w.rig.Model.Cameo) { bumpSay = Time.time + 8; g.hud.Say(w.rig.Model.female ? "Ek didi" : "Ek bhidu", Slang.Pick(Slang.Knocked)); }
                    }
                    if (!spared && touch && sp > 3.5f) { w.flee = 10; if (sp > 12) w.Hurt(99, f); else g.wanted.Crime("Public ko uda diya", .2f, p); g.combat.Sound(Sounds.Any("BodyHit"), p, 1, 50); w.Launch(f * sp * .55f + right * ((x >= 0 ? 1 : -1) * 1.4f) + Vector3.up * (1.6f + sp * .14f)); g.PedestrianHit(p, sp); return true; }
                }
                else if (sp > 8 && need > -.35f && left < .5f && w.dodge <= 0) { var q = p + right * ((x >= 0 ? 1 : -1) * .7f * dt); if (!Physics.CheckSphere(q + Vector3.up * .95f, .2f, Layers.WorldMask)) w.transform.position = p = q; if (w.idle > 0 && w.job == null) w.Look(-rel, dt * .7f); }
            }
            // nobody shares a place with anybody else, or with a cart or a car
            // whoever stands holds their ground, whoever walks gives way; companions go round people too, only not round each other
            float give = (1 - Mathf.Exp(-19 * dt)) * (w.idle > 0 && w.goal == null ? .12f : 1); Vector2 here = p.XZ(), fwd2 = w.transform.forward.XZ(), press = Vector2.zero; float lean = 0; bool walking = (w.idle <= 0 || w.goal != null) && w.dodge <= 0; foreach (int n in Solid.Around(here)) { var (q, who) = Solid.Feet[n]; if (ReferenceEquals(who, w)) continue; var d2 = here - q; float m2 = d2.sqrMagnitude; if (m2 < .23f) { float m = Mathf.Sqrt(m2); press += (m > .02f ? d2 / m : new Vector2(fwd2.y, -fwd2.x)) * (.48f - m) * give; } if (walking && !(who is Walker o && (o == w.mate || o.mate == w)) && Vector2.Dot(-d2, fwd2) is > .1f and var z2) { float x2 = Vector2.Dot(-d2, new Vector2(fwd2.y, -fwd2.x)); if (Mathf.Abs(x2) < .5f) lean += (x2 >= -.04f ? -1 : 1) * (1.3f - z2); } }
            bool close = (p - g.FocusPoint).sqrMagnitude < 48 * 48; if (press != Vector2.zero) { press = Vector2.ClampMagnitude(press, dt * 2.4f); var q = p + press.X0Z(); if (!close || !Physics.CheckSphere(q + Vector3.up * .95f, .2f, Layers.WorldMask)) w.transform.position = p = q; }
            if (w.settled && w.job == null) w.settled = false; if (!w.settled && (w.keep -= dt) <= 0)
            {
                w.keep = close ? 0 : .3f; var o = Solid.Out(p, .23f, 1 << Layers.Prop | 1 << Layers.Vehicle, out var by); if (o != Vector3.zero)
                {
                    float hit = 0; Vector3 v3 = Vector3.zero; if (by && by.TryGetComponent<TrafficCar>(out var tc)) { v3 = tc.Loose ? tc.Body.linearVelocity : tc.Fwd * tc.speed; hit = Vector3.Dot(v3, o.normalized); } if (hit > 3.6f && !w.Safe) { g.combat.Sound(Sounds.Any("BodyHit"), p, .9f, 50); w.Launch(v3 * .6f + Vector3.up * 2.2f); return true; } w.transform.position = p = p + (close ? Vector3.ClampMagnitude(o, dt * 5 + .02f) : o);
                }
            }
            float slow = 1; if (!w.scripted) p = Manners(w, p, dt, walking, fwd2, ref lean, ref slow); w.leaning = lean; w.curve = lean != 0 ? 2 : w.curve - dt;
            if (w.dodge > 0) { w.dodge -= dt; var q = p + w.dodgeDir * (w.hurry * dt); if (!Physics.CheckSphere(q + Vector3.up * .9f, .24f, Layers.WorldMask)) w.transform.position = q; w.Look(w.dodgeDir, dt * (w.hurry > 3 ? 1.6f : .9f)); w.rig.speed = w.hurry; return true; }
            if (w.goal != null && w.flee <= 0) { if ((w.probe -= dt) <= 0) { w.probe = .3f; w.Ground(); } return w.OnErrand(ref p, lean, slow, dt); }
            if (w.idle > 0)
            {
                w.idle -= dt; if (w.job != null && w.yield_ <= 0 && w.face <= 0) { var back = (w.post - p).XZ(); if (back.magnitude > .16f) { if (w.bump <= .8f) { var home = back.normalized.X0Z(); p += home * (1.1f * dt); w.transform.position = p; w.Look(home, dt); w.rig.speed = 1.1f; return true; } } else w.Look(w.postFace, dt * .7f); }   // stepped aside for a car or a passer-by: back to what they were doing
                w.rig.speed = w.yield_ > 0 ? .7f : 0; return true;
            }
            if (w.mate) { var b_ = w.mate; if (!b_.gameObject.activeSelf || b_.flee > 0 || b_.outcold || b_.Flying || b_.scripted || b_.job != null || (b_.transform.position - p).sqrMagnitude > 49) w.mate = null; else { if (b_.idle > 0) { w.idle = b_.idle; w.rig.Stand("Talk"); w.rig.speed = 0; return true; } w.hop = b_.hop; w.side = b_.side + w.beside; w.shift = b_.shift; w.pace = b_.pace * Mathf.Clamp(1 + Vector3.Dot(b_.transform.position - p, b_.transform.forward) * .5f, .5f, 1.6f); } }
            w.rig.terrified = w.flee > 0;
            float pace = w.pace; if (w.flee > 0) { w.flee -= dt; pace = 4.1f + w.pace * .5f; } else pace *= slow;
            Vector2 a = R.P(w.hop.from), b = R.P(w.hop.to), d = b - a; float len = d.magnitude; d /= len; var nrm = new Vector2(-d.y, d.x); float s = Vector2.Dot(p.XZ() - a, d);
            if (s > len - .6f)
            {
                if (!R.NextHop(w.hop, rnd, 0, true, out var nx)) { w.hop = new Hop { from = w.hop.to, to = w.hop.from, edge = w.hop.edge }; w.side = -w.side; return true; }
                if (w.flee > 0)
                {   // keep running away from danger instead of looping back into a blast zone
                    var best = nx; float bestDot = Vector2.Dot((R.P(nx.to) - R.P(nx.from)).normalized, (p.XZ() - w.from.XZ()).normalized);
                    for (int t = 0; t < 3; t++) if (R.NextHop(w.hop, rnd, 0, true, out var alt)) { float dt2 = Vector2.Dot((R.P(alt.to) - R.P(alt.from)).normalized, (p.XZ() - w.from.XZ()).normalized); if (dt2 > bestDot) { bestDot = dt2; best = alt; } }
                    nx = best;
                }
                float keep = Mathf.Sign(w.side); w.hop = nx; var ne = R.w.edges[nx.edge]; float ns = SideFor(nx); w.side = ne.oneway && ne.width >= WorldData.Wide ? ns : Mathf.Abs(ns) * keep; if (w.flee <= 0 && rnd.Next(8) == 0) { w.idle = 4 + (float)rnd.NextDouble() * 9; w.rig.Stand(rnd.Next(2) == 0 ? "LookAround" : "LookBehind"); } return true;
            }
            w.probe -= dt; if (w.probe <= 0)
            {
                w.probe = close ? .16f : .28f; w.Ground(); var ahead = w.curve > 0 ? d.X0Z() : w.transform.forward;
                bool block = Physics.SphereCast(p + Vector3.up * .85f - ahead * .15f, .30f, ahead, out var hit, w.flee > 0 ? 2.2f : 1.75f, 1 << Layers.Prop | 1 << Layers.World | 1 << Layers.Vehicle);
                if (block) { float obsSide = Vector3.Dot(hit.point - p, nrm.X0Z()); float avoid = obsSide >= 0 ? -1.8f : 1.8f; w.shift = Mathf.MoveTowards(w.shift, avoid, .9f); }
                else w.shift = Mathf.MoveTowards(w.shift, 0, .3f);
            }
            if (Game.I.rail.Hold(p, d.X0Z(), .3f) < .6f && Game.I.rail.Off(here) > 4.2f) { w.rig.speed = 0; w.last = Vector2.zero; w.still = 0; return true; }   // waits at the phatak
            var tgt = a + d * Mathf.Min(s + 1.8f, len) + nrm * (w.side + w.shift); var to = (tgt - p.XZ()).X0Z().normalized; if (lean != 0) to = (to + new Vector3(to.z, 0, -to.x) * Mathf.Clamp(lean * .8f, -1.1f, 1.1f)).normalized;
            if (w.last != Vector2.zero && dt > 0) { float went = Vector2.Dot(here - w.last, d); w.still = went < pace * dt * .25f ? w.still + dt : Mathf.Max(0, w.still - dt * 2); } w.last = here; if (w.still > 1.4f) { w.still = -.8f; if (++w.tries % 3 == 0) { w.hop = new Hop { from = w.hop.to, to = w.hop.from, edge = w.hop.edge }; w.side = -w.side; w.shift = 0; } else w.shift = Mathf.Clamp(w.shift + (w.tries % 2 == 0 ? 1.4f : -1.4f), -2.6f, 2.6f); w.probe = 1.2f; }
            var next = p + to * pace * dt;
            if (Game.I.rail.Off(next.XZ()) < 4.9f && Game.I.rail.Off(here) >= 4.9f && Game.I.rail.TrainNear(next)) { next = p; w.shift = Mathf.MoveTowards(w.shift, -w.side, dt * 3); }
            if (close && Physics.CheckSphere(next + Vector3.up * .95f, .22f, Layers.SolidMask)) { next = p; w.shift = Mathf.MoveTowards(w.shift, -w.side, dt * 2.5f); }
            p = next; p.y = Mathf.MoveTowards(p.y, w.y, dt * 1.5f); w.transform.position = p; w.Look(to, dt); w.rig.speed = pace; return true;
        }
    }
}
