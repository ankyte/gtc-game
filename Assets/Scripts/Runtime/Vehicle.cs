using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    public class Spec
    {
        public float mass, top, accel, brake, grip, steer, camDist, camHeight; public bool twoWheel, passenger; public Vector3 seat, back; public bool showRider; public Pose pose; public int engine; public float pitch;
        static readonly Dictionary<string, Spec> all = new()
        {
            ["AutoRickshaw"] = new() { mass = 420, top = 15.5f, accel = 4.2f, brake = 9, grip = 1.0f, steer = 42, camDist = 4.8f, camHeight = 1.7f, passenger = true, seat = new(0, .8f, .2f), back = new(-.25f, .86f, -.62f), showRider = true, pose = Pose.Sit, engine = 0, pitch = 1 },
            ["Taxi"] = new() { mass = 1020, top = 25, accel = 5.6f, brake = 11, grip = 1.1f, steer = 36, camDist = 6, camHeight = 1.7f, passenger = true, seat = new(.36f, .1f, 0), engine = 1, pitch = .82f },
            ["Alto"] = Car(1000, 30, 6.4f), ["Tiago"] = Car(1080, 32, 6.8f), ["Brezza"] = Car(1350, 33, 7.2f), ["Nano"] = Car(720, 24, 5.4f), ["Sonata"] = Car(1500, 36, 8f), ["Dzire"] = Car(960, 32, 6.8f), ["Eeco"] = Car(1000, 24, 5.2f), ["Fortuner"] = Car(2250, 33, 7.2f), ["WagonR"] = Car(900, 28, 5.9f), ["Ertiga"] = Car(1200, 31, 6.4f), ["Virtus"] = Car(1250, 37, 8.6f), ["Maruti800"] = Car(680, 25, 5.4f),
            ["Bus"] = new() { mass = 5200, top = 17, accel = 2.8f, brake = 7, grip = 1.0f, steer = 38, camDist = 11, camHeight = 3.3f, passenger = true, seat = new(.6f, .7f, 4), engine = 2, pitch = .6f },
            ["Truck"] = new() { mass = 9200, top = 15, accel = 2.2f, brake = 6, grip = 1.0f, steer = 38, camDist = 12.5f, camHeight = 3.7f,  seat = new(.6f, .7f, 4), engine = 2, pitch = .5f },
            ["PoliceCar"] = new() { mass = 1850, top = 31, accel = 8.4f, brake = 12, grip = 1.2f, steer = 36, camDist = 6.2f, camHeight = 2, engine = 1, pitch = .85f }, ["PoliceVan"] = new() { mass = 3000, top = 25, accel = 5.6f, brake = 10, grip = 1.15f, steer = 38, camDist = 9.5f, camHeight = 2.9f, engine = 2, pitch = .75f },
            ["Scooter"] = new() { mass = 190, top = 20.5f, accel = 4.6f, brake = 6.2f, grip = 1.05f, steer = 38, camDist = 3.9f, camHeight = 1.6f, twoWheel = true, back = new(0, .96f, -.6f), seat = new(0, .855f, -.26f), showRider = true, pose = Pose.Ride, engine = 1, pitch = 1.55f },
            ["Ola"] = new() { mass = 180, top = 21.5f, accel = 4.4f, brake = 6.2f, grip = 1.05f, steer = 38, camDist = 3.9f, camHeight = 1.6f, twoWheel = true, seat = new(0, .84f, -.26f), back = new(0, .93f, -.62f), showRider = true, pose = Pose.Scoot, engine = 1, pitch = 1.9f }, ["Vespa"] = new() { mass = 175, top = 19.5f, accel = 3.7f, brake = 5.8f, grip = 1.02f, steer = 38, camDist = 3.9f, camHeight = 1.6f, twoWheel = true, seat = new(0, .84f, -.2f), back = new(0, .9f, -.56f), showRider = true, pose = Pose.Scoot, engine = 1, pitch = 1.45f },
            ["Thar"] = Car(1850, 32, 7.4f), ["Carry"] = Car(980, 23, 5), ["MiniTruck"] = Car(1100, 21, 4.6f), ["Jcb"] = new() { mass = 7600, top = 9.5f, accel = 2.4f, brake = 6, grip = 1.05f, steer = 40, camDist = 9.5f, camHeight = 3.2f, engine = 2, pitch = .55f },
            ["Motorbike"] = new() { mass = 220, top = 31, accel = 5.2f, brake = 7.1f, grip = 1.12f, steer = 36, camDist = 4, camHeight = 1.6f, twoWheel = true, back = new(0, .97f, -.62f), seat = new(0, .845f, -.25f), showRider = true, pose = Pose.Ride, engine = 1, pitch = 1.18f },
        };
        static Spec Car(float mass, float top, float accel) => new() { mass = mass, top = top, accel = accel, brake = 12, grip = 1.15f, steer = 35, camDist = 6, camHeight = 1.6f, passenger = true, engine = 1, pitch = .9f };
        public static Spec Of(string id) => all[id];
    }

    /// <summary>Visual body and wheels, shared by driven vehicles and traffic.</summary>
    public partial class VehicleVisual : MonoBehaviour
    {
        public VehicleModel model; public Transform body; Transform[] wheels; bool[] partialWheel; Transform kickstand; float roll, standAng;
        public static VehicleVisual Create(VehicleModel m, Transform parent)
        {
            bool auto = m.id == "AutoRickshaw";
            var g = new GameObject("Visual"); g.transform.SetParent(parent, false); var v = g.AddComponent<VehicleVisual>(); v.model = m; v.body = g.transform; var near = new List<Renderer> { Add(g, BaseBody(m), BaseBodyMats(m)) }; v.wheels = new Transform[m.wheels.Length]; v.partialWheel = new bool[m.wheels.Length];
            var autoM = auto ? AutoWheelMats(m) : null;
            for (int i = 0; i < m.wheels.Length; i++)
            {
                var w = m.wheels[i];
                var q = new GameObject("Wheel" + i); q.transform.SetParent(g.transform, false);
                if (auto)
                {
                    int side = w.front ? 0 : (w.pos.x < 0 ? -1 : 1);
                    int slot = side == 0 ? 0 : (side < 0 ? 1 : 2);
                    q.transform.localPosition = w.pos + (w.front ? new Vector3(0, 0, .036f) : new Vector3(side * .028f, 0, .005f));
                    near.Add(Add(q, AutoWheelMesh(slot, w.radius, w.front ? .114f : .124f, side), autoM));
                }
                else
                {
                    q.transform.localPosition = w.pos;
                    if (w.mesh) { near.Add(Add(q, w.mesh, w.mats)); v.partialWheel[i] = w.mesh.bounds.max.y < w.radius * .25f; }
                }
                v.wheels[i] = q.transform;
            }
            v.kickstand = g.transform.Find("Kickstand");
            var vb = m.bounds; ShadowQuad(g.transform, new Vector3(vb.center.x, .018f, vb.center.z), vb.size.x * (vb.size.x < 1f ? 1.32f : 1.12f), vb.size.z * 1.06f, vb.size.x < 1f ? .34f : .42f, vb.size.x < 1f);
            Renderer num = null; if (m.plates && m.plates.vertexCount > 0) { var q = new GameObject("Plates"); q.transform.SetParent(g.transform, false); num = Add(q, m.plates, m.plateMat); num.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; v.plates = q.GetComponent<MeshFilter>(); v.Number(Plates.Any(m.goods)); near.Add(num); }
            if (m.low) { var q = new GameObject("Low"); q.transform.SetParent(g.transform, false); var far = Add(q, BaseLow(m), BaseLowMats(m)); var lg = g.AddComponent<LODGroup>(); var l = new List<LOD> { new(auto ? .012f : .085f, near.ToArray()), new(.004f, new[] { far }) }; if (num) l.Insert(1, new LOD(auto ? .008f : .028f, new[] { far, num })); lg.SetLODs(l.ToArray()); lg.RecalculateBounds(); }
            return v;
        }
        MeshFilter plates; Mesh bent; public int number { get; private set; }
        static Mesh shadowMesh; static Material shadowCar, shadowOval;
        /// <summary>Soft grounded contact shadow quad under vehicles and pedestrians so they sit cleanly on asphalt.</summary>
        public static GameObject ShadowQuad(Transform parent, Vector3 center, float sx, float sz, float alpha, bool oval)
        {
            if (!Game.I || !Game.I.world || !Game.I.world.smoke) return null;
            if (!shadowMesh)
            {
                shadowMesh = new Mesh { name = "BlobShadow" };
                shadowMesh.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(.5f, 0, -.5f), new Vector3(.5f, 0, .5f), new Vector3(-.5f, 0, .5f) };
                shadowMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                shadowMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                shadowMesh.RecalculateNormals(); shadowMesh.RecalculateBounds();
            }
            static Material MakeMat(bool isOval, float a)
            {
                var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                {
                    float u = (x + .5f) / 32f - 1f, v = (y + .5f) / 32f - 1f;
                    float d = isOval ? Mathf.Sqrt(u * u + v * v) : new Vector2(Mathf.Max(Mathf.Abs(u) - .32f, 0f) / .68f, Mathf.Max(Mathf.Abs(v) - .40f, 0f) / .60f).magnitude;
                    float k = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(d));
                    tex.SetPixel(x, y, new Color(.01f, .012f, .018f, k * k * a));
                }
                tex.Apply(false, true);
                var mat = new Material(Game.I.world.smoke) { name = isOval ? "BlobOval" : "BlobCar", renderQueue = 2950 };
                mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
                return mat;
            }
            var m = oval ? (shadowOval ? shadowOval : shadowOval = MakeMat(true, alpha)) : (shadowCar ? shadowCar : shadowCar = MakeMat(false, alpha));
            var q = new GameObject("BlobShadow"); q.transform.SetParent(parent, false); q.transform.localPosition = center; q.transform.localScale = new Vector3(sx, 1, sz);
            q.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
            var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return q;
        }
        /// <summary>Gives the vehicle this number plate.</summary>
        public void Number(int n) { number = n; if (plates) plates.sharedMesh = Plates.For(model, n); }
        static Renderer Add(GameObject g, Mesh m, Material[] mt) { g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mt; return r; }
        /// <summary>Retracts a separate kickstand node when moving or under throttle, extends it when parked.</summary>
        public void Stand(bool retract, float dt) { if (!kickstand) return; standAng = Mathf.MoveTowards(standAng, retract ? -78f : 0f, dt * 360f); kickstand.localRotation = Quaternion.Euler(standAng, 0, 0); }
        public void Spin(float dist, float steer, bool locked = false, bool shown = true) { float r0 = wheels.Length > 0 ? Mathf.Max(model.wheels[0].radius, .05f) : .3f; for (int i = 0; i < wheels.Length; i++) { var w = model.wheels[i]; if (i == 0) { roll += dist / r0 * Mathf.Rad2Deg; if (!shown) return; } float spin = partialWheel != null && partialWheel[i] ? 0 : ((locked && !w.front ? held : roll) * (r0 / Mathf.Max(w.radius, .05f))) % 360; wheels[i].localRotation = Quaternion.Euler(0, w.front ? steer : 0, 0) * Quaternion.Euler(spin, 0, 0); } if (!locked) held = roll; } float held;
        /// <summary>Lets every wheel follow the ground under it, apart from the body.</summary>
        public void Travel(float[] lift, int count, float dt) { for (int i = 0; i < wheels.Length; i++) { var w = model.wheels[i]; float y = count == 3 ? lift[w.front ? 0 : w.pos.x > 0 ? 2 : 1] : w.front && Mathf.Abs(w.pos.x) < .05f ? (lift[0] + lift[1]) * .5f : lift[(w.front ? 0 : 2) + (w.pos.x > 0 ? 1 : 0)]; var p = wheels[i].localPosition; p.y = Mathf.Lerp(p.y, w.pos.y + y, 1 - Mathf.Exp(-30 * dt)); wheels[i].localPosition = p; } }
        Material[][] kept; /// <summary>Burnt black, and back.</summary>
        public void Char() { var l = GetComponentsInChildren<MeshRenderer>(true); kept = new Material[l.Length][]; for (int i = 0; i < l.Length; i++) { kept[i] = l[i].sharedMaterials; var ms = l[i].materials; foreach (var m in ms) { if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(.045f, .04f, .038f)); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black); m.SetFloat("_Smoothness", .08f); } l[i].materials = ms; } }
        public void Fresh() { ShutAll(); if (bent) { Destroy(bent); bent = null; Number(number); } if (soft) { GetComponent<MeshFilter>().sharedMesh = BaseBody(model); Destroy(soft); soft = null; } if (kept == null) return; var l = GetComponentsInChildren<MeshRenderer>(true); for (int i = 0; i < l.Length && i < kept.Length; i++) l[i].sharedMaterials = kept[i]; kept = null; }
        Mesh soft; Vector3[] rest; static readonly List<Vector3> vs = new(), ns = new(); public bool Dented => soft;
        /// <summary>Pushes the bodywork in around a hit. n points into this vehicle.</summary>
        public void Dent(Vector3 at, Vector3 n, float v)
        {
            var src = BaseBody(model); if (v < 3 || !src.isReadable) return; ShutAll(); var mf = GetComponent<MeshFilter>(); if (!soft) { rest = src.vertices; soft = Instantiate(src); soft.name = "Dented"; mf.sharedMesh = soft; } soft.GetVertices(vs); soft.GetNormals(ns); float R = Mathf.Lerp(.5f, 1.15f, v / 20), deep = Mathf.Clamp((v - 1.5f) * .026f, .05f, .36f); Vector3 p = transform.InverseTransformPoint(at), d = transform.InverseTransformDirection(n); d.y *= .3f; d.Normalize(); bool nor = ns.Count == vs.Count;
            var b = src.bounds; p = b.ClosestPoint(p);
            for (int i = 0; i < vs.Count; i++)
            {
                var q = rest[i]; var r = q - p; r.y *= .7f; float m = r.sqrMagnitude / (R * R); if (m >= 1) continue; float k = (1 - m) * (1 - m); var w = new Vector3(Mathf.Sin(q.y * 21 + q.z * 13), Mathf.Sin(q.x * 17 + q.z * 19) * .6f, Mathf.Sin(q.x * 23 + q.y * 11));   // a crease pattern fixed to the metal
                var to = vs[i] + d * (deep * k * (1 + w.x * .35f)) + w * (deep * k * .16f); vs[i] = q + Vector3.ClampMagnitude(to - q, .42f); if (nor) ns[i] = (ns[i] + w * (k * .55f) + r.normalized * (k * .4f)).normalized;
            }
            if (plates && model.plates)
            {   // the plate rides on whatever metal is left behind it
                if (!bent) { bent = Instantiate(plates.sharedMesh); plates.sharedMesh = bent; }
                Vector3[] flat = model.plates.vertices, pv = bent.vertices, pn = model.plates.normals; for (int i = 0; i + 3 < flat.Length; i += 4)
                {
                    var c = (flat[i] + flat[i + 2]) / 2; if ((c - p).sqrMagnitude > R * R * 1.6f) continue; Vector3 f = pn[i], right = flat[i + 3] - flat[i], up = flat[i + 1] - flat[i]; float w2 = right.magnitude * .56f, h2 = up.magnitude * .62f, top = -.42f; right.Normalize(); up.Normalize();
                    for (int k = 0; k < vs.Count; k++) { var was = rest[k] - c; if (Vector3.Dot(was, f) < -.12f) continue; var to = vs[k] - c; if (Mathf.Abs(Vector3.Dot(to, right)) < w2 && Mathf.Abs(Vector3.Dot(to, up)) < h2) top = Mathf.Max(top, Vector3.Dot(to, f)); }
                    if (top > -.42f) for (int k = i; k < i + 4; k++) pv[k] = flat[k] + f * (top + .008f);
                }
                bent.vertices = pv;
            }
            soft.SetVertices(vs); if (nor) soft.SetNormals(ns); soft.RecalculateBounds();
        }
        /// <summary>Takes over the dents of a traffic car when it becomes one that can be driven.</summary>
        public void Inherit(VehicleVisual o) { o.ShutAll(); Number(o.number); if (o.bent) { bent = o.bent; plates.sharedMesh = bent; o.bent = null; o.Number(o.number); } if (!o.soft) return; soft = o.soft; rest = o.rest; GetComponent<MeshFilter>().sharedMesh = soft; o.soft = null; o.GetComponent<MeshFilter>().sharedMesh = BaseBody(model); }
        void OnDestroy() { if (soft) Destroy(soft); if (bent) Destroy(bent); }
        public void Tint(Color c) { foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) { var ms = r.sharedMaterials; bool hit = false; for (int i = 0; i < ms.Length; i++) if (ms[i].name.Contains("Paint")) { ms[i] = new Material(ms[i]); ms[i].SetColor("_BaseColor", c); hit = true; } if (hit) r.sharedMaterials = ms; } }
    }

    /// <summary>Drivable vehicle: rigidbody on four spring rays with tyre friction.</summary>
    public partial class Vehicle : MonoBehaviour
    {
        public static readonly List<Vehicle> All = new();
        public string id; public Spec spec; public VehicleModel model; public Rigidbody rb; public VehicleVisual visual; public bool driven; public int propIndex = -1; public bool owned; public float steerNow, throttle; public bool grounded;
        /// <summary>Another driver at the wheel: police and cars on the run steer through these.</summary>
        public bool ai, aiBrake; public float aiThrottle, aiSteer; public bool Crewed => ai; public float hp = 100; public bool wreck, fallen; public bool byPlayer; public int crashes; public string met = ""; float burn, puff, clear; public Color? paint; bool On => driven || ai;
        HumanRig rider, passenger; public HumanRig Rider => rider; Vector3[] pts; bool[] front; float[] radii; int nFront; float radius, flipT, hornT; AudioSource horn; Sounds.Engine eng; Light head, tail; BoxCollider box; float lean, leanV, twist, grab, dive, slope, hop, rest, steer; float zf, zr; public float Lean => spec.twoWheel ? shown : 0; float shown, leanWas, diveWas, slopeWas, hopWas; public float Slide { get; private set; } float lastHit; readonly Collider[] hits = new Collider[16];
        public float Speed => Vector3.Dot(rb.linearVelocity, transform.forward); public Sounds.Engine EngineSound => eng; public float Kmh => rb.linearVelocity.magnitude * 3.6f;

        public static Vehicle Spawn(string id, Vector3 pos, Quaternion rot)
        {
            var w = Game.I.world; var g = new GameObject(id) { layer = Layers.Vehicle }; g.transform.SetPositionAndRotation(pos + Vector3.up * .03f, rot); var v = g.AddComponent<Vehicle>(); v.id = id; v.spec = Spec.Of(id); v.model = w.Vehicle(id);
            var b = v.model.bounds; v.box = g.AddComponent<BoxCollider>(); const float clear = .26f; v.box.size = new Vector3(Mathf.Max(b.size.x * .97f, .4f), b.max.y - clear, b.size.z * .98f); v.box.center = new Vector3(b.center.x, clear + (b.max.y - clear) / 2, b.center.z); v.box.sharedMaterial = Game.I.slick;
            v.visual = VehicleVisual.Create(v.model, g.transform); var rb = v.rb = g.AddComponent<Rigidbody>(); rb.mass = v.spec.mass; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; rb.linearDamping = v.spec.twoWheel ? .02f : (v.spec.mass >= 5000 ? .12f : .05f); rb.maxAngularVelocity = 5;
            if (v.spec.twoWheel) rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            float hx = v.spec.twoWheel ? .16f : 0, zf = 0, zr = 0, rf = 0, rr = 0; int nf = 0, nr = 0; foreach (var q in v.model.wheels) { if (!v.spec.twoWheel) hx = Mathf.Max(hx, Mathf.Abs(q.pos.x)); if (q.front) { zf += q.pos.z; rf += q.radius; nf++; } else { zr += q.pos.z; rr += q.radius; nr++; } v.radius = q.radius; } zf /= Mathf.Max(nf, 1); zr /= Mathf.Max(nr, 1); rf /= Mathf.Max(nf, 1); rr /= Mathf.Max(nr, 1);   // a truck with several axles stands on the middle of each group
            bool trike = !v.spec.twoWheel && nf == 1;
            rb.angularDamping = v.spec.twoWheel ? 1.4f : (v.spec.mass >= 1600 || b.max.y > 1.75f ? 1.75f : 1.15f);
            rb.centerOfMass = new Vector3(0, v.spec.twoWheel ? .28f : Mathf.Clamp(b.max.y * .21f, .30f, .52f), trike ? (zf + zr) * .35f : 0);
            if (trike) { v.pts = new[] { new Vector3(0, 0, zf), new Vector3(-hx, 0, zr), new Vector3(hx, 0, zr) }; v.front = new[] { true, false, false }; v.radii = new[] { rf, rr, rr }; v.nFront = 1; }
            else { v.pts = new[] { new Vector3(-hx, 0, zf), new Vector3(hx, 0, zf), new Vector3(-hx, 0, zr), new Vector3(hx, 0, zr) }; v.front = new[] { true, true, false, false }; v.radii = new[] { rf, rf, rr, rr }; v.nFront = 2; }
            v.zf = zf; v.zr = zr;
            v.eng = new Sounds.Engine(g, v.spec, .55f, 200, v.spec.twoWheel ? .5f : .62f); v.horn = g.AddComponent<AudioSource>(); v.horn.clip = Sounds.HornHeld(id); v.horn.pitch = Sounds.HornPitch(id); v.horn.playOnAwake = false; v.horn.spatialBlend = .78f; Sounds.Rolloff(v.horn, 6, 75, 48); v.horn.loop = true; v.horn.volume = 0;
            var l = new GameObject("Headlight"); l.transform.SetParent(g.transform, false); l.transform.localPosition = new Vector3(0, .8f, b.max.z + .05f); l.transform.localRotation = Quaternion.Euler(4.5f, 0, 0); v.head = l.AddComponent<Light>(); v.head.type = LightType.Spot; v.head.spotAngle = 74; v.head.innerSpotAngle = 34; v.head.range = 48; v.head.intensity = 420; v.head.color = new Color(1, .94f, .82f); v.head.enabled = false; var tl = new GameObject("TailLight"); tl.transform.SetParent(g.transform, false); tl.transform.localPosition = new Vector3(0, .62f, b.min.z - .28f); v.tail = tl.AddComponent<Light>(); v.tail.type = LightType.Point; v.tail.color = new Color(1, .07f, .04f); v.tail.range = 5; v.tail.enabled = false;
            All.Add(v); return v;
        }

        void OnDestroy() => All.Remove(this);

        /// <summary>The middle of the right-hand grip and footpeg on each two-wheeler, read off the models.</summary>
        static readonly Dictionary<string, Vector3> Grips = new() { ["Motorbike"] = new(.315f, .985f, .465f), ["Scooter"] = new(.315f, .985f, .445f), ["Ola"] = new(.300f, 1.100f, .345f), ["Vespa"] = new(.305f, .925f, .245f) };
        static readonly Dictionary<string, Vector3> Pegs = new() { ["Motorbike"] = new(.21f, .39f, -.36f), ["Scooter"] = new(.20f, .39f, -.34f), ["Ola"] = new(.15f, .24f, .16f), ["Vespa"] = new(.15f, .24f, .14f) };
        public static bool BikePeg(string id, out Vector3 peg) => Pegs.TryGetValue(id, out peg);
        void SyncRiderGrips()
        {
            if (!rider || !Grips.TryGetValue(id, out var gr)) return;
            var sc = model.scale; var gR = gr * sc; var gL = new Vector3(-gR.x, gR.y, gR.z);
            var stem = new Vector3(0, gR.y, zf * .72f); var q = Quaternion.Euler(0, steerNow * .45f, 0);
            rider.bars = stem + q * (gR - stem) - rider.transform.localPosition;
            rider.barsL = stem + q * (gL - stem) - rider.transform.localPosition;
        }
        public void SetDriver(bool on)
        {
            driven = on; if (on && fallen) Upright(); var w = Game.I.world; if (spec.showRider) { if (on && !rider) { rider = HumanRig.Create(w.people[w.player], visual.body, "Rider"); rider.Seat(spec.seat * model.scale); SyncRiderGrips(); if (Pegs.TryGetValue(id, out var pg)) rider.pegs = pg * model.scale - rider.transform.localPosition; } if (rider) { rider.gameObject.SetActive(on); rider.pose = spec.pose; } }
            if (on) { if (!eng.On && !wreck && !ai) Game.I.combat.Sound(Sounds.Any(spec.twoWheel || id == "AutoRickshaw" ? "EngineStart" : "EngineStart"), transform.position, .55f, 30); eng.Play(); } else { Hush(); eng.Stop(); horn.Stop(); throttle = 0; head.enabled = tail.enabled = false; }
        }
        public AudioSource HornSound => horn; public BoxCollider Box => box;
        /// <summary>A car horn sounds for as long as the key is down. A bhopu is squeezed again and again, and the last squeeze is always finished.</summary>
        void Hoot(bool on, float dt)
        {
            if (Sounds.Bhopu(id)) { horn.volume = .30f * Prefs.Effects; horn.loop = on; } else { horn.volume = Mathf.MoveTowards(horn.volume, on ? .28f * Prefs.Effects : 0, dt * (on ? 14 : 5)); if (!on && horn.volume <= 0 && horn.isPlaying) horn.Stop(); }
            if (on && !horn.isPlaying) horn.Play();
        }
        public void SetAI(bool on) { ai = on; if (on) eng.Play(); else if (!driven) { eng.Stop(); throttle = aiThrottle = aiSteer = 0; head.enabled = tail.enabled = false; } }

        /// <summary>Wear and tear. Smoke first, then fire, then it goes up.</summary>
        public void Damage(float d, bool player)
        {
            if (wreck) return; float was = hp; hp -= d / Mathf.Clamp(spec.mass / 1000, .6f, 3.2f); if (player) byPlayer = true; if (hp < 0) hp = Mathf.Max(hp, 0); if (was > 0 && hp <= 0) { burn = 4.2f; Game.I.crowd.Scare(transform.position, 24); if (driven) Game.I.hud.Toast("Gaadi mein aag! Kood, bhidu!"); }
        }
        public void Explode()
        {
            if (wreck) return; wreck = true; hp = 0; bool in_ = driven; var p = transform.position; var g = Game.I; if (in_) { g.player.Hurt(300, Vector3.up); if (driven) { SetDriver(false); } } SetAI(false); if (TryGetComponent<CopCar>(out var c)) c.Lost(byPlayer); visual.Char(); rb.constraints = RigidbodyConstraints.None; g.combat.Blast(p + Vector3.up * .5f, 7, 150, byPlayer); rb.AddForce(Vector3.up * spec.mass * 4.5f, ForceMode.Impulse); rb.AddTorque(Random.onUnitSphere * spec.mass * 2.2f, ForceMode.Impulse); if (owned && this != g.car) owned = false; if (byPlayer) g.wanted.Crime("Dhamaka", 1.1f, p);
        }
        /// <summary>Puts a burnt-out car back in order, for the player's own.</summary>
        public void Restore() { hp = 100; burn = 0; if (fallen) Upright(); if (!wreck && visual.Dented) visual.Fresh(); if (wreck) { wreck = false; visual.Fresh(); if (this == Game.I.car) Game.I.Repaint(); if (spec.twoWheel) rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; } }
        /// <summary>A bike goes over on its side and slides.</summary>
        public void Topple(Vector3 side) { if (!spec.twoWheel || fallen) return; fallen = true; rb.constraints = RigidbodyConstraints.None; rb.centerOfMass = box.center; rb.WakeUp(); tip = .8f; tipTo = Vector3.Dot(side, transform.right) >= 0 ? -1 : 1; rb.angularVelocity = transform.forward * (tipTo * 4.4f) + Vector3.up * Random.Range(-1.5f, 1.5f); rb.linearVelocity += Vector3.up * .7f; }
        float tip, tipTo;
        public void Upright() { fallen = false; if (!spec.twoWheel) return; lean = leanV = twist = grab = dive = slope = 0; rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; rb.centerOfMass = new Vector3(0, .28f, 0); var f = transform.forward.XZ().X0Z(); transform.rotation = rb.rotation = Quaternion.LookRotation(f.sqrMagnitude > .01f ? f : Vector3.forward); var p = transform.position; p.y = Mathf.Max(0, p.y - .3f) + .12f; transform.position = rb.position = p; rb.linearVelocity = rb.angularVelocity = Vector3.zero; }
        AudioSource blaze;
        void Wear(float dt)
        {
            bool burning = hp <= 0 && !wreck || wreck && puff > -30; if (burning && !blaze) { blaze = gameObject.AddComponent<AudioSource>(); blaze.clip = Sounds.Any("FireLoop"); blaze.loop = true; blaze.spatialBlend = 1; Sounds.Rolloff(blaze, 3, 45, 72); blaze.volume = .65f * Prefs.Effects; blaze.Play(); } else if (!burning && blaze) { Destroy(blaze); blaze = null; } else if (blaze) blaze.volume = .65f * Prefs.Effects;
            if (wreck) { if ((puff -= dt) <= 0 && puff > -40) { puff = .25f; Game.I.combat.Smoke(transform.position + Vector3.up, 1.6f, .8f); } return; } if (hp > 38) return; puff -= dt; var nose = transform.TransformPoint(new Vector3(0, model.bounds.max.y * .55f, model.bounds.extents.z * (id == "AutoRickshaw" ? -.8f : .75f)));
            if (puff <= 0) { puff = hp <= 0 ? .05f : .16f; if (hp <= 0) Game.I.combat.Flame(nose, .9f); else Game.I.combat.Smoke(nose, .8f, hp < 18 ? .8f : .35f); } if (hp <= 0 && (burn -= dt) <= 0) Explode();
        }
        public void SetPassenger(PersonModel m)
        {
            if (passenger) Destroy(passenger.gameObject); passenger = null; if (m == null || id != "AutoRickshaw") return; passenger = HumanRig.Create(m, visual.body, "Passenger"); passenger.Seat(spec.back * model.scale); passenger.pose = Pose.Sit;
        }

        void Update()
        {
            float dt = Time.deltaTime; float fs = Speed; visual.Spin(fs * dt, steerNow, locked); if (!spec.twoWheel) visual.Travel(lift, pts.Length, dt);
            if (spec.twoWheel) { bool down = fallen || wreck; float k = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime), dv = Mathf.Lerp(diveWas, dive, k), sl = Mathf.Lerp(slopeWas, slope, k); shown = Mathf.Lerp(leanWas, lean, k);   /* between the last two steps of the physics, like the bike's place on the road: there are more pictures than steps */
                float sink = Mathf.Sin(Mathf.Abs(dv) * Mathf.Deg2Rad) * Mathf.Max(Mathf.Abs(zf), Mathf.Abs(zr)) + Mathf.Sin(Mathf.Abs(shown) * Mathf.Deg2Rad) * .055f;
                visual.body.localRotation = down ? Quaternion.identity : Quaternion.Euler(dv - sl, 0, -shown); visual.body.localPosition = down ? Vector3.zero : Vector3.up * (Mathf.Lerp(hopWas, hop, k) + sink + .012f); visual.Stand(On && (Mathf.Abs(throttle) > .05f || Mathf.Abs(fs) > .5f), dt); if (rider) { rider.foot = Mathf.MoveTowards(rider.foot, rest, dt * 4); rider.tilt = shown; rider.crouch = Mathf.Max(0, dv) * 2.4f; SyncRiderGrips(); } }
            Wear(dt); if (!On) return;
            bool play = Game.I.Playing; float th = !play ? 0 : ai ? aiThrottle : GameInput.Throttle, st = !play ? 0 : ai ? aiSteer : GameInput.Move.x; if (wreck || hp <= 0 && burn < 2.5f) th = 0; throttle = th; steer = Mathf.MoveTowards(steer, st, dt * (st * steer < 0 ? 7 : 4.2f));   // hands and hips need a moment, also when the key is simply down or up
            float max = Mathf.Lerp(spec.steer, 5.5f, Mathf.InverseLerp(2, 26, Mathf.Abs(fs))); if (!spec.twoWheel) { float drift = On && Mathf.Abs(fs) > 5 ? Mathf.Clamp(SlipAngle * .55f, -16, 16) : 0; steerNow = Mathf.MoveTowards(steerNow, Mathf.Clamp(st * max + drift, -spec.steer, spec.steer), dt * (Mathf.Abs(st) > .05f ? Mathf.Lerp(105, 46, Mathf.InverseLerp(4, 24, Mathf.Abs(fs))) : 120)); }   // hands turn the wheel into a slide by themselves, as every driver does
            if (spec.twoWheel) eng.Set(Mathf.Abs(fs) / spec.top, Mathf.Abs(th), play ? 1 : .15f, dt); else eng.Rev(Rpm, shiftT > 0 ? 0 : Mathf.Abs(th), play ? 1 : .15f, dt); Noise(play, dt);
            head.enabled = Game.I.day.Night > .3f; bool braking = th < 0 && fs > .4f || play && (ai ? aiBrake : GameInput.Handbrake); float red = (braking ? 3.6f : 0) + (head.enabled ? 1 : 0); tail.intensity = Mathf.MoveTowards(tail.intensity, red, dt * 60); tail.enabled = tail.intensity > .05f; if (ai) return; bool h = play && GameInput.Horn; if (h && (clear -= dt) <= 0) { clear = .5f; Game.I.traffic.MakeWay(this); Game.I.crowd.MakeWay(this); Game.I.animals.MakeWay(this); } Hoot(h, dt); if (h) Honk = Time.time;
            if (play && GameInput.Reset) Unstick();
            if (transform.up.y < .45f && rb.linearVelocity.magnitude < 1.5f) { flipT += dt; if (flipT > 1.6f) Unstick(); } else flipT = 0;
        }
        public static float Honk = -10;

        public void Unstick()
        {
            if (fallen) Upright(); var p = transform.position; if (Game.I.roads.Nearest(p.XZ(), false, out int e, out var on)) { var ed = Game.I.world.edges[e]; var d = Game.I.roads.P(ed.b) - Game.I.roads.P(ed.a); if (Vector3.Dot(d.X0Z(), transform.forward) < 0) d = -d; transform.SetPositionAndRotation(on.X0Z(.25f), Quaternion.LookRotation(d.X0Z())); rb.position = transform.position; rb.rotation = transform.rotation; }
            rb.linearVelocity = rb.angularVelocity = Vector3.zero; flipT = 0;
        }

        void FixedUpdate()
        {
            leanWas = lean; diveWas = dive; slopeWas = slope; hopWas = hop; if (driven && head.enabled) { float room = Physics.Raycast(head.transform.position, transform.forward, out var wall, 8, 1 << Layers.World | 1 << Layers.Vehicle | 1 << Layers.Prop) ? wall.distance : 8; head.intensity = Mathf.MoveTowards(head.intensity, 420 * Mathf.Clamp(Mathf.Pow(room / 8, 1.7f), .02f, 1), Time.fixedDeltaTime * 1500); }   // dipped in front of a wall
            if (fallen && tip > 0 && !rb.isKinematic) { tip -= Time.fixedDeltaTime; rb.constraints = RigidbodyConstraints.None; if (transform.up.y > .55f) { var av = rb.angularVelocity; var f0 = transform.forward; rb.angularVelocity = av - f0 * Vector3.Dot(av, f0) + f0 * (tipTo * 4.4f); } }   // it goes down even when wedged against a bumper
            if (rb.isKinematic || fallen) return; float dt = Time.fixedDeltaTime, g = 9.81f; var up = transform.up; int n = 0; var game = Game.I; bool hb = driven && game.Playing && GameInput.Handbrake || ai && aiBrake; float fs = Speed;
            if (!On && rb.linearVelocity.sqrMagnitude < .04f && rb.IsSleeping()) return;
            float tune = driven ? 1 + .14f * game.save.engine : 1, gripUp = driven ? 1 + .12f * game.save.tyres : 1, brakeUp = driven ? 1 + .15f * game.save.brakes : 1, top = spec.top * (driven ? 1 + .08f * game.save.engine : 1);
            if (spec.twoWheel) { if (!wreck) { Ride(dt, hb, fs, tune, gripUp, brakeUp, top); Sweep(game, dt); } return; }
            Tyres(dt, hb, fs, tune, gripUp, brakeUp, top);
            Sweep(game, dt);
        }

        /// <summary>Two wheels in line. The rider leans the bike and the lean makes it turn, so it goes into a bend late and wide when it is fast and turns on the spot when it is slow. Tyres have only so much grip for braking and turning together.</summary>
        void Ride(float dt, bool hb, float vf, float tune, float gripUp, float brakeUp, float top)
        {
            const float G = 9.81f; bool on = On; var yaw = Quaternion.Euler(0, rb.rotation.eulerAngles.y, 0); if ((rb.rotation * Vector3.up).y < .99999f) { rb.rotation = yaw; var spin = rb.angularVelocity; rb.angularVelocity = Vector3.up * spin.y; }   /* the body itself stays level, or a corner of its box would drag on the road */ Vector3 f = yaw * Vector3.forward, s = yaw * Vector3.right, p = rb.position, vel = rb.linearVelocity; float v = Mathf.Abs(vf), vs = Vector3.Dot(vel, s), st = on ? steer : 0, th = on ? throttle : 0;
            // the ground under both wheels: springs carry the bike, the difference tilts it
            bool F = Physics.Raycast(p + f * zf + Vector3.up * .9f, Vector3.down, out var a, 1.15f, Layers.WorldMask, QueryTriggerInteraction.Ignore) && a.normal.y > .55f && a.point.y < p.y + .45f, B = Physics.Raycast(p + f * zr + Vector3.up * .9f, Vector3.down, out var b, 1.15f, Layers.WorldMask, QueryTriggerInteraction.Ignore) && b.normal.y > .55f && b.point.y < p.y + .45f; grounded = F || B; if (!grounded) { dive = Mathf.Lerp(dive, -3, dt * 2); return; }
            float ya = F ? a.point.y : b.point.y, yb = B ? b.point.y : ya, mid = Mathf.Lerp(ya, yb, zf / (zf - zr)); slope = Mathf.Lerp(slope, Mathf.Clamp(Mathf.Atan2(ya - yb, zf - zr) * Mathf.Rad2Deg, -24, 24), dt * 11); var n = ((F ? a.normal : b.normal) + (B ? b.normal : a.normal)).normalized; float push = Mathf.Clamp(G * (.07f + mid - p.y) / .07f - Vector3.Dot(vel, n) * G * 1.3f, 0, G * 6);
            // throttle and brakes: strong pull at low speed, less and less towards the top, and hands that take a moment
            float mu = spec.grip * gripUp * Mathf.Lerp(1, .7f, Game.I.day.Wet), most = mu * G * .95f; bool braking = th < 0 && vf > .4f; twist = Mathf.MoveTowards(twist, Mathf.Max(0, th), dt / (th > twist ? .38f : .12f)); grab = Mathf.MoveTowards(grab, braking ? -th : 0, dt / .17f);
            float drag = spec.accel * .36f / (top * top), acc = spec.accel * tune * twist * Mathf.Min(1, top * .36f / Mathf.Max(v, .1f)) - drag * vf * v - Mathf.Clamp(vf * 2, -1, 1) * (on ? Mathf.Lerp(.95f, .12f, twist) : 3) - grab * spec.brake * brakeUp; if (hb) acc -= Mathf.Clamp(vf * 2, -1, 1) * 4.4f; if (th < 0 && !braking) acc = vf > -1.2f ? -1.5f : 0;   // backwards only at walking pace, with the feet
            acc = Mathf.Clamp(acc, -most, most); if (vf > 0 && (grab > 0 || hb || !on) && !(th < 0 && !braking)) acc = Mathf.Max(acc, -vf / dt);
            float side = Mathf.Sqrt(Mathf.Max(most * most * .06f, most * most - acc * acc * .8f)); if (hb && v > 2) side *= .42f;   // a locked back wheel steps out
            // steering: how tight a bend this speed allows, the lean that holds it, and the turn that the lean gives
            float far = Mathf.Min(38, Mathf.Atan(mu * .92f) * Mathf.Rad2Deg), hold = G * Mathf.Tan(far * Mathf.Deg2Rad) * (acc < -3 ? .72f : 1), bend = st * Mathf.Min(.46f, hold / Mathf.Max(v * v, .01f)), to = Mathf.Atan(bend * v * v / G) * Mathf.Rad2Deg; rest = on && v < .9f ? 1 : 0;
            if (!on) to = -8; else if (v < .7f) to = -4.5f; else if (v < 4.5f) to += (Mathf.PerlinNoise(Time.time * 1.3f, id.Length) - .5f) * 5 * (1 - v / 4.5f); float w = on ? Mathf.Lerp(7.5f, 4.4f, v / 24) : 6; leanV += ((to - lean) * w * w - 1.8f * w * leanV) * dt; lean += leanV * dt;
            float turn = Mathf.Lerp(bend * vf, G * Mathf.Tan(lean * Mathf.Deg2Rad) / Mathf.Max(v, 1) * Mathf.Sign(vf), Mathf.InverseLerp(1.6f, 4.5f, v)); if (hb) turn += st * Mathf.Clamp01(v / 8); var av = rb.angularVelocity; av.y = Mathf.Lerp(av.y, turn, .4f); rb.angularVelocity = av;
            steerNow = Mathf.Lerp(steerNow, Mathf.Clamp(Mathf.Atan(turn * (zf - zr) / Mathf.Max(v, 1.2f)) * Mathf.Rad2Deg * (vf < 0 ? -1 : 1) + st * 28 * Mathf.Clamp01(1 - v / 1.5f) - leanV * .05f, -36, 36), dt * 14);   // the bars go the other way for a moment as it drops into the bend
            rb.AddForce(f * acc + s * Mathf.Clamp(-vs / dt * .8f, -side, side) + Vector3.up * push, ForceMode.Acceleration); dive = Mathf.Lerp(dive, Mathf.Clamp(-acc * .32f, -1.7f, 2.6f), dt * 7); hop = (Mathf.PerlinNoise(Time.time * Mathf.Min(v, 16) * .8f, 3) - .5f) * .018f * Mathf.Clamp01(v / 9);
            Slide = v > 1 ? Mathf.Atan2(vs, v) * Mathf.Rad2Deg : 0; if (driven && v > 6.5f && Mathf.Abs(Slide) > 38) { float was = vel.magnitude; Game.I.player.Thrown(vel * .55f + Vector3.up * 1.2f, (was - 4) * 1.5f); Topple(-s * Mathf.Sign(vs)); }   // too much back brake in a bend: it goes down on its side
        }

        void KnockProp(Game game, PropRef r, Vector3 dir, float sp, Vector3 at)
        {
            var lr = game.render.KnockLoose(r);
            float ratio = Mathf.Clamp(spec.mass / (spec.mass + r.mass * 2.5f), .25f, .85f);
            float pop = r.asset is "Drums" or "Barricade" ? Mathf.Clamp(sp * .04f * (60f / Mathf.Max(r.mass, 40f)), .04f, .35f) : Mathf.Clamp(sp * .12f, .25f, .95f);
            lr.linearVelocity = dir * (sp * ratio) + Vector3.up * pop;
            lr.angularVelocity = Vector3.Cross(Vector3.up, dir) * Mathf.Clamp(sp * .25f, .8f, 3.5f) + Random.insideUnitSphere * (r.mass > 100 ? .8f : 2.2f);
            rb.linearVelocity *= 1 - Mathf.Clamp(r.mass / (spec.mass + r.mass) * 1.15f, .03f, .55f);
            if (sp > 3.5f && r.asset is "Barricade" or "Drums") game.combat.Wreckage(at, -dir, sp * .65f, r.asset == "Drums" ? new Color(.12f, .32f, .62f) : new Color(.78f, .16f, .14f));
            game.Crash(this, sp * (r.asset is "Barricade" or "Drums" ? .72f : .5f), at);
        }

        /// <summary>Knocks light props out of the way before their static colliders would stop us dead.</summary>
        void Sweep(Game game, float dt)
        {
            float sp = rb.linearVelocity.magnitude; if (sp > 2.5f)
            {
                var dir = rb.linearVelocity / sp; int c = Physics.OverlapBoxNonAlloc(transform.TransformPoint(box.center) + dir * (sp * dt * 2 + .12f), box.size / 2, hits, transform.rotation, 1 << Layers.Prop | 1 << Layers.Vehicle);
                for (int i = 0; i < c; i++) if (hits[i].gameObject.layer == Layers.Vehicle) { if (hits[i].TryGetComponent<TrafficCar>(out var tc) && !tc.Loose && Vector3.Dot(rb.linearVelocity - tc.Fwd * tc.speed, dir) > 2) tc.Brace(); }
                    else if (sp > 3.5f && hits[i].TryGetComponent<PropRef>(out var pv) && pv.kind == PropKind.Vehicle && pv.asset is not ("Scooter" or "Motorbike" or "Ola" or "Vespa")) game.Promote(pv);   // a parked car takes the hit with its own weight
                    else if (hits[i].TryGetComponent<PropRef>(out var r) && (r.kind == PropKind.Light || (r.kind == PropKind.Vehicle && r.asset is "Scooter" or "Motorbike" or "Ola" or "Vespa"))) { float minSp = r.asset == "Drums" ? 5.5f : r.asset == "Barricade" ? 4.5f : 2.5f; if (sp >= minSp) KnockProp(game, r, dir, sp, r.transform.position + Vector3.up * .5f); }
            }
        }

        void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude; if (v < 2.5f || c.contactCount == 0 || c.gameObject.layer is Layers.Player or Layers.People or Layers.Fighter) return; var k = c.GetContact(0); if (spec.twoWheel) { float hard = Mathf.Abs(Vector3.Dot(c.relativeVelocity, k.normal)); if (driven && hard < 5.4f) leanV += Random.Range(-1f, 1f) * v * 9; v = Mathf.Max(hard, v * .3f); }   // brushing along a wall is not a crash
            if (Mathf.Abs(k.normal.y) > .8f || Time.time - lastHit < .25f) return; lastHit = Time.time; met = $"{c.collider.name} at {v:0.0} m/s"; var pl = Game.I.player.vehicle;
            if (!spec.twoWheel && spec.mass >= 1600 && rb.linearVelocity.y > 1.4f) { var vel = rb.linearVelocity; vel.y = Mathf.Min(vel.y, 1.4f); rb.linearVelocity = vel; }
            if (c.collider.TryGetComponent<PropRef>(out var r)) { if (r.kind == PropKind.Vehicle) Game.I.Promote(r); else if (r.kind == PropKind.Light && v > 3.2f) { var push = (-k.normal).XZ().X0Z().normalized; if (push.sqrMagnitude > .01f) KnockProp(Game.I, r, push, v, k.point); return; } }
            Struck(k.point, k.normal, v, driven || c.rigidbody && pl && c.rigidbody == pl.rb); if (driven) Game.I.Crash(this, v, k.point);
        }
        /// <summary>A hit from another vehicle, a wall or a pole: dents, bits and pieces, and a bike throws its rider.</summary>
        public void Struck(Vector3 at, Vector3 n, float v, bool mine)
        {
            crashes++; if (v > 5.5f) Game.I.crowd.Scare(at, Mathf.Clamp(v * 2.4f, 14, 34)); if (v > 7 && !wreck) Damage((v - 6) * (ai ? 1.1f : 1.7f), mine); if (v > 3.5f) Game.I.combat.Wreckage(at, n, v, paint ?? new Color(.2f, .2f, .21f)); if (!spec.twoWheel) { visual.Dent(at, n, v); if (driven && v > 11) Game.I.player.Hurt((v - 10) * 2.2f, n); return; }
            if (v < 5.4f || fallen) return; var vel = rb.linearVelocity; if (driven) Game.I.player.Thrown(-n * Mathf.Min(v, 11) * .55f + vel * .3f + Vector3.up * 3, (v - 4) * 2.6f); Topple(Vector3.Dot(n, transform.right) > 0 ? transform.right : -transform.right);
        }

        /// <summary>A clear spot beside the vehicle for someone to stand.</summary>
        public Vector3 ExitPoint()
        {
            var b = model.bounds; float x = b.extents.x + .55f; Vector3[] c = { new(-x, 0, 0), new(x, 0, 0), new(0, 0, b.min.z - .6f), new(0, 0, b.max.z + .6f), new(-x, 0, 1.4f), new(x, 0, -1.4f) };
            foreach (var q in c) { var p = transform.TransformPoint(q); p.y = 0; if (!Physics.CheckCapsule(p + Vector3.up * .55f, p + Vector3.up * 1.5f, .28f, Layers.SolidMask)) return p + Vector3.up * .2f; }
            return transform.position + Vector3.up * (b.max.y + .2f);
        }
    }
}
