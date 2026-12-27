using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GheeTown.EditorTools
{
    /// <summary>Builds the shop boards, posters, billboards and street plates that Map/posters.py placed. A name is P_file_mode+variant, D_district or B_sign_mode; every mesh is one metre wide and its scale in the world is the width, so a picture can never be stretched.</summary>
    public static class PosterBaker
    {
        const string Root = "Assets/Textures/Environment/", Posters = Root + "GheeTownPosters", Signs = Root + "Signs";
        // how each picture is made: smoothness is 1 - roughness
        static readonly string[] Flex = { "ghapla_electronics", "sharma_xerox_cyber", "djp_dhol_janata_party" }, Metal = { "raju_denting_painting", "baba_cutting_chai", "sheru_tyre_puncture", "chacha_paan_palace", "jugaad_medical", "laxmi_kirana_store", "dedh_shana_auto_parts", "raapchik_juice_centre", "kadak_thunder_soda_billboard", "no_parking_municipal_sign", "rail_phatak", "toll", "detour", "districts" };
        static readonly string[] Large = { "kadak_thunder_soda_billboard", "toll", "districts" };
        static readonly Dictionary<string, (Material flat, Material lamp, float aspect)> art = new();

        class Bag
        {
            public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector2> uv = new(); public readonly List<Material> mats = new(); readonly List<List<int>> t = new();
            List<int> Sub(Material m) { int i = mats.IndexOf(m); if (i < 0) { i = mats.Count; mats.Add(m); t.Add(new()); } return t[i]; }
            /// <summary>A picture whose right side, seen from the front, points along r. u0..v1 is the part of the texture.</summary>
            public void Face(Vector3 c, Vector3 r, Vector3 up, float w, float h, Material m, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1)
            {
                var l = Sub(m); int k = v.Count; var nn = -Vector3.Cross(r, up).normalized; if (Vector3.Dot(nn, Vector3.Cross(up, r)) < 0) nn = -nn; foreach (var (x, y) in new[] { (-.5f, -.5f), (-.5f, .5f), (.5f, .5f), (.5f, -.5f) }) { v.Add(c + r * (x * w) + up * (y * h)); n.Add(nn); uv.Add(new Vector2(Mathf.Lerp(u0, u1, x + .5f), Mathf.Lerp(v0, v1, y + .5f))); }
                l.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            public void Box(Vector3 c, Vector3 s, Material m, Quaternion? q = null)
            {
                var l = Sub(m); var R = q ?? Quaternion.identity; var h = s / 2; Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
                for (int a = 0; a < 3; a++) foreach (int e in new[] { -1, 1 }) { Vector3 nn = ax[a] * e, u = ax[(a + 1) % 3], w = ax[(a + 2) % 3]; int k = v.Count; foreach (var (i, j) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { v.Add(c + R * Vector3.Scale(nn + u * i + w * j, h)); n.Add(R * nn); uv.Add(Vector2.one * .5f); } l.AddRange(e > 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
            }
            public Mesh Build(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = t.Count; for (int i = 0; i < t.Count; i++) m.SetTriangles(t[i], i); m.RecalculateBounds(); return WorldBaker.Save(m); }
        }

        static void Load()
        {
            art.Clear(); foreach (var f in Directory.GetFiles(Posters, "*.png", SearchOption.AllDirectories).Concat(Directory.GetFiles(Signs, "*.png")))
            {
                string p = f.Replace('\\', '/'), id = Path.GetFileNameWithoutExtension(p); int max = Large.Contains(id) ? 2048 : 1024; var ti = (TextureImporter)AssetImporter.GetAtPath(p); if (ti == null) { AssetDatabase.ImportAsset(p); ti = (TextureImporter)AssetImporter.GetAtPath(p); }
                if (ti.maxTextureSize != max || ti.wrapMode != TextureWrapMode.Clamp || ti.anisoLevel != 8 || ti.npotScale != TextureImporterNPOTScale.None) { ti.maxTextureSize = max; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8; ti.mipmapEnabled = true; ti.npotScale = TextureImporterNPOTScale.None; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p); ti.GetSourceTextureWidthAndHeight(out int w, out int h); bool metal = Metal.Contains(id), flex = Flex.Contains(id); float me = metal ? .2f : 0, sm = metal ? .38f : flex ? .27f : .1f;
                art[id] = (WorldBaker.Lit("Poster_" + id, Color.white, me, sm, t), WorldBaker.Lit("Board_" + id, Color.white, me, sm, t, null, false, null, 4), (float)h / w);
            }
        }

        /// <summary>Adds a kit entry for every poster, board and plate that the map uses.</summary>
        public static void Kit(IEnumerable<string> used, List<string> names, List<Mesh> meshes, List<KitLook> looks)
        {
            Load(); var steel = WorldBaker.Lit("BoardSteel", new Color(.13f, .135f, .14f), .3f, .35f); var back = WorldBaker.Lit("BoardBack", new Color(.36f, .35f, .33f), .1f, .25f); var pole = WorldBaker.Lit("BoardPole", new Color(.42f, .43f, .44f), .5f, .4f); int made = 0;
            foreach (var n in used.Distinct().OrderBy(x => x))
            {
                var b = new Bag(); Vector3 R = Vector3.right, U = Vector3.up; float swap = 0; Material pic = null; float H = 1; bool lampless = false;
                if (n.StartsWith("D_"))
                {   // a district's name plate on its own pole, readable from both sides
                    int i = int.Parse(n[2..]); pic = art["districts"].lamp; const float w = 1.15f, h = .46f, y = 2.5f; float u0 = i % 4 / 4f, v1 = 1 - i / 4 / 10f; b.Box(new Vector3(0, 1.4f, 0), new Vector3(.06f, 2.8f, .06f), pole); b.Box(new Vector3(0, y, 0), new Vector3(w + .04f, h + .04f, .05f), steel);
                    b.Face(new Vector3(0, y, -.032f), R, U, w, h, pic, u0, v1 - .1f, u0 + .25f, v1); b.Face(new Vector3(0, y, .032f), -R, U, w, h, pic, u0, v1 - .1f, u0 + .25f, v1); H = h;
                }
                else
                {
                    int cut = n.LastIndexOf('_'); string id = n[2..cut], mode = n[(cut + 1)..].TrimEnd('0', '1', '2'); int v = char.IsDigit(n[^1]) ? n[^1] - '0' : 0; if (id == "phatak") id = "rail_phatak"; if (!art.TryGetValue(id, out var a)) throw new Exception("no picture for " + n); float h = a.aspect; H = h; pic = a.lamp;
                    var tilt = Quaternion.Euler(0, 0, new[] { 1.4f, -2.2f, 2.8f }[v]);
                    void Frame(Vector3 c, float t, float z) { foreach (int s in new[] { -1, 1 }) { b.Box(c + new Vector3(s * (.5f + t / 2), 0, z), new Vector3(t, h + 2 * t, t * 1.6f), steel); b.Box(c + new Vector3(0, s * (h / 2 + t / 2), z), new Vector3(1 + 2 * t, t, t * 1.6f), steel); } }
                    if (n.StartsWith("B_") && mode == "flat") mode = "sign";
                    switch (mode)
                    {
                        case "flat": pic = a.flat; lampless = true; b.Face(Vector3.zero, tilt * R, tilt * U, 1, h, pic); break;
                        case "sign": b.Box(new Vector3(0, 0, .012f), new Vector3(1, h, .02f), back); b.Face(new Vector3(0, 0, -.001f), R, U, 1, h, pic); break;
                        case "board": b.Box(new Vector3(0, 0, .016f), new Vector3(1, h, .028f), back); b.Face(new Vector3(0, 0, -.001f), R, U, 1, h, pic); Frame(Vector3.zero, .012f, .004f); break;
                        case "blade": b.Box(Vector3.zero, new Vector3(.05f, h, 1), back); b.Face(new Vector3(.027f, 0, 0), Vector3.forward, U, 1, h, pic); b.Face(new Vector3(-.027f, 0, 0), Vector3.back, U, 1, h, pic); foreach (int s in new[] { -1, 1 }) { b.Box(new Vector3(0, s * (h / 2 + .015f), 0), new Vector3(.07f, .03f, 1.06f), steel); b.Box(new Vector3(0, s * h * .32f, .56f), new Vector3(.03f, .03f, .16f), steel); } break;
                        case "post":
                            {   // real sizes, divided by the width the map gives this kind of board
                                float w = id == "no_parking_municipal_sign" ? .5f : id == "rail_phatak" ? 1.7f : .72f, y = (id == "rail_phatak" ? 2.6f : id == "no_parking_municipal_sign" ? 2.05f : 1.35f) / w, p = .055f / w; b.Box(new Vector3(0, y / 2, p * .9f), new Vector3(p, y + h * .4f, p), pole); b.Box(new Vector3(0, y, p * .3f), new Vector3(1.02f, h + .02f, .03f), steel); b.Face(new Vector3(0, y, p * .3f - .017f), R, U, 1, h, pic);
                                if (w > .6f) b.Face(new Vector3(0, y, p * 1.45f + .004f), -R, U, 1, h, pic); if (w > 1) b.Box(new Vector3(0, y / 2, p * 1.6f), new Vector3(p * 1.4f, y, p * 1.4f), pole); break;
                            }
                        case "gantry":
                            {   // a hoarding on two steel legs
                                const float w = 6.2f; float bot = 4.6f / w, y = bot + h / 2, leg = .3f / w; swap = 0; foreach (int s in new[] { -1, 1 }) { b.Box(new Vector3(s * .3f, (bot + h) / 2, .025f), new Vector3(leg, bot + h, leg), steel); b.Box(new Vector3(s * .3f, bot * .62f, .09f), new Vector3(leg * .5f, bot * 1.25f, leg * .5f), steel, Quaternion.Euler(7, 0, 0)); }
                                for (int i = 0; i < 4; i++) b.Box(new Vector3(0, bot + h * (i + .5f) / 4, .012f), new Vector3(1, .016f, .02f), steel); b.Box(new Vector3(0, y, .002f), new Vector3(1.01f, h + .01f, .008f), back); b.Face(new Vector3(0, y, -.004f), R, U, 1, h, pic); b.Box(new Vector3(0, bot - .012f, -.03f), new Vector3(1.02f, .008f, .07f), steel); for (int i = -1; i < 2; i++) b.Box(new Vector3(i * .32f, bot - .002f, -.062f), new Vector3(.035f, .018f, .016f), back); break;
                            }
                        case "roof":
                            {
                                float bot = .2f, y = bot + h / 2; for (int i = -2; i < 3; i++) { b.Box(new Vector3(i * .22f, (bot + h) / 2, .02f), new Vector3(.016f, bot + h, .016f), steel); b.Box(new Vector3(i * .22f, (bot + h) * .42f, .12f), new Vector3(.012f, (bot + h) * .92f, .012f), steel, Quaternion.Euler(-26, 0, 0)); }
                                b.Box(new Vector3(0, y, .004f), new Vector3(1.01f, h + .01f, .01f), back); b.Face(new Vector3(0, y, -.003f), R, U, 1, h, pic); break;
                            }
                        default: throw new Exception("unknown board " + n);
                    }
                }
                names.Add(n); meshes.Add(b.Build("Kit_" + n)); looks.Add(new KitLook { mats = b.mats.ToArray(), swap = swap }); made++;
            }
            Debug.Log($"posters: {art.Count} pictures, {made} boards and papers");
        }
    }
}
