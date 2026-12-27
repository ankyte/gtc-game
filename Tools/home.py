"""Prep for convert.py: furnishes the downloaded farmhouse interior as the player's home.
The download has greyscale textures only, so every object is given a colour here. Adds floor, ceiling, windows, lamps and a bed."""
rng = np.random.default_rng(4); TX = os.path.join(root, 'textures')
def mat(name, col=None, img=None, nrm=None, tint=None, sub=None):
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']
    if col: b.inputs['Base Color'].default_value = (*[c ** 2.2 for c in col], 1)
    if img:
        n = t.nodes.new('ShaderNodeTexImage'); n.image = img if not isinstance(img, str) else bpy.data.images.load(os.path.join(TX, img), check_existing=True); t.links.new(n.outputs[0], b.inputs['Base Color'])
        if nrm: q = t.nodes.new('ShaderNodeTexImage'); q.image = bpy.data.images.load(os.path.join(TX, nrm), check_existing=True); z = t.nodes.new('ShaderNodeNormalMap'); t.links.new(q.outputs[0], z.inputs['Color']); t.links.new(z.outputs[0], b.inputs['Normal'])
    if tint: m['tint'] = tint
    if sub: m['sub'] = sub
    return m
def picture(name, a):
    h = a.shape[0]; im = bpy.data.images.new(name, h, h); q = np.ones((h, h, 4), np.float32); q[..., :3] = np.clip(a, 0, 1); im.pixels.foreach_set(q.ravel()); im.pack(); return im
def G(k, tint, name=None):
    f = {1: 'Group_1_Group_1_BaseColor_BW', 2: 'Group_2_Group_2_BaseColor_BW', 3: 'Group_3_Group_3_BaseColor_BW', 4: 'Group_4_Group_4_BaseColorBW'}[k]; return mat(name or f'G{k}', img=f + '.png', nrm=f'Group_{k}_Group_{k}_Normal.png', tint=tint)
def new(name, me, m): me.materials.clear(); me.materials.append(m); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); return o
def tiles(name, x0, x1, y0, y1, z, size, m, up=True):
    v, f, uv = [], [], []; nx, ny = round((x1 - x0) / size), round((y1 - y0) / size)
    for i in range(nx):
        for j in range(ny):
            k = len(v); X, Y = [x0 + (x1 - x0) * (i + d) / nx for d in (0, 1)], [y0 + (y1 - y0) * (j + d) / ny for d in (0, 1)]; v += [(X[0], Y[0], z), (X[1], Y[0], z), (X[1], Y[1], z), (X[0], Y[1], z)]; f.append((k, k + 1, k + 2, k + 3) if up else (k + 3, k + 2, k + 1, k)); uv += [(0, 0), (1, 0), (1, 1), (0, 1)] if up else [(0, 1), (1, 1), (1, 0), (0, 0)]
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); u = me.uv_layers.new(name='UVMap'); u.uv.foreach_set('vector', np.array(uv, np.float32).ravel()); return new(name, me, m)
def box(name, lo, hi, m, bevel=.02, seg=2, sub=0, shape=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); c = [(a + b) / 2 for a, b in zip(lo, hi)]; d = [b - a for a, b in zip(lo, hi)]
    for v in bm.verts: v.co = Vector([v.co[k] * d[k] + c[k] for k in range(3)])
    if bevel: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=seg, profile=.5, affect='EDGES')
    if sub: bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > .12], cuts=sub, use_grid_fill=True)
    if shape:
        for v in bm.verts: v.co = Vector(shape(*v.co))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    u = me.uv_layers.new(name='UVMap')
    for p in me.polygons:   # flat projection over the whole box, top view first
        ax = max(range(3), key=lambda k: abs(p.normal[k])); a, b = [(1, 2), (0, 2), (0, 1)][ax]
        for l in p.loop_indices: q = me.vertices[me.loops[l].vertex_index].co; u.uv[l].vector = ((q[a] - lo[a]) / d[a], (q[b] - lo[b]) / d[b])
    return new(name, me, m)

# ---- what goes: the rifle, bottles, the stairs, and the room behind the closed door
DROP = r'Rifle|Beer|Ash_Tray|Stair|^Plane018|^Box(242|110|160|088|239|107|106|108|109)$|Cylinder055|Cubards|^Door00[6]|Door_Frame008|Sphere002'
for o in list(sc.objects):
    if o.type == 'MESH' and re.search(DROP, o.name): bpy.data.objects.remove(o)

# ---- colours, by object
wood, dark, steel = mat('wood', (.42, .24, .12)), mat('dark wood', (.27, .15, .08)), mat('steel', (.72, .73, .74), sub='Metal'); brass = mat('brass', (.72, .55, .22), sub='Metal'); china = mat('china', (.9, .88, .82))
FLAT = [(r'^Cylinder056', mat('rug a', (.45, .13, .1))), (r'^Cylinder057', mat('rug b', (.16, .27, .33))), (r'Clock.*(Arrow|Weight|weight)', brass), (r'Grandfather', dark), (r'Box_Disc|Box_Handle', steel), (r'music_Box', mat('music box', (.5, .27, .12))), (r'Cylinder039|Cylinder034|Cylinder046', mat('plate a', (.17, .33, .5))), (r'Cylinder040|Cylinder036|Cylinder043', mat('plate b', (.72, .36, .16))), (r'Cylinder0(35|37|41)', china),
        (r'Glass_Cups|M_Jar_00', mat('glassware', (.7, .76, .74), sub='Glass')), (r'Jar_Lid', wood), (r'Pasta', mat('pasta', (.85, .66, .3))), (r'Rice', china), (r'Tea_Cup|Ceramic|Cabinet_Objects', china), (r'^Door00', mat('door', (.15, .33, .31))), (r'Door_Frame', mat('door frame', (.3, .2, .12))),
        (r'Cylinder030|Object01[01]|Cylinder031|Cylinder047|Torus014|Cylinder033', steel), (r'Cylinder032', steel), (r'Cylinder05[1-4]', mat('mug', (.75, .5, .15))), (r'Cylinder048', dark), (r'^Box065', mat('paper', (.86, .82, .7))), (r'^Box067', mat('tin a', (.75, .2, .14))), (r'^Box068', mat('tin b', (.86, .66, .16))), (r'^Box069', mat('tin c', (.16, .42, .32))), (r'^Box07[01]', mat('tin d', (.2, .36, .55))), (r'^Box07[34]', mat('board', (.55, .35, .18))), (r'^Box(098|104|105|234|235)', brass), (r'^Box(099|100|101)', dark), (r'^Box250', wood)]
for o in sc.objects:
    if o.type != 'MESH': continue
    g = [m.name for m in o.data.materials if m]; n = o.name; c = next((m for r, m in FLAT if re.search(r, n)), None)
    if 'Group_1' in g: m = G(1, [1.5, 1.42, 1.28])
    elif 'Group_2' in g: m = G(2, [2.3, 1.42, .82])
    elif 'Group_3' in g: m = G(3, [2.0, 1.25, .75], 'G3 frame') if 'Window' in n else G(3, [1.5, 1.86, 1.72])
    elif 'Group_4' in g: m = G(4, [3.0, .95, .5], 'G4 curtain') if 'Curtain' in n else G(4, [2.1, 1.3, .75])
    else: m = c or wood
    if len(o.data.materials) == 0: o.data.materials.append(m)
    for i in range(len(o.data.materials)): o.data.materials[i] = m

# ---- floor: cream cement tiles with a small maroon diamond where four meet
n = 512; y, x = np.mgrid[0:n, 0:n] / n; c = 2; u, v = (x * c) % 1, (y * c) % 1; ix, iy = (x * c).astype(int), (y * c).astype(int); a = np.empty((n, n, 3)); a[:] = (.8, .74, .62); a *= (1 + .05 * np.sin(ix * 7 + iy * 13 + 1))[..., None]; a *= (1 + rng.normal(0, .018, (n, n)))[..., None]; e = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v)); dia = np.minimum(u, 1 - u) + np.minimum(v, 1 - v); a[dia < .2] = (.45, .14, .11); a[(e < .009) | (abs(dia - .2) < .009)] = (.5, .46, .4)
X0, X1, Y0, Y1, Z0, Z1 = -5.12, 3.32, 8.98, 19.06, .1, 2.5
tiles('Floor', X0, X1, Y0, Y1 + .6, Z0, 1.0, mat('floor tiles', img=picture('floor', a))); tiles('Ceiling', X0 - .3, X1 + .3, Y0 - .3, Y1 + .9, Z1, 3, mat('ceiling', (.86, .85, .8)), False)
# ---- daylight behind the windows
pane = mat('pane', (1, 1, 1), sub='Pane')
for i, (lo, hi) in enumerate([((-5.0, 16.4, .8), (-4.99, 17.7, 2.4)), ((1.6, 8.93, .8), (2.9, 8.94, 2.4)), ((-.4, 8.93, .8), (.9, 8.94, 2.4)), ((3.36, 17.0, 1.1), (3.37, 18.1, 2.4))]): box(f'Pane{i}', lo, hi, pane, 0)
for i, (x, y0, y1, z0, z1, h) in enumerate([(-4.96, 16.46, 17.64, .95, 2.3, 0), (9.0, 1.7, 2.8, .95, 2.3, 1), (9.0, -.3, .8, .95, 2.3, 1)]):   # window bars, as every ground floor has
    f = mat('door frame'); P = (lambda t, s, z, w: ((x - s, t - w, z), (x + s, t + w, z))) if not h else (lambda t, s, z, w: ((t - w, x - s, z), (t + w, x + s, z)))
    for k in range(6): t = y0 + (y1 - y0) * k / 5; a_, b_ = P(t, .012, 0, .012); box(f'Bar{i}{k}', (a_[0], a_[1], z0), (b_[0], b_[1], z1), f, 0)
    for z in (z0, (z0 + z1) / 2, z1): a_, b_ = P((y0 + y1) / 2, .014, 0, (y1 - y0) / 2); box(f'Rail{i}{z}', (a_[0], a_[1], z - .014), (b_[0], b_[1], z + .014), f, 0)
# ---- a proper bed in the alcove where the stairs were
s = np.linspace(0, 1, 256, endpoint=False); q = np.empty((256, 256, 3)); q[:] = (.68, .13, .12)
for k in range(256):
    f = (s[k] * 8) % 1
    if f < .1 or .2 < f < .26: q[k, :] = q[k, :] * .35 + np.array((.93, .8, .5)) * .65
    if .55 < f < .75: q[:, k] = q[:, k] * .45 + np.array((.08, .16, .3)) * .55
    if f > .93: q[:, k] = q[:, k] * .4 + np.array((.95, .85, .6)) * .6
q *= (1 + rng.normal(0, .05, (256, 256)))[..., None]; bx, by = -2.88, 9.16; W, Ln = 1.02, 1.98
box('BedHead', (bx, by, .1), (bx + W, by + .06, 1.05), wood, .02); box('BedFoot', (bx, by + Ln, .1), (bx + W, by + Ln + .06, .7), wood, .02)
for i, x_ in enumerate((bx, bx + W - .05)): box(f'BedSide{i}', (x_, by, .3), (x_ + .05, by + Ln, .46), wood, .01)
box('Mattress', (bx + .03, by + .06, .4), (bx + W - .03, by + Ln, .6), mat('sheet', (.88, .85, .76)), .05, 3)
def fold(x, y, z): t = (z - .3) / .4; return (x + .012 * math.sin(y * 9), y + .02 * math.sin(x * 7), z + (.014 * math.sin(x * 11 + y * 5) + .01 * math.sin(y * 17) if t > .7 else 0))
box('Blanket', (bx + .0, by + .72, .34), (bx + W, by + Ln - .01, .645), mat('blanket', img=picture('blanket', q)), .04, 3, 5, fold)
def puff(x, y, z): cx, cy = bx + W / 2, by + .32; k = max(0, 1 - ((x - cx) / .38) ** 4) * max(0, 1 - ((y - cy) / .22) ** 4); return (x, y, .66 + (z - .66) * (.25 + .75 * k ** .5))
box('Pillow', (bx + .15, by + .12, .56), (bx + W - .15, by + .52, .76), mat('pillow', (.93, .91, .86)), .05, 3, 5, puff)
# ---- bare bulbs, and the places the game needs
LAMP = [(-2.9, 16.9), (1.0, 15.0), (.7, 11.6), (-1.95, 12.3)]
for i, (x_, y_) in enumerate(LAMP):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=9, radius=.05); [setattr(v, 'co', v.co + Vector((x_, y_, 2.2))) for v in bm.verts]; me = bpy.data.meshes.new('Bulb'); bm.to_mesh(me); bm.free(); new(f'Bulb{i}', me, mat('bulb', (1, 1, 1), sub='Light')); box(f'Cord{i}', (x_ - .006, y_ - .006, 2.25), (x_ + .006, y_ + .006, 2.5), dark, 0); box(f'Cap{i}', (x_ - .02, y_ - .02, 2.24), (x_ + .02, y_ + .02, 2.3), dark, 0)
for n_, p_ in [('Door', (-4.35, 14.2, .1)), ('Bed', (-1.5, 10.6, .1)), ('BedLook', (-1.5, 14.0, .1)), ('Music', (-4.45, 18.4, 1.0))] + [(f'Lamp{i}', (x_, y_, 2.1)) for i, (x_, y_) in enumerate(LAMP)]:
    o = bpy.data.objects.new('Mark_' + n_, None); o.location = p_; sc.collection.objects.link(o)
bpy.context.view_layer.update()
