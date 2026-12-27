using UnityEngine;

namespace GheeTown
{
    /// <summary>Bone layout shared by the mesh baker and the runtime rig. Person faces +Z, feet at y = 0.</summary>
    public static class Skeleton
    {
        public const int Hips = 0, Chest = 1, Head = 2, UArmL = 3, FArmL = 4, UArmR = 5, FArmR = 6, ThighL = 7, ShinL = 8, ThighR = 9, ShinR = 10, FootL = 11, FootR = 12, Count = 13;
        public static readonly string[] Names = { "Hips", "Chest", "Head", "UArmL", "FArmL", "UArmR", "FArmR", "ThighL", "ShinL", "ThighR", "ShinR", "FootL", "FootR" };
        public static readonly int[] Parent = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9, 8, 10 };
    }

    public enum Pose { Move, Sit, Ride, Hail, Air, Down, Scoot, Pillion, Phone, Glide }

    /// <summary>Moves the 13 bones. Walking and running follow <see cref="Gait"/>; the knees bend to reach the planted feet, whatever the person's build. Other poses are plain angles.</summary>
    public partial class HumanRig : MonoBehaviour
    {
        public Pose pose; public float speed; public float stride = 1; public bool carrying; /// <summary>Holds one moment of the step cycle, for checking pictures.</summary>
        public float hold = -1; public int Steps { get; private set; }
        Transform[] b; Vector3 hips; float phase, run, blend, thigh, shin, scale; readonly Quaternion[] straight = new Quaternion[4]; readonly Quaternion[] want = new Quaternion[Skeleton.Count]; Quaternion[] cur; Pose last; SkinnedMeshRenderer smr; bool close; GameObject blob; public PersonModel Model { get; private set; } public SkinnedMeshRenderer Skin => full ? full : smr; public Transform Bone(int i) => b[i]; public Look Looks { get; private set; }

        /// <summary>Weapon in hand. Aiming raises it along the way the body faces; swing runs from 1 to 0 during a punch or a swing of the bat.</summary>
        public bool aiming; public float aimPitch, swing; public GunModel Gun { get; private set; } Transform gun; float aimW; int tick; float saved;
        public void Hold(GunModel g) { if (Gun == g) return; Gun = g; Clench(); Detail(close); if (gun) Destroy(gun.gameObject); gun = null; if (g == null) return; gun = new GameObject(g.id).transform; gun.SetParent(transform, false); gun.gameObject.AddComponent<MeshFilter>().sharedMesh = g.mesh; gun.gameObject.AddComponent<MeshRenderer>().sharedMaterials = g.mats; }
        public Vector3 Muzzle => gun ? gun.TransformPoint(Gun.muzzle) : b[Skeleton.FArmR].position; bool Long => Gun != null && Gun.id is "Smg" or "Shotgun" or "Rifle"; bool Club => Gun != null && Gun.id is "Bat" or "Lathi";

        /// <summary>Skin, clothes and build. The player always keeps the model as it came.</summary>
        public void Wear(Look l) { Looks = l; smr.SetShaderUserValue(l.bits); transform.localScale = l.size; b[Skeleton.Head].localScale = Vector3.one * l.head; }

        public static HumanRig Create(PersonModel model, Transform parent, string name = "Body")
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); var r = g.AddComponent<HumanRig>(); r.b = new Transform[Skeleton.Count];
            for (int i = 0; i < Skeleton.Count; i++)
            {
                var t = new GameObject(Skeleton.Names[i]).transform; int p = Skeleton.Parent[i]; t.SetParent(p < 0 ? g.transform : r.b[p], false); r.b[i] = t;
            }
            r.smr = g.AddComponent<SkinnedMeshRenderer>(); r.smr.bones = r.b; r.smr.rootBone = r.b[0]; r.SetModel(model); r.smr.localBounds = new Bounds(new Vector3(0, -.05f, 0), new Vector3(1.8f, 2.2f, 1.8f));
            r.cur = new Quaternion[Skeleton.Count]; for (int i = 0; i < r.cur.Length; i++) r.cur[i] = Quaternion.identity; r.phase = Random.value; if (model == Game.I.world.people[Game.I.world.player]) r.Dress();
            if (name is "Body" or "HomeHero") r.blob = VehicleVisual.ShadowQuad(g.transform, new Vector3(0, .016f, 0), .74f, .74f, .34f, true);
            return r;
        }

        public void SetModel(PersonModel m)
        {
            Model = m; Wear(m == Game.I.world.people[Game.I.world.player] ? Look.Plain : NpcLooks.Next(m)); for (int i = 0; i < Skeleton.Count; i++) { int p = Skeleton.Parent[i]; b[i].localPosition = m.joints[i] - (p < 0 ? Vector3.zero : m.joints[p]); }
            hips = m.joints[0]; var J = m.joints; thigh = (J[Skeleton.ShinL] - J[Skeleton.ThighL]).magnitude; shin = (J[Skeleton.FootL] - J[Skeleton.ShinL]).magnitude; scale = (thigh + shin) / .84f; Clench(); Detail(false);
            for (int i = 0; i < 2; i++) { int t = i == 0 ? Skeleton.ThighL : Skeleton.ThighR; straight[i * 2] = Quaternion.FromToRotation(J[t + 1] - J[t], Vector3.down); straight[i * 2 + 1] = Quaternion.FromToRotation(J[i == 0 ? Skeleton.FootL : Skeleton.FootR] - J[t + 1], Vector3.down); }   // most models stand with their legs apart
            Measure();
        }
        void Detail(bool near) { close = near; smr.sharedMesh = fist != null ? near ? fist.near : fist.far : near ? Model.near : Model.far; smr.sharedMaterials = near ? Model.nearMats : Model.farMats; }
        /// <summary>0 to 1: holds the phone up in front, looking at it.</summary>
        public float calling; Transform handset; public Transform Cans { get; private set; }
        static Mesh fitted; /// <summary>On two wheels: 1 with the left foot on the road, how far the bike leans to the right, and how far braking pushes the rider forward.</summary>
        public float foot, tilt, crouch; /// <summary>Swinging a leg over the saddle: 1 with the right leg high, -1 with the left.</summary>
        public float mount; /// <summary>Right footpeg/floorboard target in rig local space (left is mirrored).</summary>
        public Vector3? pegs; public void Sway(float secs) => Blend(secs);
        /// <summary>The headphones are modelled wide open. This closes them on the player: 8 cm cups on the ears, the band just clear of the cap. Metres; the result hangs from the top of the cap.</summary>
        static Mesh Fit(Mesh open)
        {
            const float Ear = -.15f, Side = .079f, Depth = .028f, Size = .46f, Thick = .34f, CapMid = -.1f, CapWide = .0935f, CapHigh = .096f;   // his head
            const float CupMid = .09f, CupIn = .095f, BandMid = .2f, BandWide = .15f, BandHigh = .136f, Wide = .3432f;   // the model at its own size
            var m = Instantiate(open); var bb = open.bounds; var foot = new Vector3(bb.center.x, bb.min.y, bb.center.z); var v = m.vertices; var n = m.normals;
            for (int i = 0; i < v.Length; i++)
            {
                var p = (v[i] - foot) * (Wide / bb.size.x); float s = Mathf.Sign(p.x); var cup = new Vector2(s * (Side + (Mathf.Abs(p.x) - CupIn) * Thick), Ear + (p.y - CupMid) * Size);
                var e = new Vector2(p.x / BandWide, (p.y - BandMid) / BandHigh); float r = Mathf.Max(e.magnitude, .01f); e /= r; var band = new Vector2(e.x * CapWide, CapMid + e.y * CapHigh) + e * ((r - 1) * BandHigh * Size);
                var at = Vector2.Lerp(cup, band, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.165f, .215f, p.y))); v[i] = new Vector3(at.x, at.y, Depth + p.z * Size); n[i] = new Vector3(n[i].x / Thick, n[i].y / Size, n[i].z / Size).normalized;
            }
            m.vertices = v; m.normals = n; m.RecalculateBounds(); m.name = "HeadphonesFitted"; return m;
        }
        /// <summary>Gives the player a phone for the hand and headphones for the head.</summary>
        public void Carry(GunModel phone, GunModel cans)
        {
            Transform Make(GunModel g, Transform p) { var t = new GameObject(g.id).transform; t.SetParent(p, false); t.gameObject.AddComponent<MeshFilter>().sharedMesh = g.mesh; t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = g.mats; t.gameObject.SetActive(false); return t; }
            handset = Make(phone, transform); Cans = Make(cans, b[Skeleton.Head]); var v = Model.near.vertices; var h = Model.joints[Skeleton.Head]; float top = 0; foreach (var q in v) top = Mathf.Max(top, q.y);
            Cans.GetComponent<MeshFilter>().sharedMesh = fitted ? fitted : fitted = Fit(cans.mesh); Cans.localPosition = new Vector3(0, top, 0) - h;
        }
        /// <summary>Places the rig so that the hip joint sits at a point, whatever the person's height.</summary>
        public void Seat(Vector3 hip) => transform.localPosition = hip - Vector3.Scale(hips, transform.localScale);

        static Vector3 eye; static int eyeAt = -1; bool casts = true; /// <summary>Less than 1 when the camera zooms in: what is far away then needs to move as smoothly as if it were closer. Goes with squared distances.</summary>
        public static float Zoom { get; private set; } = 1;
        void LateUpdate()
        {
            var cam = Game.I.cam; float q = 0; if (cam) { if (eyeAt != Time.frameCount) { eyeAt = Time.frameCount; eye = cam.transform.position; float h = Mathf.Tan(cam.cam.fieldOfView * .5f * Mathf.Deg2Rad); Zoom = Mathf.Clamp(h * h * 3, .05f, 1); } q = (eye - transform.position).sqrMagnitude; bool near = q < (close ? 15 * 15 : 13 * 13); if (near != close) Detail(near); bool cast = q < (casts ? 36 * 36 : 33 * 33); if (cast != casts) { casts = cast; smr.shadowCastingMode = cast ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; } }   // farther off a person's shadow is one or two dots of the shadow map, but costs as much to draw as the person
            if (blob) { bool showBlob = !Limp && pose is Pose.Move or Pose.Hail or Pose.Sit or Pose.Phone && Act is not ("Skydive" or "Hang" or "Crawl" or "Swim" or "Dive" or "Tread" or "FallIdle" or "Jump" or "Leap") && !(Game.I && Game.I.player && this == Game.I.player.rig && (Game.I.player.Afloat || Game.I.player.Gliding)); if (blob.activeSelf != showBlob) blob.SetActive(showBlob); }
            if (Limp) { Fallen(Time.deltaTime); if (hero) Paint(default, false, Time.deltaTime); return; }
            float dt = Time.deltaTime; if (dt <= 0) return; swing = Mathf.MoveTowards(swing, 0, dt / .42f);
            if (cam && hold < 0)
            {   // people far away or out of sight move with fewer updates
                int every = q < 26 * 26 ? 1 : !Skin.isVisible ? 8 : (q *= Zoom) < 32 * 32 ? 1 : q < 56 * 56 ? 2 : q < 84 * 84 ? 3 : 5; saved += dt; if (every > 1 && (++tick + (GetHashCode() & 7)) % every != 0) return; dt = Mathf.Min(saved, .2f); saved = 0;
            }
            float s = Mathf.Abs(speed), moving = Mathf.Clamp01(s / .7f); run = Mathf.MoveTowards(run, Mathf.InverseLerp(2.5f, 3.1f, s), dt * 5); if (hold >= 0) run = Mathf.InverseLerp(2.5f, 3.1f, s);
            float br = Mathf.Sin(Time.time * 1.7f + b[0].GetHashCode() % 7), al = 0, ar = 0, el = -8, er = -8, inward = 0, spread = 4, tl = 0, tr = 0, kl = 0, kr = 0, lean = 0, head = 0, hz = 0; var pelvis = Quaternion.identity; var at = hips; Quaternion hipQ = Quaternion.identity, chestQ = Quaternion.Euler(br * .8f, 0, 0), headQ = Quaternion.identity; bool legs = false;
            switch (pose)
            {
                case Pose.Move: case Pose.Hail:
                    if (pose == Pose.Hail) { s = moving = 0; }
                    float ankle = Mathf.Clamp(Model.joints[Skeleton.FootL].y / scale, .05f, .15f); Gait.Sample(phase, s / scale, run, moving, ankle, out var L, out var R, out float up, out float length); length *= scale * stride; if (hero) length = HeroStride(s / scale) * scale;
                    if (hold >= 0) phase = hold; else { float old = phase; phase += speed / length * dt; if (moving > .3f && Mathf.Floor(old * 2) != Mathf.Floor(phase * 2)) Steps++; phase = Mathf.Repeat(phase, 1); }
                    // the hip on the forward leg's side goes forward, the side without support drops, and the weight moves over the standing foot
                    // men keep the hips steady and the feet under the hip joints, women step closer to one line
                    bool man = !Model.female; float hipX = Mathf.Abs(Model.joints[Skeleton.ThighL].x) / scale, w = phase * Mathf.PI * 2, c = Mathf.Cos(w), yaw = (man ? Mathf.Lerp(2.5f, 5, run) : Mathf.Lerp(5, 8, run)) * c * moving, roll = -(man ? Mathf.Lerp(.8f, 1.5f, run) : Mathf.Lerp(2.5f, 3.5f, run)) * Mathf.Cos(w - 1.15f) * moving; lean = Mathf.Lerp(2.5f, Mathf.Lerp(7, 11, Mathf.InverseLerp(3, 6.5f, s)), run) * moving;
                    at = new Vector3(hips.x - Mathf.Lerp(man ? .02f : .016f, man ? .012f : .008f, run) * moving * Mathf.Cos(w - 1.8f), hips.y + up * scale - Model.joints[Skeleton.ThighL].y, hips.z); hipQ = Quaternion.Euler(lean * .5f, yaw, roll); float turn = man ? Mathf.Lerp(7, 9, run) * c * moving : yaw * 1.9f; chestQ = Quaternion.Euler(lean * .5f + br * .8f * (1 - run), -turn, -roll * 1.2f); headQ = Quaternion.Euler(-lean * .8f, turn - yaw, roll * .2f);
                    float bankW = bank * moving; roll -= bankW; hipQ = Quaternion.Euler(lean * .5f, yaw, roll); float walkW = man ? Mathf.Clamp(hipX * 1.15f, .1f, .112f) : .055f, width = Mathf.Lerp(man ? walkW + .025f : .08f, Mathf.Lerp(walkW, man ? walkW * .92f : .038f, run), moving) * scale; Reach(0, hipQ, at, new Vector3(-width, L.y * scale, L.z * scale), L.tilt); Reach(1, hipQ, at, new Vector3(width, R.y * scale, R.z * scale), R.tilt); legs = true;
                    // each arm swings with the opposite leg, a little late
                    float sw = Mathf.Cos(w - .25f), A = Mathf.Lerp(Mathf.Lerp(13, 24, Mathf.InverseLerp(.9f, 2.2f, s)), Mathf.Lerp(28, 38, Mathf.InverseLerp(3, 6.5f, s)), run) * moving, back = Mathf.Lerp(3, 12, run) * moving;
                    al = back + A * sw; ar = back - A * sw; float bend = Mathf.Lerp(12 + 6 * moving, 88, run), more = Mathf.Lerp(7, 12, run) * moving; el = -bend + more * sw; er = -bend - more * sw; inward = Mathf.Lerp(0, 20, run); spread = man ? Mathf.Lerp(4, 8, run) : Mathf.Lerp(2 - 2.5f * moving, 5, run);
                    if (carrying) { al = ar = -38; el = er = -52; } if (calling > 0) { ar = Mathf.Lerp(ar, -38, calling); er = Mathf.Lerp(er, -78, calling); headQ = Quaternion.Slerp(headQ, Quaternion.Euler(24 - lean * .8f, 8, 0), calling); }
                    if (pose == Pose.Hail) { ar = -165 + 14 * Mathf.Sin(Time.time * 6); er = -12; spread = 8; }
                    break;
                case Pose.Sit: tl = tr = -84; kl = kr = 80; al = ar = -42; el = er = -38; break;
                case Pose.Ride: tl = tr = -46; kl = kr = 104; al = ar = -66; el = er = -26; lean = 36; hz = 13; spread = 12; head = -31; break;
                case Pose.Scoot: tl = tr = -76; kl = kr = 68; al = ar = -50; el = er = -30; lean = 7; hz = 4; spread = 8; head = -4; break;   // upright, feet on the floorboard
                case Pose.Glide: tl = -68 + br * 2; tr = -62 - br * 2; kl = 48; kr = 40; al = -158; ar = -158; el = er = -30; lean = -12; hz = 6; spread = 16; head = 8; break;   // sitting back in the harness, hands up at the brakes
                case Pose.Pillion: tl = tr = -70; kl = kr = 88; al = ar = -34; el = er = -40; lean = 9; hz = 14; spread = 6; head = -5; break;
                case Pose.Air: al = 26; ar = -42; el = er = -55; spread = 14; lean = 6; Hang(0, -50, 66, 14); Hang(1, 10, 38, 28); legs = true; hipQ = Quaternion.Euler(lean, 0, 0); want[Skeleton.ThighL] = Quaternion.Inverse(hipQ) * want[Skeleton.ThighL]; want[Skeleton.ThighR] = Quaternion.Inverse(hipQ) * want[Skeleton.ThighR]; break;
                case Pose.Down: { bool m = (GetHashCode() & 8) == 0; tl = m ? -3 : -16; tr = m ? -16 : -3; kl = m ? 6 : 34; kr = m ? 34 : 6; al = m ? -4 : 8; ar = m ? 8 : -4; el = m ? -14 : -34; er = m ? -34 : -14; spread = 46; break; }
            }
            if (pose is Pose.Sit or Pose.Ride or Pose.Down or Pose.Scoot or Pose.Pillion or Pose.Glide) { hipQ = Quaternion.Euler(lean, 0, 0); headQ = Quaternion.Euler(head, 0, tilt * .55f); chestQ = Quaternion.Euler(crouch, 0, -tilt * .28f); }
            if (!legs && pegs is { } peg && pose is Pose.Ride or Pose.Scoot)
            {
                float toeTilt = pose == Pose.Ride ? 18f : 0f;
                Reach(1, hipQ, at, new Vector3(peg.x, peg.y, peg.z), toeTilt);
                if (foot < .95f) Reach(0, hipQ, at, new Vector3(-peg.x, peg.y, peg.z), toeTilt);
                if (foot > 0)
                {
                    var plantThigh = Quaternion.Euler(-13 - lean, 0, -15); var plantShin = Quaternion.Euler(10, 0, 9);
                    want[Skeleton.ThighL] = foot >= .95f ? plantThigh : Quaternion.Slerp(want[Skeleton.ThighL], plantThigh, foot);
                    want[Skeleton.ShinL] = foot >= .95f ? plantShin : Quaternion.Slerp(want[Skeleton.ShinL], plantShin, foot);
                    want[Skeleton.FootL] = Quaternion.Slerp(want[Skeleton.FootL], Quaternion.identity, foot);
                }
                legs = true;
            }
            if (!legs) { want[Skeleton.ThighL] = Quaternion.Euler(tl - lean, 0, -hz); want[Skeleton.ThighR] = Quaternion.Euler(tr - lean, 0, hz); want[Skeleton.ShinL] = Quaternion.Euler(kl, 0, 0); if (foot > 0) { want[Skeleton.ThighL] = Quaternion.Euler(Mathf.Lerp(tl, -13, foot) - lean, 0, -Mathf.Lerp(hz, 15, foot)); want[Skeleton.ShinL] = Quaternion.Euler(Mathf.Lerp(kl, 10, foot), 0, Mathf.Lerp(0, 9, foot)); } want[Skeleton.ShinR] = Quaternion.Euler(kr, 0, 0); want[Skeleton.FootL] = want[Skeleton.FootR] = Quaternion.identity; }
            if (mount != 0) { float mk = Mathf.Abs(mount); int t = mount > 0 ? Skeleton.ThighL : Skeleton.ThighR, s1 = mount > 0 ? -1 : 1; want[t] = Quaternion.Slerp(want[t], Quaternion.Euler(-18, 0, 62 * s1), mk); want[t + 1] = Quaternion.Slerp(want[t + 1], Quaternion.Euler(48, 0, 0), mk); }
            want[Skeleton.UArmL] = Quaternion.Euler(al, 0, -spread); want[Skeleton.UArmR] = Quaternion.Euler(ar, 0, spread); want[Skeleton.FArmL] = Quaternion.Euler(el, inward, 0); want[Skeleton.FArmR] = Quaternion.Euler(er, -inward, 0);
            if (pose == Pose.Move) Live(moving, s, ref hipQ, ref chestQ, ref headQ, ref at, dt);
            Vector3 grip = default; Quaternion point = Quaternion.identity; bool arms = act == null && pose != Pose.Down && Arms(at, hipQ, ref chestQ, ref headQ, dt, out grip, out point); want[Skeleton.Hips] = hipQ; want[Skeleton.Chest] = chestQ; want[Skeleton.Head] = headQ; bool acted = Perform(dt, ref at); var spot = at;
            blend = pose != last ? 0 : Mathf.Min(1, blend + dt * 4); last = pose; float k = hold >= 0 ? 1 : Mathf.Lerp(1 - Mathf.Exp(-12 * dt), 1, pose is Pose.Move or Pose.Hail ? blend * blend * blend : 0); if (acted || mix < 1 || quick) k = 1; quick = false; mix = Mathf.Min(1, mix + dt / mixT); float m1 = mix * mix * (3 - 2 * mix);
            if (m1 < 1) { for (int i = 0; i < Skeleton.Count; i++) want[i] = Quaternion.Slerp(snap[i], want[i], m1); at = Vector3.Lerp(snapAt, at, m1); }
            for (int i = 0; i < Skeleton.Count; i++) { cur[i] = Quaternion.Slerp(cur[i], want[i], k); b[i].localRotation = cur[i]; }
            b[0].localPosition = Vector3.Lerp(b[0].localPosition, at, k); if (hero) Paint(spot, arms, dt);
            if (calling > .02f && handset) { var f = b[Skeleton.FArmR]; handset.gameObject.SetActive(true); if (hero) Handset(); else { handset.position = f.TransformPoint(Palm(1) * (.31f * scale)) + transform.up * .03f; handset.rotation = transform.rotation * Quaternion.Euler(-52, 180, 0); } } else if (handset && handset.gameObject.activeSelf) handset.gameObject.SetActive(false);
            if (gun && hero) Glue(); else if (gun && fist != null) InFist(arms, point);
            else if (gun)
            {   // the weapon sits in the palm, and points where it is aimed or hangs along the arm
                var f = b[Skeleton.FArmR]; var along = Palm(1); var palm = transform.InverseTransformPoint(f.TransformPoint(along * (.3f * scale))); var hang = Quaternion.Inverse(transform.rotation) * f.rotation * (Club ? Quaternion.LookRotation(Quaternion.Euler(-68, 0, 0) * along, Vector3.right) : Quaternion.LookRotation(along, Vector3.forward)); var r = !arms ? hang : Long ? point : Quaternion.Slerp(hang, point, Mathf.Max(aimW, Club ? Mathf.Clamp01(swing * 4) : 0)); gun.localRotation = r; gun.localPosition = palm - r * Gun.grip;
            }
        }

        /// <summary>From elbow to palm as the models stand.</summary>
        static Vector3 Palm(int side) => new Vector3(side == 0 ? -.08f : .08f, -1, .1f).normalized;
        /// <summary>Raises the arms to a weapon or a blow. Returns true when a weapon is being pointed.</summary>
        bool Arms(Vector3 at, Quaternion hipQ, ref Quaternion chestQ, ref Quaternion headQ, float dt, out Vector3 grip, out Quaternion point)
        {
            aimW = Mathf.MoveTowards(aimW, aiming ? 1 : 0, dt * 7); grip = default; point = Quaternion.identity; if (!Long && aimW <= 0 && swing <= 0) return false; if (pose is Pose.Ride or Pose.Sit or Pose.Scoot or Pose.Pillion) return false;
            if (Gun != null && !Club && fist != null) { Armed_(at, hipQ, ref chestQ, ref headQ, Mathf.SmoothStep(0, 1, aimW), dt, out grip, out point); return true; }
            float w = Mathf.SmoothStep(0, 1, aimW), blade = Long ? Mathf.Lerp(12, 30, w) : Club ? 0 : 8 * w; chestQ = Quaternion.Slerp(chestQ, Quaternion.Inverse(hipQ) * Quaternion.Euler(aimPitch * .3f, blade, 0), Mathf.Max(w, Long ? .5f : 0)); headQ = Quaternion.Slerp(headQ, Quaternion.Euler(aimPitch * .5f, -blade, 0), Mathf.Max(w, Long ? .5f : 0));
            var J = Model.joints; var cw = hipQ * chestQ; var chest = at + hipQ * (J[Skeleton.Chest] - J[Skeleton.Hips]); Vector3 S(int side) => chest + cw * (J[side == 0 ? Skeleton.UArmL : Skeleton.UArmR] - J[Skeleton.Chest]); float up = (J[Skeleton.UArmR].y - J[Skeleton.Chest].y) / scale; var aim = Quaternion.Euler(aimPitch, 0, 0); Vector3 left;
            if (Long) { var g0 = new Vector3(.11f, up - .24f, .25f); var g1 = new Vector3(.12f, up, 0) + aim * new Vector3(0, -.035f, Gun.id == "Smg" ? .36f : .27f); grip = Vector3.Lerp(g0, g1, w); point = Quaternion.Slerp(Quaternion.Euler(26, -42, 0), aim, w); left = chest + grip * scale + point * ((Gun.fore - Gun.grip) * .92f); }
            else if (Club || Gun == null)
            {
                float t = 1 - swing, e = Mathf.Sin(Mathf.Clamp01(t * 1.25f) * Mathf.PI); if (swing <= 0) return false; grip = Club ? Vector3.Lerp(new Vector3(.24f, up + .16f, .02f), new Vector3(-.06f, up - .16f, .46f), Mathf.SmoothStep(0, 1, t * 1.9f)) : new Vector3(Mathf.Lerp(.17f, .02f, e), up - .08f + .08f * e, .2f + .34f * e); point = Quaternion.Euler(Mathf.Lerp(-115, 42, Mathf.SmoothStep(0, 1, t * 1.9f)), Mathf.Lerp(20, -35, t), 0); left = chest + new Vector3(-.13f, up - .06f, .24f) * scale;
            }
            else { grip = new Vector3(.17f, -.05f, .1f); grip = Vector3.Lerp(grip, new Vector3(.05f, up + .02f, 0) + aim * new Vector3(0, 0, .47f), w); point = aim; left = chest + (grip + aim * new Vector3(-.035f, -.03f, -.005f)) * scale; }
            float k = Long ? 1 : Club || Gun == null ? Mathf.Clamp01(swing * 5) : w; Bend(1, S(1), chest + grip * scale, cw, new Vector3(.75f, -1, -.25f), k); Bend(0, S(0), left, cw, new Vector3(-.8f, -1, -.1f), k); return true;
        }
        void Bend(int side, Vector3 shoulder, Vector3 hand, Quaternion cw, Vector3 pole, float k, Vector3 palm = default)
        {
            int u = side == 0 ? Skeleton.UArmL : Skeleton.UArmR; var ru = Model.joints[u + 1] - Model.joints[u]; var rf = Palm(side); float a = ru.magnitude, c = .3f * scale; if (fist != null) { c = fist.c[side].magnitude; rf = fist.c[side] / c; } var d = hand - shoulder; float D = Mathf.Clamp(d.magnitude, Mathf.Abs(a - c) + .03f, (a + c) * .995f); d.Normalize(); float x = (a * a + D * D - c * c) / (2 * D); var perp = Vector3.ProjectOnPlane(pole, d).normalized; var elbow = d * x + perp * Mathf.Sqrt(Mathf.Max(0, a * a - x * x));
            var U = Quaternion.FromToRotation(ru, elbow); var F = Quaternion.FromToRotation(rf, d * D - elbow); if (palm != default && fist != null) Twist(side, ref U, ref F, elbow.normalized, (d * D - elbow).normalized, palm); want[u] = Quaternion.Slerp(want[u], Quaternion.Inverse(cw) * U, k); want[u + 1] = Quaternion.Slerp(want[u + 1], Quaternion.Inverse(U) * F, k);
        }

        static Quaternion X(float a) => Quaternion.AngleAxis(a, Vector3.right); static Quaternion Y(float a) => Quaternion.AngleAxis(a, Vector3.up);
        /// <summary>How far to turn a foot so that the toes point almost straight ahead: many of the models stand with them 20 degrees out.</summary>
        float ToesIn(int side) => (side == 0 ? 1 : -1) * ((side == 0 ? Model.toes.x : Model.toes.y) - (Model.female ? 5 : 11));
        void Leg(int side, Quaternion roll, float thighX, float shinX, Quaternion foot)
        {
            float toe = ToesIn(side); Quaternion T = roll * X(thighX) * Y(toe * .35f) * straight[side * 2], S = roll * X(shinX) * Y(toe * .65f) * straight[side * 2 + 1]; int t = side == 0 ? Skeleton.ThighL : Skeleton.ThighR; want[t] = T; want[t + 1] = Quaternion.Inverse(T) * S; want[side == 0 ? Skeleton.FootL : Skeleton.FootR] = Quaternion.Inverse(S) * foot * Y(toe);
        }
        /// <summary>Bends hip and knee so that the ankle is exactly at a point.</summary>
        void Reach(int side, Quaternion hipQ, Vector3 hipAt, Vector3 ankle, float tilt)
        {
            int t = side == 0 ? Skeleton.ThighL : Skeleton.ThighR; ankle.z += Model.joints[t].z; var d = ankle - (hipAt + hipQ * (Model.joints[t] - hips)); float D = d.magnitude, soft = .012f * scale, max = (thigh + shin) * .999f; if (D > max - soft) D = max - soft * Mathf.Exp(-(D - max + soft) / soft);
            float flex = 180 - Mathf.Acos(Mathf.Clamp((thigh * thigh + shin * shin - D * D) / (2 * thigh * shin), -1, 1)) * Mathf.Rad2Deg, ahead = Mathf.Atan2(d.z, new Vector2(d.x, d.y).magnitude) * Mathf.Rad2Deg + Mathf.Acos(Mathf.Clamp((thigh * thigh + D * D - shin * shin) / (2 * thigh * D), -1, 1)) * Mathf.Rad2Deg;
            Leg(side, Quaternion.AngleAxis(Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg, Vector3.forward), -ahead, flex - ahead, X(-tilt)); want[t] = Quaternion.Inverse(hipQ) * want[t];
        }
        void Hang(int side, float thighX, float flex, float point) => Leg(side, Quaternion.identity, thighX, thighX + flex, X(thighX + flex + point));
    }
}
