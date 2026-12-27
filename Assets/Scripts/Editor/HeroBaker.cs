using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GheeTown.EditorTools
{
    /// <summary>Makes Unity assets of HeroData/ (see Tools/hero_body.py): the player's body, the backpack and the parachute.</summary>
    public static class HeroBaker
    {
#pragma warning disable 0649
        [Serializable] class Head { public float[] joints; public int verts, width; public string[] subs; public int[] counts; }
#pragma warning restore 0649
        const string Dir = "Assets/Hero", Src = "HeroData";

        [MenuItem("Ghee Town/Rebuild Player")]
        public static void Bake()
        {
            Directory.CreateDirectory(Dir + "/Textures"); AssetDatabase.DeleteAsset(Dir + "/HeroMeshes.asset"); AssetDatabase.CreateAsset(new Mesh { name = "root" }, Dir + "/HeroMeshes.asset"); var d = ScriptableObject.CreateInstance<HeroData>();
            d.body = Load("Hero", out d.mats, out d.joints); d.bag = Load("Backpack", out d.bagMats, out _); d.canopy = Load("Parachute", out d.canopyMats, out _); AssetDatabase.DeleteAsset("Assets/Resources/Hero.asset"); AssetDatabase.CreateAsset(d, "Assets/Resources/Hero.asset"); AssetDatabase.SaveAssets(); Debug.Log($"HERO OK: {d.body.vertexCount} corners, {d.joints.Length} bones, bag {d.bag.vertexCount}, parachute {d.canopy.vertexCount}");
        }

        static Mesh Load(string name, out Material[] mats, out Vector3[] joints)
        {
            var raw = File.ReadAllBytes($"{Src}/{name}.bin"); int n = BitConverter.ToInt32(raw, 0); var h = JsonUtility.FromJson<Head>(System.Text.Encoding.UTF8.GetString(raw, 4, n)); int at = 4 + n, N = h.verts, W = h.width; var f = new float[N * W]; Buffer.BlockCopy(raw, at, f, 0, f.Length * 4); at += f.Length * 4;
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.vertices = Enumerable.Range(0, N).Select(i => new Vector3(f[i * W], f[i * W + 1], f[i * W + 2])).ToArray(); m.normals = Enumerable.Range(0, N).Select(i => new Vector3(f[i * W + 3], f[i * W + 4], f[i * W + 5])).ToArray(); m.uv = Enumerable.Range(0, N).Select(i => new Vector2(f[i * W + 6], f[i * W + 7])).ToArray();
            joints = null; if (W > 8)
            {
                joints = Enumerable.Range(0, h.joints.Length / 3).Select(i => new Vector3(h.joints[i * 3], h.joints[i * 3 + 1], h.joints[i * 3 + 2])).ToArray(); m.bindposes = joints.Select(j => Matrix4x4.Translate(-j)).ToArray();
                m.boneWeights = Enumerable.Range(0, N).Select(i => { int k = i * W + 8; return new BoneWeight { weight0 = f[k], weight1 = f[k + 1], weight2 = f[k + 2], weight3 = f[k + 3], boneIndex0 = (int)f[k + 4], boneIndex1 = (int)f[k + 5], boneIndex2 = (int)f[k + 6], boneIndex3 = (int)f[k + 7] }; }).ToArray();
            }
            m.subMeshCount = h.subs.Length; for (int s = 0; s < h.subs.Length; s++) { var t = new int[h.counts[s]]; Buffer.BlockCopy(raw, at, t, 0, t.Length * 4); at += t.Length * 4; m.SetTriangles(t, s); }
            m.RecalculateTangents(); m.RecalculateBounds(); m.Optimize(); AssetDatabase.AddObjectToAsset(m, Dir + "/HeroMeshes.asset"); mats = h.subs.Select(s => Mat(name, s)).ToArray(); return m;
        }

        static Material Mat(string name, string sub)
        {
            var tex = Picture($"{name}_{sub}", false); var nrm = Picture($"{name}_{sub}_n", true); var (metal, smooth) = (name, sub) switch { ("Hero", "Skin") => (0f, .36f), ("Hero", "Hair") => (0f, .34f), ("Hero", _) => (0f, .16f), ("Parachute", _) => (0f, .26f), (_, "Frame" or "Bolt" or "Buckle") => (.35f, .42f), _ => (0f, .2f) };
            var m = WorldBaker.Lit($"Hero_{name}_{sub}", sub == "Line" ? new Color(.10f, .10f, .11f) : Color.white, metal, smooth, tex, null, sub is "Hair" or "Line" || name == "Parachute", null, 3); if (nrm) { m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1); m.EnableKeyword("_NORMALMAP"); }
            if (sub == "Hair") { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .2f); m.SetFloat("_AlphaToMask", 1); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450; } EditorUtility.SetDirty(m); return m;
        }

        static Texture2D Picture(string n, bool normal)
        {
            string from = $"{Src}/{n}.png", to = $"{Dir}/Textures/{n}.png"; if (!File.Exists(from)) return null; if (!File.Exists(to) || File.GetLastWriteTimeUtc(from) > File.GetLastWriteTimeUtc(to)) { File.Copy(from, to, true); File.SetLastWriteTimeUtc(to, DateTime.UtcNow); } AssetDatabase.ImportAsset(to); var ti = (TextureImporter)AssetImporter.GetAtPath(to); bool alpha = n.EndsWith("Hair");
            var kind = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; if (ti.textureType != kind || ti.anisoLevel != 6) { ti.textureType = kind; ti.maxTextureSize = 2048; ti.anisoLevel = 6; ti.mipmapEnabled = true; ti.alphaIsTransparency = alpha; ti.mipMapsPreserveCoverage = alpha; ti.alphaTestReferenceValue = .3f; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); } return AssetDatabase.LoadAssetAtPath<Texture2D>(to);
        }
    }
}
