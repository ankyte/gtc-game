using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GheeTown.EditorTools
{
    /// <summary>Rebuilds every generated asset from Map/export and ModelData. Menu: Ghee Town > Rebuild World.</summary>
    public static class WorldBaker
    {
        const string Out = "Assets/World", MeshDir = Out + "/Meshes", DataPath = Out + "/WorldData.asset", ScenePath = "Assets/Scenes/GheeTown.unity";
        const long MaxMeshChunkBytes = 18L * 1024 * 1024;
        static int meshChunk; static long meshChunkBytes; static string meshChunkPath;
        const float CELL = 100;
        static string Src => Path.GetFullPath(Path.Combine(Application.dataPath, "../Map/export"));
        static Vector2[] Region;   // the district outline, where the sea wall stands
        static float Turn(float yaw) => -yaw * Mathf.Rad2Deg;
        /// <summary>The plots that the map generator kept free for whole buildings.</summary>
        class Plot { public Vector2 at; public float yaw, w, d; } static readonly Dictionary<string, Plot> plots = new();
        static void Sites()
        {
            var t = File.ReadAllText(Src + "/sites.json"); var inv = System.Globalization.CultureInfo.InvariantCulture; plots.Clear(); const string N = @"(-?[\d.eE+-]+)";
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(t, "\"(\\w+)\": \\{\"at\": \\[" + N + ", " + N + "\\], \"yaw\": " + N + ", \"w\": " + N + ", \"d\": " + N)) { float F(int i) => float.Parse(m.Groups[i].Value, inv); plots[m.Groups[1].Value] = new Plot { at = new Vector2(F(2), F(3)), yaw = F(4), w = F(5), d = F(6) }; }
            Region = System.Text.RegularExpressions.Regex.Matches(t[t.IndexOf("\"edge\"")..], @"\[" + N + ", " + N + @"\]").Select(m => new Vector2(float.Parse(m.Groups[1].Value, inv), float.Parse(m.Groups[2].Value, inv))).ToArray(); if ((Region[0] - Region[^1]).magnitude < 1) Region = Region[..^1];
        }

#pragma warning disable 0649
        [Serializable] class RoadsJson { public RoadJson[] roads; }
        [Serializable] class CityJson { public Vector2[] rail; public Crossing[] crossings; public District[] districts; }
        [Serializable] class RoadJson { public string name, type; public float width; public bool oneway; public Vector2[] points; }
#pragma warning restore 0649

        static WorldData data; static readonly Dictionary<string, Material> mats = new();

        [MenuItem("Ghee Town/Rebuild World")]
        public static void Bake()
        {
            var t0 = DateTime.Now; mats.Clear(); Sites();
            Directory.CreateDirectory(Out + "/Materials"); Directory.CreateDirectory("Assets/Scenes"); AssetDatabase.Refresh();
            ProjectSetup.Apply(); Textures(); Materials();
            AssetDatabase.DeleteAsset(Out + "/WorldMeshes.asset"); if (AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.DeleteAsset(MeshDir); AssetDatabase.DeleteAsset(DataPath);
            Directory.CreateDirectory(MeshDir); AssetDatabase.Refresh();
            data = ScriptableObject.CreateInstance<WorldData>(); data.region = Region; StreetBaker.Begin(data); StreetBaker.Materials((n, sh) => sh == null ? mats[n] : Mat(n, sh)); data.atlas = mats["GheeTown_Atlas"];
            data.beacon = mats["Beacon"]; data.sky = mats["Sky"]; data.glow = mats["LampGlow"]; data.neon = mats["Neon"]; data.halo = mats["Halo"]; data.dust = mats["Dust"]; data.shafts = Shader.Find("Hidden/GTC/Shafts"); data.tarps = new[] { mats["TarpOrange"], mats["TarpBlue"], mats["TarpGreen"], mats["TarpPale"], mats["Bamboo"] }; data.air = data_tex;
            meshChunk = -1; meshChunkBytes = 0; meshChunkPath = null; NextMeshChunk();
            var lh = new MeshBag(); lh.AddBox(new Vector3(0, .03f, 0), new Vector3(.17f, .035f, .46f), "a"); lh.AddBox(new Vector3(0, .03f, 0), new Vector3(.46f, .035f, .17f), "a"); data.lampHead = Save(lh.Build("LampHead", false)); ModelBaker.Begin(Save); var city = JsonUtility.FromJson<CityJson>(File.ReadAllText(Src + "/city.json")); data.railPath = city.rail; data.crossings = city.crossings; data.districts = city.districts; Kit(); Roads(); Items(out var byCell); Home(byCell); data.station = Place("Station"); data.arms = Place("GunShop"); data.hospital = Place("Hospital"); data.rail = RailStation(); data.coach = ModelBaker.Building("Coach"); data.loco = ModelBaker.Building("Loco"); data.phone = ModelBaker.Thing("Phone", .078f); data.headphones = ModelBaker.Thing("Headphone", .205f); data.animals = ModelBaker.Animals(); data.shop = ModelBaker.Inside("GunRoom"); (data.homeLeaf, data.homeLeafMats) = ModelBaker.Leaf; data.homeHinge = ModelBaker.Hinge; data.guns = ModelBaker.Guns(); data.fx = mats["Fx"]; data.smoke = mats["Smoke"]; data.rain = mats["Rain"]; data.sirenRed = mats["SirenRed"]; data.sirenBlue = mats["SirenBlue"];
            data.mapCentre = new Vector2(52, -72); data.mapSize = 1520; StreetBaker.Map();
            var col = Cells(byCell); data.vehicles = ModelBaker.Vehicles(); Skyline(); Sea(); RainMesh(); Pois(); MapTexture();
            ModelBaker.People(data); HeroBaker.Bake();
            AssetDatabase.CreateAsset(data, DataPath); AssetDatabase.SaveAssets();
            BuildScene(col); AssetDatabase.SaveAssets(); LodBaker.Run(); ShaderTune.Run();
            Debug.Log($"BAKE OK in {(DateTime.Now - t0).TotalSeconds:0}s: cells {data.cells.Length}, items {data.items.Length}, nodes {data.nodes.Length}, edges {data.edges.Length}, pois {data.pois.Length}, near tris {data.cells.Sum(c => Tris(c.near))}, far tris {data.cells.Sum(c => Tris(c.far))}");
        }

        static long Tris(Mesh m) { if (!m) return 0; long s = 0; for (int i = 0; i < m.subMeshCount; i++) s += m.GetIndexCount(i) / 3; return s; }
        static void NextMeshChunk() { meshChunk++; meshChunkBytes = 0; meshChunkPath = $"{MeshDir}/WorldMeshes_{meshChunk:00}.asset"; AssetDatabase.CreateAsset(new Mesh { name = "root" }, meshChunkPath); }
        internal static Mesh Save(Mesh m) { long idx = 0; for (int s = 0; s < m.subMeshCount; s++) idx += m.GetIndexCount(s); long est = m.vertexCount * 110L + idx * 9L + 2048L; if (meshChunkBytes > 0 && meshChunkBytes + est > MaxMeshChunkBytes) NextMeshChunk(); AssetDatabase.AddObjectToAsset(m, meshChunkPath); meshChunkBytes += est; return m; }

        // ---------------------------------------------------------------- textures and materials
        static void Textures()
        {
            foreach (var f in Directory.GetFiles(Src + "/textures", "*.jpg")) { string to = $"{Out}/Textures/{Path.GetFileName(f)}"; var a = new FileInfo(f); var b = new FileInfo(to); if (b.Exists && b.Length == a.Length && b.LastWriteTimeUtc >= a.LastWriteTimeUtc) continue; File.Copy(f, to, true); File.SetLastWriteTimeUtc(to, DateTime.UtcNow); AssetDatabase.ImportAsset(to); }
            foreach (var f in Directory.GetFiles(Out + "/Textures", "*.jpg"))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/')); string q = Path.GetFileNameWithoutExtension(f); bool n = q.EndsWith("_normal"), atlas = q.StartsWith("atlas"), mask = q is "grain" or "clouds" or "sea" or "wear"; int max = atlas ? n ? 4096 : 8192 : q == "clouds" ? 4096 : q.StartsWith("sea") ? 1024 : 2048;
                var type = n ? TextureImporterType.NormalMap : TextureImporterType.Default; if (ti.textureType == type && ti.maxTextureSize == max && ti.sRGBTexture == !(mask || n) && ti.anisoLevel == (atlas ? 6 : 8)) continue;
                ti.textureType = type; ti.sRGBTexture = !(mask || n); ti.anisoLevel = atlas ? 6 : 8; ti.mipmapEnabled = true; ti.maxTextureSize = max; ti.wrapMode = atlas ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; ti.textureCompression = mask ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed; ti.SaveAndReimport();
            }
        }

        static Material Mat(string name, string shader)
        {
            string p = $"{Out}/Materials/{name.Replace(' ', '_')}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var s = Shader.Find(shader);
            if (!s) throw new Exception("missing shader " + shader);
            if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, p); } else m.shader = s;
            mats[name] = m; EditorUtility.SetDirty(m); return m;
        }

        internal static Material Lit(string name, Color c, float metal, float smooth, Texture tex = null, string normal = null, bool twoSided = false, Color? emit = null, float kind = 0)
        {
            var m = Mat(name, "GTC/World"); m.SetFloat("_ClearCoatMask", kind); m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
            if (tex) m.SetTexture("_BaseMap", tex);
            if (normal != null) { m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Textures/{normal}.jpg")); m.SetFloat("_BumpScale", .8f); m.EnableKeyword("_NORMALMAP"); }
            if (twoSided) { m.SetFloat("_Cull", 0); m.doubleSidedGI = true; }
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
            return m;
        }

        static Texture2D[] data_tex;
        static void Materials()
        {
            Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Out}/Textures/{n}.jpg");
            Lit("GheeTown_Atlas", Color.white, 0, .15f, T("atlas"), "atlas_normal", true, null, 1);
            foreach (var g in new[] { "asphalt", "lane", "footpath", "dirt", "ballast" }) Lit("Ground_" + char.ToUpper(g[0]) + g[1..], Color.white, 0, .15f, T(g), g + "_normal", true, null, g == "asphalt" ? 2 : 2.25f).SetTextureScale("_BaseMap", Vector2.one * (g == "footpath" ? 1.9f : g == "asphalt" ? 1.15f : 1));
            Lit("Drain_Water", new Color(.14f, .155f, .12f), 0, .92f, null, null, true); Lit("Road_Paint", new Color(.70f, .69f, .64f), 0, .3f, null, null, true, null, 2);
            Mat("Sea", "GTC/Sea"); Mat("Rain", "GTC/Rain"); data_tex = new[] { T("grain"), T("grain_normal"), T("clouds"), T("sea"), T("sea_normal"), T("wear") };
            var b = Mat("Beacon", "Universal Render Pipeline/Unlit"); b.SetFloat("_Surface", 1); b.SetFloat("_Blend", 2); b.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); b.SetFloat("_DstBlend", (float)BlendMode.One);
            b.SetFloat("_ZWrite", 0); b.SetFloat("_Cull", 0); b.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); b.SetOverrideTag("RenderType", "Transparent"); b.renderQueue = 3000; b.SetColor("_BaseColor", new Color(1, .75f, .2f, .28f));
            b.SetTexture("_BaseMap", Gradient());
            var u = Mat("LampGlow", "Universal Render Pipeline/Unlit"); u.SetColor("_BaseColor", new Color(3.4f, 2.5f, 1.4f)); u.enableInstancing = true;
            foreach (var (n, add) in new[] { ("Fx", true), ("Smoke", false) })
            {
                var f = Mat(n, "Universal Render Pipeline/Particles/Unlit"); f.SetFloat("_Surface", 1); f.SetFloat("_Blend", add ? 2 : 0); f.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); f.SetFloat("_DstBlend", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha)); f.SetFloat("_ZWrite", 0); f.SetFloat("_Cull", 0); f.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); f.SetOverrideTag("RenderType", "Transparent"); f.renderQueue = 3050; f.SetColor("_BaseColor", Color.white); f.SetTexture("_BaseMap", Puff());
            }
            Lit("SirenRed", new Color(.6f, .03f, .03f), 0, .8f, null, null, false, new Color(6, .15f, .1f)); Lit("SirenBlue", new Color(.03f, .08f, .6f), 0, .8f, null, null, false, new Color(.1f, .5f, 7));
            Mat("Sky", "GTC/Sky"); var ne = Mat("Neon", "GTC/Neon"); ne.enableInstancing = true; ne.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Environment/Neon/neon.png")); Mat("Halo", "GTC/Glow").enableInstancing = true; Mat("Dust", "GTC/Dust");
            foreach (var (n, c) in new[] { ("Orange", new Color(.95f, .36f, .06f)), ("Blue", new Color(.09f, .29f, .62f)), ("Green", new Color(.10f, .25f, .16f)), ("Pale", new Color(.62f, .56f, .42f)) }) { var tm = Lit("Tarp" + n, c, 0, .28f, null, null, true, null, .7f); tm.EnableKeyword("GTC_CUT"); } Lit("Bamboo", new Color(.42f, .30f, .15f), 0, .25f, null, null, true, null, .7f).EnableKeyword("GTC_CUT");
        }

        /// <summary>A soft round puff for flashes, sparks and smoke.</summary>
        static Texture2D Puff()
        {
            const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false); for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f; t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 1.5f))); }
            return SavePng(t, Out + "/Textures/puff.png", false);
        }

        static Texture2D Gradient()
        {
            var t = new Texture2D(4, 64, TextureFormat.RGBA32, false); for (int y = 0; y < 64; y++) for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(1 - y / 63f, 1.6f)));
            return SavePng(t, Out + "/Textures/beacon.png", false);
        }

        public static Texture2D SavePng(Texture2D t, string path, bool point)
        {
            File.WriteAllBytes(path, t.EncodeToPNG()); AssetDatabase.ImportAsset(path); var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = true; ti.maxTextureSize = 4096; ti.mipmapEnabled = !point; ti.filterMode = point ? FilterMode.Point : FilterMode.Bilinear; ti.textureCompression = point ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- kit, instances
        static void Kit()
        {
            var files = Directory.GetFiles(Src + "/kit", "*.gltf").OrderBy(f => f).ToArray(); var names = new List<string>(); var meshes = new List<Mesh>(); var looks = new List<KitLook>();
            for (int i = 0; i < files.Length; i++)
            {
                var bag = new MeshBag(); foreach (var p in GltfMini.Load(files[i]).Parts(_ => true)) for (int t = 0; t < p.t.Length / 3; t++) bag.AddTri(p, t, "GheeTown_Atlas", Vector3.zero);
                string n = Path.GetFileNameWithoutExtension(files[i]); if (ModelBaker.Swap.TryGetValue(n, out var sw) && !sw.Any(q => q.name == n && q.weight < 1)) continue;   // a downloaded model takes its place
                names.Add(n); meshes.Add(Save(bag.Build("Kit_" + n, true))); looks.Add(new KitLook { mats = new[] { data.atlas } });
            }
            ModelBaker.Kit(names, meshes, looks); StreetBaker.Kit(names, meshes, looks, n => mats[n], Save); PosterBaker.Kit(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Src + "/placements.json"), "\"asset\": \"([PDB]_\\w+)\"").Select(m => m.Groups[1].Value), names, meshes, looks); data.kitNames = names.ToArray(); data.kit = meshes.ToArray(); data.looks = looks.ToArray();
        }

        static Vector2Int CellOf(float x, float z) => new(Mathf.FloorToInt(x / CELL), Mathf.FloorToInt(z / CELL));

        static void Items(out Dictionary<Vector2Int, List<WorldItem>> byCell)
        {
            // placements.json uses chunk names as keys, so read the repeated records with a small scanner instead of JsonUtility
            string s = File.ReadAllText(Src + "/placements.json"); byCell = new(); var pick = new System.Random(31); int at = 0, dropped = 0, cabs = 0; var inv = System.Globalization.CultureInfo.InvariantCulture;
            string Next(string key, char end) { int a = s.IndexOf(key, at, StringComparison.Ordinal); if (a < 0) return null; a += key.Length; int b = s.IndexOf(end, a); at = b; return s[a..b]; }
            string[] road = { "AutoRickshaw", "Taxi", "Bus", "Scooter", "Motorbike", "Handcart" };
            while (true)
            {
                var n = Next("\"asset\": \"", '"'); if (n == null) break;
                var p = Next("\"pos\": [", ']').Split(',').Select(q => float.Parse(q, inv)).ToArray(); float yaw = float.Parse(Next("\"yaw\": ", ','), inv), sc = float.Parse(Next("\"scale\": ", '}'), inv);
                if (road.Contains(n) && Mathf.Abs(p[2] - .04f) < .001f && InLane(new Vector2(p[0], p[1]), n == "Bus")) { dropped++; continue; }   // live traffic takes these places
                var k = CellOf(p[0], p[1]); if (!byCell.TryGetValue(k, out var l)) byCell[k] = l = new();
                if (ModelBaker.Swap.TryGetValue(n, out var sw)) { double u = pick.NextDouble(); if (n == "Taxi") u = (++cabs * .6180339887) % 1;   // few cars are parked: spread the models evenly, so that each is seen
                    u *= sw.Sum(q => q.weight); foreach (var (name, weight) in sw) { n = name; if ((u -= weight) <= 0) break; } }
                l.Add(new WorldItem { asset = Array.IndexOf(data.kitNames, n) is var ix && ix >= 0 ? ix : throw new Exception("no kit model " + n), pos = new Vector3(p[0], p[2], p[1]), yaw = -yaw * Mathf.Rad2Deg, scale = sc });
            }
            Debug.Log($"items: dropped {dropped} vehicles standing in driving lanes");
        }

        // ---------------------------------------------------------------- the player's home
        static void Home(Dictionary<Vector2Int, List<WorldItem>> byCell)
        {
            var p = plots["MyHome"]; int my = data.KitIndex("MyHome"); var mb = data.kit[my].bounds; float yaw = Turn(p.yaw); var q = Quaternion.Euler(0, yaw, 0); var front = q * Vector3.back; var at = p.at.X0Z() + front * (p.d / 2 - 1.1f + mb.min.z);
            var cell = CellOf(at.x, at.z); if (!byCell.TryGetValue(cell, out var l)) byCell[cell] = l = new(); l.Add(new WorldItem { asset = my, pos = at, yaw = yaw, scale = 1 });
            var door = ModelBaker.HomeDoor; data.home = ModelBaker.Inside("HomeInside"); data.home.pos = at; door.z = Mathf.Min(door.z - .75f, mb.min.z - .5f); data.home.door = at + q * door; data.home.facing = front; Debug.Log($"home at {at}, size {mb.size}, plot {p.w} x {p.d}, door {data.home.door}");
        }
        /// <summary>A whole building on its own plot, its front at the front of the plot.</summary>
        static Site Place(string id)
        {
            var site = ModelBaker.Building(id); var b = site.mesh.bounds; var p = plots[id]; site.yaw = Turn(p.yaw) + 180; var f = Quaternion.Euler(0, site.yaw, 0); site.pos = p.at.X0Z() + f * new Vector3(-b.center.x, 0, p.d / 2 - .25f - b.max.z); Debug.Log($"{id} at {site.pos} yaw {site.yaw:0}, size {b.size}, plot {p.w} x {p.d}"); return site;
        }

        /// <summary>The railway station stands across the line: its own track bed, .7 m off its middle, lies on the city's rails.</summary>
        static Site RailStation() { var site = ModelBaker.Building("RailStation"); site.name = "RailStation"; var p = plots["RailStation"]; site.yaw = Turn(p.yaw); site.pos = p.at.X0Z() - site.Rot * new Vector3(-.7f, 0, 0); Debug.Log($"railway station at {site.pos} yaw {site.yaw:0}"); return site; }

        static bool InLane(Vector2 p, bool medianOnly)
        {
            foreach (var e in data.edges) { if (e.foot) continue; var a = data.nodes[e.a].p; var b = data.nodes[e.b].p; var d = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude), q = (p - a - d * t).magnitude; if (!medianOnly && q < e.width * .5f - 1.55f) return true; if (e.oneway && e.width >= WorldData.Wide && q < e.width * .5f + .6f && d.x * (p.y - a.y) - d.y * (p.x - a.x) < 0) return true; }
            return false;
        }

        // ---------------------------------------------------------------- 100 m cells
        class CB { public MeshBag ground = new(), near = new(), far = new(), col = new(); }

        static List<Mesh> Cells(Dictionary<Vector2Int, List<WorldItem>> byCell)
        {
            var cb = new Dictionary<Vector2Int, CB>(); CB At(Vector3 c) { var k = CellOf(c.x, c.z); if (!cb.TryGetValue(k, out var r)) cb[k] = r = new CB(); return r; }
            Vector3 Mid(GltfMini.Part p, int t) => (p.v[p.t[t * 3]] + p.v[p.t[t * 3 + 1]] + p.v[p.t[t * 3 + 2]]) / 3;
            foreach (var f in Directory.GetFiles(Src + "/chunks", "*.gltf").OrderBy(f => f))
            {
                string tile = Path.GetFileNameWithoutExtension(f)["chunk_".Length..]; var shells = new List<Bounds>();
                foreach (var p in GltfMini.Load(f).Parts(n => n.StartsWith("Ground_") || n.StartsWith("Buildings_")))
                {
                    if (p.node.StartsWith("Ground_")) StreetBaker.Lay(p);
                    if (p.node.StartsWith("Ground_"))
                        for (int t = 0; t < p.t.Length / 3; t++)
                        {
                            var c = At(Mid(p, t)); c.ground.AddTri(p, t, p.material, Vector3.zero);
                            if (p.v[p.t[t * 3]].y + p.v[p.t[t * 3 + 1]].y + p.v[p.t[t * 3 + 2]].y > .1f && p.material == "Ground_Footpath") c.col.AddTri(p, t, "", Vector3.zero);   // raised kerbs
                        }
                    else
                    {
                        var comp = MeshBag.Components(p, out var bs);
                        var shell = bs.Select(b => b.min.y < .1f && b.size.y > 2.4f && b.size.x + b.size.z > 3).ToArray(); var wall = bs.Select(b => b.min.y < .05f && Mathf.Abs(b.max.y - .75f) < .02f).ToArray();
                        for (int i = 0; i < bs.Length; i++) if (shell[i]) shells.Add(bs[i]);
                        for (int t = 0; t < comp.Length; t++) { int q = comp[t]; var c = At(bs[q].center); c.near.AddTri(p, t, "GheeTown_Atlas", Vector3.zero); if (shell[q]) c.far.AddTri(p, t, "GheeTown_Atlas", Vector3.zero); if (wall[q]) c.col.AddTri(p, t, "", Vector3.zero); }
                    }
                }
                string lod = $"{Src}/lod1/lod1_{tile}.gltf", col = $"{Src}/collision/collision_{tile}.glb";
                if (File.Exists(lod)) foreach (var p in GltfMini.Load(lod).Parts(_ => true))
                    {
                        // houses come from the low-detail tile, mapped buildings keep their real facades at every distance
                        var comp = MeshBag.Components(p, out var bs); var skip = bs.Select(b => shells.Any(s => (s.center - b.center).sqrMagnitude < .02f && (s.size - b.size).sqrMagnitude < .05f)).ToArray();
                        for (int t = 0; t < comp.Length; t++) if (!skip[comp[t]]) At(bs[comp[t]].center).far.AddTri(p, t, "GheeTown_Atlas", Vector3.zero);
                    }
                if (File.Exists(col)) foreach (var p in GltfMini.Load(col).Parts(_ => true)) { var comp = MeshBag.Components(p, out var bs); for (int t = 0; t < comp.Length; t++) At(bs[comp[t]].center).col.AddTri(p, t, "", Vector3.zero); }
            }
            StreetBaker.Gutters(c => At(c).ground, Region); StreetBaker.Scatter((n, at, yaw, sc) => { var k = CellOf(at.x, at.z); if (!byCell.TryGetValue(k, out var l)) byCell[k] = l = new(); l.Add(new WorldItem { asset = Array.IndexOf(data.kitNames, n), pos = at, yaw = yaw, scale = sc }); }, Region);
            var cells = new List<WorldCell>(); var items = new List<WorldItem>(); var cols = new List<Mesh>();
            foreach (var k in cb.Keys.Union(byCell.Keys).OrderBy(k => k.y).ThenBy(k => k.x))
            {
                cb.TryGetValue(k, out var c); c ??= new CB(); string n = $"{k.x:+0;-0;+0}_{k.y:+0;-0;+0}"; var o = new WorldCell { name = n, itemStart = items.Count };
                if (byCell.TryGetValue(k, out var l)) { items.AddRange(l.OrderBy(i => i.asset)); o.itemCount = l.Count; }
                if (!c.ground.Empty) { o.ground = Save(c.ground.Build("Ground_" + n, true)); o.groundMats = c.ground.subs.Select(s => mats[s]).ToArray(); }
                if (!c.near.Empty) o.near = Save(c.near.Build("Near_" + n, true)); if (!c.far.Empty) o.far = Save(c.far.Build("Far_" + n, true));
                if (!c.col.Empty) cols.Add(Save(c.col.Build("Col_" + n, false)));
                bool has = false; var b = new Bounds(); foreach (var m in new[] { o.ground, o.near, o.far }) if (m) { if (has) b.Encapsulate(m.bounds); else { b = m.bounds; has = true; } }
                if (!has) b = new Bounds(new Vector3((k.x + .5f) * CELL, 5, (k.y + .5f) * CELL), new Vector3(CELL, 10, CELL)); o.bounds = b; cells.Add(o);
            }
            data.cells = cells.ToArray(); data.items = items.ToArray(); return cols;
        }

        // ---------------------------------------------------------------- roads
        static void Roads()
        {
            // points are nested arrays, which JsonUtility cannot read: turn [x, y] into objects first
            var txt = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Src + "/roads.json"), @"\[(-?[\d.eE+-]+), (-?[\d.eE+-]+)\]", "{\"x\":$1,\"y\":$2}");
            StreetBaker.Begin(data); var roads = JsonUtility.FromJson<RoadsJson>(txt).roads; var nodes = new List<RoadNode>(); var edges = new List<RoadEdge>(); var names = new List<string> { "" }; var ids = new Dictionary<Vector2Int, int>();
            int Node(Vector2 p) { var k = Vector2Int.RoundToInt(p * 10); if (!ids.TryGetValue(k, out int i)) { ids[k] = i = nodes.Count; nodes.Add(new RoadNode { p = p }); } return i; }
            foreach (var r in roads)
            {
                bool foot = r.type is "footway" or "path" or "steps"; string nm = r.name ?? ""; int ni = names.IndexOf(nm); if (ni < 0) { ni = names.Count; names.Add(nm); } var kind = StreetBaker.Add(r.points, r.type, nm, r.width);
                for (int i = 0; i + 1 < r.points.Length; i++)
                {
                    Vector2 a = r.points[i], b = r.points[i + 1]; bool ia = WorldData.Inside(Region, a), ib = WorldData.Inside(Region, b); if (!ia && !ib) continue;
                    if (ia != ib) { Vector2 lo = ia ? a : b, hi = ia ? b : a; for (int k = 0; k < 14; k++) { var m = (lo + hi) / 2; if (WorldData.Inside(Region, m)) lo = m; else hi = m; } if (ia) b = lo; else a = lo; }
                    int na = Node(a), nb = Node(b); if (na == nb) continue;
                    edges.Add(new RoadEdge { a = na, b = nb, width = r.width, oneway = r.oneway, foot = foot, name = ni, z = .04f, kind = kind });
                }
            }
            // largest connected set of drivable streets
            var par = Enumerable.Range(0, nodes.Count).ToArray(); int F(int x) { while (par[x] != x) x = par[x] = par[par[x]]; return x; }
            foreach (var e in edges) if (!e.foot) par[F(e.a)] = F(e.b);
            var len = new Dictionary<int, float>(); foreach (var e in edges) if (!e.foot) { int f = F(e.a); len[f] = len.GetValueOrDefault(f) + (nodes[e.a].p - nodes[e.b].p).magnitude; }
            int main = len.OrderByDescending(q => q.Value).First().Key; for (int i = 0; i < nodes.Count; i++) { var n = nodes[i]; n.main = F(i) == main; nodes[i] = n; }
            data.nodes = nodes.ToArray(); data.edges = edges.ToArray(); data.roadNames = names.ToArray();
            Debug.Log($"roads: main network {len[main] / 1000:0.0} km of {len.Values.Sum() / 1000:0.0} km drivable");
        }

        // ---------------------------------------------------------------- distant city outside the playable district
        internal static float EdgeDistance(Vector2 p) { float d = 1e9f; for (int i = 0; i < Region.Length; i++) { var a = Region[i]; var e = Region[(i + 1) % Region.Length] - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, e) / e.sqrMagnitude); d = Mathf.Min(d, (p - a - e * t).magnitude); } return d; }

        static readonly Vector2 Mid = new(52, -72);
        /// <summary>Across the bay: the towers of the mainland to the north and east, low land under them, and the sea link to the west.</summary>
        static void Skyline()
        {
            var r = new System.Random(4); float R(float a, float b) => a + (float)r.NextDouble() * (b - a); var part = new GltfMini.Part(); var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var ts = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, int cx, int cy, float us = 1, float vs = 1) { if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) > 0) (b, d) = (d, b); int k = v.Count; v.AddRange(new[] { a, b, c, d }); for (int i = 0; i < 4; i++) n.Add(nn); float e = .004f, x0 = cx / 8f, y0 = 1 - (cy + 1) / 16f, w = 1 / 8f, hh = 1 / 16f; Vector2 U(float x, float y) => new(x0 + w * Mathf.Lerp(e, 1 - e, x * us), y0 + hh * Mathf.Lerp(e, 1 - e, y * vs)); uv.AddRange(new[] { U(0, 0), U(1, 0), U(1, 1), U(0, 1) }); ts.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
            void Tower(Vector3 O, float an, float w, float dp, int floors, int cx, int cy, float bay, int fs)
            {
                float h = floors * 3.1f; var X = new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)); var Z = new Vector3(-X.z, 0, X.x);
                for (int s = 0; s < 4; s++)
                {
                    var dir = s == 0 ? X : s == 1 ? Z : s == 2 ? -X : -Z; var nn = s == 0 ? -Z : s == 1 ? X : s == 2 ? Z : -X; float l = s % 2 == 0 ? w : dp, o = s % 2 == 0 ? dp : w; int nb = Mathf.Max(1, Mathf.RoundToInt(l / bay)); var st = O + nn * o / 2 - dir * l / 2;
                    for (int bi = 0; bi < nb; bi++) for (int f = 0; f < floors; f += fs) { float y0 = f * 3.1f, y1 = Mathf.Min(h, (f + fs) * 3.1f); var a = st + dir * (l * bi / nb); var b = st + dir * (l * (bi + 1) / nb); Quad(a + Vector3.up * y0, b + Vector3.up * y0, b + Vector3.up * y1, a + Vector3.up * y1, nn, cx, cy); }
                }
                var u = Vector3.up * h; Quad(O - X * w / 2 - Z * dp / 2 + u, O + X * w / 2 - Z * dp / 2 + u, O + X * w / 2 + Z * dp / 2 + u, O - X * w / 2 + Z * dp / 2 + u, Vector3.up, 1, 6);
                if (floors > 9) { var t = O + u; foreach (var (p, q) in new[] { (-X * w / 2, X * w / 2), (-Z * dp / 2, Z * dp / 2) }) { var hh = Vector3.up * 3.2f; Quad(t + p * .3f, t + q * .3f, t + q * .3f + hh, t + p * .3f + hh, Vector3.Cross((q - p).normalized, Vector3.up), 0, 6); } }
            }
            float Rim(float az) { var d = new Vector2(Mathf.Sin(az), Mathf.Cos(az)); float lo = 0; for (float t = 0; t < 1200; t += 6) if (WorldData.Inside(Region, Mid + d * t)) lo = t; return lo; }
            var placed = new List<Vector3>(); int made = 0; const float A0 = -40, A1 = 118;   // compass bearings of the far shore
            for (int i = 0; i < 6000 && made < 330; i++)
            {
                float az = R(A0, A1) * Mathf.Deg2Rad, back = R(0, 1), dist = Rim(az) + 520 + back * 760; bool low = back < .16f; float swell = .45f + .55f * Mathf.Pow(Mathf.Abs(Mathf.Sin(az * 2.3f + .6f)), 1.5f), w = low ? R(10, 24) : R(18, 34), dp = low ? R(9, 16) : R(15, 26); int floors = low ? (int)R(2, 7) : (int)(R(9, 26) * swell + (r.NextDouble() < .16 ? R(14, 34) : 0)); float rad = Mathf.Max(w, dp) * .7f; var p = Mid + new Vector2(Mathf.Sin(az), Mathf.Cos(az)) * dist;
                if (placed.Any(q => (new Vector2(q.x, q.y) - p).sqrMagnitude < (q.z + rad) * (q.z + rad))) continue; placed.Add(new Vector3(p.x, p.y, rad)); made++; bool hi = r.Next(2) == 0; Tower(p.X0Z(1.2f), R(0, 3.14f), w, dp, floors, hi ? 1 + r.Next(3) : r.Next(4), hi ? 7 : 15, low ? 4.5f : 8.5f, low ? 1 : 2);
            }
            // the land itself: a low bank of rocks and scrub
            for (float a = A0 - 9; a < A1 + 9; a += 2)
            {
                Vector3 P(float az, float o, float y) { float q = az * Mathf.Deg2Rad, e = Mathf.Min(Mathf.InverseLerp(A0 - 9, A0, az), Mathf.InverseLerp(A1 + 9, A1, az)); return (Mid + new Vector2(Mathf.Sin(q), Mathf.Cos(q)) * (Rim(q) + 480 + o + 26 * Mathf.Sin(az * .7f) + (1 - e) * 160)).X0Z(Mathf.Lerp(-2.2f, y, Mathf.Clamp01(e * 3))); }
                Quad(P(a, 0, -2.2f), P(a + 2, 0, -2.2f), P(a + 2, 16, 1.4f), P(a, 16, 1.4f), Vector3.up, 1, 6); Quad(P(a, 16, 1.4f), P(a + 2, 16, 1.4f), P(a + 2, 900, 3), P(a, 900, 3), Vector3.up, 0, 6);
            }
            // the sea link: a long low viaduct with two pairs of leaning towers and their cables
            void Box(Vector3 a, Vector3 b, float w, float h, int cx, int cy) { var d = (b - a).normalized; var s = Vector3.Cross(Mathf.Abs(d.y) > .9f ? Vector3.forward : Vector3.up, d).normalized * w / 2; var u = Vector3.Cross(d, s).normalized * h / 2; foreach (var (x, y, nn) in new[] { (s + u, s - u, s), (-s + u, -s - u, -s), (s + u, -s + u, u), (s - u, -s - u, -u) }) Quad(a + x, b + x, b + y, a + y, nn.normalized, cx, cy); }
            Vector3 L0 = new(-1500, 17, -1250), L1 = new(-1180, 17, 900); Vector3 On(float t) => Vector3.Lerp(L0, L1, t) + Vector3.left * Mathf.Sin(t * Mathf.PI) * 170; for (int i = 0; i < 44; i++) { Vector3 a = On(i / 44f), b = On((i + 1) / 44f); Box(a, b, 32, 2.6f, 0, 6); if (Mathf.Abs(i - 16) > 3 && Mathf.Abs(i - 28) > 3) Box(new Vector3(a.x, -3, a.z), a, 7, 4, 0, 6); }
            foreach (float t in new[] { 16 / 44f, 28 / 44f }) { Vector3 c = On(t), d = (On(t + .01f) - c).normalized, s = Vector3.Cross(Vector3.up, d), top = c + Vector3.up * 108; foreach (int q in new[] { -1, 1 }) { Box(new Vector3(c.x, -3, c.z) + s * (q * 27), c + s * (q * 19), 7, 7, 5, 6); Box(c + s * (q * 19), top + s * (q * 3), 6, 6, 5, 6); for (int k = 1; k < 11; k++) foreach (int e in new[] { -1, 1 }) { var foot = On(t + e * k * .0068f) + s * (q * 13); var head = Vector3.Lerp(c, top, .42f + k * .052f) + s * (q * (19 - 16 * (.42f + k * .052f))); Box(foot, head, .55f, .55f, 5, 6); } } }
            part.v = v.ToArray(); part.n = n.ToArray(); part.uv = uv.ToArray(); part.t = ts.ToArray(); var bag = new MeshBag(); for (int t = 0; t < part.t.Length / 3; t++) bag.AddTri(part, t, "a", Vector3.zero);
            data.skyline = Save(bag.Build("Skyline", true)); Debug.Log($"skyline: {made} buildings, {Tris(data.skyline)} tris");
        }

        /// <summary>The sea: rings that follow the sea wall close by and open into a circle at the horizon.</summary>
        static void Sea()
        {
            const float SeaY = -1.4f, Far = 5200; float[] off = { .5f, 3, 5.5f, 8, 11, 14.5f, 19, 24, 30, 38, 48, 60, 75, 95, 120, 155, 200, 270, 380, 560, 850, 1400, 2400, Far }; var pts = new List<Vector2>(); int n = Region.Length; for (int i = 0; i < n; i++) { Vector2 a = Region[i], b = Region[(i + 1) % n]; int k = Mathf.CeilToInt((b - a).magnitude / 6); for (int q = 0; q < k; q++) pts.Add(Vector2.Lerp(a, b, q / (float)k)); }
            int N = pts.Count; var nrm = new Vector2[N]; for (int i = 0; i < N; i++) { var d = Vector2.zero; for (int k = 1; k < 7; k++) d += pts[(i + k) % N] - pts[(i - k + N) % N]; var o = new Vector2(d.y, -d.x).normalized; if (WorldData.Inside(Region, pts[i] + o * 3)) o = -o; nrm[i] = o; }
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); for (int r = 0; r < off.Length; r++) for (int i = 0; i <= N; i++) { int q = i % N; Vector2 near = pts[q] + nrm[q] * Mathf.Min(off[r], 40), ray = (pts[q] - Mid).normalized, p = off[r] <= 40 ? near : near + ray * (off[r] - 40); v.Add(p.X0Z(SeaY)); uv.Add(new Vector2(off[r], i * 6)); }
            for (int r = 0; r + 1 < off.Length; r++) for (int i = 0; i < N; i++) { int a = r * (N + 1) + i, b = a + 1, c = a + N + 1, d = c + 1; bool up = Vector3.Cross(v[c] - v[a], v[b] - v[a]).y > 0; t.AddRange(up ? new[] { a, c, b, b, c, d } : new[] { a, b, c, b, d, c }); }
            var m = new Mesh { name = "Sea", indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); data.sea = Save(m); data.seaMat = mats["Sea"]; Debug.Log($"sea: {t.Count / 3} tris");
        }

        /// <summary>Drops and splashes: three random numbers per quad, everything else happens in the shader.</summary>
        static void RainMesh()
        {
            var r = new System.Random(6); float R() => (float)r.NextDouble(); var v = new List<Vector3>(); var uv = new List<Vector4>(); var t = new List<int>(); for (int i = 0; i < 6200; i++) { var p = new Vector3(R(), R(), R()); float k = i < 4200 ? 0 : 1, q = R(); int a = v.Count; foreach (var (x, y) in new[] { (0, 0), (1, 0), (1, 1), (0, 1) }) { v.Add(p); uv.Add(new Vector4(x, y, k, q)); } t.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 }); }
            var m = new Mesh { name = "Rain", indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); data.rainMesh = Save(m);
        }

        // ---------------------------------------------------------------- places
        static void Pois()
        {
            var list = new List<Poi>(); var r = new System.Random(8);
            (Vector3 stop, string road) Stop(Vector3 q)
            {
                float best = 1e9f; Vector3 s = q; string nm = ""; float named = 1e9f; var p = q.XZ();
                foreach (var e in data.edges)
                {
                    if (e.foot || e.width < 3.5f || !data.nodes[e.a].main) continue; var a = data.nodes[e.a].p; var d = data.nodes[e.b].p - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude); var c = a + d * t; float m = (c - p).magnitude;
                    if (EdgeDistance(c) < 14) continue;
                    if (m < best) { best = m; s = c.X0Z(.05f); }
                    if (m < named && data.roadNames[e.name] != "") { named = m; nm = data.roadNames[e.name]; }
                }
                return (s, nm);
            }
            bool Far(Vector3 p, float d) => list.All(q => (q.stop - p).magnitude > d);
            void Add(string name, PoiKind k, Vector3 pos) { var (s, road) = Stop(pos); list.Add(new Poi { name = name, kind = k, pos = pos, stop = s, area = data.DistrictAt(pos.XZ()).name }); }
            IEnumerable<WorldItem> Of(string n) { int k = data.KitIndex(n); return data.items.Where(i => i.asset == k); }
            string[] temples = { "Hanuman Mandir", "Ganesh Mandir", "Shiv Mandir", "Durga Mandir", "Ram Mandir" }, mosques = { "Noor Masjid", "Jama Masjid", "Green Masjid" }; int ti = 0, mi = 0;
            foreach (var m in Of("Mosque")) if (mi < mosques.Length) Add(mosques[mi++], PoiKind.Mosque, m.pos);
            foreach (var m in Of("Temple").OrderBy(_ => r.Next())) if (ti < temples.Length && Far(Stop(m.pos).stop, 150)) Add(temples[ti++], PoiKind.Temple, m.pos);
            Vector3 Front(string id) { var p = plots[id]; return p.at.X0Z() + Quaternion.Euler(0, Turn(p.yaw), 0) * Vector3.back * (p.d / 2 + .6f); } Add("Baba's Tapri", PoiKind.Food, Front("Tapri")); Add("Raju's Garage", PoiKind.Garage, Front("Garage"));
            Add("Matkewadi Potters", PoiKind.Workshop, Of("Kiln").First().pos);
            var shops = data.items.Where(i => data.kitNames[i.asset].StartsWith("Shop_")).OrderBy(_ => r.Next()).ToList();
            (string, PoiKind)[] biz = { ("Ghee Town Leather Works", PoiKind.Workshop), ("Vada Pav Centre", PoiKind.Food), ("Papad Collective", PoiKind.Workshop), ("Recycling Yard", PoiKind.Workshop), ("A-1 Tailors", PoiKind.Workshop), ("Embroidery House", PoiKind.Workshop), ("Biryani House", PoiKind.Food), ("Soap Works", PoiKind.Workshop) };
            foreach (var (n, k) in biz)
            {
                float need = 170; bool done = false;
                while (!done && need > 40) { foreach (var s in shops) { var st = Stop(s.pos).stop; if ((st - s.pos).magnitude < 12 && Far(st, need) && (k != PoiKind.Garage || (st.XZ() - new Vector2(60, 60)).magnitude < 260)) { Add(n, k, s.pos); done = true; break; } } need -= 20; }
            }
            Add("Maamu Naka Thana", PoiKind.Police, data.station.At("Gate")); Add("Bhangaar & Sons", PoiKind.Arms, data.arms.At("Gate")); Add("Ghee Town General Hospital", PoiKind.Hospital, data.hospital.At("Gate")); Add("Dabba Junction Station", PoiKind.Rail, data.rail.At("GateA")); data.pois = list.ToArray(); Debug.Log("pois: " + string.Join("; ", list.Select(p => $"{p.name} ({p.area}) {p.stop.x:0},{p.stop.z:0}")));
        }

        // ---------------------------------------------------------------- top-down map for the minimap
        static void MapTexture()
        {
            const int N = 4096; data.mapCentre = new Vector2(52, -72); data.mapSize = 1520; float px = data.mapSize / N; var c = new Color32[N * N]; Vector2 o = data.mapCentre - Vector2.one * data.mapSize / 2;
            Color32 outside = new(22, 44, 60, 255), ground = new(52, 56, 63, 255), house = new(74, 79, 88, 255), big = new(94, 100, 112, 255), minor = new(150, 152, 156, 255), road = new(205, 206, 208, 255), major = new(238, 214, 150, 255), foot = new(104, 108, 116, 255);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) c[y * N + x] = WorldData.Inside(Region, o + new Vector2(x + .5f, y + .5f) * px) ? ground : outside;
            void Fill(Func<Vector2, bool> inside, Vector2 lo, Vector2 hi, Color32 k) { int x0 = Mathf.Max(0, (int)((lo.x - o.x) / px)), x1 = Mathf.Min(N - 1, (int)((hi.x - o.x) / px) + 1), y0 = Mathf.Max(0, (int)((lo.y - o.y) / px)), y1 = Mathf.Min(N - 1, (int)((hi.y - o.y) / px) + 1); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (inside(o + new Vector2(x + .5f, y + .5f) * px)) c[y * N + x] = k; }
            foreach (var it in data.items)
            {
                var n = data.kitNames[it.asset]; if (!n.StartsWith("Home_") && !n.StartsWith("Shop_") && !n.StartsWith("TankHouse") && n != "MyHome") continue; var ctr = it.pos.XZ(); float w = n[0] == 'T' || n[0] == 'M' ? data.kit[it.asset].bounds.extents.x : int.Parse(n.Substring(5, 2)) / 20f, d = n[0] == 'S' ? 3 : n[0] == 'M' ? data.kit[it.asset].bounds.extents.z : 2.8f, a = -it.yaw * Mathf.Deg2Rad; var X = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Fill(p => { p -= ctr; return Mathf.Abs(Vector2.Dot(p, X)) < w && Mathf.Abs(-p.x * X.y + p.y * X.x) < d; }, ctr - Vector2.one * 4, ctr + Vector2.one * 4, house);
            }
            foreach (var it in data.items) if (data.kitNames[it.asset].StartsWith("Hut") || data.kitNames[it.asset].StartsWith("Slum")) { var bb = data.kit[it.asset].bounds; var iq = Quaternion.Inverse(Quaternion.Euler(0, it.yaw, 0)); Fill(p => { var l = iq * (p.X0Z() - it.pos); return l.x > bb.min.x && l.x < bb.max.x && l.z > bb.min.z && l.z < bb.max.z; }, it.pos.XZ() - Vector2.one * 8, it.pos.XZ() + Vector2.one * 8, house); }
            foreach (var st in new[] { data.station, data.arms, data.hospital, data.rail }) { var iq = Quaternion.Inverse(st.Rot); var b = st.mesh.bounds; Fill(p => { var l = iq * (p.X0Z() - st.pos); return l.x > b.min.x && l.x < b.max.x && l.z > b.min.z && l.z < b.max.z; }, st.pos.XZ() - Vector2.one * 58, st.pos.XZ() + Vector2.one * 58, big); }
            foreach (var cell in data.cells) if (cell.near)
                {   // roofs of the mapped buildings
                    var v = cell.near.vertices; var t = cell.near.triangles; var nn = cell.near.normals;
                    for (int i = 0; i < t.Length; i += 3) { Vector3 A = v[t[i]], B = v[t[i + 1]], C = v[t[i + 2]]; if (A.y < 2.4f || nn[t[i]].y < .9f) continue; Vector2 a = A.XZ(), b = B.XZ(), d = C.XZ(); float ar = Vector3.Cross(B - A, C - A).magnitude; if (ar < 3) continue; float S(Vector2 p, Vector2 q, Vector2 s) => (p.x - s.x) * (q.y - s.y) - (q.x - s.x) * (p.y - s.y); Fill(p => { float x = S(p, a, b), y = S(p, b, d), z = S(p, d, a); return !((x < 0 || y < 0 || z < 0) && (x > 0 || y > 0 || z > 0)); }, Vector2.Min(a, Vector2.Min(b, d)), Vector2.Max(a, Vector2.Max(b, d)), big); }
                }
            foreach (var e in data.edges.OrderBy(e => e.foot ? 0 : e.width))
            {
                var a = data.nodes[e.a].p; var b = data.nodes[e.b].p; var d = b - a; float h = Mathf.Max(e.width / 2, e.foot ? .8f : 1.6f), L = d.sqrMagnitude; Fill(p => (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / L)).sqrMagnitude < h * h, Vector2.Min(a, b) - Vector2.one * h, Vector2.Max(a, b) + Vector2.one * h, e.foot ? foot : e.width >= WorldData.Wide ? major : e.width > 4.5f ? road : minor);
            }
            for (int i = 0; i + 1 < data.railPath.Length; i++) { Vector2 a = data.railPath[i], b = data.railPath[i + 1], d = b - a; float L = d.sqrMagnitude; int k = i; Fill(p => (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / L)).sqrMagnitude < 2.6f * 2.6f, Vector2.Min(a, b) - Vector2.one * 3, Vector2.Max(a, b) + Vector2.one * 3, k / 2 % 2 == 0 ? new Color32(214, 92, 70, 255) : new Color32(92, 44, 40, 255)); }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.SetPixels32(c); data.map = SavePng(tex, Out + "/Textures/map.png", false);
        }

        // ---------------------------------------------------------------- scene
        static void BuildScene(List<Mesh> cols)
        {
            var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("Game"); var gm = game.AddComponent<Game>(); gm.world = data;
            var col = new GameObject("Collision"); foreach (var m in cols) { var g = new GameObject(m.name) { isStatic = true }; g.transform.parent = col.transform; g.AddComponent<MeshCollider>().sharedMesh = m; }
            var fl = new GameObject("GroundPlane"); fl.transform.parent = col.transform; var bc = fl.AddComponent<BoxCollider>(); bc.size = new Vector3(3000, 2, 3000); bc.center = new Vector3(50, -1, -70);
            var ed = new GameObject("DistrictEdge"); ed.transform.parent = col.transform;
            for (int i = 0; i < Region.Length; i++) { var a = Region[i]; var b = Region[(i + 1) % Region.Length]; var g = new GameObject("Edge" + i); g.transform.parent = ed.transform; var m = (a + b) / 2; g.transform.position = m.X0Z(15); var d = b - a; g.transform.rotation = Quaternion.LookRotation(d.X0Z()); g.AddComponent<BoxCollider>().size = new Vector3(1, 30, d.magnitude + 1); }
            GameObject Room(string name, HomeData h, Vector3 at) { var room = new GameObject(name) { isStatic = true }; room.transform.position = new Vector3(at.x, WorldData.RoomY, at.z); room.AddComponent<MeshFilter>().sharedMesh = h.mesh; room.AddComponent<MeshRenderer>().sharedMaterials = h.mats; room.AddComponent<MeshCollider>().sharedMesh = h.mesh; return room; }
            gm.room = Room("HomeInside", data.home, data.home.pos); data.shop.pos = data.arms.pos; data.shop.door = data.arms.At("Gate"); data.shop.facing = data.arms.Rot * Vector3.forward; gm.shopRoom = Room("ShopInside", data.shop, data.shop.pos);
            foreach (var st in new[] { data.station, data.arms, data.hospital, data.rail })
            {
                var g = new GameObject(st.name) { isStatic = true }; g.transform.SetPositionAndRotation(st.pos, st.Rot); g.AddComponent<MeshCollider>().sharedMesh = st.mesh; Renderer R(string n, Mesh m, Material[] mt) { var q = new GameObject(n) { isStatic = true }; q.transform.SetParent(g.transform, false); q.AddComponent<MeshFilter>().sharedMesh = m; var r = q.AddComponent<MeshRenderer>(); r.sharedMaterials = mt; return r; }
                var lg = g.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(.16f, new[] { R("Near", st.mesh, st.mats) }), new LOD(.004f, new[] { R("Far", st.low, st.lowMats) }) }); lg.RecalculateBounds();
            }
            GameObject Vis(string n, Mesh m, Material mt) { var g = new GameObject(n); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mt; r.shadowCastingMode = ShadowCastingMode.Off; return g; }
            Vis("Skyline", data.skyline, data.atlas);
            Vis("Sea", data.sea, data.seaMat);
            var sun = new GameObject("Sun"); var l = sun.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; l.shadows = LightShadows.Soft; l.color = new Color(1, .93f, .82f); sun.transform.rotation = Quaternion.Euler(48, -35, 0); RenderSettings.sun = l; RenderSettings.skybox = data.sky;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0012f; RenderSettings.fogColor = new Color(.78f, .74f, .68f); RenderSettings.ambientMode = AmbientMode.Trilight;
            EditorSceneManager.SaveScene(sc, ScenePath); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
