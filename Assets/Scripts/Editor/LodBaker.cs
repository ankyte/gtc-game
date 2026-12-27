using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GheeTown.EditorTools
{
    /// <summary>Gives people, vehicles, houses and everything else that stands about lighter versions of themselves, each with about half the triangles of the one before. They share the corners of the full mesh, so they cost little memory.
    /// Unity shows the lightest one that still looks the same from where the camera is; the shadow maps use the one that suits their own coarseness. Part of every bake.
    /// Working them out takes minutes, so the results are kept in Library/MeshLods under a number made from the mesh itself: only what has changed is worked out again.</summary>
    public static class LodBaker
    {
        const string WorldDir = "Assets/World/Meshes", Store = "Library/MeshLods"; const int Most = 5, Version = 3;
        // what one walks on or bumps into with its real shape stays as it is, and so do the ground, the sea and merged walls: thinning them out would open cracks
        static readonly string[] Not = { "root", "Col_", "Ground_", "Near_", "Far_", "Sea", "Rain", "Skyline", "LampHead", "Kit_FootBridge", "Kit_Toilet", "Kit_Soil" };

        [MenuItem("Ghee Town/Make Lighter Meshes")]
        public static void Run()
        {
            var t = System.Diagnostics.Stopwatch.StartNew(); var w = AssetDatabase.LoadAssetAtPath<WorldData>("Assets/World/WorldData.asset"); var skip = new[] { w.station?.mesh, w.arms?.mesh, w.hospital?.mesh, w.rail?.mesh, w.home?.mesh, w.shop?.mesh }.Concat(w.looks.Where((l, i) => w.kitNames[i].StartsWith("Soil")).Select(l => l.low))
                .Concat(w.animals.SelectMany(a => new[] { a.stand, a.walk, a.eat, a.fly, a.sit, a.sitFar, a.standFar, a.walkFar, a.eatFar, a.flyFar }.Where(l => l != null).SelectMany(l => l).Append(a.glide).Append(a.glideFar))).ToHashSet();   // the poses of an animal flow into each other corner by corner and must stay alike
            Directory.CreateDirectory(Store); int made = 0, had = 0, known = 0, all = 0; long full = 0, light = 0; var meshAssets = Directory.Exists(WorldDir) ? Directory.GetFiles(WorldDir, "WorldMeshes_*.asset").OrderBy(f => f).Select(f => f.Replace('\\', '/')).ToArray() : new[] { "Assets/World/WorldMeshes.asset" }; foreach (var assetPath in meshAssets) foreach (var m in AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Mesh>())
            {
                all++; if (skip.Contains(m) || Not.Any(m.name.StartsWith) || m.blendShapeCount > 0 || Tris(m) < 160) continue; string file = $"{Store}/{Number(m)}"; if (m.lodCount > 1) { had++; if (!File.Exists(file)) Keep(m, file); }
                else if (!m.isReadable) continue; else if (File.Exists(file)) { if (Take(m, file)) { known++; EditorUtility.SetDirty(m); } } else { MeshLodUtility.GenerateMeshLods(m, Most); Keep(m, file); if (m.lodCount > 1) { made++; EditorUtility.SetDirty(m); } }
                for (int s = 0; s < m.subMeshCount; s++) { full += m.GetLod(s, 0).indexCount / 3; light += m.GetLod(s, m.lodCount - 1).indexCount / 3; }
            }
            int sealed_ = Seal(w); if (made + known + sealed_ > 0) AssetDatabase.SaveAssets(); Debug.Log($"LODS OK in {t.Elapsed.TotalSeconds:0}s: of {all} meshes {made} got lighter versions, {known} got them from the store, {had} had them already; {full} triangles at full, {light} at the lightest; {sealed_} meshes no longer kept twice in memory");
        }
        /// <summary>Unity keeps a second copy of a mesh in memory for scripts that want to read it. Nobody reads the houses, streets and stalls, so they do without: that is about a quarter of a gigabyte.</summary>
        static int Seal(WorldData w)
        {
            var read = new HashSet<Mesh>(); var it = new SerializedObject(w).GetIterator(); while (it.Next(true)) if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is Mesh q && !it.propertyPath.StartsWith("kit.") && !it.propertyPath.StartsWith("looks.") && !it.propertyPath.StartsWith("cells.")) read.Add(q);   // vehicles are dented and get doors cut out, plates get numbers, animals are blended
            for (int a = 0; a < w.kit.Length; a++) { string n = WorldData.Kind(w.kitNames[a]); if (n is "FootBridge" or "Toilet") read.Add(w.kit[a]); if (n.StartsWith("SoilSandHeap") || n.StartsWith("SoilGravelHeap")) read.Add(w.looks[a].low); }   // one walks on these with their real shape, see WorldRenderer.Init
            int k = 0; foreach (var m in w.kit.Concat(w.looks.Select(l => l.low)).Concat(w.cells.SelectMany(c => new[] { c.ground, c.near, c.far })).Where(m => m).Distinct()) { if (read.Contains(m) || !m.isReadable) continue; var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(m); k++; }
            return k;
        }
        static long Tris(Mesh m) { long n = 0; for (int s = 0; s < m.subMeshCount; s++) { if (m.GetTopology(s) != MeshTopology.Triangles) return 0; n += m.GetLod(s, 0).indexCount / 3; } return n; }

        /// <summary>Two meshes with the same number are the same: made from all corners and the triangles of the full version.</summary>
        internal static Hash128 Number(Mesh m)
        {
            var h = new Hash128(); h.Append(Version); h.Append(Most); h.Append(m.vertexCount); h.Append(m.subMeshCount); using (var l = MeshUtility.AcquireReadOnlyMeshData(m))
            {
                var d = l[0]; using var v = new NativeArray<Vector3>(m.vertexCount, Allocator.Temp); d.GetVertices(v); h.Append(v); if (d.HasVertexAttribute(VertexAttribute.Normal)) { d.GetNormals(v); h.Append(v); } if (d.HasVertexAttribute(VertexAttribute.TexCoord0)) { using var u = new NativeArray<Vector2>(m.vertexCount, Allocator.Temp); d.GetUVs(0, u); h.Append(u); }
            }
            var all = Raw(m); for (int s = 0; s < m.subMeshCount; s++) h.Append(Full(m, all, s)); return h;
        }
        /// <summary>The triangles of the full version in an order of their own: the generator shuffles them.</summary>
        static ulong[] Full(Mesh m, int[] all, int s)
        {
            var r = m.GetLod(s, 0); var part = m.GetSubMesh(s); int b = part.baseVertex, from = part.indexStart + (int)r.indexStart; var o = new List<ulong>(); for (int i = from; i + 2 < from + (int)r.indexCount; i += 3) { ulong x = (ulong)(all[i] + b), y = (ulong)(all[i + 1] + b), z = (ulong)(all[i + 2] + b); if (x == y || y == z || z == x) continue; while (x > y || x > z) (x, y, z) = (y, z, x); o.Add(x << 42 | y << 21 | z); } o.Sort(); return o.ToArray();
        }
        static int[] Raw(Mesh m) { using var l = MeshUtility.AcquireReadOnlyMeshData(m); var d = l[0]; return d.indexFormat == IndexFormat.UInt16 ? d.GetIndexData<ushort>().Select(x => (int)x).ToArray() : d.GetIndexData<uint>().Select(x => (int)x).ToArray(); }

        static void Keep(Mesh m, string file)
        {
            using var f = new BinaryWriter(File.Create(file)); var all = Raw(m); var c = m.lodSelectionCurve; f.Write(m.lodCount); f.Write(m.subMeshCount); f.Write(c.lodSlope); f.Write(c.lodBias); f.Write(all.Length); for (int s = 0; s < m.subMeshCount; s++) { var d = m.GetSubMesh(s); f.Write(d.baseVertex); f.Write(d.firstVertex); f.Write(d.vertexCount); f.Write(d.indexStart); foreach (var v in new[] { d.bounds.center, d.bounds.size }) for (int k = 0; k < 3; k++) f.Write(v[k]); for (int l = 0; l < m.lodCount; l++) { var r = m.GetLod(s, l); f.Write(r.indexStart); f.Write(r.indexCount); } } f.Write(MemoryMarshal.AsBytes<int>(all));
        }
        internal static bool Take(Mesh m, string file)
        {
            using var f = new BinaryReader(File.OpenRead(file)); int lods = f.ReadInt32(), subs = f.ReadInt32(); float slope = f.ReadSingle(), bias = f.ReadSingle(); int n = f.ReadInt32(); if (lods < 2 || subs != m.subMeshCount) return false; var ranges = new List<MeshLodRange[]>(); var parts = new List<SubMeshDescriptor>(); for (int s = 0; s < subs; s++) { int b = f.ReadInt32(), first = f.ReadInt32(), count = f.ReadInt32(), start = f.ReadInt32(); Vector3 V() => new(f.ReadSingle(), f.ReadSingle(), f.ReadSingle()); var box = new Bounds(V(), V()); var r = new MeshLodRange[lods]; for (int l = 0; l < lods; l++) r[l] = new MeshLodRange(f.ReadUInt32(), f.ReadUInt32()); ranges.Add(r); var d = m.GetSubMesh(s); d.baseVertex = b; d.firstVertex = first; d.vertexCount = count; d.bounds = box; d.indexStart = start; d.indexCount = r.Sum(q => (int)q.indexCount); parts.Add(d);   /* a part reaches over all its versions, and they count from its beginning */ }
            var all = MemoryMarshal.Cast<byte, int>(f.ReadBytes(n * 4)).ToArray(); const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices; m.SetIndexBufferParams(n, m.indexFormat); if (m.indexFormat == IndexFormat.UInt16) m.SetIndexBufferData(all.Select(x => (ushort)x).ToArray(), 0, 0, n, Quiet); else m.SetIndexBufferData(all, 0, 0, n, Quiet);
            m.subMeshCount = subs; for (int s = 0; s < subs; s++) m.SetSubMesh(s, parts[s], Quiet); m.lodCount = lods; for (int s = 0; s < subs; s++) m.SetLods(ranges[s], s, Quiet); m.lodSelectionCurve = new Mesh.LodSelectionCurve(slope, bias); return m.lodCount == lods;
        }
    }
}
