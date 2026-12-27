using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace GheeTown.EditorTools
{
    /// <summary>Small glTF 2.0 reader for the files that Map/export.py and build_car.py write.
    /// Converts to Unity space: x = east, y = up, z = north (mirrors glTF z and flips winding).</summary>
    public class GltfMini
    {
#pragma warning disable 0649
        [Serializable] class Root { public Node[] nodes; public MeshDef[] meshes; public Accessor[] accessors; public View[] bufferViews; public Buf[] buffers; public Mat[] materials; }
        [Serializable] public class Node { public string name; public int mesh = -1; public float[] translation; public float[] rotation; public float[] scale; public int[] children; }
        [Serializable] class MeshDef { public string name; public Prim[] primitives; }
        [Serializable] class Prim { public Attr attributes; public int indices = -1; public int material = -1; }
        [Serializable] class Attr { public int POSITION = -1; public int NORMAL = -1; public int TEXCOORD_0 = -1; }
        [Serializable] class Accessor { public int bufferView; public int byteOffset; public int componentType; public int count; public string type; }
        [Serializable] class View { public int byteOffset; public int byteLength; public int byteStride; }
        [Serializable] class Buf { public string uri; public int byteLength; }
        [Serializable] public class Mat { public string name; public Pbr pbrMetallicRoughness; public float[] emissiveFactor; }
        [Serializable] public class Pbr { public float[] baseColorFactor; public float metallicFactor = 1; public float roughnessFactor = 1; }
#pragma warning restore 0649

        public class Part
        {
            public string node, material;
            public Vector3[] v; public Vector3[] n; public Vector2[] uv; public int[] t;
        }

        Root root; byte[] bin;
        public Mat[] Materials => root.materials;
        public Node[] Nodes => root.nodes;

        public static GltfMini Load(string path)
        {
            var g = new GltfMini(); string json;
            if (path.EndsWith(".glb"))
            {
                var b = File.ReadAllBytes(path);
                int jl = BitConverter.ToInt32(b, 12); json = Encoding.UTF8.GetString(b, 20, jl);
                if (b.Length < 28 + jl) { g.bin = new byte[0]; g.root = JsonUtility.FromJson<Root>(json); return g; }   // a tile with nothing in it
                int bl = BitConverter.ToInt32(b, 20 + jl); g.bin = new byte[bl]; Buffer.BlockCopy(b, 28 + jl, g.bin, 0, bl);
            }
            else json = File.ReadAllText(path);
            g.root = JsonUtility.FromJson<Root>(json);
            if (g.bin == null) g.bin = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(path), Uri.UnescapeDataString(g.root.buffers[0].uri)));
            return g;
        }

        float[] Floats(int acc, int comps)
        {
            var a = root.accessors[acc]; var w = root.bufferViews[a.bufferView];
            int stride = w.byteStride > 0 ? w.byteStride : comps * 4, o = w.byteOffset + a.byteOffset;
            var r = new float[a.count * comps];
            if (stride == comps * 4) Buffer.BlockCopy(bin, o, r, 0, r.Length * 4);
            else for (int i = 0; i < a.count; i++) Buffer.BlockCopy(bin, o + i * stride, r, i * comps * 4, comps * 4);
            return r;
        }

        int[] Ints(int acc)
        {
            var a = root.accessors[acc]; int o = root.bufferViews[a.bufferView].byteOffset + a.byteOffset; var r = new int[a.count];
            for (int i = 0; i < a.count; i++)
                r[i] = a.componentType == 5125 ? BitConverter.ToInt32(bin, o + i * 4) : a.componentType == 5123 ? BitConverter.ToUInt16(bin, o + i * 2) : bin[o + i];
            return r;
        }

        static Matrix4x4 Local(Node n)
        {
            var t = n.translation != null && n.translation.Length == 3 ? new Vector3(n.translation[0], n.translation[1], n.translation[2]) : Vector3.zero;
            var q = n.rotation != null && n.rotation.Length == 4 ? new Quaternion(n.rotation[0], n.rotation[1], n.rotation[2], n.rotation[3]) : Quaternion.identity;
            var s = n.scale != null && n.scale.Length == 3 ? new Vector3(n.scale[0], n.scale[1], n.scale[2]) : Vector3.one;
            return Matrix4x4.TRS(t, q, s);
        }

        /// <summary>World matrix of every node, still in glTF space.</summary>
        public Matrix4x4[] WorldMatrices(out int[] parent)
        {
            int c = root.nodes.Length; parent = new int[c]; for (int i = 0; i < c; i++) parent[i] = -1;
            for (int i = 0; i < c; i++) if (root.nodes[i].children != null) foreach (var k in root.nodes[i].children) parent[k] = i;
            var m = new Matrix4x4[c];
            for (int i = 0; i < c; i++) { m[i] = Local(root.nodes[i]); for (int p = parent[i]; p >= 0; p = parent[p]) m[i] = Local(root.nodes[p]) * m[i]; }
            return m;
        }

        /// <summary>All primitives of the nodes that pass the filter, in world space, converted to Unity axes.</summary>
        public List<Part> Parts(Func<string, bool> filter)
        {
            var list = new List<Part>(); var W = WorldMatrices(out _);
            for (int i = 0; i < root.nodes.Length; i++)
            {
                var nd = root.nodes[i];
                if (nd.mesh < 0 || root.meshes == null || nd.mesh >= root.meshes.Length || !filter(nd.name)) continue;
                var md = root.meshes[nd.mesh]; if (md.primitives == null) continue;
                foreach (var p in md.primitives)
                {
                    var P = Floats(p.attributes.POSITION, 3); int c = P.Length / 3;
                    var N = p.attributes.NORMAL >= 0 ? Floats(p.attributes.NORMAL, 3) : null;
                    var U = p.attributes.TEXCOORD_0 >= 0 ? Floats(p.attributes.TEXCOORD_0, 2) : null;
                    var part = new Part { node = nd.name, material = p.material >= 0 && root.materials != null && p.material < root.materials.Length ? root.materials[p.material].name : "", v = new Vector3[c], n = new Vector3[c], uv = new Vector2[c] };
                    var nm = W[i].inverse.transpose; bool flip = W[i].determinant < 0;
                    for (int k = 0; k < c; k++)
                    {
                        var v = W[i].MultiplyPoint3x4(new Vector3(P[k * 3], P[k * 3 + 1], P[k * 3 + 2])); part.v[k] = new Vector3(v.x, v.y, -v.z);
                        if (N != null) { var q = nm.MultiplyVector(new Vector3(N[k * 3], N[k * 3 + 1], N[k * 3 + 2])).normalized; part.n[k] = new Vector3(q.x, q.y, -q.z); }
                        if (U != null) part.uv[k] = new Vector2(U[k * 2], 1 - U[k * 2 + 1]);
                    }
                    var T = Ints(p.indices);
                    if (!flip) for (int k = 0; k < T.Length; k += 3) (T[k + 1], T[k + 2]) = (T[k + 2], T[k + 1]);
                    part.t = T; list.Add(part);
                }
            }
            return list;
        }
    }

    /// <summary>Collects triangles, optionally split into submeshes, and writes a Unity mesh.</summary>
    public class MeshBag
    {
        public readonly List<Vector3> v = new(); public readonly List<Vector3> n = new(); public readonly List<Vector2> uv = new();
        public readonly List<string> subs = new(); readonly List<List<int>> tris = new();
        readonly Dictionary<(GltfMini.Part, int), int> map = new();
        public bool Empty => v.Count == 0;

        List<int> Sub(string s) { int i = subs.IndexOf(s); if (i < 0) { i = subs.Count; subs.Add(s); tris.Add(new List<int>()); } return tris[i]; }

        public void AddTri(GltfMini.Part p, int tri, string sub, Vector3 offset, Func<Vector3, Vector3> rot = null)
        {
            var l = Sub(sub);
            for (int k = 0; k < 3; k++)
            {
                int i = p.t[tri * 3 + k];
                if (!map.TryGetValue((p, i), out int o))
                {
                    o = v.Count; map[(p, i)] = o; var a = p.v[i] + offset; var b = p.n[i];
                    v.Add(rot != null ? rot(a) : a); n.Add(rot != null ? rot(b) : b); uv.Add(p.uv[i]);
                }
                l.Add(o);
            }
        }

        /// <summary>A four-cornered piece that looks along nn. uv runs from u0 at a to u1 at c.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, string sub, Vector2 u0, Vector2 u1) { var l = Sub(sub); int k = v.Count; v.AddRange(new[] { a, b, c, d }); for (int i = 0; i < 4; i++) n.Add(nn); uv.AddRange(new[] { u0, new Vector2(u1.x, u0.y), u1, new Vector2(u0.x, u1.y) }); l.AddRange(Vector3.Dot(Vector3.Cross(b - a, c - a), nn) > 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
        /// <summary>A turned box, without its underside.</summary>
        public void Slab(Vector3 at, Quaternion q, Vector3 size, string sub, Vector2 uv0) { var h = size / 2; Vector3 P(float x, float y, float z) => at + q * new Vector3(x * h.x, y * h.y, z * h.z); var s = new Vector2(size.x / 2.5f, size.z / 2.5f); Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), q * Vector3.up, sub, uv0, uv0 + s); foreach (int e in new[] { -1, 1 }) { Quad(P(e, 1, -1), P(e, 1, 1), P(e, -1, 1), P(e, -1, -1), q * Vector3.right * e, sub, uv0, uv0 + new Vector2(s.y, .03f)); Quad(P(-1, 1, e), P(1, 1, e), P(1, -1, e), P(-1, -1, e), q * Vector3.forward * e, sub, uv0, uv0 + new Vector2(s.x, .03f)); } }
        /// <summary>Axis-aligned box from its centre and full size.</summary>
        public void AddBox(Vector3 c, Vector3 size, string sub)
        {
            var l = Sub(sub); var h = size / 2; Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
            for (int a = 0; a < 3; a++) foreach (int s in new[] { -1, 1 })
                {
                    Vector3 nn = ax[a] * s, u = ax[(a + 1) % 3], w = ax[(a + 2) % 3]; int k = v.Count;
                    foreach (var (i, j) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { v.Add(c + Vector3.Scale(nn + u * i + w * j, h)); n.Add(nn); uv.Add(new Vector2((i + 1) / 2f, (j + 1) / 2f)); }
                    l.AddRange(s > 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
        }

        public Mesh Build(string name, bool tangents)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(tris[i], i);
            if (tangents) m.RecalculateTangents();
            m.RecalculateBounds(); m.Optimize();
            return m;
        }

        /// <summary>Connected pieces of a part, found by welding positions to 1 mm.</summary>
        public static int[] Components(GltfMini.Part p, out Bounds[] bounds)
        {
            int c = p.v.Length; var par = new int[c]; for (int i = 0; i < c; i++) par[i] = i;
            int Find(int a) { while (par[a] != a) a = par[a] = par[par[a]]; return a; }
            var seen = new Dictionary<Vector3Int, int>(c);
            for (int i = 0; i < c; i++)
            {
                var k = Vector3Int.RoundToInt(p.v[i] * 1000f);
                if (seen.TryGetValue(k, out int j)) par[Find(i)] = Find(j); else seen[k] = i;
            }
            for (int i = 0; i < p.t.Length; i += 3) { int a = Find(p.t[i]); par[Find(p.t[i + 1])] = a; par[Find(p.t[i + 2])] = Find(a); }
            var id = new Dictionary<int, int>(); var bs = new List<Bounds>(); var comp = new int[p.t.Length / 3];
            for (int i = 0; i < comp.Length; i++)
            {
                int r = Find(p.t[i * 3]);
                if (!id.TryGetValue(r, out int q)) { q = bs.Count; id[r] = q; bs.Add(new Bounds(p.v[p.t[i * 3]], Vector3.zero)); }
                var b = bs[q]; for (int k = 0; k < 3; k++) b.Encapsulate(p.v[p.t[i * 3 + k]]); bs[q] = b; comp[i] = q;
            }
            bounds = bs.ToArray(); return comp;
        }
    }
}
