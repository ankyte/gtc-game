"""Prep for convert.py: turns the downloaded white van into a Ghee Town police van, navy with a yellow band, and gives it its own lettering."""
def mm(n, c): m = bpy.data.materials.new(n); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*c, 1); return m
yel, wht = mm('van yellow', (.80, .48, .02)), mm('van white', (.85, .85, .82))
def slab(lo, hi, m): bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); [setattr(v, 'co', Vector([(v.co[k] + .5) * (hi[k] - lo[k]) + lo[k] for k in range(3)])) for v in bm.verts]; bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new('Band'); bm.to_mesh(me); bm.free(); me.materials.append(m); o = bpy.data.objects.new('Band', me); sc.collection.objects.link(o)
p = '/System/Library/Fonts/Supplemental/Arial Bold.ttf'; font = bpy.data.fonts.load(p) if os.path.exists(p) else None
def word(s, at, size, rot, m):
    c = bpy.data.curves.new('t', 'FONT'); c.body = s; c.size = size; c.extrude = .006; c.align_x = 'CENTER'; c.align_y = 'CENTER'; c.resolution_u = 3
    if font: c.font = font
    o = bpy.data.objects.new('t', c); sc.collection.objects.link(o); bpy.context.view_layer.update(); me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o); from mathutils import Euler; me.transform(Matrix.Translation(at) @ Euler(rot).to_matrix().to_4x4()); me.materials.clear(); me.materials.append(m); q = bpy.data.objects.new('Word', me); sc.collection.objects.link(q)
R = math.pi / 2
for s in (-1, 1): slab((s * 1.150, -1.35, 1.18) if s > 0 else (-1.172, -1.35, 1.18), (1.172, 2.90, 1.36) if s > 0 else (-1.150, 2.90, 1.36), yel); word('POLICE', (s * 1.17, .75, 1.95), .62, (R, 0, s * R), wht)
slab((-1.06, -2.475, 2.33), (1.06, -2.40, 2.63), mm('van navy', (.02, .035, .09))); word('GHEE TOWN POLICE', (0, -2.48, 2.48), .24, (R, 0, 0), wht)
slab((-1.10, 2.93, 1.18), (1.10, 2.985, 1.36), yel); word('POLICE', (0, 2.99, 2.2), .42, (R, 0, math.pi), wht); bpy.context.view_layer.update()
