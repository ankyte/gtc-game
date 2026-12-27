using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>The roofs one can fly from, the rising air over the city, and the rings on the ground that pay for a good landing.</summary>
    public class Roofs : MonoBehaviour
    {
        public class Spot { public Vector3 roof, street, target, pack; public Quaternion turn; public string name; public float height; public GameObject bag; public float gone; }
        public readonly List<Spot> spots = new(); public readonly List<Vector3> thermals = new(); public Spot from; GameObject ring; readonly List<GameObject> signs = new(); static readonly string[] Names = { "Udaan Point", "Patang Tower", "Hawa Mahal Chhat", "Cheel Ghar", "Baadal Building", "Oonchi Dukaan", "Aasmaan Heights" };

        void Start()
        {
            var w = Game.I.world; var tall = new List<(Vector3 p, float h)>(); Vector2 lo = Vector2.one * 1e9f, hi = -lo; foreach (var q in w.region) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
            for (float x = lo.x; x < hi.x; x += 7) for (float z = lo.y; z < hi.y; z += 7) { if (!w.Inside(new Vector2(x, z)) || !Physics.Raycast(new Vector3(x, 160, z), Vector3.down, out var h, 159, Layers.WorldMask) || h.point.y < 13 || h.normal.y < .97f) continue; if (Flat(h.point, 2.4f)) tall.Add((h.point, h.point.y)); }
            tall.Sort((a, b) => b.h.CompareTo(a.h)); foreach (var (p, h) in tall)
            {
                if (spots.Count >= Names.Length) break; bool near = false; foreach (var s in spots) if ((s.roof - p).XZ().magnitude < 190) near = true; if (near || !Door(p, out var street)) continue; spots.Add(new Spot { roof = p, street = street, height = h, name = Names[spots.Count] });
            }
            foreach (var s in spots) { s.target = Ring(s.roof); signs.Add(Sign(s)); Lay(s); } var r = new System.Random(12); for (int i = 0; i < 400 && thermals.Count < 13; i++) { var q = new Vector2(Mathf.Lerp(lo.x, hi.x, (float)r.NextDouble()), Mathf.Lerp(lo.y, hi.y, (float)r.NextDouble())); if (!w.Inside(q)) continue; bool near = false; foreach (var t in thermals) if ((t.XZ() - q).magnitude < 150) near = true; if (!near) thermals.Add(q.X0Z()); }
            ring = Jobs.Beacon(new Color(.36f, .95f, .55f, .34f), 6.5f, 34); ring.transform.parent = transform; ring.SetActive(false); Debug.Log($"roofs: {spots.Count} of {tall.Count} flat places, heights {string.Join(" ", spots.ConvertAll(s => s.height.ToString("0")))}");
        }
        static bool Flat(Vector3 p, float r) { foreach (var o in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }) if (!Physics.Raycast(p + o * r + Vector3.up * 3, Vector3.down, out var h, 3.6f, Layers.WorldMask) || Mathf.Abs(h.point.y - p.y) > .5f) return false; return !Physics.CheckSphere(p + Vector3.up * 1.6f, 1.1f, Layers.WorldMask); }
        /// <summary>A free place on the street near the foot of the building.</summary>
        static bool Door(Vector3 p, out Vector3 street)
        {
            street = default; float best = 34; for (int i = 0; i < 32; i++) for (float d = 5; d < 34; d += 2) { var q = p.XZ() + new Vector2(Mathf.Cos(i * .19635f), Mathf.Sin(i * .19635f)) * d; if (d >= best) break; var at = q.X0Z(.1f); if (Physics.CheckCapsule(at + Vector3.up * .6f, at + Vector3.up * 1.7f, .45f, Layers.SolidMask)) continue; if (!Game.I.roads.Nearest(q, true, out int e, out var on) || (on - q).magnitude > Game.I.world.edges[e].width / 2 + 2.5f) continue; if (Physics.Raycast(at + Vector3.up * 3, Vector3.up, 30, Layers.WorldMask)) continue; best = d; street = at; break; } return best < 34;
        }
        /// <summary>Somewhere wide and open to come down, a good flight away.</summary>
        static Vector3 Ring(Vector3 roof)
        {
            var g = Game.I; float best = -1e9f; var at = roof; foreach (int e in g.roads.driveEdges) { var ed = g.world.edges[e]; if (ed.width < WorldData.Wide) continue; var c = ((g.roads.P(ed.a) + g.roads.P(ed.b)) / 2).X0Z(.05f); float d = (c - roof).XZ().magnitude; if (d < 150 || d > 420) continue; float open = 0; for (int i = 0; i < 8; i++) if (!Physics.Raycast(c + Vector3.up * 5, Quaternion.Euler(0, i * 45, 0) * Vector3.forward, 14, Layers.WorldMask)) open++; float s = open * 30 - Mathf.Abs(d - roof.y * 8); if (s > best) { best = s; at = c; } } return at;
        }
        static GameObject Sign(Spot s) { var g = Jobs.Beacon(new Color(.45f, .8f, 1, .3f), 1.3f, 9); g.transform.position = s.street; return g; }

        /// <summary>How fast the air rises here: over hot ground, where the kites circle, and along the sea front, where the breeze meets the houses.</summary>
        public float Lift(Vector3 p)
        {
            float up = 0; float warm = 1 - Game.I.day.Night * .7f - Game.I.day.Rain * .5f; foreach (var t in thermals) { float d = (t - p).XZ().magnitude; if (d < 46) up = Mathf.Max(up, 3.4f * (1 - d / 46 * d / 46) * warm * Mathf.Clamp01((150 - p.y) / 40)); }
            float s = Shore.Dist(p.XZ(), out _, out _); if (s > -55 && s < 25) up += 1.5f * Mathf.Clamp01(1 - Mathf.Abs(s + 15) / 40) * Mathf.Clamp01((55 - p.y) / 20); return up * Mathf.Clamp01((p.y - 4) / 14);   // close to the ground the air lies still, or nobody could land
        }
        // ---- the backpack on the roof: a military pack with the parachute in it, lit up so that nobody misses it
        Material[] shine; GameObject beam, halo;
        void Lay(Spot s)
        {
            var to = (s.target - s.roof).XZ().X0Z().normalized; float best = -1; s.pack = s.roof + to * 2.1f; s.turn = Quaternion.LookRotation(-to); for (int i = 0; i < 16; i++) foreach (float d in new[] { 3.4f, 2.7f, 2.1f }) { var o = Quaternion.Euler(0, i * 22.5f, 0) * to; var q = s.roof + o * d; if (!Flat(q, .7f) || !Physics.Raycast(q + Vector3.up * 2, Vector3.down, out var h, 3, Layers.WorldMask) || Mathf.Abs(h.point.y - s.roof.y) > .4f || Physics.Linecast(s.roof + Vector3.up, h.point + Vector3.up, Layers.WorldMask)) continue; float good = Vector3.Dot(o, to) + d * .12f; if (good > best) { best = good; s.pack = h.point; s.turn = Quaternion.LookRotation(-o); } }
        }
        public static GameObject Bag(Transform parent, Material[] mats = null) { var d = HeroData.Get; var g = new GameObject("Backpack"); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = d.bag; g.AddComponent<MeshRenderer>().sharedMaterials = mats ?? d.bagMats; return g; }
        void Packs(Player p, float dt)
        {
            if (shine == null) { shine = System.Array.ConvertAll(HeroData.Get.bagMats, m => { var q = new Material(m); q.EnableKeyword("_EMISSION"); q.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission; return q; }); beam = Jobs.Beacon(new Color(1, .74f, .18f, .13f), .34f, 9); beam.transform.parent = transform; halo = Jobs.Beacon(new Color(1, .78f, .2f, .55f), .62f, .07f); halo.transform.parent = transform; }
            Spot near = null; float d0 = 60 * 60; foreach (var s in spots) { if (s.gone > 0) s.gone -= dt; bool there = s.gone <= 0 && !p.Packed && !p.Gliding && (s.pack - p.Pos).sqrMagnitude < 90 * 90; if (there && !s.bag) { s.bag = Bag(transform, shine); s.bag.transform.SetPositionAndRotation(s.pack - Vector3.up * .02f, s.turn); s.bag.transform.localScale = Vector3.one * .86f; } if (s.bag && s.bag.activeSelf != there) s.bag.SetActive(there); float d = (s.pack - p.Pos).sqrMagnitude; if (there && d < d0) { d0 = d; near = s; } }
            bool on = near != null; if (beam.activeSelf != on) { beam.SetActive(on); halo.SetActive(on); } if (!on) return; float beat = .5f + .5f * Mathf.Sin(Time.time * 4.2f); var glow = new Color(1, .56f, .08f) * (.02f + .17f * beat); foreach (var m in shine) m.SetColor("_EmissionColor", glow); beam.transform.position = near.pack; halo.transform.position = near.pack + Vector3.up * .02f; halo.transform.localScale = new Vector3(1 + .18f * beat, 1, 1 + .18f * beat);
        }
        /// <summary>Bends down, takes the pack by its strap and swings it onto the back.</summary>
        IEnumerator TakePack(Player p, Spot s)
        {
            var g = Game.I; var to = (s.pack - p.transform.position).XZ().X0Z(); p.Face(to.sqrMagnitude > .01f ? to.normalized : p.transform.forward); var walk = p.Near(s.pack - to.normalized * .62f); while (walk.MoveNext()) yield return walk.Current; p.Face((s.pack - p.transform.position).XZ().X0Z().normalized); p.rig.Play("Pick", 3.1f, .03f, .62f, false, true, .2f); while (p.rig.ActAt < .24f && p.rig.Act == "Pick") yield return null; g.combat.Sound(Sounds.Any("Cloth"), s.pack, .7f, 20);
            var bag = s.bag ? s.bag : s.bag = Bag(transform, shine); beam.SetActive(false); halo.SetActive(false); s.bag = null; s.gone = 1e9f; from = s; bag.GetComponent<MeshRenderer>().sharedMaterials = HeroData.Get.bagMats; var at = bag.transform.position; var turn = bag.transform.rotation; p.Packed = true; p.pack = bag; float t = 0; while (t < 1)
            {   // up from the floor, round the shoulder, onto the back
                t = Mathf.Min(1, t + Time.deltaTime / .8f); var (bp, br) = p.OnBack(); var hand = p.rig.Hand(1).position + Vector3.down * .5f; float a = Mathf.SmoothStep(0, 1, t * 2), b = Mathf.SmoothStep(0, 1, t * 2 - 1); bag.transform.SetPositionAndRotation(Vector3.Lerp(Vector3.Lerp(at, hand, a), bp, b), Quaternion.Slerp(turn, br, Mathf.SmoothStep(0, 1, t))); bag.transform.localScale = Vector3.one * Mathf.Lerp(.86f, Player.PackSize, t); yield return null;
            }
            p.Wear(bag); g.combat.Sound(Sounds.Any("Cloth"), p.transform.position, .8f, 20); g.Sound(Synth.Blip, .5f); p.rig.StopAct(.3f); g.hud.Banner("Parachute on", "Jump off the edge"); g.hud.Toast($"In the air: {GameInput.Name(Act.Accept)} opens the parachute");
        }
        /// <summary>The parachute has been used: another pack waits on that roof after a while.</summary>
        public void Used() { foreach (var s in spots) if (s.gone > 1e6f) s.gone = 6; }

        public (string, System.Action)? Use(Player p)
        {
            var at = p.transform.position; foreach (var s in spots)
            {
                if (!p.Packed && s.gone <= 0 && (at - s.pack).sqrMagnitude < 1.7f * 1.7f && (at - s.pack).sqrMagnitude < (at - s.roof).sqrMagnitude) return ("Take the parachute", () => p.Do(TakePack(p, s))); if ((at - s.street).sqrMagnitude < 2.6f * 2.6f) return ($"Go up to the roof, {s.height:0} m", () => p.StartCoroutine(Stairs(p, s, true))); if ((at - s.roof).sqrMagnitude < 1.7f * 1.7f) return ("Take the stairs down", () => p.StartCoroutine(Stairs(p, s, false)));
            }
            return null;
        }
        IEnumerator Stairs(Player p, Spot s, bool up)
        {
            var g = Game.I; if (g.home.Busy) yield break; g.Sound(Sounds.Any("DoorOpen"), .6f); yield return g.home.Fade(() => { p.Teleport((up ? s.roof : s.street) + Vector3.up * .12f); var look = (up ? s.pack - s.roof : s.street - s.roof).XZ().X0Z().normalized; p.Face(look); g.cam.yaw = Quaternion.LookRotation(look).eulerAngles.y; g.cam.pitch = 12; g.cam.Snap(); if (up) from = s; }, .35f); if (up) { g.hud.Banner(s.name, $"{s.height:0} metres up"); if (!p.Packed) g.hud.Toast("Take the backpack, then jump off the edge"); }
        }
        void Update()
        {
            var p = Game.I.player; if (!p) return; Packs(p, Time.deltaTime); bool fly = p.Gliding && from != null; if (ring.activeSelf != fly) ring.SetActive(fly); if (fly) ring.transform.position = from.target; foreach (var s in signs) { bool on = !p.Gliding && (s.transform.position - p.Pos).sqrMagnitude < 90 * 90; if (s.activeSelf != on) s.SetActive(on); }
        }
        /// <summary>Money for coming down near the ring.</summary>
        public void Landed(Vector3 at, float secs, float metres, bool well)
        {
            var g = Game.I; if (from == null) return; float d = (at - from.target).XZ().magnitude; int pay = !well ? 0 : d < 3 ? 400 : d < 8 ? 250 : d < 16 ? 120 : 0; g.save.flights++; g.save.bestFlight = Mathf.Max(g.save.bestFlight, metres); string how = $"{metres:0} m in {secs:0} s"; if (pay > 0) { g.Earn(pay); g.Sound(Synth.Fanfare, .5f); g.hud.Banner(d < 3 ? "Ekdum bullseye!" : "Mast landing!", $"{how}, {Jobs.Rs(pay)}"); } else g.hud.Toast(well ? how : $"{how}. Landing thodi kharab thi"); from = null;
        }
    }

    /// <summary>Under a gliding parachute: it always sinks through the air, so height comes only from air that rises faster.</summary>
    public partial class Player
    {
        public bool Gliding { get; private set; } public float Climb { get; private set; } public float AirSpeed { get; private set; } public float Height { get; private set; } Chute wing; float bank, flyT, flown, vs, brakeN; Vector3 airV; AudioSource wind; Vector2 pull;
        public Roofs roofs => Game.I.roofs; /// <summary>The parachute is on the back.</summary>
        public bool Packed; internal GameObject pack; public const float PackSize = .78f;
        public void Do(IEnumerator e) => Begin(e); public IEnumerator Near(Vector3 p) => WalkTo(null, p.XZ().X0Z(transform.position.y), 1.2f);
        /// <summary>Where the pack hangs: the frame against the back, the lid a little below the neck.</summary>
        public (Vector3, Quaternion) OnBack() { var b = rig.Back; return (b.TransformPoint(new Vector3(0, -.38f, -.135f)), b.rotation * Quaternion.Euler(-3, 0, 0)); }
        public void Wear(GameObject bag) { pack = bag; var (p, r) = OnBack(); bag.transform.SetParent(rig.Back, true); bag.transform.SetPositionAndRotation(p, r); bag.transform.localScale = Vector3.one * PackSize; }
        void Unpack() { if (!Packed) return; Packed = false; if (pack) Destroy(pack); pack = null; if (roofs) roofs.Used(); }
        /// <summary>How far down it is to whatever is below.</summary>
        float Clearance() => Physics.Raycast(transform.position + Vector3.up * .5f, Vector3.down, out var h, 300, Layers.SolidMask) ? h.distance - .5f : transform.position.y - Shore.Level;
        /// <summary>Pulls the handle: the cloth streams out, catches the air and stops the fall with a jerk.</summary>
        public void OpenChute()
        {
            var g = Game.I; if (Gliding || vehicle || down || !Packed) return; Gliding = true; cc.enabled = false; aiming = rig.aiming = false; flyT = flown = 0; bank = 0; AirSpeed = Mathf.Max(3, spd); vs = vy; rig.pose = Pose.Move; rig.feet = false; rig.speed = 0; rig.bank = 0; spd = 0; wing = Chute.Open(this); g.combat.Sound(Sounds.Any("Flap"), transform.position + Vector3.up * 3, 1, 60); if (!wind) { wind = gameObject.AddComponent<AudioSource>(); wind.loop = true; wind.spatialBlend = 0; wind.playOnAwake = false; wind.clip = Resources.Load<AudioClip>("Audio/WindHigh"); wind.volume = 0; } wind.Play(); g.cam.Retarget(); opened = false;
        }
        bool opened;
        void Glide(Game g, float dt)
        {
            candidate = null; var inp = g.Playing ? GameInput.Move : Vector2.zero; flyT += dt; float bar = Mathf.Max(0, inp.y), brake = Mathf.Max(0, -inp.y); brakeN = Mathf.MoveTowards(brakeN, brake, dt * 2.4f);
            // the speed settles slowly; pulled brakes trade it for height, once
            float trim = Mathf.Lerp(Mathf.Lerp(9.6f, 13.6f, bar), 6.2f, brakeN), was = AirSpeed; AirSpeed = Mathf.MoveTowards(AirSpeed, trim, dt * (brakeN > .3f ? 2.6f : 1.7f)); float swap = (was - AirSpeed) / Mathf.Max(dt, .001f) * AirSpeed / 9.81f * .55f; bank = Mathf.Lerp(bank, inp.x * 38, 1 - Mathf.Exp(-1.9f * dt)); float turn = Mathf.Tan(bank * Mathf.Deg2Rad) * 9.81f / Mathf.Max(5, AirSpeed) * Mathf.Rad2Deg * 1.05f; face = Quaternion.Euler(0, turn * dt, 0) * face; face.y = 0; face.Normalize();
            float rise = roofs.Lift(transform.position), rough = (Mathf.PerlinNoise(Time.time * .7f, 3) - .5f) * .9f, sink = 1.7f + bar * bar * 1.6f + brakeN * .7f + (1 / Mathf.Cos(bank * Mathf.Deg2Rad) - 1) * 3.2f; float to = rise - sink + swap + rough; float full = wing.Fill; if (full < .15f) vs -= 9.8f * dt * (1 - full * 5); else vs = Mathf.Lerp(vs, to, 1 - Mathf.Exp(-(vs < -6 ? 6.5f : 3) * Mathf.Sqrt(full) * dt)); if (!opened && full > .5f) { opened = true; g.cam.Dip(.22f); g.cam.Shake(.22f); g.combat.Sound(Sounds.Any("Flap"), transform.position + Vector3.up * 4, 1, 60); } Climb = Mathf.Lerp(Climb, vs, dt * 3); airV = face * AirSpeed + Vector3.up * vs;
            var p = transform.position; var step = airV * dt; flown += step.XZ().magnitude; float d = Shore.Dist((p + step).XZ(), out var on, out var outw); if (d > 420) face = Vector3.Slerp(face, -outw.X0Z(), dt * 1.4f).normalized; Height = Clearance(); wind.volume = Mathf.Lerp(wind.volume, g.state == GameState.Playing ? (.12f + AirSpeed / 13 * .36f) * Prefs.City : 0, dt * 3); wind.pitch = .8f + AirSpeed * .025f; wing.Fly(bank, bar - brakeN, AirSpeed, inp.x, brakeN, dt);
            { float swing = opened ? Mathf.Sin(flyT * 3.1f) * 13 * Mathf.Exp(-Mathf.Max(0, flyT - .6f) * .9f) : 0; pull = Vector2.Lerp(pull, new Vector2(Mathf.Clamp01(brakeN + Mathf.Max(0, -inp.x)), Mathf.Clamp01(brakeN + Mathf.Max(0, inp.x))), 1 - Mathf.Exp(-6 * dt)); rig.pulls = pull; var wantRot = Quaternion.LookRotation(face) * Quaternion.Euler((bar - brakeN) * 8 - swing, 0, -bank * .8f); transform.rotation = Quaternion.Slerp(transform.rotation, wantRot, 1 - Mathf.Exp(-6.5f * dt)); } if (full > .12f && rig.Act != "Hang") rig.Play("Hang", 1, 0, 1e9f, false, false, .65f); rig.speed = 0; prompt = Height < 7 && vs < 0 && opened && brakeN < .3f && d < 0 ? $"{GameInput.Name(Act.Back)}   Brake to land softly" : "";
            // water, ground, walls
            if (d > 2 && p.y + step.y < Shore.Water(p, d) + .35f) { bool open_ = opened; Fold(false); Unpack(); IntoWater(open_ ? airV * .5f : airV); return; }
            const int Mask = Layers.SolidMask; bool touch = Physics.SphereCast(p + Vector3.up * 1.05f, .42f, step.normalized, out var h, step.magnitude + .06f, Mask) && (flyT > .5f || h.normal.y < .5f) || vs < .2f && Physics.Raycast(p + Vector3.up * .8f, Vector3.down, out h, .85f - Mathf.Min(0, step.y), Mask); if (touch && !(d > 2 && h.point.y < .3f))   // over the sea the flat ground of the map does not count
            {
                float hard = Mathf.Max(0, -vs), fast = AirSpeed; if (h.normal.y > .62f) { bool well = hard < 4.6f && fast < 12.2f; Fold(true); Unpack(); transform.position = h.point + Vector3.up * .04f; transform.rotation = Quaternion.LookRotation(face); roofs.Landed(h.point, flyT, flown, well); if (!well) { Thrown(face * fast * .7f + Vector3.up * 1.2f, 4 + (hard - 3) * 5 + Mathf.Max(0, fast - 10) * 3); return; } cc.enabled = true; vy = -3; spd = Mathf.Min(fast * .6f, 4); airT = 0; if (hard > 2.2f || spd < 1.6f) { slip = spd; rig.Play("Land", 1.2f, hard > 3 ? .24f : .3f, .95f, false, true, .16f); } else rig.StopAct(.22f); g.cam.Dip(.1f + hard * .03f); au.PlayOneShot(Sounds.Step(transform.position)); Sound3("BodyFall", .25f); return; }
                Fold(true); if (opened) Unpack(); var back = Vector3.ProjectOnPlane(h.normal, Vector3.up).normalized; transform.position = p + back * .35f; Thrown(back * 2.2f + Vector3.up * -1, Mathf.Max(3, (fast - 4) * 4)); return;
            }
            transform.position = p + step; if (g.Playing && flyT > 1.5f && GameInput.Use) { Fold(false); Unpack(); cc.enabled = true; vy = vs; spd = AirSpeed * .8f; airT = .3f; }   // let go
        }
        void Sound3(string set, float vol) => Game.I.combat.Sound(Sounds.Any(set), transform.position, vol, 25);
        /// <summary>The wing comes down behind.</summary>
        void Fold(bool ground) { Gliding = false; if (wing) wing.Drop(ground); wing = null; if (wind) wind.Stop(); rig.pose = Pose.Move; rig.pulls = pull = Vector2.zero; if (rig.Act == "Hang") rig.StopAct(.3f); Climb = 0; prompt = ""; transform.rotation = Quaternion.LookRotation(face); }
    }

    /// <summary>The parachute from the backpack: camouflage cloth over two bundles of lines anchored to the harness shoulders.</summary>
    [DefaultExecutionOrder(50)]
    public class Chute : MonoBehaviour
    {
        Transform cloth; float open, bank, pitch, fall, steer, brake; Vector3 left; bool gone; Mesh m; Vector3[] v0, v; Player man; AudioSource flap; const float Size = 1, Bar = .06f; Vector3 grip;
        /// <summary>How much of the cloth has caught the air, 0 to 1.</summary>
        public float Fill => Mathf.InverseLerp(.27f, 1, open);
        public static Chute Open(Player man)
        {
            var g = new GameObject("Parachute"); var w = g.AddComponent<Chute>(); w.man = man; var d = HeroData.Get; w.cloth = new GameObject("Cloth").transform; w.cloth.SetParent(g.transform, false); w.cloth.localPosition = Vector3.down * Bar; w.m = Instantiate(d.canopy); w.m.MarkDynamic(); w.v0 = w.m.vertices; w.v = (Vector3[])w.v0.Clone(); w.cloth.gameObject.AddComponent<MeshFilter>().sharedMesh = w.m; w.cloth.gameObject.AddComponent<MeshRenderer>().sharedMaterials = d.canopyMats;
            w.flap = g.AddComponent<AudioSource>(); w.flap.clip = Resources.Load<AudioClip>("Audio/FlapLoop"); w.flap.loop = true; w.flap.spatialBlend = .4f; Sounds.Rolloff(w.flap, 3, 40, 80); w.flap.volume = .1f * Prefs.Effects; w.flap.Play(); w.grip = w.Anchor(); w.LateUpdate(); return w;
        }
        Vector3 Anchor() => man.rig.Back.TransformPoint(new Vector3(0, .14f, -.06f));
        public void Fly(float b, float p, float speed, float s, float br, float dt) { bank = Mathf.Lerp(bank, b, dt * 3.4f); pitch = Mathf.Lerp(pitch, p * 9, dt * 2.5f); steer = Mathf.Lerp(steer, s, dt * 5); brake = br; flap.volume = (.05f + .012f * speed + br * .08f + (1 - Fill) * .3f) * Prefs.Effects; }
        void LateUpdate()
        {
            float dt = Time.deltaTime; if (gone)
            {   // empty cloth sinks behind and folds up
                fall += dt; left.y -= dt * 2.4f; left *= Mathf.Exp(-dt * 1.2f); transform.position += left * dt; transform.rotation *= Quaternion.Euler(-34 * dt, 0, 12 * dt); float k = Mathf.SmoothStep(0, 1, fall / 2.4f); transform.localScale = new Vector3(Mathf.Lerp(1, .3f, k), Mathf.Lerp(1, .42f, k), Mathf.Lerp(1, .5f, k)); if (fall > 2.5f) Destroy(gameObject); return;
            }
            if (!man) { Destroy(gameObject); return; } open = Mathf.MoveTowards(open, 1, dt / .95f); float line = Mathf.SmoothStep(0, 1, open / .3f), o = Fill, wide = 1 - Mathf.Pow(1 - o, 2.2f), snap = 1 + .12f * Mathf.Sin(Mathf.Clamp01(o * 1.05f) * Mathf.PI); var yaw = Quaternion.Euler(0, man.transform.eulerAngles.y, 0); var tilt = yaw * Quaternion.Euler(pitch - (1 - o) * 58, 0, -bank);
            grip = Anchor(); transform.SetPositionAndRotation(grip, tilt); transform.localScale = new Vector3(Mathf.Lerp(.10f, 1, wide) * snap, Mathf.Lerp(.08f, 1, line), Mathf.Lerp(.22f, 1, wide)) * Size;
            // the back edge comes down where a line is pulled; the cloth ripples, more while it opens
            float t = Time.time; for (int i = 0; i < v.Length; i++) { var p = v0[i]; if (p.y > 4.3f) { float c = Mathf.Clamp01((1.62f - p.z) / 3.5f), side = p.x / 3.55f, pl = Mathf.Clamp01(brake + Mathf.Max(0, steer * side)) * c * c * c; p.y += -pl * .6f + Mathf.Sin(p.x * 3.3f + t * 12 + p.z * 4) * (.014f + .03f * c * c) + (1 - o) * Mathf.Sin(p.x * 4 + t * 23 + p.z * 3) * .25f; } v[i] = p; } m.vertices = v; if ((Time.frameCount & 3) == 0) m.RecalculateNormals();
        }
        public void Drop(bool ground) { gone = true; left = man ? -man.transform.forward * 1.6f + Vector3.up * .7f : Vector3.zero; flap.Stop(); }
        void OnDestroy() { if (m) Destroy(m); }
    }
}
