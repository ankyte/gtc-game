using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace GheeTown
{
    /// <summary>
    /// The city as the graphics chip sees it. Where all 68 thousand objects stand lies in one buffer on the chip from the start; nothing of it is sent again.
    /// Every view asks for itself what it can see: the camera once, the sun for each of its shadow maps. The answer is worked out by a small job on another core.
    /// So each shadow map only gets what throws a shadow into it, and the main thread has next to nothing to do.
    /// </summary>
    public sealed unsafe class CityBatch : IDisposable
    {
        /// <summary>A mesh, and which of its parts are drawn with which material. lods: how many lighter versions it has, see LodBaker; slope and bias say when each is light enough.</summary>
        struct Shape { public BatchMeshID mesh; public int first, count, lods; public float slope, bias; public bool casts; }
        struct Part { public BatchMaterialID mat; public ushort sub; }
        /// <summary>One sort of object: full and light version, how far off they change places, and whether it is too small to be seen from afar.</summary>
        struct Kind { public int near, far; public float swap2; public bool small, tiny, big; }
        /// <summary>100 m of city. box: the ground and walls, for the distance. all: with everything that stands on it, for the view.</summary>
        struct Cell { public float3 box, boxHalf, all, allHalf; public int first, count, ground, fine, near, far; }
        /// <summary>One shadow map, or the camera's picture. dot: how large one of its pixels is in the world: for a shadow map everywhere the same, for the camera at a distance of one metre.</summary>
        struct Split { public int first, count; public float3 centre; public float radius, blend, dot; }

        public const byte Here = 0, Gone = 1, Holed = 2; const int Start = 128, Matrix = 48;
        readonly BatchRendererGroup group; readonly GraphicsBuffer buffer; readonly BatchID batch; readonly int n, kitShapes; NativeArray<float4> spheres; NativeArray<ushort> what; NativeArray<Kind> kinds; NativeArray<Shape> shapes; NativeArray<Part> parts; NativeArray<Cell> cells; NativeArray<int> drawn, sample; JobHandle last; int warm = 4; float3 eye; float detail, far; Mesh homeOpen;
        /// <summary>What has become of each object: in its place, gone, or drawn by somebody else in this picture. Only to be changed after Wait.</summary>
        public NativeArray<byte> state; public bool on; public int Drawn => drawn[0];

        public CityBatch(WorldData w)
        {
            n = w.items.Length; group = new BatchRendererGroup(Cull, IntPtr.Zero); group.SetGlobalBounds(new Bounds(Vector3.zero, Vector3.one * 12000)); group.SetEnabledViewTypes(new[] { BatchCullingViewType.Camera, BatchCullingViewType.Light });
            var mats = new Dictionary<Material, BatchMaterialID>(); BatchMaterialID M(Material m) { if (!mats.TryGetValue(m, out var id)) mats[m] = id = group.RegisterMaterial(m); return id; }
            var sh = new List<Shape>(); var pt = new List<Part>(); int Add(Mesh m, Material[] ms, bool casts, Func<Material, bool> with = null) { int first = pt.Count; for (int s = 0; s < ms.Length; s++) if (with == null || with(ms[s])) pt.Add(new Part { mat = M(ms[s]), sub = (ushort)s }); if (pt.Count == first) return -1; var q = m.lodSelectionCurve; sh.Add(new Shape { mesh = group.RegisterMesh(m), first = first, count = pt.Count - first, casts = casts, lods = Mathf.Clamp(m.lodCount, 1, 8), slope = q.lodSlope, bias = q.lodBias }); return sh.Count - 1; }
            kinds = new NativeArray<Kind>(w.kit.Length, Allocator.Persistent); for (int a = 0; a < w.kit.Length; a++)
            {
                var k = w.looks[a]; string name = w.kitNames[a]; bool casts = !name.StartsWith("Soil"); Mesh km = name == "MyHome" ? (homeOpen = OpenHomeDoorway(w.kit[a], k.mats, w.homeHinge)) : w.kit[a]; int near = Add(km, k.mats, casts), low = k.low ? Add(k.low, k.lowMats, casts) : -1; float h = w.kit[a].bounds.size.y; kinds[a] = new Kind { near = near, far = low, swap2 = low >= 0 ? k.swap * k.swap : 1e9f, small = h < 2.3f, tiny = name.StartsWith("SoilT") || name.StartsWith("SoilW"), big = h > 4.2f && low >= 0 };
            }
            kitShapes = sh.Count; spheres = new NativeArray<float4>(n, Allocator.Persistent); what = new NativeArray<ushort>(n, Allocator.Persistent); state = new NativeArray<byte>(n, Allocator.Persistent); sample = new NativeArray<int>(w.kit.Length, Allocator.Persistent); for (int a = 0; a < sample.Length; a++) sample[a] = -1; for (int i = 0; i < n; i++) { int a = w.items[i].asset; what[i] = (ushort)a; if (sample[a] < 0) sample[a] = i; }
            cells = new NativeArray<Cell>(w.cells.Length, Allocator.Persistent); var atlas = new[] { w.atlas }; for (int i = 0; i < cells.Length; i++)
            {
                var c = w.cells[i]; cells[i] = new Cell { box = c.bounds.center, boxHalf = c.bounds.extents, first = c.itemStart, count = c.itemCount, ground = c.ground ? Add(c.ground, c.groundMats, false, m => m.name.StartsWith("Ground_")) : -1, fine = c.ground ? Add(c.ground, c.groundMats, false, m => !m.name.StartsWith("Ground_") && m.name != "Street_Mouth") : -1, near = c.near ? Add(c.near, atlas, true) : -1, far = c.far ? Add(c.far, atlas, false) : -1 };
            }
            shapes = new NativeArray<Shape>(sh.ToArray(), Allocator.Persistent); parts = new NativeArray<Part>(pt.ToArray(), Allocator.Persistent); drawn = new NativeArray<int>(1, Allocator.Persistent);
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Raw, (Start + (n + 1) * Matrix * 2) / 4, 4); using var meta = new NativeArray<MetadataValue>(2, Allocator.Temp) { [0] = new MetadataValue { NameID = Shader.PropertyToID("unity_ObjectToWorld"), Value = 0x80000000u | Start }, [1] = new MetadataValue { NameID = Shader.PropertyToID("unity_WorldToObject"), Value = 0x80000000u | (uint)(Start + (n + 1) * Matrix) } }; batch = group.AddBatch(meta, buffer.bufferHandle);
        }

        /// <summary>Tells the chip where everything stands. Once, when all is in its place.</summary>
        public void Fill(WorldData w, Matrix4x4[] at, Vector4[] ball)
        {
            Wait(); using var all = new NativeArray<float4>((Start + (n + 1) * Matrix * 2) / 16, Allocator.Temp); var p = (float4*)all.GetUnsafePtr(); int a = Start / 16, b = a + (n + 1) * 3;
            static void Pack(float4* to, in Matrix4x4 m) { to[0] = new float4(m.m00, m.m10, m.m20, m.m01); to[1] = new float4(m.m11, m.m21, m.m02, m.m12); to[2] = new float4(m.m22, m.m03, m.m13, m.m23); }
            for (int i = 0; i <= n; i++) { var m = i < n ? at[i] : Matrix4x4.identity; Pack(p + a + i * 3, m); Pack(p + b + i * 3, m.inverse); if (i < n) spheres[i] = ball[i]; } buffer.SetData(all);
            for (int i = 0; i < cells.Length; i++) { var c = cells[i]; float3 lo = c.box - c.boxHalf, hi = c.box + c.boxHalf; for (int k = c.first; k < c.first + c.count; k++) { var s = spheres[k]; lo = math.min(lo, s.xyz - s.w); hi = math.max(hi, s.xyz + s.w); } c.all = (lo + hi) / 2; c.allHalf = (hi - lo) / 2; cells[i] = c; }
        }
        /// <summary>From where the next picture is taken, how far off things are drawn one by one, and how far the city is drawn at all.</summary>
        public void Look(Vector3 from, float near, float end) { on = true; eye = from; detail = near; far = end; if (warm > 0) warm--; }
        /// <summary>Until the last picture has been worked out.</summary>
        public void Wait() { last.Complete(); last = default; }

        JobHandle Cull(BatchRendererGroup _, BatchCullingContext c, BatchCullingOutput o, IntPtr __)
        {
            if (!on || c.cullingSplits.Length == 0) { o.drawCommands[0] = default; return default; } bool light = c.viewType == BatchCullingViewType.Light; int count = Mathf.Min(c.cullingSplits.Length, 4);
            var splits = new NativeArray<Split>(count, Allocator.TempJob); var planes = new NativeArray<float4>(c.cullingPlanes.Length, Allocator.TempJob); for (int i = 0; i < planes.Length; i++) { var p = c.cullingPlanes[i]; planes[i] = new float4(p.normal, p.distance); }
            float3x3 toLight = math.transpose((float3x3)(float4x4)c.localToWorldMatrix); float lodScale = 1f / math.max(QualitySettings.lodBias, .5f); bool balls = light && count > 1; for (int s = 0; s < count; s++) { var q = c.cullingSplits[s]; if (!(q.sphereRadius > 0)) balls = false; splits[s] = new Split { first = q.cullingPlaneOffset, count = q.cullingPlaneCount, centre = math.mul(toLight, q.sphereCenter), radius = q.sphereRadius, blend = q.cascadeBlendCullingFactor, dot = (light ? math.max(.02f, q.sphereRadius * 2 / 1024) * 1.4f : 2 * math.tan(math.radians(c.lodParameters.fieldOfView) / 2) / math.max(200, c.lodParameters.cameraPixelHeight)) * lodScale }; }
            // the sides of the camera's view that face the sun: beyond them no shadow matters
            int lit = 0; var facing = new NativeArray<float4>(math.max(1, c.receiverPlaneCount), Allocator.TempJob); if (light) { float3 sun = -(Vector3)c.localToWorldMatrix.GetColumn(2); for (int i = 0; i < c.receiverPlaneCount; i++) { var p = planes[c.receiverPlaneOffset + i]; if (math.dot(p.xyz, sun) >= 0) facing[lit++] = p; } }
            var h = new See { cells = cells, spheres = spheres, what = what, state = state, kinds = kinds, shapes = shapes, parts = parts, planes = planes, facing = facing, lit = lit, splits = splits, eye = eye, detail = detail, far = far, light = light, balls = balls, toLight = toLight, batch = batch, one = n, kitShapes = kitShapes, sample = sample, warm = warm > 0, o = o.drawCommands, drawn = drawn }.Schedule(); last = JobHandle.CombineDependencies(last, h); return h;
        }

        [BurstCompile]
        struct See : IJob
        {
            [ReadOnly] public NativeArray<Cell> cells; [ReadOnly] public NativeArray<float4> spheres; [ReadOnly] public NativeArray<ushort> what; [ReadOnly] public NativeArray<byte> state; [ReadOnly] public NativeArray<Kind> kinds; [ReadOnly] public NativeArray<Shape> shapes; [ReadOnly] public NativeArray<Part> parts; [ReadOnly] public NativeArray<int> sample; public bool warm;
            [ReadOnly, DeallocateOnJobCompletion] public NativeArray<float4> planes; [ReadOnly, DeallocateOnJobCompletion] public NativeArray<float4> facing; [ReadOnly, DeallocateOnJobCompletion] public NativeArray<Split> splits; public int lit, one, kitShapes; public float3 eye; public float detail, far; public bool light, balls; public float3x3 toLight; public BatchID batch;
            [NativeDisableContainerSafetyRestriction] public NativeArray<BatchCullingOutputDrawCommands> o; [NativeDisableContainerSafetyRestriction] public NativeArray<int> drawn;

            uint Box(float3 at, float3 half) { uint m = 0; for (int s = 0; s < splits.Length; s++) { var q = splits[s]; bool ok = true; for (int i = q.first; i < q.first + q.count; i++) { var p = planes[i]; if (math.dot(p.xyz, at) + p.w + math.dot(math.abs(p.xyz), half) < 0) { ok = false; break; } } if (ok) m |= 1u << s; } return m; }
            uint Ball(float3 at, float r) { uint m = 0; for (int s = 0; s < splits.Length; s++) { var q = splits[s]; bool ok = true; for (int i = q.first; i < q.first + q.count; i++) { var p = planes[i]; if (math.dot(p.xyz, at) + p.w < -r) { ok = false; break; } } if (ok) m |= 1u << s; } return m != 0 && balls ? m & Shades(at, r) : m; }
            /// <summary>The shadow maps this object throws a shadow into. What falls wholly inside a finer map is left out of the coarser ones.</summary>
            uint Shades(float3 at, float r)
            {
                float3 c = math.mul(toLight, at), way = math.transpose(toLight).c2; float len = 1e6f; for (int i = 0; i < lit; i++) { var p = facing[i]; float cos = math.max(math.abs(math.dot(p.xyz, way)), .001f), high = math.dot(p.xyz, at) + p.w, sin = math.sqrt(math.max(1 - cos * cos, 0)); len = math.min(len, (high + r * sin) / cos); } len = math.max(len, 0); uint m = 0;
                for (int s = 0; s < splits.Length; s++) { var q = splits[s]; float3 d = c - q.centre; float reach = r + q.radius, z2 = reach * reach - math.lengthsq(d.xy); if (z2 < 0 || d.z > 0 && d.z * d.z > z2) continue; m |= 1u << s; float core = q.radius * q.blend - r; float3 e = d + new float3(0, 0, len); if (core > 0 && math.max(math.lengthsq(d), math.lengthsq(e)) < core * core) break; } return m;
            }

            public void Execute()
            {
                var item = new NativeList<int>(6000, Allocator.Temp); var key = new NativeList<int>(6000, Allocator.Temp); var whole = new NativeList<int2>(600, Allocator.Temp); int outer = splits.Length - 1; float fineTo = math.max(220, detail), bigTo = detail * 1.85f;
                for (int ci = 0; ci < cells.Length; ci++)
                {
                    var c = cells[ci]; float d = math.length(math.max(math.abs(eye - c.box) - c.boxHalf, 0)); if (d > far || light && d > detail) continue; uint seen = Box(c.all, c.allHalf); if (seen == 0) continue;
                    if (!light)
                    {
                        if (c.ground >= 0) whole.Add(new int2(c.ground, 1)); if (c.fine >= 0 && d < fineTo) whole.Add(new int2(c.fine, 1));
                        if (d > detail)
                        {
                            if (c.far >= 0) whole.Add(new int2(c.far, 1));
                            if (d < bigTo) for (int i = c.first, e = c.first + c.count; i < e; i++) { if (state[i] != Here) continue; var k = kinds[what[i]]; if (!k.big) continue; var s = spheres[i]; if (Ball(s.xyz, s.w) == 0) continue; item.Add(i); key.Add(k.far * 32 + Lighter(shapes[k.far], s.w, math.distance(eye, s.xyz) * splits[0].dot) * 4); }
                            continue;
                        }
                    }
                    if (c.near >= 0) whole.Add(new int2(c.near, (int)seen));
                    for (int i = c.first, e = c.first + c.count; i < e; i++)
                    {
                        if (state[i] != Here) continue; var s = spheres[i]; var k = kinds[what[i]]; float dx = s.x - eye.x, dz = s.z - eye.z, q = dx * dx + dz * dz; if (k.tiny && q > 46 * 46 || k.small && q > (s.w > 1.25f ? 120 * 120 : 85 * 85) || light && !shapes[k.near].casts) continue; uint m = Ball(s.xyz, s.w); if (m == 0) continue; bool low = k.far >= 0 && q > k.swap2;
                        if (!light) { int a = low ? k.far : k.near; item.Add(i); key.Add(a * 32 + Lighter(shapes[a], s.w, math.distance(eye, s.xyz) * splits[0].dot) * 4); continue; }
                        // each shadow map takes the version that suits its own coarseness. In the coarsest one spot is as large as a crate, so crates need not be drawn there
                        for (int v = 0; v < splits.Length; v++) { if ((m >> v & 1) == 0 || v == outer && v > 0 && s.w < .85f) continue; int a = k.far >= 0 && (low || v > 0) ? k.far : k.near; item.Add(i); key.Add(a * 32 + Lighter(shapes[a], s.w, splits[v].dot) * 4 + v); }
                    }
                }
                // while the logo still hides the screen, one of everything, wherever it stands: getting ready for a new kind of surface holds the chip up, and that should not happen in the middle of a street
                if (warm) for (int k = 0; k < sample.Length; k++) if (sample[k] >= 0 && (!light || shapes[kinds[k].near].casts)) for (int v = 0; v < (light ? splits.Length : 1); v++) { item.Add(sample[k]); key.Add(kinds[k].near * 32 + v); if (kinds[k].far >= 0) { item.Add(sample[k]); key.Add(kinds[k].far * 32 + v); } }
                // the same shape for the same shadow maps goes into one order to the chip
                var count = new NativeArray<int>(kitShapes * 32, Allocator.Temp); for (int i = 0; i < key.Length; i++) count[key[i]]++; int orders = 0, total = 1; var at = new NativeArray<int>(kitShapes * 32, Allocator.Temp); for (int k = 0; k < count.Length; k++) { at[k] = total; if (count[k] == 0) continue; total += count[k]; orders += shapes[k >> 5].count; } for (int i = 0; i < whole.Length; i++) orders += shapes[whole[i].x].count; if (!light) drawn[0] = item.Length;
                if (orders == 0) { o[0] = default; return; } BatchCullingOutputDrawCommands r = default; r.visibleInstanceCount = total; r.visibleInstances = (int*)UnsafeUtility.Malloc(total * sizeof(int), 16, Allocator.TempJob); r.drawCommandCount = orders; r.drawCommands = (BatchDrawCommand*)UnsafeUtility.Malloc(orders * sizeof(BatchDrawCommand), 16, Allocator.TempJob); r.drawRangeCount = 1; r.drawRanges = (BatchDrawRange*)UnsafeUtility.Malloc(sizeof(BatchDrawRange), 16, Allocator.TempJob);
                r.visibleInstances[0] = one; int w = 0; for (int k = 0; k < count.Length; k++) if (count[k] > 0) Order(ref r, ref w, shapes[k >> 5], at[k], count[k], 1 << (k & 3), k >> 2 & 7); for (int i = 0; i < item.Length; i++) r.visibleInstances[at[key[i]]++] = item[i]; for (int i = 0; i < whole.Length; i++) Order(ref r, ref w, shapes[whole[i].x], 0, 1, whole[i].y, 0);
                r.drawRanges[0] = new BatchDrawRange { drawCommandsType = BatchDrawCommandType.Direct, drawCommandsBegin = 0, drawCommandsCount = (uint)orders, filterSettings = new BatchFilterSettings { renderingLayerMask = 1, layer = 0, motionMode = MotionVectorGenerationMode.Camera, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true } }; o[0] = r;
            }
            /// <summary>Which version of a shape is light enough when a pixel covers this much of the world. The same sum that Unity does for ordinary renderers.</summary>
            static int Lighter(in Shape s, float radius, float dot) => s.lods < 2 ? 0 : (int)math.clamp(math.log2(math.max(dot, 1e-6f) / math.max(radius * 2, .003f)) * s.slope + s.bias, 0, s.lods - 1);
            void Order(ref BatchCullingOutputDrawCommands r, ref int w, in Shape s, int from, int n, int maps, int lod) { for (int p = s.first; p < s.first + s.count; p++) r.drawCommands[w++] = new BatchDrawCommand { visibleOffset = (uint)from, visibleCount = (uint)n, batchID = batch, materialID = parts[p].mat, meshID = s.mesh, submeshIndex = parts[p].sub, splitVisibilityMask = (ushort)maps, activeMeshLod = (ushort)(s.lods > 1 ? lod : 0xffff), lightmapIndex = 0xffff, flags = BatchDrawCommandFlags.None }; }
        }

        /// <summary>Opens the exterior doorway recess on MyHome with exact 4-edge clipping so the front door and player move inward with zero wall/HomeDark clipping.</summary>
        static Mesh OpenHomeDoorway(Mesh src, Material[] ms, Vector3 hinge)
        {
            if (!src || !src.isReadable) return src;
            var m = UnityEngine.Object.Instantiate(src); m.name = "Kit_MyHome_Open";
            var v = new List<Vector3>(m.vertices); var n = new List<Vector3>(m.normals); var uv = new List<Vector2>(m.uv); var tg = new List<Vector4>(m.tangents);
            bool hasN = n.Count == v.Count, hasUv = uv.Count == v.Count, hasT = tg.Count == v.Count;
            float x0 = hinge.x + .04f, x1 = hinge.x + 1.27f, y0 = .04f, y1 = 2.44f, zMax = hinge.z + .85f;
            var planes = new[] { new Vector3(-1, 0, -x0), new Vector3(1, 0, x1), new Vector3(0, -1, -y0), new Vector3(0, 1, y1) };
            for (int s = 0; s < m.subMeshCount && s < ms.Length; s++)
            {
                if (ms[s].name == "HomeDark")
                {
                    var ts = m.GetTriangles(s); var moved = new HashSet<int>();
                    foreach (int idx in ts) if (moved.Add(idx)) v[idx] += new Vector3(0, 0, 1.34f);
                }
                else if (s == 0)
                {
                    var ts = m.GetTriangles(0); var keep = new List<int>(ts.Length);
                    var poly = new List<int>(8); var inn = new List<int>(8); var ou = new List<int>(8);
                    int Mix(int ia, int ib, float t)
                    {
                        int k = v.Count; v.Add(Vector3.Lerp(v[ia], v[ib], t));
                        if (hasN) n.Add(Vector3.Lerp(n[ia], n[ib], t).normalized);
                        if (hasUv) uv.Add(Vector2.Lerp(uv[ia], uv[ib], t));
                        if (hasT) tg.Add(Vector4.Lerp(tg[ia], tg[ib], t));
                        return k;
                    }
                    for (int i = 0; i < ts.Length; i += 3)
                    {
                        int ia = ts[i], ib = ts[i + 1], ic = ts[i + 2];
                        Vector3 a = v[ia], b = v[ib], c = v[ic];
                        bool may = Mathf.Min(a.z, Mathf.Min(b.z, c.z)) < zMax
                            && Mathf.Max(a.x, Mathf.Max(b.x, c.x)) > x0 && Mathf.Min(a.x, Mathf.Min(b.x, c.x)) < x1
                            && Mathf.Max(a.y, Mathf.Max(b.y, c.y)) > y0 && Mathf.Min(a.y, Mathf.Min(b.y, c.y)) < y1;
                        if (!may) { keep.Add(ia); keep.Add(ib); keep.Add(ic); continue; }
                        poly.Clear(); poly.Add(ia); poly.Add(ib); poly.Add(ic);
                        foreach (var e in planes)
                        {
                            inn.Clear(); ou.Clear();
                            for (int k = 0; k < poly.Count; k++)
                            {
                                int p0 = poly[k], p1 = poly[(k + 1) % poly.Count];
                                float d0 = v[p0].x * e.x + v[p0].y * e.y - e.z, d1 = v[p1].x * e.x + v[p1].y * e.y - e.z;
                                (d0 <= 0 ? inn : ou).Add(p0);
                                if (d0 <= 0 != d1 <= 0) { int q = Mix(p0, p1, d0 / (d0 - d1)); inn.Add(q); ou.Add(q); }
                            }
                            for (int k = 1; k + 1 < ou.Count; k++) { keep.Add(ou[0]); keep.Add(ou[k]); keep.Add(ou[k + 1]); }
                            poly.Clear(); poly.AddRange(inn); if (poly.Count < 3) break;
                        }
                    }
                    m.SetVertices(v); if (hasN) m.SetNormals(n); if (hasUv) m.SetUVs(0, uv); if (hasT) m.SetTangents(tg);
                    m.SetTriangles(keep, 0);
                }
            }
            m.SetVertices(v); m.RecalculateBounds(); return m;
        }

        public void Dispose()
        {
            on = false; Wait(); if (homeOpen) UnityEngine.Object.Destroy(homeOpen); group.Dispose(); buffer.Dispose(); spheres.Dispose(); what.Dispose(); state.Dispose(); kinds.Dispose(); shapes.Dispose(); parts.Dispose(); cells.Dispose(); drawn.Dispose(); sample.Dispose();
        }
    }
}
