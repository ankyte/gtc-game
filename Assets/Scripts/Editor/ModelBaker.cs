using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GheeTown.EditorTools
{
    /// <summary>Imports the slimmed downloads in ModelData (made by Tools/convert.sh): people, vehicles and street props.</summary>
    public static class ModelBaker
    {
#pragma warning disable 0649
        [Serializable] class MeshJson { public string name; public int verts; public string[] subs; public int[] tris; public bool skinned; }
        /// <summary>Which way a foot points, in degrees to the right of straight ahead: the long axis of its sole.</summary>
        static float Toes(Part p, int bone, Vector3[] J)
        {
            var l = new List<Vector2>(); for (int i = 0; i < p.p.Length; i++) { var w = p.w[i]; float s = (w.boneIndex0 == bone ? w.weight0 : 0) + (w.boneIndex1 == bone ? w.weight1 : 0) + (w.boneIndex2 == bone ? w.weight2 : 0) + (w.boneIndex3 == bone ? w.weight3 : 0); if (s > .5f && p.p[i].y < .09f) l.Add(p.p[i].XZ()); }
            if (l.Count < 60) return 0; var c = l.Aggregate(Vector2.zero, (a, b) => a + b) / l.Count; float xx = 0, yy = 0, xy = 0; foreach (var q in l) { var d = q - c; xx += d.x * d.x; yy += d.y * d.y; xy += d.x * d.y; } return Mathf.Clamp(.5f * Mathf.Atan2(2 * xy, yy - xx) * Mathf.Rad2Deg, -25, 25);
        }

        [Serializable] class Mark { public string name; public float[] at; }
        [Serializable] class ModelJson { public string id, kind, label, role, wheelsFrom; public Mark[] marks; public float[] joints, wheels, paint; public bool female, sits, normal; public MeshJson[] meshes; public float[] tones; public float stride; }
#pragma warning restore 0649
        class Part { public string name; public Vector3[] p, n; public Vector2[] uv; public BoneWeight[] w; public string[] subs; public int[][] t; }
        class Model { public ModelJson j; public Dictionary<string, Part> parts = new(); public Texture2D col, nrm; public float scale = 1; public Part this[string s] => parts.GetValueOrDefault(s); }

        const string Tex = "Assets/World/Textures/Models";
        static string Src => Path.GetFullPath(Path.Combine(Application.dataPath, "../ModelData"));
        static readonly Dictionary<string, Model> cache = new(); static Func<Mesh, Mesh> save;
        static readonly Dictionary<string, Material> made = new();

        public static readonly Func<Vector3, Vector3> Same = v => v, ToKitVehicle = v => new Vector3(v.z, v.y, -v.x), ToKitFront = v => new Vector3(-v.x, v.y, -v.z);

        public static void Begin(Func<Mesh, Mesh> saver) { cache.Clear(); made.Clear(); spots = null; given[0] = given[1] = 0; save = saver; Directory.CreateDirectory(Tex); }

        static Model Load(string id)
        {
            if (cache.TryGetValue(id, out var m)) return m;
            string d = $"{Src}/{id}"; m = new Model { j = JsonUtility.FromJson<ModelJson>(File.ReadAllText(d + "/model.json")) }; using var f = new BinaryReader(File.OpenRead(d + "/model.bin"));
            T[] Read<T>(int n, int size) where T : struct { var b = f.ReadBytes(n * size); var a = new T[n]; var h = System.Runtime.InteropServices.GCHandle.Alloc(a, System.Runtime.InteropServices.GCHandleType.Pinned); System.Runtime.InteropServices.Marshal.Copy(b, 0, h.AddrOfPinnedObject(), b.Length); h.Free(); return a; }
            foreach (var q in m.j.meshes)
            {
                var p = new Part { name = q.name, subs = q.subs, p = Read<Vector3>(q.verts, 12), n = Read<Vector3>(q.verts, 12), uv = Read<Vector2>(q.verts, 8) };
                if (q.skinned) { var bi = Read<int>(q.verts * 4, 4); var bw = Read<float>(q.verts * 4, 4); p.w = new BoneWeight[q.verts]; for (int i = 0; i < q.verts; i++) p.w[i] = new BoneWeight { boneIndex0 = bi[i * 4], boneIndex1 = bi[i * 4 + 1], boneIndex2 = bi[i * 4 + 2], boneIndex3 = bi[i * 4 + 3], weight0 = bw[i * 4], weight1 = bw[i * 4 + 1], weight2 = bw[i * 4 + 2], weight3 = bw[i * 4 + 3] }; }
                p.t = q.tris.Select(n => Read<int>(n * 3, 4)).ToArray(); m.parts[q.name] = p;
            }
            m.col = Import(d + "/colour.png", id + "_colour.png", false, id is "Truck" or "HomeInside" or "Hospital" or "GunRoom" or "Station" or "RailStation" ? 4096 : m.j.kind == "animal" ? 1024 : 2048); Resize(m); if (m.j.normal) m.nrm = Import(d + "/normal.png", id + "_normal.png", true, m.j.kind == "person" && m.j.role != "player" ? 1024 : 2048);
            return cache[id] = m;
        }

        // ---------------------------------------------------------------- sizes. The downloads come in all scales; these are the real ones
        /// <summary>Standing height in metres. A Mumbai street is a little shorter than the downloads were.</summary>
        static readonly Dictionary<string, float> Height = new() { ["Hero"] = 1.78f, ["Police"] = 1.75f, ["Officer"] = 1.75f, ["Guard"] = 1.72f, ["Gangster"] = 1.73f, ["Suit"] = 1.71f, ["Hoodie"] = 1.69f, ["Kurta"] = 1.69f, ["Pattern"] = 1.68f, ["Polo"] = 1.69f, ["Striped"] = 1.66f, ["Tshirt"] = 1.67f, ["Farmer"] = 1.64f, ["Scan"] = 1.65f, ["Teen"] = 1.61f, ["Modern"] = 1.59f, ["Saree"] = 1.55f, ["Student"] = 1.52f, ["Shorts"] = 1.44f, ["Neta"] = 1.68f, ["Jersey"] = 1.72f, ["LongKurta"] = 1.70f, ["PinkKurta"] = 1.68f, ["Nawaz"] = 1.70f, ["Alex"] = 1.74f, ["SouthSaree"] = 1.56f, ["SouthKurta"] = 1.57f, ["Dad"] = 1.68f, ["ModiA"] = 1.70f, ["ModiB"] = 1.70f, ["Coat"] = 1.62f, ["Acp"] = 1.75f };
        /// <summary>How long each vehicle really is, from bumper to bumper.</summary>
        static readonly Dictionary<string, float> Length = new() { ["Alto"] = 3.53f, ["Maruti"] = 3.70f, ["Nano"] = 3.16f, ["Tiago"] = 3.85f, ["Brezza"] = 4.08f, ["Sonata"] = 4.90f, ["PoliceCar"] = 4.2f, ["Rickshaw"] = 2.92f, ["Ducati"] = 2.12f, ["Bus"] = 9.6f, ["Truck"] = 9.9f, ["Ola"] = 1.86f, ["Vespa"] = 1.80f, ["Thar"] = 4.35f, ["Carry"] = 3.38f, ["MiniTruck"] = 3.80f, ["Jcb"] = 5.95f, ["Dzire"] = 3.99f, ["Eeco"] = 3.68f, ["Fortuner"] = 4.70f, ["WagonR"] = 3.60f, ["Ertiga"] = 4.39f, ["Virtus"] = 4.56f, ["Maruti800"] = 3.45f };
        static void Resize(Model m)
        {
            float s = 1; var b = m["lod0"]; if (b == null) return; string id = m.j.id; if (Height.TryGetValue(id, out float h)) s = h / (b.p.Max(q => q.y) - b.p.Min(q => q.y)); else if (Length.TryGetValue(id, out float l)) s = l / (b.p.Max(q => q.z) - b.p.Min(q => q.z)); if (Mathf.Abs(s - 1) < .002f) return; Debug.Log($"size: {id} x{s:0.000}");
            foreach (var p in m.parts.Values) for (int i = 0; i < p.p.Length; i++) p.p[i] *= s; if (m.j.joints != null) for (int i = 0; i < m.j.joints.Length; i++) m.j.joints[i] *= s; if (m.j.wheels != null) for (int i = 0; i < m.j.wheels.Length; i++) if (i % 5 != 4) m.j.wheels[i] *= s; if (m.j.marks != null) foreach (var k in m.j.marks) for (int i = 0; i < k.at.Length; i++) k.at[i] *= s; m.scale = s;
        }

        static Texture2D Import(string from, string name, bool normal, int max)
        {
            string to = $"{Tex}/{name}"; var a = new FileInfo(from); var b = new FileInfo(to); bool fresh = b.Exists && b.Length == a.Length && b.LastWriteTimeUtc >= a.LastWriteTimeUtc;
            if (!fresh) { File.Copy(from, to, true); File.SetLastWriteTimeUtc(to, DateTime.UtcNow); AssetDatabase.ImportAsset(to); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(to); if (!fresh || ti.maxTextureSize != max)
            {
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.maxTextureSize = max; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 4; ti.mipmapEnabled = true; ti.alphaIsTransparency = !normal && ti.DoesSourceTextureHaveAlpha(); ti.mipMapsPreserveCoverage = ti.alphaIsTransparency; ti.alphaTestReferenceValue = .4f; ti.textureCompression = TextureImporterCompression.Compressed; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(to);
        }

        static Material Mat(string id, string sub, Color? tint = null, string variant = "")
        {
            string k = $"{id}_{sub}{variant}"; if (made.TryGetValue(k, out var m)) return m; var q = Load(id); bool person = q.j.kind == "person", vehicle = q.j.kind == "vehicle"; Color c = tint ?? Color.white;
            m = sub switch
            {
                "Enamel" => WorldBaker.Lit(k, c, .05f, .74f, q.col),   // paint with lettering on it
                "Paint" => WorldBaker.Lit(k, c, .2f, .82f, null, null, true), "Roof" => WorldBaker.Lit(k, new Color(.96f, .7f, .05f), .1f, .74f, null, null, true),   // both sides, so that a panel that was turned round does not leave a hole
                "Glass" => WorldBaker.Lit(person || vehicle || id is "Hospital" or "Station" or "Loco" or "Coach" or "RailStation" ? "Model_DarkGlass" : "Model_JarGlass", person || vehicle || id is "Hospital" or "Station" or "Loco" or "Coach" or "RailStation" ? new Color(.035f, .04f, .045f) : new Color(.62f, .7f, .68f), 0, .93f, null, null, true),
                "Metal" => WorldBaker.Lit(k, c, .85f, .72f, q.col, null, true),
                "Light" => WorldBaker.Lit(k, Color.white, 0, .3f, null, null, false, new Color(1, .82f, .55f) * 4), "Pane" => WorldBaker.Lit(k, new Color(.8f, .85f, .9f), 0, .5f, null, null, false, new Color(.86f, .94f, 1)),
                "Hair" => WorldBaker.Lit(k, c, 0, .34f, q.col, null, true),
                "Leaf" => WorldBaker.Lit(k, Color.white, 0, .16f, q.col, null, true, null, .25f),
                _ => WorldBaker.Lit(k, c, 0, vehicle ? .42f : person ? .24f : .2f, q.col, null, true, null, person || q.j.kind == "animal" ? 3 : id is "Hospital" or "GunShop" or "Station" or "RailStation" or "Toilet" or "Home" || id.StartsWith("Hut") || id.StartsWith("Slum") ? .7f : 0)
            };
            if (sub is "Hair" or "Leaf") { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", sub == "Hair" ? .16f : .4f); m.SetFloat("_AlphaToMask", 1); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450; }
            if (q.nrm && sub is "Body") { m.SetTexture("_BumpMap", q.nrm); m.SetFloat("_BumpScale", person ? .9f : 1); m.EnableKeyword("_NORMALMAP"); } else if (sub is "Body") { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
            if (person && q.j.role != "player" && q.j.tones is { Length: 5 } tn)
            {   // the parts of the picture that can be recoloured, and how bright each one is, so that a new colour comes out as the config file gives it
                string to = $"{Tex}/{id}_mask.png", from = $"{Src}/{id}/mask.png"; if (!File.Exists(to) || new FileInfo(to).Length != new FileInfo(from).Length || File.GetLastWriteTimeUtc(to) < File.GetLastWriteTimeUtc(from)) { File.Copy(from, to, true); File.SetLastWriteTimeUtc(to, DateTime.UtcNow); AssetDatabase.ImportAsset(to); }
                var ti = (TextureImporter)AssetImporter.GetAtPath(to); if (ti.sRGBTexture || ti.maxTextureSize != 1024 || ti.wrapMode != TextureWrapMode.Clamp) { ti.sRGBTexture = false; ti.alphaIsTransparency = false; ti.maxTextureSize = 1024; ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
                float T(int i) => Mathf.Max(tn[i], .006f); m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(to)); m.SetColor("_SpecColor", new Color(Mathf.LinearToGammaSpace(T(0)), Mathf.LinearToGammaSpace(T(1)), Mathf.LinearToGammaSpace(T(2)), T(3))); m.SetFloat("_DetailAlbedoMapScale", T(4));
            }
            return made[k] = m;
        }

        /// <summary>Collects parts of several models into one mesh with a submesh per material.</summary>
        class Bag
        {
            readonly List<Vector3> v = new(), n = new(); readonly List<Vector2> uv = new(); readonly List<BoneWeight> w = new(); public readonly List<Material> mats = new(); readonly List<List<int>> t = new();
            public List<int> Sub(Material m) { int i = mats.IndexOf(m); if (i < 0) { i = mats.Count; mats.Add(m); t.Add(new List<int>()); } return t[i]; }
            public void Add(Part p, Vector3 at, Func<string, Material> mat, Func<Vector3, Vector3> rot) { int b = v.Count; foreach (var q in p.p) v.Add(rot(q + at)); foreach (var q in p.n) n.Add(rot(q)); uv.AddRange(p.uv); if (p.w != null) w.AddRange(p.w); for (int s = 0; s < p.subs.Length; s++) Sub(mat(p.subs[s])).AddRange(p.t[s].Select(i => i + b)); }
            public int Vert(Vector3 p, Vector3 nn, Vector2 u, Func<Vector3, Vector3> rot) { v.Add(rot(p)); n.Add(rot(nn)); uv.Add(u); return v.Count - 1; }
            /// <summary>A 12-sided wheel for the distance, coloured from the real wheel's own texture.</summary>
            public void Disc(Part wheel, Vector3 at, float r, Material mat, Func<Vector3, Vector3> rot)
            {
                float hw = wheel.p.Max(q => Mathf.Abs(q.x)); Vector2 rim = wheel.uv[0], hub = rim; float hi = -1, lo = 1e9f; for (int i = 0; i < wheel.p.Length; i++) { var q = wheel.p[i]; float a = new Vector2(q.y, q.z).magnitude; if (a > hi) { hi = a; rim = wheel.uv[i]; } float e = Mathf.Abs(a - r * .3f) + (hw - Mathf.Abs(q.x)) * .7f; if (e < lo) { lo = e; hub = wheel.uv[i]; } }
                hw = Mathf.Min(hw, r * .42f); var l = Sub(mat); const int N = 12; Vector3 P(int i, float q, float x) { float a = i * Mathf.PI * 2 / N; return at + new Vector3(x, Mathf.Sin(a) * q, Mathf.Cos(a) * q); }
                void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, Vector2 u) { if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) < 0) (b, d) = (d, b); int k = Vert(a, nn, u, rot); Vert(b, nn, u, rot); Vert(c, nn, u, rot); Vert(d, nn, u, rot); l.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
                for (int i = 0; i < N; i++) { float a = (i + .5f) * Mathf.PI * 2 / N; Quad(P(i, r, -hw), P(i + 1, r, -hw), P(i + 1, r, hw), P(i, r, hw), new Vector3(0, Mathf.Sin(a), Mathf.Cos(a)), rim); foreach (int s in new[] { -1, 1 }) { Quad(P(i, r, s * hw), P(i + 1, r, s * hw), P(i + 1, r * .62f, s * hw), P(i, r * .62f, s * hw), Vector3.right * s, rim); Quad(P(i, r * .62f, s * hw * .96f), P(i + 1, r * .62f, s * hw * .96f), at + Vector3.right * (s * hw * .96f), at + Vector3.right * (s * hw * .96f), Vector3.right * s, hub); } }
            }
            public Mesh Build(string name, Vector3[] joints = null)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = t.Count; for (int i = 0; i < t.Count; i++) m.SetTriangles(t[i], i);
                if (joints != null) { m.boneWeights = w.ToArray(); m.bindposes = joints.Select(j => Matrix4x4.Translate(-j)).ToArray(); }
                if (mats.Any(q => q.IsKeywordEnabled("_NORMALMAP"))) m.RecalculateTangents(); m.RecalculateBounds(); m.Optimize(); return save(m);
            }
        }

        // ---------------------------------------------------------------- people
        public static void People(WorldData data)
        {
            var l = new List<PersonModel>();
            foreach (var d in Directory.GetDirectories(Src).OrderBy(x => x))
            {
                string id = Path.GetFileName(d); if (JsonUtility.FromJson<ModelJson>(File.ReadAllText(d + "/model.json")).kind != "person") continue; var q = Load(id); var J = new Vector3[Skeleton.Count]; for (int i = 0; i < J.Length; i++) J[i] = new Vector3(q.j.joints[i * 3], q.j.joints[i * 3 + 1], q.j.joints[i * 3 + 2]);
                (Mesh, Material[]) Lod(string n) { var b = new Bag(); b.Add(q[n], Vector3.zero, s => Mat(id, s), Same); return (b.Build($"{id}_{n}", J), b.mats.ToArray()); }
                var (a, am) = Lod("lod0"); var (c, cm) = Lod("lod1"); l.Add(new PersonModel { id = id, near = a, nearMats = am, far = c, farMats = cm, joints = J, toes = new Vector2(-Toes(q["lod0"], Skeleton.FootL, J), Toes(q["lod0"], Skeleton.FootR, J)), female = q.j.female, moves = q.j.sits });
                if (q.j.role == "player") data.player = l.Count - 1;
            }
            data.people = l.ToArray(); Debug.Log($"people: {l.Count} models, player {l[data.player].id}");
        }

        // ---------------------------------------------------------------- vehicles
        static readonly Color White = new(.86f, .87f, .88f), Silver = new(.62f, .64f, .67f), Black = new(.045f, .047f, .055f), Red = new(.6f, .05f, .045f), Blue = new(.06f, .17f, .42f), Grey = new(.24f, .26f, .29f), Brown = new(.3f, .19f, .12f), Orange = new(.85f, .27f, .04f), Yellow = new(.93f, .68f, .05f), Green = new(.09f, .22f, .13f);
        static readonly (string id, string model, string label, Color[] paints)[] Cars =
        {
            ("AutoRickshaw", "Rickshaw", "Auto", null), ("Taxi", "Maruti", "Taxi", new[] { Black }), ("Scooter", "Lightning", "Bike", null), ("Motorbike", "Ducati", "Bike", new[] { Red, Black, Blue, White }),
            ("Alto", "Alto", "Car", new[] { White, Red, Silver }), ("Tiago", "Tiago", "Car", new[] { Blue, White, Orange }), ("Brezza", "Brezza", "Car", new[] { Green, White, Red }), ("Nano", "Nano", "Car", new[] { Yellow, Silver, Red }), ("Sonata", "Sonata", "Car", null),
            ("Dzire", "Dzire", "Car", new[] { White, Silver, Brown }), ("Eeco", "Eeco", "Car", new[] { White, Silver, Blue }), ("Fortuner", "Fortuner", "Car", new[] { White, Black, Silver }), ("WagonR", "WagonR", "Car", new[] { Silver, White, Red }), ("Ertiga", "Ertiga", "Car", new[] { Grey, White, Blue }), ("Virtus", "Virtus", "Car", new[] { Red, Yellow, White }), ("Maruti800", "Maruti800", "Car", new[] { White, Red, Blue }),
            ("Bus", "Bus", "Bus", null), ("Truck", "Truck", "Truck", null), ("Ola", "Ola", "Scooter", new[] { White, Black, Blue, Red, new Color(.62f, .74f, .70f) }), ("Vespa", "Vespa", "Scooter", null), ("Thar", "Thar", "Car", new[] { Black, Red, White }), ("Carry", "Carry", "Car", new[] { White, Silver, new Color(.2f, .33f, .5f) }), ("MiniTruck", "MiniTruck", "Truck", null), ("Jcb", "Jcb", "Digger", null), ("PoliceCar", "PoliceCar", "Police car", null), ("PoliceVan", "PoliceVan", "Police van", null)
        };

        // number plates: Tools/plates.py finds their places, Tools/plates.js draws them
        [Serializable] class PlateSpot { public string id; public bool front, two; public float x, y, z, lean, w, h; } [Serializable] class PlateSpots { public PlateSpot[] plates; }
        static PlateSpot[] spots; static PlateSpot[] Spots(string model) => (spots ??= JsonUtility.FromJson<PlateSpots>(File.ReadAllText(Src + "/plates.json")).plates).Where(p => p.id == model).ToArray();
        static bool Goods(string id) => id is "Taxi" or "AutoRickshaw" or "Bus" or "Truck" or "MiniTruck"; static readonly int[] given = new int[2];
        static Material PlateMat()
        {
            const string to = "Assets/Textures/Vehicles/plates.png"; if (made.TryGetValue(to, out var had) && had) return had; AssetDatabase.ImportAsset(to); var ti = (TextureImporter)AssetImporter.GetAtPath(to); if (ti.wrapMode != TextureWrapMode.Clamp || ti.anisoLevel != 8) { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048; ti.anisoLevel = 8; ti.mipmapEnabled = true; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
            return made[to] = WorldBaker.Lit("NumberPlates", Color.white, 0, .45f, AssetDatabase.LoadAssetAtPath<Texture2D>(to));
        }
        /// <summary>The four corners of a plate, from the bottom left as one reads it.</summary>
        static (Vector3[] at, Vector3 n) Corners(PlateSpot p, float s) { var up = new Vector3(0, 1, p.lean).normalized; var right = p.front ? Vector3.left : Vector3.right; var c = new Vector3(p.x, p.y, p.z) * s; Vector3 a = right * (p.w * s / 2), b = up * (p.h * s / 2); return (new[] { c - a - b, c - a + b, c + a + b, c + a - b }, p.front ? new Vector3(0, -p.lean, 1).normalized : new Vector3(0, p.lean, -1).normalized); }
        static readonly Vector2[] Square = { new(0, 0), new(0, 1), new(1, 1), new(1, 0) };
        /// <summary>The plates of a vehicle that drives. Which number it wears is decided when it appears.</summary>
        static Mesh PlateMesh(string id, Model q)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var a = new List<Vector2>(); var b = new List<Vector2>(); var t = new List<int>(); foreach (var p in Spots(q.j.id)) { var (c, nn) = Corners(p, q.scale); int k = v.Count; v.AddRange(c); for (int i = 0; i < 4; i++) { n.Add(nn); a.Add(Square[i]); b.Add(new Vector2(p.two ? 1 : 0, 0)); } t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            if (v.Count == 0) return null; var m = new Mesh { name = id + "_Plates" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, a); m.SetUVs(1, b); m.SetTriangles(t, 0); m.RecalculateBounds(); return save(m);
        }

        static Part Wheel(Model q, int i, out string from) { from = string.IsNullOrEmpty(q.j.wheelsFrom) ? q.j.id : q.j.wheelsFrom; return Load(from)["wheel" + i]; }
        static Vector3 WheelAt(Model q, int i, out float r, out bool front) { var w = q.j.wheels; r = w[i * 5 + 3]; front = w[i * 5 + 4] > .5f; return new Vector3(w[i * 5], w[i * 5 + 1], w[i * 5 + 2]); }

        public static VehicleModel[] Vehicles() => Cars.Select(c =>
        {
            var q = Load(c.model); Material M(string id, string s) => Mat(id, s, s == "Paint" && c.paints != null ? c.paints[0] : null); var v = new VehicleModel { id = c.id, label = c.label, scale = q.scale, paints = c.paints ?? new Color[0], goods = Goods(c.id), plates = PlateMesh(c.id, q) }; if (v.plates) v.plateMat = new[] { PlateMat() }; int n = q.j.wheels.Length / 5; float half = 0; v.wheels = new WheelModel[n];
            var body = new Bag(); body.Add(q["lod0"], Vector3.zero, s => M(c.model, s), Same); v.body = body.Build(c.id + "_Body"); v.mats = body.mats.ToArray(); var low = new Bag(); low.Add(q["lod1"], Vector3.zero, s => M(c.model, s), Same);
            for (int i = 0; i < n; i++)
            {
                var at = WheelAt(q, i, out float r, out bool f); half = Mathf.Max(half, Mathf.Abs(at.x)); var w = v.wheels[i] = new WheelModel { pos = at, radius = r, front = f }; var p = Wheel(q, i, out var from); if (p == null) continue;   // one-piece bikes keep their wheels in the body
                var b = new Bag(); b.Add(p, Vector3.zero, s => M(from, s), Same); w.mesh = b.Build($"{c.id}_Wheel{i}"); w.mats = b.mats.ToArray(); low.Disc(p, at, r, M(from, "Body"), Same);
            }
            v.low = low.Build(c.id + "_Low"); v.lowMats = low.mats.ToArray(); var bb = v.body.bounds; bb.SetMinMax(new Vector3(bb.min.x, 0, bb.min.z), bb.max);
            float hx = n > 2 ? half + .1f : .3f; v.bounds = new Bounds(new Vector3(0, bb.center.y, bb.center.z), new Vector3(hx * 2, bb.size.y, bb.size.z)); return v;   // mirrors and handlebars do not count as width
        }).ToArray();

        // ---------------------------------------------------------------- parked vehicles and street props, drawn instanced
        static KitLook Look(string model, Func<Vector3, Vector3> rot, float scale, float swap, Color? paint, Color? tint, string variant, out Mesh near, string name)
        {
            var q = Load(model); Func<Vector3, Vector3> R = v => rot(v), P = v => rot(v) * scale; Material M(string id, string s) => Mat(id, s, s == "Paint" ? paint : s == "Body" ? tint : null, s is "Paint" || (s == "Body" && tint.HasValue) ? variant : "");
            bool goods = Goods(name.Split('~')[0]); var spot = q.j.kind == "vehicle" ? Spots(model) : new PlateSpot[0]; int plate = spot.Length == 0 ? 0 : 1 + given[goods ? 1 : 0]++ % ((goods ? Plates.Yellow : Plates.White) - 1);
            Mesh One(string lod, out Material[] ms)
            {
                var b = new Bag(); b.Add(q[lod], Vector3.zero, s => M(model, s), R); for (int i = 0; i < q.j.wheels.Length / 5; i++) { var p = Wheel(q, i, out var from); if (p == null) continue; var at = WheelAt(q, i, out float r, out _); if (lod == "lod0") b.Add(p, at, s => M(from, s), R); else b.Disc(p, at, r, M(from, "Body"), R); }
                foreach (var p in spot) { var (c, nn) = Corners(p, q.scale); int k0 = 0; for (int i = 0; i < 4; i++) { int k = b.Vert(c[i], nn, Plates.UV(Square[i], p.two, goods, plate), R); if (i == 0) k0 = k; } b.Sub(PlateMat()).AddRange(new[] { k0, k0 + 1, k0 + 2, k0, k0 + 2, k0 + 3 }); }
                ms = b.mats.ToArray(); var m = b.Build($"Kit_{name}_{lod}"); return m;
            }
            var k = new KitLook { swap = swap, paint = paint ?? default, plate = plate }; near = One("lod0", out k.mats); k.low = One("lod1", out k.lowMats); if (scale != 1) foreach (var m in new[] { near, k.low }) { m.vertices = m.vertices.Select(v => v * scale).ToArray(); m.RecalculateBounds(); } return k;
        }

        /// <summary>Kit entries that stand in for a map object. Weight decides how often each one is picked.</summary>
        public static readonly Dictionary<string, (string name, float weight)[]> Swap = new()
        {
            ["AutoRickshaw"] = new[] { ("AutoRickshaw", 1f) }, ["Taxi"] = new[] { ("Taxi", .2f), ("Alto~0", .07f), ("Alto~1", .05f), ("Tiago~0", .06f), ("Tiago~1", .04f), ("Brezza~0", .04f), ("Brezza~1", .05f), ("Nano~0", .06f), ("Nano~1", .03f), ("Sonata", .03f), ("Thar~0", .03f), ("Thar~1", .03f), ("Carry~0", .05f), ("Carry~1", .03f), ("Carry~2", .02f), ("MiniTruck", .08f), ("Dzire~0", .05f), ("Dzire~1", .04f), ("WagonR~0", .05f), ("WagonR~1", .04f), ("Eeco~0", .05f), ("Eeco~1", .03f), ("Ertiga~0", .04f), ("Ertiga~1", .03f), ("Maruti800~0", .05f), ("Maruti800~1", .04f), ("Fortuner~0", .04f), ("Fortuner~1", .03f), ("Virtus~0", .03f), ("Virtus~1", .02f) },
            ["Motorbike"] = new[] { ("Motorbike~0", .12f), ("Motorbike~1", .22f), ("Motorbike~2", .08f), ("Scooter", .08f), ("Cycle", .08f), ("Vespa", .22f), ("Ola~0", .08f), ("Ola~1", .08f), ("Ola~2", .06f) }, ["Scooter"] = new[] { ("Cycle", .2f), ("Scooter", .1f), ("Motorbike~1", .1f), ("Vespa", .3f), ("Ola~0", .08f), ("Ola~1", .08f), ("Ola~3", .07f), ("Ola~4", .07f) },
            ["Stall"] = new[] { ("Paan", .6f), ("ThelaFruit", .4f) }, ["Tapri"] = new[] { ("Paan", 1f) }, ["FruitCart"] = new[] { ("ThelaFruit", .24f), ("ThelaVeg", .24f), ("ThelaFlowers", .13f), ("Panipuri", .15f), ("IceCream", .13f), ("Lumpia", .11f) }, ["Handcart"] = new[] { ("ThelaBare", .45f), ("ThelaSacks", .33f), ("WoodCart", .22f) }, ["Bench"] = new[] { ("IronBench", 1f) }, ["ToiletBlock"] = new[] { ("Toilet", 1f) }, ["Bricks"] = new[] { ("BrickPile", 1f) }, ["Sacks"] = new[] { ("Sacks", .62f), ("CoffeeBags", .38f) },
            ["Track"] = new[] { ("Track", 1f) }, ["FootBridge"] = new[] { ("FootBridge", 1f) }, ["Divider"] = new[] { ("Divider", 1f) }, ["DividerEnd"] = new[] { ("DividerEnd", 1f) }, ["HutBig"] = new[] { ("HutBig", 1f) }, ["HutWood"] = new[] { ("HutWood", 1f) }, ["HutCorner"] = new[] { ("HutCorner", 1f) }, ["HutRoom"] = new[] { ("HutRoom", 1f) }, ["HutLong"] = new[] { ("HutLong", 1f) }, ["SlumA"] = new[] { ("SlumA", 1f) }, ["SlumB"] = new[] { ("SlumB", 1f) }, ["SlumC"] = new[] { ("SlumC", 1f) }, ["SlumD"] = new[] { ("SlumD", 1f) }, ["SatDish"] = new[] { ("SatDish", 1f) }, ["Ladder"] = new[] { ("Ladder", 1f) }, ["OrnateDoor"] = new[] { ("OrnateDoor", 1f) }, ["Jcb"] = new[] { ("Jcb", 1f) }, ["IceCream"] = new[] { ("IceCream", 1f) }, ["Lumpia"] = new[] { ("Lumpia", 1f) }, ["Toilet"] = new[] { ("Toilet", 1f) }, ["Bus"] = new[] { ("Bus", .6f), ("Truck", .4f) }, ["Tree"] = new[] { ("TreeA", .55f), ("TreeB", .45f) }, ["Palm"] = new[] { ("Palm", 1f) }, ["Garbage"] = new[] { ("Litter0", .4f), ("Litter1", .3f), ("Litter2", .3f) }, ["Mango"] = new[] { ("Mango", .55f), ("MangoTree", .45f) }, ["Bins"] = new[] { ("Bins", 1f) }, ["Bags"] = new[] { ("Bags", 1f) }, ["Skip"] = new[] { ("Skip", 1f) }, ["Rubbish"] = new[] { ("Litter0", .4f), ("Litter1", .35f), ("Litter2", .25f) },
            ["Drums"] = new[] { ("Drums", .93f), ("PostBox", .07f) }, ["Home_52_2F_E"] = new[] { ("Home_52_2F_E", .52f), ("TankHouse~0", .16f), ("TankHouse~1", .16f), ("TankHouse~2", .16f) }
        };

        /// <summary>The downloaded foot bridge has a stair in its middle, where our two tracks run: without it the bridge crosses the line in one span.</summary>
        static Mesh Span(Mesh m) { var v = m.vertices; for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); var l = new List<int>(); for (int i = 0; i < t.Length; i += 3) { bool cut = true; for (int k = 0; k < 3; k++) { var p = v[t[i + k]]; if (Mathf.Abs(p.z) > 3.6f || p.y > 5.9f) cut = false; } if (!cut) { l.Add(t[i]); l.Add(t[i + 1]); l.Add(t[i + 2]); } } m.SetTriangles(l, s); } return m; }

        /// <summary>Where the front door of the player's house is, from the middle of the house. The front looks along -Z.</summary>
        public static Vector3 HomeDoor; const float MyHouse = 1.05f;
        /// <summary>The download has a dark opening for a door: hang a real one over it, with a frame, a step and a lamp.</summary>
        public static (Mesh, Material[]) Leaf; public static Vector3 Hinge;
        static (Mesh, Material[]) Door(Mesh m, Material[] mats, string name)
        {
            const float K = MyHouse / .9f, X = -2.12f * K; float z = 0; var v = m.vertices; var t = m.triangles; for (int i = 0; i < t.Length; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; foreach (var p in new[] { new Vector2(X - .75f * K, 1.9f * K), new Vector2(X + .75f * K, 1.9f * K), new Vector2(X, 1.95f * K) }) { float A = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(A) < 1e-6f) continue; float u = ((p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y)) / A, w = ((b.x - a.x) * (p.y - a.y) - (p.x - a.x) * (b.y - a.y)) / A; if (u >= 0 && w >= 0 && u + w <= 1) z = Mathf.Min(z, a.z + u * (b.z - a.z) + w * (c.z - a.z)); } }
            HomeDoor = new Vector3(X, 0, z); var bag = new MeshBag(); void B(string s, float x, float y, float w, float h, float d, float o = 0) => bag.AddBox(new Vector3(X + x * K, y * K, z - o - d / 2 + .04f), new Vector3(w * K, h * K, d + .08f), s);
            B("HomeFrame", -.62f, 1.1f, .12f, 2.2f, .1f); B("HomeFrame", .62f, 1.1f, .12f, 2.2f, .1f); B("HomeFrame", 0, 2.2f, 1.36f, .13f, .1f); void Panels() { B("HomeDoor", 0, 1.1f, 1.12f, 2.1f, .04f); foreach (float x in new[] { -.27f, .27f }) { B("HomePanel", x, .62f, .38f, .78f, .02f, .04f); B("HomePanel", x, 1.55f, .38f, .8f, .02f, .04f); } B("HomeKnob", .44f, 1.02f, .035f, .16f, .05f, .05f); }
            if (name == "MyHome")
            {   // near by, the door is a thing of its own that can be pushed open
                var all = bag; bag = new MeshBag(); Panels(); Hinge = new Vector3(X - .56f * K, 0, z - .02f); var leaf = bag.Build("HomeLeaf", false); leaf.vertices = leaf.vertices.Select(p => p - Hinge).ToArray(); leaf.RecalculateBounds(); var ls = bag.subs.ToArray(); bag = all; Leaf = (save(leaf), ls.Select(L).ToArray()); B("HomeDark", 0, 1.1f, 1.12f, 2.1f, .004f, .003f);
            }
            else Panels();
            B("HomeStep", 0, .06f, 1.5f, .12f, .42f); B("HomeLamp", 0, 2.42f, .14f, .14f, .12f);
            var door = bag.Build("Door", false); var o = new Mesh { name = m.name, indexFormat = m.indexFormat }; o.CombineMeshes(Enumerable.Range(0, m.subMeshCount).Select(s => new CombineInstance { mesh = m, subMeshIndex = s }).Concat(Enumerable.Range(0, door.subMeshCount).Select(s => new CombineInstance { mesh = door, subMeshIndex = s })).ToArray(), false, false); o.RecalculateBounds(); o.name = "Kit_" + name; UnityEngine.Object.DestroyImmediate(door);
            Material L(string s) => s switch { "HomeDark" => WorldBaker.Lit(s, new Color(.02f, .018f, .016f), 0, .05f), "HomeFrame" => WorldBaker.Lit(s, new Color(.3f, .2f, .12f), 0, .3f), "HomeDoor" => WorldBaker.Lit(s, new Color(.13f, .33f, .31f), 0, .4f), "HomePanel" => WorldBaker.Lit(s, new Color(.17f, .4f, .37f), 0, .4f), "HomeKnob" => WorldBaker.Lit(s, new Color(.8f, .62f, .28f), 1, .7f), "HomeStep" => WorldBaker.Lit(s, new Color(.55f, .52f, .48f), 0, .15f), _ => WorldBaker.Lit(s, Color.white, 0, .3f, null, null, false, new Color(1, .82f, .55f) * 3) };
            return (save(o), mats.Concat(bag.subs.Select(L)).ToArray());
        }

        /// <summary>A furnished room, far below the street.</summary>
        public static HomeData Inside(string id)
        {
            var q = Load(id); var b = new Bag(); b.Add(q["lod0"], Vector3.zero, s => Mat(id, s), Same); return new HomeData { mesh = b.Build(id), mats = b.mats.ToArray(), marks = q.j.marks.Select(m => m.name).ToArray(), places = q.j.marks.Select(m => new Vector3(m.at[0], m.at[1], m.at[2])).ToArray() };
        }

        static Vector3 At(ModelJson j, string n) { var a = j.marks.First(m => m.name == n).at; return new Vector3(a[0], a[1], a[2]); }
        public static GunModel[] Guns() => new[] { "Bat", "Pistol", "Smg", "Shotgun", "Rifle", "Lathi" }.Select(id => { var q = Load(id); var b = new Bag(); b.Add(q["lod0"], Vector3.zero, s => Mat(id, s), Same); return new GunModel { id = id, label = q.j.label, mesh = b.Build("Gun_" + id), mats = b.mats.ToArray(), grip = At(q.j, "Grip"), muzzle = At(q.j, "Muzzle"), fore = At(q.j, "Fore") }; }).ToArray();
        /// <summary>A building modelled as a whole, with its near and far version.</summary>
        public static Site Building(string id)
        {
            var q = Load(id); (Mesh, Material[]) L(string lod) { var b = new Bag(); b.Add(q[lod], Vector3.zero, s => Mat(id, s), Same); return (b.Build($"{id}_{lod}"), b.mats.ToArray()); }
            var (a, am) = L("lod0"); var (c, cm) = L("lod1"); return new Site { name = id, mesh = a, mats = am, low = c, lowMats = cm, marks = q.j.marks.Select(m => m.name).ToArray(), places = q.j.marks.Select(m => new Vector3(m.at[0], m.at[1], m.at[2])).ToArray() };
        }
        /// <summary>A small thing that is held or worn, scaled to a real width.</summary>
        public static GunModel Thing(string id, float width) { var q = Load(id); float s = width / (q["lod0"].p.Max(v => v.x) - q["lod0"].p.Min(v => v.x)); var b = new Bag(); b.Add(q["lod0"], Vector3.zero, n => Mat(id, n), v => v * s); return new GunModel { id = id, label = q.j.label, mesh = b.Build("Thing_" + id), mats = b.mats.ToArray() }; }
        public static AnimalModel[] Animals() => Directory.GetDirectories(Src).OrderBy(x => x).Where(d => JsonUtility.FromJson<ModelJson>(File.ReadAllText(d + "/model.json")).kind == "animal").Select(d =>
        {
            string id = Path.GetFileName(d); var q = Load(id); Material[] ms = null; Mesh One(string n) { if (q[n] == null) return null; var b = new Bag(); b.Add(q[n], Vector3.zero, s => Mat(id, s), Same); ms ??= b.mats.ToArray(); return b.Build(id + "_" + n); }
            Mesh[] All(string n, string end) { var l = new List<Mesh>(); for (int i = 0; q[n + i + end] != null; i++) l.Add(One(n + i + end)); return l.ToArray(); }
            var a = new AnimalModel { id = id, label = q.j.label, stand = All("stand", ""), standFar = All("stand", "_1"), walk = All("walk", ""), walkFar = All("walk", "_1"), eat = All("eat", ""), eatFar = All("eat", "_1"), sit = All("sit", ""), sitFar = All("sit", "_1"), fly = All("fly", ""), flyFar = All("fly", "_1"), glide = One("glide0"), glideFar = One("glide0_1"), stride = q.j.stride }; a.mats = ms; a.size = (a.stand.Length > 0 ? a.stand[0] : a.fly[0]).bounds.size; return a;
        }).ToArray();

        public static void Kit(List<string> names, List<Mesh> meshes, List<KitLook> looks)
        {
            void Put(string name, string model, Func<Vector3, Vector3> rot, float scale = 1, float swap = 24, Color? paint = null, Color? tint = null, string variant = "") { var k = Look(model, rot, scale, swap, paint, tint, variant, out var m, name); int i = names.IndexOf(name); if (i < 0) { names.Add(name); meshes.Add(m); looks.Add(k); } else { meshes[i] = m; looks[i] = k; } }
            // the map turns roadside stalls with their +Z side to the road (the thela is painted on its other side), houses with their -Z side
            foreach (var c in Cars) if (c.id.StartsWith("Police")) continue; else if (c.paints == null || c.id == "Taxi") Put(c.id, c.model, ToKitVehicle, 1, c.id is "Bus" or "Truck" or "Jcb" ? 40 : 22, c.paints?[0]); else for (int i = 0; i < c.paints.Length; i++) Put($"{c.id}~{i}", c.model, ToKitVehicle, 1, 22, c.paints[i], null, "~" + i);
            Put("Cycle", "Cycle", ToKitVehicle, 1, 20); Put("Thela", "Thela", ToKitFront, .95f); Put("Panipuri", "Panipuri", Same, 1, 26); Put("Paan", "Paan", Same); Put("PostBox", "PostBox", ToKitFront, 1, 18); Put("TreeA", "TreeA", Same, 1.32f, 42); Put("TreeB", "TreeB", Same, 1.3f, 44); Put("Mango", "Mango", Same, 1.18f, 40); Put("Palm", "Palm", Same, 1, 48); Put("Bins", "Bins", ToKitFront, 1, 26); Put("Bags", "Bags", Same, 1, 24); Put("Skip", "Skip", Same, 1, 34); for (int i = 0; i < 3; i++) Put("Litter" + i, "Litter" + i, Same, 1, 24);
            foreach (var n in new[] { "ThelaFruit", "ThelaVeg", "ThelaFlowers", "ThelaBare", "ThelaSacks", "IceCream", "Lumpia" }) Put(n, n, Same, .92f, 24); Put("WoodCart", "WoodCart", ToKitVehicle, .85f, 22); Put("IronBench", "IronBench", Same, .95f, 18); Put("Toilet", "Toilet", ToKitFront, 1, 45); Put("BrickPile", "BrickPile", Same, 1, 20); Put("CoffeeBags", "CoffeeBags", Same, .9f, 22); Put("MangoTree", "MangoTree", Same, .92f, 34);
            Put("Track", "Track", Same, 1, 30); Put("FootBridge", "FootBridge", Same, 1, 90); Put("Divider", "Divider", Same, 1, 30); Put("DividerEnd", "DividerEnd", Same, 1, 26); foreach (var n in new[] { "HutBig", "HutWood", "HutCorner", "HutRoom", "HutLong", "SlumA", "SlumB", "SlumC", "SlumD" }) Put(n, n, ToKitFront, 1, 42); Put("SatDish", "SatDish", ToKitFront, 1, 26); Put("Ladder", "Ladder", v => { v = ToKitFront(new Vector3(v.z, v.y, -v.x)); return Quaternion.Euler(13, 0, 0) * v; }, 1.15f, 24); Put("OrnateDoor", "OrnateDoor", ToKitFront, .92f, 34);
            foreach (var n in new[] { "FootBridge" }) { int k = names.IndexOf(n); meshes[k] = Span(meshes[k]); looks[k].low = Span(looks[k].low); }
            Color[] walls = { Color.white, new(.72f, .84f, 1), new(1, .74f, .7f) }; for (int i = 0; i < 3; i++) Put("TankHouse~" + i, "TankHouse", ToKitFront, .7f, 48, null, walls[i], "~" + i);
            Put("MyHome", "TankHouse", ToKitFront, MyHouse, 90, null, new(1, .97f, .86f), "~home"); int my = names.IndexOf("MyHome"); (meshes[my], looks[my].mats) = Door(meshes[my], looks[my].mats, "MyHome"); (looks[my].low, looks[my].lowMats) = Door(looks[my].low, looks[my].lowMats, "MyHomeLow");
        }
    }
}
