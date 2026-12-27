using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace GheeTown
{
    public enum PropKind { Fixed, Light, Vehicle }
    /// <summary>Links a prop's collider back to its instance.</summary>
    public class PropRef : MonoBehaviour { public int index; public PropKind kind; public string asset; public float mass; }

    /// <summary>Knows every placed object of the city: where it stands, what one bumps into, what can be knocked over. The drawing itself is done by <see cref="CityBatch"/>: full detail near the camera, one merged mesh per 100 m cell further away.</summary>
    [DefaultExecutionOrder(500)]
    public class WorldRenderer : MonoBehaviour
    {
        public float detailDistance = 125, farDistance = 1300; public int drawnInstances;
        WorldData w; CityBatch city; Matrix4x4[] mat; Vector4[] sph; bool[] post; bool moved; readonly List<int> holes = new(); readonly List<(Mesh m, int sub, Bounds b)> mouths = new(); RenderParams mouthP;
        readonly Plane[] pl = new Plane[6]; PropRef[] refs; public readonly List<Vector3> lamps = new();
        Matrix4x4[] lampMat; RenderParams glow, rainP;

        static readonly HashSet<string> Knock = new() { "Scooter", "Motorbike", "Cycle", "Handcart", "FruitCart", "Stall", "ThelaFruit", "ThelaVeg", "ThelaFlowers", "ThelaBare", "ThelaSacks", "WoodCart", "IceCream", "Lumpia", "Panipuri", "Paan", "Ola", "Vespa", "CoffeeBags", "IronBench", "Barricade", "Cone", "Tyres", "Sacks", "Drums", "Garbage", "Pots", "Bins", "Bags", "Rubbish", "Crates", "Bench" };
        static readonly HashSet<string> Cars = new() { "AutoRickshaw", "Taxi", "Bus", "Truck", "Scooter", "Motorbike", "Alto", "Tiago", "Brezza", "Nano", "Sonata", "Dzire", "Eeco", "Fortuner", "WagonR", "Ertiga", "Virtus", "Maruti800", "Ola", "Vespa", "Thar", "Carry", "MiniTruck", "Jcb" };

        public void Init(WorldData data)
        {
            w = data; int n = w.items.Length; mat = new Matrix4x4[n]; sph = new Vector4[n]; refs = new PropRef[n]; post = new bool[w.kit.Length]; city = new CityBatch(w); moved = true;
            for (int a = 0; a < w.kit.Length; a++) post[a] = WorldData.Kind(w.kitNames[a]) is "Ladder" || w.kitNames[a].StartsWith("Soil");
            var root = new GameObject("PropColliders").transform;
            for (int i = 0; i < n; i++)
            {
                var it = w.items[i]; var rot = Quaternion.Euler(0, it.yaw, 0); var b = w.kit[it.asset].bounds; mat[i] = Matrix4x4.TRS(it.pos, rot, Vector3.one * it.scale);
                Vector3 c = it.pos + rot * b.center * it.scale; sph[i] = new Vector4(c.x, c.y, c.z, b.extents.magnitude * it.scale); string nm = WorldData.Kind(w.kitNames[it.asset]);
                if (nm.StartsWith("SoilSandHeap") || nm.StartsWith("SoilGravelHeap")) { var hp = new GameObject(nm) { layer = Layers.Heap }; hp.transform.parent = root; hp.transform.SetPositionAndRotation(it.pos, rot); hp.transform.localScale = Vector3.one * it.scale; hp.AddComponent<MeshCollider>().sharedMesh = w.looks[it.asset].low; continue; }   // one climbs over these, on foot or on wheels
                if (nm.StartsWith("Soil") || nm.StartsWith("P_") || nm.StartsWith("D_") || nm.StartsWith("B_") || nm.StartsWith("Hut") || nm.StartsWith("Slum") || nm.StartsWith("Litter") || nm is "TankHouse" or "Tetra" or "Track" or "Divider" or "DividerEnd" or "SatDish" or "Ladder" or "OrnateDoor" || nm.StartsWith("Home_") || nm.StartsWith("Shop_")) continue;   // no colliders on paper; walls, posts and dividers have theirs in the street mesh
                if (nm == "ElectricPole") lamps.Add(it.pos + rot * new Vector3(1.6f, 7.75f, 0)); if (nm == "SeaLamp") lamps.Add(it.pos + Vector3.up * (b.max.y - .12f));
                var g = new GameObject(nm) { layer = nm is "MyHome" or "FootBridge" or "Toilet" ? Layers.World : Layers.Prop }; g.transform.parent = root; g.transform.SetPositionAndRotation(it.pos, rot); g.transform.localScale = Vector3.one * it.scale;
                if (nm is "FootBridge" or "Toilet") { g.AddComponent<MeshCollider>().sharedMesh = w.kit[it.asset]; continue; }   // people walk up and into these
                if (nm == "RailMast") { foreach (int q in new[] { -1, 1 }) { var leg = g.AddComponent<BoxCollider>(); leg.center = new Vector3(0, 2, q * 5.35f); leg.size = new Vector3(.4f, 4, .6f); } continue; }
                var bc = g.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = b.size; float post = nm == "ElectricPole" ? .32f : nm.StartsWith("Tree") || nm is "Palm" or "Mango" or "MangoTree" ? .5f : nm == "SeaLamp" ? .26f : 0;
                if (post > 0) { float h = Mathf.Max(4f, b.size.y * .85f); bc.center = new Vector3(0, h * .5f, 0); bc.size = new Vector3(post, h, post); } else if (nm == "Transformer") { bc.center = new Vector3(0, 2, 0); bc.size = new Vector3(.7f, 4, 2.8f); } else if (nm == "Billboard") { bc.center = new Vector3(0, 2, .2f); bc.size = new Vector3(4.3f, 4, .3f); }
                var r = g.AddComponent<PropRef>(); r.index = i; r.asset = nm; r.kind = Cars.Contains(nm) ? PropKind.Vehicle : Knock.Contains(nm) ? PropKind.Light : PropKind.Fixed; r.mass = nm switch { "Drums" => 220, "Sacks" => 90, "Garbage" => 25, "Bins" => 30, "Bags" => 14, "Rubbish" => 10, "Crates" => 24, "Bench" => 55, "Pots" => 40, "Stall" => 80, "FruitCart" => 110, "Handcart" => 90, "Cycle" => 18, "ThelaFruit" or "ThelaVeg" or "ThelaSacks" => 130, "ThelaFlowers" or "ThelaBare" => 95, "WoodCart" => 110, "IceCream" or "Lumpia" => 105, "CoffeeBags" => 80, "IronBench" => 45, "Barricade" => 75, "Cone" => 3, "Tyres" => 60, "Panipuri" => 100, "Paan" => 170, _ => 150 }; refs[i] = r;
            }
            var all = new Bounds(Vector3.zero, Vector3.one * 12000); lampMat = lamps.ConvertAll(p => Matrix4x4.TRS(p, Quaternion.identity, Vector3.one)).ToArray(); rainP = new RenderParams(w.rain) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = all }; glow = new RenderParams(w.glow) { shadowCastingMode = ShadowCastingMode.Off, worldBounds = all };
            // the mouths of the gutters are drawn by a shader of their own, and only matter close by
            foreach (var c in w.cells) if (c.groundMats != null) for (int k = 0; k < c.groundMats.Length; k++) if (c.groundMats[k].name == "Street_Mouth") { mouths.Add((c.ground, k, c.ground.GetSubMesh(k).bounds)); mouthP = new RenderParams(c.groundMats[k]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }; }
            // mask the conflicting "Paan ki Dukaan" fascia sign on the Paan stall placed at Baba's Tapri ("Baba Cutting Chai")
            var tapriPoi = System.Array.Find(w.pois, p => p.name == "Baba's Tapri");
            if (tapriPoi != null)
            {
                int best = -1; float bestD = 18 * 18;
                for (int i = 0; i < n; i++) if (WorldData.Kind(w.kitNames[w.items[i].asset]) == "Paan") { float d2 = (w.items[i].pos - tapriPoi.stop).XZ().sqrMagnitude; if (d2 < bestD) { bestD = d2; best = i; } }
                if (best >= 0)
                {
                    var it = w.items[best]; var b = w.kit[it.asset].bounds;
                    var mask = GameObject.CreatePrimitive(PrimitiveType.Cube); mask.name = "TapriFasciaCover"; Destroy(mask.GetComponent<Collider>());
                    mask.transform.parent = root; mask.transform.SetPositionAndRotation(it.pos + Quaternion.Euler(0, it.yaw, 0) * new Vector3(0, b.max.y * .87f * it.scale, (b.max.z + .035f) * it.scale), Quaternion.Euler(0, it.yaw, 0));
                    mask.transform.localScale = new Vector3(b.size.x * .94f * it.scale, .46f * it.scale, .06f);
                    var fm = new Material(w.tarps[4]) { name = "TapriFascia" }; fm.DisableKeyword("GTC_CUT"); fm.DisableKeyword("GTC_WALL"); fm.SetFloat("_ClearCoatMask", 0); fm.SetColor("_BaseColor", new Color(.52f, .10f, .09f)); fm.SetFloat("_Smoothness", .25f);
                    var mr = mask.GetComponent<MeshRenderer>(); mr.sharedMaterial = fm; mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        public void Hide(int i) { city.Wait(); city.state[i] = CityBatch.Gone; if (refs[i]) refs[i].gameObject.SetActive(false); }
        public void Restore(int i) { city.Wait(); city.state[i] = CityBatch.Here; if (refs[i]) refs[i].gameObject.SetActive(true); }
        public Matrix4x4 Placement(int i) => mat[i];
        /// <summary>The parked vehicles round a place, those that are really standing there.</summary>
        public List<int> Parked(Vector3 at, float r) { city.Wait(); var l = new List<int>(); for (int i = 0; i < refs.Length; i++) if (refs[i] && refs[i].kind == PropKind.Vehicle && city.state[i] == CityBatch.Here && (refs[i].transform.position - at).sqrMagnitude < r * r) l.Add(i); return l; }
        public void Shift(int i, Vector3 by) { mat[i] = Matrix4x4.Translate(by) * mat[i]; sph[i] += (Vector4)by; refs[i].transform.position += by; moved = true; }

        /// <summary>Turns a light prop into a loose rigidbody.</summary>
        public Rigidbody KnockLoose(PropRef r)
        {
            Hide(r.index); var it = w.items[r.index]; var g = new GameObject("Loose_" + r.asset) { layer = Layers.Prop }; g.transform.SetPositionAndRotation(r.transform.position + Vector3.up * .03f, r.transform.rotation); g.transform.localScale = r.transform.localScale;
            g.AddComponent<MeshFilter>().sharedMesh = w.kit[it.asset]; g.AddComponent<MeshRenderer>().sharedMaterials = w.looks[it.asset].mats; var b = w.kit[it.asset].bounds; var bc = g.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = b.size * .94f;
            var rb = g.AddComponent<Rigidbody>(); rb.mass = r.mass; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = r.asset is "Barricade" or "Drums" ? CollisionDetectionMode.Continuous : CollisionDetectionMode.Discrete;
            rb.angularDamping = r.asset == "Drums" ? 1.8f : r.asset == "Barricade" ? 1.2f : .6f;
            rb.linearDamping = r.asset == "Drums" ? 1.6f : r.asset == "Barricade" ? 1.0f : .25f;
            StartCoroutine(Settle(g, r.asset is "Barricade" or "Drums" ? 2.6f : .9f)); loose.Enqueue((g, r.index)); if (loose.Count > 30) { var o = loose.Dequeue(); if (o.Item1) Destroy(o.Item1); Restore(o.Item2); }
            return rb;
        }
        /// <summary>After the knock, vehicles pass through debris so it cannot wedge under a bumper.</summary>
        static System.Collections.IEnumerator Settle(GameObject g, float wait) { yield return new WaitForSeconds(wait); if (g) g.layer = Layers.Debris; }
        readonly Queue<(GameObject, int)> loose = new();

        int warm = 6; /// <summary>Behind the logo, one speck of everything that turns up later in the game: rain, smoke, skid marks, money beacons, and things with a hole in them.</summary>
        void Warm(Vector3 at)
        {
            var spot = Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * .0002f); var box = new Bounds(at, Vector3.one); void Speck(Material m, Mesh q, int sub = 0) { if (m && q) Graphics.RenderMesh(new RenderParams(m) { worldBounds = box, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true }, q, Mathf.Min(sub, q.subMeshCount - 1), spot); } Graphics.RenderMesh(rainP, w.rainMesh, 0, Matrix4x4.identity);
            foreach (var m in new[] { w.fx, w.smoke, w.beacon, w.sirenRed, w.sirenBlue }) Speck(m, w.lampHead); foreach (var v in w.vehicles) { for (int s = 0; s < v.mats.Length; s++) Speck(v.mats[s], v.body, s); if (v.plates) Speck(v.plateMat[0], v.plates); } foreach (var g in w.guns) Speck(g.mats[0], g.mesh);
            var seen = new HashSet<string>(); for (int a = 0; a < w.looks.Length; a++) for (int s = 0; s < w.looks[a].mats.Length; s++) { var m = w.looks[a].mats[s]; if (m.name.StartsWith("Soil") || !seen.Add(string.Join(' ', m.shaderKeywords) + m.renderQueue)) continue; one[0] = spot; var h = new RenderParams(new Material(m)) { worldBounds = box, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true }; h.material.EnableKeyword("GTC_CUT"); Graphics.RenderMeshInstanced(h, w.kit[a], s, one, 1); }
        }
        void OnDisable() { if (city != null) city.on = false; }
        void OnDestroy() { city?.Dispose(); city = null; }

        void LateUpdate()
        {
            Clock.Stop(); var rig = Game.I ? Game.I.cam : null; if (!rig || city == null) return; city.Wait(); drawnInstances = city.Drawn; if (moved) { moved = false; city.Fill(w, mat, sph); } foreach (int i in holes) if (city.state[i] == CityBatch.Holed) city.state[i] = CityBatch.Here; holes.Clear(); seeThrough = 0; if (Game.I.home.Shown) { city.on = false; return; }
            var cp = rig.transform.position; city.Look(cp, detailDistance, farDistance); GeometryUtility.CalculateFrustumPlanes(rig.cam, pl); foreach (var (m, sub, b) in mouths) if (b.SqrDistance(cp) < 80 * 80 && GeometryUtility.TestPlanesAABB(pl, b)) { mouthP.worldBounds = b; Graphics.RenderMesh(mouthP, m, sub, Matrix4x4.identity); }
            if (CameraRig.reach > .02f) foreach (var c in w.cells)
            {
                var b = c.bounds; if (b.SqrDistance(cp) > 20 * 20) continue; for (int i = c.itemStart, e = c.itemStart + c.itemCount; i < e; i++) { ref var s = ref sph[i]; float dx = s.x - cp.x, dz = s.z - cp.z; if (dx * dx + dz * dz > 15 * 15 || city.state[i] != CityBatch.Here) continue; int a = w.items[i].asset; if (post[a] || !Between(i, a, cp)) continue; city.state[i] = CityBatch.Holed; holes.Add(i); See(i, a); }
            }
            if (warm > 0 && --warm == 2) Warm(cp + rig.transform.forward * 3);
            if (Game.I.day && Game.I.day.Rain > .02f) Graphics.RenderMesh(rainP, w.rainMesh, 0, Matrix4x4.identity);
            if (Game.I.day && Game.I.day.Night > .25f && lampMat.Length > 0) Graphics.RenderMeshInstanced(glow, w.lampHead, 0, lampMat, Mathf.Min(500, lampMat.Length));
        }

        // ---- what stands between the camera and the player is drawn with a hole in it. Only those few: pixels that may be thrown away cost the graphics chip a lot
        readonly Dictionary<Material, RenderParams> holed = new(); readonly Matrix4x4[] one = new Matrix4x4[1]; public int seeThrough;
        bool Between(int i, int a, Vector3 cp)
        {
            var inv = mat[i].inverse; Vector3 p = inv.MultiplyPoint3x4(cp), d = inv.MultiplyVector((CameraRig.seen - cp) * CameraRig.reach); var b = w.kit[a].bounds; Vector3 lo = b.min - Vector3.one * .5f, hi = b.max + Vector3.one * .5f; float t0 = 0, t1 = 1;
            for (int k = 0; k < 3; k++) { if (Mathf.Abs(d[k]) < 1e-5f) { if (p[k] < lo[k] || p[k] > hi[k]) return false; continue; } float u = (lo[k] - p[k]) / d[k], v = (hi[k] - p[k]) / d[k]; if (u > v) (u, v) = (v, u); t0 = Mathf.Max(t0, u); t1 = Mathf.Min(t1, v); if (t0 > t1) return false; }
            return true;
        }
        void See(int i, int a)
        {
            seeThrough++; one[0] = mat[i]; var ms = w.looks[a].mats; for (int s = 0; s < ms.Length; s++) { if (!holed.TryGetValue(ms[s], out var h)) { var m = new Material(ms[s]); m.EnableKeyword("GTC_CUT"); h = new RenderParams(m) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true }; holed[ms[s]] = h; } h.worldBounds = new Bounds((Vector3)sph[i], Vector3.one * (sph[i].w * 2)); Graphics.RenderMeshInstanced(h, w.kit[a], s, one, 1); }
        }
    }
}
