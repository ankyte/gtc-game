using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GheeTown.EditorTools
{
    /// <summary>
    /// What the streets of the city are made of. Only the big roads have good asphalt; the others are broken asphalt, cast concrete or beaten earth, with sand, gravel and weeds along the sides and open gutters in front of the houses.
    /// The ground itself comes from five photo scans (Map/ground_scans.py, Map/ground.py); the heaps and the grass from Tools/ground_pieces.py.
    /// </summary>
    public static class StreetBaker
    {
        public class Way { public Vector2[] p; public float width; public Surface kind; public int id, gutters; public bool major, foot; public float good; }
        public static readonly List<Way> ways = new(); const string Dir = "Assets/World/Streets", Scans = "Map/photos/ground", Pieces = "GroundData"; static WorldData data;
        static float Hash(int a, int b) { var x = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f; return x - Mathf.Floor(x); }

        // ---------------------------------------------------------------- which street is what
        public static void Begin(WorldData d) { data = d; ways.Clear(); }
        public static Surface Add(Vector2[] p, string type, string name, float width)
        {
            int id = ways.Count; float u = Hash(id, 3); bool major = type is "primary" or "secondary" or "tertiary" or "trunk", foot = type is "footway" or "path" or "steps"; var w = new Way { p = p, width = width, id = id, major = major, foot = foot };
            if (major) { w.kind = Surface.Asphalt; w.good = name.StartsWith("90 Feet") ? .80f : name.StartsWith("60 Feet") ? .86f : 1; } else if (name.Contains("Main")) { w.kind = Surface.Broken; w.good = .5f; }
            else if (type == "residential") { w.kind = u < .36f ? Surface.Broken : u < .70f ? Surface.Concrete : Surface.Earth; w.good = .26f + .2f * Hash(id, 5); } else if (foot) w.kind = u < .3f ? Surface.Concrete : Surface.Earth; else w.kind = u < .46f ? Surface.Concrete : Surface.Earth;
            w.gutters = major || foot ? 0 : Hash(id, 7) < .42f ? 3 : Hash(id, 9) < .5f ? 1 : Hash(id, 9) < .92f ? 2 : 0; ways.Add(w); return w.kind;
        }

        // ---------------------------------------------------------------- materials
        static readonly string[] Layers_ = { "sand", "grass", "gravel", "concrete", "slabs" };
        static Texture2D Picture(string from, string to, bool colour, int max = 2048)
        {
            Directory.CreateDirectory(Dir); if (!File.Exists(to) || File.GetLastWriteTimeUtc(from) > File.GetLastWriteTimeUtc(to)) { File.Copy(from, to, true); File.SetLastWriteTimeUtc(to, DateTime.UtcNow); AssetDatabase.ImportAsset(to); } var ti = (TextureImporter)AssetImporter.GetAtPath(to); var mac = ti.GetPlatformTextureSettings("Standalone");
            if (ti.sRGBTexture != colour || ti.maxTextureSize != max || !mac.overridden || ti.wrapMode != TextureWrapMode.Repeat) { ti.sRGBTexture = colour; ti.alphaIsTransparency = false; ti.maxTextureSize = max; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 8; ti.mipmapEnabled = true; ti.npotScale = TextureImporterNPOTScale.None; mac.overridden = true; mac.maxTextureSize = max; mac.format = TextureImporterFormat.BC7; ti.SetPlatformTextureSettings(mac); ti.SaveAndReimport(); } return AssetDatabase.LoadAssetAtPath<Texture2D>(to);
        }
        static Texture2DArray Stack(string name, Texture2D[] t, bool colour)
        {
            var a = new Texture2DArray(t[0].width, t[0].height, t.Length, t[0].graphicsFormat, UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; for (int i = 0; i < t.Length; i++) { if (t[i].width != a.width || t[i].graphicsFormat != a.graphicsFormat) throw new Exception($"{t[i].name} is {t[i].width} {t[i].graphicsFormat}, not {a.width} {a.graphicsFormat}"); Graphics.CopyTexture(t[i], 0, a, i); }
            string to = $"{Dir}/{name}.asset"; AssetDatabase.DeleteAsset(to); AssetDatabase.CreateAsset(a, to); return a;
        }
        public static void Materials(Func<string, string, Material> make)
        {
            var c = Layers_.Select(n => Picture($"{Scans}/layer_{n}.png", $"{Dir}/layer_{n}.png", true)).ToList(); var b = Layers_.Select(n => Picture($"{Scans}/layer_{n}_n.png", $"{Dir}/layer_{n}_n.png", false)).ToList(); c.Add(Picture("Map/export/textures/asphalt.jpg", $"{Dir}/layer_asphalt.jpg", true)); b.Add(Picture("Map/export/textures/asphalt_normal.jpg", $"{Dir}/layer_asphalt_n.jpg", false));
            data.soil = Stack("Soil", c.ToArray(), true); data.soilN = Stack("SoilNormal", b.ToArray(), false); foreach (var n in new[] { "Ground_Asphalt", "Ground_Lane", "Ground_Footpath", "Ground_Dirt", "Ground_Ballast", "Road_Paint" }) { var m = make(n, null); m.SetFloat("_StRef", 1); m.SetFloat("_StComp", 6); m.SetFloat("_ClearCoatMask", n switch { "Ground_Asphalt" => 2, "Road_Paint" => 2.05f, "Ground_Lane" => 2.4f, "Ground_Dirt" => 2.45f, "Ground_Ballast" => 2.3f, _ => 2.25f }); if (n != "Ground_Ballast" && n != "Ground_Footpath") m.SetTextureScale("_BaseMap", Vector2.one); }
            var d = WorldBaker.Lit("Street_Drain", new Color(.80f, .78f, .72f), 0, .14f, c[4], null, true, null, .7f); d.SetTexture("_BumpMap", null); WorldBaker.Lit("Street_Sewage", new Color(.085f, .080f, .055f), 0, .50f, null, null, true); make("Street_Mouth", "GTC/Mouth").renderQueue = 1930; for (int i = 0; i < 3; i++) WorldBaker.Lit("Soil_" + Layers_[i], Color.white, 0, .1f, c[i]); WorldBaker.Lit("Soil_blades", Color.white, 0, .16f, Blades(), null, true, null, .28f);
        }
        /// <summary>Colours of the grass: across, from fresh to straw; up, from the shaded root to the tip.</summary>
        static Texture2D Blades()
        {
            const int W = 16, H = 32; var t = new Texture2D(W, H, TextureFormat.RGBA32, false); Color fresh = new(.33f, .42f, .12f), dull = new(.40f, .42f, .19f), straw = new(.66f, .56f, .32f); for (int x = 0; x < W; x++) { float u = (x + .5f) / W; var top = u < .55f ? Color.Lerp(fresh, dull, u / .55f) : Color.Lerp(dull, straw, (u - .55f) / .45f); top *= .9f + .25f * Hash(x, 77); for (int y = 0; y < H; y++) { float v = (y + .5f) / H; var c = top * Mathf.Lerp(.30f, 1.12f, Mathf.Pow(v, .7f)); c.a = 1; t.SetPixel(x, y, c); } } return WorldBaker.SavePng(t, Dir + "/blades.png", false);
        }

        // ---------------------------------------------------------------- the street map: how far to the edge of the road, and what the road is made of
        const int N = 4096; public const int Grid = 760;
        public static void Map()
        {
            float size = data.mapSize, px = size / N; var o = data.mapCentre - Vector2.one * size / 2; var img = new Color32[N * N]; const int T = 1024; const float Far = 4.2f; float[] D = new float[T * T], W = new float[T * T], Q = new float[T * T], C = new float[T * T], M = new float[T * T];
            for (int ty = 0; ty < N; ty += T) for (int tx = 0; tx < N; tx += T)
                {
                    Array.Fill(D, -4); Array.Clear(W, 0, W.Length); Array.Clear(Q, 0, Q.Length); Array.Clear(C, 0, C.Length); Array.Clear(M, 0, M.Length);
                    foreach (var w in ways) for (int i = 0; i + 1 < w.p.Length; i++)
                        {
                            Vector2 a = (w.p[i] - o) / px, b = (w.p[i + 1] - o) / px; float h = w.width / 2, r = (h + Far) / px; int x0 = Mathf.Max(tx, (int)(Mathf.Min(a.x, b.x) - r)), x1 = Mathf.Min(tx + T - 1, (int)(Mathf.Max(a.x, b.x) + r) + 1), y0 = Mathf.Max(ty, (int)(Mathf.Min(a.y, b.y) - r)), y1 = Mathf.Min(ty + T - 1, (int)(Mathf.Max(a.y, b.y) + r) + 1); if (x0 > x1 || y0 > y1) continue; var d = b - a; float L = Mathf.Max(d.sqrMagnitude, 1e-4f), good = w.kind is Surface.Asphalt or Surface.Broken ? w.good : 0, con = w.kind == Surface.Concrete ? 1 : 0, big = w.width * w.width;
                            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float qx = x + .5f - a.x, qy = y + .5f - a.y, t = Mathf.Clamp01((qx * d.x + qy * d.y) / L), ex = qx - d.x * t, ey = qy - d.y * t, e = h - Mathf.Sqrt(ex * ex + ey * ey) * px; if (e < -4) continue; int k = (y - ty) * T + x - tx; if (e > D[k]) D[k] = e; float s = (e + 4) / 4; s *= s; s *= s; s *= s * big; W[k] += s; Q[k] += s * good; C[k] += s * con; M[k] += s * Mathf.Clamp01(e / h); }
                        }
                    for (int y = 0; y < T; y++) for (int x = 0; x < T; x++) { int k = y * T + x; float w = Mathf.Max(W[k], 1e-6f); byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255), 0, 255); img[(ty + y) * N + tx + x] = new Color32(B((D[k] + 4) / 8), B(Q[k] / w), B(C[k] / w), B(M[k] / w)); }
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false, true); tex.SetPixels32(img); string to = Dir + "/street.png"; File.WriteAllBytes(to, tex.EncodeToPNG()); AssetDatabase.ImportAsset(to); var ti = (TextureImporter)AssetImporter.GetAtPath(to); ti.sRGBTexture = false; ti.alphaIsTransparency = false; ti.maxTextureSize = N; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); data.street = AssetDatabase.LoadAssetAtPath<Texture2D>(to);
            data.surface = new byte[Grid * Grid]; int z = N / Grid; for (int y = 0; y < Grid; y++) for (int x = 0; x < Grid; x++) { var c = img[(int)((y + .5f) * N / Grid) * N + (int)((x + .5f) * N / Grid)]; data.surface[y * Grid + x] = (byte)(c.r < 122 ? Surface.Verge : c.b > 127 ? Surface.Concrete : c.g > 160 ? Surface.Asphalt : c.g > 40 ? Surface.Broken : Surface.Earth); }
            foreach (var g in ways.GroupBy(w => w.kind)) Debug.Log($"streets: {g.Key} {g.Sum(w => Enumerable.Range(0, w.p.Length - 1).Sum(i => (w.p[i] - w.p[i + 1]).magnitude)) / 1000:0.0} km");
        }

        // ---------------------------------------------------------------- a quick answer to: is there a road here?
        static Dictionary<Vector2Int, List<(Vector2 a, Vector2 b, float h)>> near; static void Index() { near = new(); foreach (var w in ways) for (int i = 0; i + 1 < w.p.Length; i++) { Vector2 a = w.p[i], b = w.p[i + 1]; float r = w.width / 2 + 2; for (int x = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - r) / 12); x <= Mathf.FloorToInt((Mathf.Max(a.x, b.x) + r) / 12); x++) for (int y = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - r) / 12); y <= Mathf.FloorToInt((Mathf.Max(a.y, b.y) + r) / 12); y++) { var k = new Vector2Int(x, y); if (!near.TryGetValue(k, out var l)) near[k] = l = new(); l.Add((a, b, w.width / 2)); } } }
        /// <summary>Metres from the edge of the nearest road, more than zero outside.</summary>
        static float Outside(Vector2 p) { float best = 9; if (near.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x / 12), Mathf.FloorToInt(p.y / 12)), out var l)) foreach (var (a, b, h) in l) { var d = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 1e-4f)); best = Mathf.Min(best, (p - a - d * t).magnitude - h); } return best; }
        static List<Vector2> Even(Vector2[] p, float step) { var r = new List<Vector2> { p[0] }; for (int i = 0; i + 1 < p.Length; i++) { int n = Mathf.Max(1, Mathf.RoundToInt((p[i + 1] - p[i]).magnitude / step)); for (int k = 1; k <= n; k++) r.Add(Vector2.Lerp(p[i], p[i + 1], k / (float)n)); } return r; }
        static Vector2[] Sides(List<Vector2> p) => p.Select((_, i) => { var t = (p[Mathf.Min(i + 1, p.Count - 1)] - p[Mathf.Max(i - 1, 0)]).normalized; return new Vector2(-t.y, t.x); }).ToArray();
        static bool Rail(Vector2 p) { for (int i = 0; i + 1 < data.railPath.Length; i++) { var a = data.railPath[i]; var d = data.railPath[i + 1] - a; if ((p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).sqrMagnitude < 64) return true; } return false; }
        static bool Site(Vector2 p) { foreach (var s in new[] { data.station, data.arms, data.hospital, data.rail }) { var l = Quaternion.Inverse(s.Rot) * (p.X0Z() - s.pos); var b = s.mesh.bounds; if (l.x > b.min.x - .6f && l.x < b.max.x + .6f && l.z > b.min.z - .6f && l.z < b.max.z + .6f) return true; } return false; }

        // ---------------------------------------------------------------- gutters
        const float In = .12f, Out_ = .50f, Lip = .07f, Deep = .42f, Water = -.25f;
        static readonly Dictionary<(int, int), HashSet<int>> dug = new(); static readonly List<(Vector3 at, float yaw)> filth = new();
        /// <summary>A sunken channel with concrete lips between road and houses. The mouth is a flat piece that is drawn first and keeps the ground from being painted over the hole.</summary>
        public static void Gutters(Func<Vector3, MeshBag> bag, Vector2[] region)
        {
            Index(); dug.Clear(); filth.Clear(); int length = 0, slabs = 0; foreach (var w in ways) for (int side = 0; side < 2; side++)
                {
                    if ((w.gutters & 1 << side) == 0) continue; var p = Even(w.p, 2); var n = Sides(p); float s = side == 0 ? 1 : -1, h = w.width / 2; bool Ok(int i) { if (i < 0 || i + 1 >= p.Count) return false; for (int k = 0; k < 3; k++) { var c = Vector2.Lerp(p[i], p[i + 1], k / 2f); var nn = (Vector2)Vector3.Slerp(n[i], n[i + 1], k / 2f) * s; foreach (float o in new[] { In - Lip, Out_ + Lip }) { var q = c + nn * (h + o); if (Outside(q) < .03f || !WorldData.Inside(region, q)) return false; } if (Rail(c) || Site(c + nn * (h + .4f)) || WorldBaker.EdgeDistance(c) < 9) return false; } return true; }
                    var set = dug[(w.id, side)] = new HashSet<int>(); for (int i = 0; i + 1 < p.Count; i++)
                    {
                        if (!Ok(i) || !Ok(i - 1) && !Ok(i + 1)) continue; set.Add(i); length += 2; Vector3 A(int k, float o, float y) => (p[k] + n[k] * (s * (h + o))).X0Z(y); var g = bag(A(i, .3f, 0)); int j = i + 1; float u0 = i * 2 / 1.6f, u1 = j * 2 / 1.6f; var x = n[i].X0Z() * s; var up = Vector3.up;
                        g.Quad(A(i, In, 0), A(j, In, 0), A(j, Out_, 0), A(i, Out_, 0), up, "Street_Mouth", default, default); g.Quad(A(i, In, Water), A(j, In, Water), A(j, Out_, Water), A(i, Out_, Water), up, "Street_Sewage", default, default);
                        g.Quad(A(i, In, .03f), A(j, In, .03f), A(j, In, -Deep), A(i, In, -Deep), x, "Street_Drain", new(u0, .1f), new(u1, .38f)); g.Quad(A(i, Out_, .03f), A(j, Out_, .03f), A(j, Out_, -Deep), A(i, Out_, -Deep), -x, "Street_Drain", new(u0, .5f), new(u1, .78f)); g.Quad(A(i, In - Lip, .03f), A(j, In - Lip, .03f), A(j, In, .03f), A(i, In, .03f), up, "Street_Drain", new(u0, .1f), new(u1, .15f)); g.Quad(A(i, Out_, .03f), A(j, Out_, .03f), A(j, Out_ + Lip, .03f), A(i, Out_ + Lip, .03f), up, "Street_Drain", new(u0, .6f), new(u1, .65f)); g.Quad(A(i, In - Lip, .03f), A(j, In - Lip, .03f), A(j, In - Lip, -.01f), A(i, In - Lip, -.01f), -x, "Street_Drain", new(u0, .2f), new(u1, .22f));
                        foreach (var (e, k, f) in new[] { (i - 1, i, 1f), (i + 1, j, -1f) }) if (!Ok(e) || !Ok(e - 1) && !Ok(e + 1)) { var t = new Vector3(n[k].y, 0, -n[k].x) * f; g.Quad(A(k, In, .03f), A(k, Out_, .03f), A(k, Out_, -Deep), A(k, In, -Deep), t, "Street_Drain", new(.1f, .1f), new(.34f, .36f)); }
                        if (Hash(w.id * 53 + i, side + 31) < .30f) filth.Add((Vector3.Lerp(A(i, .31f, Water), A(j, .31f, Water), Hash(i, w.id)), Hash(i, side) * 360));
                        // loose slabs to walk over it: whole runs in front of some doors, single ones, broken ones
                        float run = Hash(w.id * 31 + i / 3, side + 11); for (int q = 0; q < 2; q++) { float r = Hash(w.id * 97 + i * 2 + q, side + 21); if (run < .36f ? r > .90f : r > .16f) continue; slabs++; bool broken = r * 7 % 1 < .2f; var c = Vector3.Lerp(A(i, .31f, 0), A(j, .31f, 0), .25f + .5f * q); var along = (A(j, .31f, 0) - A(i, .31f, 0)).normalized; var rot = Quaternion.LookRotation(along) * Quaternion.Euler(broken ? 9 * (r * 13 % 1 - .5f) : 0, 7 * (r * 29 % 1 - .5f), 5 * (r * 17 % 1 - .5f)); g.Slab(c + Vector3.up * (.062f + .012f * (r * 41 % 1)), rot, new Vector3(.66f, .065f, broken ? .5f : .90f), "Street_Drain", new(r * 5 % 1, r * 3 % 1)); }
                    }
                }
            Debug.Log($"gutters: {length / 1000f:0.0} km, {slabs} slabs over them");
        }

        // ---------------------------------------------------------------- heaps, drifts and weeds
#pragma warning disable 0649
        [Serializable] class Head { public int verts; public int[] counts; }
#pragma warning restore 0649
        static Mesh Piece(string n, string lod, Func<Mesh, Mesh> save)
        {
            var raw = File.ReadAllBytes($"{Pieces}/{n}_{lod}.bin"); int k = BitConverter.ToInt32(raw, 0); var h = JsonUtility.FromJson<Head>(System.Text.Encoding.UTF8.GetString(raw, 4, k)); int at = 4 + k, V = h.verts; var f = new float[V * 8]; Buffer.BlockCopy(raw, at, f, 0, f.Length * 4); at += f.Length * 4; var t = new int[h.counts[0]]; Buffer.BlockCopy(raw, at, t, 0, t.Length * 4);
            var m = new Mesh { name = $"Soil{n}_{lod}" }; m.vertices = Enumerable.Range(0, V).Select(i => new Vector3(f[i * 8], f[i * 8 + 1], f[i * 8 + 2])).ToArray(); m.normals = Enumerable.Range(0, V).Select(i => new Vector3(f[i * 8 + 3], f[i * 8 + 4], f[i * 8 + 5])).ToArray(); m.uv = Enumerable.Range(0, V).Select(i => new Vector2(f[i * 8 + 6], f[i * 8 + 7])).ToArray(); m.triangles = t; m.RecalculateBounds(); m.Optimize(); return save(m);
        }
        static readonly string[] All = { "SandHeapA", "SandHeapB", "GravelHeapA", "GravelHeapB", "SandDriftA", "SandDriftB", "SandDriftC", "GravelSpillA", "GravelSpillB", "TurfA", "TurfB", "TuftA", "TuftB", "TuftC", "WeedA" };
        public static void Kit(List<string> names, List<Mesh> meshes, List<KitLook> looks, Func<string, Material> mat, Func<Mesh, Mesh> save) { foreach (var n in All) { var m = new[] { mat("Soil_" + (n.StartsWith("Sand") ? "sand" : n.StartsWith("Gravel") ? "gravel" : n.StartsWith("Turf") ? "grass" : "blades")) }; names.Add("Soil" + n); meshes.Add(Piece(n, "0", save)); looks.Add(new KitLook { mats = m, low = Piece(n, "1", save), lowMats = m, swap = n.StartsWith("T") || n.StartsWith("W") ? 16 : 20 }); } }

        public static void Scatter(Action<string, Vector3, float, float> put, Vector2[] region)
        {
            Index(); var r = new System.Random(77); float R(float a, float b) => a + (float)r.NextDouble() * (b - a); var count = new Dictionary<string, int>(); void Put(string n, Vector2 p, float y, float yaw, float sc) { if (!WorldData.Inside(region, p) || Rail(p) || Site(p)) return; put("Soil" + n, p.X0Z(y), yaw, sc); string k = n[..^1]; count[k] = count.GetValueOrDefault(k) + 1; }
            float Green(Vector2 p) => Mathf.PerlinNoise(p.x * .045f + 31, p.y * .045f + 7) * .65f + Mathf.PerlinNoise(p.x * .17f + 5, p.y * .17f + 61) * .35f;   // weeds come in stretches, not evenly
            foreach (var w in ways)
            {
                var p = Even(w.p, 1); var n = Sides(p); float h = w.width / 2; for (int side = 0; side < 2; side++)
                {
                    float s = side == 0 ? 1 : -1; dug.TryGetValue((w.id, side), out var hole); var fine = w.gutters != 0 ? Even(w.p, 2) : null; for (int i = 1; i + 1 < p.Count; i++)
                    {
                        bool gut = false; if (hole is { Count: > 0 }) { int k = Mathf.Clamp(Mathf.RoundToInt((float)i / (p.Count - 1) * (fine.Count - 1)), 0, fine.Count - 2); gut = hole.Contains(k) || hole.Contains(Mathf.Max(0, k - 1)); } Vector2 At(float o) => p[i] + n[i] * (s * (h + o)) + new Vector2(n[i].y, -n[i].x) * R(-.5f, .5f); float yaw = -Mathf.Atan2(n[i].y, n[i].x) * Mathf.Rad2Deg; var here = At(.2f); float g = Green(here), much = w.kind switch { Surface.Asphalt => .30f, Surface.Broken => .75f, Surface.Concrete => .70f, _ => 1f }; bool walk = w.major;   // big roads have a raised footpath along them
                        if (g > .42f) for (int k = 0; k < 3; k++) if (R(0, 1) < (g - .34f) * 2.6f * much) { float o = walk ? R(0, 1) < .3f ? R(-.05f, .02f) : R(1.78f, 2.3f) : gut ? R(0, 1) < .5f ? R(-.10f, .03f) : R(.56f, .74f) : R(-.12f, .72f); var q = At(o); if (Outside(q) > (walk ? -.1f : -.2f)) Put(R(0, 1) < .12f ? "WeedA" : R(0, 1) < .4f ? "TuftC" : R(0, 1) < .6f ? "TuftA" : "TuftB", q, 0, R(0, 360), R(.6f, 1.25f) * (walk && o < .1f ? .6f : 1)); }
                        if (w.foot) continue; if (R(0, 1) < (walk ? .085f : .10f)) { var q = At(walk ? R(-.45f, -.12f) : gut ? R(-.45f, -.12f) : R(-.35f, .2f)); if (Outside(q) > -.6f) Put("SandDrift" + "ABC"[r.Next(3)], q, walk ? .012f : -.004f, yaw + R(-9, 9), R(.75f, 1.25f)); }
                        if (R(0, 1) < (w.kind is Surface.Asphalt ? .012f : .05f)) { var q = At(gut ? R(-.5f, -.1f) : R(-.4f, .3f)); if (Outside(q) > -.7f) Put("GravelSpill" + "AB"[r.Next(2)], q, .004f, yaw + R(-30, 30), R(.7f, 1.2f)); }
                        if (!walk && g > .5f && R(0, 1) < .09f * much && !gut) { var q = At(R(.05f, .4f)); if (Outside(q) > -.2f) Put("Turf" + "AB"[r.Next(2)], q, -.01f, yaw + R(-12, 12), R(.7f, 1.2f)); }
                        if (i % 5 == 0 && w.width > 4.5f && R(0, 1) < (walk ? .028f : .045f)) { var q = At(walk ? 1.05f : gut ? .2f : .30f); if (Outside(q) > .1f && (!gut || !walk)) Put((R(0, 1) < .55f ? "SandHeap" : "GravelHeap") + (walk ? "A" : "B"), q, walk ? .15f : 0, yaw + R(-15, 15), walk ? R(.75f, .95f) : R(.8f, 1)); }
                    }
                }
            }
            int lit = 0; foreach (var (at, yaw) in filth) { put("Litter" + lit++ % 3, at + Vector3.down * .01f, yaw, .42f); }
            Debug.Log("roadsides: " + string.Join(", ", count.OrderByDescending(k => k.Value).Select(k => $"{k.Value} {k.Key}")));
        }

        // ---------------------------------------------------------------- slabs and wheel tracks follow the street
        /// <summary>Texture coordinates along and across the street, in metres, for the pieces of road in this part.</summary>
        public static void Lay(GltfMini.Part p)
        {
            if (near == null) Index(); for (int t = 0; t < p.t.Length / 3; t++) { int a = p.t[t * 3], b = p.t[t * 3 + 1], c = p.t[t * 3 + 2]; var m = ((p.v[a] + p.v[b] + p.v[c]) / 3).XZ(); if (p.v[a].y < .01f || p.v[a].y > .1f) continue; float best = 1e9f; Vector2 o = default, d = Vector2.right; if (near.TryGetValue(new Vector2Int(Mathf.FloorToInt(m.x / 12), Mathf.FloorToInt(m.y / 12)), out var l)) foreach (var (q0, q1, h) in l) { var e = q1 - q0; float k = Mathf.Clamp01(Vector2.Dot(m - q0, e) / Mathf.Max(e.sqrMagnitude, 1e-4f)), z = (m - q0 - e * k).magnitude / h; if (z < best) { best = z; o = q0; d = e.normalized; } } if (best > 1.1f) continue; foreach (int i in new[] { a, b, c }) { var v = p.v[i].XZ() - o; p.uv[i] = new Vector2(Vector2.Dot(v, d) + (o.x * d.x + o.y * d.y), -v.x * d.y + v.y * d.x + 40); } }
        }
    }
}
