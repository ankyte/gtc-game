"""Prep for convert.py: small jobs on the second lot of downloads (phone, thelas, slum huts, divider, kite, engine ...). Each model has its own section."""
KEEP = True; exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_kit.py')).read())
MS = lambda: [o for o in sc.objects if o.type == 'MESH' and len(o.data.polygons)]
def rid(pred):
    for o in list(sc.objects):
        if o.type == 'MESH' and pred(o): bpy.data.objects.remove(o)
def bake(o):   # its own copy of the mesh, with the transform applied
    bpy.context.view_layer.update(); o.data = o.data.copy(); o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix(); return o
def thin(o, n):
    k = len(o.data.polygons)
    if k > n: d = o.modifiers.new('t', 'DECIMATE'); d.ratio = n / k; bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.modifier_apply(modifier='t')
def balls(c, r, n, spread, m, seed=0, squash=1.):   # a heap of fruit
    q = np.random.default_rng(seed); bm = bmesh.new()
    for i in range(n):
        a = i * 2.39996; k = math.sqrt((i + .5) / n); h = (1 - k) * spread * .75; t = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r * q.uniform(.9, 1.1)); M = Matrix.Translation((c[0] + k * spread * math.cos(a) + q.normal(0, r * .1), c[1] + k * spread * math.sin(a) + q.normal(0, r * .1), c[2] + r * .8 + h)) @ Matrix.Diagonal((1, 1, squash, 1)); bmesh.ops.transform(bm, matrix=M, verts=t['verts'])
    return add('Heap', bm, m)
if ID == 'Phone':
    s = max((o for o in MS()), key=lambda o: len(o.data.polygons)); n = Vector()
    for o in MS():
        for p in o.data.polygons:
            m = o.data.materials[p.material_index] if o.data.materials else None; b = next((x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'), None) if m and m.node_tree else None
            if b and max(b.inputs['Base Color'].default_value[:3]) < .1 and p.area > 0: n += (o.matrix_world.to_3x3() @ p.normal) * p.area
    q = n.normalized().rotation_difference(Vector((0, -1, 0))).to_matrix().to_4x4()
    for o in MS(): bake(o); o.data.transform(q)
elif ID == 'Kite':
    rid(lambda o: o.name.startswith('shadow')); [bpy.data.objects.remove(o) for o in list(sc.objects) if o.type == 'ARMATURE']
    dark, mid, pale, beak = mat('kt dark', (.13, .095, .07)), mat('kt mid', (.27, .19, .13)), mat('kt pale', (.46, .36, .25)), mat('kt beak', (.55, .46, .2))
    for o in MS():
        o.modifiers.clear(); bake(o); me = o.data; me.materials.clear(); [me.materials.append(m) for m in (dark, mid, pale, beak)]; w = max(abs(v.co.x) for v in me.vertices); ys = [v.co.y for v in me.vertices]; y0, y1 = min(ys), max(ys)
        for p in me.polygons: x = abs(p.center.x) / w; p.material_index = 0 if x > .62 else 2 if .40 < x <= .62 and p.normal.z < 0 else 3 if p.center.y < y0 + .05 * (y1 - y0) else 1
elif ID.startswith('Thela'):
    fz = [bake(o) for o in MS()]; bpy.context.view_layer.update(); lo, hi = bounds(fz); X0, X1, Y0, Y1, Z = lo.x + .42, hi.x - .08, lo.y + .1, hi.y - .1, hi.z - .11; L_, W_ = X1 - X0, Y1 - Y0
    wood, steel, rope = mat('th wood', (.40, .28, .17)), mat('th steel', (.55, .56, .57), sub='Metal'), mat('th rope', (.55, .45, .30)); P = lambda u, v: (X0 + u * L_, Y0 + v * W_)
    def pole(u, v, h, r=.018): x, y = P(u, v); cyl((x, y, Z), (x, y, Z + h), r, wood, 6)
    def umbrella(u, v, h, r, cols):
        x, y = P(u, v); pole(u, v, h); n = 16
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; bm = bmesh.new(); c = [bm.verts.new((x, y, Z + h + .02)), bm.verts.new((x + r * math.cos(a), y + r * math.sin(a), Z + h - r * .34)), bm.verts.new((x + r * math.cos(b), y + r * math.sin(b), Z + h - r * .34)), bm.verts.new((x + r * math.cos(b), y + r * math.sin(b), Z + h - r * .34 - .09)), bm.verts.new((x + r * math.cos(a), y + r * math.sin(a), Z + h - r * .34 - .09))]
            bm.faces.new((c[0], c[1], c[2])); bm.faces.new((c[1], c[4], c[3], c[2])); d = [bm.verts.new(v.co - Vector((0, 0, .012))) for v in c]; bm.faces.new((d[0], d[2], d[1])); bm.faces.new((d[1], d[2], d[3], d[4])); me = bpy.data.meshes.new('u'); bm.to_mesh(me); bm.free(); me.materials.append(cols[(i // 2) % len(cols)]); sc.collection.objects.link(bpy.data.objects.new('Umbrella', me))
    def scale_(u, v): x, y = P(u, v); box((x - .13, y - .11, Z), (x + .13, y + .11, Z + .12), mat('th scale', (.75, .74, .70)), .015); box((x - .15, y - .13, Z + .16), (x + .15, y + .13, Z + .18), steel, .005); cyl((x, y, Z + .12), (x, y, Z + .16), .03, steel, 8)
    def crate(u, v, col, l=.44, w=.34): x, y = P(u, v); c = mat('th crate' + str(col), col); box((x - l / 2, y - w / 2, Z), (x + l / 2, y + w / 2, Z + .03), c); [box((x + a - (l / 2 if b else .009), y + b - (.009 if b else w / 2), Z + z0), (x + a + (l / 2 if b else .009), y + b + (.009 if b else w / 2), Z + z1), c) for a, b in ((-l / 2, 0), (l / 2, 0), (0, -w / 2), (0, w / 2)) for z0, z1 in ((0, .06), (.078, .125))]; return x, y, Z + .11   # an open plastic crate with a slot in its walls
    if ID in ('ThelaFruit', 'ThelaVeg'):   # real produce from the fruit and vegetable pack, laid out piece by piece; from afar the same pieces with fewer faces
        for o in fz: thin(o, max(24, int(len(o.data.polygons) * .42)))
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=find_src('free-fruits-and-vegetables-pack-cs2', '.glb')); GOODS = {}
        for o in [o for o in bpy.data.objects if o not in before]:
            if o.type == 'MESH': bake(o); l, h = bounds([o]); o.data.transform(Matrix.Translation(-(l + h) / 2)); GOODS[o.name] = o
            else: bpy.data.objects.remove(o)
        SEEDS = np.random.default_rng(11)
        def goods(kind, n, far): o = GOODS[kind].copy(); o.data = GOODS[kind].data.copy(); sc.collection.objects.link(o); thin(o, far if n is None else n); return o
        def lay(kind, spots, near, far):   # spots: one matrix for every piece
            for n, only_ in ((near, 'lod0'), (far, 'lod1')):
                one = goods(kind, n, far); src = one.data; bm = bmesh.new()
                for M in spots: k0 = len(bm.verts); bm.from_mesh(src); bm.verts.ensure_lookup_table(); bmesh.ops.transform(bm, matrix=M, verts=bm.verts[k0:])
                me = src.copy(); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('Goods ' + kind + only_, me); o['only'] = only_; sc.collection.objects.link(o); bpy.data.objects.remove(one)
        def mound(x, y, z, rx, ry, h, col):   # what shows between the pieces
            bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=1); bmesh.ops.transform(bm, matrix=Matrix.Translation((x, y, z)) @ Matrix.Diagonal((rx, ry, h, 1)), verts=bm.verts); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < z], context='FACES'); add('Mound', bm, mat('th fill' + str(col), col))
        def heap(kind, x, y, z, rx, ry, n, h, near, far, col, tilt=1., size=1.):
            r = min(GOODS[kind].dimensions) / 2 * size; q = SEEDS; mound(x, y, z, rx * .95, ry * .95, h * .9, col); spots = []
            for i in range(n):
                a = i * 2.39996 + n; k = math.sqrt((i + .5) / n); up = h * (1 - k ** 2.2); d = Vector((k * rx * math.cos(a), k * ry * math.sin(a), 0)); lean = Vector((d.x / rx, d.y / ry, 0)) * h * 1.2
                spots.append(Matrix.Translation((x + d.x, y + d.y, z + r * .8 + up)) @ Matrix.Rotation(q.uniform(-tilt, tilt), 4, 'X') @ Matrix.Rotation(q.uniform(-tilt, tilt), 4, 'Y') @ Matrix.Rotation(q.uniform(0, 6.283), 4, 'Z') @ Matrix.Scale(size * q.uniform(.9, 1.08), 4))
            lay(kind, spots, near, far)
    if ID == 'ThelaFruit':
        q = SEEDS; hands = []; n = 8   # bananas by the hand: stalks together, bellies up
        for row, (dy, up, m) in enumerate(((-.36, 0, 4), (-.12, 0, 4), (.12, 0, 4), (.36, 0, 4), (-.24, .085, 3), (0, .085, 3), (.24, .085, 3), (-.1, .165, 2), (.12, .165, 2))):
            for c in range(m):
                at = Matrix.Translation((X0 + .10 + (4 - m) * .125 + .25 * c + q.normal(0, .012), (Y0 + Y1) / 2 + dy + q.normal(0, .012), Z + .045 + up)) @ Matrix.Rotation((math.pi if row % 2 else 0) + q.normal(0, .16), 4, 'Z')
                for j in range(n): f = (j - (n - 1) / 2); hands.append(at @ Matrix.Translation((.10, f * .005 + q.normal(0, .002), .012 - abs(f) * .004 + q.normal(0, .003))) @ Matrix.Rotation(f * -.15 + q.normal(0, .03), 4, 'Z') @ Matrix.Rotation(f * -.17, 4, 'X') @ Matrix.Rotation(q.normal(0, .05), 4, 'Y') @ Matrix.Translation((-.10, f * .013, 0)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
        lay('banana', hands, 56, 10); mx, my = X1 - .47, (Y0 + Y1) / 2; spots = []   # watermelons, stacked as on every summer street
        for lay_, (nx, ny, up) in enumerate(((3, 4, 0), (2, 3, .19), (1, 2, .36))):
            for i in range(nx):
                for j in range(ny): s_ = q.uniform(.74, .84); spots.append(Matrix.Translation((mx + (i - (nx - 1) / 2) * .275 + q.normal(0, .006), my + (j - (ny - 1) / 2) * .27 + q.normal(0, .006), Z + .125 + up)) @ Matrix.Rotation(q.uniform(0, 6.28), 4, 'Z') @ Matrix.Rotation(q.uniform(-1.2, 1.2), 4, 'X') @ Matrix.Scale(s_, 4))
        lay('watermelon', spots, 260, 44)
        umbrella(.52, .5, 1.42, 1.12, (mat('um a', (.10, .36, .62)), mat('um b', (.90, .86, .74)), mat('um c', (.74, .12, .10)))); scale_(.52, .13)
    elif ID == 'ThelaVeg':
        for i, (kind, n, h, near, far, col, tilt, size) in enumerate((('pepper mini', 40, .11, 150, 14, (.16, .22, .06), .8, 1.15), ('onion big', 42, .12, 136, 14, (.28, .10, .13), .9, 1.1), ('cabbage', 9, .13, 190, 40, (.17, .20, .11), .5, .92), ('zuchinni', 0, .1, 130, 16, (.08, .14, .05), 0, 1), ('potato', 46, .12, 112, 12, (.40, .29, .15), .5, 1.15), ('pepper big', 15, .11, 170, 24, (.36, .05, .05), .7, .95))):
            x, y, z = crate(.145 + .335 * (i % 3), .25 + .50 * (i // 3), ((.10, .30, .56), (.62, .14, .10), (.55, .42, .22))[i % 3], .64, .48); z -= .05
            if n: heap(kind, x, y, z, .28, .20, n, h, near, far, col, tilt, size); continue
            mound(x, y, z, .24, .17, .10, col); q = SEEDS; lay(kind, [Matrix.Translation((x + sx * .145 + q.normal(0, .008), y + (j - (m - 1) / 2) * .066, z + .035 + up)) @ Matrix.Rotation((math.pi if q.random() < .5 else 0) + q.normal(0, .09), 4, 'Z') @ Matrix.Rotation(q.uniform(0, 6.28), 4, 'X') for sx in (-1, 1) for m, up in ((6, .02), (4, .075), (2, .12)) for j in range(m)], near, far)
        tarp = mat('th tarp', (.10, .30, .58)); [pole(u, v, 1.25 if v < .5 else 1.45) for u in (.02, .98) for v in (.05, .95)]; bm = bmesh.new(); g_ = [[bm.verts.new((X0 - .15 + (L_ + .3) * i / 8, Y0 - .28 + (W_ + .5) * j / 5, Z + 1.24 + .24 * j / 5 - .07 * math.sin(math.pi * i / 8) - .03 * math.sin(math.pi * i / 2))) for i in range(9)] for j in range(6)]; dn = [[bm.verts.new(v.co - Vector((0, 0, .015))) for v in r] for r in g_]
        for j in range(5):
            for i in range(8): bm.faces.new((g_[j][i], g_[j][i + 1], g_[j + 1][i + 1], g_[j + 1][i])); bm.faces.new((dn[j][i], dn[j + 1][i], dn[j + 1][i + 1], dn[j][i + 1]))
        me = bpy.data.meshes.new('tarp'); bm.to_mesh(me); bm.free(); me.materials.append(tarp); sc.collection.objects.link(bpy.data.objects.new('Tarp', me)); scale_(.965, .5)
    elif ID == 'ThelaFlowers':   # marigold garlands, as in the market photo
        [pole(u, v, 1.35) for u in (.02, .98) for v in (.08, .92)]; cols = [mat('fl' + str(i), c) for i, c in enumerate(((.95, .55, .04), (.96, .75, .10), (.86, .22, .06), (.93, .90, .82), (.80, .16, .34)))]; q = np.random.default_rng(5)
        for v in (.08, .5, .92):
            y = P(0, v)[1]; cyl((X0, y, Z + 1.33), (X1, y, Z + 1.33), .014, wood, 6)
            for i in range(17):
                x = X0 + .06 + (L_ - .12) * i / 16; l = q.uniform(.6, .95); m = cols[(i // 2 + int(v * 4)) % 5]; bm = bmesh.new(); k = 11; ring = []
                for j in range(k + 1): r = .034 if j % 2 else .024; z = Z + 1.32 - l * j / k; ring.append([bm.verts.new((x + r * math.cos(a * math.pi / 2.5), y + r * math.sin(a * math.pi / 2.5), z)) for a in range(5)])
                for a_, b_ in zip(ring, ring[1:]): [bm.faces.new((a_[s], a_[(s + 1) % 5], b_[(s + 1) % 5], b_[s])) for s in range(5)]
                add('Garland', bm, m)
        for i in range(4): balls((*P(.15 + .24 * i, .5), Z), .035, 26, .15, cols[i % 5], 40 + i, .7)
    elif ID == 'ThelaSacks':
        before = set(bpy.data.objects); bpy.ops.wm.fbx_import(filepath=find_src('coffee-bag', '.fbx')); new = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']; [bake(o) for o in new]; [thin(o, int(9000 * len(o.data.polygons) / sum(len(q.data.polygons) for q in new))) for o in new]; l2, h2 = bounds(new); k = 1.15 / max(h2.x - l2.x, h2.y - l2.y); c = (l2 + h2) / 2
        for o in new: o.data.transform(Matrix.Translation((*P(.5, .5), Z - .10)) @ Matrix.Scale(k, 4) @ Matrix.Rotation(math.pi / 2 if h2.y - l2.y > h2.x - l2.x else 0, 4, 'Z') @ Matrix.Translation((-c.x, -c.y, -l2.z)))
        for u in (.06, .94): box((P(u, 0)[0] - .1, Y0 + .1, Z), (P(u, 0)[0] + .1, Y1 - .1, Z + .32), mat('th carton', (.55, .42, .28)), .01)
    if ID in ('ThelaFruit', 'ThelaVeg'): [bpy.data.objects.remove(o) for o in GOODS.values()]
elif ID.startswith('Hut'):   # one hut out of the big slum scene, with everything that stands on it
    name = {'HutBig': 'CHS_hut_BIG', 'HutWood': 'CHS_hut_WOODEN_1', 'HutCorner': 'CHS_hut_corner_4', 'HutRoom': 'CHS_hut_kulisa_8', 'HutLong': 'CHS_hut_WOODEN_kulisa_12'}[ID]; h = sc.objects[name]; bpy.context.view_layer.update(); lo, hi = bounds([h]); pad = 1.3
    def inside(o): l, u = bounds([o]); c = (l + u) / 2; return all(lo[k] - pad < c[k] < hi[k] + pad for k in (0, 1)) and l.x > lo.x - 3 and u.x < hi.x + 3 and l.y > lo.y - 3 and u.y < hi.y + 3 and c.z < hi.z + 3
    keep = {o.name for o in MS() if o == h or (not o.name.startswith('CHS_hut') and inside(o))}; print('HUT', ID, sorted(keep)); rid(lambda o: o.name not in keep)
elif ID.startswith('Slum'):   # the four buildings of the second slum scene
    o = max(MS(), key=lambda o: len(o.data.polygons)); bake(o); B_ = {'SlumA': (-10, 270, 195, 350), 'SlumB': (46, 140, 70, 190), 'SlumC': (141, 251, 90, 190), 'SlumD': (-45, 45.5, 95, 190)}[ID]; bm = bmesh.new(); bm.from_mesh(o.data); seen = set(); bad = []
    for f0 in bm.faces:
        if f0 in seen: continue
        isl = [f0]; seen.add(f0)
        for f in isl:
            for v in f.verts:
                for g in v.link_faces:
                    if g not in seen: seen.add(g); isl.append(g)
        xs = [v.co.x for f in isl for v in f.verts]; ys = [v.co.y for f in isl for v in f.verts]; x, y = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
        if max(xs) - min(xs) > 400 or not (B_[0] < x < B_[1] and B_[2] < y < B_[3]): bad += isl
    bmesh.ops.delete(bm, geom=bad, context='FACES'); bm.to_mesh(o.data); bm.free(); keep = o; rid(lambda q: q != keep)
elif ID in ('Divider', 'DividerEnd'):
    n = ('Cube.009', 'Plane.005') if ID == 'Divider' else ('Cube.006',); rid(lambda o: o.name not in n)
elif ID == 'Lumpia': pass
elif ID == 'MangoTree': pass
bpy.context.view_layer.update()
