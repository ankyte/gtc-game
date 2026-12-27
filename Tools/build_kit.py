"""Shared shapes for the prep scripts that model things from scratch (guns.py, station.py). Front is -Y, up is Z, metres."""
rng = np.random.default_rng(7)
if not globals().get('KEEP'):   # a prep script that adds to a download sets KEEP first
    for o in list(sc.objects): bpy.data.objects.remove(o)
def lin(c): return tuple(x ** 2.2 for x in c)
def mat(name, col=(.6, .6, .6), img=None, sub=None, size=None):
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*lin(col), 1); b.inputs['Roughness'].default_value = .7
    if img is not None: n = t.nodes.new('ShaderNodeTexImage'); n.image = img; t.links.new(n.outputs[0], b.inputs['Base Color'])
    if sub: m['sub'] = sub
    return m
def picture(name, a): h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h); q = np.ones((h, w, 4), np.float32); q[..., :3] = np.clip(a, 0, 1); im.pixels.foreach_set(q.ravel()); im.pack(); return im
def smooth_noise(n, cells, seed=0):
    r = np.random.default_rng(seed); g = r.random((cells, cells)); x = np.arange(n) * cells / n; i = x.astype(int); f = x - i; f = f * f * (3 - 2 * f); j = (i + 1) % cells; a = g[np.ix_(i, i)] * (1 - f)[None, :] + g[np.ix_(i, j)] * f[None, :]; b = g[np.ix_(j, i)] * (1 - f)[None, :] + g[np.ix_(j, j)] * f[None, :]; return a * (1 - f)[:, None] + b * f[:, None]
def add(name, bm, m, uv=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    if uv and len(me.vertices):
        c = np.array([v.co for v in me.vertices]); lo, d = c.min(0), np.maximum(c.max(0) - c.min(0), 1e-4); u = me.uv_layers.new(name='UVMap')
        for p in me.polygons:
            ax = max(range(3), key=lambda k: abs(p.normal[k])); a, b = [(1, 2), (0, 2), (0, 1)][ax]
            for l in p.loop_indices: q = c[me.loops[l].vertex_index]; u.uv[l].vector = ((q[a] - lo[a]) / d[a], (q[b] - lo[b]) / d[b])
    return o
def box(lo, hi, m, bevel=.0, seg=2, name='Box'):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); c = [(a + b) / 2 for a, b in zip(lo, hi)]; d = [abs(b - a) for a, b in zip(lo, hi)]
    for v in bm.verts: v.co = Vector([v.co[k] * d[k] + c[k] for k in range(3)])
    if bevel: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(d) * .45), segments=seg, profile=.5, affect='EDGES')
    return add(name, bm, m)
def cyl(a, b, r, m, n=20, r2=None, bevel=0, name='Cyl'):
    a, b = Vector(a), Vector(b); d = b - a; bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=d.length)
    if bevel: bmesh.ops.bevel(bm, geom=[e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-6], offset=bevel, segments=2, profile=.5, affect='EDGES')
    M = Matrix.Translation((a + b) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4(); bm.transform(M); return add(name, bm, m)
def prism(pts, w, m, bevel=.002, x=0, seg=2, name='Prism', taper=None):
    """A side view, as (y, z) points, given thickness w along X."""
    bm = bmesh.new(); A = [bm.verts.new((x - w / 2, y, z)) for y, z in pts]; B = [bm.verts.new((x + w / 2, y, z)) for y, z in pts]; bm.faces.new(A); bm.faces.new(B[::-1]); n = len(pts)
    for i in range(n): bm.faces.new((A[i], B[i], B[(i + 1) % n], A[(i + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel: bmesh.ops.bevel(bm, geom=[e for e in bm.edges if len({round(v.co.x, 5) for v in e.verts}) == 1], offset=bevel, segments=seg, profile=.5, affect='EDGES')
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); return add(name, bm, m)
def tube(path, r, m, n=8, name='Tube'):
    """A round bar along a list of points."""
    for a, b in zip(path, path[1:]): cyl(a, b, r, m, n, name=name)
FONT = None
def text(s, at, size, m, depth=.02, face='-Y', align='CENTER', bold=True, spacing=1):
    global FONT
    if FONT is None:
        p = '/System/Library/Fonts/Supplemental/Arial Bold.ttf'; FONT = bpy.data.fonts.load(p) if os.path.exists(p) else bpy.data.fonts[0] if bpy.data.fonts else False
    c = bpy.data.curves.new('t', 'FONT'); c.body = s; c.size = size; c.extrude = depth / 2; c.align_x = align; c.align_y = 'CENTER'; c.resolution_u = 3; c.space_character = spacing
    if FONT: c.font = FONT
    o = bpy.data.objects.new('t', c); sc.collection.objects.link(o); bpy.context.view_layer.update(); me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o)
    rot = {'-Y': (math.pi / 2, 0, 0), '+Y': (math.pi / 2, 0, math.pi), '+X': (math.pi / 2, 0, math.pi / 2), '-X': (math.pi / 2, 0, -math.pi / 2)}[face]; from mathutils import Euler
    me.transform(Matrix.Translation(at) @ Euler(rot).to_matrix().to_4x4()); me.materials.clear(); me.materials.append(m); q = bpy.data.objects.new('Text', me); sc.collection.objects.link(q); return q
def mark(name, at): o = bpy.data.objects.new('Mark_' + name, None); o.location = at; sc.collection.objects.link(o)
