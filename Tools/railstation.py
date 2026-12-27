"""Prep for convert.py: the downloaded train shed becomes Dabba Junction. Brought to metres, its track bed widened for two broad-gauge tracks, the roof kept in
proportion, a way in cut through both long walls, and boards, lamps, a ticket counter and ramps added. Works in metres; the tracks run along X here, `turn` lays them along Y."""
KEEP = True; exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_kit.py')).read())
BD = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Map', 'photos', 'boards'); TX = os.path.join(root, 'textures')
DROP = {'Cube.004', 'Cube.273', 'Cube.010', 'Cube.049', 'Cube.050', 'Cube.053', 'Cube.071'}; KX, X0 = .22, 192.5
def fy(y): return np.where(y > 9.1, 4.05 + (y - 9.1) * .25, np.where(y < -15.3, -4.05 + (y + 15.3) * .25, (y + 3.1) * .332))
def fz(z): return np.where(z < 25, (z - 2.5) * .36, 8.1 + (z - 25) * .18)
LIM = {'Cube.021': 3600, 'Cube.032': 3600, 'Cube.005': 1800, 'Cylinder.007': 1800, 'Cylinder.010': 1500, 'Cylinder.009': 900, 'Cylinder.004': 900, 'Cylinder.011': 700, 'Cylinder.003': 600, 'Cube.031': 1600, 'Cube.033': 1600, 'Cube.028': 1500, 'Cube.075': 1500, 'Cube.027': 1500, 'Cube.073': 1500, 'Cube.068': 1300, 'Cube.069': 1300, 'Cube.079': 1300}
bpy.context.view_layer.update()
for o in list(sc.objects):
    if o.type != 'MESH' or not len(o.data.polygons) or o.name in DROP:
        if o.type == 'MESH': bpy.data.objects.remove(o)
        continue
    o.data = o.data.copy(); o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix(); n = LIM.get(o.name, 420 if o.data.materials and o.data.materials[0].name.startswith(('stair', 'wood')) else 2400); k = len(o.data.polygons)
    if k > n:
        bpy.context.view_layer.objects.active = o; bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.01); bmesh.ops.dissolve_limit(bm, angle_limit=.02, verts=bm.verts, edges=bm.edges); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free(); k = len(o.data.polygons)
        if k > n: d = o.modifiers.new('t', 'DECIMATE'); d.ratio = n / k; bpy.ops.object.modifier_apply(modifier='t')
    # long pieces that cross the track bed need points where the bed starts and ends, or they would shear
    bm = bmesh.new(); bm.from_mesh(o.data)
    for ax, v in ((1, 9.1), (1, -15.3), (2, 25)): no = Vector([float(ax == j) for j in range(3)]); bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=no * v, plane_no=no)
    bm.to_mesh(o.data); bm.free(); c = np.array([v.co for v in o.data.vertices]); c = np.stack([(c[:, 0] - X0) * KX, fy(c[:, 1]), fz(c[:, 2])], 1); o.data.vertices.foreach_set('co', c.astype(np.float32).ravel()); o.data.update()
    # doorways through both long walls, four metres wide
    if np.abs(c[:, 1]).max() > 10 and c[:, 2].min() < 3:
        bm = bmesh.new(); bm.from_mesh(o.data); hit = [f for f in bm.faces if abs(f.calc_center_median().y) > 10.2]
        for ax, v in ((0, -2.4), (0, 2.4), (2, 4.6), (2, .82)): no = Vector([float(ax == j) for j in range(3)]); ff = [f for f in bm.faces if max(abs(v_.co.y) for v_ in f.verts) > 10.2]; bmesh.ops.bisect_plane(bm, geom=ff + list({e for f in ff for e in f.edges}) + list({w for f in ff for w in f.verts}), plane_co=no * v, plane_no=no)
        cut = [f for f in bm.faces if abs((m := f.calc_center_median()).y) > 10.2 and abs(m.x) < 2.4 and .82 < m.z < 4.6]; bmesh.ops.delete(bm, geom=cut, context='FACES'); bm.to_mesh(o.data); bm.free()
        if cut: print('DOOR', o.name, len(cut))
bpy.context.view_layer.update(); ms = [o for o in sc.objects if o.type == 'MESH']; lo, hi = bounds(ms); print('HALL', [round(v, 2) for v in lo], [round(v, 2) for v in hi], sum(len(o.data.polygons) for o in ms)); YL, YH = float(lo.y), float(hi.y)
white, yellow, navy, black, steel, lamp, conc, red, wood = mat('rs white', (.84, .82, .74)), mat('rs yellow', (.95, .74, .08)), mat('rs navy', (.08, .16, .40)), mat('rs black', (.05, .05, .06)), mat('rs steel', (.55, .57, .6), sub='Metal'), mat('rs lamp', (1, .96, .86), sub='Light'), mat('rs concrete', (.56, .54, .50)), mat('rs red', (.60, .11, .08)), mat('rs wood', (.33, .21, .13))
def sheet(img, c, w, h, face, two=True):   # a board: centre, size, the side it faces
    m = mat('bd ' + img, img=bpy.data.images.load(f'{BD}/{img}.png', check_existing=True), size=512); fx, fyy = {'-Y': (1, 0), '+Y': (-1, 0), '-X': (0, -1), '+X': (0, 1)}[face]; n = {'-Y': (0, -1), '+Y': (0, 1), '-X': (-1, 0), '+X': (1, 0)}[face]
    for s in ((1, -1) if two else (1,)):
        bm = bmesh.new(); u = bm.loops.layers.uv.new('UVMap'); p = [(c[0] + s * fx * a * w / 2 + s * n[0] * .055, c[1] + s * fyy * a * w / 2 + s * n[1] * .055, c[2] + b * h / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; f = bm.faces.new([bm.verts.new(q) for q in p])
        for l, q in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))): l[u].uv = q
        me = bpy.data.meshes.new(img); bm.to_mesh(me); bm.free(); me.materials.append(m); sc.collection.objects.link(bpy.data.objects.new('Board', me))
    t = (w / 2 + .05, .045) if fx else (.045, w / 2 + .05); box((c[0] - t[0], c[1] - t[1], c[2] - h / 2 - .05), (c[0] + t[0], c[1] + t[1], c[2] + h / 2 + .05), steel)
PF = .80
for s in (-1, 1):
    ye = s * 4.05; a, b = sorted((ye, ye + s * .55)); box((-45, a, PF - .02), (43, b, PF + .025), yellow)   # yellow line to stand behind
    a, b = sorted((ye, ye + s * .25)); box((-45, a, .02), (43, b, PF - .02), conc)
    for x0, x1, zz in ((-45.2, -51, 1), (45.1, 51, 1)):   # ramps down to the ground at both platform ends
        a, b = sorted((s * 4.3, s * 11.6)); bm = bmesh.new(); v = [bm.verts.new(p) for p in ((x0, a, PF), (x0, b, PF), (x1, b, .02), (x1, a, .02), (x0, a, 0), (x0, b, 0))]; bm.faces.new((v[0], v[1], v[2], v[3])); bm.faces.new((v[0], v[3], v[4])); bm.faces.new((v[1], v[5], v[2])); add('Ramp', bm, conc)
    for x in (-34, 0, 34):   # the yellow name boards
        y = s * 7.6; [cyl((x + k * 1.35, y, PF), (x + k * 1.35, y, PF + 3.0), .05, black, 8) for k in (-1, 1)]; sheet('rail_name', (x, y, PF + 2.35), 3.3, 1.03, '-Y' if s > 0 else '+Y')
    for x in (-22, -9, 9, 22): sheet(f'rail_pf{1 if s > 0 else 2}', (x, s * 6.6, PF + 3.6), 1.5, .75, '-X'); [cyl((x, s * 6.6 + k * .6, PF + 3.97), (x, s * 6.6 + k * .6, PF + 6.2), .02, black, 5) for k in (-1, 1)]
    for i in range(11): x = -40 + i * 8; box((x - .75, s * 6.2 - .07, PF + 4.35), (x + .75, s * 6.2 + .07, PF + 4.43), lamp); box((x - .8, s * 6.2 - .1, PF + 4.43), (x + .8, s * 6.2 + .1, PF + 4.5), white); cyl((x, s * 6.2, PF + 4.5), (x, s * 6.2, PF + 7), .015, black, 5)
    # the way in: portal, steps, name over the door
    yo = YH if s > 0 else YL; face = '+Y' if s > 0 else '-Y'; a, b = sorted((yo - s * 7.2, yo + s * .35))
    for k in (-1, 1): p, q = sorted((k * 2.4, k * 2.75)); box((p, a, PF), (q, b, 4.6), white); box((p - .02, a, PF), (q + .02, b, PF + .9), red)
    box((-2.75, a, 4.6), (2.75, b, 4.95), white); a, b = sorted((yo - s * 7.2, yo + s * 1.2)); box((-2.75, a, .0), (2.75, b, PF), conc)
    for i in range(3): a, b = sorted((yo + s * (1.2 + .38 * i), yo + s * (1.2 + .38 * (i + 1)))); box((-2.75, a, 0), (2.75, b, PF - .2 * (i + 1)), conc)
    a, b = sorted((yo - s * .1, yo + s * 2.6)); box((-5.2, a, 4.95), (5.2, b, 5.15), white, .02); [box((k * 4.8 - .18, yo + s * 2.2 - .18, 0), (k * 4.8 + .18, yo + s * 2.2 + .18, 4.95), white, .02) for k in (-1, 1)]; [box((k * 4.8 - .2, yo + s * 2.2 - .2, 0), (k * 4.8 + .2, yo + s * 2.2 + .2, 1.0), red) for k in (-1, 1)]
    sheet('rail_front', (0, yo + s * 2.55, 6.05), 9.4, 1.76, face, False); [box((k * 2.6 - .5, yo + s * 1.3 - .12, 4.86), (k * 2.6 + .5, yo + s * 1.3 + .12, 4.94), lamp) for k in (-1, 1)]
    # ticket counter and a bench wall inside
    y = s * 10.05; a, b = sorted((y - s * 1.0, y + s * .3)); box((5.2, a, PF), (9.4, b, PF + 2.7), navy, .02); box((5.0, a - .1, PF + 2.7), (9.6, b + .1, PF + 2.85), white, .02); ya = y - s * 1.03
    for i in range(3): x = 5.95 + i * 1.35; p, q = sorted((ya, ya + s * .06)); box((x - .45, p, PF + 1.0), (x + .45, q, PF + 1.9), black); p, q = sorted((ya - s * .25, ya + s * .05)); box((x - .5, p, PF + .95), (x + .5, q, PF + 1.0), wood)
    sheet('rail_ticket', (7.3, ya - s * .06, PF + 2.36), 2.4, .6, '-Y' if s > 0 else '+Y', False)
mark('InA', (0, YL + 5, PF)); mark('InB', (0, YH - 5, PF)); mark('GateA', (0, YL - 3.4, 0)); mark('GateB', (0, YH + 3.4, 0)); mark('TicketA', (7.3, -8.3, PF)); mark('TicketB', (7.3, 8.3, PF)); mark('Mid', (0, 0, 0)); mark('EndA', (-45, 0, 0)); mark('EndB', (43, 0, 0))
bpy.context.view_layer.update()
