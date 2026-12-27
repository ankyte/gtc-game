using System.Collections.Generic;
using UnityEngine;

namespace GheeTown
{
    /// <summary>Where the front doors of each car are. Metres along the car from its middle, and up from the road.</summary>
    public readonly struct DoorCut
    {
        /// <summary>hinge edge, rear edge, sill, foot of the windscreen pillar, top of the window frame, where the pillar meets the roof.</summary>
        public readonly float front, rear, sill, belt, top, pillar; DoorCut(float f, float r, float s, float b, float t, float p) { front = f; rear = r; sill = s; belt = b; top = t; pillar = p; }
        static readonly Dictionary<string, DoorCut> all = new()
        {
            ["Alto"] = new(.76f, -.33f, .31f, 1.0f, 1.43f, .02f), ["Brezza"] = new(.76f, -.39f, .54f, 1.12f, 1.52f, .17f), ["Carry"] = new(1.2f, .46f, .7f, 1.26f, 1.73f, 1.08f), ["Dzire"] = new(.76f, -.21f, .29f, 1.03f, 1.44f, .24f), ["Eeco"] = new(1.08f, .13f, .31f, 1.14f, 1.66f, .77f), ["Ertiga"] = new(1f, 0, .32f, 1.07f, 1.55f, .28f),
            ["Fortuner"] = new(.97f, -.18f, .5f, 1.21f, 1.65f, .29f), ["Taxi"] = new(.84f, -.22f, .35f, 1.0f, 1.45f, .33f), ["Maruti800"] = new(.78f, -.27f, .3f, .94f, 1.37f, .28f), ["MiniTruck"] = new(1.7f, .5f, .62f, 1.16f, 1.74f, 1.37f), ["Nano"] = new(.77f, -.27f, .36f, 1.01f, 1.59f, .21f), ["PoliceCar"] = new(.7f, -.22f, .54f, 1.18f, 1.67f, .46f),
            ["Sonata"] = new(1.08f, -.15f, .31f, 1.02f, 1.45f, .39f), ["Thar"] = new(.7f, -.22f, .5f, 1.16f, 1.65f, .51f), ["Tiago"] = new(.76f, -.36f, .37f, 1.07f, 1.51f, .21f), ["Virtus"] = new(.99f, -.17f, .35f, .98f, 1.38f, .34f), ["WagonR"] = new(.62f, -.38f, .32f, 1.03f, 1.49f, .36f)
        };
        public static bool Has(string id) => all.ContainsKey(id); public static DoorCut Of(string id) => all[id];
        /// <summary>Where the hips of whoever sits here are, for the right-hand seat.</summary>
        public Vector3 Seat(float half) => new(Mathf.Min(.37f, half - .42f), sill + .26f, Mathf.Lerp(rear, front, .2f));
        /// <summary>The five edges of the opening as lines: a point is inside when Dot(xy, p) is less than z.</summary>
        public Vector3[] Edges()
        {
            var c = new[] { new Vector2(front, sill), new Vector2(front, belt), new Vector2(pillar, top), new Vector2(rear, top), new Vector2(rear, sill) }; Vector2 mid = Vector2.zero; foreach (var q in c) mid += q / 5; var e = new Vector3[5];
            for (int i = 0; i < 5; i++) { Vector2 a = c[i], d = (c[(i + 1) % 5] - a).normalized, n = new(-d.y, d.x); if (Vector2.Dot(n, mid - a) > 0) n = -n; e[i] = new Vector3(n.x, n.y, Vector2.Dot(n, a)); } return e;
        }
    }

    public partial class VehicleVisual
    {
        CarDoor right, left; public bool Doored => DoorCut.Has(model.id); public CarDoor DoorOn(int side) => side > 0 ? right : left;
        /// <summary>Opens or shuts a front door. side is 1 for the right and -1 for the left.</summary>
        public void Door(int side, bool open, float secs = .5f)
        {
            if (!Doored) return; var d = DoorOn(side); if (!d) { if (!open) return; d = CarDoor.Cut(this, side); if (side > 0) right = d; else left = d; } d.Go(open, secs);
        }
        /// <summary>Puts the whole body back in one piece at once, before it is dented or given to somebody else.</summary>
        public void ShutAll() { if (right) right.Gone(); if (left) left.Gone(); right = left = null; }
        internal void Forget(CarDoor d) { if (d == right) right = null; if (d == left) left = null; }
        public MeshFilter Shell => GetComponent<MeshFilter>();
    }

    /// <summary>A door cut out of the bodywork while it is in use. The car goes back to one piece when it is shut.</summary>
    public class CarDoor : MonoBehaviour
    {
        VehicleVisual v; int side; float now, to, speed; Mesh whole, rest, leaf; GameObject cabin; public float Open => now; static readonly Dictionary<(VehicleModel, int), (Mesh rest, Mesh leaf, float x)> cache = new(); static Material trim, seat; bool own;
        public static CarDoor Cut(VehicleVisual v, int side)
        {
            var cut = DoorCut.Of(v.model.id); var mf = v.Shell; var whole = mf.sharedMesh; var key = (v.model, side); bool plain = whole == v.model.body; if (!plain || !cache.TryGetValue(key, out var c)) { c = Split(whole, cut, side, v.model.bounds.extents.x); if (plain) cache[key] = c; }
            var g = new GameObject("Door"); g.transform.SetParent(v.transform, false); g.transform.localPosition = new Vector3(c.x * side, 0, cut.front); var d = g.AddComponent<CarDoor>(); d.v = v; d.side = side; d.whole = whole; d.rest = c.rest; d.leaf = c.leaf; d.own = !plain; if (!trim) { trim = new Material(v.model.mats[0].shader); trim.CopyPropertiesFromMaterial(v.model.wheels[0].mats is { Length: > 0 } wm ? wm[0] : v.model.mats[0]); trim.SetTexture("_BaseMap", null); trim.SetTexture("_BumpMap", null); trim.DisableKeyword("_NORMALMAP"); trim.SetFloat("_Metallic", 0); trim.SetFloat("_Cull", 0); trim.SetFloat("_ClearCoatMask", 0); trim.SetFloat("_Smoothness", .22f); trim.SetColor("_BaseColor", new Color(.055f, .053f, .055f)); seat = new Material(trim); seat.SetColor("_BaseColor", new Color(.17f, .145f, .12f)); }
            g.AddComponent<MeshFilter>().sharedMesh = c.leaf; g.AddComponent<MeshRenderer>().sharedMaterials = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Append(v.GetComponent<MeshRenderer>().sharedMaterials, trim)); mf.sharedMesh = c.rest; d.Cabin(cut); return d;
        }
        public void Go(bool open, float secs) { to = open ? 1 : 0; speed = 1 / Mathf.Max(.05f, secs); }
        /// <summary>Back into the frame, and the car is whole again.</summary>
        public void Gone() { if (v) { if (v.Shell.sharedMesh == rest) v.Shell.sharedMesh = whole; v.Forget(this); } if (cabin) Destroy(cabin); if (own) { Destroy(rest); Destroy(leaf); } Destroy(gameObject); }
        void Update()
        {
            float was = now; now = Mathf.MoveTowards(now, to, Time.deltaTime * speed); float e = to > .5f ? 1 - (1 - now) * (1 - now) : now * now * (3 - 2 * now) * .5f + now * .5f; transform.localRotation = Quaternion.Euler(0, -74 * side * e, 0);
            if (now <= 0 && to <= 0 && was > 0) Gone();
        }
        void OnDisable() { if (gameObject.scene.isLoaded && v) { if (v.Shell.sharedMesh == rest) v.Shell.sharedMesh = whole; v.Forget(this); Destroy(gameObject); if (cabin) Destroy(cabin); } }

        /// <summary>What one sees through the open door: seats, floor, dashboard and wheel.</summary>
        void Cabin(DoorCut c)
        {
            foreach (Transform t in v.transform) if (t.name == "Cabin") return; cabin = new GameObject("Cabin"); cabin.transform.SetParent(v.transform, false); float w = v.model.bounds.extents.x - .13f, back = Mathf.Max(v.model.bounds.min.z + .35f, c.rear - 1.05f); var S = c.Seat(v.model.bounds.extents.x);
            void B(Vector3 at, Vector3 size, Material m, float tilt = 0, PrimitiveType p = PrimitiveType.Cube) { var g = GameObject.CreatePrimitive(p); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(cabin.transform, false); g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = Quaternion.Euler(tilt, 0, 0); var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            B(new Vector3(0, c.sill + .02f, (c.front + back) / 2), new Vector3(w * 2, .05f, c.front - back), trim); foreach (int s in new[] { -1, 1 }) { B(new Vector3(S.x * s, S.y - .09f, S.z + .08f), new Vector3(.46f, .16f, .5f), seat, -6); B(new Vector3(S.x * s, S.y + .25f, S.z - .24f), new Vector3(.45f, .62f, .15f), seat, -14); B(new Vector3(S.x * s, S.y + .61f, S.z - .34f), new Vector3(.24f, .16f, .09f), seat, -14); }
            B(new Vector3(0, S.y - .05f, back + .3f), new Vector3(w * 1.8f, .2f, .45f), seat); B(new Vector3(0, S.y + .27f, back + .08f), new Vector3(w * 1.8f, .55f, .14f), seat, -12); B(new Vector3(0, Mathf.Min(c.belt - .02f, S.y + .27f), c.front - .1f), new Vector3(w * 1.94f, .24f, .36f), trim); B(new Vector3(0, S.y - .02f, S.z + .15f), new Vector3(.16f, .2f, .75f), trim);
            B(new Vector3(S.x, S.y + .27f, S.z + .44f), new Vector3(.36f, .012f, .36f), trim, -62, PrimitiveType.Cylinder); B(new Vector3(S.x, S.y + .2f, S.z + .56f), new Vector3(.05f, .13f, .05f), trim, -62, PrimitiveType.Cylinder);
        }

        // ---- cutting
        struct P { public Vector3 p, n; public Vector2 uv; public Vector4 t; public static P Mix(P a, P b, float k) => new() { p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k), uv = Vector2.Lerp(a.uv, b.uv, k), t = Vector4.Lerp(a.t, b.t, k) }; }
        class Bag { public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector2> uv = new(); public readonly List<Vector4> t = new(); public readonly List<int>[] f; readonly Dictionary<int, int> seen = new(); public Bag(int subs) { f = new List<int>[subs]; for (int i = 0; i < subs; i++) f[i] = new List<int>(); }
            public int Add(P q) { v.Add(q.p); n.Add(q.n); uv.Add(q.uv); t.Add(q.t); return v.Count - 1; } public int Old(int i, P q) { if (!seen.TryGetValue(i, out int k)) seen[i] = k = Add(q); return k; }
            public Mesh Make(string name, bool tan) { var m = new Mesh { name = name, indexFormat = v.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); if (tan) m.SetTangents(t); m.subMeshCount = f.Length; for (int i = 0; i < f.Length; i++) m.SetTriangles(f[i], i, false); m.RecalculateBounds(); return m; } }
        static (Mesh, Mesh, float) Split(Mesh m, DoorCut cut, int side, float half)
        {
            Vector3[] v = m.vertices, n = m.normals; var uv = m.uv; var tg = m.tangents; bool tan = tg.Length == v.Length; var edges = cut.Edges(); int subs = m.subMeshCount; var body = new Bag(subs); var door = new Bag(subs + 1); P Q(int i) => new() { p = v[i], n = n[i], uv = uv.Length > i ? uv[i] : default, t = tan ? tg[i] : default }; float near = half * .52f, x = 0; var poly = new List<P>(); var inn = new List<P>(); var ou = new List<P>();
            for (int s = 0; s < subs; s++)
            {
                var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2]; Vector3 A = v[a], B = v[b], C = v[c]; bool may = (A.x + B.x + C.x) * side > near * 3 && Mathf.Max(A.z, B.z, C.z) > cut.rear && Mathf.Min(A.z, B.z, C.z) < cut.front && Mathf.Max(A.y, B.y, C.y) > cut.sill && Mathf.Min(A.y, B.y, C.y) < cut.top; if (!may) { body.f[s].Add(body.Old(a, Q(a))); body.f[s].Add(body.Old(b, Q(b))); body.f[s].Add(body.Old(c, Q(c))); continue; }
                    poly.Clear(); poly.Add(Q(a)); poly.Add(Q(b)); poly.Add(Q(c)); foreach (var e in edges)
                    {
                        inn.Clear(); ou.Clear(); for (int k = 0; k < poly.Count; k++) { P p0 = poly[k], p1 = poly[(k + 1) % poly.Count]; float d0 = p0.p.z * e.x + p0.p.y * e.y - e.z, d1 = p1.p.z * e.x + p1.p.y * e.y - e.z; (d0 <= 0 ? inn : ou).Add(p0); if (d0 <= 0 != d1 <= 0) { var q = P.Mix(p0, p1, d0 / (d0 - d1)); inn.Add(q); ou.Add(q); } }
                        Fan(body, s, ou, Vector3.zero); poly.Clear(); poly.AddRange(inn); if (poly.Count < 3) break;
                    }
                    if (poly.Count >= 3) { Fan(door, s, poly, Vector3.zero); foreach (var q in poly) x = Mathf.Max(x, q.p.x * side); }
                }
            }
            // the leaf hangs from its front edge, and has a dark lining on the inside
            var hinge = new Vector3(x * side, 0, cut.front); int count = door.v.Count; for (int i = 0; i < count; i++) door.v[i] -= hinge; for (int s = 0; s < subs; s++) if (door.f[s].Count > 0) { var f = door.f[s]; int k0 = f.Count; for (int i = 0; i < k0; i += 3) { int j = door.v.Count; bool high = false; for (int k = 0; k < 3; k++) if (door.v[f[i + k]].y > cut.belt) high = true; if (high) continue; for (int k = 0; k < 3; k++) { int o = f[i + k]; door.v.Add(door.v[o] + Vector3.right * (-.055f * side)); door.n.Add(Vector3.right * -side); door.uv.Add(door.uv[o]); door.t.Add(door.t[o]); door.f[subs].Add(j + k); } } }
            return (body.Make(m.name + "_open", tan), door.Make(m.name + "_door", tan), x);
        }
        static void Fan(Bag g, int s, List<P> q, Vector3 off) { if (q.Count < 3) return; int k = g.v.Count; foreach (var p in q) g.Add(p); for (int i = 1; i + 1 < q.Count; i++) { g.f[s].Add(k); g.f[s].Add(k + i); g.f[s].Add(k + i + 1); } }
    }
}
