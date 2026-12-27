using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>One AI vehicle: pure-pursuit steering along the lane, keeps its distance, honks, gets shoved when hit.</summary>
    public class TrafficCar : MonoBehaviour
    {
        Spec spec; [System.NonSerialized] public int slot; public Hop hop, next; public bool hasNext; public float speed, half, len, stuck, ignore, loose, laneNoise, evade, passAt; public int lane, passes; public string id; Rigidbody rb; VehicleVisual vis; public AudioSource horn; float tone = 1; public Sounds.Engine eng; Light head; float nextHonk; float yaw; public Vector3 pos; float lean; HumanRig rider; public HumanRig second; public Look? RiderLook => rider ? rider.Looks : null; public bool runner; public float halt, panic, yield, hp = 100; public Color? paint; int beat; float seenGap = 99, jam, brace; bool seenPlayer; Walker inFront; public int crashes; public PersonModel DriverModel => rider ? rider.Model : Game.I.world.Driver();
        public Vector3 Fwd => new(Mathf.Sin(yaw * Mathf.Deg2Rad), 0, Mathf.Cos(yaw * Mathf.Deg2Rad));

        public static TrafficCar Create(string id, Transform root)
        {
            var w = Game.I.world; var m = w.Vehicle(id); var g = new GameObject("Traffic_" + id) { layer = Layers.Vehicle }; g.transform.parent = root; var c = g.AddComponent<TrafficCar>(); c.id = id; c.spec = Spec.Of(id); c.Room = id is "Bus" or "Truck" ? WorldData.Wide : 4.6f; c.vis = VehicleVisual.Create(m, g.transform); if (m.paints.Length > 1) { c.paint = m.paints[Random.Range(0, m.paints.Length)]; c.vis.Tint(c.paint.Value); } var b = m.bounds; c.half = b.extents.x; c.len = b.extents.z;
            var bc = g.AddComponent<BoxCollider>(); bc.size = new Vector3(Mathf.Max(.4f, b.size.x), b.max.y - .22f, b.size.z); bc.center = new Vector3(b.center.x, .22f + (b.max.y - .22f) / 2, b.center.z); bc.sharedMaterial = Game.I.slick; c.rb = g.AddComponent<Rigidbody>(); c.rb.mass = Spec.Of(id).mass; c.rb.isKinematic = true; c.rb.interpolation = RigidbodyInterpolation.Interpolate; c.rb.angularDamping = 1.5f; c.rb.linearDamping = .5f; c.rb.centerOfMass = new Vector3(0, .3f, 0);
            var s = Spec.Of(id); if (s.showRider) { c.rider = HumanRig.Create(w.Driver(), c.vis.body, "Driver"); c.rider.Seat(s.seat * m.scale); c.rider.pose = s.pose; if (Vehicle.BikePeg(id, out var pg)) c.rider.pegs = pg * m.scale - c.rider.transform.localPosition; if (s.twoWheel && Random.value < .34f) { c.second = HumanRig.Create(w.Pillion(), c.vis.body, "Pillion"); c.second.Seat(s.back * m.scale); c.second.pose = Pose.Pillion; } }
            c.horn = g.AddComponent<AudioSource>(); c.tone = Sounds.HornPitch(id) * Random.Range(.95f, 1.05f); c.horn.playOnAwake = false; c.horn.spatialBlend = 1; Sounds.Rolloff(c.horn, 4, 60, 128); c.horn.volume = (Sounds.Bhopu(id) ? .20f : .26f) * Prefs.Effects; c.eng = new Sounds.Engine(g, s, 1, 42, .5f);
            var l = new GameObject("Head"); l.transform.SetParent(g.transform, false); l.transform.localPosition = new Vector3(0, .75f, b.max.z + .05f); l.transform.localRotation = Quaternion.Euler(8, 0, 0); c.head = l.AddComponent<Light>(); c.head.type = LightType.Spot; c.head.spotAngle = 70; c.head.range = 26; c.head.intensity = 130; c.head.color = new Color(1, .9f, .72f); c.head.enabled = false; return c;
        }

        /// <summary>How far a person at this point is from the body work.</summary>
        public float Reach(Vector3 p) { var l = transform.InverseTransformPoint(p); return new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - half), Mathf.Max(0, Mathf.Abs(l.z) - len)).magnitude; }
        void Toot() { if (horn.isPlaying) return; horn.clip = Sounds.Toot(id); horn.pitch = tone * Random.Range(.99f, 1.01f); horn.volume = (Sounds.Bhopu(id) ? .20f : .26f) * Prefs.Effects; horn.Play(); }
        public void Honk() { if (Time.time < nextHonk) return; Toot(); nextHonk = Time.time + Random.Range(1.2f, 4); }
        /// <summary>Hit by a bullet or a blast: the driver puts the foot down, and in the end leaves the burning car.</summary>
        public void Shot(float d, bool mine) { hp -= d / Mathf.Clamp(spec.mass / 1000, .6f, 3.2f); if (runner && hp < 70) loose = 1; panic = 9; halt = 0; if (hp > 0) return; var g = Game.I; var who = DriverModel; var at = transform.position; var v = g.traffic.Take(this); if (!v) return; g.crowd.Throw(who, v.ExitPoint(), false, -Fwd, RiderLook); v.hp = .01f; v.Damage(5, mine); }

        Vector2 Off(Hop h) { var d = (Game.I.roads.P(h.to) - Game.I.roads.P(h.from)).normalized; float m = Mathf.Max(0, Game.I.world.edges[h.edge].width / 2 - half - .1f); return new Vector2(-d.y, d.x) * (evade > 0 && evade < 5 ? Mathf.Clamp(passAt, -m, m) : half > 1.1f ? Mathf.Clamp(Game.I.roads.Lane(h.edge, lane), -m, m) : Game.I.roads.Lane(h.edge, lane) + laneNoise + (yield > 0 ? .9f : 0)); }
        /// <summary>Picks the side of the road with room to get past whatever the player left in the way.</summary>
        void PickSide(Vector3 what) { var R = Game.I.roads; Vector2 a = R.P(hop.from), d = (R.P(hop.to) - a).normalized; float m = Mathf.Max(0, Game.I.world.edges[hop.edge].width / 2 - half - .1f), x = Vector2.Dot(what.XZ() - a, new Vector2(-d.y, d.x)), g = half + 1.6f, l = Mathf.Clamp(x + g, -m, m), r = Mathf.Clamp(x - g, -m, m), dl = Mathf.Abs(l - x), dr = Mathf.Abs(r - x); passAt = dl >= dr - .05f ? l : r; }
        public void BackOff(Vector3 what) { evade = 6.6f; stuck = 0; PickSide(what); }
        public void Place(Hop h, float t, System.Random r) { hop = h; var R = Game.I.roads; Vector2 a = R.P(h.from), b = R.P(h.to); var p = Vector2.Lerp(a, b, t) + Off(h); pos = p.X0Z(.045f); yaw = Mathf.Atan2(b.x - a.x, b.y - a.y) * Mathf.Rad2Deg; speed = 3; stuck = loose = ignore = evade = halt = panic = yield = jam = brace = 0; runner = false; inFront = null; vis.Fresh(); hp = 100; seenGap = 99; rb.isKinematic = true; transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0)); rb.position = pos; rb.rotation = transform.rotation; hasNext = R.NextHop(h, r, Room, false, out next); }
        float Room;
        /// <summary>Engines are only heard close by, so only those play.</summary>
        public void Hear(float d2, float dt) { if (d2 > 46 * 46) { if (eng.On) eng.Stop(); return; } eng.Play(); eng.Set(Mathf.Clamp01(speed / spec.top), speed < 1 ? 0 : .35f, 1, dt); }

        /// <summary>Advances the driver. Returns false when the road ends and the car should be recycled.</summary>
        public bool Step(float dt, Traffic tr)
        {
            var R = Game.I.roads; if (runner) { panic = 1; halt = yield = 0; ignore = 1; if (loose > 0 && brace <= 0) { tr.Spill(this); return true; } } if (loose > 0)
            {
                loose -= dt; brace -= dt; if (loose > 0) return true; if (transform.up.y < .6f) { if (Game.I.InView(transform.position, 4)) { tr.Abandon(this, Vector3.zero); return true; } return false; } rb.isKinematic = true; pos = transform.position; pos.y = .045f; yaw = transform.eulerAngles.y; speed = 0;
            }
            if (!runner && Game.I.rail.Patient(pos)) { stuck = jam = 0; evade = 0; if (ignore > 0) ignore = 0; }
            if (evade <= 0 && !runner) foreach (var q in Game.I.animals.Big) { if (!q.lying) continue; var rel = q.transform.position - pos; float z = Vector3.Dot(rel, Fwd), x = rel.x * Fwd.z - rel.z * Fwd.x; if (z > 0 && z < 15 + len && Mathf.Abs(x) < half + 1.1f) { evade = 4.9f; PickSide(q.transform.position); } }   // a cow at rest is driven round in good time
            if (evade > 0) { evade -= dt; if (evade > 5) { var back = pos - Fwd * 1.7f * dt; if (!tr.Behind(this) && !tr.Meets(this, back, yaw, out _, out _)) { pos = back; vis.Spin(-1.7f * dt, 0); } rb.MovePosition(pos); return true; } }
            Vector2 a = R.P(hop.from), b = R.P(hop.to), d = b - a; float L = d.magnitude; d /= L; var o = Off(hop); var p = pos.XZ(); float s = Vector2.Dot(p - a - o, d), look = 2.6f + speed * .55f; if (s > L - Mathf.Min(1.2f, L * .4f)) { if (!hasNext) { if (!runner) return false; next = new Hop { from = hop.to, to = hop.from, edge = hop.edge }; } hop = next; hasNext = R.NextHop(hop, tr.rnd, Room, false, out next); return true; }
            Vector2 tgt = a + o + d * Mathf.Min(s + look, L); float turn = 0; if (hasNext) { var nd = (R.P(next.to) - R.P(next.from)).normalized; float ang = Vector2.Angle(d, nd); if (s + look > L) tgt = Vector2.Lerp(tgt, b + Off(next) + nd * (s + look - L), .9f); turn = ang * Mathf.InverseLerp(16, 4, L - s); }
            float width = Game.I.world.edges[hop.edge].width, top = Mathf.Min(spec.top * .72f, width >= WorldData.Wide ? 9.5f : 5.6f) * (.85f + lane * .12f), want = Mathf.Lerp(top, 2.8f, Mathf.InverseLerp(12, 70, turn)); if (panic > 0) { panic -= dt; top = runner ? Mathf.Lerp(12.5f, 3.5f, Mathf.InverseLerp(70, 170, (pos - Game.I.player.Pos).magnitude)) : spec.top * .9f; want = Mathf.Lerp(top, 5, Mathf.InverseLerp(12, 70, turn)); } if (yield > 0) { yield -= dt; want = Mathf.Min(want, 3); }
            // far away, looking ahead a few times a second is enough
            bool close = tr.near(this); if (++beat % (close ? 2 : 5) == 0) seenGap = tr.Gap(this, Mathf.Max(7, speed * 1.8f + 4), out seenPlayer, out inFront); else seenGap -= speed * dt; float gap = seenGap; bool byPlayer = seenPlayer; if (halt > 0) { halt -= dt; want = 0; }
            if (speed > 1 && gap < 9 && Random.value < dt * .1f) Honk(); if (byPlayer && evade <= 0 && tr.blockerStill && gap > 1.5f && speed > .5f) { evade = 4.9f; PickSide(tr.blocker); } want = Mathf.Min(want, Mathf.Max(0, (gap - (tr.tight ? .7f : 1.1f)) * 1.1f)); if (!runner) want = Mathf.Min(want, Mathf.Max(0, Game.I.rail.Hold(pos, Fwd, len) - .4f) * .9f); if (ignore > 0) { ignore -= dt; if (!runner && panic <= 0) want = Mathf.Min(want, 2.4f); }
            speed = Mathf.MoveTowards(speed, want, dt * (want < speed ? 9 : panic > 0 ? 5 : 2.6f)); if (speed < .3f) { stuck += dt; if (byPlayer && Time.time > nextHonk && stuck > 1.2f) { Toot(); nextHonk = Time.time + Random.Range(1.4f, 4.5f); } if (byPlayer && stuck > 4.5f && evade <= 0) { evade = 6.6f; stuck = 0; PickSide(tr.blocker); } if (inFront && stuck > 1.3f) { inFront.StepAside(Fwd, pos); if (stuck > 1.6f) Honk(); } if (!byPlayer && stuck > 2.2f) { ignore = 2.6f; stuck = 0; } if (halt <= 0) jam += dt; if (jam > 8 && !byPlayer && evade <= 0) { evade = 6.4f; jam = 3; passes++; PickSide(pos + Fwd * (len + 2)); } if ((jam > 7 || passes > 2) && !Game.I.InView(pos, 5) || jam > 6 && (pos - Game.I.FocusPoint).sqrMagnitude > 42 * 42) return false; } else { stuck = Mathf.Max(0, stuck - dt * 2); if (speed > 2) { jam = Mathf.Max(0, jam - dt * 2); if (jam <= 0) passes = 0; } }
            var to = tgt - p; float hy = Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg, err = Mathf.DeltaAngle(yaw, hy), rate = Mathf.Clamp(err * 3.4f, -115, 115) * Mathf.Clamp01(speed / 2.5f); float yaw1 = yaw + rate * dt; var to1 = pos + Quaternion.Euler(0, yaw1, 0) * Vector3.forward * (speed * dt); if (!tr.Meets(this, to1, yaw1, out var other, out var solid)) { yaw = yaw1; pos = to1; } else { if (speed > 4.4f && (other || solid)) { tr.Smash(this, other, solid); return true; } speed = Mathf.Min(speed, .25f); if (!tr.Meets(this, pos, yaw1, out _, out _)) yaw = yaw1; } lean = Mathf.Lerp(lean, spec.twoWheel ? speed < .4f ? 4.5f : Mathf.Clamp(-rate * speed * .1f, -30, 30) : 0, dt * 5); if (rider && spec.twoWheel) { rider.foot = Mathf.MoveTowards(rider.foot, speed < .4f ? 1 : 0, dt * 3); rider.tilt = -lean; }
            rb.MovePosition(pos); rb.MoveRotation(Quaternion.Euler(0, yaw, 0)); if (!spec.twoWheel) { float acc = (speed - lastV) / dt; lastV = speed; nod = Mathf.Lerp(nod, Mathf.Clamp(-acc * .34f, -1.6f, 2.4f), dt * 6); lean = Mathf.Lerp(lean, Mathf.Clamp(rate * speed * .0052f, -3.2f, 3.2f), dt * 5) + (Mathf.PerlinNoise(pos.x * .7f + 50, pos.z * .7f + 50) - .5f) * .16f * Mathf.Clamp01(speed / 4); } if (close) vis.body.localRotation = Quaternion.Euler(nod, 0, lean); vis.Spin(speed * dt, Mathf.Clamp(err, -30, 30), false, close); return true;   // nobody sees from 75 m whether a wheel turns
        }
        public void Lights(bool on) { if (head.enabled != on) head.enabled = on; }
        public bool Loose => loose > 0; public bool Two => spec.twoWheel;

        public Rigidbody Body => rb; public VehicleVisual Visual => vis;
        /// <summary>Hands the car over to physics just before a hit, so that both sides feel the other's real weight.</summary>
        public void Brace() { if (Loose) return; rb.isKinematic = false; rb.linearVelocity = Fwd * speed; rb.angularVelocity = Vector3.zero; loose = .7f; brace = .7f; }

        void OnCollisionEnter(Collision c)
        {
            if (!isActiveAndEnabled) return; float v = c.relativeVelocity.magnitude; var o = c.rigidbody; bool ground = c.contactCount > 0 && Mathf.Abs(c.GetContact(0).normal.y) > .8f; if (ground || v < 1.6f) return; var g = Game.I; var at = c.contactCount > 0 ? c.GetContact(0).point : transform.position + Vector3.up * .6f; var n = c.contactCount > 0 ? c.GetContact(0).normal : -Fwd;
            if (o && o.gameObject.layer != Layers.Vehicle) return; if (!o && (!Loose || v < 4)) return; if (!Loose) { rb.isKinematic = false; rb.linearVelocity = Fwd * speed * .5f + (o && !o.isKinematic ? o.linearVelocity * Mathf.Clamp(o.mass / (o.mass + rb.mass), .15f, .85f) : Vector3.zero); }
            bool mine = o && g.player.vehicle && o == g.player.vehicle.rb; if (mine && v > 5.5f) g.wanted.Crime("Thok ke bhaaga", v > 9 ? .25f : .1f, transform.position); Crumple(at, n, v, mine);
        }
        /// <summary>What a hit does: bodywork, driver, and how long the car takes to get going again.</summary>
        public void Crumple(Vector3 at, Vector3 n, float v, bool mine)
        {
            if (Time.time - lastHit < .25f) return; lastHit = Time.time; crashes++; var g = Game.I; var s = spec; brace = 0; loose = v > 4.5f ? 3 : 1.2f; if (v > 5.5f) g.crowd.Scare(at, Mathf.Clamp(v * 2.2f, 14, 30)); g.combat.Wreckage(at, n, v, paint ?? new Color(.16f, .16f, .17f)); if (!s.twoWheel) vis.Dent(at, n, v); Toot(); panic = 0;
            if (s.twoWheel) { if (v > 2.6f) g.traffic.Spill(this); return; } hp -= Mathf.Max(0, v - 4) * 5 / Mathf.Clamp(s.mass / 1000, .6f, 3); if (runner) return; if (hp < 35 || v > 11) g.traffic.Abandon(this, n); else if (id == "AutoRickshaw" && v > 8) g.traffic.Abandon(this, n);
        }
        float lastHit, lastV, nod;
    }

    public class Traffic : MonoBehaviour
    {
        public const int Most = 84; public int target = Most; RoadGraph.Near local; Vector3 focus; public bool near(TrafficCar c) => (c.pos - focus).sqrMagnitude < 75 * 75; public readonly List<TrafficCar> cars = new(); public readonly System.Random rnd = new(5); float t; [System.NonSerialized] public Vector3 blocker; [System.NonSerialized] public bool blockerStill; bool first = true; readonly List<TrafficCar> pool = new();
        static readonly (string, float)[] Mix = { ("AutoRickshaw", .25f), ("Vespa", .12f), ("Ola", .115f), ("Motorbike", .12f), ("Scooter", .04f), ("Taxi", .07f), ("Alto", .02f), ("Tiago", .018f), ("Brezza", .018f), ("Nano", .012f), ("Sonata", .01f), ("Thar", .015f), ("Carry", .02f), ("MiniTruck", .025f), ("Dzire", .026f), ("WagonR", .024f), ("Eeco", .02f), ("Ertiga", .02f), ("Maruti800", .02f), ("Fortuner", .016f), ("Virtus", .016f), ("Bus", .015f), ("Truck", .01f) };
        static readonly string[] Lanes = { "AutoRickshaw", "AutoRickshaw", "Vespa", "Ola" };

        void FixedUpdate()
        {
            if (!Game.I || Game.I.state == GameState.Loading) return; float dt = Time.fixedDeltaTime; var pp = focus = Game.I.FocusPoint; if (Game.I.home.Shown) pp.y = 0; Look(); bool night = Game.I.day.Night > .3f;
            for (int i = cars.Count - 1; i >= 0; i--) { if (i >= cars.Count) continue; var c = cars[i]; bool ok = c.Step(dt, this); if (!c.gameObject.activeSelf) { if (c.slot < seen.Length) seen[c.slot].kind = Nobody; continue; } Seen(ref seen[c.slot], c); float d = (c.pos - pp).sqrMagnitude; if (!ok || d > 215 * 215 && !c.runner) { seen[c.slot].kind = Nobody; c.gameObject.SetActive(false); cars.Remove(c); pool.Add(c); } else { c.Lights(night && d < 52 * 52); c.Hear(d, dt); } }
            t -= dt; if (t > 0 && !first) return; t = .2f; int want = first ? target : 2; for (int k = 0; k < want && cars.Count < target; k++) { inLanes = 0; foreach (var c in cars) if (Game.I.world.edges[c.hop.edge].width < WorldData.Wide) inLanes += Spec.Of(c.id).twoWheel ? .5f : 1; TrySpawn(pp); } first = false;
        }

        // ---- where everybody is. Read once at the start of a step: every driver used to ask Unity for every person, car and cow anew
        const byte Nobody = 0, Driver = 1, Parked = 2, Creature = 3, Person = 4; struct Body { public float x, y, z, fx, fz, half, len, tall; public byte kind; public bool player, still; } Body[] seen = new Body[512]; Walker[] who = new Walker[512]; Vehicle[] whose = new Vehicle[512]; int bodies;
        static void Seen(ref Body b, TrafficCar q) { var p = q.Loose ? q.transform.position : q.pos; var f = q.Loose ? q.transform.forward : q.Fwd; b.x = p.x; b.y = p.y; b.z = p.z; b.fx = f.x; b.fz = f.z; b.half = q.half; b.len = q.len; b.kind = Driver; b.player = b.still = false; }
        void Put(Vector3 p, Vector3 f, float half, float len, byte kind, bool player = false, bool still = false, Walker w = null, Vehicle v = null, float tall = 0) { if (bodies == seen.Length) { System.Array.Resize(ref seen, bodies * 2); System.Array.Resize(ref who, bodies * 2); System.Array.Resize(ref whose, bodies * 2); } ref var b = ref seen[bodies]; b.x = p.x; b.y = p.y; b.z = p.z; b.fx = f.x; b.fz = f.z; b.half = half; b.len = len; b.tall = tall; b.kind = kind; b.player = player; b.still = still; who[bodies] = w; whose[bodies] = v; bodies++; }
        void Look()
        {
            var g = Game.I; bodies = 0; foreach (var c in cars) { c.slot = bodies; Put(default, default, 0, 0, Driver); Seen(ref seen[c.slot], c); } foreach (var v in Vehicle.All) { var e = v.model.bounds.extents; Put(v.transform.position, v.transform.forward, e.x, e.z, Parked, true, v.rb.linearVelocity.sqrMagnitude < .3f, null, v, v.fallen ? e.y : e.x); }
            foreach (var q in g.animals.Big) Put(q.transform.position, q.transform.forward, q.lying ? .55f : .75f, q.lying ? 1.05f : .75f, Creature); if (g.player && !g.player.vehicle) Put(g.player.transform.position, default, .4f, .3f, Creature, true); foreach (var f in Fighter.All) if (!f.dead) Put(f.transform.position, default, .2f, .3f, Creature); foreach (var w in g.crowd.people) if (!w.outcold || w.outT < 20) { var p = w.transform.position; if ((p - focus).sqrMagnitude < 110 * 110) Put(p, default, .24f, .3f, Person, false, false, w); }
        }

        /// <summary>A stock of every model, enough for any mixture. Making one takes as long as half a picture, so that is done before the game begins.</summary>
        int stocked; void Update()
        {
            if (stocked >= Mix.Length + 2 || first || !Game.I || Game.I.state == GameState.Loading) return; var (id, share) = stocked < Mix.Length ? Mix[stocked] : (stocked == Mix.Length ? "Bus" : "Truck", .03f); int have = 0; foreach (var q in cars) if (q.id == id) have++; foreach (var q in pool) if (q.id == id) have++;
            if (have >= Mathf.CeilToInt(Most * share * 1.25f) + 1) { stocked++; return; } var c = TrafficCar.Create(id, transform); c.gameObject.SetActive(false); pool.Add(c);
        }

        /// <summary>How full the small lanes are: a scooter counts half, so that they stay busy but can be driven through.</summary>
        float inLanes;
        void TrySpawn(Vector3 pp)
        {
            var R = Game.I.roads; local ??= new RoadGraph.Near(R, R.driveEdges, 185, e => e.width >= WorldData.Wide ? 2.4f : e.width >= 4.6f ? .5f : .2f); for (int tries = 0; tries < 24; tries++)
            {
                int e = local.Pick(pp.XZ(), rnd); if (e < 0) return; var ed = Game.I.world.edges[e]; if (ed.width < WorldData.Wide && inLanes >= 28) continue; bool rev = !ed.oneway && ed.width >= WorldData.Wide && rnd.Next(2) == 0; var h = new Hop { from = rev ? ed.b : ed.a, to = rev ? ed.a : ed.b, edge = e }; float f = .15f + (float)rnd.NextDouble() * .6f; var p = Vector2.Lerp(R.P(h.from), R.P(h.to), f).X0Z(); float d = (p - pp).magnitude;
                if (d > 180 || d < (first ? 22 : 45) || (!first && d < 130 && Game.I.InView(p, 4))) continue; if (Crowded(p, d < 110 ? 7.2f : 9)) continue;
                double q = rnd.NextDouble(); string id = "Taxi"; foreach (var (n, w) in Mix) { q -= w; if (q <= 0) { id = n; break; } } if (ed.width < WorldData.Wide && !Spec.Of(id).twoWheel) id = Lanes[rnd.Next(4)]; else if (ed.width >= WorldData.Wide && rnd.NextDouble() < .35 && cars.FindAll(c1 => c1.id is "Bus" or "Truck").Count < 4) id = rnd.Next(5) < 3 ? "Bus" : "Truck";   // cars start on the wide roads, gullies get autos and bikes
                int pi = pool.FindIndex(x => x.id == id); if (pi < 0 && !first && Time.timeSinceLevelLoad > 20) { bool two = Spec.Of(id).twoWheel, narrow = ed.width < WorldData.Wide; int off = pool.Count > 0 ? rnd.Next(pool.Count) : 0; for (int i = 0; i < pool.Count && pi < 0; i++) { var x = pool[(i + off) % pool.Count]; if (x.id is not ("Bus" or "Truck") && (two ? Spec.Of(x.id).twoWheel : !narrow || x.id == "AutoRickshaw")) pi = (i + off) % pool.Count; } } TrafficCar c; if (pi >= 0) { c = pool[pi]; pool.RemoveAt(pi); c.gameObject.SetActive(true); } else c = TrafficCar.Create(id, transform);
                c.lane = rnd.Next(2); c.laneNoise = ((float)rnd.NextDouble() - .5f) * .3f; c.Place(h, f, rnd); cars.Add(c); return;
            }
        }
        /// <summary>Turns a car in traffic into one that anyone can drive, in the same place and colour.</summary>
        public Vehicle Take(TrafficCar c)
        {
            if (!cars.Remove(c)) return null; c.runner = false; var at = c.transform.position; at.y = Mathf.Max(0, at.y - .04f); var rot = Quaternion.Euler(0, c.transform.eulerAngles.y, 0); var v = Vehicle.Spawn(c.id, at, rot); v.visual.Inherit(c.Visual); v.rb.linearVelocity = c.Fwd * Mathf.Min(c.speed, 6); v.hp = Mathf.Clamp(c.hp, 1, 100); if (c.paint.HasValue) { v.paint = c.paint; v.visual.Tint(c.paint.Value); } c.gameObject.SetActive(false); pool.Add(c); return v;
        }
        /// <summary>The rider comes off, and the bike is left lying.</summary>
        public void Spill(TrafficCar c)
        {
            var who = c.DriverModel; var look = c.RiderLook; var f = c.Fwd; bool phys = !c.Body.isKinematic; var vel = phys ? c.Body.linearVelocity : f * c.speed; if (vel.magnitude > 9) vel = vel.normalized * 9; var seat = c.transform.position + Vector3.up * .7f; var side = Random.value < .5f ? c.transform.right : -c.transform.right; bool run = c.runner; var v = Take(c); if (!v) return; v.rb.linearVelocity = vel; v.Topple(side);
            Game.I.crowd.Fling(who, seat + side * -.3f + f * .3f, vel * .75f + f * 1.2f - side * 1.4f + Vector3.up * (1.8f + vel.magnitude * .16f), run ? 0 : vel.magnitude, look);
            if (c.second) Game.I.crowd.Fling(c.second.Model, seat + side * -.3f - f * .7f, vel * .6f - side * 1.8f + Vector3.up * (1.5f + vel.magnitude * .12f), run ? 0 : vel.magnitude * .8f, c.second.Looks);
        }
        /// <summary>Too badly hit to drive on: the wreck stays where it is and the driver climbs out.</summary>
        public void Abandon(TrafficCar c, Vector3 n)
        {
            var who = c.DriverModel; bool phys = !c.Body.isKinematic; var vel = phys ? c.Body.linearVelocity : Vector3.zero; var av = phys ? c.Body.angularVelocity : Vector3.zero; var rot = c.transform.rotation; float hp = Mathf.Clamp(c.hp, 12, 34); var v = Take(c); if (!v) return; v.transform.rotation = v.rb.rotation = rot; v.rb.linearVelocity = vel; v.rb.angularVelocity = av; v.hp = hp; StartCoroutine(Out(v, who));
        }
        System.Collections.IEnumerator Out(Vehicle v, PersonModel who) { yield return new WaitForSeconds(Random.Range(1.4f, 2.6f)); if (!v || v.driven || v.wreck) yield break; var at = v.ExitPoint(); Game.I.crowd.Throw(who, at, !who.Safe && who.moves && v.byPlayer && Random.value < .3f, (at - v.transform.position).normalized); }

        /// <summary>True when a car moving here would go into another one deeper than it already is. Nothing on the road passes through anything else.</summary>
        public bool Meets(TrafficCar c, Vector3 to, float yaw, out TrafficCar other, out Vehicle solid)
        {
            other = null; solid = null; Vector2 a = to.XZ(), a0 = c.pos.XZ(), f = new(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)), f0 = Solid.Flat(c.Fwd); float r = c.len + 6;
            for (int i = 0; i < bodies; i++)
            {
                ref var q = ref seen[i]; if (q.kind is not (Driver or Parked) || i == c.slot) continue; float dx = q.x - a.x, dz = q.z - a.y; if (dx * dx + dz * dz > r * r || q.kind == Parked && Mathf.Abs(q.y - to.y) > 2) continue; var b = new Vector2(q.x, q.z); var bf = Solid.Flat(new Vector3(q.fx, 0, q.fz)); bool car = q.kind == Driver; float mine = car ? c.half + .04f : c.half, w = car ? q.half + .04f : q.tall, l = car ? q.len + .1f : q.len, d = Solid.Depth(a, f, mine, c.len + .1f, b, bf, w, l);
                if (d > 0 && d > Solid.Depth(a0, f0, mine, c.len + .1f, b, bf, w, l) + .0005f) { if (car) { foreach (var o in cars) if (o.slot == i) other = o; if (!other) continue; } else if (!(solid = whose[i])) continue; return true; }
            }
            return false;
        }
        /// <summary>One vehicle runs into another at speed: from here on it is up to physics.</summary>
        public void Smash(TrafficCar a, TrafficCar b, Vehicle v)
        {
            float rel = b ? (a.Fwd * a.speed - (b.Loose ? b.Body.linearVelocity : b.Fwd * b.speed)).magnitude : (a.Fwd * a.speed - v.rb.linearVelocity).magnitude; a.Brace(); if (b) { b.Brace(); var at = (a.pos + a.Fwd * a.len + b.pos) / 2 + Vector3.up * .6f; float ma = a.Body.mass, mb = b.Body.mass; b.Body.linearVelocity += a.Fwd * rel * ma / (ma + mb) * .8f; a.Body.linearVelocity *= Mathf.Clamp01((ma - mb * .4f) / (ma + mb)); var n = -a.Fwd; a.Crumple(at, n, rel, false); if (b.isActiveAndEnabled) b.Crumple(at, -n, rel, false); }
            else { v.rb.WakeUp(); v.rb.linearVelocity += a.Fwd * rel * a.Body.mass / (a.Body.mass + v.spec.mass) * .8f; var at = a.pos + a.Fwd * a.len + Vector3.up * .6f; v.Struck(at, a.Fwd, rel, false); a.Crumple(at, -a.Fwd, rel, false); }
        }
        /// <summary>Close to the player's vehicle in a jam, cars stand nearer to each other.</summary>
        public bool tight => cars.Count > 70;
        /// <summary>Someone who has to be caught: rides on without stopping, on the roads near a place.</summary>
        public TrafficCar Runner(string id, Vector3 near)
        {
            var R = Game.I.roads; if (!R.Nearest(near.XZ(), false, out int e, out _)) return null; var ed = Game.I.world.edges[e]; var h = new Hop { from = ed.a, to = ed.b, edge = e }; if (((R.P(ed.b) - Game.I.player.Pos.XZ()).sqrMagnitude < (R.P(ed.a) - Game.I.player.Pos.XZ()).sqrMagnitude)) h = new Hop { from = ed.b, to = ed.a, edge = e };
            var c = TrafficCar.Create(id, transform); c.lane = 0; c.Place(h, .4f, rnd); c.runner = true; c.speed = 8; cars.Add(c); return c;
        }
        /// <summary>The horn works: whoever is ahead moves over, and whoever stands nose to nose backs off.</summary>
        public void MakeWay(Vehicle v)
        {
            foreach (var c in cars) { var q = v.transform.InverseTransformPoint(c.pos); if (c.runner || q.z < 0 || q.z > 18 || Mathf.Abs(q.x) > 4) continue; if (Vector3.Dot(c.Fwd, v.transform.forward) > -.2f) c.yield = 2; else if (c.speed < 1 && c.evade <= 0 && q.z < 11) c.BackOff(v.transform.position); else if (c.evade <= 0) c.halt = Mathf.Max(c.halt, 1.6f); }
        }
        /// <summary>Traffic pulls over for a siren.</summary>
        public void PullOver(Vector3 at, Vector3 fwd) { foreach (var c in cars) { var d = c.pos - at; if (d.sqrMagnitude < 34 * 34 && Vector3.Dot(d, fwd) > -4) c.yield = 1.6f; } }
        bool Crowded(Vector3 p, float r) { foreach (var c in cars) if ((c.transform.position - p).sqrMagnitude < r * r) return true; foreach (var v in Vehicle.All) if ((v.transform.position - p).sqrMagnitude < r * r) return true; return false; }

        /// <summary>For the tests: takes the cars away that stand in the lane ahead.</summary>
        public void Away(Transform from, float far, float wide) { for (int i = cars.Count - 1; i >= 0; i--) { var c = cars[i]; var q = from.InverseTransformPoint(c.pos); if (q.z < -2 || q.z > far || Mathf.Abs(q.x) > wide) continue; c.gameObject.SetActive(false); cars.RemoveAt(i); pool.Add(c); } }
        /// <summary>Keeps the road free in front of the home screen's camera: cars in the picture wait further back, the others go. cut: the camera has only just come here.</summary>
        public void KeepClear(Vector3 eye, bool cut)
        {
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                var c = cars[i]; var to = eye - c.pos; to.y = 0; float d = to.magnitude; if (d > 15) continue; if (d < 8 && cut || !Game.I.InView(c.pos, 3)) { c.gameObject.SetActive(false); cars.RemoveAt(i); pool.Add(c); }
                else if (Vector3.Dot(c.Fwd, to) > 0) c.halt = Mathf.Max(c.halt, .5f);
            }
        }
        /// <summary>Takes away cars over the limit, out of sight ones only.</summary>
        public void Thin() { for (int i = cars.Count - 1; i >= 0 && cars.Count > target; i--) { var c = cars[i]; if (c.runner || (c.pos - Game.I.FocusPoint).sqrMagnitude < 45 * 45 || Game.I.InView(c.pos, 5)) continue; c.gameObject.SetActive(false); cars.Remove(c); pool.Add(c); } }
        public bool Behind(TrafficCar c) { foreach (var q in cars) if (q != c) { var d = q.transform.position - c.pos; float z = Vector3.Dot(d, c.Fwd); if (z < 0 && z > -c.len - q.len - 1.2f && d.sqrMagnitude < 90 && Mathf.Abs(Vector3.Dot(d, new Vector3(c.Fwd.z, 0, -c.Fwd.x))) < c.half + q.half) return true; } return false; }

        /// <summary>Clear distance ahead of a car, measured in its own frame.</summary>
        public float Gap(TrafficCar c, float range, out bool byPlayer, out Walker ahead)
        {
            float best = range + 4, wide = c.half + (c.evade > 0 ? .02f : .12f); bool pl = false, people = near(c), others = c.ignore <= 0 || !c.runner && c.panic > 0; int man = -1; var f = c.Fwd; var o = c.pos; for (int i = 0; i < bodies; i++)
            {
                ref var q = ref seen[i]; float dx = q.x - o.x, dz = q.z - o.z, z = dx * f.x + dz * f.z; if (z < .3f || z > range + c.len + 8 || q.kind == Nobody || i == c.slot) continue; float x = Mathf.Abs(dx * f.z - dz * f.x); if (x > wide + 8 || Mathf.Abs(q.y - o.y) > 3) continue; float hw = q.half, hl = q.len;
                if (q.kind == Person) { if (!people) continue; } else if (q.kind == Driver && !others) continue; else if (q.fx != 0 || q.fz != 0) { float dot = q.fx * f.x + q.fz * f.z; if (q.kind == Driver && dot < -.7f) continue; float al = Mathf.Abs(dot); hw = Mathf.Lerp(q.len, q.half, al); hl = Mathf.Lerp(q.half, q.len, al); }
                if ((z -= c.len + hl) > range || x > wide + hw) continue; z = Mathf.Max(0, z); if (z >= best) continue; best = z; pl = q.player; man = q.kind == Person ? i : -1; if (pl) { blocker = new Vector3(q.x, q.y, q.z); blockerStill = q.still; }
            }
            byPlayer = pl; ahead = man >= 0 ? who[man] : null; return best;
        }
    }
}
