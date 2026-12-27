"""Prep for convert.py: the downloaded hospital, cut down to the building and its forecourt, with a name board. Front ends up at -Y."""
KEEP = True; exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_kit.py')).read())
K = .5   # its storeys are six units high
for o in list(sc.objects):
    if o.type != 'MESH': continue
    bpy.context.view_layer.update(); o.data = o.data.copy(); o.data.transform(o.matrix_world); o.matrix_world = Matrix(); bm = bmesh.new(); bm.from_mesh(o.data)
    g = lambda: bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=g(), plane_co=(-17.5, 0, 0), plane_no=(-1, 0, 0), clear_outer=True)
    bmesh.ops.bisect_plane(bm, geom=g(), plane_co=(19.5, 0, 0), plane_no=(1, 0, 0), clear_outer=True); bm.to_mesh(o.data); bm.free()
    if not len(o.data.polygons): bpy.data.objects.remove(o); continue
    o.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'Z') @ Matrix.Scale(K, 4))
for m in bpy.data.materials:   # the download is pure white: warmer, weathered paint, and darkness behind the windows
    b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.node_tree else None
    if not b: continue
    s_ = b.inputs['Base Color']; c = tuple(s_.default_value[:3])
    if not s_.is_linked and max(c) < .02: m['sub'] = 'Glass'
    elif not s_.is_linked and min(c) > .7: s_.default_value = (.60, .57, .47, 1)
    elif s_.is_linked and 'Plaster' in str(getattr(s_.links[0].from_node, 'image', '')): m['tint'] = (.98, .93, .80)
for o in list(sc.objects):
    if o.type == 'MESH' and o.name == 'Texto': bpy.data.objects.remove(o)
k = K / .55; dark = mat('hs dark', (.05, .07, .08), sub='Glass'); blue, letter, red = mat('hs blue', (.10, .30, .42)), mat('hs letter', (.90, .90, .86)), mat('hs red', (.72, .06, .05)); q = lambda *v: tuple(x * k for x in v)
box(q(-.4, -.54, 5.1), q(26.9, -.52, 16.3), dark); box(q(-.4, 7.01, 5.1), q(26.9, 7.03, 16.3), dark)   # panes
box(q(-2.45, -1.98, 3.02), q(35.95, -1.9, 4.98), blue, .01); text('GHEE TOWN GENERAL HOSPITAL', q(5.2, -1.99, 4.15), .88, letter); text('CASUALTY  24 HRS', q(24.5, -1.99, 4.05), .8, letter); text('GHEE TOWN MUNICIPAL CORPORATION', q(5.2, -1.99, 3.4), .32, letter)
box(q(4.2, -1.88, .02), q(4.9, -1.2, .3), blue, .02)
mark('Desk', q(2.6, -3.6, 0)); mark('Wake', q(3.6, -5.2, 0)); mark('Gate', q(9, -11.2, 0)); bpy.context.view_layer.update()
MS = [o for o in sc.objects if o.type == 'MESH']; lo, hi = bounds(MS); print('HOSPITAL', [round(v, 2) for v in lo], [round(v, 2) for v in hi])
c = Matrix.Translation((-(lo.x + hi.x) / 2, 0, -.0))
